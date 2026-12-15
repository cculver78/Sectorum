using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Newtonsoft.Json;

namespace Sectorum.Models
{
    public class Warp : Entity, ICloneable
    {
        public long warpID = 0;
        public long galaxyID = 0;
        public int sectorNumberFrom = 0;
        public int sectorNumberTo = 0;
        public int warpType = 0;

        // used as a temp propary to mark warps
        [JsonIgnore]
        public bool oneWayWarp = false;

        public Warp() : base()
        {
        }

        public static Warp LoadWarp(DataRow row)
        {
            Warp warp = new Warp();
            warp.warpID = (long)row["WarpID"];
            warp.galaxyID = (long)row["GalaxyID"];
            warp.sectorNumberFrom = (int)row["SectorNumberFrom"];
            warp.sectorNumberTo = (int)row["SectorNumberTo"];
            warp.warpType = (int)row["WarpType"];

            return warp;
        }

        public static void SaveWarp(Warp warp)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@WarpID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = warp.warpID,
            };

            db.ExecuteStoredProcedure("SaveWarp", new Dictionary<String, dynamic>() {
                { "@GalaxyID", warp.galaxyID },
                { "@SectorNumberFrom", warp.sectorNumberFrom },
                { "@SectorNumberTo", warp.sectorNumberTo },
                { "@WarpType", warp.warpType },
                    }, new List<SqlParameter>() {
                        sp1
                    });

            if (warp.warpID == 0)
            {
                warp.warpID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            Warp warp = (Warp)MemberwiseClone();

            return warp;
        }
    }
}