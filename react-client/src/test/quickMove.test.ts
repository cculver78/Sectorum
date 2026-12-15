import { describe, expect, it, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import React from 'react';
import type { Sector, Ship, VisitedSectorData, Player } from '../models';
import { hasDirectWarpToTarget, isKnownCompassTarget } from '../components/game/QuickMoveModal';
import { PendingDepartureModal } from '../components/game/PendingDepartureModal';
import { useMovementStore } from '../state/movementStore';
import { useGalaxyStore, usePlayerStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { useMapStore } from '../state/mapStore';
import { usePlanetStore } from '../state/planetStore';
import { sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';

describe('Quick Move routing', () => {
  const sector = {
    warps: [
      { sectorNumberTo: 12 },
    ],
  } as unknown as Sector;

  const ship = {
    locationType: 1, currentSectorNumber: 4,
    currentPortID: 0,
    currentPlanetID: 0,
    inventory: [{ itemKey: 'artifactCelestialCompass', count: 1 }],
  } as unknown as Ship;

  const visitedSectors = [
    { sectorNumber: 12 },
    { sectorNumber: 23 },
  ] as unknown as VisitedSectorData[];

  it('detects a direct warp destination', () => {
    expect(hasDirectWarpToTarget(sector, 12)).toBe(true);
    expect(hasDirectWarpToTarget(sector, 23)).toBe(false);
  });

  it('allows a Compass jump only to a visited destination', () => {
    expect(isKnownCompassTarget(ship, 23, visitedSectors)).toBe(true);
    expect(isKnownCompassTarget(ship, 99, visitedSectors)).toBe(false);
    expect(isKnownCompassTarget(ship, 4, visitedSectors)).toBe(false);
  });
});

describe('Quick Move departure flow and Fedspace limit handling', () => {
  const originalMoveShip = useMovementStore.getState().moveShip;

  beforeEach(() => {
    vi.restoreAllMocks();
    useMovementStore.setState({ moveShip: originalMoveShip });
    useMovementStore.getState().reset();
    useNoticeStore.setState({ notices: [] });
    useMapStore.setState({ hasLoaded: true, mapNotes: {}, error: null });
    useSessionStore.setState({ sessionGuid: 'test-session' });
    useGalaxyStore.setState({ activeGalaxyId: 1 });
  });

  it('intercepts moveShip when landed on a planet, preserving usingCompass in pendingDepartureWarp', async () => {
    const player = {
      galaxyID: 1,
      currentShipID: 10,
      locationType: 1, currentSectorNumber: 5,
      turnsLeft: 100,
      ships: {
        '10': {
          shipID: 10,
          locationType: 1, currentSectorNumber: 5,
          currentPlanetID: 42,
          currentPortID: 0,
          inventory: [{ itemKey: 'artifactCelestialCompass', count: 1 }],
        },
      },
    } as unknown as Player;
    usePlayerStore.setState({ player });

    const result = await useMovementStore.getState().moveShip(20, false, false, '', 'NONE', true);

    expect(result).toBe(false);
    expect(useMovementStore.getState().pendingDepartureWarp).toEqual({
      type: 'planet',
      toSector: 20,
      usingAutopilot: false,
      pathStr: '',
      apMode: 'NONE',
      usingCompass: true,
    });
  });

  it('intercepts moveShip when docked at a port, preserving usingCompass in pendingDepartureWarp', async () => {
    const player = {
      galaxyID: 1,
      currentShipID: 10,
      locationType: 1, currentSectorNumber: 5,
      turnsLeft: 100,
      ships: {
        '10': {
          shipID: 10,
          locationType: 1, currentSectorNumber: 5,
          currentPlanetID: 0,
          currentPortID: 7,
          inventory: [{ itemKey: 'artifactCelestialCompass', count: 1 }],
        },
      },
    } as unknown as Player;
    usePlayerStore.setState({ player });

    const result = await useMovementStore.getState().moveShip(20, false, false, '', 'NONE', true);

    expect(result).toBe(false);
    expect(useMovementStore.getState().pendingDepartureWarp).toEqual({
      type: 'port',
      toSector: 20,
      usingAutopilot: false,
      pathStr: '',
      apMode: 'NONE',
      usingCompass: true,
    });
  });

  it('renders PendingDepartureModal with jump button when using Compass on planet', async () => {
    useMovementStore.setState({
      pendingDepartureWarp: {
        type: 'planet',
        toSector: 50,
        usingAutopilot: false,
        pathStr: '',
        apMode: 'NONE',
        usingCompass: true,
      },
    });

    const launchSpy = vi.fn().mockResolvedValue(true);
    vi.spyOn(usePlanetStore.getState(), 'launch').mockImplementation(launchSpy);
    const moveShipSpy = vi.spyOn(useMovementStore.getState(), 'moveShip').mockResolvedValue(true);

    render(React.createElement(PendingDepartureModal));

    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(screen.getByText(/You cannot jump while landed on a planet/i)).toBeInTheDocument();
    const jumpBtn = screen.getByRole('button', { name: 'LEAVE PLANET & JUMP' });
    expect(jumpBtn).toBeInTheDocument();

    fireEvent.click(jumpBtn);
    expect(launchSpy).toHaveBeenCalled();
    await Promise.resolve();
    expect(moveShipSpy).toHaveBeenCalledWith(50, false, false, '', 'NONE', true, true);
  });

  it('handles FEDSPACE_SECTOR_FULL failure response with capacity notice', async () => {
    const player = {
      galaxyID: 1,
      currentShipID: 10,
      locationType: 1, currentSectorNumber: 5,
      turnsLeft: 100,
      ships: {
        '10': {
          shipID: 10,
          locationType: 1, currentSectorNumber: 5,
          currentPlanetID: 0,
          currentPortID: 0,
          inventory: [],
        },
      },
    } as unknown as Player;
    usePlayerStore.setState({ player });

    vi.spyOn(sectorumApi.movement, 'moveShip').mockResolvedValue(
      `${ProtocolCodes.FAILURE}|FEDSPACE_SECTOR_FULL|max=10|current=10`,
    );

    const result = await useMovementStore.getState().moveShip(2);
    expect(result).toBe(false);

    const notices = useNoticeStore.getState().notices;
    expect(notices).toHaveLength(1);
    expect(notices[0]).toMatchObject({
      type: 'warning',
      title: 'FEDERATION SECTOR AT CAPACITY',
    });
    expect(notices[0].message).toContain('Federation regulations limit sectors 1–10 to 10 ships');
  });
});
