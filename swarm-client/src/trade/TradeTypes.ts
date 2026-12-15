import { PortSummary } from '../models';

export type ConfidenceTier = 'Candidate' | 'Estimated' | 'Validated';

export type TradeCommodity = 'fuel' | 'organics' | 'equipment';

export interface CachedPortReport {
  sectorNumber: number;
  port: PortSummary;
  fetchedAt: number; // Unix epoch timestamp (ms)
}

export interface TradeLeg {
  originSector: number;
  destinationSector: number;
  commodity: TradeCommodity;
  hops: number;
  path: number[];
  turnCost: number; // Discrete sum: undock + hops + dock
  /** Estimated units that can be moved using the cached stock, demand, holds, and cash. */
  estimatedQuantity?: number;
  estimatedBuyPrice?: number;
  estimatedSellPrice?: number;
  estimatedUnitProfit?: number;
  estimatedTotalProfit?: number;
}

export interface TradeRouteSummary {
  mode: 'loop' | 'path' | 'multi';
  confidence: ConfidenceTier;
  legs: TradeLeg[];
  /** Turns needed to reach and dock at the first leg origin from the current ship state. */
  startupTurnCost?: number;
  cycleTurnCost: number; // Sum of all discrete action turns across all legs
  cycleProfit: number;
  cyclePPT: number; // Profit Per Turn = cycleProfit / cycleTurnCost
  description: string;
}

export interface TradeJobConfig {
  sectorA: number;
  sectorB: number;
  mode?: 'loop' | 'path' | 'multi'; // Defaults to loop if omitted for backwards compatibility
  repeat?: number;
  maxTurns?: number;
  reserveTurns?: number; // Explicit floor or nullish fallback
  keepCash?: number; // Floor on active vessel ship.credits
  targetCredits?: number;
  minProfit?: number;
  minMargin?: number; // Percentage (e.g. 8 for 8%)
  onChangePolicy?: 'stop' | 'skip' | 'replan';
  stepDelayMs?: number;
}

export type TradeJobState =
  | 'IDLE'
  | 'INITIALIZING'
  | 'PLANNING_LEG'
  | 'REPLANNING'
  | 'TRAVELING'
  | 'REFRESHING_PORT'
  | 'EVALUATING_TRADE'
  | 'DOCKING'
  | 'SELLING'
  | 'BUYING'
  | 'UNDOCKING'
  | 'CHECKING_STOP_CONDITIONS'
  | 'COMPLETED'
  | 'STOPPED'
  | 'FAILED';

export interface TradeJobSummary {
  jobId: number;
  sectorA: number;
  sectorB: number;
  state: TradeJobState;
  cyclesCompleted: number;
  turnsUsed: number;
  /** Number of state-changing server requests attempted by this job. */
  mutationCount?: number;
  netProfit: number;
  stopReason?: string;
  startedAt: number;
  completedAt?: number;
}
