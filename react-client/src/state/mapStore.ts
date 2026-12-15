import { create } from 'zustand';
import { usePlayerStore, useSessionStore } from './stores';
import { sectorumApi } from '../api/client';
import type { MapNote, OuterRimMapData, PveKnownObjective, VisitedSectorData, Sector } from '../models';
import type { NamedStarMapFocus, StarmapNamedStar } from '../features/map/starmapTypes';
import type { OuterRimGateway } from '../models';

const STARMAP_STARS_SETTING_KEY = 'sectorum.starmap.showStars';
let mapLoadGeneration = 0;
let outerRimMapLoadGeneration = 0;

function getInitialShowStars(): boolean {
  try {
    return window.localStorage.getItem(STARMAP_STARS_SETTING_KEY) !== 'false';
  } catch {
    return true;
  }
}

export interface MapState {
  isLoading: boolean;
  hasLoaded: boolean;
  loadedGalaxyId: number | null;
  error: string | null;
  mapMode: 'Core' | 'OuterRim';
  gateways: OuterRimGateway[];
  outerRimMap: OuterRimMapData | null;
  outerRimMapRegionId: number | null;
  loadOuterRimMap: (galaxyId: number, regionId: number) => Promise<void>;

  visitedSectors: VisitedSectorData[];
  mapNotes: Record<number, MapNote>;
  knownObjectives: PveKnownObjective[];
  namedStars: StarmapNamedStar[];
  showStars: boolean;
  pendingNamedStarFocus: NamedStarMapFocus | null;

  selectedSectorNumber: number | null;
  routePath: number[];
  routeAllowRedSectors: boolean;

  // Actions
  setMapMode: (mode: 'Core' | 'OuterRim') => void;
  loadMapData: () => Promise<void>;
  selectSector: (sectorNumber: number | null) => void;
  plotRoute: (toSectorNumber: number, allowRedSectors?: boolean) => Promise<number[]>;
  clearRoute: () => void;
  setShowStars: (show: boolean) => void;
  requestNamedStarFocus: (focus: NamedStarMapFocus) => void;
  clearNamedStarFocus: () => void;
  addOrUpdateNote: (note: MapNote) => Promise<void>;
  removeNote: (noteId: number, sectorNumber: number) => Promise<void>;
  findNextUnexplored: (currentSector: number) => number | null;
  recordVisitedSector: (sector: Sector) => void;
}

export const useMapStore = create<MapState>((set) => ({
  isLoading: false,
  hasLoaded: false,
  loadedGalaxyId: null,
  error: null,
  mapMode: 'Core',
  gateways: [],
  outerRimMap: null,
  outerRimMapRegionId: null,

  visitedSectors: [],
  mapNotes: {},
  knownObjectives: [],
  namedStars: [],
  showStars: getInitialShowStars(),
  pendingNamedStarFocus: null,

  selectedSectorNumber: null,
  routePath: [],
  routeAllowRedSectors: false,

  setMapMode: (mode) => set({ mapMode: mode }),

  
  loadOuterRimMap: async (galaxyId: number, regionId: number) => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    const generation = ++outerRimMapLoadGeneration;
    try {
      const map = await sectorumApi.outerRim.getMap(galaxyId, regionId, sessionGuid);
      if (generation !== outerRimMapLoadGeneration) return;
      if (usePlayerStore.getState().player?.galaxyID !== galaxyId
        || usePlayerStore.getState().player?.currentOuterRimRegionID !== regionId
        || useSessionStore.getState().sessionGuid !== sessionGuid) return;
      set({ outerRimMap: map, outerRimMapRegionId: regionId });
    } catch (e) {
      console.error(e);
    }
  },

  loadMapData: async () => {
    const player = usePlayerStore.getState().player;
    const activeGalaxyId = player?.galaxyID;
    if (!activeGalaxyId) return;

    if (useMapStore.getState().loadedGalaxyId !== null
      && useMapStore.getState().loadedGalaxyId !== activeGalaxyId) {
      set({
        hasLoaded: false,
        loadedGalaxyId: null,
        visitedSectors: [],
        mapNotes: {},
        knownObjectives: [],
        namedStars: [],
        selectedSectorNumber: null,
        routePath: [],
        pendingNamedStarFocus: null,
        gateways: [],
        outerRimMap: null,
        outerRimMapRegionId: null,
      });
    }

    const sessionGuid = useSessionStore.getState().sessionGuid;
    const generation = ++mapLoadGeneration;

    set({ isLoading: true, error: null });
    try {
      const [sectors, notesArray, objectives, namedStarsRaw, eligibleStarsRaw, gateways] = await Promise.all([
        sectorumApi.map.getVisitedSectorData(activeGalaxyId, sessionGuid),
        sectorumApi.map.getMapNotes(activeGalaxyId, sessionGuid),
        sectorumApi.map.getPlayerKnownObjectives(activeGalaxyId, sessionGuid),
        sectorumApi.postCommand('getvisiblenamedstars', sessionGuid, [activeGalaxyId]).catch(() => '[]'),
        sectorumApi.postCommand('geteligiblestars', sessionGuid, [activeGalaxyId]).catch(() => '[]'),
        sectorumApi.outerRim.getGateways(activeGalaxyId, sessionGuid).catch(() => []),
      ]);

      if (generation !== mapLoadGeneration) return;
      if (usePlayerStore.getState().player?.galaxyID !== activeGalaxyId
        || useSessionStore.getState().sessionGuid !== sessionGuid) {
        set({ isLoading: false });
        return;
      }

      const notesDict: Record<number, MapNote> = {};
      notesArray.forEach((note) => {
        notesDict[note.sectorNumber] = note;
      });

      const parseStars = (raw: string): Record<string, number | string>[] => {
        if (!raw || raw === 'FAILURE') return [];
        try {
          const parsed: unknown = JSON.parse(raw);
          return Array.isArray(parsed) ? parsed as Record<string, number | string>[] : [];
        } catch {
          return [];
        }
      };

      const namedStars: StarmapNamedStar[] = parseStars(namedStarsRaw).map((star) => ({
        id: Number(star.NamedStarID),
        decorativeStarId: Number(star.DecorativeStarID),
        col: Number(star.Col),
        row: Number(star.Row),
        subColOffset: Number(star.SubColOffset ?? 0.5),
        subRowOffset: Number(star.SubRowOffset ?? 0.5),
        x: 0,
        y: 0,
        name: String(star.DisplayName ?? ''),
        originalName: String(star.PlayerNameAtNaming ?? ''),
        magnitude: Number(star.StarMagnitude ?? 1),
        spectralClass: String(star.SpectralClass ?? 'G'),
        isNamed: true,
      }));
      const eligibleStars: StarmapNamedStar[] = parseStars(eligibleStarsRaw).map((star) => ({
        id: Number(star.DecorativeStarID),
        decorativeStarId: Number(star.DecorativeStarID),
        col: Number(star.Col),
        row: Number(star.Row),
        subColOffset: Number(star.SubColOffset ?? 0.5),
        subRowOffset: Number(star.SubRowOffset ?? 0.5),
        x: 0,
        y: 0,
        name: '',
        originalName: '',
        magnitude: Number(star.StarMagnitude ?? 1),
        spectralClass: String(star.SpectralClass ?? 'G'),
        isNamed: false,
      }));

      set({
        visitedSectors: sectors,
        mapNotes: notesDict,
        knownObjectives: objectives,
        namedStars: [...namedStars, ...eligibleStars],
        gateways: gateways,
        isLoading: false,
        hasLoaded: true,
        loadedGalaxyId: activeGalaxyId,
      });
    } catch (err: any) {
      if (generation === mapLoadGeneration) {
        set({ error: err.message || 'Failed to load map data', isLoading: false });
      }
    }
  },

  selectSector: (sectorNumber: number | null) => {
    set({ selectedSectorNumber: sectorNumber });
  },

  recordVisitedSector: (sector: Sector) => {
    set((state) => {
      // Don't duplicate if already present
      if (state.visitedSectors.some((vs) => vs.sectorNumber === sector.sectorNumber)) {
        return state;
      }
      
      const newVsData: VisitedSectorData = {
        galaxyID: sector.galaxyID,
        playerID: usePlayerStore.getState().player?.playerID || 0,
        sectorNumber: sector.sectorNumber,
        sectorCoord: { x: -1, y: -1 },
        portTypeAndDisposition: sector.hasPort ? String(sector.portType || '') : '',
        portClassification: sector.hasPort ? (sector.portClassification || '') : '',
        planets: sector.planets.map(p => p.planetName).join(','),
        dangerInSector: sector.navHaz > 0,
        territoryID: sector.territoryID,
        wormhole: 0,
        warps: sector.warps.map(w => w.sectorNumberTo),
        portType: sector.portType || 0,
        portDisposition: 0,
      };
      
      return {
        visitedSectors: [...state.visitedSectors, newVsData]
      };
    });
  },

  plotRoute: async (toSectorNumber: number, allowRedSectors = false) => {
    const { player } = usePlayerStore.getState();
    const activeGalaxyId = player?.galaxyID;
    if (!activeGalaxyId || !player) return [];

    const sessionGuid = useSessionStore.getState().sessionGuid;

    set({ isLoading: true, error: null });
    try {
      const currentShip = player.ships[player.currentShipID];
      const hasQuantumTunneler = currentShip?.inventory.some(i => i.itemKey === 'itemQuantumTunneler') ?? false;
      const pathStr = await sectorumApi.map.getShortestPath(
        activeGalaxyId,
        player.currentSectorNumber,
        toSectorNumber,
        hasQuantumTunneler,
        sessionGuid,
        allowRedSectors,
      );

      let path: number[] = [];
      if (pathStr && pathStr !== 'NONE') {
        path = pathStr.split('_').map((s) => parseInt(s, 10)).filter((n) => !isNaN(n));
      }

      set({ routePath: path, routeAllowRedSectors: allowRedSectors, selectedSectorNumber: toSectorNumber, isLoading: false });
      return path;
    } catch (err: any) {
      set({ error: err.message || 'Failed to plot route', isLoading: false });
      return [];
    }
  },

  clearRoute: () => {
    set({ routePath: [], routeAllowRedSectors: false });
  },

  setShowStars: (show: boolean) => {
    try {
      window.localStorage.setItem(STARMAP_STARS_SETTING_KEY, String(show));
    } catch {
      // Keep the in-memory preference if browser storage is unavailable.
    }
    set({ showStars: show });
  },

  requestNamedStarFocus: (focus) => set({ pendingNamedStarFocus: focus }),
  clearNamedStarFocus: () => set({ pendingNamedStarFocus: null }),

  addOrUpdateNote: async (note: MapNote) => {
    const player = usePlayerStore.getState().player;
    const activeGalaxyId = player?.galaxyID;
    if (!activeGalaxyId) return;

    const sessionGuid = useSessionStore.getState().sessionGuid;

    set({ isLoading: true, error: null });
    try {
      const newIdStr = await sectorumApi.map.saveMapNote(
        note.mapNoteID,
        activeGalaxyId,
        note.sectorNumber,
        note.goodSector,
        note.warningSector,
        note.badSector,
        note.notes,
        sessionGuid
      );

      const newId = parseInt(newIdStr, 10) || note.mapNoteID;
      const updatedNote = { ...note, mapNoteID: newId };

      set((state) => ({
        mapNotes: { ...state.mapNotes, [note.sectorNumber]: updatedNote },
        isLoading: false,
      }));
    } catch (err: any) {
      set({ error: err.message || 'Failed to save note', isLoading: false });
    }
  },

  removeNote: async (noteId: number, sectorNumber: number) => {
    const player = usePlayerStore.getState().player;
    const activeGalaxyId = player?.galaxyID;
    if (!activeGalaxyId) return;

    const sessionGuid = useSessionStore.getState().sessionGuid;

    set({ isLoading: true, error: null });
    try {
      if (noteId > 0) {
        await sectorumApi.map.deleteMapNote(noteId, activeGalaxyId, sessionGuid);
      }

      set((state) => {
        const newNotes = { ...state.mapNotes };
        delete newNotes[sectorNumber];
        return { mapNotes: newNotes, isLoading: false };
      });
    } catch (err: any) {
      set({ error: err.message || 'Failed to delete note', isLoading: false });
    }
  },

  findNextUnexplored: (currentSector: number): number | null => {
    const { visitedSectors } = useMapStore.getState();
    if (!visitedSectors.length) return null;

    // Build a set of visited sector numbers and an adjacency map
    const visitedSet = new Set<number>(visitedSectors.map(vs => vs.sectorNumber));
    const adjacency = new Map<number, number[]>();
    for (const vs of visitedSectors) {
      adjacency.set(vs.sectorNumber, vs.warps);
    }

    // BFS from currentSector through visited sectors to find the nearest unexplored warp.
    // Tracking firstHop ensures we return a valid directly-adjacent warp even if the
    // nearest frontier sector is multiple hops away across known space.
    const visited = new Set<number>([currentSector]);
    const queue: Array<{ sector: number; firstHop: number | null }> = [
      { sector: currentSector, firstHop: null },
    ];

    while (queue.length > 0) {
      const { sector, firstHop } = queue.shift()!;
      const warps = adjacency.get(sector) ?? [];

      for (const neighbor of warps) {
        if (!visitedSet.has(neighbor)) {
          // If unexplored sector is directly reachable from currentSector, return it.
          // Otherwise return firstHop (the step to take toward that frontier sector).
          return firstHop ?? neighbor;
        }
        if (!visited.has(neighbor)) {
          visited.add(neighbor);
          queue.push({
            sector: neighbor,
            firstHop: firstHop ?? neighbor,
          });
        }
      }
    }

    return null; // all reachable sectors explored
  },
}));

let observedMapSessionGuid: string | null = null;
let observedMapGalaxyId: number | null = null;

function setupMapStoreSubscriptions() {
  if (typeof useSessionStore !== 'undefined' && useSessionStore?.getState) {
    observedMapSessionGuid = useSessionStore.getState().sessionGuid;
    useSessionStore.subscribe((state) => {
      if (state.sessionGuid === observedMapSessionGuid) return;
      observedMapSessionGuid = state.sessionGuid;
      mapLoadGeneration += 1;
      useMapStore.setState({
        isLoading: false,
        hasLoaded: false,
        loadedGalaxyId: null,
        visitedSectors: [],
        mapNotes: {},
        knownObjectives: [],
        namedStars: [],
        selectedSectorNumber: null,
        routePath: [],
        pendingNamedStarFocus: null,
      });
    });
  }

  if (typeof usePlayerStore !== 'undefined' && usePlayerStore?.getState) {
    observedMapGalaxyId = usePlayerStore.getState().player?.galaxyID ?? null;
    usePlayerStore.subscribe((state) => {
      const galaxyId = state.player?.galaxyID ?? null;
      if (galaxyId === observedMapGalaxyId) return;
      observedMapGalaxyId = galaxyId;
      mapLoadGeneration += 1;
      useMapStore.setState({
        isLoading: false,
        hasLoaded: false,
        loadedGalaxyId: null,
        visitedSectors: [],
        mapNotes: {},
        knownObjectives: [],
        namedStars: [],
        selectedSectorNumber: null,
        routePath: [],
        pendingNamedStarFocus: null,
      });
    });
  }
}

if (typeof queueMicrotask !== 'undefined') {
  queueMicrotask(setupMapStoreSubscriptions);
} else {
  setTimeout(setupMapStoreSubscriptions, 0);
}
