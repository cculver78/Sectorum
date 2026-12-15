import { SwarmEvent, EventProvenance, EventSource } from './EventTypes';
import { sanitizeEventContext } from './EventContext';
import { getActiveEventProvenance } from './EventExecutionContext';

let eventIdCounter = 0;

export function generateEventId(): string {
  eventIdCounter = (eventIdCounter + 1) % 1000000;
  return `evt_${Date.now()}_${eventIdCounter}`;
}

export class EventNormalizer {
  static normalizeRaw(
    type: string,
    rawContext: Record<string, unknown>,
    source: EventSource = 'SERVER',
    provenance?: Partial<EventProvenance>,
    id?: string,
    timestamp?: number
  ): SwarmEvent {
    const sanitized = sanitizeEventContext(type, rawContext);
    const eventTimestamp = timestamp || Date.now();
    const eventId = id || (rawContext.id as string) || generateEventId();
    const activeProvenance = getActiveEventProvenance();
    const resolvedProvenance = provenance || activeProvenance;

    return {
      id: eventId,
      type,
      timestamp: eventTimestamp,
      source,
      context: sanitized,
      provenance: {
        executionSource: resolvedProvenance?.executionSource || (source === 'SERVER' ? 'SERVER' : 'MANUAL'),
        executionId: resolvedProvenance?.executionId,
        handlerId: resolvedProvenance?.handlerId,
        timestamp: resolvedProvenance?.timestamp,
        galaxyId: resolvedProvenance?.galaxyId,
      },
    };
  }

  static createFingerprint(event: SwarmEvent): string {
    const timeBucket = Math.floor(event.timestamp / 5000);
    const ctx = event.context || {};
    let keyEntity = '';

    if (ctx.commodity) {
      keyEntity = String(ctx.commodity);
    } else if (ctx.ship && typeof ctx.ship === 'object') {
      keyEntity = String((ctx.ship as any).id || (ctx.ship as any).name || '');
    } else if (ctx.message && typeof ctx.message === 'object') {
      keyEntity = String((ctx.message as any).id || (ctx.message as any).sender || '');
    } else if (ctx.sector !== undefined) {
      keyEntity = typeof ctx.sector === 'object' ? String((ctx.sector as any).number) : String(ctx.sector);
    }

    return `${event.type}:${timeBucket}:${keyEntity}`;
  }
}
