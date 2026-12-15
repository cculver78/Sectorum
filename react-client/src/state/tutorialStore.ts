import { create } from 'zustand';
import { persist } from 'zustand/middleware';

export type TutorialStatus = 'idle' | 'skipped' | 'completed';

interface TutorialState {
  isActive: boolean;
  currentStepIndex: number;
  status: TutorialStatus;
  startTour: (force?: boolean) => void;
  nextStep: () => void;
  prevStep: () => void;
  finishTour: () => void;
  skipTour: () => void;
}

export const useTutorialStore = create<TutorialState>()(
  persist(
    (set, get) => ({
      isActive: false,
      currentStepIndex: 0,
      status: 'idle',

      startTour: (force = false) => {
        const { status } = get();
        if (status !== 'idle' && !force) {
          return; // Do not auto-start if already skipped or completed
        }
        set({ isActive: true, currentStepIndex: 0 });
      },

      nextStep: () => {
        set((state) => ({ currentStepIndex: state.currentStepIndex + 1 }));
      },

      prevStep: () => {
        set((state) => ({ currentStepIndex: Math.max(0, state.currentStepIndex - 1) }));
      },

      finishTour: () => {
        set({ isActive: false, status: 'completed' });
      },

      skipTour: () => {
        set({ isActive: false, status: 'skipped' });
      },
    }),
    {
      name: 'sectorum-tutorial-storage', // name of item in storage (must be unique)
      partialize: (state) => ({ status: state.status }), // only persist the status
    }
  )
);
