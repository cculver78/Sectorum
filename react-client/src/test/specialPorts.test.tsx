import { describe, expect, it, vi, beforeEach } from 'vitest';
import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { VoidMarketView } from '../features/port/special/VoidMarketView';
import { RepoDepotView } from '../features/port/special/RepoDepotView';
import { ArtifactExchangeView } from '../features/port/special/ArtifactExchangeView';
import { usePlayerStore, useSessionStore } from '../state/stores';
import { sectorumApi } from '../api/client';
import type { PortSummary, Ship, Player } from '../models';

vi.mock('../api/client', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/client')>();
  return {
    ...actual,
    sectorumApi: {
      ...actual.sectorumApi,
      port: {
        ...actual.sectorumApi.port,
        voidMarketGetData: vi.fn(),
        voidMarketPurchaseListing: vi.fn(),
        voidMarketCreateListing: vi.fn(),
        voidMarketCollectPayouts: vi.fn(),
        voidMarketLeaveTip: vi.fn(),
        getRepoItems: vi.fn(),
        buyRepoItem: vi.fn(),
        getArtifactExchangeInventory: vi.fn(),
        sellArtifact: vi.fn(),
        getItemRecoveries: vi.fn(),
        purchaseItemRecovery: vi.fn(),
      },
    },
  };
});


describe('Special Ports', () => {
  const mockPort: PortSummary = {
    portID: 42,
    portName: 'NEMO EXCH',
    portType: 6,
    portClassification: 'SPECIAL',
    owningPlayerName: '',
    fuelOnPort: 0,
    organicsOnPort: 0,
    equipmentOnPort: 0,
    fuelMaxHolds: 0,
    organicsMaxHolds: 0,
    equipmentMaxHolds: 0,
  };

  const mockShip: Ship = {
    shipID: 101,
    galaxyID: 1,
    owningPlayerID: 10,
    shipClassKey: 'scout',
    shipName: 'NIGHTHAWK',
    locationType: 1, currentSectorNumber: 88,
    currentPortID: 42,
    currentPlanetID: 0,
    totalHolds: 20,
    fuelHolds: 5,
    organicsHolds: 0,
    equipmentHolds: 0,
    colonistHolds: 0,
    fighters: 10,
    shields: 10,
    credits: 50000,
    disabled: false,
    piloted: true,
    owningCorporationID: 0,
    owningCorporationName: '',
    owningPlayerName: 'Vader',
    inventory: [
      {
        inventoryID: 55,
        itemKey: 'itemTranswarpDrive',
        itemDetails: '',
        count: 2,
        damagedCount: 0,
        totalCount: 2,
      },
    ],
  };

  beforeEach(() => {
    vi.clearAllMocks();
    useSessionStore.setState({ sessionGuid: 'test-session-guid' });
  });

  describe('Void Market', () => {
    it('turns away cleanhands captain when alignment is above -100', () => {
      usePlayerStore.setState({
        player: {
          playerID: 10,
          userID: 1, npc: false, isAlien: false, enemyAliens: '',
          galaxyID: 1,
          playerName: 'GoodCap',
          currentShipID: 101,
          locationType: 1, currentSectorNumber: 88,
          alignment: 50, // Good / Clean
          turnsLeft: 100,
          bankCredits: 1000,
          experience: 500,
          currentLevel: 2,
          dead: false,
          outstandingLoanBalance: 0,
          corporationID: 0,
          corporationName: '',
          activeCasinoGame: '', casinoGameData: '', casinoGameStarted: '',
          ships: { '101': mockShip },
        } as Player,
      });

      const onDisembark = vi.fn();
      render(<VoidMarketView port={mockPort} ship={mockShip} onDisembark={onDisembark} />);

      expect(screen.getByText('WRONG FREQUENCY')).toBeDefined();
      expect(screen.getByText(/Wrong frequency, cleanhands/i)).toBeDefined();

      const leaveBtn = screen.getByRole('button', { name: /Disembark Port/i });
      fireEvent.click(leaveBtn);
      expect(onDisembark).toHaveBeenCalledTimes(1);
    });

    it('allows negative alignment players to view Void Market listings and post tips', async () => {
      usePlayerStore.setState({
        player: {
          playerID: 10,
          userID: 1, npc: false, isAlien: false, enemyAliens: '',
          galaxyID: 1,
          playerName: 'Vader',
          currentShipID: 101,
          locationType: 1, currentSectorNumber: 88,
          alignment: -250, // Evil
          turnsLeft: 100,
          bankCredits: 1000,
          experience: 500,
          currentLevel: 2,
          dead: false,
          outstandingLoanBalance: 0,
          corporationID: 0,
          corporationName: '',
          activeCasinoGame: '', casinoGameData: '', casinoGameStarted: '',
          ships: { '101': mockShip },
        } as Player,
      });

      const mockMarketData = {
        listings: [
          {
            listingID: 99,
            sellerID: 20,
            sellerName: 'ShadowTrader',
            itemID: 'itemGenesisTorpedo',
            itemName: 'Genesis Torpedo',
            itemType: 'Inventory',
            quantity: 1,
            priceCredits: 15000,
            feeRate: 0.15,
            createdAt: '2026-08-16T12:00:00Z',
          },
        ],
        payouts: [],
        tips: [
          {
            authorName: 'Anonymous',
            message: 'Patrols thin near sector 120.',
            createdAt: '2026-08-16T12:00:00Z',
          },
        ],
        feeRate: 0.15,
      };

      vi.mocked(sectorumApi.port.voidMarketGetData).mockResolvedValue(JSON.stringify(mockMarketData));
      vi.mocked(sectorumApi.port.voidMarketPurchaseListing).mockResolvedValue('1');

      render(<VoidMarketView port={mockPort} ship={mockShip} onDisembark={vi.fn()} />);

      await waitFor(() => {
        expect(screen.getByText('Genesis Torpedo')).toBeDefined();
      });

      const buyBtn = screen.getByRole('button', { name: /Purchase Offer/i });
      fireEvent.click(buyBtn);

      await waitFor(() => {
        expect(sectorumApi.port.voidMarketPurchaseListing).toHaveBeenCalledWith(
          1,
          101,
          88,
          99,
          'test-session-guid',
        );
      });
    });
  });

  describe('Repo Depot', () => {
    it('displays seized repo stock at 25% discount and allows purchase', async () => {
      usePlayerStore.setState({
        player: {
          playerID: 10,
          userID: 1, npc: false, isAlien: false, enemyAliens: '',
          galaxyID: 1,
          playerName: 'Pilot',
          currentShipID: 101,
          locationType: 1, currentSectorNumber: 88,
          alignment: 0,
          turnsLeft: 100,
          bankCredits: 1000,
          experience: 500,
          currentLevel: 2,
          dead: false,
          outstandingLoanBalance: 0,
          corporationID: 0,
          corporationName: '',
          activeCasinoGame: '', casinoGameData: '', casinoGameStarted: '',
          ships: { '101': mockShip },
        } as Player,
      });

      const mockRepoStock = {
        itemTranswarpDrive: 3,
      };

      vi.mocked(sectorumApi.port.getRepoItems).mockResolvedValue(JSON.stringify(mockRepoStock));
      vi.mocked(sectorumApi.port.buyRepoItem).mockResolvedValue('77|1');

      render(<RepoDepotView port={{ ...mockPort, portType: 4, portName: "LENNY'S REPO" }} ship={mockShip} />);

      await waitFor(() => {
        expect(screen.getByText(/TRANSWARP DRIVE/i)).toBeDefined();
      });

      const buyPromptBtn = screen.getByRole('button', { name: /Buy Seized Item/i });
      fireEvent.click(buyPromptBtn);

      const confirmBtn = screen.getByRole('button', { name: /Confirm Buy/i });
      fireEvent.click(confirmBtn);

      await waitFor(() => {
        expect(sectorumApi.port.buyRepoItem).toHaveBeenCalled();
      });
    });
  });

  describe('Artifact Exchange', () => {
    it('allows selling relics and recovering lost items', async () => {
      usePlayerStore.setState({
        player: {
          playerID: 10,
          userID: 1, npc: false, isAlien: false, enemyAliens: '',
          galaxyID: 1,
          playerName: 'RelicHunter',
          currentShipID: 101,
          locationType: 1, currentSectorNumber: 88,
          alignment: 0,
          turnsLeft: 100,
          bankCredits: 1000,
          experience: 500,
          currentLevel: 2,
          dead: false,
          outstandingLoanBalance: 0,
          corporationID: 0,
          corporationName: '',
          activeCasinoGame: '', casinoGameData: '', casinoGameStarted: '',
          ships: { '101': mockShip },
        } as Player,
      });

      const mockArtifacts = [
        {
          inventoryID: 301,
          itemKey: 'artifactAncientRelay',
          itemDetails: '',
          count: 1,
          sellPrice: 125000,
        },
      ];

      const mockRecoveries = [
        {
          RecoveryID: 501,
          ItemKey: 'crewChiefEngineer',
          ItemDetails: 'Chief Engineer Scott|50000',
          RecoveryPrice: 75000,
          CreatedAt: '2026-08-16T12:00:00Z',
        },
      ];

      vi.mocked(sectorumApi.port.getArtifactExchangeInventory).mockResolvedValue(JSON.stringify(mockArtifacts));
      vi.mocked(sectorumApi.port.getItemRecoveries).mockResolvedValue(JSON.stringify(mockRecoveries));
      vi.mocked(sectorumApi.port.sellArtifact).mockResolvedValue('1|125000');

      render(<ArtifactExchangeView port={{ ...mockPort, portType: 5, portName: 'THE RELIQUARY' }} ship={mockShip} />);

      await waitFor(() => {
        expect(screen.getByText(/ANCIENT RELAY/i)).toBeDefined();
        expect(screen.getByText(/Chief Engineer Scott/i)).toBeDefined();
      });

      const sellBtn = screen.getByRole('button', { name: /Sell to Exchange/i });
      fireEvent.click(sellBtn);

      await waitFor(() => {
        expect(sectorumApi.port.sellArtifact).toHaveBeenCalledWith(
          1,
          101,
          88,
          42,
          301,
          'test-session-guid',
        );
      });
    });
  });
});
