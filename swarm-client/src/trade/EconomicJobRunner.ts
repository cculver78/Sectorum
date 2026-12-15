import { SectorumApiError, sectorumApi } from '../api/client';
import { isFailureResponse, ProtocolCodes } from '../api/protocolCodes';
import { TW_SEPARATOR } from '../api/protocol';
import { parsePortTradeQuote, parseShipActionResult } from '../models';
import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { useNotificationStore } from '../state/useNotificationStore';
import { TradeDiscovery } from './TradeDiscovery';
import { TradeJobConfig, TradeJobSummary, TradeCommodity } from './TradeTypes';

type JobGuards = {
  reserveTurns: number; repeatCount: number; maxTurns: number; keepCash: number;
  targetCredits?: number; minProfit: number; minMargin: number;
  onChangePolicy: 'stop' | 'skip' | 'replan'; stepDelayMs: number; startingTurns: number;
  galaxyId: number; sessionGuid: string; shipId: number; startedAt: number;
  mutationCount: number;
};
type ActionCosts = { warp: number; dock: number; undock: number };

const DEFAULT_MAX_TURNS = 50;
const MAX_JOB_MUTATIONS = 50;
const MAX_JOB_RUNTIME_MS = 5 * 60 * 1000;

function protocolFailure(operation: string, response: string | null | undefined): string | null {
  if (!response || isFailureResponse(response)) return `${operation} failed: The server rejected the command.`;
  const code = response.trim().split('|', 1)[0].toUpperCase();
  if (code === ProtocolCodes.IN_BATTLE) return `${operation} failed: The ship is currently in battle.`;
  if (code === ProtocolCodes.NOT_ENOUGH_TURNS) return `${operation} failed: Not enough turns remain.`;
  if (code === ProtocolCodes.NOT_ENOUGH_FUEL) return `${operation} failed: The ship lacks the required fuel.`;
  if (code === ProtocolCodes.SESSION_EXPIRED) return `${operation} failed: The session expired.`;
  if (code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) return `${operation} failed: SWARM access is no longer authorized.`;
  if (/^(INVALID|NOTENOUGH|INSUFFICIENT)/.test(code)) return `${operation} failed: ${code}.`;
  return null;
}

function parseMovementResult(raw: string): ReturnType<typeof parseShipActionResult> | null {
  const json = raw.split(TW_SEPARATOR).pop() ?? '';
  if (!json.trim().startsWith('{')) return null;
  try { return parseShipActionResult(JSON.parse(json)); } catch { return null; }
}

function field(commodity: TradeCommodity, kind: 'buy' | 'sell' | 'price' | 'stock'): string {
  const stem = commodity === 'fuel' ? 'fuel' : commodity === 'organics' ? 'organics' : 'equipment';
  if (kind === 'stock') return `${stem}OnPort`;
  if (kind === 'price') return `${stem}Price`;
  return `${stem}${kind === 'buy' ? 'Buy' : 'Sell'}Price`;
}
function cargoKey(commodity: TradeCommodity): 'fuelHolds' | 'organicsHolds' | 'equipmentHolds' {
  return commodity === 'fuel' ? 'fuelHolds' : commodity === 'organics' ? 'organicsHolds' : 'equipmentHolds';
}

export class EconomicJobRunner {
  private static activeJobId = 0;
  private static isExecutionRunning = false;
  private static isLoopActive = false;
  private static abortRequested = false;
  private static abortReason = '';
  private static runToken = 0;
  private static wakeDelay: (() => void) | null = null;

  static isRunning(): boolean { return this.isExecutionRunning; }
  static isBusy(): boolean { return this.isLoopActive; }
  static getActiveJob(): TradeJobSummary | null { return useKnownUniverseStore.getState().activeJob; }
  static stop(reason = 'User requested stop.'): void {
    if (!this.isExecutionRunning && !this.abortRequested && !this.isLoopActive) return;
    this.abortRequested = true;
    this.abortReason = reason;
    if (this.wakeDelay) {
      this.wakeDelay();
      this.wakeDelay = null;
    }
  }
  static reset(): void {
    this.isExecutionRunning = false;
    this.isLoopActive = false;
    this.abortRequested = false;
    this.abortReason = '';
    this.runToken += 1;
    if (this.wakeDelay) {
      this.wakeDelay();
      this.wakeDelay = null;
    }
  }

  static async start(config: TradeJobConfig): Promise<string> {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    const player = useGameStore.getState().player;
    if (!activeGalaxyId || !sessionGuid) return 'ERROR: No active galaxy session.';
    if (!player?.currentShipID) return 'ERROR: No active ship selected.';
    const activeShip = player.ships?.[player.currentShipID];
    if (activeShip?.towingShipID || activeShip?.beingTowedByShipID) {
      return 'ERROR: Trade jobs do not support ships currently towing or being towed.';
    }
    if (useAutomationStore.getState().activeType !== 'NONE' || this.isExecutionRunning || this.isLoopActive) {
      return `ERROR: Automation is already running (${useAutomationStore.getState().activeType}). Issue 'stop' before starting a new trade job.`;
    }
    if (![config.sectorA, config.sectorB].every((n) => Number.isInteger(n) && n > 0) || config.sectorA === config.sectorB) {
      return 'ERROR: Sector A and Sector B must be different positive integers.';
    }
    if (config.repeat !== undefined && (!Number.isInteger(config.repeat) || config.repeat <= 0)) {
      return 'ERROR: repeat must be a positive whole number.';
    }
    if (config.maxTurns !== undefined && (!Number.isInteger(config.maxTurns) || config.maxTurns < 0)) {
      return 'ERROR: max-turns must be a non-negative whole number.';
    }
    const options = [config.repeat, config.maxTurns, config.reserveTurns, config.keepCash, config.targetCredits, config.minProfit, config.minMargin];
    if (options.some((v) => v !== undefined && (!Number.isFinite(v) || v < 0))) return 'ERROR: Trade limits and reserves must be non-negative numbers.';
    if (config.stepDelayMs !== undefined && (!Number.isFinite(config.stepDelayMs) || config.stepDelayMs < 0)) {
      return 'ERROR: step-delay must be a non-negative number.';
    }
    if (useKnownUniverseStore.getState().visitedSectors.size === 0) await useKnownUniverseStore.getState().loadVisitedSectors(activeGalaxyId);
    const store = useKnownUniverseStore.getState();
    const a = store.getVisitedSector(config.sectorA); const b = store.getVisitedSector(config.sectorB);
    if (!a || !b) return 'ERROR: Both sectors must be known or previously visited.';
    if (a.portType !== 1 || !TradeDiscovery.isStandardPortClassification(a.portClassification)) return `ERROR: Sector ${config.sectorA} does not contain a standard trade port.`;
    if (b.portType !== 1 || !TradeDiscovery.isStandardPortClassification(b.portClassification)) return `ERROR: Sector ${config.sectorB} does not contain a standard trade port.`;
    if (!TradeDiscovery.findShortestKnownPath(config.sectorA, config.sectorB)) return 'ERROR: No known path from Sector A to Sector B.';
    if (config.mode !== 'path' && !TradeDiscovery.findShortestKnownPath(config.sectorB, config.sectorA)) return 'ERROR: No known return path from Sector B to Sector A.';
    const startingTurns = player.turnsLeft || 0;
    const reserveTurns = config.reserveTurns ?? Math.max(20, Math.ceil(startingTurns * 0.1));
    if (startingTurns <= reserveTurns) return `ERROR: Turns remaining (${startingTurns}) do not exceed reserve turns floor (${reserveTurns}).`;
    const repeatCount = config.repeat ?? (config.maxTurns !== undefined ? Number.MAX_SAFE_INTEGER : 5);
    // A job with no explicit repeat count receives the bounded 50-turn
    // default from the command plan.  Explicit repeat jobs are still bounded
    const maxTurns = config.maxTurns ?? (config.repeat === undefined ? DEFAULT_MAX_TURNS : Number.MAX_SAFE_INTEGER);
    const isTestEnv = import.meta.env?.MODE === 'test' || (typeof globalThis !== 'undefined' && (globalThis as { process?: { env?: { NODE_ENV?: string } } }).process?.env?.NODE_ENV === 'test');
    const minDelay = isTestEnv && config.stepDelayMs === 0 ? 0 : 1000;
    const guards: JobGuards = {
      reserveTurns, repeatCount, maxTurns, keepCash: config.keepCash ?? 0, targetCredits: config.targetCredits,
      minProfit: config.minProfit ?? 0, minMargin: config.minMargin ?? 0, onChangePolicy: config.onChangePolicy ?? 'stop',
      stepDelayMs: Math.max(minDelay, Math.min(5000, config.stepDelayMs ?? 1000)), startingTurns,
      galaxyId: activeGalaxyId, sessionGuid, shipId: player.currentShipID, startedAt: Date.now(), mutationCount: 0,
    };
    const token = ++this.runToken;
    this.isExecutionRunning = true;
    this.isLoopActive = true;
    this.abortRequested = false;
    this.abortReason = '';
    const summary: TradeJobSummary = { jobId: ++this.activeJobId, sectorA: config.sectorA, sectorB: config.sectorB, state: 'INITIALIZING', cyclesCompleted: 0, turnsUsed: 0, mutationCount: 0, netProfit: 0, startedAt: Date.now() };
    useKnownUniverseStore.getState().setActiveJob(summary);
    useAutomationStore.getState().setAutomationState({ activeType: 'JOB', activeName: `TRADE_ROUTE_${config.sectorA}_${config.sectorB}`, startedAt: Date.now(), currentStep: 0, totalSteps: repeatCount, mutationCount: 0 });
    useAutomationStore.getState().registerExecutionCanceller((reason) => this.stop(reason || 'User cancelled trade job.'));
    void this.executeJobLoop(token, config, guards, summary);
    return `TRADE JOB #${summary.jobId} STARTED: Loop between Sector ${config.sectorA} <-> ${config.sectorB} (Reserve: ${reserveTurns} turns, Repeat: ${repeatCount === Number.MAX_SAFE_INTEGER ? 'until limit' : repeatCount}, Keep Cash: ${guards.keepCash.toLocaleString()} cr).`;
  }

  private static costs(): ActionCosts {
    const game = useGameStore.getState() as any; const player = game.player;
    const ship = player?.currentShipID && player.ships ? player.ships[player.currentShipID] : undefined;
    const classes = game.shipClasses || {};
    const cls = classes[String(ship?.shipClassKey || '').toLowerCase()] ?? classes[ship?.shipClassKey || ''];
    const props = game.galaxy?.properties ?? {};
    let warp = Number(cls?.turnsPerWarp ?? ship?.turnsPerWarp ?? props.turnsPerWarp ?? 1);
    if (!Number.isFinite(warp) || warp <= 0) warp = 1;
    if ((ship?.inventory ?? []).some((i: any) => i.itemKey === 'crewChiefEngineer')) warp = Math.max(1, warp - 1);
    if ((ship?.inventory ?? []).some((i: any) => i.itemKey === 'artifactNebularPrism')) warp = Math.max(1, warp - 1);
    const dock = Number(props.turnsToPort); const undock = Number(props.turnsToDisembark);
    return { warp, dock: Number.isFinite(dock) && dock > 0 ? dock : 1, undock: Number.isFinite(undock) && undock > 0 ? undock : 1 };
  }

  private static async executeJobLoop(token: number, config: TradeJobConfig, guards: JobGuards, summary: TradeJobSummary): Promise<void> {
    let currentLegIndex = 0;
    let activeRoute: import('./TradeTypes').TradeRouteSummary | null = null;
    
    // Initial routing setup
    if (config.mode === 'path') {
      const path = TradeDiscovery.findShortestKnownPath(config.sectorA, config.sectorB);
      if (path) activeRoute = TradeDiscovery.findTradesAlongPath(path, { minProfit: guards.minProfit, minMargin: guards.minMargin });
    } else {
      activeRoute = TradeDiscovery.findTradeRoutes({ minProfit: guards.minProfit, minMargin: guards.minMargin })
        .find((r: any) => 
          r.mode === (config.mode || 'loop') && 
          ((r.legs[0].originSector === config.sectorA && r.legs[0].destinationSector === config.sectorB) || 
           (r.legs[0].originSector === config.sectorB && r.legs[0].destinationSector === config.sectorA))
        ) ?? null;
    }

    if (!activeRoute || activeRoute.legs.length === 0) {
      summary.state = 'STOPPED';
      summary.stopReason = 'No profitable route found for the given configuration.';
      this.publish(summary);
      return;
    }

    let target = activeRoute.legs[0].originSector;
    let consecutiveNoTradeLegs = 0;
    const cargoUnitCost: Partial<Record<TradeCommodity, number>> = {};
    
    try {
      while (!this.abortRequested && token === this.runToken) {
        if (Date.now() - guards.startedAt > MAX_JOB_RUNTIME_MS) { summary.state = 'STOPPED'; summary.stopReason = 'Maximum job runtime reached.'; break; }
        const session = useSessionStore.getState(); const player = useGameStore.getState().player;
        if (session.activeGalaxyId !== guards.galaxyId || session.sessionGuid !== guards.sessionGuid || !player || player.currentShipID !== guards.shipId) { summary.state = 'STOPPED'; summary.stopReason = 'Session, galaxy, or active ship changed.'; break; }
        const ship = player.ships?.[guards.shipId];
        if (!ship || ship.currentPlanetID) { summary.state = 'STOPPED'; summary.stopReason = 'The active ship is unavailable or landed on a planet.'; break; }
        this.syncTurns(summary, guards);
        if (guards.targetCredits !== undefined && ship.credits >= guards.targetCredits) {
          summary.state = 'COMPLETED'; summary.stopReason = 'Target ship credits reached.'; break;
        }

        summary.state = 'PLANNING_LEG'; this.publish(summary);
        if (player.currentSectorNumber !== target) {
          summary.state = 'TRAVELING'; this.publish(summary);
          if (ship.currentPortID) {
            const cost = this.costs().undock;
            if (!this.canSpend(cost, summary, guards)) { summary.state = 'STOPPED'; summary.stopReason = 'Turn reserve reached before undocking.'; break; }
            await this.delay(guards.stepDelayMs);
            if (!this.ensureContext(summary, guards) || !this.registerMutation(summary, guards)) break;
            const response = await sectorumApi.port.disembarkShip(guards.galaxyId, guards.shipId, player.currentSectorNumber, ship.currentPortID, guards.sessionGuid);
            if (!this.ensureContext(summary, guards)) break;
            if (protocolFailure('Undock', response) || !response.toUpperCase().startsWith('DISEMBARKSUCCESSFUL')) { summary.state = 'STOPPED'; summary.stopReason = `Undocking failed: ${response}`; break; }
            if (this.abortRequested) break;
            if (!(await this.refreshPlayer(summary, guards))) break;
          }
          const path = TradeDiscovery.findShortestKnownPath(useGameStore.getState().player?.currentSectorNumber ?? player.currentSectorNumber, target);
          if (!path) { summary.state = 'FAILED'; summary.stopReason = 'No known path to the route endpoint.'; break; }
          for (const next of path.slice(1)) {
            const cost = this.costs().warp;
            if (!this.canSpend(cost, summary, guards)) { summary.state = 'STOPPED'; summary.stopReason = 'Turn reserve or max-turn limit reached before warp.'; break; }
            await this.delay(guards.stepDelayMs); if (!this.ensureContext(summary, guards) || !this.registerMutation(summary, guards)) break;
            const before = useGameStore.getState().player?.ships?.[guards.shipId];
            const response = await sectorumApi.movement.moveShip(guards.galaxyId, guards.shipId, next, false, false, 'NONE', 'NONE', false, guards.sessionGuid);
            if (!this.ensureContext(summary, guards)) break;
            const failure = protocolFailure('Warp', response); if (failure) { summary.state = 'STOPPED'; summary.stopReason = failure; break; }
            if (this.abortRequested) break;
            const movement = parseMovementResult(response);
            if (!movement) { summary.state = 'STOPPED'; summary.stopReason = 'Travel returned no usable entry telemetry; automation stopped for safety.'; break; }
            if (movement.shipID !== guards.shipId || movement.stoppingSector !== next || movement.actionTerminated || movement.tollDemanded > 0 || movement.sectorEntryStatus !== 1 || movement.disabled || movement.killed) { summary.state = 'STOPPED'; summary.stopReason = 'Travel encountered a toll, challenge, hazard, or combat blocker.'; break; }
            if (!(await this.refreshPlayerAndSector(summary, guards))) break;
            const after = useGameStore.getState().player?.ships?.[guards.shipId];
            if (before && after && (after.shields < before.shields || after.disabled)) { summary.state = 'STOPPED'; summary.stopReason = 'Ship damage or disablement detected during travel.'; break; }
            if (useGameStore.getState().player?.currentSectorNumber !== next) { summary.state = 'STOPPED'; summary.stopReason = 'Movement stopped before reaching the requested sector.'; break; }
          }
          if (summary.state === 'STOPPED' || this.abortRequested) break;
        }

        summary.state = 'REFRESHING_PORT'; this.publish(summary);
        const fresh = await sectorumApi.getSector(guards.galaxyId, target, guards.sessionGuid);
        if (!this.ensureContext(summary, guards)) break;
        if (this.abortRequested) break;
        if (!fresh?.port || fresh.port.portType !== 1 || !TradeDiscovery.isStandardPortClassification(fresh.port.portClassification)) { summary.state = 'STOPPED'; summary.stopReason = `Sector ${target} no longer has a usable standard port.`; break; }
        useKnownUniverseStore.getState().recordPortReport(target, fresh.port);
        
        const currentLeg = activeRoute!.legs[currentLegIndex];
        const other = currentLeg.destinationSector;
        
        const otherFresh = await sectorumApi.getSector(guards.galaxyId, other, guards.sessionGuid);
        if (!this.ensureContext(summary, guards)) break;
        if (this.abortRequested) break;
        if (otherFresh?.port) useKnownUniverseStore.getState().recordPortReport(other, otherFresh.port);
        if (otherFresh?.port && otherFresh.port.portType === 1 && TradeDiscovery.isStandardPortClassification(otherFresh.port.portClassification)) {
          useKnownUniverseStore.getState().markRouteValidated(target, other);
        }
        const currentPlayer = useGameStore.getState().player; const currentShip = currentPlayer?.ships?.[guards.shipId];
        if (!currentPlayer || !currentShip) { summary.state = 'FAILED'; summary.stopReason = 'Active ship telemetry disappeared.'; break; }
        const port = fresh.port; const destination = otherFresh?.port;
        summary.state = 'EVALUATING_TRADE'; this.publish(summary);
        const commodities = ['fuel', 'organics', 'equipment'] as TradeCommodity[];
        let tradeExecuted = false;
        const sellable = commodities.filter((c) => Number(currentShip[cargoKey(c)] || 0) > 0 && TradeDiscovery.getCommodityDirection(port.portClassification, c) === 'B');
        let buyCommodity: TradeCommodity | null = null; let bestProjectedProfit = -Infinity;
        if (destination) for (const c of commodities) {
          if (TradeDiscovery.getCommodityDirection(port.portClassification, c) !== 'S'
            || destination.portType !== 1
            || !TradeDiscovery.isStandardPortClassification(destination.portClassification)
            || TradeDiscovery.getCommodityDirection(destination.portClassification, c) !== 'B') continue;
          const buy = Number((port as any)[field(c, 'buy')] ?? (port as any)[field(c, 'price')]) || 0;
          const sell = Number((destination as any)[field(c, 'sell')] ?? (destination as any)[field(c, 'price')]) || 0;
          const profit = sell - buy; const margin = buy > 0 ? profit / buy * 100 : 0;
          const freeHolds = Math.max(0, Number(currentShip.totalHolds || 0)
            - Number(currentShip.fuelHolds || 0) - Number(currentShip.organicsHolds || 0)
            - Number(currentShip.equipmentHolds || 0) - Number(currentShip.colonistHolds || 0));
          const stock = Math.max(0, Number((port as any)[field(c, 'stock')] || 0));
          const affordableQuantity = buy > 0
            ? Math.floor(Math.max(0, Number(currentShip.credits || 0) - guards.keepCash) / buy)
            : 0;
          const projectedQuantity = Math.min(freeHolds, stock, affordableQuantity);
          const projectedProfit = profit * projectedQuantity;
          if (profit > 0 && projectedQuantity > 0 && projectedProfit >= guards.minProfit && margin >= guards.minMargin && projectedProfit > bestProjectedProfit) {
            buyCommodity = c; bestProjectedProfit = projectedProfit;
          }
        }
        const hasAction = sellable.length > 0 || buyCommodity !== null;
        if (!hasAction) {
          consecutiveNoTradeLegs += 1;
          if (consecutiveNoTradeLegs >= activeRoute!.legs.length) {
            if (guards.onChangePolicy === 'replan') {
              summary.state = 'REPLANNING'; this.publish(summary);
              let replacement = null;
              if (activeRoute!.mode === 'path') {
                const path = TradeDiscovery.findShortestKnownPath(currentPlayer.currentSectorNumber, config.sectorB);
                if (path) replacement = TradeDiscovery.findTradesAlongPath(path, { minProfit: guards.minProfit, minMargin: guards.minMargin });
              } else {
                replacement = TradeDiscovery.findTradeRoutes({ minProfit: guards.minProfit, minMargin: guards.minMargin })
                  .find((r) => r.mode === activeRoute!.mode) ?? null;
              }
              if (replacement && replacement.legs.length > 0) {
                activeRoute = replacement;
                currentLegIndex = 0;
                target = activeRoute.legs[0].originSector;
                consecutiveNoTradeLegs = 0;
                useNotificationStore.getState().addNotification('info', 'Replanned route due to unprofitable market conditions.', 'SWARM TRADE');
                continue;
              } else {
                summary.state = 'STOPPED'; summary.stopReason = 'No profitable replacement route found.';
                useNotificationStore.getState().addNotification('warning', 'Replanning failed. No profitable replacement route found. Job stopped.', 'SWARM TRADE');
                break;
              }
            } else if (guards.onChangePolicy === 'stop') {
                summary.state = 'STOPPED'; summary.stopReason = 'Live market data has no qualifying trade.'; break;
            } else {
                summary.state = 'STOPPED'; summary.stopReason = 'No qualifying trade was available for multiple legs.'; break;
            }
          }
          await this.delay(guards.stepDelayMs);
          if (this.abortRequested) break;
          currentLegIndex = (currentLegIndex + 1) % activeRoute!.legs.length;
          target = activeRoute!.legs[currentLegIndex].originSector;
          continue;
        }
        if (!currentShip.currentPortID) {
          const cost = this.costs().dock;
          if (!this.canSpend(cost, summary, guards)) { summary.state = 'STOPPED'; summary.stopReason = 'Turn reserve reached before docking.'; break; }
          summary.state = 'DOCKING'; this.publish(summary);
          await this.delay(guards.stepDelayMs);
          if (!this.ensureContext(summary, guards) || !this.registerMutation(summary, guards)) break;
          const dock = await sectorumApi.port.dockShip(guards.galaxyId, guards.shipId, target, port.portID, guards.sessionGuid);
          if (!this.ensureContext(summary, guards)) break;
          if (protocolFailure('Dock', dock) || !dock.toUpperCase().startsWith('DOCKSUCCESSFUL')) { summary.state = 'STOPPED'; summary.stopReason = `Docking failed: ${dock}`; break; }
          if (this.abortRequested) break;
          if (!(await this.refreshPlayer(summary, guards))) break;
        }
        summary.state = 'SELLING'; this.publish(summary);
        for (const c of sellable) {
          const docked = useGameStore.getState().player?.ships?.[guards.shipId]; if (!docked) break;
          const qty = Number(docked[cargoKey(c)] || 0); if (qty <= 0) continue;
          const quoteResponse = await sectorumApi.port.getPortTradeQuote(guards.galaxyId, guards.shipId, port.portID, target, c, qty, false, guards.sessionGuid);
          if (!this.ensureContext(summary, guards)) break;
          const quote = parsePortTradeQuote(quoteResponse);
          if (quote.type === 'ERROR' || quote.direction !== 'SELL' || quote.maximumQuantity <= 0) continue;
          const knownUnitCost = cargoUnitCost[c];
          if (knownUnitCost === undefined && (guards.minProfit > 0 || guards.minMargin > 0)) {
            if (guards.onChangePolicy === 'stop') {
              summary.state = 'STOPPED'; summary.stopReason = 'Existing cargo has no known cost basis for the requested profit or margin guard.'; break;
            }
            continue;
          }
          const projectedProfit = knownUnitCost === undefined
            ? quote.totalPrice
            : quote.totalPrice - (knownUnitCost * quote.maximumQuantity);
          const projectedMargin = knownUnitCost !== undefined && knownUnitCost > 0
            ? (projectedProfit / (knownUnitCost * quote.maximumQuantity)) * 100
            : Number.POSITIVE_INFINITY;
          if (knownUnitCost !== undefined && (projectedProfit < guards.minProfit || projectedMargin < guards.minMargin)) {
            if (guards.onChangePolicy === 'stop') { summary.state = 'STOPPED'; summary.stopReason = 'Live sell quote no longer meets profit or margin requirements.'; break; }
            continue;
          }
          await this.delay(guards.stepDelayMs);
          if (!this.ensureContext(summary, guards) || !this.registerMutation(summary, guards)) break;
          const result = await sectorumApi.port.makeSellToPortOffer(guards.galaxyId, guards.shipId, port.portID, target, c, quote.maximumQuantity, quote.totalPrice, guards.sessionGuid, undefined, quote.quoteVersion);
          if (!this.ensureContext(summary, guards)) break;
          if (protocolFailure('Sell', result) || !result.toUpperCase().startsWith('OFFERACCEPTED|')) { summary.state = 'STOPPED'; summary.stopReason = `Sell rejected: ${result}`; break; }
          if (this.abortRequested) break;
          // A sale of cargo that pre-dated this job has no client-visible
          // cost basis.  Do not report that gross cash receipt as profit; the
          // runner can only realize profit for lots it purchased itself.
          if (knownUnitCost !== undefined) {
            summary.netProfit += quote.totalPrice - (knownUnitCost * quote.maximumQuantity);
          }
          tradeExecuted = true;
          const remainingQuantity = Math.max(0, qty - quote.maximumQuantity);
          cargoUnitCost[c] = remainingQuantity > 0 && knownUnitCost !== undefined ? knownUnitCost : undefined;
        }
        if (summary.state === 'STOPPED' || this.abortRequested) break;
        if (buyCommodity) {
          summary.state = 'BUYING'; this.publish(summary);
          const postSell = useGameStore.getState().player?.ships?.[guards.shipId]; if (!postSell) break;
          const used = (postSell.fuelHolds || 0) + (postSell.organicsHolds || 0) + (postSell.equipmentHolds || 0) + (postSell.colonistHolds || 0);
          const requested = Math.min(Math.max(0, (postSell.totalHolds || 0) - used), Number((port as any)[field(buyCommodity, 'stock')] || 0));
          if (requested > 0) {
            const quoteResponse = await sectorumApi.port.getPortTradeQuote(guards.galaxyId, guards.shipId, port.portID, target, buyCommodity, requested, true, guards.sessionGuid);
            if (!this.ensureContext(summary, guards)) break;
            let quote = parsePortTradeQuote(quoteResponse);
            // The server quote is constrained by total ship credits, while
            // the job also protects the user's keep-cash floor.  Re-quote a
            // smaller quantity instead of submitting an offer that is known
            // to violate that floor.
            const cashAvailable = Math.max(0, Number(postSell.credits || 0) - guards.keepCash);
            if (quote.type !== 'ERROR' && quote.maximumQuantity > 0 && quote.totalPrice > cashAvailable && quote.averageUnitPrice > 0) {
              const scaledQuantity = Math.min(quote.maximumQuantity, Math.floor(cashAvailable / quote.averageUnitPrice));
              if (scaledQuantity > 0 && scaledQuantity < quote.maximumQuantity) {
                const scaledQuoteResponse = await sectorumApi.port.getPortTradeQuote(guards.galaxyId, guards.shipId, port.portID, target, buyCommodity, scaledQuantity, true, guards.sessionGuid);
                if (!this.ensureContext(summary, guards)) break;
                quote = parsePortTradeQuote(scaledQuoteResponse);
              }
            }
            const destinationPrice = destination ? Number((destination as any)[field(buyCommodity, 'sell')] ?? (destination as any)[field(buyCommodity, 'price')]) || 0 : 0;
            const projected = destinationPrice * quote.maximumQuantity - quote.totalPrice;
            const margin = quote.averageUnitPrice > 0 ? (destinationPrice - quote.averageUnitPrice) / quote.averageUnitPrice * 100 : 0;
            if (quote.type !== 'ERROR' && quote.direction === 'BUY' && quote.maximumQuantity > 0 && projected >= guards.minProfit && margin >= guards.minMargin && postSell.credits - quote.totalPrice >= guards.keepCash) {
              const previousQuantity = Number(postSell[cargoKey(buyCommodity)] || 0);
              const previousUnitCost = cargoUnitCost[buyCommodity];
              await this.delay(guards.stepDelayMs);
              if (!this.ensureContext(summary, guards) || !this.registerMutation(summary, guards)) break;
              const result = await sectorumApi.port.makeBuyFromPortOffer(guards.galaxyId, guards.shipId, port.portID, target, buyCommodity, quote.maximumQuantity, quote.totalPrice, guards.sessionGuid, undefined, quote.quoteVersion);
              if (!this.ensureContext(summary, guards)) break;
              if (protocolFailure('Buy', result) || !result.toUpperCase().startsWith('OFFERACCEPTED|')) { summary.state = 'STOPPED'; summary.stopReason = `Buy rejected: ${result}`; break; }
              if (this.abortRequested) break;
              tradeExecuted = true;
              if (previousQuantity > 0 && previousUnitCost !== undefined) {
                cargoUnitCost[buyCommodity] = ((previousQuantity * previousUnitCost) + quote.totalPrice)
                  / (previousQuantity + quote.maximumQuantity);
              } else if (previousQuantity === 0) {
                cargoUnitCost[buyCommodity] = quote.averageUnitPrice;
              }
            } else if (guards.onChangePolicy === 'stop') { summary.state = 'STOPPED'; summary.stopReason = 'Live quote no longer meets profit or cash-floor requirements.'; break; }
          }
        }
        if (!(await this.refreshPlayer(summary, guards))) break;
        if (!tradeExecuted && guards.onChangePolicy === 'stop') {
          summary.state = 'STOPPED'; summary.stopReason = 'Live trade quotes produced no executable trade.'; break;
        }
        const afterPlayer = useGameStore.getState().player; const afterShip = afterPlayer?.ships?.[guards.shipId];
        if (afterShip?.currentPortID) {
          const cost = this.costs().undock;
          if (!this.canSpend(cost, summary, guards)) { summary.state = 'STOPPED'; summary.stopReason = 'Turn reserve reached before undocking.'; break; }
          summary.state = 'UNDOCKING'; this.publish(summary);
          await this.delay(guards.stepDelayMs);
          if (!this.ensureContext(summary, guards) || !this.registerMutation(summary, guards)) break;
          const response = await sectorumApi.port.disembarkShip(guards.galaxyId, guards.shipId, target, afterShip.currentPortID, guards.sessionGuid);
          if (!this.ensureContext(summary, guards)) break;
          if (protocolFailure('Undock', response) || !response.toUpperCase().startsWith('DISEMBARKSUCCESSFUL')) { summary.state = 'STOPPED'; summary.stopReason = `Undocking failed: ${response}`; break; }
          if (this.abortRequested) break;
          if (!(await this.refreshPlayer(summary, guards))) break;
        }
        if (tradeExecuted) {
          consecutiveNoTradeLegs = 0;
        } else {
          consecutiveNoTradeLegs += 1;
          if (consecutiveNoTradeLegs >= activeRoute!.legs.length) {
            if (guards.onChangePolicy === 'stop') {
              summary.state = 'STOPPED'; summary.stopReason = 'No qualifying trade was available.'; break;
            }
          }
        }
        summary.state = 'CHECKING_STOP_CONDITIONS'; this.publish(summary);
        
        currentLegIndex++;
        if (currentLegIndex >= activeRoute!.legs.length) {
          summary.cyclesCompleted += 1;
          if (summary.cyclesCompleted >= guards.repeatCount) { summary.state = 'COMPLETED'; summary.stopReason = 'Repeat cycle count reached.'; break; }
          
          if (activeRoute!.mode === 'path') {
            const temp = config.sectorA; config.sectorA = config.sectorB; config.sectorB = temp;
            const newPath = TradeDiscovery.findShortestKnownPath(config.sectorA, config.sectorB);
            if (newPath) {
              const newRoute = TradeDiscovery.findTradesAlongPath(newPath, { minProfit: guards.minProfit, minMargin: guards.minMargin });
              if (newRoute) {
                activeRoute = newRoute;
              } else {
                summary.state = 'STOPPED'; summary.stopReason = 'Reversed path has no profitable trades.'; break;
              }
            } else {
              summary.state = 'STOPPED'; summary.stopReason = 'Cannot find reverse path.'; break;
            }
          }
          currentLegIndex = 0;
        }
        
        if (guards.targetCredits !== undefined && (useGameStore.getState().player?.ships?.[guards.shipId]?.credits ?? 0) >= guards.targetCredits) { summary.state = 'COMPLETED'; summary.stopReason = 'Target ship credits reached.'; break; }
        if (summary.turnsUsed >= guards.maxTurns || (useGameStore.getState().player?.turnsLeft ?? 0) <= guards.reserveTurns) { summary.state = 'STOPPED'; summary.stopReason = 'Turn reserve or max-turn limit reached.'; break; }
        
        target = activeRoute!.legs[currentLegIndex].originSector;
      }
    } catch (error) {
      if (error instanceof SectorumApiError) {
        if (error.code === ProtocolCodes.SESSION_EXPIRED) {
          useSessionStore.getState().handleExpired();
        } else if (error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
          useSessionStore.getState().handleUnauthorized();
        }
      }
      summary.state = 'FAILED';
      summary.stopReason = error instanceof Error ? error.message : 'Unexpected execution error.';
    }
    finally {
      if (this.abortRequested && summary.state !== 'COMPLETED') { summary.state = 'STOPPED'; summary.stopReason = this.abortReason || 'User requested stop.'; }
      if (token === this.runToken) {
        this.isExecutionRunning = false;
        this.isLoopActive = false;
        this.abortRequested = false;
        useAutomationStore.getState().clearAutomation();
        useAutomationStore.getState().registerExecutionCanceller(null);
      }
      if (token === this.runToken) {
        summary.completedAt = Date.now();
        useKnownUniverseStore.getState().recordJobCompletion(summary);
        useNotificationStore.getState().addNotification(summary.state === 'COMPLETED' ? 'info' : 'warning', `Trade Job #${summary.jobId} ${summary.state}: ${summary.stopReason || 'Finished'}. Cycles: ${summary.cyclesCompleted}, Turns: ${summary.turnsUsed}, Net: ${summary.netProfit.toLocaleString()} cr.`);
      }
    }
  }
  private static syncTurns(summary: TradeJobSummary, guards: JobGuards): void {
    const remaining = useGameStore.getState().player?.turnsLeft;
    if (remaining !== undefined) summary.turnsUsed = Math.max(summary.turnsUsed, guards.startingTurns - remaining);
    this.publish(summary);
  }

  /** Ensure no external session, ship-selection, or tow/planet change can be
   * overwritten by a delayed background mutation. */
  private static ensureContext(summary: TradeJobSummary, guards: JobGuards): boolean {
    if (this.abortRequested) return false;
    const session = useSessionStore.getState();
    const player = useGameStore.getState().player;
    const ship = player?.ships?.[guards.shipId];
    if (
      session.activeGalaxyId !== guards.galaxyId
      || session.sessionGuid !== guards.sessionGuid
      || !player
      || player.currentShipID !== guards.shipId
      || !ship
      || ship.currentPlanetID
      || ship.towingShipID
      || ship.beingTowedByShipID
    ) {
      summary.state = 'STOPPED';
      summary.stopReason = 'Session, galaxy, active ship, or ship state changed.';
      this.publish(summary);
      return false;
    }
    return true;
  }

  private static async refreshPlayer(summary: TradeJobSummary, guards: JobGuards): Promise<boolean> {
    if (!this.ensureContext(summary, guards)) return false;
    const refreshed = await useGameStore.getState().reloadPlayer();
    if (refreshed === false) {
      summary.state = 'STOPPED';
      summary.stopReason = 'Player telemetry refresh failed; automation stopped for safety.';
      this.publish(summary);
      return false;
    }
    if (!this.ensureContext(summary, guards)) return false;
    this.syncTurns(summary, guards);
    return true;
  }

  private static async refreshPlayerAndSector(summary: TradeJobSummary, guards: JobGuards): Promise<boolean> {
    if (!(await this.refreshPlayer(summary, guards))) return false;
    const refreshed = await useGameStore.getState().reloadSector();
    if (refreshed === false) {
      summary.state = 'STOPPED';
      summary.stopReason = 'Sector telemetry refresh failed; automation stopped for safety.';
      this.publish(summary);
      return false;
    }
    if (!this.ensureContext(summary, guards)) return false;
    this.syncTurns(summary, guards);
    return true;
  }

  private static publish(summary: TradeJobSummary): void {
    // Copy the object so consumers never observe a partially mutated
    // reference while a background job is updating its telemetry.
    useKnownUniverseStore.getState().setActiveJob({ ...summary });
  }

  private static registerMutation(summary: TradeJobSummary, guards: JobGuards): boolean {
    if (guards.mutationCount >= MAX_JOB_MUTATIONS) {
      summary.state = 'STOPPED';
      summary.stopReason = `Maximum job mutation limit (${MAX_JOB_MUTATIONS}) reached.`;
      this.publish(summary);
      return false;
    }
    guards.mutationCount += 1;
    summary.mutationCount = guards.mutationCount;
    useAutomationStore.getState().setAutomationState({ mutationCount: guards.mutationCount });
    this.publish(summary);
    return true;
  }
  private static canSpend(cost: number, summary: TradeJobSummary, guards: JobGuards): boolean {
    const remaining = useGameStore.getState().player?.turnsLeft ?? 0;
    return remaining - cost >= guards.reserveTurns && summary.turnsUsed + cost <= guards.maxTurns;
  }
  private static delay(ms: number): Promise<void> {
    if (this.abortRequested) return Promise.resolve();
    return new Promise((resolve) => {
      let timer: ReturnType<typeof setTimeout> | null = null;
      const cleanup = () => {
        if (timer) clearTimeout(timer);
        this.wakeDelay = null;
        resolve();
      };
      this.wakeDelay = cleanup;
      timer = setTimeout(cleanup, ms);
    });
  }
}
