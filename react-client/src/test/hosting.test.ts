import { describe, expect, it, vi, afterEach } from 'vitest';
import { SectorumApi, sectorumApi } from '../api/client';
import {
  parseUserBillingStatus,
  parseHostedGalaxyStatus,
  parseSubscriptionEntry,
  parseSubscriptionsResponse,
} from '../models/billing';

// ---------------------------------------------------------------------------
// Model parser tests
// ---------------------------------------------------------------------------

describe('Billing model parsers', () => {
  describe('parseUserBillingStatus', () => {
    it('parses a valid active status response', () => {
      const raw = {
        hasPrivateGalaxyBasic: true,
        status: 'active',
        currentPeriodEnd: '2026-10-01T00:00:00.000Z',
        hostedPlanKey: 'private_galaxy_basic',
      };
      const result = parseUserBillingStatus(raw);
      expect(result).toEqual({
        hasPrivateGalaxyBasic: true,
        status: 'active',
        currentPeriodEnd: '2026-10-01T00:00:00.000Z',
        hostedPlanKey: 'private_galaxy_basic',
      });
    });

    it('defaults missing fields safely', () => {
      const result = parseUserBillingStatus({});
      expect(result.hasPrivateGalaxyBasic).toBe(false);
      expect(result.status).toBe('none');
      expect(result.currentPeriodEnd).toBe('');
      expect(result.hostedPlanKey).toBe('');
    });

    it('treats non-boolean hasPrivateGalaxyBasic as false', () => {
      const result = parseUserBillingStatus({ hasPrivateGalaxyBasic: 'yes' });
      expect(result.hasPrivateGalaxyBasic).toBe(false);
    });
  });

  describe('parseHostedGalaxyStatus', () => {
    it('parses a valid galaxy status', () => {
      const raw = {
        galaxyID: 42,
        galaxyName: 'Test Galaxy',
        privateHostedStatus: 'active',
        lockedForBilling: false,
        readyForJoin: true,
        bigBangComplete: true,
      };
      const result = parseHostedGalaxyStatus(raw);
      expect(result).toEqual(raw);
    });

    it('defaults missing fields', () => {
      const result = parseHostedGalaxyStatus({});
      expect(result.galaxyID).toBe(0);
      expect(result.galaxyName).toBe('');
      expect(result.privateHostedStatus).toBe('');
      expect(result.lockedForBilling).toBe(false);
      expect(result.readyForJoin).toBe(false);
      expect(result.bigBangComplete).toBe(false);
    });
  });

  describe('parseSubscriptionEntry', () => {
    it('parses a bundle subscription with plural entitlementKeys', () => {
      const raw = {
        planKey: 'sectorum_bundle',
        entitlementKeys: ['private_galaxy_basic', 'command_interface'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '2026-10-01T00:00:00.000Z',
        stripeManaged: true,
      };
      const result = parseSubscriptionEntry(raw);
      expect(result.planKey).toBe('sectorum_bundle');
      expect(result.entitlementKeys).toEqual(['private_galaxy_basic', 'command_interface']);
      expect(result.stripeManaged).toBe(true);
    });

    it('handles missing entitlementKeys as empty array', () => {
      const result = parseSubscriptionEntry({ planKey: 'test' });
      expect(result.entitlementKeys).toEqual([]);
    });

    it('filters non-string entries from entitlementKeys', () => {
      const result = parseSubscriptionEntry({
        entitlementKeys: ['valid', 123, null, 'also_valid'],
      });
      expect(result.entitlementKeys).toEqual(['valid', 'also_valid']);
    });
  });

  describe('parseSubscriptionsResponse', () => {
    it('parses a response with multiple subscriptions', () => {
      const raw = {
        subscriptions: [
          {
            planKey: 'private_galaxy_basic',
            entitlementKeys: ['private_galaxy_basic'],
            status: 'active',
            providerStatus: 'active',
            currentPeriodEnd: '',
            stripeManaged: true,
          },
          {
            planKey: 'swarm_access',
            entitlementKeys: ['command_interface'],
            status: 'canceled',
            providerStatus: 'canceled',
            currentPeriodEnd: '',
            stripeManaged: true,
          },
        ],
      };
      const result = parseSubscriptionsResponse(raw);
      expect(result.subscriptions).toHaveLength(2);
      expect(result.subscriptions[0].planKey).toBe('private_galaxy_basic');
      expect(result.subscriptions[1].planKey).toBe('swarm_access');
    });

    it('returns empty array when subscriptions is missing', () => {
      const result = parseSubscriptionsResponse({});
      expect(result.subscriptions).toEqual([]);
    });
  });
});

// ---------------------------------------------------------------------------
// BillingApi transport tests
// ---------------------------------------------------------------------------

describe('BillingApi', () => {
  function createApi(fetchMock: ReturnType<typeof vi.fn>) {
    return new SectorumApi('/api/', fetchMock as unknown as typeof fetch);
  }

  function mockResponse(body: string) {
    return new Response(JSON.stringify(body), { status: 200 });
  }

  function mockJsonResponse(body: object) {
    return new Response(JSON.stringify(JSON.stringify(body)), { status: 200 });
  }

  it('startCheckout sends the planKey and returns the checkout URL', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('https://checkout.stripe.com/session/123'));
    const api = createApi(fetchMock);
    const url = await api.billing.startCheckout('private_galaxy_basic', 'guid');
    expect(url).toBe('https://checkout.stripe.com/session/123');
  });

  it('startCheckout returns ACTIVE_SUBSCRIPTION_EXISTS', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('ACTIVE_SUBSCRIPTION_EXISTS'));
    const api = createApi(fetchMock);
    const result = await api.billing.startCheckout('private_galaxy_basic', 'guid');
    expect(result).toBe('ACTIVE_SUBSCRIPTION_EXISTS');
  });

  it('startCheckout returns CHECKOUT_IN_PROGRESS', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('CHECKOUT_IN_PROGRESS'));
    const api = createApi(fetchMock);
    const result = await api.billing.startCheckout('private_galaxy_basic', 'guid');
    expect(result).toBe('CHECKOUT_IN_PROGRESS');
  });

  it('openBillingPortal returns a portal URL', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('https://billing.stripe.com/session/456'));
    const api = createApi(fetchMock);
    const url = await api.billing.openBillingPortal('guid');
    expect(url).toBe('https://billing.stripe.com/session/456');
  });

  it('openBillingPortal returns NOSTRIPECUSTOMER', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('NOSTRIPECUSTOMER'));
    const api = createApi(fetchMock);
    const result = await api.billing.openBillingPortal('guid');
    expect(result).toBe('NOSTRIPECUSTOMER');
  });

  it('getUserBillingStatus parses the response', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockJsonResponse({
      hasPrivateGalaxyBasic: true,
      status: 'active',
      currentPeriodEnd: '2026-10-01T00:00:00.000Z',
      hostedPlanKey: 'private_galaxy_basic',
    }));
    const api = createApi(fetchMock);
    const status = await api.billing.getUserBillingStatus('guid');
    expect(status.hasPrivateGalaxyBasic).toBe(true);
    expect(status.status).toBe('active');
    expect(status.hostedPlanKey).toBe('private_galaxy_basic');
  });

  it('getPrivateGalaxyStatus returns null for "NONE"', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('"NONE"'));
    const api = createApi(fetchMock);
    const result = await api.billing.getPrivateGalaxyStatus('guid');
    expect(result).toBeNull();
  });

  it('getPrivateGalaxyStatus parses a galaxy status object', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockJsonResponse({
      galaxyID: 42,
      galaxyName: 'My Galaxy',
      privateHostedStatus: 'active',
      lockedForBilling: false,
      readyForJoin: true,
      bigBangComplete: true,
    }));
    const api = createApi(fetchMock);
    const result = await api.billing.getPrivateGalaxyStatus('guid');
    expect(result).not.toBeNull();
    expect(result!.galaxyID).toBe(42);
    expect(result!.galaxyName).toBe('My Galaxy');
    expect(result!.privateHostedStatus).toBe('active');
  });

  it('createPrivateGalaxy sends name, password, and preset', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('1'));
    const api = createApi(fetchMock);
    const result = await api.billing.createPrivateGalaxy('Galaxy A', 'pw123', 'Casual Friends', 'guid');
    expect(result).toBe('1');
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('deleteHostedGalaxy sends galaxy ID and returns SUCCESS', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockResponse('1'));
    const api = createApi(fetchMock);
    const result = await api.billing.deleteHostedGalaxy(42, 'guid');
    expect(result).toBe('1');
  });

  it('getSubscriptions parses bundle with plural entitlementKeys', async () => {
    const fetchMock = vi.fn().mockResolvedValue(mockJsonResponse({
      subscriptions: [{
        planKey: 'sectorum_bundle',
        entitlementKeys: ['private_galaxy_basic', 'command_interface'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '2026-10-01T00:00:00.000Z',
        stripeManaged: true,
      }],
    }));
    const api = createApi(fetchMock);
    const result = await api.billing.getSubscriptions('guid');
    expect(result.subscriptions).toHaveLength(1);
    expect(result.subscriptions[0].entitlementKeys).toEqual(['private_galaxy_basic', 'command_interface']);
    expect(result.subscriptions[0].stripeManaged).toBe(true);
  });
});

// ---------------------------------------------------------------------------
// useHostingStore tests
// ---------------------------------------------------------------------------

import { useHostingStore, setSessionAccessor } from '../stores/useHostingStore';

// Wire session accessor for store tests
setSessionAccessor(() => 'test-guid');

describe('useHostingStore', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
    useHostingStore.getState().reset();
  });

  it('has correct initial state', () => {
    const state = useHostingStore.getState();
    expect(state.billingStatus).toBeNull();
    expect(state.hostedGalaxy).toBeNull();
    expect(state.loading).toBe(false);
    expect(state.error).toBe('');
    expect(state.isConfirmingPayment).toBe(false);
    expect(state.checkoutTimedOut).toBe(false);
    expect(state.isCreatingGalaxy).toBe(false);
    expect(state.generationStatus).toBe('');
  });

  it('reset clears all state', () => {
    useHostingStore.setState({
      loading: true,
      error: 'test error',
      isConfirmingPayment: true,
    });
    useHostingStore.getState().reset();
    const state = useHostingStore.getState();
    expect(state.loading).toBe(false);
    expect(state.error).toBe('');
    expect(state.isConfirmingPayment).toBe(false);
  });

  it('clearGenerationState resets a terminal generation', () => {
    useHostingStore.setState({
      isCreatingGalaxy: true,
      generationStatus: 'active',
      generationTicks: 91,
    });

    useHostingStore.getState().clearGenerationState();

    const state = useHostingStore.getState();
    expect(state.isCreatingGalaxy).toBe(false);
    expect(state.generationStatus).toBe('');
    expect(state.generationTicks).toBe(0);
  });

  it('retains the failed galaxy status so it can be recovered after polling stops', async () => {
    vi.useFakeTimers();
    vi.spyOn(sectorumApi.billing, 'createPrivateGalaxy').mockResolvedValue('1');
    vi.spyOn(sectorumApi.billing, 'getPrivateGalaxyStatus').mockResolvedValue({
      galaxyID: 42,
      galaxyName: 'Failed Galaxy',
      privateHostedStatus: 'build_failed',
      lockedForBilling: false,
      readyForJoin: false,
      bigBangComplete: false,
    });

    await expect(useHostingStore.getState().createPrivateGalaxy('Failed Galaxy', '', 'Casual Friends'))
      .resolves.toBe(true);
    await vi.advanceTimersByTimeAsync(2_000);

    expect(useHostingStore.getState().generationStatus).toBe('build_failed');
    expect(useHostingStore.getState().hostedGalaxy?.galaxyID).toBe(42);
  });

  it('resolves a galaxy that becomes active at the generation timeout boundary', async () => {
    vi.useFakeTimers();
    vi.spyOn(sectorumApi.billing, 'createPrivateGalaxy').mockResolvedValue('1');
    let statusCalls = 0;
    vi.spyOn(sectorumApi.billing, 'getPrivateGalaxyStatus').mockImplementation(async () => {
      statusCalls++;
      return statusCalls === 150 ? {
        galaxyID: 45,
        galaxyName: 'Late Galaxy',
        privateHostedStatus: 'active',
        lockedForBilling: false,
        readyForJoin: true,
        bigBangComplete: true,
      } : null;
    });

    await expect(useHostingStore.getState().createPrivateGalaxy('Late Galaxy', '', 'Casual Friends'))
      .resolves.toBe(true);
    await vi.advanceTimersByTimeAsync(300_000);

    expect(useHostingStore.getState().generationStatus).toBe('active');
    expect(useHostingStore.getState().hostedGalaxy?.galaxyID).toBe(45);
  });

  it('refreshes hosted galaxy data when checkout activates billing', async () => {
    vi.useFakeTimers();
    vi.spyOn(sectorumApi.billing, 'startCheckout').mockResolvedValue('https://checkout.stripe.com/session/123');
    vi.spyOn(sectorumApi.billing, 'getUserBillingStatus').mockResolvedValue({
      hasPrivateGalaxyBasic: true,
      status: 'active',
      currentPeriodEnd: '',
      hostedPlanKey: 'private_galaxy_basic',
    });
    vi.spyOn(sectorumApi.billing, 'getPrivateGalaxyStatus').mockResolvedValue({
      galaxyID: 43,
      galaxyName: 'Hosted Galaxy',
      privateHostedStatus: 'active',
      lockedForBilling: false,
      readyForJoin: true,
      bigBangComplete: true,
    });
    vi.spyOn(window, 'open').mockImplementation(() => null);

    await useHostingStore.getState().startPrivateHostingCheckout();
    await vi.advanceTimersByTimeAsync(3_000);

    expect(useHostingStore.getState().hostedGalaxy?.galaxyID).toBe(43);
    expect(useHostingStore.getState().isConfirmingPayment).toBe(false);
  });

  it('does not launch duplicate checkout requests while one is starting', async () => {
    vi.spyOn(sectorumApi.billing, 'startCheckout').mockResolvedValue('https://checkout.stripe.com/session/456');
    vi.spyOn(window, 'open').mockImplementation(() => null);

    const first = useHostingStore.getState().startPrivateHostingCheckout();
    const second = useHostingStore.getState().startPrivateHostingCheckout();
    await Promise.all([first, second]);

    expect(sectorumApi.billing.startCheckout).toHaveBeenCalledOnce();
    expect(window.open).toHaveBeenCalledOnce();
  });

  it('clears local generation state after deleting a hosted galaxy', async () => {
    vi.spyOn(sectorumApi.billing, 'deleteHostedGalaxy').mockResolvedValue('1');
    useHostingStore.setState({
      hostedGalaxy: {
        galaxyID: 44,
        galaxyName: 'Deleted Galaxy',
        privateHostedStatus: 'active',
        lockedForBilling: false,
        readyForJoin: true,
        bigBangComplete: true,
      },
      isCreatingGalaxy: true,
      generationStatus: 'active',
      generationTicks: 15,
    });

    await expect(useHostingStore.getState().deleteHostedGalaxy(44)).resolves.toBe(true);

    const state = useHostingStore.getState();
    expect(state.hostedGalaxy).toBeNull();
    expect(state.isCreatingGalaxy).toBe(false);
    expect(state.generationStatus).toBe('');
    expect(state.generationTicks).toBe(0);
  });
});
