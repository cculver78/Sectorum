import { create } from 'zustand';
import { PackageOrigin } from '../packages/packageTypes';

export type WorkbenchTargetType = 'script' | 'module';

export interface WorkbenchTarget {
  type: WorkbenchTargetType;
  id: string;
  name: string;
  source: string;
  description?: string;
  isDirty?: boolean;
  origin?: PackageOrigin;
}

export type WorkbenchBottomTab =
  | 'output'
  | 'variables'
  | 'callstack'
  | 'trace'
  | 'diagnostics'
  | 'eventContext';

interface WorkbenchStoreState {
  activeTarget: WorkbenchTarget | null;
  bottomTab: WorkbenchBottomTab;
  isSimulationMode: boolean;
  findReplaceOpen: boolean;
  findQuery: string;
  replaceQuery: string;
  matchCase: boolean;
  activeDialog: 'none' | 'history' | 'reference' | 'templates' | 'testHarness';

  setActiveTarget: (target: WorkbenchTarget | null) => void;
  updateSource: (source: string) => void;
  markSaved: () => void;
  setBottomTab: (tab: WorkbenchBottomTab) => void;
  setSimulationMode: (enabled: boolean) => void;
  setFindReplaceOpen: (open: boolean) => void;
  setFindQuery: (query: string) => void;
  setReplaceQuery: (query: string) => void;
  setMatchCase: (matchCase: boolean) => void;
  setActiveDialog: (dialog: 'none' | 'history' | 'reference' | 'templates' | 'testHarness') => void;
}

export const useWorkbenchStore = create<WorkbenchStoreState>((set, get) => ({
  activeTarget: null,
  bottomTab: 'output',
  isSimulationMode: false,
  findReplaceOpen: false,
  findQuery: '',
  replaceQuery: '',
  matchCase: false,
  activeDialog: 'none',

  setActiveTarget: (target) => {
    set({ activeTarget: target });
  },

  updateSource: (source: string) => {
    const current = get().activeTarget;
    if (!current) return;
    set({
      activeTarget: {
        ...current,
        source,
        isDirty: true,
      },
    });
  },

  markSaved: () => {
    const current = get().activeTarget;
    if (!current) return;
    set({
      activeTarget: {
        ...current,
        isDirty: false,
      },
    });
  },

  setBottomTab: (tab: WorkbenchBottomTab) => {
    set({ bottomTab: tab });
  },

  setSimulationMode: (isSimulationMode: boolean) => {
    set({ isSimulationMode });
  },

  setFindReplaceOpen: (findReplaceOpen: boolean) => {
    set({ findReplaceOpen });
  },

  setFindQuery: (findQuery: string) => {
    set({ findQuery });
  },

  setReplaceQuery: (replaceQuery: string) => {
    set({ replaceQuery });
  },

  setMatchCase: (matchCase: boolean) => {
    set({ matchCase });
  },

  setActiveDialog: (activeDialog) => {
    set({ activeDialog });
  },
}));
