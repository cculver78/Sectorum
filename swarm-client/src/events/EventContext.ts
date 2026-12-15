export interface BaseEventContext {
  id: string;
  type: string;
  timestamp: number;
  source: 'SERVER' | 'STATE' | 'CLIENT';
}

export interface SectorEnteredContext {
  sector: {
    number: number;
    name: string;
  };
  previousSector?: number | null;
}

export interface DockedContext {
  port?: {
    id?: string;
    name?: string;
    sector: number;
  };
}

export interface UndockedContext {
  sector: number;
}

export interface LandedContext {
  planet?: {
    id?: string;
    name?: string;
    sector: number;
  };
}

export interface LaunchedContext {
  sector: number;
}

export interface CargoChangedContext {
  commodity: string;
  previous: number;
  current: number;
  delta: number;
}

export interface CreditsChangedContext {
  previous: number;
  current: number;
  delta: number;
}

export interface ShipChangedContext {
  previousShipId?: string;
  shipId: string;
  shipName: string;
}

export interface PortUpdatedContext {
  port: {
    id?: string;
    sector: number;
    commodities?: Record<string, number>;
  };
}

export interface ShipEnteredSectorContext {
  ship: {
    id: string;
    name: string;
    type?: string;
    owner?: string;
    isNpc?: boolean;
    isHostile?: boolean;
  };
  sector: number;
}

export interface ShipLeftSectorContext {
  ship: {
    id: string;
    name: string;
  };
  sector: number;
}

export interface HostileDetectedContext {
  ship: {
    id: string;
    name: string;
    isHostile: boolean;
  };
  sector: number;
}

export interface AttackStartedContext {
  target?: string;
  sector: number;
}

export interface AttackedContext {
  attacker?: string;
  sector: number;
}

export interface RaidAttemptedContext {
  attacker?: string;
  sector: number;
}

export interface BattleReportContext {
  reportId?: string;
  summary: string;
}

export interface ShipDestroyedContext {
  shipName: string;
  sector: number;
}

export interface PlanetDestroyedContext {
  planetName: string;
  sector: number;
}

export interface MailReceivedContext {
  message: {
    id?: string;
    sender: string;
    subject: string;
    preview: string;
    timestamp: number;
  };
}

export interface CommReceivedContext {
  message: {
    sender: string;
    text: string;
    channel?: string;
  };
}

export interface NewsReceivedContext {
  headline: string;
  body: string;
}

export interface CorporationMessageContext {
  sender: string;
  text: string;
}

export interface TurnTickContext {
  turn: number;
}

export interface ServerTickContext {
  tick: number;
}

export const COMMON_EVENT_PROPERTIES = new Set(['id', 'type', 'timestamp', 'source', 'provenance']);

export const EVENT_SPECIFIC_PROPERTIES: Record<string, Set<string>> = {
  sectorEntered: new Set(['sector', 'previousSector']),
  docked: new Set(['port']),
  undocked: new Set(['sector']),
  landed: new Set(['planet']),
  launched: new Set(['sector']),
  cargoChanged: new Set(['commodity', 'previous', 'current', 'delta']),
  creditsChanged: new Set(['previous', 'current', 'delta']),
  shipChanged: new Set(['previousShipId', 'shipId', 'shipName']),
  portUpdated: new Set(['port']),

  shipEnteredSector: new Set(['ship', 'sector']),
  shipLeftSector: new Set(['ship', 'sector']),
  hostileDetected: new Set(['ship', 'sector']),
  attackStarted: new Set(['target', 'sector']),
  attacked: new Set(['attacker', 'sector']),
  raidAttempted: new Set(['attacker', 'sector']),
  battleReport: new Set(['reportId', 'summary']),
  shipDestroyed: new Set(['shipName', 'sector']),
  planetDestroyed: new Set(['planetName', 'sector']),
  mailReceived: new Set(['message']),
  commReceived: new Set(['message']),
  newsReceived: new Set(['headline', 'body']),
  corporationMessage: new Set(['sender', 'text']),
  turnTick: new Set(['turn']),
  serverTick: new Set(['tick']),
};

export function isEventPropertyValid(eventName: string, property: string): boolean {
  if (COMMON_EVENT_PROPERTIES.has(property)) return true;
  const specific = EVENT_SPECIFIC_PROPERTIES[eventName];
  if (!specific) return true; // unknown event handled separately
  return specific.has(property);
}

export function sanitizeEventContext(eventName: string, raw: Record<string, unknown>): Record<string, unknown> {
  const allowed = EVENT_SPECIFIC_PROPERTIES[eventName];
  if (!allowed) return { ...raw };

  const sanitized: Record<string, unknown> = {};
  for (const key of Object.keys(raw)) {
    if (allowed.has(key) || COMMON_EVENT_PROPERTIES.has(key)) {
      sanitized[key] = raw[key];
    }
  }
  return sanitized;
}
