import { create } from 'zustand';
import { SanitizedTraceEntry } from '../scripting/ScriptRuntime';

const MAX_TRACE_ENTRIES = 1000;

export type TraceFilter = 'ALL' | 'STATEMENT' | 'COMMAND' | 'FUNCTION' | 'NOTIFY' | 'ERROR';

interface TraceStoreState {
  traces: SanitizedTraceEntry[];
  filter: TraceFilter;
  autoScroll: boolean;
  addTrace: (entry: SanitizedTraceEntry) => void;
  clearTraces: () => void;
  setFilter: (filter: TraceFilter) => void;
  setAutoScroll: (autoScroll: boolean) => void;
  exportTraceText: () => string;
}

export const useTraceStore = create<TraceStoreState>((set, get) => ({
  traces: [],
  filter: 'ALL',
  autoScroll: true,

  addTrace: (entry: SanitizedTraceEntry) => {
    set((state) => {
      const next = [...state.traces, entry];
      if (next.length > MAX_TRACE_ENTRIES) {
        next.splice(0, next.length - MAX_TRACE_ENTRIES);
      }
      return { traces: next };
    });
  },

  clearTraces: () => {
    set({ traces: [] });
  },

  setFilter: (filter: TraceFilter) => {
    set({ filter });
  },

  setAutoScroll: (autoScroll: boolean) => {
    set({ autoScroll });
  },

  exportTraceText: () => {
    const { traces, filter } = get();
    const filtered = traces.filter((t) => {
      if (filter === 'ALL') return true;
      if (filter === 'FUNCTION') return t.type === 'FUNCTION_ENTER' || t.type === 'FUNCTION_EXIT';
      return t.type === filter;
    });

    return filtered
      .map((t) => `[${t.timestamp}] [${t.type}] (${t.source}:${t.line}) ${t.details}`)
      .join('\n');
  },
}));
