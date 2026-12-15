using System;
using System.Data;

namespace Sectorum.Models
{
    public class PveRegionalEscalation
    {
        public long galaxyID;
        public int galaxyBoxID;
        public double escalationValue;
        public DateTime lastUpdated;

        public static PveRegionalEscalation LoadPveRegionalEscalation(DataRow row)
        {
            PveRegionalEscalation escalation = new PveRegionalEscalation();
            escalation.galaxyID = (long)row["GalaxyID"];
            escalation.galaxyBoxID = (int)row["GalaxyBoxID"];
            escalation.escalationValue = Convert.ToDouble(row["EscalationValue"]);
            escalation.lastUpdated = (DateTime)row["LastUpdated"];
            return escalation;
        }
    }
}
