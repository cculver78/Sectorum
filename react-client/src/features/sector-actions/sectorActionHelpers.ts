import { InventoryItem, Ship, Sector } from '../../models';

export function isImperialSpace(sector: Sector): boolean {
  return sector.territoryID === 1;
}

export function isRestrictedSpace(sector: Sector): boolean {
  // Assuming territoryID 1 is Imperial and territoryID 2 is Safe Zone
  // Will need to verify if there are other restricted spaces, but plan specifies imperial or safe zone.
  return sector.territoryID === 1 || sector.territoryID === 2;
}

export function canShipClassHaveItem(shipClass: any, itemKey: string): boolean {
  if (!shipClass) return false;

  if (itemKey === 'itemPhotonMissile') {
    return !!shipClass.photonMissiles;
  } else if (itemKey === 'itemGravityScanner') {
    return !!shipClass.longRangeScan || shipClass.key === 'escapepod';
  } else if (itemKey === 'itemSpectrographicScanner') {
    return !!shipClass.longRangeScan;
  } else if ((itemKey === 'itemSentryMine' || itemKey === 'itemTrackingMine') && shipClass.maxMines === 0) {
    return false;
  } else if (itemKey === 'itemWormDrive') {
    return !!shipClass.wormDrive;
  } else if (itemKey === 'itemEscapePod') {
    return !!shipClass.defaultEscapePod;
  } else {
    return true;
  }
}

export function getInventoryItem(ship: Ship, itemKey: string): InventoryItem | null {
  return ship.inventory?.find((item: InventoryItem) => item.itemKey === itemKey) || null;
}

export function getInventoryCount(ship: Ship, itemKey: string): number {
  const item = getInventoryItem(ship, itemKey);
  return item ? item.count : 0;
}

export function getMineSectorLimit(configuredLimit: number, ring: number): number {
  const baseLimit = Number.isFinite(configuredLimit) && configuredLimit > 0
    ? Math.floor(configuredLimit)
    : 99;
  return ring === 1 ? Math.floor(baseLimit * 0.1) : baseLimit;
}

export function getMineCountInSector(sector: Sector): number {
  return sector.sectorItems
    .filter((item) => item.itemKey === 'itemSentryMine' || item.itemKey === 'itemTrackingMine')
    .reduce((total, item) => total + Math.max(0, item.itemCount), 0);
}

export function calculateFighterToll(fighterCount: number, tollPerFighter: number): number {
  const count = Number.isFinite(fighterCount) ? Math.max(0, Math.floor(fighterCount)) : 0;
  const rate = Number.isFinite(tollPerFighter) ? Math.max(0, Math.floor(tollPerFighter)) : 0;
  return count * rate;
}

export interface SentryMineDetonationPreview {
  detonations: number;
  damage: number;
  remaining: number;
  singleMineChance: boolean;
}

export function calculateSentryMineDetonation(
  mineCount: number,
  explosionRatio: number,
  damagePerMine: number,
): SentryMineDetonationPreview {
  const count = Number.isFinite(mineCount) ? Math.max(0, Math.floor(mineCount)) : 0;
  const ratio = Number.isFinite(explosionRatio) ? Math.min(100, Math.max(0, explosionRatio)) : 0;
  const perMine = Number.isFinite(damagePerMine) ? Math.max(0, Math.floor(damagePerMine)) : 0;
  const singleMineChance = count === 1;
  const detonations = singleMineChance ? 1 : Math.floor(count * ratio / 100);

  return {
    detonations,
    damage: detonations * perMine,
    remaining: count - detonations,
    singleMineChance,
  };
}
