using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Sectorum.Models;
using Sectorum.Util;

namespace Sectorum.Services
{
    public class HostilePopulationService : SectorumService
    {
        private readonly GalaxyManager galaxyManager;

        public HostilePopulationService(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public int GetPirateTargetCount(Galaxy galaxy)
        {
            return galaxy.GetPirateTargetCount();
        }

        public int GetRoamingAlienTargetCount(Galaxy galaxy)
        {
            return galaxy.GetRoamingAlienTargetCount();
        }

        public int GetCurrentPirateCount(long galaxyID)
        {
            DataTable dt = db.ExecuteSQL($@"
                SELECT COUNT(s.ShipID) AS ShipCount
                FROM dbo.Ship s
                JOIN dbo.Player p ON s.OwningPlayerID = p.PlayerID AND s.GalaxyID = p.GalaxyID
                WHERE s.GalaxyID = {galaxyID}
                  AND p.NPC = 1
                  AND s.NpcFaction = {(int)Ship.FACTION_PIRATE}
                  AND s.NpcRole = {(int)Ship.ROLE_ROAMING_HOSTILE}
                  AND s.Active = 1
                  AND s.Disabled = 0
                  AND s.Piloted = 1
                  AND s.CurrentSectorNumber > 0");
            if (dt != null && dt.Rows.Count > 0)
            {
                return Convert.ToInt32(dt.Rows[0]["ShipCount"]);
            }
            return 0;
        }

        public Dictionary<string, int> GetCurrentRoamingAlienCounts(long galaxyID)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            DataTable dt = db.ExecuteSQL($@"
                SELECT p.AlienClass, p.PlayerName, COUNT(s.ShipID) AS ShipCount 
                FROM dbo.Ship s 
                JOIN dbo.Player p ON s.OwningPlayerID = p.PlayerID 
                WHERE s.GalaxyID = {galaxyID} 
                  AND s.NpcFaction = {(int)Ship.FACTION_ALIEN} 
                  AND s.NpcRole = {(int)Ship.ROLE_ROAMING_HOSTILE} 
                  AND p.IsAlien = 1
                  AND s.Active = 1 
                  AND s.Disabled = 0 
                  AND s.Piloted = 1
                  AND s.CurrentSectorNumber > 0 
                GROUP BY p.AlienClass, p.PlayerName");

            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    string key = row["AlienClass"] != DBNull.Value ? row["AlienClass"].ToString().Trim().ToLower() : "";
                    if (string.IsNullOrWhiteSpace(key))
                    {
                        // Fallback parsing from PlayerName e.g. "Alien (Eebeeb)" -> "eebeeb"
                        string pName = row["PlayerName"] != DBNull.Value ? row["PlayerName"].ToString().Trim() : "";
                        if (pName.StartsWith("Alien (") && pName.EndsWith(")"))
                        {
                            key = pName.Substring(7, pName.Length - 8).Trim().ToLower();
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        int shipCount = Convert.ToInt32(row["ShipCount"]);
                        if (counts.ContainsKey(key))
                        {
                            counts[key] += shipCount;
                        }
                        else
                        {
                            counts[key] = shipCount;
                        }
                    }
                }
            }
            return counts;
        }

        public Dictionary<string, int> DistributeAlienTargets(int totalTarget, List<AlienClass> eligibleClasses)
        {
            Dictionary<string, int> distribution = new Dictionary<string, int>();
            if (eligibleClasses == null || eligibleClasses.Count == 0 || totalTarget <= 0)
            {
                return distribution;
            }

            // Order classes alphabetically by their class key for a stable distribution
            var orderedClasses = eligibleClasses.OrderBy(c => c.alienClassKey).ToList();
            foreach (var ac in orderedClasses)
            {
                distribution[ac.alienClassKey] = 0;
            }

            if (totalTarget < orderedClasses.Count)
            {
                for (int i = 0; i < totalTarget; i++)
                {
                    distribution[orderedClasses[i].alienClassKey] = 1;
                }
            }
            else
            {
                int baseCount = totalTarget / orderedClasses.Count;
                int remainder = totalTarget % orderedClasses.Count;

                for (int i = 0; i < orderedClasses.Count; i++)
                {
                    distribution[orderedClasses[i].alienClassKey] = baseCount + (i < remainder ? 1 : 0);
                }
            }

            return distribution;
        }

        public Sector FindSpawnSector(Galaxy galaxy, string hostileType, AlienClass alienClass, Random rnd)
        {
            for (int attempt = 0; attempt < 50; attempt++)
            {
                Sector sector = galaxyManager.sectorOps.GetRandomSector(galaxy, 1, false, false, false);
                if (IsHostileNpcSpawnSectorAvailable(galaxy, sector, hostileType, alienClass))
                {
                    return sector;
                }
            }
            return null;
        }

        public bool IsHostileNpcSpawnSectorAvailable(Galaxy galaxy, Sector sector, string hostileType, AlienClass alienClass = null)
        {
            if (sector == null) return false;

            // Playable sector check
            if (sector.sectorNumber <= 0) return false;

            // No Imperial Space in any mode. Imperial space is TerritoryID = 1 or IsImperialSpace.
            if (sector.IsImperialSpace || sector.territoryID == 1) return false;

            // Protected Space uses IsProtectedSpace or Ring = 1.
            // Protected Space blocks newly replenished hostile NPCs only in PvE galaxies (pvpEnabled = 0).
            bool pvpEnabled = galaxy.GetIntProperty("pvpEnabled", 1) == 1;
            if (!pvpEnabled && (sector.IsProtectedSpace || sector.ring == 1)) return false;

            // No safe zone
            if (sector.safeZone) return false;

            // Must not contain player-owned planets
            DataTable dtPlanets = db.ExecuteSQL($"SELECT COUNT(p.PlanetID) AS PlanetCount FROM dbo.Planet p JOIN dbo.Player pl ON p.OwningPlayerID = pl.PlayerID WHERE p.GalaxyID = {galaxy.galaxyID} AND p.SectorNumber = {sector.sectorNumber} AND pl.NPC = 0");
            if (dtPlanets != null && dtPlanets.Rows.Count > 0 && Convert.ToInt32(dtPlanets.Rows[0]["PlanetCount"]) > 0)
            {
                return false;
            }

            // Must not contain player-owned or corporate-owned defense assets
            // (fighters of any mode, sentry mines, tracking mines).
            // Ion cannons are planet-based (citadelLevel >= 3), already excluded by the planet check above.
            DataTable dtDefenses = db.ExecuteSQL($@"
                SELECT COUNT(si.SectorItemID) AS DefenseCount
                FROM dbo.SectorItem si
                WHERE si.GalaxyID = {galaxy.galaxyID}
                  AND si.SectorNumber = {sector.sectorNumber}
                  AND (si.OwningPlayerID > 0 OR si.OwningCorporationID > 0)
                  AND si.ItemKey IN ('fighters', 'itemSentryMine', 'itemTrackingMine')
                  AND si.ItemCount > 0");
            if (dtDefenses != null && dtDefenses.Rows.Count > 0 && Convert.ToInt32(dtDefenses.Rows[0]["DefenseCount"]) > 0)
            {
                return false;
            }

            // Concentration caps: Newly replenished NPCs respect caps:
            // PvP: 5, Standard PvE: 2, Extreme PvE (threat >= 2): 3
            int concentrationCap = 5;
            if (!pvpEnabled)
            {
                int pveThreat = galaxy.GetIntProperty("pveThreatLevel", 1);
                concentrationCap = pveThreat >= 2 ? 3 : 2;
            }

            DataTable dtNPCs = db.ExecuteSQL($@"
                SELECT COUNT(s.ShipID) AS NPCShipCount
                FROM dbo.Ship s
                JOIN dbo.Player p ON s.OwningPlayerID = p.PlayerID AND s.GalaxyID = p.GalaxyID
                WHERE s.GalaxyID = {galaxy.galaxyID}
                  AND s.CurrentSectorNumber = {sector.sectorNumber}
                  AND (p.NPC = 1 OR p.IsAlien = 1)
                  AND s.NpcRole <> {(int)Ship.ROLE_NONE}
                  AND s.NpcFaction <> {(int)Ship.FACTION_NONE}
                  AND s.Active = 1
                  AND s.Disabled = 0
                  AND s.Piloted = 1");
            if (dtNPCs != null && dtNPCs.Rows.Count > 0 && Convert.ToInt32(dtNPCs.Rows[0]["NPCShipCount"]) >= concentrationCap)
            {
                return false;
            }

            // Alien specific rules
            if (hostileType == "alien" && alienClass != null)
            {
                if (alienClass.staysInTerritory)
                {
                    // staysInTerritory races must spawn inside their territory
                    if (sector.territoryID != alienClass.alienClassType) return false;
                }
                else if (alienClass.expandsTerritory)
                {
                    // expandsTerritory races must spawn in their territory or adjacent to their territory (warp connects to their territory)
                    if (sector.territoryID != alienClass.alienClassType)
                    {
                        string warpsSql = $@"
                            SELECT COUNT(*) AS AdjacentCount 
                            FROM dbo.Warp sw 
                            JOIN dbo.Sector dest ON sw.SectorNumberTo = dest.SectorNumber AND sw.GalaxyID = dest.GalaxyID 
                            WHERE sw.GalaxyID = {galaxy.galaxyID} 
                              AND sw.SectorNumberFrom = {sector.sectorNumber} 
                              AND dest.TerritoryID = {alienClass.alienClassType}";
                        DataTable dtAdjacent = db.ExecuteSQL(warpsSql);
                        if (dtAdjacent == null || dtAdjacent.Rows.Count == 0 || Convert.ToInt32(dtAdjacent.Rows[0]["AdjacentCount"]) == 0)
                        {
                            return false;
                        }
                    }
                }
                else if (alienClass.wandersMap)
                {
                    // wandersMap races may spawn in eligible wild space (territory = 0 or different territory > 1, but generally wild space territoryID = 0 is preferred or allowed)
                    // We check if it is not inside a static homeworld territory of a different class if staysInTerritory is true for that other class.
                    // But generally, wandersMap allows anywhere except imperial space and safe zones.
                }
            }

            return true;
        }

        public bool SpawnPirate(Galaxy galaxy, Sector sector, Random rnd, int npcRole)
        {
            var cache = galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            int pveThreatLevel = galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);

            List<string> pirateShipClasses = new List<string> { "nebulasprinter", "galacticmarauder", "huntsman", "wayfarer" };
            if (pveThreatLevel == 1)
            {
                pirateShipClasses.AddRange(new List<string> { "nebulasprinter", "nebulasprinter", "huntsman" });
            }
            else if (pveThreatLevel >= 2)
            {
                pirateShipClasses.AddRange(new List<string> { "nebulasprinter", "nebulasprinter", "nebulasprinter", "huntsman", "huntsman", "galacticmarauder" });
            }
            pirateShipClasses = pirateShipClasses.Where(key => cache.shipClasses.ContainsKey(key)).ToList();
            if (pirateShipClasses.Count == 0) pirateShipClasses.Add("galacticmarauder");

            string shipClassKey = pirateShipClasses[rnd.Next(pirateShipClasses.Count)];
            string shipName = Constants.ALIEN_PIRATE_SHIP_NAMES[rnd.Next(Constants.ALIEN_PIRATE_SHIP_NAMES.Count)];

            // Each roaming pirate ship needs its own player identity. Reusing an existing
            // pirate player changes CurrentShipID and leaves that player's prior combat ship
            // active but unmanaged.
            string pname = null;
            for (int attempt = 0; attempt < 100 && pname == null; attempt++)
            {
                string firstName = Constants.ALIEN_PIRATE_NAMES[rnd.Next(Constants.ALIEN_PIRATE_NAMES.Count)];
                string candidate = firstName;
                if (attempt > 0)
                {
                    string secondName = Constants.ALIEN_PIRATE_NAMES[rnd.Next(Constants.ALIEN_PIRATE_NAMES.Count)];
                    string[] firstParts = firstName.Split(' ');
                    string[] secondParts = secondName.Split(' ');
                    candidate = firstParts[0] + " " + secondParts[secondParts.Length - 1];
                }

                if (galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Pirate (" + candidate + ")") == null)
                {
                    pname = candidate;
                }
            }

            if (pname == null) return false;

            SectorumUser npcUser = SectorumApp.Instance.securityManager.GetUser("npcuser", "", "");
            // SpawnPirate creates the configured combat ship below. Do not also create
            // JoinGalaxy's default sector-1 starter ship for this NPC.
            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, "Pirate (" + pname + ")", shipName, galaxy.password, true, false, null, false);
            Player piratePlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Pirate (" + pname + ")");
            if (piratePlayer == null) return false;

            piratePlayer.npc = true;
            piratePlayer.isAlien = false;
            piratePlayer.experience = rnd.Next(1000) + 10;
            piratePlayer.alignment = (rnd.Next(1000) + 10) * -1;
            Player.SavePlayer(piratePlayer);

            Ship pirateShip = new Ship();
            pirateShip.galaxyID = galaxy.galaxyID;
            pirateShip.owningPlayerID = piratePlayer.playerID;
            pirateShip.shipClassKey = shipClassKey;
            pirateShip.shipClass = cache.shipClasses[shipClassKey];
            pirateShip.shipName = shipName;
            pirateShip.locationType = LocationType.Core; pirateShip.currentSectorNumber = sector.sectorNumber;
            pirateShip.lastLocationType = LocationType.Core; pirateShip.lastSectorNumber = sector.sectorNumber;
            pirateShip.totalHolds = pirateShip.shipClass.maxHolds;

            double minFillPct = pveThreatLevel >= 2 ? .70 : pveThreatLevel == 1 ? .50 : 0.0;
            int minFighters = Math.Min(pirateShip.shipClass.maxFighters, Convert.ToInt32(pirateShip.shipClass.maxFighters * minFillPct));
            int minShields = Math.Min(pirateShip.shipClass.maxShields, Convert.ToInt32(pirateShip.shipClass.maxShields * minFillPct));
            int fighterFloor = Math.Min(pirateShip.shipClass.maxFighters, Math.Max(10, minFighters));
            int shieldFloor = Math.Min(pirateShip.shipClass.maxShields, Math.Max(10, minShields));

            pirateShip.fighters = rnd.Next(fighterFloor, pirateShip.shipClass.maxFighters + 1);
            pirateShip.shields = rnd.Next(shieldFloor, pirateShip.shipClass.maxShields + 1);
            pirateShip.credits = rnd.Next(5000) + 300;
            pirateShip.npcFaction = (int)Ship.FACTION_PIRATE;
            pirateShip.npcRole = npcRole;
            pirateShip.piloted = true;
            pirateShip.password = Guid.NewGuid().ToString("N");
            pirateShip.originalOwnerName = piratePlayer.playerName;

            Ship.SaveShip(pirateShip);

            // Link ship to player
            piratePlayer.currentShipID = pirateShip.shipID;
            piratePlayer.locationType = LocationType.Core; piratePlayer.currentSectorNumber = sector.sectorNumber;
            Player.SavePlayer(piratePlayer);

            // Save escape pod
            Inventory inv = Inventory.CreateInventory("itemEscapePod", galaxy.galaxyID, pirateShip.shipID, 0, 0, piratePlayer.playerID, "", false);
            inv.count = 1;
            Inventory.SaveInventory(inv);
            pirateShip.inventory.Add(inv);
            return true;
        }

        public bool SpawnAlien(Galaxy galaxy, Sector sector, AlienClass alienClass, Random rnd, int npcRole)
        {
            var cache = galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            Player alienPlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Alien (" + alienClass.alienClassName + ")");
            if (alienPlayer == null) return false;

            Ship alienShip = galaxyManager.alienOps.CreateAlienShip(cache, galaxy, alienPlayer, alienClass, sector, rnd, npcRole);
            if (alienShip != null)
            {
                alienShip.npcFaction = (int)Ship.FACTION_ALIEN;
                alienShip.npcRole = npcRole;
                Ship.SaveShip(alienShip);
                return true;
            }
            return false;
        }

        public void ReconcilePirates(Galaxy galaxy, Random rnd, bool limitTotalSpawnsPerRun)
        {
            int target = GetPirateTargetCount(galaxy);
            if (target <= 0) return;

            int current = GetCurrentPirateCount(galaxy.galaxyID);
            int shortage = target - current;
            if (shortage <= 0) return;

            int toSpawn = shortage;
            if (limitTotalSpawnsPerRun && toSpawn > 25)
            {
                toSpawn = 25;
            }

            int spawnedCount = 0;
            for (int i = 0; i < toSpawn; i++)
            {
                Sector sector = FindSpawnSector(galaxy, "pirate", null, rnd);
                if (sector != null)
                {
                    if (SpawnPirate(galaxy, sector, rnd, (int)Ship.ROLE_ROAMING_HOSTILE))
                    {
                        spawnedCount++;
                    }
                }
            }

            ExturnLogger.Log(galaxy.galaxyID, $"Hostile population check: Galaxy {galaxy.galaxyID} Mode={(galaxy.AllowsPvP() ? "PvP" : "PvE")} Pirates target={target} current={current} spawned={spawnedCount} remaining={target - current - spawnedCount}");
        }

        public int PruneExcessRoamingAliens(Galaxy galaxy, Dictionary<string, int> targetDistribution, Dictionary<string, int> currentDistribution, int maxPrunesAllowed)
        {
            if (maxPrunesAllowed <= 0 || currentDistribution == null || targetDistribution == null)
            {
                return 0;
            }

            // Calculate excess per class
            var excessByClass = new Dictionary<string, int>();
            foreach (var kvp in currentDistribution)
            {
                string classKey = kvp.Key;
                int currentCount = kvp.Value;
                int targetCount = targetDistribution.ContainsKey(classKey) ? targetDistribution[classKey] : 0;
                int excess = currentCount - targetCount;
                if (excess > 0)
                {
                    excessByClass[classKey] = excess;
                }
            }

            if (excessByClass.Count == 0)
            {
                return 0;
            }

            // Order classes descending by excess (prune the most overpopulated classes first)
            var orderedExcessClasses = excessByClass.OrderByDescending(kvp => kvp.Value).ThenBy(kvp => kvp.Key).ToList();
            int totalPruned = 0;

            foreach (var classExcessEntry in orderedExcessClasses)
            {
                if (totalPruned >= maxPrunesAllowed) break;

                string classKey = classExcessEntry.Key;
                int toPruneThisClass = Math.Min(classExcessEntry.Value, maxPrunesAllowed - totalPruned);
                if (toPruneThisClass <= 0) continue;

                // Query roaming ships for this alien class matching either AlienClass column or PlayerName
                DataTable dtShips = db.ExecuteSQL($@"
                    SELECT TOP ({toPruneThisClass}) s.ShipID, s.CurrentSectorNumber
                    FROM dbo.Ship s
                    JOIN dbo.Player p ON s.OwningPlayerID = p.PlayerID
                    WHERE s.GalaxyID = {galaxy.galaxyID}
                      AND s.NpcFaction = {(int)Ship.FACTION_ALIEN}
                      AND s.NpcRole = {(int)Ship.ROLE_ROAMING_HOSTILE}
                      AND p.IsAlien = 1
                      AND (LOWER(p.AlienClass) = '{classKey.Replace("'", "''")}' 
                           OR (p.AlienClass = '' AND LOWER(p.PlayerName) = 'alien ({classKey.Replace("'", "''")})'))
                      AND s.Active = 1
                      AND s.Disabled = 0
                      AND s.Piloted = 1
                      AND s.CurrentSectorNumber > 0
                    ORDER BY s.ShipID DESC");

                int classPruned = 0;
                if (dtShips != null)
                {
                    foreach (DataRow row in dtShips.Rows)
                    {
                        long shipID = Convert.ToInt64(row["ShipID"]);
                        Ship.DeleteShip(galaxy.galaxyID, shipID);
                        classPruned++;
                        totalPruned++;
                        if (totalPruned >= maxPrunesAllowed) break;
                    }
                }

                if (classPruned > 0)
                {
                    ExturnLogger.Log(galaxy.galaxyID, $"Pruned {classPruned} excess roaming aliens for class '{classKey}' in Galaxy {galaxy.galaxyID}.");
                }
            }

            return totalPruned;
        }

        public void ReconcileAliens(Galaxy galaxy, Random rnd, bool limitTotalSpawnsPerRun)
        {
            int totalTarget = GetRoamingAlienTargetCount(galaxy);
            var currentDistribution = GetCurrentRoamingAlienCounts(galaxy.galaxyID);
            int currentTotal = currentDistribution.Values.Sum();

            // Get eligible alien classes (those whose staysAtHome is false)
            List<AlienClass> eligibleClasses = galaxyManager.alienOps.GetAlienClasses(galaxy.galaxyID).Values
                .Where(ac => !ac.staysAtHome).ToList();

            var targetDistribution = DistributeAlienTargets(totalTarget, eligibleClasses);

            int prunedCount = 0;
            int totalSpawned = 0;

            if (currentTotal > totalTarget)
            {
                // PRUNE PATH ONLY: No spawning will occur in this invocation
                int excess = currentTotal - totalTarget;
                int maxPrunesAllowed = limitTotalSpawnsPerRun ? 100 : excess;
                prunedCount = PruneExcessRoamingAliens(galaxy, targetDistribution, currentDistribution, maxPrunesAllowed);
                totalSpawned = 0;
            }
            else if (currentTotal < totalTarget && eligibleClasses.Count > 0 && totalTarget > 0)
            {
                // SPAWN PATH ONLY: No pruning will occur in this invocation
                prunedCount = 0;
                int remainingCapacity = totalTarget - currentTotal;
                int maxSpawnsAllowed = limitTotalSpawnsPerRun ? Math.Min(30, remainingCapacity) : remainingCapacity;

                // Order classes stably by key
                var orderedClasses = eligibleClasses.OrderBy(c => c.alienClassKey).ToList();
                foreach (var ac in orderedClasses)
                {
                    if (totalSpawned >= maxSpawnsAllowed) break;

                    int targetForClass = targetDistribution.ContainsKey(ac.alienClassKey) ? targetDistribution[ac.alienClassKey] : 0;
                    int currentForClass = currentDistribution.ContainsKey(ac.alienClassKey) ? currentDistribution[ac.alienClassKey] : 0;
                    int shortage = targetForClass - currentForClass;

                    if (shortage > 0)
                    {
                        int toSpawn = shortage;
                        if (totalSpawned + toSpawn > maxSpawnsAllowed)
                        {
                            toSpawn = maxSpawnsAllowed - totalSpawned;
                        }

                        int classSpawned = 0;
                        for (int i = 0; i < toSpawn; i++)
                        {
                            Sector sector = FindSpawnSector(galaxy, "alien", ac, rnd);
                            if (sector != null)
                            {
                                if (SpawnAlien(galaxy, sector, ac, rnd, (int)Ship.ROLE_ROAMING_HOSTILE))
                                {
                                    classSpawned++;
                                    totalSpawned++;
                                }
                            }
                        }

                        if (classSpawned > 0)
                        {
                            ExturnLogger.Log(galaxy.galaxyID, $"Spawned {classSpawned} roaming aliens for class '{ac.alienClassName}' in Galaxy {galaxy.galaxyID}.");
                        }
                    }
                }
            }

            int excessCount = Math.Max(0, currentTotal - totalTarget);
            int remaining = Math.Max(0, totalTarget - (currentTotal - prunedCount + totalSpawned));
            ExturnLogger.Log(galaxy.galaxyID, $"Hostile population check: Galaxy {galaxy.galaxyID} Mode={(galaxy.AllowsPvP() ? "PvP" : "PvE")} Roaming aliens target={totalTarget} current={currentTotal} excess={excessCount} pruned={prunedCount} spawned={totalSpawned} remaining={remaining}");
        }
    }
}
