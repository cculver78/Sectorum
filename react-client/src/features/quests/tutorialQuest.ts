import type { Quest } from '../../models/quest';

export const FIRST_FLIGHT_QUEST_KEYS = [
  'tutorialpart1',
  'tutorialpart2',
  'tutorialpart3',
  'tutorialpart4',
  'tutorialpart5',
] as const;

export type FirstFlightQuestKey = (typeof FIRST_FLIGHT_QUEST_KEYS)[number];

export function isFirstFlightQuest(quest: Pick<Quest, 'questKey'>): boolean {
  return FIRST_FLIGHT_QUEST_KEYS.includes(quest.questKey.toLowerCase() as FirstFlightQuestKey);
}

export function nextFirstFlightQuestKey(questKey: string): FirstFlightQuestKey | null {
  const index = FIRST_FLIGHT_QUEST_KEYS.indexOf(questKey.toLowerCase() as FirstFlightQuestKey);
  return index >= 0 && index < FIRST_FLIGHT_QUEST_KEYS.length - 1
    ? FIRST_FLIGHT_QUEST_KEYS[index + 1]
    : null;
}

export function pendingFirstFlightQuest(quests: Quest[]): Quest | undefined {
  return quests.find((quest) => isFirstFlightQuest(quest) && !quest.accepted && !quest.completed);
}

