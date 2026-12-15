import type { Ship } from '../../models';

type ShipPresentationData = Pick<Ship, 'shipClassKey' | 'shipName' | 'owningPlayerName'> & {
  originalOwnerName?: string;
};

/**
 * The tutorial drone is persisted as a special ship class, but it uses the
 * standard Galactic Marauder artwork. Keep the special-case identification in
 * one place so sector and contact views present the same target.
 */
export function isTrainingDrone(ship: ShipPresentationData): boolean {
  const shipClassKey = (ship.shipClassKey || '').toLowerCase();
  const shipName = (ship.shipName || '').toLowerCase();
  const originalOwnerName = (ship.originalOwnerName || '').toLowerCase();

  return shipClassKey === 'trainingdrone'
    || shipName.includes('training drone')
    || originalOwnerName.includes('malfunctioning drone');
}

export function getShipImageUrl(ship: ShipPresentationData): string {
  if (ship.owningPlayerName?.startsWith('Alien (')) {
    const alienSpecies = ship.owningPlayerName.replace('Alien (', '').replace(')', '').toLowerCase();
    return `/assets/images/aliens/${alienSpecies}_common.png`;
  }

  const imageKey = isTrainingDrone(ship)
    ? 'galacticmarauder'
    : (ship.shipClassKey || 'ship').toLowerCase().replace(/\s/g, '');

  return `/assets/images/ships/${imageKey}.png`;
}
