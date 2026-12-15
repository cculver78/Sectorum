import { describe, it, expect, beforeEach } from 'vitest';
import { TradeDiscovery } from './TradeDiscovery';
import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { useGameStore } from '../state/useGameStore';
import { VisitedSectorData, PortSummary } from '../models';

function mockVsd(partial: Partial<VisitedSectorData>): VisitedSectorData {
  return {
    galaxyID: 1,
    playerID: 1,
    sectorNumber: 1,
    sectorCoord: { x: 0, y: 0, z: 0 },
    portType: 0,
    portClassification: '',
    portTypeAndDisposition: '',
    dangerInSector: false,
    warps: [],
    numPlanets: 0,
    numShips: 0,
    numFighters: 0,
    numMines: 0,
    ...partial,
  } as VisitedSectorData;
}

function mockPort(partial: Partial<PortSummary>): PortSummary {
  return {
    portID: 1,
    portName: 'Test Port',
    portType: 1,
    portClassification: 'SBB',
    fuelPrice: 10,
    fuelOnPort: 1000,
    fuelMaxHolds: 1000,
    organicsPrice: 20,
    organicsOnPort: 1000,
    organicsMaxHolds: 1000,
    equipmentPrice: 30,
    equipmentOnPort: 1000,
    equipmentMaxHolds: 1000,
    ...partial,
  } as PortSummary;
}

describe('TradeDiscovery', () => {
  beforeEach(() => {
    useKnownUniverseStore.getState().reset();
    useGameStore.setState({
      sector: {
        sectorNumber: 1,
        galaxyId: 1,
        warps: [2, 3],
        port: null,
        ships: [],
        planets: [],
        sectorItems: [],
      } as any,
      player: {
        currentShipID: 'ship-1',
        turnsLeft: 100,
        ships: {
          'ship-1': {
            shipID: 'ship-1',
            shipName: 'Merchant Vessel',
            totalHolds: 50,
            credits: 100000,
          },
        },
      } as any,
    });
  });

  it('finds shortest path across known visited sectors using BFS', () => {
    const vs1 = mockVsd({
      sectorNumber: 1,
      portType: 1,
      portClassification: 'SBB',
      dangerInSector: false,
      warps: [2, 3],
    });
    const vs2 = mockVsd({
      sectorNumber: 2,
      portType: 0,
      portClassification: '',
      dangerInSector: false,
      warps: [1, 4],
    });
    const vs3 = mockVsd({
      sectorNumber: 3,
      portType: 0,
      portClassification: '',
      dangerInSector: false,
      warps: [1],
    });
    const vs4 = mockVsd({
      sectorNumber: 4,
      portType: 1,
      portClassification: 'BSS',
      dangerInSector: false,
      warps: [2],
    });

    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(1, vs1);
    store.visitedSectors.set(2, vs2);
    store.visitedSectors.set(3, vs3);
    store.visitedSectors.set(4, vs4);

    const path = TradeDiscovery.findShortestKnownPath(1, 4);
    expect(path).toEqual([1, 2, 4]);

    const unreachable = TradeDiscovery.findShortestKnownPath(1, 999);
    expect(unreachable).toBeNull();
  });

  it('correctly categorizes port commodity directions from classification string', () => {
    // SBB: Sells Fuel, Buys Organics, Buys Equipment
    expect(TradeDiscovery.getCommodityDirection('SBB', 'fuel')).toBe('S');
    expect(TradeDiscovery.getCommodityDirection('SBB', 'organics')).toBe('B');
    expect(TradeDiscovery.getCommodityDirection('SBB', 'equipment')).toBe('B');

    // BSS: Buys Fuel, Sells Organics, Sells Equipment
    expect(TradeDiscovery.getCommodityDirection('BSS', 'fuel')).toBe('B');
    expect(TradeDiscovery.getCommodityDirection('BSS', 'organics')).toBe('S');
    expect(TradeDiscovery.getCommodityDirection('BSS', 'equipment')).toBe('S');
  });

  it('discovers candidate routes with unknown prices when reports are not cached', () => {
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, mockVsd({
      sectorNumber: 10,
      portType: 1,
      portClassification: 'SBB',
      dangerInSector: false,
      warps: [20],
    }));
    store.visitedSectors.set(20, mockVsd({
      sectorNumber: 20,
      portType: 1,
      portClassification: 'BSS',
      dangerInSector: false,
      warps: [10],
    }));

    const routes = TradeDiscovery.findTradeRoutes({ withinHops: 5 });
    expect(routes.length).toBeGreaterThan(0);
    const r = routes[0];
    expect(r.legs[0].originSector).toBe(10);
    expect(r.legs[0].destinationSector).toBe(20);
    expect(r.legs[0].hops).toBe(1);
    expect(r.confidence).toBe('Candidate');
    // Discrete action turns: 1 hop forward, 1 hop return, 2 docks, 2 undocks = 1 + 1 + 2 + 2 = 6 turns
    expect(r.cycleTurnCost).toBe(6);
  });

  it('discovers estimated routes with calculated profit and discrete action turn cost when reports are cached', () => {
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, mockVsd({
      sectorNumber: 10,
      portType: 1,
      portClassification: 'SBB', // Sells fuel, buys organics, buys equipment
      dangerInSector: false,
      warps: [20],
    }));
    store.visitedSectors.set(20, mockVsd({
      sectorNumber: 20,
      portType: 1,
      portClassification: 'BSS', // Buys fuel, sells organics, sells equipment
      dangerInSector: false,
      warps: [10],
    }));

    const portA = mockPort({
      portID: 10,
      portName: 'Port Alpha',
      portClassification: 'SBB',
      fuelPrice: 15, // Port sells at 15
      fuelOnPort: 1000,
      organicsPrice: 50, // Port buys at 50
      organicsOnPort: 500,
      equipmentPrice: 100, // Port buys at 100
      equipmentOnPort: 100,
    });

    const portB = mockPort({
      portID: 20,
      portName: 'Port Beta',
      portClassification: 'BSS',
      fuelPrice: 35, // Port buys at 35 (Unit profit = 20)
      fuelOnPort: 500,
      organicsPrice: 20, // Port sells at 20 (Port A buys at 50, unit profit = 30)
      organicsOnPort: 1000,
      equipmentPrice: 60, // Port sells at 60 (Port A buys at 100, unit profit = 40)
      equipmentOnPort: 1000,
    });

    store.recordPortReport(10, portA);
    store.recordPortReport(20, portB);

    const routes = TradeDiscovery.findTradeRoutes({ withinHops: 5 });
    expect(routes.length).toBe(1);
    const r = routes[0];
    expect(r.confidence).toBe('Estimated');
    // Forward leg: Buy fuel at 15, sell at 35 -> 20 profit * 50 holds = 1,000 cr
    expect(r.legs[0].commodity).toBe('fuel');
    expect(r.legs[0].estimatedTotalProfit).toBe(1000);

    // Return leg: Buy equipment at 60, sell at 100 -> 40 profit * 50 holds = 2,000 cr
    expect(r.legs[1]?.commodity).toBe('equipment');
    expect(r.legs[1]?.estimatedTotalProfit).toBe(2000);
    expect(r.legs[1]?.estimatedQuantity).toBe(50);

    // Total cycle profit = 1,000 + 2,000 = 3,000 cr
    expect(r.cycleProfit).toBe(3000);
    // Cycle turn cost: 1 hop forward + 1 hop return + 2 docks + 2 undocks = 6 turns
    expect(r.cycleTurnCost).toBe(6);
    // Cycle PPT: 3,000 / 6 = 500 PPT
    expect(r.cyclePPT).toBe(500);

    // A live execution can promote the cached pair to the validated tier.
    store.markRouteValidated(10, 20);
    expect(TradeDiscovery.findTradeRoutes({ withinHops: 5 })[0].confidence).toBe('Validated');
  });

  it('does not invent a reverse route for a directed known-universe graph', () => {
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, mockVsd({ sectorNumber: 10, portType: 1, portClassification: 'SBB', warps: [20] }));
    store.visitedSectors.set(20, mockVsd({ sectorNumber: 20, portType: 1, portClassification: 'BSS', warps: [] }));

    expect(TradeDiscovery.findShortestKnownPath(20, 10)).toBeNull();
    expect(TradeDiscovery.findTradeRoutes({ withinHops: 5 })).toHaveLength(0);
  });

  it('ignores malformed or non-standard port classifications', () => {
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, mockVsd({ sectorNumber: 10, portType: 1, portClassification: 'XYZ', warps: [20] }));
    store.visitedSectors.set(20, mockVsd({ sectorNumber: 20, portType: 1, portClassification: 'BSS', warps: [10] }));

    expect(TradeDiscovery.findPorts({ withinHops: 5, fromSector: 10 })).toHaveLength(1);
    expect(TradeDiscovery.findPorts({ withinHops: 5, fromSector: 10 })[0].sectorNumber).toBe(20);
  });

  it('finds the best reachable pair when the current sector is not itself a port', () => {
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(1, mockVsd({ sectorNumber: 1, portType: 0, warps: [10] }));
    store.visitedSectors.set(10, mockVsd({ sectorNumber: 10, portType: 1, portClassification: 'SBB', warps: [20] }));
    store.visitedSectors.set(20, mockVsd({ sectorNumber: 20, portType: 1, portClassification: 'BSS', warps: [10] }));
    useGameStore.setState({
      player: {
        currentShipID: 'ship-1',
        currentSectorNumber: 1,
        turnsLeft: 100,
        ships: { 'ship-1': { shipID: 'ship-1', totalHolds: 50, credits: 100000 } },
      } as any,
    });

    const best = TradeDiscovery.findBestTrade();
    expect(best?.legs[0].originSector).toBe(10);
    expect(best?.legs[0].destinationSector).toBe(20);
    expect(best?.startupTurnCost).toBe(2); // one warp plus one dock
  });

  it('filters ports by selling and buying commodity criteria', () => {
    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, mockVsd({
      sectorNumber: 10,
      portType: 1,
      portClassification: 'SBB', // Sells fuel
      dangerInSector: false,
      warps: [1],
    }));
    store.visitedSectors.set(20, mockVsd({
      sectorNumber: 20,
      portType: 1,
      portClassification: 'BSB', // Sells organics
      dangerInSector: false,
      warps: [1],
    }));
    store.visitedSectors.set(1, mockVsd({
      sectorNumber: 1,
      portType: 0,
      portClassification: '',
      dangerInSector: false,
      warps: [10, 20],
    }));

    const fuelSellingPorts = TradeDiscovery.findPorts({ sellingCommodity: 'fuel', withinHops: 5, fromSector: 1 });
    expect(fuelSellingPorts.map((p) => p.sectorNumber)).toContain(10);
    expect(fuelSellingPorts.map((p) => p.sectorNumber)).not.toContain(20);

    const organicsSellingPorts = TradeDiscovery.findPorts({ sellingCommodity: 'organics', withinHops: 5, fromSector: 1 });
    expect(organicsSellingPorts.map((p) => p.sectorNumber)).toContain(20);
    expect(organicsSellingPorts.map((p) => p.sectorNumber)).not.toContain(10);
  });
});
