using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Newtonsoft.Json;

namespace Sectorum.Models
{
    public class Bounty : Entity, ICloneable
    {
        public long bountyID = 0;
        public long galaxyID = 0;
        public int bountySource = 0;
        public int bountyType = 0;
        public long offeringPlayerID = 0;
        public String targetName = "";
        public long targetPlayerID = 0;
        public long targetPortID = 0;
        public long targetPlanetID = 0;
        public long targetAmount = 0;
        public long reward = 0;
        public String details = "";
        public DateTime datePosted = new DateTime(2000, 1, 1);
        public DateTime expireDate = new DateTime(2000, 1, 1);
        public DateTime dateEarned = new DateTime(2000, 1, 1);
        public bool completed = false; // true 
        public long rewardReservedForPlayerID = 0;
        public bool closed = false;

        // pulled in by some queries
        public String offeringPlayerName = "";
        public String rewardReservedForPlayerName = "";

        public Bounty() : base()
        {
        }

        public static Bounty LoadBounty(DataRow row)
        {
            Bounty bounty = new Bounty();
            bounty.bountyID = (long)row["BountyID"];
            bounty.galaxyID = (long)row["GalaxyID"];
            bounty.bountySource = (int)row["BountySource"];
            bounty.bountyType = (int)row["BountyType"];
            bounty.offeringPlayerID = (long)row["OfferingPlayerID"];
            bounty.targetName = (string)row["TargetName"];
            bounty.targetPlayerID = (long)row["TargetPlayerID"];
            bounty.targetPortID = (long)row["TargetPortID"];
            bounty.targetPlanetID = (long)row["TargetPlanetID"];
            bounty.targetAmount = (long)row["TargetAmount"];
            bounty.reward = (long)row["Reward"];
            bounty.details = (string)row["Details"];
            bounty.datePosted = (DateTime)row["DatePosted"];
            bounty.expireDate = (DateTime)row["ExpireDate"];
            bounty.dateEarned = (DateTime)row["DateEarned"];
            bounty.completed = (bool)row["Completed"];
            bounty.rewardReservedForPlayerID = (long)row["RewardReservedForPlayerID"];
            bounty.closed = (bool)row["Closed"];

            // joined values
            bounty.offeringPlayerName = row["OfferingPlayerName"] != DBNull.Value ? (string)row["OfferingPlayerName"] : "";
            bounty.rewardReservedForPlayerName = row["RewardReservedForPlayerName"] != DBNull.Value ? (string)row["RewardReservedForPlayerName"] : "";

            return bounty;
        }

        public static void SaveBounty(Bounty bounty)
        {
            SaveBounty(bounty, null, null);
        }

        public static void SaveBounty(Bounty bounty, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@BountyID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = bounty.bountyID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", bounty.galaxyID },
                { "@BountySource", bounty.bountySource },
                { "@BountyType", bounty.bountyType },
                { "@OfferingPlayerID", bounty.offeringPlayerID },
                { "@TargetName", bounty.targetName },
                { "@TargetPlayerID", bounty.targetPlayerID },
                { "@TargetPortID", bounty.targetPortID },
                { "@TargetPlanetID", bounty.targetPlanetID },
                { "@TargetAmount", bounty.targetAmount },
                { "@Reward", bounty.reward },
                { "@Details", bounty.details },
                { "@DatePosted", bounty.datePosted },
                { "@ExpireDate", bounty.expireDate },
                { "@DateEarned", bounty.dateEarned },
                { "@Completed", bounty.completed },
                { "@RewardReservedForPlayerID", bounty.rewardReservedForPlayerID },
                { "@Closed", bounty.closed },
            };
            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };
            if (connection == null)
            {
                db.ExecuteStoredProcedure("SaveBounty", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SaveBounty", parameters, outputParameters);
            }

            if (bounty.bountyID == 0)
            {
                bounty.bountyID = (long)sp1.Value;
            }
        }

        public static void DeleteBounty(long bountyID)
        {
            db.ExecuteStoredProcedure("DeleteBounty", new Dictionary<String, dynamic>()
                {
                    {"@BountyID", bountyID},
                }
            );
        }

        public object Clone()
        {
            return (Bounty)MemberwiseClone();
        }
    }
}
