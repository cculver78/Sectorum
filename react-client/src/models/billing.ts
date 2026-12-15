// Billing models matching actual backend response shapes.
// See ServerController.cs getuserbillingstatus (lines 1201-1243)
// and PaymentService.GetUserSubscriptions (lines 648-749).

/**
 * Response from the `getuserbillingstatus` backend command.
 * The backend evaluates all entitlement sources (standalone, bundle, gifted)
 * and sets `hasPrivateGalaxyBasic` accordingly.
 */
export interface UserBillingStatus {
  hasPrivateGalaxyBasic: boolean;
  status: string;           // 'none' | 'active' | 'canceled' | 'past_due' | etc.
  currentPeriodEnd: string; // ISO 8601 or empty string
  hostedPlanKey: string;    // 'private_galaxy_basic' or empty string
}

/**
 * Response from the `getprivategalaxystatus` backend command.
 * Returns null when the user has no hosted galaxy (backend returns `"NONE"`).
 */
export interface HostedGalaxyStatus {
  galaxyID: number;
  galaxyName: string;
  privateHostedStatus: string; // 'building' | 'active' | 'build_failed' | 'locked_billing'
  lockedForBilling: boolean;
  readyForJoin: boolean;
  bigBangComplete: boolean;
}

/**
 * A single subscription entry from the `getsubscriptions` backend command.
 * `entitlementKeys` is plural because bundles grant multiple entitlements
 * (e.g. sectorum_bundle grants ['private_galaxy_basic', 'command_interface']).
 */
export interface SubscriptionEntry {
  planKey: string;
  entitlementKeys: string[];
  status: string;
  providerStatus: string;
  currentPeriodEnd: string;
  stripeManaged: boolean;
}

/**
 * Top-level response from the `getsubscriptions` backend command.
 */
export interface SubscriptionsResponse {
  subscriptions: SubscriptionEntry[];
}

export function parseUserBillingStatus(data: Record<string, unknown>): UserBillingStatus {
  return {
    hasPrivateGalaxyBasic: data.hasPrivateGalaxyBasic === true,
    status: typeof data.status === 'string' ? data.status : 'none',
    currentPeriodEnd: typeof data.currentPeriodEnd === 'string' ? data.currentPeriodEnd : '',
    hostedPlanKey: typeof data.hostedPlanKey === 'string' ? data.hostedPlanKey : '',
  };
}

export function parseHostedGalaxyStatus(data: Record<string, unknown>): HostedGalaxyStatus {
  return {
    galaxyID: typeof data.galaxyID === 'number' ? data.galaxyID : 0,
    galaxyName: typeof data.galaxyName === 'string' ? data.galaxyName : '',
    privateHostedStatus: typeof data.privateHostedStatus === 'string' ? data.privateHostedStatus : '',
    lockedForBilling: data.lockedForBilling === true,
    readyForJoin: data.readyForJoin === true,
    bigBangComplete: data.bigBangComplete === true,
  };
}

export function parseSubscriptionEntry(data: Record<string, unknown>): SubscriptionEntry {
  const rawKeys = data.entitlementKeys;
  const entitlementKeys: string[] = Array.isArray(rawKeys)
    ? rawKeys.filter((k): k is string => typeof k === 'string')
    : [];

  return {
    planKey: typeof data.planKey === 'string' ? data.planKey : '',
    entitlementKeys,
    status: typeof data.status === 'string' ? data.status : '',
    providerStatus: typeof data.providerStatus === 'string' ? data.providerStatus : '',
    currentPeriodEnd: typeof data.currentPeriodEnd === 'string' ? data.currentPeriodEnd : '',
    stripeManaged: data.stripeManaged === true,
  };
}

export function parseSubscriptionsResponse(data: Record<string, unknown>): SubscriptionsResponse {
  const rawSubs = data.subscriptions;
  const subscriptions: SubscriptionEntry[] = Array.isArray(rawSubs)
    ? rawSubs
        .filter((s): s is Record<string, unknown> => typeof s === 'object' && s !== null)
        .map(parseSubscriptionEntry)
    : [];

  return { subscriptions };
}

/**
 * Sanitized billing plan catalog entry from the `getbillingplans` command.
 * Contains no secrets, no Stripe Price IDs, and no webhook keys.
 */
export interface BillingPlanCatalogEntry {
  planKey: string;
  displayName: string;
  amount: number;      // cents
  currency: string;    // "usd"
  interval: string;    // "month", "one-time", etc.
  entitlementKeys: string[];
  available: boolean;
  isRecurring?: boolean;
  isGalaxyScoped?: boolean;
}

/**
 * Format a plan price from server data for display.
 * Example: formatPlanPrice(500, 'usd', 'month') → '$5 / month'
 * Example: formatPlanPrice(99, 'usd', '') → '$0.99'
 */
export function formatPlanPrice(amount: number, currency: string, interval: string): string {
  const dollars = (amount / 100).toFixed(amount % 100 === 0 ? 0 : 2);
  const symbol = currency.toLowerCase() === 'usd' ? '$' : currency.toUpperCase() + ' ';
  if (!interval || interval === 'one-time' || interval === 'none') {
    return `${symbol}${dollars}`;
  }
  return `${symbol}${dollars} / ${interval}`;
}
