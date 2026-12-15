import React from 'react';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { getEffectiveOwnership } from '../features/ship/shipOwnership';
import { getShipOwnerLabel } from '../features/sector/sectorOwnership';
import { ShipContactModal } from '../features/combat/ShipContactModal';
import { TowingModal } from '../features/ship/towing/TowingModal';
import { BoardingModal } from '../features/ship/boarding/BoardingModal';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { useShipOpsStore } from '../stores/useShipOpsStore';
import type { Player, Sector, Ship } from '../models';

vi.mock('../api/client', () => ({
  sectorumApi: {
    scanShip: vi.fn(),
    towShip: vi.fn(),
    boardShip: vi.fn(),
  },
}));

describe('Corporate Ship Ownership & Operations', () => {
  const mockPlayer: Player = {
    playerID: 100,
    userID: 10,
    galaxyID: 1,
    playerName: 'CEO Chuck',
    corporationID: 8,
    corporationName: 'Omni Consumer Products',
    isCorporationCEO: true,
    currentShipID: 1,
    locationType: 1, currentSectorNumber: 1,
    turnsLeft: 500,
    credits: 100000,
    ships: {
      '1': {
        shipID: 1,
        galaxyID: 1,
        shipName: 'Flagship',
        shipClassKey: 'cruiser',
        locationType: 1, currentSectorNumber: 1,
        currentPortID: 0,
        currentPlanetID: 0,
        owningPlayerID: 100,
        owningPlayerName: 'CEO Chuck',
        owningCorporationID: 8,
        owningCorporationName: 'Omni Consumer Products',
        piloted: true,
        disabled: false,
        password: 'LOCKED',
        inventory: [],
      } as unknown as Ship,
    },
  } as unknown as Player;

  const mockCorporateShip: Ship = {
    shipID: 55,
    galaxyID: 1,
    shipName: 'Pretty Hate Machine',
    shipClassKey: 'gravitron',
    locationType: 1, currentSectorNumber: 1,
    currentPortID: 0,
    currentPlanetID: 0,
    owningPlayerID: 42,
    owningPlayerName: 'Astyanax',
    owningCorporationID: 8,
    owningCorporationName: 'Omni Consumer Products',
    piloted: false,
    disabled: false,
    password: 'LOCKED',
    inventory: [],
  } as unknown as Ship;

  const mockSector: Sector = {
    sectorNumber: 1,
    galaxyID: 1,
    sectorName: 'Sector 1',
    safeZone: false,
    isImperialSpace: false,
    hasPort: false,
    ships: [mockPlayer.ships['1'], mockCorporateShip],
    planets: [],
    sectorItems: [],
    warps: [],
  } as unknown as Sector;

  beforeEach(() => {
    vi.clearAllMocks();
    usePlayerStore.setState({
      player: mockPlayer,
      shipClasses: {
        gravitron: { name: 'Gravitron', canTow: true } as any,
        cruiser: { name: 'Cruiser', canTow: true } as any,
      },
    });
    useSectorStore.setState({ sector: mockSector });
    useSessionStore.setState({ sessionGuid: 'test-session-guid' });
  });

  describe('getEffectiveOwnership', () => {
    it('identifies corporate ship as corporateOwner even when owningPlayerID is set to a corp member', () => {
      const ownership = getEffectiveOwnership(mockCorporateShip);
      expect(ownership.type).toBe('corporateOwner');
      expect(ownership.ownerName).toBe('Omni Consumer Products');
      expect(ownership.isFriendly).toBe(true);
      expect(ownership.canManage).toBe(true);
    });

    it('identifies corporate ship as corporateOwner even if player was the last pilot', () => {
      const shipPilotedByPlayer = {
        ...mockCorporateShip,
        owningPlayerID: mockPlayer.playerID,
        owningPlayerName: mockPlayer.playerName,
      };
      const ownership = getEffectiveOwnership(shipPilotedByPlayer);
      expect(ownership.type).toBe('corporateOwner');
      expect(ownership.ownerName).toBe('Omni Consumer Products');
      expect(ownership.isFriendly).toBe(true);
    });

    it('identifies enemy corporate ship as outsideOwner with corporate name', () => {
      const enemyCorpShip: Ship = {
        ...mockCorporateShip,
        owningCorporationID: 99,
        owningCorporationName: 'Weyland-Yutani',
        owningPlayerID: 999,
        owningPlayerName: 'Bishop',
      };
      const ownership = getEffectiveOwnership(enemyCorpShip);
      expect(ownership.type).toBe('outsideOwner');
      expect(ownership.ownerName).toBe('Weyland-Yutani');
      expect(ownership.isFriendly).toBe(false);
    });

    it('identifies personal ship correctly when owned by the player', () => {
      const personalShip: Ship = {
        ...mockCorporateShip,
        owningCorporationID: 0,
        owningCorporationName: '',
        owningPlayerID: mockPlayer.playerID,
        owningPlayerName: mockPlayer.playerName,
      };
      const ownership = getEffectiveOwnership(personalShip);
      expect(ownership.type).toBe('personalOwner');
      expect(ownership.ownerName).toBe(mockPlayer.playerName);
      expect(ownership.isFriendly).toBe(true);
    });

    it('identifies unowned vessel correctly', () => {
      const unownedShip: Ship = {
        ...mockCorporateShip,
        owningCorporationID: 0,
        owningCorporationName: '',
        owningPlayerID: 0,
        owningPlayerName: '',
      };
      const ownership = getEffectiveOwnership(unownedShip);
      expect(ownership.type).toBe('unowned');
    });
  });

  describe('getShipOwnerLabel', () => {
    it('returns corporate name in uppercase for corporate ships', () => {
      expect(getShipOwnerLabel(mockCorporateShip, mockPlayer.playerID)).toBe('CORP: OMNI CONSUMER PRODUCTS');
    });

    it('returns YOUR SHIP for active player personal ship', () => {
      const myPersonalShip = {
        ...mockCorporateShip,
        owningCorporationID: 0,
        owningPlayerID: mockPlayer.playerID,
      };
      expect(getShipOwnerLabel(myPersonalShip, mockPlayer.playerID)).toBe('YOUR SHIP');
    });

    it('returns player name in uppercase for other player personal ship', () => {
      const otherPersonalShip = {
        ...mockCorporateShip,
        owningCorporationID: 0,
        owningPlayerID: 42,
        owningPlayerName: 'Astyanax',
      };
      expect(getShipOwnerLabel(otherPersonalShip, mockPlayer.playerID)).toBe('ASTYANAX');
    });
  });

  describe('ShipContactModal presentation', () => {
    it('displays corporation as owner and does NOT show personal owner for unpiloted corporate vessel', () => {
      render(
        <ShipContactModal
          ship={mockCorporateShip}
          onClose={vi.fn()}
          onBoard={vi.fn()}
          onTransfer={vi.fn()}
          onTow={vi.fn()}
          onHail={vi.fn()}
        />
      );

      expect(screen.getAllByText(/PRETTY HATE MACHINE/i).length).toBeGreaterThan(0);
      expect(screen.getByText(/OWNER:/i).parentElement).toHaveTextContent(/OMNI CONSUMER PRODUCTS/i);
      expect(screen.queryByText(/OWNER:\s*ASTYANAX/i)).toBeNull();
      expect(screen.getByText('UNPILOTED')).toBeInTheDocument();
    });

    it('displays pilot name alongside corporation owner when corporate vessel is piloted', () => {
      const pilotedCorpShip: Ship = {
        ...mockCorporateShip,
        piloted: true,
      };

      render(
        <ShipContactModal
          ship={pilotedCorpShip}
          onClose={vi.fn()}
          onBoard={vi.fn()}
          onTransfer={vi.fn()}
          onTow={vi.fn()}
          onHail={vi.fn()}
        />
      );

      expect(screen.getByText(/OWNER:/i).parentElement).toHaveTextContent(/OMNI CONSUMER PRODUCTS/i);
      expect(screen.getByText(/PILOT:/i).parentElement).toHaveTextContent('Astyanax');
      expect(screen.getByText('PILOTED')).toBeInTheDocument();
    });
  });

  describe('TowingModal password bypass', () => {
    it('does not display access code input for friendly corporate ship and passes empty password', async () => {
      const towShipSpy = vi.spyOn(useShipOpsStore.getState(), 'towShip').mockResolvedValue(true);
      const onClose = vi.fn();

      render(<TowingModal ship={mockCorporateShip} onClose={onClose} />);

      expect(screen.queryByLabelText(/ACCESS CODE/i)).toBeNull();
      expect(screen.queryByText(/ACCESS CODE \(IF REQUIRED\)/i)).toBeNull();

      fireEvent.click(screen.getByRole('button', { name: 'INITIATE TOW' }));

      await waitFor(() => {
        expect(towShipSpy).toHaveBeenCalledWith(
          expect.anything(),
          mockCorporateShip.shipID,
          '',
        );
        expect(onClose).toHaveBeenCalled();
      });
    });

    it('displays access code input when towing an outside ship that has a password', async () => {
      const outsideShip: Ship = {
        ...mockCorporateShip,
        owningCorporationID: 99,
        owningCorporationName: 'Weyland-Yutani',
        owningPlayerID: 999,
        owningPlayerName: 'Bishop',
        password: 'LOCKED',
      };
      const towShipSpy = vi.spyOn(useShipOpsStore.getState(), 'towShip').mockResolvedValue(true);
      const onClose = vi.fn();

      render(<TowingModal ship={outsideShip} onClose={onClose} />);

      expect(screen.getByText(/ACCESS CODE \(IF REQUIRED\)/i)).toBeInTheDocument();
      const input = document.querySelector('input[type="password"]') as HTMLInputElement;
      expect(input).not.toBeNull();
      fireEvent.change(input, { target: { value: 'secretcode' } });

      fireEvent.click(screen.getByRole('button', { name: 'INITIATE TOW' }));

      await waitFor(() => {
        expect(towShipSpy).toHaveBeenCalledWith(
          expect.anything(),
          outsideShip.shipID,
          'secretcode',
        );
      });
    });
  });

  describe('BoardingModal authorized owner behavior', () => {
    it('shows authorized owner message, does not prompt for password, and defaults to BOARD preserving corporate asset', async () => {
      const boardShipSpy = vi.spyOn(useShipOpsStore.getState(), 'boardShip').mockResolvedValue(true);
      const onClose = vi.fn();

      render(<BoardingModal ship={mockCorporateShip} onClose={onClose} />);

      expect(screen.getByText(/This vessel belongs to/i)).toHaveTextContent('the Omni Consumer Products corporation');
      expect(screen.getByText(/No password is required because you are an authorized owner/i)).toBeInTheDocument();
      expect(screen.getByText(/Board keeps its current ownership and password/i)).toBeInTheDocument();

      expect(screen.queryByLabelText(/ACCESS CODE/i)).toBeNull();
      expect(screen.queryByText(/ACCESS CODE/i)).toBeNull();

      expect(screen.getByRole('button', { name: 'BOARD' })).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'CLAIM PERSONAL' })).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'CANCEL' })).toBeInTheDocument();

      fireEvent.click(screen.getByRole('button', { name: 'BOARD' }));

      await waitFor(() => {
        expect(boardShipSpy).toHaveBeenCalledWith(
          expect.anything(),
          mockCorporateShip.shipID,
          '',
          1,
        );
        expect(onClose).toHaveBeenCalled();
      });
    });

    it('allows authorized owner to switch claim to personal property', async () => {
      const boardShipSpy = vi.spyOn(useShipOpsStore.getState(), 'boardShip').mockResolvedValue(true);
      const onClose = vi.fn();

      render(<BoardingModal ship={mockCorporateShip} onClose={onClose} />);

      fireEvent.click(screen.getByRole('button', { name: 'CLAIM PERSONAL' }));

      await waitFor(() => {
        expect(boardShipSpy).toHaveBeenCalledWith(
          expect.anything(),
          mockCorporateShip.shipID,
          '',
          0,
        );
        expect(onClose).toHaveBeenCalled();
      });
    });
  });
});
