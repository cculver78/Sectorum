using System;
using System.Collections.Generic;
using System.Data;

namespace Sectorum.Models
{
    public class PveContract
    {
        public long contractID;
        public long galaxyID;
        public long portID;
        public string issuingPortName = "";
        public int issuingSectorNumber;
        public long? playerID;
        public string contractTitle;
        public string contractDescription;
        public int rewardCredits;
        public int rewardXP;
        public string state;
        public DateTime generatedDate;
        public DateTime? acceptedDate;
        public DateTime expiryDate;

        public readonly List<PveContractObjective> objectives = new List<PveContractObjective>();

        public static PveContract LoadPveContract(DataRow row)
        {
            PveContract contract = new PveContract();
            contract.contractID = (long)row["ContractID"];
            contract.galaxyID = (long)row["GalaxyID"];
            contract.portID = (long)row["PortID"];

            if (row.Table.Columns.Contains("IssuingPortName") && row["IssuingPortName"] != DBNull.Value)
            {
                contract.issuingPortName = (string)row["IssuingPortName"];
            }

            if (row.Table.Columns.Contains("IssuingSectorNumber") && row["IssuingSectorNumber"] != DBNull.Value)
            {
                contract.issuingSectorNumber = Convert.ToInt32(row["IssuingSectorNumber"]);
            }
            
            if (row["PlayerID"] != DBNull.Value)
            {
                contract.playerID = (long)row["PlayerID"];
            }

            contract.contractTitle = (string)row["ContractTitle"];
            contract.contractDescription = (string)row["ContractDescription"];
            contract.rewardCredits = (int)row["RewardCredits"];
            contract.rewardXP = (int)row["RewardXP"];
            contract.state = (string)row["State"];
            contract.generatedDate = (DateTime)row["GeneratedDate"];
            
            if (row["AcceptedDate"] != DBNull.Value)
            {
                contract.acceptedDate = (DateTime)row["AcceptedDate"];
            }

            contract.expiryDate = (DateTime)row["ExpiryDate"];
            
            return contract;
        }
    }
}
