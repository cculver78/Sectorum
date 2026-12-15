using Microsoft.Ajax.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Data;
using System.Linq;
using System.Numerics;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using System.Web;
using System.Web.UI.WebControls;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using System.Data.SqlClient;
using System.Web.UI;
using Sectorum.Casino;
using Sectorum.Database;
using Newtonsoft.Json;
using System.Net.NetworkInformation;
using System.Web.Http.Results;
using System.Web.Helpers;
using System.Xml.Linq;
using Sectorum;
using System.Threading;

namespace Sectorum.Services
{
    public class PlayerOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        // Adventure type to available rewards mapping
        private static readonly Dictionary<string, string> AdventureRewardsMap = new Dictionary<string, string>
        {
            { "blackhole", "artifact,warptoanewlocation,tradegood,circuit,nothing" },
            { "nebula", "artifact,warptoanewlocation,tradegood,circuit,nothing" },
            { "blackcloud", "artifact,warptoanewlocation,tradegood,circuit,nothing" },
            { "derelictship", "credits,circuit,tradegood,shipgoods,nothing,stolen" },
            { "derelictport", "credits,circuit,tradegood,shipgoods,nothing,stolen" },
            { "abandonedship", "credits,circuit,crew,shipgoods,nothing,stolen" },
            { "abandonedport", "credits,circuit,crew,shipgoods,nothing,stolen" },
            { "derelictresearchstation", "artifact,circuit,crew,nothing,stolen" },
            { "derelictspacestation", "credits,tradegood,circuit,nothing,stolen" },
            { "stasispod", "crew" },
            { "alienartifact", "artifact" }
        };

        public PlayerOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public String ResetCharacterInGalaxy(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyID);
            if (player == null || cache == null || player.npc || player.isAlien)
            {
                return ProtocolCodes.PLAYER_NOT_FOUND;
            }

            if (player.corporationID > 0)
            {
                return ProtocolCodes.PLAYER_IN_CORPORATION;
            }

            long[] ownedShipIDs = player.ships.Values.Select(ship => ship.shipID).Where(id => id > 0).ToArray();
            if ((cache.playersInBattle != null && cache.playersInBattle.ContainsKey(player.playerID))
                || galaxyManager.shipCombat.HasPendingHostileEncounter(galaxyID, ownedShipIDs))
            {
                return ProtocolCodes.IN_BATTLE;
            }

            // Invalidate every sector containing a player-linked asset after commit.
            // Query before the transaction so a failure never changes live caches.
            DataTable affectedSectorRows = db.ExecuteSQL(@"
SELECT DISTINCT SectorNumber
FROM (
    SELECT s.CurrentSectorNumber AS SectorNumber FROM dbo.Ship s
    WHERE s.GalaxyID = @GalaxyID AND (s.OwningPlayerID = @PlayerID OR s.TrackerOwningPlayerID = @PlayerID)
    UNION SELECT s.CurrentSectorNumber FROM dbo.Inventory i
    INNER JOIN dbo.Ship s ON s.GalaxyID = i.GalaxyID AND s.ShipID = i.ShipID
    WHERE i.GalaxyID = @GalaxyID AND i.OwningPlayerID = @PlayerID
    UNION SELECT p.SectorNumber FROM dbo.Planet p
    WHERE p.GalaxyID = @GalaxyID AND (p.OwningPlayerID = @PlayerID OR p.LastOfficialOwningPlayerID = @PlayerID OR p.RedMatterDeviceDeployedBy = @PlayerID)
    UNION SELECT p.SectorNumber FROM dbo.Inventory i
    INNER JOIN dbo.Planet p ON p.GalaxyID = i.GalaxyID AND p.PlanetID = i.PlanetID
    WHERE i.GalaxyID = @GalaxyID AND i.OwningPlayerID = @PlayerID
    UNION SELECT si.SectorNumber FROM dbo.SectorItem si
    WHERE si.GalaxyID = @GalaxyID AND si.OwningPlayerID = @PlayerID
    UNION SELECT po.SectorNumber FROM dbo.Port po
    WHERE po.GalaxyID = @GalaxyID AND po.OwningPlayerID = @PlayerID
    UNION SELECT po.SectorNumber FROM dbo.Inventory i
    INNER JOIN dbo.Port po ON po.GalaxyID = i.GalaxyID AND po.PortID = i.PortID
    WHERE i.GalaxyID = @GalaxyID AND i.OwningPlayerID = @PlayerID
) affected WHERE SectorNumber > 0;", new Dictionary<String, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID },
            });

            DataTable result;
            String resultCode;
            lock (cache.redMatterLock)
            {
                result = db.ExecuteStoredProcedure("ResetPlayerInGalaxy", new Dictionary<String, dynamic> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                    { "@UserID", user.userID },
                });

                resultCode = result.Rows.Count > 0 ? Convert.ToString(result.Rows[0]["ResultCode"]) : ProtocolCodes.FAILURE;
                if (resultCode == ProtocolCodes.SUCCESS && cache.redMatterPlanets != null)
                {
                    foreach (Planet cachedPlanet in cache.redMatterPlanets.Values
                        .Where(planet => planet.redMatterDeviceDeployedBy == player.playerID)
                        .ToList())
                    {
                        cachedPlanet.redMatterDeviceDeployedBy = 0;
                        if (cachedPlanet.owningCorporationID > 0)
                        {
                            // Keep an already deployed corporate device and its timer active.
                            continue;
                        }

                        cachedPlanet.redMatterDeviceExplodes = new DateTime(2000, 1, 1);
                        cache.StopRedMatterPlanetTimer(cachedPlanet);
                    }
                }
            }

            if (resultCode != ProtocolCodes.SUCCESS)
            {
                return resultCode;
            }

            foreach (DataRow row in affectedSectorRows.Rows)
            {
                cache.RemoveSector(Convert.ToInt32(row["SectorNumber"]));
            }

            cache.playersByUserID.TryRemove(user.userID, out _);
            cache.userIDPlayerIDMap.TryRemove(user.userID, out _);
            cache.playerIDUserIDMap.TryRemove(player.playerID, out _);
            cache.lastPlayerAccess.TryRemove(player.playerID, out _);
            cache.playersInBattle?.Remove(player.playerID);
            cache.playerMessages?.Remove(player.playerID);
            cache.playerChatMessages?.Remove(player.playerID);
            cache.lastKarenHail?.Remove(player.playerID);
            cache.lastScrapsInteraction?.Remove(player.playerID);
            cache.lastTomInteraction?.Remove(player.playerID);
            cache.lastBlorpInteraction?.Remove(player.playerID);
            cache.exploredNavHazSectors?.RemoveAll(key => key.StartsWith(player.playerID + ".", StringComparison.Ordinal));
            if (cache.raidCooldowns != null)
            {
                lock (cache.raidCooldowns)
                {
                    foreach (String key in cache.raidCooldowns.Keys
                        .Where(key => key.StartsWith(player.playerID + "_", StringComparison.Ordinal)
                            || key.EndsWith("_" + player.playerID, StringComparison.Ordinal))
                        .ToList())
                    {
                        cache.raidCooldowns.Remove(key);
                    }
                }
            }
            galaxyManager.messenger.CleanPlayerMessageQueue(galaxyID, player.playerID);
            cache.totalPlayers = Math.Max(0, cache.totalPlayers - 1);

            return ProtocolCodes.SUCCESS;
        }

        public String GoOnAdventure(long galaxyID, long shipID, int sectorNumber, bool navHaz, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = GetPlayerFromUser(galaxyID, user);
            Ship ship = player != null ? player.GetShip(shipID) : null;
            Sector sector = app.galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            // Validate adventure conditions
            if (player == null || ship == null || sector == null || player.currentShipID != shipID ||
                (!ship.Location.IsInCore || ship.currentSectorNumber != sectorNumber) ||
                ship.currentPlanetID != 0 || ship.currentPortID != 0 ||
                (sector.adventureType == "" && !(navHaz && sector.navHaz > 0)) || 
                player.turnsLeft < 50 || 
                (sector.ring == 0 && sector.adventureType != "navhaz"))
            {
                return ProtocolCodes.FAILURE;
            }

            // NavHaz is a one-shot investigation per player and sector for the
            // current galaxy cycle. Reject repeats before charging the 50 turns
            // used by the adventure flow; both clients rely on this guard.
            if (navHaz && galaxyManager.GetGalaxyCache(galaxyID).exploredNavHazSectors.Contains(player.playerID + "." + sectorNumber))
            {
                return ProtocolCodes.FAILURE;
            }

            String adventureType = sector.adventureType;

            // Deduct turns and update player stats
            player.turnsLeft -= 50;
            player.adventuresExplored++;
            player.experience += 100;
            Player.SavePlayer(player);

            // Determine available rewards
            String rewards = "";
            if (navHaz)
            {
                rewards = GetNavHazardRewards(galaxyID, sectorNumber, sector, ship, player);
            }
            else
            {
                rewards = GetAvailableRewardsForAdventureType(adventureType);
            }

            if (string.IsNullOrEmpty(rewards))
            {
                return ProtocolCodes.FAILURE;
            }

            // Process rewards list
            List<String> rewardsList = rewards.Split(',').ToList();
            FilterRewardsByCrew(rewardsList, ship, adventureType);

            if (rewardsList.Count == 0)
            {
                return ProtocolCodes.FAILURE;
            }

            if (!navHaz && !string.IsNullOrWhiteSpace(adventureType))
            {
                galaxyManager.galaxyDirectorService?.RecordDiscoveryInteraction(galaxyID, player.playerID, sectorNumber, "Investigated");
            }

            // Select random reward
            rewardsList = ListUtil.Shuffle(rewardsList, app.GetRandom());
            string reward = rewardsList[0];

            // Remove adventure from sector if reward was found (except for navhaz)
            if (reward != "" && adventureType != "navhaz")
            {
                sector.adventureType = "";
                Sector.SaveSector(sector);

                // Spawn new adventure in random sector
                Sector newSector = galaxyManager.sectorOps.GetRandomSector(galaxy, sector.sectorNumber, true, true, true);
                List<String> adventureTypes = Constants.ADVENTURE_TYPES.Split(',').ToList();
                adventureTypes = ListUtil.Shuffle(adventureTypes, app.GetRandom());
                newSector.adventureType = adventureTypes[0];
                Sector.SaveSector(newSector);
            }

            // Distribute the reward
            return DistributeReward(reward, galaxyID, shipID, galaxy, sector, ship, player, user);
        }

        /// <summary>
        /// Gets available rewards for a navigation hazard exploration.
        /// </summary>
        private string GetNavHazardRewards(long galaxyID, int sectorNumber, Sector sector, Ship ship, Player player)
        {
            if (galaxyManager.GetGalaxyCache(galaxyID).exploredNavHazSectors.Contains(player.playerID + "." + sectorNumber))
            {
                return "nothing";
            }

            galaxyManager.GetGalaxyCache(galaxyID).exploredNavHazSectors.Add(player.playerID + "." + sectorNumber);

            int searchRnd = app.GetRandom().Next(100);

            if (ship.ShipHasInventory("crewScavenger", false))
            {
                searchRnd = (int)Math.Ceiling(searchRnd * 0.5);
            }

            return searchRnd < sector.navHaz ? "credits,circuit" : "nothing";
        }

        /// <summary>
        /// Gets available rewards for an adventure type.
        /// </summary>
        private string GetAvailableRewardsForAdventureType(string adventureType)
        {
            return AdventureRewardsMap.ContainsKey(adventureType) ? AdventureRewardsMap[adventureType] : "";
        }

        /// <summary>
        /// Filters reward list based on ship's crew capabilities.
        /// </summary>
        private void FilterRewardsByCrew(List<string> rewardsList, Ship ship, string adventureType)
        {
            if (adventureType != "navhaz")
            {
                if (ship.ShipHasInventory("crewScavenger", false))
                {
                    rewardsList.Remove("nothing");
                }

                if (ship.ShipHasInventory("crewSecurityChief", false))
                {
                    rewardsList.Remove("stolen");
                }
            }
        }

        /// <summary>
        /// Handles the warp reward - teleports player to a new location in the same ring.
        /// </summary>
        private string HandleWarpReward(long galaxyID, Player player, Ship ship, SectorumUser user, Galaxy galaxy)
        {
            String jsonString = app.galaxyManager.sectorOps.GetSectorsInSameRing(galaxyID, player.currentSectorNumber ?? 0, user);
            List<Sector> ringList = JsonConvert.DeserializeObject<List<Sector>>(jsonString);

            Random random = SectorumApp.Instance.GetRandom();

            // Filter out the current sector
            var filteredList = ringList.Where(Sector => Sector.sectorNumber != player.currentSectorNumber).ToList();

            // Select a random sector from the filtered list
            int randomIndex = random.Next(filteredList.Count);
            int newLocation = filteredList[randomIndex].sectorNumber;

            player.lastLocationType = LocationType.Core; player.lastSectorNumber = player.currentSectorNumber;
            player.locationType = LocationType.Core; player.currentSectorNumber = newLocation;
            Sector newSector = app.galaxyManager.sectorOps.GetSector(galaxyID, newLocation);

            ship.RelocateToSector(newLocation);
            Ship.SaveShip(ship);

            galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, newSector);

            galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " fell into a black hole!");
            Player.SavePlayer(player);

            if (ship.IsTowingShip)
            {
                galaxyManager.shipMovement.FinishTowedShipMove(ship, galaxy, newSector);
            }

            return "warptoanewlocation" + Constants.TW_SEPARATOR + newLocation.ToString();
        }

        /// <summary>
        /// Handles the credits reward - awards credits based on sector ring and seed.
        /// </summary>
        private string HandleCreditsReward(Galaxy galaxy, Sector sector, Ship ship)
        {
            int ring = sector.ring == 0 ? 1 : sector.ring; // Increment ring by 1 if it's 0
            int maxRings = galaxy.maxRings;
            int credits = (int)((sector.seed2 % 1000) * Math.Pow(((double)ring / maxRings) * 10, 2)) + 1000;

            // if ship has a scavenger, increase the credits by 10%
            if (ship.ShipHasInventory("artifactFortunesBeacon", false))
            {
                credits = (int)(credits * 1.1);
            }

            sector.RegenerateSeeds(app.GetRandom());
            Sector.SaveSector(sector);

            ship.credits += credits;
            Ship.SaveShip(ship);
            return "credits" + Constants.TW_SEPARATOR + credits.ToString();
        }

        /// <summary>
        /// Handles the circuit reward - awards a random circuit item.
        /// </summary>
        private string HandleCircuitReward(long galaxyID, long shipID, Ship ship, Player player)
        {
            Random random = app.GetRandom();
            List<String> circuits = new List<String> { "itemRedMatterDevice", "itemSubspaceProbeCarbon", "itemMineDisruptor", "itemSubspaceProbeMini", "itemCloakingDevice", "itemBloomMissile", "itemMarkerBeacon" };
            int randomIndex = random.Next(circuits.Count);
            String itemKey = circuits[randomIndex];

            // Add item to inventory
            Inventory inv = ship.GetInventory(itemKey, false);

            if (inv != null)
            {
                inv.count += 1;
                Inventory.SaveInventory(inv);
            }
            else
            {
                inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                inv.count = 1;
                Inventory.SaveInventory(inv);
                ship.inventory.Add(inv);
            }
            Ship.SaveShip(ship);
            return "circuit" + Constants.TW_SEPARATOR + itemKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
        }

        /// <summary>
        /// Handles the crew reward - awards a random crew member.
        /// </summary>
        private string HandleCrewReward(long galaxyID, long shipID, Ship ship, Player player)
        {
            Random random = app.GetRandom();
            List<string> items = new List<string>();
            items.AddRange(Constants.CREW_ROLES_LIST);

            String crewRoleKey = "";
            String crewName = "";
            String crewDescription = "";
            String crewRace = "";

            for (int i = 0; i < 100; i++)
            {
                // Randomly select a crew role
                int randomIndex = random.Next(items.Count);
                crewRoleKey = items[randomIndex];

                // Retrieve the corresponding crew members using helper method
                List<(string, string, string)> crewMembers = Constants.GetCrewMembersByRole(crewRoleKey);

                // Randomly select a crew member from the retrieved list
                int randomMemberIndex = random.Next(crewMembers.Count);
                var randomCrewMember = crewMembers[randomMemberIndex];

                crewName = randomCrewMember.Item1;
                crewDescription = randomCrewMember.Item2;
                crewRace = randomCrewMember.Item3;

                if (i == 0)
                {
                    crewName = "Kira Lance";
                }

                if (!galaxyManager.shipOps.IsCrewMemberInUse(galaxyID, crewName))
                {
                    break;
                }
            }

            Inventory inv = Inventory.CreateInventory(crewRoleKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
            inv.count = 1;
            inv.itemDetails = crewName + "|" + crewDescription + "|" + crewRace;
            Inventory.SaveInventory(inv);
            ship.inventory.Add(inv);
            Ship.SaveShip(ship);
            return "crew" + Constants.TW_SEPARATOR + crewRoleKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
        }

        /// <summary>
        /// Handles the artifact reward - awards a random artifact.
        /// </summary>
        private string HandleArtifactReward(long galaxyID, long shipID, Sector sector, Ship ship, Player player)
        {
            Random random = new Random(sector.seed3);

            // Convert the dictionary keys to a list and randomly select an artifact
            List<string> items = new List<string>(Constants.ARTIFACTS.Keys);
            int randomIndex = random.Next(items.Count);
            string selectedArtifact = items[randomIndex];

            // Generate the item key and extract artifact details
            string itemKey = "artifact" + selectedArtifact.Replace(" ", "");
            var artifactDetails = Constants.ARTIFACTS[selectedArtifact];
            string name = selectedArtifact;
            string description = artifactDetails.Description;
            string power = artifactDetails.Power;
            string powerDescription = artifactDetails.PowerDescription;

            // Add to existing inventory entry or create new one
            Inventory inv = ship.GetInventory(itemKey, false);

            if (inv != null)
            {
                inv.count += 1;
                Inventory.SaveInventory(inv);
            }
            else
            {
                inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                inv.count = 1;
                inv.itemDetails = name + "|" + description + "|" + power + "|" + powerDescription;
                Inventory.SaveInventory(inv);
                ship.inventory.Add(inv);
            }
            Ship.SaveShip(ship);

            player.artifactsCollected++;
            Player.SavePlayer(player);

            return "artifact" + Constants.TW_SEPARATOR + itemKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
        }

        /// <summary>
        /// Handles the tradegood reward - awards a random trade good.
        /// </summary>
        private string HandleTradeGoodReward(long galaxyID, long shipID, Sector sector, Ship ship, Player player)
        {
            Random random = new Random(sector.seed1);

            // Convert the dictionary keys to a list and randomly select a TradeGood
            List<string> tradeGoods = new List<string>();

            foreach (AlienClass alienClass in galaxyManager.GetGalaxyCache(galaxyID).alienClasses.Values)
            {
                tradeGoods.Add("tradegood" + alienClass.alienClassKey);
            }

            int randomIndex = random.Next(tradeGoods.Count);
            string selectedTradeGood = tradeGoods[randomIndex];

            // Add to existing inventory entry or create new one
            Inventory inv = ship.GetInventory(selectedTradeGood, false);

            if (inv != null)
            {
                inv.count += 1;
                Inventory.SaveInventory(inv);
            }
            else
            {
                inv = Inventory.CreateInventory(selectedTradeGood, galaxyID, shipID, 0, 0, player.playerID, "", false);
                inv.count = 1;
                Inventory.SaveInventory(inv);
                ship.inventory.Add(inv);
            }
            Ship.SaveShip(ship);

            return "tradegood" + Constants.TW_SEPARATOR + selectedTradeGood + Constants.TW_SEPARATOR + inv.inventoryID.ToString();
        }

        /// <summary>
        /// Handles the shipgoods reward - awards ship upgrades (shields, fighters, holds, fuel, organics, equipment).
        /// </summary>
        private string HandleShipGoodsReward(Sector sector, Ship ship)
        {
            Random random = app.GetRandom();
            List<String> shipgoods = new List<String> { "shields", "fighters", "holds", "fuel", "organics", "equipment" };
            
            // Determine what the player's current ship supports, whatever isn't maxed out. If an item is maxed out, remove it from the list
            if (ship.shields >= ship.shipClass.maxShields)
            {
                shipgoods.Remove("shields");
            }
            if (ship.fighters >= ship.shipClass.maxFighters)
            {
                shipgoods.Remove("fighters");
            }
            if (ship.totalHolds >= ship.shipClass.maxHolds)
            {
                shipgoods.Remove("holds");
            }

            if (ship.EmptyHolds == 0)
            {
                shipgoods.Remove("fuel");
                shipgoods.Remove("organics");
                shipgoods.Remove("equipment");
            }

            if (shipgoods.Count == 0)
            {
                return "nothing";   // Sorry player, your ship is maxed out, you get nothing
            }

            int quantity = 0;
            int randomIndex = random.Next(shipgoods.Count);
            String itemKey = shipgoods[randomIndex];

            // Add item to inventory
            if (itemKey == "shields")
            {
                // return random number of shields between 25 and 100 but make sure we dont go over the max
                quantity = random.Next(25, 100);
                quantity += 25 * sector.ring;
                if (ship.shields + quantity > ship.shipClass.maxShields)
                {
                    quantity = ship.shipClass.maxShields - ship.shields;
                }
                ship.shields += quantity;
            }
            else if (itemKey == "fighters")
            {
                // return random number of fighters between 20 and 70 but make sure we dont go over the max
                quantity = random.Next(20, 70);
                quantity += 20 * sector.ring;
                if (ship.fighters + quantity > ship.shipClass.maxFighters)
                {
                    quantity = ship.shipClass.maxFighters - ship.fighters;
                }
                ship.fighters += quantity;
            }
            else if (itemKey == "holds")
            {
                // return random number of holds between 5 and 25 but make sure we dont go over the max
                quantity = random.Next(5, 25);
                quantity += 5 * sector.ring;
                if (ship.totalHolds + quantity > ship.shipClass.maxHolds)
                {
                    quantity = ship.shipClass.maxHolds - ship.totalHolds;
                }
                ship.totalHolds += quantity;
            }
            else if (itemKey == "fuel" || itemKey == "organics" || itemKey == "equipment")
            {
                Dictionary<string, int> shipContents = new Dictionary<string, int>()
                {
                    {"fuel", ship.fuelHolds},
                    {"organics", ship.organicsHolds},
                    {"equipment", ship.equipmentHolds}
                };

                // return random number of fuel organics and equipment between 10 and 30 but make sure we dont go over the max
                quantity = random.Next(10, 30);
                quantity += 10 * sector.ring;

                if (shipContents[itemKey] + quantity > ship.EmptyHolds)
                {
                    quantity = ship.EmptyHolds;
                }

                if (itemKey == "fuel")
                {
                    ship.fuelHolds += quantity;
                }
                else if (itemKey == "organics")
                {
                    ship.organicsHolds += quantity;
                }
                else if (itemKey == "equipment")
                {
                    ship.equipmentHolds += quantity;
                }
            }

            Ship.SaveShip(ship);
            return "shipgoods" + Constants.TW_SEPARATOR + itemKey + Constants.TW_SEPARATOR + quantity;
        }

        /// <summary>
        /// Handles the stolen reward - removes items from player's ship and gives them to a pirate.
        /// </summary>
        private string HandleStolenReward(long galaxyID, Player player, Sector sector, Ship ship)
        {
            Random random = app.GetRandom();
            List<String> stolenItems = new List<String> { "shields", "fighters", "holds", "fuel", "organics", "equipment", "itemRedMatterDevice", "itemSubspaceProbeCarbon", "itemMineDisruptor", "itemSubspaceProbeMini", "itemCloakingDevice", "itemBloomMissile", "itemMarkerBeacon" };
            bool itemFound = false;
            String itemKey = "";
            int quantity = 0;

            // Shuffle the list to randomize the order
            stolenItems = ListUtil.Shuffle(stolenItems, app.GetRandom());

            foreach (var stolenItem in stolenItems)
            {
                itemKey = stolenItem;
                if (itemKey.StartsWith("item"))
                {
                    // Check and remove from inventory if present
                    Inventory inv = ship.GetInventory(itemKey, false);
                    if (inv != null && inv.count > 0)
                    {
                        quantity = random.Next(1, inv.count + 1); // Random quantity up to the current count
                        inv.count -= quantity;
                        Inventory.SaveInventory(inv);

                        if (inv.count == 0)
                        {
                            Inventory.DeleteInventory(inv.inventoryID);
                            ship.RemoveInventory(inv.inventoryID);
                        }

                        itemFound = true;
                        break;
                    }
                }
                else
                {
                    switch (itemKey)
                    {
                        case "shields":
                            if (ship.shields > 0)
                            {
                                quantity = random.Next(1, 100);
                                quantity = Math.Min(quantity, ship.shields);
                                ship.shields -= quantity;
                                itemFound = true;
                            }
                            break;
                        case "fighters":
                            if (ship.fighters > 0)
                            {
                                quantity = random.Next(1, 70);
                                quantity = Math.Min(quantity, ship.fighters);
                                ship.fighters -= quantity;
                                itemFound = true;
                            }
                            break;
                        case "holds":
                            if (ship.EmptyHolds > 0)
                            {
                                quantity = random.Next(1, 25);
                                quantity = Math.Min(quantity, ship.EmptyHolds);
                                ship.totalHolds -= quantity;
                                itemFound = true;
                            }
                            break;
                        case "fuel":
                            if (ship.fuelHolds > 0)
                            {
                                quantity = random.Next(1, 30);
                                quantity = Math.Min(quantity, ship.fuelHolds);
                                ship.fuelHolds -= quantity;
                                itemFound = true;
                            }
                            break;
                        case "organics":
                            if (ship.organicsHolds > 0)
                            {
                                quantity = random.Next(1, 30);
                                quantity = Math.Min(quantity, ship.organicsHolds);
                                ship.organicsHolds -= quantity;
                                itemFound = true;
                            }
                            break;
                        case "equipment":
                            if (ship.equipmentHolds > 0)
                            {
                                quantity = random.Next(1, 30);
                                quantity = Math.Min(quantity, ship.equipmentHolds);
                                ship.equipmentHolds -= quantity;
                                itemFound = true;
                            }
                            break;
                    }

                    if (itemFound) break;
                }
            }

            if (itemFound)
            {
                Ship.SaveShip(ship);
                WarpInPirateAndAddInventory(galaxyID, player, sector, itemKey, quantity);
                return "stolen" + Constants.TW_SEPARATOR + itemKey + Constants.TW_SEPARATOR + quantity;
            }
            else
            {
                return "nothing";
            }
        }

        /// <summary>
        /// Handles reward distribution based on reward type.
        /// </summary>
        private string DistributeReward(string reward, long galaxyID, long shipID, Galaxy galaxy, Sector sector, Ship ship, Player player, SectorumUser user)
        {
            switch (reward)
            {
                case "warptoanewlocation":
                    return HandleWarpReward(galaxyID, player, ship, user, galaxy);
                case "credits":
                    return HandleCreditsReward(galaxy, sector, ship);
                case "circuit":
                    return HandleCircuitReward(galaxyID, shipID, ship, player);
                case "crew":
                    return HandleCrewReward(galaxyID, shipID, ship, player);
                case "artifact":
                    return HandleArtifactReward(galaxyID, shipID, sector, ship, player);
                case "tradegood":
                    return HandleTradeGoodReward(galaxyID, shipID, sector, ship, player);
                case "shipgoods":
                    return HandleShipGoodsReward(sector, ship);
                case "stolen":
                    return HandleStolenReward(galaxyID, player, sector, ship);
                case "nothing":
                    return "nothing";
                default:
                    return ProtocolCodes.FAILURE;
            }
        }

        public void WarpInPirateAndAddInventory(long galaxyID, Player currentPlayer, Sector currentSector, string itemKey, int quantity)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            bool foundPirate = false;
            Player piratePlayer = null;
            Ship pirateShip = null;
            long pirateShipID = 0;
            Random rand = app.GetRandom();
            SectorumUser pirateUser = app.securityManager.GetUser("npcuser", "", "");

            // Check if a pirate is already in the current sector
            List<Ship> shipsInSector = app.galaxyManager.sectorOps.GetShipsInSector(galaxyID, currentSector.sectorNumber, false, false, true, true, false, true, app.securityManager.GetUser("npcuser", "", ""));
            Console.WriteLine("Number of ships in sector: " + shipsInSector.Count);
            foreach (Ship ship in shipsInSector)
            {
                if (ship.IsPirateShip)
                {
                    foundPirate = true;
                    pirateShipID = ship.shipID;
                    pirateShip = ship;
                    piratePlayer = GetPlayerFromPlayerID(galaxyID, ship.owningPlayerID);
                    break;
                }
            }

            // If no pirate is found in the current sector...
            if (!foundPirate)
            {
                // Find a pirate out in the wild who is lonely
                DataTable dt = db.ExecuteStoredProcedure("FindLonelyPiratesOrPolice", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@NPCType", "pirate" },
                });

                if (dt.Rows.Count <= 0)
                {
                    return;
                }

                int randomIndex = rand.Next(dt.Rows.Count);
                DataRow randomRow = dt.Rows[randomIndex];
                pirateShipID = (long)randomRow["CurrentShipID"];
                piratePlayer = GetPlayerFromPlayerID(galaxyID, (long)randomRow["PlayerID"]);
                pirateShip = piratePlayer.GetShip(pirateShipID);

                // Move pirate ship into the sector
                Sector moveToSector = currentSector;
                int randomMove = 1;// rand.Next(3);
                if (randomMove == 1)  // 1 in 3 chance of 1 hop away
                {
                    moveToSector = app.galaxyManager.sectorOps.GetSectorHopsAway(galaxy, currentSector, 1);
                    app.galaxyManager.shipMovement.PlaceShip(galaxyID, pirateShipID, moveToSector.sectorNumber, piratePlayer.playerID, pirateUser);
                    moveToSector.SendSectorEntryMessage(piratePlayer, pirateShip);
                }
                else if (randomMove == 2) // 1 in 3 chance of 2 hops away
                {
                    moveToSector = app.galaxyManager.sectorOps.GetSectorHopsAway(galaxy, currentSector, 2);
                    app.galaxyManager.shipMovement.PlaceShip(galaxyID, pirateShipID, moveToSector.sectorNumber, piratePlayer.playerID, pirateUser);
                    moveToSector.SendSectorEntryMessage(piratePlayer, pirateShip);
                }
                else // 1 in 3 chance of players current location
                {
                    moveToSector = currentSector;
                    app.galaxyManager.shipMovement.PlaceShip(galaxyID, pirateShipID, moveToSector.sectorNumber, piratePlayer.playerID, pirateUser);
                    currentSector.SendSectorEntryMessage(piratePlayer, pirateShip);
                }
                
            }

            // Fourth, add the stolen items to their inventory
            Inventory inv = pirateShip.GetInventory(itemKey, false);
            if (itemKey.StartsWith("item"))
            {
                if (inv != null && inv.count > 0)
                {
                    inv.count += quantity;
                    Inventory.SaveInventory(inv);
                }
                if (inv == null || inv.count <= 0)
                {
                    inv = Inventory.CreateInventory(itemKey, galaxyID, pirateShipID, 0, 0, piratePlayer.playerID, "", false);
                    inv.count = quantity;
                    Inventory.SaveInventory(inv);
                }
            }
            else
            {
                switch (itemKey)
                {
                    case "shields":
                        pirateShip.shields += quantity;
                        break;
                    case "fighters":
                        pirateShip.fighters += quantity;
                        break;
                    case "holds":
                        pirateShip.totalHolds += quantity;
                        break;
                    case "fuel":
                        pirateShip.fuelHolds += quantity;
                        break;
                    case "organics":
                        pirateShip.organicsHolds += quantity;
                        break;
                    case "equipment":
                        pirateShip.equipmentHolds += quantity;
                        break;
                }

                // Fifth, add bounty to the pirate
                //Bounty bounty = new Bounty();
                //bounty.galaxyID = galaxyID;
                //bounty.bountySource = 1;
                //bounty.bountyType = 1;
                //bounty.offeringPlayerID = 0;
                //bounty.targetName = piratePlayer.playerName;
                //bounty.reward = 500;
                //bounty.details = "Wanted for stealing from " + currentPlayer.playerName + " in " + currentSector.sectorName + ".";
                //bounty.datePosted = DateTime.Now;
                //Bounty.SaveBounty(bounty);
                //String logMsg = "A bounty of " + bounty.reward + " has been posted for " + bounty.targetName;

                //app.galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, logMsg);

            }
            Ship.SaveShip(pirateShip);
            Player.SavePlayer(piratePlayer);

        }

        public String DeductTurnsFromPlayer(long galaxyID, int turns, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            if (player != null)
            {
                player.turnsLeft -= turns;
                Player.SavePlayer(player);
                return ProtocolCodes.SUCCESS;
            }
            else
            {
                return ProtocolCodes.FAILURE;
            }
        }

        public String AssumePlayer(long galaxyID, String newUserLoginID, SectorumUser user)
        {
            if (user != null && user.isAdmin && (user.loginID == "mike" || user.loginID == "chuck"))
            {
                user = app.securityManager.GetUser(newUserLoginID, "", "");

                if (user != null)
                {
                    Player newPlayer = this.GetPlayerFromUser(galaxyID, user);

                    if (newPlayer != null)
                    {
                        Guid g = Guid.NewGuid();
                        user.sessionGUID = g.ToString().Replace("-", ""); // Full GUID without dashes for maximum entropy

                        Dictionary<String, dynamic> session = SectorumApp.Instance.GetSession(user.sessionGUID);
                        session["guid"] = user.sessionGUID;
                        session["last.updated"] = DateTime.Now;
                        session["user"] = user;

                        return user.sessionGUID + Constants.TW_SEPARATOR + user.userID + Constants.TW_SEPARATOR + newPlayer.playerID;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetTipPreference(long galaxyID, bool showTips, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                player.showTips = showTips;
                Player.SavePlayer(player);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetPlayerName(long galaxyID, SectorumUser user, String playerName)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = GetPlayerFromUser(galaxyID, user);
            playerName = playerName == null ? "" : playerName.Trim();

            if (player != null && playerName != "" && !String.Equals(playerName, player.playerName, StringComparison.OrdinalIgnoreCase))
            {
                Player existingPlayer = GetPlayerByPlayerName(galaxyID, playerName);

                if (existingPlayer != null && existingPlayer.playerID != player.playerID)
                {
                    return ProtocolCodes.NAME_ALREADY_EXISTS;
                }

                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " changes player name to " + playerName + ".");

                String oldName = player.playerName;
                String newName = playerName;

                player.playerName = playerName;
                player.UpdateConsistencyCheck();
                Player.SavePlayer(player);

                db.ExecuteStoredProcedure("PlayerChangedNames", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                    { "@OldName", oldName },
                    { "@NewName", newName },
                });
                
                foreach (Sector sector in gc.sectors.Values)
                {
                    // these items below are stored in the cache, so we do our best to keep them in sync
                    // only the "SIs" have the data stored with them in the database (handled in the PlayerChangedNames proc above)

                    foreach (SectorItem si in sector.sectorItems)
                    {
                        if (si.owningPlayerID == player.playerID)
                        {
                            si.owningPlayerName = playerName;
                        }
                    }

                    foreach (Planet planet in sector.planets)
                    {
                        if (planet.owningPlayerID == player.playerID)
                        {
                            planet.owningPlayerName = playerName;
                        }
                    }

                    if (sector.hasPort)
                    {
                        if (sector.port.owningPlayerID == player.playerID)
                        {
                            sector.port.owningPlayerName = playerName;
                        }
                    }
                }
            }

            return player != null ? ProtocolCodes.SUCCESS : ProtocolCodes.FAILURE;
        }

        public Player GetPlayerFromDatabase(long galaxyID, long userID, long playerID, String playerName)
        {
            const int maximumAttempts = 3;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return LoadPlayerSnapshotFromDatabase(galaxyID, userID, playerID, playerName);
                }
                catch (SqlException ex) when (ex.Number == 1205 && attempt < maximumAttempts)
                {
                    Thread.Sleep(50 * attempt);
                }
            }
        }

        public Player ReloadPlayerForMutation(long galaxyID, long userID, long playerID = 0)
        {
            Player player = GetPlayerFromDatabase(galaxyID, userID, playerID, "");
            GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyID);
            if (cache == null)
            {
                return player;
            }

            Player previousPlayer;
            long previousPlayerID = 0;
            if (cache.playersByUserID.TryGetValue(userID, out previousPlayer))
            {
                previousPlayerID = previousPlayer.playerID;
            }
            else
            {
                cache.userIDPlayerIDMap.TryGetValue(userID, out previousPlayerID);
            }

            // A few system accounts own several NPC Player rows. Never replace one cached
            // character with a different row just because both rows share the same UserID.
            if (playerID > 0 && previousPlayerID > 0 && previousPlayerID != playerID)
            {
                return player;
            }

            if (player == null)
            {
                cache.playersByUserID.TryRemove(userID, out previousPlayer);
                long mappedPlayerID;
                if (cache.userIDPlayerIDMap.TryRemove(userID, out mappedPlayerID) && mappedPlayerID > 0)
                {
                    previousPlayerID = mappedPlayerID;
                }
                if (previousPlayerID > 0)
                {
                    long mappedUserID;
                    if (cache.playerIDUserIDMap.TryGetValue(previousPlayerID, out mappedUserID) && mappedUserID == userID)
                    {
                        cache.playerIDUserIDMap.TryRemove(previousPlayerID, out mappedUserID);
                    }
                }

                return null;
            }

            if (previousPlayerID > 0 && previousPlayerID != player.playerID)
            {
                long mappedUserID;
                if (cache.playerIDUserIDMap.TryGetValue(previousPlayerID, out mappedUserID) && mappedUserID == userID)
                {
                    cache.playerIDUserIDMap.TryRemove(previousPlayerID, out mappedUserID);
                }
            }

            cache.playersByUserID[userID] = player;
            cache.userIDPlayerIDMap[userID] = player.playerID;
            cache.playerIDUserIDMap[player.playerID] = userID;
            cache.lastPlayerAccess[player.playerID] = DateTime.Now;
            return player;
        }

        private Player LoadPlayerSnapshotFromDatabase(long galaxyID, long userID, long playerID, String playerName)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetPlayer", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                     { "@UserID", userID },
                     { "@PlayerID", playerID },
                     { "@PlayerName", playerName },
                    });

            if (dt.Rows.Count > 0)
            {
                Player player = Player.LoadPlayer(dt.Rows[0]);

                galaxyManager.shipOps.LoadPlayerShips(galaxyID, player);

                if (player.corporationID > 0)
                {
                    Corporation c = galaxyManager.corpOps.GetCorporationFromDatabase(galaxyID, player.corporationID, "");

                    if (c != null)
                    {
                        player.corporation = c;
                    }
                }

                return player;
            }
            else
            {
                return null;
            }
        }

        public Player GetPlayerFromPlayerID(long galaxyID, long playerID)
        {
            if (galaxyID == 0 || playerID == 0)
            {
                return null;
            }

            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            long cachedUserID;
            Player cachedPlayer;
            if (galaxyCache.playerIDUserIDMap.TryGetValue(playerID, out cachedUserID)
                && galaxyCache.playersByUserID.TryGetValue(cachedUserID, out cachedPlayer))
            {
                //galaxyCache.lastPlayerAccess[playerID] = DateTime.Now;
                Player player = cachedPlayer;

                // because an NPC user can be responsible for multiple players, we have to verify that the player in cache for that user is the actual player
                // for regular players, it will be. but for the NPC user, it likely won't
                if (player.playerID != playerID)
                {
                    player = GetPlayerFromDatabase(galaxyID, 0, playerID, "");

                    if (player != null)
                    {
                        //galaxyCache.lastPlayerAccess[playerID] = DateTime.Now;
                        galaxyCache.playersByUserID[player.userID] = player;
                        galaxyCache.playerIDUserIDMap[player.playerID] = player.userID;
                        galaxyCache.userIDPlayerIDMap[player.userID] = player.playerID;

                        return player;
                    }
                    else
                    {
                        return null;
                    }
                }

                return player;
            }
            else
            {
                Player player = GetPlayerFromDatabase(galaxyID, 0, playerID, "");

                if (player != null)
                {
                    //galaxyCache.lastPlayerAccess[playerID] = DateTime.Now;
                    galaxyCache.playersByUserID[player.userID] = player;
                    galaxyCache.playerIDUserIDMap[player.playerID] = player.userID;
                    galaxyCache.userIDPlayerIDMap[player.userID] = player.playerID;

                    return player;
                }
                else
                {
                    return null;
                }
            }
        }

        public Player GetPlayerFromUser(long galaxyID, SectorumUser user, bool clearPlayerArrivalMessage = false)
        {
            if (galaxyID == 0 || user == null)
            {
                return null;
            }

            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (galaxyCache == null)
            {
                return null;
            }

            ConcurrentDictionary<long, Player> players = galaxyCache.playersByUserID;

            Player cachedPlayer;
            if (players.TryGetValue(user.userID, out cachedPlayer))
            {
                Player player = cachedPlayer;

                galaxyCache.lastPlayerAccess[player.playerID] = DateTime.Now;

                if (clearPlayerArrivalMessage && player.playerArrivalMessage != "")
                {
                    Player.ClearPlayerArrivalMessage(player);
                }

                return player;
            }
            else
            {
                Player player = GetPlayerFromDatabase(galaxyID, user.userID, 0, "");

                if (player != null)
                {
                    galaxyCache.lastPlayerAccess[player.playerID] = DateTime.Now;
                    galaxyCache.playersByUserID[player.userID] = player;
                    galaxyCache.playerIDUserIDMap[player.playerID] = player.userID;
                    galaxyCache.userIDPlayerIDMap[player.userID] = player.playerID;

                    if (clearPlayerArrivalMessage && player.playerArrivalMessage != "")
                    {
                        Player.ClearPlayerArrivalMessage(player);
                    }

                    return player;
                }
                else
                {
                    return null;
                }
            }
        }

        public Player GetPlayerByPlayerName(long galaxyID, String playerName)
        {
            if (galaxyID == 0 || playerName == null)
            {
                return null;
            }

            playerName = playerName.Trim();

            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            ConcurrentDictionary<long, Player> players = galaxyCache.playersByUserID;

            foreach (Player p in players.Values)
            {
                if (String.Equals(p.playerName, playerName, StringComparison.OrdinalIgnoreCase))
                {
                    //galaxyCache.lastPlayerAccess[p.playerID] = DateTime.Now;
                    return p;
                }
            }

            Player player = GetPlayerFromDatabase(galaxyID, 0, 0, playerName);

            if (player != null)
            {
                //galaxyCache.lastPlayerAccess[player.playerID] = DateTime.Now;
                galaxyCache.playersByUserID[player.userID] = player;
                galaxyCache.playerIDUserIDMap[player.playerID] = player.userID;
                galaxyCache.userIDPlayerIDMap[player.userID] = player.playerID;

                return player;
            }
            else
            {
                return null;
            }
        }

        public String AddEventToPlayer(long galaxyID, String evt, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                if (player.eventsSeen.Length > 0)
                {
                    player.eventsSeen += ",";
                }

                player.eventsSeen += evt;

                Player.SavePlayer(player);

                return ProtocolCodes.SUCCESS;
            }
            else
            {
                return ProtocolCodes.FAILURE;
            }
        }

        public String ReRegisterName(long galaxyID, long shipID, String newName, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);

            if (player != null && !newName.IsNullOrWhiteSpace())
            {
                Ship ship = player.ships[shipID];

                if (ship != null)
                {
                    Player existingPlayer = GetPlayerByPlayerName(galaxyID, newName);

                    if ((newName == "Dark Helmet" && user.loginID != "chuck") ||  (newName == "GxM42" && user.loginID != "mike"))
                    {
                        return ProtocolCodes.NAME_ALREADY_EXISTS;
                    }

                    if (existingPlayer != null)
                    {
                        return ProtocolCodes.NAME_ALREADY_EXISTS;
                    }
                    else
                    {
                        int price = galaxy.GetIntProperty("itemReregisterName");

                        if (!player.freeNameChangeUsed)
                        {
                            price = 0;
                        }

                        if (ship.credits < price)
                        {
                            return ProtocolCodes.NOT_ENOUGH_CREDITS;
                        }

                        String oldName = player.playerName;
                        player.playerName = newName;
                        player.freeNameChangeUsed = true;
                        ship.credits -= price;
                        Ship.SaveShip(ship);
                        Player.SavePlayer(player);
                        
                        // update fields in memory that have the old name (currently only sector items and bounties store player names)
                        foreach (Sector s in gc.sectors.Values) 
                        {
                            for (int i = 0; s.sectorItems != null && i < s.sectorItems.Count; i++)
                            {
                                SectorItem si = s.sectorItems[i];

                                if (si.owningPlayerName == oldName)
                                {
                                    si.owningPlayerName = newName;
                                    SectorItem.SaveSectorItem(si);
                                }
                            }
                        }

                        db.ExecuteStoredProcedure("PlayerChangedNames", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },                      
                         { "@PlayerID", player.playerID },
                         { "@OldName", oldName },
                         { "@NewName", newName },
                        });

                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, oldName + " changes player name to " + newName + ".");

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public Player CreateNeutralPlayer(long galaxyID)
        {
            Guid guid = Guid.NewGuid();
            String guidStr = guid.ToString().Replace("-", "");

            // create new user
            SectorumUser newUser = new SectorumUser();
            newUser.loginID = "TESTUSER_" + guidStr.Substring(0, 10);
            newUser.password = PasswordHasher.Hash(Guid.NewGuid().ToString("N"));
            newUser.seed = newUser.loginID;

            SectorumUser.SaveUser(newUser);

            // create new player
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@PlayerID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = 0,
            };

            DataTable dt = db.ExecuteStoredProcedure("JoinGalaxy", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },
                        { "@UserID", newUser.userID },
                        { "@StartPlayerName", newUser.loginID },
                        { "@StartShipName", NameUtil.GetShipName() },
                        { "@CreateShip", true },
                        { "@OverrideUserRestriction", true },
            }, new List<SqlParameter>() {
                    sp1
                });

            // neutral players don't contribute to the count
            //galaxyManager.GetGalaxyCache(galaxyID).totalPlayers++;

            long playerID = (long)sp1.Value;

            Player player = GetPlayerFromDatabase(galaxyID, newUser.userID, playerID, "");

            return player;
        }

        public List<Player> GetPlayerList(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);

            List<Player> players = new List<Player>();

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetPlayer", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                     { "@UserID", 0 },
                     { "@PlayerID", 0 },
                     { "@PlayerName", "" },
                    });

                foreach (DataRow row in dt.Rows)
                {
                    Player p = Player.LoadPlayer(row);

                    // This directory is used for player-to-player features such as
                    // mail and radio. NPC, alien, and cross-galaxy records must not
                    // be exposed as selectable commanders.
                    if (p.userID == 0 || p.galaxyID != galaxyID || p.npc || p.isAlien) continue;

                    // this function is only used for "lists"; we don't want any privileged data in it
                    p.CleanHiddenData();

                    players.Add(p);
                }
            }

            return players;
        }

        public String GetVisitedSectorData(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (player != null)
            {
                String vsdStr = "";

                bool loadEntireMap = false; // this is for DEBUG purposes only

                if (loadEntireMap)
                {
                    
                    for (int sn = 1; sn <= 100000; sn++)
                    {
                        Sector s = app.galaxyManager.sectorOps.GetSector(galaxyID, sn);

                        if (s == null)
                        {
                            continue;
                        }

                        VisitedSectorData vsd = s.CreateVisitedSectorData(player);
                        player.AddOrReplaceVisitedSectorData(vsd);

                        if (sn > 1)
                        {
                            vsdStr += "|";
                        }

                        vsdStr += vsd.ToString();
                    }                    
                }
                else
                {                    
                    DataTable dt = db.ExecuteStoredProcedure("GetVisitedSectorData", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },                     
                         { "@PlayerID", player.playerID },
                        });

                    Dictionary<int, String> visitedSectorDataBySector = new Dictionary<int, String>();
                    foreach (DataRow row in dt.Rows)
                    {
                        int sectorNumber = (int)row["SectorNumber"];
                        visitedSectorDataBySector[sectorNumber] = (string)row["VisitedSectorData"];
                    }

                    DataTable portSectorsDt = db.ExecuteSQL($@"SELECT s.SectorNumber, s.Col, s.Row, p.PortType, p.PortClassification
FROM dbo.Sector s
INNER JOIN dbo.Port p ON p.GalaxyID = s.GalaxyID AND p.SectorNumber = s.SectorNumber
WHERE s.GalaxyID = {galaxyID}");
                    foreach (DataRow row in portSectorsDt.Rows)
                    {
                        int sectorNumber = (int)row["SectorNumber"];
                        int portType = (int)row["PortType"];
                        String portClassification = ((string)row["PortClassification"]).Trim();
                        bool isPromotedSpecialPort = portType == Constants.PORT_TYPE_REPO_DEPOT
                            || portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE
                            || portType == Constants.PORT_TYPE_VOID_MARKET
                            || (portType == Constants.PORT_TYPE_CLASS_0 && sectorNumber != 1);
                        bool alreadyVisited = visitedSectorDataBySector.ContainsKey(sectorNumber);

                        if (!alreadyVisited && !isPromotedSpecialPort)
                        {
                            continue;
                        }

                        VisitedSectorData tempVsd = new VisitedSectorData(galaxyID, player.playerID, sectorNumber);
                        if (alreadyVisited)
                        {
                            tempVsd.importString(visitedSectorDataBySector[sectorNumber]);
                        }
                        else
                        {
                            tempVsd.sectorCoord = new System.Drawing.Point((int)row["Col"], (int)row["Row"]);
                            tempVsd.planets = "_";
                            tempVsd.territoryID = 0;
                            tempVsd.wormhole = 0;
                        }

                        int portDisposition = alreadyVisited && tempVsd.portDisposition != 9 ? tempVsd.portDisposition : 9;
                        tempVsd.portTypeAndDisposition = portType.ToString() + portDisposition.ToString();
                        tempVsd.portType = portType;
                        tempVsd.portDisposition = portDisposition;
                        tempVsd.portClassification = portClassification;

                        visitedSectorDataBySector[sectorNumber] = tempVsd.ToString();
                    }

                    foreach (String visitedSectorData in visitedSectorDataBySector.Values)
                    {
                        if (vsdStr.Length > 0)
                        {
                            vsdStr += "|";
                        }

                        vsdStr += visitedSectorData;
                    }
                }

                return vsdStr;
            }

            return ProtocolCodes.FAILURE;
        }

        public VisitedSectorData DoSectorVisitedDataUpdate(Galaxy galaxy, Player player, Sector sector)
        {
            VisitedSectorData vsd = sector.CreateVisitedSectorData(player);
            player.AddOrReplaceVisitedSectorData(vsd);
            player.SaveVisitedSectorData(vsd);
            galaxyManager.galaxyDirectorService?.RecordDiscoveryInteraction(galaxy.galaxyID, player.playerID, sector.sectorNumber, "Visited");

            return vsd;
        }

        public List<VisitedSectorData> GetVisitedSectorDataList(long galaxyID, Player player)
        {
            List<VisitedSectorData> vsds = new List<VisitedSectorData>();
            Dictionary<int, VisitedSectorData> vsdDictionary = new Dictionary<int, VisitedSectorData>();

            DataTable dt = db.ExecuteStoredProcedure("GetVisitedSectorData", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },
                         { "@PlayerID", player.playerID },
                        });            

            foreach (DataRow row in dt.Rows)
            {
                int sectorNumber = (int)row["SectorNumber"];                

                String vsdStr = (string)row["VisitedSectorData"];

                VisitedSectorData vsd = new VisitedSectorData(galaxyID, player.playerID, sectorNumber);
                vsd.importString(vsdStr);

                vsds.Add(vsd);
                vsdDictionary[sectorNumber] = vsd;
            }

            player.visitedSectorData = vsdDictionary;
            player.visitedSectorDataLoaded = true;

            return vsds;
        }

        public Dictionary<int, VisitedSectorData> GetVisitedSectorDataDictionary(long galaxyID, Player player)
        {
            Dictionary<int, VisitedSectorData> vsds = new Dictionary<int, VisitedSectorData>();

            DataTable dt = db.ExecuteStoredProcedure("GetVisitedSectorData", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },
                         { "@PlayerID", player.playerID },
                        });

            foreach (DataRow row in dt.Rows)
            {
                int sectorNumber = (int)row["SectorNumber"];

                String vsdStr = (string)row["VisitedSectorData"];

                VisitedSectorData vsd = new VisitedSectorData(galaxyID, player.playerID, sectorNumber);
                vsd.importString(vsdStr);

                vsds[sectorNumber] = vsd;
            }

            player.visitedSectorData = vsds;
            player.visitedSectorDataLoaded = true;

            return vsds;
        }

        public String GetUpdatedExperienceAndAlignment(long galaxyID, SectorumUser user) 
        {
            Player player = GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                return player.experience + "|" + player.alignment + "|" + player.turnsLeft;
            }

            return ProtocolCodes.FAILURE;
        }

        public String DoesPlayerHaveActiveUnclaimedBounties(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);

            List<Bounty> bounties = galaxyManager.portOps.GetActiveBountiesList(galaxyID, false, false);

            foreach (Bounty b in bounties)
            {
                if (b.completed && b.rewardReservedForPlayerID == player.playerID)
                {
                    return ProtocolCodes.SUCCESS;
                }
            }


            return ProtocolCodes.FAILURE;
        }

        public String ClearPlayerArrivalMessage(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                player.playerArrivalMessage = "";
                Player.ClearPlayerArrivalMessage(player);
            }

            return ProtocolCodes.FAILURE;
        }

        public String StartCasinoGame(long galaxyID, String game, long wager, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            lock (player)
            {
                if (player.activeCasinoGame != "")
                {
                    return ProtocolCodes.FAILURE;
                }

                Ship ship = player.CurrentShip;
                if (ship == null)
                {
                    return ProtocolCodes.FAILURE;
                }

                Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

                if (sector != null && sector.hasPort && ship.currentPortID == sector.portID)
                {
                    CasinoGame casinoGame = CasinoGameFactory.GetCasinoGame(game);

                    if (casinoGame != null)
                    {
                        if (!casinoGame.AllowsNewGameStart)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (ship.credits >= wager && wager >= casinoGame.MinimumWager && wager <= casinoGame.MaximumWager)
                        {
                            string startData = casinoGame.GetStartGameData(wager);
                            DateTime now = DateTime.Now;
                            long committedCredits = ship.credits;

                            try
                            {
                                DatabaseHelper database = new DatabaseHelper();
                                using (SqlConnection connection = database.GetDatabaseConnection())
                                {
                                    connection.Open();
                                    using (SqlTransaction transaction = connection.BeginTransaction())
                                    {
                                        if (casinoGame.DeductInitialWager)
                                        {
                                            using (SqlCommand cmd = new SqlCommand("UPDATE Ship SET Credits = Credits - @Wager OUTPUT INSERTED.Credits WHERE ShipID = @ShipID AND Credits >= @Wager", connection, transaction))
                                            {
                                                cmd.Parameters.AddWithValue("@Wager", wager);
                                                cmd.Parameters.AddWithValue("@ShipID", ship.shipID);
                                                object result = cmd.ExecuteScalar();
                                                if (result == null) throw new Exception("Insufficient credits or concurrent mutation");
                                                committedCredits = Convert.ToInt64(result);
                                            }
                                        }

                                        using (SqlCommand cmd = new SqlCommand("UPDATE Player SET Experience = Experience + 1, ActiveCasinoGame = @Game, CasinoGameStarted = @Now, CasinoGameData = @Data WHERE PlayerID = @PlayerID AND (ActiveCasinoGame = '' OR ActiveCasinoGame IS NULL)", connection, transaction))
                                        {
                                            cmd.Parameters.AddWithValue("@Game", game);
                                            cmd.Parameters.AddWithValue("@Now", now);
                                            cmd.Parameters.AddWithValue("@Data", startData);
                                            cmd.Parameters.AddWithValue("@PlayerID", player.playerID);
                                            int rows = cmd.ExecuteNonQuery();
                                            if (rows != 1) throw new Exception("Player already in an active game");
                                        }

                                        transaction.Commit();
                                    }
                                }
                            }
                            catch
                            {
                                return ProtocolCodes.FAILURE;
                            }

                            // Synchronization after commit success
                            if (casinoGame.DeductInitialWager)
                            {
                                ship.credits = committedCredits;
                            }
                            player.experience += 1;
                            player.activeCasinoGame = game;
                            player.casinoGameStarted = now;
                            player.casinoGameData = startData;

                            return casinoGame.GetClientVisibleState(player.casinoGameData);
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SaveCasinoGameData(long galaxyID, String game, String data, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            Ship ship = player.CurrentShip;
            if (ship == null)
            {
                return ProtocolCodes.FAILURE;
            }

            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

            if (sector != null && sector.hasPort && ship.currentPortID == sector.portID)
            {
                if (player.activeCasinoGame == game)
                {
                    CasinoGame casinoGame = CasinoGameFactory.GetCasinoGame(game);
                    if (casinoGame == null || !casinoGame.AllowsClientGameDataSave)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    player.casinoGameData = data;
                    Player.SavePlayer(player);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String PlayerEndsCasinoGame(long galaxyID, long shipID, String game, long creditsWon, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            Ship ship = player.CurrentShip;
            if (ship == null || ship.shipID != shipID)
            {
                return ProtocolCodes.FAILURE;
            }

            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

            if (sector != null && sector.hasPort && ship.currentPortID == sector.portID)
            {
                // The cached Player instance is shared by concurrent requests.
                // Serializing settlement makes the active-game clear a one-shot claim.
                lock (player)
                {
                    if (player.activeCasinoGame == game)
                    {
                        CasinoGame casinoGame = CasinoGameFactory.GetCasinoGame(game);

                        if (casinoGame != null)
                        {
                            // Universal non-negative payout contract: creditsWon must be >= 0
                            if (creditsWon < 0 || !casinoGame.IsValidSettlement(player.casinoGameData, creditsWon))
                            {
                                return ProtocolCodes.FAILURE;
                            }

                            // Use GetEffectiveWager for accurate galaxy log accounting.
                            // For normal games this is the initial wager. For Zetrona it is the sum of segment bets.
                            long effectiveWager = casinoGame.GetEffectiveWager(player.casinoGameData);

                            if (creditsWon > 0)
                            {
                                ship.credits += creditsWon;
                                Ship.SaveShip(ship);

                                player.experience += 4;

                                long netWin = creditsWon - effectiveWager;
                                if (creditsWon == effectiveWager)
                                {
                                    // Tie/refund — only BFS has true ties
                                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " ties a game of " + casinoGame.GameName + "! The house wins all ties...");
                                }
                                else
                                {
                                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " wins $" + netWin.ToString("N0") + " at " + casinoGame.GameName + "!");
                                }
                            }
                            else
                            {
                                // Loss (creditsWon == 0)
                                if (effectiveWager > 0)
                                {
                                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " loses $" + effectiveWager.ToString("N0") + " at " + casinoGame.GameName + "!");
                                }
                            }

                            player.activeCasinoGame = "";
                            player.casinoGameStarted = new DateTime(2000, 1, 1);
                            player.casinoGameData = "";
                            Player.SavePlayer(player);

                            return ProtocolCodes.SUCCESS;
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public List<Planet> GetPlayerPlanets(long galaxyID, SectorumUser user)
        {
            List<Planet> planets = new List<Planet>();

            Player player = GetPlayerFromUser(galaxyID, user);
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            DataTable dt = db.ExecuteStoredProcedure("GetPlanets", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },
                         { "@PlayerID", player.playerID },
                         { "@SectorNumber", 0 },
                        });

            foreach (DataRow row in dt.Rows)
            {
                Planet p = Planet.LoadPlanet(row);
                p.planetClass = galaxyCache.planetClasses[p.planetClassKey];
                p.planetClass = galaxyCache.planetClasses[p.planetClassKey];
                planets.Add(p);
            }

            return planets;
        }

        public List<Port> GetPortsOwnedByPlayer(long galaxyID, SectorumUser user)
        {
            List<Port> ports = new List<Port>();

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetPortsOwnedByPlayer", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@OwnerPlayerID", player.playerID },
                });

                foreach (DataRow row in dt.Rows)
                {
                    Port port = Port.LoadPort(row);
                    ports.Add(port);
                }
            }

            return ports;
        }

        public String GetPlayerFightersAndMines(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                List<SectorItem> sectorItems = new List<SectorItem>();

                DataTable dt = db.ExecuteStoredProcedure("GetSectorItemsForSector", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@OwningPlayerID", player.playerID },
                { "@OwningCorporationID", 0 },
                { "@SectorNumber", 0 },
                { "@IgnoreDamagedItems", 0 },
                });

                foreach (DataRow row in dt.Rows)
                {
                    sectorItems.Add(SectorItem.LoadSectorItem(row));
                }

                return JsonConvert.SerializeObject(sectorItems);
            }

            return ProtocolCodes.FAILURE;
        }

        public void UpdatePlayerAchievements(long galaxyID, Player player)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@PlayerAchievements",
                SqlDbType = SqlDbType.NVarChar,
                Direction = ParameterDirection.InputOutput,
                Value = "",
            };

            if (player != null)
            {
                db.ExecuteStoredProcedure("UpdatePlayerAchievements", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                }, new List<SqlParameter>() {
                        sp1
                    });

                player.achievements = (String)sp1.Value;
            }
            else
            {
                db.ExecuteStoredProcedure("UpdatePlayerAchievements", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", 0 },
                }, new List<SqlParameter>() {
                        sp1
                    });
            }
        }

        public String RevivePlayer(long galaxyID, long playerIDOverride, String playerNameOverride, SectorumUser user)
        {
            if (user == null || !user.isAdmin || (user.loginID != "mike" && user.loginID != "chuck"))
            {
                return ProtocolCodes.FAILURE;
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (playerIDOverride > 0)
            {
                player = GetPlayerFromPlayerID(galaxyID, playerIDOverride);
            }
            else if (playerNameOverride != "" && playerNameOverride != "EMPTY")
            {
                player = GetPlayerByPlayerName(galaxyID, playerNameOverride);
            }

            if (player != null)
            {
                long targetUserID = player.userID;
                long targetPlayerID = player.playerID;
                using (PlayerMutationScope scope = new PlayerMutationScope(galaxyID, targetUserID, targetPlayerID, timeoutMs: 5000, db: db))
                {
                    if (!scope.IsAcquired)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    // The target may have changed while this admin command waited for its
                    // player lock. Reload before SavePlayer so the full-row save is current.
                    player = GetPlayerFromDatabase(galaxyID, targetUserID, targetPlayerID, "");
                    if (player == null)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    player.dead = false;
                    Player.SavePlayer(player);
                    galaxyManager.AddSystemLogEntry(galaxyID, player.playerID, player.playerName + " rezzed themselves!");

                    GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyID);
                    Player cachedPlayer;
                    if (cache != null
                        && cache.playersByUserID.TryGetValue(targetUserID, out cachedPlayer)
                        && cachedPlayer.playerID == targetPlayerID)
                    {
                        cache.playersByUserID[targetUserID] = player;
                    }
                }

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String RedeemUnionVoucher(long galaxyID, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            if (galaxy == null || galaxy.GetIntProperty("experimentalFeatures", 0) != 1)
            {
                return ProtocolCodes.FAILURE;
            }

            Player player = GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.SESSION_EXPIRED;
            }

            EconomicRequestClaim existingRequest = EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "REDEEM_UNION_VOUCHER", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }

            string replayResponse = null;
            Player committedPlayer = null;
            Ship committedShip = null;
            string successMessage = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                Ship ship = lockedPlayer == null ? null : LoadLockedShip(connection, transaction, galaxyID, lockedPlayer.currentShipID);
                if (lockedPlayer == null || ship == null || ship.owningPlayerID != lockedPlayer.playerID)
                {
                    return "NOSHIP";
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, lockedPlayer.playerID, "REDEEM_UNION_VOUCHER", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                Inventory voucher = ship.GetInventory("itemUnionVoucher", false);
                if (voucher == null || voucher.count <= 0)
                {
                    return "NOVOUCHER";
                }
                if (lockedPlayer.createdDate.Date == DateTime.UtcNow.Date)
                {
                    return "TOOSOON";
                }

                voucher.count--;
                if (voucher.count == 0)
                {
                    Inventory.DeleteInventory(voucher.inventoryID, connection, transaction);
                    ship.RemoveInventory(voucher.inventoryID);
                }
                else
                {
                    Inventory.SaveInventory(voucher, connection, transaction);
                }

                lockedPlayer.turnsLeft = Math.Min(
                    galaxy.GetIntProperty("maxTurnBank"),
                    checked(lockedPlayer.turnsLeft + 500));
                ship.credits = checked(ship.credits + 25000L);

                Random random = app.GetRandom();
                string crewRole = Constants.CREW_ROLES_LIST[random.Next(Constants.CREW_ROLES_LIST.Count)];
                var crewMembers = Constants.GetCrewMembersByRole(crewRole);
                var member = crewMembers[random.Next(crewMembers.Count)];
                string itemDetails = member.Name + "|" + member.Description + "|" + member.Race;
                Inventory crew = Inventory.CreateInventory(crewRole, galaxyID, ship.shipID, 0, 0, lockedPlayer.playerID, itemDetails, false);
                crew.count = 1;
                Inventory.SaveInventory(crew, connection, transaction);
                ship.inventory.Add(crew);

                Player.SavePlayer(lockedPlayer, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                committedPlayer = lockedPlayer;
                committedShip = ship;
                successMessage = $"Shift Completed Bonus claimed! You have received 500 turns, 25,000 credits, and hired {member.Name} ({StringUtil.FormatVariableNameForDisplay(crewRole).Replace("Crew ", "")}) as your new crew member!";
                localResponse = "SUCCESS_" + successMessage;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && committedPlayer != null && committedShip != null)
            {
                player.turnsLeft = committedPlayer.turnsLeft;
                player.ships[committedShip.shipID] = committedShip;
                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, true, successMessage, showAtLogin: true);
            }
            return replayResponse ?? response;
        }

        public String GetHoloPrediction(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            if (galaxy == null || galaxy.GetIntProperty("experimentalFeatures", 0) != 1)
            {
                return ProtocolCodes.FAILURE;
            }

            int dailyIntervals = galaxy.GetIntProperty("exturnsPerDay");
            double exturnPct = dailyIntervals == 1 ? 1.0 : dailyIntervals == 2 ? .5 : .25;

            // 1. Simulate trade route earnings
            long totalTradeEarnings = 0;
            DataTable tradeRouteDt = db.ExecuteStoredProcedure("GetShipsWithTradeRoutes", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID },
            });
            int activeTradeRoutesCount = 0;
            foreach (DataRow row in tradeRouteDt.Rows)
            {
                Ship ship = Ship.LoadShip(row);
                if (ship.tradeRoutePath != "" && ship.Location.IsInCore && ship.currentSectorNumber == ship.tradeRoutePathList.First())
                {
                    galaxyManager.shipOps.LoadInventoryForShip(ship);
                    long netEarnings = ship.SimulateTradeRoute(player, galaxy);
                    totalTradeEarnings += netEarnings;
                    activeTradeRoutesCount++;
                }
            }

            // 2. Simulate colony route deliveries
            int totalColonistsDelivered = 0;
            DataTable colonyRouteDt = db.ExecuteStoredProcedure("GetShipsWithColonyRoutes", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID },
            });
            int activeColonyRoutesCount = 0;
            foreach (DataRow row in colonyRouteDt.Rows)
            {
                Ship ship = Ship.LoadShip(row);
                if (ship.colonyRoutePath != "" && ship.Location.IsInCore && ship.currentSectorNumber == ship.colonyRoutePathList.First())
                {
                    galaxyManager.shipOps.LoadInventoryForShip(ship);
                    int colonists = ship.SimulateColonyRoute(player, galaxy);
                    totalColonistsDelivered += colonists;
                    activeColonyRoutesCount++;
                }
            }

            // 3. Simulate planet fighter production
            int totalFightersBuilt = 0;
            List<Planet> planets = GetPlayerPlanets(galaxyID, user);
            int activeCitadelsCount = 0;
            foreach (Planet planet in planets)
            {
                if (planet.citadelLevel >= 2)
                {
                    int fighters = planet.SimulateFighterProduction(galaxy, exturnPct);
                    totalFightersBuilt += fighters;
                    activeCitadelsCount++;
                }
            }

            // Construct the message dynamically
            List<string> predictions = new List<string>();
            if (activeTradeRoutesCount > 0)
            {
                predictions.Add($"your active Trade Route{(activeTradeRoutesCount > 1 ? "s" : "")} will generate {totalTradeEarnings:N0} credits");
            }
            if (activeColonyRoutesCount > 0)
            {
                predictions.Add($"your colony ship{(activeColonyRoutesCount > 1 ? "s" : "")} will deliver {totalColonistsDelivered:N0} colonists");
            }
            if (activeCitadelsCount > 0)
            {
                predictions.Add($"your outpost{(activeCitadelsCount > 1 ? "s" : "")} will build {totalFightersBuilt:N0} fighters");
            }

            string predictionText = "";
            if (predictions.Count == 1)
            {
                predictionText = "While you are resting, " + predictions[0] + ".";
            }
            else if (predictions.Count == 2)
            {
                predictionText = "While you are resting, " + predictions[0] + " and " + predictions[1] + ".";
            }
            else if (predictions.Count == 3)
            {
                predictionText = "While you are resting, " + predictions[0] + ", " + predictions[1] + ", and " + predictions[2] + ".";
            }
            else
            {
                predictionText = "While you are resting, the galaxy continues to turn! Set up your first Trade Route or colonize a planet to automatically generate credits and build fighters overnight.";
            }

            return predictionText;
        }

        public String GetPlayerKnownObjectives(long galaxyID, SectorumUser user)
        {
            Player player = GetPlayerFromUser(galaxyID, user);
            if (player == null) return ProtocolCodes.FAILURE;

            // 1. Fetch VisitedSectorData to know which sectors the player has visited
            DataTable dtVisited = db.ExecuteStoredProcedure("GetVisitedSectorData", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID }
            });
            HashSet<int> visitedSectors = new HashSet<int>();
            foreach (DataRow row in dtVisited.Rows)
            {
                visitedSectors.Add((int)row["SectorNumber"]);
            }

            // 2. Fetch active PvE contracts for this player to know contract-granted targets
            DataTable dtContracts = db.ExecuteSQL(@"
                SELECT o.TargetID, o.ObjectiveType, s.CurrentSectorNumber AS TargetSectorNumber
                FROM PveContractObjective o
                INNER JOIN PveContract c ON c.ContractID = o.ContractID
                LEFT JOIN Player target ON target.GalaxyID = c.GalaxyID AND target.PlayerID = o.TargetID
                LEFT JOIN Ship s ON s.GalaxyID = target.GalaxyID AND s.ShipID = target.CurrentShipID
                WHERE c.GalaxyID = @GalaxyID AND c.PlayerID = @PlayerID AND c.State = 'Accepted'",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID }
                });

            HashSet<long> contractTargetIDs = new HashSet<long>();
            HashSet<int> contractTargetSectors = new HashSet<int>();
            foreach (DataRow row in dtContracts.Rows)
            {
                if ((string)row["ObjectiveType"] == "ObjectiveCleared" && (long)row["TargetID"] > 0)
                {
                    contractTargetIDs.Add((long)row["TargetID"]);
                }
                if (row["TargetSectorNumber"] != DBNull.Value)
                {
                    contractTargetSectors.Add((int)row["TargetSectorNumber"]);
                }
            }

            // 3. Fetch all PvE objectives in the galaxy
            List<SectorItem> allObjectives = galaxyManager.galaxyOps.GetPveObjectives(galaxyID);

            var knownObjectives = new List<object>();
            foreach (var si in allObjectives)
            {
                bool isVisited = visitedSectors.Contains(si.sectorNumber);
                bool isContractTarget = contractTargetIDs.Contains(si.sectorItemID);

                // Player only knows about this objective if they visited it or it is a contract target
                if (isVisited || isContractTarget)
                {
                    var pveState = si.PveState;
                    knownObjectives.Add(new {
                        sectorItemID = si.sectorItemID,
                        sectorNumber = si.sectorNumber,
                        itemKey = si.itemKey,
                        owningPlayerName = si.owningPlayerName,
                        state = pveState?.state ?? "active",
                        currentHealth = si.itemCount, // itemCount represents current health
                        maximumHealth = pveState?.maximumHealth ?? 1000,
                        isVisited = isVisited,
                        isContractTarget = isContractTarget,
                        respawnEligibleDate = pveState?.respawnEligibleDate
                    });
                }
            }

            // 4. Fetch regional escalation values
            DataTable dtEsc = db.ExecuteSQL(@"
                SELECT s.SectorNumber, s.GalaxyBoxID, ISNULL(e.EscalationValue, 0.0) AS EscalationValue
                FROM Sector s
                LEFT JOIN PveRegionalEscalation e ON e.GalaxyID = s.GalaxyID AND e.GalaxyBoxID = s.GalaxyBoxID
                WHERE s.GalaxyID = @GalaxyID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });

            var sectorEscalation = new Dictionary<int, double>();
            foreach (DataRow row in dtEsc.Rows)
            {
                int secNum = (int)row["SectorNumber"];
                bool isVisited = visitedSectors.Contains(secNum);
                if (isVisited || contractTargetSectors.Contains(secNum))
                {
                    sectorEscalation[secNum] = Convert.ToDouble(row["EscalationValue"]);
                }
            }

            var responsePayload = new {
                objectives = knownObjectives,
                escalation = sectorEscalation
            };

            return JsonConvert.SerializeObject(responsePayload);
        }
    }
}
