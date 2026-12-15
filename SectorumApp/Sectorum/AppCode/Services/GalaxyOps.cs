using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Web;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using Sectorum.Casino;
using Newtonsoft.Json;
using Sectorum;
using System.Timers;

namespace Sectorum.Services
{
    public class GalaxyOps : SectorumService
    {
        private const int PersonalNewsRetentionDays = 30;
        GalaxyManager galaxyManager = null;

        public GalaxyOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public int GetEffectivePveThreatLevel(Galaxy galaxy)
        {
            if (galaxy == null || galaxy.AllowsPvP())
            {
                return 0;
            }

            int threatLevel = galaxy.GetIntProperty("pveThreatLevel", 1);
            if (threatLevel < 0)
            {
                return 0;
            }

            if (threatLevel > 2)
            {
                return 2;
            }

            return threatLevel;
        }

        private int GetPveRoamingEnemySectorCap(int pveThreatLevel)
        {
            if (pveThreatLevel >= 2)
            {
                return 3;
            }

            if (pveThreatLevel == 1)
            {
                return 2;
            }

            return int.MaxValue;
        }

        private bool IsSafePveThreatSector(Sector sector)
        {
            return sector != null
                && !sector.IsImperialSpace
                && !sector.IsProtectedSpace
                && !sector.safeZone
                && sector.territoryID <= 1;
        }

        private bool IsPveSpawnSectorAvailable(Galaxy galaxy, Sector sector, int pveThreatLevel, bool allowObjectiveSector = false)
        {
            if (!IsSafePveThreatSector(sector))
            {
                return false;
            }

            if (!allowObjectiveSector && sector.PveObjectives.Count > 0)
            {
                return false;
            }

            if (sector.planets.Any(p => p.owningPlayerID > 0 && !p.npc))
            {
                return false;
            }

            int cap = GetPveRoamingEnemySectorCap(pveThreatLevel);
            if (cap == int.MaxValue)
            {
                return true;
            }

            int roamingEnemyShips = sector.GetShipsInSector(true, true, true, false)
                .Count(s => s.currentPortID == 0 && s.currentPlanetID == 0 && !s.disabled);

            return roamingEnemyShips < cap;
        }

        private Sector GetRandomPveThreatSector(Galaxy galaxy, int pveThreatLevel, Random rnd, bool allowObjectiveSector = false)
        {
            // First, try to pick from an escalated region based on a probability
            if (rnd.NextDouble() < 0.6) // 60% chance to bias towards escalated regions if any exist
            {
                // Query escalated regions for this galaxy
                DataTable dtEsc = db.ExecuteSQL(@"
                    SELECT TOP 5 GalaxyBoxID, EscalationValue
                    FROM PveRegionalEscalation
                    WHERE GalaxyID = @GalaxyID AND EscalationValue > 0
                    ORDER BY EscalationValue DESC",
                    new Dictionary<string, object> { { "@GalaxyID", galaxy.galaxyID } });

                if (dtEsc.Rows.Count > 0)
                {
                    double totalEscalation = 0;
                    foreach (DataRow row in dtEsc.Rows)
                    {
                        totalEscalation += Convert.ToDouble(row["EscalationValue"]);
                    }
                    double selection = rnd.NextDouble() * totalEscalation;
                    DataRow selectedRow = dtEsc.Rows[dtEsc.Rows.Count - 1];
                    foreach (DataRow row in dtEsc.Rows)
                    {
                        selection -= Convert.ToDouble(row["EscalationValue"]);
                        if (selection <= 0)
                        {
                            selectedRow = row;
                            break;
                        }
                    }
                    int boxID = (int)selectedRow["GalaxyBoxID"];

                    // Fetch sectors in this box
                    DataTable dtSectors = db.ExecuteSQL(@"
                        SELECT SectorNumber
                        FROM Sector
                        WHERE GalaxyID = @GalaxyID AND GalaxyBoxID = @GalaxyBoxID",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxy.galaxyID },
                            { "@GalaxyBoxID", boxID }
                        });

                    if (dtSectors.Rows.Count > 0)
                    {
                        // Try to find an available spawn sector in this box
                        for (int attempts = 0; attempts < 20; attempts++)
                        {
                            int secNum = (int)dtSectors.Rows[rnd.Next(dtSectors.Rows.Count)]["SectorNumber"];
                            Sector sector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, secNum);
                            if (IsPveSpawnSectorAvailable(galaxy, sector, pveThreatLevel, allowObjectiveSector))
                            {
                                return sector;
                            }
                        }
                    }
                }
            }

            int maxSector = galaxy.GetIntProperty("numberOfSectors", 100) * 10;

            for (int attempts = 0; attempts < 120; attempts++)
            {
                Sector sector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, rnd.Next(maxSector) + 1);

                if (IsPveSpawnSectorAvailable(galaxy, sector, pveThreatLevel, allowObjectiveSector))
                {
                    return sector;
                }
            }

            return null;
        }

        public List<SectorItem> GetPveObjectives(long galaxyID)
        {
            List<SectorItem> objectives = new List<SectorItem>();

            DataTable dt = db.ExecuteSQL(
                "SELECT * FROM SectorItem WHERE GalaxyID = @GalaxyID AND ItemKey IN ('itemPirateNest', 'itemAlienOutpost')",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                });

            foreach (DataRow row in dt.Rows)
            {
                SectorItem si = SectorItem.LoadSectorItem(row);
                if (si.IsPveObjective)
                {
                    objectives.Add(si);
                }
            }

            return objectives;
        }

        private void EnsurePveObjectives(Galaxy galaxy, int pveThreatLevel, Random rnd)
        {
            if (pveThreatLevel <= 0)
            {
                return;
            }

            List<SectorItem> objectives = GetPveObjectives(galaxy.galaxyID);
            int desiredPerType = pveThreatLevel >= 2 ? 3 : 2;

            EnsurePveObjectiveType(galaxy, pveThreatLevel, rnd, objectives, "itemPirateNest", desiredPerType);
            EnsurePveObjectiveType(galaxy, pveThreatLevel, rnd, objectives, "itemAlienOutpost", desiredPerType);
        }

        private void EnsurePveObjectiveType(Galaxy galaxy, int pveThreatLevel, Random rnd, List<SectorItem> objectives, string itemKey, int desiredCount)
        {
            int existing = objectives.Count(si => si.itemKey == itemKey);

            // Handle respawning of cleared objectives first
            foreach (SectorItem si in objectives.Where(si => si.itemKey == itemKey && !si.IsActivePveObjective))
            {
                var state = si.PveState;
                if (state != null && state.state == "cleared" && state.respawnEligibleDate.HasValue && DateTime.UtcNow >= state.respawnEligibleDate.Value)
                {
                    state.ResetForRespawn();
                    state.threatTier = pveThreatLevel;
                    state.maximumHealth = pveThreatLevel >= 2 ? 1500 : 1000;
                    state.currentHealth = state.maximumHealth;

                    si.itemData = state.ToJson();
                    si.itemCount = state.currentHealth;
                    SectorItem.SaveSectorItem(si);
                    ExturnLogger.Log(galaxy.galaxyID, $"Respawned PvE objective '{itemKey}' in Sector {si.sectorNumber}.");
                }
            }

            int maxToCreate = Math.Max(0, desiredCount - existing);

            for (int i = 0; i < maxToCreate; i++)
            {
                Sector sector = GetRandomPveThreatSector(galaxy, pveThreatLevel, rnd);
                if (sector == null || sector.PveObjectives.Count > 0)
                {
                    continue;
                }

                PveObjectiveState state = new PveObjectiveState();
                state.ResetForRespawn();
                state.threatTier = pveThreatLevel;
                state.maximumHealth = pveThreatLevel >= 2 ? 1500 : 1000;
                state.currentHealth = state.maximumHealth;

                SectorItem objective = new SectorItem
                {
                    galaxyID = galaxy.galaxyID,
                    sectorNumber = sector.sectorNumber,
                    itemKey = itemKey,
                    itemCount = state.currentHealth,
                    damagedCount = 0,
                    itemData = state.ToJson(),
                    owningPlayerName = itemKey == "itemPirateNest" ? "Pirate Nest" : "Alien Outpost",
                    deployDate = DateTime.Now,
                };

                SectorItem.SaveSectorItem(objective);
                objectives.Add(objective);
                ExturnLogger.Log(galaxy.galaxyID, $"Created PvE objective '{itemKey}' in Sector {sector.sectorNumber}.");
            }
        }

        private Sector GetPveObjectiveSectorNeedingGuards(Galaxy galaxy, int pveThreatLevel, string itemKey, Random rnd)
        {
            if (pveThreatLevel <= 0)
            {
                return null;
            }

            List<SectorItem> objectives = GetPveObjectives(galaxy.galaxyID)
                .Where(si => si.itemKey == itemKey && si.IsActivePveObjective)
                .OrderBy(si => rnd.Next())
                .ToList();

            int desiredGuards = pveThreatLevel >= 2 ? 3 : 2;

            foreach (SectorItem objective in objectives)
            {
                Sector sector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, objective.sectorNumber);
                if (!IsPveSpawnSectorAvailable(galaxy, sector, pveThreatLevel, true))
                {
                    continue;
                }

                int guards = sector.GetShipsInSector(true, true, true, false)
                    .Count(s => s.currentPortID == 0 && s.currentPlanetID == 0 && !s.disabled);

                if (guards < desiredGuards)
                {
                    return sector;
                }
            }

            return null;
        }

        public String NewsSinceLastLogin(long galaxyID, SectorumUser user)
        {
            List<GalaxyLog> galaxyLogs = new List<GalaxyLog>();

            if (user == null)
            {
                return ProtocolCodes.FAILURE;
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            DataTable dt = db.ExecuteStoredProcedure("SearchGalaxyLogUnviewed", new Dictionary<string, dynamic> {
                        { "@GalaxyID", galaxyID },
                        { "@MessageViewed", false },
                        { "@PlayerID", player.playerID },
                    });

            foreach (DataRow row in dt.Rows)
            {
                GalaxyLog glog = GalaxyLog.LoadGalaxyLog(row);

                if (glog.showAtLogin && glog.playerID == player.playerID && !glog.messageViewed)
                {
                    glog.messageViewed = true; // Mark the message as viewed
                    GalaxyLog.SaveGalaxyLog(glog);
                    galaxyLogs.Add(glog);
                }
            }

            Player.SavePlayer(player);
            return JsonConvert.SerializeObject(galaxyLogs);
        }

        public String SearchGalaxyLog(long galaxyID, String stringDate, String displayType, SectorumUser user)
        {
            if (user != null)
            {
                Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

                DateTime startDate;
                if (DateTime.TryParse(stringDate, out startDate))
                {
                    List<GalaxyLog> galaxyLogs = new List<GalaxyLog>();

                    // Personal return-news is intentionally bounded even if a
                    // client requests an older date range. The Exturn cleanup
                    // removes older records, but this keeps the API aligned
                    // with the retention policy during deployment windows.
                    if (displayType == "PersonalNews")
                    {
                        DateTime retentionFloor = DateTime.Now.AddDays(-PersonalNewsRetentionDays);
                        if (startDate < retentionFloor)
                        {
                            startDate = retentionFloor;
                        }
                    }

                    if (displayType == "MyLogs" || displayType == "PersonalNews")
                    {
                        List<GalaxyLog> allLogs = GetGalaxyLogsFromDatabase(
                            galaxyID,
                            startDate,
                            player.playerID,
                            displayType != "PersonalNews");

                        foreach (GalaxyLog glog in allLogs)
                        {
                            if (glog.playerID == player.playerID
                                && (displayType != "PersonalNews" || glog.showAtLogin))
                            {
                                galaxyLogs.Add(glog);
                            }
                        }
                    }
                    else
                    {
                        // ALLLOGS, NOT MYLOGS — exclude personal messages (only the owning player should see those)
                        List<GalaxyLog> allLogs = GetGalaxyLogsFromDatabase(galaxyID, startDate, 0, true);

                        foreach (GalaxyLog glog in allLogs)
                        {
                            if (!glog.personalMessage)
                            {
                                galaxyLogs.Add(glog);
                            }
                        }
                    }

                    foreach (GalaxyLog glog in galaxyLogs)
                    {
                        glog.PrepareForSerialization(); // safe because out of database
                    }

                    return JsonConvert.SerializeObject(galaxyLogs);
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            return ProtocolCodes.FAILURE;
        }


        public List<GalaxyLog> GetGalaxyLogsFromDatabase(long galaxyID, DateTime startDate, long playerID, bool excludePlayerJoins)
        {
            List<GalaxyLog> galaxyLogs = new List<GalaxyLog>();

            DataTable dt = db.ExecuteStoredProcedure("SearchGalaxyLog", new Dictionary<string, dynamic> {
                        { "@GalaxyID", galaxyID },
                        { "@StartDate", startDate },
                        { "@PlayerID", playerID },
                    });

            List<String> excludedMessages = new List<string>() { 
                " arrives... in style.", 
                " has joined the", 
                " cruises in, starship engines", 
                " has entered the galaxy", 
                " emerges from hyperspace", 
                " arrives, cloaked", 
                " appears, altering", 
                " drifts in, riding", 
                " warps into the fray",
                " materializes from the quantum",
                " drops out of warp",
                " slips through a rift",
                " descends like a comet",
                " boots up their warp drive",
                " floats in, surrounded",
                " teleports into the system",
                " glides in on a wave",
                " has arrived, and the stars",
                " streaks across the cosmic",
                " rises from the stellar",
                " makes a textbook"
            };

            foreach (DataRow row in dt.Rows)
            {
                GalaxyLog glog = GalaxyLog.LoadGalaxyLog(row);

                bool skip = false;

                if (excludePlayerJoins)
                {
                    foreach (String str in excludedMessages)
                    {
                        if (glog.message.Contains(str))
                        {
                            skip = true;
                        }
                    }
                }

                if (skip)
                {
                    continue;
                }

                galaxyLogs.Add(glog);
            }

            return galaxyLogs;
        }

        public Sector GetGalacticHubSector(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (gc.galacticHubSectorNumber == 0)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetGalacticHubSectorNumber", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                });

                if (dt.Rows.Count > 0)
                {
                    gc.galacticHubSectorNumber = (int)dt.Rows[0]["SectorNumber"];
                }
            }

            if (gc.galacticHubSectorNumber > 0)
            {
                return galaxyManager.sectorOps.GetSector(galaxyID, gc.galacticHubSectorNumber);
            }

            return null;
        }

        public String UpdateGameStats(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = gc.galaxy;

            galaxy.gameStats = GetGameStats(galaxyID, null, true);
            Galaxy.SaveGalaxy(galaxy);

            return ProtocolCodes.SUCCESS;
        }

        public string GetGameStats(long galaxyID, SectorumUser user, bool serverMode)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null || serverMode)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetGameStats", new Dictionary<string, dynamic>() {
                    { "@GalaxyID", galaxyID }
                 });

                if (dt.Rows.Count > 0)
                {
                    DataRow dr = dt.Rows[0];
                    int numberOfPorts = Convert.ToInt32(dr["NumberOfPorts"]);
                    long totalCredits = Convert.ToInt64(dr["TotalCredits"]);
                    int planetCount = Convert.ToInt32(dr["PlanetCount"]);
                    int numberWithCitadels = Convert.ToInt32(dr["NumberWithCitadels"]);
                    int numberOfPlayers = dr["NumberOfPlayers"] == DBNull.Value ? 0 : (int)dr["NumberOfPlayers"];
                    int numberOfEvilPlayers = dr["NumberOfEvilPlayers"] == DBNull.Value ? 0 : (int)dr["NumberOfEvilPlayers"];
                    int numberOfAliens = Convert.ToInt32(dr["NumberOfAliens"]);
                    int numberOfEvilAliens = Convert.ToInt32(dr["NumberOfEvilAliens"]);
                    int numberOfAchievements = dr["NumberOfAchievements"] == DBNull.Value ? 0 : (int)dr["NumberOfAchievements"];

                    return $"1:{numberOfPorts}:{totalCredits}:{planetCount}:{numberWithCitadels}:{numberOfPlayers}:{numberOfEvilPlayers}:{numberOfAliens}:{numberOfEvilAliens}:{numberOfAchievements}";
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public Galaxy GetGalaxy(long galaxyID)
        {
            if (galaxyID <= 0)
            {
                return null;
            }

            if (galaxyManager.galaxyCaches == null)
            {
                galaxyManager.galaxyCaches = new Dictionary<long, GalaxyCache>();
            }

            if (galaxyManager.galaxyCaches.ContainsKey(galaxyID))
            {
                var gc = galaxyManager.galaxyCaches[galaxyID];
                int activeCount = 0;
                foreach (long pid in gc.lastPlayerAccess.Keys.ToList())
                {
                    Player p = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, pid);
                    if (p != null && !p.npc && !p.isAlien)
                    {
                        activeCount++;
                    }
                }
                gc.galaxy.activePlayers = activeCount;

                return gc.galaxy;
            }
            else
            {
                DataTable dt = db.ExecuteStoredProcedure("GetGalaxy", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@IncludeInactive", 1 },
                });

                if (dt == null || dt.Rows.Count == 0)
                {
                    return null;
                }

                Galaxy galaxy = Galaxy.LoadGalaxy(dt.Rows[0]);
                galaxyManager.galaxyCaches[galaxy.galaxyID] = new GalaxyCache(galaxy);
                galaxyManager.galaxyCaches[galaxyID].galaxy = galaxy;

                GetActivePlayerData(galaxy.galaxyID);

                List<String> propertiesFoundInObject = new List<string>();
                foreach (String propName in galaxy.properties.Keys)
                {
                    propertiesFoundInObject.Add(propName);
                }

                dt = db.ExecuteStoredProcedure("GetGalaxyProperties", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                    });

                foreach (DataRow row in dt.Rows)
                {
                    string propName = (string)row["PropName"];
                    string propValue = (string)row["PropValue"];

                    propertiesFoundInObject.Remove(propName);

                    galaxy.properties[propName] = propValue;
                }

                // any properties left over means we added something to the galaxydefaults file, so we need to 
                // add them to the database
                    foreach (String propName in propertiesFoundInObject)
                    {
                        db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<String, dynamic>()
                    {
                        { "@GalaxyID", galaxyID },
                        { "@PropName", propName },
                        { "@PropValue", galaxy.properties[propName] },
                    });
                }

                galaxy.MigrateLegacyPlanetGalaxyProperties();

                dt = db.ExecuteStoredProcedure("GetShipClasses", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                    });

                Dictionary<String, ShipClass> shipClasses = new Dictionary<String, ShipClass>();

                foreach (DataRow row in dt.Rows)
                {
                    ShipClass sc = ShipClass.LoadShipClass(row);
                    shipClasses[sc.key] = sc;
                }

                galaxyManager.galaxyCaches[galaxy.galaxyID].shipClasses = shipClasses;

                dt = db.ExecuteStoredProcedure("GetPlanetClasses", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                    });

                Dictionary<String, PlanetClass> planetClasses = new Dictionary<String, PlanetClass>();

                foreach (DataRow row in dt.Rows)
                {
                    PlanetClass pc = PlanetClass.LoadPlanetClass(row);
                    planetClasses[pc.classKey] = pc;
                }

                galaxyManager.galaxyCaches[galaxy.galaxyID].planetClasses = planetClasses;

                dt = db.ExecuteStoredProcedure("GetAlienClasses", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", galaxyID },
                    });

                Dictionary<String, AlienClass> alienClasses = new Dictionary<String, AlienClass>();

                foreach (DataRow row in dt.Rows)
                {
                    AlienClass ac = AlienClass.LoadAlienClass(row);
                    alienClasses[ac.alienClassKey] = ac;
                }

                galaxyManager.galaxyCaches[galaxy.galaxyID].alienClasses = alienClasses;

                return galaxy;
            }
        }

        public void InvalidateHostedGalaxyCacheForUser(long userID)
        {
            if (galaxyManager.galaxyCaches != null)
            {
                long targetGalaxyID = 0;
                foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
                {
                    if (gc.galaxy.ownerUserID == userID && gc.galaxy.isPrivateHosted)
                    {
                        targetGalaxyID = gc.galaxy.galaxyID;
                        break;
                    }
                }

                if (targetGalaxyID > 0)
                {
                    galaxyManager.galaxyCaches.Remove(targetGalaxyID);
                }
            }
        }

        public Dictionary<long, Galaxy> GetGalaxies()
        {
            if (galaxyManager.galaxyCaches == null || galaxyManager.galaxyCaches.Count == 0)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetGalaxy", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", 0 },
                 { "@IncludeInactive", 1 },
                });

                if (dt == null || dt.Rows.Count == 0)
                {
                    return null;
                }

                foreach (DataRow row in dt.Rows)
                {

                    Galaxy galaxy = Galaxy.LoadGalaxy(row);

                    if (galaxyManager.galaxyCaches == null)
                    {
                        galaxyManager.galaxyCaches = new Dictionary<long, GalaxyCache>();
                    }

                    if (galaxyManager.galaxyCaches.ContainsKey(galaxy.galaxyID))
                    {
                        galaxyManager.galaxyCaches[galaxy.galaxyID].galaxy = galaxy;
                    }
                    else
                    {
                        galaxyManager.galaxyCaches[galaxy.galaxyID] = new GalaxyCache(galaxy);
                    }
                }


                Dictionary<long, Galaxy> galaxies = new Dictionary<long, Galaxy> { };

                foreach (long gid in galaxyManager.galaxyCaches.Keys)
                {
                    galaxies[gid] = galaxyManager.galaxyCaches[gid].galaxy;

                    Galaxy galaxy = galaxyManager.galaxyCaches[gid].galaxy;

                    GetActivePlayerData(galaxy.galaxyID);

                    List<String> propertiesFoundInObject = new List<string>();
                    foreach (String propName in galaxy.properties.Keys)
                    {
                        propertiesFoundInObject.Add(propName);
                    }

                    dt = db.ExecuteStoredProcedure("GetGalaxyProperties", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", gid },
                    });

                    foreach (DataRow row in dt.Rows)
                    {
                        string propName = (string)row["PropName"];
                        string propValue = (string)row["PropValue"];

                        propertiesFoundInObject.Remove(propName);

                        galaxy.properties[propName] = propValue;
                    }

                    // any properties left over means we added something to the galaxydefaults file, so we need to 
                    // add them to the database
                    foreach (String propName in propertiesFoundInObject)
                    {
                        db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<String, dynamic>()
                    {
                        { "@GalaxyID", gid },
                        { "@PropName", propName },
                        { "@PropValue", galaxy.properties[propName] },
                    });
                    }

                    galaxy.MigrateLegacyPlanetGalaxyProperties();

                    dt = db.ExecuteStoredProcedure("GetShipClasses", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", gid },
                    });

                    Dictionary<String, ShipClass> shipClasses = new Dictionary<String, ShipClass>();

                    foreach (DataRow row in dt.Rows)
                    {
                        ShipClass sc = ShipClass.LoadShipClass(row);
                        shipClasses[sc.key] = sc;
                    }

                    galaxyManager.galaxyCaches[gid].shipClasses = shipClasses;

                    dt = db.ExecuteStoredProcedure("GetPlanetClasses", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", gid },
                    });

                    Dictionary<String, PlanetClass> planetClasses = new Dictionary<String, PlanetClass>();

                    foreach (DataRow row in dt.Rows)
                    {
                        PlanetClass pc = PlanetClass.LoadPlanetClass(row);
                        planetClasses[pc.classKey] = pc;
                    }

                    galaxyManager.galaxyCaches[gid].planetClasses = planetClasses;

                    dt = db.ExecuteStoredProcedure("GetAlienClasses", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", gid },
                    });

                    Dictionary<String, AlienClass> alienClasses = new Dictionary<String, AlienClass>();

                    foreach (DataRow row in dt.Rows)
                    {
                        AlienClass ac = AlienClass.LoadAlienClass(row);
                        alienClasses[ac.alienClassKey] = ac;
                    }

                    galaxyManager.galaxyCaches[galaxy.galaxyID].alienClasses = alienClasses;
                }

                return galaxies;
            }
            else
            {
                Dictionary<long, Galaxy> galaxies = new Dictionary<long, Galaxy> { };

                foreach (long gid in galaxyManager.galaxyCaches.Keys)
                {
                    galaxies[gid] = galaxyManager.galaxyCaches[gid].galaxy;
                    GetActivePlayerData(gid);
                }

                return galaxies;
            }
        }

        // this function only runs once, when the app first starts up, and makes sure that red matter planets that are active
        // are added to the server check list
        public void LoadRedMatterPlanets()
        {
            foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
            {
                if (gc.redMatterPlanets == null)
                {
                    gc.redMatterTimers = new Dictionary<int, Timer>();
                    gc.redMatterPlanets = new Dictionary<int, Planet>();

                    DataTable dt = db.ExecuteStoredProcedure("GetRedMatterPlanets", new Dictionary<String, dynamic>() {
                     { "@GalaxyID", gc.galaxyID },
                    });

                    foreach (DataRow row in dt.Rows)
                    {
                        Planet p = Planet.LoadPlanet(row);

                        gc.CreateRedMatterPlanetTimer(p);
                    }
                }
            }
        }

        public List<Galaxy> GetGalaxyNames()
        {
            GetGalaxies();

            List<Galaxy> galaxyNames = new List<Galaxy>();

            foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
            {
                Galaxy galaxy = (Galaxy)gc.galaxy.Clone();
                galaxy.propertyTypes = new Dictionary<string, string>();
                galaxy.properties = new Dictionary<string, string>();

                if (gc.galaxy.properties.ContainsKey("pvpEnabled"))
                {
                    galaxy.properties["pvpEnabled"] = gc.galaxy.properties["pvpEnabled"];
                }

                // Copy over galaxy properties needed by selection cards and join dialogs.
                string[] keysToExpose = new string[] {
                    "numberOfSectors",
                    "fuelBasePrice", "organicsBasePrice", "equipmentBasePrice",
                    "holdsBasePrice", "shieldsBasePrice", "fightersBasePrice", "casinoInterestRate",
                    "turnsToBuyPort", "turnsToUpgradePort", "portUpgradeCost",
                    "maxPortUpgradeDays", "maxPortUpgradesPerPurchase",
                    "portSecurityUpgradeCost", "portDefenseUpgradeCost",
                };
                foreach (string key in keysToExpose)
                {
                    if (gc.galaxy.properties.ContainsKey(key))
                    {
                        galaxy.properties[key] = gc.galaxy.properties[key];
                    }
                }

                // Copy over item base prices
                foreach (var kvp in gc.galaxy.properties)
                {
                    if (kvp.Key.StartsWith("item"))
                    {
                        galaxy.properties[kvp.Key] = kvp.Value;
                    }
                }

                if (galaxy.ownerUserID > 0)
                {
                    SectorumUser u = SectorumApp.Instance.securityManager.GetUserByID(galaxy.ownerUserID);
                    if (u != null)
                    {
                        galaxy.ownerUsername = u.loginID;
                    }
                }

                galaxyNames.Add(galaxy);
            }

            return galaxyNames;
        }

        public List<long> GetGalaxiesForUser(long userID)
        {
            List<long> gids = new List<long>();

            DataTable dt = db.ExecuteStoredProcedure("GetGalaxiesForUser", new Dictionary<String, dynamic>() {
                 { "@UserID", userID },
                });

            if (dt == null || dt.Rows.Count == 0)
            {
                return gids;
            }

            foreach (DataRow row in dt.Rows)
            {
                long gid = (long)row["GalaxyID"];
                bool dead = (bool)row["Dead"];

                gids.Add(dead ? -1 * gid : gid);
            }

            return gids;
        }

        public void CreateGalaxy(String name)
        {
            long galaxyID = Galaxy.CreateGalaxy(name);

            galaxyManager.galaxyCaches.Clear(); // this is a lazy approach; we reload "everything" every time we add a galaxy

            GetGalaxies(); // reload all the galaxies back into the cache

            galaxyManager.AddSystemLogEntry(galaxyID, 0, "Galaxy created.");
        }

        public String CreatePrivateGalaxy(String name, String password, String preset, long userID)
        {
            if (userID <= 0)
            {
                SectorumApp.Instance.logToDisk("CreatePrivateGalaxy failed: invalid userID");
                return ProtocolCodes.FAILURE;
            }

            // Validate galaxy name
            if (string.IsNullOrEmpty(name) || name.Trim().Length < 3 || name.Trim().Length > 40)
            {
                SectorumApp.Instance.logToDisk("CreatePrivateGalaxy failed: invalid name length");
                return ProtocolCodes.FAILURE;
            }

            name = name.Trim();

            // Only allow alphanumeric, spaces, dashes, and apostrophes
            foreach (char c in name)
            {
                if (!char.IsLetterOrDigit(c) && c != ' ' && c != '-' && c != '\'')
                {
                    SectorumApp.Instance.logToDisk("CreatePrivateGalaxy failed: invalid char " + c);
                    return ProtocolCodes.FAILURE;
                }
            }

            if (!SectorumApp.Instance.paymentService.HasActiveEntitlement(userID, "private_galaxy_basic")) 
            {
                SectorumApp.Instance.logToDisk("CreatePrivateGalaxy failed: no active entitlement for userID " + userID);
                return ProtocolCodes.FAILURE;
            }

            int activeHostedCount = 0;
            Dictionary<long, Galaxy> galaxies = GetGalaxies();
            foreach (Galaxy g in galaxies.Values)
            {
                if (g.active && g.ownerUserID == userID && g.isPrivateHosted && (g.privateHostedStatus == "building" || g.privateHostedStatus == "active" || g.privateHostedStatus == "locked_billing" || g.privateHostedStatus == "build_failed"))
                {
                    activeHostedCount++;
                }
            }

            if (activeHostedCount > 0)
            {
                SectorumApp.Instance.logToDisk("CreatePrivateGalaxy failed: user already has " + activeHostedCount + " active hosted galaxies.");
                return ProtocolCodes.FAILURE; // user already has an active or building private galaxy
            }

            long galaxyID = Galaxy.CreateGalaxy(name);
            galaxyManager.galaxyCaches.Remove(galaxyID); // force reload

            Galaxy galaxy = GetGalaxy(galaxyID); 
            
            galaxy.ownerUserID = userID;
            galaxy.isPrivateHosted = true;
            galaxy.privateHostedStatus = "building";
            galaxy.hostedPlanKey = "private_galaxy_basic";
            galaxy.hostedCreatedDate = DateTime.Now;
            
            if (!string.IsNullOrEmpty(password))
            {
                galaxy.password = FunEncryption.DoFunEncrypt(password, galaxyID.ToString());
            }
            
            galaxy.readyForJoin = false;
            galaxy.bigBangComplete = false;
            galaxy.lockedForBilling = false;
            galaxy.privateGame = true;
            galaxy.active = true;

            if (preset == "Casual Friends")
            {
                galaxy.properties["pvpEnabled"] = "0";
                galaxy.properties["pveThreatLevel"] = "1";
                galaxy.properties["numberOfSectors"] = "500";
                galaxy.properties["numberOfPorts"] = "200";
                galaxy.properties["turnsPerDay"] = "1000";
            }
            else if (preset == "PvE Friendly")
            {
                galaxy.properties["pvpEnabled"] = "0";
                galaxy.properties["pveThreatLevel"] = "1";
                galaxy.properties["numberOfSectors"] = "1000";
                galaxy.properties["numberOfPorts"] = "400";
                galaxy.properties["turnsPerDay"] = "2000";
            }
            else if (preset == "Classic PvP")
            {
                galaxy.properties["pvpEnabled"] = "1";
                galaxy.properties["pveThreatLevel"] = "0";
                galaxy.properties["numberOfSectors"] = "1000";
                galaxy.properties["numberOfPorts"] = "400";
                galaxy.properties["turnsPerDay"] = "2000";
            }
            else
            {
                // Default to Casual Friends if preset is unrecognized
                galaxy.properties["pvpEnabled"] = "0";
                galaxy.properties["pveThreatLevel"] = "1";
                galaxy.properties["numberOfSectors"] = "500";
                galaxy.properties["numberOfPorts"] = "200";
                galaxy.properties["turnsPerDay"] = "1000";
            }

            Galaxy.SaveGalaxy(galaxy);
            
            galaxyManager.galaxyCaches.Clear();
            GetGalaxies(); 

            galaxyManager.AddSystemLogEntry(galaxyID, 0, "Private galaxy created.");
            
            // Note: BigBang runs on a background thread. Galaxy state may be inconsistent to other readers
            // between RunBigBang completion and SaveGalaxy. ClearGalaxyCache in finally block mitigates stale reads.
            System.Threading.Tasks.Task.Run(() => {
                try {
                    var bbg = new BigBangGenerator();
                    bbg.RunBigBang(galaxyID, 0);

                    Galaxy g = SectorumApp.Instance.galaxyManager.galaxyOps.GetGalaxy(galaxyID);
                    g.privateHostedStatus = "active";
                    g.bigBangComplete = true;
                    g.readyForJoin = true;
                    Galaxy.SaveGalaxy(g);
                }
                catch (Exception ex) {
                    SectorumApp.Instance.logToDisk($"Private galaxy generation failed for GalaxyID {galaxyID}: {ex}");
                    try {
                        Galaxy g = SectorumApp.Instance.galaxyManager.galaxyOps.GetGalaxy(galaxyID);
                        if (g != null)
                        {
                            g.privateHostedStatus = "build_failed";
                            g.bigBangComplete = false;
                            g.readyForJoin = false;
                            Galaxy.SaveGalaxy(g);
                        }
                    }
                    catch (Exception saveEx) {
                        SectorumApp.Instance.logToDisk($"CRITICAL ERROR: Failed to update private hosted galaxy to build_failed state for GalaxyID {galaxyID}: {saveEx}");
                    }
                }
                finally {
                    SectorumApp.Instance.galaxyManager.ClearGalaxyCache(galaxyID);
                }
            });

            return ProtocolCodes.SUCCESS;
        }

        public String UpdatePrivateGalaxyPassword(long galaxyID, String password, SectorumUser user)
        {
            Galaxy galaxy = GetGalaxy(galaxyID);
            if (galaxy == null || user == null || galaxy.ownerUserID != user.userID || !galaxy.isPrivateHosted)
            {
                return ProtocolCodes.FAILURE;
            }

            if (String.IsNullOrWhiteSpace(password) || password.Length > 40)
            {
                return ProtocolCodes.FAILURE;
            }

            String encryptedPassword = FunEncryption.DoFunEncrypt(password, galaxyID.ToString());
            if (encryptedPassword.Length > 250)
            {
                return ProtocolCodes.FAILURE;
            }

            galaxy.password = encryptedPassword;
            galaxy.privateGame = true;
            galaxy.dataVersion++;
            Galaxy.SaveGalaxy(galaxy);

            return ProtocolCodes.SUCCESS;
        }

        public String JoinGalaxy(long galaxyID, long userID, String startPlayerName, String startShipName, String password, bool overrideUserRestriction, bool createShip, String originStory = null, bool logJoin = true)
        {
            SectorumUser user = app.securityManager.GetUserByID(userID);
            if (user.loginID == "chuck")
            {
                overrideUserRestriction = true;
            }

            Galaxy galaxy = GetGalaxy(galaxyID);

            // Reject entry into a private hosted galaxy that is locked for billing,
            // unless the user is a privileged admin bypassing for administration/testing.
            if (galaxy.isPrivateHosted && galaxy.lockedForBilling && !user.isSuperAdmin)
            {
                return ProtocolCodes.GALAXY_LOCKED_FOR_BILLING;
            }

            if (galaxy.privateGame && galaxy.password != null && galaxy.password.Length > 0 && !user.isSuperAdmin)
            {
                if (FunEncryption.DoFunDecrypt(password) != FunEncryption.DoFunDecrypt(galaxy.password))
                {
                    return ProtocolCodes.INVALID_PASSWORD;
                }
            }

            List<String> restrictedNames = "alien,pirate,police,lenny,dark helmet,karen".Split(',').ToList();

            foreach (String str in restrictedNames)
            {
                if (startPlayerName.ToLower().StartsWith(str.ToLower()) && !overrideUserRestriction)
                {
                    return ProtocolCodes.NAME_IN_USE;
                }
            }

            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@PlayerID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = 0,
            };

            List<String> names = startPlayerName.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries).ToList();
            startPlayerName = names[0];

            Player existingPlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, startPlayerName);
            if (existingPlayer != null)
            {
                startPlayerName = names[1];
            }

            existingPlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, startPlayerName);
            if (existingPlayer != null)
            {
                startPlayerName += app.GetRandom().Next(100) + 1;
            }

            Ship existingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, 0, startShipName);
            if (existingShip != null)
            {
                startShipName += " " + app.GetRandom().Next(100) + 1;
            }

            Player currentGalaxyCharacter = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            bool creatingNewCharacter = currentGalaxyCharacter == null || overrideUserRestriction;

            DataTable dt = db.ExecuteStoredProcedure("JoinGalaxy", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                { "@UserID", userID },
                { "@StartPlayerName", startPlayerName },
                { "@StartShipName", startShipName },
                { "@OverrideUserRestriction", overrideUserRestriction },
                { "@CreateShip", createShip },
                }, new List<SqlParameter>() {
                        sp1
                     });

            if (!creatingNewCharacter)
            {
                // JoinGalaxy returns the existing PlayerID for a normal retry.
                // Do not repeat first-join setup such as escape-pod inventory,
                // map initialization, or the active-player count increment.
                return ProtocolCodes.SUCCESS;
            }

            if (startPlayerName != "Lenny" && startPlayerName.IndexOf("Alien") == -1)
            {
                galaxyManager.GetGalaxyCache(galaxyID).totalPlayers++;
            }

            long playerID = (long)sp1.Value;
            Sector s1 = galaxyManager.sectorOps.GetSector(galaxyID, 1);

            VisitedSectorData vsd = new VisitedSectorData(galaxyID, playerID, 1);
            vsd.sectorCoord = new System.Drawing.Point(50000, 50000);
            vsd.portTypeAndDisposition = Constants.PORT_TYPE_CLASS_0 + "0"; // port type 2 and neutral
            vsd.portClassification = s1.portClassification.Trim();
            vsd.planets = "M0";
            vsd.territoryID = 1001;

            foreach (Warp w in s1.warps)
            {
                vsd.warps.Add(w.sectorNumberTo);
            }

            Player p = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, playerID);
            p.AddOrReplaceVisitedSectorData(vsd);
            p.SaveVisitedSectorData(vsd);

            if (createShip)
            {
                galaxyManager.shipOps.LoadPlayerShips(galaxyID, p);

                Ship startingShip = p.ships.Values.First();

                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

                if (originStory == "smuggler" || originStory == "merc")
                {
                    string targetClass = (originStory == "smuggler") ? "galacticfreighter" : "nebulasprinter";
                    if (gc.shipClasses != null && gc.shipClasses.TryGetValue(targetClass, out ShipClass targetShipClass))
                    {
                        startingShip.shipClassKey = targetClass;
                        startingShip.shipClass = targetShipClass;
                        startingShip.totalHolds = targetShipClass.minHolds;
                        startingShip.fighters = (originStory == "merc") ? 100 : 10;
                        startingShip.shields = 0;
                        startingShip.credits = 10000;
                        Ship.SaveShip(startingShip);
                    }

                    p.outstandingLoanBalance = 50000;
                    p.loanDaysOutstanding = 0;
                    if (p.eventsSeen.Length > 0)
                    {
                        p.eventsSeen += ",";
                    }
                    p.eventsSeen += "repomanloaner_active";
                    Player.SavePlayer(p);
                }

                Inventory inv = Inventory.CreateInventory("itemEscapePod", galaxyID, startingShip.shipID, 0, 0, p.playerID, "", false);
                inv.count = 1;
                Inventory.SaveInventory(inv);
                startingShip.inventory.Add(inv);
            }

            if (logJoin)
            {
                galaxyManager.AddGalaxyLogEntry(galaxyID, playerID, false, startPlayerName + " has joined the " + GetGalaxy(galaxyID).galaxyName + " galaxy!");
            }

            return "SUCCESS";
        }

        public void ResetGalaxy(long galaxyID)
        {
            DataTable dt = db.ExecuteStoredProcedure("ResetGalaxy", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                });
            db.ExecuteNonQuery(@"
IF OBJECT_ID(N'dbo.ShipOwnershipApproval', N'U') IS NOT NULL
    DELETE FROM dbo.ShipOwnershipApproval WHERE GalaxyID = @GalaxyID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
            });

            foreach (Dictionary<String, dynamic> session in app.sessions.Values)
            {
                if (session.ContainsKey("user"))
                {
                    SectorumUser user = session["user"];

                    user.galaxies.Remove(galaxyID);
                }
            }

            GalaxyCache gc = galaxyManager.galaxyCaches[galaxyID];
            gc.sectors.Clear();
            gc.playersByUserID.Clear();
            gc.userIDPlayerIDMap.Clear();
            gc.playerIDUserIDMap.Clear();
            gc.shipClasses.Clear();
            gc.planetClasses.Clear();

            gc.galaxy.bigBangComplete = false;
            gc.galaxy.readyForJoin = false;
        }

        public void DeleteGalaxy(long galaxyID)
        {
            DataTable dt = db.ExecuteStoredProcedure("DeleteGalaxy", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                });
            db.ExecuteNonQuery(@"
IF OBJECT_ID(N'dbo.ShipOwnershipApproval', N'U') IS NOT NULL
    DELETE FROM dbo.ShipOwnershipApproval WHERE GalaxyID = @GalaxyID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
            });

            foreach (Dictionary<String, dynamic> session in app.sessions.Values)
            {
                if (session.ContainsKey("user"))
                {
                    SectorumUser user = session["user"];

                    user.galaxies.Remove(galaxyID);
                }
            }


            galaxyManager.galaxyCaches.Remove(galaxyID);
        }

        public String UpdateGalaxy(string[] args, SectorumUser user)
        {
            Galaxy galaxy = new Galaxy();

            foreach (String arg in args)
            {
                string[] arr = arg.Split('=');

                string prop = arr[0];

                if (prop == "galaxyID")
                {
                    string value = arr[1];
                    int intValue = 0;
                    int.TryParse(value, out intValue);
                    galaxy = GetGalaxy(intValue);
                    break;
                }
            }

            if (!user.isAdmin && galaxy.ownerUserID != user.userID)
            {
                return ProtocolCodes.FAILURE;
            }

            String password = "";
            bool passwordSpecified = false;
            bool resetPassword = false;

            foreach (String arg in args)
            {
                string[] arr = arg.Split('=');

                string prop = arr[0];
                string value = arr.Length > 1 ? arr[1] : "";
                int intValue = 0;
                int.TryParse(value, out intValue);


                if (prop == "galaxyName")
                {
                    galaxy.galaxyName = value;
                }
                else if (prop == "readyForJoin")
                {
                    galaxy.readyForJoin = intValue == 1;
                }
                else if (prop == "seed")
                {
                    galaxy.seed = intValue;
                }
                else if (prop == "private")
                {
                    galaxy.privateGame = intValue == 1;
                }
                else if (prop == "resetpassword")
                {
                    resetPassword = intValue == 1;
                }
                else if (prop == "password")
                {
                    password = value;
                    passwordSpecified = true;
                }
                else if (prop == "description")
                {
                    galaxy.description = value;
                }
                else if (prop == "eliminationMode")
                {
                    galaxy.eliminationMode = intValue;
                }
                else if (prop == "locked")
                {
                    galaxy.locked = intValue == 1;
                }
                else if (prop == "closed")
                {
                    galaxy.closed = intValue == 1;
                }
                else if (prop == "version")
                {
                    galaxy.version = value;
                }
                else if (prop == "gameOver")
                {
                    galaxy.gameOver = intValue == 1;
                }
                else if (prop == "achievementsLimit")
                {
                    galaxy.maxAchievements = intValue;
                    galaxy.properties[prop] = value;
                }
                else
                {
                    if (galaxy.properties.ContainsKey(prop))
                    {
                        galaxy.properties[prop] = value;
                    }
                }
            }

            if (!String.IsNullOrEmpty(password))
            {
                galaxy.password = password;
                galaxy.privateGame = true;
            }
            else if (resetPassword || (passwordSpecified && String.IsNullOrEmpty(password)))
            {
                galaxy.password = "";
                galaxy.privateGame = false;
            }

            if (galaxy.bigBangComplete && galaxy.readyForJoin && galaxy.lastExturnCompleted == DateTime.Parse("01/01/2000 12:00 AM"))
            {
                galaxy.lastExturnCompleted = DateTime.Now;
            }

            galaxy.dataVersion++;

            Galaxy.SaveGalaxy(galaxy);

            return ProtocolCodes.SUCCESS;
        }

        public String ActivateGalaxy(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = GetGalaxy(galaxyID);

            if (galaxy != null && user.isAdmin)
            {
                galaxy.readyForJoin = true;

                Galaxy.SaveGalaxy(galaxy, false);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetActivePlayerData(long galaxyID)
        {
            Galaxy galaxy = GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (galaxy == null || gc == null)
            {
                return ProtocolCodes.FAILURE;
            }

            if (gc.totalPlayers == 0)
            {
                DataTable sdt = db.ExecuteStoredProcedure("GetTotalPlayers", new Dictionary<string, dynamic> {
                 { "@GalaxyID", galaxyID },
                });

                gc.totalPlayers = (int)sdt.Rows[0]["TotalPlayers"];
            }

            int activeCount = 0;
            foreach (long pid in gc.lastPlayerAccess.Keys.ToList())
            {
                Player p = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, pid);
                if (p != null && !p.npc && !p.isAlien)
                {
                    activeCount++;
                }
            }

            galaxy.activePlayers = activeCount;
            galaxy.totalPlayers = gc.totalPlayers;

            return activeCount + "|" + gc.totalPlayers;
        }

        public String GetActivePlayerList(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (galaxy == null || gc == null)
            {
                return ProtocolCodes.FAILURE;
            }

            List<Player> players = new List<Player>();

            List<long> activePids = gc.lastPlayerAccess.Keys.ToList();

            foreach (long pid in activePids)
            {
                Player p = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, pid);
                if (p != null && !p.npc && !p.isAlien && gc.lastPlayerAccess.TryGetValue(pid, out DateTime lastActivity))
                {
                    Player pcopy = (Player)p.Clone();
                    pcopy.CleanHiddenData();
                    pcopy.ships.Clear();
                    pcopy.lastActivity = lastActivity;

                    players.Add(pcopy);
                }
            }

            foreach (Player p in players)
            {
                p.PrepareForSerialization();
            }

            return JsonConvert.SerializeObject(players);
        }

        public String RunExturnsWarning(String intervalType)
        {
            DateTime now = DateTime.Now;

            foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
            {
                Galaxy galaxy = gc.galaxy;

                int dailyIntervals = galaxy.GetIntProperty("exturnsPerDay");

                if (dailyIntervals == 1 && intervalType != "full")
                {
                    continue;
                }
                else if (dailyIntervals == 2 && intervalType != "half")
                {
                    continue;
                }
                else if (dailyIntervals == 4 && intervalType != "quarter")
                {
                    continue;
                }

                /*
                if (dailyIntervals == 1)
                {
                    // should only run once every 24 hours
                    TimeSpan ts = DateTime.Now - galaxy.lastExturnStarted;

                    if (ts.TotalMinutes < 1430)
                    {
                        continue;
                    }

                }
                else if (dailyIntervals == 2)
                {
                    // should only run once every 12 hours
                    TimeSpan ts = DateTime.Now - galaxy.lastExturnStarted;

                    if (ts.TotalMinutes < 700)
                    {
                        continue;
                    }
                }
                else if (dailyIntervals == 4)
                {
                    // should only run once every 6 hours
                    TimeSpan ts = DateTime.Now - galaxy.lastExturnStarted;

                    if (ts.TotalMinutes < 350)
                    {
                        continue;
                    }
                }*/

                galaxy.exturnWarningActive = true;

                Message msg = new Message(galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "exturnwarning");
                galaxyManager.messenger.SendGalaxyMessage(galaxy.galaxyID, msg, false);
            }

            return ProtocolCodes.SUCCESS;
        }

        public String RunExturns(String intervalType)
        {
            DateTime now = DateTime.Now;

            foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
            {
                Galaxy galaxy = gc.galaxy;

                if (galaxy.bigBangComplete && galaxy.readyForJoin)
                {
                    int dailyIntervals = galaxy.GetIntProperty("exturnsPerDay");

                    if (dailyIntervals == 1 && intervalType != "full")
                    {
                        continue;
                    }
                    else if (dailyIntervals == 2 && intervalType != "half")
                    {
                        continue;
                    }
                    else if (dailyIntervals == 4 && intervalType != "quarter")
                    {
                        continue;
                    }

                    // Scheduled endpoints may be invoked more than once by the host. Do not
                    // repeat a daily operation (including bank tax) within the same interval.
                    if (!IsScheduledExturnDue(galaxy.lastExturnStarted, dailyIntervals, now))
                    {
                        ExturnLogger.Log(galaxy.galaxyID, $"Skipped scheduled exturn. Last run was {galaxy.lastExturnStarted} ({(now - galaxy.lastExturnStarted).TotalMinutes:F1} mins ago).");
                        continue;
                    }

                    galaxy.exturnWarningActive = true;

                    Message msg = new Message(galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "exturnwarning");
                    galaxyManager.messenger.SendGalaxyMessage(galaxy.galaxyID, msg, false);

                    RunGalaxyExturn(galaxy);
                    galaxy.exturnWarningActive = false;
                }
            }

            return ProtocolCodes.SUCCESS;
        }

        public static bool IsScheduledExturnDue(DateTime lastStarted, int dailyIntervals, DateTime now)
        {
            if (dailyIntervals == 1)
            {
                return now.Date > lastStarted.Date || (now - lastStarted).TotalMinutes >= 1430;
            }

            double minimumMinutes = dailyIntervals == 2 ? 700
                : dailyIntervals == 4 ? 350
                : double.MaxValue;

            return (now - lastStarted).TotalMinutes >= minimumMinutes;
        }

        /// <summary>
        /// Runs every 30 minutes (or as configured by turnRegenIntervalMinutes).
        /// Regenerates turns for all players across all active galaxies.
        /// </summary>
        public String RunTurnTick()
        {
            foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
            {
                Galaxy galaxy = gc.galaxy;
                if (galaxy.bigBangComplete && galaxy.readyForJoin)
                {
                    DoPlayerTurnRegen(galaxy);
                    Random rnd = SectorumApp.Instance.GetRandom();
                    DoTomTurnTick(gc, galaxy, rnd);
                    DoBlorpTurnTick(gc, galaxy, rnd);
                }
            }
            return ProtocolCodes.SUCCESS;
        }

        public void DoPlayerTurnRegen(Galaxy galaxy)
        {
            int turnsPerDay = galaxy.GetIntProperty("turnsPerDay");
            int intervalMinutes = galaxy.GetIntProperty("turnRegenIntervalMinutes");
            int ticksPerDay = 1440 / intervalMinutes;
            int turnsPerTick = turnsPerDay / ticksPerDay;
            int maxTurnBank = galaxy.GetIntProperty("maxTurnBank");

            DataTable dt = db.ExecuteStoredProcedure("GetPlayer", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxy.galaxyID },
                { "@UserID", 0 },
                { "@PlayerID", 0 },
                { "@PlayerName", "" },
            });

            bool playerUpdatesSkipped = false;
            foreach (DataRow row in dt.Rows)
            {
                long playerID = Convert.ToInt64(row["PlayerID"]);
                long userID = Convert.ToInt64(row["UserID"]);
                using (PlayerMutationScope scope = new PlayerMutationScope(galaxy.galaxyID, userID, playerID, timeoutMs: 30000, db: db))
                {
                    if (!scope.IsAcquired)
                    {
                        playerUpdatesSkipped = true;
                        SectorumApp.Instance.logToDisk($"Skipped turn regeneration for player {playerID} in galaxy {galaxy.galaxyID}: player mutation lock was not acquired.");
                        continue;
                    }

                    DataTable currentPlayerRows = db.ExecuteStoredProcedure("GetPlayer", new Dictionary<String, dynamic>() {
                        { "@GalaxyID", galaxy.galaxyID },
                        { "@UserID", userID },
                        { "@PlayerID", playerID },
                        { "@PlayerName", "" },
                    });
                    if (currentPlayerRows.Rows.Count == 0)
                    {
                        continue;
                    }

                    Player player = Player.LoadPlayer(currentPlayerRows.Rows[0]);
                    player.turnsLeft += turnsPerTick;
                    if (player.turnsLeft > maxTurnBank)
                    {
                        player.turnsLeft = maxTurnBank;
                    }
                    player.lastTurnRegenDate = DateTime.UtcNow;
                    Player.SavePlayer(player);

                    GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxy.galaxyID);
                    Player cachedPlayer;
                    if (galaxyCache != null
                        && galaxyCache.playersByUserID != null
                        && galaxyCache.playersByUserID.TryGetValue(userID, out cachedPlayer)
                        && cachedPlayer.playerID == playerID)
                    {
                        cachedPlayer.turnsLeft = player.turnsLeft;
                        cachedPlayer.lastTurnRegenDate = player.lastTurnRegenDate;
                    }
                }
            }

            string completionMessage = playerUpdatesSkipped
                ? "Turn tick completed. One or more player turn updates were skipped while their state was busy."
                : "Turn tick: +" + turnsPerTick + " turns.";
            Message msg = new Message(galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "turntickcompleted", completionMessage);
            galaxyManager.messenger.SendGalaxyMessage(galaxy.galaxyID, msg, false);

            galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, completionMessage);
        }

        public String RunGalaxyExturn(long galaxyID)
        {
            if (galaxyManager.galaxyCaches.ContainsKey(galaxyID))
            {
                return RunGalaxyExturn(galaxyManager.galaxyCaches[galaxyID].galaxy);
            }
            else
            {
                return ProtocolCodes.FAILURE;
            }
        }

        public String RunGalaxyExturn(Galaxy galaxy)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxy.galaxyID);

            // The scheduler, monitor, and debug command can arrive concurrently. Claim the
            // galaxy atomically before touching its cache or processing any player twice.
            lock (galaxy)
            {
                if (galaxy.exturnRunning)
                {
                    ExturnLogger.Log(galaxy.galaxyID, "Skipped duplicate exturn request because an exturn is already running.");
                    return ProtocolCodes.SUCCESS;
                }

                galaxy.exturnRunning = true;
                galaxy.lastExturnStarted = DateTime.Now;
            }

            List<long> playerIDs = new List<long>();
            string result = ProtocolCodes.SUCCESS;

            try
            {
                // Collect cached players for completion messages before resetting all cached
                // state. Every exturn operation after this point is based on database values.
                playerIDs = galaxyCache.playerIDUserIDMap.Keys.ToList();
                galaxyCache.ResetCacheForExturn();

                int dailyIntervals = galaxy.GetIntProperty("exturnsPerDay");

                double exturnPct = dailyIntervals == 1 ? 1.0 : dailyIntervals == 2 ? .5 : .25;

                galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Exturn started (" + exturnPct + ").");
                ExturnLogger.Log(galaxy.galaxyID, $"════════════════════════════════════");
                ExturnLogger.Log(galaxy.galaxyID, $"EXTURN STARTED - Galaxy: {galaxy.galaxyName} (ID: {galaxy.galaxyID})");
                ExturnLogger.Log(galaxy.galaxyID, $"Exturn Percentage: {exturnPct} | Daily Intervals: {dailyIntervals}");
                ExturnLogger.Log(galaxy.galaxyID, $"════════════════════════════════════");

                Random rnd = SectorumApp.Instance.GetRandom();
                string exturnID = (galaxy.age + exturnPct).ToString("F4", System.Globalization.CultureInfo.InvariantCulture);

                // NOTE: CURRENTLY, THE EXTTURNPCT IS FIXED; SHOULD WE MAKE IT SO THAT IF IT RUNS 1 MINUTE LATE THAT THE 1 MINUTE IS INCLUDED IN THE EXTURN PCT?

                // do the work
                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Sector Exturns");
                DoSectorExturns(galaxyCache, galaxy, exturnPct, rnd, exturnID);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Sector Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Player Exturns");
                DoPlayerExturns(galaxyCache, galaxy, exturnPct, rnd, exturnID);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Player Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Outer Rim Lifecycle");
                galaxyManager.outerRimService.ProcessExturnLifecycle(galaxy.galaxyID);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Outer Rim Lifecycle");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Imperial Space & Towing Logic");
                DoImperialSpaceAndTowingLogic(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Imperial Space & Towing Logic");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Cleanup Actions");
                DoCleanupExturnActions(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Cleanup Actions");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Ship Cloak Exturns");
                DoShipCloakExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Ship Cloak Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Alien Exturns");
                DoAlienExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Alien Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Pirate Exturns");
                DoPirateExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Pirate Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Police Exturns");
                DoPoliceExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Police Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Karen Exturns");
                DoKarenExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Karen Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Scraps Exturns");
                DoScrapsExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Scraps Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Tinfoil Tom Exturns");
                DoTomExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Tinfoil Tom Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Blorp Exturns");
                DoBlorpExturns(galaxyCache, galaxy, exturnPct, rnd);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Blorp Exturns");

                ExturnLogger.LogPhaseStart(galaxy.galaxyID, "Update Achievements & Stats");
                galaxyManager.playerOps.UpdatePlayerAchievements(galaxy.galaxyID, null);
                galaxy.gameStats = galaxyManager.galaxyOps.GetGameStats(galaxy.galaxyID, null, true);
                ExturnLogger.LogPhaseComplete(galaxy.galaxyID, "Update Achievements & Stats");

                /////////////////////// now check for end of game
                bool gameIsComplete = false;
                if (gameIsComplete)
                {
                    // update user stats
                }

                galaxy.age += exturnPct;
                galaxy.lastExturnCompleted = DateTime.Now;

                Galaxy.SaveGalaxy(galaxy, false);

                Message msg = new Message(galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "exturncompleted", "EXTURN COMPLETED");

                foreach (long playerID in playerIDs)
                {
                    msg.toPlayerID = playerID;
                    msg.playerID = playerID;
                    galaxyManager.messenger.SendPlayerMessage(galaxy.galaxyID, playerID, msg, false);
                }

                galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "EXTURN COMPLETED");
                ExturnLogger.Log(galaxy.galaxyID, $"════════════════════════════════════");
                ExturnLogger.Log(galaxy.galaxyID, $"EXTURN COMPLETED - Duration: {(DateTime.Now - galaxy.lastExturnStarted).TotalSeconds:F1}s");
                ExturnLogger.Log(galaxy.galaxyID, $"Galaxy Age: {galaxy.age} | Players notified: {playerIDs.Count}");
                ExturnLogger.Log(galaxy.galaxyID, $"════════════════════════════════════");

                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxy.galaxyID);
                gc.ResetCacheForExturn();
            }
            catch (Exception ex)
            {
                LogError(galaxy.galaxyID, 0, 0, "RUNNING EXTURN", "", ex.Message, ex.StackTrace);
                ExturnLogger.LogError(galaxy.galaxyID, "RUNNING EXTURN", ex.Message);
                result = ProtocolCodes.FAILURE;
            }
            finally
            {
                galaxy.exturnRunning = false;
                galaxy.exturnWarningActive = false;
            }

            return result;
        }

        private void LogExturnItemError(long galaxyID, string phase, string args, Exception ex, long userID = 0, long playerID = 0)
        {
            LogError(galaxyID, userID, playerID, phase, args, ex.Message, ex.StackTrace);
            ExturnLogger.LogError(galaxyID, phase, $"{args} | {ex.Message}");
        }

        public void DoSectorExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            string exturnID = (galaxy.age + exturnPct).ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
            DoSectorExturns(galaxyCache, galaxy, exturnPct, rnd, exturnID);
        }

        private void DoSectorExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd, string exturnID)
        {
            bool retryRequired = false;
            DataTable dt = db.ExecuteStoredProcedure("GetSector", new Dictionary<string, dynamic> {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@SectorNumber", 0 },
                    { "@EligibleForExTurnOnly", 1 }
                });

            foreach (DataRow row in dt.Rows)
            {
                Sector sector = null;
                try
                {
                    sector = Sector.LoadSector(row);
                    sector = galaxyManager.sectorOps.GetSector(sector.galaxyID, sector.sectorNumber); // get the sector from the cache because it comes with sector items
                    sector.DoExturn(galaxy, exturnPct);
                    Sector.SaveSector(sector);
                }
                catch (Exception ex)
                {
                    int sectorNumber = sector != null ? sector.sectorNumber : 0;
                    LogExturnItemError(galaxy.galaxyID, "SECTOR EXTURN", $"SectorNumber={sectorNumber}", ex);
                    retryRequired = true;
                    continue;
                }

                bool portEconomyReady = !sector.hasPort;
                if (sector.hasPort)
                {
                    try
                    {
                        sector.port = ExecutePortEconomyPhase(galaxy, exturnID, sector.port, "PORT_PROGRESS", (lockedPort, connection, transaction) => {
                            PortCommissionService.ResolvePendingCommissions(galaxyManager, galaxy, lockedPort, connection, transaction);
                            lockedPort.DoPortProgress(galaxy, exturnPct);
                        });
                        sector.port = ExecutePortEconomyPhase(galaxy, exturnID, sector.port, "PORT_DIRECTIONAL_ECONOMY", (lockedPort, connection, transaction) => {
                            int dailyIntervals = Math.Max(1, galaxy.GetIntProperty("exturnsPerDay", 1));
                            TimeSpan scheduledInterval = TimeSpan.FromHours(24.0 / dailyIntervals);
                            DateTime nowUtc = DateTime.UtcNow;
                            lockedPort.ApplyDueDirectionalEconomy(galaxy, exturnPct, nowUtc, scheduledInterval);
                            lockedPort.lastEconomyExturnAt = nowUtc;
                        });
                        portEconomyReady = true;
                    }
                    catch (Exception ex)
                    {
                        long portID = sector.port != null ? sector.port.portID : 0;
                        LogExturnItemError(galaxy.galaxyID, "PORT EXTURN", $"SectorNumber={sector.sectorNumber}, PortID={portID}", ex);
                        retryRequired = true;
                    }
                }

                if (sector.port != null && portEconomyReady)
                {
                    try
                    {
                        ExecutePlanetAgreementPhase(galaxy, exturnID, sector, exturnPct);
                    }
                    catch (Exception ex)
                    {
                        LogExturnItemError(galaxy.galaxyID, "PLANET AGREEMENT PHASE", $"SectorNumber={sector.sectorNumber}, PortID={sector.port.portID}", ex);
                        retryRequired = true;
                    }
                }
                else if (sector.port != null)
                {
                    LogExturnItemError(galaxy.galaxyID, "PLANET AGREEMENT PHASE", $"SectorNumber={sector.sectorNumber}, PortID={sector.port.portID}", new Exception("Port economy prerequisite phase failed; agreement phase deferred."));
                    retryRequired = true;
                }
                else
                {
                    try
                    {
                        ExecutePlanetProductionPhaseWithoutPort(galaxy, exturnID, sector, exturnPct);
                    }
                    catch (Exception ex)
                    {
                        LogExturnItemError(galaxy.galaxyID, "PLANET PRODUCTION PHASE", $"SectorNumber={sector.sectorNumber}", ex);
                        retryRequired = true;
                    }
                }

                // move aliens from one sector to another
            }

            galaxyCache.ResetCacheForExturn();
            if (retryRequired)
            {
                throw new InvalidOperationException("RETRYABLE_ECONOMY_PHASE_FAILURE: one or more sector economy phases did not commit.");
            }
        }

        private Port ExecutePortEconomyPhase(Galaxy galaxy, string exturnID, Port port, string phaseName, Action<Port, SqlConnection, SqlTransaction> phaseAction)
        {
            Port lockedPort = port;
            db.ExecuteTransaction((connection, transaction) => {
                DataTable rows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Port WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PortID = @PortID;", new Dictionary<string, object> {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@PortID", port.portID },
                });
                if (rows.Rows.Count == 0)
                {
                    throw new InvalidOperationException("Port economy phase could not lock its port row.");
                }
                lockedPort = Port.LoadPort(rows.Rows[0]);

                if (phaseName == "PORT_DIRECTIONAL_ECONOMY"
                    && !ExturnPhaseLedger.IsComplete(db, connection, transaction, galaxy.galaxyID, exturnID, port.portID, "PORT_PROGRESS"))
                {
                    throw new InvalidOperationException("RETRYABLE_PHASE_DEPENDENCY: PORT_PROGRESS is not complete.");
                }

                if (!ExturnPhaseLedger.TryClaim(db, connection, transaction, galaxy.galaxyID, exturnID, port.portID, phaseName))
                {
                    return;
                }

                phaseAction(lockedPort, connection, transaction);
                Port.SavePort(lockedPort, connection, transaction);
                if (!ExturnPhaseLedger.Complete(db, connection, transaction, galaxy.galaxyID, exturnID, port.portID, phaseName, "COMPLETED"))
                {
                    throw new InvalidOperationException("Port phase claim could not be completed.");
                }
            });
            return lockedPort;
        }

        private void ExecutePlanetAgreementPhase(Galaxy galaxy, string exturnID, Sector sector, double exturnPct)
        {
            db.ExecuteTransaction((connection, transaction) => {
                DataTable portRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Port WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PortID = @PortID;", new Dictionary<string, object> {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@PortID", sector.port.portID },
                });
                if (portRows.Rows.Count == 0)
                {
                    throw new InvalidOperationException("Planet agreement phase could not lock its port row.");
                }
                sector.port = Port.LoadPort(portRows.Rows[0]);

                if (!ExturnPhaseLedger.IsComplete(db, connection, transaction, galaxy.galaxyID, exturnID, sector.port.portID, "PORT_PROGRESS")
                    || !ExturnPhaseLedger.IsComplete(db, connection, transaction, galaxy.galaxyID, exturnID, sector.port.portID, "PORT_DIRECTIONAL_ECONOMY"))
                {
                    throw new InvalidOperationException("RETRYABLE_PHASE_DEPENDENCY: required port phases are not complete.");
                }

                if (!ExturnPhaseLedger.TryClaim(db, connection, transaction, galaxy.galaxyID, exturnID, sector.port.portID, "PLANET_PRODUCTION_AND_AGREEMENTS"))
                {
                    return;
                }

                DataTable planetRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Planet WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber
ORDER BY PlanetID;", new Dictionary<string, object> {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@SectorNumber", sector.sectorNumber },
                });

                List<Planet> orderedPlanets = planetRows.Rows.Cast<DataRow>()
                    .Select(Planet.LoadPlanet)
                    .OrderBy(planet => planet.planetID)
                    .ToList();
                HydratePlanetClasses(orderedPlanets, galaxyManager.GetGalaxyCache(galaxy.galaxyID).planetClasses);
                sector.planets = orderedPlanets;
                foreach (Planet planet in orderedPlanets)
                {
                    planet.DoExturn(galaxy, exturnPct, sector, sector.port, connection, transaction, exturnID, true);
                }

                Dictionary<long, Dictionary<string, int>> allocationsByPlanet = orderedPlanets.ToDictionary(
                    planet => planet.planetID,
                    planet => new Dictionary<string, int>());
                foreach (string goodsType in new[] { "fuel", "organics", "equipment" })
                {
                    Dictionary<long, int> requests = new Dictionary<long, int>();
                    foreach (Planet planet in orderedPlanets)
                    {
                        string eligibilityReason;
                        int requested = planet.GetDeferredSaleRequest(galaxy, sector, sector.port, goodsType, out eligibilityReason);
                        if (requested > 0)
                        {
                            requests[planet.planetID] = requested;
                        }
                    }

                    int room = Math.Max(0,
                        PortEconomy.GetCommodityCapacity(sector.port, goodsType)
                        - PortEconomy.GetCommodityInventory(sector.port, goodsType));
                    foreach (KeyValuePair<long, int> allocation in PortEconomy.AllocateProportionally(requests, room))
                    {
                        allocationsByPlanet[allocation.Key][goodsType] = allocation.Value;
                    }
                }

                foreach (Planet planet in orderedPlanets)
                {
                    planet.CompleteDeferredTradeAgreement(galaxy, sector, sector.port, exturnPct, connection, transaction, exturnID, allocationsByPlanet[planet.planetID]);
                    Planet.SavePlanet(planet, connection, transaction);
                }

                Port.SavePort(sector.port, connection, transaction);
                if (!ExturnPhaseLedger.Complete(db, connection, transaction, galaxy.galaxyID, exturnID, sector.port.portID, "PLANET_PRODUCTION_AND_AGREEMENTS", "COMPLETED"))
                {
                    throw new InvalidOperationException("Planet agreement phase claim could not be completed.");
                }
            });
        }

        private void ExecutePlanetProductionPhaseWithoutPort(Galaxy galaxy, string exturnID, Sector sector, double exturnPct)
        {
            long phaseInstance = -Math.Abs((long)sector.sectorNumber);
            db.ExecuteTransaction((connection, transaction) => {
                if (!ExturnPhaseLedger.TryClaim(db, connection, transaction, galaxy.galaxyID, exturnID, phaseInstance, "PLANET_PRODUCTION_AND_AGREEMENTS"))
                {
                    return;
                }

                DataTable planetRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Planet WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber
ORDER BY PlanetID;", new Dictionary<string, object> {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@SectorNumber", sector.sectorNumber },
                });
                List<Planet> orderedPlanets = planetRows.Rows.Cast<DataRow>()
                    .Select(Planet.LoadPlanet)
                    .OrderBy(planet => planet.planetID)
                    .ToList();
                HydratePlanetClasses(orderedPlanets, galaxyManager.GetGalaxyCache(galaxy.galaxyID).planetClasses);
                sector.planets = orderedPlanets;
                foreach (Planet planet in orderedPlanets)
                {
                    planet.DoExturn(galaxy, exturnPct, sector, null, connection, transaction, exturnID);
                    Planet.SavePlanet(planet, connection, transaction);
                }

                if (!ExturnPhaseLedger.Complete(db, connection, transaction, galaxy.galaxyID, exturnID, phaseInstance, "PLANET_PRODUCTION_AND_AGREEMENTS", "COMPLETED_WITHOUT_PORT"))
                {
                    throw new InvalidOperationException("Planet production phase claim could not be completed.");
                }
            });
        }

        internal static void HydratePlanetClasses(IEnumerable<Planet> planets, IDictionary<string, PlanetClass> planetClasses)
        {
            if (planetClasses == null)
            {
                throw new InvalidOperationException("Planet classes are unavailable during authoritative planet reload.");
            }

            foreach (Planet planet in planets)
            {
                if (planet == null
                    || String.IsNullOrWhiteSpace(planet.planetClassKey)
                    || !planetClasses.TryGetValue(planet.planetClassKey, out PlanetClass planetClass))
                {
                    string classKey = planet == null ? "<null planet>" : planet.planetClassKey;
                    throw new InvalidOperationException($"Planet class '{classKey}' is unavailable during authoritative planet reload.");
                }

                planet.planetClass = planetClass;
            }
        }

        public void DoPlayerExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            string exturnID = (galaxy.age + exturnPct).ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
            DoPlayerExturns(galaxyCache, galaxy, exturnPct, rnd, exturnID);
        }

        private void DoPlayerExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd, string exturnID)
        {
            bool retryRequired = false;
            // update players
            DataTable dt = db.ExecuteStoredProcedure("GetPlayer", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@UserID", 0 },
                    { "@PlayerID", 0 },
                    { "@PlayerName", "" },
                });

            foreach (DataRow row in dt.Rows)
            {
                Player player = null;
                string claimToken = null;
                try
                {
                    player = Player.LoadPlayer(row);
                    // PlayerMutationScope coordinates the in-process player monitor and the
                    // cross-process session applock Sectorum:PlayerMutation:{GalaxyID}:{PlayerID}.
                    // Timeout 0ms fail-fast: if player is actively locked by a user command or another worker, skip and retry.
                    using (PlayerMutationScope scope = new PlayerMutationScope(galaxy.galaxyID, player.userID, player.playerID, timeoutMs: 0, acquireInProcessLock: true, db: db))
                    {
                        if (!scope.IsAcquired)
                        {
                            retryRequired = true;
                            continue;
                        }

                        // The initial player list was read before the lock. Reload under the
                        // scope so a command that completed between that read and lock
                        // acquisition cannot be overwritten by stale settlement state.
                        DataTable currentPlayerRows = db.ExecuteStoredProcedure("GetPlayer", new Dictionary<String, dynamic>() {
                            { "@GalaxyID", galaxy.galaxyID },
                            { "@UserID", player.userID },
                            { "@PlayerID", player.playerID },
                            { "@PlayerName", "" },
                        });
                        if (currentPlayerRows.Rows.Count == 0)
                        {
                            continue;
                        }
                        player = Player.LoadPlayer(currentPlayerRows.Rows[0]);

                        // Short Claim Transaction (< 3 ms): brief rowlock/holdlock, verifies existence, claims in ledger
                        claimToken = Guid.NewGuid().ToString("N");
                        bool claimed = false;
                        db.ExecuteTransaction((connection, transaction) => {
                            DataTable currentPlayer = db.ExecuteSQL(connection, transaction, @"
SELECT PlayerID FROM dbo.Player WITH (UPDLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND UserID = @UserID;", new Dictionary<String, object> {
                                { "@GalaxyID", galaxy.galaxyID },
                                { "@PlayerID", player.playerID },
                                { "@UserID", player.userID },
                            });
                            if (currentPlayer.Rows.Count == 0)
                            {
                                return;
                            }

                            if (!ExturnPhaseLedger.TryClaim(db, connection, transaction, galaxy.galaxyID, exturnID, player.playerID, "PLAYER_SETTLEMENT", claimToken))
                            {
                                return;
                            }

                            claimed = true;
                        });

                        if (!claimed)
                        {
                            if (!ExturnPhaseLedger.IsComplete(db, galaxy.galaxyID, exturnID, player.playerID, "PLAYER_SETTLEMENT"))
                            {
                                retryRequired = true;
                                LogExturnItemError(galaxy.galaxyID, "PLAYER EXTURN", $"PlayerID={player.playerID}, UserID={player.userID}, PlayerName={player.playerName}", new InvalidOperationException("Player settlement has an unresolved prior claim and was not replayed."), player.userID, player.playerID);
                            }
                            continue;
                        }

                        // Long Unenlisted Execution (~17s): no long-lived outer transaction or locks span the simulation;
                        // individual SQL statements still take their normal short-lived locks.
                        player.DoExturn(galaxy, exturnPct);

                        // Short Persist & Complete Transaction (< 5 ms): decay, final player save, fenced completion
                        db.ExecuteTransaction((connection, transaction) => {
                            galaxyManager.alienRelationshipService.ApplyAllDateDecay(player, connection, transaction);
                            Player.SavePlayer(player, false, connection, transaction);
                            if (!ExturnPhaseLedger.Complete(db, connection, transaction, galaxy.galaxyID, exturnID, player.playerID, "PLAYER_SETTLEMENT", "COMPLETED", claimToken))
                            {
                                throw new InvalidOperationException("Fencing token mismatch on phase complete.");
                            }
                        });

                        // Keep this process's player cache coherent before releasing the scope.
                        // Other processes refresh their local cache when a mutating command acquires the same lock.
                        galaxyManager.playerOps.ReloadPlayerForMutation(galaxy.galaxyID, player.userID, player.playerID);
                    }
                }
                catch (Exception ex)
                {
                    if (player != null && !string.IsNullOrEmpty(claimToken))
                    {
                        try
                        {
                            ExturnPhaseLedger.ReleaseClaim(db, galaxy.galaxyID, exturnID, player.playerID, "PLAYER_SETTLEMENT", claimToken, ex.Message);
                        }
                        catch
                        {
                            // Ignore failure to release ledger claim during error logging
                        }
                    }

                    long userID = player != null ? player.userID : 0;
                    long playerID = player != null ? player.playerID : 0;
                    string playerName = player != null ? player.playerName : "";
                    string args = $"PlayerID={playerID}, UserID={userID}, PlayerName={playerName}";

                    LogExturnItemError(galaxy.galaxyID, "PLAYER EXTURN", args, ex, userID, playerID);
                    retryRequired = true;
                }
            }

            galaxyCache.ResetCacheForExturn();
            if (retryRequired)
            {
                throw new InvalidOperationException("RETRYABLE_PLAYER_SETTLEMENT_FAILURE: one or more player settlement phases did not commit.");
            }
        }

        public void DoImperialSpaceAndTowingLogic(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {

            // Tow players & ships out of imperial space during Extern
            DataTable sectorsConnectedToImperial = db.ExecuteStoredProcedure("GetSectorsConnectedToImperialSpace", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                });
            int towGracePeriod = galaxy.GetIntProperty("imperialTowingGracePeriodMinutes", 60);

            DataTable dt = db.ExecuteStoredProcedure("GetShipsNeedingToBeTowed", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                });

            Random random = SectorumApp.Instance.GetRandom();
            List<int> connectedSectors = new List<int>();
            foreach (DataRow sectorRow in sectorsConnectedToImperial.Rows)
            {
                connectedSectors.Add(Convert.ToInt32(sectorRow["SectorNumber"]));
            }

            if (connectedSectors.Count == 0)
            {
                LogExturnItemError(galaxy.galaxyID, "IMPERIAL TOWING EXTURN", "ConnectedSectorCount=0", new Exception("No sectors connected to Imperial Space."));
            }
            else
            {
                foreach (DataRow row in dt.Rows)
                {
                    Ship ship = null;

                    try
                    {
                        ship = Ship.LoadShip(row);

                        int newSector = connectedSectors[random.Next(connectedSectors.Count)]; // pick new sector at random from the list

                        if (galaxyCache.lastPlayerAccess.ContainsKey(ship.owningPlayerID))
                        {
                            DateTime lastAccessTime = galaxyCache.lastPlayerAccess[ship.owningPlayerID];
                            DateTime currentTime = DateTime.Now;
                            if (lastAccessTime < currentTime.AddMinutes(-towGracePeriod))
                            {
                                TowOutOfImperialSpace(galaxy, ship, newSector, ship.currentSectorNumber ?? 0);
                            }
                        }
                        else
                        {
                            TowOutOfImperialSpace(galaxy, ship, newSector, ship.currentSectorNumber ?? 0);
                        }
                    }
                    catch (Exception ex)
                    {
                        long shipID = ship != null ? ship.shipID : 0;
                        long ownerID = ship != null ? ship.owningPlayerID : 0;
                        int sectorNumber = ship != null ? ship.currentSectorNumber ?? 0 : 0;
                        LogExturnItemError(galaxy.galaxyID, "IMPERIAL TOWING EXTURN", $"ShipID={shipID}, OwnerPlayerID={ownerID}, SectorNumber={sectorNumber}", ex, 0, ownerID);
                    }
                }
            }

            galaxyCache.ResetCacheForExturn();

            galaxyManager.shipOps.ClearStagnantDockedShips(galaxy.galaxyID);

            galaxyCache.ResetCacheForExturn();

            DoFedspaceOvercrowdedTowingSweep(galaxy, random, connectedSectors);

            galaxyCache.ResetCacheForExturn();
        }

        public void DoFedspaceOvercrowdedTowingSweep(Galaxy galaxy, Random random, List<int> connectedSectors)
        {
            int fedspaceLimit = galaxy.GetIntProperty("fedspaceShipLimit", 10);
            if (fedspaceLimit <= 0)
            {
                return;
            }

            Dictionary<int, List<Ship>> fedspaceShips = new Dictionary<int, List<Ship>>();
            for (int sn = 1; sn <= 10; sn++)
            {
                Sector sec = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, sn);
                if (sec != null)
                {
                    fedspaceShips[sn] = sec.GetShipsInSector(false, false, true, false);
                }
                else
                {
                    fedspaceShips[sn] = new List<Ship>();
                }
            }

            for (int sn = 1; sn <= 10; sn++)
            {
                List<Ship> shipsInSec = fedspaceShips[sn];
                if (shipsInSec.Count <= fedspaceLimit)
                {
                    continue;
                }

                int excessCount = shipsInSec.Count - fedspaceLimit;
                List<Ship> shipsToTow = shipsInSec.OrderBy(s => s.piloted ? 1 : 0).Take(excessCount).ToList();

                foreach (Ship ship in shipsToTow)
                {
                    try
                    {
                        List<int> availableFedSectors = fedspaceShips
                            .Where(kvp => kvp.Key != sn && kvp.Value.Count < fedspaceLimit)
                            .OrderBy(kvp => kvp.Value.Count)
                            .Select(kvp => kvp.Key)
                            .ToList();

                        int targetSector = 0;
                        if (availableFedSectors.Count > 0)
                        {
                            targetSector = availableFedSectors[0];
                        }
                        else if (connectedSectors != null && connectedSectors.Count > 0)
                        {
                            targetSector = connectedSectors[random.Next(connectedSectors.Count)];
                        }
                        else
                        {
                            targetSector = 11;
                        }

                        shipsInSec.Remove(ship);
                        if (fedspaceShips.ContainsKey(targetSector))
                        {
                            fedspaceShips[targetSector].Add(ship);
                        }

                        TowFedspaceOvercrowdedShip(galaxy, ship, targetSector, sn);
                    }
                    catch (Exception ex)
                    {
                        long shipID = ship != null ? ship.shipID : 0;
                        long ownerID = ship != null ? ship.owningPlayerID : 0;
                        LogExturnItemError(galaxy.galaxyID, "FEDSPACE TOWING EXTURN", $"ShipID={shipID}, OwnerPlayerID={ownerID}, SectorNumber={sn}", ex, 0, ownerID);
                    }
                }
            }
        }

        public List<int> GetConnectedSectorsToImperial(long galaxyID)
        {
            List<int> connectedSectors = new List<int>();
            try
            {
                DataTable sectorsConnectedToImperial = db.ExecuteStoredProcedure("GetSectorsConnectedToImperialSpace", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                });
                foreach (DataRow sectorRow in sectorsConnectedToImperial.Rows)
                {
                    connectedSectors.Add(Convert.ToInt32(sectorRow["SectorNumber"]));
                }
            }
            catch { }
            if (connectedSectors.Count == 0)
            {
                connectedSectors.Add(11);
            }
            return connectedSectors;
        }

        public void CheckAndRelocateOvercrowdedFedspaceShip(Galaxy galaxy, Ship ship, int currentSectorNumber)
        {
            if (galaxy == null || ship == null || currentSectorNumber < 1 || currentSectorNumber > 10)
            {
                return;
            }

            int fedspaceLimit = galaxy.GetIntProperty("fedspaceShipLimit", 10);
            if (fedspaceLimit <= 0)
            {
                return;
            }

            Sector sec = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, currentSectorNumber);
            if (sec == null)
            {
                return;
            }

            List<Ship> shipsInSec = sec.GetShipsInSector(false, false, true, false);
            if (shipsInSec.Count > fedspaceLimit)
            {
                int targetSector = 0;
                for (int sn = 1; sn <= 10; sn++)
                {
                    if (sn == currentSectorNumber) continue;
                    Sector candidate = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, sn);
                    if (candidate != null)
                    {
                        List<Ship> candidateShips = candidate.GetShipsInSector(false, false, true, false);
                        if (candidateShips.Count < fedspaceLimit)
                        {
                            targetSector = sn;
                            break;
                        }
                    }
                }

                if (targetSector == 0)
                {
                    List<int> connectedSectors = GetConnectedSectorsToImperial(galaxy.galaxyID);
                    Random random = SectorumApp.Instance.GetRandom();
                    targetSector = connectedSectors[random.Next(connectedSectors.Count)];
                }

                TowFedspaceOvercrowdedShip(galaxy, ship, targetSector, currentSectorNumber);
            }
        }

        public void CheckAndRelocateDepartingPlayerFedspaceShips(Galaxy galaxy, Player player)
        {
            if (galaxy == null || player == null)
            {
                return;
            }

            int fedspaceLimit = galaxy.GetIntProperty("fedspaceShipLimit", 10);
            if (fedspaceLimit <= 0)
            {
                return;
            }

            List<Ship> playerShips = player.ships.Values.ToList();
            foreach (Ship ship in playerShips)
            {
                if (ship.currentSectorNumber >= 1 && ship.currentSectorNumber <= 10 && ship.currentPortID == 0 && ship.currentPlanetID == 0)
                {
                    CheckAndRelocateOvercrowdedFedspaceShip(galaxy, ship, ship.currentSectorNumber ?? 0);
                }
            }
        }

        public void TowFedspaceOvercrowdedShip(Galaxy galaxy, Ship ship, int newSector, int currentSector)
        {
            String pam = ship.shipName + " was relocated to Sector " + newSector + " by Federation Traffic Control due to sector capacity limits in Sector " + currentSector + ".";
            if (!ship.piloted)
            {
                pam += " Unmanned ships in Fedspace are subject to automatic relocation.";
            }

            int previousSectorNumber = ship.currentSectorNumber ?? 0;
            Player player = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, ship.owningPlayerID);

            if (ship.currentPortID != 0)
            {
                Sector prevSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, previousSectorNumber);
                Port port = prevSector != null ? prevSector.port : null;
                if (port != null && port.portID == ship.currentPortID)
                {
                    port.currentShipID = 0;
                    Port.SavePort(port);
                }
                ship.currentPortID = 0;
                ship.dockDate = new DateTime(2000, 1, 1);
            }

            ship.RelocateToSector(newSector);

            if (ship.piloted && player != null && player.currentShipID == ship.shipID)
            {
                player.lastLocationType = LocationType.Core; player.lastSectorNumber = player.currentSectorNumber;
                player.locationType = LocationType.Core; player.currentSectorNumber = newSector;
            }

            if (player != null)
            {
                app.galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, true, pam, showAtLogin: true);
                Player.SavePlayer(player);
            }

            Ship.SaveShip(ship);
        }

        public void TowOutOfImperialSpace(Galaxy galaxy, Ship ship, int newSector, int currentSector)
        {
            String pam = ship.shipName + " was towed out of Imperial Space, pursuant to the directives delineated in Rule 23.b, Section 17."; // General message sent if not changed or modified below
            int previousSectorNumber = ship.currentSectorNumber ?? 0;
            Player player = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, ship.owningPlayerID);

            if (ship.currentPortID != 0)
            {
                Port port = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, previousSectorNumber).port;
                if (port != null && port.portID == ship.currentPortID)
                {
                    port.currentShipID = 0;
                    Port.SavePort(port);
                }
            }

            ship.RelocateToSector(newSector);

            if (ship.piloted)
            {
                if (player.currentShipID == ship.shipID)
                {
                    player.lastLocationType = LocationType.Core; player.lastSectorNumber = player.currentSectorNumber;
                    player.locationType = LocationType.Core; player.currentSectorNumber = newSector;
                }
            }

            // if ship is not pilot, send other message
            if (!ship.piloted)
            {
                pam += " Unmanned ships are considered littering.";
            }

            Ship otherShip = null;

            if (ship.IsTowingShip)
            {
                // to do
            }
            else if (ship.IsBeingTowed)
            {
                // to do
            }

            if (otherShip != null)
            {
                otherShip.lastLocationType = LocationType.Core; otherShip.lastSectorNumber = currentSector;
                otherShip.locationType = LocationType.Core; otherShip.currentSectorNumber = newSector;

                // Check if the other ship is manned and update the player's sector number
                Player otherShipPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, otherShip.owningPlayerID);
                if (otherShip.piloted && otherShipPlayer.currentShipID == otherShip.shipID)
                {
                    otherShipPlayer.lastLocationType = LocationType.Core; otherShipPlayer.lastSectorNumber = otherShipPlayer.currentSectorNumber;
                    otherShipPlayer.locationType = LocationType.Core; otherShipPlayer.currentSectorNumber = newSector;
                    Player.SavePlayer(otherShipPlayer);
                }

                // Undock the towed/towing ship if it's docked
                if (otherShip.currentPortID != 0)
                {
                    Port port = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, otherShip.Location.IsInCore ? otherShip.lastSectorNumber.Value : 0).port;
                    if (port != null && port.portID == otherShip.currentPortID)
                    {
                        port.currentShipID = 0;
                        Port.SavePort(port);
                    }
                    otherShip.currentPortID = 0;
                    otherShip.dockDate = new DateTime(2000, 1, 1);
                }

                Ship.SaveShip(otherShip);
            }

            app.galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, true, pam, showAtLogin: true);

            Ship.SaveShip(ship);
            Player.SavePlayer(player);
        }

        public void DoCleanupExturnActions(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            db.ExecuteStoredProcedure("CleanUpInvalidSectorItems", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                });

            // Purge old logs and completed bounties
            db.ExecuteStoredProcedure("PurgeOldGalaxyLogs", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@DaysToKeep", 14 },
                });

            db.ExecuteStoredProcedure("PurgeOldErrorLogs", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@DaysToKeep", 7 },
                });

            db.ExecuteStoredProcedure("PurgeOldBounties", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@DaysToKeep", 14 },
                });

            try
            {
                galaxyManager.galaxyDirectorService.PurgeOldAuditCycles(galaxy.galaxyID);
            }
            catch (Exception ex)
            {
                ExturnLogger.Log(galaxy.galaxyID, "Error purging old Galaxy Director audit cycles: " + ex.Message);
            }

            DoPveRegionalEscalationDecay(galaxy, exturnPct);

            galaxyCache.ResetCacheForExturn();
        }

        private void DoPveRegionalEscalationDecay(Galaxy galaxy, double exturnPct)
        {
            double decayRate = galaxy.GetDoubleProperty("pveRegionalEscalationDecay", 1.0) * exturnPct;
            if (decayRate <= 0) return;

            string decaySql = @"
                UPDATE PveRegionalEscalation
                SET EscalationValue = CASE
                    WHEN EscalationValue - @DecayRate < 0 THEN 0.0
                    ELSE EscalationValue - @DecayRate END,
                    LastUpdated = GETDATE()
                WHERE GalaxyID = @GalaxyID AND EscalationValue > 0;";

            db.ExecuteNonQuery(decaySql, new Dictionary<string, object>
            {
                { "@GalaxyID", galaxy.galaxyID },
                { "@DecayRate", decayRate }
            });

            ExturnLogger.Log(galaxy.galaxyID, $"Decayed regional escalation by {decayRate} for active regions.");
        }

        public void DoShipCloakExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            // check ship cloaks
            List<Ship> cloakedShips = galaxyManager.shipOps.GetCloakedShipsFromDatabase(galaxy.galaxyID);
            foreach (Ship ship in cloakedShips)
            {
                try
                {
                    ship.fuelHolds -= Convert.ToInt32(Math.Floor(galaxy.GetDoubleProperty("cloakingDeviceFuelPerDay") * exturnPct));

                    if (ship.fuelHolds <= 0)
                    {
                        ship.fuelHolds = 0;
                        ship.cloaked = false;
                    }
                    else
                    {
                        double cloakFailPct = galaxy.GetDoubleProperty("cloakingDeviceFailPct");
                        cloakFailPct += ship.daysCloaked * ship.daysCloaked;
                        cloakFailPct = cloakFailPct / 100;
                        cloakFailPct *= exturnPct;

                        if (rnd.NextDouble() < cloakFailPct)
                        {
                            ship.cloaked = false;
                        }

                    }

                    Ship.SaveShip(ship);
                }
                catch (Exception ex)
                {
                    long shipID = ship != null ? ship.shipID : 0;
                    long ownerID = ship != null ? ship.owningPlayerID : 0;
                    LogExturnItemError(galaxy.galaxyID, "SHIP CLOAK EXTURN", $"ShipID={shipID}, OwnerPlayerID={ownerID}", ex, 0, ownerID);
                }
            }

            galaxyCache.ResetCacheForExturn();
        }

        public void DoAlienExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            int pveThreatLevel = GetEffectivePveThreatLevel(galaxy);
            EnsurePveObjectives(galaxy, pveThreatLevel, rnd);

            // alien ship section
            List<AlienClass> alienClasses = galaxyManager.GetGalaxyCache(galaxy.galaxyID).alienClasses.Values.ToList();

            // move non-territory alien ships to nearby sectors
            List<Ship> alienShips = galaxyManager.alienOps.GetAlienShips(galaxy.galaxyID, true)
                .Where(ship => ship.active && !ship.disabled && ship.piloted)
                .ToList();

            foreach (Ship alienShip in alienShips)
            {
                try
                {
                    if (rnd.Next(100) < 50)
                    {
                        int prevSector = alienShip.currentSectorNumber ?? 0;
                        galaxyManager.alienOps.AlienShipsWarpedAway(galaxy.galaxyID, alienShip.currentSectorNumber ?? 0, alienShip.shipID.ToString(), null, true);
                        ExturnLogger.Log(galaxy.galaxyID, $"Alien ship '{alienShip.shipName}' (ID: {alienShip.shipID}) warped away from Sector {prevSector}.");
                    }
                }
                catch (Exception ex)
                {
                    long shipID = alienShip != null ? alienShip.shipID : 0;
                    long ownerID = alienShip != null ? alienShip.owningPlayerID : 0;
                    int sectorNumber = alienShip != null ? alienShip.currentSectorNumber ?? 0 : 0;
                    LogExturnItemError(galaxy.galaxyID, "ALIEN WARP EXTURN", $"ShipID={shipID}, OwnerPlayerID={ownerID}, SectorNumber={sectorNumber}", ex, 0, ownerID);
                }
            }

            // update all alien ship trade goods
            alienShips = galaxyManager.alienOps.GetAlienShips(galaxy.galaxyID, false)
                .Where(ship => ship.active && !ship.disabled && ship.piloted)
                .ToList();

            foreach (Ship alienShip in alienShips)
            {
                try
                {
                    // regenerate 50% trade goods of the time
                    if (rnd.Next(100) < 50)
                    {
                        alienShip.hasAlienTradeGood = true;
                    }

                    Ship.SaveShip(alienShip);
                }
                catch (Exception ex)
                {
                    long shipID = alienShip != null ? alienShip.shipID : 0;
                    long ownerID = alienShip != null ? alienShip.owningPlayerID : 0;
                    LogExturnItemError(galaxy.galaxyID, "ALIEN TRADE GOOD EXTURN", $"ShipID={shipID}, OwnerPlayerID={ownerID}", ex, 0, ownerID);
                }
            }

            galaxyCache.ResetCacheForExturn();

            // Replenish density-based roaming aliens
            galaxyManager.hostilePopulationService.ReconcileAliens(galaxy, rnd, true);

            galaxyCache.ResetCacheForExturn();

            // lastly, make sure that alien territories have enough ships in them. like at least avg 1 / territory (or about 3-5 per alien)
            // but ONLY if their homeworld is not defeated ([TO DO!])
            //************************** TO DO  ***************************************//
        }

        public void DoPirateExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            // do a datatable to get all the pirate ships and players in the galaxy
            DataTable dt = db.ExecuteStoredProcedure("GetPiratesFromDatabase", new Dictionary<String, dynamic>()
            {
                { "@GalaxyID", galaxy.galaxyID },
            });

            int pveThreatLevel = GetEffectivePveThreatLevel(galaxy);
            EnsurePveObjectives(galaxy, pveThreatLevel, rnd);
            List<String> pirateShipClasses = new List<string> { "nebulasprinter", "galacticmarauder", "huntsman", "wayfarer" };
            if (pveThreatLevel == 1)
            {
                pirateShipClasses.AddRange(new List<string> { "nebulasprinter", "nebulasprinter", "huntsman" });
            }
            else if (pveThreatLevel >= 2)
            {
                pirateShipClasses.AddRange(new List<string> { "nebulasprinter", "nebulasprinter", "nebulasprinter", "huntsman", "huntsman", "galacticmarauder" });
            }

            GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxy.galaxyID);
            pirateShipClasses = pirateShipClasses.Where((shipClassKey) => cache.shipClasses.ContainsKey(shipClassKey)).ToList();
            if (pirateShipClasses.Count == 0)
            {
                pirateShipClasses.Add("galacticmarauder");
            }

            // loop through the datatable and revive the dead pirates, assign them a new random sector and new ship
            foreach (DataRow row in dt.Rows)
            {
                Player pirate = null;
                Ship pirateShip = null;
                try
                {
                    pirate = Player.LoadPlayer(row);
                    if (pirate.currentShipID != 0)
                    {
                        pirateShip = galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, pirate.currentShipID, "");
                        if (pirateShip != null && !pirateShip.IsOperationalNpcShipFor(pirate))
                        {
                            pirate.currentShipID = 0;
                            pirateShip = null;
                        }
                    }

                    if (pirateShip == null)
                    {
                        // They are blown up and have no ship, so give them a new one and move them at the same time
                        pirateShip = new Ship();
                        Sector randomSector = GetPveObjectiveSectorNeedingGuards(galaxy, pveThreatLevel, "itemPirateNest", rnd)
                            ?? (pveThreatLevel > 0
                                ? GetRandomPveThreatSector(galaxy, pveThreatLevel, rnd)
                                : galaxyManager.sectorOps.GetRandomSector(galaxy, 1, true, true, true));
                        if (randomSector == null)
                        {
                            continue;
                        }
                        pirate.lastLocationType = LocationType.Core; pirate.lastSectorNumber = randomSector.sectorNumber;
                        pirate.locationType = LocationType.Core; pirate.currentSectorNumber = randomSector.sectorNumber;
                        int randomClassIndex = rnd.Next(pirateShipClasses.Count);
                        int randomShipnameIndex = rnd.Next(Constants.ALIEN_PIRATE_SHIP_NAMES.Count);
                        pirateShip.locationType = LocationType.Core; pirateShip.currentSectorNumber = randomSector.sectorNumber;
                        pirateShip.lastLocationType = LocationType.Core; pirateShip.lastSectorNumber = randomSector.sectorNumber;
                        pirateShip.shipName = Constants.ALIEN_PIRATE_SHIP_NAMES[randomShipnameIndex];
                        pirateShip.shipClass = cache.shipClasses[pirateShipClasses[randomClassIndex]];
                        pirateShip.shipClassKey = pirateShipClasses[randomClassIndex];
                        pirateShip.totalHolds = pirateShip.shipClass.maxHolds;
                        double minFillPct = pveThreatLevel >= 2 ? .70 : pveThreatLevel == 1 ? .50 : 0.0;
                        int minFighters = Math.Min(pirateShip.shipClass.maxFighters, Convert.ToInt32(pirateShip.shipClass.maxFighters * minFillPct));
                        int minShields = Math.Min(pirateShip.shipClass.maxShields, Convert.ToInt32(pirateShip.shipClass.maxShields * minFillPct));
                        int fighterFloor = Math.Min(pirateShip.shipClass.maxFighters, Math.Max(10, minFighters));
                        int shieldFloor = Math.Min(pirateShip.shipClass.maxShields, Math.Max(10, minShields));
                        pirateShip.fighters = rnd.Next(fighterFloor, pirateShip.shipClass.maxFighters + 1);
                        pirateShip.shields = rnd.Next(shieldFloor, pirateShip.shipClass.maxShields + 1);
                        pirateShip.credits = rnd.Next(5000) + 300;
                        pirateShip.sectorEntryReport = ""; // no reason for a pirate to have this cluttering up DB space
                        pirateShip.owningPlayerID = pirate.playerID;
                        pirateShip.galaxyID = galaxy.galaxyID;
                        pirateShip.originalOwnerName = pirate.playerName;
                        pirateShip.npcFaction = (int)Ship.FACTION_PIRATE;
                        pirateShip.npcRole = (randomSector != null && randomSector.sectorItems.Any(si => si.itemKey == "itemPirateNest"))
                            ? (int)Ship.ROLE_OBJECTIVE_GUARD
                            : (int)Ship.ROLE_ROAMING_HOSTILE;

                        // Save ship FIRST so the DB assigns a real ShipID, then link it to the player
                        Ship.SaveShip(pirateShip);
                        pirate.currentShipID = pirateShip.shipID;
                        Player.SavePlayer(pirate);

                        // Run sector defense pipeline — respawned pirate must face fortifications
                        bool survived = galaxyManager.alienOps.ResolveHostileNpcEntry(galaxy, pirate, pirateShip, randomSector);
                        if (!survived)
                        {
                            ExturnLogger.Log(galaxy.galaxyID, $"Revived pirate {pirate.playerName} (PlayerID: {pirate.playerID}) immediately destroyed by sector defenses in Sector {randomSector.sectorNumber}.");
                            continue;
                        }

                        ExturnLogger.Log(galaxy.galaxyID, $"Revived pirate {pirate.playerName} (PlayerID: {pirate.playerID}) in Sector {randomSector.sectorNumber} with new ship '{pirateShip.shipName}' (ID: {pirateShip.shipID}, Class: {pirateShip.shipClassKey}).");
                    }
                    else
                    {
                        // Not blown up, just move them and their ship to a new random sector
                        Sector randomSector = GetPveObjectiveSectorNeedingGuards(galaxy, pveThreatLevel, "itemPirateNest", rnd)
                            ?? (pveThreatLevel > 0
                                ? GetRandomPveThreatSector(galaxy, pveThreatLevel, rnd)
                                : galaxyManager.sectorOps.GetRandomSector(galaxy, 1, true, true, true));
                        if (randomSector == null)
                        {
                            continue;
                        }
                        pirate.lastLocationType = LocationType.Core; pirate.lastSectorNumber = pirate.currentSectorNumber;
                        pirate.locationType = LocationType.Core; pirate.currentSectorNumber = randomSector.sectorNumber;
                        Player.SavePlayer(pirate);

                        pirateShip.lastLocationType = LocationType.Core; pirateShip.lastSectorNumber = pirateShip.currentSectorNumber;
                        pirateShip.locationType = LocationType.Core; pirateShip.currentSectorNumber = randomSector.sectorNumber;
                        Ship.SaveShip(pirateShip);

                        // Run sector defense pipeline — relocated pirate must face fortifications
                        bool survived = galaxyManager.alienOps.ResolveHostileNpcEntry(galaxy, pirate, pirateShip, randomSector);
                        if (!survived)
                        {
                            ExturnLogger.Log(galaxy.galaxyID, $"Pirate {pirate.playerName} (PlayerID: {pirate.playerID}) destroyed by sector defenses in Sector {randomSector.sectorNumber}.");
                            continue;
                        }

                        ExturnLogger.Log(galaxy.galaxyID, $"Moved pirate {pirate.playerName} (PlayerID: {pirate.playerID}) from Sector {pirateShip.lastSectorNumber} to Sector {pirateShip.currentSectorNumber}.");
                    }
                }
                catch (Exception ex)
                {
                    long playerID = pirate != null ? pirate.playerID : 0;
                    long userID = pirate != null ? pirate.userID : 0;
                    string playerName = pirate != null ? pirate.playerName : "";
                    long shipID = pirateShip != null ? pirateShip.shipID : pirate != null ? pirate.currentShipID : 0;
                    LogExturnItemError(galaxy.galaxyID, "PIRATE EXTURN", $"PlayerID={playerID}, UserID={userID}, PlayerName={playerName}, ShipID={shipID}", ex, userID, playerID);
                }
            }

            // Replenish density-based roaming pirates
            galaxyManager.hostilePopulationService.ReconcilePirates(galaxy, rnd, true);

            galaxyCache.ResetCacheForExturn();
        }

        public void DoPoliceExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            // do a datatable to get all the police in the galaxy
            DataTable dt = db.ExecuteStoredProcedure("GetPoliceFromDatabase", new Dictionary<String, dynamic>()
            {
                { "@GalaxyID", galaxy.galaxyID },
            });

            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            string jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0,1", npcUser);
            List<Sector> sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            sectors = sectors.OrderBy(x => rnd.Next()).ToList();
            int sectorIndex = 0;

            // loop through the datatable and move them back to rings 0 and 1 where they belong, if they have strayed
            foreach (DataRow row in dt.Rows)
            {
                Player police = null;
                Ship policeShip = null;
                try
                {
                    police = Player.LoadPlayer(row);
                    policeShip = galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, police.currentShipID, "");
                    if (policeShip == null || !policeShip.IsOperationalNpcShipFor(police))
                    {
                        if (police.currentShipID != 0)
                        {
                            police.currentShipID = 0;
                            Player.SavePlayer(police);
                        }
                        continue;
                    }

                    Sector sector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, policeShip.Location.IsInCore ? policeShip.currentSectorNumber.Value : 0);

                    if (sector != null)
                    {
                        // if sector ring is not 0 or 1, move them back to ring 0 or 1
                        if (sector.ring != 0 && sector.ring != 1)
                        {
                            // They are in the wrong ring, so move them back to ring 0 or 1
                            Sector randomSector = sectors[sectorIndex++];
                            police.lastLocationType = LocationType.Core; police.lastSectorNumber = randomSector.sectorNumber;
                            police.locationType = LocationType.Core; police.currentSectorNumber = randomSector.sectorNumber;
                            policeShip.locationType = LocationType.Core; policeShip.currentSectorNumber = randomSector.sectorNumber;
                            policeShip.lastLocationType = LocationType.Core; policeShip.lastSectorNumber = randomSector.sectorNumber;
                            Ship.SaveShip(policeShip);
                            Player.SavePlayer(police);
                            ExturnLogger.Log(galaxy.galaxyID, $"Moved police {police.playerName} (PlayerID: {police.playerID}) back to Ring {randomSector.ring} (Sector {randomSector.sectorNumber}) from Sector {police.lastSectorNumber}.");
                        }

                        // also set their holds fighters and shields to max just in case
                        policeShip.fighters = policeShip.shipClass.maxFighters;
                        policeShip.shields = policeShip.shipClass.maxShields;
                        policeShip.totalHolds = policeShip.shipClass.maxHolds;
                        Ship.SaveShip(policeShip);
                    }
                }
                catch (Exception ex)
                {
                    long playerID = police != null ? police.playerID : 0;
                    long userID = police != null ? police.userID : 0;
                    string playerName = police != null ? police.playerName : "";
                    long shipID = policeShip != null ? policeShip.shipID : police != null ? police.currentShipID : 0;
                    LogExturnItemError(galaxy.galaxyID, "POLICE EXTURN", $"PlayerID={playerID}, UserID={userID}, PlayerName={playerName}, ShipID={shipID}", ex, userID, playerID);
                }
            }

            galaxyCache.ResetCacheForExturn();

        }

        public void DoKarenExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            // Karen is a unique NPC who patrols Ring 1 - move her around during exturns
            Player karen = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.KAREN_NAME);
            
            if (karen == null)
            {
                // Karen doesn't exist in this galaxy yet, skip
                return;
            }

            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            string jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "1", npcUser);
            List<Sector> sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            
            if (sectors.Count == 0)
            {
                // Fallback to ring 0,1 if ring 1 has no sectors
                jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0,1", npcUser);
                sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            }

            sectors = sectors.OrderBy(x => rnd.Next()).ToList();
            Sector newSector = sectors.First();
            Ship karenShip = karen.currentShipID > 0
                ? galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, karen.currentShipID, "")
                : null;
            if (karenShip != null && !karenShip.IsOperationalNpcShipFor(karen))
            {
                karen.currentShipID = 0;
                karenShip = null;
            }

            if (karenShip == null)
            {
                // Karen was blown up! Give her a new ship (she's persistent like that)
                karenShip = new Ship();
                karen.lastLocationType = LocationType.Core; karen.lastSectorNumber = newSector.sectorNumber;
                karen.locationType = LocationType.Core; karen.currentSectorNumber = newSector.sectorNumber;
                
                karenShip.locationType = LocationType.Core; karenShip.currentSectorNumber = newSector.sectorNumber;
                karenShip.lastLocationType = LocationType.Core; karenShip.lastSectorNumber = newSector.sectorNumber;
                karenShip.shipName = Constants.KAREN_SHIP_NAME;
                karenShip.shipClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID).shipClasses[Constants.KAREN_SHIP_CLASS];
                karenShip.shipClassKey = Constants.KAREN_SHIP_CLASS;
                karenShip.totalHolds = karenShip.shipClass.maxHolds;
                karenShip.fighters = karenShip.shipClass.maxFighters;
                karenShip.shields = karenShip.shipClass.maxShields;
                karenShip.credits = 0;
                karenShip.sectorEntryReport = "";
                karenShip.owningPlayerID = karen.playerID;
                karenShip.galaxyID = galaxy.galaxyID;
                karenShip.originalOwnerName = karen.playerName;

                // Save ship FIRST so the DB assigns a real ShipID, then link it to Karen
                Ship.SaveShip(karenShip);
                karen.currentShipID = karenShip.shipID;
                Player.SavePlayer(karen);

                galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Karen has obtained a new ship and resumed patrol.");
                ExturnLogger.Log(galaxy.galaxyID, $"Revived Karen (PlayerID: {karen.playerID}) in Sector {newSector.sectorNumber} with new ship '{karenShip.shipName}' (ID: {karenShip.shipID}).");
            }
            else
            {
                // Karen is alive, just move her to a new sector in Ring 1
                karen.lastLocationType = LocationType.Core; karen.lastSectorNumber = karen.currentSectorNumber;
                karen.locationType = LocationType.Core; karen.currentSectorNumber = newSector.sectorNumber;
                Player.SavePlayer(karen);

                // Update her ship location and restore stats
                karenShip.lastLocationType = LocationType.Core; karenShip.lastSectorNumber = karenShip.currentSectorNumber;
                karenShip.locationType = LocationType.Core; karenShip.currentSectorNumber = newSector.sectorNumber;
                karenShip.fighters = karenShip.shipClass.maxFighters;
                karenShip.shields = karenShip.shipClass.maxShields;
                karenShip.totalHolds = karenShip.shipClass.maxHolds;
                Ship.SaveShip(karenShip);
                ExturnLogger.Log(galaxy.galaxyID, $"Moved Karen (PlayerID: {karen.playerID}) from Sector {karen.lastSectorNumber} to Sector {karen.currentSectorNumber}.");
            }

            galaxyCache.ResetCacheForExturn();
        }

        public void DoScrapsExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            // Scraps is a malfunctioning service drone who patrols Ring 0 - move him around during exturns
            Player scraps = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.SCRAPS_NAME);
            
            if (scraps == null)
            {
                // Scraps doesn't exist in this galaxy yet, skip
                return;
            }

            SectorumUser npcUser = app.securityManager.GetUser("npcuser", "", "");
            string jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0", npcUser);
            List<Sector> sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            
            if (sectors.Count == 0)
            {
                // Fallback to ring 0,1 if ring 0 has no sectors
                jsonSectors = galaxyManager.sectorOps.GetSectorsInSpecificRings(galaxy.galaxyID, "0,1", npcUser);
                sectors = JsonConvert.DeserializeObject<List<Sector>>(jsonSectors);
            }

            sectors = sectors.OrderBy(x => rnd.Next()).ToList();
            Sector newSector = sectors.First();
            Ship scrapsShip = scraps.currentShipID > 0
                ? galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, scraps.currentShipID, "")
                : null;
            if (scrapsShip != null && !scrapsShip.IsOperationalNpcShipFor(scraps))
            {
                scraps.currentShipID = 0;
                scrapsShip = null;
            }

            if (scrapsShip == null)
            {
                // Scraps was blown up! Give him a new ship (he just keeps rebuilding himself)
                scrapsShip = new Ship();
                scraps.lastLocationType = LocationType.Core; scraps.lastSectorNumber = newSector.sectorNumber;
                scraps.locationType = LocationType.Core; scraps.currentSectorNumber = newSector.sectorNumber;
                
                scrapsShip.locationType = LocationType.Core; scrapsShip.currentSectorNumber = newSector.sectorNumber;
                scrapsShip.lastLocationType = LocationType.Core; scrapsShip.lastSectorNumber = newSector.sectorNumber;
                scrapsShip.shipName = Constants.SCRAPS_SHIP_NAME;
                scrapsShip.shipClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID).shipClasses[Constants.SCRAPS_SHIP_CLASS];
                scrapsShip.shipClassKey = Constants.SCRAPS_SHIP_CLASS;
                scrapsShip.totalHolds = scrapsShip.shipClass.maxHolds;
                scrapsShip.fighters = scrapsShip.shipClass.maxFighters;
                scrapsShip.shields = scrapsShip.shipClass.maxShields;
                scrapsShip.credits = 0;
                scrapsShip.sectorEntryReport = "";
                scrapsShip.owningPlayerID = scraps.playerID;
                scrapsShip.galaxyID = galaxy.galaxyID;
                scrapsShip.originalOwnerName = scraps.playerName;
                scrapsShip.password = Guid.NewGuid().ToString();

                // Save ship FIRST so the DB assigns a real ShipID, then link it to Scraps
                Ship.SaveShip(scrapsShip);
                scraps.currentShipID = scrapsShip.shipID;
                Player.SavePlayer(scraps);

                galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Scraps has reassembled and resumed patrol.");
                ExturnLogger.Log(galaxy.galaxyID, $"Revived Scraps (PlayerID: {scraps.playerID}) in Sector {newSector.sectorNumber} with new ship '{scrapsShip.shipName}' (ID: {scrapsShip.shipID}).");
            }
            else
            {
                // Scraps is alive, just move him to a new sector in Ring 0
                scraps.lastLocationType = LocationType.Core; scraps.lastSectorNumber = scraps.currentSectorNumber;
                scraps.locationType = LocationType.Core; scraps.currentSectorNumber = newSector.sectorNumber;
                Player.SavePlayer(scraps);

                // Update his ship location and restore stats
                scrapsShip.lastLocationType = LocationType.Core; scrapsShip.lastSectorNumber = scrapsShip.currentSectorNumber;
                scrapsShip.locationType = LocationType.Core; scrapsShip.currentSectorNumber = newSector.sectorNumber;
                scrapsShip.fighters = scrapsShip.shipClass.maxFighters;
                scrapsShip.shields = scrapsShip.shipClass.maxShields;
                scrapsShip.totalHolds = scrapsShip.shipClass.maxHolds;
                Ship.SaveShip(scrapsShip);
                ExturnLogger.Log(galaxy.galaxyID, $"Moved Scraps (PlayerID: {scraps.playerID}) from Sector {scraps.lastSectorNumber} to Sector {scraps.currentSectorNumber}.");
            }

            galaxyCache.ResetCacheForExturn();
        }

        public void DoTomExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            Player tom = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.TOM_NAME);
            if (tom == null)
            {
                return;
            }

            int targetSectorNum = rnd.Next(1, 101);
            Sector newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, targetSectorNum);
            if (newSector == null)
            {
                newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, 1);
            }

            if (newSector == null)
            {
                return;
            }
            Ship tomShip = tom.currentShipID > 0
                ? galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, tom.currentShipID, "")
                : null;
            if (tomShip != null && !tomShip.IsOperationalNpcShipFor(tom))
            {
                tom.currentShipID = 0;
                tomShip = null;
            }

            if (tomShip == null)
            {
                // Tom was destroyed! Revive him
                tomShip = new Ship();
                tom.lastLocationType = LocationType.Core; tom.lastSectorNumber = newSector.sectorNumber;
                tom.locationType = LocationType.Core; tom.currentSectorNumber = newSector.sectorNumber;

                tomShip.locationType = LocationType.Core; tomShip.currentSectorNumber = newSector.sectorNumber;
                tomShip.lastLocationType = LocationType.Core; tomShip.lastSectorNumber = newSector.sectorNumber;
                tomShip.shipName = Constants.TOM_SHIP_NAME;
                tomShip.shipClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID).shipClasses[Constants.TOM_SHIP_CLASS];
                tomShip.shipClassKey = Constants.TOM_SHIP_CLASS;
                tomShip.totalHolds = tomShip.shipClass.maxHolds;
                tomShip.fighters = tomShip.shipClass.maxFighters;
                tomShip.shields = tomShip.shipClass.maxShields;
                tomShip.credits = 10101; 
                tomShip.sectorEntryReport = "";
                tomShip.owningPlayerID = tom.playerID;
                tomShip.galaxyID = galaxy.galaxyID;
                tomShip.originalOwnerName = tom.playerName;
                tomShip.password = Guid.NewGuid().ToString();

                Ship.SaveShip(tomShip);
                tom.currentShipID = tomShip.shipID;
                Player.SavePlayer(tom);

                galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Tinfoil Tom has been revived by the Great Cursor and returned to patrol.");
                ExturnLogger.Log(galaxy.galaxyID, $"Revived Tinfoil Tom (PlayerID: {tom.playerID}) in Sector {newSector.sectorNumber} with new ship '{tomShip.shipName}' (ID: {tomShip.shipID}).");
            }
            else
            {
                // Tom is alive, just move him to a new sector <= 100 and restore stats
                tom.lastLocationType = LocationType.Core; tom.lastSectorNumber = tom.currentSectorNumber;
                tom.locationType = LocationType.Core; tom.currentSectorNumber = newSector.sectorNumber;
                Player.SavePlayer(tom);

                tomShip.lastLocationType = LocationType.Core; tomShip.lastSectorNumber = tomShip.currentSectorNumber;
                tomShip.locationType = LocationType.Core; tomShip.currentSectorNumber = newSector.sectorNumber;
                tomShip.fighters = tomShip.shipClass.maxFighters;
                tomShip.shields = tomShip.shipClass.maxShields;
                tomShip.totalHolds = tomShip.shipClass.maxHolds;
                Ship.SaveShip(tomShip);
                ExturnLogger.Log(galaxy.galaxyID, $"Moved Tinfoil Tom (PlayerID: {tom.playerID}) from Sector {tom.lastSectorNumber} to Sector {tom.currentSectorNumber}.");
            }

            galaxyCache.ResetCacheForExturn();
        }

        public void DoTomTurnTick(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            Player tom = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.TOM_NAME);
            if (tom == null || tom.currentShipID == 0)
            {
                return;
            }

            Ship tomShip = galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, tom.currentShipID, "");
            if (tomShip == null || !tomShip.IsOperationalNpcShipFor(tom))
            {
                return;
            }

            int targetSectorNum = rnd.Next(1, 101);
            Sector newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, targetSectorNum);
            if (newSector == null)
            {
                newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, 1);
            }

            if (newSector != null)
            {
                tom.lastLocationType = LocationType.Core; tom.lastSectorNumber = tom.currentSectorNumber;
                tom.locationType = LocationType.Core; tom.currentSectorNumber = newSector.sectorNumber;
                Player.SavePlayer(tom);

                tomShip.lastLocationType = LocationType.Core; tomShip.lastSectorNumber = tomShip.currentSectorNumber;
                tomShip.locationType = LocationType.Core; tomShip.currentSectorNumber = newSector.sectorNumber;
                Ship.SaveShip(tomShip);

                galaxyCache.ResetCacheForExturn();
            }
        }

        public void DoBlorpExturns(GalaxyCache galaxyCache, Galaxy galaxy, double exturnPct, Random rnd)
        {
            Player blorp = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.BLORP_NAME);
            if (blorp == null)
            {
                return;
            }

            int targetSectorNum = rnd.Next(1, 301);
            Sector newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, targetSectorNum);
            if (newSector == null)
            {
                newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, 1);
            }

            if (newSector == null)
            {
                return;
            }
            Ship blorpShip = blorp.currentShipID > 0
                ? galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, blorp.currentShipID, "")
                : null;
            if (blorpShip != null && !blorpShip.IsOperationalNpcShipFor(blorp))
            {
                blorp.currentShipID = 0;
                blorpShip = null;
            }

            if (blorpShip == null)
            {
                // Blorp was destroyed! Revive him
                blorpShip = new Ship();
                blorp.lastLocationType = LocationType.Core; blorp.lastSectorNumber = newSector.sectorNumber;
                blorp.locationType = LocationType.Core; blorp.currentSectorNumber = newSector.sectorNumber;

                blorpShip.locationType = LocationType.Core; blorpShip.currentSectorNumber = newSector.sectorNumber;
                blorpShip.lastLocationType = LocationType.Core; blorpShip.lastSectorNumber = newSector.sectorNumber;
                blorpShip.shipName = Constants.BLORP_SHIP_NAME;
                blorpShip.shipClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxy.galaxyID).shipClasses[Constants.BLORP_SHIP_CLASS];
                blorpShip.shipClassKey = Constants.BLORP_SHIP_CLASS;
                blorpShip.totalHolds = blorpShip.shipClass.maxHolds;
                blorpShip.fighters = blorpShip.shipClass.maxFighters;
                blorpShip.shields = blorpShip.shipClass.maxShields;
                blorpShip.credits = 5000; 
                blorpShip.sectorEntryReport = "";
                blorpShip.owningPlayerID = blorp.playerID;
                blorpShip.galaxyID = galaxy.galaxyID;
                blorpShip.originalOwnerName = blorp.playerName;
                blorpShip.password = Guid.NewGuid().ToString();

                Ship.SaveShip(blorpShip);
                blorp.currentShipID = blorpShip.shipID;
                Player.SavePlayer(blorp);

                galaxyManager.AddSystemLogEntry(galaxy.galaxyID, 0, "Blorp has been revived and returned to being a tourist.");
                ExturnLogger.Log(galaxy.galaxyID, $"Revived Blorp (PlayerID: {blorp.playerID}) in Sector {newSector.sectorNumber} with new ship '{blorpShip.shipName}' (ID: {blorpShip.shipID}).");
            }
            else
            {
                // Blorp is alive, just move him to a new sector <= 300 and restore stats
                blorp.lastLocationType = LocationType.Core; blorp.lastSectorNumber = blorp.currentSectorNumber;
                blorp.locationType = LocationType.Core; blorp.currentSectorNumber = newSector.sectorNumber;
                Player.SavePlayer(blorp);

                blorpShip.lastLocationType = LocationType.Core; blorpShip.lastSectorNumber = blorpShip.currentSectorNumber;
                blorpShip.locationType = LocationType.Core; blorpShip.currentSectorNumber = newSector.sectorNumber;
                blorpShip.fighters = blorpShip.shipClass.maxFighters;
                blorpShip.shields = blorpShip.shipClass.maxShields;
                blorpShip.totalHolds = blorpShip.shipClass.maxHolds;
                Ship.SaveShip(blorpShip);
                ExturnLogger.Log(galaxy.galaxyID, $"Moved Blorp (PlayerID: {blorp.playerID}) from Sector {blorp.lastSectorNumber} to Sector {blorp.currentSectorNumber}.");
            }

            galaxyCache.ResetCacheForExturn();
        }

        public void DoBlorpTurnTick(GalaxyCache galaxyCache, Galaxy galaxy, Random rnd)
        {
            Player blorp = galaxyManager.playerOps.GetPlayerByPlayerName(galaxy.galaxyID, Constants.BLORP_NAME);
            if (blorp == null || blorp.currentShipID == 0)
            {
                return;
            }

            Ship blorpShip = galaxyManager.shipOps.GetShipFromDatabase(galaxy.galaxyID, blorp.currentShipID, "");
            if (blorpShip == null || !blorpShip.IsOperationalNpcShipFor(blorp))
            {
                return;
            }

            int targetSectorNum = rnd.Next(1, 301);
            Sector newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, targetSectorNum);
            if (newSector == null)
            {
                newSector = galaxyManager.sectorOps.GetSector(galaxy.galaxyID, 1);
            }

            if (newSector != null)
            {
                blorp.lastLocationType = LocationType.Core; blorp.lastSectorNumber = blorp.currentSectorNumber;
                blorp.locationType = LocationType.Core; blorp.currentSectorNumber = newSector.sectorNumber;
                Player.SavePlayer(blorp);

                blorpShip.lastLocationType = LocationType.Core; blorpShip.lastSectorNumber = blorpShip.currentSectorNumber;
                blorpShip.locationType = LocationType.Core; blorpShip.currentSectorNumber = newSector.sectorNumber;
                Ship.SaveShip(blorpShip);

                galaxyCache.ResetCacheForExturn();
            }
        }

        public String PlayerLaunchedGalaxy(long galaxyID, SectorumUser user, bool isSwarm = false)
        {
            // Enforce billing lock on launch into private hosted galaxies.
            // Privileged admins may bypass for administration/testing.
            Galaxy launchGalaxy = GetGalaxy(galaxyID);
            if (launchGalaxy != null && launchGalaxy.isPrivateHosted && launchGalaxy.lockedForBilling && !user.isSuperAdmin)
            {
                return ProtocolCodes.GALAXY_LOCKED_FOR_BILLING;
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user); // this will load the currently launching player into the cache so they count for stats

            if (player == null) // this would happen if the server was restarted and the user had a cached version of a player
            {
                return ProtocolCodes.SESSION_EXPIRED;
            }

            DateTime nowUtc = DateTime.UtcNow;
            player.previousConnectionUtc = player.lastConnectionUtc;
            player.lastConnectionUtc = nowUtc;
            try
            {
                DataTable connectionTimes = db.ExecuteSQL(@"
                    UPDATE Player
                    SET PreviousConnectionUtc = LastConnectionUtc,
                        LastConnectionUtc = @NowUtc
                    OUTPUT INSERTED.PreviousConnectionUtc, INSERTED.LastConnectionUtc
                    WHERE PlayerID = @PlayerID",
                    new Dictionary<string, object> { { "@PlayerID", player.playerID }, { "@NowUtc", nowUtc } });
                if (connectionTimes.Rows.Count > 0)
                {
                    DataRow row = connectionTimes.Rows[0];
                    player.previousConnectionUtc = row["PreviousConnectionUtc"] != DBNull.Value
                        ? DateTime.SpecifyKind(Convert.ToDateTime(row["PreviousConnectionUtc"]), DateTimeKind.Utc)
                        : (DateTime?)null;
                    player.lastConnectionUtc = DateTime.SpecifyKind(Convert.ToDateTime(row["LastConnectionUtc"]), DateTimeKind.Utc);
                }
            }
            catch (Exception ex)
            {
                SectorumApp.Instance?.logToDisk("Error updating Player connection timestamps: " + ex.Message);
            }

            if (!string.IsNullOrEmpty(user?.sessionGUID))
            {
                var session = SectorumApp.Instance.GetSession(user.sessionGUID);
                if (session != null)
                {
                    session["previousConnectionUtc"] = player.previousConnectionUtc;
                    session["lastConnectionUtc"] = player.lastConnectionUtc;
                }
            }

            if (isSwarm)
            {
                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " logged in via S.W.A.R.M.");
            }
            else
            {
                List<string> arrivalMessages = new List<string>
                {
                    " arrives... in style.",
                    " warps into the fray, engines blazing.",
                    " has entered the galaxy.",
                    " emerges from hyperspace, ready for action.",
                    " appears, altering the cosmic balance.",
                    " cruises in, starship engines humming a tune of adventure.",
                    " arrives, cloaked in interstellar mystery.",
                    " drifts in, riding the solar winds like a legend.",
                    " materializes from the quantum realm, looking confused.",
                    " drops out of warp speed with a loud sonic boom!",
                    " slips through a rift in space-time, right on schedule.",
                    " descends like a comet from the outer rim.",
                    " boots up their warp drive and makes a grand entrance.",
                    " floats in, surrounded by a faint stardust glow.",
                    " teleports into the system, smelling faintly of ozone.",
                    " glides in on a wave of pure dark energy.",
                    " has arrived, and the stars themselves seem to whisper.",
                    " streaks across the cosmic void, leaving a neon trail.",
                    " rises from the stellar dust, ready to conquer.",
                    " makes a textbook sublight entry, turning heads."
                };

                Random random = SectorumApp.Instance.GetRandom();
                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + arrivalMessages[random.Next(arrivalMessages.Count)]);
            }

            return GetActivePlayerData(galaxyID);
        }

        public String PlayerLeftGalaxy(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user); // this will load the currently launching player into the cache so they count for stats

            if (player != null && galaxy != null)
            {
                CheckAndRelocateDepartingPlayerFedspaceShips(galaxy, player);
            }

            if (gc.lastPlayerAccess.ContainsKey(player.playerID))
            {
                DateTime removedAccess;
                gc.lastPlayerAccess.TryRemove(player.playerID, out removedAccess);
            }

            if (gc.playersByUserID.ContainsKey(player.userID))
            {
                Player removedPlayer;
                gc.playersByUserID.TryRemove(player.userID, out removedPlayer);
            }

            if (gc.playerIDUserIDMap.ContainsKey(player.playerID))
            {
                long removedUserID;
                gc.playerIDUserIDMap.TryRemove(player.playerID, out removedUserID);
            }

            if (gc.userIDPlayerIDMap.ContainsKey(player.userID))
            {
                long removedPlayerID;
                gc.userIDPlayerIDMap.TryRemove(player.userID, out removedPlayerID);
            }

            GetActivePlayerData(galaxyID);

            return ProtocolCodes.SUCCESS;
        }

        public String UpdateGalaxyStatus(long galaxyID, bool locked, bool closed, String textMessage, String staticAlert, SectorumUser user)
        {
            foreach (GalaxyCache gc in galaxyManager.galaxyCaches.Values)
            {
                Galaxy galaxy = gc.galaxy;

                if (galaxyID == 0 || galaxy.galaxyID == galaxyID)
                {

                    bool statusChanged = false;

                    if (galaxy.locked != locked)
                    {
                        galaxy.locked = locked;
                        statusChanged = true;
                    }

                    if (galaxy.closed != closed)
                    {
                        galaxy.closed = closed;
                        statusChanged = true;
                    }

                    if (galaxy.alertMessage != staticAlert)
                    {
                        galaxy.alertMessage = staticAlert;
                        statusChanged = true;
                    }

                    if (statusChanged || textMessage != "EMPTY")
                    {
                        Message msg = new Message(galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "galaxystatusupdate");
                        msg.data = (galaxy.locked ? "1" : "0") + Constants.TW_SEPARATOR + (galaxy.closed ? "1" : "0") + Constants.TW_SEPARATOR + textMessage + Constants.TW_SEPARATOR + galaxy.alertMessage;

                        galaxyManager.messenger.SendGalaxyMessage(galaxy.galaxyID, msg, false);
                    }

                    if (statusChanged)
                    {
                        Galaxy.SaveGalaxy(galaxy);
                    }
                }
            }

            return ProtocolCodes.SUCCESS;
        }

        public void MigrateExistingGalaxiesHostileSettings()
        {
            try
            {
                var galaxies = GetGalaxies().Values.Where(galaxy => galaxy.active);
                foreach (var galaxy in galaxies)
                {
                    Dictionary<string, string> changedProperties = new Dictionary<string, string>();

                    // piratesPer100Sectors
                    if (!galaxy.properties.ContainsKey("piratesPer100Sectors"))
                    {
                        galaxy.properties["piratesPer100Sectors"] = galaxy.GetDefaultPirateDensity().ToString();
                        changedProperties["piratesPer100Sectors"] = galaxy.properties["piratesPer100Sectors"];
                    }
                    else
                    {
                        if (!double.TryParse(galaxy.properties["piratesPer100Sectors"], out double pVal) || pVal < 0)
                        {
                            galaxy.properties["piratesPer100Sectors"] = galaxy.GetDefaultPirateDensity().ToString();
                            changedProperties["piratesPer100Sectors"] = galaxy.properties["piratesPer100Sectors"];
                        }
                    }

                    // roamingAliensPer100Sectors
                    if (!galaxy.properties.ContainsKey("roamingAliensPer100Sectors"))
                    {
                        galaxy.properties["roamingAliensPer100Sectors"] = galaxy.GetDefaultAlienDensity().ToString();
                        changedProperties["roamingAliensPer100Sectors"] = galaxy.properties["roamingAliensPer100Sectors"];
                    }
                    else
                    {
                        if (!double.TryParse(galaxy.properties["roamingAliensPer100Sectors"], out double aVal) || aVal < 0 || Math.Abs(aVal - 5.0) < 0.0001)
                        {
                            galaxy.properties["roamingAliensPer100Sectors"] = galaxy.GetDefaultAlienDensity().ToString();
                            changedProperties["roamingAliensPer100Sectors"] = galaxy.properties["roamingAliensPer100Sectors"];
                        }
                    }

                    foreach (var property in changedProperties)
                    {
                        db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<string, dynamic>
                        {
                            { "@GalaxyID", galaxy.galaxyID },
                            { "@PropName", property.Key },
                            { "@PropValue", property.Value }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk("Error in MigrateExistingGalaxiesHostileSettings: " + ex.Message + "\n" + ex.StackTrace);
            }
        }
    }
}
