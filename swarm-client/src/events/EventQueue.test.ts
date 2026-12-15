import { describe, it, expect, beforeEach } from 'vitest';
import { EventQueue } from './EventQueue';
import { SwarmEvent } from './EventTypes';

function createMockEvent(
  type: string,
  overrides?: Partial<SwarmEvent>
): SwarmEvent {
  const timestamp = Date.now();
  return {
    id: `evt-${Math.random()}`,
    type,
    timestamp,
    source: 'STATE',
    capability: 'AUTOMATION',
    provenance: {
      executionSource: 'MANUAL',
      timestamp,
      galaxyId: 1,
    },
    fingerprint: `fp-${type}-${JSON.stringify(overrides?.context || {})}`,
    context: {},
    ...overrides,
  };
}

describe('EventQueue', () => {
  let queue: EventQueue;

  beforeEach(() => {
    queue = new EventQueue(10);
  });

  describe('Deduplication', () => {
    it('drops identical events received within dedup window (5s)', () => {
      const evt1 = createMockEvent('sectorEntered', {
        id: '1',
        fingerprint: 'sector-42',
        context: { sector: { number: 42 } },
      });
      const evt2 = createMockEvent('sectorEntered', {
        id: '2',
        fingerprint: 'sector-42',
        context: { sector: { number: 42 } },
      });

      const enqueued1 = queue.enqueue(evt1);
      const enqueued2 = queue.enqueue(evt2);

      expect(enqueued1.enqueued).toBe(true);
      expect(enqueued2.enqueued).toBe(false);
      expect(queue.size()).toBe(1);
    });

    it('accepts events with different fingerprints', () => {
      const evt1 = createMockEvent('sectorEntered', {
        id: '1',
        fingerprint: 'sector-42',
        context: { sector: { number: 42 } },
      });
      const evt2 = createMockEvent('sectorEntered', {
        id: '2',
        fingerprint: 'sector-43',
        context: { sector: { number: 43 } },
      });

      expect(queue.enqueue(evt1).enqueued).toBe(true);
      expect(queue.enqueue(evt2).enqueued).toBe(true);
      expect(queue.size()).toBe(2);
    });
  });

  describe('Coalescing', () => {
    it('coalesces rapid cargoChanged events for the same commodity', () => {
      const evt1 = createMockEvent('cargoChanged', {
        id: '1',
        fingerprint: 'cargo-fuel-1',
        context: { commodity: 'fuel', previous: 50, current: 40, delta: -10 },
      });
      const evt2 = createMockEvent('cargoChanged', {
        id: '2',
        fingerprint: 'cargo-fuel-2',
        context: { commodity: 'fuel', previous: 40, current: 30, delta: -10 },
      });

      expect(queue.enqueue(evt1).enqueued).toBe(true);
      expect(queue.enqueue(evt2).enqueued).toBe(true);

      // Should be coalesced into 1 item in queue with delta: -20, previous: 50, current: 30
      expect(queue.size()).toBe(1);
      const popped = queue.dequeue();
      expect(popped?.context.delta).toBe(-20);
      expect(popped?.context.previous).toBe(50);
      expect(popped?.context.current).toBe(30);
    });

    it('coalesces rapid creditsChanged events', () => {
      const evt1 = createMockEvent('creditsChanged', {
        id: '1',
        fingerprint: 'credits-1',
        context: { previous: 1000, current: 1500, delta: 500 },
      });
      const evt2 = createMockEvent('creditsChanged', {
        id: '2',
        fingerprint: 'credits-2',
        context: { previous: 1500, current: 2000, delta: 500 },
      });

      expect(queue.enqueue(evt1).enqueued).toBe(true);
      expect(queue.enqueue(evt2).enqueued).toBe(true);

      expect(queue.size()).toBe(1);
      const popped = queue.dequeue();
      expect(popped?.context.delta).toBe(1000);
      expect(popped?.context.previous).toBe(1000);
      expect(popped?.context.current).toBe(2000);
    });
  });

  describe('Staleness Detection', () => {
    it('drops events older than their staleness TTL', () => {
      const staleTimestamp = Date.now() - 35000; // 35 seconds old (TTL for sectorEntered is 15s)
      const staleEvent = createMockEvent('sectorEntered', {
        id: 'old',
        timestamp: staleTimestamp,
        fingerprint: 'stale-sector',
      });

      const res = queue.enqueue(staleEvent);
      expect(res.enqueued).toBe(false);
      expect(res.suppressionReason).toBe('STALE');
      expect(queue.size()).toBe(0);
    });
  });

  describe('Queue Bounding', () => {
    it('enforces maximum capacity and drops oldest on overflow', () => {
      const smallQueue = new EventQueue(3);
      for (let i = 1; i <= 5; i++) {
        smallQueue.enqueue(
          createMockEvent('turnTick', {
            id: String(i),
            fingerprint: `tick-${i}`,
          })
        );
      }

      expect(smallQueue.size()).toBe(3);
      const first = smallQueue.dequeue();
      expect(first?.id).toBe('3');
    });
  });
});
