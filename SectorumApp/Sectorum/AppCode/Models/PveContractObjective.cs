using System.Data;

namespace Sectorum.Models
{
    public class PveContractObjective
    {
        public long objectiveID;
        public long contractID;
        public string objectiveType;
        public long targetID;
        public string targetName;
        public int targetSectorNumber;
        public int requiredAmount;
        public int currentAmount;

        public static PveContractObjective LoadPveContractObjective(DataRow row)
        {
            PveContractObjective objective = new PveContractObjective();
            objective.objectiveID = (long)row["ObjectiveID"];
            objective.contractID = (long)row["ContractID"];
            objective.objectiveType = (string)row["ObjectiveType"];
            objective.targetID = (long)row["TargetID"];
            objective.targetName = row.Table.Columns.Contains("TargetName") && row["TargetName"] != System.DBNull.Value
                ? (string)row["TargetName"]
                : "";
            objective.targetSectorNumber = row.Table.Columns.Contains("TargetSectorNumber") && row["TargetSectorNumber"] != System.DBNull.Value
                ? (int)row["TargetSectorNumber"]
                : 0;
            objective.requiredAmount = (int)row["RequiredAmount"];
            objective.currentAmount = (int)row["CurrentAmount"];
            return objective;
        }
    }
}
