import { describe, it, expect } from 'vitest';
import {
  INITIAL_EVENT_MATRIX,
  EVENT_RUNTIME_LIMITS,
  getEventPolicy,
  isAutomationEvent,
  isNotificationOnlyEvent,
} from './EventPolicy';

describe('EventPolicy', () => {
  it('contains exactly the 24 initial supported events', () => {
    const eventNames = Object.keys(INITIAL_EVENT_MATRIX);
    expect(eventNames).toHaveLength(24);

    const expectedAutomation = [
      'sectorEntered',
      'docked',
      'undocked',
      'landed',
      'launched',
      'cargoChanged',
      'creditsChanged',
      'shipChanged',
      'portUpdated',
    ];

    const expectedNotificationOnly = [
      'shipEnteredSector',
      'shipLeftSector',
      'hostileDetected',
      'attackStarted',
      'attacked',
      'raidAttempted',
      'battleReport',
      'shipDestroyed',
      'planetDestroyed',
      'mailReceived',
      'commReceived',
      'newsReceived',
      'corporationMessage',
      'turnTick',
      'serverTick',
    ];

    expect(expectedAutomation).toHaveLength(9);
    expect(expectedNotificationOnly).toHaveLength(15);

    for (const evt of expectedAutomation) {
      expect(isAutomationEvent(evt)).toBe(true);
      expect(isNotificationOnlyEvent(evt)).toBe(false);
      expect(INITIAL_EVENT_MATRIX[evt].capability).toBe('AUTOMATION');
    }

    for (const evt of expectedNotificationOnly) {
      expect(isNotificationOnlyEvent(evt)).toBe(true);
      expect(isAutomationEvent(evt)).toBe(false);
      expect(INITIAL_EVENT_MATRIX[evt].capability).toBe('NOTIFICATION_ONLY');
    }
  });

  it('defines valid default cooldowns and staleness TTLs for each event', () => {
    for (const [name, policy] of Object.entries(INITIAL_EVENT_MATRIX)) {
      expect(policy.name).toBe(name);
      expect(getEventPolicy(name)).toBeDefined();
      expect(policy.defaultCooldownMs).toBeGreaterThanOrEqual(policy.minimumCooldownMs);
      expect(policy.staleAfterMs).toBeGreaterThan(0);
    }
  });

  it('provides strict runtime limits matching specifications', () => {
    expect(EVENT_RUNTIME_LIMITS.maxStatements).toBe(100);
    expect(EVENT_RUNTIME_LIMITS.maxLoopIterations).toBe(20);
    expect(EVENT_RUNTIME_LIMITS.maxMutations).toBe(5);
    expect(EVENT_RUNTIME_LIMITS.maxRuntimeMs).toBe(30000);
    expect(EVENT_RUNTIME_LIMITS.maxSleepMs).toBe(10000);
    expect(EVENT_RUNTIME_LIMITS.minMutationPacingMs).toBe(1000);
    expect(EVENT_RUNTIME_LIMITS.maxNestingDepth).toBe(10);
    expect(EVENT_RUNTIME_LIMITS.maxSessionMutations).toBe(100);
  });
});
