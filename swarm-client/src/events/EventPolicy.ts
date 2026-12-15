import { EventCapability } from './EventTypes';

export interface EventDefinition {
  name: string;
  capability: EventCapability;
  description: string;
  defaultCooldownMs: number;
  minimumCooldownMs: number;
  staleAfterMs: number;
}

export const EVENT_RUNTIME_LIMITS = {
  maxStatements: 100,
  maxLoopIterations: 20,
  maxMutations: 5,
  maxRuntimeMs: 30000,
  maxSleepMs: 10000,
  minMutationPacingMs: 1000,
  maxNestingDepth: 10,
  maxSessionMutations: 100,
  maxHandlerInvocationsPerMinute: 60,
  maxAutomationInvocationsPerMinute: 10,
};

export const EVENT_POLICY_REGISTRY: Record<string, EventDefinition> = {
  // Automation Capable Events (Commander-controlled state changes)
  sectorEntered: {
    name: 'sectorEntered',
    capability: 'AUTOMATION',
    description: 'Triggered upon entering a new sector.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  docked: {
    name: 'docked',
    capability: 'AUTOMATION',
    description: 'Triggered when the ship docks at a port.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  undocked: {
    name: 'undocked',
    capability: 'AUTOMATION',
    description: 'Triggered when the ship departs or undocks from a port.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  landed: {
    name: 'landed',
    capability: 'AUTOMATION',
    description: 'Triggered when the ship touches down on a planet.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  launched: {
    name: 'launched',
    capability: 'AUTOMATION',
    description: 'Triggered when the ship takes off from a planet.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  cargoChanged: {
    name: 'cargoChanged',
    capability: 'AUTOMATION',
    description: 'Triggered when cargo inventory quantities change.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  creditsChanged: {
    name: 'creditsChanged',
    capability: 'AUTOMATION',
    description: 'Triggered when player credit balance changes.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  shipChanged: {
    name: 'shipChanged',
    capability: 'AUTOMATION',
    description: 'Triggered when the active player ship is changed.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },
  portUpdated: {
    name: 'portUpdated',
    capability: 'AUTOMATION',
    description: 'Triggered when current port commodity pricing/stock updates.',
    defaultCooldownMs: 2000,
    minimumCooldownMs: 1000,
    staleAfterMs: 15000,
  },

  // Notification-Only Events (Observational / PvP / Server / Communication)
  shipEnteredSector: {
    name: 'shipEnteredSector',
    capability: 'NOTIFICATION_ONLY',
    description: 'Another visible ship enters the current sector.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  shipLeftSector: {
    name: 'shipLeftSector',
    capability: 'NOTIFICATION_ONLY',
    description: 'A visible ship leaves the current sector.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  hostileDetected: {
    name: 'hostileDetected',
    capability: 'NOTIFICATION_ONLY',
    description: 'A hostile contact is detected in the sector.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  attackStarted: {
    name: 'attackStarted',
    capability: 'NOTIFICATION_ONLY',
    description: 'Combat initiated in the sector.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  attacked: {
    name: 'attacked',
    capability: 'NOTIFICATION_ONLY',
    description: 'The player is targeted by an attack.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  raidAttempted: {
    name: 'raidAttempted',
    capability: 'NOTIFICATION_ONLY',
    description: 'Raid activity occurs in the sector.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  battleReport: {
    name: 'battleReport',
    capability: 'NOTIFICATION_ONLY',
    description: 'A battle report notification is received.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  shipDestroyed: {
    name: 'shipDestroyed',
    capability: 'NOTIFICATION_ONLY',
    description: 'A visible ship is destroyed in the sector.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  planetDestroyed: {
    name: 'planetDestroyed',
    capability: 'NOTIFICATION_ONLY',
    description: 'A planet in the galaxy is destroyed.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  mailReceived: {
    name: 'mailReceived',
    capability: 'NOTIFICATION_ONLY',
    description: 'A new mail message arrives.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  commReceived: {
    name: 'commReceived',
    capability: 'NOTIFICATION_ONLY',
    description: 'A communications message is received.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  newsReceived: {
    name: 'newsReceived',
    capability: 'NOTIFICATION_ONLY',
    description: 'A global galaxy news broadcast is received.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  corporationMessage: {
    name: 'corporationMessage',
    capability: 'NOTIFICATION_ONLY',
    description: 'A corporation communication is received.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  turnTick: {
    name: 'turnTick',
    capability: 'NOTIFICATION_ONLY',
    description: 'Periodic turn update tick from the server.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
  serverTick: {
    name: 'serverTick',
    capability: 'NOTIFICATION_ONLY',
    description: 'General periodic server tick.',
    defaultCooldownMs: 1000,
    minimumCooldownMs: 500,
    staleAfterMs: 30000,
  },
};

export const INITIAL_EVENT_MATRIX = EVENT_POLICY_REGISTRY;

export function getEventDefinition(name: string): EventDefinition | undefined {
  return EVENT_POLICY_REGISTRY[name];
}

export function getEventPolicy(name: string): EventDefinition | undefined {
  return EVENT_POLICY_REGISTRY[name];
}

export function isEventSupported(name: string): boolean {
  return !!EVENT_POLICY_REGISTRY[name];
}

export function getEventCapability(name: string): EventCapability | undefined {
  return EVENT_POLICY_REGISTRY[name]?.capability;
}

export function isAutomationEvent(name: string): boolean {
  return EVENT_POLICY_REGISTRY[name]?.capability === 'AUTOMATION';
}

export function isNotificationOnlyEvent(name: string): boolean {
  return EVENT_POLICY_REGISTRY[name]?.capability === 'NOTIFICATION_ONLY';
}

export const EVENT_NAMES: string[] = Object.keys(EVENT_POLICY_REGISTRY);
