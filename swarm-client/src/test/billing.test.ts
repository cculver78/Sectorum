import { describe, it, expect } from 'vitest';
import {
  formatPlanPrice,
  formatSavings,
  calculateBundleSavings,
  getPlanDescription,
  isSubscriptionActive,
  getSubscriptionDisplayName,
  getSubscriptionDaysRemaining,
  getPrimarySwarmSubscription,
  getActiveEntitlements,
  formatPeriodEndDate,
} from '../utils/formatBilling';
import type { BillingPlan, SubscriptionEntry } from '../models/billing';

function plan(
  planKey: string,
  amount: number,
  available = true,
  currency = 'usd',
  interval = 'month',
): BillingPlan {
  return {
    planKey,
    displayName: planKey,
    amount,
    currency,
    interval,
    entitlementKeys: [],
    available,
  };
}

describe('Billing Utilities', () => {
  describe('formatPlanPrice', () => {
    it('formats whole dollar amounts', () => {
      expect(formatPlanPrice(500, 'usd', 'month')).toBe('$5 / month');
    });

    it('formats amounts with cents', () => {
      expect(formatPlanPrice(899, 'usd', 'month')).toBe('$8.99 / month');
    });

    it('uses currency code for non-USD', () => {
      expect(formatPlanPrice(1000, 'eur', 'month')).toBe('EUR 10 / month');
    });
  });

  describe('formatSavings', () => {
    it('formats savings amount', () => {
      expect(formatSavings(200, 'usd', 'month')).toBe('SAVE $2 / MONTH');
    });
  });

  describe('calculateBundleSavings', () => {
    it('calculates savings when all plans available', () => {
      const plans = [
        plan('private_galaxy_basic', 500),
        plan('swarm_access', 500),
        plan('sectorum_bundle', 800),
      ];
      expect(calculateBundleSavings(plans)).toBe(200);
    });

    it('returns 0 when hosting is unavailable', () => {
      const plans = [
        plan('private_galaxy_basic', 500, false),
        plan('swarm_access', 500),
        plan('sectorum_bundle', 800),
      ];
      expect(calculateBundleSavings(plans)).toBe(0);
    });

    it('returns 0 when bundle is unavailable', () => {
      const plans = [
        plan('private_galaxy_basic', 500),
        plan('swarm_access', 500),
        plan('sectorum_bundle', 800, false),
      ];
      expect(calculateBundleSavings(plans)).toBe(0);
    });

    it('returns 0 when bundle is not cheaper', () => {
      const plans = [
        plan('private_galaxy_basic', 500),
        plan('swarm_access', 500),
        plan('sectorum_bundle', 1000),
      ];
      expect(calculateBundleSavings(plans)).toBe(0);
    });
  });

  describe('getPlanDescription', () => {
    it('returns description for known plan', () => {
      expect(getPlanDescription('private_galaxy_basic')).toContain('private Sectorum galaxy');
    });

    it('returns empty string for unknown plan', () => {
      expect(getPlanDescription('unknown_plan')).toBe('');
    });
  });

  describe('isSubscriptionActive', () => {
    const subscription = (status: string, currentPeriodEnd = ''): SubscriptionEntry => ({
      planKey: 'private_galaxy_basic',
      entitlementKeys: ['private_galaxy_basic'],
      status,
      providerStatus: status,
      currentPeriodEnd,
      stripeManaged: true,
    });

    it('accepts active and trialing subscriptions', () => {
      expect(isSubscriptionActive(subscription('active'))).toBe(true);
      expect(isSubscriptionActive(subscription('trialing'))).toBe(true);
    });

    it('rejects active and trialing subscriptions after their period end', () => {
      expect(isSubscriptionActive(subscription('active', '2000-01-01T00:00:00Z'))).toBe(false);
      expect(isSubscriptionActive(subscription('trialing', '2000-01-01T00:00:00Z'))).toBe(false);
    });

    it('keeps a canceled subscription active through its paid period', () => {
      expect(isSubscriptionActive(subscription('canceled', '2099-01-01T00:00:00Z'))).toBe(true);
      expect(isSubscriptionActive(subscription('canceled', '2000-01-01T00:00:00Z'))).toBe(false);
    });

    it('rejects inactive or malformed subscriptions', () => {
      expect(isSubscriptionActive(subscription('past_due'))).toBe(false);
      expect(isSubscriptionActive(subscription('canceled', 'not-a-date'))).toBe(false);
    });
  });

  describe('getSubscriptionDisplayName', () => {
    it('returns formatted names for known plans and entitlements', () => {
      expect(getSubscriptionDisplayName('swarm_access')).toBe('S.W.A.R.M. Access');
      expect(getSubscriptionDisplayName('sectorum_bundle')).toBe('Sectorum Bundle');
      expect(getSubscriptionDisplayName('private_galaxy_basic')).toBe('Private Galaxy Hosting');
      expect(getSubscriptionDisplayName('command_interface')).toBe('S.W.A.R.M. Command Interface');
    });

    it('formats unknown plan keys gracefully', () => {
      expect(getSubscriptionDisplayName('custom_tier_plan')).toBe('Custom Tier Plan');
      expect(getSubscriptionDisplayName('')).toBe('S.W.A.R.M. Access');
    });
  });

  describe('getSubscriptionDaysRemaining', () => {
    it('returns null if subscription or currentPeriodEnd is missing', () => {
      expect(getSubscriptionDaysRemaining(undefined)).toBeNull();
      expect(getSubscriptionDaysRemaining({
        planKey: 'swarm_access',
        entitlementKeys: ['command_interface'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '',
        stripeManaged: false,
      })).toBeNull();
    });

    it('calculates calendar days remaining correctly', () => {
      const now = Date.parse('2026-09-09T12:00:00Z');
      const sub7Days: SubscriptionEntry = {
        planKey: 'swarm_access',
        entitlementKeys: ['command_interface'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '2026-09-16T12:00:00Z',
        stripeManaged: true,
      };
      expect(getSubscriptionDaysRemaining(sub7Days, now)).toBe(7);

      const sub1Day: SubscriptionEntry = {
        ...sub7Days,
        currentPeriodEnd: '2026-09-10T00:00:00Z',
      };
      expect(getSubscriptionDaysRemaining(sub1Day, now)).toBe(1);

      const subExpired: SubscriptionEntry = {
        ...sub7Days,
        currentPeriodEnd: '2026-09-08T00:00:00Z',
      };
      expect(getSubscriptionDaysRemaining(subExpired, now)).toBe(0);
    });
  });

  describe('getPrimarySwarmSubscription', () => {
    it('picks active command_interface subscription over hosting', () => {
      const hostingSub: SubscriptionEntry = {
        planKey: 'private_galaxy_basic',
        entitlementKeys: ['private_galaxy_basic'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '2030-01-01T00:00:00Z',
        stripeManaged: true,
      };
      const swarmSub: SubscriptionEntry = {
        planKey: 'swarm_access',
        entitlementKeys: ['command_interface'],
        status: 'active',
        providerStatus: 'active',
        currentPeriodEnd: '2030-01-01T00:00:00Z',
        stripeManaged: true,
      };

      expect(getPrimarySwarmSubscription([hostingSub, swarmSub])).toBe(swarmSub);
      expect(getPrimarySwarmSubscription([])).toBeUndefined();
    });

    it('does not treat expired SWARM or hosting-only records as active access', () => {
      const expiredSwarm: SubscriptionEntry = {
        planKey: 'swarm_access', entitlementKeys: ['command_interface'], status: 'active',
        providerStatus: 'active', currentPeriodEnd: '2000-01-01T00:00:00Z', stripeManaged: true,
      };
      const hostingOnly: SubscriptionEntry = {
        planKey: 'private_galaxy_basic', entitlementKeys: ['private_galaxy_basic'], status: 'active',
        providerStatus: 'active', currentPeriodEnd: '2099-01-01T00:00:00Z', stripeManaged: true,
      };

      expect(getPrimarySwarmSubscription([expiredSwarm, hostingOnly])).toBeUndefined();
      expect(getActiveEntitlements([expiredSwarm, hostingOnly])).toEqual(['private_galaxy_basic']);
    });
  });

  describe('formatPeriodEndDate', () => {
    it('formats ISO dates nicely', () => {
      expect(formatPeriodEndDate('2026-09-16T12:00:00Z')).toContain('2026');
      expect(formatPeriodEndDate('')).toBe('');
      expect(formatPeriodEndDate('invalid')).toBe('invalid');
    });
  });
});
