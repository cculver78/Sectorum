import { create } from 'zustand';
import { sectorumApi } from '../api/client';
import { VisitedSectorData, PortSummary } from '../models';
import { useSessionStore } from './useSessionStore';
import { CachedPortReport, TradeJobSummary } from '../trade/TradeTypes';

export interface KnownUniverseState {
  isLoading: boolean;
  error: string | null;
  visitedSectors: Map<number, VisitedSectorData>;
  portReports: Map<number, CachedPortReport>;
  validatedRoutes: Map<string, number>;
  recentJobs: TradeJobSummary[];
  activeJob: TradeJobSummary | null;

  loadVisitedSectors: (galaxyId?: number) => Promise<void>;
  recordPortReport: (sectorNumber: number, port: PortSummary) => void;
  getPortReport: (sectorNumber: number) => CachedPortReport | undefined;
  getVisitedSector: (sectorNumber: number) => VisitedSectorData | undefined;
  getKnownPorts: () => Array<{
    sectorNumber: number;
    name: string;
    classification: string;
    portType: number;
    report?: CachedPortReport;
  }>;
  getKnownAdjacency: () => Map<number, number[]>;
  markRouteValidated: (sectorA: number, sectorB: number) => void;
  isRouteValidated: (sectorA: number, sectorB: number) => boolean;
  setActiveJob: (job: TradeJobSummary | null) => void;
  recordJobCompletion: (summary: TradeJobSummary) => void;
  reset: () => void;
}

const MAX_RECENT_JOBS = 10;
// A live pre-dock scan promotes a route only for the reports it just checked.
// Do not let a route remain "Validated" forever after market/topology data has
// aged out or been refreshed.
export const VALIDATED_ROUTE_TTL_MS = 5 * 60 * 1000;
let visitedLoadRequest = 0;

export const useKnownUniverseStore = create<KnownUniverseState>((set, get) => ({
  isLoading: false,
  error: null,
  visitedSectors: new Map(),
  portReports: new Map(),
  validatedRoutes: new Map(),
  recentJobs: [],
  activeJob: null,

  loadVisitedSectors: async (galaxyId?: number) => {
    const activeGalaxyId = galaxyId ?? useSessionStore.getState().activeGalaxyId;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!activeGalaxyId || !sessionGuid) return;

    const requestId = ++visitedLoadRequest;

    set({ isLoading: true, error: null });
    try {
      const dataList = await sectorumApi.map.getVisitedSectorData(activeGalaxyId, sessionGuid);
      const currentSession = useSessionStore.getState();
      if (requestId !== visitedLoadRequest) return;
      if (currentSession.activeGalaxyId !== activeGalaxyId || currentSession.sessionGuid !== sessionGuid) {
        set({ isLoading: false });
        return;
      }
      const map = new Map<number, VisitedSectorData>();
      for (const item of dataList) {
        map.set(item.sectorNumber, item);
      }
      set({ visitedSectors: map, isLoading: false, error: null });
    } catch (err: unknown) {
      const currentSession = useSessionStore.getState();
      if (requestId !== visitedLoadRequest) return;
      if (currentSession.activeGalaxyId !== activeGalaxyId || currentSession.sessionGuid !== sessionGuid) {
        set({ isLoading: false });
        return;
      }
      const message = err instanceof Error ? err.message : 'Failed to load visited sectors';
      set({ error: message, isLoading: false });
    }
  },

  recordPortReport: (sectorNumber: number, port: PortSummary) => {
    set((state) => {
      const newReports = new Map(state.portReports);
      newReports.set(sectorNumber, {
        sectorNumber,
        port,
        fetchedAt: Date.now(),
      });
      return { portReports: newReports };
    });
  },

  getPortReport: (sectorNumber: number) => {
    return get().portReports.get(sectorNumber);
  },

  getVisitedSector: (sectorNumber: number) => {
    return get().visitedSectors.get(sectorNumber);
  },

  getKnownPorts: () => {
    const { visitedSectors, portReports } = get();
    const results: Array<{
      sectorNumber: number;
      name: string;
      classification: string;
      portType: number;
      report?: CachedPortReport;
    }> = [];

    for (const [sectorNumber, vsd] of visitedSectors.entries()) {
      if (vsd.portType > 0 && vsd.portClassification && vsd.portClassification !== '_') {
        const report = portReports.get(sectorNumber);
        const name = report?.port.portName || `Port in Sector ${sectorNumber}`;
        results.push({
          sectorNumber,
          name,
          classification: vsd.portClassification,
          portType: vsd.portType,
          report,
        });
      }
    }

    return results.sort((a, b) => a.sectorNumber - b.sectorNumber);
  },

  getKnownAdjacency: () => {
    const { visitedSectors } = get();
    const adj = new Map<number, number[]>();
    for (const [sectorNumber, vsd] of visitedSectors.entries()) {
      adj.set(sectorNumber, vsd.warps || []);
    }
    return adj;
  },

  markRouteValidated: (sectorA: number, sectorB: number) => {
    const key = `${Math.min(sectorA, sectorB)}_${Math.max(sectorA, sectorB)}`;
    set((state) => {
      const validatedRoutes = new Map(state.validatedRoutes);
      validatedRoutes.set(key, Date.now());
      return { validatedRoutes };
    });
  },

  isRouteValidated: (sectorA: number, sectorB: number) => {
    const key = `${Math.min(sectorA, sectorB)}_${Math.max(sectorA, sectorB)}`;
    const validatedAt = get().validatedRoutes.get(key);
    if (!Number.isFinite(validatedAt)) return false;

    const now = Date.now();
    if (validatedAt! > now || now - validatedAt! > VALIDATED_ROUTE_TTL_MS) return false;

    const reportA = get().portReports.get(sectorA)?.fetchedAt;
    const reportB = get().portReports.get(sectorB)?.fetchedAt;
    // A validation is meaningful only when it covers the currently cached
    // reports.  A later refresh demotes the route back to Estimated until a
    // new live scan confirms it again.
    return Number.isFinite(reportA)
      && Number.isFinite(reportB)
      && validatedAt! >= Math.max(reportA!, reportB!);
  },

  setActiveJob: (job: TradeJobSummary | null) => {
    set({ activeJob: job });
  },

  recordJobCompletion: (summary: TradeJobSummary) => {
    set((state) => {
      const recent = [summary, ...state.recentJobs.filter((j) => j.jobId !== summary.jobId)].slice(0, MAX_RECENT_JOBS);
      return {
        recentJobs: recent,
        activeJob: state.activeJob?.jobId === summary.jobId ? null : state.activeJob,
      };
    });
  },

  reset: () => {
    visitedLoadRequest += 1;
    set({
      isLoading: false,
      error: null,
      visitedSectors: new Map(),
      portReports: new Map(),
      validatedRoutes: new Map(),
      recentJobs: [],
      activeJob: null,
    });
  },
}));
