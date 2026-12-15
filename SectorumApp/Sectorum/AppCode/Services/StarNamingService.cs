using System;
using System.Collections.Generic;
using System.Data;
using Newtonsoft.Json;
using Sectorum.Database;
using Sectorum.Models;
using Sectorum.Util;

namespace Sectorum.Services
{
    public class StarNamingService
    {
        public string ProcessCommand(string commandName, CommandArgs args, SectorumUser user, Galaxy galaxy, Player player, RequestIdentity identity)
        {
            if (user == null || galaxy == null || galaxy.galaxyID <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            if (player == null || player.playerID <= 0 || player.userID != user.userID || player.galaxyID != galaxy.galaxyID)
            {
                return ProtocolCodes.PLAYER_NOT_FOUND;
            }

            switch (commandName)
            {
                case "getstarnamingstatus":
                    return GetStarNamingStatus(user, galaxy);
                case "getvisiblenamedstars":
                    return GetVisibleNamedStars(galaxy);
                case "geteligiblestars":
                    return GetEligibleStars(galaxy);
                case "nameastar":
                    return NameAStar(user, galaxy, player, args, identity);
                default:
                    return ProtocolCodes.FAILURE;
            }
        }

        private string GetStarNamingStatus(SectorumUser user, Galaxy galaxy)
        {
            DatabaseHelper db = new DatabaseHelper();
            object credits = db.ExecuteScalar(@"
SELECT ISNULL(SUM(CreditDelta), 0)
FROM dbo.GalaxyStarNamingTransaction
WHERE UserID = @UserID AND GalaxyID = @GalaxyID", new Dictionary<string, object>
            {
                { "@UserID", user.userID },
                { "@GalaxyID", galaxy.galaxyID }
            });

            DataTable dtStars = db.ExecuteSQL(@"
                SELECT n.NamedStarID, n.DecorativeStarID, n.DisplayName AS CustomName,
                       n.ModerationStatus, d.StarIdentifier AS OriginalName,
                       d.Col, d.Row, d.SubColOffset, d.SubRowOffset, d.SpectralClass, n.CreatedDate
                FROM dbo.GalaxyNamedStar n
                JOIN dbo.GalaxyDecorativeStar d ON n.DecorativeStarID = d.DecorativeStarID
                WHERE n.UserID = @UserID AND n.GalaxyID = @GalaxyID AND n.Active = 1
                ORDER BY n.CreatedDate DESC", new Dictionary<string, object>
            {
                { "@UserID", user.userID },
                { "@GalaxyID", galaxy.galaxyID }
            });

            var stars = new List<Dictionary<string, object>>();
            foreach (DataRow row in dtStars.Rows)
            {
                stars.Add(new Dictionary<string, object>
                {
                    { "NamedStarID", row["NamedStarID"] },
                    { "DecorativeStarID", row["DecorativeStarID"] },
                    { "CustomName", row["CustomName"] },
                    { "ModerationStatus", row["ModerationStatus"] },
                    { "OriginalName", row["OriginalName"] },
                    { "Col", row["Col"] },
                    { "Row", row["Row"] },
                    { "SubColOffset", row["SubColOffset"] },
                    { "SubRowOffset", row["SubRowOffset"] },
                    { "SpectralClass", row["SpectralClass"] },
                    { "CreatedDate", row["CreatedDate"] }
                });
            }

            return JsonConvert.SerializeObject(new Dictionary<string, object>
            {
                { "creditsAvailable", Convert.ToInt64(credits) },
                { "activeNamedStars", stars }
            });
        }

        private string GetVisibleNamedStars(Galaxy galaxy)
        {
            DatabaseHelper db = new DatabaseHelper();
            DataTable dtStars = db.ExecuteStoredProcedure("GetVisibleNamedStars", new Dictionary<string, dynamic>
            {
                { "@GalaxyID", galaxy.galaxyID }
            });

            return JsonConvert.SerializeObject(ToDictionaryList(dtStars));
        }

        private string GetEligibleStars(Galaxy galaxy)
        {
            DatabaseHelper db = new DatabaseHelper();
            DataTable dtStars = db.ExecuteStoredProcedure("GetEligibleDecorativeStars", new Dictionary<string, dynamic>
            {
                { "@GalaxyID", galaxy.galaxyID }
            });

            return JsonConvert.SerializeObject(ToDictionaryList(dtStars));
        }

        private static List<Dictionary<string, object>> ToDictionaryList(DataTable table)
        {
            var result = new List<Dictionary<string, object>>();
            foreach (DataRow row in table.Rows)
            {
                var item = new Dictionary<string, object>();
                foreach (DataColumn column in table.Columns)
                {
                    item[column.ColumnName] = row[column];
                }
                result.Add(item);
            }
            return result;
        }

        private string NameAStar(SectorumUser user, Galaxy galaxy, Player player, CommandArgs args, RequestIdentity identity)
        {
            if (galaxy.lockedForBilling)
            {
                return ProtocolCodes.GALAXY_LOCKED_FOR_BILLING;
            }
            if (galaxy.closed || galaxy.gameOver)
            {
                return ProtocolCodes.STAR_NAMING_GALAXY_CLOSED;
            }
            if (args.long0 != galaxy.galaxyID || args.long1 <= 0)
            {
                return ProtocolCodes.INVALID_STAR_NAMING_REQUEST;
            }

            string customName = args.string2 == null ? "" : args.string2.Trim();
            if (!InputValidator.ValidateStarName(customName, out _))
            {
                return ProtocolCodes.INVALID_STAR_NAME;
            }
            if (identity == null || !identity.HasRequestId)
            {
                return ProtocolCodes.INVALID_REQUEST_ID;
            }

            DatabaseHelper db = new DatabaseHelper();
            string result = EconomicLedgerService.ExecuteMutationWithRetry(db, (conn, tx) =>
            {
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, conn, tx, galaxy.galaxyID, player.playerID, "NAME_A_STAR", identity);

                if (claim != null && !claim.ShouldExecute)
                {
                    return claim.StoredResponse ?? ProtocolCodes.REQUEST_IN_PROGRESS;
                }

                DataTable response = db.ExecuteStoredProcedure(conn, tx, "ClaimAndNameStar", new Dictionary<string, dynamic>
                {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@UserID", user.userID },
                    { "@PlayerID", player.playerID },
                    { "@PlayerName", player.playerName },
                    { "@DecorativeStarID", args.long1 },
                    { "@DisplayName", customName }
                });

                if (response.Rows.Count == 0 || !response.Columns.Contains("ResultCode"))
                {
                    return ProtocolCodes.FAILURE;
                }

                return MapResultCode(Convert.ToString(response.Rows[0]["ResultCode"]));
            });

            return result;
        }

        private static string MapResultCode(string resultCode)
        {
            switch (resultCode)
            {
                case "SUCCESS": return ProtocolCodes.SUCCESS;
                case "INSUFFICIENT_CREDITS": return ProtocolCodes.INSUFFICIENT_STAR_NAMING_CREDITS;
                case "STAR_ALREADY_CLAIMED": return ProtocolCodes.STAR_ALREADY_CLAIMED;
                case "NAME_ALREADY_EXISTS": return ProtocolCodes.STAR_NAME_ALREADY_EXISTS;
                case "STAR_NOT_FOUND": return ProtocolCodes.STAR_NOT_FOUND;
                case "GALAXY_LOCKED_FOR_BILLING": return ProtocolCodes.GALAXY_LOCKED_FOR_BILLING;
                case "GALAXY_CLOSED": return ProtocolCodes.STAR_NAMING_GALAXY_CLOSED;
                case "LOCK_TIMEOUT": return ProtocolCodes.SYSTEM_BUSY;
                default: return ProtocolCodes.FAILURE;
            }
        }
    }
}
