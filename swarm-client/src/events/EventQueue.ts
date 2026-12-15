import { SwarmEvent, SuppressionReason } from './EventTypes';
import { getEventDefinition } from './EventPolicy';
import { EventNormalizer } from './EventNormalizer';

export const MAX_QUEUE_SIZE = 100;
export const DEDUPLICATION_TTL_MS = 5000;
export const COALESCING_WINDOW_MS = 500;

interface SeenFingerprint {
  timestamp: number;
}

export class EventQueue {
  private queue: SwarmEvent[] = [];
  private seenFingerprints: Map<string, SeenFingerprint> = new Map();

  constructor(private maxCapacity = MAX_QUEUE_SIZE) {}

  enqueue(event: SwarmEvent): { enqueued: boolean; suppressionReason?: SuppressionReason } {
    // 0. Staleness check
    if (this.isStale(event)) {
      return { enqueued: false, suppressionReason: 'STALE' };
    }

    // 1. Coalescing check (e.g. rapid cargo / credit state changes)
    if (this.canCoalesce(event)) {
      const coalesced = this.tryCoalesce(event);
      if (coalesced) {
        return { enqueued: true };
      }
    }

    this.cleanExpiredFingerprints();

    // 2. Deduplication check
    const fingerprint = event.fingerprint || EventNormalizer.createFingerprint(event);
    const existing = this.seenFingerprints.get(fingerprint);
    const now = Date.now();

    if (existing && now - existing.timestamp < DEDUPLICATION_TTL_MS) {
      return { enqueued: false, suppressionReason: 'DUPLICATE' };
    }
    this.seenFingerprints.set(fingerprint, { timestamp: now });

    // 3. Queue bound enforcement
    if (this.queue.length >= this.maxCapacity) {
      // Find oldest low-priority notification event to drop
      const dropIndex = this.queue.findIndex((e) => {
        const def = getEventDefinition(e.type);
        return def?.capability === 'NOTIFICATION_ONLY';
      });

      if (dropIndex !== -1) {
        this.queue.splice(dropIndex, 1);
      } else {
        // Drop oldest event if no notification event is found
        this.queue.shift();
      }
    }

    this.queue.push(event);
    return { enqueued: true };
  }

  dequeue(): SwarmEvent | undefined {
    return this.queue.shift();
  }

  peek(): SwarmEvent | undefined {
    return this.queue[0];
  }

  size(): number {
    return this.queue.length;
  }

  clear(): void {
    this.queue = [];
  }

  isStale(event: SwarmEvent): boolean {
    const def = getEventDefinition(event.type);
    const staleAfterMs = def?.staleAfterMs ?? 15000;
    return Date.now() - event.timestamp > staleAfterMs;
  }

  private cleanExpiredFingerprints(): void {
    const now = Date.now();
    for (const [key, item] of this.seenFingerprints.entries()) {
      if (now - item.timestamp > DEDUPLICATION_TTL_MS) {
        this.seenFingerprints.delete(key);
      }
    }
  }

  private canCoalesce(event: SwarmEvent): boolean {
    // Only safe numeric inventory/credit updates can coalesce
    return event.type === 'cargoChanged' || event.type === 'creditsChanged';
  }

  private tryCoalesce(event: SwarmEvent): boolean {
    const now = Date.now();
    const lastIdx = this.queue.length - 1;
    if (lastIdx < 0) return false;

    const lastEvent = this.queue[lastIdx];
    if (lastEvent.type !== event.type) return false;
    if (now - lastEvent.timestamp > COALESCING_WINDOW_MS) return false;

    if (event.type === 'cargoChanged') {
      const lastCtx = lastEvent.context as any;
      const curCtx = event.context as any;
      if (lastCtx?.commodity === curCtx?.commodity) {
        // Coalesce cargo: keep initial previous, take newest current, recalculate delta
        const initialPrevious = lastCtx.previous ?? curCtx.previous;
        const newCurrent = curCtx.current;
        lastCtx.previous = initialPrevious;
        lastCtx.current = newCurrent;
        lastCtx.delta = newCurrent - initialPrevious;
        lastEvent.timestamp = event.timestamp;
        return true;
      }
    }

    if (event.type === 'creditsChanged') {
      const lastCtx = lastEvent.context as any;
      const curCtx = event.context as any;
      const initialPrevious = lastCtx.previous ?? curCtx.previous;
      const newCurrent = curCtx.current;
      lastCtx.previous = initialPrevious;
      lastCtx.current = newCurrent;
      lastCtx.delta = newCurrent - initialPrevious;
      lastEvent.timestamp = event.timestamp;
      return true;
    }

    return false;
  }
}
