import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import type { UserBillingStatus, HostedGalaxyStatus } from '../models/billing';
import { formatPlanPrice } from '../models/billing';
import { openExternalUrl } from '../platform/desktopLinks';

// ---------------------------------------------------------------------------
// Constants
// ---------------------------------------------------------------------------

/** Checkout poll: 3 seconds per tick, 10 ticks = 30 seconds (matches Flutter). */
const CHECKOUT_POLL_INTERVAL_MS = 3_000;
const CHECKOUT_POLL_MAX_TICKS = 10;

/** Generation poll: 2 seconds per tick, 150 ticks = 5 minutes (matches Flutter). */
const GENERATION_POLL_INTERVAL_MS = 2_000;
const GENERATION_POLL_MAX_TICKS = 150;

/** After 90 ticks (3 minutes) of generation, allow closing the modal. */
export const GENERATION_CLOSE_THRESHOLD = 90;



// ---------------------------------------------------------------------------
// Module-scoped timer refs (not stored in Zustand to avoid re-render churn)
// ---------------------------------------------------------------------------
let checkoutPollTimer: ReturnType<typeof setInterval> | null = null;
let generationPollTimer: ReturnType<typeof setInterval> | null = null;

/** Stale-async guard.  Incremented on each poll start; callbacks ignore mismatches. */
let checkoutGeneration = 0;
let generationGeneration = 0;

function clearCheckoutPoll() {
  if (checkoutPollTimer !== null) {
    clearInterval(checkoutPollTimer);
    checkoutPollTimer = null;
  }
}

function clearGenerationPoll() {
  if (generationPollTimer !== null) {
    clearInterval(generationPollTimer);
    generationPollTimer = null;
  }
}

// ---------------------------------------------------------------------------
// Store
// ---------------------------------------------------------------------------

export interface HostingState {
  billingStatus: UserBillingStatus | null;
  hostedGalaxy: HostedGalaxyStatus | null;
  hostingPlanPrice: string;
  loading: boolean;
  error: string;
  isConfirmingPayment: boolean;
  checkoutTimedOut: boolean;
  isCreatingGalaxy: boolean;
  generationStatus: string;
  generationTicks: number;

  // Actions
  loadHostingStatus: () => Promise<void>;
  loadBillingPlans: () => Promise<void>;
  startPrivateHostingCheckout: () => Promise<void>;
  refreshAfterCheckoutTimeout: () => Promise<void>;
  openBillingPortal: () => Promise<void>;
  createPrivateGalaxy: (name: string, password: string, preset: string) => Promise<boolean>;
  refreshHostedGalaxy: () => Promise<void>;
  updatePassword: (galaxyId: number, password: string) => Promise<boolean>;
  deleteHostedGalaxy: (galaxyId: number) => Promise<boolean>;
  clearGenerationState: () => void;
  reset: () => void;
}

/**
 * Late-bound accessor for the session GUID.
 * `stores.ts` calls `setSessionAccessor` at import time to break the
 * circular import between `useHostingStore` and `useSessionStore`.
 */
let sessionAccessor: (() => string) | null = null;
let sessionExpiredHandler: (() => void) | null = null;

export function setSessionAccessor(fn: () => string, onSessionExpired?: () => void) {
  sessionAccessor = fn;
  if (onSessionExpired) sessionExpiredHandler = onSessionExpired;
}

function getSessionGuid(): string {
  return sessionAccessor?.() ?? '';
}

const initialState = {
  billingStatus: null as UserBillingStatus | null,
  hostedGalaxy: null as HostedGalaxyStatus | null,
  hostingPlanPrice: '',
  loading: false,
  error: '',
  isConfirmingPayment: false,
  checkoutTimedOut: false,
  isCreatingGalaxy: false,
  generationStatus: '',
  generationTicks: 0,
};

export const useHostingStore = create<HostingState>((set, get) => ({
  ...initialState,

  // ---------------------------------------------------
  // Load billing + hosted galaxy status
  // ---------------------------------------------------
  async loadHostingStatus() {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;

    set({ loading: true, error: '' });
    try {
      const [billing, galaxy] = await Promise.all([
        sectorumApi.billing.getUserBillingStatus(sessionGuid),
        sectorumApi.billing.getPrivateGalaxyStatus(sessionGuid),
      ]);
      set({ billingStatus: billing, hostedGalaxy: galaxy, loading: false });

      // Load server-provided price if not already loaded
      if (!get().hostingPlanPrice) {
        void get().loadBillingPlans();
      }
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return;
      }
      set({ loading: false, error: errorMessage(error) });
    }
  },

  async loadBillingPlans() {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;

    try {
      const plans = await sectorumApi.billing.getBillingPlans(sessionGuid);
      const hosting = plans.find(p => p.planKey === 'private_galaxy_basic');
      set({
        hostingPlanPrice: hosting && hosting.available
          ? formatPlanPrice(hosting.amount, hosting.currency, hosting.interval).toUpperCase()
          : '',
      });
    } catch {
      // Non-critical — panel still works without price display
    }
  },

  // ---------------------------------------------------
  // Stripe Checkout
  // ---------------------------------------------------
  async startPrivateHostingCheckout() {
    if (get().loading || get().isConfirmingPayment) return;

    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;

    set({ loading: true, error: '', isConfirmingPayment: false, checkoutTimedOut: false });
    try {
      const url = await sectorumApi.billing.startCheckout('private_galaxy_basic', sessionGuid);

      if (url === ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS) {
        set({ loading: false, error: 'You already have an active Sectorum subscription. Use Billing Portal to manage your plan.' });
        return;
      }
      if (url === ProtocolCodes.CHECKOUT_IN_PROGRESS) {
        set({ loading: false, error: 'Another checkout is already in progress. Please wait.' });
        return;
      }
      if (!url.startsWith('http')) {
        set({ loading: false, error: 'Unable to start checkout. Please try again.' });
        return;
      }

      // Open Stripe Checkout
      const opened = await openExternalUrl(url);
      if (!opened) {
        set({ loading: false, error: 'Unable to open checkout in your browser.' });
        return;
      }

      // Start polling
      set({ loading: false, isConfirmingPayment: true, checkoutTimedOut: false });
      clearCheckoutPoll();

      const gen = ++checkoutGeneration;
      let ticks = 0;

      checkoutPollTimer = setInterval(async () => {
        if (gen !== checkoutGeneration) return;
        ticks++;

        try {
          const status = await sectorumApi.billing.getUserBillingStatus(sessionGuid);
          if (gen !== checkoutGeneration) return;

          if (status.hasPrivateGalaxyBasic) {
            clearCheckoutPoll();
            try {
              const galaxy = await sectorumApi.billing.getPrivateGalaxyStatus(sessionGuid);
              if (gen !== checkoutGeneration) return;
              set({ isConfirmingPayment: false, checkoutTimedOut: false, billingStatus: status, hostedGalaxy: galaxy });
            } catch (error) {
              if (gen !== checkoutGeneration) return;
              if (isSessionExpiredError(error)) {
                sessionExpiredHandler?.();
                return;
              }
              set({ isConfirmingPayment: false, checkoutTimedOut: false, billingStatus: status });
            }
            return;
          }
        } catch (error) {
          if (gen !== checkoutGeneration) return;
          if (isSessionExpiredError(error)) {
            clearCheckoutPoll();
            sessionExpiredHandler?.();
            return;
          }
          // Continue polling on transient errors
        }

        if (ticks >= CHECKOUT_POLL_MAX_TICKS) {
          if (gen !== checkoutGeneration) return;
          clearCheckoutPoll();
          set({ isConfirmingPayment: false, checkoutTimedOut: true });
        }
      }, CHECKOUT_POLL_INTERVAL_MS);
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return;
      }
      set({ loading: false, error: errorMessage(error) });
    }
  },

  // ---------------------------------------------------
  // Manual refresh after checkout timeout
  // ---------------------------------------------------
  async refreshAfterCheckoutTimeout() {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;

    set({ loading: true, error: '', checkoutTimedOut: false });
    try {
      const billing = await sectorumApi.billing.getUserBillingStatus(sessionGuid);
      const galaxy = await sectorumApi.billing.getPrivateGalaxyStatus(sessionGuid);
      set({ billingStatus: billing, hostedGalaxy: galaxy, loading: false });
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return;
      }
      set({ loading: false, error: errorMessage(error) });
    }
  },

  // ---------------------------------------------------
  // Billing Portal
  // ---------------------------------------------------
  async openBillingPortal() {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;

    set({ loading: true, error: '' });
    try {
      const url = await sectorumApi.billing.openBillingPortal(sessionGuid);

      if (url === ProtocolCodes.NO_STRIPE_CUSTOMER) {
        set({ loading: false, error: 'Your subscription was gifted and cannot be managed through Stripe.' });
        return;
      }
      if (url.startsWith('http')) {
        const opened = await openExternalUrl(url);
        if (!opened) {
          set({ loading: false, error: 'Unable to open Billing Portal in your browser.' });
          return;
        }
      } else {
        set({ loading: false, error: 'Unable to open Billing Portal. Please try again.' });
        return;
      }
      set({ loading: false });
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return;
      }
      set({ loading: false, error: errorMessage(error) });
    }
  },

  // ---------------------------------------------------
  // Create private galaxy + generation polling
  // ---------------------------------------------------
  async createPrivateGalaxy(name, password, preset) {
    if (get().isCreatingGalaxy) return false;

    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return false;

    set({ isCreatingGalaxy: true, error: '', generationStatus: '', generationTicks: 0 });
    try {
      const result = await sectorumApi.billing.createPrivateGalaxy(name, password, preset, sessionGuid);

      if (result !== ProtocolCodes.SUCCESS && result !== '1') {
        set({ isCreatingGalaxy: false, error: `Failed to initialize galaxy: ${result}` });
        return false;
      }

      // Start generation polling
      set({ generationStatus: 'building' });
      clearGenerationPoll();

      const gen = ++generationGeneration;
      let ticks = 0;

      generationPollTimer = setInterval(async () => {
        if (gen !== generationGeneration) return;
        ticks++;
        set({ generationTicks: ticks });

        if (ticks >= GENERATION_POLL_MAX_TICKS) {
          if (gen !== generationGeneration) return;
          clearGenerationPoll();
          set({ generationStatus: 'timed_out', isCreatingGalaxy: false });
          void sectorumApi.billing.getPrivateGalaxyStatus(sessionGuid)
            .then((status) => {
              if (gen !== generationGeneration || !status) return;

              if (
                status.privateHostedStatus === 'active'
                || status.privateHostedStatus === 'build_failed'
                || status.privateHostedStatus === 'building'
              ) {
                set({
                  hostedGalaxy: status,
                  generationStatus: status.privateHostedStatus,
                  isCreatingGalaxy: false,
                });
                return;
              }

              set({ hostedGalaxy: status });
            })
            .catch((error) => {
              if (isSessionExpiredError(error)) sessionExpiredHandler?.();
            });
          return;
        }

        try {
          const status = await sectorumApi.billing.getPrivateGalaxyStatus(sessionGuid);
          if (gen !== generationGeneration) return;

          if (!status) return; // Still being created, no status yet

          const hosted = status.privateHostedStatus;

          if (hosted === 'active') {
            clearGenerationPoll();
            set({ hostedGalaxy: status, generationStatus: 'active', isCreatingGalaxy: false });
            return;
          }

          if (hosted === 'build_failed') {
            clearGenerationPoll();
            set({ hostedGalaxy: status, generationStatus: 'build_failed', isCreatingGalaxy: false });
            return;
          }

          // Still building
          set({ generationStatus: hosted || 'building' });
        } catch (error) {
          if (gen !== generationGeneration) return;
          if (isSessionExpiredError(error)) {
            clearGenerationPoll();
            sessionExpiredHandler?.();
            return;
          }
          // Continue polling on transient errors
        }
      }, GENERATION_POLL_INTERVAL_MS);

      return true;
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return false;
      }
      set({ isCreatingGalaxy: false, error: errorMessage(error) });
      return false;
    }
  },

  // ---------------------------------------------------
  // Refresh hosted galaxy status (single fetch)
  // ---------------------------------------------------
  async refreshHostedGalaxy() {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return;

    try {
      const galaxy = await sectorumApi.billing.getPrivateGalaxyStatus(sessionGuid);
      set({ hostedGalaxy: galaxy });
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return;
      }
      set({ error: errorMessage(error) });
    }
  },

  // ---------------------------------------------------
  // Update galaxy password
  // ---------------------------------------------------
  async updatePassword(galaxyId, password) {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return false;

    set({ error: '' });
    try {
      const result = await sectorumApi.billing.updatePrivateGalaxyPassword(galaxyId, password, sessionGuid);
      if (result === ProtocolCodes.SUCCESS || result === '1') {
        return true;
      }
      if (result === ProtocolCodes.GALAXY_LOCKED_FOR_BILLING) {
        set({ error: 'This hosted galaxy is currently unavailable because its hosting subscription is inactive.' });
        return false;
      }
      set({ error: 'Unable to change password. Please try again.' });
      return false;
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return false;
      }
      set({ error: errorMessage(error) });
      return false;
    }
  },

  // ---------------------------------------------------
  // Delete hosted galaxy
  // ---------------------------------------------------
  async deleteHostedGalaxy(galaxyId) {
    const sessionGuid = getSessionGuid();
    if (!sessionGuid) return false;

    set({ error: '' });
    try {
      const result = await sectorumApi.billing.deleteHostedGalaxy(galaxyId, sessionGuid);
      if (result === ProtocolCodes.SUCCESS || result === '1') {
        clearGenerationPoll();
        generationGeneration++;
        set({
          hostedGalaxy: null,
          isCreatingGalaxy: false,
          generationStatus: '',
          generationTicks: 0,
        });
        return true;
      }
      set({ error: 'Unable to delete galaxy. Please try again.' });
      return false;
    } catch (error) {
      if (isSessionExpiredError(error)) {
        sessionExpiredHandler?.();
        return false;
      }
      set({ error: errorMessage(error) });
      return false;
    }
  },

  // Clear a completed/failed generation so the create modal can be reused.
  clearGenerationState() {
    clearGenerationPoll();
    generationGeneration++;
    set({ isCreatingGalaxy: false, generationStatus: '', generationTicks: 0 });
  },

  // ---------------------------------------------------
  // Reset
  // ---------------------------------------------------
  reset() {
    clearCheckoutPoll();
    clearGenerationPoll();
    checkoutGeneration++;
    generationGeneration++;
    set(initialState);
  },
}));

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

function errorMessage(error: unknown): string {
  if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
    return 'Your session expired. Please log in again.';
  }
  if (error instanceof Error) return error.message;
  return 'Unable to reach server. Please try again.';
}

function isSessionExpiredError(error: unknown): boolean {
  return error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED;
}
