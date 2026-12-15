import type { InventoryItem, Ship, ShipClass } from '../../../models';

export interface StardockEquipmentCatalogItem {
  itemKey: string;
  name: string;
  description: string;
  purchaseLimit: number;
}

/**
 * The purchase limit is the largest quantity the React control offers in one
 * request. A null hardLimit means the server has no class-specific inventory
 * cap for that item; the server's per-command quantity validation still
 * applies.
 */
export interface StardockEquipmentLimit {
  supported: boolean;
  purchaseAllowed: boolean;
  hardLimit: number | null;
  purchaseLimit: number;
  disabledReason?: string;
}

export interface InventorySummary {
  currentAmount: number;
  saleInventory?: InventoryItem;
}

export const EQUIPMENT_CATALOG: StardockEquipmentCatalogItem[] = [
  { itemKey: 'itemGravityScanner', name: 'Gravity Scanner', description: 'Detects gravitational anomalies and hidden caches in adjacent sectors.', purchaseLimit: 1 },
  { itemKey: 'itemMarkerBeacon', name: 'Marker Beacon', description: 'Deploy in a sector to tag it with a persistent message.', purchaseLimit: 10 },
  { itemKey: 'itemCloakingDevice', name: 'Cloaking Device', description: 'Hide and seek champion of the galaxy!\nBecome invisible when activated.', purchaseLimit: 1 },
  { itemKey: 'itemBloomMissile', name: 'Bloom Missile', description: 'Real estate development at the speed of light.', purchaseLimit: 10 },
  { itemKey: 'itemSubspaceProbeMini', name: 'Subspace Probe Mini', description: 'The budget hyperspace scout - saving on CPU power so you can afford it. 5 hop max. Completely random.', purchaseLimit: 10 },
  { itemKey: 'itemSubspaceProbeCarbon', name: 'Subspace Probe Carbon', description: 'The capable hyperspace scout - just don\'t expect it to win any fights. 5 new sectors.', purchaseLimit: 10 },
  { itemKey: 'itemSubspaceProbeNitro', name: 'Subspace Probe Nitro', description: 'The smart hyperspace scout. 10 new sectors. Wormhole capable.', purchaseLimit: 10 },
  { itemKey: 'itemSubspaceProbeBlade', name: 'Subspace Probe Blade', description: 'The ultimate hyperspace scout for luxury buyers. 20 new sectors. Wormhole capable.', purchaseLimit: 10 },
  { itemKey: 'itemPlanetScanner', name: 'Planet Scanner', description: 'Avoid Ion Cannon surprises and know if a planet is friend or foe!', purchaseLimit: 1 },
  { itemKey: 'itemTrackingMine', name: 'Tracking Mine', description: 'Silent but clingy - a perfect trap for your nosy competitors.', purchaseLimit: 10 },
  { itemKey: 'itemSentryMine', name: 'Sentry Mine', description: 'The only explosives that come with a \'Do Not Disturb\' sign for friends!', purchaseLimit: 10 },
  { itemKey: 'itemSpectrographicScanner', name: 'Spectrographic Scanner', description: 'See the galaxy without the pesky space travel.', purchaseLimit: 1 },
  { itemKey: 'itemEscapePod', name: 'Escape Pod', description: 'Your \'Plan B\' for when \'Plan A\' turns into \'Plan OMG!\'', purchaseLimit: 1 },
  { itemKey: 'itemMineDisruptor', name: 'Mine Disruptor', description: 'Turns a minefield into a walk in the park... without the mines.', purchaseLimit: 10 },
  { itemKey: 'itemPhotonMissile', name: 'Photon Missile', description: 'Why destroy when you can simply disarm with style?', purchaseLimit: 10 },
  { itemKey: 'itemShipScanner', name: 'Ship Scanner', description: 'Because in space, it\'s not stalking, it\'s strategic awareness!', purchaseLimit: 1 },
  { itemKey: 'itemWormDrive', name: 'Worm Drive', description: 'Travel so fast, you\'ll beat your own goodbye wave.', purchaseLimit: 1 },
  { itemKey: 'itemQuantumTunneler', name: 'Quantum Tunneler', description: 'Making sure your shortcut doesn\'t become a short circuit!', purchaseLimit: 1 },
  { itemKey: 'itemNavSentinel', name: 'Nav Sentinel', description: 'Warns before you warp into danger. Requires a Gravity or Spectrographic Scanner.', purchaseLimit: 1 },
  { itemKey: 'itemRedMatterDevice', name: 'Red Matter Device', description: 'Obliterate planets or yourself - talk about versatile!', purchaseLimit: 1 },
];

const SINGLE_PURCHASE_ITEMS = new Set([
  'itemgravityscanner',
  'itemspectrographicscanner',
  'itemplanetscanner',
  'itemshipscanner',
  'itemwormdrive',
  'itemescapepod',
  'itemquantumtunneler',
  'itemnavsentinel',
]);

function positiveInteger(value: number | undefined): number {
  const numericValue = Number(value ?? 0);
  return Number.isFinite(numericValue) && numericValue > 0 ? Math.floor(numericValue) : 0;
}

function hardLimit(value: number): number | null {
  return value > 0 ? value : null;
}

function hasInventory(ship: Ship, itemKey: string): boolean {
  return ship.inventory?.some((item) => (
    item.itemKey.toLowerCase() === itemKey.toLowerCase() && item.count > 0
  )) ?? false;
}

/**
 * Mirrors ShipClass.getInventoryItemMax and the class eligibility checks used
 * by the classic client. Zero for a listed class capacity means no hard cap,
 * except mines, where zero means that the class cannot carry mines.
 */
export function getStardockEquipmentLimit(
  itemKey: string,
  shipClass: ShipClass | undefined,
  ship: Ship,
  purchaseLimit = 1,
): StardockEquipmentLimit {
  const key = itemKey.toLowerCase();
  const requestedPurchaseLimit = Math.max(1, positiveInteger(purchaseLimit));

  if (!shipClass) {
    return {
      supported: false,
      purchaseAllowed: false,
      hardLimit: null,
      purchaseLimit: 0,
      disabledReason: 'Ship class limits are still loading.',
    };
  }

  const classKey = shipClass.key.toLowerCase();
  const maxMines = positiveInteger(shipClass.maxMines);
  let supported = true;
  let purchaseAllowed = true;
  let itemHardLimit: number | null = null;
  let disabledReason: string | undefined;

  if (SINGLE_PURCHASE_ITEMS.has(key)) {
    itemHardLimit = 1;
  } else if (key === 'itemmarkerbeacon') {
    itemHardLimit = hardLimit(positiveInteger(shipClass.maxMarkerBeacons));
  } else if (key === 'itembloommissile') {
    itemHardLimit = hardLimit(positiveInteger(shipClass.maxBloomMissiles));
  } else if (key === 'itemsentrymine' || key === 'itemtrackingmine') {
    supported = maxMines > 0;
    itemHardLimit = hardLimit(maxMines);
    if (!supported) disabledReason = 'This ship class cannot carry mines.';
  } else if (key === 'itemredmatterdevice') {
    itemHardLimit = hardLimit(positiveInteger(shipClass.maxRedMatterDevices));
  }

  if (key === 'itemphotonmissile' && !shipClass.photonMissiles) {
    supported = false;
    disabledReason = 'This ship class cannot use photon missiles.';
  } else if (key === 'itemgravityscanner' && !(shipClass.longRangeScan || classKey === 'escapepod')) {
    supported = false;
    disabledReason = 'This ship class cannot use a gravity scanner.';
  } else if (key === 'itemspectrographicscanner' && !shipClass.longRangeScan) {
    supported = false;
    disabledReason = 'This ship class cannot use a spectrographic scanner.';
  } else if (key === 'itemwormdrive' && !shipClass.wormDrive) {
    supported = false;
    disabledReason = 'This ship class cannot use a worm drive.';
  } else if (key === 'itemescapepod' && !shipClass.defaultEscapePod) {
    supported = false;
    disabledReason = 'This ship class cannot use an escape pod.';
  }

  if (key === 'itemgravityscanner' && hasInventory(ship, 'itemSpectrographicScanner')) {
    purchaseAllowed = false;
    disabledReason = 'A spectrographic scanner already provides gravity scans.';
  } else if (key === 'itemnavsentinel'
    && !hasInventory(ship, 'itemGravityScanner')
    && !hasInventory(ship, 'itemSpectrographicScanner')) {
    purchaseAllowed = false;
    disabledReason = 'Requires a gravity or spectrographic scanner.';
  }

  return {
    supported,
    purchaseAllowed: supported && purchaseAllowed,
    hardLimit: itemHardLimit,
    purchaseLimit: requestedPurchaseLimit,
    disabledReason,
  };
}

/** Aggregate duplicate rows so the client never offers a purchase beyond the ship's actual total. */
export function summarizeInventory(ship: Ship, itemKey: string): InventorySummary {
  const matchingItems = (ship.inventory ?? []).filter((item) => (
    item.itemKey.toLowerCase() === itemKey.toLowerCase()
  ));
  const currentAmount = matchingItems.reduce((total, item) => (
    total + Math.max(0, positiveInteger(item.totalCount))
  ), 0);
  const saleInventory = matchingItems.find((item) => positiveInteger(item.totalCount) > 0);

  return { currentAmount, saleInventory };
}
