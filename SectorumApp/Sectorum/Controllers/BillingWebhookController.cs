using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System.Web.Http;
using Stripe;
using Sectorum.Database;
using Sectorum.Services;

namespace Sectorum.Controllers
{
    public class BillingWebhookController : ApiController
    {
        [HttpPost]
        [Route("server/billing/stripewebhook")]
        public async Task<IHttpActionResult> StripeWebhook()
        {
            string json = await Request.Content.ReadAsStringAsync();
            string signature = Request.Headers.Contains("Stripe-Signature")
                ? string.Join(",", Request.Headers.GetValues("Stripe-Signature"))
                : string.Empty;

            try
            {
                var stripeEvent = EventUtility.ConstructEvent(
                    json,
                    signature,
                    SectorumApp.Instance.StripeWebhookSecret,
                    throwOnApiVersionMismatch: false
                );

                DatabaseHelper db = new DatabaseHelper();

                // Idempotency check: look for existing event log entry
                DataTable dtLog = db.ExecuteStoredProcedure("GetBillingEventLog", new Dictionary<string, dynamic>
                {
                    { "@StripeEventID", stripeEvent.Id }
                });

                if (dtLog.Rows.Count > 0)
                {
                    // Check if the previous processing failed — allow retry if so
                    string previousResult = dtLog.Rows[0]["ProcessingResult"] != DBNull.Value
                        ? (string)dtLog.Rows[0]["ProcessingResult"]
                        : null;

                    if (previousResult != null && !previousResult.StartsWith("failed:", StringComparison.OrdinalIgnoreCase))
                    {
                        return Ok(); // Already successfully processed
                    }
                    // If previousResult is null or starts with "failed:", allow reprocessing
                }
                else
                {
                    // Record event before processing (preserves duplicate detection window)
                    db.ExecuteStoredProcedure("SaveBillingEventLog", new Dictionary<string, dynamic>
                    {
                        { "@StripeEventID", stripeEvent.Id },
                        { "@EventType", stripeEvent.Type },
                        { "@RawJson", json }
                    });
                }

                string processingResult = "success";
                try
                {
                    ProcessEvent(stripeEvent, db);
                }
                catch (Exception processingEx)
                {
                    processingResult = "failed:" + processingEx.Message;
                    SectorumApp.Instance.logToDisk($"Webhook processing error for {stripeEvent.Id}: {processingEx.Message}");
                }

                // Update the event log with the processing result
                bool processingResultPersisted = true;
                try
                {
                    db.ExecuteNonQuery(
                        "UPDATE BillingEventLog SET ProcessingResult = @ProcessingResult WHERE StripeEventID = @StripeEventID",
                        new Dictionary<string, object>
                        {
                            { "@ProcessingResult", processingResult },
                            { "@StripeEventID", stripeEvent.Id }
                        });
                }
                catch (Exception logEx)
                {
                    processingResultPersisted = false;
                    SectorumApp.Instance.logToDisk($"Webhook: Failed to update ProcessingResult for {stripeEvent.Id}: {logEx.Message}");
                }

                // Return a failure so Stripe retries both processing failures and
                // failures to persist the retry state.
                if (!processingResultPersisted || processingResult.StartsWith("failed:", StringComparison.OrdinalIgnoreCase))
                {
                    return InternalServerError();
                }

                return Ok();
            }
            catch (StripeException ex)
            {
                SectorumApp.Instance.logToDisk($"Webhook signature verification failed: {ex.Message}");
                return BadRequest();
            }
            catch (Exception e)
            {
                SectorumApp.Instance.logToDisk($"Webhook error: {e.Message}");
                return InternalServerError();
            }
        }

        /// <summary>
        /// Routes the Stripe event to the appropriate handler.
        /// </summary>
        private void ProcessEvent(Event stripeEvent, DatabaseHelper db)
        {
            if (stripeEvent.Type == Events.CheckoutSessionCompleted)
            {
                HandleCheckoutCompleted(stripeEvent);
            }
            else if (stripeEvent.Type == Events.CustomerSubscriptionCreated ||
                     stripeEvent.Type == Events.CustomerSubscriptionUpdated ||
                     stripeEvent.Type == Events.CustomerSubscriptionDeleted)
            {
                HandleSubscriptionLifecycle(stripeEvent);
            }
            else if (stripeEvent.Type == "invoice.paid" ||
                     stripeEvent.Type == "invoice.payment_failed")
            {
                HandleInvoiceEvent(stripeEvent);
            }
            else if (stripeEvent.Type == "charge.refunded")
            {
                HandleChargeRefunded(stripeEvent);
            }
            else if (stripeEvent.Type == "payment_intent.succeeded")
            {
                HandlePaymentIntentSucceeded(stripeEvent);
            }
            else if (stripeEvent.Type == "charge.dispute.created")
            {
                HandleDisputeCreated(stripeEvent);
            }
            else if (stripeEvent.Type == "charge.dispute.closed")
            {
                HandleDisputeClosed(stripeEvent);
            }
        }

        /// <summary>
        /// Handles checkout.session.completed by resolving the plan from metadata
        /// and creating the appropriate entitlement records.
        ///
        /// Uses session.Metadata["planKey"] as the authoritative plan identity.
        /// Falls back to "private_galaxy_basic" for pre-registry checkouts without metadata.
        /// </summary>
        private void HandleCheckoutCompleted(Event stripeEvent)
        {
            var session = stripeEvent.Data.Object as Stripe.Checkout.Session;
            if (session == null || string.IsNullOrEmpty(session.ClientReferenceId))
                return;

            if (!long.TryParse(session.ClientReferenceId, out long userID))
                return;

            string reservationToken = null;
            if (session.Metadata != null && session.Metadata.ContainsKey("checkoutReservationToken"))
            {
                reservationToken = session.Metadata["checkoutReservationToken"];
            }

            // Check for galaxy-scoped cosmetic purchase (e.g. $0.99 Custom Corporation Logo)
            if (session.Metadata != null && session.Metadata.ContainsKey("galaxyId") && session.Metadata.ContainsKey("cosmeticKey"))
            {
                if (long.TryParse(session.Metadata["galaxyId"], out long galaxyId))
                {
                    string cosmeticKey = session.Metadata["cosmeticKey"];
                    if (cosmeticKey == PlanRegistry.ENTITLEMENT_STAR_NAMING_CREDIT)
                    {
                        SectorumApp.Instance.paymentService.FulfillStarNamingCheckout(userID, galaxyId, session, stripeEvent.Id);
                    }
                    else
                    {
                        SectorumApp.Instance.paymentService.FulfillGalaxyCosmeticCheckout(
                            userID, galaxyId, cosmeticKey, session.CustomerId, session.Id, session.PaymentIntentId);
                    }

                    SectorumApp.Instance.paymentService.ReleaseCheckoutReservation(userID, session.Id, reservationToken);
                    return;
                }
            }

            // Check for account-wide cosmetic purchase (e.g. $1.00 Custom Player Picture)
            if (session.Metadata != null && session.Metadata.ContainsKey("cosmeticKey") && !session.Metadata.ContainsKey("galaxyId"))
            {
                string cosmeticKey = session.Metadata["cosmeticKey"];
                SectorumApp.Instance.paymentService.FulfillUserCosmeticCheckout(
                    userID, cosmeticKey, session.CustomerId, session.Id, session.PaymentIntentId,
                    session.AmountTotal, session.Currency, stripeEvent.Id);

                SectorumApp.Instance.paymentService.ReleaseCheckoutReservation(userID, session.Id, reservationToken);
                return;
            }

            // Resolve planKey from trusted server-generated metadata
            string planKey = null;
            if (session.Metadata != null && session.Metadata.ContainsKey("planKey"))
            {
                planKey = session.Metadata["planKey"];
            }

            // Backward compatibility: if no metadata, assume private_galaxy_basic
            // (existing subscriptions created before the registry was introduced)
            if (string.IsNullOrEmpty(planKey))
            {
                planKey = PlanRegistry.PLAN_PRIVATE_GALAXY_BASIC;
                SectorumApp.Instance.logToDisk($"Webhook checkout.session.completed: No planKey metadata for session {session.Id}, defaulting to {planKey}");
            }

            if (!string.IsNullOrEmpty(session.SubscriptionId))
            {
                SectorumApp.Instance.paymentService.CreateEntitlementFromCheckout(
                    userID, planKey, session.SubscriptionId, session.CustomerId);
            }

            // Release by both identifiers to cover webhook delivery racing the checkout
            // response that replaces the temporary reservation token with session.Id.
            SectorumApp.Instance.paymentService.ReleaseCheckoutReservation(userID, session.Id, reservationToken);

            if (string.IsNullOrEmpty(session.SubscriptionId))
                return;

            SectorumApp.Instance.paymentService.SyncSubscriptionEntitlements(userID, session.SubscriptionId);
        }

        /// <summary>
        /// Handles charge.refunded events for one-time galaxy and account cosmetic payments.
        /// </summary>
        private void HandleChargeRefunded(Event stripeEvent)
        {
            var charge = stripeEvent.Data.Object as Charge;
            if (charge == null)
                return;

            string paymentIntentId = charge.PaymentIntentId;
            bool isFullRefund = charge.Refunded;
            Tuple<long, long> starNamingOwner = GetStarNamingOwner(paymentIntentId);
            if (starNamingOwner != null)
            {
                if (isFullRefund)
                {
                    SectorumApp.Instance.paymentService.RevokeNamedStarForBillingReversal(
                        paymentIntentId, charge.Id, stripeEvent.Id, "charge.refunded", charge.Amount, charge.AmountRefunded,
                        charge.Currency, starNamingOwner.Item1, starNamingOwner.Item2);
                }
                else if (charge.AmountRefunded > 0)
                {
                    SectorumApp.Instance.paymentService.HandlePartialRefundException(
                        paymentIntentId, charge.Id, stripeEvent.Id, charge.Amount, charge.AmountRefunded,
                        charge.Currency, starNamingOwner.Item1, starNamingOwner.Item2);
                }
                return;
            }

            Tuple<long, string> cosmeticOwner = GetUserCosmeticOwner(paymentIntentId);

            if (isFullRefund && !string.IsNullOrEmpty(paymentIntentId))
            {
                SectorumApp.Instance.paymentService.RevokeGalaxyCosmeticEntitlement(
                    paymentIntentId, null, "refunded", $"Stripe charge.refunded event {stripeEvent.Id}");
                SectorumApp.Instance.paymentService.RevokeUserCosmeticEntitlement(
                    paymentIntentId, null, "refunded", $"Stripe charge.refunded event {stripeEvent.Id}",
                    charge.Id, charge.Amount, charge.AmountRefunded, charge.Currency, stripeEvent.Id,
                    cosmeticOwner?.Item1, cosmeticOwner?.Item2);
            }
            else if (!string.IsNullOrEmpty(paymentIntentId) && charge.AmountRefunded > 0)
            {
                SectorumApp.Instance.paymentService.RecordUserCosmeticPaymentEvent(
                    paymentIntentId, null, "partial_refund", charge.Id, charge.Amount,
                    charge.AmountRefunded, charge.Currency, stripeEvent.Id,
                    $"Stripe partial refund event {stripeEvent.Id}", cosmeticOwner?.Item1, cosmeticOwner?.Item2);
            }
        }

        private void HandlePaymentIntentSucceeded(Event stripeEvent)
        {
            var paymentIntent = stripeEvent.Data.Object as PaymentIntent;
            if (paymentIntent?.Metadata != null
                && paymentIntent.Metadata.ContainsKey("cosmeticKey")
                && paymentIntent.Metadata["cosmeticKey"] == PlanRegistry.ENTITLEMENT_STAR_NAMING_CREDIT
                && paymentIntent.Metadata.ContainsKey("planKey")
                && (paymentIntent.Metadata["planKey"] == PlanRegistry.PLAN_STAR_NAMING_1
                    || paymentIntent.Metadata["planKey"] == PlanRegistry.PLAN_STAR_NAMING_5)
                && paymentIntent.Metadata.ContainsKey("userId")
                && paymentIntent.Metadata.ContainsKey("galaxyId")
                && long.TryParse(paymentIntent.Metadata["userId"], out long starNamingUserId)
                && long.TryParse(paymentIntent.Metadata["galaxyId"], out long starNamingGalaxyId))
            {
                SectorumApp.Instance.paymentService.RecordStarNamingPaymentSucceeded(
                    paymentIntent.Id, paymentIntent.LatestChargeId, stripeEvent.Id,
                    paymentIntent.Amount, paymentIntent.Currency, starNamingUserId, starNamingGalaxyId);
                return;
            }

            if (paymentIntent?.Metadata == null ||
                !paymentIntent.Metadata.ContainsKey("userId") ||
                !paymentIntent.Metadata.ContainsKey("cosmeticKey") ||
                paymentIntent.Metadata.ContainsKey("galaxyId"))
            {
                return;
            }

            if (!long.TryParse(paymentIntent.Metadata["userId"], out long userID))
                return;

            SectorumApp.Instance.paymentService.RecordUserCosmeticCharge(
                userID,
                paymentIntent.Metadata["cosmeticKey"],
                paymentIntent.Id,
                paymentIntent.LatestChargeId,
                paymentIntent.Amount,
                paymentIntent.Currency,
                stripeEvent.Id);
        }

        private Tuple<long, string> GetUserCosmeticOwner(string paymentIntentId)
        {
            if (string.IsNullOrEmpty(paymentIntentId))
                return null;

            SectorumApp.Instance.paymentService.InitializeStripe();
            var paymentIntent = new PaymentIntentService().Get(paymentIntentId);
            if (paymentIntent?.Metadata == null ||
                !paymentIntent.Metadata.ContainsKey("userId") ||
                !paymentIntent.Metadata.ContainsKey("cosmeticKey") ||
                paymentIntent.Metadata.ContainsKey("galaxyId") ||
                !long.TryParse(paymentIntent.Metadata["userId"], out long userID) || userID <= 0)
            {
                return null;
            }

            return Tuple.Create(userID, paymentIntent.Metadata["cosmeticKey"]);
        }

        private Tuple<long, long> GetStarNamingOwner(string paymentIntentId)
        {
            if (string.IsNullOrEmpty(paymentIntentId))
                return null;

            SectorumApp.Instance.paymentService.InitializeStripe();
            var paymentIntent = new PaymentIntentService().Get(paymentIntentId);
            if (paymentIntent?.Metadata == null
                || !paymentIntent.Metadata.ContainsKey("userId")
                || !paymentIntent.Metadata.ContainsKey("galaxyId")
                || !paymentIntent.Metadata.ContainsKey("cosmeticKey")
                || paymentIntent.Metadata["cosmeticKey"] != PlanRegistry.ENTITLEMENT_STAR_NAMING_CREDIT
                || !long.TryParse(paymentIntent.Metadata["userId"], out long userID)
                || !long.TryParse(paymentIntent.Metadata["galaxyId"], out long galaxyID)
                || userID <= 0 || galaxyID <= 0)
            {
                return null;
            }

            return Tuple.Create(userID, galaxyID);
        }

        /// <summary>
        /// Handles charge.dispute.created events.
        /// Logs dispute audit; does NOT revoke entitlement while review is open.
        /// </summary>
        private void HandleDisputeCreated(Event stripeEvent)
        {
            var dispute = stripeEvent.Data.Object as Dispute;
            if (dispute == null)
                return;

            Tuple<long, long> starNamingOwner = GetStarNamingOwner(dispute.PaymentIntentId);
            if (starNamingOwner != null)
            {
                SectorumApp.Instance.paymentService.RecordStarNamingDispute(
                    dispute.PaymentIntentId, dispute.ChargeId, stripeEvent.Id, "created", dispute.Amount, dispute.Currency,
                    $"Stripe dispute {dispute.Id} opened", starNamingOwner.Item1, starNamingOwner.Item2);
                return;
            }

            Tuple<long, string> cosmeticOwner = GetUserCosmeticOwner(dispute.PaymentIntentId);
            SectorumApp.Instance.logToDisk($"Stripe dispute created: DisputeID={dispute.Id}, ChargeID={dispute.ChargeId}, PaymentIntentID={dispute.PaymentIntentId}, Status={dispute.Status}");
            SectorumApp.Instance.paymentService.RecordUserCosmeticPaymentEvent(
                dispute.PaymentIntentId, null, "dispute_opened", dispute.ChargeId,
                dispute.Amount, null, dispute.Currency, stripeEvent.Id,
                $"Stripe dispute {dispute.Id} opened", cosmeticOwner?.Item1, cosmeticOwner?.Item2);
        }

        /// <summary>
        /// Handles charge.dispute.closed events.
        /// Revokes entitlement only if dispute is closed as lost.
        /// </summary>
        private void HandleDisputeClosed(Event stripeEvent)
        {
            var dispute = stripeEvent.Data.Object as Dispute;
            if (dispute == null)
                return;

            string paymentIntentId = dispute.PaymentIntentId;
            string status = dispute.Status;
            Tuple<long, long> starNamingOwner = GetStarNamingOwner(paymentIntentId);
            if (starNamingOwner != null)
            {
                if (string.Equals(status, "lost", StringComparison.OrdinalIgnoreCase))
                {
                    SectorumApp.Instance.paymentService.RevokeNamedStarForBillingReversal(
                        paymentIntentId, dispute.ChargeId, stripeEvent.Id, "charge.dispute.lost", dispute.Amount, null,
                        dispute.Currency, starNamingOwner.Item1, starNamingOwner.Item2);
                }
                else
                {
                    SectorumApp.Instance.paymentService.RecordStarNamingDispute(
                        paymentIntentId, dispute.ChargeId, stripeEvent.Id, status, dispute.Amount, dispute.Currency,
                        $"Stripe dispute {dispute.Id} closed as {status}", starNamingOwner.Item1, starNamingOwner.Item2);
                }
                return;
            }

            Tuple<long, string> cosmeticOwner = GetUserCosmeticOwner(paymentIntentId);

            SectorumApp.Instance.logToDisk($"Stripe dispute closed: DisputeID={dispute.Id}, Status={status}, PaymentIntentID={paymentIntentId}");

            if (string.Equals(status, "lost", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(paymentIntentId))
            {
                SectorumApp.Instance.paymentService.RevokeGalaxyCosmeticEntitlement(
                    paymentIntentId, null, "revoked", $"Stripe dispute {dispute.Id} closed as lost");
                SectorumApp.Instance.paymentService.RevokeUserCosmeticEntitlement(
                    paymentIntentId, null, "revoked", $"Stripe dispute {dispute.Id} closed as lost",
                    dispute.ChargeId, dispute.Amount, null, dispute.Currency, stripeEvent.Id,
                    cosmeticOwner?.Item1, cosmeticOwner?.Item2);
            }
            else if (!string.IsNullOrEmpty(paymentIntentId))
            {
                SectorumApp.Instance.paymentService.RecordUserCosmeticPaymentEvent(
                    paymentIntentId, null, "dispute_" + status, dispute.ChargeId,
                    dispute.Amount, null, dispute.Currency, stripeEvent.Id,
                    $"Stripe dispute {dispute.Id} closed as {status}", cosmeticOwner?.Item1, cosmeticOwner?.Item2);
            }
        }

        /// <summary>
        /// Handles subscription lifecycle events (created, updated, deleted).
        /// Uses the specific subscription ID for targeted sync rather than broad user-wide effects.
        /// </summary>
        private void HandleSubscriptionLifecycle(Event stripeEvent)
        {
            var subscription = stripeEvent.Data.Object as Subscription;
            if (subscription == null)
                return;

            // Try targeted lookup by subscription ID first (more precise)
            long userID = GetUserIDByStripeSubscriptionID(subscription.Id);

            // Fallback to customer ID lookup for backward compatibility
            if (userID <= 0)
            {
                userID = GetUserIDByStripeCustomerID(subscription.CustomerId);
            }

            if (userID > 0)
            {
                SectorumApp.Instance.paymentService.SyncSubscriptionEntitlements(userID, subscription.Id);
            }
        }

        /// <summary>
        /// Handles invoice events (invoice.paid, invoice.payment_failed).
        /// Resolves the subscription from the invoice and syncs its entitlements.
        /// </summary>
        private void HandleInvoiceEvent(Event stripeEvent)
        {
            var invoice = stripeEvent.Data.Object as Invoice;
            if (invoice == null)
                return;

            string subscriptionId = invoice.SubscriptionId;
            if (string.IsNullOrEmpty(subscriptionId))
                return;

            // Try targeted lookup by subscription ID first
            long userID = GetUserIDByStripeSubscriptionID(subscriptionId);

            // Fallback to customer ID lookup
            if (userID <= 0 && !string.IsNullOrEmpty(invoice.CustomerId))
            {
                userID = GetUserIDByStripeCustomerID(invoice.CustomerId);
            }

            if (userID > 0)
            {
                SectorumApp.Instance.paymentService.SyncSubscriptionEntitlements(userID, subscriptionId);
            }
        }

        /// <summary>
        /// Looks up the user ID by StripeSubscriptionID — more targeted than customer lookup.
        /// </summary>
        private long GetUserIDByStripeSubscriptionID(string subscriptionId)
        {
            if (string.IsNullOrEmpty(subscriptionId))
                return 0;

            DatabaseHelper db = new DatabaseHelper();
            string sql = "SELECT TOP 1 UserID FROM UserEntitlement WHERE StripeSubscriptionID = @SubscriptionID";
            DataTable dt = db.ExecuteSQL(sql, new Dictionary<string, object>
            {
                { "@SubscriptionID", subscriptionId }
            });

            if (dt.Rows.Count > 0)
            {
                return (long)dt.Rows[0]["UserID"];
            }

            return 0;
        }

        private long GetUserIDByStripeCustomerID(string customerId)
        {
            if (string.IsNullOrEmpty(customerId))
                return 0;

            DatabaseHelper db = new DatabaseHelper();
            string sql = "SELECT TOP 1 UserID FROM UserEntitlement WHERE StripeCustomerID = @CustomerID";
            DataTable dt = db.ExecuteSQL(sql, new Dictionary<string, object>
            {
                { "@CustomerID", customerId }
            });

            if (dt.Rows.Count > 0)
            {
                return (long)dt.Rows[0]["UserID"];
            }

            return 0;
        }
    }
}
