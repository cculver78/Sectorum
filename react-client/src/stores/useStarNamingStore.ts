import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import type { NamedStar } from '../api/starNamingApi';
import { openExternalUrl } from '../platform/desktopLinks';
import { usePlayerStore, useSessionStore } from '../state/stores';

const CHECKOUT_POLL_INTERVAL_MS = 3_000;
const CHECKOUT_POLL_MAX_TICKS = 15;

let checkoutPollTimer: ReturnType<typeof setInterval> | null = null;
let checkoutGeneration = 0;
let statusGeneration = 0;
let checkoutGalaxyId: number | null = null;

function clearCheckoutPoll() {
  if (checkoutPollTimer !== null) {
    clearInterval(checkoutPollTimer);
    checkoutPollTimer = null;
  }
}

interface StarNamingState {
  creditsAvailable: number;
  activeNamedStars: NamedStar[];
  statusGalaxyId: number | null;
  namingModeActive: boolean;
  
  isLoading: boolean;
  isConfirmingPayment: boolean;
  checkoutTimedOut: boolean;
  error: string;

  fetchStatus: (galaxyId: number) => Promise<void>;
  nameAStar: (galaxyId: number, decorativeStarId: number, customName: string) => Promise<boolean>;
  startCheckout: (galaxyId: number, quantity: number) => Promise<void>;
  resetCheckoutState: () => void;
  setNamingModeActive: (active: boolean) => void;
  reset: () => void;
  clearError: () => void;
}

function getSessionGuid() {
  return useSessionStore.getState().sessionGuid;
}

export const useStarNamingStore = create<StarNamingState>((set, get) => ({
  creditsAvailable: 0,
  activeNamedStars: [],
  statusGalaxyId: null,
  namingModeActive: false,

  isLoading: false,
  isConfirmingPayment: false,
  checkoutTimedOut: false,
  error: '',

  fetchStatus: async (galaxyId: number) => {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;
    if (get().isConfirmingPayment && checkoutGalaxyId !== galaxyId) {
      get().resetCheckoutState();
    }
    const generation = ++statusGeneration;

    const galaxyChanged = get().statusGalaxyId !== galaxyId;
    set({
      ...(galaxyChanged ? { creditsAvailable: 0, activeNamedStars: [], namingModeActive: false } : {}),
      statusGalaxyId: galaxyId,
      isLoading: true,
      error: '',
    });
    try {
      const status = await sectorumApi.starNaming.getStatus(galaxyId, sessionGuid);
      if (generation !== statusGeneration || getSessionGuid() !== sessionGuid) return;
      set({
        creditsAvailable: status.creditsAvailable,
        activeNamedStars: status.activeNamedStars,
        isLoading: false,
      });
    } catch (err) {
      if (generation !== statusGeneration || getSessionGuid() !== sessionGuid) return;
      set({
        error: err instanceof Error ? err.message : 'Failed to fetch status',
        isLoading: false,
      });
    }
  },

  nameAStar: async (galaxyId: number, decorativeStarId: number, customName: string) => {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return false;

    set({ isLoading: true, error: '' });
    try {
      await sectorumApi.starNaming.nameAStar(galaxyId, decorativeStarId, customName, sessionGuid);
      if (getSessionGuid() !== sessionGuid) return false;
      if (usePlayerStore.getState().player?.galaxyID !== galaxyId) {
        set({ isLoading: false });
        return true;
      }
      await get().fetchStatus(galaxyId);
      set({ namingModeActive: false });
      return true;
    } catch (err) {
      if (getSessionGuid() !== sessionGuid) return false;
      set({
        error: err instanceof Error ? err.message : 'Failed to name star',
        isLoading: false,
      });
      return false;
    }
  },

  startCheckout: async (galaxyId: number, quantity: number) => {
    if (get().isLoading || get().isConfirmingPayment) return;

    if (quantity !== 1 && quantity !== 5) {
      set({ error: 'Choose a supported credit pack.', isLoading: false });
      return;
    }

    const sessionGuid = getSessionGuid();
    const playerId = usePlayerStore.getState().player?.playerID;
    if (!sessionGuid || !playerId) {
      set({ error: 'Join this galaxy before buying star naming credits.' });
      return;
    }

    set({ isLoading: true, error: '', isConfirmingPayment: false, checkoutTimedOut: false });
    try {
      const planKey = quantity === 1 ? 'star_naming_1' : 'star_naming_5';
      const url = await sectorumApi.billing.startCheckout(planKey, sessionGuid, galaxyId, playerId);
      if (getSessionGuid() !== sessionGuid) return;

      if (url === ProtocolCodes.CHECKOUT_IN_PROGRESS) {
        set({ isLoading: false, error: 'Another checkout is already in progress. Please wait.' });
        return;
      }
      if (!url.startsWith('http')) {
        set({ isLoading: false, error: 'Unable to start checkout. Please try again.' });
        return;
      }

      const opened = await openExternalUrl(url);
      if (getSessionGuid() !== sessionGuid) return;
      if (!opened) {
        set({ isLoading: false, error: 'Unable to open checkout in your browser.' });
        return;
      }

      set({ isLoading: false, isConfirmingPayment: true, checkoutTimedOut: false });
      clearCheckoutPoll();

      const gen = ++checkoutGeneration;
      checkoutGalaxyId = galaxyId;
      let ticks = 0;
      const initialCredits = get().creditsAvailable;

      checkoutPollTimer = setInterval(async () => {
        if (gen !== checkoutGeneration) return;
        ticks++;

        try {
          const status = await sectorumApi.starNaming.getStatus(galaxyId, sessionGuid);
          if (gen !== checkoutGeneration || getSessionGuid() !== sessionGuid) return;
          if (status.creditsAvailable > initialCredits) {
            clearCheckoutPoll();
            set({
              isConfirmingPayment: false,
              creditsAvailable: status.creditsAvailable,
              activeNamedStars: status.activeNamedStars,
            });
            return;
          }
        } catch {
          // Ignore polling errors
        }

        if (gen !== checkoutGeneration || getSessionGuid() !== sessionGuid) return;

        if (ticks >= CHECKOUT_POLL_MAX_TICKS) {
          clearCheckoutPoll();
          set({ isConfirmingPayment: false, checkoutTimedOut: true });
        }
      }, CHECKOUT_POLL_INTERVAL_MS);

    } catch (err) {
      if (getSessionGuid() !== sessionGuid) return;
      set({
        error: err instanceof SectorumApiError ? err.message : 'Checkout failed.',
        isLoading: false,
      });
    }
  },

  resetCheckoutState: () => {
    clearCheckoutPoll();
    checkoutGeneration++;
    checkoutGalaxyId = null;
    set({ isConfirmingPayment: false, checkoutTimedOut: false });
  },

  setNamingModeActive: (active) => set({ namingModeActive: active }),

  reset: () => {
    clearCheckoutPoll();
    checkoutGeneration++;
    statusGeneration++;
    checkoutGalaxyId = null;
    set({
      creditsAvailable: 0,
      activeNamedStars: [],
      statusGalaxyId: null,
      namingModeActive: false,
      isLoading: false,
      isConfirmingPayment: false,
      checkoutTimedOut: false,
      error: '',
    });
  },

  clearError: () => set({ error: '' }),
}));

let observedSessionGuid = useSessionStore.getState().sessionGuid;
useSessionStore.subscribe((state) => {
  if (state.sessionGuid !== observedSessionGuid) {
    observedSessionGuid = state.sessionGuid;
    useStarNamingStore.getState().reset();
  }
});
