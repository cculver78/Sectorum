import { Ship } from '../../models';
import { getEffectiveOwnership } from './shipOwnership';
import { usePlayerStore, useSectorStore } from '../../state/stores';

type ShipAction = 'BOARD' | 'TOW';

function shipsAreCoLocated(first: Ship, second: Ship): boolean {
  return first.currentSectorNumber === second.currentSectorNumber
    && first.currentPortID === second.currentPortID
    && first.currentPlanetID === second.currentPlanetID;
}

function describeShipLocation(ship: Ship): string {
  const sector = useSectorStore.getState().sector;
  if (ship.currentPortID > 0) {
    const port = sector?.port?.portID === ship.currentPortID ? sector.port : null;
    return `docked at ${port?.portName || `port #${ship.currentPortID}`}`;
  }
  if (ship.currentPlanetID > 0) {
    const planet = sector?.planets.find((candidate) => candidate.planetID === ship.currentPlanetID);
    return `landed on ${planet?.planetName || `planet #${ship.currentPlanetID}`}`;
  }
  return `in open space in sector #${ship.currentSectorNumber}`;
}

export function getShipLocationRestriction(ship: Ship, action: ShipAction): string | null {
  const player = usePlayerStore.getState().player;
  const myShip = player?.ships[String(player.currentShipID)];
  if (!player || !myShip || ship.shipID === player.currentShipID || shipsAreCoLocated(myShip, ship)) {
    return null;
  }

  return `${action === 'BOARD' ? 'Boarding' : 'Towing'} requires both ships to share the same location. `
    + `Your ship is ${describeShipLocation(myShip)}; the target is ${describeShipLocation(ship)}.`;
}

export function getBoardRestriction(ship: Ship): string | null {
  const player = usePlayerStore.getState().player;
  if (!player) return 'BOARD is unavailable until your player state has loaded.';
  if (ship.shipID === player.currentShipID) return 'You are already aboard this ship.';

  const myShip = player.ships[String(player.currentShipID)];
  if (!myShip) return 'BOARD is unavailable because your current ship is unavailable.';

  const locationRestriction = getShipLocationRestriction(ship, 'BOARD');
  if (locationRestriction) return locationRestriction;
  if (ship.piloted) return 'BOARD is unavailable while the target ship is piloted.';

  const ownership = getEffectiveOwnership(ship);
  if (
    ownership.type === 'personalOwner'
    || ownership.type === 'corporateOwner'
    || ownership.type === 'friendlyCorporate'
    || ownership.type === 'unowned'
    || ship.disabled
    || ship.owningPlayerID > 0
  ) {
    return null;
  }

  return 'BOARD is unavailable for this target ship.';
}

export function canShowBoard(ship: Ship): boolean {
  const ownership = getEffectiveOwnership(ship);
  const player = usePlayerStore.getState().player;

  if (!player) return false;

  // We cannot board the ship we are already piloting
  if (ship.shipID === player.currentShipID) return false;

  // The server only permits boarding an unmanned hull. Keeping this out of
  // the contact actions prevents the generic BOARDING FAILED: 0 response.
  if (ship.piloted) return false;

  const myShip = player.ships[String(player.currentShipID)];
  if (!myShip || !shipsAreCoLocated(myShip, ship)) return false;

  // We can board our own ships, corporate ships, or unowned (disabled) ships.
  // The server ultimately decides if the password check succeeds or if boarding is valid.
  if (ownership.type === 'personalOwner' || ownership.type === 'corporateOwner' || ownership.type === 'friendlyCorporate') {
    return true;
  }

  if (ownership.type === 'unowned' || ship.disabled) {
    return true;
  }

  // Active enemy ships typically cannot be boarded unless captured or explicitly allowed by the backend (like with a password).
  // But Sectorum lets you TRY to board any ship if you have the password.
  // We'll show the button if it's a player ship, but typically not for active alien NPCs unless disabled.
  return ship.owningPlayerID > 0 || ship.disabled;
}

export function getTowRestriction(ship: Ship): string | null {
  const player = usePlayerStore.getState().player;
  if (!player) return 'TOW is unavailable until your player state has loaded.';
  if (ship.shipID === player.currentShipID) return 'You cannot tow your current ship.';

  const myShip = player.ships[String(player.currentShipID)];
  if (!myShip) return 'TOW is unavailable because your current ship is unavailable.';

  const locationRestriction = getShipLocationRestriction(ship, 'TOW');
  if (locationRestriction) return locationRestriction;

  if (myShip.towingShipID || myShip.beingTowedByShipID) {
    return 'TOW is unavailable because your current ship is already in a tow relationship.';
  }

  if (ship.towingShipID) {
    return 'TOW is unavailable because the target ship is already towing another ship.';
  }

  if (ship.beingTowedByShipID) {
    return 'TOW is unavailable because the target ship is already being towed.';
  }

  return null;
}

export function canShowTow(ship: Ship): boolean {
  return getTowRestriction(ship) === null;
}

export function canShowReleaseTow(ship: Ship, myShip: Ship): boolean {
  if (!myShip || !myShip.towingShipID) return false;
  return myShip.towingShipID === ship.shipID;
}

export function canShowTransfer(ship: Ship, currentShip?: Ship | null): boolean {
  const ownership = getEffectiveOwnership(ship);
  const player = usePlayerStore.getState().player;

  if (!player) return false;
  if (ship.shipID === player.currentShipID) return false;

  if (currentShip && (
    currentShip.currentSectorNumber !== ship.currentSectorNumber
    || currentShip.currentPortID !== ship.currentPortID
    || currentShip.currentPlanetID !== ship.currentPlanetID
  )) {
    return false;
  }

  // Transfers are generally allowed between friendly ships (owned by player or corp)
  // or disabled ships you've captured.
  return ownership.isFriendly || ownership.type === 'unowned';
}
