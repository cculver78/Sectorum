using Sectorum.Util;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Sectorum.Database;
using Sectorum.Services;

namespace Sectorum.Models
{
    public class Corporation : Entity, ICloneable
    {
        public long corporationID = 0;
        public long galaxyID = 0;
        public long owningPlayerID = 0;
        public String corporationName = "";
        public String invites = "";
        public long? customLogoUserID = null;
        public DateTime? customLogoAppliedDate = null;
        public long? customLogoID = null;

        // Computed at serialization time — not stored in DB
        public bool hasCustomLogo = false;
        public int customLogoRevision = 0;

        // this is loaded at runtime
        public String owningPlayerName = "";
        

        public Corporation() : base()
        {
        }

        public static Corporation LoadCorporation(DataRow row)
        {
            Corporation corp = new Corporation();
            corp.corporationID = (long)row["CorporationID"];
            corp.galaxyID = (long)row["GalaxyID"];
            corp.owningPlayerID = (long)row["OwningPlayerID"];
            corp.corporationName = (String)row["CorporationName"];
            corp.invites = row["Invites"] != DBNull.Value ? (String)row["Invites"] : "";
            corp.customLogoUserID = row.Table.Columns.Contains("CustomLogoUserID") && row["CustomLogoUserID"] != DBNull.Value ? (long?)row["CustomLogoUserID"] : null;
            corp.customLogoAppliedDate = row.Table.Columns.Contains("CustomLogoAppliedDate") && row["CustomLogoAppliedDate"] != DBNull.Value ? (DateTime?)row["CustomLogoAppliedDate"] : null;
            corp.customLogoID = row.Table.Columns.Contains("CustomLogoID") && row["CustomLogoID"] != DBNull.Value ? (long?)row["CustomLogoID"] : null;

            // this value is only added in getCorporation query
            if (row.Table.Columns.Contains("OwningPlayerName"))
            {
                corp.owningPlayerName = (String)row["OwningPlayerName"];
            }

            return corp;
        }

        public static void SaveCorporation(Corporation corp)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@CorporationID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = corp.corporationID,
            };

            db.ExecuteStoredProcedure("SaveCorporation", new Dictionary<String, dynamic>() {
                { "@GalaxyID", corp.galaxyID },
                { "@OwningPlayerID", corp.owningPlayerID },
                { "@CorporationName", corp.corporationName },
                { "@Invites", corp.invites },
                { "@CustomLogoUserID", corp.customLogoUserID },
                { "@CustomLogoAppliedDate", corp.customLogoAppliedDate },
                { "@CustomLogoID", corp.customLogoID }
                    }, new List<SqlParameter>() {
                        sp1
                    });

            if (corp.corporationID == 0)
            {
                corp.corporationID = (long)sp1.Value;
            }
        }

        public void removeInvite(String playerName)
        {
            if (invites != null)
            {
                string[] names = invites.Split(',');

                invites = "";

                foreach (String nm in names) 
                {
                    if (nm.Trim().Length > 0 && nm.Trim().ToLower() != playerName.Trim().ToLower())
                    {
                        if (invites.Length > 0)
                        {
                            invites += ",";
                        }

                        invites += nm;
                    }
                }
            }
        }

        public object Clone()
        {
            Corporation corp = (Corporation)MemberwiseClone();

            return corp;
        }

        public void PrepareForSerialization()
        {
            corporationName = StringUtil.StrongEscape(corporationName, false);
            owningPlayerName = StringUtil.StrongEscape(owningPlayerName, false);

            // B3: Resolve hasCustomLogo for the client
            if (customLogoAppliedDate.HasValue && corporationID > 0)
            {
                var result = ResolveCorporationLogoData(corporationID);
                hasCustomLogo = result.Item1;
                customLogoRevision = result.Item2;
            }
        }

        /// <summary>
        /// Resolves logo data for a corporation by its ID. Returns (hasCustomLogo, customLogoRevision).
        /// Used by entity models (Planet, Ship, SectorItem) during serialization to propagate logo flags.
        /// </summary>
        public static Tuple<bool, int> ResolveCorporationLogoData(long corporationID)
        {
            if (corporationID <= 0)
                return Tuple.Create(false, 0);

            try
            {
                DatabaseHelper logoDb = new DatabaseHelper();
                DataTable logoDt = logoDb.ExecuteSQL(@"
                    SELECT TOP 1
                        COALESCE(pp.CurrentRevision, 1) AS CurrentRevision
                    FROM dbo.Corporation c
                    INNER JOIN dbo.Player pl ON c.OwningPlayerID = pl.PlayerID AND c.GalaxyID = pl.GalaxyID
                    INNER JOIN dbo.SectorumUser su ON pl.UserID = su.UserID AND su.Active = 1
                    LEFT JOIN dbo.UserCorporationLogo l ON c.CustomLogoID = l.LogoID
                        AND l.UserID = pl.UserID AND l.GalaxyID = c.GalaxyID AND l.PlayerID = pl.PlayerID
                    LEFT JOIN dbo.PlayerCorporationLogoProfile pp ON pp.GalaxyID = c.GalaxyID AND pp.PlayerID = pl.PlayerID
                    WHERE c.CorporationID = @CorporationID
                      AND c.CustomLogoAppliedDate IS NOT NULL
                      AND l.LogoID IS NOT NULL
                      AND l.ModerationStatus = 'Approved'
                      AND l.FileStatus = 'Stored'
                      AND (
                          -- 1. Qualifying subscription (Hosting or Sectorum Bundle)
                          EXISTS (
                              SELECT 1 FROM dbo.UserEntitlement ue
                              WHERE ue.UserID = su.UserID
                                AND ue.EntitlementKey = 'private_galaxy_basic'
                                AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                                     OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                          )
                          -- 2. Standalone active galaxy cosmetic purchase
                          OR EXISTS (
                              SELECT 1 FROM dbo.GalaxyCosmeticEntitlement gce
                              WHERE gce.UserID = su.UserID
                                AND gce.GalaxyID = c.GalaxyID
                                AND gce.CosmeticKey = 'custom_corporation_logo'
                                AND gce.Status = 'active'
                          )
                      )",
                    new Dictionary<string, object> { { "@CorporationID", corporationID } });

                if (logoDt.Rows.Count > 0)
                {
                    return Tuple.Create(true, Convert.ToInt32(logoDt.Rows[0]["CurrentRevision"]));
                }
            }
            catch { /* Fail silently — default to no logo */ }

            return Tuple.Create(false, 0);
        }

    }
}
