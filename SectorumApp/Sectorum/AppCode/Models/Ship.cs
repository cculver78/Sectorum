using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Data;
using System.Linq;
using System.Web;
using Newtonsoft.Json;
using System.Configuration;
using Sectorum.Models;
using Microsoft.Ajax.Utilities;

using Sectorum;
using Sectorum.Services;
using Sectorum.Util;

namespace Sectorum.Models
{
    public class Ship : Entity, ICloneable
    {
        /// <summary>Comma-separated list of inventory item keys that are ship-bound and cannot be moved between ships.</summary>
        public static readonly string UNMOVEABLE_ITEM_KEYS = "itemEscapePod,itemTrackerRemoval,itemReregisterShip,itemQuantumTunneler,itemPlanetScanner,itemCloakingDevice,itemSpectrographicScanner,itemGravityScanner,itemReregisterName,itemShipScanner,itemWormDrive,itemNavSentinel";

        public long shipID { get; set; }
        public long galaxyID { get; set; }
        public long owningPlayerID { get; set; }
        public String shipClassKey { get; set; } = "galacticmarauder";
        public int shipMake { get; set; }
        public String shipName { get; set; } = "SHIP";
        public LocationType locationType { get; set; } = LocationType.Core;
        public int? currentSectorNumber { get; set; } = 0;
        public long? currentOuterRimRegionID { get; set; }
        public int? currentOuterRimSectorNumber { get; set; }
        
        public LocationType lastLocationType { get; set; } = LocationType.Core;
        public int? lastSectorNumber { get; set; } = 0;
        public long? lastOuterRimRegionID { get; set; }
        public int? lastOuterRimSectorNumber { get; set; }

        [JsonIgnore]
        public WorldLocation Location => locationType == LocationType.Core
            ? WorldLocation.Core(currentSectorNumber ?? 0)
            : WorldLocation.OuterRim(currentOuterRimRegionID.Value, currentOuterRimSectorNumber.Value);
        public int sectorEntryStatus { get; set; } = 1;
        public String sectorEntryReport { get; set; } = "";
        public String landingReport { get; set; } = "";

        public long currentPortID { get; set; }
        public DateTime dockDate { get; set; } = new DateTime(2000, 1, 1);
        public long failedOfferPortID { get; set; }
        public int failedOfferCount { get; set; }
        public int portCount { get; set; }
        public long currentPlanetID { get; set; }
        public int landingCount { get; set; }
        public int killCount { get; set; }

        public int totalHolds { get; set; }
        public int fighters { get; set; }
        public int shields { get; set; }

        public int fuelHolds { get; set; }
        public int organicsHolds { get; set; }
        public int equipmentHolds { get; set; }
        public int colonistHolds { get; set; }
        public long credits { get; set; }

        public bool trackerAttached { get; set; }
        public long trackerOwningPlayerID { get; set; }
        public long trackerOwningCorporationID { get; set; }

        public bool cloaked { get; set; }
        public double daysCloaked { get; set; }
        public bool freeNameChangeUsed { get; set; }

        public bool piloted { get; set; } = true;
        public String password { get; set; } = "";
        public long towingShipID { get; set; }
        public long beingTowedByShipID { get; set; }
        public bool disabled { get; set; }

        public String originalOwnerName { get; set; } = "";

        public String tradeRouteName { get; set; } = "";
        public String tradeRouteGoodsAllocation { get; set; } = "";
        public String tradeRoutePath { get; set; } = "";
        public String lastRouteResult { get; set; } = "";
        public int lastRouteEarnings { get; set; }
        public bool stealthModeEnabled { get; set; }
        public bool hasAlienTradeGood { get; set; }

        public String colonyRouteName { get; set; } = "";
        public String colonyRoutePath { get; set; } = "";
        public long colonyRoutePlanetID { get; set; }
        public String lastColonyRouteResult { get; set; } = "";
        public int lastColonyRouteColonists { get; set; }

        public int npcRole { get; set; }
        public int npcFaction { get; set; }

        // Faction and Role constants
        public const int ROLE_NONE = 0;
        public const int ROLE_ROAMING_HOSTILE = 1;
        public const int ROLE_HOMEWORLD_DEFENSE = 2;
        public const int ROLE_OBJECTIVE_GUARD = 3;

        public const int FACTION_NONE = 0;
        public const int FACTION_PIRATE = 1;
        public const int FACTION_ALIEN = 2;
        public const int FACTION_POLICE = 3;
        public const int FACTION_KAREN = 4;
        public const int FACTION_SCRAPS = 5;
        public const int FACTION_TOM = 6;
        public const int FACTION_BLORP = 7;

        // these values are loaded only from certain queries and are NOT part of the base table
        // these are values relating to the PLAYER that owns the ship
        public String owningPlayerName { get; set; } = "";
        public long owningCorporationID { get; set; }
        public String owningCorporationName { get; set; } = "";
        public int owningPlayerAlignment { get; set; }
        public long owningPlayerExperience { get; set; }
        public bool owningPlayerIsNpc { get; set; }
        public bool owningPlayerIsAlien { get; set; }

        // Computed at serialization time — not stored in DB
        public bool hasCustomLogo = false;
        public int customLogoRevision = 0;

        public List<Inventory> inventory { get; set; } = new List<Inventory>();

        public int raidCooldownSecondsRemaining { get; set; } = 0;

        [JsonIgnore]
        public bool destroyed = false; // used in some functions to hold ship state
                
        [JsonIgnore]
        public bool inCitadelOnCurrentPlanet = false; // we set this when a user password is validated, and clear it when user takes off / the client also has this info

        [JsonIgnore]
        public ShipClass shipClass = new ShipClass();

        [JsonIgnore]
        public List<int> tradeRoutePathList = new List<int>();

        [JsonIgnore]
        public List<int> tradeRouteGoodsAllocationsList = new List<int>();

        [JsonIgnore]
        public List<int> colonyRoutePathList = new List<int>();

        public Ship() : base()
        {
            active = true;
        }

        /// <summary>
        /// Assigns a disabled hull to the player whose attack or asset disabled it.
        /// NPC classification is retained as historical hull metadata, but the
        /// authoritative owner and access fields become those of the captor.
        /// </summary>
        public void AssignDisabledCaptureTo(Player capturingPlayer)
        {
            if (capturingPlayer == null)
            {
                return;
            }

            owningPlayerID = capturingPlayer.playerID;
            owningPlayerName = capturingPlayer.playerName;
            owningCorporationID = capturingPlayer.corporationID;
            owningCorporationName = capturingPlayer.corporationName;
            owningPlayerAlignment = capturingPlayer.alignment;
            owningPlayerExperience = capturingPlayer.experience;
            owningPlayerIsNpc = capturingPlayer.npc;
            owningPlayerIsAlien = capturingPlayer.isAlien;
            password = "";
            piloted = false;
            active = true;
        }

        /// <summary>
        /// Returns whether this is still the active, piloted hull assigned to an
        /// NPC. Captured and disabled hulls must never be moved or replenished by
        /// NPC turn processing merely because they retain NPC classification.
        /// </summary>
        public bool IsOperationalNpcShipFor(Player npcOwner)
        {
            return npcOwner != null
                && active
                && !disabled
                && piloted
                && owningPlayerID == npcOwner.playerID
                && npcOwner.currentShipID == shipID;
        }

        /// <summary>
        /// Moves a ship through a forced relocation such as an adventure warp or
        /// emergency raid evasion. Forced relocations always leave ports and
        /// planets, so all surface/docking state must be cleared with the sector.
        /// </summary>
        public void RelocateToSector(int destinationSectorNumber)
        {
            if (locationType != LocationType.Core || currentSectorNumber != destinationSectorNumber)
            {
                lastLocationType = locationType;
                lastSectorNumber = currentSectorNumber;
                lastOuterRimRegionID = currentOuterRimRegionID;
                lastOuterRimSectorNumber = currentOuterRimSectorNumber;
            }

            locationType = LocationType.Core;
            currentSectorNumber = destinationSectorNumber;
            currentOuterRimRegionID = null;
            currentOuterRimSectorNumber = null;
            currentPortID = 0;
            currentPlanetID = 0;
            inCitadelOnCurrentPlanet = false;
            dockDate = new DateTime(2000, 1, 1);
            landingReport = "";
            sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
            sectorEntryReport = "";
        }

        [JsonIgnore]
        public int EmptyHolds => totalHolds - fuelHolds - organicsHolds - equipmentHolds - colonistHolds;

        [JsonIgnore]
        public int UsedHolds => fuelHolds + organicsHolds + equipmentHolds + colonistHolds;

        [JsonIgnore]
        public bool HasGravityScanner => ShipHasInventory("itemGravityScanner", false) || ShipHasInventory("itemSpectrographicScanner", false);

        [JsonIgnore]
        public bool HasSpectrographicScanner => ShipHasInventory("itemSpectrographicScanner", false);

        [JsonIgnore]
        public bool HasPlanetScanner => ShipHasInventory("itemPlanetScanner", false);

        [JsonIgnore]
        public bool HasShipScanner => ShipHasInventory("itemShipScanner", false);

        [JsonIgnore]
        public bool HasWormDrive => ShipHasInventory("itemWormDrive", false);

        [JsonIgnore]
        public bool HasQuantumTunneler => ShipHasInventory("itemQuantumTunneler", false);

        [JsonIgnore]
        public int MaxCombatRating => shipClass.maxFighters + shipClass.maxShields;

        [JsonIgnore]
        public bool HasCloakingDevice => ShipHasInventory("itemCloakingDevice", false);

        [JsonIgnore]
        public bool HasEscapePod => ShipHasInventory("itemEscapePod", false);

        [JsonIgnore]
        public int CombatRating => fighters + shields;

        [JsonIgnore]
        public bool IsBeingTowed => beingTowedByShipID > 0;

        [JsonIgnore]
        public bool IsTowingShip => towingShipID > 0;

        [JsonIgnore]
        public int TurnsPerWarpWithTow => getTurnsPerWarpWithTow();

        [JsonIgnore]
        public bool IsPirateShip
        {
            get
            {
                return originalOwnerName.StartsWith("Pirate (") && shipName.StartsWith("The ");
            }
        }
        public bool IsPoliceShip
        {
            get
            {
                return originalOwnerName.StartsWith("Police (") && shipClassKey == "imperialcruiser";
            }
        }

        public static void SaveShip(Ship ship)
        {
            SaveShip(ship, null, null);
        }

        private static void NormalizeLocationColumnsForSave(Ship ship)
        {
            if (ship.locationType == LocationType.Core)
            {
                if (!ship.currentSectorNumber.HasValue) ship.currentSectorNumber = 0;
                ship.currentOuterRimRegionID = null;
                ship.currentOuterRimSectorNumber = null;
            }
            else if (ship.locationType == LocationType.OuterRim)
            {
                ship.currentSectorNumber = null;
            }
            else
            {
                throw new InvalidOperationException("Ship has an invalid current location type.");
            }

            if (ship.lastLocationType == LocationType.Core)
            {
                if (!ship.lastSectorNumber.HasValue) ship.lastSectorNumber = 0;
                ship.lastOuterRimRegionID = null;
                ship.lastOuterRimSectorNumber = null;
            }
            else if (ship.lastLocationType == LocationType.OuterRim)
            {
                ship.lastSectorNumber = null;
            }
            else
            {
                throw new InvalidOperationException("Ship has an invalid previous location type.");
            }
        }

        public static void SaveShip(Ship ship, SqlConnection connection, SqlTransaction transaction)
        {
            NormalizeLocationColumnsForSave(ship);
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@ShipID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = ship.shipID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "GalaxyID", ship.galaxyID },
                { "@OwningPlayerID", ship.owningPlayerID },
                { "@OwningCorporationID", ship.owningCorporationID },
                { "@ShipClassKey", ship.shipClassKey },
                { "@ShipMake", ship.shipMake },
                { "@ShipName", ship.shipName },
                { "@LocationType", ship.locationType.ToString() },
                { "@CurrentSectorNumber", (object)ship.currentSectorNumber ?? DBNull.Value },
                { "@CurrentOuterRimRegionID", (object)ship.currentOuterRimRegionID ?? DBNull.Value },
                { "@CurrentOuterRimSectorNumber", (object)ship.currentOuterRimSectorNumber ?? DBNull.Value },
                { "@LastLocationType", ship.lastLocationType.ToString() },
                { "@LastSectorNumber", (object)ship.lastSectorNumber ?? DBNull.Value },
                { "@LastOuterRimRegionID", (object)ship.lastOuterRimRegionID ?? DBNull.Value },
                { "@LastOuterRimSectorNumber", (object)ship.lastOuterRimSectorNumber ?? DBNull.Value },
                { "@SectorEntryStatus", ship.sectorEntryStatus },
                { "@SectorEntryReport", ship.sectorEntryReport },
                { "@LandingReport", ship.landingReport },
                { "@TotalHolds", ship.totalHolds },
                { "@Fighters", ship.fighters },
                { "@Shields", ship.shields },
                { "@CurrentPortID", ship.currentPortID },
                { "@DockDate", ship.dockDate },
                { "@FailedOfferPortID", ship.failedOfferPortID },
                { "@FailedOfferCount", ship.failedOfferCount },
                { "@PortCount", ship.portCount },
                { "@CurrentPlanetID", ship.currentPlanetID },                
                { "@LandingCount", ship.landingCount },
                { "@KillCount", ship.killCount },
                { "@FuelHolds", ship.fuelHolds },
                { "@OrganicsHolds", ship.organicsHolds },
                { "@EquipmentHolds", ship.equipmentHolds },
                { "@ColonistHolds", ship.colonistHolds },
                { "@Credits", ship.credits },
                { "@TrackerAttached", ship.trackerAttached },
                { "@TrackerOwningPlayerID", ship.trackerOwningPlayerID },
                { "@TrackerOwningCorporationID", ship.trackerOwningCorporationID },
                { "@Cloaked", ship.cloaked },
                { "@DaysCloaked", ship.daysCloaked },
                { "@FreeNameChangeUsed", ship.freeNameChangeUsed },
                { "@Piloted", ship.piloted },
                { "@Password", ship.password },
                { "@TowingShipID", ship.towingShipID },
                { "@BeingTowedByShipID", ship.beingTowedByShipID },
                { "@Disabled", ship.disabled },
                { "@Active", ship.active },
                { "@OriginalOwnerName", ship.originalOwnerName },
                { "@TradeRouteName", ship.tradeRouteName },
                { "@TradeRouteGoodsAllocation", ship.tradeRouteGoodsAllocation },
                { "@TradeRoutePath", ship.tradeRoutePath },
                { "@LastRouteResult", ship.lastRouteResult },
                { "@LastRouteEarnings", ship.lastRouteEarnings },
                { "@StealthModeEnabled", ship.stealthModeEnabled },
                { "@HasAlienTradeGood", ship.hasAlienTradeGood },
                { "@ColonyRouteName", ship.colonyRouteName },
                { "@ColonyRoutePath", ship.colonyRoutePath },
                { "@ColonyRoutePlanetID", ship.colonyRoutePlanetID },
                { "@LastColonyRouteResult", ship.lastColonyRouteResult },
                { "@LastColonyRouteColonists", ship.lastColonyRouteColonists },
                { "@NpcRole", ship.npcRole },
                { "@NpcFaction", ship.npcFaction },
            };

            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };
            DataTable savedLocation = connection == null
                ? db.ExecuteStoredProcedure("SaveShip", parameters, outputParameters)
                : db.ExecuteStoredProcedure(connection, transaction, "SaveShip", parameters, outputParameters);

            if (ship.shipID == 0)
            {
                ship.shipID = (long)sp1.Value;
            }

            // Newer SaveShip deployments normalize planet/port coordinates inside
            // the same transaction. Keep the cached object aligned with the values
            // SQL actually persisted; older procedures return no row and remain
            // backward compatible during a rolling deployment.
            if (savedLocation.Rows.Count > 0)
            {
                DataRow row = savedLocation.Rows[0];
                ship.currentSectorNumber = row["CurrentSectorNumber"] != DBNull.Value ? Convert.ToInt32(row["CurrentSectorNumber"]) : (int?)null;
                ship.currentPlanetID = Convert.ToInt64(row["CurrentPlanetID"]);
                ship.currentPortID = Convert.ToInt64(row["CurrentPortID"]);
            }
        }

        public static Ship LoadShip(DataRow row)
        {
            Ship ship = new Ship();

            ship.shipID = (long)row["ShipID"];
            ship.galaxyID = (long)row["GalaxyID"];
            ship.owningPlayerID = (long)row["OwningPlayerID"];
            ship.shipClassKey = (string)row["ShipClassKey"];
            ship.shipMake = (int)row["ShipMake"];
            ship.shipName = (string)row["ShipName"];
            ship.locationType = row["LocationType"] != DBNull.Value ? (LocationType)Enum.Parse(typeof(LocationType), (string)row["LocationType"]) : LocationType.Core;
            ship.currentSectorNumber = row["CurrentSectorNumber"] != DBNull.Value ? (int)row["CurrentSectorNumber"] : (int?)null;
            ship.currentOuterRimRegionID = row.Table.Columns.Contains("CurrentOuterRimRegionID") && row["CurrentOuterRimRegionID"] != DBNull.Value ? (long)row["CurrentOuterRimRegionID"] : (long?)null;
            ship.currentOuterRimSectorNumber = row.Table.Columns.Contains("CurrentOuterRimSectorNumber") && row["CurrentOuterRimSectorNumber"] != DBNull.Value ? (int)row["CurrentOuterRimSectorNumber"] : (int?)null;
            ship.lastLocationType = row.Table.Columns.Contains("LastLocationType") && row["LastLocationType"] != DBNull.Value ? (LocationType)Enum.Parse(typeof(LocationType), (string)row["LastLocationType"]) : LocationType.Core;
            ship.lastSectorNumber = row["LastSectorNumber"] != DBNull.Value ? (int)row["LastSectorNumber"] : (int?)null;
            ship.lastOuterRimRegionID = row.Table.Columns.Contains("LastOuterRimRegionID") && row["LastOuterRimRegionID"] != DBNull.Value ? (long)row["LastOuterRimRegionID"] : (long?)null;
            ship.lastOuterRimSectorNumber = row.Table.Columns.Contains("LastOuterRimSectorNumber") && row["LastOuterRimSectorNumber"] != DBNull.Value ? (int)row["LastOuterRimSectorNumber"] : (int?)null;
            ship.sectorEntryStatus = (int)row["SectorEntryStatus"];
            ship.sectorEntryReport = row["SectorEntryReport"] != DBNull.Value ? (string)row["SectorEntryReport"] : "";
            ship.landingReport = row["LandingReport"] != DBNull.Value ? (string)row["LandingReport"] : "";
            ship.totalHolds = (int)row["TotalHolds"];
            ship.fighters = (int)row["Fighters"];
            ship.shields = (int)row["Shields"];
            ship.currentPortID = (long)row["CurrentPortID"];
            ship.dockDate = (DateTime)row["DockDate"];
            ship.failedOfferPortID = (long)row["FailedOfferPortID"];
            ship.failedOfferCount = (int)row["FailedOfferCount"];
            ship.portCount = (int)row["PortCount"];
            ship.currentPlanetID = (long)row["CurrentPlanetID"];
            ship.landingCount = (int)row["LandingCount"];
            ship.killCount = (int)row["KillCount"];
            ship.fuelHolds = (int)row["FuelHolds"];
            ship.organicsHolds = (int)row["OrganicsHolds"];
            ship.equipmentHolds = (int)row["EquipmentHolds"];
            ship.colonistHolds = (int)row["ColonistHolds"];
            ship.credits = (long)row["Credits"];
            ship.trackerAttached = (bool)row["TrackerAttached"];
            ship.trackerOwningPlayerID = (long)row["TrackerOwningPlayerID"];
            ship.trackerOwningCorporationID = (long)row["TrackerOwningCorporationID"];
            ship.cloaked = (bool)row["Cloaked"];
            ship.daysCloaked = (double)row["DaysCloaked"];
            ship.freeNameChangeUsed = (bool)row["FreeNameChangeUsed"];
            ship.piloted = (bool)row["Piloted"];
            ship.password = (String)row["Password"];
            ship.towingShipID = (long)row["TowingShipID"];
            ship.beingTowedByShipID = (long)row["BeingTowedByShipID"];
            ship.disabled = (bool)row["Disabled"];
            ship.originalOwnerName = (String)row["OriginalOwnerName"];
            ship.tradeRouteName = (String)row["TradeRouteName"];
            ship.tradeRouteGoodsAllocation = (String)row["TradeRouteGoodsAllocation"];
            ship.tradeRoutePath = (String)row["TradeRoutePath"];
            ship.lastRouteResult = (String)row["LastRouteResult"];
            ship.lastRouteEarnings = (int)row["LastRouteEarnings"];
            ship.stealthModeEnabled = (bool)row["StealthModeEnabled"];
            ship.hasAlienTradeGood = (bool)row["HasAlienTradeGood"];
            ship.colonyRouteName = (String)row["ColonyRouteName"];
            ship.colonyRoutePath = (String)row["ColonyRoutePath"];
            ship.colonyRoutePlanetID = (long)row["ColonyRoutePlanetID"];
            ship.lastColonyRouteResult = (String)row["LastColonyRouteResult"];
            ship.lastColonyRouteColonists = (int)row["LastColonyRouteColonists"];

            if (row.Table.Columns.Contains("NpcRole"))
            {
                ship.npcRole = row["NpcRole"] != DBNull.Value ? (int)row["NpcRole"] : 0;
            }
            if (row.Table.Columns.Contains("NpcFaction"))
            {
                ship.npcFaction = row["NpcFaction"] != DBNull.Value ? (int)row["NpcFaction"] : 0;
            }

            if (row.Table.Columns.Contains("OwningPlayerName"))
            {
                ship.owningPlayerName = row["OwningPlayerName"] != DBNull.Value ? (string)row["OwningPlayerName"] : "";
            }

            if (row.Table.Columns.Contains("OwningCorporationID"))
            {
                ship.owningCorporationID = row["OwningCorporationID"] != DBNull.Value ? (long)row["OwningCorporationID"] : 0;
            }

            if (row.Table.Columns.Contains("OwningCorporationName"))
            {
                ship.owningCorporationName = row["OwningCorporationName"] != DBNull.Value ? (string)row["OwningCorporationName"] : "";
            }

            if (row.Table.Columns.Contains("OwningPlayerAlignment"))
            {
                ship.owningPlayerAlignment = row["OwningPlayerAlignment"] != DBNull.Value ? (int)row["OwningPlayerAlignment"] : 0;
            }

            if (row.Table.Columns.Contains("OwningPlayerExperience"))
            {
                ship.owningPlayerExperience = row["OwningPlayerExperience"] != DBNull.Value ? (long)row["OwningPlayerExperience"] : 0;
            }

            if (row.Table.Columns.Contains("OwningPlayerIsNpc"))
            {
                ship.owningPlayerIsNpc = row["OwningPlayerIsNpc"] != DBNull.Value && (bool)row["OwningPlayerIsNpc"];
            }

            if (row.Table.Columns.Contains("OwningPlayerIsAlien"))
            {
                ship.owningPlayerIsAlien = row["OwningPlayerIsAlien"] != DBNull.Value && (bool)row["OwningPlayerIsAlien"];
            }

            if (ship.tradeRoutePath != "")
            {
                string[] path = ship.tradeRoutePath.Split('_');

                foreach (String str in path)
                {
                    ship.tradeRoutePathList.Add(Convert.ToInt32(str));
                }

                if (ship.tradeRouteGoodsAllocation != "")
                {
                    string[] alloc = ship.tradeRouteGoodsAllocation.Split('_');

                    foreach (String str in alloc)
                    {
                        ship.tradeRouteGoodsAllocationsList.Add(Convert.ToInt32(str));
                    }
                }
            }

            if (ship.colonyRoutePath != "")
            {
                string[] cpath = ship.colonyRoutePath.Split('_');

                foreach (String str in cpath)
                {
                    ship.colonyRoutePathList.Add(Convert.ToInt32(str));
                }
            }

            GalaxyCache gc = SectorumApp.Instance.galaxyManager.GetGalaxyCache(ship.galaxyID);
            if (gc.shipClasses != null && gc.shipClasses.ContainsKey(ship.shipClassKey))
            {
                ship.shipClass = gc.shipClasses[ship.shipClassKey];
            }

            LoadBaseData(ship, row);

            return ship;
        }

        public static void DeleteShip(long galaxyID, long shipID)
        {
            DeleteShip(galaxyID, shipID, null, null);
        }

        public static void DeleteShip(long galaxyID, long shipID, SqlConnection connection, SqlTransaction transaction)
        {
            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "GalaxyID", galaxyID },
                { "ShipID", shipID },
            };
            if (connection == null)
            {
                db.ExecuteStoredProcedure("DeleteShip", parameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "DeleteShip", parameters);
            }
        }

        public Inventory GetInventoryItemByID(long inventoryID)
        {
            foreach (Inventory inv in inventory)
            {
                if (inv.inventoryID == inventoryID)
                {
                    return inv;
                }
            }

            return null;
        }

        public int GetInventoryCount(String itemKey, bool countDamaged)
        {
            int cnt = 0;

            foreach (Inventory inv in inventory)
            {
                if (itemKey.IsNullOrWhiteSpace() || String.Equals(inv.itemKey, itemKey, StringComparison.OrdinalIgnoreCase))
                {
                    if (countDamaged)
                    {
                        cnt += inv.TotalCount;
                    }
                    else
                    {
                        cnt += inv.count;
                    }
                }
            }

            return cnt;
        }

        public bool ShipHasInventory(String itemKey, bool countDamaged)
        {
            return GetInventoryCount(itemKey, countDamaged) > 0;
        }

        public Inventory GetInventory(String itemKey, bool includeDamaged)
        {
            foreach (Inventory inv in inventory)
            {
                if (String.Equals(inv.itemKey, itemKey, StringComparison.OrdinalIgnoreCase))
                {
                    if (inv.TotalCount > 0)
                    {
                        if (includeDamaged)
                        {
                            return inv;
                        }
                        else
                        {
                            if (inv.count > 0)
                            {
                                return inv;
                            }
                        }
                    }
                }
            }

            return null;
        }

        public bool HasAlienOnBoard(String alienClassKey)
        {
            foreach (Inventory inv in inventory)
            {
                if (inv.itemDetails.EndsWith(alienClassKey))
                {
                    return true;
                }
            }

            return false;
        }

        public void RemoveInventory(long inventoryID)
        {
            Inventory inv = GetInventoryItemByID(inventoryID);

            if (inv != null)
            {
                inventory.Remove(inv);
            }
        }

        public bool SpendInventoryByKey(String itemKey, int amount)
        {
            return SpendInventoryByKey(itemKey, amount, null, null);
        }

        public bool SpendInventoryByKey(String itemKey, int amount, SqlConnection connection, SqlTransaction transaction)
        {
            if (amount <= 0 || GetInventoryCount(itemKey, false) < amount)
            {
                return false;
            }

            int remaining = amount;
            List<Inventory> matchingInventory = inventory
                .Where(inv => String.Equals(inv.itemKey, itemKey, StringComparison.OrdinalIgnoreCase) && inv.count > 0)
                .ToList();

            foreach (Inventory inv in matchingInventory)
            {
                int spendAmount = Math.Min(inv.count, remaining);
                inv.count -= spendAmount;
                remaining -= spendAmount;

                if (inv.TotalCount == 0)
                {
                    Inventory.DeleteInventory(inv.inventoryID, connection, transaction);
                    RemoveInventory(inv.inventoryID);
                }
                else
                {
                    Inventory.SaveInventory(inv, connection, transaction);
                }

                if (remaining == 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static void MoveInventoryBetweenShips(Ship oldShip, Ship newShip)
        {
            ShipClass newClass = newShip.shipClass;                  

            if (oldShip.totalHolds > newClass.maxHolds)
            {
                newShip.totalHolds = newClass.maxHolds;
                oldShip.totalHolds -= newShip.totalHolds;
            }
            else if (oldShip.totalHolds < newClass.minHolds)
            {
                newShip.totalHolds = newClass.minHolds;
                oldShip.totalHolds = 0;
            }
            else
            {
                newShip.totalHolds = oldShip.totalHolds;
                oldShip.totalHolds = 0;
            }            

            if (oldShip.fighters > newClass.maxFighters)
            {
                newShip.fighters = newClass.maxFighters;
                oldShip.fighters -= newShip.fighters;
            }
            else
            {
                newShip.fighters = oldShip.fighters;
                oldShip.fighters = 0;
            }

            if (oldShip.shields > newClass.maxShields)
            {
                newShip.shields = newClass.maxShields;
                oldShip.shields -= newShip.shields;
            }
            else
            {
                newShip.shields = oldShip.shields;
                oldShip.shields = 0;
            }

            if (newShip.totalHolds < oldShip.UsedHolds)
            {
                // we don't have enough room on the new ship. in the future,
                // we will have a way for the player to decide what gets moved
                // over, but for now, we just do it proportionately
                double pct = (newShip.totalHolds * 1.0) / (oldShip.UsedHolds * 1.0);

                newShip.fuelHolds = Convert.ToInt32(Math.Floor(oldShip.fuelHolds * pct));
                newShip.organicsHolds = Convert.ToInt32(Math.Floor(oldShip.organicsHolds * pct));
                newShip.equipmentHolds = Convert.ToInt32(Math.Floor(oldShip.equipmentHolds * pct));
                newShip.colonistHolds = Convert.ToInt32(Math.Floor(oldShip.colonistHolds * pct));
            }
            else
            {
                newShip.fuelHolds = oldShip.fuelHolds;
                newShip.organicsHolds = oldShip.organicsHolds;
                newShip.equipmentHolds = oldShip.equipmentHolds;
                newShip.colonistHolds = oldShip.colonistHolds;
            }

            oldShip.fuelHolds -= newShip.fuelHolds;
            oldShip.organicsHolds -= newShip.organicsHolds;
            oldShip.equipmentHolds -= newShip.equipmentHolds;
            oldShip.colonistHolds -= newShip.colonistHolds;

            newShip.credits = oldShip.credits;
            oldShip.credits = 0;

            List<Inventory> oldShipInvCopy = new List<Inventory>();
            oldShipInvCopy.AddRange(oldShip.inventory);

            foreach (Inventory inv in oldShipInvCopy)
            {
                if (!UNMOVEABLE_ITEM_KEYS.Contains(inv.itemKey)) 
                {
                    oldShip.RemoveInventory(inv.inventoryID);
                    inv.shipID = newShip.shipID;
                    newShip.inventory.Add(inv);
                    Inventory.SaveInventory(inv);
                }
            }
        }

        /// <summary>
        /// Transfers cargo (fuel/organics/equipment/colonists), credits, and moveable inventory items
        /// from the old ship to a newly purchased ship. Does NOT transfer holds, fighters, or shields —
        /// those are accounted for in the new ship's base cost and/or the trade-in refund.
        /// The new ship should already have its totalHolds set (e.g. to classToBuy.minHolds) before calling this.
        /// </summary>
        public static void MoveCargoAndInventoryToNewPurchasedShip(Ship oldShip, Ship newShip)
        {
            MoveCargoAndInventoryToNewPurchasedShip(oldShip, newShip, null, null);
        }

        public static void MoveCargoAndInventoryToNewPurchasedShip(Ship oldShip, Ship newShip, SqlConnection connection, SqlTransaction transaction)
        {
            // Transfer cargo goods up to available hold space; discard the rest
            if (newShip.totalHolds < oldShip.UsedHolds)
            {
                // Not enough room — transfer proportionately, excess is discarded
                double pct = (newShip.totalHolds * 1.0) / (oldShip.UsedHolds * 1.0);

                newShip.fuelHolds = Convert.ToInt32(Math.Floor(oldShip.fuelHolds * pct));
                newShip.organicsHolds = Convert.ToInt32(Math.Floor(oldShip.organicsHolds * pct));
                newShip.equipmentHolds = Convert.ToInt32(Math.Floor(oldShip.equipmentHolds * pct));
                newShip.colonistHolds = Convert.ToInt32(Math.Floor(oldShip.colonistHolds * pct));
            }
            else
            {
                newShip.fuelHolds = oldShip.fuelHolds;
                newShip.organicsHolds = oldShip.organicsHolds;
                newShip.equipmentHolds = oldShip.equipmentHolds;
                newShip.colonistHolds = oldShip.colonistHolds;
            }

            oldShip.fuelHolds -= newShip.fuelHolds;
            oldShip.organicsHolds -= newShip.organicsHolds;
            oldShip.equipmentHolds -= newShip.equipmentHolds;
            oldShip.colonistHolds -= newShip.colonistHolds;

            // Transfer credits
            newShip.credits = oldShip.credits;
            oldShip.credits = 0;

            // Transfer moveable inventory items (same rules as MoveInventoryBetweenShips)
            List<Inventory> oldShipInvCopy = new List<Inventory>();
            oldShipInvCopy.AddRange(oldShip.inventory);

            foreach (Inventory inv in oldShipInvCopy)
            {
                if (!UNMOVEABLE_ITEM_KEYS.Contains(inv.itemKey))
                {
                    oldShip.RemoveInventory(inv.inventoryID);
                    inv.shipID = newShip.shipID;
                    newShip.inventory.Add(inv);
                    Inventory.SaveInventory(inv, connection, transaction);
                }
            }
        }

        public object Clone()
        {
            Ship ship = (Ship)MemberwiseClone();

            ship.inventory = new List<Inventory>();

            if (inventory != null)
            {
                foreach (Inventory inv in inventory)
                {
                    if (inv != null)
                    {
                        ship.inventory.Add((Inventory)inv.Clone());
                    }
                }
            }

            ship.shipClass = shipClass != null ? (ShipClass)shipClass.Clone() : new ShipClass();

            return ship;
        }

        public void CleanHiddenData(bool scanShipMode = false)
        {
            // this function should only be run on CLONED / NON-CACHED DATA
            lastSectorNumber = 0;
            sectorEntryStatus = 1;
            sectorEntryReport = "";
            landingReport = "";
            failedOfferPortID = 0;
            failedOfferCount = 0;
            portCount = 0;
            landingCount = 0;
            killCount = 0;
            password = password.Length > 0 ? "LOCKED" : "";
            trackerAttached = false;
            trackerOwningPlayerID = 0;
            trackerOwningCorporationID = 0;

            tradeRouteName = "";
            tradeRouteGoodsAllocation = "";
            tradeRoutePath = "";
            lastRouteResult = "";
            lastRouteEarnings = 0;

            colonyRouteName = "";
            colonyRoutePath = "";
            colonyRoutePlanetID = 0;
            lastColonyRouteResult = "";
            lastColonyRouteColonists = 0;

            if (!scanShipMode)
            {
                // ship scans can reveal this info
                totalHolds = 0;
                fighters = 0;
                shields = 0;

                fuelHolds = 0;
                organicsHolds = 0;
                equipmentHolds = 0;
                colonistHolds = 0;

                credits = 0;

                // the idea here is that we need to know if these two items are present for fairness (so the client knows that they are going to be stolen from and we can show a warning)
                inventory.RemoveAll((inv) => inv.itemKey != "artifactGravitySphere" && inv.itemKey != "artifactQuantumKey");
            }           
        }

        public void EnsureValidShipClass()
        {
            if (shipClass == null || !shipClass.IsValid)
            {
                GalaxyCache gc = SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID);
                if (gc?.shipClasses != null && gc.shipClasses.TryGetValue(shipClassKey, out ShipClass sc))
                    shipClass = sc;
            }
        }

        public Ship GetShipById(long shipID)
        {
            // First check player's ships
            Player player = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
            
            if (player != null && player.ships != null)
            {
                foreach (Ship ship in player.ships.Values)
                {
                    if (ship.shipID == shipID)
                    {
                        return ship;
                    }
                }
            }

            // If not found in player ships, check sector ships
            Sector sector = SectorumApp.Instance.galaxyManager.sectorOps.GetSector(galaxyID, currentSectorNumber ?? 0);
            if (sector != null)
            {
                List<Ship> currentSectorShips = sector.GetShipsInSector(true, true, true, true, true);
                
                foreach (Ship ship in currentSectorShips)
                {
                    if (ship.shipID == shipID)
                    {
                        return ship;
                    }
                }
            }

            return null;
        }

        public int getTurnsPerWarpWithTow()
        {
            int reduction = (ShipHasInventory("crewChiefEngineer", false) ? -1 : 0) + (ShipHasInventory("artifactNebularPrism", false) ? -1 : 0);

            if (towingShipID > 0)
            {
                Ship towedShip = GetShipById(towingShipID);

                EnsureValidShipClass();
                
                if (towedShip != null)
                {
                    towedShip.EnsureValidShipClass();
                    return shipClass.turnsPerWarp + towedShip.shipClass.turnsPerWarp + reduction;
                }
                else
                {
                    return shipClass.turnsPerWarp + reduction;
                }
            }
            else
            {
                return shipClass.turnsPerWarp + reduction;
            }
        }

        /// <summary>
        /// Applies damage to shields and returns the amount of shields lost and remaining damage.
        /// </summary>
        private (int shieldsLost, int remainingDamage) ApplyDamageToShields(int damageToAssign, double shieldOdds)
        {
            if (damageToAssign <= 0)
            {
                return (0, damageToAssign);
            }

            int shieldsToLose = Convert.ToInt32(Math.Ceiling(damageToAssign / shieldOdds));
            int shieldsLost = Math.Min(shieldsToLose, shields);

            shields -= shieldsLost;
            int remainingDamage = damageToAssign - Convert.ToInt32(shieldsLost * shieldOdds);

            return (shieldsLost, remainingDamage);
        }

        /// <summary>
        /// Applies damage to fighters and returns the amount of fighters lost and remaining damage.
        /// </summary>
        private (int fightersLost, int remainingDamage) ApplyDamageToFighters(int damageToAssign, double fighterOdds)
        {
            if (damageToAssign <= 0)
            {
                return (0, damageToAssign);
            }

            int fightersToLose = Convert.ToInt32(Math.Ceiling(damageToAssign / fighterOdds));
            int fightersLost = Math.Min(fightersToLose, fighters);

            fighters -= fightersLost;
            int remainingDamage = damageToAssign - Convert.ToInt32(fightersLost * fighterOdds);

            return (fightersLost, remainingDamage);
        }

        public DamageAssignmentResult AssignDamage(int damageToAssign, int disableThresholdPct, double shieldOdds = 0, double fighterOdds = 0, bool assignToShieldsFirst = true, bool skipShields = false, bool skipFighters = false)
        {
            double tacticalOfficerBonus = ShipHasInventory("crewTacticalOfficer", false) ? .5 : 0;

            if (shieldOdds == 0)
            {
                shieldOdds = shipClass.offensiveOdds + tacticalOfficerBonus;
            }

            if (fighterOdds == 0)
            {
                fighterOdds = shipClass.offensiveOdds + tacticalOfficerBonus;
            }

            int shieldsLost = 0;
            int fightersLost = 0;

            if (!skipShields && assignToShieldsFirst)
            {
                (shieldsLost, damageToAssign) = ApplyDamageToShields(damageToAssign, shieldOdds);
            }

            if (!skipFighters)
            {
                (fightersLost, damageToAssign) = ApplyDamageToFighters(damageToAssign, fighterOdds);
            }

            if (!skipShields && !assignToShieldsFirst)
            {
                (shieldsLost, damageToAssign) = ApplyDamageToShields(damageToAssign, shieldOdds);
            }

            if (damageToAssign < 0)
            {
                damageToAssign = 0;
            }

            int shipTotalStrength = shipClass.maxFighters + shipClass.maxShields;
            double disableThresholdPctDouble = disableThresholdPct / 100.0;
            double strengthThreshold = shipTotalStrength * disableThresholdPctDouble;

            if (damageToAssign > 0)
            {
                if (damageToAssign > strengthThreshold)
                {
                    destroyed = true;
                }
                else
                {
                    disabled = true;
                }
            }

            return new DamageAssignmentResult(shieldsLost, fightersLost, damageToAssign, destroyed, disabled);
        }

        public void RunTradeRoute(Player player)
        {
            SectorumApp app = SectorumApp.Instance;
            GalaxyManager gm = app.galaxyManager;
            GalaxyCache gc = gm.GetGalaxyCache(galaxyID);

            int tpw = gc.shipClasses[shipClassKey].turnsPerWarp;

            if (ShipHasInventory("crewChiefEngineer", false))
            {
                tpw -= 1;
            }

            int turnsNeeded = ((tradeRoutePathList.Count * 2) - 2) * tpw;
            long totalEarnings = 0;

            if (turnsNeeded <= player.turnsLeft)
            {
                bool routeIsClear = true;

                foreach (int sn in tradeRoutePathList)
                {
                    Sector sector = gm.sectorOps.GetSector(galaxyID, sn);

                    if (sector.IsThereEnemyPresenceForPlayer(owningPlayerID, owningCorporationID, true, true) && !ShipHasInventory("crewCaptain", false))
                    {
                        routeIsClear = false;
                        break;
                    }
                }

                if (routeIsClear)
                {
                    List<Sector> routeSectors = new List<Sector>();
                    
                    foreach (int sn in tradeRoutePathList)
                    {
                        routeSectors.Add(gm.sectorOps.GetSector(galaxyID, sn));
                    }

                    for (int goodsType = 1; goodsType <= 3; goodsType++)
                    {
                        int holdsForThisGood = Convert.ToInt32((totalHolds * 1.0) * ((tradeRouteGoodsAllocationsList[goodsType - 1] * 1.0) / 100.0));

                        int largestSellPrice = -1;

                        for (int idx = 0; idx < routeSectors.Count; idx++)
                        {
                            Sector sector = routeSectors[idx];
                            
                            if (sector.port != null)
                            {
                                int portMode = sector.port.GetPortGoodsMarketType(goodsType);
                                int portPrice = sector.port.GetPortGoodsPrice(goodsType);

                                if (portMode == Constants.MARKET_TYPE_BUY_FROM_PLAYER && portPrice > largestSellPrice)
                                {
                                    largestSellPrice = portPrice;
                                }
                            }
                        }

                        int profitPotential = 0;

                        for (int idx = 0; idx < routeSectors.Count; idx++)
                        {
                            Sector sector = routeSectors[idx];

                            if (sector.port != null)
                            {
                                int portMode = sector.port.GetPortGoodsMarketType(goodsType);
                                int portPrice = sector.port.GetPortGoodsPrice(goodsType);

                                if (portMode == Constants.MARKET_TYPE_SELL_TO_PLAYER && portPrice < largestSellPrice)
                                {
                                    profitPotential += (largestSellPrice - portPrice);
                                }
                            }
                        }

                        profitPotential *= holdsForThisGood;

                        totalEarnings += profitPotential;
                    }

                    player.turnsLeft -= turnsNeeded;

                    lastRouteResult = "ROUTE COMPLETED";
                }
                else
                {
                    lastRouteResult = "ROUTE NOT CLEAR";
                }
            }
            else
            {
                lastRouteResult = "NOT ENOUGH TURNS";                
            }

            if (ShipHasInventory("crewImporterExporter", false))
            {
                totalEarnings += Convert.ToInt64(Math.Floor(totalEarnings * .3));
            }

            long fee = totalEarnings > 0 ? Convert.ToInt32(totalEarnings * gc.galaxy.GetDoubleProperty("tradeRouteCommissionPct")) : 0;

            if (fee < gc.galaxy.GetIntProperty("tradeRouteMinCommission"))
            {
                fee = gc.galaxy.GetIntProperty("tradeRouteMinCommission");
            }

            credits += totalEarnings;

            fee = credits >= fee ? fee : credits;            
            fee = Convert.ToInt32(-1 * fee);

            credits -= fee;

            lastRouteEarnings = Convert.ToInt32(totalEarnings - fee);
        }

        public bool IsAlienPilotedShip()
        {
            if (owningPlayerName.StartsWith("Alien (") && owningPlayerName.EndsWith(")"))
            {
                String classKey = owningPlayerName.Substring(7, owningPlayerName.Length - 8).ToLower(); // Remove "Alien (" prefix and ")" suffix

                if (SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID).alienClasses.ContainsKey(classKey))
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }

            return false;
        }
        
        public AlienClass GetAlienClassForShip()
        {
            if (owningPlayerName.StartsWith("Alien (") && owningPlayerName.EndsWith(")"))
            {
                String classKey = owningPlayerName.Substring(7, owningPlayerName.Length - 8).ToLower(); // Remove "Alien (" prefix and ")" suffix

                if (SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID).alienClasses.ContainsKey(classKey))
                {
                    return SectorumApp.Instance.galaxyManager.GetGalaxyCache(galaxyID).alienClasses[classKey];
                }
                else
                {
                    return null;
                }
            }

            return null;
        }

        public double GetRaidOdds(Ship enemyShip, String raidType)
        {
            Galaxy galaxy = SectorumApp.Instance.galaxyManager.galaxyOps.GetGalaxy(galaxyID);

            double raiderOdds = galaxy.GetDoubleProperty("shipRaidFactor") / 100.0;
            double raidDefenderOdds = raiderOdds;

            enemyShip.shipClass.turnsPerWarp = 4;

            if (shipClass.turnsPerWarp < enemyShip.shipClass.turnsPerWarp)
            {
                raiderOdds *= (enemyShip.shipClass.turnsPerWarp * 1.0) / (shipClass.turnsPerWarp * 1.0);
            }
            else if (shipClass.turnsPerWarp > enemyShip.shipClass.turnsPerWarp)
            {
                raiderOdds *= (shipClass.turnsPerWarp * 1.0) / (enemyShip.shipClass.turnsPerWarp * 1.0);
            }

            raiderOdds = raiderOdds / (raiderOdds + raidDefenderOdds);

            double remainingOdds = 1.0 - raiderOdds;

            if (raidType == "light")
            {
                raiderOdds += (remainingOdds / 3);
            }
            else if (raidType == "petty")
            {
                raiderOdds += (remainingOdds / 3);
                raiderOdds += (remainingOdds / 3);
            }

            return raiderOdds;
        }

        public void PrepareForSerialization()
        {
            shipName = StringUtil.StrongEscape(shipName, false);
            sectorEntryReport = StringUtil.StrongEscape(sectorEntryReport, false);
            landingReport = StringUtil.StrongEscape(landingReport, false);

            originalOwnerName = StringUtil.StrongEscape(originalOwnerName, false);
            tradeRouteName = StringUtil.StrongEscape(tradeRouteName, false);
            colonyRouteName = StringUtil.StrongEscape(colonyRouteName, false);
            owningPlayerName = StringUtil.StrongEscape(owningPlayerName, false);
            owningCorporationName = StringUtil.StrongEscape(owningCorporationName, false);

            if (owningCorporationID > 0)
            {
                var result = Corporation.ResolveCorporationLogoData(owningCorporationID);
                hasCustomLogo = result.Item1;
                customLogoRevision = result.Item2;
            }
        }

        public void RunColonyRoute(Player player)
        {
            SectorumApp app = SectorumApp.Instance;
            GalaxyManager gm = app.galaxyManager;
            GalaxyCache gc = gm.GetGalaxyCache(galaxyID);

            int tpw = gc.shipClasses[shipClassKey].turnsPerWarp;

            if (ShipHasInventory("crewChiefEngineer", false))
            {
                tpw -= 1;
            }

            int turnsNeeded = ((colonyRoutePathList.Count * 2) - 2) * tpw;
            int colonistsDelivered = 0;

            if (turnsNeeded <= player.turnsLeft)
            {
                bool routeIsClear = true;

                foreach (int sn in colonyRoutePathList)
                {
                    Sector sector = gm.sectorOps.GetSector(galaxyID, sn);

                    if (sector.IsThereEnemyPresenceForPlayer(owningPlayerID, owningCorporationID, true, true) && !ShipHasInventory("crewCaptain", false))
                    {
                        routeIsClear = false;
                        break;
                    }
                }

                if (routeIsClear)
                {
                    // Find the target planet
                    int destSectorNumber = colonyRoutePathList.Last();
                    Sector destSector = gm.sectorOps.GetSector(galaxyID, destSectorNumber);
                    Planet destPlanet = destSector.GetPlanet(colonyRoutePlanetID);

                    if (destPlanet != null && (destPlanet.owningPlayerID == owningPlayerID || (destPlanet.owningCorporationID > 0 && destPlanet.owningCorporationID == owningCorporationID)))
                    {
                        // Get Terra planet to source colonists
                        Sector terraSector = gm.sectorOps.GetSector(galaxyID, 1);
                        Planet terra = null;
                        foreach (Planet p in terraSector.planets)
                        {
                            if (p.planetName == "TERRA")
                            {
                                terra = p;
                                break;
                            }
                        }

                        if (terra != null)
                        {
                            // Fill empty holds with colonists from Terra (free recruitment)
                            int emptyHolds = totalHolds - fuelHolds - organicsHolds - equipmentHolds - colonistHolds;
                            int colonistsAvailable = terra.unassignedColonists;
                            int colonistsToTake = Math.Min(emptyHolds, colonistsAvailable);

                            if (colonistsToTake > 0)
                            {
                                // Take colonists from Terra
                                terra.unassignedColonists -= colonistsToTake;
                                Planet.SavePlanet(terra);

                                // Deposit colonists on target planet
                                destPlanet.unassignedColonists += colonistsToTake;
                                Planet.SavePlanet(destPlanet);

                                colonistsDelivered = colonistsToTake;
                            }

                            player.turnsLeft -= turnsNeeded;
                            lastColonyRouteResult = "ROUTE COMPLETED";
                        }
                        else
                        {
                            lastColonyRouteResult = "TERRA NOT FOUND";
                        }
                    }
                    else
                    {
                        lastColonyRouteResult = "PLANET NOT OWNED";
                    }
                }
                else
                {
                    lastColonyRouteResult = "ROUTE NOT CLEAR";
                }
            }
            else
            {
                lastColonyRouteResult = "NOT ENOUGH TURNS";
            }

            lastColonyRouteColonists = colonistsDelivered;
        }

        public long SimulateTradeRoute(Player player, Galaxy galaxy)
        {
            int tpw = shipClass.turnsPerWarp;
            if (ShipHasInventory("crewChiefEngineer", false))
            {
                tpw -= 1;
            }

            int turnsNeeded = ((tradeRoutePathList.Count * 2) - 2) * tpw;
            long totalEarnings = 0;

            if (turnsNeeded <= player.turnsLeft || turnsNeeded <= galaxy.GetIntProperty("maxTurnBank"))
            {
                bool routeIsClear = true;

                foreach (int sn in tradeRoutePathList)
                {
                    Sector sector = SectorumApp.Instance.galaxyManager.sectorOps.GetSector(galaxyID, sn);
                    if (sector != null && sector.IsThereEnemyPresenceForPlayer(owningPlayerID, owningCorporationID, true, true) && !ShipHasInventory("crewCaptain", false))
                    {
                        routeIsClear = false;
                        break;
                    }
                }

                if (routeIsClear)
                {
                    List<Sector> routeSectors = new List<Sector>();
                    foreach (int sn in tradeRoutePathList)
                    {
                        Sector s = SectorumApp.Instance.galaxyManager.sectorOps.GetSector(galaxyID, sn);
                        if (s != null)
                        {
                            routeSectors.Add(s);
                        }
                    }

                    for (int goodsType = 1; goodsType <= 3; goodsType++)
                    {
                        int tradeRouteAlloc = 0;
                        if (tradeRouteGoodsAllocationsList.Count >= goodsType)
                        {
                            tradeRouteAlloc = tradeRouteGoodsAllocationsList[goodsType - 1];
                        }

                        int holdsForThisGood = Convert.ToInt32((totalHolds * 1.0) * ((tradeRouteAlloc * 1.0) / 100.0));
                        int largestSellPrice = -1;

                        for (int idx = 0; idx < routeSectors.Count; idx++)
                        {
                            Sector sector = routeSectors[idx];
                            if (sector.port != null)
                            {
                                int portMode = sector.port.GetPortGoodsMarketType(goodsType);
                                int portPrice = sector.port.GetPortGoodsPrice(goodsType);

                                if (portMode == Constants.MARKET_TYPE_BUY_FROM_PLAYER && portPrice > largestSellPrice)
                                {
                                    largestSellPrice = portPrice;
                                }
                            }
                        }

                        int profitPotential = 0;

                        for (int idx = 0; idx < routeSectors.Count; idx++)
                        {
                            Sector sector = routeSectors[idx];
                            if (sector.port != null)
                            {
                                int portMode = sector.port.GetPortGoodsMarketType(goodsType);
                                int portPrice = sector.port.GetPortGoodsPrice(goodsType);

                                if (portMode == Constants.MARKET_TYPE_SELL_TO_PLAYER && portPrice < largestSellPrice)
                                {
                                    profitPotential += (largestSellPrice - portPrice);
                                }
                            }
                        }

                        profitPotential *= holdsForThisGood;
                        totalEarnings += profitPotential;
                    }
                }
            }

            if (ShipHasInventory("crewImporterExporter", false))
            {
                totalEarnings += Convert.ToInt64(Math.Floor(totalEarnings * .3));
            }

            long fee = totalEarnings > 0 ? Convert.ToInt32(totalEarnings * galaxy.GetDoubleProperty("tradeRouteCommissionPct")) : 0;
            if (fee < galaxy.GetIntProperty("tradeRouteMinCommission"))
            {
                fee = galaxy.GetIntProperty("tradeRouteMinCommission");
            }

            long netEarnings = totalEarnings - fee;
            return netEarnings > 0 ? netEarnings : 0;
        }

        public int SimulateColonyRoute(Player player, Galaxy galaxy)
        {
            int emptyHolds = totalHolds - fuelHolds - organicsHolds - equipmentHolds - colonistHolds;
            if (emptyHolds <= 0)
            {
                return 0;
            }

            Sector terraSector = SectorumApp.Instance.galaxyManager.sectorOps.GetSector(galaxyID, 1);
            if (terraSector == null)
            {
                return 0;
            }

            Planet terra = null;
            foreach (Planet p in terraSector.planets)
            {
                if (p.planetName == "TERRA")
                {
                    terra = p;
                    break;
                }
            }

            if (terra != null)
            {
                int colonistsAvailable = terra.unassignedColonists;
                return Math.Min(emptyHolds, colonistsAvailable);
            }

            return 0;
        }
    }
}
