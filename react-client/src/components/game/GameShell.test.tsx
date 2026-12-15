import { render, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { GameShell } from './GameShell';
import { useMapStore } from '../../state/mapStore';
import { useMessageStore } from '../../state/messageStore';
import { useCommunicationsStore } from '../../state/useCommunicationsStore';
import type { Player, Sector, Ship } from '../../models';

vi.mock('../../features/map/StarmapView', () => ({
  StarmapView: () => null,
}));

function makePlayer(): Player {
  return {
    playerID: 7,
    galaxyID: 3,
    playerName: 'TEST COMMANDER',
    currentSectorNumber: 42,
    currentShipID: 11,
    currentLevel: 1,
    experience: 0,
    alignment: 0,
    turnsLeft: 100,
    bankCredits: 0,
    corporationID: 0,
    ships: {},
  } as Player;
}

function makeShip(): Ship {
  return {
    shipID: 11,
    galaxyID: 3,
    owningPlayerID: 7,
    shipClassKey: 'scout',
    shipName: 'TEST SHIP',
    currentSectorNumber: 42,
    currentPortID: 0,
    currentPlanetID: 0,
    totalHolds: 20,
    fuelHolds: 10,
    organicsHolds: 0,
    equipmentHolds: 0,
    colonistHolds: 0,
    fighters: 0,
    shields: 10,
    credits: 100,
    disabled: false,
    piloted: true,
    owningCorporationID: 0,
    owningCorporationName: '',
    owningPlayerName: 'TEST COMMANDER',
    inventory: [],
  };
}

function makeSector(): Sector {
  return {
    sectorNumber: 42,
    planets: [],
    ships: [],
    warps: [],
  } as unknown as Sector;
}

describe('GameShell shared data loading', () => {
  let originalLoadMapData: ReturnType<typeof useMapStore.getState>['loadMapData'] | undefined;

  afterEach(() => {
    useMessageStore.getState().stopMonitor();
    useCommunicationsStore.getState().stopMailboxMonitor();
    if (originalLoadMapData) {
      useMapStore.setState({ loadMapData: originalLoadMapData });
      originalLoadMapData = undefined;
    }
  });

  it('loads map data when entering the game before the Starmap is opened', async () => {
    originalLoadMapData = useMapStore.getState().loadMapData;
    const loadMapData = vi.fn().mockResolvedValue(undefined);
    useMapStore.setState({ loadMapData });

    const { unmount } = render(
      <GameShell
        galaxyName="TEST GALAXY"
        player={makePlayer()}
        ship={makeShip()}
        sector={makeSector()}
        onLogout={vi.fn()}
        activeView="sector"
        onChangeView={vi.fn()}
      >
        <div>SECTOR VIEW</div>
      </GameShell>,
    );

    await waitFor(() => expect(loadMapData).toHaveBeenCalledTimes(1));

    unmount();
  });
});
