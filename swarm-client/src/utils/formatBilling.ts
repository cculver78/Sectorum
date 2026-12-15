import type { BillingPlan, SubscriptionEntry } from '../models/billing';

const PLAN_DESCRIPTIONS: Record<string, string> = {
  private_galaxy_basic:
    'Host your own private Sectorum galaxy with configurable gameplay settings, password protection, and persistent access for you and your players.',
  swarm_access:
    'Unlock the S.W.A.R.M. advanced command interface with scripting, macros, automation, debugging tools, package support, and power-user controls.',
  sectorum_bundle:
    'Get both Private Galaxy Hosting and full S.W.A.R.M. access in one subscription.',
};

/**
 * Format a plan price from server data.
 * Example: formatPlanPrice(500, 'usd', 'month') → '$5 / month'
 */
export function formatPlanPrice(amount: number, currency: string, interval: string): string {
  const dollars = (amount / 100).toFixed(amount % 100 === 0 ? 0 : 2);
  const symbol = currency.toLowerCase() === 'usd' ? '$' : currency.toUpperCase() + ' ';
  return `${symbol}${dollars} / ${interval}`;
}

/**
 * Format savings amount for display.
 * Example: formatSavings(200, 'usd', 'month') → 'SAVE $2 / MONTH'
 */
export function formatSavings(savingsAmount: number, currency: string, interval: string): string {
  const dollars = (savingsAmount / 100).toFixed(savingsAmount % 100 === 0 ? 0 : 2);
  const symbol = currency.toLowerCase() === 'usd' ? '$' : currency.toUpperCase() + ' ';
  return `SAVE ${symbol}${dollars} / ${interval.toUpperCase()}`;
}

/**
 * Calculate bundle savings from the plan catalog.
 * Returns the savings amount in cents, or 0 if any required plan is unavailable.
 */
export function calculateBundleSavings(plans: BillingPlan[]): number {
  const hosting = plans.find(p => p.planKey === 'private_galaxy_basic');
  const swarm = plans.find(p => p.planKey === 'swarm_access');
  const bundle = plans.find(p => p.planKey === 'sectorum_bundle');

  if (!hosting?.available || !swarm?.available || !bundle?.available) {
    return 0;
  }

  const savings = hosting.amount + swarm.amount - bundle.amount;
  return savings > 0 ? savings : 0;
}

/**
 * Match the backend entitlement activity rule for subscription polling.
 * Canceled subscriptions remain active through their paid period end.
 */
export function isSubscriptionActive(subscription: SubscriptionEntry): boolean {
  if (!subscription || typeof subscription.status !== 'string') return false;
  const status = subscription.status.toLowerCase();
  if (status === 'active' || status === 'trialing') {
    if (!subscription.currentPeriodEnd) return true;
    const periodEnd = Date.parse(subscription.currentPeriodEnd);
    return Number.isFinite(periodEnd) && periodEnd > Date.now();
  }

  if (status !== 'canceled' || !subscription.currentPeriodEnd) {
    return false;
  }

  const periodEnd = Date.parse(subscription.currentPeriodEnd);
  return Number.isFinite(periodEnd) && periodEnd > Date.now();
}

/** Get the centralized description for a plan key. */
export function getPlanDescription(planKey: string): string {
  return PLAN_DESCRIPTIONS[planKey] ?? '';
}

/** Get a clean human-readable name for a plan or entitlement key. */
export function getSubscriptionDisplayName(planKey: string): string {
  if (!planKey) return 'S.W.A.R.M. Access';
  switch (planKey.toLowerCase()) {
    case 'swarm_access':
      return 'S.W.A.R.M. Access';
    case 'sectorum_bundle':
      return 'Sectorum Bundle';
    case 'private_galaxy_basic':
      return 'Private Galaxy Hosting';
    case 'command_interface':
      return 'S.W.A.R.M. Command Interface';
    default:
      return planKey
        .replace(/_/g, ' ')
        .replace(/\b\w/g, (char) => char.toUpperCase());
  }
}

/**
 * Calculate the number of calendar days remaining until subscription renewal or expiration.
 * Returns null if perpetual / manual grant without period end.
 */
export function getSubscriptionDaysRemaining(
  subscription: SubscriptionEntry | undefined,
  now = Date.now()
): number | null {
  if (!subscription || !subscription.currentPeriodEnd) {
    return null;
  }

  const periodEndMs = Date.parse(subscription.currentPeriodEnd);
  if (!Number.isFinite(periodEndMs)) {
    return null;
  }

  const diffMs = periodEndMs - now;
  return Math.max(0, Math.ceil(diffMs / (1000 * 60 * 60 * 24)));
}

/**
 * Find the primary subscription responsible for S.W.A.R.M. interface access.
 */
export function getPrimarySwarmSubscription(
  subscriptions: SubscriptionEntry[]
): SubscriptionEntry | undefined {
  if (!subscriptions || subscriptions.length === 0) {
    return undefined;
  }

  // 1. Active subscription with command_interface entitlement
  const activeSwarm = subscriptions.find(
    (s) => Array.isArray(s.entitlementKeys)
      && s.entitlementKeys.some((key) => key.toLowerCase() === 'command_interface')
      && isSubscriptionActive(s)
  );
  if (activeSwarm) return activeSwarm;

  // An expired or hosting-only record must never make the toolbar claim that
  // S.W.A.R.M. access is active.
  return undefined;
}

export function getActiveEntitlements(subscriptions: SubscriptionEntry[]): string[] {
  return [...new Set(
    subscriptions
      .filter(isSubscriptionActive)
      .flatMap((s) => Array.isArray(s.entitlementKeys) ? s.entitlementKeys : [])
  )];
}

/**
 * Format an ISO period end date into a user-friendly date string.
 */
export function formatPeriodEndDate(dateString: string): string {
  if (!dateString) return '';
  const timestamp = Date.parse(dateString);
  if (!Number.isFinite(timestamp)) return dateString;
  const d = new Date(timestamp);
  return d.toLocaleDateString('en-US', {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
  });
}
