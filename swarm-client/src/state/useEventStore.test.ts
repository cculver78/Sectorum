import { describe, it, expect, beforeEach } from 'vitest';
import { useEventStore } from './useEventStore';
import { ArmedHandler } from '../events/EventTypes';

function makeHandler(scriptName: string, eventName: string, capability: 'AUTOMATION' | 'NOTIFICATION_ONLY'): ArmedHandler {
  return {
    handlerId: `${scriptName}_${eventName}`,
    scriptName,
    eventName,
    capability,
    cooldownMs: 5000,
    bodyAst: [],
  };
}

describe('useEventStore', () => {
  beforeEach(() => {
    useEventStore.getState().reset();
  });

  it('arms scripts and stores armed handlers in memory', () => {
    const handler = makeHandler('TRADE_SCRIPT', 'docked', 'AUTOMATION');
    const res = useEventStore.getState().armScript('TRADE_SCRIPT', [handler]);

    expect(res.success).toBe(true);
    expect(useEventStore.getState().armedScripts).toContain('TRADE_SCRIPT');
    expect(Object.keys(useEventStore.getState().armedHandlers)).toContain('TRADE_SCRIPT_docked');
  });

  it('enforces exclusivity: only one mutation-capable handler per event type may be armed at once', () => {
    const handler1 = makeHandler('SCRIPT_A', 'docked', 'AUTOMATION');
    const handler2 = makeHandler('SCRIPT_B', 'docked', 'AUTOMATION');

    const res1 = useEventStore.getState().armScript('SCRIPT_A', [handler1]);
    expect(res1.success).toBe(true);

    const res2 = useEventStore.getState().armScript('SCRIPT_B', [handler2]);
    expect(res2.success).toBe(false);
    expect(res2.error).toContain('already has an automation handler');
  });

  it('allows multiple notification-only handlers for the same event type', () => {
    const handler1 = makeHandler('SCRIPT_A', 'hostileDetected', 'NOTIFICATION_ONLY');
    const handler2 = makeHandler('SCRIPT_B', 'hostileDetected', 'NOTIFICATION_ONLY');

    const res1 = useEventStore.getState().armScript('SCRIPT_A', [handler1]);
    const res2 = useEventStore.getState().armScript('SCRIPT_B', [handler2]);

    expect(res1.success).toBe(true);
    expect(res2.success).toBe(true);
  });

  it('disarms scripts and removes handlers', () => {
    const handler = makeHandler('SCRIPT_A', 'docked', 'AUTOMATION');
    useEventStore.getState().armScript('SCRIPT_A', [handler]);

    useEventStore.getState().disarmScript('SCRIPT_A');
    expect(useEventStore.getState().armedScripts).toHaveLength(0);
    expect(Object.keys(useEventStore.getState().armedHandlers)).toHaveLength(0);
  });

  it('disarms all scripts', () => {
    useEventStore.getState().armScript('SCRIPT_A', [makeHandler('SCRIPT_A', 'docked', 'AUTOMATION')]);
    useEventStore.getState().armScript('SCRIPT_B', [makeHandler('SCRIPT_B', 'hostileDetected', 'NOTIFICATION_ONLY')]);

    useEventStore.getState().disarmAll();
    expect(useEventStore.getState().armedScripts).toHaveLength(0);
    expect(Object.keys(useEventStore.getState().armedHandlers)).toHaveLength(0);
  });

  it('tracks session mutation budget up to 100 limit', () => {
    for (let i = 0; i < 99; i++) {
      useEventStore.getState().recordMutationExecuted();
    }
    expect(useEventStore.getState().sessionMutationCount).toBe(99);
    expect(useEventStore.getState().isAutomationDisarmed).toBe(false);

    useEventStore.getState().recordMutationExecuted();
    expect(useEventStore.getState().sessionMutationCount).toBe(100);
    expect(useEventStore.getState().isAutomationDisarmed).toBe(true);
  });
});
