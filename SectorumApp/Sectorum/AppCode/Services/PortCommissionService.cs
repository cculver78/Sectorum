using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

using Newtonsoft.Json;

using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public static class PortCommissionService
    {
        public static long CalculateCommission(Galaxy galaxy, long tradeValue)
        {
            if (galaxy == null || tradeValue <= 0)
            {
                return 0;
            }

            double commissionPct = galaxy.GetDoubleProperty("ownedPortTradeCommissionPct", 5.0);
            return commissionPct > 0
                ? Math.Max(0, Convert.ToInt64(Math.Floor(tradeValue * (commissionPct / 100.0))))
                : 0;
        }

        public static string GetHistory(DatabaseHelper database, long galaxyID, long portID, int maxRows = 100)
        {
            DataTable rows = database.ExecuteSQL($@"
SELECT TOP ({Math.Max(1, Math.Min(500, maxRows))}) PendingCommissionID, TradeID, LegType,
       CommissionAmount, Reason, CreatedAt, ResolvedAt, ResolutionType, ResolvedOwnerPlayerID
FROM PendingPortCommission
WHERE GalaxyID = @GalaxyID AND PortID = @PortID
ORDER BY PendingCommissionID DESC;", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PortID", portID },
            });

            List<Dictionary<string, object>> history = new List<Dictionary<string, object>>();
            foreach (DataRow row in rows.Rows)
            {
                history.Add(new Dictionary<string, object> {
                    { "pendingCommissionID", Convert.ToInt64(row["PendingCommissionID"]) },
                    { "tradeID", Convert.ToString(row["TradeID"]) },
                    { "legType", Convert.ToString(row["LegType"]) },
                    { "commissionAmount", Convert.ToInt64(row["CommissionAmount"]) },
                    { "reason", Convert.ToString(row["Reason"]) },
                    { "createdAt", Convert.ToDateTime(row["CreatedAt"]).ToUniversalTime().ToString("o") },
                    { "resolvedAt", row["ResolvedAt"] == DBNull.Value ? null : Convert.ToDateTime(row["ResolvedAt"]).ToUniversalTime().ToString("o") },
                    { "resolutionType", row["ResolutionType"] == DBNull.Value ? null : Convert.ToString(row["ResolutionType"]) },
                    { "resolvedOwnerPlayerID", row["ResolvedOwnerPlayerID"] == DBNull.Value ? 0 : Convert.ToInt64(row["ResolvedOwnerPlayerID"]) },
                });
            }

            return JsonConvert.SerializeObject(history);
        }

        public static long ApplyExternalCommission(GalaxyManager galaxyManager, Galaxy galaxy, Port port, long traderPlayerID, long tradeValue, string tradeID, string legType)
        {
            return ApplyExternalCommission(galaxyManager, galaxy, port, traderPlayerID, tradeValue, tradeID, legType, null, null);
        }

        public static long ApplyExternalCommission(GalaxyManager galaxyManager, Galaxy galaxy, Port port, long traderPlayerID, long tradeValue, string tradeID, string legType, SqlConnection connection, SqlTransaction transaction)
        {
            if (port == null || port.portType != Constants.PORT_TYPE_STANDARD || port.owningPlayerID <= 0 || port.owningPlayerID == traderPlayerID || tradeValue <= 0)
            {
                return 0;
            }

            long commission = CalculateCommission(galaxy, tradeValue);
            if (commission <= 0)
            {
                return 0;
            }

            if (!OwnerRecordExists(galaxyManager, port, connection, transaction))
            {
                RecordPendingCommission(galaxy, port, tradeID, legType, commission, connection, transaction);
                return 0;
            }

            port.ownerProfitCredits += commission;
            return commission;
        }

        public static int ResolvePendingCommissions(GalaxyManager galaxyManager, Galaxy galaxy, Port port, SqlConnection connection, SqlTransaction transaction)
        {
            if (galaxyManager == null || galaxy == null || port == null || port.owningPlayerID <= 0)
            {
                return 0;
            }

            if (!OwnerRecordExists(galaxyManager, port, connection, transaction))
            {
                return 0;
            }

            DatabaseHelper database = new DatabaseHelper();
            DataTable pending = database.ExecuteSQL(connection, transaction, @"
SELECT PendingCommissionID, CommissionAmount
FROM PendingPortCommission WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PortID = @PortID
  AND MissingOwnerPlayerID = @OwnerPlayerID AND ResolvedAt IS NULL;", new Dictionary<string, object> {
                { "@GalaxyID", galaxy.galaxyID },
                { "@PortID", port.portID },
                { "@OwnerPlayerID", port.owningPlayerID },
            });

            int resolved = 0;
            foreach (DataRow row in pending.Rows)
            {
                long commissionAmount = Convert.ToInt64(row["CommissionAmount"]);
                port.ownerProfitCredits += Math.Max(0, commissionAmount);
                database.ExecuteNonQuery(connection, transaction, @"
UPDATE PendingPortCommission
SET ResolvedAt = SYSUTCDATETIME(), ResolutionType = @ResolutionType, ResolvedOwnerPlayerID = @OwnerPlayerID
WHERE PendingCommissionID = @PendingCommissionID AND ResolvedAt IS NULL;", new Dictionary<string, object> {
                    { "@PendingCommissionID", Convert.ToInt64(row["PendingCommissionID"]) },
                    { "@ResolutionType", "OWNER_RECORD_RESTORED" },
                    { "@OwnerPlayerID", port.owningPlayerID },
                });
                resolved++;
            }

            if (resolved > 0)
            {
                ExturnLogger.Log(galaxy.galaxyID, $"Resolved {resolved} pending port commission record(s) for PortID={port.portID}.");
            }

            return resolved;
        }

        private static bool OwnerRecordExists(GalaxyManager galaxyManager, Port port, SqlConnection connection, SqlTransaction transaction)
        {
            if (connection == null || transaction == null)
            {
                return galaxyManager.playerOps.GetPlayerFromDatabase(port.galaxyID, 0, port.owningPlayerID, "") != null;
            }

            DatabaseHelper database = new DatabaseHelper();
            object count = database.ExecuteScalar(connection, transaction, @"
SELECT COUNT(1)
FROM Player WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object> {
                { "@GalaxyID", port.galaxyID },
                { "@PlayerID", port.owningPlayerID },
            });
            return count != null && Convert.ToInt32(count) == 1;
        }

        private static void RecordPendingCommission(Galaxy galaxy, Port port, string tradeID, string legType, long commission, SqlConnection connection, SqlTransaction transaction)
        {
            DatabaseHelper database = new DatabaseHelper();
            string sql = @"
IF NOT EXISTS (SELECT 1 FROM PendingPortCommission WHERE GalaxyID = @GalaxyID AND TradeID = @TradeID AND LegType = @LegType)
BEGIN
    INSERT INTO PendingPortCommission
        (GalaxyID, PortID, MissingOwnerPlayerID, TradeID, LegType, CommissionAmount, Reason, CreatedAt)
    VALUES
        (@GalaxyID, @PortID, @MissingOwnerPlayerID, @TradeID, @LegType, @CommissionAmount, @Reason, SYSUTCDATETIME())
END";
            Dictionary<string, object> parameters = new Dictionary<string, object> {
                { "@GalaxyID", galaxy.galaxyID },
                { "@PortID", port.portID },
                { "@MissingOwnerPlayerID", port.owningPlayerID },
                { "@TradeID", tradeID ?? "" },
                { "@LegType", legType ?? "UNKNOWN" },
                { "@CommissionAmount", commission },
                { "@Reason", "OWNER_RECORD_MISSING" },
            };

            if (connection == null)
            {
                database.ExecuteNonQuery(sql, parameters);
            }
            else
            {
                database.ExecuteNonQuery(connection, transaction, sql, parameters);
            }

            ExturnLogger.Log(galaxy.galaxyID, $"ADMIN WARNING: pending port commission for PortID={port.portID}, MissingOwnerPlayerID={port.owningPlayerID}, TradeID={tradeID}, Amount={commission}, Timestamp={DateTime.UtcNow:o}.");
        }
    }
}
