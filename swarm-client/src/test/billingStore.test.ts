import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { useBillingStore } from '../state/useBillingStore';
import { useSessionStore } from '../state/useSessionStore';
import { sectorumApi } from '../api/client';
import type { BillingPlan, SubscriptionEntry } from '../models/billing';

vi.mock('../api/client', () => ({
  sectorumApi: {
    billing: {
      getBillingPlans: vi.fn(),
      getSwarmAccessStatus: vi.fn(),
      startCheckout: vi.fn(),
      getSubscriptions: vi.fn(),
      openBillingPortal: vi.fn(),
    },
    resumeSession: vi.fn(),
    login: vi.fn(),
    attemptGoogleLogin: vi.fn(),
    playerLaunchedGalaxy: vi.fn(),
    playerLeftGalaxy: vi.fn(),
  },
  SectorumApiError: class SectorumApiError extends Error {
    code?: string;
    constructor(message: string, code?: string) {
      super(message);
      this.code = code;
    }
  },
}));

vi.mock('../storage', () => ({
  loadSwarmSession: vi.fn(),
  saveSwarmSession: vi.fn(),
  clearSwarmSession: vi.fn(),
  loadSwarmGalaxy: vi.fn(),
  saveSwarmGalaxy: vi.fn(),
  clearSwarmGalaxy: vi.fn(),
}));

function mockPlans(): BillingPlan[] {
  return [
    { planKey: 'private_galaxy_basic', displayName: 'Hosting', amount: 500, currency: 'usd', interval: 'month', entitlementKeys: ['private_galaxy_basic'], available: true },
    { planKey: 'swarm_access', displayName: 'SWARM', amount: 500, currency: 'usd', interval: 'month', entitlementKeys: ['command_interface'], available: true },
    { planKey: 'sectorum_bundle', displayName: 'Bundle', amount: 800, currency: 'usd', interval: 'month', entitlementKeys: ['private_galaxy_basic', 'command_interface'], available: true },
  ];
}

function activeSub(planKey: string, entitlementKeys: string[]): SubscriptionEntry {
  return { planKey, entitlementKeys, status: 'active', providerStatus: 'active', currentPeriodEnd: '2030-01-01', stripeManaged: true };
}

describe('useBillingStore', () => {
  beforeEach(() => {
    vi.stubGlobal('open', vi.fn(() => ({ closed: false, location: { href: '' }, close: vi.fn() })));
    useBillingStore.getState().resetBillingState();
    useSessionStore.setState({ sessionGuid: 'test-guid', user: { userID: 1, loginID: 'pilot', sessionGUID: 'test-guid', isAdmin: false, premiumMember: false, email: '', emailVerified: true, galaxies: [] }, status: 'unauthorized' });
    vi.clearAllMocks();
    vi.useFakeTimers();
  });

  afterEach(() => {
    useBillingStore.getState().resetBillingState();
    vi.useRealTimers();
  });

  it('loads plans successfully', async () => {
    vi.mocked(sectorumApi.billing.getBillingPlans).mockResolvedValue(mockPlans());
    await useBillingStore.getState().loadBillingPlans();
    expect(useBillingStore.getState().plans).toHaveLength(3);
    expect(useBillingStore.getState().isLoadingPlans).toBe(false);
  });

  it('handles unavailable plan gracefully', async () => {
    const plans = mockPlans();
    plans[1].available = false; // SWARM unavailable
    vi.mocked(sectorumApi.billing.getBillingPlans).mockResolvedValue(plans);
    await useBillingStore.getState().loadBillingPlans();
    const swarm = useBillingStore.getState().plans.find(p => p.planKey === 'swarm_access');
    expect(swarm?.available).toBe(false);
  });

  it('exposes subscription refresh failures instead of silently clearing status', async () => {
    vi.mocked(sectorumApi.billing.getSubscriptions).mockRejectedValue(new Error('temporary outage'));

    await useBillingStore.getState().loadSubscriptions();

    expect(useBillingStore.getState().isLoadingSubscriptions).toBe(false);
    expect(useBillingStore.getState().billingError).toBe('Could not refresh subscription status.');
  });

  it('prevents duplicate checkout', async () => {
    useBillingStore.setState({ checkoutInProgress: true });
    await useBillingStore.getState().startCheckout('swarm_access');
    expect(useBillingStore.getState().billingError).toContain('already in progress');
  });

  it('handles ACTIVE_SUBSCRIPTION_EXISTS', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('ACTIVE_SUBSCRIPTION_EXISTS');
    await useBillingStore.getState().startCheckout('swarm_access');
    expect(useBillingStore.getState().billingError).toBe('ACTIVE_SUBSCRIPTION_EXISTS');
    expect(useBillingStore.getState().checkoutInProgress).toBe(false);
  });

  it('handles NOSTRIPECUSTOMER on billing portal', async () => {
    vi.mocked(sectorumApi.billing.openBillingPortal).mockResolvedValue('NOSTRIPECUSTOMER');
    const result = await useBillingStore.getState().openBillingPortal();
    expect(result).toBe('NOSTRIPECUSTOMER');
  });

  // ── Hosting checkout polling tests ──────────────────────────────────

  it('hosting checkout polls getsubscriptions (not getswarmaccessstatus)', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    // No hosting entitlement yet
    vi.mocked(sectorumApi.billing.getSubscriptions).mockResolvedValue([]);

    await useBillingStore.getState().startCheckout('private_galaxy_basic');

    // Advance first poll tick
    await vi.advanceTimersByTimeAsync(3000);

    expect(sectorumApi.billing.getSubscriptions).toHaveBeenCalled();
    expect(sectorumApi.billing.getSwarmAccessStatus).not.toHaveBeenCalled();
    expect(useBillingStore.getState().isConfirmingSubscription).toBe(true);
  });

  it('hosting checkout: entitlement not yet present = still confirming', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    vi.mocked(sectorumApi.billing.getSubscriptions).mockResolvedValue([]);

    await useBillingStore.getState().startCheckout('private_galaxy_basic');
    await vi.advanceTimersByTimeAsync(3000); // tick 1

    expect(useBillingStore.getState().isConfirmingSubscription).toBe(true);
    expect(useBillingStore.getState().checkoutTimedOut).toBe(false);
  });

  it('hosting checkout: entitlement appears = activated message', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    // First poll: no entitlement; second poll: has entitlement
    vi.mocked(sectorumApi.billing.getSubscriptions)
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce([activeSub('private_galaxy_basic', ['private_galaxy_basic'])]);

    await useBillingStore.getState().startCheckout('private_galaxy_basic');
    await vi.advanceTimersByTimeAsync(3000); // tick 1 — not yet
    await vi.advanceTimersByTimeAsync(3000); // tick 2 — activated

    expect(useBillingStore.getState().isConfirmingSubscription).toBe(false);
    expect(useBillingStore.getState().checkoutInProgress).toBe(false);
    expect(useBillingStore.getState().checkoutTimedOut).toBe(false);
    expect(useBillingStore.getState().subscriptions).toHaveLength(1);
  });

  it('hosting checkout: confirmation times out = Refresh Status', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    vi.mocked(sectorumApi.billing.getSubscriptions).mockResolvedValue([]); // never activates

    await useBillingStore.getState().startCheckout('private_galaxy_basic');

    // Advance through all 10 ticks
    for (let i = 0; i < 10; i++) {
      await vi.advanceTimersByTimeAsync(3000);
    }

    expect(useBillingStore.getState().isConfirmingSubscription).toBe(false);
    expect(useBillingStore.getState().checkoutInProgress).toBe(false);
    expect(useBillingStore.getState().checkoutTimedOut).toBe(true);
  });

  it('hosting checkout: manual refresh clears the checkout lock after activation', async () => {
    useBillingStore.setState({
      checkoutInProgress: true,
      checkoutTimedOut: true,
      lastCheckoutPlanKey: 'private_galaxy_basic',
    });
    vi.mocked(sectorumApi.billing.getSubscriptions).mockResolvedValue([
      activeSub('private_galaxy_basic', ['private_galaxy_basic']),
    ]);

    await useBillingStore.getState().refreshAccess();

    expect(useBillingStore.getState().checkoutInProgress).toBe(false);
    expect(useBillingStore.getState().checkoutTimedOut).toBe(false);
  });

  it('hosting checkout abandoned: never falsely reports activation', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    vi.mocked(sectorumApi.billing.getSubscriptions).mockResolvedValue([]); // no checkout completed

    await useBillingStore.getState().startCheckout('private_galaxy_basic');

    // Simulate user waiting through full timeout
    for (let i = 0; i < 10; i++) {
      await vi.advanceTimersByTimeAsync(3000);
    }

    // Verify no false activation
    expect(useBillingStore.getState().subscriptions).toHaveLength(0);
    expect(useBillingStore.getState().checkoutTimedOut).toBe(true);
  });

  // ── SWARM/Bundle checkout polling tests ────────────────────────────

  it('SWARM checkout polls getswarmaccessstatus', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    vi.mocked(sectorumApi.billing.getSwarmAccessStatus).mockResolvedValue({ authorized: false, isAdmin: false });

    await useBillingStore.getState().startCheckout('swarm_access');
    await vi.advanceTimersByTimeAsync(3000);

    expect(sectorumApi.billing.getSwarmAccessStatus).toHaveBeenCalled();
    expect(sectorumApi.billing.getSubscriptions).not.toHaveBeenCalled();
  });

  it('bundle checkout activates via getswarmaccessstatus', async () => {
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test');
    vi.mocked(sectorumApi.billing.getSwarmAccessStatus)
      .mockResolvedValueOnce({ authorized: false, isAdmin: false })
      .mockResolvedValueOnce({ authorized: true, isAdmin: false });

    await useBillingStore.getState().startCheckout('sectorum_bundle');
    await vi.advanceTimersByTimeAsync(3000); // tick 1 — not yet
    await vi.advanceTimersByTimeAsync(3000); // tick 2 — authorized

    expect(useBillingStore.getState().isConfirmingSubscription).toBe(false);
    expect(useBillingStore.getState().checkoutInProgress).toBe(false);
    expect(useSessionStore.getState().status).toBe('authenticated-no-galaxy');
  });

  it('resets billing state cleanly', () => {
    useBillingStore.setState({
      plans: mockPlans(),
      checkoutInProgress: true,
      lastCheckoutPlanKey: 'swarm_access',
    });

    useBillingStore.getState().resetBillingState();

    expect(useBillingStore.getState().plans).toHaveLength(0);
    expect(useBillingStore.getState().checkoutInProgress).toBe(false);
    expect(useBillingStore.getState().lastCheckoutPlanKey).toBe('');
  });
});
