import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ShipContactModal } from '../features/combat/ShipContactModal';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { sectorumApi } from '../api/client';
import type { AlienClass, Player, Sector, Ship } from '../models';

vi.mock('../api/client', () => ({
  sectorumApi: {
    scanShip: vi.fn(),
    buyShipInventoryItem: vi.fn(),
    sellShipInventoryItem: vi.fn(),
    alienTradeGoodPurchased: vi.fn(),
  },
}));

const mockAlienClass = {
  alienClassID: 1,
  galaxyID: 1,
  alienClassKey: 'xenon',
  alienClassName: 'Xenon',
  alienClassType: 1,
  homeworldSectorNumber: 1,
  homeworldPlanetID: 1,
  staysAtHome: false,
  staysInTerritory: false,
  expandsTerritory: false,
  wandersMap: true,
  isAggressive: false,
  isPassive: false,
  alignment: 'Neutral',
  homeworldClass: 'M',
  homeworldName: 'Xenon Prime',
  commonShipClass: 'scout',
  rareShipClass: 'cruiser',
  artifactName: 'Xenon Hypercrystal',
  artifactBuyers: 'krypton',
  artifactsWanted: 'krypton',
} as unknown as AlienClass;

const mockKryptonClass = {
  alienClassID: 2,
  galaxyID: 1,
  alienClassKey: 'krypton',
  alienClassName: 'Krypton',
  alienClassType: 1,
  homeworldSectorNumber: 2,
  homeworldPlanetID: 2,
  staysAtHome: false,
  staysInTerritory: false,
  expandsTerritory: false,
  wandersMap: true,
  isAggressive: false,
  isPassive: false,
  alignment: 'Neutral',
  homeworldClass: 'M',
  homeworldName: 'Krypton Prime',
  commonShipClass: 'scout',
  rareShipClass: 'cruiser',
  artifactName: 'Krypton Power Cell',
  artifactBuyers: 'xenon',
  artifactsWanted: 'xenon',
} as unknown as AlienClass;

function createBasePlayer(currentShip: Ship): Player {
  return {
    playerID: 1,
    galaxyID: 1,
    playerName: 'COMMANDER',
    locationType: 1, currentSectorNumber: 1,
    currentShipID: currentShip.shipID,
    bankCredits: 50000,
    tradeAllies: '',
    ships: {
      [currentShip.shipID]: currentShip,
    },
  } as unknown as Player;
}

describe('ShipContactModal', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useSessionStore.setState({ sessionGuid: 'test-session-token' });
  });

  it('masks ship details with UNKNOWN when not scanned and player lacks Voltaic Stone', () => {
    const playerShip: Ship = {
      shipID: 10,
      shipName: 'PLAYER VESSEL',
      inventory: [{ inventoryID: 1, itemKey: 'itemShipScanner', itemDetails: 'Ship Scanner', count: 1 }],
      locationType: 1, currentSectorNumber: 1,
      credits: 50000,
    } as unknown as Ship;

    const targetShip: Ship = {
      shipID: 20,
      shipName: 'UNKNOWN PROWLER',
      owningPlayerID: 99,
      owningPlayerName: 'Pirate Leader',
      shipClassKey: 'corvette',
      fighters: 15,
      shields: 25,
      totalHolds: 40,
      inventory: [{ inventoryID: 101, itemKey: 'tradegoodxenon', itemDetails: 'Xenon Hypercrystal', count: 1 }],
    } as unknown as Ship;

    const sector: Sector = {
      sectorNumber: 1,
      ships: [targetShip],
    } as unknown as Sector;

    usePlayerStore.setState({
      player: createBasePlayer(playerShip),
      shipClasses: {},
      alienClasses: {},
      load: vi.fn().mockResolvedValue(undefined),
    });
    useSectorStore.setState({ sector });

    render(
      <ShipContactModal
        ship={targetShip}
        onClose={vi.fn()}
        onBoard={vi.fn()}
        onTransfer={vi.fn()}
        onTow={vi.fn()}
        onHail={vi.fn()}
      />
    );

    expect(screen.getByText('UNKNOWN PROWLER')).toBeInTheDocument();
    expect(screen.getAllByText('UNKNOWN').length).toBeGreaterThanOrEqual(3);
    const scanButton = screen.getByRole('button', { name: 'SCAN' });
    expect(scanButton).toBeEnabled();
  });

  it('SHIP-01: automatically reveals stats and inventory when player ship possesses Voltaic Stone', () => {
    const playerShip: Ship = {
      shipID: 10,
      shipName: 'PLAYER VESSEL',
      inventory: [
        { inventoryID: 1, itemKey: 'itemShipScanner', itemDetails: 'Ship Scanner', count: 1 },
        { inventoryID: 5, itemKey: 'artifactVoltaicStone', itemDetails: 'Voltaic Stone', count: 1 },
      ],
      locationType: 1, currentSectorNumber: 1,
      credits: 50000,
    } as unknown as Ship;

    const targetShip: Ship = {
      shipID: 20,
      shipName: 'ALIEN SCOUT',
      owningPlayerID: 99,
      owningPlayerName: 'Alien (Xenon)',
      shipClassKey: 'scout',
      fighters: 30,
      shields: 50,
      totalHolds: 25,
      fuelHolds: 10,
      organicsHolds: 5,
      equipmentHolds: 5,
      colonistHolds: 5,
      inventory: [{ inventoryID: 101, itemKey: 'tradegoodxenon', itemDetails: 'Xenon Hypercrystal', count: 1 }],
    } as unknown as Ship;

    const sector: Sector = {
      sectorNumber: 1,
      ships: [targetShip],
    } as unknown as Sector;

    usePlayerStore.setState({
      player: createBasePlayer(playerShip),
      shipClasses: {},
      alienClasses: { xenon: mockAlienClass },
      load: vi.fn().mockResolvedValue(undefined),
    });
    useSectorStore.setState({ sector });

    render(
      <ShipContactModal
        ship={targetShip}
        onClose={vi.fn()}
        onBoard={vi.fn()}
        onTransfer={vi.fn()}
        onTow={vi.fn()}
        onHail={vi.fn()}
      />
    );

    expect(screen.getByText('30')).toBeInTheDocument();
    expect(screen.getByText('50')).toBeInTheDocument();
    expect(screen.getByText('Xenon Hypercrystal')).toBeInTheDocument();
    const scanButton = screen.getByRole('button', { name: 'SCANNED' });
    expect(scanButton).toBeDisabled();
  });

  it('SHIP-03: displays TRADE button for alien ships and facilitates buying and selling commodities', async () => {
    const playerShip: Ship = {
      shipID: 10,
      shipName: 'PLAYER VESSEL',
      inventory: [{ inventoryID: 88, itemKey: 'tradegoodkrypton', itemDetails: 'Krypton Power Cell', count: 2 }],
      locationType: 1, currentSectorNumber: 1,
      credits: 50000,
    } as unknown as Ship;

    const alienShip: Ship = {
      shipID: 35,
      shipName: 'XENON EMISSARY',
      owningPlayerID: 55,
      owningPlayerName: 'Alien (Xenon)',
      alienClassKey: 'xenon',
      shipClassKey: 'scout',
      hasAlienTradeGood: true,
      inventory: [],
    } as unknown as Ship;

    const sector: Sector = {
      sectorNumber: 1,
      ships: [alienShip],
    } as unknown as Sector;

    const mockLoad = vi.fn().mockResolvedValue(undefined);
    usePlayerStore.setState({
      player: createBasePlayer(playerShip),
      shipClasses: {},
      alienClasses: { xenon: mockAlienClass, krypton: mockKryptonClass },
      load: mockLoad,
    });
    useSectorStore.setState({ sector });

    render(
      <ShipContactModal
        ship={alienShip}
        onClose={vi.fn()}
        onBoard={vi.fn()}
        onTransfer={vi.fn()}
        onTow={vi.fn()}
        onHail={vi.fn()}
      />
    );

    const tradeButton = screen.getByRole('button', { name: 'TRADE' });
    expect(tradeButton).toBeInTheDocument();

    fireEvent.click(tradeButton);

    expect(screen.getByText(/ALIEN COMMERCE: XENON/i)).toBeInTheDocument();
    expect(screen.getByText('BUY SPECIES COMMODITY')).toBeInTheDocument();
    expect(screen.getByText('$10,000')).toBeInTheDocument();
    expect(screen.getByText('SELL SOUGHT COMMODITIES ($25,000)')).toBeInTheDocument();

    vi.mocked(sectorumApi.buyShipInventoryItem).mockResolvedValueOnce('1');
    vi.mocked(sectorumApi.alienTradeGoodPurchased).mockResolvedValueOnce('OK');

    const buyButton = screen.getByRole('button', { name: /BUY \(\$10,000\)/i });
    expect(buyButton).toBeEnabled();
    fireEvent.click(buyButton);

    expect(screen.getByText('CONFIRM ALIEN PURCHASE')).toBeInTheDocument();
    const confirmBuyBtn = screen.getByRole('button', { name: 'CONFIRM' });
    fireEvent.click(confirmBuyBtn);

    await waitFor(() => {
      expect(sectorumApi.buyShipInventoryItem).toHaveBeenCalledWith(
        1,
        10,
        1,
        'tradegoodxenon',
        1,
        'test-session-token'
      );
      expect(sectorumApi.alienTradeGoodPurchased).toHaveBeenCalledWith(
        1,
        10,
        35,
        'test-session-token'
      );
      expect(mockLoad).toHaveBeenCalled();
    });

    vi.mocked(sectorumApi.sellShipInventoryItem).mockResolvedValueOnce('1');
    const sellButton = screen.getByRole('button', { name: /SELL \(\$25K\)/i });
    fireEvent.click(sellButton);

    expect(screen.getByText('CONFIRM ALIEN SALE')).toBeInTheDocument();
    const confirmSellBtn = screen.getByRole('button', { name: 'CONFIRM' });
    fireEvent.click(confirmSellBtn);

    await waitFor(() => {
      expect(sectorumApi.sellShipInventoryItem).toHaveBeenCalledWith(
        1,
        10,
        88,
        25000,
        1,
        'test-session-token'
      );
    });

    fireEvent.click(screen.getByRole('button', { name: 'DONE' }));
    expect(screen.getByText(/SHIP CONTACT - XENON EMISSARY/i)).toBeInTheDocument();
  });
});
