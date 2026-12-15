import { describe, expect, it } from 'vitest';
import { getPlanetOwnerLabel, getSectorItemOwnerLabel, isCorporateSectorItem } from '../features/sector/sectorOwnership';

describe('sector ownership labels', () => {
  it('uses the corporation for corporate sector items even when the player is also present', () => {
    const item = {
      itemData: 'corporate|defensive',
      owningPlayerName: 'Dark Helmet',
      owningCorporationName: 'Spaceballs',
    };

    expect(isCorporateSectorItem(item)).toBe(true);
    expect(getSectorItemOwnerLabel(item)).toBe('CORP: Spaceballs');
  });

  it('keeps personal sector items attributed to the player', () => {
    expect(getSectorItemOwnerLabel({
      itemData: 'personal|toll',
      owningPlayerName: 'Dark Helmet',
      owningCorporationName: 'Spaceballs',
    })).toBe('Dark Helmet');
  });

  it('labels corporate planets with their corporation name', () => {
    expect(getPlanetOwnerLabel({
      owningPlayerName: '',
      owningCorporationID: 42,
      owningCorporationName: 'Spaceballs',
    })).toBe('CORP: Spaceballs');
  });
});
