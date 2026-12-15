import { create } from 'zustand';

export type AutomationType = 'NONE' | 'MACRO' | 'SCRIPT' | 'EVENT' | 'JOB';

export interface AutomationState {
  activeType: AutomationType;
  activeName: string | null;
  startedAt: number | null;
  currentStep: number;
  totalSteps: number;
  mutationCount: number;
  executionCanceller: ((reason?: string) => void) | null;

  setAutomationState: (updates: Partial<Omit<AutomationState, 'setAutomationState' | 'clearAutomation'>>) => void;
  clearAutomation: () => void;
  registerExecutionCanceller: (canceller: ((reason?: string) => void) | null) => void;
  cancelActiveExecution: (reason?: string) => void;
}

export const useAutomationStore = create<AutomationState>((set) => ({
  activeType: 'NONE',
  activeName: null,
  startedAt: null,
  currentStep: 0,
  totalSteps: 0,
  mutationCount: 0,
  executionCanceller: null,

  setAutomationState: (updates) => set((prev) => ({ ...prev, ...updates })),

  clearAutomation: () =>
    set({
      activeType: 'NONE',
      activeName: null,
      startedAt: null,
      currentStep: 0,
      totalSteps: 0,
      mutationCount: 0,
      executionCanceller: null,
    }),

  registerExecutionCanceller: (canceller) => set({ executionCanceller: canceller }),
  cancelActiveExecution: (reason) => {
    const canceller = useAutomationStore.getState().executionCanceller;
    if (canceller) canceller(reason);
  },
}));
