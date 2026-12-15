import { describe, expect, it } from 'vitest';
import {
  getSectorItemPresentation,
  isCapricaQuestItem,
  isCapricaQuestFinished,
  isSectorItemVisible,
} from '../features/sector/sectorItemPresentation';

describe('sector item presentation', () => {
  it('identifies the server-generated Caprica custom marker as a quest item', () => {
    expect(isCapricaQuestItem({ itemKey: 'custom', itemData: 'caprica' })).toBe(true);
    expect(getSectorItemPresentation({ itemKey: 'custom', itemData: 'caprica' }, true)).toEqual({
      title: 'QUEST ITEM',
      subtitle: 'CAPRICA MAP FRAGMENT',
      extra: 'CAPRICA QUEST',
      imageUrl: '/assets/images/quests/startablet.png',
      isQuestItem: true,
    });
  });

  it('uses the tablet label before the Caprica quest is present in the quest store', () => {
    expect(getSectorItemPresentation({ itemKey: 'custom', itemData: 'caprica' }, false)?.subtitle)
      .toBe('MYSTERIOUS TABLET');
  });

  it('leaves owned defenses on the normal recovery path', () => {
    expect(getSectorItemPresentation({ itemKey: 'itemSentryMine', itemData: 'personal|defensive' }, true))
      .toBeNull();
  });

  it('detects when Caprica quest is finished via player or quest state', () => {
    // Player discovered Caprica
    expect(isCapricaQuestFinished([], { discoveredCaprica: true })).toBe(true);

    // Quest completed
    expect(
      isCapricaQuestFinished([
        { questKey: 'caprica', completed: true, questData: '' },
      ]),
    ).toBe(true);

    // Quest claimed
    expect(
      isCapricaQuestFinished([
        { questKey: 'caprica', completed: false, questData: 'claimed' },
      ]),
    ).toBe(true);

    // Quest data has FOUND CAPRICA
    expect(
      isCapricaQuestFinished([
        { questKey: 'caprica', completed: false, questData: 'FOUND CAPRICA' },
      ]),
    ).toBe(true);

    // Quest active and in-progress
    expect(
      isCapricaQuestFinished([
        { questKey: 'caprica', completed: false, questData: '123|45,67' },
      ]),
    ).toBe(false);

    // No Caprica quest
    expect(
      isCapricaQuestFinished([
        { questKey: 'tutorialpart1', completed: true, questData: 'claimed' },
      ]),
    ).toBe(false);
  });

  it('hides Caprica clues when the quest is finished', () => {
    const capricaClue = { itemKey: 'custom', itemData: 'caprica' };
    const sentryMine = { itemKey: 'itemSentryMine', itemData: '' };

    // Clue visible while quest is incomplete
    expect(isSectorItemVisible(capricaClue, false)).toBe(true);
    expect(getSectorItemPresentation(capricaClue, true, false)?.subtitle).toBe('CAPRICA MAP FRAGMENT');

    // Clue hidden when quest is finished
    expect(isSectorItemVisible(capricaClue, true)).toBe(false);
    expect(getSectorItemPresentation(capricaClue, true, true)).toBeNull();

    // Other sector items remain visible even when Caprica quest is finished
    expect(isSectorItemVisible(sentryMine, true)).toBe(true);
  });
});
