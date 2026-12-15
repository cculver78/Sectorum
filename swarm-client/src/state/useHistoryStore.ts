import { create } from 'zustand';

export interface SourceSnapshot {
  id: string;
  targetId: string;
  targetName: string;
  targetType: 'script' | 'module';
  source: string;
  timestamp: number;
  label?: string;
}

const HISTORY_STORAGE_KEY = 'sectorum.swarm.history';
const MAX_SNAPSHOTS_PER_TARGET = 20;

function loadStoredHistory(): Record<string, SourceSnapshot[]> {
  if (typeof window === 'undefined' || !window.localStorage) return {};
  try {
    const raw = localStorage.getItem(HISTORY_STORAGE_KEY);
    return raw ? JSON.parse(raw) : {};
  } catch {
    return {};
  }
}

function persistHistory(history: Record<string, SourceSnapshot[]>): void {
  if (typeof window === 'undefined' || !window.localStorage) return;
  try {
    localStorage.setItem(HISTORY_STORAGE_KEY, JSON.stringify(history));
  } catch {
    // Ignore storage errors
  }
}

export interface DiffLine {
  type: 'added' | 'removed' | 'unchanged';
  text: string;
  oldLineNumber?: number;
  newLineNumber?: number;
}

export function computeUnifiedDiff(oldText: string, newText: string): DiffLine[] {
  const oldLines = oldText.split(/\r?\n/);
  const newLines = newText.split(/\r?\n/);
  const result: DiffLine[] = [];

  let oldIdx = 0;
  let newIdx = 0;

  // Simple LCS-based or greedy line matching for unified diff
  while (oldIdx < oldLines.length && newIdx < newLines.length) {
    if (oldLines[oldIdx] === newLines[newIdx]) {
      result.push({
        type: 'unchanged',
        text: oldLines[oldIdx],
        oldLineNumber: oldIdx + 1,
        newLineNumber: newIdx + 1,
      });
      oldIdx++;
      newIdx++;
    } else {
      // Look ahead in newLines
      const foundInNew = newLines.indexOf(oldLines[oldIdx], newIdx);
      const foundInOld = oldLines.indexOf(newLines[newIdx], oldIdx);

      if (foundInNew !== -1 && (foundInOld === -1 || foundInNew - newIdx <= foundInOld - oldIdx)) {
        while (newIdx < foundInNew) {
          result.push({
            type: 'added',
            text: newLines[newIdx],
            newLineNumber: newIdx + 1,
          });
          newIdx++;
        }
      } else if (foundInOld !== -1) {
        while (oldIdx < foundInOld) {
          result.push({
            type: 'removed',
            text: oldLines[oldIdx],
            oldLineNumber: oldIdx + 1,
          });
          oldIdx++;
        }
      } else {
        result.push({
          type: 'removed',
          text: oldLines[oldIdx],
          oldLineNumber: oldIdx + 1,
        });
        result.push({
          type: 'added',
          text: newLines[newIdx],
          newLineNumber: newIdx + 1,
        });
        oldIdx++;
        newIdx++;
      }
    }
  }

  while (oldIdx < oldLines.length) {
    result.push({
      type: 'removed',
      text: oldLines[oldIdx],
      oldLineNumber: oldIdx + 1,
    });
    oldIdx++;
  }

  while (newIdx < newLines.length) {
    result.push({
      type: 'added',
      text: newLines[newIdx],
      newLineNumber: newIdx + 1,
    });
    newIdx++;
  }

  return result;
}

interface HistoryStoreState {
  historyByTarget: Record<string, SourceSnapshot[]>;
  createSnapshot: (
    targetId: string,
    targetName: string,
    targetType: 'script' | 'module',
    source: string,
    label?: string,
  ) => boolean;
  getSnapshots: (targetId: string) => SourceSnapshot[];
  deleteSnapshot: (targetId: string, snapshotId: string) => void;
  clearTargetHistory: (targetId: string) => void;
}

export const useHistoryStore = create<HistoryStoreState>((set, get) => ({
  historyByTarget: loadStoredHistory(),

  createSnapshot: (targetId, targetName, targetType, source, label) => {
    const currentMap = get().historyByTarget;
    const existingList = currentMap[targetId] || [];

    // Check if source actually changed compared to the most recent snapshot
    if (existingList.length > 0) {
      const latest = existingList[existingList.length - 1];
      if (latest.source === source) {
        return false; // No change, skip snapshot
      }
    }

    const newSnapshot: SourceSnapshot = {
      id: `snap_${Date.now()}_${Math.random().toString(36).slice(2, 6)}`,
      targetId,
      targetName,
      targetType,
      source,
      timestamp: Date.now(),
      label,
    };

    const nextList = [...existingList, newSnapshot];
    if (nextList.length > MAX_SNAPSHOTS_PER_TARGET) {
      nextList.splice(0, nextList.length - MAX_SNAPSHOTS_PER_TARGET);
    }

    const nextMap = {
      ...currentMap,
      [targetId]: nextList,
    };

    persistHistory(nextMap);
    set({ historyByTarget: nextMap });
    return true;
  },

  getSnapshots: (targetId: string) => {
    return get().historyByTarget[targetId] || [];
  },

  deleteSnapshot: (targetId: string, snapshotId: string) => {
    const currentMap = get().historyByTarget;
    const list = currentMap[targetId] || [];
    const nextList = list.filter((s) => s.id !== snapshotId);
    const nextMap = { ...currentMap, [targetId]: nextList };
    persistHistory(nextMap);
    set({ historyByTarget: nextMap });
  },

  clearTargetHistory: (targetId: string) => {
    const currentMap = get().historyByTarget;
    const nextMap = { ...currentMap };
    delete nextMap[targetId];
    persistHistory(nextMap);
    set({ historyByTarget: nextMap });
  },
}));
