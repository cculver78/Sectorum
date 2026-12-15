import { create } from 'zustand';
import { ArmedHandler, EventLogEntry } from '../events/EventTypes';
import { EVENT_RUNTIME_LIMITS } from '../events/EventPolicy';
import { useAutomationStore } from './useAutomationStore';

export interface EventStoreState {
  armedHandlers: Record<string, ArmedHandler>;
  armedScripts: string[];
  isPaused: boolean;
  sessionMutationCount: number;
  isAutomationDisarmed: boolean;
  eventLogs: EventLogEntry[];
  maxLogHistory: number;
  executionCanceller: ((reason?: string) => void) | null;

  armScript: (scriptName: string, handlers: ArmedHandler[]) => { success: boolean; error?: string };
  disarmScript: (scriptName: string) => void;
  disarmAll: () => void;
  reset: () => void;
  resetSession: () => void;
  setPaused: (paused: boolean) => void;
  recordEventLog: (entry: EventLogEntry) => void;
  recordMutationExecuted: () => boolean;
  incrementSessionMutations: (count?: number) => boolean;
  clearEventLogs: () => void;
  registerExecutionCanceller: (canceller: ((reason?: string) => void) | null) => void;
  cancelActiveExecution: (reason?: string) => void;
}

export const useEventStore = create<EventStoreState>((set, get) => ({
  armedHandlers: {},
  armedScripts: [],
  isPaused: false,
  sessionMutationCount: 0,
  isAutomationDisarmed: false,
  eventLogs: [],
  maxLogHistory: 500,
  executionCanceller: null as ((reason?: string) => void) | null,

  reset: () => {
    set({
      armedHandlers: {},
      armedScripts: [],
      sessionMutationCount: 0,
      isAutomationDisarmed: false,
      eventLogs: [],
      isPaused: false,
    });
  },

  armScript: (scriptName, handlers) => {
    const state = get();
    const existingHandlers = Object.values(state.armedHandlers);

    // Enforce mutation handler exclusivity: Only 1 mutation-capable handler per event type at a time
    for (const h of handlers) {
      if (h.capability === 'AUTOMATION') {
        const conflict = existingHandlers.find(
          (eh) => eh.eventName === h.eventName && eh.capability === 'AUTOMATION' && eh.scriptName !== scriptName
        );
        if (conflict) {
          return {
            success: false,
            error: `ARM FAILED\n\nEvent "${h.eventName}" already has an automation handler:\n${conflict.scriptName}`,
          };
        }
      }
    }

    // Remove any previous handlers for this script first
    const updatedHandlers = { ...state.armedHandlers };
    for (const key of Object.keys(updatedHandlers)) {
      if (updatedHandlers[key].scriptName === scriptName) {
        delete updatedHandlers[key];
      }
    }

    // Add new handlers
    for (const h of handlers) {
      updatedHandlers[h.handlerId] = h;
    }

    const updatedScripts = Array.from(new Set([...state.armedScripts, scriptName]));

    set({
      armedHandlers: updatedHandlers,
      armedScripts: updatedScripts,
    });

    return { success: true };
  },

  disarmScript: (scriptName) => {
    const activeAutomation = useAutomationStore.getState();
    if (activeAutomation.activeType === 'EVENT' && activeAutomation.activeName === scriptName) {
      get().cancelActiveExecution(`Event script "${scriptName}" was disarmed.`);
    }
    set((state) => {
      const updatedHandlers = { ...state.armedHandlers };
      for (const key of Object.keys(updatedHandlers)) {
        if (updatedHandlers[key].scriptName === scriptName) {
          delete updatedHandlers[key];
        }
      }
      return {
        armedHandlers: updatedHandlers,
        armedScripts: state.armedScripts.filter((s) => s !== scriptName),
      };
    });
  },

  disarmAll: () => {
    if (useAutomationStore.getState().activeType === 'EVENT') {
      get().cancelActiveExecution('All event scripts were disarmed.');
    }
    set({
      armedHandlers: {},
      armedScripts: [],
    });
  },

  resetSession: () => {
    set({
      armedHandlers: {},
      armedScripts: [],
      sessionMutationCount: 0,
      isAutomationDisarmed: false,
      eventLogs: [],
      isPaused: false,
    });
  },

  setPaused: (paused) => {
    set({ isPaused: paused });
  },

  recordEventLog: (entry) => {
    set((state) => {
      const updated = [entry, ...state.eventLogs].slice(0, state.maxLogHistory);
      return { eventLogs: updated };
    });
  },

  recordMutationExecuted: () => {
    return get().incrementSessionMutations(1);
  },

  incrementSessionMutations: (count = 1) => {
    const state = get();
    const newCount = state.sessionMutationCount + count;
    const exceeded = newCount >= EVENT_RUNTIME_LIMITS.maxSessionMutations;

    set({
      sessionMutationCount: newCount,
      isAutomationDisarmed: exceeded ? true : state.isAutomationDisarmed,
    });

    return exceeded;
  },

  clearEventLogs: () => {
    set({ eventLogs: [] });
  },

  registerExecutionCanceller: (canceller) => {
    set({ executionCanceller: canceller });
  },

  cancelActiveExecution: (reason = 'Event handler stopped.') => {
    get().executionCanceller?.(reason);
  },
}));
