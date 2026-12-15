using Sectorum.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Sectorum.Models
{
    public class Message : ICloneable
    {
        public static long MESSAGE_ID = 0;

        public long galaxyID = 0;
        public String messageID = "";
        public int messageType = 0;
        public long fromPlayerID = 0;
        public long toPlayerID = 0;
        public List<long> toPlayerIDs = new List<long>();
        public String key = "";
        public String text = "";
        public String data = "";
        public dynamic obj = null;

        public int sectorNumber = 0;
        public int fromSectorNumber = 0;
        public int toSectorNumber = 0;

        public long playerID = 0;
        
        public long shipID = 0;
        public long fromShipID = 0;
        public long toShipID = 0;
        public long portID = 0;
        public long planetID = 0;
        public long corporationID = 0;
        public String shipName = "";
        public String playerName = "";
        public String corporationName = "";

        public long quantity = 0;
        public long price = 0;

        public DateTime createdDate = DateTime.Parse("1/1/2000");
        public bool delivered = false;
        public DateTime deliveredDate = DateTime.Parse("1/1/2000");

        public Message(long galaxyID, long fromPlayerID, long toPlayerID, int messageType, String key, String text = "", String data = "", dynamic obj = null)
        {            
            createdDate = DateTime.Now;

            Guid g = Guid.NewGuid();
            this.messageID = g.ToString().Replace("-", ""); // Full GUID without dashes for maximum entropy

            this.galaxyID = galaxyID;
            this.fromPlayerID = fromPlayerID;
            this.toPlayerID = toPlayerID;
            this.messageType = messageType;
            this.key = key;
            this.text = text;
            this.data = data;
            this.obj = obj;
        }

        public static Message CreatePlanetExplosion(long galaxyID, int sectorNumber, long planetID, string text)
        {
            return new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "planetexplodes")
            {
                sectorNumber = sectorNumber,
                planetID = planetID,
                text = text ?? ""
            };
        }

        public int GetAge()
        {
            TimeSpan ts = DateTime.Now - createdDate;

            return Convert.ToInt32(ts.TotalSeconds);
        }

        public object Clone()
        {
            Message msg = (Message)MemberwiseClone();
            msg.toPlayerIDs = new List<long>();

            foreach (long pid in toPlayerIDs)
            {
                msg.toPlayerIDs.Add(pid);
            }

            return msg;
        }

        public void PrepareForSerialization()
        {
            text = StringUtil.StrongEscape(text, false);
            data = StringUtil.StrongEscape(data, false);

            shipName = StringUtil.StrongEscape(shipName, false);
            playerName = StringUtil.StrongEscape(playerName, false);
            corporationName = StringUtil.StrongEscape(corporationName, false);
        }
    }
}
