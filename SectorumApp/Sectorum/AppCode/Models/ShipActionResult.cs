using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Newtonsoft.Json;

namespace Sectorum.Models
{
    public class ShipActionResult
    {
        public int sectorNumber = 0;
        public long shipID = 0;

        public bool podded = false;
        public bool killed = false;

        public bool disabled = false;
        public bool destroyed = false;

        public int turnsLeft = -1;
        public int fuelHolds = -1;

        public int lastSectorNumber = 0;
        public int sectorEntryStatus = 0;
        public int stoppingSector = 0;
        public int tollDemanded = 0;

        public String attackerResult = "";
        public String defenderResult = "";

        public long portID = 0;
        public long planetID = 0;
        public long targetShipID = 0;

        public bool actionTerminated = false;
        public bool actionSuccess = false;
        public bool cargoCacheRetrieved = false;
        public int raidCooldownSecondsRemaining = 0;
        public String discoveredHomeworldKey = "";
        public String data = "";

        public ShipActionResult(long shipID, int sectorNumber)
        {
            this.shipID = shipID;
            this.sectorNumber = sectorNumber;
        }

        public String ToJson(bool escapeQuotes = false)
        {
            String json = JsonConvert.SerializeObject(this);

            if (escapeQuotes)
            {
                json = json.Replace("\"", "[QUOTE]");
            }

            return json;
        }
    }
}
