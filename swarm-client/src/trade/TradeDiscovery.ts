import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { useGameStore } from '../state/useGameStore';
import {
  TradeCommodity,
  ConfidenceTier,
  TradeLeg,
  TradeRouteSummary,
} from './TradeTypes';

export interface FindPortsOptions {
  buyingCommodity?: TradeCommodity;
  sellingCommodity?: TradeCommodity;
  withinHops?: number;
  fromSector?: number;
}

export interface DiscoveredPort {
  sectorNumber: number;
  name: string;
  classification: string;
  portType: number;
  hopsFromOrigin?: number;
  pathFromOrigin?: number[];
  reportAgeMs?: number;
  fuelDirection: 'B' | 'S';
  organicsDirection: 'B' | 'S';
  equipmentDirection: 'B' | 'S';
}

export interface FindTradeRoutesOptions {
  withinHops?: number;
  commodity?: TradeCommodity;
  minProfit?: number;
  minMargin?: number;
  sortBy?: 'ppt' | 'profit' | 'margin';
  limit?: number;
  fromSector?: number;
  /** Origin used for startup-cost calculation without restricting Port A. */
  originSector?: number;
}

export class TradeDiscovery {
  /** Standard trade ports use exactly three B/S market-direction characters. */
  static isStandardPortClassification(classification: string | undefined | null): boolean {
    return typeof classification === 'string' && /^[BS]{3}$/i.test(classification.trim());
  }

  private static actionCosts(): { warp: number; dock: number; undock: number } {
    const game = useGameStore.getState() as any;
    const player = game.player;
    const ship = player?.currentShipID && player.ships ? player.ships[player.currentShipID] : undefined;
    const shipClass = game.shipClasses?.[String(ship?.shipClassKey || '').toLowerCase()]
      ?? game.shipClasses?.[ship?.shipClassKey || ''];
    const properties = game.galaxy?.properties ?? {};
    let warp = Number(shipClass?.turnsPerWarp ?? (ship as any)?.turnsPerWarp ?? properties.turnsPerWarp);
    if (!Number.isFinite(warp) || warp <= 0) warp = 1;
    if ((ship?.inventory ?? []).some((i: any) => i.itemKey === 'crewChiefEngineer')) warp = Math.max(1, warp - 1);
    if ((ship?.inventory ?? []).some((i: any) => i.itemKey === 'artifactNebularPrism')) warp = Math.max(1, warp - 1);
    const dock = Number(properties.turnsToPort);
    const undock = Number(properties.turnsToDisembark);
    return {
      warp,
      dock: Number.isFinite(dock) && dock > 0 ? dock : 1,
      undock: Number.isFinite(undock) && undock > 0 ? undock : 1,
    };
  }

  private static buyPrice(port: any, commodity: TradeCommodity): number {
    const value = commodity === 'fuel' ? port.fuelBuyPrice : commodity === 'organics' ? port.organicsBuyPrice : port.equipmentBuyPrice;
    return Number(value ?? (commodity === 'fuel' ? port.fuelPrice : commodity === 'organics' ? port.organicsPrice : port.equipmentPrice)) || 0;
  }

  private static sellPrice(port: any, commodity: TradeCommodity): number {
    const value = commodity === 'fuel' ? port.fuelSellPrice : commodity === 'organics' ? port.organicsSellPrice : port.equipmentSellPrice;
    return Number(value ?? (commodity === 'fuel' ? port.fuelPrice : commodity === 'organics' ? port.organicsPrice : port.equipmentPrice)) || 0;
  }

  private static estimatedQuantity(
    source: any,
    destination: any,
    commodity: TradeCommodity,
    holdCapacity: number,
    availableCredits?: number,
    unitBuyPrice?: number,
  ): number {
    const stockKey = fieldName(commodity, 'stock');
    const maxKey = fieldName(commodity, 'max');
    const sourceStock = Number(source?.[stockKey]);
    const destinationOnPort = Number(destination?.[stockKey]);
    const destinationMax = Number(destination?.[maxKey]);

    const supply = Number.isFinite(sourceStock) ? Math.max(0, sourceStock) : holdCapacity;
    const demand = Number.isFinite(destinationMax)
      ? Math.max(0, destinationMax - (Number.isFinite(destinationOnPort) ? Math.max(0, destinationOnPort) : 0))
      : holdCapacity;

    let quantity = Math.min(holdCapacity, supply, demand);
    if (availableCredits !== undefined && unitBuyPrice !== undefined && unitBuyPrice > 0) {
      quantity = Math.min(quantity, Math.floor(Math.max(0, availableCredits) / unitBuyPrice));
    }
    return Math.max(0, Math.floor(quantity));
  }

  static findShortestKnownPath(
    fromSector: number,
    toSector: number,
    adjacency?: Map<number, number[]>
  ): number[] | null {
    const adj = adjacency ?? useKnownUniverseStore.getState().getKnownAdjacency();

    if (!adj.has(fromSector) || !adj.has(toSector)) return null;
    if (fromSector === toSector) return [fromSector];

    const queue: number[] = [fromSector];
    let queueHead = 0;
    const parent = new Map<number, number | null>([[fromSector, null]]);

    while (queueHead < queue.length) {
      const current = queue[queueHead++];

      if (current === toSector) {
        const path: number[] = [];
        let cursor: number | null = current;
        while (cursor !== null) {
          path.push(cursor);
          cursor = parent.get(cursor) ?? null;
        }
        return path.reverse();
      }

      const neighbors = adj.get(current) || [];
      for (const neighbor of neighbors) {
        if (adj.has(neighbor) && !parent.has(neighbor)) {
          parent.set(neighbor, current);
          queue.push(neighbor);
        }
      }
    }

    return null;
  }

  static getCommodityDirection(
    classification: string,
    commodity: TradeCommodity
  ): 'B' | 'S' | null {
    if (!this.isStandardPortClassification(classification)) return null;
    const clean = classification.trim().toUpperCase();
    if (commodity === 'fuel') return clean[0] === 'S' ? 'S' : 'B';
    if (commodity === 'organics') return clean[1] === 'S' ? 'S' : 'B';
    if (commodity === 'equipment') return clean[2] === 'S' ? 'S' : 'B';
    return null;
  }

  static findPorts(options: FindPortsOptions = {}): DiscoveredPort[] {
    const knownPorts = useKnownUniverseStore.getState().getKnownPorts();
    const currentSector = options.fromSector ?? useGameStore.getState().sector?.sectorNumber ?? 1;
    const adj = useKnownUniverseStore.getState().getKnownAdjacency();
    const requestedMaxHops = Number(options.withinHops ?? 15);
    const maxHops = Number.isFinite(requestedMaxHops)
      ? Math.max(0, Math.min(100, Math.floor(requestedMaxHops)))
      : 15;
    const pathFor = createPathResolver(adj);

    const results: DiscoveredPort[] = [];

    for (const kp of knownPorts) {
      if (kp.portType !== 1 || !this.isStandardPortClassification(kp.classification)) continue;

      const classification = kp.classification.toUpperCase();
      const fDir = classification[0] === 'S' ? 'S' : 'B';
      const oDir = classification[1] === 'S' ? 'S' : 'B';
      const eDir = classification[2] === 'S' ? 'S' : 'B';

      if (options.buyingCommodity) {
        const dir = this.getCommodityDirection(kp.classification, options.buyingCommodity);
        if (dir !== 'B') continue;
      }

      if (options.sellingCommodity) {
        const dir = this.getCommodityDirection(kp.classification, options.sellingCommodity);
        if (dir !== 'S') continue;
      }

      const path = pathFor(currentSector, kp.sectorNumber);
      if (!path && currentSector !== kp.sectorNumber) {
        continue;
      }

      const hops = path ? path.length - 1 : 0;
      if (hops > maxHops) continue;

      const reportAge = kp.report ? Date.now() - kp.report.fetchedAt : undefined;

      results.push({
        sectorNumber: kp.sectorNumber,
        name: kp.name,
        classification,
        portType: kp.portType,
        hopsFromOrigin: hops,
        pathFromOrigin: path ?? [currentSector],
        reportAgeMs: reportAge,
        fuelDirection: fDir,
        organicsDirection: oDir,
        equipmentDirection: eDir,
      });
    }

    return results.sort((a, b) => (a.hopsFromOrigin ?? 0) - (b.hopsFromOrigin ?? 0));
  }

  private static findBestLeg(
    portA: any,
    portB: any,
    hops: number,
    path: number[],
    costs: any,
    defaultHolds: number,
    currentShip: any,
    targetCommodity?: TradeCommodity
  ): TradeLeg | null {
    let bestLeg: TradeLeg | null = null;
    let maxProfit = -1;
    const commodities: TradeCommodity[] = targetCommodity ? [targetCommodity] : ['fuel', 'organics', 'equipment'];

    for (const comm of commodities) {
      const aDir = this.getCommodityDirection(portA.classification, comm);
      const bDir = this.getCommodityDirection(portB.classification, comm);

      if (aDir === 'S' && bDir === 'B') {
        const legTurnCost = costs.undock + (hops * costs.warp) + costs.dock;
        let buyPrice: number | undefined;
        let sellPrice: number | undefined;
        let unitProfit = 0;
        let totalProfit = 0;
        let estimatedQuantity: number | undefined;

        if (portA.report && portB.report) {
          const pA = portA.report.port;
          const pB = portB.report.port;
          buyPrice = this.buyPrice(pA, comm);
          sellPrice = this.sellPrice(pB, comm);
          if (buyPrice !== undefined && sellPrice !== undefined && sellPrice > buyPrice) {
            unitProfit = sellPrice - buyPrice;
            estimatedQuantity = this.estimatedQuantity(
              pA,
              pB,
              comm,
              defaultHolds,
              Number.isFinite(Number(currentShip?.credits)) ? Number(currentShip?.credits) : undefined,
              buyPrice
            );
            totalProfit = unitProfit * estimatedQuantity;
          }
        }

        if (!bestLeg || totalProfit > maxProfit) {
          maxProfit = totalProfit;
          bestLeg = {
            originSector: portA.sectorNumber,
            destinationSector: portB.sectorNumber,
            commodity: comm,
            hops,
            path,
            turnCost: legTurnCost,
            estimatedQuantity,
            estimatedBuyPrice: buyPrice,
            estimatedSellPrice: sellPrice,
            estimatedUnitProfit: unitProfit > 0 ? unitProfit : undefined,
            estimatedTotalProfit: totalProfit > 0 ? totalProfit : undefined,
          };
        }
      }
    }
    return bestLeg;
  }

  private static evaluateRouteCandidate(
    legs: TradeLeg[],
    mode: 'loop' | 'multi',
    options: FindTradeRoutesOptions,
    ports: any[],
    originSector: number | undefined,
    originShipDocked: boolean,
    pathFor: any,
    costs: any,
    routes: TradeRouteSummary[],
    seenRoutes: Set<string>
  ) {
    let routeKey = '';
    if (mode === 'loop') {
      routeKey = `loop_${Math.min(ports[0].sectorNumber, ports[1].sectorNumber)}_${Math.max(ports[0].sectorNumber, ports[1].sectorNumber)}`;
    } else {
      let minIdx = 0;
      const arr = ports.map(p => p.sectorNumber);
      if (arr[1] < arr[0]) minIdx = 1;
      if (arr[2] < arr[minIdx]) minIdx = 2;
      routeKey = `multi_${arr[minIdx]}_${arr[(minIdx+1)%3]}_${arr[(minIdx+2)%3]}`;
    }

    if (seenRoutes.has(routeKey)) return;
    seenRoutes.add(routeKey);

    const hasAllReports = ports.every(p => Boolean(p.report));
    
    let isValidated = false;
    if (hasAllReports) {
      const s = useKnownUniverseStore.getState();
      isValidated = true;
      for (let i = 0; i < ports.length; i++) {
        const next = (i + 1) % ports.length;
        if (!s.isRouteValidated(ports[i].sectorNumber, ports[next].sectorNumber)) {
          isValidated = false;
          break;
        }
      }
    }
    const confidence: ConfidenceTier = isValidated ? 'Validated' : hasAllReports ? 'Estimated' : 'Candidate';

    let cycleTurnCost = 0;
    let cycleProfit = 0;
    for (const leg of legs) {
      cycleTurnCost += leg.turnCost;
      cycleProfit += leg.estimatedTotalProfit ?? 0;
    }
    const cyclePPT = cycleTurnCost > 0 ? Math.round(cycleProfit / cycleTurnCost) : 0;

    if (confidence !== 'Candidate' && cycleProfit <= 0) return;
    if (confidence !== 'Candidate' && options.minProfit !== undefined) {
      if (legs.some((leg) => (leg.estimatedTotalProfit ?? 0) < options.minProfit!)) return;
    }
    if (confidence !== 'Candidate' && options.minMargin !== undefined) {
      const belowMargin = legs.some((leg) => {
        const buy = leg.estimatedBuyPrice ?? 0;
        const sell = leg.estimatedSellPrice ?? 0;
        return buy <= 0 || ((sell - buy) / buy) * 100 < options.minMargin!;
      });
      if (belowMargin) return;
    }

    const startupPath = originSector === undefined ? null : pathFor(originSector, ports[0].sectorNumber);
    const startupTurnCost = startupPath
      ? (originShipDocked && originSector !== ports[0].sectorNumber ? costs.undock : 0)
        + ((startupPath.length - 1) * costs.warp)
        + (originSector === ports[0].sectorNumber && originShipDocked ? 0 : costs.dock)
      : undefined;

    let description = '';
    if (mode === 'loop') {
      description = `[${confidence.toUpperCase()}] Sector ${ports[0].sectorNumber} <-> ${ports[1].sectorNumber} (${legs[0].hops} hops)`;
    } else {
      description = `[${confidence.toUpperCase()}] Sector ${ports[0].sectorNumber} -> ${ports[1].sectorNumber} -> ${ports[2].sectorNumber} -> ${ports[0].sectorNumber}`;
    }
    if (confidence !== 'Candidate') {
      description += ` | Profit: ${cycleProfit.toLocaleString()} cr | ${cyclePPT} PPT`;
    } else {
      description += ` | Structurally compatible (prices unknown)`;
    }

    routes.push({
      mode,
      confidence,
      legs,
      startupTurnCost,
      cycleTurnCost,
      cycleProfit,
      cyclePPT,
      description,
    });
  }

  static findTradeRoutes(options: FindTradeRoutesOptions = {}): TradeRouteSummary[] {
    const knownPorts = useKnownUniverseStore.getState().getKnownPorts();
    const adj = useKnownUniverseStore.getState().getKnownAdjacency();
    const requestedMaxHops = Number(options.withinHops ?? 8);
    const maxHops = Number.isFinite(requestedMaxHops)
      ? Math.max(0, Math.min(100, Math.floor(requestedMaxHops)))
      : 8;
    
    const player = useGameStore.getState().player;
    const currentShip = player?.currentShipID && player.ships ? player.ships[player.currentShipID] : null;
    const shipHolds = Number(currentShip?.totalHolds);
    const usedHolds = currentShip
      ? Number(currentShip.fuelHolds || 0) + Number(currentShip.organicsHolds || 0)
        + Number(currentShip.equipmentHolds || 0) + Number(currentShip.colonistHolds || 0)
      : 0;
    const defaultHolds = Number.isFinite(shipHolds) ? Math.max(0, shipHolds - usedHolds) : 50;
    const costs = this.actionCosts();
    const originSector = options.originSector ?? player?.currentSectorNumber ?? useGameStore.getState().sector?.sectorNumber;
    const originShipDocked = Boolean(currentShip?.currentPortID);
    const pathFor = createPathResolver(adj);

    const routes: TradeRouteSummary[] = [];
    const seenRoutes = new Set<string>();

    for (let i = 0; i < knownPorts.length; i++) {
      const portA = knownPorts[i];
      if (portA.portType !== 1 || !this.isStandardPortClassification(portA.classification)) continue;
      if (options.fromSector && portA.sectorNumber !== options.fromSector) continue;

      for (let j = 0; j < knownPorts.length; j++) {
        if (i === j) continue;
        const portB = knownPorts[j];
        if (portB.portType !== 1 || !this.isStandardPortClassification(portB.classification)) continue;

        const pathAB = pathFor(portA.sectorNumber, portB.sectorNumber);
        if (!pathAB) continue;
        const hopsAB = pathAB.length - 1;
        if (hopsAB > maxHops) continue;

        const pathBA = pathFor(portB.sectorNumber, portA.sectorNumber);
        if (!pathBA) continue;
        const hopsBA = pathBA.length - 1;

        const bestForwardLeg = this.findBestLeg(portA, portB, hopsAB, pathAB, costs, defaultHolds, currentShip, options.commodity);
        if (!bestForwardLeg) continue;

        if (hopsBA <= maxHops) {
          const bestReturnLeg = this.findBestLeg(portB, portA, hopsBA, pathBA, costs, defaultHolds, currentShip, options.commodity);
          const legs = [bestForwardLeg, ...(bestReturnLeg ? [bestReturnLeg] : [])];
          this.evaluateRouteCandidate(legs, 'loop', options, [portA, portB], originSector, originShipDocked, pathFor, costs, routes, seenRoutes);
        }

        // 3-port loops
        if (hopsAB <= 5) {
          for (let k = 0; k < knownPorts.length; k++) {
            if (k === i || k === j) continue;
            const portC = knownPorts[k];
            if (portC.portType !== 1 || !this.isStandardPortClassification(portC.classification)) continue;

            const pathBC = pathFor(portB.sectorNumber, portC.sectorNumber);
            if (!pathBC) continue;
            const hopsBC = pathBC.length - 1;
            if (hopsBC > 5) continue;

            const pathCA = pathFor(portC.sectorNumber, portA.sectorNumber);
            if (!pathCA) continue;
            const hopsCA = pathCA.length - 1;
            if (hopsCA > 5) continue;

            const legBC = this.findBestLeg(portB, portC, hopsBC, pathBC, costs, defaultHolds, currentShip, options.commodity);
            if (!legBC) continue;

            const legCA = this.findBestLeg(portC, portA, hopsCA, pathCA, costs, defaultHolds, currentShip, options.commodity);
            if (!legCA) continue;

            const legs = [bestForwardLeg, legBC, legCA];
            this.evaluateRouteCandidate(legs, 'multi', options, [portA, portB, portC], originSector, originShipDocked, pathFor, costs, routes, seenRoutes);
          }
        }
      }
    }

    const sortBy = options.sortBy ?? 'ppt';
    routes.sort((a, b) => {
      if (a.confidence !== b.confidence) {
        const rank: Record<ConfidenceTier, number> = { Validated: 0, Estimated: 1, Candidate: 2 };
        return rank[a.confidence] - rank[b.confidence];
      }
      if (a.confidence !== 'Candidate') {
        if (sortBy === 'profit') return b.cycleProfit - a.cycleProfit;
        if (sortBy === 'margin') {
          const legMargin = (leg: TradeLeg | undefined): number => {
            const buy = leg?.estimatedBuyPrice ?? 0;
            const sell = leg?.estimatedSellPrice ?? 0;
            return buy > 0 ? ((sell - buy) / buy) * 100 : 0;
          };
          const marginA = a.legs.reduce((sum, leg) => sum + legMargin(leg), 0) / a.legs.length;
          const marginB = b.legs.reduce((sum, leg) => sum + legMargin(leg), 0) / b.legs.length;
          return marginB - marginA;
        }
        return b.cyclePPT - a.cyclePPT;
      }
      return a.legs[0].hops - b.legs[0].hops;
    });

    const requestedLimit = Number(options.limit ?? 5);
    const limit = Number.isFinite(requestedLimit)
      ? Math.max(0, Math.min(50, Math.floor(requestedLimit)))
      : 5;
    return routes.slice(0, limit);
  }

  static findTradesAlongPath(path: number[], options: FindTradeRoutesOptions = {}): TradeRouteSummary | null {
    const knownPorts = useKnownUniverseStore.getState().getKnownPorts();
    const portMap = new Map(knownPorts.map(p => [p.sectorNumber, p]));
    const costs = this.actionCosts();
    const player = useGameStore.getState().player;
    const currentShip = player?.currentShipID && player.ships ? player.ships[player.currentShipID] : null;
    const shipHolds = Number(currentShip?.totalHolds);
    const usedHolds = currentShip ? Number(currentShip.fuelHolds || 0) + Number(currentShip.organicsHolds || 0) + Number(currentShip.equipmentHolds || 0) + Number(currentShip.colonistHolds || 0) : 0;
    const defaultHolds = Number.isFinite(shipHolds) ? Math.max(0, shipHolds - usedHolds) : 50;

    const legs: TradeLeg[] = [];
    let currentIndex = 0;

    while (currentIndex < path.length - 1) {
      let bestLeg: TradeLeg | null = null;
      let maxProfit = 0;
      let bestLegEndIndex = -1;

      const originNode = path[currentIndex];
      const originPort = portMap.get(originNode);
      if (originPort && originPort.portType === 1 && this.isStandardPortClassification(originPort.classification)) {
        for (let j = currentIndex + 1; j < path.length; j++) {
          const destNode = path[j];
          const destPort = portMap.get(destNode);
          if (!destPort || destPort.portType !== 1 || !this.isStandardPortClassification(destPort.classification)) continue;

          const hops = j - currentIndex;
          const subPath = path.slice(currentIndex, j + 1);

          const leg = this.findBestLeg(originPort, destPort, hops, subPath, costs, defaultHolds, currentShip, options.commodity);
          if (leg && (leg.estimatedTotalProfit ?? 0) > maxProfit) {
            maxProfit = leg.estimatedTotalProfit ?? 0;
            bestLeg = leg;
            bestLegEndIndex = j;
          }
        }
      }

      if (bestLeg && bestLegEndIndex !== -1 && maxProfit > 0) {
        legs.push(bestLeg);
        currentIndex = bestLegEndIndex;
      } else {
        currentIndex++;
      }
    }

    if (legs.length === 0) return null;

    let cycleTurnCost = 0;
    let cycleProfit = 0;
    let allEstimated = true;
    let allValidated = true;
    for (const leg of legs) {
      cycleTurnCost += leg.turnCost;
      cycleProfit += leg.estimatedTotalProfit ?? 0;
      if (leg.estimatedBuyPrice === undefined) allEstimated = false;
      if (!useKnownUniverseStore.getState().isRouteValidated(leg.originSector, leg.destinationSector)) {
        allValidated = false;
      }
    }

    const totalHopsInLegs = legs.reduce((sum, leg) => sum + leg.hops, 0);
    const nonTradeHops = (path.length - 1) - totalHopsInLegs;
    cycleTurnCost += nonTradeHops * costs.warp;

    const cyclePPT = cycleTurnCost > 0 ? Math.round(cycleProfit / cycleTurnCost) : 0;
    const confidence = allEstimated ? (allValidated ? 'Validated' : 'Estimated') : 'Candidate';

    return {
      mode: 'path',
      confidence,
      legs,
      cycleTurnCost,
      cycleProfit,
      cyclePPT,
      description: `[PATH] ${path[0]} -> ${path[path.length - 1]} (${path.length - 1} hops) | Profit: ${cycleProfit.toLocaleString()} cr | ${cyclePPT} PPT`
    };
  }

  static findBestTrade(fromSector?: number): TradeRouteSummary | null {
    const currentSector = fromSector ?? useGameStore.getState().sector?.sectorNumber ?? 1;
    const routes = this.findTradeRoutes({ limit: 50, originSector: currentSector });
    const reachable = routes.filter((route) => route.startupTurnCost !== undefined);
    reachable.sort((a, b) =>
      (b.cyclePPT - a.cyclePPT)
      || ((a.startupTurnCost ?? Number.MAX_SAFE_INTEGER) - (b.startupTurnCost ?? Number.MAX_SAFE_INTEGER))
      || (a.legs[0].hops - b.legs[0].hops)
    );
    return reachable[0] ?? null;
  }
}

function fieldName(commodity: TradeCommodity, kind: 'stock' | 'max'): string {
  const stem = commodity === 'fuel' ? 'fuel' : commodity === 'organics' ? 'organics' : 'equipment';
  return kind === 'stock' ? `${stem}OnPort` : `${stem}MaxHolds`;
}

function createPathResolver(adjacency: Map<number, number[]>): (from: number, to: number) => number[] | null {
  const cache = new Map<number, Map<number, number[] | null>>();
  return (from: number, to: number): number[] | null => {
    let byDestination = cache.get(from);
    if (!byDestination) {
      byDestination = new Map();
      cache.set(from, byDestination);
    }
    if (byDestination.has(to)) return byDestination.get(to) ?? null;
    const path = TradeDiscovery.findShortestKnownPath(from, to, adjacency);
    byDestination.set(to, path);
    return path;
  };
}
