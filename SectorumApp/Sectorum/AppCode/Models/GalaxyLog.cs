using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Newtonsoft.Json;
using Sectorum.Util;

namespace Sectorum.Models
{
    public class GalaxyLog : Entity, ICloneable
    {
        public long galaxyLogID = 0;
        public long galaxyID = 0;
        public String galaxyName = ""; // this is loaded from queries, not stored with the db
        public long playerID = 0;
        public DateTime logDate = new DateTime(2000, 1, 1);
        public bool systemMessage = false; // system message would be things like error messages; otherwise they are messages that users can see
        public bool personalMessage = false;
        public bool showAtLogin = false;
        public bool messageViewed = false;
        public String message = "";

        public GalaxyLog() : base()
        {
        }

        public static GalaxyLog LoadGalaxyLog(DataRow row)
        {
            GalaxyLog glog = new GalaxyLog();

            glog.galaxyLogID = (long)row["GalaxyLogID"];
            glog.galaxyID = (long)row["GalaxyID"];
            glog.playerID = (long)row["PlayerID"];
            glog.logDate = (DateTime)row["LogDate"];
            glog.systemMessage = (bool)row["SystemMessage"];
            glog.personalMessage = (bool)row["PersonalMessage"];
            glog.showAtLogin = (bool)row["ShowAtLogin"];
            glog.messageViewed = (bool)row["MessageViewed"];
            glog.message = (String)row["Message"];

            glog.galaxyName = (String)row["GalaxyName"];

            return glog;
        }

        public static void SaveGalaxyLog(GalaxyLog glog)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@GalaxyLogID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = glog.galaxyLogID,
            };

            db.ExecuteStoredProcedure("SaveGalaxyLogEntry", new Dictionary<String, dynamic>() {
                { "@GalaxyID", glog.galaxyID },
                { "@PlayerID", glog.playerID },
                { "@SystemMessage", glog.systemMessage },
                { "@PersonalMessage", glog.personalMessage },
                { "@ShowAtLogin", glog.showAtLogin },
                { "@MessageViewed", glog.messageViewed },
                { "@Message", glog.message },
            }, new List<SqlParameter>() {
                        sp1
                    });

            if (glog.galaxyLogID == 0)
            {
                glog.galaxyLogID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            return this.MemberwiseClone();
        }

        public void PrepareForSerialization()
        {
            message = StringUtil.StrongEscape(message, false);
        }
    }
}