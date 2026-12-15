import { SwarmMacro, useMacroStore, validateMacroCommands } from '../state/useMacroStore';
import { useSessionStore } from '../state/useSessionStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { ExecutionContext, LogEntry, LogSeverity } from '../parser/commandTypes';

export type OutputHandler = (entry: LogEntry) => void;
export type CommandExecutorFn = (commandText: string, context: ExecutionContext) => Promise<string>;

class MacroExecutorEngine {
  private running = false;
  private activeMacroName: string | null = null;
  private isCancelled = false;
  private cancelReason: string | null = null;
  private delayRejecter: (() => void) | null = null;
  private outputHandler: OutputHandler | null = null;
  private commandExecutor: CommandExecutorFn | null = null;
  private sessionUnsubscribe: (() => void) | null = null;

  constructor() {
    this.initSessionListener();
  }

  private initSessionListener() {
    if (typeof useSessionStore !== 'undefined' && useSessionStore.subscribe) {
      this.sessionUnsubscribe = useSessionStore.subscribe((state) => {
        if (this.running && (state.status !== 'authenticated-in-galaxy' || !state.activeGalaxyId || !state.sessionGuid)) {
          this.stop('Session expired, logged out, or galaxy exited.');
        }
      });
    }
  }

  dispose() {
    if (this.sessionUnsubscribe) {
      this.sessionUnsubscribe();
      this.sessionUnsubscribe = null;
    }
  }

  setOutputHandler(handler: OutputHandler | null) {
    this.outputHandler = handler;
  }

  setCommandExecutor(executor: CommandExecutorFn | null) {
    this.commandExecutor = executor;
  }

  isRunning(): boolean {
    return this.running;
  }

  getActiveMacroName(): string | null {
    return this.activeMacroName;
  }

  getCancelReason(): string | null {
    return this.cancelReason;
  }

  private log(text: string, severity: LogSeverity = 'INFO') {
    if (this.outputHandler) {
      this.outputHandler({
        text,
        severity,
        timestamp: new Date().toLocaleTimeString(),
      });
    }
  }

  private sleep(ms: number): Promise<void> {
    return new Promise((resolve) => {
      let timer: ReturnType<typeof setTimeout> | null = null;
      const onCancel = () => {
        if (timer) clearTimeout(timer);
        this.delayRejecter = null;
        resolve();
      };

      this.delayRejecter = onCancel;
      timer = setTimeout(() => {
        this.delayRejecter = null;
        resolve();
      }, ms);
    });
  }

  stop(reason = 'User stopped macro.'): boolean {
    if (!this.running) return false;
    this.isCancelled = true;
    this.cancelReason = reason;

    if (this.delayRejecter) {
      this.delayRejecter();
    }
    return true;
  }

  async executeMacro(
    macroInput: SwarmMacro | string,
    executorOverride?: CommandExecutorFn
  ): Promise<{ success: boolean; transcript: string; error?: string }> {
    const automationState = useAutomationStore.getState();
    if (this.running || automationState.activeType !== 'NONE') {
      const typeLabel = automationState.activeType === 'SCRIPT' ? 'script' : 'macro';
      return {
        success: false,
        transcript: '',
        error: `A ${typeLabel} is already running. Please stop it before starting another.`,
      };
    }

    const macroStore = useMacroStore.getState();
    let macro: SwarmMacro | undefined;

    if (typeof macroInput === 'string') {
      macro = macroStore.getMacroByName(macroInput);
      if (!macro) {
        return {
          success: false,
          transcript: '',
          error: `Unable to run macro: Macro "${macroInput}" not found.`,
        };
      }
    } else {
      macro = macroInput;
    }

    // Pre-flight session check
    const session = useSessionStore.getState();
    if (session.status !== 'authenticated-in-galaxy' || !session.activeGalaxyId || !session.sessionGuid) {
      return {
        success: false,
        transcript: '',
        error: 'Unable to run macro: Not in an active galaxy session.',
      };
    }

    // Pre-flight macro validation
    const validation = validateMacroCommands(macro.commands);
    if (!validation.valid) {
      const errHeader = `Unable to run ${macro.name.toUpperCase()}.\n\n`;
      const errLine = validation.errorLine ? `Line ${validation.errorLine}:\n` : '';
      const errMsg = `${errHeader}${errLine}${validation.error}`;
      this.log(errMsg, 'ERROR');
      return {
        success: false,
        transcript: errMsg,
        error: errMsg,
      };
    }

    const commandsToRun = validation.normalizedCommands;
    const commandRunner = executorOverride || this.commandExecutor;
    if (!commandRunner) {
      return {
        success: false,
        transcript: '',
        error: 'No command parser registered for MacroExecutor.',
      };
    }

    this.running = true;
    this.activeMacroName = macro.name;
    this.isCancelled = false;
    this.cancelReason = null;

    macroStore.setExecutionState({
      isRunning: true,
      activeMacroName: macro.name,
      currentStep: 0,
      totalSteps: commandsToRun.length,
    });

    useAutomationStore.getState().setAutomationState({
      activeType: 'MACRO',
      activeName: macro.name,
      startedAt: Date.now(),
      currentStep: 0,
      totalSteps: commandsToRun.length,
      mutationCount: 0,
    });

    const transcriptLines: string[] = [];
    const recordLog = (text: string, severity: LogSeverity = 'INFO') => {
      transcriptLines.push(text);
      this.log(text, severity);
    };

    const macroBanner = `[SWARM MACRO] ${macro.name.toUpperCase()}`;
    recordLog(macroBanner, 'MACRO');

    let completedAll = true;
    const settings = macroStore.settings;
    const delayMs = Math.min(5000, Math.max(500, settings.commandDelayMs || 1000));

    try {
      for (let i = 0; i < commandsToRun.length; i++) {
        if (this.isCancelled) {
          completedAll = false;
          break;
        }

        const currentSession = useSessionStore.getState();
        if (currentSession.status !== 'authenticated-in-galaxy' || !currentSession.activeGalaxyId) {
          recordLog(`[SWARM MACRO] ${macro.name.toUpperCase()} HALTED: Session or galaxy state lost.`, 'ERROR');
          completedAll = false;
          break;
        }

        macroStore.setExecutionState({
          isRunning: true,
          activeMacroName: macro.name,
          currentStep: i + 1,
          totalSteps: commandsToRun.length,
        });

        useAutomationStore.getState().setAutomationState({
          currentStep: i + 1,
        });

        const commandText = commandsToRun[i];
        recordLog(`[${i + 1}/${commandsToRun.length}] ${commandText}`, 'MACRO');

        // Execute command through standard parser tagged as MACRO execution source
        const resultText = await commandRunner(commandText, {
          source: 'MACRO',
          client: 'SWARM',
        });

        // Check if command execution failed
        const trimmedRes = resultText.trim();
        const isError =
          trimmedRes.startsWith('ERROR:') ||
          trimmedRes.startsWith('COMMAND FAILED:') ||
          trimmedRes.includes(' failed:') ||
          trimmedRes.startsWith('UNKNOWN COMMAND:') ||
          trimmedRes.startsWith('MACRO HALTED') ||
          trimmedRes.startsWith('Unable to run');

        if (trimmedRes) {
          recordLog(trimmedRes, isError ? 'ERROR' : 'INFO');
        }

        if (isError) {
          recordLog('FAILED: Command execution failed.', 'ERROR');
          recordLog('MACRO HALTED.', 'ERROR');
          completedAll = false;
          break;
        }

        recordLog('SUCCESS', 'SUCCESS');

        if (this.isCancelled) {
          completedAll = false;
          break;
        }

        // Delay between commands (do not delay after last command)
        if (i < commandsToRun.length - 1) {
          await this.sleep(delayMs);
          if (this.isCancelled) {
            completedAll = false;
            break;
          }
        }
      }

      if (this.isCancelled) {
        recordLog(`[SWARM MACRO] ${macro.name.toUpperCase()} STOPPED`, 'WARNING');
      } else if (completedAll) {
        recordLog(`[SWARM MACRO] ${macro.name.toUpperCase()} COMPLETE`, 'MACRO');
      }
    } finally {
      this.running = false;
      this.activeMacroName = null;
      this.isCancelled = false;
      this.delayRejecter = null;

      macroStore.setExecutionState({
        isRunning: false,
        activeMacroName: null,
        currentStep: 0,
        totalSteps: 0,
      });

      useAutomationStore.getState().clearAutomation();
    }

    return {
      success: completedAll && !this.isCancelled,
      transcript: transcriptLines.join('\n'),
    };
  }
}

export const MacroExecutor = new MacroExecutorEngine();
