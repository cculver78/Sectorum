using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using System.Web;
using Newtonsoft.Json;
using Sectorum.Util;

namespace Sectorum.Models
{
    public class TavernWallMessage : Entity, ICloneable
    {
        public long tavernWallMessageID = 0;
        public long galaxyID = 0;
        public long tavernPortID = 0;
        public int tavernSource = 0;
        public long postingPlayerID = 0;
        public String message = "";
        public DateTime datePosted = new DateTime(2000, 1, 1);

        // pulled in by some queries
        public String postedByPlayerName = "";

        public TavernWallMessage() : base()
        {
        }

        public static TavernWallMessage LoadTavernWallMessage(DataRow row)
        {
            TavernWallMessage twm = new TavernWallMessage();
            twm.tavernWallMessageID = (long)row["TavernWallMessageID"];
            twm.galaxyID = (long)row["GalaxyID"];
            twm.tavernPortID = (long)row["TavernPortID"];
            twm.tavernSource = (int)row["TavernSource"];
            twm.postingPlayerID = (int)row["PostingPlayerID"];
            twm.message = (string)row["Message"];
            twm.datePosted = (DateTime)row["DatePosted"];

            // joined values
            twm.postedByPlayerName = row["PostedByPlayerName"] != DBNull.Value ? (string)row["PostedByPlayerName"] : "";
            
            return twm;
        }

        public static void SaveTavernWallMessage(TavernWallMessage twm)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@TavernWallMessageID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value =twm.tavernWallMessageID,
            };

            db.ExecuteStoredProcedure("SaveTavernWallMessage", new Dictionary<String, dynamic>() {
                { "@GalaxyID", twm.galaxyID },
                { "@TavernPortID", twm.tavernPortID },
                { "@TavernSource", twm.tavernSource },
                { "@PostingPlayerID", twm.postingPlayerID },
                { "@Message", twm.message },
                { "@DatePosted", twm.datePosted },
                    }, new List<SqlParameter>() {
                        sp1
                    });

            if (twm.tavernWallMessageID == 0)
            {
                twm.tavernWallMessageID = (long)sp1.Value;
            }
        }

        public static void DeleteTavernWallMessage(long tavernWallMessageID, long deletingPlayerID)
        {
            db.ExecuteStoredProcedure("DeleteTavernWallMessage", new Dictionary<String, dynamic>()
                {
                    {"@TavernWallMessageID", tavernWallMessageID},
                    {"@DeletingPlayerID", deletingPlayerID},
                }
            );
        }

        public object Clone()
        {
            Warp warp = (Warp)MemberwiseClone();

            return warp;
        }

        public void PrepareForSerialization()
        {
            message = StringUtil.StrongEscape(message, false);
            postedByPlayerName = StringUtil.StrongEscape(postedByPlayerName, false);
        }
    }
}