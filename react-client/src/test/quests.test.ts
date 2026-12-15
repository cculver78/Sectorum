import { describe, expect, it, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import React from 'react';
import type { Quest } from '../models/quest';
import { selectCompletedQuests, selectRewardReadyQuests, useQuestStore } from '../stores/useQuestStore';
import { getQuestRewardView } from '../features/quests/questFormatting';
import { TW_SEPARATOR } from '../api/protocol';
import { QuestApi } from '../api/questApi';
import type { SectorumApi } from '../api/client';
import { QuestCard } from '../features/quests/QuestCard';
import { parseStardockMercenaries } from '../features/port/utils/stardockMercenaries';
import { useNoticeStore } from '../state/noticeStore';

function quest(overrides: Partial<Quest>): Quest {
  return {
    questID: 1,
    galaxyID: 1,
    playerID: 1,
    questKey: 'test',
    questName: 'Test Quest',
    questImage: '',
    questType: 0,
    createDate: '',
    active: false,
    accepted: true,
    completed: true,
    xp: 0,
    alignment: 0,
    description: '',
    inProgressDescription: '',
    completedDescription: '',
    reward: '',
    difficultyLevel: 0,
    startLocation: '',
    endLocation: '',
    requiredLevel: 0,
    questData: '',
    ...overrides,
  };
}

describe('quest completion selectors', () => {
  beforeEach(() => {
    useQuestStore.getState().reset();
    useNoticeStore.setState({ notices: [] });
  });

  it('separates claimable rewards from claimed history', () => {
    useQuestStore.setState({
      quests: [quest({ questID: 1 }), quest({ questID: 2, questData: 'claimed' })],
    });

    expect(selectRewardReadyQuests(useQuestStore.getState()).map((item) => item.questID)).toEqual([1]);
    expect(selectCompletedQuests(useQuestStore.getState()).map((item) => item.questID)).toEqual([2]);
  });
});

describe('First Flight lifecycle', () => {
  beforeEach(() => {
    useQuestStore.getState().reset();
    useNoticeStore.setState({ notices: [] });
  });

  it('uses the assignnewquest command contract', async () => {
    const command = vi.fn().mockResolvedValue('101');
    const api = new QuestApi({ command } as unknown as SectorumApi);

    await expect(api.assignNewQuest(7, 9, 'tutorialpart1', 'session')).resolves.toBe(101);
    expect(command).toHaveBeenCalledWith('assignnewquest', [7, 9, 'tutorialpart1'], 'session');
  });

  it('assigns tutorialpart1 exactly when the player has no tutorial chain', async () => {
    const firstFlight = quest({ questID: 91, playerID: 17, questKey: 'tutorialpart1', accepted: false, completed: false, questData: 'forceaccept' });
    const getQuestsForPlayer = vi.fn()
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce([firstFlight]);
    const assignNewQuest = vi.fn().mockResolvedValue(91);
    const api = { quest: { getQuestsForPlayer, assignNewQuest } } as unknown as SectorumApi;

    await expect(useQuestStore.getState().ensureFirstFlightQuest(api, 3, 17)).resolves.toEqual(firstFlight);
    expect(assignNewQuest).toHaveBeenCalledWith(3, 17, 'tutorialpart1', '');
    expect(getQuestsForPlayer).toHaveBeenCalledTimes(2);
  });

  it('does not restart an existing First Flight chain', async () => {
    const firstFlight = quest({ questID: 92, playerID: 18, questKey: 'tutorialpart1', accepted: true, completed: false });
    const getQuestsForPlayer = vi.fn().mockResolvedValue([firstFlight]);
    const assignNewQuest = vi.fn();
    const api = { quest: { getQuestsForPlayer, assignNewQuest } } as unknown as SectorumApi;

    await expect(useQuestStore.getState().ensureFirstFlightQuest(api, 3, 18)).resolves.toBeNull();
    expect(assignNewQuest).not.toHaveBeenCalled();
  });

  it('claims a reward and assigns the next tutorial part', async () => {
    const claimed = quest({ questID: 93, playerID: 19, questKey: 'tutorialpart1', questData: 'claimed' });
    const next = quest({ questID: 94, playerID: 19, questKey: 'tutorialpart2', accepted: false, completed: false, questData: 'forceaccept' });
    const getQuestsForPlayer = vi.fn()
      .mockResolvedValueOnce([claimed])
      .mockResolvedValueOnce([claimed, next]);
    const api = {
      quest: {
        rewardQuest: vi.fn().mockResolvedValue(`300${TW_SEPARATOR}credits`),
        getQuestsForPlayer,
        assignNewQuest: vi.fn().mockResolvedValue(94),
      },
    } as unknown as SectorumApi;

    await expect(useQuestStore.getState().claimReward(api, 3, 93, 19)).resolves.toBe(true);
    expect(api.quest.assignNewQuest).toHaveBeenCalledWith(3, 19, 'tutorialpart2', '');
    expect(useQuestStore.getState().quests).toEqual([claimed, next]);
  });

  it('reports maxed-out item rewards without marking the quest claimed', async () => {
    const completed = quest({ questID: 95, playerID: 20, questKey: 'tutorialpart2' });
    const rewardQuest = vi.fn().mockResolvedValue('MAXITEMSREACHED');
    const api = { quest: { rewardQuest } } as unknown as SectorumApi;
    useQuestStore.setState({ quests: [completed] });

    await expect(useQuestStore.getState().claimReward(api, 3, 95, 20)).resolves.toBe(false);
    expect(rewardQuest).toHaveBeenCalledWith(3, 95, '');
    expect(useQuestStore.getState().quests).toEqual([completed]);
    expect(useQuestStore.getState().error).toContain('maximum allowed amount');
    expect(useNoticeStore.getState().notices[0]).toMatchObject({
      type: 'warning',
      title: 'SHIP CAPACITY REACHED',
      raw: 'MAXITEMSREACHED',
    });
    expect(completed.questData).toBe('');
  });
});

describe('quest presentation and port mercenaries', () => {
  it('allows forceaccept quests to be accepted', () => {
    const onAccept = vi.fn();
    render(React.createElement(QuestCard, {
      quest: quest({ accepted: false, completed: false, questData: 'forceaccept' }),
      onAccept,
    }));

    fireEvent.click(screen.getByRole('button', { name: 'Accept Quest' }));
    expect(onAccept).toHaveBeenCalledTimes(1);
  });

  it('parses the Stardock mercenary roster and ignores malformed records', () => {
    const mercenaries = parseStardockMercenaries([
      `Vexa${'|'}crewCaptain${'|'}Veteran pilot${'|'}craw${'|'}75000${'|'}0`,
      `broken${'|'}record`,
      `Rho${'|'}crewNavigator${'|'}Wormwayfinder${'|'}nyx${'|'}90000${'|'}12`,
    ].join(TW_SEPARATOR));

    expect(mercenaries).toEqual([
      expect.objectContaining({ name: 'Vexa', itemKey: 'crewCaptain', role: 'Captain', race: 'Craw', price: 75000, purchasedBy: 0 }),
      expect.objectContaining({ name: 'Rho', itemKey: 'crewNavigator', purchasedBy: 12 }),
    ]);
  });
});

describe('getQuestRewardView', () => {
  it('formats item rewards with friendly player-facing names', () => {
    // QUEST-02: itemBloomMissile
    expect(getQuestRewardView(`1${TW_SEPARATOR}itemBloomMissile`)).toBe('1 Bloom Missile');
    expect(getQuestRewardView(`1${TW_SEPARATOR}itemGravityScanner`)).toBe('1 Gravity Scanner');
    expect(getQuestRewardView(`1${TW_SEPARATOR}itemPhotonMissile`)).toBe('1 Photon Missile');
    expect(getQuestRewardView(`1${TW_SEPARATOR}itemCloakingDevice`)).toBe('1 Cloaking Device');
    expect(getQuestRewardView(`2${TW_SEPARATOR}itemMineDisruptor`)).toBe('2 Mine Disruptor');
  });

  it('formats commodity and currency rewards with proper casing and numbers', () => {
    expect(getQuestRewardView(`300${TW_SEPARATOR}credits`)).toBe('300 Credits');
    expect(getQuestRewardView(`2500${TW_SEPARATOR}credits`)).toBe('2,500 Credits');
    expect(getQuestRewardView(`100000${TW_SEPARATOR}credits`)).toBe('100,000 Credits');
    expect(getQuestRewardView(`50${TW_SEPARATOR}colonists`)).toBe('50 Colonists');
    expect(getQuestRewardView(`20${TW_SEPARATOR}organics`)).toBe('20 Organics');
    expect(getQuestRewardView(`100${TW_SEPARATOR}fuel`)).toBe('100 Fuel');
  });

  it('handles claimed rewards with appended inventory IDs', () => {
    // Server returns quantity___TW___itemBloomMissile___TW___inventoryID
    expect(getQuestRewardView(`1${TW_SEPARATOR}itemBloomMissile${TW_SEPARATOR}9999`)).toBe('1 Bloom Missile');
  });

  it('handles fallback and direct item key strings gracefully', () => {
    expect(getQuestRewardView('itemBloomMissile')).toBe('Bloom Missile');
    expect(getQuestRewardView('')).toBe('');
    expect(getQuestRewardView('Custom Text Reward')).toBe('Custom Text Reward');
  });
});
