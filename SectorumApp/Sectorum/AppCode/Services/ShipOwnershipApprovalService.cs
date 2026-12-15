using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public sealed class ShipOwnershipApprovalBoardingResult
    {
        public bool Approved { get; set; }
        public bool Created { get; set; }
        public long ApprovalID { get; set; }
        public long CorporationCEOPlayerID { get; set; }
        public long RequestingPlayerID { get; set; }
        public long CorporationID { get; set; }
        public long ShipID { get; set; }
        public string ShipName { get; set; }
        public string RequestingPlayerName { get; set; }
        public string CorporationName { get; set; }
        public bool RequestedClaimAsCorporate { get; set; }
        public string Response { get; set; }
        public bool ShouldNotifyCEO { get; set; }
    }

    public sealed class ShipOwnershipApprovalDecisionNotification
    {
        public long RecipientPlayerID { get; set; }
        public long ApprovalID { get; set; }
        public long ShipID { get; set; }
        public long CorporationID { get; set; }
        public long ActingPlayerID { get; set; }
        public string ActingPlayerName { get; set; }
        public string RecipientDescription { get; set; }
        public string ShipName { get; set; }
        public string CorporationName { get; set; }
        public string Status { get; set; }
        public string ActionDescription { get; set; }
    }

    public sealed class ShipOwnershipApprovalService : SectorumService
    {
        public const int ApprovalLifetimeHours = 72;

        private readonly GalaxyManager galaxyManager;

        public ShipOwnershipApprovalService(GalaxyManager gm)
        {
            galaxyManager = gm;
        }

        public static int NormalizeClaimAsCorporate(Player player, int claimAsCorporate)
        {
            return claimAsCorporate == 1 && player != null && player.corporationID > 0 ? 1 : 0;
        }

        public static bool IsCorporationCEO(Corporation corporation, Player player)
        {
            return corporation != null
                && player != null
                && corporation.corporationID > 0
                && corporation.corporationID == player.corporationID
                && corporation.owningPlayerID == player.playerID;
        }

        public static bool RequiresApproval(Ship ship, Player player, Corporation owningCorporation, int claimAsCorporate)
        {
            return ship != null
                && player != null
                && owningCorporation != null
                && ship.owningCorporationID > 0
                && !IsCorporationCEO(owningCorporation, player)
                && ShipEquipmentService.BoardingChangesEffectiveOwnership(
                    ship,
                    player,
                    NormalizeClaimAsCorporate(player, claimAsCorporate));
        }

        public ShipOwnershipApprovalBoardingResult GetOrCreateBoardingApproval(
            SqlConnection connection,
            SqlTransaction transaction,
            long galaxyID,
            Ship ship,
            Player player,
            Corporation owningCorporation,
            int claimAsCorporate)
        {
            int normalizedClaim = NormalizeClaimAsCorporate(player, claimAsCorporate);
            Dictionary<string, object> parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@ShipID", ship.shipID },
                { "@CorporationID", owningCorporation.corporationID },
                { "@RequestingPlayerID", player.playerID },
                { "@RequestedClaimAsCorporate", normalizedClaim == 1 },
                { "@RequestedCorporationID", normalizedClaim == 1 ? player.corporationID : 0 },
            };

            DataTable existing = db.ExecuteSQL(connection, transaction, @"
SELECT TOP 1 ShipOwnershipApprovalID, Status, ExpiresAt, DecidedByPlayerID
FROM dbo.ShipOwnershipApproval WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID
  AND ShipID = @ShipID
  AND CorporationID = @CorporationID
  AND RequestingPlayerID = @RequestingPlayerID
  AND RequestedClaimAsCorporate = @RequestedClaimAsCorporate
  AND RequestedCorporationID = @RequestedCorporationID
  AND Status IN ('PENDING', 'APPROVED')
ORDER BY CASE WHEN Status = 'PENDING' THEN 0 ELSE 1 END, RequestedAt DESC, ShipOwnershipApprovalID DESC;", parameters);

            if (existing.Rows.Count > 0)
            {
                DataRow row = existing.Rows[0];
                long approvalID = Convert.ToInt64(row["ShipOwnershipApprovalID"]);
                string status = Convert.ToString(row["Status"]);
                DateTime expiresAt = Convert.ToDateTime(row["ExpiresAt"]);
                long decidedByPlayerID = row["DecidedByPlayerID"] == DBNull.Value ? 0 : Convert.ToInt64(row["DecidedByPlayerID"]);

                if (expiresAt > DateTime.UtcNow)
                {
                    if (String.Equals(status, "APPROVED", StringComparison.OrdinalIgnoreCase)
                        && decidedByPlayerID == owningCorporation.owningPlayerID)
                    {
                        int consumed = db.ExecuteNonQuery(connection, transaction, @"
UPDATE dbo.ShipOwnershipApproval
SET Status = 'CONSUMED'
WHERE ShipOwnershipApprovalID = @ApprovalID AND Status = 'APPROVED' AND ExpiresAt > SYSUTCDATETIME();", new Dictionary<string, object>
                        {
                            { "@ApprovalID", approvalID }
                        });

                        if (consumed == 1)
                        {
                            return CreateResult(true, false, approvalID, galaxyID, ship, player, owningCorporation, normalizedClaim, false);
                        }
                    }
                    else if (String.Equals(status, "PENDING", StringComparison.OrdinalIgnoreCase))
                    {
                        return CreateResult(false, false, approvalID, galaxyID, ship, player, owningCorporation, normalizedClaim, false);
                    }
                }

                db.ExecuteNonQuery(connection, transaction, @"
UPDATE dbo.ShipOwnershipApproval
SET Status = 'EXPIRED'
WHERE ShipOwnershipApprovalID = @ApprovalID AND Status IN ('PENDING', 'APPROVED');", new Dictionary<string, object>
                {
                    { "@ApprovalID", approvalID }
                });
            }

            object insertedID = db.ExecuteScalar(connection, transaction, @"
INSERT INTO dbo.ShipOwnershipApproval
    (GalaxyID, ShipID, CorporationID, RequestingPlayerID, RequestedClaimAsCorporate,
     RequestedCorporationID, Status, RequestedAt, ExpiresAt)
OUTPUT INSERTED.ShipOwnershipApprovalID
VALUES
    (@GalaxyID, @ShipID, @CorporationID, @RequestingPlayerID, @RequestedClaimAsCorporate,
     @RequestedCorporationID, 'PENDING', SYSUTCDATETIME(), DATEADD(HOUR, @ApprovalLifetimeHours, SYSUTCDATETIME()));", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@ShipID", ship.shipID },
                { "@CorporationID", owningCorporation.corporationID },
                { "@RequestingPlayerID", player.playerID },
                { "@RequestedClaimAsCorporate", normalizedClaim == 1 },
                { "@RequestedCorporationID", normalizedClaim == 1 ? player.corporationID : 0 },
                { "@ApprovalLifetimeHours", ApprovalLifetimeHours },
            });

            long newApprovalID = Convert.ToInt64(insertedID);
            return CreateResult(false, true, newApprovalID, galaxyID, ship, player, owningCorporation, normalizedClaim, true);
        }

        private static ShipOwnershipApprovalBoardingResult CreateResult(
            bool approved,
            bool created,
            long approvalID,
            long galaxyID,
            Ship ship,
            Player player,
            Corporation owningCorporation,
            int claimAsCorporate,
            bool shouldNotifyCEO)
        {
            string response = approved
                ? ProtocolCodes.SUCCESS
                : ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_REQUIRED + "|" + approvalID;

            return new ShipOwnershipApprovalBoardingResult
            {
                Approved = approved,
                Created = created,
                ApprovalID = approvalID,
                CorporationCEOPlayerID = owningCorporation.owningPlayerID,
                RequestingPlayerID = player.playerID,
                CorporationID = owningCorporation.corporationID,
                ShipID = ship.shipID,
                ShipName = ship.shipName ?? "",
                RequestingPlayerName = player.playerName ?? "",
                CorporationName = owningCorporation.corporationName ?? "",
                RequestedClaimAsCorporate = claimAsCorporate == 1,
                Response = response,
                ShouldNotifyCEO = shouldNotifyCEO,
            };
        }

        public string GetShipOwnershipApprovals(long galaxyID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            db.ExecuteNonQuery(@"
UPDATE dbo.ShipOwnershipApproval
SET Status = 'EXPIRED'
WHERE GalaxyID = @GalaxyID
  AND (RequestingPlayerID = @PlayerID OR CorporationID IN
      (SELECT CorporationID FROM dbo.Corporation WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID))
  AND Status = 'PENDING' AND ExpiresAt <= SYSUTCDATETIME();", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID },
            });

            DataTable rows = db.ExecuteSQL(@"
SELECT TOP 100
    a.ShipOwnershipApprovalID AS ApprovalID,
    a.GalaxyID,
    a.ShipID,
    ISNULL(s.ShipName, '') AS ShipName,
    a.CorporationID,
    ISNULL(c.CorporationName, '') AS CorporationName,
    c.OwningPlayerID AS CorporationCEOPlayerID,
    a.RequestingPlayerID,
    ISNULL(requester.PlayerName, '') AS RequestingPlayerName,
    a.RequestedClaimAsCorporate,
    a.RequestedCorporationID,
    ISNULL(requestedCorporation.CorporationName, '') AS RequestedCorporationName,
    a.Status,
    a.RequestedAt,
    a.ExpiresAt,
    a.DecidedAt,
    ISNULL(a.DecidedByPlayerID, 0) AS DecidedByPlayerID,
    ISNULL(decider.PlayerName, '') AS DecidedByPlayerName
FROM dbo.ShipOwnershipApproval a
INNER JOIN dbo.Corporation c
    ON c.GalaxyID = a.GalaxyID AND c.CorporationID = a.CorporationID
LEFT JOIN dbo.Ship s
    ON s.GalaxyID = a.GalaxyID AND s.ShipID = a.ShipID
LEFT JOIN dbo.Player requester
    ON requester.GalaxyID = a.GalaxyID AND requester.PlayerID = a.RequestingPlayerID
LEFT JOIN dbo.Corporation requestedCorporation
    ON requestedCorporation.GalaxyID = a.GalaxyID AND requestedCorporation.CorporationID = a.RequestedCorporationID
LEFT JOIN dbo.Player decider
    ON decider.GalaxyID = a.GalaxyID AND decider.PlayerID = a.DecidedByPlayerID
WHERE a.GalaxyID = @GalaxyID
  AND (a.RequestingPlayerID = @PlayerID OR c.OwningPlayerID = @PlayerID)
  AND (a.Status = 'PENDING' OR a.RequestedAt >= DATEADD(DAY, -30, SYSUTCDATETIME()))
ORDER BY CASE WHEN a.Status = 'PENDING' THEN 0 ELSE 1 END,
         a.RequestedAt DESC,
         a.ShipOwnershipApprovalID DESC;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID },
            });

            List<ShipOwnershipApproval> approvals = new List<ShipOwnershipApproval>();
            foreach (DataRow row in rows.Rows)
            {
                ShipOwnershipApproval approval = LoadApproval(row, player.playerID);
                approvals.Add(approval);
            }

            return JsonConvert.SerializeObject(approvals);
        }

        private static ShipOwnershipApproval LoadApproval(DataRow row, long currentPlayerID)
        {
            DateTime? decidedAt = row["DecidedAt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["DecidedAt"]);
            DateTime expiresAt = Convert.ToDateTime(row["ExpiresAt"]);
            string status = Convert.ToString(row["Status"]);
            long corporationCEOPlayerID = row.Table.Columns.Contains("CorporationCEOPlayerID") && row["CorporationCEOPlayerID"] != DBNull.Value
                ? Convert.ToInt64(row["CorporationCEOPlayerID"])
                : 0;

            return new ShipOwnershipApproval
            {
                approvalID = Convert.ToInt64(row["ApprovalID"]),
                galaxyID = Convert.ToInt64(row["GalaxyID"]),
                shipID = Convert.ToInt64(row["ShipID"]),
                shipName = Convert.ToString(row["ShipName"]),
                corporationID = Convert.ToInt64(row["CorporationID"]),
                corporationName = Convert.ToString(row["CorporationName"]),
                requestingPlayerID = Convert.ToInt64(row["RequestingPlayerID"]),
                requestingPlayerName = Convert.ToString(row["RequestingPlayerName"]),
                requestedClaimAsCorporate = Convert.ToBoolean(row["RequestedClaimAsCorporate"]),
                requestedCorporationID = Convert.ToInt64(row["RequestedCorporationID"]),
                requestedCorporationName = Convert.ToString(row["RequestedCorporationName"]),
                status = status,
                requestedAt = Convert.ToDateTime(row["RequestedAt"]),
                expiresAt = expiresAt,
                decidedAt = decidedAt,
                decidedByPlayerID = Convert.ToInt64(row["DecidedByPlayerID"]),
                decidedByPlayerName = Convert.ToString(row["DecidedByPlayerName"]),
                canDecide = corporationCEOPlayerID > 0
                    ? corporationCEOPlayerID == currentPlayerID && String.Equals(status, "PENDING", StringComparison.OrdinalIgnoreCase) && expiresAt > DateTime.UtcNow
                    : false,
            };
        }

        public string DecideShipOwnershipApproval(long galaxyID, long approvalID, bool approve, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null || player.corporationID <= 0 || approvalID <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            long targetShipID = GetApprovalShipID(galaxyID, approvalID);
            string replayResponse = null;
            ShipOwnershipApprovalDecisionNotification notification = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                notification = null;
                LockEconomicRows(connection, transaction, galaxyID, 0, targetShipID, player.playerID);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                if (lockedPlayer == null)
                {
                    return ProtocolCodes.FAILURE;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "DECIDE_SHIP_OWNERSHIP", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE;
                }

                Corporation corporation = LoadLockedCorporation(connection, transaction, galaxyID, lockedPlayer.corporationID);
                DataTable rows = db.ExecuteSQL(connection, transaction, @"
SELECT TOP 1 *
FROM dbo.ShipOwnershipApproval WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND ShipOwnershipApprovalID = @ApprovalID;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@ApprovalID", approvalID },
                });

                string localResponse = ProtocolCodes.FAILURE;
                if (corporation == null || rows.Rows.Count == 0 || corporation.owningPlayerID != lockedPlayer.playerID)
                {
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                }

                DataRow row = rows.Rows[0];
                long approvalCorporationID = Convert.ToInt64(row["CorporationID"]);
                long requestingPlayerID = Convert.ToInt64(row["RequestingPlayerID"]);
                string status = Convert.ToString(row["Status"]);
                DateTime expiresAt = Convert.ToDateTime(row["ExpiresAt"]);
                if (approvalCorporationID != corporation.corporationID)
                {
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                }

                if (!String.Equals(status, "PENDING", StringComparison.OrdinalIgnoreCase))
                {
                    localResponse = ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED;
                }
                else if (expiresAt <= DateTime.UtcNow)
                {
                    db.ExecuteNonQuery(connection, transaction, @"
UPDATE dbo.ShipOwnershipApproval
SET Status = 'EXPIRED'
WHERE ShipOwnershipApprovalID = @ApprovalID AND Status = 'PENDING';", new Dictionary<string, object>
                    {
                        { "@ApprovalID", approvalID }
                    });
                    localResponse = ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_EXPIRED;
                }
                else
                {
                    string newStatus = approve ? "APPROVED" : "REJECTED";
                    int updated = db.ExecuteNonQuery(connection, transaction, @"
UPDATE dbo.ShipOwnershipApproval
SET Status = @Status, DecidedAt = SYSUTCDATETIME(), DecidedByPlayerID = @DecidedByPlayerID
WHERE ShipOwnershipApprovalID = @ApprovalID AND Status = 'PENDING' AND ExpiresAt > SYSUTCDATETIME();", new Dictionary<string, object>
                    {
                        { "@ApprovalID", approvalID },
                        { "@Status", newStatus },
                        { "@DecidedByPlayerID", lockedPlayer.playerID },
                    });

                    if (updated == 1)
                    {
                        localResponse = ProtocolCodes.SUCCESS;
                        notification = new ShipOwnershipApprovalDecisionNotification
                        {
                            RecipientPlayerID = requestingPlayerID,
                            ApprovalID = approvalID,
                            ShipID = Convert.ToInt64(row["ShipID"]),
                            CorporationID = corporation.corporationID,
                            ActingPlayerID = lockedPlayer.playerID,
                            ActingPlayerName = lockedPlayer.playerName ?? "",
                            RecipientDescription = "the requesting member",
                            ShipName = GetApprovalShipName(row),
                            CorporationName = corporation.corporationName ?? "",
                            Status = newStatus,
                            ActionDescription = approve ? "approved" : "rejected",
                        };
                    }
                    else
                    {
                        localResponse = ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED;
                    }
                }

                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });

            string finalResponse = replayResponse ?? response;
            if (replayResponse == null && notification != null && finalResponse == ProtocolCodes.SUCCESS)
            {
                ShipOwnershipApprovalDecisionNotification capturedNotification = notification;
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "shipownershipapproval", () => SendDecisionNotification(galaxyID, capturedNotification));
            }
            return finalResponse;
        }

        public string CancelShipOwnershipApproval(long galaxyID, long approvalID, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null || player.corporationID <= 0 || approvalID <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            long targetShipID = GetApprovalShipID(galaxyID, approvalID);
            string replayResponse = null;
            ShipOwnershipApprovalDecisionNotification notification = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                notification = null;
                LockEconomicRows(connection, transaction, galaxyID, 0, targetShipID, player.playerID);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                if (lockedPlayer == null)
                {
                    return ProtocolCodes.FAILURE;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "CANCEL_SHIP_OWNERSHIP", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE;
                }

                Corporation corporation = LoadLockedCorporation(connection, transaction, galaxyID, lockedPlayer.corporationID);
                DataTable rows = db.ExecuteSQL(connection, transaction, @"
SELECT TOP 1 *
FROM dbo.ShipOwnershipApproval WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND ShipOwnershipApprovalID = @ApprovalID;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@ApprovalID", approvalID },
                });

                string localResponse = ProtocolCodes.FAILURE;
                if (corporation == null || rows.Rows.Count == 0)
                {
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                }

                DataRow row = rows.Rows[0];
                long requestingPlayerID = Convert.ToInt64(row["RequestingPlayerID"]);
                if (Convert.ToInt64(row["CorporationID"]) != corporation.corporationID
                    || requestingPlayerID != lockedPlayer.playerID)
                {
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                }

                if (!String.Equals(Convert.ToString(row["Status"]), "PENDING", StringComparison.OrdinalIgnoreCase))
                {
                    localResponse = ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED;
                }
                else
                {
                    int updated = db.ExecuteNonQuery(connection, transaction, @"
UPDATE dbo.ShipOwnershipApproval
SET Status = 'CANCELLED', DecidedAt = SYSUTCDATETIME(), DecidedByPlayerID = @DecidedByPlayerID
WHERE ShipOwnershipApprovalID = @ApprovalID AND Status = 'PENDING';", new Dictionary<string, object>
                    {
                        { "@ApprovalID", approvalID },
                        { "@DecidedByPlayerID", lockedPlayer.playerID },
                    });

                    localResponse = updated == 1
                        ? ProtocolCodes.SUCCESS
                        : ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED;
                    if (updated == 1)
                    {
                        notification = new ShipOwnershipApprovalDecisionNotification
                        {
                            RecipientPlayerID = corporation.owningPlayerID,
                            ApprovalID = approvalID,
                            ShipID = Convert.ToInt64(row["ShipID"]),
                            CorporationID = corporation.corporationID,
                            ActingPlayerID = lockedPlayer.playerID,
                            ActingPlayerName = lockedPlayer.playerName ?? "",
                            RecipientDescription = "the corporation CEO",
                            ShipName = GetApprovalShipName(row),
                            CorporationName = corporation.corporationName ?? "",
                            Status = "CANCELLED",
                            ActionDescription = "cancelled",
                        };
                    }
                }

                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });

            string finalResponse = replayResponse ?? response;
            if (replayResponse == null && notification != null && finalResponse == ProtocolCodes.SUCCESS)
            {
                ShipOwnershipApprovalDecisionNotification capturedNotification = notification;
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "shipownershipapproval", () => SendDecisionNotification(galaxyID, capturedNotification));
            }
            return finalResponse;
        }

        private long GetApprovalShipID(long galaxyID, long approvalID)
        {
            object value = db.ExecuteScalar(@"
SELECT ShipID FROM dbo.ShipOwnershipApproval
WHERE GalaxyID = @GalaxyID AND ShipOwnershipApprovalID = @ApprovalID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@ApprovalID", approvalID },
            });
            return value == null || value == DBNull.Value ? 0 : Convert.ToInt64(value);
        }

        public void SendBoardingApprovalNotification(long galaxyID, ShipOwnershipApprovalBoardingResult approval)
        {
            if (approval == null || approval.CorporationCEOPlayerID <= 0)
            {
                return;
            }

            Message message = new Message(
                galaxyID,
                approval.RequestingPlayerID,
                approval.CorporationCEOPlayerID,
                Constants.MESSAGE_TYPE_PLAYER,
                "shipownershipapproval");
            string requestedClaim = approval.RequestedClaimAsCorporate ? "corporate ownership" : "personal ownership";
            message.text = (approval.RequestingPlayerName ?? "A corporation member") + " requested CEO approval to claim "
                + (approval.ShipName ?? "the ship") + " as " + requestedClaim + ".";
            message.data = approval.ApprovalID + "|PENDING";
            message.shipID = approval.ShipID;
            message.corporationID = approval.CorporationID;
            message.shipName = approval.ShipName ?? "";
            message.playerName = approval.RequestingPlayerName ?? "";
            message.corporationName = approval.CorporationName ?? "";
            galaxyManager.messenger.SendPlayerMessage(galaxyID, approval.CorporationCEOPlayerID, message, true);
        }

        private void SendDecisionNotification(long galaxyID, ShipOwnershipApprovalDecisionNotification notification)
        {
            if (notification == null || notification.RecipientPlayerID <= 0)
            {
                return;
            }

            Message message = new Message(
                galaxyID,
                notification.ActingPlayerID,
                notification.RecipientPlayerID,
                Constants.MESSAGE_TYPE_PLAYER,
                "shipownershipapproval");
            message.text = (notification.ShipName ?? "SHIP") + " ownership approval " + notification.ActionDescription + " by "
                + (notification.ActingPlayerName ?? "the corporation administrator") + ".";
            message.data = notification.ApprovalID + "|" + notification.Status;
            message.shipID = notification.ShipID;
            message.corporationID = notification.CorporationID;
            message.shipName = notification.ShipName ?? "";
            message.corporationName = notification.CorporationName ?? "";
            galaxyManager.messenger.SendPlayerMessage(galaxyID, notification.RecipientPlayerID, message, true);
        }

        private static string GetApprovalShipName(DataRow row)
        {
            return row.Table.Columns.Contains("ShipName") && row["ShipName"] != DBNull.Value
                ? Convert.ToString(row["ShipName"])
                : "SHIP";
        }
    }
}
