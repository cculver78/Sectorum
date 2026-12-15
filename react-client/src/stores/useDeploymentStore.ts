import { create } from 'zustand';
import { SectorumApi } from '../api/client';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { isPositiveIntegerResponse, isSuccessResponse } from '../api/protocolCodes';

interface DeploymentState {
  working: boolean;
  deployFighters: (api: SectorumApi, count: number, ownership: string, mode: string) => Promise<boolean>;
  recoverFighters: (api: SectorumApi, sectorItemId: number, count: number) => Promise<boolean>;
  deployMines: (api: SectorumApi, type: 'itemTrackingMine' | 'itemSentryMine', count: number, ownership: string) => Promise<boolean>;
  recoverMines: (api: SectorumApi, sectorItemId: number) => Promise<boolean>;
  removeTrackingMine: (api: SectorumApi) => Promise<boolean>;
  deployMarkerBeacon: (api: SectorumApi, inventoryId: number, message: string) => Promise<boolean>;
  destroySectorItem: (api: SectorumApi, sectorItemId: number) => Promise<boolean>;
  reset: () => void;
}

const isSuccess = (response: string | null) =>
  isSuccessResponse(response) || isPositiveIntegerResponse(response);

export const useDeploymentStore = create<DeploymentState>((set, get) => ({
  working: false,

  reset: () => set({ working: false }),

  deployFighters: async (api, count, ownership, mode) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.deployFighters(
        player.galaxyID, player.playerID, sector.sectorNumber, player.currentShipID, 
        'itemFighter', count, ownership, mode, sessionGuid
      );
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'FIGHTERS DEPLOYED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'DEPLOYMENT FAILED: ' + result });
        return false;
      }
    } finally {
      set({ working: false });
    }
  },

  recoverFighters: async (api, sectorItemId, count) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.recoverFighters(
        player.galaxyID, player.playerID, sector.sectorNumber, player.currentShipID, sectorItemId, count, sessionGuid
      );
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'FIGHTERS RECOVERED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'RECOVERY FAILED: ' + result });
        return false;
      }
    } finally {
      set({ working: false });
    }
  },

  deployMines: async (api, type, count, ownership) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.deployMines(
        player.galaxyID, player.playerID, sector.sectorNumber, player.currentShipID, 
        type, count, ownership, sessionGuid
      );
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'success', message: `${count.toLocaleString()} MINES DEPLOYED` });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'DEPLOYMENT FAILED: ' + result });
        return false;
      }
    } finally {
      set({ working: false });
    }
  },

  recoverMines: async (api, sectorItemId) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.recoverMines(
        player.galaxyID, player.playerID, sector.sectorNumber, player.currentShipID, sectorItemId, sessionGuid
      );
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'MINES RECOVERED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'RECOVERY FAILED: ' + result });
        return false;
      }
    } finally {
      set({ working: false });
    }
  },

  removeTrackingMine: async (api) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.removeTrackingMine(player.galaxyID, player.currentShipID, sessionGuid);
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'TRACKING MINE DESTROYED' });
        // A tracking mine might be in a different sector, player reload is enough usually, maybe sector.
        await usePlayerStore.getState().load(player.galaxyID);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'DESTRUCTION FAILED: ' + result });
        return false;
      }
    } finally {
      set({ working: false });
    }
  },

  deployMarkerBeacon: async (api, inventoryId, message) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.deployMarkerBeacon(
        player.galaxyID, player.playerID, sector.sectorNumber, player.currentShipID, inventoryId, message, sessionGuid
      );
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'BEACON DEPLOYED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'DEPLOYMENT FAILED: ' + result });
        return false;
      }
    } finally {
      set({ working: false });
    }
  },

  destroySectorItem: async (api, sectorItemId) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.deployment.destroySectorItem(
        player.galaxyID, player.playerID, sector.sectorNumber, player.currentShipID, sectorItemId, sessionGuid
      );
      if (isSuccess(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'ITEM RECOVERED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: `RECOVERY FAILED: ${result}` });
      }
      return isSuccess(result);
    } catch (e) {
      console.error(e);
      return false;
    } finally {
      set({ working: false });
    }
  }
}));
