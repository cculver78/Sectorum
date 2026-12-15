export type EventCapability = 'NOTIFICATION_ONLY' | 'AUTOMATION';

export type SuppressionReason =
  | 'COOLDOWN'
  | 'DUPLICATE'
  | 'STALE'
  | 'AUTOMATION_BUSY'
  | 'REENTRY'
  | 'EVENT_CAUSED_MUTATION'
  | 'SESSION_BUDGET'
  | 'RATE_LIMIT'
  | 'DISARMED';

export type EventSource = 'SERVER' | 'STATE' | 'CLIENT';

export interface EventProvenance {
  executionSource: 'MANUAL' | 'MACRO' | 'SCRIPT' | 'EVENT' | 'SERVER' | 'UNKNOWN';
  executionId?: string;
  handlerId?: string;
  timestamp?: number;
  galaxyId?: number;
}

export interface SwarmEvent<T = Record<string, unknown>> {
  id: string;
  type: string;
  timestamp: number;
  source: EventSource;
  context: T;
  provenance: EventProvenance;
  fingerprint?: string;
  capability?: EventCapability;
}

export interface ArmedHandler {
  scriptName: string;
  eventName: string;
  handlerId: string; // `${scriptName}:${eventName}`
  capability: EventCapability;
  conditionAst?: any;
  cooldownMs: number;
  bodyAst: any;
  topLevelVariables?: Record<string, unknown>;
  programAst?: import('../scripting/Ast').Program;
}

export interface EventLogEntry {
  id: string;
  timestamp: number;
  type: string;
  source: EventSource;
  handler?: string;
  status: 'DISPATCHED' | 'SUPPRESSED' | 'EXECUTED' | 'FAILED' | 'DROPPED';
  suppressionReason?: SuppressionReason;
  contextSummary?: string;
  contextDetails?: Record<string, unknown>;
}
