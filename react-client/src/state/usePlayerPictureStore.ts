import { create } from 'zustand';
import { sectorumApi } from '../api/client';
import { useSessionStore } from './stores';
import type { PlayerPictureStatus } from '../models';

interface PlayerPictureStoreState {
  status: PlayerPictureStatus | null;
  loading: boolean;
  error: string | null;
  uploading: boolean;
  uploadError: string | null;
  canceling: boolean;

  loadStatus: () => Promise<void>;
  uploadPicture: (file: File) => Promise<{ success: boolean; message?: string }>;
  cancelPending: () => Promise<boolean>;
  reset: () => void;
}

export const usePlayerPictureStore = create<PlayerPictureStoreState>((set, get) => ({
  status: null,
  loading: false,
  error: null,
  uploading: false,
  uploadError: null,
  canceling: false,

  loadStatus: async () => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid) return;

    set({ loading: true, error: null });
    try {
      const status = await sectorumApi.picture.getPlayerPictureStatus(sessionGuid);
      set({ status, loading: false });
    } catch (e: any) {
      set({ loading: false, error: e?.message || 'Failed to load picture status.' });
    }
  },

  uploadPicture: async (file: File) => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid) return { success: false, message: 'Not authenticated.' };

    set({ uploading: true, uploadError: null });
    try {
      const result = await sectorumApi.picture.uploadPicture(file, sessionGuid);
      if (result.success) {
        set({ uploading: false });
        await get().loadStatus();
        return { success: true, message: result.message };
      } else {
        const errorMsg = result.message || 'Upload failed.';
        set({ uploading: false, uploadError: errorMsg });
        return { success: false, message: errorMsg };
      }
    } catch (e: any) {
      const errorMsg = e?.message || 'Upload failed.';
      set({ uploading: false, uploadError: errorMsg });
      return { success: false, message: errorMsg };
    }
  },

  cancelPending: async () => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid) return false;

    set({ canceling: true });
    try {
      const result = await sectorumApi.picture.cancelPendingPicture(sessionGuid);
      set({ canceling: false });
      if (result.success) {
        await get().loadStatus();
        return true;
      }
      return false;
    } catch {
      set({ canceling: false });
      return false;
    }
  },

  reset: () => {
    set({
      status: null,
      loading: false,
      error: null,
      uploading: false,
      uploadError: null,
      canceling: false,
    });
  },
}));
