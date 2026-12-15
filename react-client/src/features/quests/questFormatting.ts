import { TW_SEPARATOR } from '../../api/protocol';
import { Quest } from '../../models/quest';
import { formatEntityKey } from '../../utils/formatters';

const REWARD_TYPE_MAP: Record<string, string> = {
  credits: 'Credits',
  colonists: 'Colonists',
  organics: 'Organics',
  fuel: 'Fuel',
  equipment: 'Equipment',
  fighters: 'Fighters',
};

/**
 * Helper to display presentation-only progress based on known questData.
 * It never determines actual completion logic, which is server authoritative.
 */
export function getQuestProgressView(quest: Quest): string {
  if (quest.completed) {
    return 'Completed';
  }

  const { questKey, questData } = quest;

  switch (questKey) {
    case 'tutorialpart2': {
      const currentSoldCount = parseInt(questData || '0', 10) || 0;
      return `Organics Sold: ${currentSoldCount} / 10`;
    }
    default:
      return '';
  }
}

/**
 * Helper to parse the server's authoritative reward payload.
 * Expected format: amount___TW___type (or amount___TW___type___TW___inventoryId)
 * E.g., '300___TW___credits' -> '300 Credits'
 * E.g., '1___TW___itemBloomMissile' -> '1 Bloom Missile'
 */
export function getQuestRewardView(rewardString: string): string {
  if (!rewardString) return '';

  const parts = rewardString.split(TW_SEPARATOR);
  if (parts.length >= 2) {
    const rawAmount = parts[0].trim();
    const type = parts[1].trim();
    const num = Number(rawAmount);
    const amount = rawAmount !== '' && !Number.isNaN(num) ? num.toLocaleString() : rawAmount;

    const lowerType = type.toLowerCase();
    if (REWARD_TYPE_MAP[lowerType]) {
      return `${amount} ${REWARD_TYPE_MAP[lowerType]}`;
    }

    const friendlyName = formatEntityKey(type);
    return `${amount} ${friendlyName || type}`;
  }

  if (
    rewardString.toLowerCase().startsWith('item') ||
    rewardString.toLowerCase().startsWith('artifact') ||
    rewardString.toLowerCase().startsWith('crew')
  ) {
    return formatEntityKey(rewardString);
  }

  // Fallback if format is unknown
  return rewardString;
}
