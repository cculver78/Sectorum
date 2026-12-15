import { describe, it, expect, beforeEach, vi } from 'vitest';
import { EconomicJobRunner } from './EconomicJobRunner';
import { sectorumApi } from '../api/client';
import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { useAutomationStore } from '../state/useAutomationStore';

async function waitForJobCompletion(timeoutMs = 3000) {
  const started = Date.now();
  while (EconomicJobRunner.isBusy()) {
    if (Date.now() - started > timeoutMs) {
      EconomicJobRunner.stop('Test timed out');
      throw new Error(`Timed out waiting for EconomicJobRunner to complete (${timeoutMs}ms)`);
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }
  return useKnownUniverseStore.getState().recentJobs[0] ?? useKnownUniverseStore.getState().activeJob!;
}

function setupMockUniverse(options?: {
  startingCredits?: number;
  startingHolds?: number;
  fuelBuyPriceA?: number;
  fuelSellPriceB?: number;
  organicsBuyPriceB?: number;
  organicsSellPriceA?: number;
  shields?: number;
  moveHook?: (shipId: number, toSec: number) => Promise<string | null> | string | null;
}) {
  const mockPlayer = {
    playerID: 1,
    playerName: 'Trader',
    currentShipID: 1,
    currentSectorNumber: 10,
    turnsLeft: 100,
    ships: {
      '1': {
        shipID: 1,
        shipName: 'Runner 1',
        shipClassKey: 'scout',
        currentSectorNumber: 10,
        totalHolds: options?.startingHolds ?? 50,
        credits: options?.startingCredits ?? 50000,
        fuelHolds: 0,
        organicsHolds: 0,
        equipmentHolds: 0,
        colonistHolds: 0,
        shields: options?.shields ?? 100,
        disabled: false,
        currentPortID: 0,
      },
    },
  };

  const fuelA = options?.fuelBuyPriceA ?? 20;
  const fuelB = options?.fuelSellPriceB ?? 50;
  const orgB = options?.organicsBuyPriceB ?? 30;
  const orgA = options?.organicsSellPriceA ?? 60;

  const mockSector10 = {
    sectorNumber: 10,
    galaxyId: 1,
    warps: [20],
    port: {
      portID: 10,
      portName: 'Alpha Port',
      portClassification: 'SBB',
      portType: 1,
      fuelPrice: fuelA,
      fuelBuyPrice: fuelA,
      fuelSellPrice: Math.max(1, fuelA - 2),
      fuelOnPort: 1000,
      organicsPrice: orgA,
      organicsBuyPrice: orgA + 5,
      organicsSellPrice: orgA,
      organicsOnPort: 500,
      equipmentPrice: 100,
      equipmentBuyPrice: 105,
      equipmentSellPrice: 100,
      equipmentOnPort: 500,
    },
    ships: [],
    planets: [],
    sectorItems: [],
  };

  const mockSector20 = {
    sectorNumber: 20,
    galaxyId: 1,
    warps: [10],
    port: {
      portID: 20,
      portName: 'Beta Port',
      portClassification: 'BSS',
      portType: 1,
      fuelPrice: fuelB,
      fuelBuyPrice: fuelB + 2,
      fuelSellPrice: fuelB,
      fuelOnPort: 500,
      organicsPrice: orgB,
      organicsBuyPrice: orgB,
      organicsSellPrice: Math.max(1, orgB - 2),
      organicsOnPort: 1000,
      equipmentPrice: 80,
      equipmentBuyPrice: 85,
      equipmentSellPrice: 80,
      equipmentOnPort: 500,
    },
    ships: [],
    planets: [],
    sectorItems: [],
  };

  vi.spyOn(sectorumApi, 'getPlayer').mockImplementation(async () => {
    return JSON.parse(JSON.stringify(mockPlayer));
  });

  vi.spyOn(sectorumApi, 'getSector').mockImplementation(async (_g, sec) => {
    if (sec === 10) return JSON.parse(JSON.stringify(mockSector10));
    if (sec === 20) return JSON.parse(JSON.stringify(mockSector20));
    throw new Error(`Unknown sector ${sec}`);
  });

  vi.spyOn(sectorumApi.movement, 'moveShip').mockImplementation(async (_g, shipId, toSec) => {
    if (options?.moveHook) {
      const hooked = await options.moveHook(Number(shipId), toSec);
      if (hooked !== null) return hooked;
    }
    mockPlayer.currentSectorNumber = toSec;
    mockPlayer.ships['1'].currentSectorNumber = toSec;
    mockPlayer.turnsLeft = Math.max(0, mockPlayer.turnsLeft - 1);
    return `MOVESUCCESSFUL___TW___${JSON.stringify({
      shipID: Number(shipId),
      stoppingSector: toSec,
      sectorEntryStatus: 1,
      tollDemanded: 0,
      actionTerminated: false,
      disabled: false,
      killed: false,
    })}`;
  });

  vi.spyOn(sectorumApi.port, 'dockShip').mockImplementation(async (_g, _s, _sec, portId) => {
    mockPlayer.ships['1'].currentPortID = portId;
    mockPlayer.turnsLeft = Math.max(0, mockPlayer.turnsLeft - 1);
    return 'DOCKSUCCESSFUL|Docked at port';
  });

  vi.spyOn(sectorumApi.port, 'disembarkShip').mockImplementation(async () => {
    mockPlayer.ships['1'].currentPortID = 0;
    mockPlayer.turnsLeft = Math.max(0, mockPlayer.turnsLeft - 1);
    return 'DISEMBARKSUCCESSFUL|Undocked from port';
  });

  vi.spyOn(sectorumApi.port, 'getPortTradeQuote').mockImplementation(async (_g, _s, _p, _sec, commodity, quantity, isBuying) => {
    let unitPrice = 0;
    if (commodity === 'fuel') {
      unitPrice = isBuying ? fuelA : fuelB;
    } else if (commodity === 'organics') {
      unitPrice = isBuying ? orgB : orgA;
    }
    const totalPrice = unitPrice * quantity;
    const dir = isBuying ? 'BUY' : 'SELL';
    return `FULL_QUOTE|${quantity}|${quantity}|${totalPrice}|${unitPrice}|${dir}|2026-09-09|quote-v1`;
  });

  vi.spyOn(sectorumApi.port, 'makeBuyFromPortOffer').mockImplementation(async (_g, _s, _p, _sec, commodity, quantity, price) => {
    mockPlayer.ships['1'].credits -= price;
    const key = (commodity + 'Holds') as 'fuelHolds' | 'organicsHolds' | 'equipmentHolds';
    mockPlayer.ships['1'][key] = (mockPlayer.ships['1'][key] || 0) + quantity;
    return 'OFFERACCEPTED|Purchased cargo';
  });

  vi.spyOn(sectorumApi.port, 'makeSellToPortOffer').mockImplementation(async (_g, _s, _p, _sec, commodity, quantity, price) => {
    mockPlayer.ships['1'].credits += price;
    const key = (commodity + 'Holds') as 'fuelHolds' | 'organicsHolds' | 'equipmentHolds';
    mockPlayer.ships['1'][key] = Math.max(0, (mockPlayer.ships['1'][key] || 0) - quantity);
    return 'OFFERACCEPTED|Sold cargo';
  });

  return { mockPlayer, mockSector10, mockSector20 };
}

describe('EconomicJobRunner', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
    useKnownUniverseStore.getState().reset();
    useAutomationStore.getState().clearAutomation();
    EconomicJobRunner.reset();
    useSessionStore.setState({
      activeGalaxyId: 1,
      sessionGuid: 'test-session-guid',
    });

    useGameStore.setState({
      sector: {
        sectorNumber: 10,
        galaxyId: 1,
        warps: [20],
        port: {
          portID: 10,
          portName: 'Alpha Port',
          portClassification: 'SBB',
          portType: 1,
          fuelPrice: 20,
          fuelOnPort: 1000,
          organicsPrice: 50,
          organicsOnPort: 500,
          equipmentPrice: 100,
          equipmentOnPort: 500,
        },
        ships: [],
        planets: [],
        sectorItems: [],
      } as any,
      player: {
        playerID: 1,
        playerName: 'Trader',
        currentShipID: 1,
        currentSectorNumber: 10,
        turnsLeft: 100,
        ships: {
          '1': {
            shipID: 1,
            shipName: 'Runner 1',
            shipClassKey: 'scout',
            currentSectorNumber: 10,
            totalHolds: 50,
            credits: 50000,
            fuelHolds: 0,
            organicsHolds: 0,
            equipmentHolds: 0,
            colonistHolds: 0,
            shields: 100,
            disabled: false,
            currentPortID: 0,
          },
        },
      } as any,
    });

    // Populate visited sectors
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, {
      sectorNumber: 10,
      portType: 1,
      portClassification: 'SBB',
      dangerInSector: false,
      warps: [20],
    } as any);
    store.visitedSectors.set(20, {
      sectorNumber: 20,
      portType: 1,
      portClassification: 'BSS',
      dangerInSector: false,
      warps: [10],
    } as any);
  });

  it('rejects starting a job when turns are below or equal to reserve floor', async () => {
    useGameStore.setState({
      player: {
        currentShipID: 1,
        currentSectorNumber: 10,
        turnsLeft: 15, // Less than default reserve of max(20, 10% of 15) = 20
        ships: {
          '1': {
            shipID: 1,
            shipName: 'Runner 1',
            totalHolds: 50,
            credits: 50000,
          },
        },
      } as any,
    });

    const result = await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
    });

    expect(result).toContain('ERROR: Turns remaining');
    expect(result).toContain('reserve turns floor');
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('calculates and freezes turn reserve using nullish fallback', async () => {
    // Starting turns = 100
    // Default reserve = max(20, ceil(100 * 0.10)) = 20
    const res = await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      stepDelayMs: 5000, // keep it running
    });

    expect(res).toContain('Reserve: 20 turns');
    expect(EconomicJobRunner.isRunning()).toBe(true);

    // Stop the running job
    EconomicJobRunner.stop('Test cleanup');
  });

  it('respects user-specified reserve turns', async () => {
    const res = await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      reserveTurns: 45,
      stepDelayMs: 5000,
    });

    expect(res).toContain('Reserve: 45 turns');
    EconomicJobRunner.stop('Test cleanup');
  });

  it('prevents starting a second job when automation lock is held', async () => {
    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      stepDelayMs: 5000,
    });

    const secondStart = await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
    });

    expect(secondStart).toContain('ERROR: Automation is already running');
    EconomicJobRunner.stop('Test cleanup');
  });

  it('can be stopped cleanly via universal cancellation callback', async () => {
    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      stepDelayMs: 5000,
    });

    expect(EconomicJobRunner.isRunning()).toBe(true);
    useAutomationStore.getState().cancelActiveExecution('User stopped');
    await waitForJobCompletion();
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('completes a full trade cycle between Sector 10 and 20, validating the route', async () => {
    setupMockUniverse();

    const startMsg = await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      repeat: 1,
      stepDelayMs: 0,
    });

    expect(startMsg).toContain('TRADE JOB #');
    const job = await waitForJobCompletion();

    expect(job.state).toBe('COMPLETED');
    expect(job.cyclesCompleted).toBe(1);
    expect(job.netProfit).toBeGreaterThan(0);
    expect(useKnownUniverseStore.getState().isRouteValidated(10, 20)).toBe(true);
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('scales down purchase quantity when keepCash constraint applies', async () => {
    const { mockPlayer } = setupMockUniverse({
      startingCredits: 50000,
      startingHolds: 100, // 100 holds * 20 cr = 2000 cr unscaled
    });
    const buySpy = vi.spyOn(sectorumApi.port, 'makeBuyFromPortOffer');

    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      repeat: 1,
      keepCash: 49000, // available = 50000 - 49000 = 1000 cr -> 1000 / 20 = 50 units
      stepDelayMs: 0,
    });

    const job = await waitForJobCompletion();
    expect(job.state).toBe('COMPLETED');
    // First purchase was scaled to 50 holds to preserve 49,000 cr keepCash floor
    expect(buySpy).toHaveBeenCalledWith(
      1, 1, 10, 10, 'fuel', 50, 1000, 'test-session-guid', undefined, 'quote-v1'
    );
    expect(mockPlayer.ships['1'].credits).toBeGreaterThanOrEqual(49000);
  });

  it('aborts execution when movement encounters a toll demand', async () => {
    setupMockUniverse({
      moveHook: (shipId, toSec) => {
        return `MOVESUCCESSFUL___TW___${JSON.stringify({
          shipID: shipId,
          stoppingSector: toSec,
          sectorEntryStatus: 1,
          tollDemanded: 250, // toll demanded
          actionTerminated: false,
          disabled: false,
          killed: false,
        })}`;
      },
    });

    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      stepDelayMs: 0,
    });

    const job = await waitForJobCompletion();
    expect(job.state).toBe('STOPPED');
    expect(job.stopReason).toContain('toll, challenge, hazard, or combat blocker');
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('aborts execution when ship takes shield damage during travel', async () => {
    const { mockPlayer } = setupMockUniverse({
      moveHook: (shipId, toSec) => {
        mockPlayer.currentSectorNumber = toSec;
        mockPlayer.ships['1'].currentSectorNumber = toSec;
        mockPlayer.ships['1'].shields = 40; // shield damage from 100 -> 40
        mockPlayer.turnsLeft -= 1;
        return `MOVESUCCESSFUL___TW___${JSON.stringify({
          shipID: shipId,
          stoppingSector: toSec,
          sectorEntryStatus: 1,
          tollDemanded: 0,
          actionTerminated: false,
          disabled: false,
          killed: false,
        })}`;
      },
    });

    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      stepDelayMs: 0,
    });

    const job = await waitForJobCompletion();
    expect(job.state).toBe('STOPPED');
    expect(job.stopReason).toContain('Ship damage or disablement detected during travel.');
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('aborts with on-change stop when market data does not meet minProfit requirements', async () => {
    setupMockUniverse({
      fuelBuyPriceA: 40,
      fuelSellPriceB: 45, // A→B fuel profit: 5 cr/unit × 50 holds = 250 cr
      // B→A organics profit: (60 - 30) × 50 = 1,500 cr
      // Both legs fall below the 3,000 cr minProfit threshold
    });

    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      minProfit: 3000, // Requires at least 3000 cr profit
      onChangePolicy: 'stop',
      stepDelayMs: 0,
    });

    const job = await waitForJobCompletion();
    expect(job.state).toBe('STOPPED');
    expect(job.stopReason).toBe('Live market data has no qualifying trade.');
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('completes when target credits threshold is reached', async () => {
    setupMockUniverse({
      startingCredits: 50000,
    });

    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      targetCredits: 50000, // already at target
      stepDelayMs: 0,
    });

    const job = await waitForJobCompletion();
    expect(job.state).toBe('COMPLETED');
    expect(job.stopReason).toBe('Target ship credits reached.');
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('completes mid-cycle when sale proceeds push credits across targetCredits threshold', async () => {
    setupMockUniverse({
      startingCredits: 49000, // Buys fuel for 1000 (48k), sells at 20 for 2500 (50.5k >= 50k)
    });

    await EconomicJobRunner.start({
      sectorA: 10,
      sectorB: 20,
      targetCredits: 50000,
      stepDelayMs: 0,
    });

    const job = await waitForJobCompletion();
    expect(job.state).toBe('COMPLETED');
    expect(job.stopReason).toBe('Target ship credits reached.');
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });
});
