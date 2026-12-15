using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using Newtonsoft.Json;
using Stripe;
using Stripe.Checkout;
using Stripe.BillingPortal;
using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class PaymentService
    {
        private const string CheckoutReservationSource = "stripe_checkout_pending";
        private const string CheckoutReservationMetadataKey = "checkoutReservationToken";
        private const int CheckoutReservationMinutes = 35;
        private const int CheckoutLockTimeoutMilliseconds = 10000;

        public PaymentService()
        {
            InitializeStripe();
        }

        public void InitializeStripe()
        {
            var app = SectorumApp.Instance;

            // Stripe is initialized while SectorumApp is being constructed,
            // before any request has necessarily loaded ServerProperties.
            // Load the database-backed settings first so a key saved in the
            // Admin Billing page is available after an application restart.
            if (app.properties == null && app.galaxyManager != null && app.galaxyManager.serverOps != null)
            {
                app.galaxyManager.serverOps.GetServerProperties();
            }

            StripeConfiguration.ApiKey = app.StripeSecretKey;
        }

        /// <summary>
        /// Resolves the Stripe Price ID for the given plan key using the PlanRegistry
        /// and ServerProperties configuration.
        /// </summary>
        public string GetStripePriceId(string planKey)
        {
            PlanDefinition plan = PlanRegistry.GetPlan(planKey);
            if (plan == null)
                return null;

            var props = SectorumApp.Instance.galaxyManager.serverOps.GetServerProperties();
            if (props != null && props.ContainsKey(plan.StripePricePropertyKey) && !string.IsNullOrWhiteSpace(props[plan.StripePricePropertyKey]))
            {
                return props[plan.StripePricePropertyKey];
            }
            return null;
        }

        public string GetRedirectUrl(Dictionary<string, string> props, string dbKey, string configKey, string defaultUrl)
        {
            if (props != null && props.ContainsKey(dbKey) && !string.IsNullOrWhiteSpace(props[dbKey]))
            {
                return props[dbKey];
            }
            string configVal = System.Configuration.ConfigurationManager.AppSettings[configKey];
            if (!string.IsNullOrEmpty(configVal))
            {
                return configVal;
            }
            return defaultUrl;
        }

        /// <summary>
        /// Creates a Stripe Checkout Session for the given plan.
        /// Resolves plan and price from server-side PlanRegistry.
        /// Blocks checkout if user already has an active subscription in the same billing family.
        /// Attaches trusted metadata (userId, planKey) to the session and subscription.
        /// </summary>
        public string StartStripeCheckout(long userID, string planKey, string successUrl, string cancelUrl)
        {
            return StartStripeCheckout(userID, planKey, successUrl, cancelUrl, 0, 0);
        }

        public string StartStripeCheckout(long userID, string planKey, string successUrl, string cancelUrl, long galaxyID, long playerID)
        {
            // Re-initialize to ensure we have the latest key if it changed via admin
            InitializeStripe();

            // Validate plan key through the server-side registry — no client-provided plans accepted
            PlanDefinition plan = PlanRegistry.GetPlan(planKey);
            if (plan == null)
            {
                throw new ArgumentException("Invalid plan key.");
            }

            string stripePriceId = GetStripePriceId(planKey);
            if (string.IsNullOrEmpty(stripePriceId))
            {
                // Price ID not configured — this plan isn't purchasable yet
                throw new InvalidOperationException("This plan is not available for purchase.");
            }

            // Use provided URLs or fallback to DB → config → hardcoded defaults
            var props = SectorumApp.Instance.galaxyManager.serverOps.GetServerProperties();
            successUrl = successUrl ?? GetRedirectUrl(props, "Stripe_CheckoutSuccessUrl", "StripeCheckoutSuccessUrl", "https://sectorum.net/billing/success");
            cancelUrl = cancelUrl ?? GetRedirectUrl(props, "Stripe_CheckoutCancelUrl", "StripeCheckoutCancelUrl", "https://sectorum.net/billing/cancel");

            // Validate redirect URLs against our known domain to prevent open redirects
            ValidateRedirectUrl(successUrl);
            ValidateRedirectUrl(cancelUrl);

            DatabaseHelper db = new DatabaseHelper();

            if (plan.IsGalaxyScoped)
            {
                if (galaxyID <= 0 || playerID <= 0)
                {
                    throw new ArgumentException("Galaxy and Player are required for this galaxy-scoped purchase.");
                }

                // Verify player belongs to this user in this galaxy
                string playerSql = "SELECT 1 FROM dbo.Player WHERE PlayerID = @PlayerID AND GalaxyID = @GalaxyID AND UserID = @UserID";
                DataTable playerDt = db.ExecuteSQL(playerSql, new Dictionary<string, object>
                {
                    { "@PlayerID", playerID },
                    { "@GalaxyID", galaxyID },
                    { "@UserID", userID }
                });
                if (playerDt.Rows.Count == 0)
                {
                    throw new ArgumentException("Player does not belong to user in this galaxy.");
                }

                if (plan.PlanKey.Equals(PlanRegistry.PLAN_STAR_NAMING_1, StringComparison.OrdinalIgnoreCase)
                    || plan.PlanKey.Equals(PlanRegistry.PLAN_STAR_NAMING_5, StringComparison.OrdinalIgnoreCase))
                {
                    DataTable galaxyStatus = db.ExecuteSQL(
                        "SELECT LockedForBilling, Closed, GameOver FROM dbo.Galaxy WHERE GalaxyID = @GalaxyID",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
                    if (galaxyStatus.Rows.Count == 0)
                    {
                        throw new ArgumentException("Galaxy was not found.");
                    }
                    if (Convert.ToBoolean(galaxyStatus.Rows[0]["LockedForBilling"]))
                    {
                        return ProtocolCodes.GALAXY_LOCKED_FOR_BILLING;
                    }
                    if (Convert.ToBoolean(galaxyStatus.Rows[0]["Closed"]) || Convert.ToBoolean(galaxyStatus.Rows[0]["GameOver"]))
                    {
                        return ProtocolCodes.STAR_NAMING_GALAXY_CLOSED;
                    }
                }

                // Check if active galaxy cosmetic entitlement already exists
                if (plan.PlanKey.Equals(PlanRegistry.PLAN_CUSTOM_CORPORATION_LOGO, StringComparison.OrdinalIgnoreCase))
                {
                    if (HasCustomLogoEntitlement(userID, galaxyID))
                    {
                        return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                    }
                }
            }
            else if (!plan.IsRecurring)
            {
                // Check if active account cosmetic entitlement already exists
                if (plan.PlanKey.Equals(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE, StringComparison.OrdinalIgnoreCase))
                {
                    if (HasCustomPlayerPictureEntitlement(userID))
                    {
                        return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                    }
                }
                else if (HasActiveUserCosmeticEntitlement(userID, plan.EntitlementKeys[0]))
                {
                    return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                }
            }

            string lockResource = plan.IsGalaxyScoped
                ? "Sectorum.BillingCheckout:" + userID + ":" + plan.BillingFamily + ":" + galaxyID
                : "Sectorum.BillingCheckout:" + userID + ":" + plan.BillingFamily;

            string reservationToken = "pending_" + Guid.NewGuid().ToString("N");
            bool reservationCreated = false;
            bool checkoutSessionRequestStarted = false;

            using (SqlConnection conn = db.GetDatabaseConnection())
            {
                conn.Open();
                if (!TryAcquireCheckoutLock(conn, lockResource))
                {
                    return ProtocolCodes.CHECKOUT_IN_PROGRESS;
                }

                try
                {
                    // The application lock protects this check across app instances.
                    // The reservation remains after the lock is released until checkout
                    // completes or the short reservation window expires.
                    if (plan.IsGalaxyScoped)
                    {
                        if (plan.PlanKey.Equals(PlanRegistry.PLAN_CUSTOM_CORPORATION_LOGO, StringComparison.OrdinalIgnoreCase))
                        {
                            if (HasCustomLogoEntitlement(userID, galaxyID))
                            {
                                return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                            }

                            if (HasPendingGalaxyCosmeticCheckout(db, conn, userID, galaxyID, plan.EntitlementKeys[0]))
                            {
                                return ProtocolCodes.CHECKOUT_IN_PROGRESS;
                            }
                        }
                        else if ((plan.PlanKey.Equals(PlanRegistry.PLAN_STAR_NAMING_1, StringComparison.OrdinalIgnoreCase)
                                || plan.PlanKey.Equals(PlanRegistry.PLAN_STAR_NAMING_5, StringComparison.OrdinalIgnoreCase))
                            && HasPendingGalaxyCosmeticCheckout(db, conn, userID, galaxyID, plan.EntitlementKeys[0]))
                        {
                            return ProtocolCodes.CHECKOUT_IN_PROGRESS;
                        }
                    }
                    else if (!plan.IsRecurring)
                    {
                        if (plan.PlanKey.Equals(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE, StringComparison.OrdinalIgnoreCase))
                        {
                            if (HasCustomPlayerPictureEntitlement(userID))
                            {
                                return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                            }
                        }
                        else if (HasActiveUserCosmeticEntitlement(userID, plan.EntitlementKeys[0]))
                        {
                            return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                        }

                        if (HasPendingUserCosmeticCheckout(db, conn, userID, plan.EntitlementKeys[0]))
                        {
                            return ProtocolCodes.CHECKOUT_IN_PROGRESS;
                        }
                    }
                    else
                    {
                        if (HasActiveSubscriptionInFamily(db, conn, userID, plan.BillingFamily))
                        {
                            return ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS;
                        }
                    }

                    CreateCheckoutReservation(db, conn, userID, plan, reservationToken, galaxyID);
                    reservationCreated = true;

                    // Trusted server-generated metadata — the webhook reads these to resolve the plan
                    var metadata = new Dictionary<string, string>
                    {
                        { "userId", userID.ToString() },
                        { "planKey", plan.PlanKey },
                        { CheckoutReservationMetadataKey, reservationToken }
                    };

                    if (plan.IsGalaxyScoped)
                    {
                        metadata["galaxyId"] = galaxyID.ToString();
                        metadata["playerId"] = playerID.ToString();
                        metadata["cosmeticKey"] = plan.EntitlementKeys[0];
                        if (plan.PlanKey.Equals(PlanRegistry.PLAN_STAR_NAMING_1, StringComparison.OrdinalIgnoreCase))
                            metadata["packQuantity"] = "1";
                        else if (plan.PlanKey.Equals(PlanRegistry.PLAN_STAR_NAMING_5, StringComparison.OrdinalIgnoreCase))
                            metadata["packQuantity"] = "5";
                    }
                    else if (!plan.IsRecurring)
                    {
                        metadata["cosmeticKey"] = plan.EntitlementKeys[0];
                    }

                    var options = new Stripe.Checkout.SessionCreateOptions
                    {
                        PaymentMethodTypes = new List<string> { "card" },
                        LineItems = new List<SessionLineItemOptions>
                        {
                            new SessionLineItemOptions
                            {
                                Price = stripePriceId,
                                Quantity = 1,
                            },
                        },
                        Mode = plan.IsRecurring ? "subscription" : "payment",
                        SuccessUrl = successUrl,
                        CancelUrl = cancelUrl,
                        ExpiresAt = DateTime.UtcNow.AddMinutes(CheckoutReservationMinutes),
                        ClientReferenceId = userID.ToString(),
                        Metadata = metadata,
                        PaymentIntentData = plan.IsRecurring ? null : new SessionPaymentIntentDataOptions
                        {
                            Metadata = metadata
                        },
                    };

                    if (plan.IsRecurring)
                    {
                        options.SubscriptionData = new SessionSubscriptionDataOptions
                        {
                            Metadata = metadata
                        };
                    }

                    var service = new Stripe.Checkout.SessionService();
                    checkoutSessionRequestStarted = true;
                    Stripe.Checkout.Session session = service.Create(options);
                    UpdateCheckoutReservation(db, conn, userID, reservationToken, session.Id, plan, galaxyID);

                    return session.Url;
                }
                catch
                {
                    // Keep the reservation if Stripe may have created a payable session
                    // but the database update failed. The short expiry prevents a duplicate
                    // checkout while avoiding deletion of a reservation we can no longer link.
                    if (reservationCreated && !checkoutSessionRequestStarted)
                    {
                        try
                        {
                            DeleteCheckoutReservation(db, conn, userID, reservationToken, plan, galaxyID);
                        }
                        catch (Exception cleanupEx)
                        {
                            SectorumApp.Instance.logToDisk($"Checkout reservation cleanup failed for user {userID}: {cleanupEx.Message}");
                        }
                    }
                    throw;
                }
                finally
                {
                    ReleaseCheckoutLock(conn, lockResource);
                }
            }
        }

        public string CreateStripePortalSession(long userID, string returnUrl)
        {
            InitializeStripe();
            
            var props = SectorumApp.Instance.galaxyManager.serverOps.GetServerProperties();
            returnUrl = returnUrl ?? GetRedirectUrl(props, "Stripe_BillingPortalReturnUrl", "StripeBillingPortalReturnUrl", "https://sectorum.net/billing/portal_return");
            ValidateRedirectUrl(returnUrl);

            string customerId = GetStripeCustomerID(userID);
            if (string.IsNullOrEmpty(customerId))
            {
                throw new Exception("No Stripe customer associated with this user.");
            }

            var options = new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = customerId,
                ReturnUrl = returnUrl,
            };

            var service = new Stripe.BillingPortal.SessionService();
            Stripe.BillingPortal.Session session = service.Create(options);

            return session.Url;
        }

        public bool HasActiveEntitlement(long userID, string entitlementKey)
        {
            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteStoredProcedure("GetUserEntitlements", new Dictionary<string, dynamic>
            {
                { "@UserID", userID }
            });

            foreach (DataRow row in dt.Rows)
            {
                string key = row["EntitlementKey"] != DBNull.Value ? (string)row["EntitlementKey"] : "";
                string status = row["Status"] != DBNull.Value ? (string)row["Status"] : "";
                DateTime? currentPeriodEnd = row["CurrentPeriodEnd"] != DBNull.Value
                    ? (DateTime?)row["CurrentPeriodEnd"]
                    : null;
                if (key.Equals(entitlementKey, StringComparison.OrdinalIgnoreCase)
                    && IsEntitlementActiveStatus(status, currentPeriodEnd))
                {
                    return true;
                }
            }
            return false;
        }

        public bool HasActiveGalaxyCosmeticEntitlement(long userID, long galaxyID, string cosmeticKey)
        {
            if (galaxyID <= 0 || string.IsNullOrEmpty(cosmeticKey))
                return false;

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteStoredProcedure("GetActiveGalaxyCosmeticEntitlement", new Dictionary<string, dynamic>
            {
                { "@UserID", userID },
                { "@GalaxyID", galaxyID },
                { "@CosmeticKey", cosmeticKey }
            });

            return dt.Rows.Count > 0;
        }

        public bool HasCustomLogoEntitlement(long userID, long galaxyID = 0)
        {
            // 1. Account-level subscription check (covers all galaxies)
            if (HasActiveEntitlement(userID, PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC))
                return true;

            // 2. Galaxy-specific cosmetic entitlement check (UserID + GalaxyID)
            if (galaxyID > 0)
            {
                return HasActiveGalaxyCosmeticEntitlement(userID, galaxyID, PlanRegistry.COSMETIC_CUSTOM_CORPORATION_LOGO);
            }

            return false;
        }

        public bool HasActiveUserCosmeticEntitlement(long userID, string cosmeticKey)
        {
            if (userID <= 0 || string.IsNullOrEmpty(cosmeticKey))
                return false;

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteStoredProcedure("GetActiveUserCosmeticEntitlement", new Dictionary<string, dynamic>
            {
                { "@UserID", userID },
                { "@CosmeticKey", cosmeticKey }
            });

            return dt.Rows.Count > 0;
        }

        public bool HasCustomPlayerPictureEntitlement(long userID)
        {
            if (userID <= 0)
                return false;

            SectorumUser user = SectorumApp.Instance.securityManager.GetUserByID(userID);
            if (user != null && user.isSuperAdmin)
                return true;

            // 1. Account-level subscription check (covers all galaxies)
            if (HasActiveEntitlement(userID, PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC))
                return true;

            // 2. Direct entitlement check (e.g. from bundle or direct grant)
            if (HasActiveEntitlement(userID, PlanRegistry.COSMETIC_CUSTOM_PLAYER_PICTURE))
                return true;

            // 3. Account-wide cosmetic entitlement check
            return HasActiveUserCosmeticEntitlement(userID, PlanRegistry.COSMETIC_CUSTOM_PLAYER_PICTURE);
        }

        public List<string> GetOwnedThemeKeys(long userID)
        {
            var owned = new List<string> { PlanRegistry.THEME_DARK_ELECTRIC };
            if (userID <= 0) return owned;

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL(@"
                SELECT CosmeticKey FROM dbo.UserCosmeticEntitlement
                WHERE UserID = @UserID AND Status = 'active' AND CosmeticKey LIKE 'theme_%'",
                new Dictionary<string, object>
                {
                    { "@UserID", userID }
                });

            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    string key = row["CosmeticKey"] != DBNull.Value ? (string)row["CosmeticKey"] : null;
                    string normalized = PlanRegistry.NormalizeThemeKey(key);
                    if (normalized != null && !owned.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                    {
                        owned.Add(normalized);
                    }
                }
            }

            return owned;
        }

        /// <summary>
        /// Single authoritative method for resolving a user's effective theme.
        /// Returns dark_electric if no preference exists, preference is invalid,
        /// or a non-admin user lacks an active entitlement for the selected premium theme.
        /// When persistFallback is true, invalid or revoked selections are corrected in the database.
        /// </summary>
        public string GetEffectiveSelectedTheme(long userID, bool persistFallback = true, bool isPrivilegedAdmin = false)
        {
            if (userID <= 0) return PlanRegistry.THEME_DARK_ELECTRIC;

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL("SELECT SelectedThemeKey FROM dbo.UserThemePreference WHERE UserID = @UserID", new Dictionary<string, object>
            {
                { "@UserID", userID }
            });

            if (dt == null || dt.Rows.Count == 0 || dt.Rows[0]["SelectedThemeKey"] == DBNull.Value)
                return PlanRegistry.THEME_DARK_ELECTRIC;

            string storedRaw = (string)dt.Rows[0]["SelectedThemeKey"];
            string normalized = PlanRegistry.NormalizeThemeKey(storedRaw);

            if (normalized == null || normalized.Equals(PlanRegistry.THEME_DARK_ELECTRIC, StringComparison.OrdinalIgnoreCase))
            {
                if (normalized == null && persistFallback)
                {
                    SetStoredThemePreference(userID, PlanRegistry.THEME_DARK_ELECTRIC);
                }
                return PlanRegistry.THEME_DARK_ELECTRIC;
            }

            // Premium selections require an entitlement unless the authenticated user is an admin.
            if (!isPrivilegedAdmin && !HasActiveUserCosmeticEntitlement(userID, normalized))
            {
                if (persistFallback)
                {
                    SetStoredThemePreference(userID, PlanRegistry.THEME_DARK_ELECTRIC);
                    SectorumApp.Instance.logToDisk($"GetEffectiveSelectedTheme: User {userID} lacks active entitlement for stored theme '{normalized}'; reset to dark_electric.");
                }
                return PlanRegistry.THEME_DARK_ELECTRIC;
            }

            return normalized;
        }

        public bool SetSelectedTheme(long userID, string themeKey, out string effectiveTheme, out string error, bool isPrivilegedAdmin = false)
        {
            error = null;
            effectiveTheme = PlanRegistry.THEME_DARK_ELECTRIC;

            if (userID <= 0)
            {
                error = "Invalid user.";
                return false;
            }

            string normalized = PlanRegistry.NormalizeThemeKey(themeKey);
            if (normalized == null)
            {
                error = "Unknown theme key.";
                effectiveTheme = GetEffectiveSelectedTheme(userID, isPrivilegedAdmin: isPrivilegedAdmin);
                return false;
            }

            if (normalized.Equals(PlanRegistry.THEME_DARK_ELECTRIC, StringComparison.OrdinalIgnoreCase))
            {
                SetStoredThemePreference(userID, PlanRegistry.THEME_DARK_ELECTRIC);
                effectiveTheme = PlanRegistry.THEME_DARK_ELECTRIC;
                return true;
            }

            if (!isPrivilegedAdmin && !HasActiveUserCosmeticEntitlement(userID, normalized))
            {
                error = "Theme not owned.";
                effectiveTheme = GetEffectiveSelectedTheme(userID, isPrivilegedAdmin: isPrivilegedAdmin);
                return false;
            }

            SetStoredThemePreference(userID, normalized);
            effectiveTheme = normalized;
            return true;
        }

        public void SetStoredThemePreference(long userID, string themeKey)
        {
            if (userID <= 0) return;
            string keyToStore = PlanRegistry.NormalizeThemeKey(themeKey) ?? PlanRegistry.THEME_DARK_ELECTRIC;

            DatabaseHelper db = new DatabaseHelper();
            string sql = @"
                IF EXISTS (SELECT 1 FROM dbo.UserThemePreference WHERE UserID = @UserID)
                BEGIN
                    UPDATE dbo.UserThemePreference
                    SET SelectedThemeKey = @SelectedThemeKey, UpdatedDate = GETDATE()
                    WHERE UserID = @UserID;
                END
                ELSE
                BEGIN
                    INSERT INTO dbo.UserThemePreference (UserID, SelectedThemeKey, UpdatedDate)
                    VALUES (@UserID, @SelectedThemeKey, GETDATE());
                END";

            db.ExecuteNonQuery(sql, new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@SelectedThemeKey", keyToStore }
            });
        }

        public string GetStripeCustomerID(long userID)
        {
            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteStoredProcedure("GetUserEntitlements", new Dictionary<string, dynamic>
            {
                { "@UserID", userID }
            });

            foreach (DataRow row in dt.Rows)
            {
                if (row["StripeCustomerID"] != DBNull.Value)
                {
                    string customerId = (string)row["StripeCustomerID"];
                    if (!string.IsNullOrEmpty(customerId))
                    {
                        return customerId;
                    }
                }
            }
            return null;
        }

        public void UpdateGalaxyBillingLock(long userID, bool isLocked)
        {
            DatabaseHelper db = new DatabaseHelper();
            string sql = "UPDATE Galaxy SET LockedForBilling = @Locked WHERE OwnerUserID = @OwnerUserID AND IsPrivateHosted = 1";
            db.ExecuteNonQuery(sql, new Dictionary<string, object>
            {
                { "@Locked", isLocked ? 1 : 0 },
                { "@OwnerUserID", userID }
            });

            // Invalidate cache
            SectorumApp.Instance.galaxyManager.galaxyOps.InvalidateHostedGalaxyCacheForUser(userID);
        }

        /// <summary>
        /// Creates entitlement records when a checkout session completes.
        /// Uses the PlanRegistry to determine which entitlements to create.
        /// For bundles, this creates multiple entitlement rows sharing the same StripeSubscriptionID.
        /// This must be called BEFORE SyncSubscriptionEntitlements on first checkout, because
        /// sync only updates existing rows.
        /// </summary>
        public void CreateEntitlementFromCheckout(long userID, string planKey, string subscriptionId, string customerId)
        {
            PlanDefinition plan = PlanRegistry.GetPlan(planKey);
            if (plan == null)
            {
                // Backward compatibility: unknown plan falls back to private_galaxy_basic
                SectorumApp.Instance.logToDisk($"CreateEntitlementFromCheckout: Unknown planKey '{planKey}', falling back to private_galaxy_basic.");
                plan = PlanRegistry.GetPlan(PlanRegistry.PLAN_PRIVATE_GALAXY_BASIC);
            }

            DatabaseHelper db = new DatabaseHelper();
            foreach (string entitlementKey in plan.EntitlementKeys)
            {
                db.ExecuteStoredProcedure("SaveUserEntitlement", new Dictionary<string, dynamic>
                {
                    { "@UserID", userID },
                    { "@EntitlementKey", entitlementKey },
                    { "@Source", "stripe" },
                    { "@StripeCustomerID", string.IsNullOrEmpty(customerId) ? (object)DBNull.Value : customerId },
                    { "@StripeSubscriptionID", string.IsNullOrEmpty(subscriptionId) ? (object)DBNull.Value : subscriptionId },
                    { "@Status", "active" },
                    { "@ProviderStatus", "active" }
                });
            }
        }

        /// <summary>
        /// Synchronizes entitlement records with live Stripe subscription status.
        ///
        /// When subscriptionId is provided (webhook context), ONLY syncs entitlement rows
        /// matching that specific StripeSubscriptionID. Lifecycle side effects (galaxy lock,
        /// logo expiration) are evaluated per-entitlement, not globally.
        ///
        /// When subscriptionId is null (admin force-sync, legacy), syncs ALL Stripe
        /// entitlements for the user for backward compatibility.
        ///
        /// Uses Stripe subscription metadata (planKey) as the authoritative plan identity
        /// for determining lifecycle behavior. Falls back to entitlement-key inference
        /// only for pre-registry subscriptions without metadata.
        /// </summary>
        public void SyncSubscriptionEntitlements(long userID, string subscriptionId = null)
        {
            InitializeStripe();
            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteStoredProcedure("GetUserEntitlements", new Dictionary<string, dynamic>
            {
                { "@UserID", userID }
            });

            var subService = new SubscriptionService();

            // Track lifecycle effects per-entitlement rather than globally
            bool hostingLapsed = false;
            bool hostingActive = false;
            bool syncFailed = false;

            foreach (DataRow row in dt.Rows)
            {
                // Skip non-Stripe (manual) entitlements — they are independent
                string source = row["Source"] != DBNull.Value ? (string)row["Source"] : "";
                if (!source.Equals("stripe", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (row["StripeSubscriptionID"] == DBNull.Value)
                    continue;

                string subId = (string)row["StripeSubscriptionID"];
                string entKey = (string)row["EntitlementKey"];

                if (string.IsNullOrEmpty(subId))
                    continue;

                // If a specific subscription was requested, only sync rows belonging to it
                if (!string.IsNullOrEmpty(subscriptionId) && !subId.Equals(subscriptionId, StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    var subscription = subService.Get(subId);
                    string newStatus = subscription.Status;
                    DateTime? currentPeriodEnd = subscription.CurrentPeriodEnd;

                    db.ExecuteStoredProcedure("SaveUserEntitlement", new Dictionary<string, dynamic>
                    {
                        { "@UserID", userID },
                        { "@EntitlementKey", entKey },
                        { "@Source", source },
                        { "@StripeCustomerID", subscription.CustomerId },
                        { "@StripeSubscriptionID", subscription.Id },
                        { "@Status", newStatus },
                        { "@ProviderStatus", newStatus },
                        { "@CurrentPeriodEnd", currentPeriodEnd.HasValue ? (object)currentPeriodEnd.Value : DBNull.Value }
                    });

                    // Determine if this entitlement specifically is lapsed.
                    // Only evaluate hosting lifecycle for private_galaxy_basic entitlements.
                    bool isLapsed = !IsEntitlementActiveStatus(newStatus, currentPeriodEnd);

                    // Track hosting-specific lifecycle per entitlement key.
                    // A SWARM lapse must NOT lock a private galaxy.
                    // A Hosting lapse must NOT revoke unrelated command_interface access.
                    if (entKey.Equals(PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC, StringComparison.OrdinalIgnoreCase))
                    {
                        if (isLapsed)
                            hostingLapsed = true;
                        else
                            hostingActive = true;
                    }
                    // command_interface lapse: no galaxy or logo side effects
                }
                catch (Exception ex)
                {
                    syncFailed = true;
                    SectorumApp.Instance.logToDisk($"SyncSubscriptionEntitlements: Failed to sync subscription {subId} for user {userID}: {ex.Message}");
                }
            }

            if (syncFailed)
            {
                throw new InvalidOperationException($"One or more Stripe subscriptions failed to sync for user {userID}.");
            }

            // Apply hosting-specific lifecycle effects only when private_galaxy_basic is affected
            if (hostingLapsed && !hostingActive)
            {
                UpdateGalaxyBillingLock(userID, true);

                // Trigger expiration logic for logos
                db.ExecuteNonQuery(@"
                    IF EXISTS(SELECT 1 FROM dbo.UserCorporationLogoProfile WHERE UserID = @UserID AND EntitlementExpiredDate IS NULL)
                    BEGIN
                        UPDATE dbo.UserCorporationLogoProfile
                        SET EntitlementExpiredDate = GETDATE(),
                            ScheduledDeletionDate = DATEADD(DAY, 30, GETDATE())
                        WHERE UserID = @UserID
                    END

                    -- Update player-scoped logo profiles only for galaxies where no active cosmetic entitlement exists
                    UPDATE p
                    SET p.EntitlementExpiredDate = GETDATE(),
                        p.ScheduledDeletionDate = DATEADD(DAY, 30, GETDATE())
                    FROM dbo.PlayerCorporationLogoProfile p
                    WHERE p.UserID = @UserID AND p.EntitlementExpiredDate IS NULL
                      AND NOT EXISTS (
                          SELECT 1 FROM dbo.GalaxyCosmeticEntitlement gce
                          WHERE gce.UserID = p.UserID AND gce.GalaxyID = p.GalaxyID
                            AND gce.CosmeticKey = 'custom_corporation_logo' AND gce.Status = 'active'
                      );",
                    new Dictionary<string, object> { { "@UserID", userID } });

                db.ExecuteNonQuery(@"
                    IF EXISTS (SELECT 1 FROM dbo.UserPlayerPictureProfile WHERE UserID = @UserID)
                    BEGIN
                        UPDATE dbo.UserPlayerPictureProfile
                        SET EntitlementExpiredDate = GETDATE(),
                            ScheduledDeletionDate = DATEADD(DAY, 30, GETDATE()),
                            CurrentRevision = CurrentRevision + 1,
                            UpdatedDate = GETDATE()
                        WHERE UserID = @UserID AND EntitlementExpiredDate IS NULL
                          AND NOT EXISTS (
                              SELECT 1 FROM dbo.UserCosmeticEntitlement
                              WHERE UserID = @UserID AND CosmeticKey = 'custom_player_picture' AND Status = 'active'
                          );
                    END
                    ELSE IF EXISTS (
                        SELECT 1 FROM dbo.UserPlayerPicture pic
                        WHERE pic.UserID = @UserID AND pic.FileStatus = 'Stored'
                    ) AND NOT EXISTS (
                        SELECT 1 FROM dbo.UserCosmeticEntitlement
                        WHERE UserID = @UserID AND CosmeticKey = 'custom_player_picture' AND Status = 'active'
                    )
                    BEGIN
                        INSERT INTO dbo.UserPlayerPictureProfile (UserID, CurrentRevision, EntitlementExpiredDate, ScheduledDeletionDate, UpdatedDate)
                        VALUES (@UserID, 1, GETDATE(), DATEADD(DAY, 30, GETDATE()), GETDATE());
                    END",
                    new Dictionary<string, object> { { "@UserID", userID } });
            }
            else if (hostingActive)
            {
                // At least one active private_galaxy_basic entitlement: unlock galaxy
                UpdateGalaxyBillingLock(userID, false);

                // Trigger renewal logic for logos
                db.ExecuteNonQuery(@"
                    IF EXISTS(SELECT 1 FROM dbo.UserCorporationLogoProfile WHERE UserID = @UserID AND ScheduledDeletionDate IS NOT NULL AND FilesDeletedDate IS NULL)
                    BEGIN
                    UPDATE dbo.UserCorporationLogoProfile
                    SET EntitlementExpiredDate = NULL,
                        ScheduledDeletionDate = NULL,
                        FilesDeletedDate = NULL
                    WHERE UserID = @UserID
                    END

                    UPDATE p
                    SET p.EntitlementExpiredDate = NULL,
                        p.ScheduledDeletionDate = NULL,
                        p.FilesDeletedDate = NULL
                    FROM dbo.PlayerCorporationLogoProfile p
                    WHERE p.UserID = @UserID AND p.ScheduledDeletionDate IS NOT NULL AND p.FilesDeletedDate IS NULL;",
                    new Dictionary<string, object> { { "@UserID", userID } });

                db.ExecuteNonQuery(@"
                    UPDATE dbo.UserPlayerPictureProfile
                    SET EntitlementExpiredDate = NULL,
                        ScheduledDeletionDate = NULL,
                        CurrentRevision = CurrentRevision + 1,
                        UpdatedDate = GETDATE()
                    WHERE UserID = @UserID AND ScheduledDeletionDate IS NOT NULL AND FilesDeletedDate IS NULL",
                    new Dictionary<string, object> { { "@UserID", userID } });
            }
            // If no hosting entitlements were synced (e.g. only command_interface changed), do nothing to galaxy/logos
        }

        /// <summary>
        /// Legacy method name preserved for backward compatibility with AdminController.ForceSyncEntitlements.
        /// Calls the new subscription-aware sync without a specific subscription filter.
        /// </summary>
        public void SyncUserEntitlements(long userID)
        {
            SyncSubscriptionEntitlements(userID, null);
        }

        /// <summary>
        /// Checks if the user has any active Stripe-backed subscription in the given billing family.
        /// Used to prevent overlapping subscriptions within the same family.
        /// </summary>
        public bool HasActiveSubscriptionInFamily(long userID, string billingFamily)
        {
            DatabaseHelper db = new DatabaseHelper();
            using (SqlConnection conn = db.GetDatabaseConnection())
            {
                conn.Open();
                return HasActiveSubscriptionInFamily(db, conn, userID, billingFamily);
            }
        }

        private bool HasActiveSubscriptionInFamily(DatabaseHelper db, SqlConnection conn, long userID, string billingFamily)
        {
            // Collect active Stripe entitlements and non-expired checkout reservations.
            // Manual grants do not block Stripe checkout.
            DataTable allDt = db.ExecuteStoredProcedure(conn, null, "GetUserEntitlements", new Dictionary<string, dynamic>
            {
                { "@UserID", userID }
            });

            var activeStripeEntitlementKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow row in allDt.Rows)
            {
                string source = row["Source"] != DBNull.Value ? (string)row["Source"] : "";
                bool isStripeEntitlement = source.Equals("stripe", StringComparison.OrdinalIgnoreCase);
                bool isCheckoutReservation = source.Equals(CheckoutReservationSource, StringComparison.OrdinalIgnoreCase);
                if (!isStripeEntitlement && !isCheckoutReservation)
                    continue;

                string entKey = row["EntitlementKey"] != DBNull.Value ? (string)row["EntitlementKey"] : "";
                string status = row["Status"] != DBNull.Value ? (string)row["Status"] : "";
                DateTime? cpEnd = row["CurrentPeriodEnd"] != DBNull.Value ? (DateTime?)row["CurrentPeriodEnd"] : null;

                bool isActive = (isStripeEntitlement && IsEntitlementActiveStatus(status, cpEnd))
                    || (isCheckoutReservation && cpEnd.HasValue && cpEnd.Value > DateTime.Now);

                if (isActive)
                {
                    activeStripeEntitlementKeys.Add(entKey);
                }
            }

            // Check if any active Stripe entitlement belongs to a plan in the target billing family
            var familyPlans = PlanRegistry.GetPlansByBillingFamily(billingFamily);
            foreach (var plan in familyPlans)
            {
                foreach (var entKey in plan.EntitlementKeys)
                {
                    if (activeStripeEntitlementKeys.Contains(entKey))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Returns the single active/inactive status rule used by authorization,
        /// checkout duplicate protection, and Stripe lifecycle synchronization.
        /// </summary>
        public static bool IsEntitlementActiveStatus(string status, DateTime? currentPeriodEnd)
        {
            if (string.Equals(status, "active", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "trialing", StringComparison.OrdinalIgnoreCase))
            {
                // Manual grants and Stripe subscriptions both carry an optional
                // period end. A populated end date is authoritative, even when
                // the provider status has not been refreshed yet.
                return !currentPeriodEnd.HasValue || currentPeriodEnd.Value > DateTime.Now;
            }

            return string.Equals(status, "canceled", StringComparison.OrdinalIgnoreCase)
                && currentPeriodEnd.HasValue
                && currentPeriodEnd.Value > DateTime.Now;
        }

        /// <summary>
        /// Returns the status an operator or client should display after applying
        /// the entitlement period end to a provider status.
        /// </summary>
        public static string GetEffectiveEntitlementStatus(string status, DateTime? currentPeriodEnd)
        {
            if ((string.Equals(status, "active", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(status, "trialing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(status, "canceled", StringComparison.OrdinalIgnoreCase))
                && currentPeriodEnd.HasValue
                && currentPeriodEnd.Value <= DateTime.Now)
            {
                return "inactive";
            }

            return status;
        }

        private bool TryAcquireCheckoutLock(SqlConnection conn, string resource)
        {
            using (SqlCommand cmd = new SqlCommand(@"
DECLARE @Result INT;
EXEC @Result = sp_getapplock
    @Resource = @Resource,
    @LockMode = 'Exclusive',
    @LockOwner = 'Session',
    @LockTimeout = @LockTimeout,
    @DbPrincipal = 'public';
SELECT @Result;", conn))
            {
                cmd.Parameters.AddWithValue("@Resource", resource);
                cmd.Parameters.AddWithValue("@LockTimeout", CheckoutLockTimeoutMilliseconds);
                int result = Convert.ToInt32(cmd.ExecuteScalar());
                return result >= 0;
            }
        }

        private bool HasPendingGalaxyCosmeticCheckout(DatabaseHelper db, SqlConnection conn, long userID, long galaxyID, string cosmeticKey)
        {
            object result = db.ExecuteScalar(conn, null, @"
SELECT COUNT(*)
FROM dbo.GalaxyCosmeticEntitlement
WHERE UserID = @UserID
  AND GalaxyID = @GalaxyID
  AND CosmeticKey = @CosmeticKey
  AND Source = @Source
  AND Status = 'pending'
  AND UpdatedDate > DATEADD(MINUTE, -@ReservationMinutes, GETDATE())", new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@GalaxyID", galaxyID },
                { "@CosmeticKey", cosmeticKey },
                { "@Source", CheckoutReservationSource },
                { "@ReservationMinutes", CheckoutReservationMinutes }
            });

            return Convert.ToInt32(result) > 0;
        }

        private bool HasPendingUserCosmeticCheckout(DatabaseHelper db, SqlConnection conn, long userID, string cosmeticKey)
        {
            object result = db.ExecuteScalar(conn, null, @"
SELECT COUNT(*)
FROM dbo.UserCosmeticEntitlement
WHERE UserID = @UserID
  AND CosmeticKey = @CosmeticKey
  AND Source = @Source
  AND Status = 'pending'
  AND UpdatedDate > DATEADD(MINUTE, -@ReservationMinutes, GETDATE())", new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@CosmeticKey", cosmeticKey },
                { "@Source", CheckoutReservationSource },
                { "@ReservationMinutes", CheckoutReservationMinutes }
            });

            return Convert.ToInt32(result) > 0;
        }

        private void ReleaseCheckoutLock(SqlConnection conn, string resource)
        {
            try
            {
                using (SqlCommand cmd = new SqlCommand(@"
EXEC sp_releaseapplock
    @Resource = @Resource,
    @LockOwner = 'Session',
    @DbPrincipal = 'public';", conn))
                {
                    cmd.Parameters.AddWithValue("@Resource", resource);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                // Closing the session also releases a session-owned application lock.
                SectorumApp.Instance.logToDisk($"ReleaseCheckoutLock failed for {resource}: {ex.Message}");
            }
        }

        private void CreateCheckoutReservation(DatabaseHelper db, SqlConnection conn, long userID, PlanDefinition plan, string reservationToken, long galaxyID = 0)
        {
            if (plan.IsGalaxyScoped && galaxyID > 0)
            {
                db.ExecuteStoredProcedure(conn, null, "SaveGalaxyCosmeticEntitlement", new Dictionary<string, dynamic>
                {
                    { "@UserID", userID },
                    { "@GalaxyID", galaxyID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@Source", CheckoutReservationSource },
                    { "@StripeCustomerID", DBNull.Value },
                    { "@StripeCheckoutSessionID", reservationToken },
                    { "@StripePaymentIntentID", DBNull.Value },
                    { "@Status", "pending" }
                });

                // Do not let a refund for an earlier purchase revoke this pending repurchase.
                db.ExecuteNonQuery(conn, null, @"
UPDATE dbo.GalaxyCosmeticEntitlement
SET StripeCustomerID = NULL,
    StripePaymentIntentID = NULL,
    UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND GalaxyID = @GalaxyID
  AND CosmeticKey = @CosmeticKey
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@UserID", userID },
                    { "@GalaxyID", galaxyID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@ReservationToken", reservationToken }
                });
            }
            else if (!plan.IsGalaxyScoped && !plan.IsRecurring)
            {
                db.ExecuteStoredProcedure(conn, null, "SaveUserCosmeticEntitlement", new Dictionary<string, dynamic>
                {
                    { "@UserID", userID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@Source", CheckoutReservationSource },
                    { "@StripeCustomerID", DBNull.Value },
                    { "@StripeCheckoutSessionID", reservationToken },
                    { "@StripePaymentIntentID", DBNull.Value },
                    { "@Status", "pending" }
                });

                // Do not let a refund for an earlier purchase revoke this pending repurchase.
                db.ExecuteNonQuery(conn, null, @"
UPDATE dbo.UserCosmeticEntitlement
SET StripeCustomerID = NULL,
    StripePaymentIntentID = NULL,
    UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND CosmeticKey = @CosmeticKey
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@UserID", userID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@ReservationToken", reservationToken }
                });
            }
            else
            {
                db.ExecuteStoredProcedure(conn, null, "SaveUserEntitlement", new Dictionary<string, dynamic>
                {
                    { "@UserID", userID },
                    { "@EntitlementKey", plan.EntitlementKeys[0] },
                    { "@Source", CheckoutReservationSource },
                    { "@StripeCustomerID", DBNull.Value },
                    { "@StripeSubscriptionID", DBNull.Value },
                    { "@StripeCheckoutSessionID", reservationToken },
                    { "@Status", "pending" },
                    { "@ProviderStatus", "pending" },
                    { "@CurrentPeriodEnd", DateTime.Now.AddMinutes(CheckoutReservationMinutes) }
                });
            }
        }

        private void UpdateCheckoutReservation(DatabaseHelper db, SqlConnection conn, long userID, string reservationToken, string sessionID, PlanDefinition plan = null, long galaxyID = 0)
        {
            if (plan != null && plan.IsGalaxyScoped && galaxyID > 0)
            {
                int rowsUpdated = db.ExecuteNonQuery(conn, null, @"
UPDATE GalaxyCosmeticEntitlement
SET StripeCheckoutSessionID = @SessionID,
    UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND GalaxyID = @GalaxyID
  AND CosmeticKey = @CosmeticKey
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@SessionID", sessionID },
                    { "@UserID", userID },
                    { "@GalaxyID", galaxyID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@ReservationToken", reservationToken }
                });

                if (rowsUpdated != 1)
                {
                    throw new InvalidOperationException("Failed to persist the Stripe checkout reservation for galaxy cosmetic.");
                }
            }
            else if (plan != null && !plan.IsGalaxyScoped && !plan.IsRecurring)
            {
                int rowsUpdated = db.ExecuteNonQuery(conn, null, @"
UPDATE dbo.UserCosmeticEntitlement
SET StripeCheckoutSessionID = @SessionID,
    UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND CosmeticKey = @CosmeticKey
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@SessionID", sessionID },
                    { "@UserID", userID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@ReservationToken", reservationToken }
                });

                if (rowsUpdated != 1)
                {
                    throw new InvalidOperationException("Failed to persist the Stripe checkout reservation for user cosmetic.");
                }
            }
            else
            {
                int rowsUpdated = db.ExecuteNonQuery(conn, null, @"
UPDATE UserEntitlement
SET StripeCheckoutSessionID = @SessionID,
    UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND Source = @Source
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@SessionID", sessionID },
                    { "@UserID", userID },
                    { "@Source", CheckoutReservationSource },
                    { "@ReservationToken", reservationToken }
                });

                if (rowsUpdated != 1)
                {
                    throw new InvalidOperationException("Failed to persist the Stripe checkout reservation.");
                }
            }
        }

        private void DeleteCheckoutReservation(DatabaseHelper db, SqlConnection conn, long userID, string reservationToken, PlanDefinition plan = null, long galaxyID = 0)
        {
            if (plan != null && plan.IsGalaxyScoped && galaxyID > 0)
            {
                db.ExecuteNonQuery(conn, null, @"
UPDATE GalaxyCosmeticEntitlement
SET Status = 'canceled', UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND GalaxyID = @GalaxyID
  AND CosmeticKey = @CosmeticKey
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@UserID", userID },
                    { "@GalaxyID", galaxyID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@ReservationToken", reservationToken }
                });
            }
            else if (plan != null && !plan.IsGalaxyScoped && !plan.IsRecurring)
            {
                db.ExecuteNonQuery(conn, null, @"
UPDATE dbo.UserCosmeticEntitlement
SET Status = 'canceled', UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND CosmeticKey = @CosmeticKey
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@UserID", userID },
                    { "@CosmeticKey", plan.EntitlementKeys[0] },
                    { "@ReservationToken", reservationToken }
                });
            }
            else
            {
                db.ExecuteNonQuery(conn, null, @"
DELETE FROM UserEntitlement
WHERE UserID = @UserID
  AND Source = @Source
  AND StripeCheckoutSessionID = @ReservationToken", new Dictionary<string, object>
                {
                    { "@UserID", userID },
                    { "@Source", CheckoutReservationSource },
                    { "@ReservationToken", reservationToken }
                });
            }
        }

        public void ReleaseCheckoutReservation(long userID, string sessionID)
        {
            ReleaseCheckoutReservation(userID, sessionID, null);
        }

        public void ReleaseCheckoutReservation(long userID, string sessionID, string reservationToken)
        {
            if (string.IsNullOrEmpty(sessionID) && string.IsNullOrEmpty(reservationToken))
                return;

            DatabaseHelper db = new DatabaseHelper();
            db.ExecuteNonQuery(@"
DELETE FROM UserEntitlement
WHERE UserID = @UserID
  AND Source = @Source
  AND (StripeCheckoutSessionID = @SessionID OR StripeCheckoutSessionID = @ReservationToken)", new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@Source", CheckoutReservationSource },
                { "@SessionID", sessionID ?? string.Empty },
                { "@ReservationToken", reservationToken ?? string.Empty }
            });

            // If a GalaxyCosmeticEntitlement reservation was pending, update it to canceled
            db.ExecuteNonQuery(@"
UPDATE GalaxyCosmeticEntitlement
SET Status = 'canceled', UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND Status = 'pending'
  AND (StripeCheckoutSessionID = @SessionID OR StripeCheckoutSessionID = @ReservationToken)", new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@SessionID", sessionID ?? string.Empty },
                { "@ReservationToken", reservationToken ?? string.Empty }
            });

            // If a UserCosmeticEntitlement reservation was pending, update it to canceled
            db.ExecuteNonQuery(@"
UPDATE dbo.UserCosmeticEntitlement
SET Status = 'canceled', UpdatedDate = GETDATE()
WHERE UserID = @UserID
  AND Status = 'pending'
  AND (StripeCheckoutSessionID = @SessionID OR StripeCheckoutSessionID = @ReservationToken)", new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@SessionID", sessionID ?? string.Empty },
                { "@ReservationToken", reservationToken ?? string.Empty }
            });
        }

        /// <summary>
        /// Fulfills a standalone galaxy cosmetic purchase (e.g. $0.99 Custom Corporation Logo).
        /// Persists entitlement as active for UserID + GalaxyID, cancels scheduled profile deletion,
        /// and records the payment intent and checkout session.
        /// </summary>
        public void FulfillGalaxyCosmeticCheckout(long userID, long galaxyID, string cosmeticKey, string customerId, string checkoutSessionId, string paymentIntentId)
        {
            DatabaseHelper db = new DatabaseHelper();
            db.ExecuteStoredProcedure("SaveGalaxyCosmeticEntitlement", new Dictionary<string, dynamic>
            {
                { "@UserID", userID },
                { "@GalaxyID", galaxyID },
                { "@CosmeticKey", cosmeticKey },
                { "@Source", "stripe" },
                { "@StripeCustomerID", (object)customerId ?? DBNull.Value },
                { "@StripeCheckoutSessionID", (object)checkoutSessionId ?? DBNull.Value },
                { "@StripePaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                { "@Status", "active" }
            });

            // Reactivation or repurchase: clear any scheduled deletion on player logo profile
            db.ExecuteNonQuery(@"
                UPDATE dbo.PlayerCorporationLogoProfile
                SET ScheduledDeletionDate = NULL, EntitlementExpiredDate = NULL,
                    FilesDeletedDate = NULL, UpdatedDate = GETDATE()
                WHERE GalaxyID = @GalaxyID AND UserID = @UserID",
                new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@UserID", userID }
                });

            SectorumApp.Instance.logToDisk($"FulfillGalaxyCosmeticCheckout: Granted active cosmetic '{cosmeticKey}' to User {userID} for Galaxy {galaxyID}");
        }

        public void RecordUserCosmeticCharge(long userID, string cosmeticKey, string paymentIntentId, string chargeId, long? amountMinorUnits, string currency, string stripeEventId)
        {
            if (userID <= 0 || string.IsNullOrEmpty(cosmeticKey) || string.IsNullOrEmpty(paymentIntentId))
                return;

            DatabaseHelper db = new DatabaseHelper();
            db.ExecuteNonQuery(@"
                IF NOT EXISTS (SELECT 1 FROM dbo.UserCosmeticPurchaseHistory WHERE StripeEventID = @EventID)
                BEGIN
                    INSERT INTO dbo.UserCosmeticPurchaseHistory (
                        UserID, CosmeticKey, Action, StripePaymentIntentID, StripeChargeID,
                        StripeEventID, AmountMinorUnits, Currency, Notes, CreatedDate
                    )
                    VALUES (
                        @UserID, @CosmeticKey, 'charge_succeeded', @PaymentIntentID, @ChargeID,
                        @EventID, @Amount, @Currency, 'Stripe payment intent succeeded', GETDATE()
                    );
                END", new Dictionary<string, object>
            {
                { "@UserID", userID },
                { "@CosmeticKey", cosmeticKey },
                { "@PaymentIntentID", paymentIntentId },
                { "@ChargeID", (object)chargeId ?? DBNull.Value },
                { "@EventID", (object)stripeEventId ?? DBNull.Value },
                { "@Amount", (object)amountMinorUnits ?? DBNull.Value },
                { "@Currency", (object)currency ?? DBNull.Value }
            });
        }

        public void RecordUserCosmeticPaymentEvent(
            string paymentIntentId,
            string checkoutSessionId,
            string action,
            string chargeId,
            long? amountMinorUnits,
            long? amountRefundedMinorUnits,
            string currency,
            string stripeEventId,
            string notes,
            long? fallbackUserID = null,
            string fallbackCosmeticKey = null)
        {
            if (string.IsNullOrEmpty(stripeEventId))
                return;

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL(@"
                SELECT TOP 1 UserID, CosmeticKey, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID
                FROM dbo.UserCosmeticEntitlement
                WHERE (StripePaymentIntentID = @PaymentIntentID AND @PaymentIntentID IS NOT NULL AND @PaymentIntentID <> '')
                   OR (StripeCheckoutSessionID = @CheckoutSessionID AND @CheckoutSessionID IS NOT NULL AND @CheckoutSessionID <> '')
                UNION ALL
                SELECT TOP 1 UserID, CosmeticKey, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID
                FROM dbo.UserCosmeticPurchaseHistory
                WHERE NOT EXISTS (
                    SELECT 1 FROM dbo.UserCosmeticEntitlement
                    WHERE (StripePaymentIntentID = @PaymentIntentID AND @PaymentIntentID IS NOT NULL AND @PaymentIntentID <> '')
                       OR (StripeCheckoutSessionID = @CheckoutSessionID AND @CheckoutSessionID IS NOT NULL AND @CheckoutSessionID <> '')
                )
                  AND ((StripePaymentIntentID = @PaymentIntentID AND @PaymentIntentID IS NOT NULL AND @PaymentIntentID <> '')
                       OR (StripeCheckoutSessionID = @CheckoutSessionID AND @CheckoutSessionID IS NOT NULL AND @CheckoutSessionID <> ''))
                ORDER BY UserID", new Dictionary<string, object>
            {
                { "@PaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                { "@CheckoutSessionID", (object)checkoutSessionId ?? DBNull.Value }
            });

            if (dt.Rows.Count == 0)
            {
                if (!fallbackUserID.HasValue || fallbackUserID.Value <= 0 || string.IsNullOrEmpty(fallbackCosmeticKey))
                    return;

                db.ExecuteNonQuery(@"
                    IF NOT EXISTS (SELECT 1 FROM dbo.UserCosmeticPurchaseHistory WHERE StripeEventID = @EventID)
                    BEGIN
                        INSERT INTO dbo.UserCosmeticPurchaseHistory (
                            UserID, CosmeticKey, Action, StripePaymentIntentID, StripeChargeID,
                            StripeEventID, AmountMinorUnits, AmountRefundedMinorUnits, Currency, Notes, CreatedDate
                        )
                        VALUES (
                            @UserID, @CosmeticKey, @Action, @PaymentIntentID, @ChargeID,
                            @EventID, @Amount, @AmountRefunded, @Currency, @Notes, GETDATE()
                        )
                    END", new Dictionary<string, object>
                {
                    { "@UserID", fallbackUserID.Value },
                    { "@CosmeticKey", fallbackCosmeticKey },
                    { "@Action", action },
                    { "@PaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                    { "@ChargeID", (object)chargeId ?? DBNull.Value },
                    { "@EventID", stripeEventId },
                    { "@Amount", (object)amountMinorUnits ?? DBNull.Value },
                    { "@AmountRefunded", (object)amountRefundedMinorUnits ?? DBNull.Value },
                    { "@Currency", (object)currency ?? DBNull.Value },
                    { "@Notes", (object)notes ?? DBNull.Value }
                });
                return;
            }

            DataRow row = dt.Rows[0];
            db.ExecuteNonQuery(@"
                IF NOT EXISTS (SELECT 1 FROM dbo.UserCosmeticPurchaseHistory WHERE StripeEventID = @EventID)
                BEGIN
                    INSERT INTO dbo.UserCosmeticPurchaseHistory (
                        UserID, CosmeticKey, Action, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID,
                        StripeChargeID, StripeEventID, AmountMinorUnits, AmountRefundedMinorUnits, Currency, Notes, CreatedDate
                    )
                    VALUES (
                        @UserID, @CosmeticKey, @Action, @CustomerID, @SessionID, @PaymentIntentID,
                        @ChargeID, @EventID, @Amount, @AmountRefunded, @Currency, @Notes, GETDATE()
                    )
                END", new Dictionary<string, object>
            {
                { "@UserID", row["UserID"] },
                { "@CosmeticKey", row["CosmeticKey"] },
                { "@Action", action },
                { "@CustomerID", row["StripeCustomerID"] },
                { "@SessionID", row["StripeCheckoutSessionID"] },
                { "@PaymentIntentID", row["StripePaymentIntentID"] },
                { "@ChargeID", (object)chargeId ?? DBNull.Value },
                { "@EventID", stripeEventId },
                { "@Amount", (object)amountMinorUnits ?? DBNull.Value },
                { "@AmountRefunded", (object)amountRefundedMinorUnits ?? DBNull.Value },
                { "@Currency", (object)currency ?? DBNull.Value },
                { "@Notes", (object)notes ?? DBNull.Value }
            });
        }

        /// <summary>
        /// Revokes or refunds a galaxy cosmetic entitlement due to a Stripe refund or lost dispute.
        /// If the user holds an active hosting subscription, their effective logo access is preserved.
        /// Otherwise, removes corporation logo assignments in that galaxy and schedules player logos for 30-day deletion.
        /// </summary>
        public void RevokeGalaxyCosmeticEntitlement(string paymentIntentId, string checkoutSessionId, string newStatus = "refunded", string reason = "")
        {
            DatabaseHelper db = new DatabaseHelper();
            string findSql = @"
                SELECT GalaxyCosmeticEntitlementID, UserID, GalaxyID, CosmeticKey, Status
                FROM dbo.GalaxyCosmeticEntitlement
                WHERE (StripePaymentIntentID = @PaymentIntentID AND @PaymentIntentID IS NOT NULL AND @PaymentIntentID <> '')
                   OR (StripeCheckoutSessionID = @CheckoutSessionID AND @CheckoutSessionID IS NOT NULL AND @CheckoutSessionID <> '')";

            DataTable dt = db.ExecuteSQL(findSql, new Dictionary<string, object>
            {
                { "@PaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                { "@CheckoutSessionID", (object)checkoutSessionId ?? DBNull.Value }
            });

            if (dt.Rows.Count == 0)
            {
                SectorumApp.Instance.logToDisk($"RevokeGalaxyCosmeticEntitlement: No cosmetic entitlement found for PaymentIntent '{paymentIntentId}' / Session '{checkoutSessionId}'");
                return;
            }

            foreach (DataRow row in dt.Rows)
            {
                long entitlementId = (long)row["GalaxyCosmeticEntitlementID"];
                long userId = (long)row["UserID"];
                long galaxyId = (long)row["GalaxyID"];
                string cosmeticKey = (string)row["CosmeticKey"];

                db.ExecuteNonQuery(@"
                    UPDATE dbo.GalaxyCosmeticEntitlement
                    SET Status = @Status, UpdatedDate = GETDATE()
                    WHERE GalaxyCosmeticEntitlementID = @EntitlementID",
                    new Dictionary<string, object>
                    {
                        { "@Status", newStatus },
                        { "@EntitlementID", entitlementId }
                    });

                SectorumApp.Instance.logToDisk($"RevokeGalaxyCosmeticEntitlement: Entitlement {entitlementId} for User {userId}, Galaxy {galaxyId} set to '{newStatus}'. Reason: {reason}");

                // Check if user has active hosting subscription override
                bool hasSub = HasActiveEntitlement(userId, PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC);
                if (!hasSub)
                {
                    // Clear Corporation.CustomLogoID for corporations in this galaxy owned by players belonging to this user
                    string clearCorpSql = @"
                        UPDATE c
                        SET c.CustomLogoID = NULL, c.CustomLogoUserID = NULL, c.CustomLogoAppliedDate = NULL
                        FROM dbo.Corporation c
                        INNER JOIN dbo.Player p ON c.OwningPlayerID = p.PlayerID AND c.GalaxyID = p.GalaxyID
                        WHERE p.UserID = @UserID AND c.GalaxyID = @GalaxyID";

                    db.ExecuteNonQuery(clearCorpSql, new Dictionary<string, object>
                    {
                        { "@UserID", userId },
                        { "@GalaxyID", galaxyId }
                    });

                    // Schedule player-scoped logo deletion after 30-day grace period
                    string scheduleSql = @"
                        UPDATE dbo.PlayerCorporationLogoProfile
                        SET ScheduledDeletionDate = DATEADD(DAY, 30, GETDATE()),
                            EntitlementExpiredDate = GETDATE(),
                            UpdatedDate = GETDATE()
                        WHERE GalaxyID = @GalaxyID AND UserID = @UserID AND ScheduledDeletionDate IS NULL";

                    db.ExecuteNonQuery(scheduleSql, new Dictionary<string, object>
                    {
                        { "@UserID", userId },
                        { "@GalaxyID", galaxyId }
                    });

                    Sectorum.Controllers.LogoController.InvalidateLogoCacheForUser(userId);
                }
            }
        }

        /// <summary>
        /// Fulfills an account-wide cosmetic purchase (e.g. $1.00 Custom Player / Commander Picture).
        /// Persists entitlement as active for UserID, cancels scheduled profile deletion,
        /// increments CurrentRevision in UserPlayerPictureProfile to bust caches,
        /// and records the payment intent and checkout session.
        /// </summary>
        public void FulfillUserCosmeticCheckout(long userID, string cosmeticKey, string customerId, string checkoutSessionId, string paymentIntentId, long? amountMinorUnits = null, string currency = null, string stripeEventId = null)
        {
            DatabaseHelper db = new DatabaseHelper();
            db.ExecuteStoredProcedure("SaveUserCosmeticEntitlement", new Dictionary<string, dynamic>
            {
                { "@UserID", userID },
                { "@CosmeticKey", cosmeticKey },
                { "@Source", "stripe" },
                { "@StripeCustomerID", (object)customerId ?? DBNull.Value },
                { "@StripeCheckoutSessionID", (object)checkoutSessionId ?? DBNull.Value },
                { "@StripePaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                { "@Status", "active" },
                { "@AmountMinorUnits", (object)amountMinorUnits ?? DBNull.Value },
                { "@Currency", (object)currency ?? DBNull.Value },
                { "@StripeEventID", (object)stripeEventId ?? DBNull.Value }
            });

            if (cosmeticKey.Equals(PlanRegistry.COSMETIC_CUSTOM_PLAYER_PICTURE, StringComparison.OrdinalIgnoreCase) ||
                cosmeticKey.Equals(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE, StringComparison.OrdinalIgnoreCase))
            {
                // A refund or lost dispute can be delivered before checkout.session.completed.
                // Do not clear an existing grace schedule unless some current access source remains.
                if (!HasCustomPlayerPictureEntitlement(userID))
                {
                    SectorumApp.Instance.logToDisk($"FulfillUserCosmeticCheckout: Payment for '{cosmeticKey}' was already revoked; User {userID} remains without cosmetic access.");
                    return;
                }

                // Reactivation or repurchase: clear any scheduled deletion on player picture profile and bump revision
                db.ExecuteNonQuery(@"
                    IF EXISTS (SELECT 1 FROM dbo.UserPlayerPictureProfile WHERE UserID = @UserID)
                    BEGIN
                        UPDATE dbo.UserPlayerPictureProfile
                        SET ScheduledDeletionDate = NULL, EntitlementExpiredDate = NULL,
                            FilesDeletedDate = NULL, CurrentRevision = CurrentRevision + 1, UpdatedDate = GETDATE()
                        WHERE UserID = @UserID;
                    END
                    ELSE
                    BEGIN
                        INSERT INTO dbo.UserPlayerPictureProfile (UserID, CurrentRevision, UpdatedDate)
                        VALUES (@UserID, 1, GETDATE());
                    END",
                    new Dictionary<string, object>
                    {
                        { "@UserID", userID }
                    });
            }

            SectorumApp.Instance.logToDisk($"FulfillUserCosmeticCheckout: Granted active cosmetic '{cosmeticKey}' to User {userID}");
        }

        /// <summary>
        /// Revokes or refunds an account-wide cosmetic entitlement due to a Stripe refund or lost dispute.
        /// If the user holds an active hosting subscription, their effective picture access is preserved.
        /// Otherwise, schedules player pictures for 30-day deletion grace period and bumps CurrentRevision.
        /// IMPORTANT: Approved pictures remain ModerationStatus = 'Approved' and are NOT changed to 'Hidden'.
        /// Admin-hidden pictures remain 'Hidden'.
        /// </summary>
        public void RevokeUserCosmeticEntitlement(
            string paymentIntentId,
            string checkoutSessionId,
            string newStatus = "refunded",
            string reason = "",
            string chargeId = null,
            long? amountMinorUnits = null,
            long? amountRefundedMinorUnits = null,
            string currency = null,
            string stripeEventId = null,
            long? fallbackUserID = null,
            string fallbackCosmeticKey = null)
        {
            DatabaseHelper db = new DatabaseHelper();
            string findSql = @"
                SELECT UserCosmeticEntitlementID, UserID, CosmeticKey, Status
                FROM dbo.UserCosmeticEntitlement
                WHERE (StripePaymentIntentID = @PaymentIntentID AND @PaymentIntentID IS NOT NULL AND @PaymentIntentID <> '')
                   OR (StripeCheckoutSessionID = @CheckoutSessionID AND @CheckoutSessionID IS NOT NULL AND @CheckoutSessionID <> '')";

            DataTable dt = db.ExecuteSQL(findSql, new Dictionary<string, object>
            {
                { "@PaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                { "@CheckoutSessionID", (object)checkoutSessionId ?? DBNull.Value }
            });

            if (dt.Rows.Count == 0)
            {
                DataTable history = db.ExecuteSQL(@"
                    SELECT TOP 1 PurchaseHistoryID, UserID, CosmeticKey, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID
                    FROM dbo.UserCosmeticPurchaseHistory
                    WHERE (StripePaymentIntentID = @PaymentIntentID AND @PaymentIntentID IS NOT NULL AND @PaymentIntentID <> '')
                       OR (StripeCheckoutSessionID = @CheckoutSessionID AND @CheckoutSessionID IS NOT NULL AND @CheckoutSessionID <> '')
                    ORDER BY CreatedDate DESC, PurchaseHistoryID DESC", new Dictionary<string, object>
                {
                    { "@PaymentIntentID", (object)paymentIntentId ?? DBNull.Value },
                    { "@CheckoutSessionID", (object)checkoutSessionId ?? DBNull.Value }
                });

                if (history.Rows.Count > 0)
                {
                    DataRow prior = history.Rows[0];
                    db.ExecuteNonQuery(@"
                        IF @EventID IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.UserCosmeticPurchaseHistory WHERE StripeEventID = @EventID)
                        BEGIN
                            INSERT INTO dbo.UserCosmeticPurchaseHistory (
                                UserID, CosmeticKey, Action, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID,
                                StripeChargeID, StripeEventID, AmountMinorUnits, AmountRefundedMinorUnits, Currency, Notes, CreatedDate
                            )
                            VALUES (
                                @UserID, @CosmeticKey, @Action, @CustomerID, @SessionID, @PaymentIntentID,
                                @ChargeID, @EventID, @Amount, @AmountRefunded, @Currency, @Notes, GETDATE()
                            )
                        END", new Dictionary<string, object>
                    {
                        { "@UserID", prior["UserID"] },
                        { "@CosmeticKey", prior["CosmeticKey"] },
                        { "@Action", newStatus },
                        { "@CustomerID", prior["StripeCustomerID"] },
                        { "@SessionID", prior["StripeCheckoutSessionID"] },
                        { "@PaymentIntentID", prior["StripePaymentIntentID"] },
                        { "@ChargeID", (object)chargeId ?? DBNull.Value },
                        { "@EventID", (object)stripeEventId ?? DBNull.Value },
                        { "@Amount", (object)amountMinorUnits ?? DBNull.Value },
                        { "@AmountRefunded", (object)amountRefundedMinorUnits ?? DBNull.Value },
                        { "@Currency", (object)currency ?? DBNull.Value },
                        { "@Notes", reason ?? "Stripe revocation/refund for a prior purchase" }
                    });
                    SectorumApp.Instance.logToDisk($"RevokeUserCosmeticEntitlement: Recorded {newStatus} for prior payment {paymentIntentId}; current entitlement was not changed.");
                    return;
                }

                if (fallbackUserID.HasValue && fallbackUserID.Value > 0 && !string.IsNullOrEmpty(fallbackCosmeticKey))
                {
                    RecordUserCosmeticPaymentEvent(
                        paymentIntentId, checkoutSessionId, newStatus, chargeId, amountMinorUnits,
                        amountRefundedMinorUnits, currency, stripeEventId, reason,
                        fallbackUserID, fallbackCosmeticKey);
                }

                SectorumApp.Instance.logToDisk($"RevokeUserCosmeticEntitlement: No cosmetic entitlement or payment history found for PaymentIntent '{paymentIntentId}' / Session '{checkoutSessionId}'");
                return;
            }

            foreach (DataRow row in dt.Rows)
            {
                long entitlementId = (long)row["UserCosmeticEntitlementID"];
                long userId = (long)row["UserID"];
                string cosmeticKey = (string)row["CosmeticKey"];

                db.ExecuteNonQuery(@"
                    UPDATE dbo.UserCosmeticEntitlement
                    SET Status = @Status, UpdatedDate = GETDATE()
                    WHERE UserCosmeticEntitlementID = @EntitlementID",
                    new Dictionary<string, object>
                    {
                        { "@Status", newStatus },
                        { "@EntitlementID", entitlementId }
                    });

                // Record in audit log
                db.ExecuteNonQuery(@"
                    IF @EventID IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.UserCosmeticPurchaseHistory WHERE StripeEventID = @EventID)
                    BEGIN
                        INSERT INTO dbo.UserCosmeticPurchaseHistory (
                            UserID, CosmeticKey, Action, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID,
                            StripeChargeID, StripeEventID, AmountMinorUnits, AmountRefundedMinorUnits, Currency, Notes, CreatedDate
                        )
                        SELECT UserID, CosmeticKey, @Action, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID,
                               @ChargeID, @EventID, @Amount, @AmountRefunded, @Currency, @Notes, GETDATE()
                        FROM dbo.UserCosmeticEntitlement WHERE UserCosmeticEntitlementID = @EntitlementID
                    END",
                    new Dictionary<string, object>
                    {
                        { "@Action", newStatus },
                        { "@Notes", reason ?? "Stripe revocation/refund" },
                        { "@ChargeID", (object)chargeId ?? DBNull.Value },
                        { "@EventID", (object)stripeEventId ?? DBNull.Value },
                        { "@Amount", (object)amountMinorUnits ?? DBNull.Value },
                        { "@AmountRefunded", (object)amountRefundedMinorUnits ?? DBNull.Value },
                        { "@Currency", (object)currency ?? DBNull.Value },
                        { "@EntitlementID", entitlementId }
                    });

                SectorumApp.Instance.logToDisk($"RevokeUserCosmeticEntitlement: Entitlement {entitlementId} for User {userId} set to '{newStatus}'. Reason: {reason}");

                if (cosmeticKey.StartsWith("theme_", StringComparison.OrdinalIgnoreCase))
                {
                    // Proactively reset stored preference to dark_electric if the revoked theme was active
                    string currentStored = null;
                    DataTable prefDt = db.ExecuteSQL("SELECT SelectedThemeKey FROM dbo.UserThemePreference WHERE UserID = @UserID", new Dictionary<string, object>
                    {
                        { "@UserID", userId }
                    });
                    if (prefDt != null && prefDt.Rows.Count > 0 && prefDt.Rows[0]["SelectedThemeKey"] != DBNull.Value)
                    {
                        currentStored = (string)prefDt.Rows[0]["SelectedThemeKey"];
                    }

                    if (!string.IsNullOrEmpty(currentStored) &&
                        (currentStored.Equals(cosmeticKey, StringComparison.OrdinalIgnoreCase) ||
                         currentStored.Equals(cosmeticKey.Replace("theme_", ""), StringComparison.OrdinalIgnoreCase)))
                    {
                        SetStoredThemePreference(userId, PlanRegistry.THEME_DARK_ELECTRIC);
                        SectorumApp.Instance.logToDisk($"RevokeUserCosmeticEntitlement: Reset selected theme to dark_electric for User {userId} after revoking {cosmeticKey}");
                    }
                }
                else if (cosmeticKey.Equals(PlanRegistry.COSMETIC_CUSTOM_PLAYER_PICTURE, StringComparison.OrdinalIgnoreCase) ||
                         cosmeticKey.Equals(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE, StringComparison.OrdinalIgnoreCase))
                {
                    // Check if user has active hosting subscription override
                    bool hasSub = HasActiveEntitlement(userId, PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC);
                    if (!hasSub)
                    {
                        // Schedule player-scoped picture deletion after 30-day grace period
                        // Note: We do NOT change ModerationStatus to 'Hidden'. Approved pictures remain Approved.
                        string scheduleSql = @"
                            IF EXISTS (SELECT 1 FROM dbo.UserPlayerPictureProfile WHERE UserID = @UserID)
                            BEGIN
                                UPDATE dbo.UserPlayerPictureProfile
                                SET ScheduledDeletionDate = DATEADD(DAY, 30, GETDATE()),
                                    EntitlementExpiredDate = GETDATE(),
                                    CurrentRevision = CurrentRevision + 1,
                                    UpdatedDate = GETDATE()
                                WHERE UserID = @UserID AND ScheduledDeletionDate IS NULL;
                            END
                            ELSE
                            BEGIN
                                INSERT INTO dbo.UserPlayerPictureProfile (UserID, CurrentRevision, EntitlementExpiredDate, ScheduledDeletionDate, UpdatedDate)
                                VALUES (@UserID, 1, GETDATE(), DATEADD(DAY, 30, GETDATE()), GETDATE());
                            END";

                        db.ExecuteNonQuery(scheduleSql, new Dictionary<string, object>
                        {
                            { "@UserID", userId }
                        });
                    }
                }
            }
        }

        /// <summary>
        /// Returns structured subscription data for the getsubscriptions command.
        /// Groups entitlements by StripeSubscriptionID to avoid duplicate entries for bundles.
        /// Uses Stripe subscription metadata (planKey) as the authoritative plan identity.
        /// Falls back to entitlement-key inference for pre-registry subscriptions.
        /// </summary>
        public List<Dictionary<string, object>> GetUserSubscriptions(long userID)
        {
            InitializeStripe();
            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteStoredProcedure("GetUserEntitlements", new Dictionary<string, dynamic>
            {
                { "@UserID", userID }
            });

            // Group entitlements by StripeSubscriptionID for proper bundle display
            var subGroups = new Dictionary<string, List<DataRow>>(StringComparer.OrdinalIgnoreCase);
            var manualRows = new List<DataRow>();

            foreach (DataRow row in dt.Rows)
            {
                string source = row["Source"] != DBNull.Value ? (string)row["Source"] : "";
                string subId = row["StripeSubscriptionID"] != DBNull.Value ? (string)row["StripeSubscriptionID"] : "";

                if (source.Equals(CheckoutReservationSource, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (source.Equals("stripe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(subId))
                {
                    if (!subGroups.ContainsKey(subId))
                        subGroups[subId] = new List<DataRow>();
                    subGroups[subId].Add(row);
                }
                else
                {
                    manualRows.Add(row);
                }
            }

            var subscriptions = new List<Dictionary<string, object>>();
            var subService = new SubscriptionService();

            // Process Stripe-backed subscription groups
            foreach (var kvp in subGroups)
            {
                string subId = kvp.Key;
                var rows = kvp.Value;

                var entitlementKeys = rows
                    .Select(r => r["EntitlementKey"] != DBNull.Value ? (string)r["EntitlementKey"] : "")
                    .Where(k => !string.IsNullOrEmpty(k))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // Use the first row for status info (all rows in same sub share status)
                DataRow firstRow = rows[0];
                string status = firstRow["Status"] != DBNull.Value ? (string)firstRow["Status"] : "unknown";
                string providerStatus = firstRow["ProviderStatus"] != DBNull.Value ? (string)firstRow["ProviderStatus"] : "";
                DateTime? periodEnd = null;
                if (firstRow["CurrentPeriodEnd"] != DBNull.Value)
                {
                    periodEnd = (DateTime)firstRow["CurrentPeriodEnd"];
                }
                status = GetEffectiveEntitlementStatus(status, periodEnd);
                string currentPeriodEnd = periodEnd.HasValue ? periodEnd.Value.ToString("o") : "";

                // Resolve planKey from Stripe subscription metadata (authoritative source)
                string resolvedPlanKey = ResolvePlanKeyFromSubscription(subId, subService);

                // Fallback: infer from entitlement keys if metadata unavailable (pre-registry subscriptions)
                if (string.IsNullOrEmpty(resolvedPlanKey))
                {
                    resolvedPlanKey = InferPlanKeyFromEntitlements(entitlementKeys);
                }

                subscriptions.Add(new Dictionary<string, object>
                {
                    { "planKey", resolvedPlanKey },
                    { "entitlementKeys", entitlementKeys },
                    { "status", status },
                    { "providerStatus", providerStatus },
                    { "currentPeriodEnd", currentPeriodEnd },
                    { "stripeManaged", true }
                });
            }

            // Process manual entitlements as individual "subscriptions"
            foreach (DataRow row in manualRows)
            {
                string entKey = row["EntitlementKey"] != DBNull.Value ? (string)row["EntitlementKey"] : "";
                string status = row["Status"] != DBNull.Value ? (string)row["Status"] : "unknown";
                string providerStatus = row["ProviderStatus"] != DBNull.Value ? (string)row["ProviderStatus"] : "";
                DateTime? periodEnd = null;
                if (row["CurrentPeriodEnd"] != DBNull.Value)
                {
                    periodEnd = (DateTime)row["CurrentPeriodEnd"];
                }
                status = GetEffectiveEntitlementStatus(status, periodEnd);
                string currentPeriodEnd = periodEnd.HasValue ? periodEnd.Value.ToString("o") : "";

                subscriptions.Add(new Dictionary<string, object>
                {
                    { "planKey", entKey },
                    { "entitlementKeys", new List<string> { entKey } },
                    { "status", status },
                    { "providerStatus", providerStatus },
                    { "currentPeriodEnd", currentPeriodEnd },
                    { "stripeManaged", false }
                });
            }

            return subscriptions;
        }

        /// <summary>
        /// Resolves planKey from Stripe subscription metadata.
        /// This is the authoritative plan identity for all new subscriptions.
        /// Returns null if metadata is unavailable (pre-registry subscriptions).
        /// </summary>
        public string ResolvePlanKeyFromSubscription(string subscriptionId, SubscriptionService subService = null)
        {
            try
            {
                if (subService == null)
                {
                    InitializeStripe();
                    subService = new SubscriptionService();
                }

                var subscription = subService.Get(subscriptionId);
                if (subscription.Metadata != null && subscription.Metadata.ContainsKey("planKey"))
                {
                    string planKey = subscription.Metadata["planKey"];
                    if (PlanRegistry.IsValidPlanKey(planKey))
                        return planKey;
                }
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"ResolvePlanKeyFromSubscription: Failed for {subscriptionId}: {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// Backward-compatible inference of planKey from entitlement keys.
        /// Only used for pre-registry subscriptions that don't have Stripe metadata.
        /// Cannot distinguish between a bundle and two standalone subscriptions,
        /// so defaults conservatively to private_galaxy_basic for single-entitlement rows.
        /// </summary>
        internal static string InferPlanKeyFromEntitlements(List<string> entitlementKeys)
        {
            if (entitlementKeys == null || entitlementKeys.Count == 0)
                return PlanRegistry.PLAN_PRIVATE_GALAXY_BASIC;

            // If both entitlements are present under the same subscription, it's likely a bundle
            bool hasHosting = entitlementKeys.Any(k => k.Equals(PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC, StringComparison.OrdinalIgnoreCase));
            bool hasSwarm = entitlementKeys.Any(k => k.Equals(PlanRegistry.ENTITLEMENT_COMMAND_INTERFACE, StringComparison.OrdinalIgnoreCase));

            if (hasHosting && hasSwarm)
                return PlanRegistry.PLAN_SECTORUM_BUNDLE;

            if (hasSwarm)
                return PlanRegistry.PLAN_SWARM_ACCESS;

            // Default: private_galaxy_basic (backward compat for existing subscriptions)
            return PlanRegistry.PLAN_PRIVATE_GALAXY_BASIC;
        }

        /// <summary>
        /// Validates that a redirect URL belongs to our known domain(s).
        /// Prevents open redirect attacks through Stripe checkout/portal sessions.
        /// </summary>
        private void ValidateRedirectUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                throw new ArgumentException("Redirect URL cannot be empty.");
            }

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                throw new ArgumentException("Invalid redirect URL.");
            }

            if (uri.Scheme != "https")
            {
                throw new ArgumentException("Redirect URL must use HTTPS.");
            }

            // Allow any subdomain of sectorum.net (e.g. game.sectorum.net, www.sectorum.net)
            if (!uri.Host.Equals("sectorum.net", StringComparison.OrdinalIgnoreCase) &&
                !uri.Host.EndsWith(".sectorum.net", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Redirect URL must be on the sectorum.net domain.");
            }
        }

        // -----------------------------------------------------------------
        // Billing Plan Catalog
        // -----------------------------------------------------------------

        private static readonly TimeSpan PriceCacheTtl = TimeSpan.FromMinutes(10);
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, CachedPriceEntry> _priceCache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, CachedPriceEntry>();

        /// <summary>
        /// Returns a sanitized catalog of all registered plans with live Stripe
        /// pricing data.  No secrets or Price IDs are exposed.
        /// </summary>
        public List<BillingPlanCatalogEntry> GetBillingPlanCatalog()
        {
            // Keep the catalog lookup consistent with checkout and subscription
            // reads when an administrator changes the Stripe key at runtime.
            InitializeStripe();
            var catalog = new List<BillingPlanCatalogEntry>();
            var unavailablePlanKeys = new List<string>();

            foreach (var plan in PlanRegistry.GetAllPlans())
            {
                var entry = new BillingPlanCatalogEntry
                {
                    PlanKey = plan.PlanKey,
                    DisplayName = plan.DisplayName,
                    EntitlementKeys = plan.EntitlementKeys,
                    Available = false
                };

                string priceId = GetStripePriceId(plan.PlanKey);
                if (!string.IsNullOrEmpty(priceId))
                {
                    var priceInfo = GetCachedPriceInfo(priceId, plan.IsRecurring);
                    if (priceInfo != null)
                    {
                        entry.Amount = priceInfo.Amount;
                        entry.Currency = priceInfo.Currency;
                        entry.Interval = priceInfo.Interval;
                        entry.Available = priceInfo.Available;
                    }
                }

                if (!entry.Available)
                {
                    unavailablePlanKeys.Add(plan.PlanKey +
                        (string.IsNullOrEmpty(priceId) ? " (missing Price ID)" : ""));
                }

                catalog.Add(entry);
            }

            // A missing ServerProperties mapping produces an all-unavailable
            // catalog without reaching Stripe, so there is no per-price
            // exception to log. Record that case to make deployment/config
            // mismatches visible in the normal operational logs.
            if (catalog.Count == 0)
            {
                LogBillingDiagnostic("catalog", "No billing plans are registered.");
            }
            else if (unavailablePlanKeys.Count == catalog.Count)
            {
                LogBillingDiagnostic("catalog",
                    "No purchasable billing plans returned. " +
                    string.Join(", ", unavailablePlanKeys.ToArray()));
            }

            return catalog;
        }

        /// <summary>
        /// Clears cached Stripe price lookups after billing configuration changes.
        /// </summary>
        public void ClearBillingPriceCache()
        {
            _priceCache.Clear();
        }

        /// <summary>
        /// Returns cached Stripe price data with last-known-good fallback.
        /// Fresh entries (&lt;10 min) return immediately.
        /// Stale entries trigger a refresh; on failure the stale value is returned.
        /// Returns null only if there has never been a successful fetch.
        /// </summary>
        private CachedPriceEntry GetCachedPriceInfo(string priceId, bool isRecurring = true)
        {
            CachedPriceEntry existing;
            _priceCache.TryGetValue(priceId, out existing);

            bool isFresh = existing != null && (DateTime.UtcNow - existing.FetchedAtUtc) < PriceCacheTtl;

            if (isFresh)
            {
                return existing;
            }

            // Stale or missing — attempt refresh
            try
            {
                var service = new Stripe.PriceService();
                var price = service.Get(priceId);

                bool isAvailable = price.Active && price.UnitAmount.HasValue && (!isRecurring || price.Recurring != null);

                var fresh = new CachedPriceEntry
                {
                    Amount = price.UnitAmount ?? 0,
                    Currency = price.Currency ?? "usd",
                    Interval = price.Recurring?.Interval ?? "one_time",
                    Available = isAvailable,
                    FetchedAtUtc = DateTime.UtcNow
                };

                _priceCache[priceId] = fresh;
                if (!fresh.Available)
                {
                    LogBillingDiagnostic(priceId,
                        "Stripe price is not purchasable. Active=" + price.Active +
                        ", HasUnitAmount=" + price.UnitAmount.HasValue +
                        ", HasRecurring=" + (price.Recurring != null) +
                        ", RequiredRecurring=" + isRecurring);
                }
                return fresh;
            }
            catch (Exception ex)
            {
                LogBillingDiagnostic(priceId,
                    "Stripe price lookup failed. " +
                    (existing != null ? "Returning stale last-known-good value. " : "No cached value available. ") +
                    ex.GetType().Name + ": " + ex.Message,
                    ex.StackTrace);

                // Return stale last-known-good if available, null otherwise
                return existing;
            }
        }

        private void LogBillingDiagnostic(string priceId, string message, string stackTrace = "")
        {
            string detail = "Billing price " + priceId + ": " + message;
            SectorumApp.Instance.logToDisk(detail);

            // Also use the ErrorLog table so the existing operational email
            // scripts can report billing configuration failures.
            try
            {
                new SectorumService().LogError(0, 0, 0, "BILLING_PLAN_CATALOG", priceId, message, stackTrace);
            }
            catch
            {
                // Disk logging above remains the fallback if database logging fails.
            }
        }
        public void FulfillStarNamingCheckout(long userID, long galaxyID, Stripe.Checkout.Session session, string stripeEventId)
        {
            if (session == null || session.Metadata == null || !session.Metadata.ContainsKey("packQuantity")
                || !session.Metadata.ContainsKey("planKey") || !session.Metadata.ContainsKey("userId")
                || !session.Metadata.ContainsKey("galaxyId") || !session.Metadata.ContainsKey("cosmeticKey")
                || string.IsNullOrWhiteSpace(stripeEventId))
            {
                return;
            }
            if (!long.TryParse(session.Metadata["userId"], out long metadataUserID)
                || !long.TryParse(session.Metadata["galaxyId"], out long metadataGalaxyID)
                || metadataUserID != userID || metadataGalaxyID != galaxyID
                || session.Metadata["cosmeticKey"] != PlanRegistry.ENTITLEMENT_STAR_NAMING_CREDIT)
            {
                return;
            }
            if (!string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!int.TryParse(session.Metadata["packQuantity"], out int packQuantity)
                || (packQuantity != 1 && packQuantity != 5))
            {
                return;
            }

            string planKey = session.Metadata["planKey"];
            if ((packQuantity == 1 && !string.Equals(planKey, PlanRegistry.PLAN_STAR_NAMING_1, StringComparison.OrdinalIgnoreCase))
                || (packQuantity == 5 && !string.Equals(planKey, PlanRegistry.PLAN_STAR_NAMING_5, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            string stripePaymentIntentId = session.PaymentIntentId;
            DatabaseHelper db = new DatabaseHelper();
            using (SqlConnection conn = db.GetDatabaseConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        DataTable dtEvent = db.ExecuteSQL(conn, tx,
                            "SELECT 1 FROM dbo.GalaxyStarNamingPaymentEvent WITH (UPDLOCK, HOLDLOCK) WHERE StripeEventID = @EventID",
                            new Dictionary<string, object> { { "@EventID", stripeEventId } });
                        if (dtEvent.Rows.Count > 0)
                        {
                            tx.Commit();
                            return;
                        }

                        DataTable dtPurchase = db.ExecuteSQL(conn, tx, @"
                            SELECT TOP 1 PurchaseID, StripeChargeID
                            FROM dbo.GalaxyStarNamingPurchase WITH (UPDLOCK, HOLDLOCK)
                            WHERE StripeCheckoutSessionID = @SessionID
                               OR (@PaymentIntentID IS NOT NULL AND StripePaymentIntentID = @PaymentIntentID)", new Dictionary<string, object>
                        {
                            { "@SessionID", session.Id },
                            { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value }
                        });

                        if (dtPurchase.Rows.Count > 0)
                        {
                            long existingPurchaseId = Convert.ToInt64(dtPurchase.Rows[0]["PurchaseID"]);
                            db.ExecuteSQL(conn, tx, @"
                                INSERT INTO dbo.GalaxyStarNamingPaymentEvent
                                    (PurchaseID, UserID, GalaxyID, EventType, StripeEventID, StripeCheckoutSessionID, StripePaymentIntentID,
                                     StripeChargeID, AmountMinorUnits, Currency, CreatedDate)
                                VALUES (@PurchaseID, @UserID, @GalaxyID, 'checkout.session.completed', @EventID, @SessionID, @PaymentIntentID,
                                        @ChargeID, @AmountMinorUnits, @Currency, GETDATE())", new Dictionary<string, object>
                            {
                                { "@PurchaseID", existingPurchaseId }, { "@UserID", userID }, { "@GalaxyID", galaxyID },
                                { "@EventID", stripeEventId }, { "@SessionID", session.Id },
                                { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value },
                                { "@ChargeID", dtPurchase.Rows[0]["StripeChargeID"] },
                                { "@AmountMinorUnits", (object)session.AmountTotal ?? DBNull.Value },
                                { "@Currency", (object)session.Currency ?? DBNull.Value }
                            });
                            tx.Commit();
                            return;
                        }

                        DataTable dtPrior = db.ExecuteSQL(conn, tx, @"
                            SELECT EventType FROM dbo.GalaxyStarNamingPaymentEvent WITH (UPDLOCK, HOLDLOCK)
                            WHERE StripeCheckoutSessionID = @SessionID
                               OR (@PaymentIntentID IS NOT NULL AND StripePaymentIntentID = @PaymentIntentID)", new Dictionary<string, object>
                        {
                            { "@SessionID", session.Id },
                            { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value }
                        });

                        string reversalEvent = null;
                        string disputeStatus = "none";
                        foreach (DataRow row in dtPrior.Rows)
                        {
                            string eventType = Convert.ToString(row["EventType"]);
                            if (eventType == "charge.refunded")
                            {
                                reversalEvent = eventType;
                            }
                            else if (eventType == "charge.dispute.lost" && reversalEvent != "charge.refunded")
                                reversalEvent = eventType;
                            else if (eventType == "charge.refund_partial"
                                && reversalEvent == null)
                                reversalEvent = eventType;

                            if (eventType == "charge.dispute.created" && disputeStatus == "none")
                                disputeStatus = "under_review";
                            else if (eventType == "charge.dispute.won")
                                disputeStatus = "won";
                            else if (eventType == "charge.dispute.lost")
                                disputeStatus = "lost";
                        }

                        string paymentStatus = reversalEvent == "charge.refunded" ? "refunded"
                            : reversalEvent == "charge.refund_partial" ? "partial_refund_review" : "paid";
                        if (reversalEvent == "charge.dispute.lost") disputeStatus = "lost";
                        string creditStatus = reversalEvent == null ? "available" : "revoked";
                        int creditsRemaining = reversalEvent == null ? packQuantity : 0;

                        DataTable dtNewPurchase = db.ExecuteSQL(conn, tx, @"
                            INSERT INTO dbo.GalaxyStarNamingPurchase
                                (UserID, GalaxyID, PlanKey, CreditsPurchased, CreditsRemaining, PaymentStatus, DisputeStatus, CreditStatus,
                                 StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID, AmountMinorUnits, Currency, CreatedDate, UpdatedDate)
                            VALUES (@UserID, @GalaxyID, @PlanKey, @PackQuantity, @CreditsRemaining, @PaymentStatus, @DisputeStatus, @CreditStatus,
                                    @CustomerID, @SessionID, @PaymentIntentID, @AmountMinorUnits, @Currency, GETDATE(), GETDATE());
                            SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS PurchaseID;", new Dictionary<string, object>
                        {
                            { "@UserID", userID }, { "@GalaxyID", galaxyID }, { "@PlanKey", planKey },
                            { "@PackQuantity", packQuantity }, { "@CreditsRemaining", creditsRemaining },
                            { "@PaymentStatus", paymentStatus }, { "@DisputeStatus", disputeStatus }, { "@CreditStatus", creditStatus },
                            { "@CustomerID", (object)session.CustomerId ?? DBNull.Value }, { "@SessionID", session.Id },
                            { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value },
                            { "@AmountMinorUnits", (object)session.AmountTotal ?? DBNull.Value },
                            { "@Currency", (object)session.Currency ?? DBNull.Value }
                        });
                        long purchaseId = Convert.ToInt64(dtNewPurchase.Rows[0]["PurchaseID"]);

                        DataTable dtNewEvent = db.ExecuteSQL(conn, tx, @"
                            INSERT INTO dbo.GalaxyStarNamingPaymentEvent
                                (PurchaseID, UserID, GalaxyID, EventType, StripeEventID, StripeCheckoutSessionID, StripePaymentIntentID,
                                 AmountMinorUnits, Currency, CreatedDate)
                            VALUES (@PurchaseID, @UserID, @GalaxyID, 'checkout.session.completed', @EventID, @SessionID, @PaymentIntentID,
                                    @AmountMinorUnits, @Currency, GETDATE());
                            SELECT CAST(SCOPE_IDENTITY() AS BIGINT) AS PaymentEventID;", new Dictionary<string, object>
                        {
                            { "@PurchaseID", purchaseId }, { "@UserID", userID }, { "@GalaxyID", galaxyID },
                            { "@EventID", stripeEventId }, { "@SessionID", session.Id },
                            { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value },
                            { "@AmountMinorUnits", (object)session.AmountTotal ?? DBNull.Value },
                            { "@Currency", (object)session.Currency ?? DBNull.Value }
                        });
                        long paymentEventId = Convert.ToInt64(dtNewEvent.Rows[0]["PaymentEventID"]);

                        db.ExecuteSQL(conn, tx, @"
                            UPDATE dbo.GalaxyStarNamingPaymentEvent
                            SET PurchaseID = @PurchaseID
                            WHERE PurchaseID IS NULL
                              AND (StripeCheckoutSessionID = @SessionID
                                   OR (@PaymentIntentID IS NOT NULL AND StripePaymentIntentID = @PaymentIntentID))", new Dictionary<string, object>
                        {
                            { "@PurchaseID", purchaseId }, { "@SessionID", session.Id },
                            { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value }
                        });

                        db.ExecuteSQL(conn, tx, @"
                            UPDATE dbo.GalaxyStarNamingPurchase
                            SET StripeChargeID = COALESCE(StripeChargeID, (
                                    SELECT TOP 1 StripeChargeID
                                    FROM dbo.GalaxyStarNamingPaymentEvent
                                    WHERE StripePaymentIntentID = @PaymentIntentID AND StripeChargeID IS NOT NULL
                                    ORDER BY CreatedDate DESC, PaymentEventID DESC)),
                                AmountMinorUnits = COALESCE(AmountMinorUnits, (
                                    SELECT TOP 1 AmountMinorUnits
                                    FROM dbo.GalaxyStarNamingPaymentEvent
                                    WHERE StripePaymentIntentID = @PaymentIntentID AND AmountMinorUnits IS NOT NULL
                                    ORDER BY CreatedDate DESC, PaymentEventID DESC)),
                                Currency = COALESCE(Currency, (
                                    SELECT TOP 1 Currency
                                    FROM dbo.GalaxyStarNamingPaymentEvent
                                    WHERE StripePaymentIntentID = @PaymentIntentID AND Currency IS NOT NULL
                                    ORDER BY CreatedDate DESC, PaymentEventID DESC)),
                                AmountRefundedMinorUnits = COALESCE(AmountRefundedMinorUnits, (
                                    SELECT TOP 1 AmountRefundedMinorUnits
                                    FROM dbo.GalaxyStarNamingPaymentEvent
                                    WHERE StripePaymentIntentID = @PaymentIntentID AND AmountRefundedMinorUnits IS NOT NULL
                                    ORDER BY CreatedDate DESC, PaymentEventID DESC)),
                                UpdatedDate = GETDATE()
                            WHERE PurchaseID = @PurchaseID", new Dictionary<string, object>
                        {
                            { "@PurchaseID", purchaseId },
                            { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value }
                        });

                        if (reversalEvent == null)
                        {
                            db.ExecuteSQL(conn, tx, @"
                                INSERT INTO dbo.GalaxyStarNamingTransaction
                                    (UserID, GalaxyID, PurchaseID, PaymentEventID, TransactionType, CreditDelta, StripePaymentIntentID, CreatedDate)
                                VALUES (@UserID, @GalaxyID, @PurchaseID, @PaymentEventID, 'purchase_grant', @PackQuantity, @PaymentIntentID, GETDATE());", new Dictionary<string, object>
                            {
                                { "@UserID", userID }, { "@GalaxyID", galaxyID }, { "@PurchaseID", purchaseId },
                                { "@PaymentEventID", paymentEventId }, { "@PackQuantity", packQuantity },
                                { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value }
                            });
                        }

                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public void RecordStarNamingPaymentSucceeded(string stripePaymentIntentId, string stripeChargeId, string stripeEventId, long amount, string currency, long userId, long galaxyId)
        {
            if (string.IsNullOrWhiteSpace(stripePaymentIntentId) || string.IsNullOrWhiteSpace(stripeEventId)
                || userId <= 0 || galaxyId <= 0)
            {
                return;
            }

            DatabaseHelper db = new DatabaseHelper();
            using (SqlConnection conn = db.GetDatabaseConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        DataTable priorEvent = db.ExecuteSQL(conn, tx,
                            "SELECT 1 FROM dbo.GalaxyStarNamingPaymentEvent WITH (UPDLOCK, HOLDLOCK) WHERE StripeEventID = @EventID",
                            new Dictionary<string, object> { { "@EventID", stripeEventId } });
                        if (priorEvent.Rows.Count > 0)
                        {
                            tx.Commit();
                            return;
                        }

                        DataTable purchase = db.ExecuteSQL(conn, tx, @"
                            SELECT TOP 1 PurchaseID
                            FROM dbo.GalaxyStarNamingPurchase WITH (UPDLOCK, HOLDLOCK)
                            WHERE StripePaymentIntentID = @PaymentIntentID", new Dictionary<string, object>
                        {
                            { "@PaymentIntentID", stripePaymentIntentId }
                        });

                        object purchaseId = purchase.Rows.Count > 0 ? (object)Convert.ToInt64(purchase.Rows[0]["PurchaseID"]) : DBNull.Value;
                        db.ExecuteSQL(conn, tx, @"
                            INSERT INTO dbo.GalaxyStarNamingPaymentEvent
                                (PurchaseID, UserID, GalaxyID, EventType, StripeEventID, StripePaymentIntentID, StripeChargeID,
                                 AmountMinorUnits, Currency, Notes, CreatedDate)
                            VALUES (@PurchaseID, @UserID, @GalaxyID, 'payment_intent.succeeded', @EventID, @PaymentIntentID, @ChargeID,
                                    @Amount, @Currency, 'Stripe payment intent succeeded', GETDATE())", new Dictionary<string, object>
                        {
                            { "@PurchaseID", purchaseId }, { "@UserID", userId }, { "@GalaxyID", galaxyId },
                            { "@EventID", stripeEventId }, { "@PaymentIntentID", stripePaymentIntentId },
                            { "@ChargeID", (object)stripeChargeId ?? DBNull.Value }, { "@Amount", amount }, { "@Currency", currency ?? "" }
                        });

                        if (purchase.Rows.Count > 0)
                        {
                            db.ExecuteSQL(conn, tx, @"
                                UPDATE dbo.GalaxyStarNamingPurchase
                                SET StripeChargeID = COALESCE(StripeChargeID, @ChargeID),
                                    AmountMinorUnits = COALESCE(AmountMinorUnits, @Amount),
                                    Currency = COALESCE(Currency, @Currency),
                                    UpdatedDate = GETDATE()
                                WHERE PurchaseID = @PurchaseID", new Dictionary<string, object>
                            {
                                { "@PurchaseID", Convert.ToInt64(purchase.Rows[0]["PurchaseID"]) },
                                { "@ChargeID", (object)stripeChargeId ?? DBNull.Value },
                                { "@Amount", amount }, { "@Currency", currency ?? "" }
                            });
                        }

                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public void RevokeNamedStarForBillingReversal(string stripePaymentIntentId, string stripeChargeId, string stripeEventId, string eventType, long amount, long? amountRefunded, string currency, long userId, long galaxyId)
        {
            DatabaseHelper db = new DatabaseHelper();
            db.ExecuteStoredProcedure("RevokeNamedStarForBillingReversal", new Dictionary<string, dynamic>
            {
                { "@StripePaymentIntentID", stripePaymentIntentId },
                { "@StripeChargeID", (object)stripeChargeId ?? DBNull.Value },
                { "@StripeEventID", stripeEventId },
                { "@EventType", eventType },
                { "@AmountMinorUnits", amount },
                { "@AmountRefunded", amountRefunded.HasValue ? (object)amountRefunded.Value : DBNull.Value },
                { "@Currency", currency },
                { "@UserID", userId },
                { "@GalaxyID", galaxyId }
            });
        }

        public void HandlePartialRefundException(string stripePaymentIntentId, string stripeChargeId, string stripeEventId, long amount, long amountRefunded, string currency, long userId, long galaxyId)
        {
            DatabaseHelper db = new DatabaseHelper();
            db.ExecuteStoredProcedure("HandlePartialRefundException", new Dictionary<string, dynamic>
            {
                { "@StripePaymentIntentID", stripePaymentIntentId },
                { "@StripeChargeID", (object)stripeChargeId ?? DBNull.Value },
                { "@StripeEventID", stripeEventId },
                { "@AmountMinorUnits", amount },
                { "@AmountRefunded", amountRefunded },
                { "@Currency", currency },
                { "@UserID", userId },
                { "@GalaxyID", galaxyId }
            });
        }

        public void RecordStarNamingDispute(string stripePaymentIntentId, string stripeChargeId, string stripeEventId, string status, long? amount, string currency, string notes, long? userId, long? galaxyId)
        {
            if (userId.GetValueOrDefault() <= 0 || galaxyId.GetValueOrDefault() <= 0 || string.IsNullOrWhiteSpace(stripeEventId))
            {
                return;
            }

            DatabaseHelper db = new DatabaseHelper();
            using (SqlConnection conn = db.GetDatabaseConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        DataTable priorEvent = db.ExecuteSQL(conn, tx,
                            "SELECT 1 FROM dbo.GalaxyStarNamingPaymentEvent WITH (UPDLOCK, HOLDLOCK) WHERE StripeEventID = @EventID",
                            new Dictionary<string, object> { { "@EventID", stripeEventId } });
                        if (priorEvent.Rows.Count > 0)
                        {
                            tx.Commit();
                            return;
                        }

                        bool isCreated = string.Equals(status, "created", StringComparison.OrdinalIgnoreCase);
                        bool isWon = string.Equals(status, "won", StringComparison.OrdinalIgnoreCase);
                        string eventType = isCreated ? "charge.dispute.created"
                            : isWon ? "charge.dispute.won" : "charge.dispute.closed";
                        db.ExecuteSQL(conn, tx, @"
                            INSERT INTO dbo.GalaxyStarNamingPaymentEvent (UserID, GalaxyID, EventType, StripeEventID, StripePaymentIntentID, StripeChargeID, AmountMinorUnits, Currency, Notes, CreatedDate)
                            VALUES (@UserID, @GalaxyID, @EventType, @EventID, @PaymentIntentID, @ChargeID, @Amount, @Currency, @Notes, GETDATE());",
                            new Dictionary<string, object> {
                                { "@UserID", userId.Value }, { "@GalaxyID", galaxyId.Value },
                                { "@EventType", eventType },
                                { "@EventID", stripeEventId }, { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value },
                                { "@ChargeID", (object)stripeChargeId ?? DBNull.Value },
                                { "@Amount", amount.HasValue ? (object)amount.Value : DBNull.Value },
                                { "@Currency", currency ?? "" }, { "@Notes", notes ?? "" }
                            });

                        DataTable dt = db.ExecuteSQL(conn, tx, "SELECT PurchaseID FROM dbo.GalaxyStarNamingPurchase WHERE StripePaymentIntentID = @PaymentIntentID", new Dictionary<string, object> { { "@PaymentIntentID", (object)stripePaymentIntentId ?? DBNull.Value } });
                        if (dt.Rows.Count > 0)
                        {
                            long purchaseId = Convert.ToInt64(dt.Rows[0]["PurchaseID"]);
                            db.ExecuteSQL(conn, tx, "UPDATE dbo.GalaxyStarNamingPaymentEvent SET PurchaseID = @PurchaseID WHERE StripeEventID = @EventID", new Dictionary<string, object> { { "@PurchaseID", purchaseId }, { "@EventID", stripeEventId } });

                            if (isCreated)
                            {
                                db.ExecuteSQL(conn, tx, "UPDATE dbo.GalaxyStarNamingPurchase SET DisputeStatus = 'under_review', UpdatedDate = GETDATE() WHERE PurchaseID = @PurchaseID AND DisputeStatus = 'none'", new Dictionary<string, object> { { "@PurchaseID", purchaseId } });
                            }
                            else if (isWon)
                            {
                                db.ExecuteSQL(conn, tx, "UPDATE dbo.GalaxyStarNamingPurchase SET DisputeStatus = 'won', UpdatedDate = GETDATE() WHERE PurchaseID = @PurchaseID AND DisputeStatus <> 'lost'", new Dictionary<string, object> { { "@PurchaseID", purchaseId } });
                            }
                            else if (string.Equals(status, "lost", StringComparison.OrdinalIgnoreCase))
                            {
                                db.ExecuteSQL(conn, tx, "UPDATE dbo.GalaxyStarNamingPurchase SET DisputeStatus = 'lost', UpdatedDate = GETDATE() WHERE PurchaseID = @PurchaseID", new Dictionary<string, object> { { "@PurchaseID", purchaseId } });
                            }
                        }

                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Cached Stripe price data with a fetch timestamp for TTL-based refresh.
    /// Stale entries are never evicted — they serve as fallback during transient outages.
    /// </summary>
    internal class CachedPriceEntry
    {
        public long Amount { get; set; }
        public string Currency { get; set; }
        public string Interval { get; set; }
        public bool Available { get; set; }
        public DateTime FetchedAtUtc { get; set; }
    }

    /// <summary>
    /// Sanitized billing plan catalog entry returned to clients.
    /// Contains no secrets, no Stripe Price IDs, and no webhook keys.
    /// </summary>
    public class BillingPlanCatalogEntry
    {
        [JsonProperty("planKey")]
        public string PlanKey { get; set; }

        [JsonProperty("displayName")]
        public string DisplayName { get; set; }

        [JsonProperty("amount")]
        public long Amount { get; set; }

        [JsonProperty("currency")]
        public string Currency { get; set; }

        [JsonProperty("interval")]
        public string Interval { get; set; }

        [JsonProperty("entitlementKeys")]
        public string[] EntitlementKeys { get; set; }

        [JsonProperty("available")]
        public bool Available { get; set; }
    }
}
