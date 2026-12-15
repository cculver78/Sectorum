import type { Ship, ShipClass } from '../../../models';

// These are hull-bound systems in the server's shipyard sale calculation.
export const SHIPYARD_BOUND_ITEM_KEYS = new Set([
  'itemEscapePod',
  'itemTrackerRemoval',
  'itemReregisterShip',
  'itemQuantumTunneler',
  'itemPlanetScanner',
  'itemCloakingDevice',
  'itemSpectrographicScanner',
  'itemGravityScanner',
  'itemReregisterName',
  'itemShipScanner',
  'itemWormDrive',
  'itemNavSentinel',
]);

export interface ShipSaleBreakdown {
  hullValue: number;
  boundEquipmentValue: number;
  carriedCredits: number;
  totalValue: number;
}

export function calculateShipSaleBreakdown(
  ship: Ship,
  shipClass: ShipClass | undefined,
  itemPrices: Record<string, unknown> = {},
): ShipSaleBreakdown {
  const hullValue = Math.floor((shipClass?.shipBaseCost ?? 0) * 0.5);
  const boundEquipmentValue = ship.inventory.reduce((total, item) => {
    if (!SHIPYARD_BOUND_ITEM_KEYS.has(item.itemKey)) return total;

    const unitPrice = Number(itemPrices[item.itemKey] ?? 0);
    const quantity = item.totalCount || item.count + item.damagedCount;
    return total + Math.floor(unitPrice * quantity * 0.5);
  }, 0);
  const carriedCredits = Math.max(0, Number(ship.credits) || 0);

  return {
    hullValue,
    boundEquipmentValue,
    carriedCredits,
    totalValue: hullValue + boundEquipmentValue + carriedCredits,
  };
}
