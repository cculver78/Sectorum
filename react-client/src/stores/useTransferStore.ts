import { create } from 'zustand';
import { SectorumApi } from '../api/client';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { isPositiveIntegerResponse, isSuccessResponse } from '../api/protocolCodes';

export interface TransferResult {
  success: boolean;
  message?: string;
}

interface TransferState {
  working: boolean;
  transferInventory: (
    api: SectorumApi,
    fromShipId: number,
    toShipId: number,
    toPlayerId: number,
    itemKey: string,
    amountToTransfer: number,
    sourceInventoryId: number,
    reload?: boolean,
  ) => Promise<TransferResult>;
}

export const useTransferStore = create<TransferState>((set, get) => ({
  working: false,

  transferInventory: async (
    api,
    fromShipId,
    toShipId,
    toPlayerId,
    itemKey,
    amountToTransfer,
    sourceInventoryId,
    reload = true,
  ) => {
    if (get().working) {
      return { success: false, message: 'A transfer is already in progress.' };
    }

    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();

    if (!player || !sector || !sessionGuid) {
      return { success: false, message: 'Missing authenticated game state.' };
    }

    set({ working: true });

    try {
      const result = await api.ship.transferInventoryBetweenShips(
        player.galaxyID,
        fromShipId,
        toShipId,
        toPlayerId,
        itemKey === 'credits' ? 'credit' : itemKey,
        amountToTransfer,
        sourceInventoryId,
        sessionGuid,
      );

      // Inventory transfers return the created destination inventory ID (a
      // positive integer), not the generic SUCCESS token.
      if (isSuccessResponse(result) || isPositiveIntegerResponse(result)) {
        if (!reload) return { success: true };
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return { success: true };
      } else {
        return { success: false, message: result };
      }
    } catch (e) {
      console.error(e);
      return { success: false, message: 'Network or API Error' };
    } finally {
      set({ working: false });
    }
  }
}));
