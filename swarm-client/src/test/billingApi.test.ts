import { describe, expect, it, vi } from 'vitest';
import { BillingApi } from '../api/billingApi';
import type { SectorumApi } from '../api/client';

function billingApiFor(response: string): BillingApi {
  const api = {
    command: vi.fn().mockResolvedValue(response),
  } as unknown as SectorumApi;

  return new BillingApi(api);
}

describe('BillingApi plan catalog', () => {
  it('normalizes the legacy PascalCase backend response', async () => {
    const api = billingApiFor(JSON.stringify({
      plans: [{
        PlanKey: 'swarm_access',
        DisplayName: 'Sectorum SWARM Access',
        Amount: 500,
        Currency: 'usd',
        Interval: 'month',
        EntitlementKeys: ['command_interface'],
        Available: true,
      }],
    }));

    await expect(api.getBillingPlans('session')).resolves.toEqual([{
      planKey: 'swarm_access',
      displayName: 'Sectorum SWARM Access',
      amount: 500,
      currency: 'usd',
      interval: 'month',
      entitlementKeys: ['command_interface'],
      available: true,
    }]);
  });

  it('accepts the corrected camelCase backend response', async () => {
    const response = JSON.stringify({
      plans: [{
        planKey: 'sectorum_bundle',
        displayName: 'Sectorum Bundle',
        amount: 800,
        currency: 'usd',
        interval: 'month',
        entitlementKeys: ['private_galaxy_basic', 'command_interface'],
        available: true,
      }],
    });

    const plans = await billingApiFor(response).getBillingPlans('session');
    expect(plans[0]?.planKey).toBe('sectorum_bundle');
    expect(plans[0]?.available).toBe(true);
  });

  it('rejects when server returns failure or malformed payload', async () => {
    const errorApi = billingApiFor('FAILURE|SERVER_ERROR');
    await expect(errorApi.getBillingPlans('session')).rejects.toThrow(/Failed to retrieve billing plans/);

    const malformedApi = billingApiFor('{"notPlans": 123}');
    await expect(malformedApi.getBillingPlans('session')).rejects.toThrow(/missing from server payload/);
  });
});

describe('BillingApi subscriptions', () => {
  it('parses valid subscription responses', async () => {
    const response = JSON.stringify({
      subscriptions: [{
        planKey: 'swarm_access',
        entitlementKeys: ['command_interface'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '2026-10-01T00:00:00Z',
        stripeManaged: true,
      }],
    });

    const subs = await billingApiFor(response).getSubscriptions('session');
    expect(subs).toHaveLength(1);
    expect(subs[0]?.planKey).toBe('swarm_access');
    expect(subs[0]?.status).toBe('active');
  });

  it('rejects when server returns failure or malformed subscriptions payload', async () => {
    const errorApi = billingApiFor('FAILURE|SESSION_EXPIRED');
    await expect(errorApi.getSubscriptions('session')).rejects.toThrow(/Failed to retrieve subscriptions/);

    const malformedApi = billingApiFor('{"notSubscriptions": true}');
    await expect(malformedApi.getSubscriptions('session')).rejects.toThrow(/Invalid subscription response payload/);
  });
});
