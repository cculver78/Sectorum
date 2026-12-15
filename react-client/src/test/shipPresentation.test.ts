import { describe, expect, it } from 'vitest';
import { parseShip } from '../models';
import { getShipImageUrl, isTrainingDrone } from '../features/sector/shipPresentation';

describe('training drone presentation', () => {
  it('maps the special training drone class to the Galactic Marauder artwork', () => {
    const ship = parseShip({
      shipClassKey: 'trainingdrone',
      shipName: 'Training Drone',
      owningPlayerName: '',
    });

    expect(isTrainingDrone(ship)).toBe(true);
    expect(getShipImageUrl(ship)).toBe('/assets/images/ships/galacticmarauder.png');
    expect(ship.originalOwnerName).toBe('');
  });

  it('recognizes legacy drone records by their original owner marker', () => {
    const ship = parseShip({
      shipClassKey: 'galacticmarauder',
      shipName: 'Rogue Training Target',
      originalOwnerName: 'Malfunctioning Drone',
      owningPlayerName: '',
    });

    expect(isTrainingDrone(ship)).toBe(true);
    expect(getShipImageUrl(ship)).toBe('/assets/images/ships/galacticmarauder.png');
  });
});
