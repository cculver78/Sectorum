import type { SectorItem } from '../../models';

export interface SectorItemPresentation {
  title: string;
  subtitle: string;
  extra: string;
  imageUrl: string;
  isQuestItem: boolean;
}

export function isCapricaQuestItem(item: Pick<SectorItem, 'itemKey' | 'itemData'>): boolean {
  return item.itemKey.trim().toLowerCase() === 'custom'
    && item.itemData.trim().toLowerCase() === 'caprica';
}

export function isCapricaQuestFinished(
  quests: Array<{ questKey?: string; completed?: boolean; questData?: string }> = [],
  player?: { discoveredCaprica?: boolean } | null,
): boolean {
  if (player?.discoveredCaprica) {
    return true;
  }
  const quest = quests.find(
    (q) => (q.questKey || '').trim().toLowerCase() === 'caprica',
  );
  if (!quest) {
    return false;
  }
  const qData = (quest.questData || '').toLowerCase();
  return (
    Boolean(quest.completed) ||
    qData === 'claimed' ||
    qData.includes('completed') ||
    (quest.questData || '').includes('FOUND CAPRICA')
  );
}

export function isSectorItemVisible(
  item: Pick<SectorItem, 'itemKey' | 'itemData'>,
  isCapricaFinished = false,
): boolean {
  return !(isCapricaFinished && isCapricaQuestItem(item));
}

export function getSectorItemPresentation(
  item: Pick<SectorItem, 'itemKey' | 'itemData'>,
  hasCapricaQuest: boolean,
  isQuestFinished = false,
): SectorItemPresentation | null {
  if (!isCapricaQuestItem(item) || isQuestFinished) {
    return null;
  }

  return {
    title: 'QUEST ITEM',
    subtitle: hasCapricaQuest ? 'CAPRICA MAP FRAGMENT' : 'MYSTERIOUS TABLET',
    extra: 'CAPRICA QUEST',
    imageUrl: '/assets/images/quests/startablet.png',
    isQuestItem: true,
  };
}
