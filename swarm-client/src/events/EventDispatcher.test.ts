import { describe, it, expect, beforeEach } from 'vitest';
import { EventDispatcher } from './EventDispatcher';
import { useEventStore } from '../state/useEventStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { useNotificationStore } from '../state/useNotificationStore';
import { SwarmEvent, ArmedHandler } from './EventTypes';
import { Parser } from '../scripting/Parser';
import { EventHandlerStatement } from '../scripting/Ast';

function parseHandler(source: string, scriptName = 'TEST_SCRIPT'): ArmedHandler {
  const program = Parser.parseSource(source);
  const stmt = program.body[0] as EventHandlerStatement;
  return {
    handlerId: `${scriptName}_${stmt.eventName}_${Math.random()}`,
    scriptName,
    eventName: stmt.eventName,
    capability: stmt.eventName === 'docked' || stmt.eventName === 'cargoChanged' || stmt.eventName === 'sectorEntered' ? 'AUTOMATION' : 'NOTIFICATION_ONLY',
    conditionAst: stmt.condition,
    cooldownMs: stmt.cooldownMs || 5000,
    bodyAst: stmt.body,
  };
}

function createEvent(type: string, overrides?: Partial<SwarmEvent>): SwarmEvent {
  const now = Date.now();
  return {
    id: `evt-${Math.random()}`,
    type,
    timestamp: now,
    source: 'STATE',
    capability: type === 'docked' || type === 'cargoChanged' || type === 'sectorEntered' ? 'AUTOMATION' : 'NOTIFICATION_ONLY',
    provenance: {
      executionSource: 'MANUAL',
      timestamp: now,
      galaxyId: 1,
    },
    fingerprint: `fp-${Math.random()}`,
    context: {},
    ...overrides,
  };
}

describe('EventDispatcher', () => {
  let dispatcher: EventDispatcher;

  beforeEach(() => {
    useEventStore.getState().reset();
    useAutomationStore.getState().clearAutomation();
    useNotificationStore.getState().clearNotifications();
    dispatcher = new EventDispatcher();
  });

  describe('Anti-Loop Safeguard', () => {
    it('suppresses mutation-capable handlers when event executionSource is EVENT', async () => {
      const handler = parseHandler('on docked { buy "fuel" 10 }');
      useEventStore.getState().armScript('TRADE_SCRIPT', [handler]);

      const event = createEvent('docked', {
        provenance: {
          executionSource: 'EVENT',
          timestamp: Date.now(),
          galaxyId: 1,
        },
      });

      await dispatcher.dispatch(event);

      const logs = useEventStore.getState().eventLogs;
      expect(logs).toHaveLength(1);
      expect(logs[0].status).toBe('SUPPRESSED');
      expect(logs[0].suppressionReason).toBe('EVENT_CAUSED_MUTATION');
    });

    it('allows notification-only handlers when event executionSource is EVENT', async () => {
      const handler = parseHandler('on hostileDetected { notify warning "Hostile detected!" }');
      useEventStore.getState().armScript('WATCH_SCRIPT', [handler]);

      const event = createEvent('hostileDetected', {
        provenance: {
          executionSource: 'EVENT',
          timestamp: Date.now(),
          galaxyId: 1,
        },
      });

      await dispatcher.dispatch(event);

      const logs = useEventStore.getState().eventLogs;
      expect(logs).toHaveLength(1);
      expect(logs[0].status).toBe('EXECUTED');

      const notices = useNotificationStore.getState().notifications;
      expect(notices).toHaveLength(1);
      expect(notices[0].severity).toBe('warning');
    });
  });

  describe('Concurrency & Busy Drops', () => {
    it('drops automation handlers when another automation (script) is active', async () => {
      useAutomationStore.getState().setAutomationState({ activeType: 'SCRIPT', activeName: 'RUNNING_SCRIPT' });

      const handler = parseHandler('on docked { buy "fuel" 10 }');
      useEventStore.getState().armScript('TRADE_SCRIPT', [handler]);

      const event = createEvent('docked');
      await dispatcher.dispatch(event);

      const logs = useEventStore.getState().eventLogs;
      expect(logs).toHaveLength(1);
      expect(logs[0].status).toBe('SUPPRESSED');
      expect(logs[0].suppressionReason).toBe('AUTOMATION_BUSY');
    });
  });

  describe('Cooldown Enforcement', () => {
    it('suppresses repeated event triggers within handler cooldown', async () => {
      const handler = parseHandler('on docked cooldown 10s { notify info "Docked" }');
      useEventStore.getState().armScript('TRADE_SCRIPT', [handler]);

      const evt1 = createEvent('docked');
      const evt2 = createEvent('docked');

      await dispatcher.dispatch(evt1);
      await dispatcher.dispatch(evt2);

      const logs = useEventStore.getState().eventLogs;
      expect(logs).toHaveLength(2);
      expect(logs[0].status).toBe('SUPPRESSED');
      expect(logs[0].suppressionReason).toBe('COOLDOWN');
      expect(logs[1].status).toBe('EXECUTED');
    });
  });

  describe('Session Mutation Budget', () => {
    it('auto-disarms and suppresses automation handlers when session mutation budget is exhausted', async () => {
      useEventStore.setState({ sessionMutationCount: 100, isAutomationDisarmed: true });

      const handler = parseHandler('on docked { buy "fuel" 10 }');
      useEventStore.getState().armScript('TRADE_SCRIPT', [handler]);

      const event = createEvent('docked');
      await dispatcher.dispatch(event);

      const logs = useEventStore.getState().eventLogs;
      expect(logs).toHaveLength(1);
      expect(logs[0].status).toBe('SUPPRESSED');
      expect(logs[0].suppressionReason).toBe('SESSION_BUDGET');
    });
  });

  describe('Simulation Mode (simulateEvent)', () => {
    it('executes simulation in strict no-mutation mode without modifying game state', async () => {
      const source = `
        on cargoChanged when event.commodity == "fuel" {
          print "Simulated cargo check: " + event.current
          notify warning "Fuel alert"
        }
      `;
      const program = Parser.parseSource(source);
      const stmt = program.body[0] as EventHandlerStatement;

      const handler: ArmedHandler = {
        handlerId: 'sim_1',
        scriptName: 'SIM_SCRIPT',
        eventName: stmt.eventName,
        capability: 'AUTOMATION',
        conditionAst: stmt.condition,
        cooldownMs: 5000,
        bodyAst: stmt.body,
      };

      useEventStore.getState().armScript('SIM_SCRIPT', [handler]);

      const result = await dispatcher.simulateEvent('SIM_SCRIPT', 'cargoChanged', {
        commodity: 'fuel',
        current: 5,
      });

      expect(result.success).toBe(true);
      expect(result.output.some((o) => o.includes('Simulated cargo check: 5'))).toBe(true);
      expect(result.notifications).toHaveLength(1);
      expect(result.notifications[0].message).toBe('Fuel alert');
    });
  });
});
