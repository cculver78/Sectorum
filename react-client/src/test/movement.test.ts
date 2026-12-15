import { afterEach, describe, expect, it, vi } from 'vitest';
import { parseShipActionResult, type Player, type ShipActionResult } from '../models';
import { SectorEntryStatus } from '../api/protocolCodes';
import { TW_SEPARATOR } from '../api/protocol';
import { sectorumApi } from '../api/client';
import { useMovementStore } from '../state/movementStore';
import { useCombatStore } from '../stores/useCombatStore';
import { useGalaxyStore, usePlayerStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { useMapStore } from '../state/mapStore';

describe('Ship Movement and Sector Entry Resolution', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    useMovementStore.getState().reset();
    useCombatStore.getState().reset();
    useMapStore.setState({ hasLoaded: true, mapNotes: {}, error: null });
  });

  it('parses normal arrival ShipActionResult with turns and fuel', () => {
    const payload = {
      sectorNumber: 104,
      shipID: 55,
      podded: false,
      killed: false,
      disabled: false,
      destroyed: false,
      turnsLeft: 340,
      fuelHolds: 180,
      lastSectorNumber: 103,
      sectorEntryStatus: 1,
      stoppingSector: 104,
      actionTerminated: false,
      actionSuccess: true,
    };

    const sar = parseShipActionResult(payload);
    expect(sar.sectorNumber).toBe(104);
    expect(sar.turnsLeft).toBe(340);
    expect(sar.fuelHolds).toBe(180);
    expect(sar.sectorEntryStatus).toBe(1);
    expect(sar.actionTerminated).toBe(false);
  });

  it('parses defensive fighters interception challenge', () => {
    const payload = {
      sectorNumber: 200,
      shipID: 55,
      sectorEntryStatus: SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE,
      stoppingSector: 200,
      attackerResult: 'DEFENSE_ENGAGED',
      defenderResult: 'SHIELDS_HOLD',
    };

    const sar = parseShipActionResult(payload);
    expect(sar.sectorEntryStatus).toBe(20);
    expect(sar.attackerResult).toBe('DEFENSE_ENGAGED');
  });

  it('parses toll fighters interception challenge with demanded credits', () => {
    const payload = {
      sectorNumber: 205,
      shipID: 55,
      sectorEntryStatus: SectorEntryStatus.TOLL_FIGHTERS_CHALLENGE,
      tollDemanded: 25000,
    };

    const sar = parseShipActionResult(payload);
    expect(sar.sectorEntryStatus).toBe(30);
    expect(sar.tollDemanded).toBe(25000);
  });

  it('parses terminated movement when blocked or podded', () => {
    const payload = {
      sectorNumber: 1,
      shipID: 55,
      podded: true,
      killed: true,
      actionTerminated: true,
      turnsLeft: 0,
    };

    const sar = parseShipActionResult(payload);
    expect(sar.podded).toBe(true);
    expect(sar.actionTerminated).toBe(true);
    expect(sar.turnsLeft).toBe(0);
  });

  it('parses homeworld discovery and cargo cache quest flags', () => {
    const payload = {
      sectorNumber: 674,
      shipID: 55,
      actionSuccess: true,
      discoveredHomeworldKey: 'gorgon',
      cargoCacheRetrieved: true,
    };

    const sar = parseShipActionResult(payload);
    expect(sar.discoveredHomeworldKey).toBe('gorgon');
    expect(sar.cargoCacheRetrieved).toBe(true);
  });

  it('shows the combat report and preserves autopilot continuation after an attack action', async () => {
    const player = {
      galaxyID: 7,
      currentShipID: 55,
      locationType: 1, currentSectorNumber: 200,
      ships: {
        '55': { shipID: 55, locationType: 1, currentSectorNumber: 200 },
      },
    } as unknown as Player;
    const entrySar = {
      sectorNumber: 200,
      shipID: 55,
      sectorEntryStatus: SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE,
      stoppingSector: 200,
      lastSectorNumber: 199,
    } as unknown as ShipActionResult;
    const combatSar = {
      sectorNumber: 200,
      shipID: 55,
      stoppingSector: 200,
      lastSectorNumber: 199,
      sectorEntryStatus: SectorEntryStatus.IN_SECTOR,
      attackerResult: 'DESTROYED',
      defenderResult: 'SAFE',
    };
    const result = [
      'ENTERING SECTOR #200:',
      '100 ENEMY FIGHTERS ATTACK YOUR SHIP!',
      'SHIP COMBAT STRENGTH (50 + 50)',
      'SHIP WINS!',
    ].join('\n') + TW_SEPARATOR + JSON.stringify(combatSar);

    useSessionStore.setState({ sessionGuid: 'session-1' });
    useGalaxyStore.setState({ activeGalaxyId: 7 });
    usePlayerStore.setState({ player, load: vi.fn().mockResolvedValue(undefined) });
    useNoticeStore.setState({ notices: [] });
    useMovementStore.setState({
      entryPrompt: {
        status: SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE,
        reportText: 'DEFENSIVE FIGHTERS DETECTED',
        sar: entrySar,
        fromSector: 199,
        toSector: 200,
        autopilotPath: [200, 201, 202],
        autopilotMode: 'express',
      },
    });
    vi.spyOn(sectorumApi.movement, 'continueShipMove').mockResolvedValue(result);

    await useMovementStore.getState().continueMove('ATTACK');

    expect(useCombatStore.getState().showBattleReport).toBe(true);
    expect(useCombatStore.getState().lastReport?.outcome).toBe('victory');
    expect(useNoticeStore.getState().notices).not.toContainEqual(
      expect.objectContaining({ title: 'ACTION RESOLVED' }),
    );
    expect(useMovementStore.getState().autopilotResolution).toMatchObject({
      path: [200, 201, 202],
      apMode: 'express',
      battleReportShown: true,
      sectorNumber: 200,
    });
  });

  it('labels tractor-beam movement reports as planetary defense notifications', async () => {
    const player = {
      galaxyID: 7,
      currentShipID: 55,
      locationType: 1, currentSectorNumber: 199,
      turnsLeft: 100,
      ships: {
        '55': {
          shipID: 55,
          locationType: 1, currentSectorNumber: 199,
          currentPortID: 0,
          currentPlanetID: 0,
          inventory: [],
        },
      },
    } as unknown as Player;
    const result = 'TRACTOR BEAM (FORTRESS) KEEPS SHIP FROM MOVING!' + TW_SEPARATOR + JSON.stringify({
      sectorNumber: 199,
      shipID: 55,
      actionTerminated: true,
      stoppingSector: 199,
    });

    useSessionStore.setState({ sessionGuid: 'session-1' });
    useGalaxyStore.setState({ activeGalaxyId: 7 });
    usePlayerStore.setState({ player, load: vi.fn().mockResolvedValue(undefined) });
    useNoticeStore.setState({ notices: [] });
    vi.spyOn(sectorumApi.movement, 'moveShip').mockResolvedValue(result);

    await useMovementStore.getState().moveShip(200);

    expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
      type: 'danger',
      title: 'TRACTOR BEAM ENGAGED',
      message: 'TRACTOR BEAM (FORTRESS) KEEPS SHIP FROM MOVING!',
    }));
  });

  it('labels ion-cannon movement reports as planetary defense notifications', async () => {
    const player = {
      galaxyID: 7,
      currentShipID: 55,
      locationType: 1, currentSectorNumber: 199,
      turnsLeft: 100,
      ships: {
        '55': {
          shipID: 55,
          locationType: 1, currentSectorNumber: 199,
          currentPortID: 0,
          currentPlanetID: 0,
          inventory: [],
        },
      },
    } as unknown as Player;
    const result = '---P1: ION CANNON DOES 20 DAMAGE! SHIP LOSES 10 FIGHTERS AND 10 SHIELDS!' + TW_SEPARATOR + JSON.stringify({
      sectorNumber: 200,
      shipID: 55,
      actionTerminated: false,
      stoppingSector: 200,
    });

    useSessionStore.setState({ sessionGuid: 'session-1' });
    useGalaxyStore.setState({ activeGalaxyId: 7 });
    usePlayerStore.setState({ player, load: vi.fn().mockResolvedValue(undefined) });
    useNoticeStore.setState({ notices: [] });
    vi.spyOn(sectorumApi.movement, 'moveShip').mockResolvedValue(result);

    await useMovementStore.getState().moveShip(200);

    expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
      type: 'danger',
      title: 'ION CANNON FIRE',
      message: '---P1: ION CANNON DOES 20 DAMAGE! SHIP LOSES 10 FIGHTERS AND 10 SHIELDS!',
    }));
  });
});
