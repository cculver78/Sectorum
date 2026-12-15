import { describe, expect, it, afterEach } from 'vitest';
import { EventNormalizer } from './EventNormalizer';
import { setActiveEventProvenance } from './EventExecutionContext';

describe('EventNormalizer', () => {
  afterEach(() => {
    setActiveEventProvenance(null);
  });

  it('inherits active event provenance for state-diff events', () => {
    setActiveEventProvenance({
      executionSource: 'EVENT',
      executionId: 'event-1',
      handlerId: 'SCRIPT:sectorEntered',
      timestamp: 123,
      galaxyId: 7,
    });

    const event = EventNormalizer.normalizeRaw(
      'creditsChanged',
      { previous: 10, current: 20, delta: 10 },
      'STATE'
    );

    expect(event.provenance).toMatchObject({
      executionSource: 'EVENT',
      executionId: 'event-1',
      handlerId: 'SCRIPT:sectorEntered',
      timestamp: 123,
      galaxyId: 7,
    });
  });
});
