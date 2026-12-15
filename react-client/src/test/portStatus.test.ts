import { describe, expect, it } from 'vitest';
import type { PortSummary, Ship, ShipClass } from '../models';
import { getPendingPortUpgradeDays, getPendingPortUpgradeDaysRemaining } from '../features/port/utils/portStatus';
import { getStardockEquipmentLimit, summarizeInventory } from '../features/port/utils/stardockEquipment';
import { messageForGrantCommissionResult } from '../features/port/stardock/PolicePanel';
import { ProtocolCodes } from '../api/protocolCodes';
import { PortApi } from '../api/portApi';

const ship = {
  shipID: 42,
  shipClassKey: 'wayfarer',
  inventory: [],
} as unknown as Ship;

function shipClass(overrides: Partial<ShipClass> = {}): ShipClass {
  return {
    key: 'wayfarer',
    longRangeScan: true,
    wormDrive: true,
    photonMissiles: true,
    defaultEscapePod: true,
    maxMines: 12,
    maxMarkerBeacons: 4,
    maxBloomMissiles: 6,
    maxRedMatterDevices: 2,
    ...overrides,
  } as ShipClass;
}

describe('port upgrade status', () => {
  it('sums general and commodity-specific queues', () => {
    const port = {
      pendingUpgrades: 1,
      pendingFuelUpgrades: 1.25,
      pendingOrganicsUpgrades: 0,
      pendingEquipmentUpgrades: 2.1,
    } as PortSummary;

    expect(getPendingPortUpgradeDays(port)).toBeCloseTo(4.35);
    expect(getPendingPortUpgradeDaysRemaining(port)).toBe(5);
  });

  it('ignores missing, negative, and non-finite queue values', () => {
    const port = {
      pendingUpgrades: -3,
      pendingFuelUpgrades: undefined,
      pendingOrganicsUpgrades: Number.NaN,
      pendingEquipmentUpgrades: 2,
    } as PortSummary;

    expect(getPendingPortUpgradeDays(port)).toBe(2);
  });
});

describe('Stardock equipment limits', () => {
  it('aggregates duplicate inventory rows before calculating remaining capacity', () => {
    const equippedShip = {
      ...ship,
      inventory: [
        { inventoryID: 10, itemKey: 'itemMarkerBeacon', totalCount: 2, count: 2, damagedCount: 0, itemDetails: '' },
        { inventoryID: 11, itemKey: 'ITEMMARKERBEACON', totalCount: 3, count: 3, damagedCount: 0, itemDetails: '' },
      ],
    } as Ship;

    const summary = summarizeInventory(equippedShip, 'itemMarkerBeacon');

    expect(summary.currentAmount).toBe(5);
    expect(summary.saleInventory?.inventoryID).toBe(10);
  });

  it('honors class caps and keeps zero configured caps as uncapped where the server does', () => {
    expect(getStardockEquipmentLimit('itemMarkerBeacon', shipClass({ maxMarkerBeacons: 4 }), ship, 10)).toMatchObject({
      supported: true,
      hardLimit: 4,
      purchaseLimit: 10,
    });
    expect(getStardockEquipmentLimit('itemBloomMissile', shipClass({ maxBloomMissiles: 0 }), ship, 10).hardLimit).toBeNull();
    expect(getStardockEquipmentLimit('itemTrackingMine', shipClass({ maxMines: 0 }), ship, 10)).toMatchObject({
      supported: false,
      purchaseAllowed: false,
    });
  });

  it('matches the classic eligibility checks for restricted hardware', () => {
    const restrictedClass = shipClass({ longRangeScan: false, wormDrive: false, photonMissiles: false, defaultEscapePod: false });

    expect(getStardockEquipmentLimit('itemSpectrographicScanner', restrictedClass, ship).supported).toBe(false);
    expect(getStardockEquipmentLimit('itemWormDrive', restrictedClass, ship).supported).toBe(false);
    expect(getStardockEquipmentLimit('itemPhotonMissile', restrictedClass, ship).supported).toBe(false);
    expect(getStardockEquipmentLimit('itemEscapePod', restrictedClass, ship).supported).toBe(false);
  });

  it('blocks redundant scanner purchases and nav sentinels without a scanner', () => {
    const noScannerShip = { ...ship, inventory: [] } as Ship;
    const spectroShip = {
      ...ship,
      inventory: [{ inventoryID: 20, itemKey: 'itemSpectrographicScanner', totalCount: 1, count: 1, damagedCount: 0, itemDetails: '' }],
    } as Ship;

    expect(getStardockEquipmentLimit('itemNavSentinel', shipClass(), noScannerShip).purchaseAllowed).toBe(false);
    expect(getStardockEquipmentLimit('itemGravityScanner', shipClass(), spectroShip).purchaseAllowed).toBe(false);
  });
});

describe('Imperial commission responses', () => {
  it('keeps the server denial reason visible to React players', () => {
    expect(messageForGrantCommissionResult(ProtocolCodes.GRANTCOMMISSION_LOW_ALIGNMENT)).toContain('below 500');
    expect(messageForGrantCommissionResult(ProtocolCodes.GRANTCOMMISSION_NOT_STARDOCK)).toContain('only at Stardock');
  });

  it('uses the existing grantcommission command without changing its protocol shape', async () => {
    const command = vi.fn().mockResolvedValue(ProtocolCodes.SUCCESS);
    const portApi = new PortApi({ command } as never);

    await portApi.grantCommission(7, 'session-guid');

    expect(command).toHaveBeenCalledWith('grantcommission', [7], 'session-guid');
  });
});
