import { create } from 'zustand';
import { SectorumApi } from '../api/client';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { useMapStore } from '../state/mapStore';
import { useNoticeStore } from '../state/noticeStore';
import { isProtocolCode } from '../api/protocol';

interface SectorActionsState {
  working: boolean;
  runSpectrographicScanner: (api: SectorumApi, targetSectorNumber: number) => Promise<string | null>;
  fireMineDisruptors: (api: SectorumApi, targetSectorNumber: number, count: number, ownership: string) => Promise<string | null>;
  launchPhotonMissiles: (api: SectorumApi, targetSectorNumber: number, count: number, ownership: string) => Promise<string | null>;
  fireBloomMissile: (api: SectorumApi, targetSectorNumber: number, inventoryId: number, claimAsCorporate: number) => Promise<string | null>;
  launchSubspaceProbe: (api: SectorumApi, inventoryId: number, startSector: number) => Promise<string | null>;
  buildPort: (api: SectorumApi, portClassification: number, startProductivity: number, startCredits: number) => Promise<string | null>;
  attackPort: (api: SectorumApi) => Promise<string | null>;
  jettisonCargo: (api: SectorumApi, itemKey: string, inventoryId: number, amount: number) => Promise<boolean>;
  getPlanetsWithCitadelInRange: (api: SectorumApi) => Promise<string | null>;
  reset: () => void;
}

export const useSectorActionsStore = create<SectorActionsState>((set, get) => ({
  working: false,

  reset: () => set({ working: false }),

  runSpectrographicScanner: async (api, targetSectorNumber) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.runSpectrographicScanner(
        player.galaxyID, player.currentShipID, targetSectorNumber, useSessionStore.getState().sessionGuid
      );
      if (!isProtocolCode(result)) {
        await usePlayerStore.getState().load(player.galaxyID);
        // Refresh the map so the newly scanned sector shows up as explored
        await useMapStore.getState().loadMapData();
        // The result is likely JSON with scan data, so we don't just show 'SUCCESS' notice.
        return result;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'SCAN FAILED: ' + result });
        return null;
      }
    } finally {
      set({ working: false });
    }
  },

  fireMineDisruptors: async (api, targetSectorNumber, count, ownership) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.fireMineDisruptors(
        player.galaxyID, player.currentShipID, targetSectorNumber, count, ownership, useSessionStore.getState().sessionGuid
      );
      
      // Disruptors might return SUCCESS or a JSON summary
      await Promise.all([
        usePlayerStore.getState().load(player.galaxyID),
        useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
      ]);
      return result;
    } finally {
      set({ working: false });
    }
  },

  launchPhotonMissiles: async (api, targetSectorNumber, count, ownership) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.launchPhotonMissiles(
        player.galaxyID, player.currentShipID, targetSectorNumber, count, ownership, useSessionStore.getState().sessionGuid
      );
      await Promise.all([
        usePlayerStore.getState().load(player.galaxyID),
        useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
      ]);
      return result;
    } finally {
      set({ working: false });
    }
  },

  fireBloomMissile: async (api, targetSectorNumber, inventoryId, claimAsCorporate) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.fireBloomMissile(
        player.galaxyID, player.currentShipID, targetSectorNumber, inventoryId, claimAsCorporate, useSessionStore.getState().sessionGuid
      );
      await Promise.all([
        usePlayerStore.getState().load(player.galaxyID),
        useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
      ]);
      return result;
    } finally {
      set({ working: false });
    }
  },

  launchSubspaceProbe: async (api, inventoryId, startSector) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.launchSubspaceProbe(
        player.galaxyID, player.currentShipID, sector.sectorNumber, inventoryId, startSector, useSessionStore.getState().sessionGuid
      );
      await Promise.all([
        usePlayerStore.getState().load(player.galaxyID),
        useSectorStore.getState().load(player.galaxyID, sector.sectorNumber),
        useMapStore.getState().loadMapData()
      ]);
      return result;
    } finally {
      set({ working: false });
    }
  },

  buildPort: async (api, portClassification, startProductivity, startCredits) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.buildPort(
        player.galaxyID, player.currentShipID, sector.sectorNumber, portClassification, startProductivity, startCredits, useSessionStore.getState().sessionGuid
      );
      if (result && result.startsWith('SUCCESS')) {
        const parts = result.split('|');
        const msg = parts.length > 2 
          ? `PORT BUILT! Alignment: ${parts[1]}, XP: ${parts[2]}` 
          : 'PORT BUILT';
        useNoticeStore.getState().addNotice({ type: 'success', title: 'CONSTRUCTION COMPLETE', message: msg });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', title: 'BUILD PORT FAILED', message: result || 'Unknown error' });
      }
      return result;
    } finally {
      set({ working: false });
    }
  },

  attackPort: async (api) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.attackPort(
        player.galaxyID, player.currentShipID, sector.sectorNumber, useSessionStore.getState().sessionGuid
      );
      await Promise.all([
        usePlayerStore.getState().load(player.galaxyID),
        useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
      ]);
      return result;
    } finally {
      set({ working: false });
    }
  },

  getPlanetsWithCitadelInRange: async (api) => {
    if (get().working) return null;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return null;
    set({ working: true });

    try {
      const result = await api.sectorActions.getPlanetsWithCitadelInRange(
        player.galaxyID, sector.sectorNumber, useSessionStore.getState().sessionGuid
      );
      if (!isProtocolCode(result)) {
        await usePlayerStore.getState().load(player.galaxyID);
        return result;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'EYESTONE FAILED: ' + result });
        return null;
      }
    } catch (e: any) {
      useNoticeStore.getState().addNotice({ type: 'info', message: e.message || 'Error fetching citadel planets' });
      return null;
    } finally {
      set({ working: false });
    }
  },

  jettisonCargo: async (api, itemKey, inventoryId, amount) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    if (!player || !sector) return false;
    set({ working: true });

    try {
      const result = await api.sectorActions.jettisonCargo(
        player.galaxyID, player.currentShipID, sector.sectorNumber, itemKey, inventoryId, amount, useSessionStore.getState().sessionGuid
      );
      if (result === 'SUCCESS') {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'CARGO JETTISONED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'UNABLE TO JETTISON CARGO' });
        return false;
      }
    } catch (e: any) {
      useNoticeStore.getState().addNotice({ type: 'info', message: e.message || 'Error jettisoning cargo' });
      return false;
    } finally {
      set({ working: false });
    }
  }
}));
