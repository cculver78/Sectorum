using System;
using System.Data;

namespace Sectorum.Models
{
    public class PveCorporationContribution
    {
        public long contributionID;
        public long objectiveID;
        public long playerID;
        public int contributionAmount;
        public string contributedSectors;
        public bool rewardClaimed;
        
        // This is loaded at runtime from Player table
        public string playerName = "";

        public static PveCorporationContribution LoadPveCorporationContribution(DataRow row)
        {
            PveCorporationContribution contribution = new PveCorporationContribution();
            contribution.contributionID = (long)row["ContributionID"];
            contribution.objectiveID = (long)row["ObjectiveID"];
            contribution.playerID = (long)row["PlayerID"];
            contribution.contributionAmount = (int)row["ContributionAmount"];
            contribution.contributedSectors = row["ContributedSectors"] != DBNull.Value ? (string)row["ContributedSectors"] : "";
            contribution.rewardClaimed = (bool)row["RewardClaimed"];
            
            if (row.Table.Columns.Contains("PlayerName") && row["PlayerName"] != DBNull.Value)
            {
                contribution.playerName = (string)row["PlayerName"];
            }
            return contribution;
        }
    }
}
