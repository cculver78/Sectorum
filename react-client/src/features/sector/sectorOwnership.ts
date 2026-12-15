import type { PlanetSummary, SectorItem, Ship } from '../../models';

/**
 * Sector items retain the legacy ownership marker in itemData. The backend
 * also sends the corporation name, but the marker is the authoritative way
 * to distinguish a corporate stack from a personal stack when both belong
 * to the same player.
 */
export function isCorporateSectorItem(item: Pick<SectorItem, 'itemData'>): boolean {
  return item.itemData.toLowerCase().includes('corporate');
}

export function getSectorItemOwnerLabel(
  item: Pick<SectorItem, 'itemData' | 'owningPlayerName' | 'owningCorporationName'>,
): string {
  if (isCorporateSectorItem(item)) {
    return item.owningCorporationName ? `CORP: ${item.owningCorporationName}` : 'CORPORATE';
  }

  return item.owningPlayerName;
}

export function getPlanetOwnerLabel(
  planet: Pick<PlanetSummary, 'owningPlayerName' | 'owningCorporationID' | 'owningCorporationName'>,
): string {
  if (planet.owningCorporationID > 0 || planet.owningCorporationName) {
    return planet.owningCorporationName
      ? `CORP: ${planet.owningCorporationName}`
      : `CORP #${planet.owningCorporationID}`;
  }

  return planet.owningPlayerName;
}

export function getShipOwnerLabel(
  ship: Pick<Ship, 'owningPlayerID' | 'owningPlayerName' | 'owningCorporationID' | 'owningCorporationName'>,
  activePlayerID?: number,
): string {
  if (ship.owningCorporationID > 0) {
    return ship.owningCorporationName
      ? `CORP: ${ship.owningCorporationName}`.toUpperCase()
      : 'CORPORATE';
  }

  if (activePlayerID !== undefined && ship.owningPlayerID === activePlayerID) {
    return 'YOUR SHIP';
  }

  return ship.owningPlayerName ? ship.owningPlayerName.toUpperCase() : 'UNOWNED';
}
