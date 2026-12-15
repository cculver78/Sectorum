import { describe, expect, it } from 'vitest';
import type { AlienClass, Player, Ship } from '../models';
import { getAlienRelationship } from '../features/alien/alienRelationship';

const alien = {
  alienClassKey: 'zorax', alienClassName: 'Zorax', alignment: 'neutral', artifactsWanted: '',
} as AlienClass;

function playerWith(ship: Ship): Player {
  return {
    playerID: 1, currentShipID: ship.shipID, enemyAliens: 'zorax', tradeAllies: '',
    alignment: 0, experience: 200, ships: { [ship.shipID]: ship },
  } as Player;
}

function shipWithInventory(inventory: Ship['inventory']): Ship {
  return { shipID: 7, inventory } as Ship;
}

describe('alien relationship presentation', () => {
  it('keeps enemy standing visible while a resonator modifies current behavior', () => {
    const ship = shipWithInventory([{ inventoryID: 1, itemKey: 'artifactCosmicResonator', itemDetails: '', count: 1, damagedCount: 0, totalCount: 1 }]);
    const result = getAlienRelationship(playerWith(ship), alien, ship);
    expect(result.underlying).toBe('hostile');
    expect(result.effective).toBe('friendly');
    expect(result.modifiers).toContain('Cosmic Resonator pacification');
  });

  it('identifies species crew protection without hiding enemy standing', () => {
    const ship = shipWithInventory([{ inventoryID: 2, itemKey: 'crewScienceOfficer', itemDetails: 'Officer profile: zorax', count: 1, damagedCount: 0, totalCount: 1 }]);
    const result = getAlienRelationship(playerWith(ship), alien, ship);
    expect(result.underlying).toBe('hostile');
    expect(result.effective).toBe('friendly');
    expect(result.modifiers).toContain('Zorax crew member aboard');
  });
});
