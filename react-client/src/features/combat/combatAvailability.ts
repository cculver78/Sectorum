import { Ship } from '../../models';
import { getEffectiveOwnership } from '../ship/shipOwnership';
import { isTrainingDrone } from '../sector/shipPresentation';

export function canShowAttack(ship: Ship, sector?: { safeZone: boolean } | null, currentShip?: Ship | null): boolean {
  const ownership = getEffectiveOwnership(ship);
  const tutorialTarget = isTrainingDrone(ship);

  if (sector?.safeZone && !tutorialTarget) {
    return false;
  }

  // You can't attack yourself or friendly corporate ships.
  // Unowned (disabled/NPC) usually aren't attacked unless they are active NPCs (like alien/police)
  // But wait, the backend allows attacking unowned disabled ships to destroy them if you want.
  // Generally, we don't present ATTACK on our own ships or our corp's ships.
  if (ownership.isFriendly) {
    return false;
  }

  const isOpenSpace = (candidate: Ship) => candidate.currentPortID === 0 && candidate.currentPlanetID === 0;

  // Ports are safe. Planet combat is an invasion action: both vessels must be
  // on the same planet and neither may be inside its citadel.
  if (ship.currentPortID > 0) {
    return false;
  }

  if (ship.currentPlanetID > 0) {
    return Boolean(
      currentShip
      && currentShip.currentPlanetID === ship.currentPlanetID
      && !currentShip.inCitadelOnCurrentPlanet
      && !ship.inCitadelOnCurrentPlanet,
    );
  }

  if (currentShip && !isOpenSpace(currentShip)) {
    return false;
  }

  // If the ship is disabled, you can still attack it to destroy it, but it might not be the primary action.
  return true;
}

export function canShowRaid(_ship: Ship): boolean {
  // Not implemented for this phase, but scaffolded.
  return false;
}
