import { afterEach, describe, expect, it, vi } from 'vitest';
import type { Ship } from '../models';
import {
  getTransferableItems,
  getTransferItemCategory,
  getTransferItemCategoryLabel,
  getTransferItemPresentation,
  isTransferableInventoryItem,
} from '../features/ship/transfer/transferWorkflow';
import { canShowBoard, canShowTow, getBoardRestriction, getShipLocationRestriction, getTowRestriction } from '../features/ship/shipAvailability';
import { canManageShipPassword } from '../features/ship/shipSecurity';
import { useTransferStore } from '../stores/useTransferStore';
import { useShipOpsStore } from '../stores/useShipOpsStore';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { hashPassword } from '../api/crypto';
import { parseShipOwnershipApprovalRequired, ProtocolCodes } from '../api/protocolCodes';
import type { Player, Sector } from '../models';
import type { SectorumApi } from '../api/client';

function transferTestShip(): Ship {
  return {
    shipID: 7,
    galaxyID: 1,
    owningPlayerID: 42,
    shipClassKey: 'cruiser',
    shipName: 'EMISSARY',
    locationType: 1, currentSectorNumber: 1,
    currentPortID: 0,
    currentPlanetID: 0,
    totalHolds: 20,
    fuelHolds: 3,
    organicsHolds: 2,
    equipmentHolds: 1,
    colonistHolds: 4,
    fighters: 10,
    shields: 10,
    credits: 900,
    disabled: false,
    piloted: false,
    owningCorporationID: 0,
    owningCorporationName: '',
    owningPlayerName: 'Kirk',
    inventory: [
      { inventoryID: 1, itemKey: 'itemEscapePod', itemDetails: '', count: 1, damagedCount: 0, totalCount: 1 },
      { inventoryID: 2, itemKey: 'itemGravityScanner', itemDetails: '', count: 1, damagedCount: 0, totalCount: 1 },
      { inventoryID: 3, itemKey: 'artifactQuantumKey', itemDetails: '', count: 1, damagedCount: 0, totalCount: 1 },
      { inventoryID: 4, itemKey: 'crewNavigator', itemDetails: 'Navigator', count: 1, damagedCount: 0, totalCount: 1 },
    ],
  } as Ship;
}

describe('ship transfer inventory rules', () => {
  afterEach(() => {
    useTransferStore.setState({ working: false });
    useShipOpsStore.setState({ working: false });
    usePlayerStore.getState().reset();
    vi.restoreAllMocks();
  });

  it('keeps artifacts, crew, and movable equipment while excluding hull-bound systems', () => {
    const items = getTransferableItems(transferTestShip());
    const keys = items.map((item) => item.itemKey);

    expect(keys).toEqual([
      'fuel',
      'organics',
      'equipment',
      'colonist',
      'fighter',
      'shield',
      'crewNavigator',
      'artifactQuantumKey',
      'credit',
    ]);
    expect(keys).not.toContain('itemEscapePod');
    expect(keys).not.toContain('itemGravityScanner');
  });

  it('matches inventory keys case-insensitively', () => {
    expect(isTransferableInventoryItem('ArtifactQuantumKey')).toBe(true);
    expect(isTransferableInventoryItem('CREWNavigator')).toBe(true);
    expect(isTransferableInventoryItem('ITEMESCAPEPOD')).toBe(false);
  });

  it('sorts movable inventory by player-facing name and identifies crew as its own category', () => {
    const ship = transferTestShip();
    ship.inventory = [...ship.inventory]
      .map((item) => item.itemKey === 'artifactQuantumKey'
        ? { ...item, itemDetails: 'Ancient Key|A recovered relic.' }
        : item)
      .reverse();

    const items = getTransferableItems(ship);

    expect(items.slice(6, 8).map((item) => getTransferItemPresentation(item).name)).toEqual([
      'Ancient Key',
      'Navigator',
    ]);
    expect(getTransferItemCategory(items[7])).toBe('crew');
    expect(getTransferItemCategoryLabel('crew')).toBe('Crew');
    expect(getTransferItemCategoryLabel('combat')).toBe('Fighters & Shields');
    expect(getTransferItemCategoryLabel('cargo')).toBe('Commodities');
  });

  it('shows crew function first and the crew name in parentheses', () => {
    const presentation = getTransferItemPresentation({
      inventoryID: 4,
      itemKey: 'crewNavigator',
      itemDetails: 'Zarek|Charts visited sectors and plots safe routes.|Terran',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    });

    expect(presentation).toEqual({
      name: 'Navigator (Zarek)',
      description: 'Charts visited sectors and plots safe routes.',
    });
  });

  it('limits corporate ship-password management to the corporation CEO', () => {
    const corporateShip = { owningPlayerID: 42, owningCorporationID: 9 } as Ship;
    const ceo = {
      playerID: 42,
      corporationID: 9,
      corporation: { corporationID: 9, owningPlayerID: 42 },
    } as Player;
    const member = {
      playerID: 43,
      corporationID: 9,
      corporation: { corporationID: 9, owningPlayerID: 42 },
    } as Player;
    const personalShip = { owningPlayerID: 42, owningCorporationID: 0 } as Ship;

    expect(canManageShipPassword(corporateShip, ceo)).toBe(true);
    expect(canManageShipPassword(corporateShip, member)).toBe(false);
    expect(canManageShipPassword(personalShip, ceo)).toBe(true);
    expect(canManageShipPassword(personalShip, member)).toBe(false);
  });

  it('uses player-facing names for transfer rows', () => {
    const presentation = getTransferItemPresentation({
      inventoryID: 3,
      itemKey: 'artifactCosmicResonator',
      itemDetails: 'Cosmic Resonator|A set of metallic chimes floating in a harmonious pattern.',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    });

    expect(presentation).toEqual({
      name: 'Cosmic Resonator',
      description: 'A set of metallic chimes floating in a harmonious pattern.',
    });
  });

  it('accepts the positive inventory ID returned by a successful transfer', async () => {
    const transferInventoryBetweenShips = vi.fn().mockResolvedValue('314');
    const api = { ship: { transferInventoryBetweenShips } } as unknown as SectorumApi;
    usePlayerStore.setState({ player: { galaxyID: 1 } as Player });
    useSectorStore.setState({ sector: { sectorNumber: 1 } as Sector });
    useSessionStore.setState({ sessionGuid: 'session' });

    const result = await useTransferStore.getState().transferInventory(api, 7, 10, 42, 'artifactQuantumKey', 1, 3, false);

    expect(result).toEqual({ success: true });
    expect(transferInventoryBetweenShips).toHaveBeenCalledOnce();
  });

  it('hashes current-ship passwords before sending them to the server', async () => {
    const setShipPassword = vi.fn().mockResolvedValue(ProtocolCodes.SUCCESS);
    const load = vi.fn().mockResolvedValue(undefined);
    const api = { ship: { setShipPassword } } as unknown as SectorumApi;
    usePlayerStore.setState({
      player: { galaxyID: 1, playerID: 42, currentShipID: 7 } as Player,
      load,
    });
    useSessionStore.setState({ sessionGuid: 'session' });

    await expect(useShipOpsStore.getState().setShipPassword(api, '  secret  ')).resolves.toBe(true);

    expect(setShipPassword).toHaveBeenCalledWith(
      1,
      7,
      await hashPassword('secret', '42'),
      'session',
    );
    expect(load).toHaveBeenCalledWith(1);
  });

  it('trims ship access codes before applying the legacy hash', async () => {
    const boardShip = vi.fn().mockResolvedValue(ProtocolCodes.INVALID_PASSWORD);
    const api = { ship: { boardShip } } as unknown as SectorumApi;
    const targetShip = { ...transferTestShip(), owningPlayerID: 99 };
    usePlayerStore.setState({ player: { galaxyID: 1 } as Player });
    useSectorStore.setState({ sector: { sectorNumber: 1, ships: [targetShip] } as Sector });
    useSessionStore.setState({ sessionGuid: 'session' });

    await useShipOpsStore.getState().boardShip(api, targetShip.shipID, '  secret  ', 0);

    expect(boardShip).toHaveBeenCalledWith(
      1,
      targetShip.shipID,
      1,
      await hashPassword('secret', '99'),
      '',
      0,
      'session',
    );
  });

  it('parses the server approval-required boarding response', () => {
    expect(parseShipOwnershipApprovalRequired(`${ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_REQUIRED}|73`)).toBe(73);
    expect(parseShipOwnershipApprovalRequired(ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_REQUIRED)).toBeNull();
    expect(parseShipOwnershipApprovalRequired(`${ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_REQUIRED}|0`)).toBeNull();
    expect(parseShipOwnershipApprovalRequired(ProtocolCodes.FAILURE)).toBeNull();
  });

  it('requires board and tow targets to share the exact location', () => {
    const currentShip = { ...transferTestShip(), shipID: 1, piloted: true, currentPortID: 0 };
    const targetShip = { ...transferTestShip(), currentPortID: 77 };
    usePlayerStore.setState({
      player: {
        playerID: 42,
        currentShipID: currentShip.shipID,
        ships: { [currentShip.shipID]: currentShip },
      } as Player,
    });

    expect(canShowBoard(targetShip)).toBe(false);
    expect(canShowTow(targetShip)).toBe(false);
    expect(getShipLocationRestriction(targetShip, 'BOARD')).toContain('same location');

    const coLocatedTarget = { ...targetShip, currentPortID: 0 };
    expect(canShowBoard(coLocatedTarget)).toBe(true);
    expect(canShowTow(coLocatedTarget)).toBe(true);

    const pilotedTarget = { ...coLocatedTarget, piloted: true };
    expect(canShowBoard(pilotedTarget)).toBe(false);
    expect(getBoardRestriction(pilotedTarget)).toContain('target ship is piloted');
    expect(canShowTow(pilotedTarget)).toBe(true);
  });

  it('reports why tow is disabled when the target has a stale tow pointer', () => {
    const currentShip = { ...transferTestShip(), shipID: 1, piloted: true };
    const targetShip = { ...transferTestShip(), shipID: 2, disabled: true, towingShipID: 4701 };
    usePlayerStore.setState({
      player: {
        playerID: 42,
        currentShipID: currentShip.shipID,
        ships: { [currentShip.shipID]: currentShip },
      } as Player,
    });

    expect(canShowTow(targetShip)).toBe(false);
    expect(getTowRestriction(targetShip)).toContain('already towing another ship');
  });
});
