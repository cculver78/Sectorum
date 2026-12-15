using System;

namespace Sectorum.Models
{
    public class ShipOwnershipApproval
    {
        public long approvalID = 0;
        public long galaxyID = 0;
        public long shipID = 0;
        public String shipName = "";
        public long corporationID = 0;
        public String corporationName = "";
        public long requestingPlayerID = 0;
        public String requestingPlayerName = "";
        public bool requestedClaimAsCorporate = false;
        public long requestedCorporationID = 0;
        public String requestedCorporationName = "";
        public String status = "";
        public DateTime requestedAt = DateTime.MinValue;
        public DateTime expiresAt = DateTime.MinValue;
        public DateTime? decidedAt = null;
        public long decidedByPlayerID = 0;
        public String decidedByPlayerName = "";
        public bool canDecide = false;
    }
}
