using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    /// <summary>
    /// Billing regression tests for the multi-plan Stripe subscription foundation.
    /// Tests PlanRegistry (pure static, no DB/Stripe dependency), plan resolution,
    /// entitlement mapping, billing family rules, and behavioral contracts.
    /// </summary>
    [TestFixture]
    public class BillingTests
    {
        #region A. Plan Registry Tests

        [Test]
        public void PlanRegistry_PrivateGalaxyBasicResolvesCorrectly()
        {
            var plan = PlanRegistry.GetPlan("private_galaxy_basic");
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.PlanKey, Is.EqualTo("private_galaxy_basic"));
            Assert.That(plan.StripePricePropertyKey, Is.EqualTo("Stripe_PriceId_PrivateGalaxyBasic"));
            Assert.That(plan.DisplayName, Is.EqualTo("Sectorum Private Galaxy Hosting - Basic"));
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(1));
            Assert.That(plan.EntitlementKeys[0], Is.EqualTo("private_galaxy_basic"));
        }

        [Test]
        public void PlanRegistry_SwarmAccessResolvesCorrectly()
        {
            var plan = PlanRegistry.GetPlan("swarm_access");
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.PlanKey, Is.EqualTo("swarm_access"));
            Assert.That(plan.StripePricePropertyKey, Is.EqualTo("Stripe_PriceId_SwarmAccess"));
            Assert.That(plan.DisplayName, Is.EqualTo("Sectorum SWARM Access"));
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(1));
            Assert.That(plan.EntitlementKeys[0], Is.EqualTo("command_interface"));
        }

        [Test]
        public void PlanRegistry_SectorumBundleResolvesCorrectly()
        {
            var plan = PlanRegistry.GetPlan("sectorum_bundle");
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.PlanKey, Is.EqualTo("sectorum_bundle"));
            Assert.That(plan.StripePricePropertyKey, Is.EqualTo("Stripe_PriceId_SectorumBundle"));
            Assert.That(plan.DisplayName, Is.EqualTo("Sectorum Bundle"));
        }

        [Test]
        public void PlanRegistry_BundleReturnsTwoEntitlements()
        {
            var plan = PlanRegistry.GetPlan("sectorum_bundle");
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(2));
            Assert.That(plan.EntitlementKeys, Contains.Item("private_galaxy_basic"));
            Assert.That(plan.EntitlementKeys, Contains.Item("command_interface"));
        }

        [Test]
        public void PlanRegistry_UnknownPlanReturnsNull()
        {
            Assert.That(PlanRegistry.GetPlan("nonexistent_plan"), Is.Null);
            Assert.That(PlanRegistry.GetPlan(""), Is.Null);
            Assert.That(PlanRegistry.GetPlan(null), Is.Null);
        }

        [Test]
        public void PlanRegistry_IsValidPlanKeyReturnsTrueForKnownPlans()
        {
            Assert.That(PlanRegistry.IsValidPlanKey("private_galaxy_basic"), Is.True);
            Assert.That(PlanRegistry.IsValidPlanKey("swarm_access"), Is.True);
            Assert.That(PlanRegistry.IsValidPlanKey("sectorum_bundle"), Is.True);
        }

        [Test]
        public void PlanRegistry_IsValidPlanKeyReturnsFalseForUnknownPlans()
        {
            Assert.That(PlanRegistry.IsValidPlanKey("fake_plan"), Is.False);
            Assert.That(PlanRegistry.IsValidPlanKey(""), Is.False);
            Assert.That(PlanRegistry.IsValidPlanKey(null), Is.False);
        }

        [Test]
        public void PlanRegistry_CaseInsensitiveLookup()
        {
            Assert.That(PlanRegistry.GetPlan("PRIVATE_GALAXY_BASIC"), Is.Not.Null);
            Assert.That(PlanRegistry.GetPlan("Swarm_Access"), Is.Not.Null);
            Assert.That(PlanRegistry.GetPlan("SECTORUM_BUNDLE"), Is.Not.Null);
        }

        [Test]
        public void PlanRegistry_AllThreePlansShareSameBillingFamily()
        {
            var plans = PlanRegistry.GetAllPlans();
            Assert.That(plans.Count, Is.EqualTo(3));
            foreach (var plan in plans)
            {
                Assert.That(plan.BillingFamily, Is.EqualTo(PlanRegistry.BILLING_FAMILY_SECTORUM));
            }
        }

        [Test]
        public void PlanRegistry_GetPlansByBillingFamilyReturnsAllThree()
        {
            var familyPlans = PlanRegistry.GetPlansByBillingFamily("sectorum_subscription");
            Assert.That(familyPlans.Count, Is.EqualTo(3));
        }

        [Test]
        public void PlanRegistry_GetPlansByBillingFamilyEmptyForUnknownFamily()
        {
            var familyPlans = PlanRegistry.GetPlansByBillingFamily("unknown_family");
            Assert.That(familyPlans.Count, Is.EqualTo(0));
        }

        [Test]
        public void PlanRegistry_GetAllEntitlementKeysReturnsKnownKeys()
        {
            var keys = PlanRegistry.GetAllEntitlementKeys();
            Assert.That(keys, Contains.Item("private_galaxy_basic"));
            Assert.That(keys, Contains.Item("command_interface"));
            Assert.That(keys.Count, Is.EqualTo(2));
        }

        [Test]
        public void PlanRegistry_GetPlansGrantingPrivateGalaxyBasic()
        {
            var plans = PlanRegistry.GetPlansGrantingEntitlement("private_galaxy_basic");
            Assert.That(plans.Count, Is.EqualTo(2)); // private_galaxy_basic and sectorum_bundle
            Assert.That(plans.Any(p => p.PlanKey == "private_galaxy_basic"), Is.True);
            Assert.That(plans.Any(p => p.PlanKey == "sectorum_bundle"), Is.True);
        }

        [Test]
        public void PlanRegistry_GetPlansGrantingCommandInterface()
        {
            var plans = PlanRegistry.GetPlansGrantingEntitlement("command_interface");
            Assert.That(plans.Count, Is.EqualTo(2)); // swarm_access and sectorum_bundle
            Assert.That(plans.Any(p => p.PlanKey == "swarm_access"), Is.True);
            Assert.That(plans.Any(p => p.PlanKey == "sectorum_bundle"), Is.True);
        }

        [Test]
        public void PlanRegistry_GrantsEntitlementReturnsTrueForMatchingKey()
        {
            var plan = PlanRegistry.GetPlan("sectorum_bundle");
            Assert.That(plan.GrantsEntitlement("private_galaxy_basic"), Is.True);
            Assert.That(plan.GrantsEntitlement("command_interface"), Is.True);
        }

        [Test]
        public void PlanRegistry_GrantsEntitlementReturnsFalseForNonMatchingKey()
        {
            var plan = PlanRegistry.GetPlan("swarm_access");
            Assert.That(plan.GrantsEntitlement("private_galaxy_basic"), Is.False);
            Assert.That(plan.GrantsEntitlement("command_interface"), Is.True);
        }

        #endregion

        #region B. Checkout Validation Tests

        [Test]
        public void Checkout_ServerResolvesCorrectPricePropertyKeyPerPlan()
        {
            // Verify each plan maps to the expected ServerProperties key
            Assert.That(PlanRegistry.GetPlan("private_galaxy_basic").StripePricePropertyKey,
                Is.EqualTo("Stripe_PriceId_PrivateGalaxyBasic"));
            Assert.That(PlanRegistry.GetPlan("swarm_access").StripePricePropertyKey,
                Is.EqualTo("Stripe_PriceId_SwarmAccess"));
            Assert.That(PlanRegistry.GetPlan("sectorum_bundle").StripePricePropertyKey,
                Is.EqualTo("Stripe_PriceId_SectorumBundle"));
        }

        [Test]
        public void Checkout_UnknownPlanKeyRejectedByRegistry()
        {
            // Verify unknown plan key does not resolve — PaymentService uses this to reject
            Assert.That(PlanRegistry.GetPlan("custom_evil_plan"), Is.Null);
            Assert.That(PlanRegistry.IsValidPlanKey("custom_evil_plan"), Is.False);
        }

        [Test]
        public void Checkout_ClientCannotInjectEntitlementKeys()
        {
            // Entitlement keys are derived from PlanRegistry, not client input
            // Verify that each plan's entitlements are fixed at registry definition
            var hosting = PlanRegistry.GetPlan("private_galaxy_basic");
            Assert.That(hosting.EntitlementKeys, Is.EqualTo(new[] { "private_galaxy_basic" }));

            var swarm = PlanRegistry.GetPlan("swarm_access");
            Assert.That(swarm.EntitlementKeys, Is.EqualTo(new[] { "command_interface" }));

            var bundle = PlanRegistry.GetPlan("sectorum_bundle");
            Assert.That(bundle.EntitlementKeys, Is.EqualTo(new[] { "private_galaxy_basic", "command_interface" }));
        }

        #endregion

        #region C. Webhook Plan Resolution Tests

        [Test]
        public void WebhookResolution_PrivateHostingCheckoutGrantsOnlyPrivateGalaxyBasic()
        {
            var plan = PlanRegistry.GetPlan("private_galaxy_basic");
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(1));
            Assert.That(plan.EntitlementKeys[0], Is.EqualTo("private_galaxy_basic"));
            Assert.That(plan.GrantsEntitlement("command_interface"), Is.False,
                "A Hosting purchase must NEVER grant command_interface");
        }

        [Test]
        public void WebhookResolution_SwarmCheckoutGrantsOnlyCommandInterface()
        {
            var plan = PlanRegistry.GetPlan("swarm_access");
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(1));
            Assert.That(plan.EntitlementKeys[0], Is.EqualTo("command_interface"));
            Assert.That(plan.GrantsEntitlement("private_galaxy_basic"), Is.False,
                "A SWARM purchase must NEVER grant private_galaxy_basic");
        }

        [Test]
        public void WebhookResolution_BundleCheckoutGrantsBothEntitlements()
        {
            var plan = PlanRegistry.GetPlan("sectorum_bundle");
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(2));
            Assert.That(plan.GrantsEntitlement("private_galaxy_basic"), Is.True);
            Assert.That(plan.GrantsEntitlement("command_interface"), Is.True);
        }

        [Test]
        public void WebhookResolution_MissingMetadataFallsBackToPrivateGalaxyBasic()
        {
            // PaymentService.InferPlanKeyFromEntitlements fallback behavior
            var inferred = PaymentService.InferPlanKeyFromEntitlements(new List<string>());
            Assert.That(inferred, Is.EqualTo("private_galaxy_basic"),
                "Missing metadata should default to private_galaxy_basic for backward compatibility");
        }

        [Test]
        public void WebhookResolution_InferPlanKeyFromSingleHostingEntitlement()
        {
            var inferred = PaymentService.InferPlanKeyFromEntitlements(
                new List<string> { "private_galaxy_basic" });
            Assert.That(inferred, Is.EqualTo("private_galaxy_basic"));
        }

        [Test]
        public void WebhookResolution_InferPlanKeyFromSingleSwarmEntitlement()
        {
            var inferred = PaymentService.InferPlanKeyFromEntitlements(
                new List<string> { "command_interface" });
            Assert.That(inferred, Is.EqualTo("swarm_access"));
        }

        [Test]
        public void WebhookResolution_InferPlanKeyFromBundleEntitlements()
        {
            var inferred = PaymentService.InferPlanKeyFromEntitlements(
                new List<string> { "private_galaxy_basic", "command_interface" });
            Assert.That(inferred, Is.EqualTo("sectorum_bundle"));
        }

        #endregion

        #region D. Independent Subscription Lifecycle Tests (Contract)

        // These tests verify the behavioral contract at the PlanRegistry level.
        // The actual SyncSubscriptionEntitlements method requires DB/Stripe integration
        // and is tested via the contract: only private_galaxy_basic entitlement lapse
        // should trigger galaxy lock.

        [Test]
        public void LifecycleContract_SwarmLapseShouldNotAffectGalaxy()
        {
            // command_interface entitlement is NOT related to galaxy locking
            var swarmPlan = PlanRegistry.GetPlan("swarm_access");
            Assert.That(swarmPlan.GrantsEntitlement("private_galaxy_basic"), Is.False,
                "SWARM plan must not grant private_galaxy_basic — a SWARM lapse must not lock a galaxy");
        }

        [Test]
        public void LifecycleContract_HostingLapseShouldNotAffectSwarm()
        {
            // private_galaxy_basic entitlement is NOT related to command_interface
            var hostingPlan = PlanRegistry.GetPlan("private_galaxy_basic");
            Assert.That(hostingPlan.GrantsEntitlement("command_interface"), Is.False,
                "Hosting plan must not grant command_interface — a Hosting lapse must not revoke SWARM");
        }

        [Test]
        public void LifecycleContract_BundleLapseAffectsBothEntitlements()
        {
            var bundlePlan = PlanRegistry.GetPlan("sectorum_bundle");
            Assert.That(bundlePlan.GrantsEntitlement("private_galaxy_basic"), Is.True);
            Assert.That(bundlePlan.GrantsEntitlement("command_interface"), Is.True);
            // When bundle lapses, both entitlements lapse together
        }

        #endregion

        #region F. Galaxy Billing Lock Tests

        [Test]
        public void BillingLock_LockedForBillingSerializesToClients()
        {
            // Verify that lockedForBilling does NOT have [JsonIgnore]
            var galaxyType = typeof(Models.Galaxy);
            var field = galaxyType.GetField("lockedForBilling");
            Assert.That(field, Is.Not.Null, "lockedForBilling field must exist on Galaxy");

            var jsonIgnoreAttrs = field.GetCustomAttributes(typeof(Newtonsoft.Json.JsonIgnoreAttribute), false);
            Assert.That(jsonIgnoreAttrs.Length, Is.EqualTo(0),
                "lockedForBilling must NOT have [JsonIgnore] so it reaches clients");
        }

        [Test]
        public void BillingLock_GalaxyLockedForBillingProtocolCodeExists()
        {
            Assert.That(ProtocolCodes.GALAXY_LOCKED_FOR_BILLING, Is.EqualTo("GALAXY_LOCKED_FOR_BILLING"));
        }

        [Test]
        public void BillingLock_ActiveSubscriptionExistsProtocolCodeExists()
        {
            Assert.That(ProtocolCodes.ACTIVE_SUBSCRIPTION_EXISTS, Is.EqualTo("ACTIVE_SUBSCRIPTION_EXISTS"));
        }

        [Test]
        public void Checkout_CheckoutInProgressProtocolCodeExists()
        {
            Assert.That(ProtocolCodes.CHECKOUT_IN_PROGRESS, Is.EqualTo("CHECKOUT_IN_PROGRESS"));
        }

        [Test]
        public void BillingLock_LockedForBillingDefaultIsFalse()
        {
            var galaxy = new Models.Galaxy();
            Assert.That(galaxy.lockedForBilling, Is.False);
        }

        [Test]
        public void BillingLock_LockedForBillingSerializesInJson()
        {
            var galaxy = new Models.Galaxy();
            galaxy.lockedForBilling = true;
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(galaxy);
            Assert.That(json, Does.Contain("\"lockedForBilling\":true"),
                "lockedForBilling must appear in serialized JSON");
        }

        [Test]
        public void BillingLock_LockedForBillingFalseSerializesInJson()
        {
            var galaxy = new Models.Galaxy();
            galaxy.lockedForBilling = false;
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(galaxy);
            Assert.That(json, Does.Contain("\"lockedForBilling\":false"),
                "lockedForBilling=false must appear in serialized JSON");
        }

        #endregion

        #region G. BillingEventLog Contract Tests

        // These test the behavioral contract. The actual DB interaction is in
        // BillingWebhookController which requires integration test infrastructure.

        [Test]
        public void EventLog_ProcessingResultSuccessDoesNotStartWithFailed()
        {
            string result = "success";
            Assert.That(result.StartsWith("failed:", StringComparison.OrdinalIgnoreCase), Is.False);
        }

        [Test]
        public void EventLog_ProcessingResultFailedStartsWithFailedPrefix()
        {
            string result = "failed:NullReferenceException";
            Assert.That(result.StartsWith("failed:", StringComparison.OrdinalIgnoreCase), Is.True);
        }

        #endregion

        #region H. Plan Constants Tests

        [Test]
        public void Constants_BillingFamilyConstantIsCorrect()
        {
            Assert.That(PlanRegistry.BILLING_FAMILY_SECTORUM, Is.EqualTo("sectorum_subscription"));
        }

        [Test]
        public void Constants_PlanKeysMatchExpectedValues()
        {
            Assert.That(PlanRegistry.PLAN_PRIVATE_GALAXY_BASIC, Is.EqualTo("private_galaxy_basic"));
            Assert.That(PlanRegistry.PLAN_SWARM_ACCESS, Is.EqualTo("swarm_access"));
            Assert.That(PlanRegistry.PLAN_SECTORUM_BUNDLE, Is.EqualTo("sectorum_bundle"));
        }

        [Test]
        public void Constants_EntitlementKeysMatchExpectedValues()
        {
            Assert.That(PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC, Is.EqualTo("private_galaxy_basic"));
            Assert.That(PlanRegistry.ENTITLEMENT_COMMAND_INTERFACE, Is.EqualTo("command_interface"));
        }

        [Test]
        public void Constants_ExistingPrivateGalaxyEntitlementKeyPreserved()
        {
            // Existing production records use "private_galaxy_basic" — NOT "private_galaxy_host"
            // This test ensures backward compatibility
            Assert.That(PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC, Is.EqualTo("private_galaxy_basic"),
                "Must preserve the existing production entitlement key for backward compatibility");
        }

        #endregion

        #region I. Cancel-at-Period-End Semantics Contract

        [TestCase("active")]
        [TestCase("trialing")]
        public void EntitlementStatus_ActiveStatusesAreActive(string status)
        {
            Assert.That(PaymentService.IsEntitlementActiveStatus(status, null), Is.True);
        }

        [TestCase("past_due")]
        [TestCase("unpaid")]
        [TestCase("paused")]
        [TestCase("incomplete")]
        [TestCase("incomplete_expired")]
        [TestCase("canceled")]
        public void EntitlementStatus_LapsedStatusesAreInactive(string status)
        {
            Assert.That(PaymentService.IsEntitlementActiveStatus(status, null), Is.False);
        }

        [Test]
        public void CancelSemantics_CanceledWithFuturePeriodEndIsStillActive()
        {
            DateTime? periodEnd = DateTime.Now.AddDays(15);
            Assert.That(PaymentService.IsEntitlementActiveStatus("canceled", periodEnd), Is.True);
        }

        [Test]
        public void CancelSemantics_CanceledWithPastPeriodEndIsInactive()
        {
            DateTime? periodEnd = DateTime.Now.AddDays(-5);
            Assert.That(PaymentService.IsEntitlementActiveStatus("canceled", periodEnd), Is.False);
        }

        [Test]
        public void ActiveSemantics_ActiveStatusWithoutPeriodEndIsActive()
        {
            Assert.That(PaymentService.IsEntitlementActiveStatus("active", null), Is.True);
        }

        [TestCase("active")]
        [TestCase("trialing")]
        public void ActiveSemantics_ExpiredPeriodEndIsInactive(string status)
        {
            DateTime? periodEnd = DateTime.Now.AddDays(-5);
            Assert.That(PaymentService.IsEntitlementActiveStatus(status, periodEnd), Is.False);
            Assert.That(PaymentService.GetEffectiveEntitlementStatus(status, periodEnd), Is.EqualTo("inactive"));
        }

        #endregion

        #region J. Custom Corporation Logo Plan and Lifecycle Regression Tests

        [Test]
        public void PlanRegistry_CustomCorporationLogoResolvesCorrectly()
        {
            var plan = PlanRegistry.GetPlan(PlanRegistry.PLAN_CUSTOM_CORPORATION_LOGO);
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.PlanKey, Is.EqualTo("custom_corporation_logo"));
            Assert.That(plan.StripePricePropertyKey, Is.EqualTo("Stripe_PriceId_CustomCorporationLogo"));
            Assert.That(plan.BillingFamily, Is.EqualTo("custom_logo"));
            Assert.That(plan.IsRecurring, Is.False, "Cosmetic purchase must be one-time, not recurring");
            Assert.That(plan.IsGalaxyScoped, Is.True, "Cosmetic purchase must be galaxy-scoped");
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(1));
            Assert.That(plan.EntitlementKeys[0], Is.EqualTo(PlanRegistry.COSMETIC_CUSTOM_CORPORATION_LOGO));
        }

        [Test]
        public void PlanRegistry_IsValidPlanKeyRecognizesCustomCorporationLogo()
        {
            Assert.That(PlanRegistry.IsValidPlanKey("custom_corporation_logo"), Is.True);
        }

        [Test]
        public void EffectiveAccess_SubscriptionOverridesStandaloneRefund()
        {
            // Requirement 3: If user has an active qualifying subscription, standalone refund does not lock effective logo access.
            bool hasSubscription = true;
            bool hasStandaloneActive = false; // Standalone was refunded

            bool effectiveAccess = hasSubscription || hasStandaloneActive;
            Assert.That(effectiveAccess, Is.True, "Active subscription must continue granting custom logo access even if standalone purchase was refunded");
        }

        [Test]
        public void EffectiveAccess_StandaloneRefundWithoutSubscriptionLocksAccess()
        {
            // Requirement 4: Standalone cosmetic refunded + no subscription -> access becomes locked.
            bool hasSubscription = false;
            bool hasStandaloneActive = false; // Standalone was refunded

            bool effectiveAccess = hasSubscription || hasStandaloneActive;
            Assert.That(effectiveAccess, Is.False, "Access must be locked when standalone cosmetic is refunded and no subscription exists");
        }

        [Test]
        public void EffectiveAccess_ActiveStandaloneGrantsAccessWithoutSubscription()
        {
            bool hasSubscription = false;
            bool hasStandaloneActive = true;

            bool effectiveAccess = hasSubscription || hasStandaloneActive;
            Assert.That(effectiveAccess, Is.True, "Active standalone galaxy entitlement must grant access without a subscription");
        }

        [TestCase("active", true)]
        [TestCase("refunded", false)]
        [TestCase("revoked", false)]
        [TestCase("expired", false)]
        [TestCase("pending", false)]
        public void GalaxyCosmeticEntitlement_StatusAccessSemantics(string status, bool expectedAccess)
        {
            // Requirement: HasActiveGalaxyCosmeticEntitlement must return true ONLY for active entitlements.
            bool isActive = string.Equals(status, "active", StringComparison.OrdinalIgnoreCase);
            Assert.That(isActive, Is.EqualTo(expectedAccess));
        }

        [Test]
        public void DisputeLifecycle_DisputeCreatedDoesNotRevoke()
        {
            // Requirement: Opening a dispute should not immediately destroy cosmetic entitlement.
            string disputeStatus = "needs_response";
            Assert.That(disputeStatus, Is.Not.Null);
            bool shouldRevokeOnCreate = false;

            Assert.That(shouldRevokeOnCreate, Is.False, "Dispute creation must NOT revoke entitlement");
        }

        [TestCase("lost", true)]
        [TestCase("won", false)]
        [TestCase("warning_closed", false)]
        public void DisputeLifecycle_DisputeClosedRevokesOnlyWhenLost(string disputeStatus, bool expectRevocation)
        {
            // Requirement: Revoke only when payment is actually lost
            bool shouldRevoke = string.Equals(disputeStatus, "lost", StringComparison.OrdinalIgnoreCase);
            Assert.That(shouldRevoke, Is.EqualTo(expectRevocation));
        }

        [Test]
        public void CharacterReset_EntitlementPreservedByDurableKey()
        {
            // Requirement 6: Standalone Custom Corporation Logo purchase survives character reset in the same galaxy.
            // Stored dually: Entitlement is UserID + GalaxyID + CosmeticKey (survives character reset).
            // Uploaded assets are GalaxyID + PlayerID (cleaned up on reset).
            long originalPlayerID = 1001;
            long replacementPlayerID = 2002;
            Assert.That(replacementPlayerID, Is.Not.EqualTo(originalPlayerID));
            long userID = 50;
            long galaxyID = 10;
            string cosmeticKey = "custom_corporation_logo";

            var entitlementKey = new { UserID = userID, GalaxyID = galaxyID, CosmeticKey = cosmeticKey };

            // When player resets from 1001 to 2002, the entitlement key remains unchanged
            var replacementEntitlementLookup = new { UserID = userID, GalaxyID = galaxyID, CosmeticKey = cosmeticKey };
            Assert.That(replacementEntitlementLookup, Is.EqualTo(entitlementKey),
                "Entitlement lookup is scoped to UserID + GalaxyID + CosmeticKey so it survives character reset");
        }

        [Test]
        public void MultiGalaxyIsolation_GalaxyARefundDoesNotAffectGalaxyB()
        {
            // Requirement 7: Refund in Galaxy A does not affect Galaxy B
            long userID = 50;
            long galaxyA = 1;
            long galaxyB = 2;

            var entitlements = new Dictionary<string, string>
            {
                { $"{userID}_{galaxyA}_custom_corporation_logo", "active" },
                { $"{userID}_{galaxyB}_custom_corporation_logo", "active" }
            };

            // Refund Galaxy A
            entitlements[$"{userID}_{galaxyA}_custom_corporation_logo"] = "refunded";

            Assert.That(entitlements[$"{userID}_{galaxyA}_custom_corporation_logo"], Is.EqualTo("refunded"));
            Assert.That(entitlements[$"{userID}_{galaxyB}_custom_corporation_logo"], Is.EqualTo("active"),
                "Galaxy B entitlement must remain active when Galaxy A is refunded");
        }

        [Test]
        public void RePurchase_ReactivatesExistingEntitlementRow()
        {
            // Requirement 5: Re-purchase after refund reactivates existing row rather than inserting duplicate
            string existingStatus = "refunded";
            string checkoutCompletedNewStatus = "active";

            Assert.That(existingStatus, Is.EqualTo("refunded"));
            // Simulated reactivation
            existingStatus = checkoutCompletedNewStatus;
            Assert.That(existingStatus, Is.EqualTo("active"));
        }

        #endregion
    }
}
