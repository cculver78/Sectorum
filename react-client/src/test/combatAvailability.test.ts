import { describe, expect, it } from 'vitest';
import { canShowAttack } from '../features/combat/combatAvailability';
import type { Ship } from '../models';

const openSpaceShip = (overrides: Partial<Ship> = {}): Ship => ({
  shipID: 12,
  galaxyID: 1,
  owningPlayerID: 0,
  shipClassKey: 'trainingdrone',
  shipName: 'Training Drone',
  locationType: 1, currentSectorNumber: 12,
  currentPortID: 0,
  currentPlanetID: 0,
  totalHolds: 20,
  fuelHolds: 0,
  organicsHolds: 0,
  equipmentHolds: 0,
  colonistHolds: 0,
  fighters: 5,
  shields: 0,
  credits: 0,
  disabled: false,
  piloted: true,
  inventory: [],
  owningCorporationID: 0,
  owningCorporationName: '',
  owningPlayerName: '',
  ...overrides,
});

describe('combat availability', () => {
  it('allows the First Flight training drone to be attacked in a safe zone', () => {
    const playerShip = openSpaceShip({ shipID: 1, shipClassKey: 'galacticmarauder', shipName: 'Player Ship', owningPlayerID: 99 });

    expect(canShowAttack(openSpaceShip(), { safeZone: true }, playerShip)).toBe(true);
  });

  it('continues to hide ordinary ship attacks in a safe zone', () => {
    const target = openSpaceShip({ shipClassKey: 'galacticmarauder', shipName: 'Ordinary Ship', owningPlayerID: 99 });
    const playerShip = openSpaceShip({ shipID: 1, shipClassKey: 'galacticmarauder', shipName: 'Player Ship', owningPlayerID: 99 });

    expect(canShowAttack(target, { safeZone: true }, playerShip)).toBe(false);
  });
});
