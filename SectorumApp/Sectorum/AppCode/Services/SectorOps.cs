using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Web;
using Newtonsoft.Json;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using Sectorum;

namespace Sectorum.Services
{
    public class SectorOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public SectorOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public String GetPortsForSector(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetPortsForSector", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", 0 },
                { "@EligibleForExTurnOnly", 0 },
                });

                return JsonConvert.SerializeObject(dt);
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetSectorsInSameRing(long galaxyID, int sectorNumber, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (galaxy != null && player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetSectorsInSameRing", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", sectorNumber},
                });

                return JsonConvert.SerializeObject(dt);
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetSectorsInSpecificRings(long galaxyID, string ringNumbers, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (galaxy != null && player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetSectorsInRings", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@RingNumbers", ringNumbers},
                });

                return JsonConvert.SerializeObject(dt);
            }

            return ProtocolCodes.FAILURE;
        }


        private void LoadPlanetsForSector(Sector sector, GalaxyCache galaxyCache)
        {
            DataTable pdt = db.ExecuteStoredProcedure("GetPlanetsForSector", new Dictionary<string, dynamic> {
                { "@GalaxyID", sector.galaxyID },
                { "@SectorNumber", sector.sectorNumber },
            });

            foreach (DataRow row in pdt.Rows)
            {
                Planet planet = Planet.LoadPlanet(row);
                if (galaxyCache.planetClasses.ContainsKey(planet.planetClassKey))
                {
                    planet.planetClass = galaxyCache.planetClasses[planet.planetClassKey];
                }
                sector.planets.Add(planet);

                DataTable pinvdt = db.ExecuteStoredProcedure("GetInventoryForPlanet", new Dictionary<String, dynamic>() {
                    { "@PlanetID", planet.planetID },
                });

                foreach (DataRow row2 in pinvdt.Rows)
                {
                    planet.inventory.Add(Inventory.LoadInventory(row2));
                }
            }
        }

        public void LoadPortForSector(Sector sector)
        {
            DataTable pdt = db.ExecuteStoredProcedure("GetPortsForSector", new Dictionary<string, dynamic> {
                { "@GalaxyID", sector.galaxyID },
                { "@SectorNumber", sector.sectorNumber },
            });

            if (pdt.Rows.Count > 0)
            {
                sector.port = Port.LoadPort(pdt.Rows[0]);

                DataTable pinvdt = db.ExecuteStoredProcedure("GetInventoryForPort", new Dictionary<String, dynamic>() {
                    { "@PortID", sector.port.portID },
                });

                foreach (DataRow row2 in pinvdt.Rows)
                {
                    sector.port.inventory.Add(Inventory.LoadInventory(row2));
                }
            }
        }

        private void LoadSectorItemsForSector(Sector sector)
        {
            DataTable idt = db.ExecuteStoredProcedure("GetSectorItemsForSector", new Dictionary<string, dynamic> {
                { "@GalaxyID", sector.galaxyID },
                { "@SectorNumber", sector.sectorNumber },
                { "@OwningPlayerID", 0 },
                { "@OwningCorporationID", 0 },
                { "@IgnoreDamagedItems", false },
            });

            foreach (DataRow row in idt.Rows)
            {
                sector.sectorItems.Add(SectorItem.LoadSectorItem(row));
            }
        }

        private void RefreshPveObjectivesForSector(Sector sector)
        {
            DataTable idt = db.ExecuteStoredProcedure("GetSectorItemsForSector", new Dictionary<string, dynamic> {
                { "@GalaxyID", sector.galaxyID },
                { "@SectorNumber", sector.sectorNumber },
                { "@OwningPlayerID", 0 },
                { "@OwningCorporationID", 0 },
                { "@IgnoreDamagedItems", false },
            });

            List<SectorItem> objectives = new List<SectorItem>();
            foreach (DataRow row in idt.Rows)
            {
                SectorItem item = SectorItem.LoadSectorItem(row);
                if (item.IsPveObjective)
                {
                    objectives.Add(item);
                }
            }

            sector.ReplacePveObjectives(objectives);
        }

        private void LoadWarpsForSector(Sector sector)
        {
            DataTable wdt = db.ExecuteStoredProcedure("GetWarpsForSector", new Dictionary<string, dynamic> {
                { "@GalaxyID", sector.galaxyID },
                { "@SectorNumber", sector.sectorNumber },
            });

            foreach (DataRow row in wdt.Rows)
            {
                sector.warps.Add(Warp.LoadWarp(row));
            }
        }

        public Sector GetSector(long galaxyID, int sectorNumber, bool refreshPveObjectives = false)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            lock (galaxyCache.GetSectorCacheLock(sectorNumber))
            {
                var galaxySectors = galaxyCache.sectors;

                if (galaxySectors.TryGetValue(sectorNumber, out Sector cachedSector))
                {
                    if (refreshPveObjectives)
                    {
                        // PvE objective health and lifecycle are database-authoritative.
                        // Client sector loads refresh them so a stale cache cannot resurrect
                        // a cleared nest or outpost when a player returns.
                        RefreshPveObjectivesForSector(cachedSector);
                    }
                    galaxyCache.lastSectorAccess[sectorNumber] = DateTime.Now;
                    return cachedSector;
                }

                DataTable dt = db.ExecuteStoredProcedure("GetSector", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@SectorNumber", sectorNumber },
                });

                if (dt.Rows.Count == 0)
                {
                    return null;
                }

                Sector sector = Sector.LoadSector(dt.Rows[0]);
                LoadPlanetsForSector(sector, galaxyCache);
                LoadPortForSector(sector);
                LoadSectorItemsForSector(sector);
                LoadWarpsForSector(sector);

                galaxySectors[sectorNumber] = sector;
                galaxyCache.lastSectorAccess[sectorNumber] = DateTime.Now;
                return sector;
            }
        }

        public List<Ship> GetShipsInSector(long galaxyID, int sectorNumber, bool includeShipsAtPort, bool includeShipsOnPlanets, bool includeShipsInSpace, bool excludeCloakedShips, bool loadInventoryForOwnShips, bool hideData, SectorumUser user, bool loadShipClasses = false)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null && (player.Location.IsInCore && player.currentSectorNumber == sector.sectorNumber))
            {
                List<Ship> ships = sector.GetShipsInSector(includeShipsAtPort, includeShipsOnPlanets, includeShipsInSpace, excludeCloakedShips, loadShipClasses);

                if (!galaxyManager.questManager.PlayerNeedsFirstFlightTrainingDrone(galaxyID, player.playerID))
                {
                    ships.RemoveAll((ship) =>
                        ship.owningPlayerID == 0
                        && ship.shipClassKey == "trainingdrone"
                        && (ship.shipName == "Training Drone" || ship.shipName == "Rogue Training Drone"));
                }

                if (loadInventoryForOwnShips)
                {
                    foreach (Ship ship in ships)
                    {
                        if (ShipInventoryService.CanPlayerTransferFromShip(player, ship))
                        {
                            if (ship.inventory.Count == 0)
                            {
                                galaxyManager.shipOps.LoadInventoryForShip(ship);
                            }
                        }
                    }
                }

                if (hideData)
                {
                    foreach (Ship ship in ships)
                    {
                        if (!ShipInventoryService.CanPlayerTransferFromShip(player, ship))
                        {
                            ship.CleanHiddenData();
                        }
                    }
                }

                GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
                DateTime now = DateTime.Now;
                foreach (Ship ship in ships)
                {
                    // Cooldowns are gameplay state, not hidden scan data. Populate them
                    // even when the player has equipment that bypasses CleanHiddenData.
                    ship.raidCooldownSecondsRemaining =
                        galaxyCache.GetRaidCooldownSecondsRemaining(player.playerID, ship.shipID, now);
                }

                return ships;
            }

            return new List<Ship>();
        }

        public String DoesPlayerHaveFighterBeaconInSector(long galaxyID, int targetSectorNumber, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector targetSector = GetSector(galaxyID, targetSectorNumber);

            if (player != null && targetSector != null)
            {
                return targetSector.DoesPlayerHaveFighterBeaconInSector(player) ? ProtocolCodes.YES : ProtocolCodes.NO;
            }

            return ProtocolCodes.FAILURE;
        }

        public String DoesPlayerHaveWormDriveBeaconInSector(long galaxyID, int targetSectorNumber, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector targetSector = GetSector(galaxyID, targetSectorNumber);

            if (player != null && targetSector != null)
            {
                bool fighterBeaconPresent = targetSector.DoesPlayerHaveFighterBeaconInSector(player);
                bool goodPlayerInImperialSpace = player.IsGood && targetSector.IsImperialSpace;

                return fighterBeaconPresent || goodPlayerInImperialSpace ? ProtocolCodes.YES : ProtocolCodes.NO;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SaveMapNote(long mapNoteID, long galaxyID, int sectorNumber, bool goodSector, bool warningSector, bool badSector, String notes, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                MapNote mapNote = new MapNote();
                mapNote.mapNoteID = mapNoteID;
                mapNote.galaxyID = galaxyID;
                mapNote.sectorNumber = sectorNumber;
                mapNote.playerID = player.playerID;
                mapNote.goodSector = goodSector;
                mapNote.warningSector = warningSector;
                mapNote.badSector = badSector;
                mapNote.notes = notes;

                MapNote.SaveMapNote(mapNote);

                return mapNote.mapNoteID.ToString();
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeleteMapNote(long mapNoteID, long galaxyID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                db.ExecuteStoredProcedure("DeleteMapNote", new Dictionary<string, dynamic> { { "@MapNoteID", mapNoteID } });

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetMapNotes(long galaxyID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetMapNotes", new Dictionary<string, dynamic> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID }
                });

                List<MapNote> mapNotes = new List<MapNote>();

                foreach (DataRow row in dt.Rows) 
                {
                    mapNotes.Add(MapNote.LoadMapNote(row));
                }

                foreach (MapNote mapNote in mapNotes)
                {
                    mapNote.PrepareForSerialization(); // safe because out of database
                }

                return JsonConvert.SerializeObject(mapNotes);
            }

            return ProtocolCodes.FAILURE;

        }

        /// <summary>
        /// Returns the current player's sectors marked as Danger. Map notes are
        /// private to a player, so route policy must never use another player's
        /// notes or a global sector classification.
        /// </summary>
        public HashSet<int> GetPlayerRedMapNoteSectors(long galaxyID, long playerID)
        {
            DataTable dt = db.ExecuteSQL(
                "SELECT SectorNumber FROM MapNotes WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND BadSector = 1",
                new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID },
                });

            var sectors = new HashSet<int>();
            foreach (DataRow row in dt.Rows)
            {
                sectors.Add(Convert.ToInt32(row["SectorNumber"]));
            }

            return sectors;
        }

        public Sector GetSectorHopsAway(Galaxy galaxy, Sector startSector, int hopsToJump)
        {   
            List<int> sectorsJumpedTo = new List<int>();
            Sector jumpSector = startSector;
            do
            {
                List<Warp> warps = jumpSector.warps;

                if (warps.Count == 0)
                {
                    return jumpSector;
                }

                warps = ListUtil.Shuffle(warps, app.GetRandom());

                bool foundAJump = false;

                foreach (Warp warp in warps)
                {
                    if ((warp.warpType == Constants.WARP_TYPE_STANDARD && !sectorsJumpedTo.Contains(warp.sectorNumberTo)))
                    {
                        foundAJump = true;
                        sectorsJumpedTo.Add(warp.sectorNumberTo);
                        jumpSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, warp.sectorNumberTo);
                        break;
                    }
                }

                if (!foundAJump)
                {
                    return jumpSector;
                }

            } while (sectorsJumpedTo.Count < hopsToJump && jumpSector.sectorNumber == startSector.sectorNumber);

            return jumpSector;
        }

        public List<Sector> GetSectorsXJumpsAway(Galaxy galaxy, int startSectorNumber, int jumps, bool excludeImperialSpace, bool excludeAlienTerritories, bool requireEmpty, bool includeWormholes, bool excludeStartSector) 
        {
            List<Sector> sectors = new List<Sector>();
            sectors.Add(GetSector(galaxy.galaxyID, startSectorNumber));

            List<int> sectorNumbers = new List<int>();
            sectorNumbers.Add(startSectorNumber);

            for (int i = 0; i < jumps; i++)
            {
                List<Sector> newSectors = new List<Sector>();

                foreach (Sector sectorFrom in sectors)
                {
                    foreach (Warp w in sectorFrom.warps)
                    {
                        if (w.warpType == Constants.WARP_TYPE_STANDARD || includeWormholes)
                        {
                            Sector sectorTo = GetSector(galaxy.galaxyID, w.sectorNumberTo);

                            if (sectorNumbers.Contains(sectorTo.sectorNumber))
                            {
                                continue;
                            }

                            if ((excludeImperialSpace && sectorTo.IsImperialSpace) || (excludeAlienTerritories && sectorTo.territoryID > 1))
                            {
                                continue;
                            }

                            if (requireEmpty)
                            {
                                if (sectorTo.planets.Count > 0 || sectorTo.hasPort)
                                {
                                    continue;
                                }
                            }

                            sectorNumbers.Add(sectorTo.sectorNumber);
                            newSectors.Add(sectorTo);
                        }
                    }
                }

                sectors.AddRange(newSectors);
            }

            if (excludeStartSector)
            {
                sectors.RemoveAll((s) => s.sectorNumber == startSectorNumber);
            }

            return sectors;
        }

        public Sector GetRandomSector(Galaxy galaxy, int startSectorNumber, bool excludeImperialSpace, bool excludeAlienTerritories, bool requireEmpty)
        {
            Sector sector = null;

            Random rnd = app.GetRandom();

            do
            {
                int sn = rnd.Next(galaxy.GetIntProperty("numberOfSectors") * 10) + 1;

                if (sn == startSectorNumber)
                {
                    continue;
                }

                Sector testSector = GetSector(galaxy.galaxyID, sn);

                if (testSector == null)
                {
                    continue;
                }

                if (excludeImperialSpace && testSector.IsImperialSpace)
                {
                    continue;
                }

                if (excludeAlienTerritories && testSector.territoryID > 1) 
                {
                    continue; 
                }

                if (requireEmpty)
                {
                    if (testSector.adventureType != "")
                    {
                        continue;
                    }

                    List<Ship> ships = testSector.GetShipsInSector(true, true, true, false);

                    if (ships.Count > 0)
                    {
                        continue;
                    }
                }

                sector = testSector;

            } while (sector == null);

            return sector;
        }

        public class BfNode
        {
            public int Sector;
            public int Dist;
            public BfNode Parent;

            public BfNode(int sector, int dist, BfNode parent = null)
            {
                Sector = sector;
                Dist = dist;
                Parent = parent;
            }
        }

        public class AdjWarp
        {
            public int ToSector;
            public int WarpType;

            public AdjWarp(int toSector, int warpType)
            {
                ToSector = toSector;
                WarpType = warpType;
            }
        }

        /// <summary>
        /// Testable breadth-first routing policy. The endpoint is admitted even
        /// when it is marked Danger; marked intermediate nodes are skipped when
        /// the caller has not explicitly enabled red-sector traversal.
        /// </summary>
        public static List<int> FindShortestPath(
            Dictionary<int, List<AdjWarp>> adjacency,
            int startSector,
            int endSector,
            bool hasQuantumTunneler,
            HashSet<int> redSectors = null)
        {
            if (startSector == endSector)
            {
                return new List<int> { startSector };
            }

            var queue = new Queue<int>();
            var parent = new Dictionary<int, int?> { { startSector, null } };
            queue.Enqueue(startSector);

            while (queue.Count > 0)
            {
                int currentSector = queue.Dequeue();
                if (currentSector == endSector)
                {
                    var path = new List<int>();
                    int? cursor = currentSector;
                    while (cursor.HasValue)
                    {
                        path.Add(cursor.Value);
                        cursor = parent[cursor.Value];
                    }
                    path.Reverse();
                    return path;
                }

                List<AdjWarp> neighbors;
                if (!adjacency.TryGetValue(currentSector, out neighbors)) continue;

                foreach (AdjWarp neighbor in neighbors)
                {
                    if (neighbor.WarpType == Constants.WARP_TYPE_WORMHOLE && !hasQuantumTunneler) continue;
                    if (redSectors != null && redSectors.Contains(neighbor.ToSector) && neighbor.ToSector != endSector) continue;
                    if (parent.ContainsKey(neighbor.ToSector)) continue;

                    parent[neighbor.ToSector] = currentSector;
                    queue.Enqueue(neighbor.ToSector);
                }
            }

            return null;
        }

        private BfNode FindShortestPathBFS(long galaxyID, int startSector, int endSector, bool hasQuantumTunneler, HashSet<int> redSectors = null)
        {
            if (startSector == endSector)
            {
                return new BfNode(startSector, 0);
            }

            DataTable dt = db.ExecuteSQL("SELECT SectorNumberFrom, SectorNumberTo, WarpType FROM Warp WHERE GalaxyID = @GalaxyID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });

            var adj = new Dictionary<int, List<AdjWarp>>();
            foreach (DataRow row in dt.Rows)
            {
                int from = Convert.ToInt32(row["SectorNumberFrom"]);
                int to = Convert.ToInt32(row["SectorNumberTo"]);
                int warpType = Convert.ToInt32(row["WarpType"]);

                if (!adj.ContainsKey(from))
                {
                    adj[from] = new List<AdjWarp>();
                }
                adj[from].Add(new AdjWarp(to, warpType));
            }

            List<int> path = FindShortestPath(adj, startSector, endSector, hasQuantumTunneler, redSectors);
            if (path == null || path.Count == 0) return null;

            BfNode target = null;
            for (int index = 0; index < path.Count; index++)
            {
                target = new BfNode(path[index], index, target);
            }
            return target;
        }

        public int CalculateShortestPathLength(long galaxyID, int startSector, int endSector, bool hasQuantumTunneler)
        {
            var targetNode = FindShortestPathBFS(galaxyID, startSector, endSector, hasQuantumTunneler);
            return targetNode != null ? targetNode.Dist : -1;
        }

        public String GetShortestPath(long galaxyID, int startSector, int endSector, bool hasQuantumTunneler, bool allowRedSectors, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            HashSet<int> redSectors = allowRedSectors
                ? null
                : GetPlayerRedMapNoteSectors(galaxyID, player.playerID);
            var targetNode = FindShortestPathBFS(galaxyID, startSector, endSector, hasQuantumTunneler, redSectors);
            if (targetNode == null)
            {
                return "NONE";
            }

            List<int> pathList = new List<int>();
            BfNode temp = targetNode;
            while (temp != null)
            {
                if (temp.Sector != startSector)
                {
                    pathList.Add(temp.Sector);
                }
                temp = temp.Parent;
            }

            pathList.Reverse();
            return string.Join("_", pathList);
        }
    }
}
