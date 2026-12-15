using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Web;
using Sectorum.Models;
using Sectorum.Util;
using System.Drawing;
using System.Numerics;
using static System.Collections.Specialized.BitVector32;
using System.Web.UI.WebControls;
using Newtonsoft.Json;
using Sectorum.Database;

namespace Sectorum.Services
{

    public class BigBangGenerator : SectorumService
    {
        public GalaxyManager galaxyManager;
        public GalaxyOps galaxyOps;

        public List<GalaxyBox> galaxyBoxes = new List<GalaxyBox>();

        public BigBangGenerator() : base()
        {
            this.galaxyManager = app.galaxyManager;
            this.galaxyOps = galaxyManager.galaxyOps;
        }

        private void UpdateProgress(Galaxy galaxy, string msg)
        {
            galaxy.privateHostedStatus = msg;
            SectorumApp.Instance.logToDisk($"[BigBang Galaxy {galaxy.galaxyID}] {msg}");
        }

        public void RunBigBang(long galaxyID, int seed)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            int totalSectors = galaxy.GetIntProperty("numberOfSectors");
            int maxAchievements = galaxy.GetIntProperty("achievementsLimit");

            if (seed == 0)
            {
                Random seedRnd = SectorumApp.Instance.GetRandom();
                galaxy.seed = seedRnd.Next(2147483647);
            }

            DateTime dtStart = DateTime.Now;

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0,  "Big Bang started. " + totalSectors + " sectors. Seed: " + galaxy.seed + ".");

            // this rnd object is used throughout the ENTIRE big bang so that the same seed produces the SAME galaxy
            Random rnd = new Random(galaxy.seed);

            // we have a huge array so we can store the totalSectors (we may grow in random directions; not every sector in the array will be filled)
            galaxy.cols = 100000;
            galaxy.rows = 100000;

            int centerCol = 50000;
            int centerRow = 50000;

            galaxy.centerCol = centerCol;
            galaxy.centerRow = centerRow;

            galaxy.maxAchievements = maxAchievements;

            Galaxy.SaveGalaxy(galaxy, false);

            Dictionary<int, Sector> sectorMap = new Dictionary<int, Sector>();

            List<int> sns = new List<int>();
            for (int i = 11; i <= totalSectors; i++)
            {
                sns.Add(i);
            }

            List<int> homeSns = new List<int>() { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

            // add the graveyard sector (where players and ships go when they are killed and out of game)
            // add the graveyard sector (where players and ships go when they are killed and out of game)
            Sector gy = galaxyManager.sectorOps.GetSector(galaxyID, -1);
            if (gy == null)
            {
                gy = new Sector();
                gy.sectorID = 0;
            }
            
            gy.galaxyID = galaxyID;
            gy.sectorNumber = -1;
            gy.sectorName = "GRAVEYARD";
            gy.sectorType = Constants.SECTOR_TYPE_RESTRICTED;
            gy.territoryID = 0;
            gy.homeSector = false;
            gy.hasPort = false;
            gy.portType = 0;
            gy.portClassification = "";
            gy.eligibleForExTurn = false;
            Sector.SaveSector(gy);
            sectorMap[-1] = gy;

            galaxyBoxes = new List<GalaxyBox>();

            // create the galaxy boxes
            // the galaxy boxes allow us to create different sector clusters, and then we combine them in the end
            GalaxyBox homeBox = new GalaxyBox(galaxy, centerCol - 2, centerRow - 2, 10, 0);
            homeBox.homeBox = true;
            galaxyBoxes.Add(homeBox);            
            
            for (int ring = 1; ring <= 100; ring++)
            {
                List<GalaxyBox> newBoxes = CreateGalaxyBoxesByRing(galaxy, centerCol, centerRow, ring, rnd);
                galaxyBoxes.AddRange(newBoxes);

                int boxSectors = 0;
                foreach (GalaxyBox box in galaxyBoxes)
                {
                    boxSectors += box.desiredSectors;
                }

                if (boxSectors >= totalSectors)
                {
                    galaxy.maxRings = ring;
                    break;
                }
            }

            // at this point, we have all the galaxy boxes we need to form the base galaxy
            // so first, we generate random sectors in each box
            // then second, we generate links within the box
            // then third, we connect the boxes with random links


            UpdateProgress(galaxy, "GENERATING SECTORS...");
            foreach (GalaxyBox box in galaxyBoxes)
            {
                box.GenerateSectors(rnd, box.homeBox ? homeSns : sns);
            }

            UpdateProgress(galaxy, "CREATING SECTOR LINKS...");
            foreach (GalaxyBox box in galaxyBoxes)
            {
                box.GenerateLinksBetweenSectors(rnd);
            }

            List<int> boxesWeveConnected = new List<int>();
            
            foreach (GalaxyBox box1 in galaxyBoxes)
            {
                List<int> directionsToConnect = new List<int>() { 1, 2,3,4 };
                directionsToConnect = ListUtil.Shuffle(directionsToConnect, rnd);

                List<int> diagonalDirections = new List<int>() { 5, 6, 7, 8 };
                directionsToConnect = ListUtil.Shuffle(directionsToConnect, rnd);
                //directionsToConnect.Add(diagonalDirections[0]);

                foreach (int d in directionsToConnect)
                {
                    GalaxyBox box2 = GetGalaxyBoxByDirection(box1, d);                    

                    if (box2 != null)
                    {
                        int connKey = box1.boxID < box2.boxID ? ((box1.boxID * 10000) + box2.boxID) : ((box2.boxID * 10000) + box1.boxID);

                        if (!boxesWeveConnected.Contains(connKey))
                        {
                            boxesWeveConnected.Add(connKey);
                            ConnectGalaxyBoxes(box1, box2, d, rnd);
                        }
                    }
                }
            }

            foreach (GalaxyBox box in galaxyBoxes)
            {
                foreach (Sector s in box.sectors)
                {
                    sectorMap.Add(s.sectorNumber, s);
                }
            }

            galaxyCache.sectors = new System.Collections.Concurrent.ConcurrentDictionary<int, Sector>(sectorMap);
            
            HashSet<String> usedPortNames = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

            UpdateProgress(galaxy, "SPAWNING PLANETS...");
            GeneratePlanets(galaxyCache, galaxy, sectorMap, rnd);
            
            UpdateProgress(galaxy, "CONSTRUCTING PORTS...");
            GeneratePorts(galaxy, sectorMap, rnd, usedPortNames);
            GenerateRepoDepot(galaxy, sectorMap, rnd, usedPortNames);
            GenerateArtifactExchange(galaxy, sectorMap, rnd, usedPortNames);
            GenerateVoidMarket(galaxy, sectorMap, rnd, usedPortNames);
            
            UpdateProgress(galaxy, "RETICULATING SPLINES...");
            GenerateWormholes(galaxy, rnd, sectorMap);
            
            UpdateProgress(galaxy, "POPULATING NPC ENTITIES...");
            GenerateNPCPlayers(galaxyCache, galaxy, rnd);
            GeneratePirates(galaxyCache, galaxy, rnd);
            GenerateAliens(galaxyCache, galaxy, sectorMap, rnd);
            GeneratePolice(galaxyCache, galaxy, rnd);
            GenerateKaren(galaxyCache, galaxy, rnd);
            GenerateScraps(galaxyCache, galaxy, rnd);
            GenerateTom(galaxyCache, galaxy, rnd);
            GenerateBlorp(galaxyCache, galaxy, rnd);
            
            UpdateProgress(galaxy, "ADDING MISSIONS AND ADVENTURES...");
            GenerateAdventures(galaxyCache, galaxy, sectorMap, rnd);
            GenerateMissions(galaxyCache, galaxy, sectorMap, rnd);

            UpdateProgress(galaxy, "FINALIZING GALAXY...");

            int decorativeStarCount = 250;
            var serverProperties = galaxyManager.serverOps.GetServerProperties();
            if (serverProperties != null
                && serverProperties.TryGetValue("StarNaming_DefaultPoolSize", out string configuredStarCount)
                && Int32.TryParse(configuredStarCount, out int parsedStarCount))
            {
                decorativeStarCount = Math.Max(1, Math.Min(5000, parsedStarCount));
            }
            new DatabaseHelper().ExecuteStoredProcedure("GenerateGalaxyDecorativeStars", new Dictionary<string, dynamic>
            {
                { "@GalaxyID", galaxyID },
                { "@Seed", galaxy.seed },
                { "@StarCount", decorativeStarCount }
            });

            galaxyOps.GetGalaxy(galaxyID).bigBangComplete = true;
            Galaxy.SaveGalaxy(galaxyOps.GetGalaxy(galaxyID));

            galaxyManager.playerOps.UpdatePlayerAchievements(galaxyID, null);
            galaxyManager.galaxyOps.UpdateGameStats(galaxyID);

            DateTime dtEnd = DateTime.Now;

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Big Bang completed. " + totalSectors + " sectors. Bang time: " + (dtEnd - dtStart).TotalSeconds + "s.");

        }

        private GalaxyBox GetGalaxyBoxByDirection(GalaxyBox startGalaxyBox, int direction)
        {
            int targetCol = startGalaxyBox.boxCol;
            int targetRow = startGalaxyBox.boxRow;

            if (direction == Constants.DIRECTION_LEFT)
            {
                targetCol--;
            }
            else if (direction == Constants.DIRECTION_RIGHT)
            {
                targetCol++;
            }
            else if (direction == Constants.DIRECTION_UP)
            {
                targetRow--;
            }
            else if (direction == Constants.DIRECTION_DOWN)
            {
                targetRow++;
            }

            else if (direction == Constants.DIRECTION_DOWN_LEFT)
            {
                targetCol--;
                targetRow++;                
            }
            else if (direction == Constants.DIRECTION_DOWN_RIGHT)
            {                
                targetCol++;
                targetRow++;
            }
            else if (direction == Constants.DIRECTION_UP_LEFT)
            {
                targetCol--;
                targetRow--;
            }
            else if (direction == Constants.DIRECTION_UP_RIGHT)
            {                
                targetCol++;
                targetRow--;
            }

            foreach (GalaxyBox box in galaxyBoxes)
            {
                if (box.boxCol == targetCol && box.boxRow == targetRow)
                {
                    return box;
                }
            }

            return null;
        }

        private List<GalaxyBox> CreateGalaxyBoxesByRing(Galaxy galaxy, int centerCol, int centerRow, int ring, Random rnd)
        {
            List<GalaxyBox> boxes = new List<GalaxyBox>();

            int startCol = (centerCol - 2) - (ring * 5);
            int startRow = (centerRow - 2) - (ring * 5);
            int endCol = (centerCol + 2) + (ring * 5);
            int endRow = (centerRow + 2) + (ring * 5);

            for (int r = startRow; r <= endRow; r += 5)
            {
                for (int c = startCol; c <= endCol; c += 5)
                {
                    // check to see if we are in the middle
                    if (r >= (startRow + 5) && r <= (endRow - 5))
                    {
                        if (c >= (startCol + 5) && c <= (endCol - 5))
                        {
                            // we are in the middle 
                            continue;
                        }
                    }

                    // we are in a valid galaxy box on the ring
                    GalaxyBox box = new GalaxyBox(galaxy, c, r, rnd.Next(7) + 4, ring);
                    boxes.Add(box);
                }
            }


            return boxes;
        }

        private void ConnectGalaxyBoxes(GalaxyBox box1, GalaxyBox box2, int direction, Random rnd)
        {
            // in this function, galaxy box1 is connection ==> box2 following the specific direction
            // we use the direction to help select appropriate links; for example, if we are connecting from left => right,
            // we try to take the right-most sector from box1 and connect to the left-most sector of box2
            bool box1LeftMost = false;
            bool box1RightMost = false;
            bool box1TopMost = false;
            bool box1BottomMost = false;

            bool box2LeftMost = false;
            bool box2RightMost = false;
            bool box2TopMost = false;
            bool box2BottomMost = false;

            if (direction == Constants.DIRECTION_LEFT)
            {
                box1LeftMost = true;
                box2RightMost = true;
            }
            else if (direction == Constants.DIRECTION_RIGHT)
            {
                box1RightMost = true;
                box2LeftMost = true;
            }
            else if (direction == Constants.DIRECTION_UP)
            {
                box1TopMost = true;
                box2BottomMost = true;
            }
            else if (direction == Constants.DIRECTION_DOWN)
            {
                box1BottomMost = true;
                box2TopMost = true;
            }
            else if (direction == Constants.DIRECTION_DOWN_LEFT)
            {
                box1LeftMost = true;
                box1BottomMost = true;
                box2RightMost = true;
                box2TopMost = true;
            }
            else if (direction == Constants.DIRECTION_DOWN_RIGHT)
            {
                box1RightMost = true;
                box1BottomMost = true;
                box2LeftMost = true;
                box2TopMost = true;
            }
            else if (direction == Constants.DIRECTION_UP_LEFT)
            {
                box1LeftMost = true;
                box1TopMost = true;
                box2RightMost = true;
                box2BottomMost = true;
            }
            else if (direction == Constants.DIRECTION_UP_RIGHT)
            {
                box1RightMost = true;
                box1TopMost = true;
                box2LeftMost = true;
                box2BottomMost = true;
            }

            Sector box1Sector = null;
            Sector box2Sector = null;

            for (int i = 0; i < 2; i++)
            {
                GalaxyBox box = i == 0 ? box1 : box2;
                bool leftMost = i == 0 ? box1LeftMost : box2LeftMost;
                bool rightMost = i == 0 ? box1RightMost : box2RightMost;
                bool topMost = i == 0 ? box1TopMost : box2TopMost;
                bool bottomMost = i == 0 ? box1BottomMost : box2BottomMost;

                Sector boxSectorCandidate1 = null;
                Sector boxSectorCandidate2 = null;

                if (leftMost)
                {
                    foreach (Sector s in box.sectors)
                    {
                        if (boxSectorCandidate1 == null || s.col < boxSectorCandidate1.col)
                        {
                            boxSectorCandidate1 = s;
                        }
                    }
                }
                else if (rightMost)
                {
                    foreach (Sector s in box.sectors)
                    {
                        if (boxSectorCandidate1 == null || s.col > boxSectorCandidate1.col)
                        {
                            boxSectorCandidate1 = s;
                        }
                    }
                }

                if (topMost)
                {
                    foreach (Sector s in box.sectors)
                    {
                        if (boxSectorCandidate2 == null || s.row < boxSectorCandidate2.row)
                        {
                            boxSectorCandidate2 = s;
                        }
                    }
                }
                else if (bottomMost)
                {
                    foreach (Sector s in box.sectors)
                    {
                        if (boxSectorCandidate2 == null || s.row > boxSectorCandidate2.row)
                        {
                            boxSectorCandidate2 = s;
                        }
                    }
                }

                if (boxSectorCandidate1 == boxSectorCandidate2)
                {
                    if (i == 0)
                    {
                        box1Sector = boxSectorCandidate1;
                    }
                    else
                    {
                        box2Sector = boxSectorCandidate1;
                    }
                }
                else
                {
                    if (boxSectorCandidate1 == null)
                    {
                        if (i == 0)
                        {
                            box1Sector = boxSectorCandidate2;
                        }
                        else
                        {
                            box2Sector = boxSectorCandidate2;
                        }
                    }
                    else if (boxSectorCandidate2 == null)
                    {
                        if (i == 0)
                        {
                            box1Sector = boxSectorCandidate1;
                        }
                        else
                        {
                            box2Sector = boxSectorCandidate1;
                        }
                    }
                    else
                    {
                        // it's 50/50 which one we choose
                        int choice = rnd.Next(1, 2);

                        if (i == 0)
                        {
                            box1Sector = choice == 1 ? boxSectorCandidate1 : boxSectorCandidate2;
                        }
                        else
                        {
                            box2Sector = choice == 1 ? boxSectorCandidate1 : boxSectorCandidate2;
                        }
                    }
                }
            }


            if (box1Sector != null && box2Sector != null)
            {
                Warp w1 = box1Sector.AddWarp(box2Sector.sectorNumber);
                if (w1 != null)
                {
                    Warp.SaveWarp(w1);
                }

                Warp w2 = box2Sector.AddWarp(box1Sector.sectorNumber);
                if (w2 != null)
                {
                    Warp.SaveWarp(w2);
                }
            }
        }

        private void GenerateNPCPlayers(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            SectorumUser lennyUser = app.securityManager.GetUser("Lenny", "", "");

            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, lennyUser.userID, "Lenny", "Ratmobile", galaxy.password, true, true, null, false);

            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Lenny");
            player.locationType = LocationType.Core; player.currentSectorNumber = -1;
            player.npc = true;
            Player.SavePlayer(player);

            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = -1;
            player.CurrentShip.shipName = "Ratmobile";
            Ship.SaveShip(player.CurrentShip);
        }

        public void GenerateKaren(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            // Karen is a unique NPC who patrols Ring 1 and hails players with ridiculous messages
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");

            // Get Ring 1 sectors for Karen's patrol area
            string jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "1", npcUser);
            List<Sector> sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            
            if (sectors.Count == 0)
            {
                // Fallback to ring 0 if ring 1 has no sectors
                jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0,1", npcUser);
                sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            }

            if (sectors.Count == 0)
            {
                return;
            }

            sectors = sectors.OrderBy(x => rnd.Next()).ToList();
            Sector startingSector = sectors.First();

            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, Constants.KAREN_NAME, Constants.KAREN_SHIP_NAME, galaxy.password, true, true, null, false);

            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.KAREN_NAME);
            player.locationType = LocationType.Core; player.currentSectorNumber = startingSector.sectorNumber;
            player.npc = true;
            player.isAlien = false;
            player.experience = 5000; // She's been doing this a while
            player.alignment = 500;   // She thinks she's the good guy
            Player.SavePlayer(player);

            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = startingSector.sectorNumber;
            player.CurrentShip.shipName = Constants.KAREN_SHIP_NAME;
            
            var cache = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            if (cache.shipClasses.ContainsKey(Constants.KAREN_SHIP_CLASS))
            {
                player.CurrentShip.shipClass = cache.shipClasses[Constants.KAREN_SHIP_CLASS];
                player.CurrentShip.shipClassKey = Constants.KAREN_SHIP_CLASS;
                player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
                player.CurrentShip.fighters = player.CurrentShip.shipClass.maxFighters;
                player.CurrentShip.shields = player.CurrentShip.shipClass.maxShields;
            }
            player.CurrentShip.credits = 5000;
            player.CurrentShip.password = Guid.NewGuid().ToString();
            player.CurrentShip.npcFaction = (int)Ship.FACTION_KAREN;
            player.CurrentShip.npcRole = (int)Ship.ROLE_ROAMING_HOSTILE;
            Ship.SaveShip(player.CurrentShip);
        }

        /// <summary>
        /// Injects Karen into an existing galaxy without requiring a database reset.
        /// Call this to add Karen to a galaxy that was created before Karen was implemented.
        /// </summary>
        public String InjectKaren(long galaxyID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;

            // Check if Karen already exists in this galaxy
            Player existingKaren = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.KAREN_NAME);
            if (existingKaren != null)
            {
                return "Karen already exists in this galaxy.";
            }

            Random rnd = SectorumApp.Instance.GetRandom();
            GenerateKaren(galaxyCache, galaxy, rnd);

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Karen injected into galaxy.");
            return "Karen successfully injected into galaxy " + galaxy.galaxyName + ".";
        }

        public void GenerateTom(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            int targetSectorNum = rnd.Next(1, 101);
            Sector startingSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, targetSectorNum);
            if (startingSector == null)
            {
                startingSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, 1);
            }

            if (startingSector == null)
            {
                return;
            }

            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, Constants.TOM_NAME, Constants.TOM_SHIP_NAME, galaxy.password, true, true, null, false);

            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.TOM_NAME);
            player.locationType = LocationType.Core; player.currentSectorNumber = startingSector.sectorNumber;
            player.npc = true;
            player.isAlien = false;
            player.experience = 10101; 
            player.alignment = -404;   
            Player.SavePlayer(player);

            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = startingSector.sectorNumber;
            player.CurrentShip.shipName = Constants.TOM_SHIP_NAME;

            var cache = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            if (cache.shipClasses.ContainsKey(Constants.TOM_SHIP_CLASS))
            {
                player.CurrentShip.shipClass = cache.shipClasses[Constants.TOM_SHIP_CLASS];
                player.CurrentShip.shipClassKey = Constants.TOM_SHIP_CLASS;
                player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
                player.CurrentShip.fighters = player.CurrentShip.shipClass.maxFighters;
                player.CurrentShip.shields = player.CurrentShip.shipClass.maxShields;
            }
            player.CurrentShip.credits = 10101;
            player.CurrentShip.password = Guid.NewGuid().ToString();
            player.CurrentShip.npcFaction = (int)Ship.FACTION_TOM;
            player.CurrentShip.npcRole = (int)Ship.ROLE_ROAMING_HOSTILE;
            Ship.SaveShip(player.CurrentShip);
        }

        public String InjectTom(long galaxyID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;

            // Check if Tom already exists in this galaxy
            Player existingTom = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.TOM_NAME);
            if (existingTom != null)
            {
                return "Tinfoil Tom already exists in this galaxy.";
            }

            Random rnd = SectorumApp.Instance.GetRandom();
            GenerateTom(galaxyCache, galaxy, rnd);

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Tinfoil Tom injected into galaxy.");
            return "Tinfoil Tom successfully injected into galaxy " + galaxy.galaxyName + ".";
        }

        public void GenerateBlorp(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            // Blorp patrols sectors 1 to 300
            int targetSectorNum = rnd.Next(1, 301);
            Sector startingSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, targetSectorNum);
            if (startingSector == null)
            {
                startingSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, 1);
            }

            if (startingSector == null)
            {
                return;
            }

            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, Constants.BLORP_NAME, Constants.BLORP_SHIP_NAME, galaxy.password, true, true, null, false);

            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.BLORP_NAME);
            player.locationType = LocationType.Core; player.currentSectorNumber = startingSector.sectorNumber;
            player.npc = true;
            player.isAlien = false;
            player.experience = 1500; 
            player.alignment = 0;   
            Player.SavePlayer(player);

            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = startingSector.sectorNumber;
            player.CurrentShip.shipName = Constants.BLORP_SHIP_NAME;

            var cache = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            if (cache.shipClasses.ContainsKey(Constants.BLORP_SHIP_CLASS))
            {
                player.CurrentShip.shipClass = cache.shipClasses[Constants.BLORP_SHIP_CLASS];
                player.CurrentShip.shipClassKey = Constants.BLORP_SHIP_CLASS;
                player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
                player.CurrentShip.fighters = player.CurrentShip.shipClass.maxFighters;
                player.CurrentShip.shields = player.CurrentShip.shipClass.maxShields;
            }
            player.CurrentShip.credits = 5000;
            player.CurrentShip.password = Guid.NewGuid().ToString();
            player.CurrentShip.npcFaction = (int)Ship.FACTION_BLORP;
            player.CurrentShip.npcRole = (int)Ship.ROLE_ROAMING_HOSTILE;
            Ship.SaveShip(player.CurrentShip);
        }

        public String InjectBlorp(long galaxyID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;

            // Check if Blorp already exists in this galaxy
            Player existingBlorp = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.BLORP_NAME);
            if (existingBlorp != null)
            {
                return "Blorp already exists in this galaxy.";
            }

            Random rnd = SectorumApp.Instance.GetRandom();
            GenerateBlorp(galaxyCache, galaxy, rnd);

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Blorp injected into galaxy.");
            return "Blorp successfully injected into galaxy " + galaxy.galaxyName + ".";
        }

        public void GenerateScraps(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            // Scraps is a malfunctioning service drone who "repairs" ships in Ring 0
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");

            // Get Ring 0 sectors for Scraps' patrol area
            string jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0", npcUser);
            List<Sector> sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            
            if (sectors.Count == 0)
            {
                // Fallback to rings 0,1 if ring 0 has no sectors
                jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0,1", npcUser);
                sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            }

            if (sectors.Count == 0)
            {
                return;
            }

            sectors = sectors.OrderBy(x => rnd.Next()).ToList();
            Sector startingSector = sectors.First();

            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, Constants.SCRAPS_NAME, Constants.SCRAPS_SHIP_NAME, galaxy.password, true, true, null, false);

            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.SCRAPS_NAME);
            player.locationType = LocationType.Core; player.currentSectorNumber = startingSector.sectorNumber;
            player.npc = true;
            player.isAlien = false;
            player.experience = 10000; // Service drones accumulate experience from all their "repairs"
            player.alignment = 0;      // Neutral - just doing its malfunctioning job
            Player.SavePlayer(player);

            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = startingSector.sectorNumber;
            player.CurrentShip.shipName = Constants.SCRAPS_SHIP_NAME;

            var cache = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            if (cache.shipClasses.ContainsKey(Constants.SCRAPS_SHIP_CLASS))
            {
                player.CurrentShip.shipClass = cache.shipClasses[Constants.SCRAPS_SHIP_CLASS];
                player.CurrentShip.shipClassKey = Constants.SCRAPS_SHIP_CLASS;
                player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
                player.CurrentShip.fighters = player.CurrentShip.shipClass.maxFighters;
                player.CurrentShip.shields = player.CurrentShip.shipClass.maxShields;
            }
            player.CurrentShip.credits = 0; // Scraps has no credits
            player.CurrentShip.password = Guid.NewGuid().ToString();
            player.CurrentShip.npcFaction = (int)Ship.FACTION_SCRAPS;
            player.CurrentShip.npcRole = (int)Ship.ROLE_ROAMING_HOSTILE;
            Ship.SaveShip(player.CurrentShip);
        }

        /// <summary>
        /// Injects Scraps into an existing galaxy without requiring a database reset.
        /// Call this to add Scraps to a galaxy that was created before Scraps was implemented.
        /// </summary>
        public String InjectScraps(long galaxyID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;

            // Check if Scraps already exists in this galaxy
            Player existingScraps = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.SCRAPS_NAME);
            if (existingScraps != null)
            {
                return "Scraps already exists in this galaxy.";
            }

            Random rnd = SectorumApp.Instance.GetRandom();
            GenerateScraps(galaxyCache, galaxy, rnd);

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Scraps injected into galaxy.");
            return "Scraps successfully injected into galaxy " + galaxy.galaxyName + ".";
        }

        public void GeneratePolice(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            List<String> policeShipClasses = new List<string> { "imperialcruiser" };

            string jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0,1", npcUser);
            List<Sector> sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            sectors = sectors.OrderBy(x => rnd.Next()).ToList();
            int sectorIndex = 0;

            for (int i = 0; i < 10; i++)
            {
                if (sectorIndex >= sectors.Count) break;
                int randomClassIndex = rnd.Next(policeShipClasses.Count);
                galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, "Police (" + Constants.POLICE_NAMES[i] + ")", Constants.POLICE_SHIP_NAMES[i], galaxy.password, true, true, null, false);
                Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Police (" + Constants.POLICE_NAMES[i] + ")");
                Sector randomSector = sectors[sectorIndex++];
                player.locationType = LocationType.Core; player.currentSectorNumber = randomSector.sectorNumber;
                player.npc = true;
                player.isAlien = false;
                player.experience = rnd.Next(20000) + 10000;
                player.alignment = rnd.Next(20000) + 10000;
                Player.SavePlayer(player);
                player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = randomSector.sectorNumber;
                player.CurrentShip.shipName = Constants.POLICE_SHIP_NAMES[i];
                
                var cache = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
                string shipClassKey = policeShipClasses[randomClassIndex];
                if (cache.shipClasses.ContainsKey(shipClassKey))
                {
                    player.CurrentShip.shipClass = cache.shipClasses[shipClassKey];
                    player.CurrentShip.shipClassKey = shipClassKey;
                    player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
                    player.CurrentShip.fighters = player.CurrentShip.shipClass.maxFighters;
                    player.CurrentShip.shields = player.CurrentShip.shipClass.maxShields;
                }
                player.CurrentShip.credits = 0;
                Ship.SaveShip(player.CurrentShip);
            }
        }

        public void GeneratePoliceShip(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd, Sector sector)
        {
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            List<String> policeShipClasses = new List<string> { "imperialcruiser" };

            int i = rnd.Next(Constants.POLICE_NAMES.Count);

            int randomClassIndex = rnd.Next(policeShipClasses.Count);
            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, "Police (" + Constants.POLICE_NAMES[i] + ")", Constants.POLICE_SHIP_NAMES[i], galaxy.password, true, true, null, false);
            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Police (" + Constants.POLICE_NAMES[i] + ")");
            Sector randomSector = sector;
            player.locationType = LocationType.Core; player.currentSectorNumber = randomSector.sectorNumber;
            player.npc = true;
            player.isAlien = false;
            player.experience = rnd.Next(20000) + 10000;
            player.alignment = rnd.Next(20000) + 10000;
            Player.SavePlayer(player);
            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = randomSector.sectorNumber;
            player.CurrentShip.shipName = Constants.POLICE_SHIP_NAMES[i];
            //player.CurrentShip.shipClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID).shipClasses[policeShipClasses[randomClassIndex]];
            player.CurrentShip.shipClassKey = policeShipClasses[randomClassIndex];
            player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
            player.CurrentShip.fighters = player.CurrentShip.shipClass.maxFighters;
            player.CurrentShip.shields = player.CurrentShip.shipClass.maxShields;
            player.CurrentShip.credits = 0;
            player.CurrentShip.npcFaction = (int)Ship.FACTION_POLICE;
            player.CurrentShip.npcRole = (int)Ship.ROLE_ROAMING_HOSTILE;
            Ship.SaveShip(player.CurrentShip);
        }

        public void GeneratePirates(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {   
            galaxyManager.hostilePopulationService.ReconcilePirates(galaxy, rnd, false);
        }

        public void GeneratePirate(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd, int idx, int sn)
        {
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            List<String> pirateShipClasses = new List<string> { "nebulasprinter", "galacticmarauder", "huntsman", "wayfarer" };

            String pname = "";
            String sname = "";

            if (idx >= 0)
            {
                pname = Constants.ALIEN_PIRATE_NAMES[idx];
                sname = Constants.ALIEN_PIRATE_SHIP_NAMES[idx];
            }
            else
            {
                String n1 = Constants.ALIEN_PIRATE_NAMES[rnd.Next(Constants.ALIEN_PIRATE_NAMES.Count)];
                String n2 = Constants.ALIEN_PIRATE_NAMES[rnd.Next(Constants.ALIEN_PIRATE_NAMES.Count)];
                pname = n1.Split(' ')[0] + " " + n2.Split(' ')[1];

                String s1 = Constants.ALIEN_PIRATE_SHIP_NAMES[rnd.Next(Constants.ALIEN_PIRATE_SHIP_NAMES.Count)];
                String s2 = Constants.ALIEN_PIRATE_SHIP_NAMES[rnd.Next(Constants.ALIEN_PIRATE_SHIP_NAMES.Count)];
                String s3 = Constants.ALIEN_PIRATE_SHIP_NAMES[rnd.Next(Constants.ALIEN_PIRATE_SHIP_NAMES.Count)];
                sname = s1.Split(' ')[0] + " " + s2.Split(' ')[1] + " " + s2.Split(' ')[2];
            }

            int randomClassIndex = rnd.Next(pirateShipClasses.Count);
            galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, "Pirate (" + pname + ")", sname, galaxy.password, true, true, null, false);
            Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Pirate (" + pname + ")");
            Sector randomSector = sn > 0 ? galaxyManager.sectorOps.GetSector(galaxy.galaxyID, sn) : galaxyManager.sectorOps.GetRandomSector(galaxy, 1, true, true, true);
            player.locationType = LocationType.Core; player.currentSectorNumber = randomSector.sectorNumber;
            player.npc = true;
            player.isAlien = false;
            player.experience = rnd.Next(1000) + 10;
            player.alignment = (rnd.Next(1000) + 10) * -1;
            Player.SavePlayer(player);
            player.CurrentShip.locationType = LocationType.Core; player.CurrentShip.currentSectorNumber = randomSector.sectorNumber;
            player.CurrentShip.shipName = sname;
            var cache = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            string shipClassKey = pirateShipClasses[randomClassIndex];
            if (cache.shipClasses.ContainsKey(shipClassKey))
            {
                player.CurrentShip.shipClass = cache.shipClasses[shipClassKey];
                player.CurrentShip.shipClassKey = shipClassKey;
                player.CurrentShip.totalHolds = player.CurrentShip.shipClass.maxHolds;
                player.CurrentShip.fighters = rnd.Next(10, player.CurrentShip.shipClass.maxFighters + 1);
                player.CurrentShip.shields = rnd.Next(10, player.CurrentShip.shipClass.maxShields + 1);
            }
            player.CurrentShip.credits = rnd.Next(5000) + 300;
            player.CurrentShip.npcRole = (int)Ship.ROLE_ROAMING_HOSTILE;
            player.CurrentShip.npcFaction = (int)Ship.FACTION_PIRATE;
            Ship.SaveShip(player.CurrentShip);
        }

        private int GetPlanetsPerGalaxyScatterPct(Galaxy galaxy)
        {
            if (galaxy.properties.ContainsKey("planetsPerGalaxyPct"))
            {
                int pct = galaxy.GetIntProperty("planetsPerGalaxyPct", 1);
                if (pct < 0)
                {
                    pct = 0;
                }
                else if (pct > 100)
                {
                    pct = 100;
                }

                return pct;
            }

            // Legacy numberOfPlanets was an unused absolute count (often 2000); treat 1-100 as percent if present.
            int legacy = galaxy.GetIntProperty("numberOfPlanets");
            if (legacy > 0 && legacy <= 100)
            {
                return legacy;
            }

            return 1;
        }

        private void GeneratePlanets(GalaxyCache galaxyCache, Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd)
        {
            // create planet TERRA in sector 1
            Planet planet = Planet.GeneratePlanet(galaxy.galaxyID, 1, rnd, "TERRA", "M");
            if (galaxyCache.planetClasses.ContainsKey("M"))
            {
                planet.planetClass = galaxyCache.planetClasses["M"];
            }
            planet.unassignedColonists = galaxy.GetIntProperty("terraStartingPopulation");
            sectorMap[1].planets.Add(planet);
            Sector.SaveSector(sectorMap[1]);
            Planet.SavePlanet(planet);

            int planetsPerGalaxyPct = GetPlanetsPerGalaxyScatterPct(galaxy);

            List<Sector> allSectors = sectorMap.Values.ToList();
            allSectors = ListUtil.Shuffle(allSectors, rnd);

            foreach (Sector sector in allSectors)
            {
                if (sector.territoryID == 1)
                {
                    continue;
                }

                if (planetsPerGalaxyPct > 0 && rnd.Next(100) < planetsPerGalaxyPct)
                {
                    planet = Planet.GeneratePlanet(galaxy.galaxyID, sector.sectorNumber, rnd);
                    if (galaxyCache.planetClasses.ContainsKey(planet.planetClassKey))
                    {
                        planet.planetClass = galaxyCache.planetClasses[planet.planetClassKey];
                    }
                    sectorMap[sector.sectorNumber].planets.Add(planet);
                    Sector.SaveSector(sectorMap[sector.sectorNumber]);
                    Planet.SavePlanet(planet);
                }                
            }
        }

        private String ReserveUniquePortName(String portName, ISet<String> usedPortNames)
        {
            portName = portName.Trim().ToUpper();

            if (!usedPortNames.Contains(portName))
            {
                usedPortNames.Add(portName);
                return portName;
            }

            int suffix = 2;
            String uniqueName = "";
            do
            {
                uniqueName = portName + " #" + suffix;
                suffix++;
            } while (usedPortNames.Contains(uniqueName));

            usedPortNames.Add(uniqueName);
            return uniqueName;
        }

        private void GeneratePorts(Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd, ISet<String> usedPortNames)
        {
            List<Sector> sectors = sectorMap.Values.ToList();

            // create CLASS-0 port TERRA SPACEPORT in sector 1
            Port port = Port.GeneratePort(galaxy.galaxyID, 1, rnd, "TERRA SPACEPORT", Constants.PORT_TYPE_CLASS_0);
            usedPortNames.Add(port.portName);
            Port.SavePort(port);

            sectorMap[1].port = port;
            sectorMap[1].hasPort = true;
            sectorMap[1].portID = port.portID;
            sectorMap[1].portType = port.portType;
            sectorMap[1].portClassification = port.portClassification;
            Sector.SaveSector(sectorMap[1]);

            // put next CLASS 0 IN ring 2-3, next one 4-5, next one 6-7, etc...
            for (int i = 2; i < 100; i++)
            {
                int minRing = (i * 2);
                int maxRing = minRing + 1;

                int ringToUse = 0;

                if (minRing <= galaxy.maxRings && maxRing <= galaxy.maxRings)
                {
                    ringToUse = rnd.Next(2) == 0 ? minRing : maxRing;
                }
                else if (minRing <= galaxy.maxRings)
                {
                    ringToUse = minRing;
                }
                else
                {
                    break;
                }

                sectors = ListUtil.Shuffle(sectors, rnd);

                foreach (Sector sector in sectors)
                {
                    if (sector.ring == ringToUse && sector.territoryID == 0 && sector.portID == 0 && sector.planets.Count == 0)
                    {
                        // create CLASS-0 port in sector
                        port = Port.GeneratePort(galaxy.galaxyID, sector.sectorNumber, rnd, ReserveUniquePortName(NameUtil.GetPlanetName(rnd) + " SPACEPORT", usedPortNames), Constants.PORT_TYPE_CLASS_0);
                        Port.SavePort(port);

                        sectorMap[sector.sectorNumber].port = port;
                        sectorMap[sector.sectorNumber].hasPort = true;
                        sectorMap[sector.sectorNumber].portID = port.portID;
                        sectorMap[sector.sectorNumber].portType = port.portType;
                        sectorMap[sector.sectorNumber].portClassification = port.portClassification;
                        sectorMap[sector.sectorNumber].territoryID = 1;
                        Sector.SaveSector(sectorMap[sector.sectorNumber]);

                        break;
                    }
                }
            }
            


            int ghSn = rnd.Next(2, 10);

            // create port GALACTIC HUB in sector 2-10
            port = Port.GeneratePort(galaxy.galaxyID, ghSn, rnd, "GALACTIC HUB", Constants.PORT_TYPE_STARDOCK);
            usedPortNames.Add(port.portName);
            Port.SavePort(port);

            sectorMap[ghSn].port = port;
            sectorMap[ghSn].hasPort = true;
            sectorMap[ghSn].portID = port.portID;
            sectorMap[ghSn].portType = port.portType;
            sectorMap[ghSn].portClassification = port.portClassification;
            sectorMap[ghSn].eligibleForExTurn = true;

            Sector.SaveSector(sectorMap[ghSn]);

            sectors = ListUtil.Shuffle(sectors, rnd);

            // generate ports up to the specified number for the galaxy
            for (int x = 0; x < galaxy.GetIntProperty("numberOfPorts"); x++)
            {
                Sector portSector = sectors.First();

                if (portSector.sectorNumber == 1 || portSector.hasPort)
                {
                    sectors.RemoveAt(0);
                    x--;
                    continue;
                }

                port = Port.GeneratePort(galaxy.galaxyID, portSector.sectorNumber, rnd, NameUtil.GetPortName(rnd, usedPortNames));
                Port.SavePort(port);

                portSector.port = port;
                portSector.hasPort = true;
                portSector.portID = port.portID;
                portSector.portType = port.portType;
                portSector.portClassification = port.portClassification;

                Sector.SaveSector(portSector);                
            }

            int portsInFedSpace = 0;
            for (int sn = 1; sn <= 10; sn++)
            {
                if (sectorMap[sn].hasPort)
                {
                    portsInFedSpace++;
                }
            }

            List<int> fedSectors = new List<int> { 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            fedSectors = ListUtil.Shuffle(fedSectors, rnd);

            for (int x = portsInFedSpace; x <= 5; x++)
            {
                int targetSn = 0;

                foreach (int sn in fedSectors)
                {
                    Sector portSector = sectorMap[sn];

                    if (!portSector.hasPort)
                    {
                        targetSn = sn;
                        break;
                    }
                }



                if (targetSn > 0)
                {
                    Sector portSector = sectorMap[targetSn];

                    port = Port.GeneratePort(galaxy.galaxyID, portSector.sectorNumber, rnd, NameUtil.GetPortName(rnd, usedPortNames));

                    Port.SavePort(port);

                    portSector.port = port;
                    portSector.hasPort = true;
                    portSector.portID = port.portID;
                    portSector.portType = port.portType;
                    portSector.portClassification = port.portClassification;

                    Sector.SaveSector(portSector);
                }
            }
        }

        private void GenerateRepoDepot(Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd, ISet<String> usedPortNames)
        {
            // Find a random empty sector in Ring 1 for Lenny's Repo Depot
            List<Sector> sectors = sectorMap.Values.ToList();
            sectors = ListUtil.Shuffle(sectors, rnd);

            foreach (Sector sector in sectors)
            {
                if (sector.ring == 1 && sector.territoryID == 0 && sector.portID == 0 && sector.sectorNumber > 10)
                {
                    // Create the Repo Depot port
                    Port port = Port.GeneratePort(galaxy.galaxyID, sector.sectorNumber, rnd, "LENNY'S REPO DEPOT", Constants.PORT_TYPE_REPO_DEPOT);
                    usedPortNames.Add(port.portName);
                    Port.SavePort(port);

                    sectorMap[sector.sectorNumber].port = port;
                    sectorMap[sector.sectorNumber].hasPort = true;
                    sectorMap[sector.sectorNumber].portID = port.portID;
                    sectorMap[sector.sectorNumber].portType = port.portType;
                    sectorMap[sector.sectorNumber].portClassification = port.portClassification;
                    Sector.SaveSector(sectorMap[sector.sectorNumber]);

                    break;
                }
            }
        }

        /// <summary>
        /// Injects Lenny's Repo Depot into an existing galaxy without requiring a database reset.
        /// Call this to add the Repo Depot to a galaxy that was created before it was implemented.
        /// </summary>
        public String InjectRepoDepot(long galaxyID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;

            // Check if Repo Depot already exists
            foreach (Sector sector in galaxyCache.sectors.Values)
            {
                if (sector.hasPort && sector.portType == Constants.PORT_TYPE_REPO_DEPOT)
                {
                    return "Lenny's Repo Depot already exists in this galaxy.";
                }
            }

            Random rnd = SectorumApp.Instance.GetRandom();

            // Find a random empty sector in Ring 1
            List<Sector> sectors = galaxyCache.sectors.Values.ToList();
            sectors = sectors.OrderBy(x => rnd.Next()).ToList();

            foreach (Sector sector in sectors)
            {
                if (sector.ring == 1 && sector.territoryID == 0 && sector.portID == 0 && sector.sectorNumber > 10)
                {
                    // Create the Repo Depot port
                    Port port = Port.GeneratePort(galaxy.galaxyID, sector.sectorNumber, rnd, "LENNY'S REPO DEPOT", Constants.PORT_TYPE_REPO_DEPOT);
                    Port.SavePort(port);

                    sector.port = port;
                    sector.hasPort = true;
                    sector.portID = port.portID;
                    sector.portType = port.portType;
                    sector.portClassification = port.portClassification;
                    Sector.SaveSector(sector);

                    galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Lenny's Repo Depot injected into sector " + sector.sectorNumber + ".");
                    return "Lenny's Repo Depot successfully injected into sector " + sector.sectorNumber + " of galaxy " + galaxy.galaxyName + ".";
                }
            }

            return "Could not find a suitable sector for Lenny's Repo Depot.";
        }

        private void GenerateArtifactExchange(Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd, ISet<String> usedPortNames)
        {
            List<Sector> sectors = sectorMap.Values.ToList();
            sectors = ListUtil.Shuffle(sectors, rnd);

            int exchangesPlaced = 0;
            int nameIndex = 0;

            foreach (Sector sector in sectors)
            {
                if (sector.ring >= 2 && sector.territoryID == 0 && sector.portID == 0 && sector.sectorNumber > 10)
                {
                    string portName = Constants.ARTIFACT_EXCHANGE_NAMES[nameIndex];
                    Port port = Port.GeneratePort(galaxy.galaxyID, sector.sectorNumber, rnd, portName, Constants.PORT_TYPE_ARTIFACT_EXCHANGE);
                    usedPortNames.Add(port.portName);
                    Port.SavePort(port);

                    sectorMap[sector.sectorNumber].port = port;
                    sectorMap[sector.sectorNumber].hasPort = true;
                    sectorMap[sector.sectorNumber].portID = port.portID;
                    sectorMap[sector.sectorNumber].portType = port.portType;
                    sectorMap[sector.sectorNumber].portClassification = port.portClassification;
                    Sector.SaveSector(sectorMap[sector.sectorNumber]);

                    exchangesPlaced++;
                    nameIndex++;

                    if (exchangesPlaced >= 2)
                    {
                        break;
                    }
                }
            }
        }

        private void GenerateVoidMarket(Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd, ISet<String> usedPortNames)
        {
            List<Sector> sectors = sectorMap.Values.ToList();
            sectors = ListUtil.Shuffle(sectors, rnd);

            int marketsPlaced = 0;
            int numToPlace = rnd.Next(Constants.VOID_MARKET_MIN_PER_GALAXY, Constants.VOID_MARKET_MAX_PER_GALAXY + 1);

            foreach (Sector sector in sectors)
            {
                if (sector.ring >= Constants.VOID_MARKET_MIN_RING && sector.territoryID == 0 && sector.portID == 0 && sector.sectorNumber > 10)
                {
                    Port port = Port.GeneratePort(galaxy.galaxyID, sector.sectorNumber, rnd, "THE VOID MARKET", Constants.PORT_TYPE_VOID_MARKET);
                    usedPortNames.Add(port.portName);
                    Port.SavePort(port);

                    sectorMap[sector.sectorNumber].port = port;
                    sectorMap[sector.sectorNumber].hasPort = true;
                    sectorMap[sector.sectorNumber].portID = port.portID;
                    sectorMap[sector.sectorNumber].portType = port.portType;
                    sectorMap[sector.sectorNumber].portClassification = port.portClassification;
                    Sector.SaveSector(sectorMap[sector.sectorNumber]);

                    marketsPlaced++;

                    if (marketsPlaced >= numToPlace)
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Injects Artifact Exchange port(s) into an existing galaxy without requiring a database reset.
        /// </summary>
        public String InjectArtifactExchange(long galaxyID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;


            // Check if any Artifact Exchange already exists
            int existingCount = 0;
            foreach (Sector sector in galaxyCache.sectors.Values)
            {
                if (sector.hasPort && sector.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE)
                {
                    existingCount++;
                }
            }

            if (existingCount >= 2)
            {
                return "Artifact Exchange ports already exist in this galaxy (" + existingCount + " found).";
            }

            Random rnd = SectorumApp.Instance.GetRandom();
            int toPlace = 2 - existingCount;
            int nameIndex = existingCount;
            int placed = 0;

            List<Sector> sectors = galaxyCache.sectors.Values.ToList();
            sectors = sectors.OrderBy(x => rnd.Next()).ToList();

            foreach (Sector sector in sectors)
            {
                if (sector.ring >= 2 && sector.territoryID == 0 && sector.portID == 0 && sector.sectorNumber > 10)
                {
                    string portName = Constants.ARTIFACT_EXCHANGE_NAMES[nameIndex];
                    Port port = Port.GeneratePort(galaxy.galaxyID, sector.sectorNumber, rnd, portName, Constants.PORT_TYPE_ARTIFACT_EXCHANGE);
                    Port.SavePort(port);

                    sector.port = port;
                    sector.hasPort = true;
                    sector.portID = port.portID;
                    sector.portType = port.portType;
                    sector.portClassification = port.portClassification;
                    Sector.SaveSector(sector);

                    galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, portName + " injected into sector " + sector.sectorNumber + ".");

                    placed++;
                    nameIndex++;

                    if (placed >= toPlace)
                    {
                        break;
                    }
                }
            }

            if (placed > 0)
            {
                return placed + " Artifact Exchange port(s) successfully injected into galaxy " + galaxy.galaxyName + ".";
            }

            return "Could not find suitable sectors for Artifact Exchange ports.";
        }

        private void GenerateAliens(GalaxyCache galaxyCache, Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd) 
        {
            List<AlienClass> alienClasses = galaxyCache.alienClasses.Values.ToList();

            // create the npc alien players
            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");

            Dictionary<String, Player> alienPlayers = new Dictionary<string, Player>();

            foreach (AlienClass alienClass in alienClasses)
            {

                galaxyManager.galaxyOps.JoinGalaxy(galaxy.galaxyID, npcUser.userID, "Alien (" + alienClass.alienClassName + ")", "", galaxy.password, true, false, null, false);

                Player player = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Alien (" + alienClass.alienClassName + ")");
                player.locationType = LocationType.Core; player.currentSectorNumber = -1;
                player.npc = true;
                player.isAlien = true;
                player.alienClass = alienClass.alienClassKey.ToLower();
                player.experience = 1000;
                player.alignment = alienClass.IsGood ? 1000 : alienClass.IsEvil ? -1000 : 0;
                Player.SavePlayer(player);

                alienPlayers[alienClass.alienClassKey] = player;
            }

            // create the alien homeworlds
            Dictionary<String, int> alienGalaxyBoxes = new Dictionary<string, int>();
            Dictionary<String, int> alienHomeworldSectorNumbers = new Dictionary<string, int>();

            List<Sector> allSectors = sectorMap.Values.ToList();
            allSectors = ListUtil.Shuffle(allSectors, rnd);

            List<int> usedGalaxyBoxes = new List<int>();
            List<int> usedHomeworldSectorNumbers = new List<int>();
            List<int> sectorsWithAlienStuff = new List<int>();

            foreach (AlienClass alienClass in alienClasses)
            {
                foreach (Sector sector in allSectors)
                {
                    if (sector.ring <= 2)
                    {
                        continue;
                    }

                    if (usedGalaxyBoxes.Contains(sector.galaxyBoxID))
                    {
                        continue;
                    }

                    if (usedHomeworldSectorNumbers.Contains(sector.sectorNumber))
                    {
                        continue;
                    }

                    if (sector.planets.Count > 0)
                    {
                        continue;
                    }

                    sector.homeSector = true;
                    Sector.SaveSector(sector);

                    usedGalaxyBoxes.Add(sector.galaxyBoxID);
                    usedHomeworldSectorNumbers.Add(sector.sectorNumber);

                    alienGalaxyBoxes[alienClass.alienClassKey] = sector.galaxyBoxID;
                    alienHomeworldSectorNumbers[alienClass.alienClassKey] = sector.sectorNumber;

                    break;
                }
            }

            // now that we've found all the home sectors, claim territories
            foreach (AlienClass alienClass in alienClasses)
            {
                int galaxyBoxID = alienGalaxyBoxes[alienClass.alienClassKey];
                int homeSectorNumber = alienHomeworldSectorNumbers[alienClass.alienClassKey];
                Player player = alienPlayers[alienClass.alienClassKey];

                Planet homeworld = Planet.GeneratePlanet(galaxy.galaxyID, homeSectorNumber, rnd, "", alienClass.homeworldClass);
                homeworld.citadelLevel = 6;
                homeworld.fuel = 50000;
                homeworld.organics = 50000;
                homeworld.equipment = 50000;
                homeworld.colonistsOnFuel = 50000;
                homeworld.colonistsOnOrganics = 50000;
                homeworld.colonistsOnEquipment = 50000;
                homeworld.unassignedColonists = 100000;
                homeworld.treasury = 10000000;
                homeworld.fighters = 100000;
                homeworld.planetaryShields = 1000;
                homeworld.isHomeworld = true;
                homeworld.alienClassKey = alienClass.alienClassKey;
                homeworld.owningPlayerID = player.playerID;
                homeworld.ionCannonSectorPct = 0;
                Planet.SavePlanet(homeworld);

                alienClass.homeworldName = homeworld.planetName;
                alienClass.homeworldSectorNumber = homeSectorNumber;
                alienClass.homeworldPlanetID = homeworld.planetID;

                foreach (Sector sector in allSectors)
                {
                    if (sector.galaxyBoxID == galaxyBoxID)
                    {
                        sector.territoryID = alienClass.alienClassType;
                        Sector.SaveSector(sector);

                        if (rnd.Next(100) < 50)
                        {
                            for (int i = 0; i < rnd.Next(3); i++)
                            {
                                Planet planet = Planet.GeneratePlanet(galaxy.galaxyID, sector.sectorNumber, rnd);
                                if (galaxyCache.planetClasses.ContainsKey(planet.planetClassKey))
                                {
                                    planet.planetClass = galaxyCache.planetClasses[planet.planetClassKey];
                                }
                                planet.citadelLevel = rnd.Next(6);

                                // Scale resources to planet class maximums, increasing with citadel level
                                if (planet.planetClass != null)
                                {
                                    double resourcePct = 0.05 + (planet.citadelLevel * 0.10); // L1=15%, L2=25%, L3=35%, L4=45%, L5=55%
                                    planet.fuel = (int)(planet.planetClass.maxFuel * resourcePct * (0.5 + rnd.NextDouble()));
                                    planet.organics = (int)(planet.planetClass.maxOrganics * resourcePct * (0.5 + rnd.NextDouble()));
                                    planet.equipment = (int)(planet.planetClass.maxEquipment * resourcePct * (0.5 + rnd.NextDouble()));

                                    // Cap colonists to planet class limits
                                    int colonistCapPerPool = Math.Max(500, (planet.citadelLevel + 1) * 2500);
                                    planet.colonistsOnFuel = rnd.Next(Math.Min(colonistCapPerPool, planet.planetClass.maxColonistsForFuel));
                                    planet.colonistsOnOrganics = rnd.Next(Math.Min(colonistCapPerPool, planet.planetClass.maxColonistsForOrganics));
                                    planet.colonistsOnEquipment = rnd.Next(Math.Min(colonistCapPerPool, planet.planetClass.maxColonistsForEquipment));
                                    int assignedTotal = planet.colonistsOnFuel + planet.colonistsOnOrganics + planet.colonistsOnEquipment;
                                    int maxUnassigned = Math.Max(0, planet.planetClass.maxColonists - assignedTotal);
                                    planet.unassignedColonists = rnd.Next(Math.Max(1, Math.Min(colonistCapPerPool, maxUnassigned)));
                                }
                                else
                                {
                                    planet.fuel = rnd.Next(1000) * planet.citadelLevel;
                                    planet.organics = rnd.Next(1000) * planet.citadelLevel;
                                    planet.equipment = rnd.Next(1000) * planet.citadelLevel;
                                    int colonistCapPerPool = Math.Max(500, (planet.citadelLevel + 1) * 2500);
                                    planet.colonistsOnFuel = rnd.Next(colonistCapPerPool);
                                    planet.colonistsOnOrganics = rnd.Next(colonistCapPerPool);
                                    planet.colonistsOnEquipment = rnd.Next(colonistCapPerPool);
                                    planet.unassignedColonists = rnd.Next(colonistCapPerPool);
                                }
                                planet.treasury = rnd.Next(30000) * planet.citadelLevel;
                                planet.fighters = rnd.Next(1000) * planet.citadelLevel;
                                planet.planetaryShields = rnd.Next(100) * planet.citadelLevel;
                                planet.owningPlayerID = player.playerID;
                                planet.ionCannonSectorPct = 0;
                                Planet.SavePlanet(planet);
                            }
                        }

                        int defenseRnd = rnd.Next(3);
                        if (defenseRnd == 0 || sector.homeSector)
                        {
                            if (rnd.Next(100) < 66 || sector.homeSector)
                            {
                                SectorItem si = new SectorItem();
                                si.galaxyID = galaxy.galaxyID;
                                si.sectorNumber = sector.sectorNumber;
                                si.itemKey = "fighters";
                                si.owningPlayerID = player.playerID;
                                si.owningPlayerName = player.playerName;
                                si.owningCorporationName = "";
                                if (alienClass.isAggressive)
                                {
                                    si.itemCount = rnd.Next(sector.homeSector ? 5000 : 1000) + 1 + (sector.homeSector ? 1500 : 100);
                                }
                                else if (alienClass.isPassive)
                                {
                                    si.itemCount = rnd.Next(sector.homeSector ? 1000 : 200) + 1 + (sector.homeSector ? 300 : 20);
                                }
                                else
                                {
                                    si.itemCount = rnd.Next(sector.homeSector ? 2000 : 400) + 1 + (sector.homeSector ? 600 : 40);
                                }

                                si.damagedCount = 0;
                                si.itemData = "personal|" + (alienClass.isAggressive ? "offensive" : alienClass.isPassive ? "defensive" : "toll");
                                si.deployDate = DateTime.Now;
                                SectorItem.SaveSectorItem(si);

                                sectorsWithAlienStuff.Add(sector.sectorNumber);
                            }

                            if (sector.homeSector)
                            {
                                galaxyManager.alienOps.CreateAlienShip(galaxyCache, galaxy, player, alienClass, sector, rnd, (int)Ship.ROLE_HOMEWORLD_DEFENSE);
                                galaxyManager.alienOps.CreateAlienShip(galaxyCache, galaxy, player, alienClass, sector, rnd, (int)Ship.ROLE_HOMEWORLD_DEFENSE);

                                sectorsWithAlienStuff.Add(sector.sectorNumber);
                            }
                        }
                        else if (defenseRnd == 1)
                        {
                            // Only place sentry mines in homeworld sectors to keep exploration safe for new players
                            if (sector.homeSector)
                            {
                                CreateSentryMines(galaxyCache, galaxy, player, alienClass, sector, rnd);
                                sectorsWithAlienStuff.Add(sector.sectorNumber);
                            }
                        }
                        else if (defenseRnd == 2)
                        {
                            List<int> numberOfShipsToAdd = new List<int>();
                            numberOfShipsToAdd.Add(0);
                            numberOfShipsToAdd.Add(1);
                            numberOfShipsToAdd.Add(1);

                            if (alienClass.isAggressive)
                            {
                                numberOfShipsToAdd.Add(2);
                                numberOfShipsToAdd.Add(2);
                            }
                            else if (!alienClass.isPassive)
                            {
                                numberOfShipsToAdd.Add(2);
                            }

                            numberOfShipsToAdd = ListUtil.Shuffle(numberOfShipsToAdd, rnd);

                            for (int i = 0; i < numberOfShipsToAdd[0]; i++)
                            {
                                galaxyManager.alienOps.CreateAlienShip(galaxyCache, galaxy, player, alienClass, sector, rnd, (int)Ship.ROLE_HOMEWORLD_DEFENSE);
                            }

                            sectorsWithAlienStuff.Add(sector.sectorNumber);
                        }
                    }
                    else
                    {
                        if (sector.ring > 0 && sector.territoryID == 0 && !alienGalaxyBoxes.Values.Contains(sector.galaxyBoxID) && !sectorsWithAlienStuff.Contains(sector.sectorNumber))
                        {
                            double baseChance = galaxy.GetDoubleProperty("alienRandomShipBasePct");

                            if (alienClass.wandersMap)
                            {
                                if (alienClass.isAggressive)
                                {
                                    baseChance *= 15.0;
                                }
                                else if (alienClass.isPassive)
                                {
                                    baseChance *= 3.0;
                                }
                                else
                                {
                                    baseChance *= 6.0;
                                }
                            }
                            else
                            {
                                if (alienClass.isAggressive)
                                {
                                    baseChance *= 6.0;
                                }
                                else if (alienClass.isPassive)
                                {
                                    baseChance *=  2.0;
                                }
                                else
                                {
                                    baseChance *= 3.0;
                                }
                            }

                            if (rnd.NextDouble() < baseChance)
                            {                                
                                sectorsWithAlienStuff.Add(sector.sectorNumber);

                                int stuffRnd = rnd.Next(100);

                                if (stuffRnd < 20)
                                {
                                    // Skip sentry mines outside alien territory - only place them in homeworld sectors
                                    // This keeps exploration safe for new players
                                    CreateTollFighters(galaxyCache, galaxy, player, alienClass, sector, rnd);
                                }
                                else if (stuffRnd < 40)
                                {
                                    CreateTollFighters(galaxyCache, galaxy, player, alienClass, sector, rnd);
                                }
                                else
                                {
                                    // Roaming aliens are now generated via density target reconciliation below
                                }
                            }
                        }
                    }
                }
            }


            // now assign random desired goods to each
            bool validArtifactAssignments = true;

            do
            {
                validArtifactAssignments = true;
                Dictionary<String, int> purchaserDict = new Dictionary<string, int>();

                foreach (AlienClass alienClass in alienClasses)
                {
                    String buyerPossibilities = "12223";
                    int numberOfBuyers = Convert.ToInt32(buyerPossibilities.Substring(rnd.Next(buyerPossibilities.Length), 1));

                    List<String> buyers = new List<string>();

                    for (int i = 0; i < numberOfBuyers; i++)
                    {
                        String buyer = alienClasses[rnd.Next(alienClasses.Count)].alienClassKey;

                        if (buyer != alienClass.alienClassKey && !buyers.Contains(buyer))
                        {
                            buyers.Add(buyer);

                            if (purchaserDict.ContainsKey(buyer))
                            {
                                purchaserDict[buyer] += 1;
                            }
                            else
                            {
                                purchaserDict[buyer] = 1;
                            }
                        }
                        else
                        {
                            i--;
                        }
                    }

                    alienClass.artifactBuyers = string.Join(",", buyers);
                }

                foreach (AlienClass alienClass in alienClasses)
                {
                    if (purchaserDict.ContainsKey(alienClass.alienClassKey))
                    {
                        if (purchaserDict[alienClass.alienClassKey] > 3 || purchaserDict[alienClass.alienClassKey] == 0)
                        {
                            validArtifactAssignments = false;
                        }
                    }
                    else
                    {
                        validArtifactAssignments = false;
                    }
                }

                if (validArtifactAssignments)
                {
                    foreach (AlienClass alienClass in alienClasses)
                    {
                        String artifactsWanted = "";

                        foreach (AlienClass alienClassInner in alienClasses)
                        {
                            if (alienClassInner.artifactBuyers.Contains(alienClass.alienClassKey))
                            {
                                if (artifactsWanted != "")
                                {
                                    artifactsWanted += ",";
                                }

                                artifactsWanted += alienClassInner.alienClassKey;
                            }
                        }

                        alienClass.artifactsWanted = artifactsWanted;
                    }
                }

            } while (!validArtifactAssignments);

            foreach (AlienClass alienClass in alienClasses)
            {
                AlienClass.SaveAlienClass(alienClass);
            }

            // Spawn the initial density-based roaming aliens
            galaxyManager.hostilePopulationService.ReconcileAliens(galaxy, rnd, false);
        }

        private void GenerateMissions(GalaxyCache galaxyCache, Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd)
        {
            // this section is where we add curated missions/quests/adventures
            List<Sector> allSectors = sectorMap.Values.ToList();
            allSectors = ListUtil.Shuffle(allSectors, rnd);

            // CAPRICA SIDE STORY
            // create CAPRICA
            foreach (Sector sector in allSectors)
            {
                if (sector.ring >= galaxy.maxRings && sector.territoryID == 0)
                {
                    sector.safeZone = true;

                    Planet planet = Planet.GeneratePlanet(galaxy.galaxyID, sector.sectorNumber, rnd, "CAPRICA", "M");
                    planet.npc = true;
                    planet.planetClass = galaxyCache.planetClasses["M"];
                    Planet.SavePlanet(planet);
                    sector.planets.Add(planet);                    

                    Sector.SaveSector(sector);                    

                    break;
                }
            }

            // caprica needs at most 7 beacons (1st to launch the quest, and then 3/3 to narrow down the position)
            Dictionary<int, Sector> chosenSectors = new Dictionary<int, Sector>();
            bool placementsValid = true;

            do
            {
               
                allSectors = ListUtil.Shuffle(allSectors, rnd);

                placementsValid = true;

                chosenSectors = new Dictionary<int, Sector>();

                for (int i = 0; i < 7; i++)
                {
                    foreach (Sector sector in allSectors)
                    {
                        if (sector.ring > 1 && sector.territoryID == 0 && sector.adventureType == "" && sector.planets.Count == 0 && !chosenSectors.ContainsKey(sector.sectorNumber))
                        {
                            chosenSectors[sector.sectorNumber] = sector;
                            break;
                        }
                    }
                }

                // we have 7 sectors; make sure that we have at least 1 in every quadrant of the galaxy (TL is 1, TR is 2, BR is 3, BL is 4), and at least 1 in 4 different rings
                List<int> quadrantsFound = new List<int>();
                List<int> ringsFound = new List<int>();

                foreach (Sector sector in chosenSectors.Values)
                {
                    int quadrant = 0;
                    int ring = sector.ring;

                    if (sector.col < galaxy.centerCol)
                    {
                        if (sector.row < galaxy.centerRow)
                        {
                            quadrant = 1;
                        }
                        else
                        {
                            quadrant = 4;
                        }
                    }
                    else
                    {
                        if (sector.row < galaxy.centerRow)
                        {
                            quadrant = 2;
                        }
                        else
                        {
                            quadrant = 3;
                        }
                    }

                    if (!quadrantsFound.Contains(quadrant))
                    {
                        quadrantsFound.Add(quadrant);
                    }
                    
                    if (!ringsFound.Contains(ring))
                    {
                        ringsFound.Add(ring);
                    }
                }

                int expectedRings = Math.Min(4, galaxy.maxRings - 1);
                if (expectedRings < 1) expectedRings = 1;

                if (quadrantsFound.Count < 4 || ringsFound.Count < expectedRings || ringsFound.IndexOf(2) == -1 || (galaxy.maxRings >= 3 && ringsFound.IndexOf(3) == -1))
                {
                    placementsValid = false;
                }                
            } while (!placementsValid);


            foreach (Sector sector in chosenSectors.Values)
            {
                SectorItem si = new SectorItem();

                si.galaxyID = galaxy.galaxyID;
                si.sectorNumber = sector.sectorNumber;
                si.itemKey = "custom";                
                si.itemCount = 1;
                si.itemData = "caprica";

                SectorItem.SaveSectorItem(si);

                sector.sectorItems.Add(si);
            }
        }

        private SectorItem CreateSentryMines(GalaxyCache galaxyCache, Galaxy galaxy, Player player, AlienClass alienClass, Sector sector, Random rnd)
        {
            SectorItem si = new SectorItem();
            si.galaxyID = galaxy.galaxyID;
            si.sectorNumber = sector.sectorNumber;
            si.itemKey = "itemSentryMine";
            si.owningPlayerID = player.playerID;
            si.owningPlayerName = player.playerName;
            si.owningCorporationName = "";
            if (alienClass.isAggressive)
            {
                si.itemCount = rnd.Next(sector.homeSector ? 50 : 20) + 1 + (sector.homeSector ? 49 : 20);
            }
            else if (alienClass.isPassive)
            {
                si.itemCount = rnd.Next(sector.homeSector ? 10 : 5) + 1 + (sector.homeSector ? 10 : 5);
            }
            else
            {
                si.itemCount = rnd.Next(sector.homeSector ? 25 : 10) + 1 + (sector.homeSector ? 25 : 10);
            }

            if (sector.territoryID == 0)
            {

                double ringPct = (sector.ring * 1.0) / (galaxy.maxRings * 1.0);
                if (ringPct <= .33)
                {
                    si.itemCount = Convert.ToInt32(si.itemCount * .5);
                }
                else if (ringPct >= .66)
                {
                    si.itemCount = Convert.ToInt32(si.itemCount * 2.0);
                }

                int maxMinesPerSector = galaxy.GetIntProperty("maxMinesPerSector");
                if (sector.ring == 1)
                {
                    maxMinesPerSector = Convert.ToInt32(Math.Floor(maxMinesPerSector * .5));
                }

                if (si.itemCount > maxMinesPerSector)
                {
                    si.itemCount = maxMinesPerSector;
                }
            }

            si.damagedCount = 0;
            si.itemData = "personal";
            si.deployDate = DateTime.Now;
            SectorItem.SaveSectorItem(si);

            return si;
        }

        private SectorItem CreateTollFighters(GalaxyCache galaxyCache, Galaxy galaxy, Player player, AlienClass alienClass, Sector sector, Random rnd)
        {
            SectorItem si = new SectorItem();
            si.galaxyID = galaxy.galaxyID;
            si.sectorNumber = sector.sectorNumber;
            si.itemKey = "fighters";
            si.owningPlayerID = player.playerID;
            si.owningPlayerName = player.playerName;
            si.owningCorporationName = "";
            if (alienClass.isAggressive)
            {
                si.itemCount = rnd.Next(sector.homeSector ? 50 : 20) + 1 + (sector.homeSector ? 49 : 20);
            }
            else if (alienClass.isPassive)
            {
                si.itemCount = rnd.Next(sector.homeSector ? 10 : 5) + 1 + (sector.homeSector ? 10 : 5);
            }
            else
            {
                si.itemCount = rnd.Next(sector.homeSector ? 25 : 10) + 1 + (sector.homeSector ? 25 : 10);
            }

            if (sector.territoryID == 0)
            {
                double ringPct = (sector.ring * 1.0) / (galaxy.maxRings * 1.0);

                if (ringPct <= .33)
                {
                    si.itemCount = Convert.ToInt32(si.itemCount * .5);
                }
                else if (ringPct >= .66)
                {
                    si.itemCount = Convert.ToInt32(si.itemCount * 2.0);
                }

                int maxMinesPerSector = galaxy.GetIntProperty("maxMinesPerSector");
                if (sector.ring == 1)
                {
                    maxMinesPerSector = Convert.ToInt32(Math.Floor(maxMinesPerSector * .5));
                }

                if (si.itemCount > maxMinesPerSector)
                {
                    si.itemCount = maxMinesPerSector;
                }
            }

            si.damagedCount = 0;
            si.itemData = "personal|toll";
            si.deployDate = DateTime.Now;
            SectorItem.SaveSectorItem(si);

            return si;
        }

        private void GenerateWormholes(Galaxy galaxy, Random rnd, Dictionary<int, Sector> sectorMap)
        {
            double wormholeChance = galaxy.GetDoubleProperty("wormholeChance") / 100.0;

            List<Sector> sectors = sectorMap.Values.ToList();
            sectors = ListUtil.Shuffle(sectors, rnd);

            int expectedWormholes = Convert.ToInt32(sectors.Count * wormholeChance) + 1;
            int wormholesAdded = 0;

            do
            {
                for (int i = 0; i < sectors.Count - 1; i++)
                {
                    Sector fromSector = sectors[i];
                    Sector toSector = sectors[i + 1];

                    if (fromSector.sectorNumber <= 10)
                    {
                        continue;
                    }

                    bool doSpawnWormhole = rnd.NextDouble() < wormholeChance;

                    if (doSpawnWormhole)
                    {
                        if (!fromSector.HasWarp(toSector.sectorNumber, true) && !toSector.HasWarp(fromSector.sectorNumber, true) && !fromSector.HasWormhole(0) && !toSector.HasWormhole(0))
                        {
                            wormholesAdded++;

                            Warp w1 = fromSector.AddWormhole(toSector.sectorNumber);
                            Warp w2 = toSector.AddWormhole(fromSector.sectorNumber);

                            Warp.SaveWarp(w1);
                            Warp.SaveWarp(w2);
                        }
                    }
                }
            } while (wormholesAdded < expectedWormholes);
        }

        private void GenerateAdventures(GalaxyCache galaxyCache, Galaxy galaxy, Dictionary<int, Sector> sectorMap, Random rnd)
        {
            List<String> adventures = Constants.ADVENTURE_TYPES.Split(',').ToList();

            foreach (Sector sector in sectorMap.Values)
            {
                if (!sector.IsImperialSpace && sector.territoryID == 0 && sector.planets.Count == 0 && sector.adventureType == "")
                {
                    if (rnd.Next(100) < galaxy.GetIntProperty("adventurePct"))
                    {
                        sector.adventureType = adventures[rnd.Next(adventures.Count)];
                        Sector.SaveSector(sector);
                    }
                }
            }
        }
    }

    public class GalaxyBox
    {
        static int BOX_ID = 1;

        public int boxID = 0;

        public int startCol = 0;
        public int endRow = 0;

        public int endCol = 0;
        public int startRow = 0;

        public bool homeBox = false;
        public int desiredSectors = 0;
        public int ringLevel = 0;

        public int centerCol = 0;
        public int centerRow = 0;

        // these are BOX coordinates, note sector coords; the central box is 0,0; one box to the left is -1,0, the one above that is -1,-1 (we use these so we can do positioning with boxes)
        public int boxCol = 0;
        public int boxRow = 0;

        public List<Sector> sectors = new List<Sector>();

        public Galaxy galaxy;

        public GalaxyBox(Galaxy galaxy, int col, int row, int desiredSectors, int ringLevel)
        {
            this.boxID = GalaxyBox.BOX_ID++;

            this.galaxy = galaxy;
            this.startCol = col;
            this.startRow = row;
            this.endCol = col + 4;
            this.endRow = row + 4;
            this.desiredSectors = desiredSectors;
            this.ringLevel = ringLevel;
            this.centerCol = col + 2;
            this.centerRow = row + 2;

            boxCol = (centerCol - galaxy.centerCol) / 5;
            boxRow = (centerRow - galaxy.centerRow) / 5;
        }

        public void GenerateSectors(Random rnd, List<int> sectorNumberList)
        {
            if (sectorNumberList.Count == 0)
            {
                return;
            }

            bool validSectors = true;

            List<Sector> createdSectors = new List<Sector>();
            int sectorsToGenerate = Math.Min(desiredSectors, sectorNumberList.Count);

            do
            {
                validSectors = true;
                createdSectors.Clear();

                List<Coord> availableCoords = new List<Coord>();
                for (int r = startRow; r <= endRow; r++)
                {
                    for (int c = startCol; c <= endCol; c++)
                    {
                        if (homeBox && c == centerCol && r == centerRow)
                        {
                            continue;
                        }

                        availableCoords.Add(new Coord(c, r));
                    }
                }

                availableCoords = ListUtil.Shuffle(availableCoords, rnd);

                for (int i = 0; i < sectorsToGenerate; i++)
                {
                    Sector s = new Sector();
                    s.sectorID = 0;
                    s.galaxyID = galaxy.galaxyID;
                    s.sectorNumber = sectorNumberList[i];
                    s.sectorName = "SECTOR #" + s.sectorNumber;
                    s.sectorType = Constants.SECTOR_TYPE_NORMAL;
                    s.territoryID = homeBox ? 1 : 0; // imperial space
                    s.homeSector = s.sectorNumber == 1;
                    s.hasPort = false;
                    s.portType = 0;
                    s.portClassification = "";
                    s.eligibleForExTurn = homeBox;
                    s.RegenerateSeeds(rnd);

                    Coord coord = homeBox && s.sectorNumber == 1 ? new Coord(centerCol, centerRow) : availableCoords[i];
                    s.col = coord.col;
                    s.row = coord.row;
                    createdSectors.Add(s);
                }

                // CHECK TO SEE IF SECTORS ARE VALID (we don't allow more than 2 on any sincle col or row)

                for (int r = startRow; r <= endRow; r++)
                {
                    List<Sector> sectorsInRow = createdSectors.Where((s) => s.row == r).ToList();
                    if (sectorsInRow.Count > 3)
                    {
                        validSectors = false;
                        break;
                    }
                }

                for (int c = startCol; c <= endCol; c++)
                {
                    List<Sector> sectorsInCol = createdSectors.Where((s) => s.col == c).ToList();
                    if (sectorsInCol.Count > 3)
                    {
                        validSectors = false;
                        break;
                    }
                }

                if (createdSectors.Count < 4 && sectorsToGenerate >= 4)
                {
                    validSectors = false;
                }

            } while (!validSectors);

            foreach (Sector s in createdSectors)
            {
                s.ring = ringLevel;
                s.galaxyBoxID = boxID;
                sectors.Add(s);
            }

            foreach (Sector s in sectors)
            {
                Sector.SaveSector(s);
                sectorNumberList.Remove(s.sectorNumber);

            }
        }

        public void GenerateLinksBetweenSectors(Random rnd)
        {
            if (sectors.Count == 0)
            {
                return;
            }

            bool validLinks = true;
            int attempts = 0;

            do
            {
                validLinks = true;
                attempts++;

                foreach (Sector s in sectors)
                {
                    s.warps.Clear();
                }

                // always keep the order random
                sectors = ListUtil.Shuffle(sectors, rnd);

                foreach (Sector fromSector in sectors)
                {
                    int desiredLinksOut = fromSector.homeSector ? rnd.Next(3) + 2 : rnd.Next(3) + 1;

                    // sometimes sectors get warps TO them before they even get to start
                    if (fromSector.warps.Count >= desiredLinksOut)
                    {
                        continue;
                    }

                    desiredLinksOut -= fromSector.warps.Count;

                    for (int i = 0; i < desiredLinksOut; i++)
                    {
                        List<Sector> toSectors = new List<Sector>();
                        foreach (Sector s in sectors)
                        {
                            if (s.Key != fromSector.Key)
                            {
                                toSectors.Add(s);
                            }
                        }
                        toSectors = ListUtil.Shuffle(toSectors, rnd);

                        foreach (Sector toSector in toSectors)
                        {
                            if (!fromSector.HasWarp(toSector.sectorNumber) && !DoesWarpIntersectAnotherWarp(fromSector, toSector))
                            {
                                fromSector.AddWarp(toSector.sectorNumber);
                                toSector.AddWarp(fromSector.sectorNumber);
                                break;
                            }
                        }
                    }
                }

                foreach (Sector s in sectors)
                {
                    if (s.warps.Count == 0)
                    {
                        validLinks = false;
                        break;
                    }
                }

                if (validLinks)
                {
                    String djStr = "---------------------------------\n";

                    // now all sectors in the box have links; we make sure that they are all connected to the first one in the list
                    DijkstraUtil dj = new DijkstraUtil();

                    foreach (Sector s in sectors)
                    {
                        s.djNode = new DjNode(s.sectorNumber.ToString());
                    }

                    foreach (Sector s1 in sectors)
                    {
                        foreach (Warp w in s1.warps)
                        {
                            Sector s2 = GetSector(w.sectorNumberTo);
                            s1.djNode.AddNeighbour(s2.djNode, 1);
                        }
                    }

                    foreach (Sector s in sectors)
                    {
                        dj.AddNode(s.djNode);
                    }

                    // now that the graph is built, we check to see if every node is connected to first node
                    Sector firstSector = sectors[0];
                    DjNode firstNode = sectors[0].djNode;

                    foreach (Sector s in sectors)
                    {
                        if (s != firstSector)
                        {
                            int shortestPath = dj.GetShortestPath(s.djNode, firstNode);
                            djStr += s.sectorNumber + "-->" + firstSector.sectorNumber + " = " + shortestPath + "\n";

                            if (shortestPath < 0)
                            {
                                // a path could not be found
                                validLinks = false;
                                break;
                            }
                        }
                    }

                    if (validLinks)
                    {
                        //Console.Write(djStr);
                        System.Diagnostics.Debug.WriteLine(djStr);
                    }
                }
            } while (!validLinks && attempts < 500000);

            // now, at some one-way warps on top of the valid warps
            // we don't validate these as much because they aren't critical
            int totalWarps = sectors.Sum((s) => s.warps.Count);
            int oneWaysNeeded = Convert.ToInt32(Math.Floor((double)totalWarps * .15));

            for (int i = 0; i < oneWaysNeeded && false; i++)
            {
                sectors = ListUtil.Shuffle(sectors, rnd);

                Sector oneWayFromSector = null;

                foreach (Sector s in sectors)
                {
                    if (!s.HasOneWayWarp())
                    {
                        oneWayFromSector = s;
                        break;
                    }
                }

                if (oneWayFromSector == null)
                {
                    continue;
                }

                List<Sector> oneWayToSectors = new List<Sector>();
                foreach (Sector s in sectors)
                {
                    if (s.Key != oneWayFromSector.Key)
                    {
                        oneWayToSectors.Add(s);
                    }
                }
                oneWayToSectors = ListUtil.Shuffle(oneWayToSectors, rnd);

                foreach (Sector oneWayToSector in oneWayToSectors)
                {
                    if (!oneWayFromSector.HasWarp(oneWayToSector.sectorNumber) && !DoesWarpIntersectAnotherWarp(oneWayFromSector, oneWayToSector))
                    {
                        oneWayFromSector.AddWarp(oneWayToSector.sectorNumber);
                        break;
                    }
                }
            }

            // at this point, we have valid links! save all the warps
            foreach (Sector s in sectors)
            {
                foreach (Warp w in s.warps)
                {
                    Warp.SaveWarp(w);
                }
            }
        }

        public Sector GetSector(int sectorNumber)
        {
            foreach (Sector s in sectors)
            {
                if (s.sectorNumber == sectorNumber)
                {
                    return s;
                }
            }

            return null;
        }

        public Sector GetSector(int col, int row)
        {
            foreach (Sector s in sectors)
            {
                if (s.col == col && s.row == row)
                {
                    return s;
                }
            }

            return null;
        }

        public bool DoesWarpIntersectAnotherWarp(Sector fromSector, Sector toSector)
        {
            if (fromSector.sectorNumber == toSector.sectorNumber)
            {
                return true;

            }
            foreach (Sector testFromSector in sectors)
            {
                if (testFromSector.sectorNumber == fromSector.sectorNumber || testFromSector.sectorNumber == toSector.sectorNumber)
                {
                    continue;
                }

                foreach (Warp testFromWarp in testFromSector.warps)
                {
                    Sector testToSector = GetSector(testFromWarp.sectorNumberTo);

                    if (testToSector.sectorNumber == fromSector.sectorNumber || testToSector.sectorNumber == toSector.sectorNumber)
                    {
                        continue;
                    }

                    if (LineUtil.DoLinesIntersect(fromSector.Point, toSector.Point, testFromSector.Point, testToSector.Point))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    public class Coord
    {
        public int col = 0;
        public int row = 0;
        public long key = 0;

        public Coord(int col, int row)
        {
            this.col = col;
            this.row = row;

            key = (row * 1000000) + col;
        }
    }
}
