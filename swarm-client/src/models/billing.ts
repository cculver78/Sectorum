/** Sanitized billing plan returned by getbillingplans. No secrets or Price IDs. */
export interface BillingPlan {
  planKey: string;
  displayName: string;
  amount: number;      // cents
  currency: string;    // "usd"
  interval: string;    // "month"
  entitlementKeys: string[];
  available: boolean;
}

export interface BillingPlansResponse {
  plans: BillingPlan[];
}

/** Result of getswarmaccessstatus — authoritative server-side access check. */
export interface SwarmAccessStatus {
  authorized: boolean;
  isAdmin: boolean;
}

/** A single user subscription entry returned by getsubscriptions. */
export interface SubscriptionEntry {
  planKey: string;
  entitlementKeys: string[];
  status: string;
  providerStatus: string;
  currentPeriodEnd: string;
  stripeManaged: boolean;
}

export interface SubscriptionsResponse {
  subscriptions: SubscriptionEntry[];
}
