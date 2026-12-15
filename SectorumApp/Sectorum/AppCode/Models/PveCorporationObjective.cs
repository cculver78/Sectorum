using System;
using System.Collections.Generic;
using System.Data;

namespace Sectorum.Models
{
    public class PveCorporationObjective
    {
        public long objectiveID;
        public long galaxyID;
        public long corporationID;
        public string objectiveTitle;
        public string objectiveDescription;
        public string objectiveType;
        public long targetID;
        public int requiredAmount;
        public int currentAmount;
        public int rewardCredits;
        public int rewardXP;
        public string state;
        public DateTime generatedDate;
        public DateTime expiryDate;

        public readonly List<PveCorporationContribution> contributions = new List<PveCorporationContribution>();

        public static PveCorporationObjective LoadPveCorporationObjective(DataRow row)
        {
            PveCorporationObjective objective = new PveCorporationObjective();
            objective.objectiveID = (long)row["ObjectiveID"];
            objective.galaxyID = (long)row["GalaxyID"];
            objective.corporationID = (long)row["CorporationID"];
            objective.objectiveTitle = (string)row["ObjectiveTitle"];
            objective.objectiveDescription = (string)row["ObjectiveDescription"];
            objective.objectiveType = (string)row["ObjectiveType"];
            objective.targetID = (long)row["TargetID"];
            objective.requiredAmount = (int)row["RequiredAmount"];
            objective.currentAmount = (int)row["CurrentAmount"];
            objective.rewardCredits = (int)row["RewardCredits"];
            objective.rewardXP = (int)row["RewardXP"];
            objective.state = (string)row["State"];
            objective.generatedDate = (DateTime)row["GeneratedDate"];
            objective.expiryDate = (DateTime)row["ExpiryDate"];
            return objective;
        }
    }
}
