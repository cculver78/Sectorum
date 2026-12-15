import { SwarmEvent, ArmedHandler } from './EventTypes';
import { EventQueue } from './EventQueue';
import { EVENT_RUNTIME_LIMITS } from './EventPolicy';
import { ScriptRuntime } from '../scripting/ScriptRuntime';
import { useEventStore } from '../state/useEventStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { useNotificationStore } from '../state/useNotificationStore';
import { useSessionStore } from '../state/useSessionStore';
import { CommandParser } from '../parser/CommandParser';
import { setActiveEventProvenance } from './EventExecutionContext';
import { Parser } from '../scripting/Parser';
import { useModuleStore } from '../state/useModuleStore';
import { BuiltinFn } from '../scripting/Builtins';

export class EventDispatcher {
  private queue: EventQueue = new EventQueue();
  private handlerCooldowns: Map<string, number> = new Map();
  private activeHandlerIds: Set<string> = new Set();
  private invocationTimestamps: number[] = [];
  private automationInvocationTimestamps: number[] = [];
  private isProcessing = false;
  private currentRuntime: ScriptRuntime | null = null;
  private cancellationGeneration = 0;

  constructor() {
    useEventStore.getState().registerExecutionCanceller((reason) => this.stopCurrentExecution(reason));
  }

  getQueue(): EventQueue {
    return this.queue;
  }

  stopCurrentExecution(reason = 'Event handler stopped.'): void {
    this.cancellationGeneration += 1;
    this.queue.clear();
    if (this.currentRuntime) {
      this.currentRuntime.stop(reason);
    }
  }

  async dispatch(event: SwarmEvent): Promise<void> {
    const enqueueResult = this.queue.enqueue(event);
    if (!enqueueResult.enqueued) {
      useEventStore.getState().recordEventLog({
        id: event.id,
        timestamp: event.timestamp,
        type: event.type,
        source: event.source,
        status: 'SUPPRESSED',
        suppressionReason: enqueueResult.suppressionReason,
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    await this.processQueue();
  }

  async processQueue(): Promise<void> {
    if (this.isProcessing) return;
    this.isProcessing = true;

    try {
      while (this.queue.size() > 0) {
        const event = this.queue.dequeue();
        if (!event) break;

        await this.handleEvent(event);
      }
    } finally {
      this.isProcessing = false;
    }
  }

  private async handleEvent(event: SwarmEvent): Promise<void> {
    const eventStore = useEventStore.getState();
    const armedHandlers = Object.values(eventStore.armedHandlers).filter(
      (h) => h.eventName === event.type
    );

    if (armedHandlers.length === 0) {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: event.timestamp,
        type: event.type,
        source: event.source,
        status: 'DROPPED',
        suppressionReason: 'DISARMED',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    if (eventStore.isPaused) {
      for (const handler of armedHandlers) {
        eventStore.recordEventLog({
          id: event.id,
          timestamp: event.timestamp,
          type: event.type,
          source: event.source,
          handler: handler.scriptName,
          status: 'SUPPRESSED',
          suppressionReason: 'DISARMED',
          contextSummary: JSON.stringify(event.context),
          contextDetails: event.context,
        });
      }
      return;
    }

    const isStale = this.queue.isStale(event);

    for (const handler of armedHandlers) {
      await this.executeHandler(event, handler, isStale);
    }
  }

  private async executeHandler(
    event: SwarmEvent,
    handler: ArmedHandler,
    isStale: boolean
  ): Promise<void> {
    const eventStore = useEventStore.getState();
    const automationStore = useAutomationStore.getState();
    const now = Date.now();

    // 1. Staleness check
    if (isStale && handler.capability === 'AUTOMATION') {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'SUPPRESSED',
        suppressionReason: 'STALE',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    // 2. Anti-Loop Hard Safeguard
    if (event.provenance.executionSource === 'EVENT' && handler.capability === 'AUTOMATION') {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'SUPPRESSED',
        suppressionReason: 'EVENT_CAUSED_MUTATION',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    // 3. Automation Coordinator / Concurrency
    if (handler.capability === 'AUTOMATION') {
      if (
        automationStore.activeType === 'MACRO' ||
        automationStore.activeType === 'SCRIPT' ||
        automationStore.activeType === 'EVENT' ||
        automationStore.activeType === 'JOB'
      ) {
        eventStore.recordEventLog({
          id: event.id,
          timestamp: now,
          type: event.type,
          source: event.source,
          handler: handler.scriptName,
          status: 'SUPPRESSED',
          suppressionReason: 'AUTOMATION_BUSY',
          contextSummary: JSON.stringify(event.context),
          contextDetails: event.context,
        });
        return;
      }

      if (eventStore.isAutomationDisarmed) {
        eventStore.recordEventLog({
          id: event.id,
          timestamp: now,
          type: event.type,
          source: event.source,
          handler: handler.scriptName,
          status: 'SUPPRESSED',
          suppressionReason: 'SESSION_BUDGET',
          contextSummary: JSON.stringify(event.context),
          contextDetails: event.context,
        });
        return;
      }
    }

    // 4. Reentry Protection
    if (this.activeHandlerIds.has(handler.handlerId)) {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'SUPPRESSED',
        suppressionReason: 'REENTRY',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    // 5. Cooldown Protection
    const lastRun = this.handlerCooldowns.get(handler.handlerId) || 0;
    if (now - lastRun < handler.cooldownMs) {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'SUPPRESSED',
        suppressionReason: 'COOLDOWN',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    // 6. Rate Limiting Check
    this.cleanRateLimitTimestamps(now);
    if (this.invocationTimestamps.length >= EVENT_RUNTIME_LIMITS.maxHandlerInvocationsPerMinute) {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'SUPPRESSED',
        suppressionReason: 'RATE_LIMIT',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    if (
      handler.capability === 'AUTOMATION' &&
      this.automationInvocationTimestamps.length >=
        EVENT_RUNTIME_LIMITS.maxAutomationInvocationsPerMinute
    ) {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'SUPPRESSED',
        suppressionReason: 'RATE_LIMIT',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
      return;
    }

    // Prepare Context & Runtime
    const eventObj = {
      ...event.context,
      id: event.id,
      type: event.type,
      timestamp: event.timestamp,
      source: event.source,
      provenance: event.provenance,
    };

    const initialVariables: Record<string, any> = {
      ...(handler.topLevelVariables || {}),
      event: eventObj,
    };

    const commandExecutor = async (commandText: string) => {
      const res = await CommandParser.execute(commandText, {
        source: 'EVENT',
        client: 'SWARM',
      });
      return res;
    };

    const runtime = new ScriptRuntime({
      commandExecutor,
      executionSource: 'EVENT',
      notificationHandler: (severity, message) => {
        useNotificationStore.getState().addNotification(severity, message, handler.scriptName);
      },
      commandDelayMs: EVENT_RUNTIME_LIMITS.minMutationPacingMs,
      programContext: handler.programAst,
      moduleResolver: (moduleName) => {
        const mod = useModuleStore.getState().getModuleByName(moduleName);
        return mod ? Parser.parseSource(mod.source, mod.name) : null;
      },
      customLimits: {
        maxStatements: EVENT_RUNTIME_LIMITS.maxStatements,
        maxLoopIterations: EVENT_RUNTIME_LIMITS.maxLoopIterations,
        maxMutations: EVENT_RUNTIME_LIMITS.maxMutations,
        maxRuntimeMs: EVENT_RUNTIME_LIMITS.maxRuntimeMs,
        minCommandDelayMs: EVENT_RUNTIME_LIMITS.minMutationPacingMs,
        maxSleepMs: EVENT_RUNTIME_LIMITS.maxSleepMs,
      },
    });

    // 7. Evaluate 'when' condition if present
    if (handler.conditionAst) {
      try {
        const condVal = await runtime.evaluateExpressionInContext(
          handler.conditionAst,
          initialVariables
        );
        if (!condVal) {
          // Filter did not match
          return;
        }
      } catch {
        return;
      }
    }

    // Mark active & record timestamps
    this.activeHandlerIds.add(handler.handlerId);
    this.handlerCooldowns.set(handler.handlerId, now);
    this.invocationTimestamps.push(now);
    if (handler.capability === 'AUTOMATION') {
      this.automationInvocationTimestamps.push(now);
      useAutomationStore.getState().setAutomationState({
        activeType: 'EVENT',
        activeName: handler.scriptName,
        startedAt: now,
      });
    }

    this.currentRuntime = runtime;
    const executionGeneration = this.cancellationGeneration;
    setActiveEventProvenance({
      executionSource: 'EVENT',
      executionId: event.id,
      handlerId: handler.handlerId,
      timestamp: now,
      galaxyId: useSessionStore.getState().activeGalaxyId ?? undefined,
    });

    try {
      const result = await runtime.execute(handler.bodyAst, initialVariables);

      if (executionGeneration !== this.cancellationGeneration) {
        return;
      }

      if (result.mutationCount > 0) {
        eventStore.incrementSessionMutations(result.mutationCount);
      }

      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: result.success ? 'EXECUTED' : 'FAILED',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
    } catch {
      eventStore.recordEventLog({
        id: event.id,
        timestamp: now,
        type: event.type,
        source: event.source,
        handler: handler.scriptName,
        status: 'FAILED',
        contextSummary: JSON.stringify(event.context),
        contextDetails: event.context,
      });
    } finally {
      setActiveEventProvenance(null);
      this.activeHandlerIds.delete(handler.handlerId);
      this.currentRuntime = null;
      if (handler.capability === 'AUTOMATION') {
        if (useAutomationStore.getState().activeType === 'EVENT') {
          useAutomationStore.getState().clearAutomation();
        }
      }
    }
  }

  async simulateEvent(
    scriptName: string | undefined,
    eventName: string,
    customContext: Record<string, unknown>,
    handlersOverride?: ArmedHandler[],
    builtinOverrides?: Partial<Record<string, BuiltinFn>>
  ): Promise<{ success: boolean; output: string[]; notifications: Array<{ severity: string; message: string }> }> {
    const logs: string[] = [];
    const notifications: Array<{ severity: string; message: string }> = [];

    const eventObj = {
      ...customContext,
      id: `sim_${Date.now()}`,
      type: eventName,
      timestamp: Date.now(),
      source: 'CLIENT' as const,
      provenance: { executionSource: 'MANUAL' as const },
    };

    const initialVars: Record<string, any> = {
      event: eventObj,
    };

    // Simulated command executor: logs command but NEVER mutates game state
    const simExecutor = async (cmd: string) => {
      logs.push(`[SIMULATED COMMAND] ${cmd}`);
      return `[SIMULATED] ${cmd} OK`;
    };

    const handlers = (handlersOverride || Object.values(useEventStore.getState().armedHandlers)).filter(
      (h) => h.eventName === eventName && (!scriptName || h.scriptName === scriptName)
    );

    if (handlers.length === 0) {
      return {
        success: false,
        output: [`No armed handler found for event "${eventName}".`],
        notifications: [],
      };
    }

    const createRuntime = (programContext?: import('../scripting/Ast').Program) => new ScriptRuntime({
      commandExecutor: simExecutor,
      logHandler: (entry) => logs.push(`[${entry.severity}] ${entry.text}`),
      commandDelayMs: 10,
      executionSource: 'EVENT',
      isSimulationMode: true,
      builtinOverrides,
      programContext,
      moduleResolver: (moduleName) => {
        const mod = useModuleStore.getState().getModuleByName(moduleName);
        return mod ? Parser.parseSource(mod.source, mod.name) : null;
      },
      notificationHandler: (severity, message) => {
        notifications.push({ severity, message });
        logs.push(`[NOTIFY ${severity.toUpperCase()}] ${message}`);
      },
      customLimits: {
        maxStatements: EVENT_RUNTIME_LIMITS.maxStatements,
        maxLoopIterations: EVENT_RUNTIME_LIMITS.maxLoopIterations,
        maxMutations: EVENT_RUNTIME_LIMITS.maxMutations,
        maxRuntimeMs: 5000,
      },
    });

    let success = true;
    for (const h of handlers) {
      const runtime = createRuntime(h.programAst);
      logs.push(`--- Simulating handler: ${h.scriptName}:${h.eventName} ---`);
      if (h.conditionAst) {
        let cond: any;
        try {
          cond = await runtime.evaluateExpressionInContext(h.conditionAst, {
            ...(h.topLevelVariables || {}),
            ...initialVars,
          });
        } catch (error) {
          success = false;
          logs.push(`Condition evaluation failed: ${error instanceof Error ? error.message : String(error)}`);
          continue;
        }
        if (!cond) {
          logs.push('Condition evaluated to FALSE. Handler skipped.');
          continue;
        }
      }
      const result = await runtime.execute(h.bodyAst, {
        ...(h.topLevelVariables || {}),
        ...initialVars,
      });
      if (!result.success) {
        success = false;
        if (result.error) logs.push(`Execution failed: ${result.error}`);
      }
    }

    return {
      success,
      output: logs,
      notifications,
    };
  }

  private cleanRateLimitTimestamps(now: number): void {
    const oneMinuteAgo = now - 60000;
    this.invocationTimestamps = this.invocationTimestamps.filter((t) => t > oneMinuteAgo);
    this.automationInvocationTimestamps = this.automationInvocationTimestamps.filter(
      (t) => t > oneMinuteAgo
    );
  }
}

export const globalEventDispatcher = new EventDispatcher();
