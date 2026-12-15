using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Web;
using Sectorum.Models;
using Sectorum.Services;
using System.Timers;
using System.Numerics;

namespace Sectorum
{
    public class GalaxyCache
    {
        public const int RaidCooldownSeconds = 5 * 60;

        public long galaxyID = 0;
        public Galaxy galaxy = null;
        public ConcurrentDictionary<int, Sector> sectors = null;
        public ConcurrentDictionary<long, Player> playersByUserID = null; // players by user id
        public ConcurrentDictionary<long, long> userIDPlayerIDMap = null; // players by useid : playerid
        public ConcurrentDictionary<long, long> playerIDUserIDMap = null; // players by playerid : userid
        private ConcurrentDictionary<long, object> planetLocationLocks = null;
        private ConcurrentDictionary<int, object> sectorCacheLocks = null;
        public Dictionary<String, ShipClass> shipClasses = null;
        public Dictionary<String, PlanetClass> planetClasses = null;
        public Dictionary<String, AlienClass> alienClasses = null;
        public List<String> exploredNavHazSectors = new List<string>();

        public Dictionary<long, List<Message>> playerMessages = null;
        public Dictionary<int, List<Message>> sectorMessages = null;

        public List<ChatMessage> globalChatMessages = null;
        public Dictionary<long, List<ChatMessage>> playerChatMessages = null;
        public List<GalaxyLog> logEntries = null;

        // to prevent two players from attacking each other at same time, or to prevent a player from hitting "warp" on
        // their client before an attack has fully resolved, we immediately put battles in memory in this variable;
        // we do it first thing when a battle starts
        public Dictionary<long, DateTime> playersInBattle = null;


        // these two dictionaries help us clear cache of outdated data
        public ConcurrentDictionary<int, DateTime> lastSectorAccess = null;
        public ConcurrentDictionary<long, DateTime> lastPlayerAccess = null;
        public Dictionary<long, DateTime> lastKarenHail = null; // tracks when each player was last hailed by Karen (cooldown)
        public bool forceKarenHail = false; // Debug flag: set to true to force Karen to always hail (skips random chance and cooldown)
        public Dictionary<long, DateTime> lastScrapsInteraction = null; // tracks when each player was last "repaired" by Scraps (cooldown)
        public bool forceScrapsInteraction = false; // Debug flag: set to true to force Scraps to always interact (skips random chance and cooldown)
        public Dictionary<string, DateTime> raidCooldowns = null; // tracks per-player-per-target raid cooldowns (key: "playerID_shipID")
        public Dictionary<long, DateTime> lastTomInteraction = null; // tracks when each player was last hailed by Tom (cooldown)
        public bool forceTomInteraction = false; // Debug flag: set to true to force Tom to always interact (skips random chance and cooldown)
        public Dictionary<long, DateTime> lastBlorpInteraction = null; // tracks when each player was last hailed by Blorp (cooldown)
        public bool forceBlorpInteraction = false; // Debug flag: set to true to force Blorp to always interact (skips random chance and cooldown)

        public int galacticHubSectorNumber = 0;
        public int totalPlayers = 0;


        // this list contains the list of planets with active red matter bombs on them
        // it will be null until we first load them when app starts up
        public Dictionary<int, Timer> redMatterTimers = null;
        public Dictionary<int, Planet> redMatterPlanets = null;
        public readonly object redMatterLock = new object();


        public GalaxyCache(Galaxy galaxy)
        {
            this.galaxy = galaxy;
            galaxyID = galaxy.galaxyID;

            sectors = new ConcurrentDictionary<int, Sector>();
            playersByUserID = new ConcurrentDictionary<long, Player>();
            userIDPlayerIDMap = new ConcurrentDictionary<long, long>();
            playerIDUserIDMap = new ConcurrentDictionary<long, long>();
            planetLocationLocks = new ConcurrentDictionary<long, object>();
            sectorCacheLocks = new ConcurrentDictionary<int, object>();
            shipClasses = new Dictionary<string, ShipClass>();
            planetClasses = new Dictionary<string, PlanetClass>();
            alienClasses = new Dictionary<string, AlienClass>();
            playerMessages = new Dictionary<long, List<Message>>();
            sectorMessages = new Dictionary<int, List<Message>>();
            globalChatMessages = new List<ChatMessage>();
            playerChatMessages = new Dictionary<long, List<ChatMessage>>();
            lastSectorAccess = new ConcurrentDictionary<int, DateTime>();
            lastPlayerAccess = new ConcurrentDictionary<long, DateTime>();
            lastKarenHail = new Dictionary<long, DateTime>();
            lastScrapsInteraction = new Dictionary<long, DateTime>();
            lastTomInteraction = new Dictionary<long, DateTime>();
            lastBlorpInteraction = new Dictionary<long, DateTime>();
            raidCooldowns = new Dictionary<string, DateTime>();
            logEntries = new List<GalaxyLog>();
            exploredNavHazSectors = new List<string>();
            playersInBattle = new Dictionary<long, DateTime>();

            galacticHubSectorNumber = 0;
            totalPlayers = 0;
        }

        /// <summary>
        /// Serializes planet movement with ship landing and launching inside this
        /// galaxy cache. Locks live for the cache lifetime so waiting requests can
        /// never observe a replacement lock for the same planet.
        /// </summary>
        public object GetPlanetLocationLock(long planetID)
        {
            return planetLocationLocks.GetOrAdd(planetID, _ => new object());
        }

        public object GetSectorCacheLock(int sectorNumber)
        {
            return sectorCacheLocks.GetOrAdd(sectorNumber, _ => new object());
        }

        public int GetRaidCooldownSecondsRemaining(long playerID, long targetShipID, DateTime now)
        {
            string key = playerID + "_" + targetShipID;
            lock (raidCooldowns)
            {
                if (!raidCooldowns.TryGetValue(key, out DateTime lastRaidTime))
                {
                    return 0;
                }

                double elapsedSeconds = (now - lastRaidTime).TotalSeconds;
                if (elapsedSeconds >= RaidCooldownSeconds)
                {
                    raidCooldowns.Remove(key);
                    return 0;
                }

                return Math.Max(0, (int)Math.Ceiling(RaidCooldownSeconds - elapsedSeconds));
            }
        }

        public void RecordRaidCooldown(long playerID, long targetShipID, DateTime now)
        {
            string key = playerID + "_" + targetShipID;
            lock (raidCooldowns)
            {
                raidCooldowns[key] = now;
            }
        }

        public void RemoveSector(int sectorNumber)
        {
            lock (GetSectorCacheLock(sectorNumber))
            {
                sectors.TryRemove(sectorNumber, out _);
                lastSectorAccess.TryRemove(sectorNumber, out _);
            }
        }

        public void ResetCacheForExturn()
        {
            // this is the critical section; it will force all sectors and player data to be re-loaded fresh post-exturn
            sectors = new ConcurrentDictionary<int, Sector>();
            playersByUserID = new ConcurrentDictionary<long, Player>();
            userIDPlayerIDMap = new ConcurrentDictionary<long, long>();
            playerIDUserIDMap = new ConcurrentDictionary<long, long>();

            // nav haz sectors can be re-explored again
            exploredNavHazSectors = new List<string>();
        }

        public void ResetCacheData(bool resetUsers, bool reloadUsers)
        {
            galaxy.exturnWarningActive = false;

            sectors = new ConcurrentDictionary<int, Sector>();
            playersByUserID = new ConcurrentDictionary<long, Player>();
            userIDPlayerIDMap = new ConcurrentDictionary<long, long>();
            playerIDUserIDMap = new ConcurrentDictionary<long, long>();
            shipClasses = new Dictionary<string, ShipClass>();
            planetClasses = new Dictionary<string, PlanetClass>();
            alienClasses = new Dictionary<string, AlienClass>();
            playerMessages = new Dictionary<long, List<Message>>();
            sectorMessages = new Dictionary<int, List<Message>>();
            globalChatMessages = new List<ChatMessage>();
            playerChatMessages = new Dictionary<long, List<ChatMessage>>();
            exploredNavHazSectors = new List<string>();
            playersInBattle = new Dictionary<long, DateTime>();

            lastSectorAccess = new ConcurrentDictionary<int, DateTime>();
            lastPlayerAccess = new ConcurrentDictionary<long, DateTime>();
            lastKarenHail = new Dictionary<long, DateTime>();
            lastScrapsInteraction = new Dictionary<long, DateTime>();
            lastTomInteraction = new Dictionary<long, DateTime>();

            logEntries = new List<GalaxyLog>();

            galacticHubSectorNumber = 0;
            totalPlayers = 0;
        }

        public List<Player> GetAllPlayersList()
        {
            List<Player> players = new List<Player>();

            foreach (Player player in playersByUserID.Values)
            {
                players.Add(player);
            }

            return players;
        }

        public void ClearExpiredSectors()
        {
            DateTime sectorExpireTime = DateTime.Now.AddMinutes(-60);

            List<int> sns = new List<int>();
            foreach (int sn in sectors.Keys)
            {
                sns.Add(sn);
            }

            foreach (int sn in sns) 
            {
                // dont flush imperial sectors
                if (sn <= 10)
                {
                    continue;
                }

                if (!sectors.TryGetValue(sn, out Sector sector))
                {
                    continue;
                }

                // dont flush sectors near imperial sectors (first ring)
                if (sector.ring <= 1)
                {
                    continue;
                }

                if (lastSectorAccess.TryGetValue(sn, out DateTime dt))
                {
                    if (dt < sectorExpireTime)
                    {
                        RemoveSector(sn);
                    }
                }
                else
                {
                    RemoveSector(sn);
                }
            }
        }

        public void ClearExpiredPlayers()
        {
            DateTime playerExpireTime = DateTime.Now.AddMinutes(-5);

            List<long> pids = lastPlayerAccess.Keys.ToList();

            foreach (long pid in pids)
            {
                if (lastPlayerAccess.TryGetValue(pid, out DateTime dt))
                {
                    if (dt < playerExpireTime)
                    {
                        if (playerIDUserIDMap.ContainsKey(pid))
                        {
                            long uid = playerIDUserIDMap[pid];
                            Player removedPlayer;
                            long removedPlayerID;
                            playersByUserID.TryRemove(uid, out removedPlayer);
                            userIDPlayerIDMap.TryRemove(uid, out removedPlayerID);
                        }

                        long removedUserID;
                        DateTime removedAccess;
                        playerIDUserIDMap.TryRemove(pid, out removedUserID);
                        lastPlayerAccess.TryRemove(pid, out removedAccess);
                    }
                }
            }
        }

        public void CreateRedMatterPlanetTimer(Planet p)
        {
            lock (redMatterLock)
            {
                if (redMatterTimers == null)
                {
                    redMatterTimers = new Dictionary<int, Timer>();
                    redMatterPlanets = new Dictionary<int, Planet>();
                }

                Timer t = new Timer();

                double totalMs = (p.redMatterDeviceExplodes - DateTime.Now).TotalMilliseconds;

                if (totalMs < 0)
                {
                    totalMs = 100;
                }

                t.Interval = totalMs;
                int timerHash = t.GetHashCode();

                redMatterPlanets[timerHash] = p;
                redMatterTimers[timerHash] = t;

                t.Elapsed += OnPlanetTimerElapsed;
                t.Start();
            }
        }

        public bool StopRedMatterPlanetTimer(Planet planet)
        {
            lock (redMatterLock)
            {
                if (redMatterPlanets == null || redMatterTimers == null) return false;
                int timerFound = 0;

                foreach (int timerHash in redMatterPlanets.Keys)
                {
                    Planet p = redMatterPlanets[timerHash];

                    if (p.planetID == planet.planetID)
                    {
                        timerFound = timerHash;
                        break;
                    }
                }

                if (timerFound > 0)
                {
                    redMatterTimers[timerFound].Stop();
                    redMatterTimers.Remove(timerFound);
                    redMatterPlanets.Remove(timerFound);

                    return true;
                }

                return false;
            }
        }

        private void OnPlanetTimerElapsed(object source, ElapsedEventArgs e)
        {
            lock (redMatterLock)
            {
                Timer timer = (Timer)source;
                int hashCode = timer.GetHashCode();
                timer.Stop();

                if (redMatterTimers != null)
                {
                    redMatterTimers.Remove(hashCode);
                }

                if (redMatterPlanets == null || !redMatterPlanets.TryGetValue(hashCode, out Planet planet))
                {
                    return;
                }

                redMatterPlanets.Remove(hashCode);

                // Corporate deployments remain active when the former captain
                // reference is detached during a character reset.
                if (planet.redMatterDeviceExplodes.Year > 2000)
                {
                    SectorumApp.Instance.galaxyManager.planetOps.RedMatterDeviceExplodes(planet.galaxyID, planet.sectorNumber, planet.planetID);
                }
            }
        }

        public void TrimLog()
        {
            if (logEntries.Count > 500)
            {
                logEntries.RemoveRange(500, logEntries.Count - 500);
            }
        }
    }
}
