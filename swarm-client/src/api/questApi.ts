import { SectorumApi } from './client';
import { Quest } from '../models/quest';
import { strongUnescape } from '../utils/unescape';
import { isSuccessResponse } from './protocolCodes';

function unescapeQuestStrings(quest: Quest): Quest {
  return {
    ...quest,
    questName: quest.questName ? strongUnescape(quest.questName) : quest.questName,
    description: quest.description ? strongUnescape(quest.description) : quest.description,
    inProgressDescription: quest.inProgressDescription ? strongUnescape(quest.inProgressDescription) : quest.inProgressDescription,
    completedDescription: quest.completedDescription ? strongUnescape(quest.completedDescription) : quest.completedDescription,
    reward: quest.reward ? strongUnescape(quest.reward) : quest.reward,
  };
}

export class QuestApi {
  constructor(private readonly api: SectorumApi) {}

  async getQuestsForPlayer(galaxyId: number, playerId: number, sessionGuid = ''): Promise<Quest[]> {
    const result = await this.api.command('getquestsforplayer', [galaxyId, playerId], sessionGuid);
    if (!result) return [];
    
    let quests: Quest[] = [];
    if (typeof result === 'string') {
      try {
        quests = JSON.parse(result) as Quest[];
      } catch {
        return [];
      }
    } else {
      quests = result as Quest[];
    }

    return quests.map(unescapeQuestStrings);
  }

  async acceptQuest(galaxyId: number, questId: number, sessionGuid = ''): Promise<boolean> {
    const result = await this.api.command('acceptquest', [galaxyId, questId], sessionGuid);
    return isSuccessResponse(result);
  }

  async evaluateQuests(galaxyId: number, playerId: number, sessionGuid = ''): Promise<boolean> {
    const result = await this.api.command('evaluatequests', [galaxyId, playerId], sessionGuid);
    return isSuccessResponse(result);
  }

  async rewardQuest(galaxyId: number, questId: number, sessionGuid = ''): Promise<boolean> {
    const result = await this.api.command('rewardquest', [galaxyId, questId], sessionGuid);
    return isSuccessResponse(result);
  }
}
