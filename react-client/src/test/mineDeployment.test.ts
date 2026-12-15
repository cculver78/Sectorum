import { describe, expect, it } from 'vitest';
import {
  calculateFighterToll,
  calculateSentryMineDetonation,
  getMineCountInSector,
  getMineSectorLimit,
} from '../features/sector-actions/sectorActionHelpers';
import type { Sector } from '../models';

describe('mine deployment limits', () => {
  it('uses the configured galaxy limit and the protected-ring reduction', () => {
    expect(getMineSectorLimit(99, 0)).toBe(99);
    expect(getMineSectorLimit(99, 1)).toBe(9);
  });

  it('counts mine quantities rather than the number of mine stacks', () => {
    const sector = {
      sectorItems: [
        { itemKey: 'itemSentryMine', itemCount: 60 },
        { itemKey: 'itemTrackingMine', itemCount: 30 },
        { itemKey: 'itemFighter', itemCount: 500 },
      ],
    } as Sector;

    expect(getMineCountInSector(sector)).toBe(90);
    expect(getMineSectorLimit(99, sector.ring) - getMineCountInSector(sector)).toBe(9);
  });
});

describe('fighter toll preview', () => {
  it('matches the server toll-per-fighter formula', () => {
    expect(calculateFighterToll(25_000, 5)).toBe(125_000);
    expect(calculateFighterToll(0, 5)).toBe(0);
  });
});

describe('sentry mine detonation preview', () => {
  it('matches the configured server ratio and per-mine raw damage', () => {
    expect(calculateSentryMineDetonation(50, 50, 20)).toEqual({
      detonations: 25,
      damage: 500,
      remaining: 25,
      singleMineChance: false,
    });
    expect(calculateSentryMineDetonation(51, 50, 20).detonations).toBe(25);
  });

  it('identifies the server random-roll behavior for a single mine', () => {
    expect(calculateSentryMineDetonation(1, 50, 20)).toEqual({
      detonations: 1,
      damage: 20,
      remaining: 0,
      singleMineChance: true,
    });
  });
});
