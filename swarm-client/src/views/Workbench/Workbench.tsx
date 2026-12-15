import { useState, useEffect, useMemo, useRef } from 'react';
import { DialogWindow } from '../../components/DialogWindow';
import { extractScriptHandlers, useScriptStore } from '../../state/useScriptStore';
import { useModuleStore } from '../../state/useModuleStore';
import { useAutomationStore } from '../../state/useAutomationStore';
import { useSessionStore } from '../../state/useSessionStore';
import { useHistoryStore } from '../../state/useHistoryStore';
import { useTraceStore } from '../../state/useTraceStore';
import { useDebuggerStore } from '../../state/useDebuggerStore';
import { useWorkbenchStore, WorkbenchTarget } from '../../state/useWorkbenchStore';
import { Parser } from '../../scripting/Parser';
import { ScriptValidator, ScriptValidationResult } from '../../scripting/ScriptValidator';
import { ScriptRuntime } from '../../scripting/ScriptRuntime';
import { BuiltinFn } from '../../scripting/Builtins';
import { ScriptValue } from '../../scripting/Ast';
import { globalEventDispatcher } from '../../events/EventDispatcher';
import { CommandParser } from '../../parser/CommandParser';
import { ScriptDiagnostic } from '../../scripting/Diagnostics';
import { LogEntry } from '../../parser/commandTypes';

import { Editor } from './Editor';
import { FileNavigator } from './FileNavigator';
import { VariablesInspector } from './VariablesInspector';
import { CallStackPane } from './CallStackPane';
import { ExecutionTracePane } from './ExecutionTracePane';
import { DiagnosticsPane } from './DiagnosticsPane';
import { EventContextPane } from './EventContextPane';
import { VersionHistoryDialog } from './VersionHistoryDialog';
import { DevReferenceDialog } from './DevReferenceDialog';
import { TemplatesDialog } from './TemplatesDialog';
import { TestHarnessDialog, TestFixtureData } from './TestHarnessDialog';

interface WorkbenchProps {
  onClose: () => void;
  initialTargetId?: string;
  initialTargetType?: 'script' | 'module';
  onOpenPackages?: () => void;
}

export function Workbench({
  onClose,
  initialTargetId,
  initialTargetType = 'script',
  onOpenPackages,
}: WorkbenchProps) {
  const scripts = useScriptStore((state) => state.scripts);
  const saveScript = useScriptStore((state) => state.saveScript);
  const deleteScript = useScriptStore((state) => state.deleteScript);
  const saveAsLocalCopyScript = useScriptStore((state) => state.saveAsLocalCopy);

  const modules = useModuleStore((state) => state.modules);
  const saveModule = useModuleStore((state) => state.saveModule);
  const deleteModule = useModuleStore((state) => state.deleteModule);
  const getModuleByName = useModuleStore((state) => state.getModuleByName);
  const saveAsLocalCopyModule = useModuleStore((state) => state.saveAsLocalCopy);

  const createSnapshot = useHistoryStore((state) => state.createSnapshot);
  const addTrace = useTraceStore((state) => state.addTrace);

  // Debugger store
  const debuggerStatus = useDebuggerStore((state) => state.status);
  const activeLine = useDebuggerStore((state) => state.activeLine);
  const activeSource = useDebuggerStore((state) => state.activeSource);
  const callStack = useDebuggerStore((state) => state.callStack);
  const debugVariables = useDebuggerStore((state) => state.variables);
  const onBeforeStatementHook = useDebuggerStore((state) => state.onBeforeStatementHook);
  const resumeDebug = useDebuggerStore((state) => state.resume);
  const stepInto = useDebuggerStore((state) => state.stepInto);
  const stepOver = useDebuggerStore((state) => state.stepOver);
  const stepOut = useDebuggerStore((state) => state.stepOut);
  const stopDebugging = useDebuggerStore((state) => state.stopDebugging);
  const clearBreakpoints = useDebuggerStore((state) => state.clearBreakpoints);

  // Workbench UI state
  const activeTarget = useWorkbenchStore((state) => state.activeTarget);
  const bottomTab = useWorkbenchStore((state) => state.bottomTab);
  const isSimulationMode = useWorkbenchStore((state) => state.isSimulationMode);
  const activeDialog = useWorkbenchStore((state) => state.activeDialog);
  const setActiveTarget = useWorkbenchStore((state) => state.setActiveTarget);
  const updateSource = useWorkbenchStore((state) => state.updateSource);
  const setBottomTab = useWorkbenchStore((state) => state.setBottomTab);
  const setSimulationMode = useWorkbenchStore((state) => state.setSimulationMode);
  const setActiveDialog = useWorkbenchStore((state) => state.setActiveDialog);

  // Local state
  const [outputLogs, setOutputLogs] = useState<LogEntry[]>([]);
  const [isRunning, setIsRunning] = useState(false);
  const [statusMessage, setStatusMessage] = useState('Ready');
  const [simulatedFixture, setSimulatedFixture] = useState<TestFixtureData | null>(null);

  const activeRuntimeRef = useRef<ScriptRuntime | null>(null);
  const ownsAutomationRef = useRef(false);

  const fixtureBuiltins = (fixture?: TestFixtureData): Partial<Record<string, BuiltinFn>> | undefined => {
    if (!fixture) return undefined;
    return {
      turns: () => fixture.turns,
      credits: () => fixture.credits,
      bankCredits: () => fixture.credits,
      cash: () => fixture.cash,
      shipCash: () => fixture.cash,
      sectorNumber: () => fixture.sector,
      cargo: (commodity?: ScriptValue) => commodity === 'fuel' ? fixture.fuel : 0,
      freeHolds: () => fixture.freeHolds,
      totalHolds: () => fixture.freeHolds + fixture.fuel,
    };
  };

  const handleClose = () => {
    activeRuntimeRef.current?.stop('Workbench closed.');
    stopDebugging();
    if (ownsAutomationRef.current) {
      useAutomationStore.getState().registerExecutionCanceller(null);
      if (useAutomationStore.getState().activeType === 'SCRIPT') {
        useAutomationStore.getState().clearAutomation();
      }
      ownsAutomationRef.current = false;
    }
    onClose();
  };

  useEffect(() => {
    const unsubscribe = useSessionStore.subscribe((state) => {
      if (ownsAutomationRef.current && state.status !== 'authenticated-in-galaxy') {
        activeRuntimeRef.current?.stop('Session expired, logged out, or galaxy exited.');
      }
    });
    return () => {
      unsubscribe();
      activeRuntimeRef.current?.stop('Workbench closed.');
      if (ownsAutomationRef.current) {
        useAutomationStore.getState().registerExecutionCanceller(null);
        if (useAutomationStore.getState().activeType === 'SCRIPT') {
          useAutomationStore.getState().clearAutomation();
        }
      }
    };
  }, []);

  // Initialize active target on mount
  useEffect(() => {
    if (activeTarget) return;

    if (initialTargetId) {
      if (initialTargetType === 'module') {
        const mod = modules.find((m) => m.id === initialTargetId);
        if (mod) {
          setActiveTarget({
            type: 'module',
            id: mod.id,
            name: mod.name,
            source: mod.source,
            description: mod.description,
            origin: mod.origin,
          });
          return;
        }
      } else {
        const sc = scripts.find((s) => s.id === initialTargetId);
        if (sc) {
          setActiveTarget({
            type: 'script',
            id: sc.id,
            name: sc.name,
            source: sc.source,
            description: sc.description,
            origin: sc.origin,
          });
          return;
        }
      }
    }

    // Default to first script or create a starter script
    if (scripts.length > 0) {
      const first = scripts[0];
      setActiveTarget({
        type: 'script',
        id: first.id,
        name: first.name,
        source: first.source,
        description: first.description,
        origin: first.origin,
      });
    } else {
      setActiveTarget({
        type: 'script',
        id: 'new_script',
        name: 'untitled',
        source: '# S.W.A.R.M. Routine\n\nlet s = sector()\nprint "Current sector: " + s\n',
      });
    }
  }, [initialTargetId, initialTargetType, scripts, modules, activeTarget, setActiveTarget]);

  const diagnostics = useMemo<ScriptDiagnostic[]>(() => {
    if (!activeTarget) return [];

    try {
      const program = Parser.parseSource(activeTarget.source, activeTarget.name);
      const result: ScriptValidationResult = ScriptValidator.validate(program, {
        sourceName: activeTarget.name,
        isModule: activeTarget.type === 'module',
        moduleResolver: (name) => {
          const mod = getModuleByName(name);
          return mod ? Parser.parseSource(mod.source, mod.name) : null;
        },
      });
      return result.diagnostics || [];
    } catch (error: any) {
      if (error && typeof error.line === 'number') {
        return [{
          severity: 'error',
          code: 'SYNTAX_ERROR',
          message: error.message || 'Syntax Error',
          line: error.line,
          column: error.column || 1,
        }];
      }
      return [{
        severity: 'error',
        code: 'PARSE_ERROR',
        message: String(error),
        line: 1,
        column: 1,
      }];
    }
  }, [activeTarget, getModuleByName]);

  const appendLog = (entry: LogEntry) => {
    setOutputLogs((prev) => [...prev, entry]);
  };

  const handleSave = (): boolean => {
    if (!activeTarget) return false;

    if (activeTarget.type === 'script') {
      const res = saveScript(activeTarget.name, activeTarget.source, activeTarget.description, activeTarget.id);
      if (res.success) {
        createSnapshot(res.id || activeTarget.id, activeTarget.name, 'script', activeTarget.source);
        const savedScript = useScriptStore.getState().scripts.find((script) => script.id === (res.id || activeTarget.id));
        setActiveTarget({ ...activeTarget, id: res.id || activeTarget.id, isDirty: false, origin: savedScript?.origin });
        setStatusMessage(`Saved script "${activeTarget.name}".`);
        return true;
      } else {
        setStatusMessage(`Save error: ${res.error}`);
      }
    } else {
      const res = saveModule(activeTarget.name, activeTarget.source, activeTarget.description, activeTarget.id);
      if (res.success) {
        createSnapshot(res.id || activeTarget.id, activeTarget.name, 'module', activeTarget.source);
        const savedModule = useModuleStore.getState().modules.find((module) => module.id === (res.id || activeTarget.id));
        setActiveTarget({ ...activeTarget, id: res.id || activeTarget.id, isDirty: false, origin: savedModule?.origin });
        setStatusMessage(`Saved module "${activeTarget.name}".`);
        return true;
      } else {
        setStatusMessage(`Save error: ${res.error}`);
      }
    }
    return false;
  };

  const handleRun = async (debug = false, customFixture?: TestFixtureData) => {
    if (!activeTarget) return;
    if (isRunning) return;

    const liveExecution = !isSimulationMode && !customFixture;
    if (liveExecution) {
      const session = useSessionStore.getState();
      if (session.status !== 'authenticated-in-galaxy' || !session.activeGalaxyId || !session.sessionGuid) {
        setStatusMessage('A live script requires an active galaxy session.');
        appendLog({ text: 'Execution refused: no authenticated galaxy session.', severity: 'ERROR', timestamp: new Date().toLocaleTimeString() });
        return;
      }
      const automation = useAutomationStore.getState();
      if (automation.activeType !== 'NONE') {
        setStatusMessage(`Cannot run while ${automation.activeType.toLowerCase()} automation is active.`);
        appendLog({ text: 'Execution refused: another automation is already running.', severity: 'ERROR', timestamp: new Date().toLocaleTimeString() });
        return;
      }
    }

    // Auto-save on run
    if (!handleSave()) return;

    if (liveExecution) {
      const startedAt = Date.now();
      useAutomationStore.getState().setAutomationState({
        activeType: 'SCRIPT',
        activeName: activeTarget.name,
        startedAt,
        currentStep: 0,
        totalSteps: 0,
        mutationCount: 0,
      });
      useAutomationStore.getState().registerExecutionCanceller((reason) => {
        activeRuntimeRef.current?.stop(reason || 'Script cancelled.');
      });
      ownsAutomationRef.current = true;
    }

    setIsRunning(true);
    setBottomTab('output');
    const simulationRun = isSimulationMode || Boolean(customFixture);
    setStatusMessage(debug ? 'Debugging active...' : simulationRun ? 'Simulation running...' : 'Script executing...');

    appendLog({
      text: `--- STARTING ${activeTarget.type.toUpperCase()}: ${activeTarget.name} ${debug ? '[DEBUG]' : simulationRun ? '[SIMULATION]' : ''} ---`,
      severity: 'SCRIPT',
      timestamp: new Date().toLocaleTimeString(),
    });

    try {
      const program = Parser.parseSource(activeTarget.source, activeTarget.name);

      // Validate before running
      const valResult = ScriptValidator.validate(program, {
        sourceName: activeTarget.name,
        isModule: activeTarget.type === 'module',
        moduleResolver: (name) => {
          const mod = getModuleByName(name);
          return mod ? Parser.parseSource(mod.source, mod.name) : null;
        },
      });

      if (!valResult.valid) {
        appendLog({
          text: valResult.error || 'Pre-flight validation failed.',
          severity: 'ERROR',
          timestamp: new Date().toLocaleTimeString(),
        });
        setIsRunning(false);
        setStatusMessage('Validation error.');
        return;
      }

      const builtinOverrides = fixtureBuiltins(customFixture);

      if (customFixture && valResult.isEventScript) {
        const extracted = extractScriptHandlers(activeTarget.name, activeTarget.source);
        if (extracted.error || extracted.handlers.length === 0) {
          throw new Error(extracted.error || 'No event handlers were found in this script.');
        }
        const simulation = await globalEventDispatcher.simulateEvent(
          activeTarget.name,
          customFixture.eventName,
          {
            sector: customFixture.sector,
            attacker: customFixture.attacker,
            ship: { name: customFixture.attacker, isHostile: true },
            message: { sender: customFixture.attacker },
            commodity: 'fuel',
            previous: customFixture.fuel,
            current: customFixture.fuel,
          },
          extracted.handlers,
          builtinOverrides,
        );
        for (const line of simulation.output) {
          appendLog({ text: line, severity: 'SCRIPT_OUTPUT', timestamp: new Date().toLocaleTimeString() });
        }
        appendLog({
          text: `--- EXECUTION COMPLETE: ${simulation.success ? 'SUCCESS' : 'HALTED'} (simulation) ---`,
          severity: simulation.success ? 'SUCCESS' : 'ERROR',
          timestamp: new Date().toLocaleTimeString(),
        });
        setStatusMessage(simulation.success ? 'Event simulation finished.' : 'Event simulation halted.');
        return;
      }

      if (debug) {
        useDebuggerStore.setState({ status: 'RUNNING' });
      }

      const runtime = new ScriptRuntime({
        commandExecutor: (cmd, ctx) => CommandParser.execute(cmd, ctx),
        logHandler: (entry) => appendLog(entry),
        isSimulationMode: isSimulationMode || Boolean(customFixture),
        commandDelayMs: 250,
        moduleResolver: (name) => {
          const mod = getModuleByName(name);
          return mod ? Parser.parseSource(mod.source, mod.name) : null;
        },
        builtinOverrides,
        onBeforeStatement: debug ? onBeforeStatementHook : undefined,
        onTrace: (entry) => addTrace(entry),
      });

      activeRuntimeRef.current = runtime;

      const result = await runtime.execute(program);

      appendLog({
        text: `--- EXECUTION COMPLETE: ${result.success ? 'SUCCESS' : 'HALTED'} (${result.mutationCount} mutations) ---`,
        severity: result.success ? 'SUCCESS' : 'ERROR',
        timestamp: new Date().toLocaleTimeString(),
      });
      setStatusMessage(result.success ? 'Execution finished.' : 'Execution halted.');
    } catch (e: any) {
      appendLog({
        text: `RUNTIME ERROR: ${e instanceof Error ? e.message : String(e)}`,
        severity: 'ERROR',
        timestamp: new Date().toLocaleTimeString(),
      });
      setStatusMessage('Runtime error.');
    } finally {
      setIsRunning(false);
      activeRuntimeRef.current = null;
      if (ownsAutomationRef.current) {
        useAutomationStore.getState().registerExecutionCanceller(null);
        if (useAutomationStore.getState().activeType === 'SCRIPT') {
          useAutomationStore.getState().clearAutomation();
        }
        ownsAutomationRef.current = false;
      }
      if (debug) {
        stopDebugging();
      }
    }
  };

  const handleStop = () => {
    if (activeRuntimeRef.current) {
      activeRuntimeRef.current.stop('Stopped by commander.');
    }
    stopDebugging();
    setStatusMessage('Execution stopped.');
  };

  const handleNewScript = () => {
    const name = `script_${scripts.length + 1}`;
    const newTarget: WorkbenchTarget = {
      type: 'script',
      id: `script_${Date.now()}`,
      name,
      source: `# ${name}.swarm\n\nlet s = sector()\nprint "Sector: " + s\n`,
      description: '',
      isDirty: true,
    };
    setActiveTarget(newTarget);
    setStatusMessage(`Created new script "${name}".`);
  };

  const handleNewModule = () => {
    const name = `module_${modules.length + 1}`;
    const newTarget: WorkbenchTarget = {
      type: 'module',
      id: `module_${Date.now()}`,
      name,
      source: `# ${name} module\n\nfunction calculateExample(x, y) {\n  return x + y\n}\n`,
      description: '',
      isDirty: true,
    };
    setActiveTarget(newTarget);
    setStatusMessage(`Created new module "${name}".`);
  };

  const handleDeleteTarget = (target: WorkbenchTarget) => {
    if (confirm(`Are you sure you want to delete ${target.type} "${target.name}"?`)) {
      if (target.type === 'script') {
        deleteScript(target.id);
      } else {
        deleteModule(target.id);
      }
      setActiveTarget(null);
      setStatusMessage(`Deleted ${target.type} "${target.name}".`);
    }
  };

  const handleDuplicateTarget = (target: WorkbenchTarget) => {
    if (target.origin?.type === 'PACKAGE' || target.origin?.type === 'BUILT_IN') {
      const newName = `${target.name}_fork`;
      let res;
      if (target.type === 'script') {
        res = saveAsLocalCopyScript(target.id, newName);
      } else {
        res = saveAsLocalCopyModule(target.id, newName);
      }

      if (res.success) {
        setStatusMessage(`Saved local copy "${newName}".`);
        if ('script' in res && res.script) {
          setActiveTarget({
            type: 'script',
            id: res.script.id,
            name: res.script.name,
            source: res.script.source,
            description: res.script.description,
            origin: res.script.origin,
          });
        } else if ('id' in res && res.id) {
          const mod = useModuleStore.getState().modules.find(m => m.id === res.id);
          if (mod) {
            setActiveTarget({
              type: 'module',
              id: mod.id,
              name: mod.name,
              source: mod.source,
              description: mod.description,
              origin: mod.origin,
            });
          }
        }
      } else {
        setStatusMessage(`Error saving local copy: ${res.error}`);
      }
      return;
    }

    const copyName = `${target.name}_copy`;
    const copyTarget: WorkbenchTarget = {
      type: target.type,
      id: `${target.type}_${Date.now()}`,
      name: copyName,
      source: target.source,
      description: target.description ? `${target.description} (Copy)` : '',
      isDirty: true,
    };
    setActiveTarget(copyTarget);
    setStatusMessage(`Duplicated as "${copyName}".`);
  };

  const handleSaveAsLocalCopy = () => {
    if (!activeTarget) return;
    const newName = `${activeTarget.name}_fork`;
    let res;
    if (activeTarget.type === 'script') {
      res = saveAsLocalCopyScript(activeTarget.id, newName);
    } else {
      res = saveAsLocalCopyModule(activeTarget.id, newName);
    }

    if (res.success) {
      setStatusMessage(`Saved local copy "${newName}".`);
      // Update FileNavigator by selecting it if it exists
      if ('script' in res && res.script) {
        setActiveTarget({
          type: 'script',
          id: res.script.id,
          name: res.script.name,
          source: res.script.source,
          description: res.script.description,
          origin: res.script.origin,
        });
      } else if ('id' in res && res.id) {
        const mod = useModuleStore.getState().modules.find(m => m.id === res.id);
        if (mod) {
          setActiveTarget({
            type: 'module',
            id: mod.id,
            name: mod.name,
            source: mod.source,
            description: mod.description,
            origin: mod.origin,
          });
        }
      }
    } else {
      setStatusMessage(`Error saving local copy: ${res.error}`);
    }
  };

  const handleRevertToBaseline = () => {
    if (!activeTarget || !activeTarget.origin || activeTarget.origin.baselineSource === undefined) return;
    if (activeTarget.source === activeTarget.origin.baselineSource) {
      setStatusMessage('Already matches baseline.');
      return;
    }
    if (confirm('Revert to package baseline? This will lose current modifications.')) {
      updateSource(activeTarget.origin.baselineSource);
      setStatusMessage('Reverted to package baseline. Remember to save.');
    }
  };

  let titleSuffix = activeTarget?.name || 'No Target';
  if (activeTarget?.origin && activeTarget.origin.type === 'PACKAGE') {
    titleSuffix = `Package: ${activeTarget.origin.packageName} @ ${activeTarget.origin.packageVersion} — ${titleSuffix}`;
  }
  if (activeTarget?.isDirty) titleSuffix += ' *';
  if (activeTarget?.origin?.isModified) titleSuffix += ' [MODIFIED]';

  return (
    <DialogWindow
      title={`S.W.A.R.M. Workbench / Developer Studio — [${titleSuffix}]`}
      onClose={handleClose}
      initialWidth={980}
      initialHeight={660}
      minWidth={640}
      minHeight={420}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '2px', backgroundColor: 'var(--win-surface, #c0c0c0)' }}>
        {/* Top Menu Bar */}
        <div
          style={{
            display: 'flex',
            gap: '8px',
            backgroundColor: '#ffffff',
            border: '1px solid #808080',
            padding: '2px 6px',
            fontSize: '11px',
            fontFamily: '"MS Sans Serif", sans-serif',
            userSelect: 'none',
          }}
        >
          <span style={{ cursor: 'pointer', fontWeight: 'bold' }} onClick={handleSave}>
            <u>F</u>ile (Save)
          </span>
          <span style={{ cursor: 'pointer' }} onClick={() => handleRun(false)}>
            <u>R</u>un
          </span>
          <span style={{ cursor: 'pointer' }} onClick={() => handleRun(true)}>
            <u>D</u>ebug
          </span>
          <span style={{ cursor: 'pointer' }} onClick={() => setActiveDialog('templates')}>
            <u>T</u>emplates...
          </span>
          <span style={{ cursor: 'pointer' }} onClick={() => setActiveDialog('history')}>
            <u>H</u>istory...
          </span>
          <span style={{ cursor: 'pointer' }} onClick={() => setActiveDialog('testHarness')}>
            <u>S</u>imulation...
          </span>
          <span style={{ cursor: 'pointer' }} onClick={() => setActiveDialog('reference')}>
            <u>R</u>eference...
          </span>
          {onOpenPackages && (
            <span style={{ cursor: 'pointer' }} onClick={onOpenPackages}>
              <u>P</u>ackages...
            </span>
          )}
        </div>

        {/* Action Toolbar */}
        <div
          style={{
            display: 'flex',
            gap: '4px',
            alignItems: 'center',
            padding: '2px 4px',
            borderBottom: '2px solid #808080',
            backgroundColor: 'var(--win-surface, #c0c0c0)',
          }}
        >
          <button type="button" className="win31-button" onClick={handleSave} title="Save File (Ctrl+S)" style={{ padding: '2px 6px', fontSize: '11px' }}>
            💾 Save
          </button>
          <div style={{ width: '1px', height: '18px', backgroundColor: '#808080', margin: '0 2px' }} />

          <button
            type="button"
            className="win31-button"
            onClick={() => handleRun(false)}
            disabled={isRunning}
            title="Run Script without Debugger"
            style={{ padding: '2px 6px', fontSize: '11px', fontWeight: 'bold', color: '#006600' }}
          >
            ▶ Run
          </button>

          <button
            type="button"
            className="win31-button"
            onClick={() => handleRun(true)}
            disabled={isRunning && debuggerStatus === 'RUNNING'}
            title="Start Debugging with Breakpoints"
            style={{ padding: '2px 6px', fontSize: '11px', color: '#000080' }}
          >
            🐛 Debug
          </button>

          {debuggerStatus === 'PAUSED' && (
            <>
              <button type="button" className="win31-button" onClick={resumeDebug} title="Resume / Continue" style={{ padding: '2px 6px', fontSize: '11px' }}>
                ⏯ Continue
              </button>
              <button type="button" className="win31-button" onClick={stepOver} title="Step Over statement" style={{ padding: '2px 6px', fontSize: '11px' }}>
                ↷ Step Over
              </button>
              <button type="button" className="win31-button" onClick={stepInto} title="Step Into function call" style={{ padding: '2px 6px', fontSize: '11px' }}>
                ⇊ Step Into
              </button>
              <button type="button" className="win31-button" onClick={stepOut} title="Step Out of function" style={{ padding: '2px 6px', fontSize: '11px' }}>
                ⇈ Step Out
              </button>
            </>
          )}

          {isRunning && (
            <button type="button" className="win31-button" onClick={handleStop} title="Stop execution" style={{ padding: '2px 6px', fontSize: '11px', color: '#990000' }}>
              ⏹ Stop
            </button>
          )}

          <div style={{ width: '1px', height: '18px', backgroundColor: '#808080', margin: '0 2px' }} />

          <button
            type="button"
            className={`win31-button ${isSimulationMode ? 'active' : ''}`}
            onClick={() => setSimulationMode(!isSimulationMode)}
            title="Toggle Simulation Mode (stubs mutations)"
            style={{
              padding: '2px 6px',
              fontSize: '11px',
              backgroundColor: isSimulationMode ? '#ffe680' : undefined,
            }}
          >
            🧪 Sim Mode: {isSimulationMode ? 'ON' : 'OFF'}
          </button>

          <button type="button" className="win31-button" onClick={() => clearBreakpoints()} title="Clear all breakpoints" style={{ padding: '2px 6px', fontSize: '11px' }}>
            Clear BP
          </button>
          <button type="button" className="win31-button" onClick={() => setActiveDialog('templates')} title="Starter Templates" style={{ padding: '2px 6px', fontSize: '11px' }}>
            Templates
          </button>
          <button type="button" className="win31-button" onClick={() => setActiveDialog('history')} title="Version History & Diff" style={{ padding: '2px 6px', fontSize: '11px' }}>
            History
          </button>
          <button type="button" className="win31-button" onClick={() => setActiveDialog('reference')} title="Reference Manual" style={{ padding: '2px 6px', fontSize: '11px' }}>
            ❓ Ref
          </button>

          {activeTarget?.origin && (activeTarget.origin.type === 'PACKAGE' || activeTarget.origin.type === 'BUILT_IN') && (
            <>
              <div style={{ width: '1px', height: '18px', backgroundColor: '#808080', margin: '0 2px' }} />
              <button
                type="button"
                className="win31-button"
                onClick={handleSaveAsLocalCopy}
                title="Save as Local Copy (Fork)"
                style={{ padding: '2px 6px', fontSize: '11px', color: '#660066', fontWeight: 'bold' }}
              >
                Save as Local Copy
              </button>
              <button
                type="button"
                className="win31-button"
                onClick={handleRevertToBaseline}
                title="Revert to original package baseline"
                style={{ padding: '2px 6px', fontSize: '11px' }}
              >
                Revert to Baseline
              </button>
            </>
          )}
        </div>

        {/* Main Split Body */}
        <div style={{ flex: 1, display: 'flex', gap: '4px', overflow: 'hidden' }}>
          {/* Left Sidebar: File Navigator */}
          <FileNavigator
            activeTarget={activeTarget}
            onSelectTarget={(t) => {
              setActiveTarget(t);
              setStatusMessage(`Opened ${t.type} "${t.name}".`);
            }}
            onNewScript={handleNewScript}
            onNewModule={handleNewModule}
            onDeleteTarget={handleDeleteTarget}
            onDuplicateTarget={handleDuplicateTarget}
          />

          {/* Right Pane: Code Editor + Tabbed Inspection Suite */}
          <div style={{ flex: 1, display: 'flex', flexDirection: 'column', gap: '4px', overflow: 'hidden' }}>
            {/* Top Editor Area */}
            <div style={{ flex: 6, minHeight: '160px', overflow: 'hidden' }}>
              {activeTarget ? (
                <Editor
                  source={activeTarget.source}
                  sourceName={activeTarget.name}
                  onChange={(val) => updateSource(val)}
                  onSave={handleSave}
                  activeLine={activeSource === activeTarget.name ? activeLine : null}
                  extraCompletions={modules.map((m) => m.name)}
                />
              ) : (
                <div style={{ height: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', backgroundColor: '#000000', color: '#888888' }}>
                  No active file selected. Choose a script or module from the navigator.
                </div>
              )}
            </div>

            {/* Bottom Tabbed Inspection Suite */}
            <div
              style={{
                flex: 4,
                minHeight: '140px',
                display: 'flex',
                flexDirection: 'column',
                backgroundColor: '#ffffff',
                border: '2px solid #808080',
                overflow: 'hidden',
              }}
            >
              {/* Tabs Bar */}
              <div
                style={{
                  display: 'flex',
                  gap: '2px',
                  backgroundColor: '#dcdcdc',
                  borderBottom: '1px solid #808080',
                  padding: '2px 4px',
                  fontSize: '11px',
                }}
              >
                <button
                  type="button"
                  className={`win31-button ${bottomTab === 'output' ? 'active' : ''}`}
                  onClick={() => setBottomTab('output')}
                  style={{ padding: '2px 6px', fontWeight: bottomTab === 'output' ? 'bold' : 'normal' }}
                >
                  Output ({outputLogs.length})
                </button>
                <button
                  type="button"
                  className={`win31-button ${bottomTab === 'variables' ? 'active' : ''}`}
                  onClick={() => setBottomTab('variables')}
                  style={{ padding: '2px 6px', fontWeight: bottomTab === 'variables' ? 'bold' : 'normal' }}
                >
                  Variables ({Object.keys(debugVariables).length})
                </button>
                <button
                  type="button"
                  className={`win31-button ${bottomTab === 'callstack' ? 'active' : ''}`}
                  onClick={() => setBottomTab('callstack')}
                  style={{ padding: '2px 6px', fontWeight: bottomTab === 'callstack' ? 'bold' : 'normal' }}
                >
                  Call Stack ({callStack.length})
                </button>
                <button
                  type="button"
                  className={`win31-button ${bottomTab === 'trace' ? 'active' : ''}`}
                  onClick={() => setBottomTab('trace')}
                  style={{ padding: '2px 6px', fontWeight: bottomTab === 'trace' ? 'bold' : 'normal' }}
                >
                  Execution Trace
                </button>
                <button
                  type="button"
                  className={`win31-button ${bottomTab === 'diagnostics' ? 'active' : ''}`}
                  onClick={() => setBottomTab('diagnostics')}
                  style={{
                    padding: '2px 6px',
                    fontWeight: bottomTab === 'diagnostics' ? 'bold' : 'normal',
                    color: diagnostics.some((d) => d.severity === 'error') ? '#cc0000' : undefined,
                  }}
                >
                  Diagnostics ({diagnostics.length})
                </button>
                <button
                  type="button"
                  className={`win31-button ${bottomTab === 'eventContext' ? 'active' : ''}`}
                  onClick={() => setBottomTab('eventContext')}
                  style={{ padding: '2px 6px', fontWeight: bottomTab === 'eventContext' ? 'bold' : 'normal' }}
                >
                  Event Policy
                </button>
              </div>

              {/* Tab Content Panes */}
              <div style={{ flex: 1, overflow: 'hidden' }}>
                {bottomTab === 'output' && (
                  <div
                    style={{
                      height: '100%',
                      backgroundColor: '#000000',
                      color: '#00ff66',
                      fontFamily: '"Courier New", monospace',
                      fontSize: '11px',
                      padding: '4px',
                      overflowY: 'auto',
                    }}
                  >
                    {outputLogs.length === 0 ? (
                      <div style={{ color: '#666666', fontStyle: 'italic' }}>
                        Ready. Output logs, prints, and notices will appear here.
                      </div>
                    ) : (
                      outputLogs.map((log, i) => (
                        <div
                          key={i}
                          style={{
                            lineHeight: '16px',
                            color:
                              log.severity === 'ERROR'
                                ? '#ff5555'
                                : log.severity === 'SUCCESS'
                                  ? '#ffff55'
                                  : log.severity === 'SCRIPT_OUTPUT'
                                    ? '#ffffff'
                                    : '#00ff66',
                          }}
                        >
                          [{log.timestamp}] {log.text}
                        </div>
                      ))
                    )}
                  </div>
                )}

                {bottomTab === 'variables' && (
                  <VariablesInspector
                    variables={debugVariables}
                    callFrameName={callStack.length > 0 ? callStack[callStack.length - 1].name : undefined}
                  />
                )}

                {bottomTab === 'callstack' && (
                  <CallStackPane callStack={callStack} />
                )}

                {bottomTab === 'trace' && (
                  <ExecutionTracePane />
                )}

                {bottomTab === 'diagnostics' && (
                  <DiagnosticsPane diagnostics={diagnostics} />
                )}

                {bottomTab === 'eventContext' && (
                  <EventContextPane
                    eventName={simulatedFixture?.eventName}
                    simulatedPayload={simulatedFixture ? { sector: simulatedFixture.sector, attacker: simulatedFixture.attacker } : undefined}
                  />
                )}
              </div>
            </div>
          </div>
        </div>

        {/* Status Bar */}
        <div
          style={{
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            padding: '2px 6px',
            backgroundColor: '#ebebeb',
            borderTop: '1px solid #808080',
            fontSize: '11px',
            fontFamily: '"MS Sans Serif", sans-serif',
          }}
        >
          <span>Status: {statusMessage}</span>
          <div style={{ display: 'flex', gap: '12px' }}>
            <span>Diagnostics: {diagnostics.length} issue(s)</span>
            <span>Mode: {isSimulationMode ? 'Simulation (Stubs)' : 'Live Gameplay'}</span>
            <span>Target: {activeTarget ? `${activeTarget.type}: ${activeTarget.name}` : 'None'}</span>
          </div>
        </div>
      </div>

      {/* Sub-Dialogs */}
      {activeDialog === 'history' && activeTarget && (
        <VersionHistoryDialog
          targetId={activeTarget.id}
          targetName={activeTarget.name}
          currentSource={activeTarget.source}
          onRestore={(restored) => {
            updateSource(restored);
            setStatusMessage('Restored version from history.');
          }}
          onClose={() => setActiveDialog('none')}
        />
      )}

      {activeDialog === 'reference' && (
        <DevReferenceDialog onClose={() => setActiveDialog('none')} />
      )}

      {activeDialog === 'templates' && (
        <TemplatesDialog
          onApplyTemplate={(tpl, createAsNew) => {
            if (createAsNew) {
              const newName = tpl.category === 'module' ? `mod_${tpl.id}` : `script_${tpl.id}`;
              const target: WorkbenchTarget = {
                type: tpl.category === 'module' ? 'module' : 'script',
                id: `${tpl.category}_${Date.now()}`,
                name: newName,
                source: tpl.code,
                description: tpl.description,
                isDirty: true,
              };
              setActiveTarget(target);
            } else {
              updateSource(tpl.code);
            }
            setStatusMessage(`Applied template "${tpl.name}".`);
          }}
          onClose={() => setActiveDialog('none')}
        />
      )}

      {activeDialog === 'testHarness' && (
        <TestHarnessDialog
          onRunSimulation={(fixture) => {
            setSimulatedFixture(fixture);
            setSimulationMode(true);
            void handleRun(false, fixture);
          }}
          onClose={() => setActiveDialog('none')}
        />
      )}
    </DialogWindow>
  );
}
