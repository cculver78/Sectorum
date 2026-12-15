import { create } from 'zustand';
import { SectorumApi } from '../api/client';
import { Quest } from '../models/quest';
import { useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { isFailureResponse, ProtocolCodes } from '../api/protocolCodes';
import { TW_SEPARATOR } from '../api/protocol';
import { nextFirstFlightQuestKey, pendingFirstFlightQuest } from '../features/quests/tutorialQuest';

const firstFlightEnsureInFlight = new Map<string, Promise<Quest | null>>();

function isQuestCommandFailure(result: string): boolean {
  const normalized = result.trim().toUpperCase();
  return isFailureResponse(result) || normalized.startsWith('0_') || normalized.startsWith('FAILURE');
}

function isQuestRewardSuccess(result: string): boolean {
  if (isQuestCommandFailure(result)) return false;

  const parts = result.split(TW_SEPARATOR);
  const quantity = Number(parts[0]?.trim());
  return parts.length >= 2 && Number.isInteger(quantity) && quantity > 0 && Boolean(parts[1]?.trim());
}

function getQuestRewardFailure(result: string): { title: string; message: string; type: 'warning' | 'danger' } {
  switch (result.trim().toUpperCase()) {
    case ProtocolCodes.MAX_ITEMS_REACHED:
      return {
        type: 'warning',
        title: 'SHIP CAPACITY REACHED',
        message: 'Your ship already carries the maximum allowed amount of this reward item. Free or transfer capacity, then claim the reward again.',
      };
    case ProtocolCodes.NO_ROOM:
      return {
        type: 'warning',
        title: 'NO CARGO ROOM',
        message: 'Your ship does not have enough empty cargo space for this reward. Make room, then claim the reward again.',
      };
    case ProtocolCodes.INVALID_ITEM_FOR_CLASS:
      return {
        type: 'warning',
        title: 'INCOMPATIBLE VESSEL',
        message: 'This reward cannot be installed on your current ship class.',
      };
    default:
      return {
        type: 'danger',
        title: 'REWARD CLAIM FAILED',
        message: 'Unable to claim this quest reward. The quest remains available to retry.',
      };
  }
}

interface QuestState {
  quests: Quest[];
  loading: boolean;
  error?: string;
  loadQuests: (api: SectorumApi, galaxyId: number, playerId: number) => Promise<void>;
  ensureFirstFlightQuest: (api: SectorumApi, galaxyId: number, playerId: number) => Promise<Quest | null>;
  acceptQuest: (api: SectorumApi, galaxyId: number, questId: number, playerId: number) => Promise<boolean>;
  evaluateQuests: (api: SectorumApi, galaxyId: number, playerId: number) => Promise<void>;
  claimReward: (api: SectorumApi, galaxyId: number, questId: number, playerId: number) => Promise<boolean>;
  reset: () => void;
}

export const useQuestStore = create<QuestState>((set) => ({
  quests: [],
  loading: false,

  loadQuests: async (api: SectorumApi, galaxyId: number, playerId: number) => {
    const sessionGuid = useSessionStore.getState().sessionGuid || '';
    set({ loading: true, error: undefined });
    try {
      const quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
      set({ quests, loading: false });
    } catch (err) {
      set({ error: err instanceof Error ? err.message : 'Failed to load quests', loading: false });
    }
  },

  ensureFirstFlightQuest: async (api: SectorumApi, galaxyId: number, playerId: number) => {
    const key = `${galaxyId}:${playerId}`;
    const existingRequest = firstFlightEnsureInFlight.get(key);
    if (existingRequest) return existingRequest;

    const request = (async () => {
      const sessionGuid = useSessionStore.getState().sessionGuid || '';
      set({ loading: true, error: undefined });
      try {
        let quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
        const part1 = quests.find((quest) => quest.questKey.toLowerCase() === 'tutorialpart1');
        const hasFirstFlightChain = quests.some((quest) => {
          const questKey = quest.questKey.toLowerCase();
          return ['tutorialpart1', 'tutorialpart2', 'tutorialpart3', 'tutorialpart4', 'tutorialpart5'].includes(questKey);
        });

        if (!hasFirstFlightChain) {
          const assignedQuestId = await api.quest.assignNewQuest(galaxyId, playerId, 'tutorialpart1', sessionGuid);
          if (!assignedQuestId) {
            throw new Error('Dockmaster Jax could not assign the First Flight tutorial.');
          }
          quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
        }

        set({ quests, loading: false });
        const pending = pendingFirstFlightQuest(quests);
        return pending ?? (part1 && !part1.accepted && !part1.completed ? part1 : null);
      } catch (err) {
        set({ error: err instanceof Error ? err.message : 'Failed to prepare the First Flight tutorial', loading: false });
        return null;
      } finally {
        firstFlightEnsureInFlight.delete(key);
      }
    })();

    firstFlightEnsureInFlight.set(key, request);
    return request;
  },

  acceptQuest: async (api: SectorumApi, galaxyId: number, questId: number, playerId: number) => {
    const sessionGuid = useSessionStore.getState().sessionGuid || '';
    set({ loading: true, error: undefined });
    try {
      const success = await api.quest.acceptQuest(galaxyId, questId, sessionGuid);
      if (success) {
        // reload quests to get the updated state
        const quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
        set({ quests, loading: false });
        return true;
      } else {
        set({ error: 'Failed to accept quest', loading: false });
        return false;
      }
    } catch (err) {
      set({ error: err instanceof Error ? err.message : 'Failed to accept quest', loading: false });
      return false;
    }
  },

  evaluateQuests: async (api: SectorumApi, galaxyId: number, playerId: number) => {
    const sessionGuid = useSessionStore.getState().sessionGuid || '';
    set({ loading: true, error: undefined });
    try {
      await api.quest.evaluateQuests(galaxyId, playerId, sessionGuid);
      // The backend returns failure ("0") if no *new* quests were completed during this evaluation.
      // This is normal and not an error. We just fetch the latest quests unconditionally.
      const quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
      set({ quests, loading: false });
    } catch (err) {
      set({ error: err instanceof Error ? err.message : 'Failed to evaluate quests', loading: false });
    }
  },

  claimReward: async (api: SectorumApi, galaxyId: number, questId: number, playerId: number) => {
    const sessionGuid = useSessionStore.getState().sessionGuid || '';
    set({ loading: true, error: undefined });
    try {
      const rewardResult = await api.quest.rewardQuest(galaxyId, questId, sessionGuid);
      if (isQuestRewardSuccess(rewardResult)) {
        let quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
        const claimedQuest = quests.find((quest) => quest.questID === questId);
        const nextQuestKey = claimedQuest ? nextFirstFlightQuestKey(claimedQuest.questKey) : null;
        if (nextQuestKey && !quests.some((quest) => quest.questKey.toLowerCase() === nextQuestKey)) {
          const assignedQuestId = await api.quest.assignNewQuest(galaxyId, playerId, nextQuestKey, sessionGuid);
          if (assignedQuestId) {
            quests = await api.quest.getQuestsForPlayer(galaxyId, playerId, sessionGuid);
          } else {
            set({ error: `Dockmaster Jax could not assign ${nextQuestKey}.`, quests, loading: false });
            return true;
          }
        }
        set({ quests, loading: false });
        return true;
      } else {
        const failure = getQuestRewardFailure(rewardResult);
        useNoticeStore.getState().addNotice({ ...failure, raw: rewardResult });
        set({ error: failure.message, loading: false });
        return false;
      }
    } catch (err) {
      set({ error: err instanceof Error ? err.message : 'Failed to claim reward', loading: false });
      return false;
    }
  },

  reset: () => set({ quests: [], loading: false, error: undefined }),
}));

// Derived selectors — .filter()/.find() return new references; callers must use useShallow() for arrays
export const selectActiveQuest = (state: QuestState) => state.quests.find((q) => q.active && q.accepted && !q.completed);
export const selectAvailableQuests = (state: QuestState) => state.quests.filter((q) => !q.accepted && !q.completed).sort((a, b) => b.questID - a.questID);
export const selectRewardReadyQuests = (state: QuestState) => state.quests.filter((q) => q.completed && q.accepted && q.questData !== 'claimed').sort((a, b) => b.questID - a.questID);
export const selectCompletedQuests = (state: QuestState) => state.quests.filter((q) => q.completed && q.questData === 'claimed').sort((a, b) => b.questID - a.questID);
