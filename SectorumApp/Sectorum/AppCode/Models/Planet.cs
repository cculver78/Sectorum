using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using System.Web;
using Sectorum.Services;
using Sectorum.Util;
using static System.Net.Mime.MediaTypeNames;

namespace Sectorum.Models
{
    public class Planet : Entity, ICloneable
    {
        public long planetID { get; set; }
        public long galaxyID { get; set; }
        public int sectorNumber { get; set; }
        public string planetName { get; set; } = "";
        public string planetClassKey { get; set; } = "";
        public long owningPlayerID { get; set; }
        public long lastOfficialOwningPlayerID { get; set; }
        public long owningCorporationID { get; set; }

        public int colonistsOnFuel { get; set; }
        public int colonistsOnOrganics { get; set; }
        public int colonistsOnEquipment { get; set; }
        public int unassignedColonists { get; set; }

        public int fuel { get; set; }
        public int organics { get; set; }
        public int equipment { get; set; }
        public int fighters { get; set; }

        public int citadelLevel { get; set; }
        public String citadelPassword { get; set; } = "";
        public int planetaryShields { get; set; }
        public long treasury { get; set; }
        public bool citadelUpgrading { get; set; }
        public double citadelUpgradeDaysRemaining { get; set; }

        public int fuelTradePct { get; set; }
        public int organicsTradePct { get; set; }
        public int equipmentTradePct { get; set; }
        public int fuelBuyWeight { get; set; }
        public int organicsBuyWeight { get; set; }
        public int equipmentBuyWeight { get; set; }
        public bool importAllocationIsPercentage { get; set; }
        public bool tradeAgreementActive { get; set; }
        public bool tradeAgreementLastRun { get; set; }

        [JsonIgnore]
        internal int deferredFuelProduction;
        [JsonIgnore]
        internal int deferredOrganicsProduction;
        [JsonIgnore]
        internal int deferredEquipmentProduction;

        public int combatComputerPct { get; set; } // % of planet fighters launched as sector interceptors on hostile warp-in; remainder defend landing
        public int ionCannonSectorPct { get; set; } = 100;
        public int ionCannonGroundPct { get; set; } = 100;
        public bool tractorBeamEnabled { get; set; }
        public bool fighterProductionEnabled { get; set; } = true;

        public DateTime redMatterDeviceExplodes { get; set; } = new DateTime(2000, 1, 1);
        public long redMatterDeviceDeployedBy { get; set; }

        public bool isHomeworld { get; set; }
        public String alienClassKey { get; set; } = "";
        public bool medicalBonus { get; set; }
        public bool medicalBonusSuspended { get; set; }
        public bool productionBonus { get; set; }
        public bool npc { get; set; } // npc planets are story planets; or for events; they may not be attacked or claimed
        public bool citadelRushedToday { get; set; }

        public List<Inventory> inventory { get; set; } = new List<Inventory>();

        // NOTE: THESE ARE JOIN VALUES THAT ARE BROUGHT IN ON THE PLANET QUERY - THEY DON'T GET "SAVED" TO THE PLANET TABLE
        public String owningPlayerName { get; set; } = "";
        public String owningCorporationName { get; set; } = "";

        // Computed at serialization time — not stored in DB
        public bool hasCustomLogo = false;
        public int customLogoRevision = 0;

        // EXTRA VARIABLES THAT MAY OR MAY NOT BE INCLUDED IN A QUERY, OR MAY BE ADDED IN MANUALLY AFTER THE FACT
        public int numberOfShipsOnPlanet { get; set; }        

        // Response-only flag set when orbital telemetry was intentionally masked.
        // This is not persisted with the planet record.
        public bool planetStatsHidden { get; set; }

        [JsonIgnore]
        public PlanetClass planetClass = new PlanetClass();

        public Planet() : base()
        {
        }

        [JsonIgnore]
        public int TotalColonists => colonistsOnFuel + colonistsOnOrganics + colonistsOnEquipment + unassignedColonists;

        [JsonIgnore]
        public bool MedicalPopulationControlActive => medicalBonus && !medicalBonusSuspended;

        public bool IsPlanetSafeForPlayer(Player player)
        {
            if (owningPlayerID == 0 && owningCorporationID == 0)
            {
                return true;
            }

            if (owningPlayerID != 0 && player.playerID == owningPlayerID)
            {
                return true;
            }

            if (owningCorporationID != 0 && player.corporationID == owningCorporationID)
            {
                return true;
            }

            return false;
        }

        internal bool IsOwnedBy(Player player)
        {
            if (player == null)
            {
                return false;
            }

            return (owningPlayerID > 0 && owningPlayerID == player.playerID)
                || (owningCorporationID > 0 && owningCorporationID == player.corporationID);
        }

        internal bool ActivateCrewBonuses(Player player, Ship ship)
        {
            if (ship == null || !IsOwnedBy(player))
            {
                return false;
            }

            bool bonusesChanged = false;

            if (!productionBonus && ship.ShipHasInventory("crewOperationsExpert", false))
            {
                productionBonus = true;
                bonusesChanged = true;
            }

            if (!medicalBonus && ship.ShipHasInventory("crewMedicalOfficer", false))
            {
                medicalBonus = true;
                bonusesChanged = true;
            }

            return bonusesChanged;
        }

        public static Planet LoadPlanet(DataRow row)
        {
            Planet planet = new Planet();

            planet.planetID = (long)row["PlanetID"];
            planet.galaxyID = (long)row["GalaxyID"];
            planet.sectorNumber = (int)row["SectorNumber"];
            planet.planetName = (string)row["PlanetName"];
            planet.planetClassKey = (string)row["PlanetClassKey"];
            planet.owningPlayerID = (long)row["OwningPlayerID"];
            planet.lastOfficialOwningPlayerID = (long)row["LastOfficialOwningPlayerID"];
            planet.owningCorporationID = (long)row["OwningCorporationID"];
            planet.colonistsOnFuel = (int)row["ColonistsOnFuel"];
            planet.colonistsOnOrganics = (int)row["ColonistsOnOrganics"];
            planet.colonistsOnEquipment = (int)row["ColonistsOnEquipment"];
            planet.unassignedColonists = (int)row["UnassignedColonists"];
            planet.fuel = (int)row["Fuel"];
            planet.organics = (int)row["Organics"];
            planet.equipment = (int)row["Equipment"];
            planet.fighters = (int)row["Fighters"];
            planet.citadelLevel = (int)row["CitadelLevel"];
            planet.citadelPassword = (String)row["CitadelPassword"];
            planet.planetaryShields = (int)row["PlanetaryShields"];
            planet.treasury = (long)row["Treasury"];
            planet.citadelUpgrading = (bool)row["CitadelUpgrading"];
            planet.citadelUpgradeDaysRemaining = (double)row["CitadelUpgradeDaysRemaining"];
            planet.combatComputerPct = (int)row["CombatComputerPct"];
            planet.ionCannonSectorPct = (int)row["IonCannonSectorPct"];
            planet.ionCannonGroundPct = (int)row["IonCannonGroundPct"];
            planet.tractorBeamEnabled = (bool)row["TractorBeamEnabled"];
            planet.fighterProductionEnabled = row.Table.Columns.Contains("FighterProductionEnabled") ? (bool)row["FighterProductionEnabled"] : true;
            planet.redMatterDeviceExplodes = (DateTime)row["RedMatterDeviceExplodes"];
            planet.redMatterDeviceDeployedBy = (long)row["RedMatterDeviceDeployedBy"];
            planet.fuelTradePct = (int)row["FuelTradePct"];
            planet.organicsTradePct = (int)row["OrganicsTradePct"];
            planet.equipmentTradePct = (int)row["EquipmentTradePct"];
            planet.fuelBuyWeight = row.Table.Columns.Contains("FuelBuyWeight") ? (int)row["FuelBuyWeight"] : 0;
            planet.organicsBuyWeight = row.Table.Columns.Contains("OrganicsBuyWeight") ? (int)row["OrganicsBuyWeight"] : 0;
            planet.equipmentBuyWeight = row.Table.Columns.Contains("EquipmentBuyWeight") ? (int)row["EquipmentBuyWeight"] : 0;
            planet.importAllocationIsPercentage = row.Table.Columns.Contains("ImportAllocationIsPercentage")
                && row["ImportAllocationIsPercentage"] != DBNull.Value
                && Convert.ToBoolean(row["ImportAllocationIsPercentage"]);
            planet.tradeAgreementActive = (bool)row["TradeAgreementActive"];
            planet.tradeAgreementLastRun = (bool)row["TradeAgreementLastRun"];
            planet.isHomeworld = (bool)row["IsHomeworld"];
            planet.alienClassKey = (String)row["AlienClassKey"];
            planet.medicalBonus = (bool)row["MedicalBonus"];
            planet.medicalBonusSuspended = row.Table.Columns.Contains("MedicalBonusSuspended")
                && row["MedicalBonusSuspended"] != DBNull.Value
                && Convert.ToBoolean(row["MedicalBonusSuspended"]);
            planet.productionBonus = (bool)row["ProductionBonus"];
            planet.npc = (bool)row["NPC"];
            planet.citadelRushedToday = (bool)row["CitadelRushedToday"];

            // JOINED VALUES
            if (row.Table.Columns.Contains("OwningPlayerName") && row["OwningPlayerName"] != DBNull.Value)
            {
                planet.owningPlayerName = (string)row["OwningPlayerName"];
            }
            else
            {
                planet.owningPlayerName = "";
            }

            if (row.Table.Columns.Contains("OwningCorporationName") && row["OwningCorporationName"] != DBNull.Value)
            {
                planet.owningCorporationName = (string)row["OwningCorporationName"];
            }
            else
            {
                planet.owningCorporationName = "";
            }

            // planet.owningPlayerName = row["OwningPlayerName"] != DBNull.Value ? (string)row["OwningPlayerName"] : "";
            //planet.owningCorporationName = row["OwningCorporationName"] != DBNull.Value ? (string)row["OwningCorporationName"] : "";

            return planet;
        }

        public static void SavePlanet(Planet planet)
        {
            SavePlanet(planet, null, null);
        }

        public static void SavePlanet(Planet planet, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@PlanetID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = planet.planetID,
            };

            if (planet.owningPlayerID != 0)
            {
                planet.lastOfficialOwningPlayerID = planet.owningPlayerID;
            }

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", planet.galaxyID },
                { "@SectorNumber", planet.sectorNumber },
                { "@PlanetName", planet.planetName },
                { "@PlanetClassKey", planet.planetClassKey },
                { "@OwningPlayerID", planet.owningPlayerID },
                { "@LastOfficialOwningPlayerID", planet.lastOfficialOwningPlayerID },
                { "@OwningCorporationID", planet.owningCorporationID },
                { "@ColonistsOnFuel", planet.colonistsOnFuel },
                { "@ColonistsOnOrganics", planet.colonistsOnOrganics },
                { "@ColonistsOnEquipment", planet.colonistsOnEquipment },
                { "@UnassignedColonists", planet.unassignedColonists },
                { "@Fuel", planet.fuel },
                { "@Organics", planet.organics },
                { "@Equipment", planet.equipment },
                { "@Fighters", planet.fighters },
                { "@CitadelLevel", planet.citadelLevel },
                { "@CitadelPassword", planet.citadelPassword },
                { "@PlanetaryShields", planet.planetaryShields },
                { "@Treasury", planet.treasury },
                { "@CitadelUpgrading", planet.citadelUpgrading },
                { "@CitadelUpgradeDaysRemaining", planet.citadelUpgradeDaysRemaining },
                { "@CombatComputerPct", planet.combatComputerPct },
                { "@IonCannonSectorPct", planet.ionCannonSectorPct },
                { "@IonCannonGroundPct", planet.ionCannonGroundPct },
                { "@TractorBeamEnabled", planet.tractorBeamEnabled },
                { "@FighterProductionEnabled", planet.fighterProductionEnabled },
                { "@RedMatterDeviceExplodes", planet.redMatterDeviceExplodes },
                { "@RedMatterDeviceDeployedBy", planet.redMatterDeviceDeployedBy },
                { "@FuelTradePct", planet.fuelTradePct },
                { "@OrganicsTradePct", planet.organicsTradePct },
                { "@EquipmentTradePct", planet.equipmentTradePct },
                { "@FuelBuyWeight", planet.fuelBuyWeight },
                { "@OrganicsBuyWeight", planet.organicsBuyWeight },
                { "@EquipmentBuyWeight", planet.equipmentBuyWeight },
                { "@TradeAgreementActive", planet.tradeAgreementActive },
                { "@TradeAgreementLastRun", planet.tradeAgreementLastRun },
                { "@IsHomeworld", planet.isHomeworld },
                { "@AlienClassKey", planet.alienClassKey },
                { "@MedicalBonus", planet.medicalBonus },
                { "@ProductionBonus", planet.productionBonus },
                { "@NPC", planet.npc },
                { "@CitadelRushedToday", planet.citadelRushedToday },
            };

            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SavePlanet", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SavePlanet", parameters, outputParameters);
            }

            if (planet.planetID == 0)
            {
                planet.planetID = (long)sp1.Value;
            }
        }

        public static void DeletePlanet(long planetID)
        {
            db.ExecuteStoredProcedure("DeletePLanet", new Dictionary<string, dynamic>() {
                { "@PlanetID", planetID }
            });

        }

        public static Planet GeneratePlanet(long galaxyID, int sn, Random rnd, String customName = "", String customType = "", bool withScienceBoost = false)
        {
            Planet planet = new Planet();
            planet.galaxyID = galaxyID;
            planet.sectorNumber = sn;
            planet.planetName = customName.IsNullOrWhiteSpace() ? NameUtil.GetPlanetName(rnd) : customName;

            string[] planetTypes = "M,K,O,L,C,H,U".Split(',');
            planet.planetClassKey = customType.IsNullOrWhiteSpace() ? planetTypes[rnd.Next(planetTypes.Length)] : customType;

            planet.fuel = rnd.Next(withScienceBoost ? 600 : 400) + (withScienceBoost ? 150 : 100);
            planet.organics = rnd.Next(withScienceBoost ? 600 : 400) + (withScienceBoost ? 150 : 100);
            planet.equipment = rnd.Next(withScienceBoost ? 600 : 400) + (withScienceBoost ? 150 : 100);

            return planet;
        }

        public int GetNumberOfShipsOnPlanet()
        {
            int shipCount = 0;

            DataTable dt = db.ExecuteStoredProcedure("GetNumberOfShipsOnPlanet", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", sectorNumber },
                { "@PlanetID", planetID }
            });

            if (dt.Rows.Count > 0)
            {
                shipCount = (int)dt.Rows[0]["ShipCount"];
            }

            return shipCount;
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

        public bool PlanetHasInventory(String itemKey, bool countDamaged)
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

        public bool HasAlienOnPlanet(String alienClassKey)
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
                    Inventory.DeleteInventory(inv.inventoryID);
                    RemoveInventory(inv.inventoryID);
                }
                else
                {
                    Inventory.SaveInventory(inv);
                }

                if (remaining == 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Context object for ship landing operations to reduce parameter passing.
        /// </summary>
        private class LandingContext
        {
            public Galaxy Galaxy { get; set; }
            public Player Player { get; set; }
            public Ship Ship { get; set; }
            public ShipActionResult Sar { get; set; }
            public Sector Sector { get; set; }
            public String LandingReport { get; set; }
            public bool ReportNeeded { get; set; }
            public bool EnemyPresence { get; set; }
            public double TacticalOfficerBonus { get; set; }
            public double IonCannonFuelPerShot { get; set; }

            public const String ShipDestroyedPlayerKilledReport = "\n--- SHIP DESTROYED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
            public const String ShipDestroyedPlayerPoddedReport = "\n--- SHIP DESTROYED! BUT YOU ESCAPE IN AN ESCAPE POD!";
            public const String ShipDisabledPlayerKilledReport = "\n--- SHIP DISABLED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
            public const String ShipDisabledPlayerPoddedReport = "\n--- SHIP DISABLED! BUT YOU ESCAPE IN AN ESCAPE POD!";
        }

        /// <summary>
        /// Handles ship destroyed or disabled state during landing. Returns true if landing should abort.
        /// </summary>
        private bool HandleShipDestroyedOrDisabled(LandingContext ctx)
        {
            if (!ctx.Ship.destroyed && !ctx.Ship.disabled)
            {
                return false;
            }

            ctx.ReportNeeded = true;

            if (ctx.Ship.HasEscapePod)
            {
                ctx.Sar.podded = true;
                ctx.LandingReport += ctx.Ship.destroyed
                    ? LandingContext.ShipDestroyedPlayerPoddedReport
                    : LandingContext.ShipDisabledPlayerPoddedReport;
            }
            else
            {
                ctx.Sar.killed = true;
                ctx.LandingReport += ctx.Ship.destroyed
                    ? LandingContext.ShipDestroyedPlayerKilledReport
                    : LandingContext.ShipDisabledPlayerKilledReport;
            }

            ctx.Player.DoShipDestroyedOrDisabled(ctx.Galaxy, ctx.Ship, ctx.Ship.disabled, true, ctx.LandingReport, owningPlayerID, "PLANET LANDING");
            Planet.SavePlanet(this);

            return true;
        }

        /// <summary>
        /// Executes ion cannon attack phase. Returns true if landing should abort.
        /// </summary>
        private bool ExecuteIonCannonPhase(LandingContext ctx, String phaseNumber, String defenseType, bool isPostShieldPhase)
        {
            bool canFire = citadelLevel >= 3
                && ionCannonGroundPct > 0
                && fuel >= ctx.IonCannonFuelPerShot
                && !IsPlanetSafeForPlayer(ctx.Player);

            if (isPostShieldPhase)
            {
                canFire = canFire && planetaryShields == 0;
            }

            if (!canFire)
            {
                ctx.LandingReport += "\n" + phaseNumber + ". THERE ARE NO ENEMY ION-CANNONS FIRING ON THIS PLANET (" + defenseType + ").";
                return false;
            }

            ctx.EnemyPresence = true;
            ctx.ReportNeeded = true;

            // Photon missiles weaken ion cannons instead of disabling them
            double ionCannonPowerPct = 1.0;
            String photonNote = "";
            if (ctx.Sector.PhotonMissileDisruptionInEffect)
            {
                int reductionPct = ctx.Galaxy.GetIntProperty("photonIonCannonReduction", 75);
                // Level 5+ citadels with shields >= 200 resist photon partially
                if (citadelLevel >= 5 && planetaryShields >= 200)
                {
                    int resistance = ctx.Galaxy.GetIntProperty("photonHighLevelCitadelResistance", 50);
                    reductionPct = reductionPct * (100 - resistance) / 100;
                    photonNote = " PHOTON DISRUPTION PARTIALLY RESISTED BY HIGH-LEVEL CITADEL (" + (100 - reductionPct) + "% POWER).";
                }
                else
                {
                    photonNote = " ION CANNON WEAKENED BY PHOTON MISSILE (" + (100 - reductionPct) + "% POWER).";
                }
                ionCannonPowerPct = (100 - reductionPct) / 100.0;
            }
            ctx.LandingReport += "\nx" + phaseNumber + ". " + defenseType.ToUpper() + " ENCOUNTERED." + photonNote + " ION CANNON FIRES AT YOUR SHIP!";

            int damageToAssign = Convert.ToInt32(Math.Floor((fuel * (ionCannonGroundPct / 100.0)) / ctx.IonCannonFuelPerShot * ionCannonPowerPct));
            fuel -= Convert.ToInt32(damageToAssign * ctx.IonCannonFuelPerShot);

            if (damageToAssign > 0)
            {
                DamageAssignmentResult cannonDAR = ctx.Ship.AssignDamage(damageToAssign, ctx.Galaxy.GetIntProperty("disabledShipThreshold"));
                ctx.LandingReport += "\n---ION CANNON DOES " + damageToAssign + " DAMAGE! SHIP LOSES " + cannonDAR.fightersLost + " FIGHTERS AND " + cannonDAR.shieldsLost + " SHIELDS!";
            }

            return HandleShipDestroyedOrDisabled(ctx);
        }

        /// <summary>
        /// Executes planetary shields attack phase.
        /// </summary>
        private void ExecutePlanetaryShieldsPhase(LandingContext ctx)
        {
            bool hasActiveShields = citadelLevel >= 5
                && planetaryShields > 0
                && !IsPlanetSafeForPlayer(ctx.Player);

            if (!hasActiveShields)
            {
                ctx.LandingReport += "\n2. THERE ARE NO PLANETARY SHIELDS.";
                return;
            }

            ctx.EnemyPresence = true;
            ctx.ReportNeeded = true;

            // Photon missiles weaken planetary shields instead of disabling them
            double shieldPowerPct = 1.0;
            if (ctx.Sector.PhotonMissileDisruptionInEffect)
            {
                int reductionPct = ctx.Galaxy.GetIntProperty("photonPlanetaryShieldReduction", 50);
                shieldPowerPct = (100 - reductionPct) / 100.0;
                ctx.LandingReport += "\n2. PLANETARY SHIELDS WEAKENED BY PHOTON MISSILE (" + (100 - reductionPct) + "% POWER).";
            }

            ctx.LandingReport += "\nx2. THERE ARE " + planetaryShields + " PLANETARY SHIELDS DEFENDING THIS PLANET.";

            if (ctx.Ship.fighters <= 0)
            {
                ctx.LandingReport += "\n---YOU HAVE NO FIGHTERS TO ATTACK THE SHIELD.";
                return;
            }

            int hpPerShield = ctx.Galaxy.GetIntProperty("planetarySheildDefenseStrength");
            int effectiveHpPerShield = Convert.ToInt32(Math.Max(1, hpPerShield * shieldPowerPct));
            double effectiveOdds = ctx.Ship.shipClass.offensiveOdds + ctx.TacticalOfficerBonus;

            ctx.LandingReport += "\n---SHIP ATTACK STRENGTH (" + ctx.Ship.fighters + " x " + effectiveOdds + ":1): "
                + Convert.ToInt32(Math.Floor(ctx.Ship.fighters * effectiveOdds)) + ". SHIELD HP: " + effectiveHpPerShield + "/SHIELD.";

            int maxShieldsDestroyed = Convert.ToInt32(Math.Floor((ctx.Ship.fighters * effectiveOdds) / effectiveHpPerShield));

            if (maxShieldsDestroyed >= planetaryShields)
            {
                int fightersLost = Convert.ToInt32((planetaryShields * effectiveHpPerShield) / effectiveOdds);
                ctx.Ship.fighters -= fightersLost;
                ctx.LandingReport += "\n---ALL SHIELDS DESTROYED!";
                planetaryShields = 0;
            }
            else
            {
                planetaryShields -= maxShieldsDestroyed;
                int fightersLost = ctx.Ship.fighters;
                ctx.Ship.fighters -= fightersLost;
                ctx.LandingReport += "\n---" + maxShieldsDestroyed + " SHIELDS DESTROYED. " + fightersLost + " FIGHTERS DESTROYED. "
                    + planetaryShields + " SHIELDS REMAIN. SHIELD HOLDS. SHIP CANNOT LAND.";
                ctx.Ship.currentPlanetID = 0;
                ctx.Ship.landingCount--;
            }
        }

        /// <summary>
        /// Executes fighter combat phase (offensive or defensive). Returns true if landing should abort.
        /// </summary>
        private bool ExecuteFighterCombatPhase(LandingContext ctx, String phaseNumber, String fighterType, double fighterOdds)
        {
            bool hasFighters = planetaryShields == 0
                && citadelLevel >= 2
                && fighters > 0
                && !IsPlanetSafeForPlayer(ctx.Player);

            if (!hasFighters)
            {
                ctx.LandingReport += "\n" + phaseNumber + ". THERE ARE NO ENEMY " + fighterType.ToUpper() + " FIGHTERS ON THE PLANET.";
                return false;
            }

            ctx.LandingReport += "\nx" + phaseNumber + ". THERE ARE " + fighters + " " + fighterType.ToUpper() + " FIGHTERS ON THE PLANET.";
            ctx.EnemyPresence = true;
            ctx.ReportNeeded = true;

            // Photon missiles weaken planet fighters instead of disabling them
            if (ctx.Sector.PhotonMissileDisruptionInEffect)
            {
                int reductionPct = ctx.Galaxy.GetIntProperty("photonFighterEfficiencyReduction", 67);
                fighterOdds *= (100 - reductionPct) / 100.0;
                ctx.LandingReport += "\n" + phaseNumber + ". " + fighters + " " + fighterType.ToUpper() + " FIGHTERS WEAKENED BY PHOTON MISSILE (" + (100 - reductionPct) + "% EFFICIENCY).";
            }

            bool enemyPresence = ctx.EnemyPresence;
            bool reportNeeded = ctx.ReportNeeded;
            String landingReport = ctx.LandingReport;
            HandleFighterCombat(ctx.Galaxy, ctx.Player, ctx.Ship, phaseNumber, fighterOdds, ref enemyPresence, ref reportNeeded, ref landingReport);
            ctx.EnemyPresence = enemyPresence;
            ctx.ReportNeeded = reportNeeded;
            ctx.LandingReport = landingReport;

            return HandleShipDestroyedOrDisabled(ctx);
        }

        /// <summary>
        /// Processes successful landing: crew bonuses, towed ships, and final report.
        /// </summary>
        private String ProcessSuccessfulLanding(LandingContext ctx)
        {
            if (ctx.EnemyPresence)
            {
                ctx.ReportNeeded = true;
                ctx.LandingReport += "\n6. THERE IS NO LONGER ENEMY PRESENCE ON THIS PLANET!";
            }

            ActivateCrewBonuses(ctx.Player, ctx.Ship);

            Planet.SavePlanet(this);

            SendShipLandedMessage(ctx.Player, ctx.Ship);

            // Handle towed ship landing
            if (ctx.Ship.IsTowingShip)
            {
                SectorumApp app = SectorumApp.Instance;
                Ship towedShip = app.galaxyManager.shipMovement.GetTowedShip(galaxyID, sectorNumber, ctx.Player, ctx.Ship.towingShipID);

                if (towedShip != null)
                {
                    towedShip.inCitadelOnCurrentPlanet = false;
                    towedShip.currentPlanetID = planetID;
                    towedShip.landingReport = "";
                    Ship.SaveShip(towedShip);

                    SendShipLandedMessage(ctx.Player, towedShip);
                }
            }

            // Set and save final landing report
            if (ctx.ReportNeeded)
            {
                ctx.Ship.landingReport = ctx.LandingReport;
            }
            else
            {
                ctx.Ship.landingReport = "NOLANDINGREPORT";
            }

            Ship.SaveShip(ctx.Ship);
            return ctx.Ship.landingReport;
        }

        /// <summary>
        /// Coordinates the ship landing sequence through all combat phases.
        /// Landing phases:
        ///   1. Air defense ion cannon fires
        ///   2. Attack planetary shields
        ///   3. Ground defense ion cannon fires (after shields destroyed)
        ///   4. Offensive fighters attack
        ///   5. Defensive fighters attack
        ///   6. Landing complete - apply crew bonuses and process towed ships
        /// </summary>
        public String DoShipLandingPhase(Galaxy galaxy, Player player, Ship ship, ShipActionResult sar)
        {
            SectorumApp app = SectorumApp.Instance;
            Sector sector = app.galaxyManager.sectorOps.GetSector(galaxy.galaxyID, sectorNumber);

            // Initialize landing context with all required state
            LandingContext ctx = new LandingContext
            {
                Galaxy = galaxy,
                Player = player,
                Ship = ship,
                Sar = sar,
                Sector = sector,
                LandingReport = "LANDING ON PLANET " + planetName + ":",
                ReportNeeded = false,
                EnemyPresence = false,
                TacticalOfficerBonus = ship.ShipHasInventory("crewTacticalOfficer", false) ? 0.5 : 0,
                IonCannonFuelPerShot = galaxy.GetDoubleProperty("ionCannonFuelPerGroundShot")
            };

            // Phase 1: Air defense ion cannon
            if (ExecuteIonCannonPhase(ctx, "1", "AIR DEFENSE", false))
            {
                return ctx.LandingReport;
            }

            // Phase 2: Planetary shields
            ExecutePlanetaryShieldsPhase(ctx);

            // Phase 3: Ground defense ion cannon (fires after shields destroyed)
            if (ExecuteIonCannonPhase(ctx, "3", "GROUND DEFENSE", true))
            {
                return ctx.LandingReport;
            }

            // Phase 4: Offensive fighters
            if (ExecuteFighterCombatPhase(ctx, "4", "OFFENSIVE", galaxy.GetDoubleProperty("groundOffensiveFighterOdds")))
            {
                return ctx.LandingReport;
            }

            // Phase 5: Defensive fighters
            if (ExecuteFighterCombatPhase(ctx, "5", "DEFENSIVE", galaxy.GetDoubleProperty("groundDefensiveFighterOdds")))
            {
                return ctx.LandingReport;
            }

            // Phase 6: Successful landing
            return ProcessSuccessfulLanding(ctx);
        }

        public void SendShipLandedMessage(Player player, Ship ship)
        {
            Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shiplanded");
            msg.sectorNumber = sectorNumber;
            msg.shipID = ship.shipID;
            msg.planetID = planetID;
            msg.shipName = ship.shipName;

            ship = (Ship)ship.Clone();
            ship.CleanHiddenData();
            msg.obj = ship;

            SectorumApp.Instance.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);
        }

        public void HandleFighterCombat(Galaxy galaxy, Player player, Ship ship, String stepName, double enemyFighterOdds, ref bool enemyPresence, ref bool reportNeeded, ref String landingReport)
        {
            enemyPresence = true;
            reportNeeded = true;

            int enemyAvailableFighterCount = fighters;
            int enemyDeployedFighters = Convert.ToInt32(Math.Floor(ship.MaxCombatRating * 1.25));

            if (enemyDeployedFighters > enemyAvailableFighterCount)
            {
                enemyDeployedFighters = enemyAvailableFighterCount;
            }

            double shipTacticalOfficerBonus = ship.ShipHasInventory("crewTacticalOfficer", false) ? .5 : 0;

            int enemyCombatStrength = Convert.ToInt32(Math.Ceiling(enemyDeployedFighters * enemyFighterOdds));
            int shipCombatStrength = Convert.ToInt32(Math.Ceiling((ship.fighters + ship.shields) * (ship.shipClass.offensiveOdds + shipTacticalOfficerBonus)));
            //int shipFighterCombatStrength = Convert.ToInt32(Math.Ceiling(ship.fighters * ship.shipClass.offensiveOdds));
            //int shipShieldsCombatStrength = Convert.ToInt32(Math.Ceiling(ship.shields * ship.shipClass.offensiveOdds));

            landingReport += "\n" + stepName + ". " + enemyDeployedFighters + " ENEMY FIGHTERS ATTACK YOUR SHIP!";
            landingReport += "\n---ENEMY ODDS (" + enemyFighterOdds + ":1). ENEMY COMBAT STRENGTH (" + enemyDeployedFighters + " x " + enemyFighterOdds + "): " + enemyCombatStrength + ".";
            landingReport += "\n---SHIP ODDS (" + (ship.shipClass.offensiveOdds + shipTacticalOfficerBonus) + ":1). SHIP COMBAT STRENGTH (" + ship.fighters + " + " + ship.shields + " x " + (ship.shipClass.offensiveOdds + shipTacticalOfficerBonus) + "): " + shipCombatStrength + ".";
            landingReport += "\n---FINAL RESULT: SHIP (" + shipCombatStrength + ") ENEMY FIGHTERS (" + enemyCombatStrength + "). DIFF (" + (shipCombatStrength - enemyCombatStrength) + ").";

            if (shipCombatStrength >= enemyCombatStrength)
            {
                // destroy all deployed fighters
                fighters -= enemyDeployedFighters;

                // now assign damage to ship
                int damageToAssignToShip = enemyCombatStrength;

                DamageAssignmentResult combatDAR = ship.AssignDamage(damageToAssignToShip, galaxy.GetIntProperty("disabledShipThreshold"));

                // all enemy fighters are destroyed
                landingReport += "\n---SHIP WINS! ALL ENEMY FIGHTERS DESTROYED. SHIP LOSES " + combatDAR.fightersLost + " FIGHTERS AND " + combatDAR.shieldsLost + " SHIELDS.";
            }
            else
            {
                ship.AssignDamage(enemyCombatStrength, galaxy.GetIntProperty("disabledShipThreshold"));

                // assign damage to enemy fighters
                int damageToAssignToFighters = shipCombatStrength;
                int fightersLost = Convert.ToInt32(Math.Floor(damageToAssignToFighters / enemyFighterOdds));

                fighters -= fightersLost;

                // all enemy fighters are destroyed
                landingReport += "\n---SHIP LOSES! " + fightersLost + " ENEMY FIGHTERS DESTROYED.";
            }
        }

        private double GetDeathRateMultiplierForColonists(int colonistCount, int maxColonists)
        {
            if (colonistCount > Convert.ToInt32(maxColonists * .8))
            {
                return 1.25;
            }
            else if (colonistCount > Convert.ToInt32(maxColonists * .66))
            {
                return 1.1;
            }
            else if (colonistCount > Convert.ToInt32(maxColonists * .5))
            {
                return 1.05;
            }
            return 1.0;
        }

        private int GetOptimalColonistsForProduction(int colonistsNeeded, int maxProduction, int maxColonists)
        {
            if (colonistsNeeded <= 0 || maxProduction <= 0)
            {
                return 0;
            }

            long optimalColonists = (long)colonistsNeeded * maxProduction;
            return Convert.ToInt32(Math.Min(maxColonists, Math.Min(optimalColonists, int.MaxValue)));
        }

        private int GetOptimalTotalColonists()
        {
            return GetOptimalColonistsForProduction(planetClass.colonistsNeededForFuel, planetClass.maxFuelProduction, planetClass.maxColonistsForFuel)
                + GetOptimalColonistsForProduction(planetClass.colonistsNeededForOrganics, planetClass.maxOrganicsProduction, planetClass.maxColonistsForOrganics)
                + GetOptimalColonistsForProduction(planetClass.colonistsNeededForEquipment, planetClass.maxEquipmentProduction, planetClass.maxColonistsForEquipment);
        }

        private double GetPopulationHealthBirthRateMultiplier(int colonistCount, int optimalColonists)
        {
            if (!MedicalPopulationControlActive)
            {
                return 1.0;
            }

            if (optimalColonists <= 0)
            {
                return 0.10;
            }

            double populationRatio = (double)colonistCount / optimalColonists;

            if (populationRatio < 0.50)
            {
                return 3.0;
            }
            else if (populationRatio < 0.80)
            {
                return 2.0;
            }
            else if (populationRatio < 1.0)
            {
                return 1.25;
            }
            else if (populationRatio < 1.10)
            {
                return 0.25;
            }

            return 0.10;
        }

        private int ApplyColonistBirthsAndDeaths(int colonistCount, double deathRatePerPerson, double birthRatePerPerson, double exturnPct, int optimalColonists)
        {
            int afterDeaths = colonistCount - Convert.ToInt32(colonistCount * deathRatePerPerson * exturnPct);
            double adjustedBirthRate = birthRatePerPerson * GetPopulationHealthBirthRateMultiplier(afterDeaths, optimalColonists);
            return afterDeaths + Convert.ToInt32(afterDeaths * adjustedBirthRate * exturnPct);
        }

        /// <summary>
        /// Calculates and applies commodity production for a given commodity type.
        /// </summary>
        /// <param name="colonistsOnCommodity">Number of colonists assigned to this commodity</param>
        /// <param name="colonistsNeeded">Number of colonists needed per unit of production</param>
        /// <param name="maxProduction">Maximum production per exturn</param>
        /// <param name="currentAmount">Current amount of the commodity (passed by reference)</param>
        /// <param name="maxAmount">Maximum amount the commodity can reach</param>
        /// <param name="exturnPct">Exturn percentage multiplier</param>
        /// <returns>Total production amount for this exturn</returns>
        private int CalculateCommodityProduction(int colonistsOnCommodity, int colonistsNeeded, int maxProduction, ref int currentAmount, int maxAmount, double exturnPct)
        {
            int production = CalculateCommodityProductionAmount(
                colonistsOnCommodity,
                colonistsNeeded,
                maxProduction,
                exturnPct,
                productionBonus);
            currentAmount = Convert.ToInt32(Math.Min(maxAmount, (long)currentAmount + production));
            return production;
        }

        internal static int CalculateCommodityProductionAmount(int colonistsOnCommodity, int colonistsNeeded, int maxProduction, double exturnPct, bool hasProductionBonus)
        {
            if (colonistsNeeded <= 0 || colonistsOnCommodity <= 0 || maxProduction <= 0 || exturnPct <= 0)
            {
                return 0;
            }

            int production = Convert.ToInt32((colonistsOnCommodity / colonistsNeeded) * exturnPct);
            production = Math.Min(production, Convert.ToInt32(maxProduction * exturnPct));
            if (hasProductionBonus)
            {
                production += Convert.ToInt32(production * .1);
            }

            return Math.Max(0, production);
        }

        private int CalculateFighterProductionFromFigFactors(int fuelColonists, int organicsColonists, int equipmentColonists, double exturnPct)
        {
            if (planetClass == null || planetClass.maxFighterProduction <= 0)
            {
                return 0;
            }

            double fightersMade = 0;

            if (fuelColonists > 0 && planetClass.fuelToMakeFighter > 0)
            {
                fightersMade += (double)fuelColonists / planetClass.fuelToMakeFighter;
            }

            if (organicsColonists > 0 && planetClass.organicsToMakeFighter > 0)
            {
                fightersMade += (double)organicsColonists / planetClass.organicsToMakeFighter;
            }

            if (equipmentColonists > 0 && planetClass.equipmentToMakeFighter > 0)
            {
                fightersMade += (double)equipmentColonists / planetClass.equipmentToMakeFighter;
            }

            int totalFightersMade = Convert.ToInt32(Math.Floor(fightersMade));
            int maxByConfig = Convert.ToInt32(Math.Floor(planetClass.maxFighterProduction * exturnPct));
            return Math.Max(0, Math.Min(totalFightersMade, maxByConfig));
        }

        private void ClampGoodsAndColonistsToClassCaps()
        {
            if (planetClass == null || String.IsNullOrWhiteSpace(planetClass.classKey))
            {
                return;
            }

            fuel = Math.Max(0, Math.Min(fuel, planetClass.maxFuel));
            organics = Math.Max(0, Math.Min(organics, planetClass.maxOrganics));
            equipment = Math.Max(0, Math.Min(equipment, planetClass.maxEquipment));

            colonistsOnFuel = Math.Max(0, Math.Min(colonistsOnFuel, planetClass.maxColonistsForFuel));
            colonistsOnOrganics = Math.Max(0, Math.Min(colonistsOnOrganics, planetClass.maxColonistsForOrganics));
            colonistsOnEquipment = Math.Max(0, Math.Min(colonistsOnEquipment, planetClass.maxColonistsForEquipment));

            int assignedColonists = colonistsOnFuel + colonistsOnOrganics + colonistsOnEquipment;
            int maxUnassignedColonists = Math.Max(0, planetClass.maxColonists - assignedColonists);
            unassignedColonists = Math.Max(0, Math.Min(unassignedColonists, maxUnassignedColonists));
        }

        public void DoExturn(Galaxy galaxy, double exturnPct, Sector sector, Port port, SqlConnection connection = null, SqlTransaction transaction = null, string exturnID = null, bool deferTradeAgreement = false)
        {
            Random rnd = SectorumApp.Instance.GetRandom();

            ClampGoodsAndColonistsToClassCaps();

            Player owningPlayer = null;

            if (owningPlayerID != 0)
            {
                owningPlayer = SectorumApp.Instance.galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, owningPlayerID);                
            }

            // first, update colonist births and deaths
            // in 2021, birth rate was 18.1 per 1000 population
            // in 2022, death rate was 832.8 deaths per 100,000
            double birthRatePerPerson = galaxy.GetDoubleProperty("birthRatePerThousand", 18) / 1000.0;
            double deathRatePerPerson = galaxy.GetDoubleProperty("deathRatePerThousand", 8) / 1000;            

            double birthRateAdj = 0;
            double deathRateAdj = 0;

            int deathRnd = rnd.Next(100);
            int birthRnd = rnd.Next(100);

            if (deathRnd < 25)
            {
                deathRateAdj = 0;
            }
            else if (deathRnd < 50)
            {
                deathRateAdj += -2.5 + (rnd.NextDouble() * 5);
            }
            else if (deathRnd < 75)
            {
                deathRateAdj += -5 + (rnd.NextDouble() * 10);
            }
            else
            {
                deathRateAdj += -10 + (rnd.NextDouble() * 20);
            }

            if (birthRnd < 25)
            {
                birthRateAdj = 0;
            }
            else if (birthRnd < 50)
            {
                birthRateAdj += -2.5 + (rnd.NextDouble() * 5);
            }
            else if (birthRnd < 75)
            {
                birthRateAdj += -5 + (rnd.NextDouble() * 10);
            }
            else
            {
                birthRateAdj += -10 + (rnd.NextDouble() * 20);
            }

            deathRatePerPerson += deathRatePerPerson * (deathRateAdj / 100);
            birthRatePerPerson += birthRatePerPerson * (birthRateAdj / 100);

            // adjust for medical officer on owner's ship
            if (MedicalPopulationControlActive)
            {
                deathRatePerPerson *= .5;
            }

            // now that we have RAW birth/death rates we adjust the death rates based on over-population per category (1/2 total pop allowed per category)

            double drFuel = deathRatePerPerson * GetDeathRateMultiplierForColonists(colonistsOnFuel, planetClass.maxColonistsForFuel);
            double drOrganics = deathRatePerPerson * GetDeathRateMultiplierForColonists(colonistsOnOrganics, planetClass.maxColonistsForOrganics);
            double drEquipment = deathRatePerPerson * GetDeathRateMultiplierForColonists(colonistsOnEquipment, planetClass.maxColonistsForEquipment);

            deathRatePerPerson *= GetDeathRateMultiplierForColonists(TotalColonists, planetClass.maxColonists);

            int optimalFuelColonists = GetOptimalColonistsForProduction(planetClass.colonistsNeededForFuel, planetClass.maxFuelProduction, planetClass.maxColonistsForFuel);
            int optimalOrganicsColonists = GetOptimalColonistsForProduction(planetClass.colonistsNeededForOrganics, planetClass.maxOrganicsProduction, planetClass.maxColonistsForOrganics);
            int optimalEquipmentColonists = GetOptimalColonistsForProduction(planetClass.colonistsNeededForEquipment, planetClass.maxEquipmentProduction, planetClass.maxColonistsForEquipment);
            int optimalUnassignedColonists = Math.Max(0, GetOptimalTotalColonists() - colonistsOnFuel - colonistsOnOrganics - colonistsOnEquipment);

            colonistsOnFuel = ApplyColonistBirthsAndDeaths(colonistsOnFuel, drFuel, birthRatePerPerson, exturnPct, optimalFuelColonists);
            colonistsOnOrganics = ApplyColonistBirthsAndDeaths(colonistsOnOrganics, drOrganics, birthRatePerPerson, exturnPct, optimalOrganicsColonists);
            colonistsOnEquipment = ApplyColonistBirthsAndDeaths(colonistsOnEquipment, drEquipment, birthRatePerPerson, exturnPct, optimalEquipmentColonists);
            unassignedColonists = ApplyColonistBirthsAndDeaths(unassignedColonists, deathRatePerPerson, birthRatePerPerson, exturnPct, optimalUnassignedColonists);

            // Terra (sector 1) gets a fixed daily population growth in addition to normal birth/death
            if (sectorNumber == 1)
            {
                int terraGrowth = Convert.ToInt32(galaxy.GetIntProperty("terraDailyPopulationGrowth", 2000) * exturnPct);
                unassignedColonists += terraGrowth;
            }

            ClampGoodsAndColonistsToClassCaps();

            // now that births and deaths are complete, do goods production
            int fuelVal = fuel;
            int organicsVal = organics;
            int equipmentVal = equipment;

            int totalFuelProduction = CalculateCommodityProduction(
                colonistsOnFuel, 
                planetClass.colonistsNeededForFuel, 
                planetClass.maxFuelProduction, 
                ref fuelVal, 
                planetClass.maxFuel, 
                exturnPct);

            int totalOrganicsProduction = CalculateCommodityProduction(
                colonistsOnOrganics, 
                planetClass.colonistsNeededForOrganics, 
                planetClass.maxOrganicsProduction, 
                ref organicsVal, 
                planetClass.maxOrganics, 
                exturnPct);

            int totalEquipmentProduction = CalculateCommodityProduction(
                colonistsOnEquipment, 
                planetClass.colonistsNeededForEquipment, 
                planetClass.maxEquipmentProduction, 
                ref equipmentVal, 
                planetClass.maxEquipment, 
                exturnPct);

            fuel = fuelVal;
            organics = organicsVal;
            equipment = equipmentVal;

            // TW-style fighter production uses fig factors (colonists per fighter contribution),
            // not consumed Fuel Ore, Organics, or Equipment.
            if (citadelLevel >= 2 && fighterProductionEnabled)
            {
                fighters += CalculateFighterProductionFromFigFactors(colonistsOnFuel, colonistsOnOrganics, colonistsOnEquipment, exturnPct);
            }

            if (citadelUpgrading)
            {
                citadelUpgradeDaysRemaining -= exturnPct;

                if (citadelUpgradeDaysRemaining <= 0)
                {
                    citadelUpgradeDaysRemaining = 0;
                    citadelUpgrading = false;
                    citadelLevel++;
                    ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) in Sector {sectorNumber} finished upgrading Citadel to Level {citadelLevel}.");
                }
                else
                {
                    ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) in Sector {sectorNumber} Citadel upgrading. Days remaining: {citadelUpgradeDaysRemaining:F2}.");
                }
            }

            // Reset rush cooldown each exturn
            citadelRushedToday = false;

            deferredFuelProduction = totalFuelProduction;
            deferredOrganicsProduction = totalOrganicsProduction;
            deferredEquipmentProduction = totalEquipmentProduction;

            if (!deferTradeAgreement)
            {
                CompleteDeferredTradeAgreement(galaxy, sector, port, exturnPct, connection, transaction, exturnID, null);
            }
        }

        internal void CompleteDeferredTradeAgreement(Galaxy galaxy, Sector sector, Port port, double exturnPct, SqlConnection connection, SqlTransaction transaction, string exturnID, IDictionary<string, int> saleAllocations)
        {
            ExecuteTradeAgreement(galaxy, sector, port, exturnPct, deferredFuelProduction, deferredOrganicsProduction, deferredEquipmentProduction, connection, transaction, exturnID, saleAllocations);

            if (citadelLevel >= 1 && treasury > 0)
            {
                treasury += Convert.ToInt64(Math.Floor((double)treasury * .04));
            }

            deferredFuelProduction = 0;
            deferredOrganicsProduction = 0;
            deferredEquipmentProduction = 0;
        }

        internal int GetDeferredSaleRequest(Galaxy galaxy, Sector sector, Port port, string goodsType, out string reason)
        {
            if (!CanParticipateInTradeAgreement(galaxy, sector, port, out reason))
            {
                return 0;
            }

            if (PortEconomy.GetCommodityMarketType(port, goodsType) != Constants.MARKET_TYPE_BUY_FROM_PLAYER)
            {
                reason = "INVALID_MARKET_DIRECTION";
                return 0;
            }

            int production = goodsType == "fuel"
                ? deferredFuelProduction
                : goodsType == "organics"
                    ? deferredOrganicsProduction
                    : deferredEquipmentProduction;
            int salePct = goodsType == "fuel"
                ? fuelTradePct
                : goodsType == "organics"
                    ? organicsTradePct
                    : equipmentTradePct;
            int requested = GetAgreementSaleRequest(galaxy, production, salePct, out bool limitedByConfiguration);
            reason = requested > 0 ? "ELIGIBLE" : "NO_PRODUCTION_ALLOCATION";
            if (limitedByConfiguration)
            {
                reason = "CONFIGURED_TRADE_LIMIT";
            }
            return requested;
        }

        private static int GetAgreementSaleRequest(Galaxy galaxy, int production, int salePct, out bool limitedByConfiguration)
        {
            int rawRequest = Convert.ToInt32(Math.Floor(Math.Max(0, production) * (Math.Max(0, Math.Min(100, salePct)) / 100.0)));
            int tradeLimit = Math.Max(1, galaxy.GetIntProperty("planetAgreementTradeLimit", 10000));
            limitedByConfiguration = rawRequest > tradeLimit;
            return Math.Min(rawRequest, tradeLimit);
        }

        private bool CanParticipateInTradeAgreement(Galaxy galaxy, Sector sector, Port port, out string reason)
        {
            if (!tradeAgreementActive)
            {
                reason = "INACTIVE";
                return false;
            }
            if (port == null)
            {
                reason = "PORT_MISSING";
                return false;
            }
            if (port.portBuildDaysRemaining > 0)
            {
                reason = "PORT_BUILDING";
                return false;
            }
            if (owningPlayerID == 0 && owningCorporationID == 0)
            {
                reason = "OWNER_MISSING";
                return false;
            }

            Player tradeAgreementOwner = ResolveTradeAgreementOwner();
            bool sectorIsBlocked = tradeAgreementOwner != null
                ? sector.IsThereEnemyPresenceForPlayer(galaxy, tradeAgreementOwner, true, true)
                : sector.IsThereEnemyPresenceForPlayer(owningPlayerID, owningCorporationID, true, true);
            reason = sectorIsBlocked ? "HOSTILE" : "ELIGIBLE";
            return !sectorIsBlocked;
        }

        private void ExecuteTradeAgreement(Galaxy galaxy, Sector sector, Port port, double exturnPct, int totalFuelProduction, int totalOrganicsProduction, int totalEquipmentProduction, SqlConnection connection, SqlTransaction transaction, string exturnID, IDictionary<string, int> saleAllocations)
        {
            // now that all goods have been made, and citadels have upgraded, we check for planetary trade agreements
            // NOTE: we don't need to worry about EXTURNPCT here because it's accounted for in the "totalFuelProduction" variables
            string agreementExturnID = String.IsNullOrWhiteSpace(exturnID) ? "LEGACY:" + DateTime.UtcNow.ToString("yyyyMMdd") : exturnID;
            bool agreementLedgerStarted = false;
            if (connection != null && transaction != null && port != null && tradeAgreementActive)
            {
                agreementLedgerStarted = EconomicLedgerService.TryStartAgreementRun(db, connection, transaction, galaxyID, agreementExturnID, planetID, port.portID);
                if (!agreementLedgerStarted)
                {
                    tradeAgreementLastRun = true;
                    return;
                }
            }
            if (CanExecuteTradeAgreement(port))
            {
                // we have an active TA and a port in the sector;
                // only first the trade agreement if the sector is CLEAR

                Player tradeAgreementOwner = ResolveTradeAgreementOwner();
                bool sectorIsBlocked = tradeAgreementOwner != null
                    ? sector.IsThereEnemyPresenceForPlayer(galaxy, tradeAgreementOwner, true, true)
                    : sector.IsThereEnemyPresenceForPlayer(owningPlayerID, owningCorporationID, true, true);

                if (sectorIsBlocked)
                {
                    tradeAgreementLastRun = false;
                    ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) in Sector {sectorNumber} skipped its trade agreement: hostile presence detected.");
                    if (agreementLedgerStarted)
                    {
                        EconomicLedgerService.CompleteAgreementRun(db, connection, transaction, galaxyID, agreementExturnID, planetID, port.portID, 0, 0, 0, "BLOCKED");
                    }
                }
                else
                {
                    // First sell production to the port, then use only the
                    // settled proceeds for configured purchases. Standard
                    // ports have guaranteed trade liquidity; capacity and
                    // direction are the only port-side settlement limits.
                    long creditsEarned = 0;
                    long creditsRemaining;
                    int goodsSold = 0;
                    int goodsPurchased = 0;
                    long traderPlayerID = GetTradeAgreementEconomicActorID(port);

                    int[] production = { totalFuelProduction, totalOrganicsProduction, totalEquipmentProduction };
                    int[] salePct = {
                        Math.Max(0, Math.Min(100, fuelTradePct)),
                        Math.Max(0, Math.Min(100, organicsTradePct)),
                        Math.Max(0, Math.Min(100, equipmentTradePct))
                    };
                    int[] marketTypes = { port.fuelMarketType, port.organicsMarketType, port.equipmentMarketType };
                    string[] goodsTypes = { "fuel", "organics", "equipment" };

                    for (int i = 0; i < 3; i++)
                    {
                        if (production[i] <= 0)
                        {
                            if (salePct[i] > 0)
                            {
                                int stored = i == 0 ? fuel : i == 1 ? organics : equipment;
                                int capacity = i == 0 ? planetClass.maxFuel : i == 1 ? planetClass.maxOrganics : planetClass.maxEquipment;
                                int assignedColonists = i == 0 ? colonistsOnFuel : i == 1 ? colonistsOnOrganics : colonistsOnEquipment;
                                string reason = assignedColonists <= 0 ? "NO_ASSIGNED_COLONISTS" : "NO_ACTUAL_PRODUCTION";
                                ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) agreement sale {goodsTypes[i]}: requested=0, accepted=0, stored={stored}, capacity={capacity}, assignedColonists={assignedColonists}, tradePct={salePct[i]}, reason={reason}.");
                            }
                            continue;
                        }

                        int rawRequestedQuantity = Convert.ToInt32(Math.Floor(production[i] * (salePct[i] / 100.0)));
                        int requestedQuantity = GetAgreementSaleRequest(galaxy, production[i], salePct[i], out bool limitedByConfiguration);
                        if (rawRequestedQuantity <= 0)
                        {
                            continue;
                        }

                        int quantityToSell = 0;
                        long totalSellPrice = 0;
                        long commission = 0;
                        string saleResult = "INVALID_MARKET_DIRECTION";
                        if (marketTypes[i] == Constants.MARKET_TYPE_BUY_FROM_PLAYER)
                        {
                            int amountOnPort = PortEconomy.GetCommodityInventory(port, goodsTypes[i]);
                            int maxOnPort = PortEconomy.GetCommodityCapacity(port, goodsTypes[i]);
                            int allocationLimit = requestedQuantity;
                            bool limitedByAllocation = false;
                            if (saleAllocations != null)
                            {
                                allocationLimit = saleAllocations.TryGetValue(goodsTypes[i], out int allocatedQuantity)
                                    ? Math.Max(0, allocatedQuantity)
                                    : 0;
                                limitedByAllocation = allocationLimit < requestedQuantity;
                            }
                            int planetInventory = i == 0 ? fuel : i == 1 ? organics : equipment;
                            quantityToSell = Math.Min(planetInventory, Math.Min(requestedQuantity, Math.Min(allocationLimit, Math.Max(0, maxOnPort - amountOnPort))));
                            saleResult = quantityToSell == rawRequestedQuantity
                                ? "FULL_FILL"
                                : quantityToSell == 0
                                    ? "NO_CAPACITY"
                                    : quantityToSell < requestedQuantity
                                        ? (limitedByAllocation ? "PROPORTIONAL_ALLOCATION_LIMIT" : "PORT_CAPACITY_LIMIT")
                                        : limitedByConfiguration
                                            ? "CONFIGURED_TRADE_LIMIT"
                                            : "PORT_CAPACITY_LIMIT";
                        }

                        if (quantityToSell > 0)
                        {
                            totalSellPrice = port.GetMarginalGoodsPrice(goodsTypes[i], quantityToSell, false);
                            if (i == 0)
                            {
                                fuel -= quantityToSell;
                                port.fuelOnPort += quantityToSell;
                            }
                            else if (i == 1)
                            {
                                organics -= quantityToSell;
                                port.organicsOnPort += quantityToSell;
                            }
                            else
                            {
                                equipment -= quantityToSell;
                                port.equipmentOnPort += quantityToSell;
                            }

                            creditsEarned += totalSellPrice;
                            goodsSold += quantityToSell;
                            commission = PortCommissionService.ApplyExternalCommission(
                                SectorumApp.Instance.galaxyManager,
                                galaxy,
                                port,
                                traderPlayerID,
                                totalSellPrice,
                                $"PLANET:{agreementExturnID}:{galaxyID}:{planetID}:{port.portID}:{goodsTypes[i]}:SALE",
                                "PLANET_SALE",
                                connection,
                                transaction);
                        }

                        if (connection != null && transaction != null)
                        {
                            EconomicLedgerService.RecordAgreementTrade(db, connection, transaction, galaxyID, agreementExturnID, planetID, port.portID, goodsTypes[i], "PLANET_SALE", rawRequestedQuantity, quantityToSell, totalSellPrice, commission, saleResult);
                        }
                        long averagePrice = quantityToSell > 0 ? totalSellPrice / quantityToSell : 0;
                        ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) agreement sale {goodsTypes[i]}: requested={rawRequestedQuantity}, accepted={quantityToSell}, unsold={rawRequestedQuantity - quantityToSell}, total={totalSellPrice}, average={averagePrice}, reason={saleResult}.");
                    }

                    int[] buyAllocations = { Math.Max(0, fuelBuyWeight), Math.Max(0, organicsBuyWeight), Math.Max(0, equipmentBuyWeight) };
                    long totalBuyWeight = 0;
                    if (!importAllocationIsPercentage)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            if (marketTypes[i] == Constants.MARKET_TYPE_SELL_TO_PLAYER)
                            {
                                totalBuyWeight += buyAllocations[i];
                            }
                        }
                    }

                    creditsRemaining = creditsEarned;
                    for (int i = 0; i < 3; i++)
                    {
                        if (marketTypes[i] != Constants.MARKET_TYPE_SELL_TO_PLAYER
                            || buyAllocations[i] <= 0
                            || (!importAllocationIsPercentage && totalBuyWeight <= 0))
                        {
                            continue;
                        }

                        long configuredBudget = importAllocationIsPercentage
                            ? Convert.ToInt64(Math.Floor(creditsEarned * (Math.Min(100, buyAllocations[i]) / 100m)))
                            : Convert.ToInt64(Math.Floor(creditsEarned * (buyAllocations[i] / (decimal)totalBuyWeight)));
                        long budget = Math.Min(creditsRemaining, configuredBudget);
                        int amountOnPort = PortEconomy.GetCommodityInventory(port, goodsTypes[i]);
                        int firstUnitPrice = Math.Max(1, PortEconomy.GetOneUnitPrice(galaxy, port, goodsTypes[i], true));
                        int requestedPurchase = Math.Min(amountOnPort, Convert.ToInt32(Math.Min(Int32.MaxValue, budget / firstUnitPrice)));
                        int quantityToBuy = requestedPurchase;

                        while (quantityToBuy > 0 && port.GetMarginalGoodsPrice(goodsTypes[i], quantityToBuy, true) > budget)
                        {
                            quantityToBuy--;
                        }

                        long totalPurchasePrice = 0;
                        long commission = 0;
                        if (quantityToBuy > 0)
                        {
                            totalPurchasePrice = port.GetMarginalGoodsPrice(goodsTypes[i], quantityToBuy, true);
                            if (i == 0)
                            {
                                fuel += quantityToBuy;
                                port.fuelOnPort -= quantityToBuy;
                            }
                            else if (i == 1)
                            {
                                organics += quantityToBuy;
                                port.organicsOnPort -= quantityToBuy;
                            }
                            else
                            {
                                equipment += quantityToBuy;
                                port.equipmentOnPort -= quantityToBuy;
                            }

                            creditsRemaining -= totalPurchasePrice;
                            goodsPurchased += quantityToBuy;
                            PortEconomy.AddRobbableCredits(galaxy, port, totalPurchasePrice, traderPlayerID);
                            commission = PortCommissionService.ApplyExternalCommission(
                                SectorumApp.Instance.galaxyManager,
                                galaxy,
                                port,
                                traderPlayerID,
                                totalPurchasePrice,
                                $"PLANET:{agreementExturnID}:{galaxyID}:{planetID}:{port.portID}:{goodsTypes[i]}:PURCHASE",
                                "PLANET_PURCHASE",
                                connection,
                                transaction);
                            ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) agreement purchase {goodsTypes[i]}: accepted={quantityToBuy}, total={totalPurchasePrice}, average={(totalPurchasePrice / quantityToBuy)}.");
                        }

                        string purchaseResult = quantityToBuy > 0
                            ? quantityToBuy == requestedPurchase ? "FULL_FILL" : "PURCHASE_BUDGET_LIMIT"
                            : creditsEarned <= 0
                                ? "NO_PROCEEDS"
                                : amountOnPort <= 0
                                    ? "PORT_INVENTORY_LIMIT"
                                    : "UNSPENT_PROCEEDS";
                        if (connection != null && transaction != null)
                        {
                            EconomicLedgerService.RecordAgreementTrade(db, connection, transaction, galaxyID, agreementExturnID, planetID, port.portID, goodsTypes[i], "PLANET_PURCHASE", requestedPurchase, quantityToBuy, totalPurchasePrice, commission, purchaseResult);
                        }
                        if (quantityToBuy == 0)
                        {
                            ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) agreement purchase {goodsTypes[i]}: accepted=0, total=0, reason={purchaseResult}.");
                        }
                    }

                    long creditsDeposited = Math.Max(0, creditsRemaining);
                    treasury += creditsDeposited;

                    tradeAgreementLastRun = true;
                    if (agreementLedgerStarted)
                    {
                        EconomicLedgerService.CompleteAgreementRun(db, connection, transaction, galaxyID, agreementExturnID, planetID, port.portID, goodsSold, goodsPurchased, creditsDeposited, "COMPLETED");
                    }
                    ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) in Sector {sectorNumber} completed its trade agreement: sold {goodsSold} goods, purchased {goodsPurchased} goods, deposited {creditsDeposited} credits.");
                }
            }
            else
            {
                tradeAgreementLastRun = false;
                if (tradeAgreementActive)
                {
                    String reason = port == null
                        ? "no port is present"
                        : port.portBuildDaysRemaining > 0
                            ? "the port is under construction"
                            : "the planet has no owner";
                    ExturnLogger.Log(galaxyID, $"Planet '{planetName}' (ID: {planetID}) in Sector {sectorNumber} skipped its trade agreement: {reason}.");
                }
                if (agreementLedgerStarted)
                {
                    EconomicLedgerService.CompleteAgreementRun(db, connection, transaction, galaxyID, agreementExturnID, planetID, port == null ? 0 : port.portID, 0, 0, 0, "SKIPPED");
                }
            }
        }

        private Player ResolveTradeAgreementOwner()
        {
            GalaxyManager gm = SectorumApp.Instance.galaxyManager;

            if (owningPlayerID > 0)
            {
                return gm.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID)
                    ?? gm.playerOps.GetPlayerFromDatabase(galaxyID, 0, owningPlayerID, "");
            }

            if (owningCorporationID > 0)
            {
                return gm.corpOps.GetCorporationPlayerListFromDatabase(galaxyID, owningCorporationID)
                    .FirstOrDefault(Player.IsRealPlayer);
            }

            return null;
        }

        private long GetTradeAgreementEconomicActorID(Port port)
        {
            if (owningPlayerID > 0)
            {
                return owningPlayerID;
            }

            if (owningCorporationID <= 0)
            {
                return 0;
            }

            List<Player> corporationPlayers = SectorumApp.Instance.galaxyManager.corpOps
                .GetCorporationPlayerListFromDatabase(galaxyID, owningCorporationID)
                .Where(Player.IsRealPlayer)
                .ToList();
            Player portOwner = corporationPlayers.FirstOrDefault(player => port != null && player.playerID == port.owningPlayerID);
            return portOwner != null
                ? portOwner.playerID
                : corporationPlayers.Select(player => player.playerID).DefaultIfEmpty(0).Min();
        }

        internal static int LimitTradeQuantityByCredits(int requestedQuantity, int goodsPrice, long availableCredits)
        {
            if (requestedQuantity <= 0 || goodsPrice <= 0 || availableCredits <= 0)
            {
                return 0;
            }

            long affordableQuantity = availableCredits / goodsPrice;
            return Convert.ToInt32(Math.Min(requestedQuantity, Math.Min(affordableQuantity, Int32.MaxValue)));
        }

        internal bool CanExecuteTradeAgreement(Port port)
        {
            bool hasTradeAgreementOwner = owningPlayerID != 0 || owningCorporationID != 0;
            return tradeAgreementActive
                && port != null
                && port.portBuildDaysRemaining == 0
                && hasTradeAgreementOwner;
        }

        public object Clone()
        {
            Planet planet = (Planet)MemberwiseClone();
            planet.planetClass = (PlanetClass)planetClass.Clone();

            planet.inventory = new List<Inventory>();

            foreach (Inventory inv in inventory)
            {
                planet.inventory.Add((Inventory)inv.Clone());
            }

            return planet;
        }

        public void PrepareForSerialization()
        {
            PrepareForSerialization(null);
        }

        public void PrepareForSerialization(Dictionary<long, Tuple<bool, int>> logoCache)
        {
            planetName = StringUtil.StrongEscape(planetName, false);
            owningPlayerName = StringUtil.StrongEscape(owningPlayerName, false);
            owningCorporationName = StringUtil.StrongEscape(owningCorporationName, false);

            if (owningCorporationID > 0)
            {
                if (logoCache != null && logoCache.ContainsKey(owningCorporationID))
                {
                    hasCustomLogo = logoCache[owningCorporationID].Item1;
                    customLogoRevision = logoCache[owningCorporationID].Item2;
                }
                else
                {
                    var result = Corporation.ResolveCorporationLogoData(owningCorporationID);
                    hasCustomLogo = result.Item1;
                    customLogoRevision = result.Item2;
                }
            }
        }

        public void CleanHiddenData(bool shipIsOnGround, bool hasPlanetScanner = false)
        {
            planetStatsHidden = false;

            // this is ALWAYS hidden
            citadelPassword = citadelPassword.Length > 0 ? "*****" : "";

            if (shipIsOnGround)
            {
                return;

                // for now, ships on ground can see EVERYTHING
            }

            bool scannerBlockedByPlanetaryShields = hasPlanetScanner && citadelLevel >= 5 && planetaryShields > 0;
            planetStatsHidden = !hasPlanetScanner || scannerBlockedByPlanetaryShields;

            if (hasPlanetScanner && !scannerBlockedByPlanetaryShields)
            {
                return;
            }

            colonistsOnFuel = 0;
            colonistsOnOrganics = 0;
            colonistsOnEquipment = 0;
            unassignedColonists = 0;

            fuel = 0;
            organics = 0;
            equipment = 0;
            fighters = 0;

            // citadelLevel is intentionally NOT cleared — it is observable from orbit and needed by spectrographic scanners
            planetaryShields = 0;
            treasury = 0;
            citadelUpgrading = false;
            citadelUpgradeDaysRemaining = 0.0;

            combatComputerPct = 0; // this is the fighter reaction pct (0 means all stay on ground at 3:1, 100 means all defend when ship enters sector at 2:1)
            ionCannonSectorPct = 0;
            ionCannonGroundPct = 0;

            fuelTradePct = 0;
            organicsTradePct = 0;
            equipmentTradePct = 0;
            tradeAgreementActive = false;

            inventory.Clear();
        }

        public int SimulateFighterProduction(Galaxy galaxy, double exturnPct)
        {
            if (citadelLevel < 2 || !fighterProductionEnabled)
            {
                return 0;
            }

            double birthRatePerPerson = galaxy.GetDoubleProperty("birthRatePerThousand", 18) / 1000.0;
            double deathRatePerPerson = galaxy.GetDoubleProperty("deathRatePerThousand", 8) / 1000.0;

            if (MedicalPopulationControlActive)
            {
                deathRatePerPerson *= .5;
            }

            double drFuel = deathRatePerPerson * GetDeathRateMultiplierForColonists(colonistsOnFuel, planetClass.maxColonistsForFuel);
            double drOrganics = deathRatePerPerson * GetDeathRateMultiplierForColonists(colonistsOnOrganics, planetClass.maxColonistsForOrganics);
            double drEquipment = deathRatePerPerson * GetDeathRateMultiplierForColonists(colonistsOnEquipment, planetClass.maxColonistsForEquipment);

            int simColonistsOnFuel = ApplyColonistBirthsAndDeaths(
                colonistsOnFuel,
                drFuel,
                birthRatePerPerson,
                exturnPct,
                GetOptimalColonistsForProduction(planetClass.colonistsNeededForFuel, planetClass.maxFuelProduction, planetClass.maxColonistsForFuel));

            int simColonistsOnOrganics = ApplyColonistBirthsAndDeaths(
                colonistsOnOrganics,
                drOrganics,
                birthRatePerPerson,
                exturnPct,
                GetOptimalColonistsForProduction(planetClass.colonistsNeededForOrganics, planetClass.maxOrganicsProduction, planetClass.maxColonistsForOrganics));

            int simColonistsOnEquipment = ApplyColonistBirthsAndDeaths(
                colonistsOnEquipment,
                drEquipment,
                birthRatePerPerson,
                exturnPct,
                GetOptimalColonistsForProduction(planetClass.colonistsNeededForEquipment, planetClass.maxEquipmentProduction, planetClass.maxColonistsForEquipment));

            return CalculateFighterProductionFromFigFactors(simColonistsOnFuel, simColonistsOnOrganics, simColonistsOnEquipment, exturnPct);
        }
    }
}
