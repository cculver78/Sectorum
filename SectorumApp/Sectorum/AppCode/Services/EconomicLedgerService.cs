using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

using Sectorum.Database;

namespace Sectorum.Services
{
    public sealed class EconomicRequestClaim
    {
        public bool HasRequest { get; private set; }
        public bool ShouldExecute { get; private set; }
        public bool PayloadConflict { get; private set; }
        public string StoredResponse { get; private set; }

        private EconomicRequestClaim() { }

        public static EconomicRequestClaim ExecuteWithoutLedger()
        {
            return new EconomicRequestClaim { HasRequest = false, ShouldExecute = true };
        }

        public static EconomicRequestClaim ExecuteWithLedger()
        {
            return new EconomicRequestClaim { HasRequest = true, ShouldExecute = true };
        }

        public static EconomicRequestClaim Replay(string response)
        {
            return new EconomicRequestClaim { HasRequest = true, ShouldExecute = false, StoredResponse = response ?? "" };
        }

        public static EconomicRequestClaim Conflict()
        {
            return new EconomicRequestClaim { HasRequest = true, ShouldExecute = false, PayloadConflict = true, StoredResponse = ProtocolCodes.IDEMPOTENCY_CONFLICT };
        }
    }

    /// <summary>
    /// Shared durable request and settlement ledger for economic mutations.
    /// All callers use it inside the same Serializable transaction that saves
    /// the ship, port, planet, and player state.
    /// </summary>
    public static class EconomicLedgerService
    {
        private static readonly TimeSpan InProgressLease = TimeSpan.FromMinutes(5);

        public static string NormalizeRequestID(string requestID)
        {
            if (String.IsNullOrWhiteSpace(requestID))
            {
                return null;
            }

            string normalized = requestID.Trim();
            if (normalized.Length <= 100)
            {
                return normalized;
            }

            return "sha256:" + RequestIdentity.ComputeCanonicalPayloadHash(new[] { normalized });
        }

        public static void LogAuditEvent(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, long playerID, string commandName, string requestIdentity, string eventType, string details)
        {
            string sql = @"
INSERT INTO EconomicRequestAuditLog (GalaxyID, PlayerID, CommandName, RequestIdentity, EventType, Details)
VALUES (@GalaxyID, @PlayerID, @CommandName, @RequestIdentity, @EventType, @Details);";
            
            var parameters = new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
                { "@CommandName", commandName ?? "UNKNOWN" },
                { "@RequestIdentity", requestIdentity ?? "UNKNOWN" },
                { "@EventType", eventType },
                { "@Details", details ?? (object)DBNull.Value }
            };

            if (connection != null && transaction != null)
            {
                database.ExecuteNonQuery(connection, transaction, sql, parameters);
            }
            else
            {
                database.ExecuteNonQuery(sql, parameters);
            }
        }

        public static EconomicRequestClaim TryClaimRequest(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, long playerID, string commandName, RequestIdentity identity)
        {
            if (identity == null || string.IsNullOrWhiteSpace(identity.NormalizedRequestId))
            {
                return EconomicRequestClaim.ExecuteWithoutLedger();
            }

            string requestID = identity.NormalizedRequestId;
            string payloadHash = identity.PayloadHash;
            commandName = commandName ?? "ECONOMIC_COMMAND";

            DataTable existing = database.ExecuteSQL(connection, transaction, @"
SELECT CommandName, Status, PayloadHash, Response, StartedAt
FROM EconomicRequestLedger WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND RequestID = @RequestID;", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
                { "@RequestID", requestID },
            });

            if (existing.Rows.Count > 0)
            {
                DataRow row = existing.Rows[0];
                string storedHash = Convert.ToString(row["PayloadHash"]);
                string storedCommand = Convert.ToString(row["CommandName"]);
                if (!String.Equals(storedCommand, commandName, StringComparison.OrdinalIgnoreCase)
                    || !String.Equals(storedHash, payloadHash, StringComparison.OrdinalIgnoreCase))
                {
                    LogAuditEvent(database, connection, transaction, galaxyID, playerID, commandName, requestID, "CONFLICT_DETECTED", $"Payload Hash mismatch. Stored: {storedHash}, Provided: {payloadHash}, StoredCommand: {storedCommand}");
                    return EconomicRequestClaim.Conflict();
                }

                string status = Convert.ToString(row["Status"]);
                if (String.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase))
                {
                    LogAuditEvent(database, connection, transaction, galaxyID, playerID, commandName, requestID, "REPLAY_BLOCKED", "Blocked replay of completed request.");
                    return EconomicRequestClaim.Replay(Convert.ToString(row["Response"]));
                }

                DateTime startedAt = Convert.ToDateTime(row["StartedAt"]);
                if (startedAt <= DateTime.UtcNow.Subtract(InProgressLease))
                {
                    database.ExecuteNonQuery(connection, transaction, @"
UPDATE EconomicRequestLedger
SET Attempts = Attempts + 1, StartedAt = SYSUTCDATETIME()
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND RequestID = @RequestID
    AND Status = 'IN_PROGRESS';", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@PlayerID", playerID },
                        { "@RequestID", requestID },
                    });
                    TrackClaimForTransaction(database, connection, transaction, galaxyID, playerID, requestID);
                    LogAuditEvent(database, connection, transaction, galaxyID, playerID, commandName, requestID, "STALE_REQUEST_RECLAIMED", "The expired in-progress request lease was reclaimed.");
                    return EconomicRequestClaim.ExecuteWithLedger();
                }

                LogAuditEvent(database, connection, transaction, galaxyID, playerID, commandName, requestID, "REPLAY_IN_PROGRESS", "Replay received while original request is still in progress.");
                return EconomicRequestClaim.Replay(ProtocolCodes.REQUEST_IN_PROGRESS);
            }

            database.ExecuteNonQuery(connection, transaction, @"
INSERT INTO EconomicRequestLedger
    (GalaxyID, PlayerID, RequestID, CommandName, PayloadHash, Status, Attempts, StartedAt)
VALUES
    (@GalaxyID, @PlayerID, @RequestID, @CommandName, @PayloadHash, 'IN_PROGRESS', 1, SYSUTCDATETIME());", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
                { "@RequestID", requestID },
                { "@CommandName", commandName },
                { "@PayloadHash", payloadHash ?? "" },
            });

            TrackClaimForTransaction(database, connection, transaction, galaxyID, playerID, requestID);
            return EconomicRequestClaim.ExecuteWithLedger();
        }

        private static void TrackClaimForTransaction(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, long playerID, string requestID)
        {
            database.ExecuteNonQuery(connection, transaction, @"
IF OBJECT_ID('tempdb..#EconomicMutationClaims') IS NULL
BEGIN
    CREATE TABLE #EconomicMutationClaims
    (
        GalaxyID BIGINT NOT NULL,
        PlayerID BIGINT NOT NULL,
        RequestID NVARCHAR(100) NOT NULL,
        PRIMARY KEY (GalaxyID, PlayerID, RequestID)
    );
END;

IF NOT EXISTS
(
    SELECT 1 FROM #EconomicMutationClaims
    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND RequestID = @RequestID
)
BEGIN
    INSERT INTO #EconomicMutationClaims (GalaxyID, PlayerID, RequestID)
    VALUES (@GalaxyID, @PlayerID, @RequestID);
END;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
                { "@RequestID", requestID }
            });
        }

        private static void CompleteUnfinishedClaims(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, string response)
        {
            database.ExecuteNonQuery(connection, transaction, @"
IF OBJECT_ID('tempdb..#EconomicMutationClaims') IS NOT NULL
BEGIN
    UPDATE ledger
    SET Status = 'COMPLETED',
        Response = @Response,
        CompletedAt = SYSUTCDATETIME()
    FROM EconomicRequestLedger ledger
    INNER JOIN #EconomicMutationClaims claim
        ON claim.GalaxyID = ledger.GalaxyID
        AND claim.PlayerID = ledger.PlayerID
        AND claim.RequestID = ledger.RequestID
    WHERE ledger.Status = 'IN_PROGRESS';

    DELETE FROM #EconomicMutationClaims;
END;", new Dictionary<string, object>
            {
                { "@Response", response ?? "" }
            });
        }

        /// <summary>
        /// Checks an already-created request before command preflight. This
        /// lets a committed retry replay its response even if the player's
        /// current ship state has changed since the original mutation.
        /// The transaction still claims the request again before a new
        /// mutation, so concurrent first attempts remain serialized.
        /// </summary>
        public static EconomicRequestClaim GetExistingRequest(DatabaseHelper database, long galaxyID, long playerID, string commandName, RequestIdentity identity)
        {
            if (identity == null || string.IsNullOrWhiteSpace(identity.NormalizedRequestId))
            {
                return null;
            }

            string requestID = identity.NormalizedRequestId;
            string payloadHash = identity.PayloadHash;
            commandName = commandName ?? "ECONOMIC_COMMAND";

            DataTable existing = database.ExecuteSQL(@"
SELECT CommandName, Status, PayloadHash, Response, StartedAt
FROM EconomicRequestLedger
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND RequestID = @RequestID;", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
                { "@RequestID", requestID },
            });

            if (existing.Rows.Count == 0)
            {
                return null;
            }

            DataRow row = existing.Rows[0];
            if (!String.Equals(Convert.ToString(row["CommandName"]), commandName, StringComparison.OrdinalIgnoreCase)
                || !String.Equals(Convert.ToString(row["PayloadHash"]), payloadHash, StringComparison.OrdinalIgnoreCase))
            {
                LogAuditEvent(database, null, null, galaxyID, playerID, commandName, requestID, "PREFLIGHT_CONFLICT", "Preflight detected payload mismatch.");
                return EconomicRequestClaim.Conflict();
            }

            string status = Convert.ToString(row["Status"]);
            if (!String.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                && Convert.ToDateTime(row["StartedAt"]) <= DateTime.UtcNow.Subtract(InProgressLease))
            {
                return null;
            }

            if (String.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                LogAuditEvent(database, null, null, galaxyID, playerID, commandName, requestID, "PREFLIGHT_REPLAY", "Preflight replay of completed request.");
            }
            else
            {
                LogAuditEvent(database, null, null, galaxyID, playerID, commandName, requestID, "PREFLIGHT_IN_PROGRESS", "Preflight replay of in-progress request.");
            }

            return EconomicRequestClaim.Replay(String.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                ? Convert.ToString(row["Response"])
                : ProtocolCodes.REQUEST_IN_PROGRESS);
        }

        public static void CompleteRequest(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, long playerID, RequestIdentity identity, string response)
        {
            if (identity == null || string.IsNullOrWhiteSpace(identity.NormalizedRequestId))
            {
                return;
            }

            int completed = database.ExecuteNonQuery(connection, transaction, @"
UPDATE EconomicRequestLedger
SET Status = 'COMPLETED', Response = @Response, CompletedAt = SYSUTCDATETIME()
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND RequestID = @RequestID AND Status = 'IN_PROGRESS';", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
                { "@RequestID", identity.NormalizedRequestId },
                { "@Response", response ?? "" },
            });
            if (completed != 1)
            {
                throw new InvalidOperationException("The economic request ledger could not be completed.");
            }
        }

        public static void CleanupExpiredRecords(DatabaseHelper database)
        {
            database.ExecuteNonQuery(@"
DELETE FROM PasswordResetToken
WHERE ExpiresAt < DATEADD(DAY, -1, SYSUTCDATETIME())
   OR ConsumedAt < DATEADD(DAY, -1, SYSUTCDATETIME());

DELETE FROM EconomicRequestLedger
WHERE Status = 'COMPLETED'
  AND CompletedAt < DATEADD(DAY, -90, SYSUTCDATETIME());");
        }

        public static string ExecuteMutationWithRetry(DatabaseHelper database, Func<SqlConnection, SqlTransaction, string> mutationLogic)
        {
            int maxRetries = 3;
            int retries = 0;

            while (true)
            {
                try
                {
                    string response = ProtocolCodes.FAILURE;
                    database.ExecuteTransaction((connection, transaction) =>
                    {
                        response = mutationLogic(connection, transaction);
                        CompleteUnfinishedClaims(database, connection, transaction, response);
                    });
                    return response;
                }
                catch (SqlException ex)
                {
                    if (ex.Number == 1205 && retries < maxRetries) // Deadlock
                    {
                        retries++;
                        System.Threading.Thread.Sleep(50 * retries);
                        continue;
                    }
                    throw;
                }
            }
        }

        public static void RecordPortTrade(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string tradeID, long playerID, long portID, string commandName, string goodsType, int quantity, long tradeValue, long commissionAmount, string legType)
        {
            database.ExecuteNonQuery(connection, transaction, @"
INSERT INTO PortTradeLedger
    (GalaxyID, TradeID, PlayerID, PortID, CommandName, GoodsType, Quantity, TradeValue, CommissionAmount, LegType, CreatedAt)
VALUES
    (@GalaxyID, @TradeID, @PlayerID, @PortID, @CommandName, @GoodsType, @Quantity, @TradeValue, @CommissionAmount, @LegType, SYSUTCDATETIME());", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@TradeID", tradeID ?? Guid.NewGuid().ToString("N") },
                { "@PlayerID", playerID },
                { "@PortID", portID },
                { "@CommandName", commandName ?? "PORT_TRADE" },
                { "@GoodsType", goodsType ?? "" },
                { "@Quantity", quantity },
                { "@TradeValue", tradeValue },
                { "@CommissionAmount", commissionAmount },
                { "@LegType", legType ?? "UNKNOWN" },
            });
        }

        public static bool TryStartAgreementRun(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string exturnID, long planetID, long portID)
        {
            DataTable existing = database.ExecuteSQL(connection, transaction, @"
SELECT Status
FROM PortAgreementRun WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND ExturnID = @ExturnID AND PlanetID = @PlanetID AND PortID = @PortID;", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ExturnID", exturnID ?? "" },
                { "@PlanetID", planetID },
                { "@PortID", portID },
            });

            if (existing.Rows.Count > 0)
            {
                string status = Convert.ToString(existing.Rows[0]["Status"]);
                return !String.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                    && !String.Equals(status, "BLOCKED", StringComparison.OrdinalIgnoreCase)
                    && !String.Equals(status, "SKIPPED", StringComparison.OrdinalIgnoreCase);
            }

            database.ExecuteNonQuery(connection, transaction, @"
INSERT INTO PortAgreementRun
    (GalaxyID, ExturnID, PlanetID, PortID, Status, StartedAt)
VALUES
    (@GalaxyID, @ExturnID, @PlanetID, @PortID, 'IN_PROGRESS', SYSUTCDATETIME());", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ExturnID", exturnID ?? "" },
                { "@PlanetID", planetID },
                { "@PortID", portID },
            });

            return true;
        }

        public static void RecordAgreementTrade(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string exturnID, long planetID, long portID, string goodsType, string legType, int requestedQuantity, int acceptedQuantity, long tradeValue, long commissionAmount, string result)
        {
            database.ExecuteNonQuery(connection, transaction, @"
INSERT INTO PortAgreementTradeLedger
    (GalaxyID, ExturnID, PlanetID, PortID, GoodsType, LegType, RequestedQuantity, AcceptedQuantity, TradeValue, CommissionAmount, Result, CreatedAt)
VALUES
    (@GalaxyID, @ExturnID, @PlanetID, @PortID, @GoodsType, @LegType, @RequestedQuantity, @AcceptedQuantity, @TradeValue, @CommissionAmount, @Result, SYSUTCDATETIME());", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ExturnID", exturnID ?? "" },
                { "@PlanetID", planetID },
                { "@PortID", portID },
                { "@GoodsType", goodsType ?? "" },
                { "@LegType", legType ?? "UNKNOWN" },
                { "@RequestedQuantity", requestedQuantity },
                { "@AcceptedQuantity", acceptedQuantity },
                { "@TradeValue", tradeValue },
                { "@CommissionAmount", commissionAmount },
                { "@Result", result ?? "" },
            });
        }

        public static void CompleteAgreementRun(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string exturnID, long planetID, long portID, int goodsSold, int goodsPurchased, long creditsDeposited, string result)
        {
            database.ExecuteNonQuery(connection, transaction, @"
UPDATE PortAgreementRun
SET Status = @Status, GoodsSold = @GoodsSold, GoodsPurchased = @GoodsPurchased,
    CreditsDeposited = @CreditsDeposited, Result = @Result, CompletedAt = SYSUTCDATETIME()
WHERE GalaxyID = @GalaxyID AND ExturnID = @ExturnID AND PlanetID = @PlanetID AND PortID = @PortID AND Status = 'IN_PROGRESS';", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ExturnID", exturnID ?? "" },
                { "@PlanetID", planetID },
                { "@PortID", portID },
                { "@Status", String.Equals(result, "BLOCKED", StringComparison.OrdinalIgnoreCase) || String.Equals(result, "SKIPPED", StringComparison.OrdinalIgnoreCase) ? result : "COMPLETED" },
                { "@GoodsSold", goodsSold },
                { "@GoodsPurchased", goodsPurchased },
                { "@CreditsDeposited", creditsDeposited },
                { "@Result", result ?? "" },
            });
        }
    }
}
