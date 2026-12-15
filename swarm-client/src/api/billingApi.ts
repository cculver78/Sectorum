import type { SectorumApi } from './client';
import { parseJsonPayload } from './protocol';
import { isFailureResponse } from './protocolCodes';
import type {
  BillingPlan,
  SwarmAccessStatus,
  SubscriptionEntry,
  SubscriptionsResponse,
} from '../models/billing';

function normalizeBillingPlan(value: unknown): BillingPlan | null {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return null;

  const data = value as Record<string, unknown>;
  const planKey = data.planKey ?? data.PlanKey;
  const displayName = data.displayName ?? data.DisplayName;
  const amount = data.amount ?? data.Amount;
  const currency = data.currency ?? data.Currency;
  const interval = data.interval ?? data.Interval;
  const rawEntitlementKeys = data.entitlementKeys ?? data.EntitlementKeys;
  const available = data.available ?? data.Available;

  if (
    typeof planKey !== 'string'
    || typeof displayName !== 'string'
    || typeof amount !== 'number'
    || typeof currency !== 'string'
    || typeof interval !== 'string'
    || !Array.isArray(rawEntitlementKeys)
    || typeof available !== 'boolean'
  ) {
    return null;
  }

  return {
    planKey,
    displayName,
    amount,
    currency,
    interval,
    entitlementKeys: rawEntitlementKeys.filter((key): key is string => typeof key === 'string'),
    available,
  };
}

function normalizeSubscription(value: unknown): SubscriptionEntry | null {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return null;
  const data = value as Record<string, unknown>;
  const planKey = data.planKey ?? data.PlanKey;
  const rawEntitlements = data.entitlementKeys ?? data.EntitlementKeys;
  const status = data.status ?? data.Status;
  const providerStatus = data.providerStatus ?? data.ProviderStatus;
  const currentPeriodEnd = data.currentPeriodEnd ?? data.CurrentPeriodEnd;
  const stripeManaged = data.stripeManaged ?? data.StripeManaged;

  if (
    typeof planKey !== 'string'
    || !Array.isArray(rawEntitlements)
    || typeof status !== 'string'
    || typeof providerStatus !== 'string'
    || (typeof currentPeriodEnd !== 'string' && currentPeriodEnd !== null && currentPeriodEnd !== undefined)
    || typeof stripeManaged !== 'boolean'
  ) {
    return null;
  }

  return {
    planKey,
    entitlementKeys: rawEntitlements.filter((key): key is string => typeof key === 'string'),
    status,
    providerStatus,
    currentPeriodEnd: typeof currentPeriodEnd === 'string' ? currentPeriodEnd : '',
    stripeManaged,
  };
}

/**
 * Player-facing billing sub-API.
 * All pricing data comes from the server — no hardcoded prices or Stripe IDs.
 */
export class BillingApi {
  constructor(private readonly api: SectorumApi) {}

  /** Fetch the public billing plan catalog with server-provided prices. */
  async getBillingPlans(sessionGuid: string): Promise<BillingPlan[]> {
    const response = await this.api.command('getbillingplans', [], sessionGuid);
    if (!response || isFailureResponse(response)) {
      throw new Error(`Failed to retrieve billing plans from server: ${response || 'empty response'}`);
    }
    const data = parseJsonPayload<unknown>(response);
    if (!data || typeof data !== 'object' || Array.isArray(data)) {
      throw new Error('Invalid billing plans response payload received from server.');
    }

    const rawPlans = (data as Record<string, unknown>).plans;
    if (!Array.isArray(rawPlans)) {
      throw new Error('Billing plans list missing from server payload.');
    }

    return rawPlans
      .map(normalizeBillingPlan)
      .filter((plan): plan is BillingPlan => plan !== null);
  }

  /**
   * Check whether the authenticated user has SWARM access.
   * Evaluates the authoritative server-side rule (user.isAdmin OR command_interface).
   * The client never duplicates entitlement logic.
   */
  async getSwarmAccessStatus(sessionGuid: string): Promise<SwarmAccessStatus> {
    const response = await this.api.command('getswarmaccessstatus', [], sessionGuid);
    const data = parseJsonPayload<SwarmAccessStatus>(response);
    return {
      authorized: !!data.authorized,
      isAdmin: !!data.isAdmin,
    };
  }

  /**
   * Start a Stripe Checkout session for the given plan.
   * Returns the raw response — caller checks for protocol codes
   * (ACTIVE_SUBSCRIPTION_EXISTS, CHECKOUT_IN_PROGRESS, NOSTRIPECUSTOMER).
   */
  async startCheckout(planKey: string, sessionGuid: string): Promise<string> {
    return this.api.command('startcheckout', [planKey], sessionGuid);
  }

  /** Open the Stripe Billing Portal. Returns a URL or NOSTRIPECUSTOMER. */
  async openBillingPortal(sessionGuid: string): Promise<string> {
    return this.api.command('billingportal', [], sessionGuid);
  }

  /** Fetch the authenticated user's active subscriptions. */
  async getSubscriptions(sessionGuid: string): Promise<SubscriptionEntry[]> {
    const response = await this.api.command('getsubscriptions', [], sessionGuid);
    if (!response || isFailureResponse(response)) {
      throw new Error(`Failed to retrieve subscriptions from server: ${response || 'empty response'}`);
    }
    const data = parseJsonPayload<SubscriptionsResponse>(response);
    if (!data || typeof data !== 'object' || Array.isArray(data) || !Array.isArray(data.subscriptions)) {
      throw new Error('Invalid subscription response payload received from server.');
    }
    return data.subscriptions
      .map(normalizeSubscription)
      .filter((subscription): subscription is SubscriptionEntry => subscription !== null);
  }
}
