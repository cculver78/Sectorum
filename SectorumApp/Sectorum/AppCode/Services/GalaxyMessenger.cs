using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

using Sectorum;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class GalaxyMessenger : SectorumService
    {
        GalaxyManager galaxyManager = null;

        Dictionary<long, Dictionary<long, List<Message>>> allGalaxyMessages = new Dictionary<long, Dictionary<long, List<Message>>>();

        public GalaxyMessenger(GalaxyManager galaxyManager) : base()
        {
            this.galaxyManager = galaxyManager;
        }

        public void SendGalaxyMessage(long galaxyID, Message msg, bool excludeSender = true)
        {
            if (galaxyID > 0)
            {
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

                // these are currently active players in the game
                foreach (Player player in gc.playersByUserID.Values)
                {
                    if (excludeSender && msg.fromPlayerID > 0 && msg.fromPlayerID == player.playerID)
                    {
                        continue;
                    }

                    AddMessageToPlayerQueue(galaxyID, player.playerID, msg);
                }
            }
        }

        public void SendSectorMessage(long galaxyID, int sectorNumber, Message msg, bool excludeSender = true)
        {
            if (galaxyID > 0 && sectorNumber > 0)
            {
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                Galaxy galaxy = gc.galaxy;

                if (msg.sectorNumber == 0)
                {
                    msg.sectorNumber = sectorNumber;
                }

                // these are currently active players in the game
                foreach (Player player in gc.playersByUserID.Values)
                {
                    if (excludeSender && msg.fromPlayerID > 0 && msg.fromPlayerID == player.playerID)
                    {
                        continue;
                    }

                    if ((player.Location.IsInCore && player.currentSectorNumber == sectorNumber))
                    {
                        AddMessageToPlayerQueue(galaxyID, player.playerID, msg);
                    }
                }
            }
        }

        public void SendPlayerMessage(long galaxyID, long toPlayerID, Message msg, bool excludeSender = true)
        {
            if (galaxyID > 0)
            {
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                Galaxy galaxy = gc.galaxy;

                if (excludeSender && msg.fromPlayerID > 0 && msg.fromPlayerID == toPlayerID)
                {
                    return;
                }

                AddMessageToPlayerQueue(galaxyID, toPlayerID, msg);
            }
        }

        public void AddMessageToPlayerQueue(long galaxyID, long playerID, Message msg)
        {
            if (galaxyID > 0)
            {
                if (!allGalaxyMessages.ContainsKey(galaxyID))
                {
                    allGalaxyMessages[galaxyID] = new Dictionary<long, List<Message>>();
                }

                Dictionary<long, List<Message>> playerMessagesForGalaxy = allGalaxyMessages[galaxyID];

                if (!playerMessagesForGalaxy.ContainsKey(playerID))
                {
                    playerMessagesForGalaxy[playerID] = new List<Message>();
                }

                playerMessagesForGalaxy[playerID].Add(msg);
            }
        }

        public void CleanPlayerMessageQueue(long galaxyID, long playerID)
        {
            if (galaxyID > 0)
            {
                if (!allGalaxyMessages.ContainsKey(galaxyID))
                {
                    allGalaxyMessages[galaxyID] = new Dictionary<long, List<Message>>();
                }

                Dictionary<long, List<Message>> playerMessagesForGalaxy = allGalaxyMessages[galaxyID];

                if (!playerMessagesForGalaxy.ContainsKey(playerID))
                {
                    playerMessagesForGalaxy[playerID] = new List<Message>();
                }

                playerMessagesForGalaxy[playerID].Clear();
            }
            else
            {
                foreach (Dictionary<long, List<Message>> playerMessagesForGalaxy in allGalaxyMessages.Values)
                {
                    if (!playerMessagesForGalaxy.ContainsKey(playerID))
                    {
                        playerMessagesForGalaxy[playerID] = new List<Message>();
                    }

                    playerMessagesForGalaxy[playerID].Clear();
                }
            }
        }

        public List<Message> GetPlayerMessages(long galaxyID, long playerID)
        {
            List<Message> msgs = new List<Message>();

            if (galaxyID > 0)
            {
                try
                {
                    if (!allGalaxyMessages.ContainsKey(galaxyID))
                    {
                        allGalaxyMessages[galaxyID] = new Dictionary<long, List<Message>>();
                    }
                }
                catch (Exception ex)
                {
                    // this seems to fire if message requests come in before the app is ready; there seems to be an issue
                    // with adding to the dictionary during init
                    LogError(galaxyID, 0, playerID, "GetPlayerMessages", $"galaxyID={galaxyID}, playerID={playerID}", ex.Message, ex.StackTrace);
                    return msgs;
                }

                Dictionary<long, List<Message>> playerMessagesForGalaxy = allGalaxyMessages[galaxyID];

                if (!playerMessagesForGalaxy.ContainsKey(playerID))
                {
                    playerMessagesForGalaxy[playerID] = new List<Message>();
                }

                List<Message> foundMsgs = playerMessagesForGalaxy[playerID];

                foreach (Message msg in foundMsgs)
                {
                    if (!msg.delivered)
                    {
                        msg.delivered = true;
                        msg.deliveredDate = DateTime.Now;

                        msgs.Add(msg);
                    }
                }
            }

            return msgs;
        }

        public void ClearExpiredMessages()
        {
            DateTime now = DateTime.Now;

            foreach (Dictionary<long, List<Message>> playerMessagesForGalaxy in allGalaxyMessages.Values)
            {
                foreach (long playerID in playerMessagesForGalaxy.Keys)
                {
                    List<Message> msgs = playerMessagesForGalaxy[playerID];

                    msgs.RemoveAll((msg) => msg.delivered || (now - msg.createdDate).Minutes > 30);
                }
            }
        }
    }
}