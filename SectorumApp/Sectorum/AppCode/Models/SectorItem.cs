using Newtonsoft.Json;
using Sectorum.Util;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Numerics;
using System.Web;
using static System.Net.Mime.MediaTypeNames;

namespace Sectorum.Models
{
    public class SectorItem : Entity, ICloneable
    {
        public long sectorItemID = 0;
        public long galaxyID = 0;
        public int sectorNumber = 0;
        public String itemKey = "";
        public long owningPlayerID = 0;
        public long owningCorporationID = 0;
        public int itemCount = 0;
        public int damagedCount = 0;
        public String itemData = "";
        public String owningPlayerName = "";
        public String owningCorporationName = "";
        public DateTime deployDate = DateTime.Parse("1/1/2000");

        // Computed at serialization time — not stored in DB
        public bool hasCustomLogo = false;
        public int customLogoRevision = 0;

        [JsonIgnore]
        public int TotalCount
        {
            get
            {
                return itemCount + damagedCount;
            }
        }

        [JsonIgnore]
        public bool IsPveObjective
        {
            get
            {
                return itemKey == "itemPirateNest" || itemKey == "itemAlienOutpost";
            }
        }

        [JsonIgnore]
        public bool IsPirateNest => itemKey == "itemPirateNest";

        [JsonIgnore]
        public bool IsAlienOutpost => itemKey == "itemAlienOutpost";

        [JsonIgnore]
        public bool IsActivePveObjective
        {
            get
            {
                if (!IsPveObjective) return false;
                var state = PveState;
                return state != null && state.state == "active";
            }
        }

        [JsonIgnore]
        public PveObjectiveState PveState
        {
            get
            {
                if (!IsPveObjective) return null;
                return PveObjectiveState.Parse(itemData, sectorItemID, itemCount);
            }
        }

        public SectorItem() : base()
        {
        }

        public static SectorItem LoadSectorItem(DataRow row)
        {
            SectorItem si = new SectorItem();

            si.sectorItemID = (long)row["SectorItemID"];
            si.galaxyID = (long)row["GalaxyID"];
            si.sectorNumber = (int)row["SectorNumber"];
            si.itemKey = (string)row["ItemKey"];
            si.owningPlayerID = (long)row["OwningPlayerID"];
            si.owningCorporationID = (long)row["OwningCorporationID"];
            si.itemCount = (int)row["ItemCount"];
            si.damagedCount = (int)row["DamagedCount"];
            si.itemData = (string)row["ItemData"];
            si.owningPlayerName = (string)row["OwningPlayerName"];

            if (row.Table.Columns.Contains("CorporationName"))
            {
                si.owningCorporationName = row["CorporationName"] != DBNull.Value ? (string)row["CorporationName"] : "";
            }
            else
            {
                si.owningCorporationName = row["OwningCorporationName"] != DBNull.Value ? (string)row["OwningCorporationName"] : "";
            }

            si.deployDate = (DateTime)row["DeployDate"];

            return si;
        }

        public static void SaveSectorItem(SectorItem si)
        {
            SaveSectorItem(si, null, null);
        }

        public static void SaveSectorItem(SectorItem si, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@SectorItemID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = si.sectorItemID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                 { "@GalaxyID", si.galaxyID },
                 { "@SectorNumber", si.sectorNumber },
                 { "@ItemKey", si.itemKey },
                 { "@OwningPlayerID", si.owningPlayerID },
                 { "@OwningCorporationID", si.owningCorporationID },
                 { "@ItemCount", si.itemCount },
                 { "@DamagedCount", si.damagedCount },
                 { "@ItemData", si.itemData },
                 { "@OwningPlayerName", si.owningPlayerName },
                 { "@OwningCorporationName", si.owningCorporationName },
                 { "@DeployDate", si.deployDate },
            };
            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SaveSectorItem", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SaveSectorItem", parameters, outputParameters);
            }

            if (si.sectorItemID == 0)
            {
                si.sectorItemID = (long)sp1.Value;
            }
        }

        public static void DeleteSectorItem(long sectorItemID)
        {
            db.ExecuteStoredProcedure("DeleteSectorItem", new Dictionary<String, dynamic>() {
                 { "@SectorItemID", sectorItemID },
            });
        }

        public object Clone()
        {
            return (SectorItem)MemberwiseClone();
        }

        public void PrepareForSerialization()
        {
            PrepareForSerialization(null);
        }

        public void PrepareForSerialization(Dictionary<long, Tuple<bool, int>> logoCache)
        {
            itemData = StringUtil.StrongEscape(itemData, false);
            owningPlayerName = StringUtil.StrongEscape(owningPlayerName, false);
            owningCorporationName = StringUtil.StrongEscape(owningCorporationName, false);

            if (owningCorporationID > 0)
            {
                if (logoCache != null && logoCache.ContainsKey(owningCorporationID))
                {
                    hasCustomLogo = logoCache[owningCorporationID].Item1;
                    customLogoRevision = logoCache[owningCorporationID].Item2;
                }
                else
                {
                    var result = Corporation.ResolveCorporationLogoData(owningCorporationID);
                    hasCustomLogo = result.Item1;
                    customLogoRevision = result.Item2;
                }
            }
        }
    }
}
