import { describe, expect, it } from 'vitest';
import { getPersonalAssetRows, type PersonalSectorAsset } from '../features/profile/PersonalAssetsView';

const asset = (overrides: Partial<PersonalSectorAsset>): PersonalSectorAsset => ({
  sectorItemID: 1,
  sectorNumber: 10,
  itemKey: 'fighters',
  itemCount: 1,
  itemData: 'personal|defensive',
  ...overrides,
});

describe('personal asset registry', () => {
  it('excludes corporate fighters while retaining personal fighter modes', () => {
    expect(getPersonalAssetRows([
      asset({ sectorNumber: 10, itemCount: 25, itemData: 'personal|offensive' }),
      asset({ sectorNumber: 10, itemCount: 50, itemData: 'corporate|defensive' }),
      asset({ sectorNumber: 11, itemCount: 5, itemData: 'personal|toll' }),
    ], 'fighters')).toEqual([
      { sector: 10, count: 25, type: 'Offensive' },
      { sector: 11, count: 5, type: 'Toll' },
    ]);
  });

  it('excludes corporate mines from the personal mine registry', () => {
    expect(getPersonalAssetRows([
      asset({ itemKey: 'itemTrackingMine', itemData: 'personal', itemCount: 3 }),
      asset({ itemKey: 'itemSentryMine', itemData: 'corporate', itemCount: 7 }),
    ], 'mines')).toEqual([
      { sector: 10, count: 3, type: 'Tracking' },
    ]);
  });
});
