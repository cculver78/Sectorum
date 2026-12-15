using Newtonsoft.Json;
using Sectorum;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Xml.Linq;

namespace Sectorum.Services
{
    public class QuestManager : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public QuestManager(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        private static readonly List<Quest> predefinedQuests = new List<Quest>
        {
            new Quest
            {
                questKey = "tutorialpart1",
                questName = "Tutorial - Part 1",
                questType = Constants.QUEST_TYPE_TUTORIAL,
                questImage = "tutorial.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "Welcome to Sectorum! I am Dockmaster Jax, your mentor.\n\nYour inaugural mission is to traverse the 'Imperial Space' part of our cosmos, known as Sectors 1 through 10.\n\nUpon the successful completion of this quest, your ship's treasury will be flooded with more credits than a gas giant has molecules!\n\nAs you navigate through the boundless starlit expanse, may your journey be both safe and enlightening, revealing the wonders that the cosmos has in store for you!",
                difficultyLevel = 0,
                requiredLevel = 0,
                reward = "300"+Constants.TW_SEPARATOR+"credits",
                questData = "forceaccept"
            },
            new Quest
            {
                questKey = "tutorialpart2",
                questName = "Tutorial - Part 2",
                questType = Constants.QUEST_TYPE_TUTORIAL,
                questImage = "tutorial.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "Congratulations for boldly venturing through the first 10 sectors of Sectorum!\n\nHere are 300 credits so you can complete the next part of this mission.\n\nGo explore past 1-10.  Buy and sell from 5 different ports outside of Imperial Space and I will have your next reward. It's sure to be 'blooming' with cosmic wonders.",
                difficultyLevel = 1,
                requiredLevel = 1,
                reward = "1"+Constants.TW_SEPARATOR+"itemBloomMissile",
                questData = "forceaccept"
            },
            new Quest
            {
                questKey = "tutorialpart3",
                questName = "Tutorial - Part 3",
                questType = Constants.QUEST_TYPE_TUTORIAL,
                questImage = "tutorial.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "Great work! You're sure on your way to be quite an accomplished trader.\n\nAs promised, here's your very own 'bloom missile.' It's not your typical space souvenir, but trust me, it's out of this world.\n\nNow, before you go launching it like a cosmic confetti cannon, remember, it's not a party until you find a nice, quiet corner of the galaxy to call home. Imagine a place where the space neighbors won't complain about your interstellar music taste!",
                difficultyLevel = 1,
                requiredLevel = 1,
                reward = "50"+Constants.TW_SEPARATOR+"colonists",
                questData = "forceaccept"
            },
            new Quest
            {
                questKey = "tutorialpart4",
                questName = "Tutorial - Part 4",
                questType = Constants.QUEST_TYPE_TUTORIAL,
                questImage = "tutorial.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "Placeholder for Tutorial Part 4",
                difficultyLevel = 1,
                requiredLevel = 1,
                reward = "1000"+Constants.TW_SEPARATOR+"credits",
                questData = "forceaccept"
            },
            new Quest
            {
                questKey = "tutorialpart5",
                questName = "Tutorial - Part 5",
                questType = Constants.QUEST_TYPE_TUTORIAL,
                questImage = "tutorial.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "Placeholder for Tutorial Part 5",
                difficultyLevel = 1,
                requiredLevel = 1,
                reward = "2500"+Constants.TW_SEPARATOR+"credits",
                questData = "forceaccept"
            },
            new Quest
            {
                questKey = "caprica",
                questName = "Caprica",
                questType = Constants.QUEST_TYPE_CUSTOM,
                questImage = "startablet.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "You come across a mysterious tablet in space, with strangely familiar markings that point to a distant planet named \"Caprica\". Rumors of this planet have existed for centuries. These rumors talk about an idyllic planet with bountiful resources capable of supporting life. Could this be humanity's last hope for freedom? For salvation? Perhaps, if it can be found...\n\nThe tablet markings indicate that a map to Caprica might exist.... maybe scattered across the stars? Who put it there? And why? Will you piece together that map?",
                inProgressDescription = "You found map fragments in space, pointing to the long-rumored planet of \"Caprica\". These rumors talk about an idyllic planet with bountiful resources capable of supporting life. You and your crew search endlessly for more map fragments and further clues to its location.",
                completedDescription = "You have found Caprica! Terrans everywhere rejoice! Donations for repairs to your ship pour in from across the galaxy. You receive $100,000 credits! And a victory achievement point for the game!",
                difficultyLevel = 0,
                requiredLevel = 0,
                reward = "100000"+Constants.TW_SEPARATOR+"credits",
                questData = ""
            },
            new Quest
            {
                questKey = "repomanloaner",
                questName = "Lenny's Repo Challenge",
                questType = Constants.QUEST_TYPE_TUTORIAL,
                questImage = "npcs/lenny.png",
                active = true,
                xp = 10,
                alignment = 0,
                description = "Lenny 'The Ledger' Loomis from the Repo Depot lent you this specialized ship to get you back on your feet after the heist, but he is not a patient man. You have exactly 3 days to repay your 50,000 credit debt, or he will repo the ship!\n\nEarn 50,000 credits and repay your loan through Credits and Loans at The Hard Luck Casino to keep the ship.",
                difficultyLevel = 0,
                requiredLevel = 0,
                reward = "0" + Constants.TW_SEPARATOR + "credits",
                questData = "forceaccept"
            }
        };

        public static Quest GetQuestByKey(string questKey)
        {
            return predefinedQuests.FirstOrDefault(q => q.questKey.Equals(questKey, StringComparison.OrdinalIgnoreCase));
        }

        private static bool ApplyExperimentalTutorialQuestOverrides(Galaxy galaxy, Quest quest)
        {
            if (galaxy == null || quest == null)
            {
                return false;
            }

            string questName = quest.questName;
            string questImage = quest.questImage;
            string description = quest.description;
            string inProgressDescription = quest.inProgressDescription;
            string completedDescription = quest.completedDescription;
            string reward = quest.reward;
            string questData = quest.questData;

            if (quest.questKey.Equals("tutorialpart1", StringComparison.OrdinalIgnoreCase))
            {
                quest.questName = "First Flight - Part 1: Shakedown Run";
                quest.questImage = "dockmaster_jax.png";
                quest.description = "Welcome to Sectorum! I am Dockmaster Jax, your mentor.\n\nYour first mission is a shakedown run: traverse Sectors 1 through 10 to calibrate your navigation systems.\n\nUpon completion, I will reward you with 300 credits to jumpstart your career. May your engines burn bright and your shields hold true!";
                quest.inProgressDescription = "Traverse Sectors 1 through 10 to complete the shakedown run.";
                quest.completedDescription = "Excellent shakedown run! Let's get you paid.";
                quest.reward = "300" + Constants.TW_SEPARATOR + "credits";
            }
            else if (quest.questKey.Equals("tutorialpart2", StringComparison.OrdinalIgnoreCase))
            {
                quest.questName = "First Flight - Part 2: Hauler";
                quest.questImage = "dockmaster_jax.png";
                quest.description = "Good shakedown run! Let's see how you handle cargo. I need you to purchase Organics and sell at least 10 units at Sector 14's spaceport.\n\nReturn to me once done, and I will hand over a professional Gravity Scanner!";
                quest.inProgressDescription = "Buy Organics and sell at least 10 units at Sector 14.";
                quest.completedDescription = "Impressive trading! Here is your Gravity Scanner.";
                quest.reward = "1" + Constants.TW_SEPARATOR + "itemGravityScanner";
                if (quest.questData == "forceaccept")
                {
                    quest.questData = "0";
                }
            }
            else if (quest.questKey.Equals("tutorialpart3", StringComparison.OrdinalIgnoreCase))
            {
                quest.questName = "First Flight - Part 3: Scanner";
                quest.questImage = "dockmaster_jax.png";
                quest.description = "Now that you have a Gravity Scanner, let's learn how to find hidden anomalies. Scan adjacent sectors from Sector 14 to locate Jax's Cargo Cache. Warp to that sector to retrieve it!\n\nI'll reward you with a Bloom Missile upon successful retrieval!";
                quest.inProgressDescription = "Scan adjacent sectors from Sector 14 and retrieve Jax's Cargo Cache.";
                quest.completedDescription = "Fantastic job finding that cache! Here is your Bloom Missile.";
                quest.reward = "1" + Constants.TW_SEPARATOR + "itemBloomMissile";
            }
            else if (quest.questKey.Equals("tutorialpart4", StringComparison.OrdinalIgnoreCase))
            {
                quest.questName = "First Flight - Part 4: Defender";
                quest.questImage = "dockmaster_jax.png";
                quest.description = "Time for some target practice, recruit! A Training Drone is malfunctioning in Sector 12. Warp there, target the drone, and destroy it. Don't worry, destroying this drone won't leave behind any navigation hazards.\n\nOnce destroyed, I will deposit 1,000 credits to your account.";
                quest.inProgressDescription = "Warp to Sector 12 and destroy the Training Drone.";
                quest.completedDescription = "Splendid shot! The drone has been neutralized. Here is your 1,000 credits.";
                quest.reward = "1000" + Constants.TW_SEPARATOR + "credits";
            }
            else if (quest.questKey.Equals("tutorialpart5", StringComparison.OrdinalIgnoreCase))
            {
                quest.questName = "First Flight - Part 5: Upgrades";
                quest.questImage = "dockmaster_jax.png";
                quest.description = "To survive the deeper reaches of space, you need a stronger hull and better systems. Return to the Stardock and purchase one of the following ship upgrades for your vessel:\n\n- Holds\n- Shields\n- Fighters\n- Ship equipment/items\n\nComplete this final step, and I will reward you with 2,500 credits to fully equip your ship!";
                quest.inProgressDescription = "Go to the Stardock and buy one of: Holds, Shields, Fighters, or Ship equipment/items.";
                quest.completedDescription = "Your ship is now fully upgraded and ready for anything! Here is your final reward of 2,500 credits.";
                quest.reward = "2500" + Constants.TW_SEPARATOR + "credits";
            }

            return questName != quest.questName
                || questImage != quest.questImage
                || description != quest.description
                || inProgressDescription != quest.inProgressDescription
                || completedDescription != quest.completedDescription
                || reward != quest.reward
                || questData != quest.questData;
        }

        private void EnsureFirstFlightSector14Port(long galaxyID)
        {
            Sector sector14 = galaxyManager.sectorOps.GetSector(galaxyID, 14);
            if (sector14 == null)
            {
                return;
            }

            Port port = sector14.hasPort ? sector14.port : null;
            if (port != null && port.portName == "JAX'S OUTPOST")
            {
                ConfigureFirstFlightSector14Port(port);
                Port.SavePort(port);

                sector14.portType = port.portType;
                sector14.portClassification = port.portClassification;
                sector14.port = port;
                Sector.SaveSector(sector14);
                ClearSector14Cache(galaxyID);
                return;
            }

            if (sector14.hasPort)
            {
                return;
            }

            port = new Port
            {
                galaxyID = galaxyID,
                sectorNumber = 14,
                portName = "JAX'S OUTPOST",
            };
            ConfigureFirstFlightSector14Port(port);
            Port.SavePort(port);

            sector14.hasPort = true;
            sector14.portType = port.portType;
            sector14.portClassification = port.portClassification;
            sector14.portID = port.portID;
            sector14.port = port;
            Sector.SaveSector(sector14);
            ClearSector14Cache(galaxyID);
        }

        private void ConfigureFirstFlightSector14Port(Port port)
        {
            port.portType = Constants.PORT_TYPE_STANDARD;
            port.owningPlayerID = 0;
            port.portClassification = "SBB";
            port.fuelMarketType = Constants.MARKET_TYPE_SELL_TO_PLAYER;
            port.organicsMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
            port.equipmentMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
            port.holdsMarketType = Constants.MARKET_TYPE_NONE;
            port.fightersMarketType = Constants.MARKET_TYPE_NONE;
            port.shieldsMarketType = Constants.MARKET_TYPE_NONE;
            port.fuelPriceVariance = -75;
            port.organicsPriceVariance = 75;
            port.equipmentPriceVariance = 75;
            port.fuelOnPort = Math.Max(port.fuelOnPort, 250);
            port.organicsOnPort = Math.Max(port.organicsOnPort, 175);
            port.equipmentOnPort = Math.Max(port.equipmentOnPort, 175);
            port.fuelMaxHolds = Math.Max(port.fuelMaxHolds, port.fuelOnPort * 10);
            port.organicsMaxHolds = Math.Max(port.organicsMaxHolds, port.organicsOnPort * 10);
            port.equipmentMaxHolds = Math.Max(port.equipmentMaxHolds, port.equipmentOnPort * 10);
            port.creditsOnPort = Math.Max(port.creditsOnPort, 10000);
            port.productivityPct = Math.Max(port.productivityPct, 10);
        }

        private void ClearSector14Cache(long galaxyID)
        {
            GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyID);
            cache.RemoveSector(14);
        }

        private bool RepairFirstFlightPart2Progress(Quest quest)
        {
            if (quest == null
                || !quest.questKey.Equals("tutorialpart2", StringComparison.OrdinalIgnoreCase)
                || quest.completed
                || (quest.questData ?? "").Equals("claimed", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            DataTable recordedSales = db.ExecuteSQL(@"
SELECT COALESCE(SUM(ptl.Quantity), 0) AS OrganicsSold
FROM PortTradeLedger ptl
INNER JOIN Port p ON p.PortID = ptl.PortID AND p.GalaxyID = ptl.GalaxyID
WHERE ptl.GalaxyID = @GalaxyID
  AND ptl.PlayerID = @PlayerID
  AND ptl.CommandName = 'DIRECT_SALE'
  AND ptl.GoodsType = 'organics'
  AND ptl.LegType = 'DIRECT_SALE'
  AND p.SectorNumber = 14
  AND ptl.CreatedAt >= @QuestCreatedAt", new Dictionary<string, object> {
                { "@GalaxyID", quest.galaxyID },
                { "@PlayerID", quest.playerID },
                { "@QuestCreatedAt", quest.createDate }
            });

            long recordedQuantityTotal = recordedSales.Rows.Count > 0
                ? Convert.ToInt64(recordedSales.Rows[0]["OrganicsSold"])
                : 0;
            int recordedQuantity = Convert.ToInt32(Math.Min(Int32.MaxValue, recordedQuantityTotal));
            int currentQuantity = 0;
            int.TryParse(quest.questData, out currentQuantity);
            int repairedQuantity = Math.Max(currentQuantity, recordedQuantity);
            if (repairedQuantity == currentQuantity)
            {
                return false;
            }

            quest.questData = repairedQuantity.ToString();
            if (repairedQuantity >= 10)
            {
                quest.completed = true;
                quest.active = false;
            }
            return true;
        }

        private void EnsureFirstFlightCargoCache(long galaxyID, Player player)
        {
            if (player == null)
            {
                return;
            }

            DataTable existing = db.ExecuteSQL(
                "SELECT TOP 1 SectorItemID FROM SectorItem WHERE GalaxyID = @GalaxyID AND ItemKey = 'itemHiddenCache' AND OwningPlayerID = @PlayerID",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID }
                });

            if (existing.Rows.Count > 0)
            {
                return;
            }

            Sector sector14 = galaxyManager.sectorOps.GetSector(galaxyID, 14);
            List<Warp> warps = sector14 != null ? sector14.warps : null;
            int targetSector = 14;
            if (warps != null && warps.Count > 0)
            {
                Random rnd = new Random();
                int randomIndex = rnd.Next(warps.Count);
                targetSector = warps[randomIndex].sectorNumberTo;
            }

            SectorItem si = new SectorItem();
            si.galaxyID = galaxyID;
            si.sectorNumber = targetSector;
            si.itemKey = "itemHiddenCache";
            si.owningPlayerID = player.playerID;
            si.itemCount = 1;
            si.itemData = "Jax's Cargo Cache";
            si.owningPlayerName = player.playerName;
            si.deployDate = DateTime.Now;
            SectorItem.SaveSectorItem(si);

            GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyID);
            cache.RemoveSector(targetSector);
        }

        private bool QuestNeedsFirstFlightTrainingDrone(Quest quest)
        {
            return quest != null
                && quest.questKey.Equals("tutorialpart4", StringComparison.OrdinalIgnoreCase)
                && quest.active
                && !quest.completed
                && !(quest.questData ?? "").Equals("completed", StringComparison.OrdinalIgnoreCase)
                && !(quest.questData ?? "").Equals("claimed", StringComparison.OrdinalIgnoreCase);
        }

        public bool PlayerNeedsFirstFlightTrainingDrone(long galaxyID, long playerID)
        {
            DataTable activeQuest = db.ExecuteSQL(
                "SELECT TOP 1 QuestID FROM Quest WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND QuestKey = 'tutorialpart4' AND Active = 1 AND Completed = 0 AND QuestData NOT IN ('completed', 'claimed')",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID }
                });

            return activeQuest.Rows.Count > 0;
        }

        private void EnsureFirstFlightTrainingDrone(long galaxyID, long playerID)
        {
            if (!PlayerNeedsFirstFlightTrainingDrone(galaxyID, playerID))
            {
                return;
            }

            DataTable existing = db.ExecuteSQL(
                "SELECT TOP 1 ShipID FROM Ship WHERE GalaxyID = @GalaxyID AND OwningPlayerID = 0 AND ShipName IN ('Training Drone', 'Rogue Training Drone')",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID }
                });

            if (existing.Rows.Count > 0)
            {
                return;
            }

            Ship drone = new Ship();
            drone.galaxyID = galaxyID;
            drone.owningPlayerID = 0;
            drone.shipClassKey = "trainingdrone";
            drone.shipMake = 0;
            drone.shipName = "Training Drone";
            drone.locationType = LocationType.Core; drone.currentSectorNumber = 12;
            drone.lastLocationType = LocationType.Core; drone.lastSectorNumber = 12;
            drone.totalHolds = 20;
            drone.fighters = 5;
            drone.shields = 0;
            drone.credits = 0;
            drone.originalOwnerName = "Malfunctioning Drone";
            Ship.SaveShip(drone);
        }

        public bool UpdateQuestOnAction(long galaxyID, String actionName, Player player, Port port, Planet planet, Sector sector, Ship ship, SectorumUser user, GalaxyManager galaxyManager)
        {
            string questsJson = GetQuestsForPlayer(galaxyID, player.playerID, user, false);
            List<Quest> quests = JsonConvert.DeserializeObject<List<Quest>>(questsJson);
            bool cargoCacheRetrieved = false;

            foreach (Quest q in quests)
            {
                if (player != null && user != null && q != null && q.questData != "complete" && q.questData != "completed" && q.questData != "claimed")
                {
                    if (actionName.StartsWith("sellorganics:"))
                    {
                        if (q.questKey == "tutorialpart2" && port != null && port.sectorNumber == 14)
                        {
                            int qty = 0;
                            string[] parts = actionName.Split(':');
                            if (parts.Length > 1 && int.TryParse(parts[1], out qty))
                            {
                                int current = 0;
                                int.TryParse(q.questData, out current);
                                current += qty;
                                q.questData = current.ToString();
                                if (current >= 10)
                                {
                                    q.completed = true;
                                    q.active = false;
                                }
                                Quest.SaveQuest(q);
                            }
                        }
                    }
                    else if (actionName == "destroydrone")
                    {
                        if (q.questKey == "tutorialpart4")
                        {
                            q.questData = "completed";
                            q.completed = true;
                            q.active = false;
                            Quest.SaveQuest(q);
                        }
                    }
                    switch (actionName)
                    {
                        case "porttrade":
                            if (q.questKey == "tutorialpart2" && (port.sectorNumber < 1 || port.sectorNumber > 10))
                            {
                                // Only process legacy port trading if we are NOT on the new tutorial flow 
                                // (though new tutorial flow uses tutorialpart2 key as well, it tracks sold organics via 'sellorganics' action)
                                if (string.IsNullOrEmpty(q.questData) || q.questData.Contains("PORT #") || !int.TryParse(q.questData, out _))
                                {
                                    if (!q.questData.Contains(port.portName))
                                    {
                                        q.questData = q.questData.Contains("PORT #") ? q.questData + "||" + port.portName : port.portName;
                                        Quest.SaveQuest(q);
                                    }
                                }
                            }
                            break;
                        case "moveintosector":
                            if (q.questKey == "caprica" && sector.safeZone && sector.GetPlanetByName("caprica") != null) 
                            {
                                if (!q.questData.Contains("FOUND CAPRICA"))
                                {
                                    q.questData += ",FOUND CAPRICA";
                                    Quest.SaveQuest(q);
                                }
                            }
                            else if (q.questKey == "tutorialpart3")
                            {
                                SectorItem cacheItem = sector.sectorItems.FirstOrDefault(si => si.itemKey == "itemHiddenCache" && si.owningPlayerID == player.playerID);
                                if (cacheItem != null)
                                {
                                    SectorItem.DeleteSectorItem(cacheItem.sectorItemID);
                                    sector.sectorItems.Remove(cacheItem);

                                    // Clear Sector cache
                                    GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyID);
                                    cache.RemoveSector(sector.sectorNumber);

                                    player.CurrentShip.equipmentHolds += 50;
                                    Ship.SaveShip(player.CurrentShip);

                                    q.questData = "completed";
                                    q.completed = true;
                                    q.active = false;
                                    Quest.SaveQuest(q);
                                    cargoCacheRetrieved = true;

                                    galaxyManager.AddSystemLogEntry(galaxyID, player.playerID, $"Player {player.playerName} retrieved Jax's Cargo Cache.");
                                }
                            }
                            break;
                        default:
                            break;
                    }
                }
            }

            if (IsQualifyingFirstFlightUpgradePurchase(actionName, port)
                && !CompleteFirstFlightPart5(quests, Quest.SaveQuest)
                && HasUnresolvedFirstFlightPart5Quest(quests))
            {
                galaxyManager.AddSystemLogEntry(
                    galaxyID,
                    player.playerID,
                    $"First Flight Part 5 was not eligible after a qualifying upgrade purchase for player {player.playerName} ({player.playerID}).");
            }

            return cargoCacheRetrieved;
        }

        internal static bool IsEligibleFirstFlightPart5Quest(Quest quest)
        {
            return quest != null
                && quest.questKey != null
                && quest.questKey.Equals("tutorialpart5", StringComparison.OrdinalIgnoreCase)
                && quest.accepted
                && !quest.completed
                && !string.Equals(quest.questData, "claimed", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool HasUnresolvedFirstFlightPart5Quest(IEnumerable<Quest> quests)
        {
            return quests != null && quests.Any(quest =>
                quest != null
                && string.Equals(quest.questKey, "tutorialpart5", StringComparison.OrdinalIgnoreCase)
                && !quest.completed
                && !string.Equals(quest.questData, "claimed", StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsQualifyingFirstFlightUpgradePurchase(string actionName, Port port)
        {
            return string.Equals(actionName, "buyupgrade", StringComparison.OrdinalIgnoreCase)
                && port != null
                && port.portType == Constants.PORT_TYPE_STARDOCK;
        }

        internal static bool CompleteFirstFlightPart5(IEnumerable<Quest> quests, Action<Quest> saveQuest)
        {
            Quest quest = quests?.FirstOrDefault(IsEligibleFirstFlightPart5Quest);
            if (quest == null)
            {
                return false;
            }

            quest.questData = "completed";
            quest.completed = true;
            quest.active = false;
            saveQuest(quest);
            return true;
        }

        public String UpdateQuestData(long galaxyID, long questID, String questData, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Quest quest = GetQuestByID(galaxyID, questID, user);

                if (quest != null)
                {
                    quest.questData = questData;

                    Quest.SaveQuest(quest);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public string DeleteQuestByID(long galaxyID, long playerID, long questID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Quest quest = GetQuestByID(galaxyID, questID, user);
                if (quest != null)
                {
                    if (quest.questKey == "tutorialpart3")
                    {
                        db.ExecuteNonQuery(
                            "DELETE FROM SectorItem WHERE GalaxyID = @GalaxyID AND ItemKey = 'itemHiddenCache' AND OwningPlayerID = @PlayerID",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID },
                                { "@PlayerID", playerID }
                            });
                    }
                    else if (quest.questKey == "tutorialpart4")
                    {
                        db.ExecuteNonQuery(
                            "DELETE FROM Ship WHERE GalaxyID = @GalaxyID AND OwningPlayerID = 0 AND ShipName IN ('Training Drone', 'Rogue Training Drone')",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID }
                            });
                    }
                }

                DataTable dt = db.ExecuteStoredProcedure("DeleteQuestByID", new Dictionary<string, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID },
                    { "@QuestID", questID }
                });
                return ProtocolCodes.SUCCESS;

            }
            return ProtocolCodes.FAILURE;
        }

        public String AcceptQuest(long galaxyID, long questID, SectorumUser user)
        {

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Quest quest = GetQuestByID(galaxyID, questID, user);

                if (quest != null)
                {
                    quest.accepted = true;

                    if (quest.questKey == "caprica")
                    {
                        Planet planet = galaxyManager.planetOps.GetPlanetFromDatabase(galaxyID, 0, "Caprica");

                        if (planet != null)
                        {
                            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, planet.sectorNumber);

                            int col = sector.col;
                            int row = sector.row;

                            int relativeCol = col - 50000;
                            int relativeRow = row - 50000;

                            String rcStr =  relativeCol.ToString();
                            String rrStr = relativeRow.ToString();

                            Guid guid = Guid.NewGuid();
                            String gStr = guid.ToString().Replace("-", "");

                            String locStr = gStr.Substring(0, 5) + "-" + rcStr.Replace("-", "N") + "-" + gStr.Substring(6, 5) + "-" + rrStr.Replace("-", "N");
                            locStr = StringUtil.ReverseString(locStr);

                            locStr = FunEncryption.DoFunEncrypt(locStr, player.playerID.ToString()) + "|" + player.currentSectorNumber.ToString();

                            quest.questData = locStr;
                        }
                    }

                    if (quest.questKey == "tutorialpart2")
                    {
                        EnsureFirstFlightSector14Port(galaxyID);
                    }

                    if (quest.questKey == "tutorialpart3")
                    {
                        EnsureFirstFlightCargoCache(galaxyID, player);
                    }
                    else if (quest.questKey == "tutorialpart4")
                    {
                        EnsureFirstFlightTrainingDrone(galaxyID, player.playerID);
                    }

                    Quest.SaveQuest(quest);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public string RewardQuest(long galaxyID, long questID, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (galaxy == null || player == null)
            {
                return ProtocolCodes.FAILURE + "_rewarderror";
            }

            EconomicRequestClaim existingRequest = EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "REWARD_QUEST", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }

            string replayResponse = null;
            Player committedPlayer = null;
            Ship committedShip = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE + "_rewarderror";
                LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                Ship ship = lockedPlayer == null ? null : LoadLockedShip(connection, transaction, galaxyID, lockedPlayer.currentShipID);
                DataTable questRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Quest WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND QuestID = @QuestID;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                    { "@QuestID", questID }
                });
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "REWARD_QUEST", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                if (lockedPlayer == null || ship == null || ship.owningPlayerID != lockedPlayer.playerID || questRows.Rows.Count != 1)
                {
                    return localResponse;
                }

                Quest quest = Quest.LoadQuest(questRows.Rows[0]);
                String[] rewardArray = (quest.reward ?? "").Split(new[] { Constants.TW_SEPARATOR }, StringSplitOptions.None);
                int quantity;
                if (!quest.completed || quest.questData == "claimed" || rewardArray.Length < 2
                    || !Int32.TryParse(rewardArray[0], out quantity) || quantity <= 0)
                {
                    return localResponse;
                }

                String rewardString = quest.reward;
                String rewardType = rewardArray[1];
                switch (rewardType)
                {
                    case string item when item.StartsWith("item", StringComparison.OrdinalIgnoreCase):
                    {
                        if (!ship.shipClass.IsShipClassAllowedToHaveItem(rewardType))
                        {
                            return ProtocolCodes.INVALID_ITEM_FOR_CLASS;
                        }
                        int maximum = ship.shipClass.GetInventoryItemMax(rewardType);
                        if (maximum > 0 && checked(ship.GetInventoryCount(rewardType, true) + quantity) > maximum)
                        {
                            return "MAXITEMSREACHED";
                        }

                        string details = string.Equals(quest.questKey, "tutorialpart2", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(rewardType, "itemBloomMissile", StringComparison.OrdinalIgnoreCase)
                            ? "tutorial"
                            : "";
                        Inventory inventory = ship.inventory.FirstOrDefault(existing =>
                            string.Equals(existing.itemKey, rewardType, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(existing.itemDetails, details, StringComparison.OrdinalIgnoreCase)
                            && existing.count > 0);
                        if (inventory == null)
                        {
                            inventory = Inventory.CreateInventory(rewardType, galaxyID, ship.shipID, 0, 0, lockedPlayer.playerID, details, false);
                            inventory.count = quantity;
                            Inventory.SaveInventory(inventory, connection, transaction);
                            ship.inventory.Add(inventory);
                            rewardString += Constants.TW_SEPARATOR + inventory.inventoryID;
                        }
                        else
                        {
                            inventory.count = checked(inventory.count + quantity);
                            Inventory.SaveInventory(inventory, connection, transaction);
                        }
                        break;
                    }
                    case "credits":
                        if (ship.ShipHasInventory("artifactFortunesBeacon", false))
                        {
                            quantity = checked(quantity + quantity / 10);
                        }
                        ship.credits = checked(ship.credits + quantity);
                        break;
                    case "colonists":
                    case "organics":
                    case "fuel":
                    case "equipment":
                        if (quantity > ship.EmptyHolds)
                        {
                            return "NOROOM";
                        }
                        if (rewardType == "colonists") ship.colonistHolds = checked(ship.colonistHolds + quantity);
                        else if (rewardType == "organics") ship.organicsHolds = checked(ship.organicsHolds + quantity);
                        else if (rewardType == "fuel") ship.fuelHolds = checked(ship.fuelHolds + quantity);
                        else ship.equipmentHolds = checked(ship.equipmentHolds + quantity);
                        break;
                    default:
                        return ProtocolCodes.FAILURE + "_rewardnotfound";
                }

                quest.questData = "claimed";
                if (quest.questKey == "caprica")
                {
                    lockedPlayer.discoveredCaprica = true;
                }
                Quest.SaveQuest(quest, connection, transaction);
                Player.SavePlayer(lockedPlayer, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                committedPlayer = lockedPlayer;
                committedShip = ship;
                localResponse = rewardString;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && committedPlayer != null && committedShip != null)
            {
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "RewardQuest", () =>
                {
                    player.discoveredCaprica = committedPlayer.discoveredCaprica;
                    player.ships[committedShip.shipID] = committedShip;
                });
            }
            return replayResponse ?? response;
        }

        void SetQuestsAsCompleted(long galaxyID, SectorumUser user, List<string> completedQuestsList)
        {
            foreach (string questIDStr in completedQuestsList)
            {
                if (long.TryParse(questIDStr, out long questID))
                {
                    Quest quest = GetQuestByID(galaxyID, questID, user);
                    if (quest != null)
                    {
                        quest.questData = "completed";
                        quest.completed = true;
                        quest.active = false;
                        Quest.SaveQuest(quest);
                    }
                }
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            galaxyManager.playerOps.UpdatePlayerAchievements(galaxyID, player);
        }

        public string EvaluateQuests(long galaxyID, long playerID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            List<string> completedQuestsList = new List<string>();

            if (galaxy != null && player != null)
            {
                List<Quest> quests = new List<Quest>();
                DataTable dt = db.ExecuteStoredProcedure("GetQuestsForPlayer", new Dictionary<string, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID }
                });

                List<DataRow> filteredRows = new List<DataRow>();

                foreach (DataRow row in dt.Rows)
                {
                    if (!row.Field<string>("QuestData").Contains("completed") && !row.Field<string>("QuestData").Contains("claimed"))
                    {
                        filteredRows.Add(row);
                    }
                }

                DataTable filteredDt = dt.Clone();

                foreach (DataRow filteredRow in filteredRows)
                {
                    String questKey = filteredRow["QuestKey"].ToString();
                    String questData = filteredRow["QuestData"].ToString();
                    String questIDStr = filteredRow["QuestID"].ToString();

                    if (questKey == "tutorialpart1")
                    {
                        bool allSectorsVisited = true;

                        if (player.visitedSectorData == null || !player.visitedSectorDataLoaded)
                        {
                            galaxyManager.playerOps.GetVisitedSectorDataDictionary(galaxyID, player);
                        }
                        List<VisitedSectorData> vsdList = player.visitedSectorData.Values.ToList();

                        for (int i = 1; i <= 10; i++)
                        {
                            bool found = false;

                            foreach (VisitedSectorData vsd in vsdList)
                            {
                                if (vsd.sectorNumber == i)
                                {
                                    found = true;
                                    break;
                                }
                            }

                            if (!found)
                            {
                                allSectorsVisited = false;
                                break; // No need to continue checking, at least one sector is missing
                            }
                        }

                        if (allSectorsVisited)
                        {
                            completedQuestsList.Add(questIDStr);
                        }
                    }
                    else if (questKey == "tutorialpart2")
                    {
                        int soldCount = 0;
                        if (int.TryParse(questData, out soldCount))
                        {
                            if (soldCount >= 10)
                            {
                                completedQuestsList.Add(questIDStr);
                            }
                        }
                        else
                        {
                            // Check if player has traded 5 different ports, the questData should contain a list of 5 ports.  It will look like this: "123||456||789||012||345"
                            if (questData.ToString().Contains("||"))
                            {
                                List<string> portList = questData.ToString().Split(new[] { "||" }, StringSplitOptions.None).ToList();
                                if (portList.Count >= 5)
                                {
                                    completedQuestsList.Add(questIDStr);
                                }
                            }
                        }
                    }
                    else if (questKey == "tutorialpart3")
                    {
                        if (questData.Contains("completed"))
                        {
                            completedQuestsList.Add(questIDStr);
                        }
                        else
                        {
                            List<Planet> planets = app.galaxyManager.playerOps.GetPlayerPlanets(galaxyID, user);
                            if (planets != null && planets.Any())
                            {
                                completedQuestsList.Add(questIDStr);
                            }
                        }
                    }
                    else if (questKey == "tutorialpart4")
                    {
                        if (questData.Contains("completed"))
                        {
                            completedQuestsList.Add(questIDStr);
                        }
                    }
                    else if (questKey == "tutorialpart5")
                    {
                        if (questData.Contains("completed"))
                        {
                            completedQuestsList.Add(questIDStr);
                        }
                    }
                    else if (questKey == "caprica")
                    {
                        if (questData.Contains("FOUND CAPRICA"))
                        {
                            completedQuestsList.Add(questIDStr);
                        }
                    }
                    else if (questKey == "repomanloaner")
                    {
                        if (player.outstandingLoanBalance == 0)
                        {
                            completedQuestsList.Add(questIDStr);
                        }
                    }
                    // add more quest checks here
                }

                // now set all the quests in the list as completed
                SetQuestsAsCompleted(galaxyID, user, completedQuestsList);

                string completedQuestsString = string.Join(",", completedQuestsList);

                if (completedQuestsString == "")
                {
                    completedQuestsString = ProtocolCodes.FAILURE;
                }

                return completedQuestsString;
            }

            return ProtocolCodes.FAILURE;
        }

        public Quest GetQuestByID(long galaxyID, long questID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetQuestsForPlayer", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                     { "@PlayerID", player.playerID },
                     { "@QuestID", questID }
                });

                if (dt.Rows.Count > 0)
                {
                    Quest quest = Quest.LoadQuest(dt.Rows[0]);

                    return quest;
                }
                else
                {
                    return null; // No quest found
                }
            }
            return null;
        }

        public string GetQuestsForPlayer(long galaxyID, long playerID, SectorumUser user, bool prepareForSerialization)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetQuestsForPlayer", new Dictionary<string, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID },
                });

                List<Quest> quests = new List<Quest>();

                foreach (DataRow row in dt.Rows)
                {
                    Quest quest = Quest.LoadQuest(row);
                    bool questChanged = ApplyExperimentalTutorialQuestOverrides(galaxy, quest);
                    questChanged = RepairFirstFlightPart2Progress(quest) || questChanged;
                    if (questChanged)
                    {
                        Quest.SaveQuest(quest);
                    }

                    if (quest.questKey.Equals("tutorialpart2", StringComparison.OrdinalIgnoreCase) && !quest.completed && quest.questData != "claimed")
                    {
                        EnsureFirstFlightSector14Port(galaxyID);
                    }
                    else if (quest.questKey.Equals("tutorialpart3", StringComparison.OrdinalIgnoreCase) && !quest.completed && quest.questData != "claimed")
                    {
                        EnsureFirstFlightCargoCache(galaxyID, player);
                    }
                    else if (QuestNeedsFirstFlightTrainingDrone(quest))
                    {
                        EnsureFirstFlightTrainingDrone(galaxyID, playerID);
                    }

                    quests.Add(quest);
                }

                if (prepareForSerialization)
                {
                    foreach (Quest q in quests)
                    {
                        q.PrepareForSerialization(); // safe because right out of db
                    }
                }

                return JsonConvert.SerializeObject(quests);
            }

            return ProtocolCodes.FAILURE;
        }


        public string AssignNewQuest(long galaxyID, long playerID, string questKey, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetQuestsForPlayer", new Dictionary<string, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID },
                });

                List<Quest> quests = new List<Quest>();
                bool questExists = false;

                foreach (DataRow row in dt.Rows)
                {
                    Quest loadedQuest = Quest.LoadQuest(row);
                    if (loadedQuest.questKey.Equals(questKey, StringComparison.OrdinalIgnoreCase))
                    {
                        questExists = true;
                        if (ApplyExperimentalTutorialQuestOverrides(galaxy, loadedQuest))
                        {
                            Quest.SaveQuest(loadedQuest);
                        }

                        if (loadedQuest.questKey.Equals("tutorialpart2", StringComparison.OrdinalIgnoreCase) && !loadedQuest.completed && loadedQuest.questData != "claimed")
                        {
                            EnsureFirstFlightSector14Port(galaxyID);
                        }
                        else if (loadedQuest.questKey.Equals("tutorialpart3", StringComparison.OrdinalIgnoreCase) && !loadedQuest.completed && loadedQuest.questData != "claimed")
                        {
                            EnsureFirstFlightCargoCache(galaxyID, player);
                        }
                        else if (QuestNeedsFirstFlightTrainingDrone(loadedQuest))
                        {
                            EnsureFirstFlightTrainingDrone(galaxyID, playerID);
                        }

                        break;
                    }
                }

                if (questExists)
                {
                    return ProtocolCodes.FAILURE; // Quest with the given name already exists for this player
                }

                Quest predefinedQuest = QuestManager.GetQuestByKey(questKey);

                if (predefinedQuest != null)
                {
                    // Create a new quest and copy properties from the predefined quest
                    Quest newQuest = new Quest
                    {
                        questKey = predefinedQuest.questKey,
                        questName = predefinedQuest.questName,
                        playerID = playerID,
                        galaxyID = galaxyID,
                        questType = predefinedQuest.questType,
                        createDate = DateTime.Now,
                        active = predefinedQuest.active,
                        completed = predefinedQuest.completed,
                        xp = predefinedQuest.xp,
                        alignment = predefinedQuest.alignment,
                        description = predefinedQuest.description,
                        inProgressDescription = predefinedQuest.inProgressDescription,
                        completedDescription = predefinedQuest.completedDescription,
                        reward = predefinedQuest.reward,
                        difficultyLevel = predefinedQuest.difficultyLevel,
                        startLocation = predefinedQuest.startLocation,
                        endLocation = predefinedQuest.endLocation,
                        requiredLevel = predefinedQuest.requiredLevel,
                        questData = predefinedQuest.questData,
                        questImage = predefinedQuest.questImage
                    };

                    ApplyExperimentalTutorialQuestOverrides(galaxy, newQuest);

                    if (questKey.Equals("tutorialpart2", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureFirstFlightSector14Port(galaxyID);
                    }

                    Quest.SaveQuest(newQuest);

                    if (questKey.Equals("tutorialpart3", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureFirstFlightCargoCache(galaxyID, player);
                    }
                    else if (questKey.Equals("tutorialpart4", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureFirstFlightTrainingDrone(galaxyID, playerID);
                    }

                    return newQuest.questID.ToString();
                }
            }

            return ProtocolCodes.FAILURE;
        }
    }
}
