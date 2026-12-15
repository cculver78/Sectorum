import { create } from 'zustand';
import { CallFrame } from '../scripting/ScriptRuntime';
import { Statement } from '../scripting/Ast';
import { useScriptStore } from './useScriptStore';
import { useModuleStore } from './useModuleStore';

export type DebuggerStatus = 'IDLE' | 'RUNNING' | 'PAUSED' | 'STEPPING';

export interface Breakpoint {
  id: string;
  source: string;
  line: number;
  statementIndex?: number;
  enabled: boolean;
}

export type StepMode = 'INTO' | 'OVER' | 'OUT' | 'CONTINUE';

interface DebuggerState {
  status: DebuggerStatus;
  breakpoints: Record<string, Breakpoint>;
  activeLine: number | null;
  activeSource: string | null;
  activeStatement: Statement | null;
  callStack: CallFrame[];
  variables: Record<string, any>;
  stepResolver: (() => void) | null;
  stepMode: StepMode | null;
  targetStackDepth: number | null;

  toggleBreakpoint: (source: string, line: number, statementIndex?: number) => void;
  clearBreakpoints: (source?: string) => void;
  clearPackageBreakpoints: (packageName: string) => void;
  setBreakpointEnabled: (id: string, enabled: boolean) => void;
  hasBreakpoint: (source: string, line: number) => boolean;

  // Debugger flow coordination
  onBeforeStatementHook: (stmt: Statement, env: any, stack: CallFrame[]) => Promise<void>;
  resume: () => void;
  pause: () => void;
  stepInto: () => void;
  stepOver: () => void;
  stepOut: () => void;
  stopDebugging: () => void;
  clearSessionState: () => void;
}

export const useDebuggerStore = create<DebuggerState>((set, get) => ({
  status: 'IDLE',
  breakpoints: {},
  activeLine: null,
  activeSource: null,
  activeStatement: null,
  callStack: [],
  variables: {},
  stepResolver: null,
  stepMode: null,
  targetStackDepth: null,

  toggleBreakpoint: (source: string, line: number, statementIndex = 0) => {
    const id = `${source}:${line}:${statementIndex}`;
    const current = get().breakpoints;
    if (current[id]) {
      const next = { ...current };
      delete next[id];
      set({ breakpoints: next });
    } else {
      set({
        breakpoints: {
          ...current,
          [id]: { id, source, line, statementIndex, enabled: true },
        },
      });
    }
  },

  clearBreakpoints: (source?: string) => {
    if (!source) {
      set({ breakpoints: {} });
      return;
    }
    const current = get().breakpoints;
    const next: Record<string, Breakpoint> = {};
    for (const [k, v] of Object.entries(current)) {
      if (v.source !== source) next[k] = v;
    }
    set({ breakpoints: next });
  },

  clearPackageBreakpoints: (packageName: string) => {
    const scripts = useScriptStore.getState().getScriptsByPackage(packageName).map(s => s.name);
    const modules = useModuleStore.getState().getModulesByPackage(packageName).map(m => m.name);
    const packageSources = new Set([...scripts, ...modules]);

    const current = get().breakpoints;
    const next: Record<string, Breakpoint> = {};
    for (const [k, v] of Object.entries(current)) {
      if (!packageSources.has(v.source)) {
        next[k] = v;
      }
    }
    set({ breakpoints: next });
  },

  setBreakpointEnabled: (id: string, enabled: boolean) => {
    const current = get().breakpoints;
    if (current[id]) {
      set({
        breakpoints: {
          ...current,
          [id]: { ...current[id], enabled },
        },
      });
    }
  },

  hasBreakpoint: (source: string, line: number) => {
    const current = get().breakpoints;
    return Object.values(current).some((bp) => bp.source === source && bp.line === line && bp.enabled);
  },

  onBeforeStatementHook: async (stmt: Statement, env: any, stack: CallFrame[]) => {
    const state = get();
    if (state.status === 'IDLE') return;

    const source = stmt.loc?.source || 'main';
    const line = stmt.loc?.line || 1;
    const depth = stack.length;

    const isBreakpointHit = Object.values(state.breakpoints).some(
      (bp) => bp.source === source && bp.line === line && bp.enabled,
    );

    let shouldPause = false;

    if (isBreakpointHit) {
      shouldPause = true;
    } else if (state.stepMode === 'INTO') {
      shouldPause = true;
    } else if (state.stepMode === 'OVER' && state.targetStackDepth !== null) {
      if (depth <= state.targetStackDepth) shouldPause = true;
    } else if (state.stepMode === 'OUT' && state.targetStackDepth !== null) {
      if (depth < state.targetStackDepth) shouldPause = true;
    }

    if (shouldPause) {
      const vars = typeof env.getLocal === 'function' ? env.getLocal() : env.getAll ? env.getAll() : {};
      return new Promise<void>((resolve) => {
        set({
          status: 'PAUSED',
          activeLine: line,
          activeSource: source,
          activeStatement: stmt,
          callStack: [...stack],
          variables: vars,
          stepResolver: resolve,
          stepMode: null,
          targetStackDepth: null,
        });
      });
    }
  },

  resume: () => {
    const { stepResolver } = get();
    if (stepResolver) {
      set({
        status: 'RUNNING',
        activeLine: null,
        activeSource: null,
        activeStatement: null,
        stepResolver: null,
        stepMode: 'CONTINUE',
      });
      stepResolver();
    }
  },

  pause: () => {
    set({ stepMode: 'INTO', status: 'STEPPING' });
  },

  stepInto: () => {
    const { stepResolver } = get();
    if (stepResolver) {
      set({
        status: 'STEPPING',
        stepMode: 'INTO',
        targetStackDepth: null,
        stepResolver: null,
      });
      stepResolver();
    }
  },

  stepOver: () => {
    const { stepResolver, callStack } = get();
    if (stepResolver) {
      set({
        status: 'STEPPING',
        stepMode: 'OVER',
        targetStackDepth: callStack.length,
        stepResolver: null,
      });
      stepResolver();
    }
  },

  stepOut: () => {
    const { stepResolver, callStack } = get();
    if (stepResolver) {
      set({
        status: 'STEPPING',
        stepMode: 'OUT',
        targetStackDepth: callStack.length,
        stepResolver: null,
      });
      stepResolver();
    }
  },

  stopDebugging: () => {
    const { stepResolver } = get();
    if (stepResolver) {
      stepResolver();
    }
    set({
      status: 'IDLE',
      activeLine: null,
      activeSource: null,
      activeStatement: null,
      callStack: [],
      variables: {},
      stepResolver: null,
      stepMode: null,
      targetStackDepth: null,
    });
  },

  clearSessionState: () => {
    const { stepResolver } = get();
    if (stepResolver) {
      stepResolver();
    }
    set({
      status: 'IDLE',
      activeLine: null,
      activeSource: null,
      activeStatement: null,
      callStack: [],
      variables: {},
      stepResolver: null,
      stepMode: null,
      targetStackDepth: null,
    });
  },
}));
