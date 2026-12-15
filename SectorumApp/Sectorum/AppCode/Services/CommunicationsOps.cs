using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using Sectorum;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Services
{
    public class CommunicationsOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public CommunicationsOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }


        public List<Email> GetEmailForPlayer(long galaxyID, SectorumUser user)
        {
            List<Email> emails = new List<Email>();

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {

                DataTable dt = db.ExecuteStoredProcedure("GetEmailForPlayer", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                     { "@PlayerID", player.playerID },
                    });                

                foreach (DataRow row in dt.Rows)
                {
                    Email email = Email.LoadEmail(row);
                    emails.Add(email);
                }

                return emails;
            }
            else
            {
                return emails;
            }
        }

        public String DeleteEmail(long galaxyID, long emailID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            db.ExecuteStoredProcedure("DeleteEmail", new Dictionary<String, dynamic>() {
                     { "@EmailID", emailID },
                     { "@DeletingPlayerID", player.playerID },
            });

            return ProtocolCodes.SUCCESS;
        }

        public String SendEmail(long galaxyID, String toPlayerName, String toCorporationName, String subject, String text, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            string[] toArr = toPlayerName.Split(';');

            if (player != null && !string.IsNullOrWhiteSpace(toPlayerName) && !string.IsNullOrWhiteSpace(subject) && !string.IsNullOrWhiteSpace(text))
            {
                String emailsSent = "";

                foreach (String str in toArr)
                {
                    Player toPlayer = !String.IsNullOrWhiteSpace(str) ? galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, str.Trim()) : null;

                    if (toPlayer != null
                        && toPlayer.galaxyID == galaxyID
                        && toPlayer.userID > 0
                        && !toPlayer.npc
                        && !toPlayer.isAlien)
                    {
                        // this will go in the from player's "sent" box
                        Email email = new Email();
                        email.galaxyID = galaxyID;
                        email.currentInboxID = player.playerID;
                        email.folder = "sent";
                        email.fromPlayerID = player.playerID;
                        email.toPlayerID = toPlayer != null ? toPlayer.playerID : 0;
                        email.toCorporationID = 0;
                        email.fromPlayerName = player.playerName;
                        email.toPlayerName = toPlayer.playerName;
                        email.subject = subject;
                        email.text = text;
                        email.sendDate = DateTime.Now;
                        email.opened = true;

                        Email.SaveEmail(email);

                        if (emailsSent != "")
                        {
                            emailsSent += ",";
                        }
                        emailsSent += email.emailID;

                        // now add it to the to player's "inbox"
                        Email toPlayerEmail = (Email)email.Clone();
                        toPlayerEmail.emailID = 0;
                        toPlayerEmail.currentInboxID = toPlayer.playerID;
                        toPlayerEmail.folder = "inbox";
                        toPlayerEmail.opened = false;

                        Email.SaveEmail(toPlayerEmail);

                        Message msg = new Message(galaxyID, player.playerID, toPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newemail");
                        msg.obj = toPlayerEmail;

                        app.galaxyManager.messenger.SendPlayerMessage(galaxyID, toPlayer.playerID, msg);
                    }
                }

                if (emailsSent != "")
                {
                    return emailsSent;
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetEmailOpenStatus(long galaxyID, long emailID, bool opened, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

             db.ExecuteStoredProcedure("SetEmailOpenStatus", new Dictionary<String, dynamic>() {
                     { "@EmailID", emailID },
                     { "@Opened", opened },
                     { "@SettingPlayerID", player.playerID },
            });

            return ProtocolCodes.SUCCESS;
        }

        public String SendChatMessage(long galaxyID, long fromPlayerID, long toPlayerID, String text, SectorumUser user) 
        {
            Player fromPlayer = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (gc != null && fromPlayer != null && !string.IsNullOrWhiteSpace(text))
            {
                Player toPlayer = toPlayerID > 0 ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, toPlayerID) : null;

                if (toPlayer != null || toPlayerID == -1)
                {
                    long msgID = 0;

                    ChatMessage msg = new ChatMessage();
                    msg.fromPlayerID = fromPlayerID;
                    msg.toPlayerID = toPlayerID;
                    msg.fromPlayerName = fromPlayer.playerName;
                    msg.toPlayerName = toPlayer != null ? toPlayer.playerName : "ALL";
                    msg.text = text;
                    msgID = msg.msgID;

                    if (toPlayerID == -1)
                    {
                        gc.globalChatMessages.Add(msg);

                        gc.globalChatMessages.RemoveAll((m) => (DateTime.Now - msg.createDate).Hours > 4);

                        if (gc.globalChatMessages.Count > 25)
                        {
                            gc.globalChatMessages.RemoveRange(0, gc.globalChatMessages.Count - 25);
                        }

                        galaxyManager.AddGalaxyLogEntry(galaxyID, fromPlayerID, false, "Global subspace radio message from " + fromPlayer.playerName.ToUpper() + ": " + text);
                    }
                    else
                    {
                        if (!gc.playerChatMessages.ContainsKey(fromPlayerID))
                        {
                            gc.playerChatMessages[fromPlayerID] = new List<ChatMessage>();
                        }
                        gc.playerChatMessages[fromPlayerID].Add(msg);
                        gc.playerChatMessages[fromPlayerID].RemoveAll((m) => (DateTime.Now - msg.createDate).Hours > 4);
                        if (gc.playerChatMessages[fromPlayerID].Count > 25)
                        {
                            gc.playerChatMessages[fromPlayerID].RemoveRange(0, gc.playerChatMessages[fromPlayerID].Count - 25);
                        }

                        if (!gc.playerChatMessages.ContainsKey(toPlayerID))
                        {
                            gc.playerChatMessages[toPlayerID] = new List<ChatMessage>();
                        }
                        gc.playerChatMessages[toPlayerID].Add(msg);
                        gc.playerChatMessages[toPlayerID].RemoveAll((m) => (DateTime.Now - msg.createDate).Hours > 4);
                        if (gc.playerChatMessages[toPlayerID].Count > 25)
                        {
                            gc.playerChatMessages[toPlayerID].RemoveRange(0, gc.playerChatMessages[toPlayerID].Count - 25);
                        }

                        Message gameMsg = new Message(galaxyID, fromPlayerID, toPlayerID, Constants.MESSAGE_TYPE_PLAYER, "newprivatemessage");
                        gameMsg.data = fromPlayer.playerName;

                        app.galaxyManager.messenger.SendPlayerMessage(galaxyID, toPlayerID, gameMsg);
                    }

                    return msgID.ToString();
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public List<ChatMessage> GetChatMessages(long galaxyID, long lastChatMessageSeenID, SectorumUser user)
        {
            List<ChatMessage> msgs = new List<ChatMessage>();

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (player != null)
            {
                if (lastChatMessageSeenID > ChatMessage.ID_COUNTER)
                {
                    // this would only happen if the server restarted (setting that static counter to 0) and the user had their app open;
                    // in this case, set the user counter back to 0 and the user will get everything from the new restart
                    lastChatMessageSeenID = 0;
                }

                // GLOBAL MESSAGES YOU'VE SENT OR RECEIVED
                foreach (ChatMessage msg in gc.globalChatMessages)
                {
                    if (msg.msgID <= lastChatMessageSeenID)
                    {
                        continue;
                    }

                    msgs.Add(msg);
                }

                // PM's you've sent / received
                if (gc.playerChatMessages.ContainsKey(player.playerID))
                {
                    foreach (ChatMessage msg in gc.playerChatMessages[player.playerID])
                    {
                        if (msg.msgID > lastChatMessageSeenID)
                        {
                            msgs.Add(msg);
                        }
                    }
                }               
            }

            return msgs;
        }

        public String SendHail(long galaxyID, long sourceShipID, long targetShipID, String text, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null && !string.IsNullOrWhiteSpace(text) && text.Length <= 100)
            {
                Ship sourceShip = player.ships[sourceShipID];

                if (sourceShip != null && player.currentShipID == sourceShip.shipID)
                {
                    Ship targetShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, targetShipID, "");

                    if (targetShip != null && (sourceShip.Location == targetShip.Location) && !targetShip.cloaked)
                    {
                        Player targetPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetShip.owningPlayerID);
                        Message hailMsg = new Message(galaxyID, sourceShip.owningPlayerID, targetShip.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "newhailmessage");
                        hailMsg.text = text;
                        hailMsg.data = sourceShip.shipName;
                        hailMsg.fromShipID = sourceShipID;
                        hailMsg.toShipID = targetShipID;

                        if (targetPlayer != null && (targetPlayer.npc || targetPlayer.isAlien))
                        {
                            AiNpcHailQueueResult queueResult = galaxyManager.aiNpcChatService.QueueReply(
                                galaxyID,
                                player,
                                sourceShip,
                                targetPlayer,
                                targetShip,
                                text);
                            string queueProtocolCode = GetAiHailProtocolCode(queueResult);
                            if (queueProtocolCode != ProtocolCodes.SUCCESS)
                            {
                                return queueProtocolCode;
                            }
                        }
                        else
                        {
                            app.galaxyManager.messenger.SendPlayerMessage(galaxyID, targetShip.owningPlayerID, hailMsg);
                        }

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

             return ProtocolCodes.FAILURE;
        }

        internal static string GetAiHailProtocolCode(AiNpcHailQueueResult queueResult)
        {
            switch (queueResult)
            {
                case AiNpcHailQueueResult.Accepted:
                    return ProtocolCodes.SUCCESS;
                case AiNpcHailQueueResult.Disabled:
                    return ProtocolCodes.AI_HAIL_UNAVAILABLE;
                case AiNpcHailQueueResult.RateLimited:
                    return ProtocolCodes.AI_HAIL_RATE_LIMITED;
                case AiNpcHailQueueResult.CapacityReached:
                case AiNpcHailQueueResult.QueueRejected:
                    return ProtocolCodes.AI_HAIL_BUSY;
                default:
                    return ProtocolCodes.FAILURE;
            }
        }

        public String PlayerHasUnreadEmail(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                List<Email> emails = GetEmailForPlayer(galaxyID, user);

                foreach (Email email in emails)
                {
                    if (!email.opened)
                    {
                        return ProtocolCodes.YES;
                    }
                }

                return ProtocolCodes.NO;
            }

            return ProtocolCodes.FAILURE;
        }

        /// <summary>
        /// Sends a hail message from an NPC ship to a player's ship.
        /// This is used for NPCs like Karen who hail players when they enter her sector.
        /// </summary>
        public String SendNPCHail(long galaxyID, Ship sourceNPCShip, Ship targetPlayerShip, String text, String npcName)
        {
            if (targetPlayerShip == null || string.IsNullOrWhiteSpace(text))
            {
                return ProtocolCodes.FAILURE;
            }

            // Create and send the hail message
            Message hailMsg = new Message(galaxyID, sourceNPCShip.owningPlayerID, targetPlayerShip.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "newhailmessage");
            hailMsg.text = text;
            hailMsg.data = npcName + " (" + sourceNPCShip.shipName + ")";
            hailMsg.fromShipID = sourceNPCShip.shipID;
            hailMsg.toShipID = targetPlayerShip.shipID;

            app.galaxyManager.messenger.SendPlayerMessage(galaxyID, targetPlayerShip.owningPlayerID, hailMsg);

            return ProtocolCodes.SUCCESS;
        }

        /// <summary>
        /// Sends a random Karen hail message to a player's ship.
        /// Called when a player enters a sector where Karen is present.
        /// </summary>
        public String SendKarenHail(long galaxyID, Ship karenShip, Ship targetPlayerShip)
        {
            if (karenShip == null || targetPlayerShip == null)
            {
                return ProtocolCodes.FAILURE;
            }

            // Don't hail NPCs
            Player targetPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetPlayerShip.owningPlayerID);
            if (targetPlayer == null || targetPlayer.npc)
            {
                return ProtocolCodes.FAILURE;
            }

            // Pick a random Karen hail message
            Random rnd = SectorumApp.Instance.GetRandom();
            String message = Constants.KAREN_HAIL_MESSAGES[rnd.Next(Constants.KAREN_HAIL_MESSAGES.Count)];

            return SendNPCHail(galaxyID, karenShip, targetPlayerShip, message, Constants.KAREN_NAME);
        }

        /// <summary>
        /// Sends a Scraps hail message to a player's ship after a repair attempt.
        /// Called when a player enters a sector where Scraps is present and gets "repaired".
        /// </summary>
        public String SendScrapsHail(long galaxyID, Ship scrapsShip, Ship targetPlayerShip, bool wasRepair, int shieldChange)
        {
            if (scrapsShip == null || targetPlayerShip == null)
            {
                return ProtocolCodes.FAILURE;
            }

            // Don't interact with NPCs
            Player targetPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetPlayerShip.owningPlayerID);
            if (targetPlayer == null || targetPlayer.npc)
            {
                return ProtocolCodes.FAILURE;
            }

            // Pick a random Scraps hail message
            Random rnd = SectorumApp.Instance.GetRandom();
            String message = Constants.SCRAPS_HAIL_MESSAGES[rnd.Next(Constants.SCRAPS_HAIL_MESSAGES.Count)];

            // Add repair/damage result to message
            // Add a newline before the status
            String statusMsg = wasRepair
                ? "\n\n[SHIELDS +" + shieldChange + "]"
                : "\n\n[SHIELDS -" + shieldChange + " - MALFUNCTION!]";

            return SendNPCHail(galaxyID, scrapsShip, targetPlayerShip, message + statusMsg, Constants.SCRAPS_NAME);
        }

        /// <summary>
        /// Sends a Tinfoil Tom hail message to a player's ship.
        /// Called when a player enters a sector where Tom is present.
        /// </summary>
        public String SendTomHail(long galaxyID, Ship tomShip, Ship targetPlayerShip)
        {
            if (tomShip == null || targetPlayerShip == null)
            {
                return ProtocolCodes.FAILURE;
            }

            // Don't hail NPCs
            Player targetPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetPlayerShip.owningPlayerID);
            if (targetPlayer == null || targetPlayer.npc)
            {
                return ProtocolCodes.FAILURE;
            }

            // Pick a random Tom hail message
            Random rnd = SectorumApp.Instance.GetRandom();
            String message = Constants.TOM_HAIL_MESSAGES[rnd.Next(Constants.TOM_HAIL_MESSAGES.Count)];

            return SendNPCHail(galaxyID, tomShip, targetPlayerShip, message, Constants.TOM_NAME);
        }

        /// <summary>
        /// Sends a Blorp hail message to a player's ship.
        /// Called when a player enters a sector where Blorp is present.
        /// </summary>
        public String SendBlorpHail(long galaxyID, Ship blorpShip, Ship targetPlayerShip)
        {
            if (blorpShip == null || targetPlayerShip == null)
            {
                return ProtocolCodes.FAILURE;
            }

            // Don't hail NPCs
            Player targetPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetPlayerShip.owningPlayerID);
            if (targetPlayer == null || targetPlayer.npc)
            {
                return ProtocolCodes.FAILURE;
            }

            // Pick a random Blorp hail message
            Random rnd = SectorumApp.Instance.GetRandom();
            String message = Constants.BLORP_HAIL_MESSAGES[rnd.Next(Constants.BLORP_HAIL_MESSAGES.Count)];

            return SendNPCHail(galaxyID, blorpShip, targetPlayerShip, message, Constants.BLORP_NAME);
        }
    }    
}
