using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using System.Web.UI.WebControls;
using Sectorum.Util;
using Newtonsoft.Json;
using Sectorum.Services;
using Sectorum;
using System.Drawing;
using System.Numerics;

namespace Sectorum.Models
{
    public class Sector : Entity, ICloneable
    {
        public long sectorID { get; set; }
        public long galaxyID { get; set; }
        public int sectorNumber { get; set; }
        public String sectorName { get; set; } = "";
        public int sectorType { get; set; } = 1;
        public int col { get; set; }
        public int row { get; set; }
        public int ring { get; set; }
        public int galaxyBoxID { get; set; }
        public long territoryID { get; set; }
        public bool homeSector { get; set; }
        public bool hasPort { get; set; }
        public int portType { get; set; }
        public String portClassification { get; set; } = "";
        public long portID { get; set; }
        public bool eligibleForExTurn { get; set; }
        public DateTime photonMissileDisruptionEnds { get; set; } = DateTime.Parse("1/1/2000");
        public double navHaz { get; set; }
        public String adventureType { get; set; } = "";
        public bool safeZone { get; set; }

        // the seeds are database values, but we don't transmit them directly, ever
        [JsonIgnore]
        public int seed1 { get; set; }
        [JsonIgnore]
        public int seed2 { get; set; }
        [JsonIgnore]
        public int seed3 { get; set; }

        // generally loaded from other queries
        public List<Planet> planets { get; set; } = new List<Planet>();
        public List<Warp> warps { get; set; } = new List<Warp>();
        [JsonIgnore]
        public List<SectorItem> sectorItems { get; set; } = new List<SectorItem>();

        [JsonProperty("sectorItems")]
        public List<SectorItem> SerializedSectorItems
        {
            get => sectorItems.Where(si => !si.IsPveObjective || si.IsActivePveObjective).ToList();
            set => sectorItems = value ?? new List<SectorItem>();
        }
        public Port port { get; set; }

        // non-permanent values (only used during specific DTO-s)
        public List<Ship> ships { get; set; } = new List<Ship>();

        public String seed1Str { get; set; } = "";
        public String seed2Str { get; set; } = "";
        public String seed3Str { get; set; } = "";
        public bool navHazExplored { get; set; }

        public int lastScanShipCount { get; set; } = -1; // whenever we load ships for a sector, we set this value so we don't need to reload it again for the comm officer

        // this property is used during temporary map generation
        [JsonIgnore]
        public DjNode djNode;

        public Sector() : base()
        {
        }

        [JsonIgnore]
        public long Key
        {
            get
            {
                return (row * 100000) + col;
            }
        }

        [JsonIgnore]
        public bool PhotonMissileDisruptionInEffect
        {
            get
            {
                return IsPhotonMissileDisruptionInEffect();
            }
        }

        [JsonIgnore]
        public List<SectorItem> SentryMines => sectorItems.Where(si => si.itemKey == "itemSentryMine").ToList();

        [JsonIgnore]
        public List<SectorItem> TrackingMines => sectorItems.Where(si => si.itemKey == "itemTrackingMine").ToList();

        [JsonIgnore]
        public List<SectorItem> Mines => sectorItems.Where(si => si.itemKey == "itemSentryMine" || si.itemKey == "itemTrackingMine").ToList();

        [JsonIgnore]
        public List<SectorItem> Beacons => sectorItems.Where(si => si.itemKey == "itemMarkerBeacon").ToList();

        [JsonIgnore]
        public List<SectorItem> PveObjectives => sectorItems.Where(si => si.IsActivePveObjective).ToList();

        public void UpdateSectorItem(SectorItem sectorItem)
        {
            if (sectorItem == null) return;

            int index = sectorItems.FindIndex(si => si.sectorItemID == sectorItem.sectorItemID);
            if (index >= 0)
            {
                sectorItems[index] = sectorItem;
            }
            else
            {
                sectorItems.Add(sectorItem);
            }
        }

        public void ReplacePveObjectives(IEnumerable<SectorItem> authoritativeObjectives)
        {
            sectorItems.RemoveAll(si => si.IsPveObjective);
            if (authoritativeObjectives != null)
            {
                sectorItems.AddRange(authoritativeObjectives.Where(si => si != null && si.IsPveObjective));
            }
        }

        public double ConsumeNavigationHazard(double maximumPercentagePoints)
        {
            if (navHaz <= 0 || maximumPercentagePoints <= 0)
            {
                return 0;
            }

            double consumed = Math.Min(navHaz, maximumPercentagePoints);
            navHaz -= consumed;
            return consumed;
        }

        [JsonIgnore]
        public List<SectorItem> OffensiveFighters
        {
            get
            {
                return Fighters.Where((si) => si.itemData.Contains("offensive")).ToList();
            }
        }

        [JsonIgnore]
        public List<SectorItem> DefensiveFighters
        {
            get
            {
                return Fighters.Where((si) => si.itemData.Contains("defensive")).ToList();
            }
        }

        [JsonIgnore]
        public List<SectorItem> TollFighters
        {
            get
            {
                return Fighters.Where((si) => si.itemData.Contains("toll")).ToList();
            }
        }

        [JsonIgnore]
        public List<SectorItem> Fighters => sectorItems.Where(si => si.itemKey == "fighters").ToList();

        [JsonIgnore]
        public bool IsImperialSpace
        {
            get
            {
                return territoryID == 1;
            }
        }

        [JsonIgnore]
        public bool IsProtectedSpace
        {
            get
            {
                return ring == 1;
            }
        }


        [JsonIgnore]
        public Point Point
        {
            get
            {
                return new Point(col, row);
            }
        }

        public bool HasWarp(int warpTo, bool includeWormholes = false)
        {
            return warps.Any(w => (w.sectorNumberTo == warpTo || warpTo <= 0)
                && (w.warpType == Constants.WARP_TYPE_STANDARD || includeWormholes));
        }

        public Warp GetWarp(int warpTo, bool includeWormholes = false)
        {
            return warps.FirstOrDefault(w => (w.sectorNumberTo == warpTo || warpTo <= 0)
                && (w.warpType == Constants.WARP_TYPE_STANDARD || includeWormholes));
        }

        public bool HasOneWayWarp() => warps.Any(w => w.oneWayWarp);

        public bool HasWormhole(int wormholeTo)
        {
            return warps.Any(w => w.warpType == Constants.WARP_TYPE_WORMHOLE
                && (w.sectorNumberTo == wormholeTo || wormholeTo <= 0));
        }

        public Warp AddWarp(int warpTo, int warpType =0)
        {
            Warp warp = new Warp();
            warp.galaxyID = galaxyID;
            warp.sectorNumberFrom = sectorNumber;
            warp.sectorNumberTo = warpTo;
            warp.warpType = warpType;

            if (!HasWarp(warpTo))
            {
                warps.Add(warp);
                return warp;
            }
            else
            {
                return null;
            }
        }

        public Warp AddWormhole(int warpTo) {
            Warp warp = new Warp();
            warp.galaxyID = galaxyID;
            warp.sectorNumberFrom = sectorNumber;
            warp.sectorNumberTo = warpTo;
            warp.warpType = Constants.WARP_TYPE_WORMHOLE;

            if(!HasWarp(warpTo)) {
                warps.Add(warp);
                return warp;
            }
            else {
                return null;
            }
        }

        public void SortWarps()
        {
            warps.Sort((w1, w2) => w1.sectorNumberTo.CompareTo(w2.sectorNumberTo));
        }

        public Planet GetPlanet(long planetID)
        {
            Planet planet = planets.FirstOrDefault(p => p.planetID == planetID);
            if (planet != null && (planet.planetClass == null || planet.planetClass.classKey == ""))
            {
                planet.planetClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID).planetClasses[planet.planetClassKey];
            }
            return planet;
        }

        public Planet GetPlanetByName(String name)
        {
            foreach (Planet planet in planets)
            {
                if (String.Equals(planet.planetName, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (planet.planetClass == null || planet.planetClass.classKey == "")
                    {
                        planet.planetClass = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID).planetClasses[planet.planetClassKey];
                    }

                    return planet;
                }
            }

            return null;
        }

        public SectorItem GetSectorItem(long sectorItemID) => sectorItems.FirstOrDefault(si => si.sectorItemID == sectorItemID);

        public bool HasAlienPresence(AlienClass alienClass, SqlConnection conn = null, SqlTransaction transaction = null)
        {
            if (territoryID == alienClass.alienClassType)
            {
                return true;
            }

            List<Ship> ships = GetShipsInSector(true, true, true, false, false, conn, transaction);

            foreach (Ship ship in ships)
            {
                if (ship.owningPlayerName == "Alien (" + alienClass.alienClassName + ")")
                {
                    return true;
                }
            }

            return false;
        }

        public void RemoveSectorItem(long sectorItemID)
        {
            sectorItems.RemoveAll((si) => si.sectorItemID == sectorItemID);
        }

        public List<Ship> GetShipsInSector(bool includeShipsAtPort, bool includeShipsOnPlanets, bool includeShipsInSpace, bool excludeCloakedShips, bool loadShipClasses = false, SqlConnection conn = null, SqlTransaction transaction = null)
        {
            List<Ship> ships = new List<Ship>();

            var parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", sectorNumber },
                { "@IncludeShipsAtPort", includeShipsAtPort },
                { "@IncludeShipsOnPlanets", includeShipsOnPlanets },
                { "@IncludeShipsInSpace", includeShipsInSpace },
                { "@ExcludeCloakedShips", excludeCloakedShips },
            };

            DataTable dt = conn == null ? 
                db.ExecuteStoredProcedure("GetShipsInSector", parameters) :
                db.ExecuteStoredProcedure(conn, transaction, "GetShipsInSector", parameters);

            foreach (DataRow row in dt.Rows)
            {
                Ship ship = Ship.LoadShip(row);

                SectorumApp.Instance.galaxyManager.shipOps.LoadInventoryForShip(ship);

                if (loadShipClasses)
                {
                    GalaxyCache gc = SectorumApp.Instance.galaxyManager.galaxyCaches[galaxyID];
                    ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;
                }

                ships.Add(ship);
            }

            lastScanShipCount = ships.Count;

            return ships;
        }

        public Ship GetShipInSector(long shipID, bool includeShipsAtPort, bool includeShipsOnPlanets, bool includeShipsInSpace, bool excludeCloakedShips, bool loadShipClasses = false, SqlConnection conn = null, SqlTransaction transaction = null)
        {
            var parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", sectorNumber },
                { "@IncludeShipsAtPort", includeShipsAtPort },
                { "@IncludeShipsOnPlanets", includeShipsOnPlanets },
                { "@IncludeShipsInSpace", includeShipsInSpace },
                { "@ExcludeCloakedShips", excludeCloakedShips },
            };

            DataTable dt = conn == null ? 
                db.ExecuteStoredProcedure("GetShipsInSector", parameters) :
                db.ExecuteStoredProcedure(conn, transaction, "GetShipsInSector", parameters);

            lastScanShipCount = 0;

            foreach (DataRow row in dt.Rows)
            {
                Ship ship = Ship.LoadShip(row);

                SectorumApp.Instance.galaxyManager.shipOps.LoadInventoryForShip(ship);

                lastScanShipCount++;

                if (loadShipClasses)
                {
                    GalaxyCache gc = SectorumApp.Instance.galaxyManager.galaxyCaches[galaxyID];
                    ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;
                }

                if (ship.shipID == shipID)
                {
                    return ship;
                }
            }

            return null;
        }

        public void RegenerateSeeds(Random rnd)
        {
            seed1 = rnd.Next(9999) + 1000;
            seed2 = rnd.Next(9999) + 1000;
            seed3 = rnd.Next(9999) + 1000;

            if (seed1 != 0)
            {
                seed1Str = FunEncryption.DoFunEncrypt(seed1.ToString(), sectorID.ToString());
            }
            else
            {
                seed1Str = "0";
            }

            if (seed2 != 0)
            {
                seed2Str = FunEncryption.DoFunEncrypt(seed2.ToString(), (sectorID * 2).ToString());
            }
            else
            {
                seed2Str = "0";
            }

            if (seed3 != 0)
            {
                seed3Str = FunEncryption.DoFunEncrypt(seed3.ToString(), (sectorID * 3).ToString());
            }
            else
            {
                seed3Str = "0";
            }
        }

        public static Sector LoadSector(DataRow row)
        {
            Sector sector = new Sector();

            sector.sectorID = (long)row["SectorID"];
            sector.galaxyID = (long)row["GalaxyID"];
            sector.sectorNumber = (int)row["SectorNumber"];
            sector.sectorName = (string)row["SectorName"];
            sector.sectorType = (int)row["SectorType"];
            sector.col = (int)row["Col"];
            sector.row = (int)row["Row"];
            sector.ring = (int)row["Ring"];
            sector.galaxyBoxID = (int)row["GalaxyBoxID"];
            sector.territoryID = (long)row["TerritoryID"];
            sector.homeSector = (bool)row["HomeSector"];
            sector.hasPort = (bool)row["HasPort"];
            sector.portType = (int)row["PortType"];
            sector.portClassification = ((string)row["PortClassification"]).Trim();
            sector.portID = (long)row["PortID"];
            sector.eligibleForExTurn = (bool)row["EligibleForExTurn"];
            sector.photonMissileDisruptionEnds = (DateTime)row["PhotonMissileDisruptionEnds"];
            sector.navHaz = (double)row["NavHaz"];
            sector.adventureType = (String)row["AdventureType"];
            sector.seed1 = (int)row["Seed1"];
            sector.seed2 = (int)row["Seed2"];
            sector.seed3 = (int)row["Seed3"];
            sector.safeZone = (bool)row["SafeZone"];

            if (sector.seed1 != 0)
            {
                sector.seed1Str = FunEncryption.DoFunEncrypt(sector.seed1.ToString(), sector.sectorID.ToString());
            }
            else
            {
                sector.seed1Str = "0";
            }

            if (sector.seed2 != 0)
            {
                sector.seed2Str = FunEncryption.DoFunEncrypt(sector.seed2.ToString(), (sector.sectorID * 2).ToString());
            }
            else
            {
                sector.seed2Str = "0";
            }

            if (sector.seed3 != 0)
            {
                sector.seed3Str = FunEncryption.DoFunEncrypt(sector.seed3.ToString(), (sector.sectorID * 3).ToString());
            }
            else
            {
                sector.seed3Str = "0";
            }

            return sector;
        }

        public static void SaveSector(Sector sector)
        {
            SaveSector(sector, null, null);
        }

        public static void SaveSector(Sector sector, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@SectorID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = sector.sectorID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                            { "@GalaxyID", sector.galaxyID },
                            { "@SectorNumber", sector.sectorNumber },
                            { "@SectorName", sector.sectorName },
                            { "@SectorType", sector.sectorType },
                            { "@Col", sector.col },
                            { "@Row", sector.row },
                            { "@Ring", sector.ring },
                            { "@GalaxyBoxID", sector.galaxyBoxID },
                            { "@TerritoryID", sector.territoryID },
                            { "@HomeSector", sector.homeSector },
                            { "@HasPort", sector.hasPort },
                            { "@PortType", sector.portType },
                            { "@PortClassification", sector.portClassification },
                            { "@PortID", sector.portID },
                            { "@EligibleForExTurn", sector.eligibleForExTurn },
                            { "@PhotonMissileDisruptionEnds", sector.photonMissileDisruptionEnds },
                            { "@NavHaz", sector.navHaz },
                            { "@AdventureType", sector.adventureType },
                            { "@Seed1", sector.seed1 },
                            { "@Seed2", sector.seed2 },
                            { "@Seed3", sector.seed3 },
                            { "@SafeZone", sector.safeZone },

                    };
            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SaveSector", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SaveSector", parameters, outputParameters);
            }

            if (sector.sectorID == 0)
            {
                sector.sectorID = (long)sp1.Value;
            }
        }

        public bool IsThereEnemyPresenceForPlayer(long playerID, long corporationID, bool includeSectorItems, bool includeEnemyShips)
        {
            if (includeSectorItems)
            {
                foreach (SectorItem si in sectorItems)
                {
                    if (si.itemKey == "itemTrackingMine")
                    {
                        continue;
                    }

                    if (si.itemCount > 0 && si.itemData.Contains("personal") && playerID != si.owningPlayerID)
                    {
                        return true;
                    }
                    else if (si.itemCount > 0 && si.itemData.Contains("corporate") && corporationID != si.owningCorporationID)
                    {
                        return true;
                    }
                }
            }

            if (includeEnemyShips)
            {
                SectorumApp app = SectorumApp.Instance;
                GalaxyManager gm = app.galaxyManager;

                List<Ship> enemyShips = GetShipsInSector(false, false, true, true);

                foreach (Ship ship in enemyShips)
                {
                    if (ship.owningPlayerID != playerID)
                    {
                        // ship is an enemy unless it's in the same corp
                        if (corporationID > 0)
                        {
                            if (ship.owningCorporationID != corporationID)
                            {
                                return true;
                            }
                        }
                        else if (ship.GetAlienClassForShip() != null)
                        {
                            Player player = gm.playerOps.GetPlayerFromPlayerID(galaxyID, playerID);

                            // the code below will not report an enemy if the player is liked or is neutral to alien
                            if (!ship.GetAlienClassForShip().ClassLikesPlayer(player))
                            {
                                if (ship.GetAlienClassForShip().ClassDislikesPlayer(player))
                                {
                                    return true;
                                }
                            }
                        }
                        else
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public bool IsThereEnemyPresenceForPlayer(Galaxy galaxy, Player player, bool includeSectorItems, bool includeEnemyShips)
        {
            if (player == null)
            {
                return IsThereEnemyPresenceForPlayer(0, 0, includeSectorItems, includeEnemyShips);
            }

            if (includeSectorItems)
            {
                foreach (SectorItem si in sectorItems)
                {
                    if (si.itemKey == "itemTrackingMine")
                    {
                        continue;
                    }

                    if (IsHostileAssetForPlayer(galaxy, si, player))
                    {
                        return true;
                    }
                }
            }

            if (includeEnemyShips)
            {
                GalaxyManager gm = SectorumApp.Instance.galaxyManager;
                List<Ship> sectorShips = GetShipsInSector(false, false, true, true);

                foreach (Ship ship in sectorShips)
                {
                    if (!CanNonAlienShipThreatenPlayer(galaxy, player, ship, null))
                    {
                        continue;
                    }

                    AlienClass alienClass = ship.GetAlienClassForShip();
                    if (alienClass != null)
                    {
                        if (alienClass.ClassDislikesPlayer(player))
                        {
                            return true;
                        }

                        continue;
                    }

                    Player shipOwner = gm.playerOps.GetPlayerFromPlayerID(galaxyID, ship.owningPlayerID);
                    if (shipOwner == null && ship.owningPlayerID > 0)
                    {
                        shipOwner = gm.playerOps.GetPlayerFromDatabase(galaxyID, 0, ship.owningPlayerID, "");
                    }

                    if (CanNonAlienShipThreatenPlayer(galaxy, player, ship, shipOwner))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal static bool CanNonAlienShipThreatenPlayer(Galaxy galaxy, Player target, Ship ship, Player shipOwner)
        {
            if (target == null || ship == null)
            {
                return false;
            }

            if (ship.owningPlayerID == target.playerID ||
                (target.corporationID > 0 && ship.owningCorporationID == target.corporationID))
            {
                return false;
            }

            // A null owner is accepted here so callers can perform the cheap ownership
            // check before loading the owner record.
            return shipOwner == null || Player.CanAssetHarmPlayer(galaxy, shipOwner, target);
        }

        public bool DoesPlayerHaveFighterBeaconInSector(Player player)
        {
            foreach (SectorItem si in sectorItems)
            {
                if (si.itemKey == "fighters" && si.itemCount > 0)
                {
                    if (si.owningPlayerID == player.playerID || (player.corporationID > 0 && si.owningCorporationID == player.corporationID))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool DoesPlayerHaveMarkerBeaconInSector(Player player)
        {
            foreach (SectorItem si in sectorItems)
            {
                if (si.itemKey == "itemMarkerBeacon" && si.itemCount > 0)
                {
                    if (si.owningPlayerID == player.playerID || (player.corporationID > 0 && si.owningCorporationID == player.corporationID))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool IsPhotonMissileDisruptionInEffect()
        {
            return DateTime.Now < photonMissileDisruptionEnds;
        }

        private class CombatComputerDeployment
        {
            public long planetID;
            public int fightersLaunched;
        }

        // Helper class to hold shared state during sector entry processing
        private class SectorEntryContext
        {
            public Galaxy Galaxy { get; set; }
            public Player Player { get; set; }
            public Ship Ship { get; set; }
            public ShipActionResult Sar { get; set; }
            public SectorumApp App { get; set; }
            public Random Rnd { get; set; }
            public String EntryReport { get; set; }
            public bool ReportNeeded { get; set; }
            public bool EnemyPresence { get; set; }
            public long KillingPlayerID { get; set; }
            public int TollDemanded { get; set; }
            public List<CombatComputerDeployment> CombatComputerDeployments { get; set; } = new List<CombatComputerDeployment>();
            public List<SectorItem> CombatComputerFighterItems { get; set; } = new List<SectorItem>();

            public String ShipDestroyedPlayerKilledReport => "\n--- SHIP DESTROYED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
            public String ShipDestroyedPlayerPoddedReport => "\n--- SHIP DESTROYED! BUT YOU ESCAPE IN AN ESCAPE POD!";
            public String ShipDisabledPlayerKilledReport => "\n--- SHIP DISABLED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
            public String ShipDisabledPlayerPoddedReport => "\n--- SHIP DISABLED! BUT YOU ESCAPE IN AN ESCAPE POD!";
        }

        // Result from phase processing indicating whether to continue or return early
        private class PhaseResult
        {
            public bool ShouldReturn { get; set; }
            public String ReturnValue { get; set; }

            public static PhaseResult Continue() => new PhaseResult { ShouldReturn = false };
            public static PhaseResult Return(String value) => new PhaseResult { ShouldReturn = true, ReturnValue = value };
        }

        private bool HandleShipDestroyedOrDisabled(SectorEntryContext ctx, long killingPlayerID, String damageSource)
        {
            if (!ctx.Ship.destroyed && !ctx.Ship.disabled)
            {
                return false;
            }

            ctx.ReportNeeded = true;
            ctx.Sar.destroyed = ctx.Ship.destroyed;
            ctx.Sar.disabled = ctx.Ship.disabled;

            if (ctx.Ship.HasEscapePod)
            {
                ctx.Sar.podded = true;
                ctx.EntryReport += ctx.Ship.destroyed ? ctx.ShipDestroyedPlayerPoddedReport : ctx.ShipDisabledPlayerPoddedReport;
            }
            else
            {
                ctx.Sar.killed = true;
                ctx.EntryReport += ctx.Ship.destroyed ? ctx.ShipDestroyedPlayerKilledReport : ctx.ShipDisabledPlayerKilledReport;
            }

            ctx.Player.DoShipDestroyedOrDisabled(ctx.Galaxy, ctx.Ship, ctx.Ship.disabled, false, ctx.EntryReport, killingPlayerID, damageSource);
            return true;
        }

        private PhaseResult ProcessNavHazardPhase(SectorEntryContext ctx)
        {
            if (ctx.Ship.ShipHasInventory("crewHelmsman", false))
            {
                return PhaseResult.Continue();
            }

            if (navHaz > 0)
            {
                ctx.EntryReport += "\n1. " + navHaz + "% NAV HAZ FOUND!";

                if ((ctx.Rnd.NextDouble() * 100.0) < navHaz && !IsImperialSpace && !safeZone)
                {
                    ctx.ReportNeeded = true;

                    int damageToDeliver = Convert.ToInt32(navHaz * 10.0);
                    ctx.EntryReport += "\n--- NAV HAZ CAUSES " + damageToDeliver + " POINTS OF DAMAGE!";

                    DamageAssignmentResult navHazDAR = ctx.Ship.AssignDamage(damageToDeliver, ctx.Galaxy.GetIntProperty("disableShipThreshold"));

                    ctx.EntryReport += "\n--- SHIP LOSES " + navHazDAR.shieldsLost + " SHIELDS AND " + navHazDAR.fightersLost + " FIGHTERS!";
                }
                else
                {
                    ctx.EntryReport += "\n--- NO DAMAGE!";
                }
            }
            else
            {
                ctx.EntryReport += "\n1. NO NAV HAZ FOUND.";
            }

            if (HandleShipDestroyedOrDisabled(ctx, 0, "SECTOR ENTRY DAMAGE"))
            {
                return PhaseResult.Return(ctx.EntryReport);
            }

            return PhaseResult.Continue();
        }

        private void ProcessTrackingMinesPhase(SectorEntryContext ctx)
        {
            if (TrackingMines.Count == 0)
            {
                return;
            }

            List<SectorItem> enemyMines = new List<SectorItem>();

            foreach (SectorItem si in TrackingMines)
            {
                if (IsHostileAssetForPlayer(ctx.Galaxy, si, ctx.Player))
                {
                    ctx.EnemyPresence = true;
                    enemyMines.Add(si);
                }
            }

            if (enemyMines.Count == 0)
            {
                return;
            }

            ctx.EnemyPresence = true;
            ctx.ReportNeeded = true;

            if (PhotonMissileDisruptionInEffect)
            {
                return;
            }

            // Because SectorItems can represent multiple items, we randomize among all items by giving each mine equal weight
            List<int> hashes = new List<int>();

            foreach (SectorItem si in enemyMines)
            {
                for (int x = 0; x < si.itemCount; x++)
                {
                    hashes.Add(si.GetHashCode());
                }
            }

            int winningHash = hashes[ctx.Rnd.Next(hashes.Count)];
            SectorItem attachingTrackingMine = enemyMines.Where((si) => si.GetHashCode() == winningHash).First();

            ctx.Ship.trackerAttached = true;
            ctx.Ship.trackerOwningPlayerID = attachingTrackingMine.owningPlayerID;

            String pam = "You have attached a tracking mine to " + ctx.Ship.owningPlayerName + " in sector " + sectorNumber + ".";
            ctx.App.galaxyManager.AddGalaxyLogEntry(galaxyID, ctx.Ship.trackerOwningPlayerID, true, pam, showAtLogin: true);

            Message msg = new Message(galaxyID, 0, ctx.Ship.trackerOwningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "alert");
            msg.text = pam;
            ctx.App.galaxyManager.messenger.SendPlayerMessage(galaxyID, ctx.Ship.trackerOwningPlayerID, msg, true);

            ctx.Ship.trackerOwningCorporationID = attachingTrackingMine.itemData == "corporate" ? attachingTrackingMine.owningCorporationID : 0;

            attachingTrackingMine.itemCount--;

            if (attachingTrackingMine.TotalCount == 0)
            {
                SectorItem.DeleteSectorItem(attachingTrackingMine.sectorItemID);
                RemoveSectorItem(attachingTrackingMine.sectorItemID);
            }
            else
            {
                SectorItem.SaveSectorItem(attachingTrackingMine);
            }
        }

        private PhaseResult ProcessSentryMinesPhase(SectorEntryContext ctx)
        {
            double sentryMineExplosionRatio = ctx.Galaxy.GetDoubleProperty("sentryMineDamageRatio");
            Dictionary<long, int> damageDoneByPlayer = new Dictionary<long, int>();

            if (SentryMines.Count == 0)
            {
                ctx.EntryReport += "\n2. NO SENTRY MINES FOUND.";
                return PhaseResult.Continue();
            }

            int totalDetonations = 0;
            List<SectorItem> enemyMines = new List<SectorItem>();

            foreach (SectorItem si in SentryMines)
            {
                if (IsHostileAssetForPlayer(ctx.Galaxy, si, ctx.Player))
                {
                    ctx.EnemyPresence = true;
                    enemyMines.Add(si);
                }
            }

            if (enemyMines.Count == 0)
            {
                ctx.EntryReport += "\n2. NO SENTRY MINES FOUND.";
                return PhaseResult.Continue();
            }

            ctx.ReportNeeded = true;
            ctx.EnemyPresence = true;

            ctx.EntryReport += "\nx2. " + SentryMines.Sum((si) => si.itemCount).ToString() + " SENTRY MINES ENCOUNTERED!";

            // Photon missiles weaken sentry mine damage instead of disabling them
            double mineReductionPct = 0;
            if (PhotonMissileDisruptionInEffect)
            {
                mineReductionPct = ctx.Galaxy.GetIntProperty("photonSectorMineReduction", 75) / 100.0;
                ctx.EntryReport += "\n---SENTRY MINES WEAKENED BY PHOTON MISSILE (" + Convert.ToInt32((1.0 - mineReductionPct) * 100) + "% DAMAGE).";
            }

            List<SectorItem> minesToDelete = new List<SectorItem>();
            int mineDamage = ctx.Galaxy.GetIntProperty("sentryMineDamage");
            int totalDamageToAssignToShip = 0;

            foreach (SectorItem si in enemyMines)
            {
                int mineCount = si.itemCount - si.damagedCount;
                int detonations = 0;

                if (mineCount == 1)
                {
                    if (ctx.Rnd.Next(100) < sentryMineExplosionRatio)
                    {
                        detonations = 1;
                    }
                }
                else if (mineCount > 1)
                {
                    detonations = Convert.ToInt32(Math.Floor(mineCount * 1.0 * sentryMineExplosionRatio / 100.0));

                    if (ctx.Ship.ShipHasInventory("artifactMimicCrystal", false))
                    {
                        detonations = Convert.ToInt32(Math.Floor(detonations * 0.5));
                    }
                }

                totalDamageToAssignToShip += Convert.ToInt32(detonations * mineDamage * (1.0 - mineReductionPct));

                if (!damageDoneByPlayer.ContainsKey(si.owningPlayerID))
                {
                    damageDoneByPlayer[si.owningPlayerID] = 0;
                }

                damageDoneByPlayer[si.owningPlayerID] += totalDamageToAssignToShip;

                String pam = "Your mines have done " + totalDamageToAssignToShip + " damage to " + ctx.Player.playerName + " in sector " + sectorNumber + ".";
                ctx.App.galaxyManager.AddGalaxyLogEntry(galaxyID, si.owningPlayerID, true, pam, showAtLogin: true);

                String mineMsg = ctx.Player.playerName + " took sentry mine damage!";
                SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, mineMsg);

                si.itemCount -= detonations;
                totalDetonations += detonations;

                if (si.TotalCount == 0)
                {
                    minesToDelete.Add(si);
                }
                else
                {
                    SectorItem.SaveSectorItem(si);
                }
            }

            foreach (SectorItem si in minesToDelete)
            {
                SectorItem.DeleteSectorItem(si.sectorItemID);
                RemoveSectorItem(si.sectorItemID);
            }

            ctx.Ship.AssignDamage(totalDamageToAssignToShip, ctx.Galaxy.GetIntProperty("disableShipThreshold"));

            String mimicDamageHalved = "";
            if (ctx.Ship.ShipHasInventory("artifactMimicCrystal", false))
            {
                mimicDamageHalved = "Your Mimic Crystal activated, halving the number of mines that detonated.";
            }

            ctx.EntryReport += "\n---" + totalDetonations.ToString() + " DETONATIONS! " + totalDamageToAssignToShip + " DAMAGE! " + ctx.Ship.shields + " SHIELDS REMAINING! " + ctx.Ship.fighters + " FIGHTERS REMAINING!\n---" + mimicDamageHalved;

            if (ctx.Ship.destroyed || ctx.Ship.disabled)
            {
                long playerWithMostDamage = FindPlayerWithMostDamage(damageDoneByPlayer);

                if (HandleShipDestroyedOrDisabled(ctx, playerWithMostDamage, "SECTOR ENTRY DAMAGE"))
                {
                    return PhaseResult.Return(ctx.EntryReport);
                }
            }

            return PhaseResult.Continue();
        }

        private long FindPlayerWithMostDamage(Dictionary<long, int> damageDoneByPlayer)
        {
            long playerWithMostDamage = 0;
            int mostDamage = -99;

            foreach (long pid in damageDoneByPlayer.Keys)
            {
                int dmg = damageDoneByPlayer[pid];

                if (dmg > mostDamage)
                {
                    playerWithMostDamage = pid;
                    mostDamage = dmg;
                }
            }

            return playerWithMostDamage;
        }

        private PhaseResult ProcessIonCannonsPhase(SectorEntryContext ctx)
        {
            int ionCannonCount = 0;
            List<Planet> firingPlanets = new List<Planet>();

            foreach (Planet p in planets)
            {
                double fuelPerShot = ctx.Galaxy.GetDoubleProperty("ionCannonFuelPerAtmosphericShot");

                if (p.citadelLevel >= 3 && p.ionCannonSectorPct > 0 && p.fuel >= fuelPerShot)
                {
                    bool safePlanet = p.IsPlanetSafeForPlayer(ctx.Player);

                    if (!safePlanet && CanPlanetAssetHarmPlayer(ctx.Galaxy, p, ctx.Player))
                    {
                        ionCannonCount++;
                        firingPlanets.Add(p);
                    }
                }
            }

            if (ionCannonCount == 0)
            {
                ctx.EntryReport += "\n3. THERE ARE NO ENEMY ION-CANNONS IN THIS SECTOR.";
                return PhaseResult.Continue();
            }

            ctx.EnemyPresence = true;
            ctx.ReportNeeded = true;

            if (ionCannonCount == 1)
            {
                ctx.EntryReport += "\nx3. THERE IS 1 ENEMY ION-CANNON IN THIS SECTOR!";
            }
            else
            {
                ctx.EntryReport += "\n3. THERE ARE " + ionCannonCount + " ENEMY ION-CANNONS IN THIS SECTOR!";
            }

            // Photon missiles weaken sector ion cannons instead of disabling them
            double sectorIonReductionPct = 0;
            if (PhotonMissileDisruptionInEffect)
            {
                sectorIonReductionPct = ctx.Galaxy.GetIntProperty("photonIonCannonReduction", 75) / 100.0;
                ctx.EntryReport += "\n---ION CANNONS WEAKENED BY PHOTON MISSILE (" + Convert.ToInt32((1.0 - sectorIonReductionPct) * 100) + "% POWER).";
            }

            for (int i = 0; i < firingPlanets.Count; i++)
            {
                Planet p = firingPlanets[i];

                double fuelPerShot = ctx.Galaxy.GetDoubleProperty("ionCannonFuelPerAtmosphericShot");
                int damageToDeliver = Convert.ToInt32(Math.Floor((p.fuel * (p.ionCannonSectorPct / 100.0)) / fuelPerShot * (1.0 - sectorIonReductionPct)));

                double changedFuelPerShot = ctx.Galaxy.GetDoubleProperty("ionCannonFuelPerAtmosphericShot");
                if (p.PlanetHasInventory("artifactSolarMatrix", false))
                {
                    changedFuelPerShot = fuelPerShot * 0.75;
                }

                p.fuel -= Convert.ToInt32(damageToDeliver * changedFuelPerShot);

                if (damageToDeliver > 0)
                {
                    DamageAssignmentResult ionCannonDAR = ctx.Ship.AssignDamage(damageToDeliver, ctx.Galaxy.GetIntProperty("disableShipThreshold"));
                    if (ionCannonDAR.shipDestroyed)
                    {
                        ctx.Ship.destroyed = true;
                    }
                    else if (ionCannonDAR.shipDisabled)
                    {
                        ctx.Ship.disabled = true;
                    }

                    ctx.EntryReport += "\n---P" + (i + 1) + ": ION CANNON DOES " + damageToDeliver + " DAMAGE! SHIP LOSES " + ionCannonDAR.fightersLost + " FIGHTERS AND " + ionCannonDAR.shieldsLost + " SHIELDS!";

                    Planet.SavePlanet(p);
                }
                else
                {
                    ctx.EntryReport += "\n---ION CANNON TAKES 0 SHOTS.";
                }

                if (ctx.Ship.destroyed || ctx.Ship.disabled)
                {
                    ctx.KillingPlayerID = p.owningPlayerID;
                    break;
                }
            }

            if (HandleShipDestroyedOrDisabled(ctx, ctx.KillingPlayerID, "SECTOR ENTRY DAMAGE"))
            {
                return PhaseResult.Return(ctx.EntryReport);
            }

            return PhaseResult.Continue();
        }

        private PhaseResult ProcessOffensiveFightersPhase(SectorEntryContext ctx)
        {
            List<SectorItem> fighters = GetEnemyFightersForPlayer(OffensiveFighters, ctx.Player, ctx.Galaxy);

            if (fighters.Count == 0)
            {
                ctx.EntryReport += "\n4A. THERE ARE NO ENEMY OFFENSIVE FIGHTERS IN THIS SECTOR.";
                return PhaseResult.Continue();
            }

            if (ctx.Player.HasRookieProtection(ctx.Galaxy))
            {
                ctx.EntryReport += "\n4A. " + fighters.Sum((f) => f.itemCount) + " OFFENSIVE FIGHTERS IGNORED YOUR SHIP DUE TO FEDERATION FLIGHT PERMIT.";
                return PhaseResult.Continue();
            }

            // Photon missiles weaken offensive fighter combat odds instead of disabling them
            double offensiveFighterOdds = ctx.Galaxy.GetDoubleProperty("offensiveFighterOdds");
            if (PhotonMissileDisruptionInEffect)
            {
                ctx.ReportNeeded = true;
                ctx.EnemyPresence = true;

                int totalNumberOfFighters = fighters.Sum((f) => f.itemCount);
                int reductionPct = ctx.Galaxy.GetIntProperty("photonSectorFighterReduction", 67);
                offensiveFighterOdds *= (100 - reductionPct) / 100.0;
                ctx.EntryReport += "\n4A. " + totalNumberOfFighters + " OFFENSIVE FIGHTERS WEAKENED BY PHOTON MISSILE (" + (100 - reductionPct) + "% EFFICIENCY).";
            }

            bool enemyPresence = ctx.EnemyPresence;
            bool reportNeeded = ctx.ReportNeeded;
            String entryReport = ctx.EntryReport;
            ctx.KillingPlayerID = HandleFighterCombat(ctx.Galaxy, ctx.Player, ctx.Ship, "5A", offensiveFighterOdds, fighters, ref enemyPresence, ref reportNeeded, ref entryReport);
            ctx.EnemyPresence = enemyPresence;
            ctx.ReportNeeded = reportNeeded;
            ctx.EntryReport = entryReport;

            if (HandleShipDestroyedOrDisabled(ctx, ctx.KillingPlayerID, "SECTOR ENTRY DAMAGE"))
            {
                return PhaseResult.Return(ctx.EntryReport);
            }

            return PhaseResult.Continue();
        }

        private PhaseResult ProcessDefensiveFightersPhase(SectorEntryContext ctx, ref int startingStatus, String stepAction)
        {
            if (startingStatus == 0)
            {
                if (ctx.CombatComputerFighterItems.Count == 0)
                {
                    LaunchCombatComputerInterceptors(ctx);
                }

                List<SectorItem> fighters = GetEnemyFightersForPlayer(OffensiveFighters, ctx.Player, ctx.Galaxy);
                fighters.AddRange(GetEnemyFightersForPlayer(DefensiveFighters, ctx.Player, ctx.Galaxy));
                fighters.AddRange(GetEnemyFightersForPlayer(ctx.CombatComputerFighterItems, ctx.Player, ctx.Galaxy));

                if (fighters.Count > 0)
                {
                    ctx.EnemyPresence = true;
                    ctx.ReportNeeded = true;

                    int totalNumberOfFighters = fighters.Sum((f) => f.itemCount);

                    if (ctx.Player.HasRookieProtection(ctx.Galaxy))
                    {
                        ctx.EntryReport += "\n4B. " + totalNumberOfFighters + " DEFENSIVE FIGHTERS IGNORED YOUR SHIP DUE TO FEDERATION FLIGHT PERMIT.";
                    }
                    else if (PhotonMissileDisruptionInEffect)
                    {
                        int reductionPct = ctx.Galaxy.GetIntProperty("photonSectorFighterReduction", 67);
                        ctx.EntryReport += "\n4B. " + totalNumberOfFighters + " DEFENSIVE FIGHTERS WEAKENED BY PHOTON MISSILE (" + (100 - reductionPct) + "% EFFICIENCY).";
                        double weakenedOdds = ctx.Galaxy.GetDoubleProperty("defensiveFighterOdds") * (100 - reductionPct) / 100.0;
                        startingStatus = Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE;
                        ctx.Ship.sectorEntryStatus = startingStatus;
                        ctx.EntryReport += "\nx4B. THERE ARE " + totalNumberOfFighters + " DEFENSIVE FIGHTERS REMAINING IN THIS SECTOR. DO YOU WISH TO ATTACK THEM? RETREAT?";
                    }
                    else
                    {
                        startingStatus = Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE;
                        ctx.Ship.sectorEntryStatus = startingStatus;

                        ctx.EntryReport += "\nx4B. THERE ARE " + totalNumberOfFighters + " DEFENSIVE FIGHTERS REMAINING IN THIS SECTOR. DO YOU WISH TO ATTACK THEM? RETREAT?";
                    }
                }
                else
                {
                    ctx.EntryReport += "\n4B. THERE ARE NO DEFENSIVE FIGHTERS IN THIS SECTOR.";
                }
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE && stepAction.Contains("RETURN TO SECTOR #"))
            {
                if (ctx.Player.turnsLeft >= (ctx.Ship.shipClass.turnsPerWarp + (ctx.Ship.ShipHasInventory("crewChiefEngineer", false) ? -1 : 0) + (ctx.Ship.ShipHasInventory("artifactNebularPrism", false) ? -1 : 0)))
                {
                    RestoreCombatComputerInterceptors(ctx);
                    return ReturnShipToLastSector(ctx, "RETREATING FROM DEFENSIVE FIGHTERS.");
                }
                else
                {
                    return PhaseResult.Return("0");
                }
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE && stepAction.Contains("SURRENDER"))
            {
                return ProcessDefensiveFighterSurrender(ctx, ref startingStatus);
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE && stepAction.Contains("ATTACK"))
            {
                startingStatus = 0;

                List<SectorItem> fighters = GetEnemyFightersForPlayer(OffensiveFighters, ctx.Player, ctx.Galaxy);
                fighters.AddRange(GetEnemyFightersForPlayer(DefensiveFighters, ctx.Player, ctx.Galaxy));
                fighters.AddRange(GetEnemyFightersForPlayer(ctx.CombatComputerFighterItems, ctx.Player, ctx.Galaxy));

                if (fighters.Count > 0)
                {
                    bool enemyPresence = ctx.EnemyPresence;
                    bool reportNeeded = ctx.ReportNeeded;
                    String entryReport = ctx.EntryReport;
                    double defOdds = ctx.Galaxy.GetDoubleProperty("defensiveFighterOdds");
                    if (PhotonMissileDisruptionInEffect)
                    {
                        int photonReduction = ctx.Galaxy.GetIntProperty("photonSectorFighterReduction", 67);
                        defOdds *= (100 - photonReduction) / 100.0;
                    }
                    ctx.KillingPlayerID = HandleFighterCombat(ctx.Galaxy, ctx.Player, ctx.Ship, "5B", defOdds, fighters, ref enemyPresence, ref reportNeeded, ref entryReport);
                    ReturnSurvivingCombatComputerFightersToPlanets(fighters);
                    ctx.CombatComputerFighterItems.Clear();
                    ctx.CombatComputerDeployments.Clear();
                    ctx.EnemyPresence = enemyPresence;
                    ctx.ReportNeeded = reportNeeded;
                    ctx.EntryReport = entryReport;

                    if (HandleShipDestroyedOrDisabled(ctx, ctx.KillingPlayerID, "SECTOR ENTRY DAMAGE"))
                    {
                        return PhaseResult.Return(ctx.EntryReport);
                    }
                }
                else
                {
                    ctx.ReportNeeded = true;
                    ctx.EntryReport += "\n---ENEMY FIGHTERS HAVE RETREATED.";
                }
            }

            return PhaseResult.Continue();
        }

        private PhaseResult ProcessDefensiveFighterSurrender(SectorEntryContext ctx, ref int startingStatus)
        {
            startingStatus = 0;

            List<SectorItem> fighters = GetEnemyFightersForPlayer(OffensiveFighters, ctx.Player, ctx.Galaxy);
            fighters.AddRange(GetEnemyFightersForPlayer(DefensiveFighters, ctx.Player, ctx.Galaxy));

            if (fighters.Count == 0)
            {
                ctx.ReportNeeded = true;
                ctx.EntryReport += "\n--- DEFENSIVE FIGHTERS HAVE RETREATED.";
                return PhaseResult.Continue();
            }

            ctx.ReportNeeded = true;
            ctx.EnemyPresence = true;

            long owningPlayerID = fighters[0].owningPlayerID;
            long owningCorporationID = fighters[0].owningCorporationID;

            // Transfer the ship to the fighter owner
            Ship capturedShip = ctx.Ship;
            capturedShip.piloted = false;
            capturedShip.password = "";
            capturedShip.owningPlayerID = owningPlayerID;
            capturedShip.owningCorporationID = owningCorporationID;

            // Remove the ship from the player's ship list
            ctx.Player.ships.TryRemove(capturedShip.shipID, out _);

            Ship.SaveShip(capturedShip);

            // Create an escape pod for the surrendering player
            GalaxyCache gc = ctx.App.galaxyManager.GetGalaxyCache(ctx.Galaxy.galaxyID);
            Sector currentSector = ctx.App.galaxyManager.sectorOps.GetSector(ctx.Galaxy.galaxyID, sectorNumber);

            Ship escapePod = new Ship();
            escapePod.galaxyID = ctx.Galaxy.galaxyID;
            escapePod.owningPlayerID = ctx.Player.playerID;
            escapePod.owningCorporationID = ctx.Player.corporationID;
            escapePod.owningCorporationName = ctx.Player.corporationName;
            escapePod.shipClassKey = "escapepod";
            escapePod.shipClass = gc.shipClasses["escapepod"];
            escapePod.fighters = escapePod.shipClass.maxFighters;
            escapePod.shields = escapePod.shipClass.maxShields;
            escapePod.shipMake = 0;
            escapePod.shipName = "Escape Pod";
            escapePod.password = "";
            escapePod.originalOwnerName = ctx.Player.playerName;
            escapePod.credits = 0;
            escapePod.currentSectorNumber = sectorNumber;
            escapePod.lastSectorNumber = sectorNumber;
            escapePod.sectorEntryReport = ctx.EntryReport;
            escapePod.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;

            Ship.SaveShip(escapePod);

            Inventory gravInv = Inventory.CreateInventory("itemGravityScanner", ctx.Galaxy.galaxyID, escapePod.shipID, 0, 0, ctx.Player.playerID, "", false);
            gravInv.count = 1;
            Inventory.SaveInventory(gravInv);
            escapePod.inventory.Add(gravInv);

            // Update player's current ship
            ctx.Player.currentShipID = escapePod.shipID;
            ctx.Player.ships[escapePod.shipID] = escapePod;
            Player.SavePlayer(ctx.Player);

            // Notify the fighter owner
            Player owningPlayer = ctx.App.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
            String pam = "Your fighters in sector " + sectorNumber.ToString() + " report that " + ctx.Player.playerName + " has surrendered their ship (" + capturedShip.shipName + ") to you!";
            ctx.App.galaxyManager.AddGalaxyLogEntry(galaxyID, owningPlayer.playerID, true, pam, showAtLogin: true);

            // Update the entry report
            ctx.EntryReport += "\n--- YOU HAVE SURRENDERED YOUR SHIP TO THE DEFENSIVE FIGHTERS!";
            ctx.EntryReport += "\n--- YOU ESCAPE IN AN ESCAPE POD!";

            ctx.Ship = escapePod;
            ctx.Sar.podded = true;

            return PhaseResult.Return(ctx.EntryReport);
        }

        private PhaseResult ProcessTollFightersPhase(SectorEntryContext ctx, ref int startingStatus, String stepAction)
        {
            if (startingStatus == 0)
            {
                List<SectorItem> fighters = GetEnemyFightersForPlayer(TollFighters, ctx.Player, ctx.Galaxy);

                if (fighters.Count > 0)
                {
                    ctx.EnemyPresence = true;
                    ctx.ReportNeeded = true;
                    int totalNumberOfFighters = fighters.Sum((f) => f.itemCount);

                    if (ctx.Player.HasRookieProtection(ctx.Galaxy))
                    {
                        ctx.EntryReport += "\n5C. " + totalNumberOfFighters + " TOLL FIGHTERS IGNORED YOUR SHIP DUE TO FEDERATION FLIGHT PERMIT.";
                    }
                    else if (PhotonMissileDisruptionInEffect)
                    {
                        int reductionPct = ctx.Galaxy.GetIntProperty("photonSectorFighterReduction", 67);
                        ctx.EntryReport += "\n5C. " + totalNumberOfFighters + " TOLL FIGHTERS WEAKENED BY PHOTON MISSILE (" + (100 - reductionPct) + "% EFFICIENCY).";
                        startingStatus = Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE;
                        ctx.Ship.sectorEntryStatus = startingStatus;
                        ctx.TollDemanded = totalNumberOfFighters * ctx.Galaxy.GetIntProperty("tollFighterTollAmount");
                        ctx.EntryReport += "\nx5C. THERE ARE " + totalNumberOfFighters + " TOLL FIGHTERS IN THIS SECTOR, THEY DEMAND $" + ctx.TollDemanded + ", OR THEY WILL ATTACK YOU. DO YOU WISH TO PAY THE TOLL? ATTACK? RETREAT?";
                    }
                    else
                    {
                        startingStatus = Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE;
                        ctx.Ship.sectorEntryStatus = startingStatus;

                        ctx.TollDemanded = totalNumberOfFighters * ctx.Galaxy.GetIntProperty("tollFighterTollAmount");
                        ctx.EntryReport += "\nx5C. THERE ARE " + totalNumberOfFighters + " TOLL FIGHTERS IN THIS SECTOR, THEY DEMAND $" + ctx.TollDemanded + ", OR THEY WILL ATTACK YOU. DO YOU WISH TO PAY THE TOLL? ATTACK? RETREAT?";
                    }
                }
                else
                {
                    ctx.EntryReport += "\n5C. THERE ARE NO TOLL FIGHTERS IN THIS SECTOR.";
                }
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE && stepAction.Contains("RETURN TO SECTOR #"))
            {
                return ReturnShipToLastSector(ctx, "RETREATING FROM TOLL FIGHTERS.");
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE && stepAction.Contains("SURRENDER"))
            {
                return ProcessTollFighterSurrender(ctx, ref startingStatus);
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE && stepAction.Contains("PAY TOLL"))
            {
                return ProcessTollPayment(ctx, ref startingStatus);
            }
            else if (startingStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE && stepAction.Contains("ATTACK"))
            {
                return ProcessTollFighterAttack(ctx, ref startingStatus);
            }

            return PhaseResult.Continue();
        }

        private PhaseResult ProcessTollPayment(SectorEntryContext ctx, ref int startingStatus)
        {
            ctx.ReportNeeded = true;
            ctx.EnemyPresence = true;
            long owningPlayerID = 0;

            List<SectorItem> fighters = GetEnemyFightersForPlayer(TollFighters, ctx.Player, ctx.Galaxy);
            if (fighters.Count > 0)
            {
                owningPlayerID = fighters[0].owningPlayerID;
            }

            if (fighters.Count == 0)
            {
                ctx.ReportNeeded = true;
                ctx.EntryReport += "\n--- TOLL FIGHTERS HAVE RETREATED.";
                return PhaseResult.Continue();
            }

            int totalNumberOfFighters = fighters.Sum((f) => f.itemCount);
            ctx.TollDemanded = totalNumberOfFighters * ctx.Galaxy.GetIntProperty("tollFighterTollAmount");

            if (ctx.Ship.credits >= ctx.TollDemanded)
            {
                ctx.Ship.credits -= ctx.TollDemanded;
                Player owningPlayer = ctx.App.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
                owningPlayer.bankCredits += ctx.TollDemanded;
                String pam = "Your fighters in sector " + sectorNumber.ToString() + " report that " + ctx.Player.playerName + " paid their toll of $" + ctx.TollDemanded.ToString("N");
                ctx.App.galaxyManager.AddGalaxyLogEntry(galaxyID, owningPlayer.playerID, true, pam, showAtLogin: true);
                Player.SavePlayer(owningPlayer);
                ctx.EntryReport += "\n---TOLL PAID ($" + ctx.TollDemanded + ")!";

                ctx.EnemyPresence = false;
                ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                startingStatus = 0;
            }
            else
            {
                // We don't have enough credits, so we fight
                startingStatus = 0;

                bool enemyPresence = ctx.EnemyPresence;
                bool reportNeeded = ctx.ReportNeeded;
                String entryReport = ctx.EntryReport;
                double tollOdds = ctx.Galaxy.GetDoubleProperty("tollFighterOdds");
                if (PhotonMissileDisruptionInEffect)
                {
                    int photonReduction = ctx.Galaxy.GetIntProperty("photonSectorFighterReduction", 67);
                    tollOdds *= (100 - photonReduction) / 100.0;
                }
                ctx.KillingPlayerID = HandleFighterCombat(ctx.Galaxy, ctx.Player, ctx.Ship, "5C", tollOdds, fighters, ref enemyPresence, ref reportNeeded, ref entryReport);
                ctx.EnemyPresence = enemyPresence;
                ctx.ReportNeeded = reportNeeded;
                ctx.EntryReport = entryReport;

                if (ctx.Ship.destroyed || ctx.Ship.disabled)
                {
                    if (owningPlayerID > 0)
                    {
                        Player owningPlayer = ctx.App.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
                        owningPlayer.bankCredits += ctx.TollDemanded;
                        String pam = "Your fighters in sector " + sectorNumber.ToString() + " report that they were attacked by " + ctx.Player.playerName;
                        ctx.App.galaxyManager.AddGalaxyLogEntry(galaxyID, owningPlayer.playerID, true, pam, showAtLogin: true);
                        Player.SavePlayer(owningPlayer);
                    }

                    if (HandleShipDestroyedOrDisabled(ctx, ctx.KillingPlayerID, "SECTOR ENTRY DAMAGE"))
                    {
                        return PhaseResult.Return(ctx.EntryReport);
                    }
                }
                else if (IsCompassEntry(ctx) && ReturnCompassShipToLastSector(ctx))
                {
                    return PhaseResult.Return(ctx.EntryReport);
                }
            }

            return PhaseResult.Continue();
        }

        private bool IsCompassEntry(SectorEntryContext ctx)
        {
            if (ctx.Sar != null && ctx.Sar.data == "COMPASS")
            {
                return true;
            }

            if (ctx.Ship == null || string.IsNullOrWhiteSpace(ctx.Ship.sectorEntryReport))
            {
                return false;
            }

            string[] reportParts = ctx.Ship.sectorEntryReport.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries);
            if (reportParts.Length < 2)
            {
                return false;
            }

            try
            {
                string sarJson = reportParts[1].Replace("[QUOTE]", "\"");
                ShipActionResult previousSar = JsonConvert.DeserializeObject<ShipActionResult>(sarJson);
                return previousSar != null && previousSar.data == "COMPASS";
            }
            catch
            {
                return false;
            }
        }

        private bool ReturnCompassShipToLastSector(SectorEntryContext ctx)
        {
            int returnSectorNumber = ctx.Ship.lastSectorNumber ?? 0;
            if (returnSectorNumber <= 0 || returnSectorNumber == ctx.Ship.currentSectorNumber)
            {
                return false;
            }

            Sector returnSector = ctx.App.galaxyManager.sectorOps.GetSector(ctx.Galaxy.galaxyID, returnSectorNumber);
            Sector currentSector = ctx.App.galaxyManager.sectorOps.GetSector(ctx.Galaxy.galaxyID, ctx.Ship.currentSectorNumber ?? 0);
            if (returnSector == null || currentSector == null)
            {
                return false;
            }

            if (currentSector.lastScanShipCount > 0)
            {
                currentSector.lastScanShipCount--;
            }

            if (returnSector.lastScanShipCount == -1)
            {
                returnSector.lastScanShipCount = 0;
            }
            returnSector.lastScanShipCount++;

            int rejectedSectorNumber = ctx.Ship.currentSectorNumber ?? 0;
            ctx.Player.lastSectorNumber = rejectedSectorNumber;
            ctx.Player.currentSectorNumber = returnSectorNumber;
            ctx.Ship.lastSectorNumber = rejectedSectorNumber;
            ctx.Ship.currentSectorNumber = returnSectorNumber;
            ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
            ctx.Sar.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
            ctx.Sar.sectorNumber = returnSectorNumber;
            ctx.Sar.stoppingSector = returnSectorNumber;
            ctx.Sar.lastSectorNumber = rejectedSectorNumber;
            ctx.Sar.data = "COMPASS";
            ctx.EntryReport += "\n--- CELESTIAL COMPASS REJECTS THE TOLL AND RETURNS YOU TO SECTOR #" + returnSectorNumber + ".";

            Player.SavePlayer(ctx.Player);
            Ship.SaveShip(ctx.Ship);

            return true;
        }

        /// <summary>
        /// Moves the ship back to lastSectorNumber when the player chooses to retreat from
        /// defensive fighters, toll fighters, or the final stay-or-go prompt.
        /// Updates player/ship positions, sector scan counts, and the SAR.
        /// </summary>
        private PhaseResult ReturnShipToLastSector(SectorEntryContext ctx, String retreatReason)
        {
            int returnSectorNumber = ctx.Ship.lastSectorNumber ?? 0;
            if (returnSectorNumber <= 0 || returnSectorNumber == ctx.Ship.currentSectorNumber)
            {
                // Can't retreat — nowhere to go
                ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                ctx.Ship.sectorEntryReport = "";
                Ship.SaveShip(ctx.Ship);
                return PhaseResult.Return("1");
            }

            Sector returnSector = ctx.App.galaxyManager.sectorOps.GetSector(ctx.Galaxy.galaxyID, returnSectorNumber);
            Sector currentSector = ctx.App.galaxyManager.sectorOps.GetSector(ctx.Galaxy.galaxyID, ctx.Ship.currentSectorNumber ?? 0);
            if (returnSector == null || currentSector == null)
            {
                ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                ctx.Ship.sectorEntryReport = "";
                Ship.SaveShip(ctx.Ship);
                return PhaseResult.Return("1");
            }

            if (currentSector.lastScanShipCount > 0)
            {
                currentSector.lastScanShipCount--;
            }

            if (returnSector.lastScanShipCount == -1)
            {
                returnSector.lastScanShipCount = 0;
            }
            returnSector.lastScanShipCount++;

            int rejectedSectorNumber = ctx.Ship.currentSectorNumber ?? 0;
            ctx.Player.lastSectorNumber = rejectedSectorNumber;
            ctx.Player.currentSectorNumber = returnSectorNumber;
            ctx.Ship.lastSectorNumber = rejectedSectorNumber;
            ctx.Ship.currentSectorNumber = returnSectorNumber;
            ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
            ctx.Ship.sectorEntryReport = "";
            ctx.Sar.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
            ctx.Sar.sectorNumber = returnSectorNumber;
            ctx.Sar.stoppingSector = returnSectorNumber;
            ctx.Sar.lastSectorNumber = rejectedSectorNumber;
            ctx.EntryReport += "\n--- " + retreatReason + " RETURNING TO SECTOR #" + returnSectorNumber + ".";

            // Deduct a turn for the retreat move
            int turnsPerWarp = ctx.Ship.shipClass.turnsPerWarp + (ctx.Ship.ShipHasInventory("crewChiefEngineer", false) ? -1 : 0) + (ctx.Ship.ShipHasInventory("artifactNebularPrism", false) ? -1 : 0);
            ctx.Player.turnsLeft -= turnsPerWarp;
            ctx.Sar.turnsLeft = ctx.Player.turnsLeft;

            Player.SavePlayer(ctx.Player);
            Ship.SaveShip(ctx.Ship);

            return PhaseResult.Return(ctx.EntryReport + Constants.TW_SEPARATOR + ctx.Sar.ToJson(true));
        }

        private PhaseResult ProcessTollFighterAttack(SectorEntryContext ctx, ref int startingStatus)
        {
            startingStatus = 0;

            List<SectorItem> fighters = GetEnemyFightersForPlayer(TollFighters, ctx.Player, ctx.Galaxy);

            if (fighters.Count > 0)
            {
                bool enemyPresence = ctx.EnemyPresence;
                bool reportNeeded = ctx.ReportNeeded;
                String entryReport = ctx.EntryReport;
                double tollOdds = ctx.Galaxy.GetDoubleProperty("tollFighterOdds");
                if (PhotonMissileDisruptionInEffect)
                {
                    int photonReduction = ctx.Galaxy.GetIntProperty("photonSectorFighterReduction", 67);
                    tollOdds *= (100 - photonReduction) / 100.0;
                }
                ctx.KillingPlayerID = HandleFighterCombat(ctx.Galaxy, ctx.Player, ctx.Ship, "5C", tollOdds, fighters, ref enemyPresence, ref reportNeeded, ref entryReport);
                ctx.EnemyPresence = enemyPresence;
                ctx.ReportNeeded = reportNeeded;
                ctx.EntryReport = entryReport;

                if (HandleShipDestroyedOrDisabled(ctx, ctx.KillingPlayerID, "SECTOR ENTRY DAMAGE"))
                {
                    return PhaseResult.Return(ctx.EntryReport);
                }
            }
            else
            {
                ctx.ReportNeeded = true;
                ctx.EntryReport += "\n---FIGHTERS HAVE RETREATED.";
            }

            return PhaseResult.Continue();
        }

        private PhaseResult ProcessTollFighterSurrender(SectorEntryContext ctx, ref int startingStatus)
        {
            startingStatus = 0;

            List<SectorItem> fighters = GetEnemyFightersForPlayer(TollFighters, ctx.Player, ctx.Galaxy);

            if (fighters.Count == 0)
            {
                ctx.ReportNeeded = true;
                ctx.EntryReport += "\n--- TOLL FIGHTERS HAVE RETREATED.";
                return PhaseResult.Continue();
            }

            ctx.ReportNeeded = true;
            ctx.EnemyPresence = true;

            long owningPlayerID = fighters[0].owningPlayerID;
            long owningCorporationID = fighters[0].owningCorporationID;

            // Transfer the ship to the fighter owner
            Ship capturedShip = ctx.Ship;
            capturedShip.piloted = false;
            capturedShip.password = "";
            capturedShip.owningPlayerID = owningPlayerID;
            capturedShip.owningCorporationID = owningCorporationID;

            // Remove the ship from the player's ship list
            ctx.Player.ships.TryRemove(capturedShip.shipID, out _);

            Ship.SaveShip(capturedShip);

            // Create an escape pod for the surrendering player
            GalaxyCache gc = ctx.App.galaxyManager.GetGalaxyCache(ctx.Galaxy.galaxyID);
            Sector currentSector = ctx.App.galaxyManager.sectorOps.GetSector(ctx.Galaxy.galaxyID, sectorNumber);

            Ship escapePod = new Ship();
            escapePod.galaxyID = ctx.Galaxy.galaxyID;
            escapePod.owningPlayerID = ctx.Player.playerID;
            escapePod.owningCorporationID = ctx.Player.corporationID;
            escapePod.owningCorporationName = ctx.Player.corporationName;
            escapePod.shipClassKey = "escapepod";
            escapePod.shipClass = gc.shipClasses["escapepod"];
            escapePod.fighters = escapePod.shipClass.maxFighters;
            escapePod.shields = escapePod.shipClass.maxShields;
            escapePod.shipMake = 0;
            escapePod.shipName = "Escape Pod";
            escapePod.password = "";
            escapePod.originalOwnerName = ctx.Player.playerName;
            escapePod.credits = 0;
            escapePod.currentSectorNumber = sectorNumber;
            escapePod.lastSectorNumber = sectorNumber;
            escapePod.sectorEntryReport = ctx.EntryReport;
            escapePod.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;

            Ship.SaveShip(escapePod);

            Inventory gravInv = Inventory.CreateInventory("itemGravityScanner", ctx.Galaxy.galaxyID, escapePod.shipID, 0, 0, ctx.Player.playerID, "", false);
            gravInv.count = 1;
            Inventory.SaveInventory(gravInv);
            escapePod.inventory.Add(gravInv);

            // Update player's current ship
            ctx.Player.currentShipID = escapePod.shipID;
            ctx.Player.ships[escapePod.shipID] = escapePod;
            Player.SavePlayer(ctx.Player);

            // Notify the fighter owner
            Player owningPlayer = ctx.App.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
            String pam = "Your toll fighters in sector " + sectorNumber.ToString() + " report that " + ctx.Player.playerName + " has surrendered their ship (" + capturedShip.shipName + ") to you!";
            ctx.App.galaxyManager.AddGalaxyLogEntry(galaxyID, owningPlayer.playerID, true, pam, showAtLogin: true);

            // Update the entry report
            ctx.EntryReport += "\n--- YOU HAVE SURRENDERED YOUR SHIP TO THE TOLL FIGHTERS!";
            ctx.EntryReport += "\n--- YOU ESCAPE IN AN ESCAPE POD!";

            ctx.Ship = escapePod;
            ctx.Sar.podded = true;

            return PhaseResult.Return(ctx.EntryReport);
        }

        private PhaseResult ProcessFinalStayOrGoPhase(SectorEntryContext ctx, ref int startingStatus, String stepAction)
        {
            if (startingStatus == Constants.SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL)
            {
                if (stepAction == "STAY IN SECTOR")
                {
                    ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                    ctx.Ship.sectorEntryReport = "";
                    Ship.SaveShip(ctx.Ship);
                    SendSectorEntryMessage(ctx.Player, ctx.Ship);
                    return PhaseResult.Return("1");
                }
                else if (stepAction.Contains("RETURN TO SECTOR #"))
                {
                    return ReturnShipToLastSector(ctx, "RETREATING FROM SECTOR.");
                }
            }
            else if (startingStatus == 0)
            {
                if (ctx.EnemyPresence)
                {
                    ctx.ReportNeeded = true;

                    if (IsThereEnemyPresenceForPlayer(ctx.Player.playerID, ctx.Player.corporationID, true, true))
                    {
                        ctx.EntryReport += "\nx5. THERE IS ENEMY PRESENCE IN THIS SECTOR. DO YOU WISH TO RETURN TO STAY OR RETREAT?";
                        ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL;
                    }
                    else
                    {
                        ctx.EntryReport += "\n5. THERE IS NO LONGER ENEMY PRESENCE IN THIS SECTOR.";
                        ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                    }
                }
                else
                {
                    ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                }
            }

            return PhaseResult.Continue();
        }

        private String FinalizeEntryReport(SectorEntryContext ctx)
        {
            if (ctx.ReportNeeded)
            {
                ctx.Sar.lastSectorNumber = ctx.Ship.lastSectorNumber ?? 0;
                ctx.Sar.sectorNumber = sectorNumber;
                ctx.Sar.tollDemanded = ctx.TollDemanded;
                ctx.Sar.sectorEntryStatus = ctx.Ship.sectorEntryStatus;
                ctx.Ship.sectorEntryReport = ctx.EntryReport + Constants.TW_SEPARATOR + ctx.Sar.ToJson(true);
                Ship.SaveShip(ctx.Ship);

                if (ctx.Ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR)
                {
                    SendSectorEntryMessage(ctx.Player, ctx.Ship);
                }

                return ctx.EntryReport;
            }
            else
            {
                ctx.Sar.sectorNumber = sectorNumber;
                ctx.Sar.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                ctx.Ship.sectorEntryReport = "NOENTRYREPORT" + Constants.TW_SEPARATOR + ctx.Sar.ToJson(true);
                Ship.SaveShip(ctx.Ship);
                ctx.Ship.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;

                SendSectorEntryMessage(ctx.Player, ctx.Ship);

                return "NOENTRYREPORT";
            }
        }

        public String DoShipSectorEntryPhase(Galaxy galaxy, Player player, Ship ship, int startingStatus, String previousEntryReport, String stepAction, bool usingWormDrive, ShipActionResult sar)
        {
            /*
                FROM: THE CABAL'S SECRET HANGOUT
                1. Check for Nav Haz.  Apply damage if necessary.
                2. One Tracking Mine, if any are present, will attach to your hull.  Any previously attached Tracking will fall off. (this step is HIDDEN)
                3. Sentry Mines, if any are present, will check for detonation.  If detonation occurs, then 50% of the mines will detonate, rounding down.  Apply damage if necessary.
                4. Sector Q-Cannon will fire.  If there are multiple planets in the sector, the lowest planet number will fire first, and then check to see if the ship still exits.  If it does, then the next planet will fire, until all cannons fire, or the ship is destroyed.  (i.e. if planet #2's cannon kills your ship, then planet #3 through whatever won't fire their cannons.)
                5a. Sector Offensive Fighters attack.  They will attack at 1:1 odds, but will send 1.25 times the number of combined shields and figs that your ship can carry. (i.e. if your ship has a max of 10,000 figs, and 1,000 shields, then you will be attacked by 13,750 figs at 1:1 odds)  Any remaining figs will stay in the sector to be dealt with in 5b.
                - OR -
                5b. Sector Defensive Fighters challenge.  You will be placed at the attack prompt and be forced to either attack, retreat or surrender your ship. Sector Defensive Figs have 1:1 odds.
                - OR -
                5c. Tolled figs challenge.  You will be placed at the tolled fig prompt and forced to either pay (5 credits per tolled fig), attack, retreat or surrender your ship.  Tolled figs have 1:1 odds.
                6. If there were any mines in the sector, you will be asked whether you want to avoid the sector.  At this point, you are returned to the command prompt.  There may still be Mines and Offensive figs left in the sector.
            */

            SectorumApp app = SectorumApp.Instance;

            String entryReport = "ENTERING SECTOR #" + sectorNumber + ":";
            if (previousEntryReport.Length > 0)
            {
                string[] perArr = previousEntryReport.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries);
                entryReport = perArr[0];
                entryReport += "\n********************************************";
            }

            SectorEntryContext ctx = new SectorEntryContext
            {
                Galaxy = galaxy,
                Player = player,
                Ship = ship,
                Sar = sar,
                App = app,
                Rnd = app.GetRandom(),
                EntryReport = entryReport,
                ReportNeeded = false,
                EnemyPresence = false,
                KillingPlayerID = 0,
                TollDemanded = 0
            };

            PhaseResult result;

            // Phase 1: Nav Hazard
            if (startingStatus == 0)
            {
                result = ProcessNavHazardPhase(ctx);
                if (result.ShouldReturn)
                {
                    return result.ReturnValue;
                }
            }

            // Phase 2: Tracking Mines (hidden step)
            if (startingStatus == 0)
            {
                ProcessTrackingMinesPhase(ctx);
            }

            // Phase 3: Sentry Mines
            if (startingStatus == 0)
            {
                result = ProcessSentryMinesPhase(ctx);
                if (result.ShouldReturn)
                {
                    return result.ReturnValue;
                }
            }

            // Phase 4: Ion Cannons
            if (startingStatus == 0)
            {
                result = ProcessIonCannonsPhase(ctx);
                if (result.ShouldReturn)
                {
                    return result.ReturnValue;
                }
            }

            // Phase 5A: Offensive Fighters
            if (startingStatus == 0)
            {
                result = ProcessOffensiveFightersPhase(ctx);
                if (result.ShouldReturn)
                {
                    return result.ReturnValue;
                }
            }

            // Phase 5B: Defensive Fighters
            if (startingStatus == 0 || startingStatus == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE)
            {
                result = ProcessDefensiveFightersPhase(ctx, ref startingStatus, stepAction);
                if (result.ShouldReturn)
                {
                    return result.ReturnValue;
                }
            }

            // Phase 5C: Toll Fighters
            if (startingStatus == 0 || startingStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE)
            {
                result = ProcessTollFightersPhase(ctx, ref startingStatus, stepAction);
                if (result.ShouldReturn)
                {
                    return result.ReturnValue;
                }
            }

            // Phase 6: Final Stay or Go
            result = ProcessFinalStayOrGoPhase(ctx, ref startingStatus, stepAction);
            if (result.ShouldReturn)
            {
                return result.ReturnValue;
            }

            return FinalizeEntryReport(ctx);
        }

        public List<SectorItem> GetEnemyFightersForPlayer(List<SectorItem> fighters, long playerID, long corporationID)
        {
            List<SectorItem> enemyFighters = new List<SectorItem>();

            foreach (SectorItem si in fighters)
            {
                if (si.itemCount > 0 && si.itemData.Contains("personal") && playerID != si.owningPlayerID)
                {
                    enemyFighters.Add(si);
                }
                else if (si.itemCount > 0 && si.itemData.Contains("corporate") && corporationID != si.owningCorporationID)
                {
                    enemyFighters.Add(si);
                }
            }

            return enemyFighters;
        }

        public List<SectorItem> GetEnemyFightersForPlayer(List<SectorItem> fighters, Player player, Galaxy galaxy)
        {
            List<SectorItem> enemyFighters = new List<SectorItem>();

            foreach (SectorItem si in fighters)
            {
                if (IsHostileAssetForPlayer(galaxy, si, player))
                {
                    enemyFighters.Add(si);
                }
            }

            return enemyFighters;
        }

        private bool IsHostileAssetForPlayer(Galaxy galaxy, SectorItem si, Player player)
        {
            if (si == null || player == null || si.itemCount <= 0 || si.itemData == null)
            {
                return false;
            }

            bool hostileByOwnership = false;

            if (si.itemData.Contains("personal"))
            {
                hostileByOwnership = player.playerID != si.owningPlayerID;
            }
            else if (si.itemData.Contains("corporate"))
            {
                hostileByOwnership = player.corporationID != si.owningCorporationID;
            }

            if (!hostileByOwnership)
            {
                return false;
            }

            if (galaxy != null && !galaxy.AllowsPvP() && Player.IsRealPlayer(player))
            {
                Player assetOwner = null;
                if (si.owningPlayerID > 0)
                {
                    assetOwner = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, si.owningPlayerID);
                    if (assetOwner == null)
                    {
                        assetOwner = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromDatabase(galaxy.galaxyID, 0, si.owningPlayerID, "");
                    }
                }

                if (!Player.CanAssetHarmPlayer(galaxy, assetOwner, player))
                {
                    return false;
                }

                if (assetOwner == null && si.owningCorporationID > 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsCombatComputerSectorItem(SectorItem si)
        {
            return si != null && si.itemData != null && si.itemData.Contains("combatcomputer");
        }

        private Player GetPlanetOwner(Galaxy galaxy, Planet planet)
        {
            if (galaxy == null || planet == null || planet.owningPlayerID <= 0)
            {
                return null;
            }

            Player owner = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, planet.owningPlayerID);
            if (owner == null)
            {
                owner = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromDatabase(galaxy.galaxyID, 0, planet.owningPlayerID, "");
            }

            return owner;
        }

        private bool CanPlanetAssetHarmPlayer(Galaxy galaxy, Planet planet, Player target)
        {
            if (planet != null && planet.npc)
            {
                return true;
            }

            Player owner = GetPlanetOwner(galaxy, planet);
            return Player.CanAssetHarmPlayer(galaxy, owner, target);
        }

        private static bool TryGetCombatComputerPlanetId(SectorItem si, out long planetID)
        {
            planetID = 0;
            if (!IsCombatComputerSectorItem(si))
            {
                return false;
            }

            String[] parts = si.itemData.Split('|');
            if (parts.Length >= 3 && parts[1] == "combatcomputer")
            {
                planetID = Convert.ToInt64(parts[2]);
                return planetID > 0;
            }

            return false;
        }

        private void LaunchCombatComputerInterceptors(SectorEntryContext ctx)
        {
            foreach (Planet planet in planets)
            {
                if (planet.citadelLevel < 2 || planet.fighters <= 0 || planet.combatComputerPct <= 0)
                {
                    continue;
                }

                if (planet.IsPlanetSafeForPlayer(ctx.Player))
                {
                    continue;
                }

                if (!CanPlanetAssetHarmPlayer(ctx.Galaxy, planet, ctx.Player))
                {
                    continue;
                }

                int deployed = Convert.ToInt32(Math.Floor(planet.fighters * (planet.combatComputerPct / 100.0)));
                if (deployed <= 0)
                {
                    continue;
                }

                if (deployed > planet.fighters)
                {
                    deployed = planet.fighters;
                }

                planet.fighters -= deployed;
                Planet.SavePlanet(planet);

                SectorItem si = new SectorItem();
                si.galaxyID = galaxyID;
                si.sectorNumber = sectorNumber;
                si.itemKey = "fighters";
                si.owningPlayerID = planet.owningPlayerID;
                si.owningCorporationID = planet.owningCorporationID;
                si.itemCount = deployed;
                si.damagedCount = 0;
                si.itemData = "personal|combatcomputer|" + planet.planetID;

                ctx.CombatComputerFighterItems.Add(si);
                ctx.CombatComputerDeployments.Add(new CombatComputerDeployment { planetID = planet.planetID, fightersLaunched = deployed });

                ctx.ReportNeeded = true;
                ctx.EntryReport += "\n--- COMBAT COMPUTER (" + planet.planetName.ToUpper() + ") LAUNCHES " + deployed + " INTERCEPTORS (" + planet.combatComputerPct + "% AT " + ctx.Galaxy.GetDoubleProperty("defensiveFighterOdds") + ":1).";
            }
        }

        private void RestoreCombatComputerInterceptors(SectorEntryContext ctx)
        {
            foreach (CombatComputerDeployment deployment in ctx.CombatComputerDeployments)
            {
                Planet planet = GetPlanet(deployment.planetID);
                if (planet != null)
                {
                    planet.fighters += deployment.fightersLaunched;
                    Planet.SavePlanet(planet);
                }
            }

            ctx.CombatComputerDeployments.Clear();
            ctx.CombatComputerFighterItems.Clear();
        }

        private void ReturnSurvivingCombatComputerFightersToPlanets(List<SectorItem> fighters)
        {
            foreach (SectorItem si in fighters)
            {
                long planetID;
                if (si.itemCount > 0 && TryGetCombatComputerPlanetId(si, out planetID))
                {
                    Planet planet = GetPlanet(planetID);
                    if (planet != null)
                    {
                        planet.fighters += si.itemCount;
                        Planet.SavePlanet(planet);
                    }
                }
            }
        }

        private void DestroyOrReduceSectorFighters(Galaxy galaxy, SectorItem si, int amountToRemove, ref long owningPlayerID)
        {
            if (amountToRemove <= 0 || si.itemCount <= 0)
            {
                return;
            }

            int toRemove = Math.Min(amountToRemove, si.itemCount);

            long planetID;
            if (TryGetCombatComputerPlanetId(si, out planetID))
            {
                // Interceptors were already deducted from the planet at launch; losses stay lost.
                si.itemCount -= toRemove;
                if (si.owningPlayerID > 0)
                {
                    owningPlayerID = si.owningPlayerID;
                }
                return;
            }

            if (si.owningPlayerID > 0)
            {
                owningPlayerID = si.owningPlayerID;
            }

            si.itemCount -= toRemove;

            if (si.sectorItemID <= 0)
            {
                return;
            }

            if (si.TotalCount == 0)
            {
                SectorItem.DeleteSectorItem(si.sectorItemID);
                RemoveSectorItem(si.sectorItemID);
            }
            else
            {
                SectorItem.SaveSectorItem(si);
            }
        }

        public long HandleFighterCombat(Galaxy galaxy, Player player, Ship ship, String stepName, double enemyFighterOdds, List<SectorItem> fighters, ref bool enemyPresence, ref bool reportNeeded, ref String entryReport) 
        {
            SectorumApp app = SectorumApp.Instance;
            long killingPlayerID = 0;
            long owningPlayerID = 0;

            enemyPresence = true;
            reportNeeded = true;

            int enemyAvailableFighterCount = fighters.Sum((f) => f.itemCount);
            int enemyDeployedFighters = Convert.ToInt32(Math.Floor(ship.MaxCombatRating * 1.25));

            if (enemyDeployedFighters > enemyAvailableFighterCount)
            {
                enemyDeployedFighters = enemyAvailableFighterCount;
            }

            double tacticalOfficerBonus = ship.ShipHasInventory("crewTacticalOfficer", false) ? .5 : 0;

            int enemyCombatStrength = Convert.ToInt32(Math.Ceiling(enemyDeployedFighters * enemyFighterOdds));
            int shipCombatStrength = Convert.ToInt32(Math.Ceiling((ship.fighters + ship.shields) * (ship.shipClass.offensiveOdds + tacticalOfficerBonus)));
            int shipFighterCombatStrength = Convert.ToInt32(Math.Ceiling(ship.fighters * (ship.shipClass.offensiveOdds + tacticalOfficerBonus)));
            int shipShieldsCombatStrength = Convert.ToInt32(Math.Ceiling(ship.shields * (ship.shipClass.offensiveOdds + tacticalOfficerBonus)));

            entryReport += "\nx" + stepName + ". " + enemyDeployedFighters + " ENEMY FIGHTERS ATTACK YOUR SHIP!";
            entryReport += "\n---ENEMY ODDS (" + enemyFighterOdds + ":1). ENEMY COMBAT STRENGTH (" + enemyDeployedFighters + " x " + enemyFighterOdds + "): " + enemyCombatStrength + ".";
            entryReport += "\n---SHIP ODDS (" + (ship.shipClass.offensiveOdds + tacticalOfficerBonus) + ":1). SHIP COMBAT STRENGTH ((" + ship.fighters + " + " + ship.shields + ") x " + (ship.shipClass.offensiveOdds + tacticalOfficerBonus) + "): " + shipCombatStrength + ".";
            entryReport += "\n---FINAL ODDS: SHIP (" + shipCombatStrength + ") ENEMY FIGHTERS (" + enemyCombatStrength + "). DIFF (" + (shipCombatStrength - enemyCombatStrength) + ").";

            if (shipCombatStrength == 0 && enemyCombatStrength == 0)
            {
                entryReport += "\n--NO COMBAT STRENGTH FOR EITHER SIDE. DAMAGE IS SKIPPED.";
            }
            else if (shipCombatStrength >= enemyCombatStrength)
            {
                // destroy all enemy fighters in this engagement
                foreach (SectorItem si in fighters)
                {
                    int count = si.itemCount;
                    DestroyOrReduceSectorFighters(galaxy, si, count, ref owningPlayerID);
                }

                // now assign damage to ship
                int damageToAssignToShip = enemyCombatStrength;

                DamageAssignmentResult shipDAR = ship.AssignDamage(damageToAssignToShip, galaxy.GetIntProperty("disableShipThreshold"));

                // all enemy fighters are destroyed
                entryReport += "\n---SHIP WINS! ALL ENEMY FIGHTERS DESTROYED. SHIP LOSES " + shipDAR.fightersLost + " FIGHTERS AND " + shipDAR.shieldsLost + " SHIELDS.";

                if (owningPlayerID > 0)
                {
                    Player owningPlayer = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
                    String pam = "Your fighters in sector " + sectorNumber.ToString() + " were obliterated by " + player.playerName;
                    app.galaxyManager.AddGalaxyLogEntry(galaxyID, owningPlayer.playerID, true, pam, showAtLogin: true);
                    Player.SavePlayer(owningPlayer);
                }

            }
            else
            {
                ship.AssignDamage(enemyCombatStrength, galaxy.GetIntProperty("disableShipThreshold"));

                // ship is destroyed; killing player is the player that had the MOST fighters in the battle
                if (ship.destroyed)
                {
                    Dictionary<long, int> playerFighterCounts = new Dictionary<long, int>();
                    int highestNumberFighters = -99999;
                    long playerWithHighestNumber = 0;

                    foreach (SectorItem si in fighters)
                    {
                        if (!playerFighterCounts.ContainsKey(si.owningPlayerID))
                        {
                            playerFighterCounts[si.owningPlayerID] = 0;
                        }

                        playerFighterCounts[si.owningPlayerID] = playerFighterCounts[si.owningPlayerID] + si.itemCount;

                        if (playerFighterCounts[si.owningPlayerID] > highestNumberFighters)
                        {
                            highestNumberFighters = playerFighterCounts[si.owningPlayerID];
                            playerWithHighestNumber = si.owningPlayerID;
                        }
                    }

                    killingPlayerID = playerWithHighestNumber;
                }

                // assign damage to enemy fighters
                int damageToAssignToFighters = shipCombatStrength;
                int fightersLost = 0;
                fightersLost = Convert.ToInt32(Math.Floor(damageToAssignToFighters / enemyFighterOdds));

                int remainingFightersToDestroy = fightersLost;
                foreach (SectorItem si in fighters)
                {
                    if (remainingFightersToDestroy <= 0)
                    {
                        break;
                    }

                    int toRemove = Math.Min(remainingFightersToDestroy, si.itemCount);
                    DestroyOrReduceSectorFighters(galaxy, si, toRemove, ref owningPlayerID);
                    remainingFightersToDestroy -= toRemove;
                }


                // all enemy fighters are destroyed
                entryReport += "\n---SHIP LOSES! " + fightersLost + " ENEMY FIGHTERS DESTROYED.";
            }

            return killingPlayerID;
        }

        public void SendSectorEntryMessage(Player player, Ship ship)
        {
            SectorumApp app = SectorumApp.Instance;

            Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "moveship");
            msg.fromSectorNumber = ship.lastSectorNumber ?? 0;
            msg.toSectorNumber = sectorNumber;
            msg.shipID = ship.shipID;
            msg.shipName = ship.shipName;

            ship = (Ship)ship.Clone();
            ship.CleanHiddenData();
            msg.obj = ship;

            app.galaxyManager.messenger.SendSectorMessage(galaxyID, msg.fromSectorNumber, msg);
            app.galaxyManager.messenger.SendSectorMessage(galaxyID, msg.toSectorNumber, msg);
        }

        public void DoExturn(Galaxy galaxy, double exturnPct)
        {
            if (navHaz > 0)
            {
                double prevNavHaz = navHaz;
                if (IsImperialSpace || safeZone)
                {
                    navHaz = 0;
                }
                else
                {
                    double navHazClearPerDay = galaxy.GetDoubleProperty("navHazClearPerDay");
                    double navHazReduction = navHazClearPerDay * exturnPct;
                    navHaz = Math.Max(0, navHaz - navHazReduction);  // Navhaz is cleared based on the percentage of a day that has passed
                }
                Sectorum.Services.ExturnLogger.Log(galaxyID, $"Sector {sectorNumber} NavHaz reduced from {prevNavHaz:F1}% to {navHaz:F1}%.");
            }

            // remove unpiloted escape pods if in imperial space
            List<Ship> shipsInSector = GetShipsInSector(true, true, true, true);
            foreach (Ship ship in shipsInSector)
            {
                if (ship.shipClassKey == "escapepod" && !ship.piloted && !ship.IsBeingTowed && !ship.IsTowingShip)
                {
                    Ship.DeleteShip(galaxyID, ship.shipID);
                }
            }
            shipsInSector.RemoveAll((s) => s.shipClassKey == "escapepod" && !s.piloted && !s.IsBeingTowed && !s.IsTowingShip);

            // If sector has more than 5 planets in it, choose one at random to explode and create 10 navhaz
            // Run the loop until there are 5 or fewer planets in the sector
            Random rand = SectorumApp.Instance.GetRandom();
            for (int i = planets.Count; i > 5; i--)
            {
                int planetIndex = rand.Next(0, planets.Count); // Random index from 0 to planets.Count - 1
                var planetToExplode = planets[planetIndex];

                if (planetToExplode.npc || planetToExplode.isHomeworld)
                {
                    if (planets.Count == 1)
                    {
                        break;
                    }
                    else
                    {
                        i++;
                        continue;
                    }
                }

                List<Ship> ships = GetShipsInSector(true, true, true, false);
                List<Ship> shipsToDestroy = new List<Ship>();

                foreach (Ship ship in ships)
                {
                    if (ship.currentPlanetID == planetToExplode.planetID)
                    {
                        shipsToDestroy.Add(ship);
                        navHaz += 3;  // 3 for each ship destroyed
                    }
                }

                // Notify connected players before destroying ships because
                // ship destruction can remove their active player sessions.
                Message planetExplosionMessage = Message.CreatePlanetExplosion(
                    galaxyID,
                    sectorNumber,
                    planetToExplode.planetID,
                    planetToExplode.planetName.ToUpper() + " WAS DESTROYED IN A PLANETARY COLLISION!");
                SectorumApp.Instance.galaxyManager.messenger.SendGalaxyMessage(galaxyID, planetExplosionMessage);

                // Remove the exploded planet from the list
                planets.RemoveAt(planetIndex);

                // destroy the ships
                foreach (Ship ship in shipsToDestroy)
                {
                    Player owningPlayer = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, ship.owningPlayerID);

                    owningPlayer.DoShipDestroyedOrDisabled(galaxy, ship, false, false, "", 0, "PLANET EXPLOSION", false);
                }

                // remove bounties targeting this planet
                List<Bounty> bounties = SectorumApp.Instance.galaxyManager.portOps.GetActiveBountiesList(galaxyID, true, true);
                List<Bounty> bountiesToRemove = new List<Bounty>();

                foreach (Bounty bounty in bounties)
                {
                    if (bounty.targetPlanetID == planetToExplode.planetID)
                    {
                        bountiesToRemove.Add(bounty);
                    }
                }

                foreach (Bounty bounty in bountiesToRemove)
                {
                    Player bountyPostingPlayer = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, bounty.offeringPlayerID);
                    bountyPostingPlayer.CurrentShip.credits += bounty.reward;
                    Ship.SaveShip(bountyPostingPlayer.CurrentShip);

                    Bounty.DeleteBounty(bounty.bountyID);
                }


                // destroy the planet
                planets.RemoveAll((p) => p.planetID == planetToExplode.planetID);

                // If destroyed planet was an alien homeworld, clear the planet
                // reference but keep the sector so quest visits still work
                if (planetToExplode.isHomeworld && !String.IsNullOrWhiteSpace(planetToExplode.alienClassKey))
                {
                    GalaxyCache gc = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID);
                    if (gc != null && gc.alienClasses.TryGetValue(planetToExplode.alienClassKey, out AlienClass destroyedAlienClass))
                    {
                        destroyedAlienClass.homeworldPlanetID = 0;
                        AlienClass.SaveAlienClass(destroyedAlienClass);
                    }
                }

                Planet.DeletePlanet(planetToExplode.planetID);

                List<string> planetCollisionMessages = new List<string>
                    {
                        "Galactic Update: In a rare cosmic event, an overcrowded sector witnessed a catastrophic planetary collision, resulting in the destruction of one celestial body.",
                        "Astronomical Anomaly: Overpopulation of planets in Sector " + sectorNumber + " led to a gravitational clash, obliterating one planet into cosmic dust.",
                        "Breaking News: Witnesses report a shocking planetary collision in the densely populated Eridani Belt, leaving behind a trail of interstellar debris.",
                        "Recent reports confirm a disastrous planetary collision due to orbital overcrowding, highlighting the fragility of our cosmic neighborhood.",
                        "Space Alert: A catastrophic collision between two over-crowded planets has occurred, sending shockwaves through the sector and reshaping the cosmic landscape."
                    };

                Random random = SectorumApp.Instance.GetRandom();
                string collisionMsg = planetCollisionMessages[random.Next(planetCollisionMessages.Count)];
                SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, collisionMsg);

                navHaz += 10;
                if (navHaz > 100)
                {
                    navHaz = 100;
                }
            }

            // remove mines and fighters from protected sectors
                        
            Random random2 = SectorumApp.Instance.GetRandom();

            if (IsProtectedSpace)
            {
                db.ExecuteStoredProcedure("ClearProtectedSector", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@SectorNumber", sectorNumber },
                });

                // Foreach item in sectorItems, if item is a mine or fighter, send a message to the player that owns it

                List<long> playersReceivingMessages = new List<long>();
                foreach (SectorItem si in sectorItems)
                {
                    if (si.itemKey == "fighters" || si.itemKey == "itemSentryMine")
                    {
                        if (!playersReceivingMessages.Contains(si.owningPlayerID))
                        {
                            playersReceivingMessages.Add(si.owningPlayerID);

                            int index = random2.Next(Constants.PROTECTED_SPACE_CLEARING_MESSAGES.Count);
                            String clearingMessage = String.Format(Constants.PROTECTED_SPACE_CLEARING_MESSAGES[index], sectorNumber);                            
                            SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(galaxyID, si.owningPlayerID, true, clearingMessage, showAtLogin: true);
                        }
                    }
                }
                sectorItems.RemoveAll((si) => si.itemKey == "fighters" || si.itemKey == "itemSentryMine");
            }

            // while adventures are replaced when claimed, we also have a small chance of adding new ones
            if (SectorumApp.Instance.GetRandom().Next(100) < 1)
            {
                if (adventureType == "")
                {
                    List<String> adventures = Constants.ADVENTURE_TYPES.Split(',').ToList();
                }

            }

            RegenerateSeeds(SectorumApp.Instance.GetRandom());

        }

        public void CleanHiddenData(bool cleanNonFriendlyPlanets, bool cleanNonFriendlyPorts, Player activePlayer, bool hasPlanetScanner = false)
        {
            // this function should NOT be called on base server cached data - it should only be called on cloned data that won't be saved to the database
            if (hasPort)
            {
                // this data is ALWAYS hidden from players
                port.fuelPriceVariance = 0;
                port.equipmentPriceVariance = 0;
                port.organicsPriceVariance = 0;               
            }

            if (cleanNonFriendlyPlanets)
            {
                foreach (Planet p in planets)
                {
                    bool planetIsFriendly = p.owningPlayerID == activePlayer.playerID || (p.owningCorporationID > 0 && p.owningCorporationID == activePlayer.corporationID) || (p.sectorNumber == 1 && p.planetName == "TERRA");

                    // this is ALWAYS cleaned
                    p.citadelPassword = p.citadelPassword.Length > 0 ? "*****" : "";

                    if (!planetIsFriendly)
                    {
                        p.CleanHiddenData(activePlayer.CurrentShip.currentPlanetID == p.planetID, hasPlanetScanner);
                    }
                }
            }

            if (cleanNonFriendlyPorts && port != null)
            {
                bool portIsFriendly = port.owningPlayerID == activePlayer.playerID || port.sectorNumber == 1;

                if (!portIsFriendly)
                {
                    port.CleanHiddenData(activePlayer.CurrentShip.currentPortID == port.portID);
                }
            }
        }

        public object Clone()
        {
            Sector sector = (Sector)MemberwiseClone();

            sector.planets = new List<Planet>();
            sector.warps = new List<Warp>();
            sector.sectorItems = new List<SectorItem>();
            sector.port = null;

            foreach (Planet planet in planets)
            {
                sector.planets.Add((Planet)planet.Clone());
            }

            foreach (Warp warp in warps)
            {
                sector.warps.Add((Warp)warp.Clone());
            }

            foreach (SectorItem sectorItem in sectorItems)
            {
                sector.sectorItems.Add((SectorItem)sectorItem.Clone());
            }

            if (port != null)
            {
                sector.port = (Port)port.Clone();
            }

            return sector;
        }

        public void PrepareForSerialization()
        {
            sectorName = StringUtil.StrongEscape(sectorName, false);

            // Batch-resolve corporation logo data for all entities in this sector
            HashSet<long> corpIds = new HashSet<long>();
            foreach (Planet planet in planets)
            {
                if (planet.owningCorporationID > 0)
                    corpIds.Add(planet.owningCorporationID);
            }
            foreach (SectorItem sectorItem in sectorItems)
            {
                if (sectorItem.owningCorporationID > 0)
                    corpIds.Add(sectorItem.owningCorporationID);
            }

            Dictionary<long, Tuple<bool, int>> logoCache = new Dictionary<long, Tuple<bool, int>>();
            foreach (long corpId in corpIds)
            {
                logoCache[corpId] = Corporation.ResolveCorporationLogoData(corpId);
            }

            foreach (Planet planet in planets)
            {
                planet.PrepareForSerialization(logoCache);
            }

            foreach (SectorItem sectorItem in sectorItems)
            {
                sectorItem.PrepareForSerialization(logoCache);
            }

            if (port != null)
            {
                port.PrepareForSerialization();
            }
        }

        public String GetPlanetVisitedSectorDataString(Player player)
        {
            String str = "";

            if (planets != null && planets.Count > 0)
            {
                foreach (Planet p in planets) 
                {
                    if ((p.owningPlayerID > 0 && p.owningPlayerID == player.playerID) || (p.owningCorporationID > 0 && p.owningCorporationID == player.corporationID))
                    {
                        str += p.planetClassKey + "1";
                    }
                    else if ((p.owningPlayerID > 0 && p.owningPlayerID != player.playerID) || (p.owningCorporationID > 0 && p.owningCorporationID != player.corporationID))
                    {
                        str += p.planetClassKey + "2";
                    }
                    else
                    {
                        str += p.planetClassKey + "0";
                    }
                }
            }
            else
            {
                str = "_";
            }

            return str;
        }

        public VisitedSectorData CreateVisitedSectorData(Player player)
        {
            VisitedSectorData vsd = new VisitedSectorData(galaxyID, player.playerID, sectorNumber);
            vsd.sectorCoord = new System.Drawing.Point(col, row);

            if (port != null)
            {
                if ((port.owningPlayerID > 0 && port.owningPlayerID == player.playerID))
                {
                    vsd.portTypeAndDisposition = port.portType.ToString() + "1";
                    vsd.portDisposition = 1;
                }
                else if ((port.owningPlayerID > 0 && port.owningPlayerID != player.playerID))
                {
                    vsd.portTypeAndDisposition = port.portType.ToString() + "2";
                    vsd.portDisposition = 2;
                }
                else
                {
                    vsd.portTypeAndDisposition = port.portType.ToString() + "0";
                    vsd.portDisposition = 0;
                }

                vsd.portType = port.portType;

                vsd.portClassification = port.portClassification.Trim();
            }
            else
            {
                vsd.portTypeAndDisposition = "_";
                vsd.portClassification = "_";

                vsd.portType = 0;
                vsd.portDisposition = 0;
            }


            
            vsd.planets = GetPlanetVisitedSectorDataString(player);

            vsd.territoryID = (homeSector ? 1000 : 0) + territoryID;

            foreach (Warp w in warps)
            {
                vsd.warps.Add(w.sectorNumberTo);

                if (w.warpType == Constants.WARP_TYPE_WORMHOLE)
                {
                    vsd.wormhole = w.sectorNumberTo;
                }
            }

            return vsd;
        }
    }
}
