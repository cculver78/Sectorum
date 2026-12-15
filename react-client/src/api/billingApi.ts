import { parseJsonPayload } from './protocol';
import { ProtocolCodes } from './protocolCodes';
import type { SectorumApi } from './client';
import {
  parseUserBillingStatus,
  parseHostedGalaxyStatus,
  parseSubscriptionsResponse,
  type UserBillingStatus,
  type HostedGalaxyStatus,
  type SubscriptionsResponse,
  type BillingPlanCatalogEntry,
} from '../models/billing';

/**
 * Player-facing billing and hosting API.
 *
 * All billing actions route through Sectorum backend commands — React never
 * contacts Stripe directly.  The `deletegalaxy` command is deliberately
 * exposed here (not via AdminApi) because it is a normal owner-authorized
 * action when the user owns the hosted galaxy.
 */
export class BillingApi {
  constructor(private readonly api: SectorumApi) {}

  /**
   * Fetch the public billing plan catalog with server-provided prices.
   * Returns plan names, amounts, currencies, intervals, and entitlements.
   * No Stripe secrets or Price IDs are included.
   */
  async getBillingPlans(sessionGuid: string): Promise<BillingPlanCatalogEntry[]> {
    const response = await this.api.command('getbillingplans', [], sessionGuid);
    if (!response || response === ProtocolCodes.FAILURE) {
      return [];
    }
    const data = parseJsonPayload<{ plans: BillingPlanCatalogEntry[] }>(response);
    return data.plans ?? [];
  }

  /**
   * Start a Stripe Checkout session for the given plan key.
   * Optionally pass galaxyId and playerId for galaxy-scoped purchases.
   * Returns the Stripe Checkout URL on success, or a protocol code string
   * (`ACTIVE_SUBSCRIPTION_EXISTS`, `CHECKOUT_IN_PROGRESS`, etc.) on failure.
   */
  async startCheckout(planKey: string, sessionGuid: string, galaxyId?: number, playerId?: number): Promise<string> {
    const args: (string | number)[] = [planKey];
    if (galaxyId !== undefined && galaxyId > 0) {
      args.push(galaxyId);
      if (playerId !== undefined && playerId > 0) {
        args.push(playerId);
      }
    }
    return this.api.command('startcheckout', args, sessionGuid);
  }

  /**
   * Create a Stripe Billing Portal session.
   * Returns the portal URL on success, or `NOSTRIPECUSTOMER` when the user
   * has no Stripe customer record (e.g. gifted subscription).
   */
  async openBillingPortal(sessionGuid: string): Promise<string> {
    return this.api.command('billingportal', [], sessionGuid);
  }

  /**
   * Fetch the user's private-hosting billing status.
   * The backend evaluates all entitlement sources (standalone, bundle, gifted)
   * and sets `hasPrivateGalaxyBasic` accordingly.
   */
  async getUserBillingStatus(sessionGuid: string): Promise<UserBillingStatus> {
    const response = await this.api.command('getuserbillingstatus', [], sessionGuid);
    if (!response || response === ProtocolCodes.FAILURE) {
      return { hasPrivateGalaxyBasic: false, status: 'none', currentPeriodEnd: '', hostedPlanKey: '' };
    }
    return parseUserBillingStatus(parseJsonPayload<Record<string, unknown>>(response));
  }

  /**
   * Fetch the generic subscription list for the current user.
   * Bundles appear as a single entry with multiple `entitlementKeys`.
   */
  async getSubscriptions(sessionGuid: string): Promise<SubscriptionsResponse> {
    const response = await this.api.command('getsubscriptions', [], sessionGuid);
    if (!response || response === ProtocolCodes.FAILURE) {
      return { subscriptions: [] };
    }
    return parseSubscriptionsResponse(parseJsonPayload<Record<string, unknown>>(response));
  }

  /**
   * Fetch the user's private hosted galaxy status.
   * Returns `null` when no hosted galaxy exists (backend returns `"NONE"`).
   */
  async getPrivateGalaxyStatus(sessionGuid: string): Promise<HostedGalaxyStatus | null> {
    const response = await this.api.command('getprivategalaxystatus', [], sessionGuid);
    if (!response || response === ProtocolCodes.FAILURE || response === '"NONE"' || response === 'NONE') {
      return null;
    }
    return parseHostedGalaxyStatus(parseJsonPayload<Record<string, unknown>>(response));
  }

  /**
   * Create a new private hosted galaxy.
   * Returns `ProtocolCodes.SUCCESS` on success.
   */
  async createPrivateGalaxy(
    name: string,
    password: string,
    preset: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.postCommand('createprivategalaxy', sessionGuid, [name, password, preset]);
  }

  /**
   * Update the password of a private hosted galaxy.
   * Returns `ProtocolCodes.SUCCESS` on success.
   */
  async updatePrivateGalaxyPassword(
    galaxyId: number,
    password: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.postCommand('updateprivategalaxypassword', sessionGuid, [galaxyId, password]);
  }

  /**
   * Delete a hosted galaxy.  Same backend command as AdminApi.deleteGalaxy but
   * exposed here as a player-facing action (the backend authorises the owner).
   */
  async deleteHostedGalaxy(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('deletegalaxy', [galaxyId], sessionGuid);
  }
}
