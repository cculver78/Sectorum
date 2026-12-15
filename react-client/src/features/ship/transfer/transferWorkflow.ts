import { type InventoryItem, Ship } from '../../../models';
import { SectorumApi } from '../../../api/client';
import { useTransferStore } from '../../../stores/useTransferStore';
import { usePlayerStore, useSectorStore } from '../../../state/stores';
import { formatEntityKey, formatItemDetails } from '../../../utils/formatters';

export interface TransferWorkflowResult {
  success: boolean;
  message?: string;
  itemsAttempted: number;
  itemsSucceeded: number;
}

// These are the same movable inventory families exposed by the legacy client.
// Ship-bound systems (escape pods, scanners, drives, etc.) must stay on the
// source hull; sending them to the transfer command produces the generic "0"
// response and stops a mass transfer.
const TRANSFERABLE_ITEM_PREFIXES = [
  'itemsubspaceprobemini',
  'itemsubspaceprobecarbon',
  'itemsubspaceprobenitro',
  'itemsubspaceprobeblade',
  'itembloommissile',
  'itemsentrymine',
  'itemmarkerbeacon',
  'itemredmatterdevice',
  'itemphotonmissile',
  'itemcloakingdevice',
  'itemminedisruptor',
  'itembumperstickersol',
] as const;

const TRANSFERABLE_SCALAR_ITEMS = new Set(['fuel', 'organics', 'equipment', 'colonist', 'fighter', 'shield', 'credit']);
const HOLD_SCALAR_ITEMS = new Set(['fuel', 'organics', 'equipment', 'colonist']);

const TRANSFER_SCALAR_NAMES: Record<string, string> = {
  fuel: 'Fuel',
  organics: 'Organics',
  equipment: 'Equipment',
  colonist: 'Colonists',
  fighter: 'Fighters',
  shield: 'Shields',
  credit: 'Credits',
};

export interface TransferItemPresentation {
  name: string;
  description: string;
  power?: string;
}

export type TransferItemCategory =
  | 'cargo'
  | 'combat'
  | 'crew'
  | 'artifact'
  | 'trade-good'
  | 'equipment'
  | 'credits';

export const TRANSFER_ITEM_CATEGORY_ORDER: TransferItemCategory[] = [
  'credits',
  'combat',
  'crew',
  'artifact',
  'cargo',
  'trade-good',
  'equipment',
];

const TRANSFER_ITEM_CATEGORY_LABELS: Record<TransferItemCategory, string> = {
  cargo: 'Commodities',
  combat: 'Fighters & Shields',
  crew: 'Crew',
  artifact: 'Artifacts',
  'trade-good': 'Trade Goods',
  equipment: 'Portable Equipment',
  credits: 'Credits',
};

export function getTransferItemPresentation(item: InventoryItem): TransferItemPresentation {
  const normalizedKey = item.itemKey.toLowerCase();
  const scalarName = TRANSFER_SCALAR_NAMES[normalizedKey];
  if (scalarName) {
    return { name: scalarName, description: '' };
  }

  const formatted = formatItemDetails(item.itemKey, item.itemDetails);
  if (normalizedKey.startsWith('crew')) {
    const role = formatEntityKey(item.itemKey);
    const parts = item.itemDetails.split('|').map((part) => part.trim());
    const crewName = parts[0] || '';
    const hasDistinctName = crewName.length > 0 && crewName.toLowerCase() !== role.toLowerCase();
    return {
      name: hasDistinctName ? `${role} (${crewName})` : role,
      description: parts.length > 1 ? parts[1] : '',
    };
  }

  // Some legacy artifact records contain only Name|Description. The shared
  // formatter preserves the key as a useful fallback for other screens, but
  // the transfer list should show the player-facing artifact name directly.
  const artifactParts = item.itemDetails.split('|');
  if (normalizedKey.startsWith('artifact') && artifactParts.length >= 2 && artifactParts.length < 4) {
    const [name, ...descriptionParts] = artifactParts;
    const cleanName = name.trim().replace(/^Artifact\s+/i, '');
    return {
      name: cleanName || formatted.name.replace(/^Artifact\s+/i, ''),
      description: descriptionParts.join(' — ').trim(),
    };
  }

  if (normalizedKey.startsWith('artifact')) {
    return {
      ...formatted,
      name: formatted.name.replace(/^Artifact\s+/i, ''),
    };
  }

  return formatted;
}

export function isTransferableInventoryItem(itemKey: string): boolean {
  const normalizedKey = itemKey.toLowerCase();
  return normalizedKey.startsWith('tradegood')
    || normalizedKey.startsWith('artifact')
    || normalizedKey.startsWith('crew')
    || TRANSFERABLE_ITEM_PREFIXES.some((prefix) => normalizedKey.startsWith(prefix));
}

export function getTransferItemCategory(item: InventoryItem): TransferItemCategory {
  const normalizedKey = item.itemKey.trim().toLowerCase();

  if (normalizedKey === 'credit' || normalizedKey === 'credits') return 'credits';
  if (normalizedKey === 'fighter' || normalizedKey === 'shield') return 'combat';
  if (HOLD_SCALAR_ITEMS.has(normalizedKey)) return 'cargo';
  if (normalizedKey.startsWith('crew')) return 'crew';
  if (normalizedKey.startsWith('artifact')) return 'artifact';
  if (normalizedKey.startsWith('tradegood')) return 'trade-good';
  return 'equipment';
}

export function getTransferItemCategoryLabel(category: TransferItemCategory): string {
  return TRANSFER_ITEM_CATEGORY_LABELS[category];
}

export interface TransferItemGroup {
  category: TransferItemCategory;
  items: InventoryItem[];
}

/** Sorts inventory rows by the player-facing name while keeping duplicate records stable. */
export function sortTransferableItems(items: InventoryItem[]): InventoryItem[] {
  return [...items].sort((left, right) => {
    const nameOrder = getTransferItemPresentation(left).name.localeCompare(
      getTransferItemPresentation(right).name,
      undefined,
      { numeric: true, sensitivity: 'base' },
    );
    if (nameOrder !== 0) return nameOrder;

    const keyOrder = left.itemKey.localeCompare(right.itemKey, undefined, { sensitivity: 'base' });
    if (keyOrder !== 0) return keyOrder;
    return left.inventoryID - right.inventoryID;
  });
}

/** Groups already-eligible rows in the same order used by ship transfers. */
export function groupTransferableItems(items: InventoryItem[]): TransferItemGroup[] {
  const sortedItems = sortTransferableItems(items);
  return TRANSFER_ITEM_CATEGORY_ORDER
    .map((category) => ({
      category,
      items: sortedItems.filter((item) => getTransferItemCategory(item) === category),
    }))
    .filter((group) => group.items.length > 0);
}

function scalarItem(itemKey: string, count: number): InventoryItem | null {
  return count > 0
    ? {
        itemKey,
        count,
        inventoryID: 0,
        itemDetails: '',
        damagedCount: 0,
        totalCount: count,
      }
    : null;
}

/** Returns only cargo and inventory that the server permits to move. */
export function getTransferableItems(ship: Ship): InventoryItem[] {
  const scalarItems = [
    scalarItem('fuel', ship.fuelHolds),
    scalarItem('organics', ship.organicsHolds),
    scalarItem('equipment', ship.equipmentHolds),
    scalarItem('colonist', ship.colonistHolds),
    scalarItem('fighter', ship.fighters),
    scalarItem('shield', ship.shields),
  ].filter((item): item is InventoryItem => item !== null);

  const inventoryItems = ship.inventory.filter(
    (item) => item.count > 0 && isTransferableInventoryItem(item.itemKey),
  );

  const creditItem = scalarItem('credit', ship.credits);
  const sortedInventoryItems = sortTransferableItems(inventoryItems);
  return creditItem ? [...scalarItems, ...sortedInventoryItems, creditItem] : [...scalarItems, ...sortedInventoryItems];
}

export async function transferAllContents(
  api: SectorumApi,
  fromShip: Ship,
  toShip: Ship
): Promise<TransferWorkflowResult> {
  const transferStore = useTransferStore.getState();
  let itemsAttempted = 0;
  let itemsSucceeded = 0;
  const refreshState = async () => {
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    if (!player || !sector) return;
    await Promise.all([
      usePlayerStore.getState().load(player.galaxyID),
      useSectorStore.getState().load(player.galaxyID, sector.sectorNumber),
    ]);
  };

  // Commodities consume destination holds, so plan them first. Credits are
  // deliberately last so a later inventory rejection cannot move the funds
  // before the rest of the mass transfer is confirmed.
  const items = getTransferableItems(fromShip);
  const operations: InventoryItem[] = [];
  let availableHolds = Math.max(
    0,
    toShip.totalHolds - toShip.fuelHolds - toShip.organicsHolds - toShip.equipmentHolds - toShip.colonistHolds,
  );

  for (const item of items) {
    if (!HOLD_SCALAR_ITEMS.has(item.itemKey)) continue;
    const amount = Math.min(item.count, availableHolds);
    if (amount > 0) {
      operations.push({ ...item, count: amount, totalCount: amount });
      availableHolds -= amount;
    }
  }

  operations.push(...items.filter((item) => item.itemKey === 'fighter' || item.itemKey === 'shield'));

  operations.push(...items.filter((item) => !TRANSFERABLE_SCALAR_ITEMS.has(item.itemKey)));

  const credits = items.find((item) => item.itemKey === 'credit');
  if (credits) operations.push(credits);

  for (const item of operations) {
    if (item.count <= 0) continue;
    itemsAttempted++;

    const result = await transferStore.transferInventory(
      api,
      fromShip.shipID,
      toShip.shipID,
      toShip.owningPlayerID,
      item.itemKey === 'credits' ? 'credit' : item.itemKey,
      item.count,
      item.inventoryID,
      false,
    );

    if (result.success) {
      itemsSucceeded++;
    } else {
      await refreshState();
      return {
        success: false,
        message: `Transfer interrupted on ${getTransferItemPresentation(item).name}: ${result.message}`,
        itemsAttempted,
        itemsSucceeded
      };
    }
  }

  await refreshState();

  return {
    success: true,
    message: 'All items transferred successfully',
    itemsAttempted,
    itemsSucceeded
  };
}
