import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import type { BillingPlan, SubscriptionEntry } from '../models/billing';
import { useSessionStore } from './useSessionStore';
import { isSubscriptionActive } from '../utils/formatBilling';

const POLL_INTERVAL_MS = 3000;
const POLL_MAX_TICKS = 10;

interface BillingState {
  plans: BillingPlan[];
  subscriptions: SubscriptionEntry[];
  isLoadingPlans: boolean;
  isLoadingSubscriptions: boolean;
  isCheckingAccess: boolean;
  isConfirmingSubscription: boolean;
  billingError: string;
  checkoutInProgress: boolean;
  checkoutTimedOut: boolean;
  lastCheckoutPlanKey: string;

  loadBillingPlans: () => Promise<void>;
  loadSubscriptions: () => Promise<void>;
  startCheckout: (planKey: string) => Promise<void>;
  pollSubscriptionActivation: () => void;
  openBillingPortal: () => Promise<string>;
  refreshAccess: () => Promise<void>;
  resetBillingState: () => void;
}

let pollTimer: ReturnType<typeof setTimeout> | null = null;
let subscriptionsRequest = 0;

function clearPollTimer(): void {
  if (pollTimer !== null) {
    clearTimeout(pollTimer);
    pollTimer = null;
  }
}

export const useBillingStore = create<BillingState>((set, get) => ({
  plans: [],
  subscriptions: [],
  isLoadingPlans: false,
  isLoadingSubscriptions: false,
  isCheckingAccess: false,
  isConfirmingSubscription: false,
  billingError: '',
  checkoutInProgress: false,
  checkoutTimedOut: false,
  lastCheckoutPlanKey: '',

  async loadBillingPlans() {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;

    set({ isLoadingPlans: true, billingError: '' });
    try {
      const plans = await sectorumApi.billing.getBillingPlans(sessionGuid);
      set({ plans, isLoadingPlans: false });
    } catch (error) {
      if (isSessionExpiredError(error)) {
        set({ isLoadingPlans: false });
        useSessionStore.getState().handleExpired();
        return;
      }
      set({ isLoadingPlans: false, billingError: 'Could not load billing plans. Please try again.' });
    }
  },

  async loadSubscriptions() {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;

    const requestId = ++subscriptionsRequest;
    const requestedSessionGuid = sessionGuid;

    set({ isLoadingSubscriptions: true });
    try {
      const subscriptions = await sectorumApi.billing.getSubscriptions(sessionGuid);
      if (requestId !== subscriptionsRequest) return;
      if (useSessionStore.getState().sessionGuid !== requestedSessionGuid) {
        set({ isLoadingSubscriptions: false });
        return;
      }
      set({ subscriptions, isLoadingSubscriptions: false, billingError: '' });
    } catch (error) {
      if (requestId !== subscriptionsRequest) return;
      if (useSessionStore.getState().sessionGuid !== requestedSessionGuid) {
        set({ isLoadingSubscriptions: false });
        return;
      }
      if (isSessionExpiredError(error)) {
        set({ isLoadingSubscriptions: false });
        useSessionStore.getState().handleExpired();
        return;
      }
      set({ isLoadingSubscriptions: false, billingError: 'Could not refresh subscription status.' });
    }
  },

  async startCheckout(planKey: string) {
    const { checkoutInProgress } = get();
    if (checkoutInProgress) {
      set({ billingError: 'Another checkout is already in progress. Please wait.' });
      return;
    }

    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;

    const popup = window.open('', '_blank', 'noopener,noreferrer');

    set({ checkoutInProgress: true, checkoutTimedOut: false, lastCheckoutPlanKey: planKey, billingError: '' });
    try {
      const response = await sectorumApi.billing.startCheckout(planKey, sessionGuid);

      if (response === ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS) {
        popup?.close();
        set({ checkoutInProgress: false, billingError: 'ACTIVE_SUBSCRIPTION_EXISTS' });
        return;
      }
      if (response === ProtocolCodes.CHECKOUT_IN_PROGRESS) {
        popup?.close();
        set({ checkoutInProgress: false, billingError: 'Another checkout is already in progress. Please wait.' });
        return;
      }
      if (response === ProtocolCodes.NOSTRIPECUSTOMER) {
        popup?.close();
        set({ checkoutInProgress: false, billingError: 'No billing account found. Please contact support.' });
        return;
      }

      // Response should be a Stripe Checkout URL
      if (response && response.startsWith('http')) {
        if (!popup || popup.closed || typeof popup.closed === 'undefined') {
          set({ checkoutInProgress: false, billingError: 'Popup blocked by browser. Please allow popups.' });
        } else {
          popup.location.href = response;
          // Begin polling for activation
          get().pollSubscriptionActivation();
        }
      } else {
        popup?.close();
        set({ checkoutInProgress: false, billingError: 'Unexpected response from the server.' });
      }
    } catch (error) {
      popup?.close();
      if (isSessionExpiredError(error)) {
        set({ checkoutInProgress: false, isConfirmingSubscription: false });
        useSessionStore.getState().handleExpired();
        return;
      }
      const message = error instanceof SectorumApiError
        ? error.message
        : 'Could not reach the server. Please try again.';
      set({ checkoutInProgress: false, billingError: message });
    }
  },

  pollSubscriptionActivation() {
    const { lastCheckoutPlanKey } = get();
    let ticks = 0;

    clearPollTimer();
    set({ isConfirmingSubscription: true, checkoutTimedOut: false });

    const poll = async () => {
      ticks += 1;
      const { sessionGuid } = useSessionStore.getState();
      if (!sessionGuid) {
        clearPollTimer();
        set({ isConfirmingSubscription: false, checkoutInProgress: false });
        return;
      }

      try {
        if (lastCheckoutPlanKey === 'private_galaxy_basic') {
          // Hosting-only: poll getsubscriptions for private_galaxy_basic entitlement
          const subscriptions = await sectorumApi.billing.getSubscriptions(sessionGuid);
          const hasHosting = subscriptions.some(
            sub => sub.entitlementKeys.includes('private_galaxy_basic') && isSubscriptionActive(sub)
          );

          if (hasHosting) {
            clearPollTimer();
            set({
              subscriptions,
              isConfirmingSubscription: false,
              checkoutInProgress: false,
              checkoutTimedOut: false,
            });
            return;
          }
        } else {
          // SWARM or Bundle: poll getswarmaccessstatus
          const accessStatus = await sectorumApi.billing.getSwarmAccessStatus(sessionGuid);
          if (accessStatus.authorized) {
            clearPollTimer();
            set({
              isConfirmingSubscription: false,
              checkoutInProgress: false,
              checkoutTimedOut: false,
            });
            useSessionStore.getState().promoteToAuthorized();
            return;
          }
        }
      } catch (error) {
        if (isSessionExpiredError(error)) {
          clearPollTimer();
          set({ isConfirmingSubscription: false, checkoutInProgress: false });
          useSessionStore.getState().handleExpired();
          return;
        }
        // Transient errors during polling are expected — continue
      }

      if (ticks >= POLL_MAX_TICKS) {
        clearPollTimer();
        set({ isConfirmingSubscription: false, checkoutInProgress: false, checkoutTimedOut: true });
        return;
      }

      pollTimer = setTimeout(poll, POLL_INTERVAL_MS);
    };

    pollTimer = setTimeout(poll, POLL_INTERVAL_MS);
  },

  async openBillingPortal(): Promise<string> {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return '';

    const popup = window.open('', '_blank', 'noopener,noreferrer');

    try {
      const response = await sectorumApi.billing.openBillingPortal(sessionGuid);
      if (response === ProtocolCodes.NOSTRIPECUSTOMER) {
        popup?.close();
        return 'NOSTRIPECUSTOMER';
      }
      if (response && response.startsWith('http')) {
        if (popup && !popup.closed && typeof popup.closed !== 'undefined') {
          popup.location.href = response;
        }
        return 'OK';
      }
      popup?.close();
      return '';
    } catch (error) {
      popup?.close();
      if (isSessionExpiredError(error)) {
        useSessionStore.getState().handleExpired();
      }
      return '';
    }
  },

  async refreshAccess() {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;

    set({ isCheckingAccess: true, billingError: '' });
    try {
      const { lastCheckoutPlanKey } = get();

      if (lastCheckoutPlanKey === 'private_galaxy_basic') {
        // Refresh hosting entitlement
        const subscriptions = await sectorumApi.billing.getSubscriptions(sessionGuid);
        const hasHosting = subscriptions.some(
          sub => sub.entitlementKeys.includes('private_galaxy_basic') && isSubscriptionActive(sub)
        );
        set({
          subscriptions,
          isCheckingAccess: false,
          checkoutInProgress: false,
          checkoutTimedOut: !hasHosting,
        });
      } else {
        // Refresh SWARM access
        const accessStatus = await sectorumApi.billing.getSwarmAccessStatus(sessionGuid);
        set({ isCheckingAccess: false });
        if (accessStatus.authorized) {
          set({ checkoutTimedOut: false, checkoutInProgress: false });
          useSessionStore.getState().promoteToAuthorized();
        } else {
          set({ checkoutTimedOut: true });
        }
      }
    } catch (error) {
      if (isSessionExpiredError(error)) {
        set({ isCheckingAccess: false });
        useSessionStore.getState().handleExpired();
        return;
      }
      set({ isCheckingAccess: false, billingError: 'Could not check access status. Please try again.' });
    }
  },

  resetBillingState() {
    clearPollTimer();
    subscriptionsRequest += 1;
    set({
      plans: [],
      subscriptions: [],
      isLoadingPlans: false,
      isLoadingSubscriptions: false,
      isCheckingAccess: false,
      isConfirmingSubscription: false,
      billingError: '',
      checkoutInProgress: false,
      checkoutTimedOut: false,
      lastCheckoutPlanKey: '',
    });
  },
}));

function isSessionExpiredError(error: unknown): boolean {
  return error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED;
}
