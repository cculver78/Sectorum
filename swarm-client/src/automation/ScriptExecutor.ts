import { SwarmScript, useScriptStore } from '../state/useScriptStore';
import { useSessionStore } from '../state/useSessionStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { useModuleStore } from '../state/useModuleStore';
import { Parser } from '../scripting/Parser';
import { ScriptValidator } from '../scripting/ScriptValidator';
import { ScriptRuntime } from '../scripting/ScriptRuntime';
import { ExecutionContext, LogEntry, LogSeverity } from '../parser/commandTypes';

export type OutputHandler = (entry: LogEntry) => void;
export type CommandExecutorFn = (commandText: string, context: ExecutionContext) => Promise<string>;

class ScriptExecutorEngine {
  private running = false;
  private activeScriptName: string | null = null;
  private isCancelled = false;
  private cancelReason: string | null = null;
  private activeRuntime: ScriptRuntime | null = null;
  private outputHandler: OutputHandler | null = null;
  private commandExecutor: CommandExecutorFn | null = null;
  private sessionUnsubscribe: (() => void) | null = null;

  constructor() {
    this.initSessionListener();
  }

  private initSessionListener(): void {
    if (typeof useSessionStore !== 'undefined' && useSessionStore.subscribe) {
      this.sessionUnsubscribe = useSessionStore.subscribe((state) => {
        if (this.running && (state.status !== 'authenticated-in-galaxy' || !state.activeGalaxyId || !state.sessionGuid)) {
          this.stop('Session expired, logged out, or galaxy exited.');
        }
      });
    }
  }

  dispose(): void {
    if (this.sessionUnsubscribe) {
      this.sessionUnsubscribe();
      this.sessionUnsubscribe = null;
    }
  }

  setOutputHandler(handler: OutputHandler | null): void {
    this.outputHandler = handler;
  }

  setCommandExecutor(executor: CommandExecutorFn | null): void {
    this.commandExecutor = executor;
  }

  isRunning(): boolean {
    return this.running;
  }

  getActiveScriptName(): string | null {
    return this.activeScriptName;
  }

  getCancelReason(): string | null {
    return this.cancelReason;
  }

  private log(text: string, severity: LogSeverity = 'SCRIPT'): void {
    if (this.outputHandler) {
      this.outputHandler({
        text,
        severity,
        timestamp: new Date().toLocaleTimeString(),
      });
    }
  }

  stop(reason = 'User stopped script.'): boolean {
    if (!this.running) return false;
    this.isCancelled = true;
    this.cancelReason = reason;

    if (this.activeRuntime) {
      this.activeRuntime.stop(reason);
    }
    return true;
  }

  async executeScript(
    scriptInput: SwarmScript | string,
    executorOverride?: CommandExecutorFn
  ): Promise<{ success: boolean; transcript: string; error?: string }> {
    // 1. Concurrency Check
    const automationState = useAutomationStore.getState();
    if (this.running || automationState.activeType !== 'NONE') {
      const typeLabel = automationState.activeType === 'MACRO' ? 'macro' : 'script';
      const error = `A ${typeLabel} is already running. Please stop it before starting another.`;
      return {
        success: false,
        transcript: error,
        error,
      };
    }

    const scriptStore = useScriptStore.getState();
    let script: SwarmScript | undefined;

    if (typeof scriptInput === 'string') {
      script = scriptStore.getScriptByName(scriptInput);
      if (!script) {
        const error = `Unable to run script: Script "${scriptInput}" not found.`;
        return {
          success: false,
          transcript: error,
          error,
        };
      }
    } else {
      script = scriptInput;
    }

    // 2. Pre-flight session check
    const session = useSessionStore.getState();
    if (session.status !== 'authenticated-in-galaxy' || !session.activeGalaxyId || !session.sessionGuid) {
      const error = 'Unable to run script: Not in an active galaxy session.';
      return {
        success: false,
        transcript: error,
        error,
      };
    }

    // 3. Pre-flight parse & validation
    let program;
    try {
      program = Parser.parseSource(script.source, script.name);
    } catch (parseErr) {
      const errMsg = parseErr instanceof Error ? parseErr.message : String(parseErr);
      const transcript = `Unable to run ${script.name.toUpperCase()}.\n\n${errMsg}`;
      this.log(transcript, 'ERROR');
      return {
        success: false,
        transcript,
        error: transcript,
      };
    }

    const validator = new ScriptValidator({
      moduleResolver: (moduleName) => {
        const mod = useModuleStore.getState().getModuleByName(moduleName);
        return mod ? Parser.parseSource(mod.source, mod.name) : null;
      },
    });
    const validation = validator.validate(program);
    if (!validation.valid) {
      const errMsg = validation.error || 'Validation failed.';
      this.log(errMsg, 'ERROR');
      return {
        success: false,
        transcript: errMsg,
        error: errMsg,
      };
    }

    const commandRunner = executorOverride || this.commandExecutor;
    if (!commandRunner) {
      const error = 'No command parser registered for ScriptExecutor.';
      return {
        success: false,
        transcript: error,
        error,
      };
    }

    this.running = true;
    this.activeScriptName = script.name;
    this.isCancelled = false;
    this.cancelReason = null;

    useAutomationStore.getState().setAutomationState({
      activeType: 'SCRIPT',
      activeName: script.name,
      startedAt: Date.now(),
      currentStep: 0,
      totalSteps: program.body.length,
      mutationCount: 0,
    });

    const transcriptLines: string[] = [];
    const recordLog = (text: string, severity: LogSeverity = 'SCRIPT') => {
      transcriptLines.push(text);
      this.log(text, severity);
    };

    const scriptBanner = `[SWARM SCRIPT] ${script.name.toUpperCase()}`;
    recordLog(scriptBanner, 'SCRIPT');

    const delayMs = scriptStore.settings.commandDelayMs || 1000;
    const runtime = new ScriptRuntime({
      commandExecutor: commandRunner,
      logHandler: (entry) => {
        recordLog(entry.text, entry.severity);
      },
      commandDelayMs: delayMs,
      moduleResolver: (moduleName) => {
        const mod = useModuleStore.getState().getModuleByName(moduleName);
        return mod ? Parser.parseSource(mod.source, mod.name) : null;
      },
    });

    this.activeRuntime = runtime;

    try {
      const result = await runtime.execute(program);

      if (this.isCancelled) {
        recordLog(`[SWARM SCRIPT] ${script.name.toUpperCase()} STOPPED`, 'WARNING');
      } else if (result.success) {
        recordLog(`[SWARM SCRIPT] COMPLETE`, 'SCRIPT');
      }

      return {
        success: result.success && !this.isCancelled,
        transcript: transcriptLines.join('\n'),
        error: result.error,
      };
    } finally {
      this.running = false;
      this.activeScriptName = null;
      this.isCancelled = false;
      this.activeRuntime = null;

      useAutomationStore.getState().clearAutomation();
    }
  }
}

export const ScriptExecutor = new ScriptExecutorEngine();
