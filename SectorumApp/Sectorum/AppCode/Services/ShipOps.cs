using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Web;
using System.Web.UI.WebControls;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using Sectorum;
using System.Drawing;

namespace Sectorum.Services
{
    public class ShipOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public ShipOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        private Player GetPlanetOwner(Galaxy galaxy, Planet planet)
        {
            if (galaxy == null || planet == null || planet.owningPlayerID <= 0)
            {
                return null;
            }

            Player owner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, planet.owningPlayerID);
            if (owner == null)
            {
                owner = galaxyManager.playerOps.GetPlayerFromDatabase(galaxy.galaxyID, 0, planet.owningPlayerID, "");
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

        private bool CanDisruptSectorItem(Galaxy galaxy, Player player, SectorItem sectorItem)
        {
            if (galaxy == null || galaxy.AllowsPvP() || player == null || sectorItem == null || sectorItem.owningPlayerID <= 0)
            {
                return true;
            }

            Player owner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, sectorItem.owningPlayerID);
            if (owner == null)
            {
                owner = galaxyManager.playerOps.GetPlayerFromDatabase(galaxy.galaxyID, 0, sectorItem.owningPlayerID, "");
            }

            return owner == null || Player.CanPlayerHarmPlayer(galaxy, player, owner);
        }

        public Dictionary<String, ShipClass> GetShipClasses(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            return gc?.shipClasses ?? new Dictionary<String, ShipClass>();
        }

        public List<Ship> GetPlayerShips(long galaxyID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player == null)
            {
                return new List<Ship>();
            }

            // Operations needs a current database snapshot, but it must not replace
            // live cached Ship instances while gameplay commands are using them.
            return GetPlayerShipsFromDatabase(galaxyID, player.playerID);
        }

        public void LoadPlayerShips(long galaxyID, Player player)
        {
            if (player != null)
            {
                foreach (Ship ship in GetPlayerShipsFromDatabase(galaxyID, player.playerID))
                {
                    player.ships[ship.shipID] = ship;
                }
            }
        }

        private List<Ship> GetPlayerShipsFromDatabase(long galaxyID, long playerID)
        {
            List<Ship> ships = new List<Ship>();

            DataTable dt = db.ExecuteStoredProcedure("GetPlayerShips", new Dictionary<String, dynamic>() {
             { "@GalaxyID", galaxyID },
             { "@PlayerID", playerID },
             { "@ShipID", 0 },
             { "@CloakedOnly", 0 },
            });

            GalaxyCache gc = galaxyManager.galaxyCaches[galaxyID];

            foreach (DataRow row in dt.Rows)
            {
                Ship ship = Ship.LoadShip(row);
                ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;
                LoadInventoryForShip(ship);
                ships.Add(ship);
            }

            return ships;
        }

        public void LoadInventoryForShip(Ship ship)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetInventoryForShip", new Dictionary<String, dynamic>() {
                        { "@ShipID", ship.shipID },
                    });

            ship.inventory.Clear();

            foreach (DataRow row in dt.Rows)
            {
                ship.inventory.Add(Inventory.LoadInventory(row));
            }
        }

        /// <summary>
        /// Loads inventory using an existing transaction to prevent deadlocks.
        /// </summary>
        public void LoadInventoryForShip(Ship ship, SqlConnection connection, SqlTransaction transaction)
        {
            DataTable dt = db.ExecuteSQL(connection, transaction, "EXEC GetInventoryForShip @ShipID", new Dictionary<String, object>() {
                        { "@ShipID", ship.shipID },
                    });

            ship.inventory.Clear();

            foreach (DataRow row in dt.Rows)
            {
                ship.inventory.Add(Inventory.LoadInventory(row));
            }
        }

        public List<Ship> GetAllShipsInCache(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            var sectorShips = gc.sectors.Values.SelectMany(sector => sector.ships);
            var playerShips = gc.playersByUserID.Values.SelectMany(player => player.ships.Values);

            return sectorShips.Concat(playerShips).ToList();
        }
        
        public List<Ship> GetCloakedShipsFromDatabase(long galaxyID)
        {
            List<Ship> ships = new List<Ship>();

            DataTable dt = db.ExecuteStoredProcedure("GetPlayerShips", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@PlayerID", 0 },
                 { "@ShipID", 0 },
                 { "@CloakedOnly", 1 },
                });

            foreach (DataRow row in dt.Rows)
            {
                Ship ship = Ship.LoadShip(row);
                GalaxyCache gc = galaxyManager.galaxyCaches[galaxyID];
                ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;

                ships.Add(ship);
            }

            return ships;
        }

        public String ClearShipPassword(long galaxyID, long playerID, long shipID, SectorumUser user)
        {
            if (user != null && user.isAdmin)
            {
                Player player = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, playerID);
                Ship ship = player.GetShip(shipID);

                if (ship != null)
                {
                    ship.password = "";
                    Ship.SaveShip(ship);
                    return ProtocolCodes.SUCCESS;
                }
            }
            return ProtocolCodes.FAILURE;
        }

        public void SetShipName(long galaxyID, long playerID, long shipID, String shipName)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, playerID);

            Ship ship = player.GetShip(shipID);

            if (ship != null)
            {
                ship.shipName = shipName;
                ship.UpdateConsistencyCheck();
                Ship.SaveShip(ship);
            }
        }

        /// <summary>
        /// Generic handler for NPC interactions with players.
        /// Handles common patterns: player existence check, cooldown validation, ship finding, and random chance.
        /// </summary>
        /// <param name="galaxyID">The galaxy ID</param>
        /// <param name="sector">The sector to check</param>
        /// <param name="playerShip">The player's ship</param>
        /// <param name="npcPlayerName">The NPC player's name (e.g., Constants.KAREN_NAME)</param>
        /// <param name="npcShipName">The NPC ship's name (e.g., Constants.KAREN_SHIP_NAME)</param>
        /// <param name="cooldownMinutes">Cooldown duration in minutes</param>
        /// <param name="cooldownDictionary">Dictionary tracking last interaction times per player</param>
        /// <param name="forceFlag">Debug flag to force interaction (bypasses cooldown and random chance)</param>
        /// <param name="interactionChancePercent">Percentage chance for interaction (0-100)</param>
        /// <param name="onInteraction">Action to execute when interaction occurs (receives npcShip, npcPlayer, random instance)</param>
        /// <returns>True if interaction occurred, false otherwise</returns>
        private bool CheckForNPCInteraction(
            long galaxyID,
            Sector sector,
            Ship playerShip,
            string npcPlayerName,
            string npcShipName,
            int cooldownMinutes,
            Dictionary<long, DateTime> cooldownDictionary,
            bool forceFlag,
            int interactionChancePercent,
            Action<Ship, Player, Random> onInteraction)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            // Check if NPC is enabled (admin toggle via player.active flag)
            Player npcPlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, npcPlayerName);
            if (npcPlayer == null || !npcPlayer.active)
            {
                return false; // NPC is disabled or doesn't exist
            }

            // Check cooldown (unless debug override)
            if (!forceFlag && cooldownDictionary.ContainsKey(playerShip.owningPlayerID))
            {
                DateTime lastInteraction = cooldownDictionary[playerShip.owningPlayerID];
                if ((DateTime.Now - lastInteraction).TotalMinutes < cooldownMinutes)
                {
                    return false; // Still in cooldown
                }
            }

            // Get ships in sector to check for NPC
            List<Ship> shipsInSector = sector.GetShipsInSector(false, false, true, false, true);

            foreach (Ship sectorShip in shipsInSector)
            {
                // Check if this is the NPC's ship (by ship name)
                if (sectorShip.shipName == npcShipName
                    && sectorShip.IsOperationalNpcShipFor(npcPlayer)
                    && sectorShip.owningPlayerID != playerShip.owningPlayerID)
                {
                    // Random chance to interact (unless debug override)
                    Random rnd = SectorumApp.Instance.GetRandom();
                    if (forceFlag || rnd.Next(100) < interactionChancePercent)
                    {
                        // Execute the specific interaction behavior
                        onInteraction(sectorShip, npcPlayer, rnd);
                        
                        // Record the interaction time for cooldown
                        cooldownDictionary[playerShip.owningPlayerID] = DateTime.Now;
                        return true;
                    }
                    break;
                }
            }

            return false;
        }

        /// <summary>
        /// Checks if Karen is in the sector and hails the player with a random ridiculous message.
        /// Karen has a chance to hail players when they enter her sector.
        /// Includes a cooldown to prevent repeat hails in short time spans.
        /// Admin toggle: Set Karen's player.active = false to disable hails.
        /// Debug: Set forceKarenHail = true in gc to always hail (for testing).
        /// </summary>
        public void CheckForKarenHail(long galaxyID, Sector sector, Ship playerShip)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            CheckForNPCInteraction(
                galaxyID,
                sector,
                playerShip,
                Constants.KAREN_NAME,
                Constants.KAREN_SHIP_NAME,
                cooldownMinutes: 10,
                cooldownDictionary: gc.lastKarenHail,
                forceFlag: gc.forceKarenHail,
                interactionChancePercent: 70,
                onInteraction: (karenShip, karenPlayer, rnd) =>
                {
                    galaxyManager.communicationsOps.SendKarenHail(galaxyID, karenShip, playerShip);
                }
            );
        }

        /// <summary>
        /// Checks if Scraps (Service Drone Theta) is in the sector and "repairs" the player's ship.
        /// 75% chance to add shields, 25% chance to damage shields (he's malfunctioning).
        /// 30-minute cooldown between interactions.
        /// Admin toggle: Set Scraps' player.active = false to disable interactions.
        /// Debug: Set forceScrapsInteraction = true in gc to always interact (for testing).
        /// </summary>
        public void CheckForScrapsInteraction(long galaxyID, Sector sector, Ship playerShip)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = gc.galaxy;

            CheckForNPCInteraction(
                galaxyID,
                sector,
                playerShip,
                Constants.SCRAPS_NAME,
                Constants.SCRAPS_SHIP_NAME,
                cooldownMinutes: 30,
                cooldownDictionary: gc.lastScrapsInteraction,
                forceFlag: gc.forceScrapsInteraction,
                interactionChancePercent: 70,
                onInteraction: (scrapsShip, scrapsPlayer, rnd) =>
                {
                    // Determine if repair (75%) or damage (25%)
                    bool isRepair = rnd.Next(100) < 75;
                    int shieldChange = 0;

                    if (isRepair)
                    {
                        // Add 10% of max shields
                        int maxShields = playerShip.shipClass.maxShields;
                        shieldChange = Convert.ToInt32(maxShields * 0.10);
                        playerShip.shields = Math.Min(playerShip.shields + shieldChange, maxShields);
                    }
                    else
                    {
                        // Damage 5% of current shields
                        shieldChange = Convert.ToInt32(playerShip.shields * 0.05);
                        playerShip.shields = Math.Max(playerShip.shields - shieldChange, 0);
                    }

                    Ship.SaveShip(playerShip);

                    // Tell the client its ship has changed so it can update shields/UI properly
                    Message changedMsg = new Message(galaxyID, 0, playerShip.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "shipchanged");
                    changedMsg.shipID = playerShip.shipID;
                    changedMsg.sectorNumber = playerShip.currentSectorNumber ?? 0;
                    SectorumApp.Instance.galaxyManager.messenger.SendPlayerMessage(galaxyID, playerShip.owningPlayerID, changedMsg);

                    // Send the hail message
                    galaxyManager.communicationsOps.SendScrapsHail(galaxyID, scrapsShip, playerShip, isRepair, shieldChange);

                    // Warp Scraps to an adjacent Ring 0 sector after interaction
                    List<Warp> adjacentWarps = sector.warps.Where(w => w.warpType == Constants.WARP_TYPE_STANDARD).ToList();
                    if (adjacentWarps.Count > 0)
                    {
                        // Filter to Ring 0 sectors only
                        List<int> ring0AdjacentSectors = new List<int>();
                        foreach (Warp w in adjacentWarps)
                        {
                            Sector targetSector = galaxyManager.sectorOps.GetSector(galaxyID, w.sectorNumberTo);
                            if (targetSector != null && targetSector.ring == 0)
                            {
                                ring0AdjacentSectors.Add(w.sectorNumberTo);
                            }
                        }

                        if (ring0AdjacentSectors.Count > 0)
                        {
                            int targetSectorNumber = ring0AdjacentSectors[rnd.Next(ring0AdjacentSectors.Count)];
                            scrapsShip.lastLocationType = LocationType.Core; scrapsShip.lastSectorNumber = scrapsShip.currentSectorNumber;
                            scrapsShip.locationType = LocationType.Core; scrapsShip.currentSectorNumber = targetSectorNumber;
                            Ship.SaveShip(scrapsShip);

                            // Update Scraps player's sector too
                            scrapsPlayer.lastLocationType = LocationType.Core; scrapsPlayer.lastSectorNumber = scrapsPlayer.currentSectorNumber;
                            scrapsPlayer.locationType = LocationType.Core; scrapsPlayer.currentSectorNumber = targetSectorNumber;
                            Player.SavePlayer(scrapsPlayer);
                        }
                    }
                }
            );
        }

        /// <summary>
        /// Checks if Tinfoil Tom is in the sector and hails the player.
        /// Tom has a chance to hail players when they enter his sector.
        /// </summary>
        public void CheckForTomInteraction(long galaxyID, Sector sector, Ship playerShip)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            CheckForNPCInteraction(
                galaxyID,
                sector,
                playerShip,
                Constants.TOM_NAME,
                Constants.TOM_SHIP_NAME,
                cooldownMinutes: 10,
                cooldownDictionary: gc.lastTomInteraction,
                forceFlag: gc.forceTomInteraction,
                interactionChancePercent: 70,
                onInteraction: (tomShip, tomPlayer, rnd) =>
                {
                    galaxyManager.communicationsOps.SendTomHail(galaxyID, tomShip, playerShip);
                }
            );
        }

        /// <summary>
        /// Checks if Blorp is in the sector and hails the player.
        /// Blorp has a chance to hail players and give them a bumper sticker souvenir.
        /// </summary>
        public void CheckForBlorpInteraction(long galaxyID, Sector sector, Ship playerShip)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            CheckForNPCInteraction(
                galaxyID,
                sector,
                playerShip,
                Constants.BLORP_NAME,
                Constants.BLORP_SHIP_NAME,
                cooldownMinutes: 10,
                cooldownDictionary: gc.lastBlorpInteraction,
                forceFlag: gc.forceBlorpInteraction,
                interactionChancePercent: 70,
                onInteraction: (blorpShip, blorpPlayer, rnd) =>
                {
                    // Send the hail
                    galaxyManager.communicationsOps.SendBlorpHail(galaxyID, blorpShip, playerShip);

                    // Drop the souvenir
                    Inventory inv = Inventory.CreateInventory("itemBumperStickerSol", galaxyID, playerShip.shipID, 0, 0, playerShip.owningPlayerID, "", false);
                    Inventory.SaveInventory(inv);
                    playerShip.inventory.Add(inv);
                }
            );
        }

        public String DoBattleInProgressCheck(long galaxyID, long playerID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (galaxyCache.playersInBattle.ContainsKey(playerID))
            {
                DateTime battleDate = galaxyCache.playersInBattle[playerID];

                if ((DateTime.Now - battleDate).TotalSeconds >= 5.0)
                {
                    galaxyCache.playersInBattle.Remove(playerID);
                }
                else
                {
                    return ProtocolCodes.IN_BATTLE;
                }
            }

            return "";
        }

        #region MoveShip Helper Methods

        /// <summary>
        /// Validates preconditions for moving a ship. Returns an error string if invalid, empty string if valid.
        /// </summary>
        private String ValidateMoveRequest(Ship ship, Player player, long galaxyID, int toSn, bool usingWormDrive, bool usingAutopilot, bool usingCompass, String preferredPath)
        {
            if (usingWormDrive && (preferredPath == "NONE" || preferredPath == "" || !ship.HasWormDrive || ship.IsTowingShip))
            {
                return ProtocolCodes.FAILURE;
            }

            if (usingAutopilot && (preferredPath == "NONE" || preferredPath == ""))
            {
                return ProtocolCodes.FAILURE;
            }

            if (ship.currentPlanetID > 0 || ship.currentPortID > 0 || ship.IsBeingTowed)
            {
                return ProtocolCodes.FAILURE;
            }

            if (usingCompass && (ship.IsTowingShip || ship.IsBeingTowed))
            {
                return ProtocolCodes.FAILURE;
            }

            if (usingCompass)
            {
                if (!ship.ShipHasInventory("artifactCelestialCompass", false))
                {
                    return ProtocolCodes.FAILURE;
                }

                if (player.visitedSectorData == null || !player.visitedSectorDataLoaded)
                {
                    galaxyManager.playerOps.GetVisitedSectorDataDictionary(galaxyID, player);
                }

                if (!player.visitedSectorData.ContainsKey(toSn))
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            if (DoBattleInProgressCheck(galaxyID, player.playerID) != "")
            {
                return ProtocolCodes.IN_BATTLE;
            }

            if (ship == null || player.currentShipID != ship.shipID)
            {
                return ProtocolCodes.FAILURE;
            }

            return "";
        }

        /// <summary>
        /// Processes tractor beam effects from planets in the current sector.
        /// Returns a tuple with: (tractorReport, wasPlayerFrozen, shipActionResult if destroyed/disabled)
        /// </summary>
        private (String tractorReport, bool playerFrozen, ShipActionResult sar) ProcessTractorBeamEffects(
            Galaxy galaxy, Player player, Ship ship, Sector currentSector, ShipActionResult sar)
        {
            String tractorBeamResults = "";
            bool playerFrozenFromTractorBeam = false;

            String shipDestroyedPlayerKilledReport = "\n--- SHIP DESTROYED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
            String shipDestroyedPlayerPoddedReport = "\n--- SHIP DESTROYED! BUT YOU ESCAPE IN AN ESCAPE POD!";
            String shipDisabledPlayerKilledReport = "\n--- SHIP DISABLED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
            String shipDisabledPlayerPoddedReport = "\n--- SHIP DISABLED! BUT YOU ESCAPE IN AN ESCAPE POD!";

            // First see if a planet freezes the ship
            foreach (Planet planet in currentSector.planets)
            {
                if (planet.citadelLevel >= 6 && planet.tractorBeamEnabled && planet.fuel >= 500)
                {
                    if (planet.owningPlayerID != player.playerID && (planet.owningCorporationID == 0 || planet.owningCorporationID != player.corporationID) && CanPlanetAssetHarmPlayer(galaxy, planet, player))
                    {
                        tractorBeamResults += "\nTRACTOR BEAM (" + planet.planetName + ") KEEPS SHIP FROM MOVING!";
                        planet.fuel -= 500;
                        playerFrozenFromTractorBeam = true;
                        Planet.SavePlanet(planet);
                        break;
                    }
                }
            }

            // Second (if frozen), all planets can fire
            if (playerFrozenFromTractorBeam)
            {
                foreach (Planet planet in currentSector.planets)
                {
                    if (planet.owningPlayerID != player.playerID && (planet.owningCorporationID == 0 || planet.owningCorporationID != player.corporationID) && CanPlanetAssetHarmPlayer(galaxy, planet, player))
                    {
                        double fuelPerShot = galaxy.GetDoubleProperty("ionCannonFuelPerAtmosphericShot");
                        int damageToDeliver = Convert.ToInt32(Math.Floor((planet.fuel * (planet.ionCannonSectorPct / 100.0)) / fuelPerShot));
                        int fuelToSpend = Convert.ToInt32(damageToDeliver * fuelPerShot);

                        if (planet.PlanetHasInventory("artifactSolarMatrix", false))
                        {
                            fuelToSpend = Convert.ToInt32(fuelToSpend * 0.75);
                        }

                        if (planet.citadelLevel >= 3 && planet.fuel >= fuelToSpend && damageToDeliver > 0)
                        {
                            planet.fuel -= fuelToSpend;
                            Planet.SavePlanet(planet);

                            DamageAssignmentResult ionCannonDAR = ship.AssignDamage(damageToDeliver, galaxy.GetIntProperty("disableShipThreshold"));
                            if (ionCannonDAR.shipDestroyed)
                            {
                                ship.destroyed = true;
                            }
                            else if (ionCannonDAR.shipDisabled)
                            {
                                ship.disabled = true;
                            }

                            tractorBeamResults += "\n--- ION CANNON (" + planet.planetName.ToUpper() + ") DOES " + damageToDeliver + " DAMAGE! SHIP LOSES " + ionCannonDAR.fightersLost + " FIGHTERS AND " + ionCannonDAR.shieldsLost + " SHIELDS!";

                            if (ship.destroyed || ship.disabled)
                            {
                                sar.destroyed = ship.destroyed;
                                sar.disabled = ship.disabled;

                                if (ship.HasEscapePod)
                                {
                                    sar.podded = true;
                                    tractorBeamResults += ship.destroyed ? shipDestroyedPlayerPoddedReport : shipDisabledPlayerPoddedReport;
                                }
                                else
                                {
                                    sar.killed = true;
                                    tractorBeamResults += ship.destroyed ? shipDestroyedPlayerKilledReport : shipDisabledPlayerKilledReport;
                                }

                                player.DoShipDestroyedOrDisabled(galaxy, ship, ship.disabled, false, "", planet.owningPlayerID, "TRACTOR BEAM - ION CANNON DAMAGE");

                                return (tractorBeamResults, playerFrozenFromTractorBeam, sar);
                            }
                        }
                        else
                        {
                            tractorBeamResults += "\n--- ION CANNON (" + planet.planetName.ToUpper() + ") DOES NOT HAVE ENOUGH FUEL AND TAKES 0 SHOTS!";
                        }
                    }
                }
            }

            return (tractorBeamResults, playerFrozenFromTractorBeam, sar);
        }

        /// <summary>
        /// Calculates the fuel cost for a move, factoring in worm drive, crew, and artifacts.
        /// </summary>
        private int CalculateFuelCost(Ship ship, Galaxy galaxy, bool usingWormDrive, int pathLength)
        {
            int fuelNeeded = usingWormDrive ? (pathLength * galaxy.GetIntProperty("fuelPerWormDriveJump")) : 0;

            if (ship.ShipHasInventory("crewNavigator", false))
            {
                fuelNeeded = Convert.ToInt32(fuelNeeded * .5);
            }

            if (ship.ShipHasInventory("artifactNebularPrism", false))
            {
                fuelNeeded = Convert.ToInt32(fuelNeeded * .5);
            }

            return fuelNeeded;
        }

        /// <summary>
        /// Executes the movement phase - updates sector counts, player/ship positions, fuel, and handles artifact effects.
        /// </summary>
        private void ExecuteMove(GalaxyCache galaxyCache, Galaxy galaxy, Player player, Ship ship,
            Sector currentSector, Sector toSector, int toSn, int turnsNeeded, int fuelNeeded,
            bool gravitySpherePresent, bool quantumKeyPresent, List<Ship> otherShipsInSector)
        {
            currentSector.lastScanShipCount--;

            if (toSector.lastScanShipCount == -1)
            {
                toSector.lastScanShipCount = 0;
            }
            toSector.lastScanShipCount++;

            player.turnsLeft -= turnsNeeded;
            player.lastLocationType = LocationType.Core; player.lastSectorNumber = player.currentSectorNumber;
            player.locationType = LocationType.Core; player.currentSectorNumber = toSn;
            ship.lastLocationType = LocationType.Core; ship.lastSectorNumber = ship.currentSectorNumber;
            ship.locationType = LocationType.Core; ship.currentSectorNumber = toSn;
            ship.landingReport = "";
            ship.fuelHolds -= fuelNeeded;

            if (toSector.IsImperialSpace || toSector.safeZone)
            {
                ship.stealthModeEnabled = false;
            }

            if (ship.stealthModeEnabled)
            {
                if (ship.fuelHolds < galaxy.GetIntProperty("stealthMovementFuelCost"))
                {
                    ship.stealthModeEnabled = false;
                }
                else
                {
                    ship.fuelHolds -= galaxy.GetIntProperty("stealthMovementFuelCost");
                }
            }

            // Apply gravity sphere effect
            if (gravitySpherePresent)
            {
                ship.fuelHolds -= Convert.ToInt32(Math.Floor(ship.fuelHolds * .25));
            }

            // Apply quantum key effect
            if (quantumKeyPresent)
            {
                int amtStolen = Convert.ToInt32(Math.Floor(ship.credits * .25));
                ship.credits -= amtStolen;

                List<Ship> quantumKeyShips = otherShipsInSector.Where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != ship.owningPlayerID && (ship.owningCorporationID == 0 || s.owningCorporationID != ship.owningCorporationID) && s.ShipHasInventory("artifactQuantumKey", false)).ToList();

                foreach (Ship qkShip in quantumKeyShips)
                {
                    qkShip.credits += amtStolen;
                    Ship.SaveShip(qkShip);

                    Message qkMsg = new Message(galaxyCache.galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_SECTOR, "shipcreditschanged");
                    qkMsg.shipID = qkShip.shipID;
                    qkMsg.sectorNumber = qkShip.currentSectorNumber ?? 0;
                    qkMsg.quantity = amtStolen;
                    galaxyManager.messenger.SendPlayerMessage(galaxyCache.galaxy.galaxyID, qkShip.owningPlayerID, qkMsg);

                    galaxyManager.AddGalaxyLogEntry(galaxyCache.galaxy.galaxyID, qkShip.owningPlayerID, false, qkShip.shipName + " uses its Quantum Key to steal " + amtStolen + " credits from " + ship.shipName + ".");
                    string victimMessage = qkShip.shipName + " used its Quantum Key to steal " + amtStolen + " credits from " + ship.shipName + ".";
                    galaxyManager.AddGalaxyLogEntry(galaxyCache.galaxy.galaxyID, ship.owningPlayerID, true, victimMessage, showAtLogin: true);

                    Message victimAlert = new Message(galaxyCache.galaxy.galaxyID, qkShip.owningPlayerID, ship.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "alert");
                    victimAlert.text = victimMessage;
                    galaxyManager.messenger.SendPlayerMessage(galaxyCache.galaxy.galaxyID, ship.owningPlayerID, victimAlert, true);

                    Player qkPlayer = galaxyCache.playersByUserID.Values.Where((p) => p.playerID == qkShip.owningPlayerID).FirstOrDefault();
                    if (qkPlayer != null && qkPlayer.ships.TryGetValue(qkShip.shipID, out Ship qkShip2))
                    {
                        qkShip2.credits += amtStolen;
                    }
                }
            }
        }

        /// <summary>
        /// Handles the sector entry phase including worm drive hazards, visited data updates, tracker updates,
        /// quest updates, and entry phase execution.
        /// </summary>
        private String HandleSectorEntry(long galaxyID, Galaxy galaxy, GalaxyCache galaxyCache, Player player, Ship ship,
            Sector currentSector, int startSector, bool usingWormDrive, String tractorBeamResults, ShipActionResult sar, SectorumUser user)
        {
            // Make sector eligible for ex-turn if not already
            if (!currentSector.eligibleForExTurn)
            {
                currentSector.eligibleForExTurn = true;
                Sector.SaveSector(currentSector);
            }

            // Check for worm drive entry hazards
            if (usingWormDrive)
            {
                bool navigatorPresent = ship.ShipHasInventory("crewNavigator", false);
                bool fighterBeaconPresent = currentSector.DoesPlayerHaveFighterBeaconInSector(player);
                bool goodPlayerInImperialSpace = player.IsGood && currentSector.IsImperialSpace;

                if (!navigatorPresent && !fighterBeaconPresent && !goodPlayerInImperialSpace)
                {
                    if (currentSector.IsThereEnemyPresenceForPlayer(player.playerID, player.corporationID, true, true))
                    {
                        player.DoShipDestroyedOrDisabled(galaxy, ship, false, true, "", 0, "BLIND JUMP INTO NAVIGATIONAL HAZARDS", true, startSector);

                        sar.destroyed = true;
                        sar.podded = ship.HasEscapePod;
                        sar.killed = !ship.HasEscapePod;

                        String result = "WARPING TO SECTOR #" + currentSector.sectorNumber + ":\n\n1. BLIND JUMP!\n2. NAVIGATIONAL HAZARDS FOUND!" + (ship.HasEscapePod ? "\n--- SHIP DESTROYED! BUT YOU ESCAPE IN AN ESCAPE POD!" : "\n--- SHIP DESTROYED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!");

                        return tractorBeamResults + result + Constants.TW_SEPARATOR + sar.ToJson();
                    }
                }
            }

            Player.SavePlayer(player);

            // Update visited sector data
            galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, currentSector);

            // Handle tracker updates
            if (ship.trackerAttached)
            {
                if (ship.trackerOwningCorporationID > 0)
                {
                    List<Player> corpPlayers = galaxyManager.corpOps.GetCorporationPlayerListFromDatabase(galaxyID, ship.trackerOwningCorporationID);

                    foreach (Player trackingPlayer in corpPlayers)
                    {
                        galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, trackingPlayer, currentSector);

                        Message trackerMsg = new Message(galaxyID, 0, trackingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newvisitedsector");
                        trackerMsg.sectorNumber = currentSector.sectorNumber;
                        galaxyManager.messenger.SendPlayerMessage(galaxyID, trackingPlayer.playerID, trackerMsg);
                    }
                }
                else if (ship.trackerOwningPlayerID > 0)
                {
                    Player trackingPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, ship.trackerOwningPlayerID);
                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, trackingPlayer, currentSector);

                    Message trackerMsg = new Message(galaxyID, 0, trackingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newvisitedsector");
                    trackerMsg.sectorNumber = currentSector.sectorNumber;
                    galaxyManager.messenger.SendPlayerMessage(galaxyID, trackingPlayer.playerID, trackerMsg);
                }
            }

            // Quest update
            sar.cargoCacheRetrieved = app.galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "moveintosector", player, null, null, currentSector, ship, user, galaxyManager);

            // Execute the sector entry phase
            String entryResult = tractorBeamResults + currentSector.DoShipSectorEntryPhase(galaxy, player, ship, 0, "", "", usingWormDrive, sar);
            sar.turnsLeft = player.turnsLeft;
            sar.fuelHolds = ship.fuelHolds;
            sar.sectorEntryStatus = ship.sectorEntryStatus;
            sar.stoppingSector = currentSector.sectorNumber;

            // Check for homeworld visits
            string discoveredHomeworldKey = player.RecordHomeworldVisit(
                currentSector,
                galaxyManager.GetGalaxyCache(galaxyID).alienClasses.Values);
            if (!String.IsNullOrWhiteSpace(discoveredHomeworldKey))
            {
                sar.discoveredHomeworldKey = discoveredHomeworldKey;
                Player.SavePlayer(player);
            }

            entryResult += Constants.TW_SEPARATOR + sar.ToJson(true);
            ship.sectorEntryReport = entryResult;
            Ship.SaveShip(ship);

            if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR)
            {
                CheckForKarenHail(galaxyID, currentSector, ship);
                CheckForScrapsInteraction(galaxyID, currentSector, ship);
                CheckForTomInteraction(galaxyID, currentSector, ship);
                CheckForBlorpInteraction(galaxyID, currentSector, ship);
            }

            // Handle towed ship movement
            if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR && ship.IsTowingShip)
            {
                FinishTowedShipMove(ship, galaxy, currentSector);
            }

            return entryResult;
        }

        #endregion

        public String MoveShip(long galaxyID, long shipID, int toSn, bool usingWormDrive, bool usingAutopilot, String preferredPath, String autopilotMode, bool usingCompass, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Ship ship = player.ships[shipID];

            // Validate move request
            String validationResult = ValidateMoveRequest(ship, player, galaxyID, toSn, usingWormDrive, usingAutopilot, usingCompass, preferredPath);
            if (validationResult != "")
            {
                return validationResult;
            }

            int turnsNeeded = ship.IsTowingShip ? ship.TurnsPerWarpWithTow : (ship.shipClass.turnsPerWarp + (ship.ShipHasInventory("crewChiefEngineer", false) ? -1 : 0) + (ship.ShipHasInventory("artifactNebularPrism", false) ? -1 : 0));

            List<int> wormAutoPathArr = new List<int>();
            if ((usingWormDrive || usingAutopilot) && preferredPath != null && preferredPath.Length > 0 && preferredPath != "NONE")
            {
                string[] paths = preferredPath.Split('_');

                foreach (String s in paths)
                {
                    int sn = 0;

                    if (int.TryParse(s, out sn))
                    {
                        wormAutoPathArr.Add(sn);
                    }
                    else
                    {
                        return ProtocolCodes.FAILURE;
                    }
                }

                // now that we have a path, let's validate it
                bool pathValid = true;
                Sector pathSector = app.galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);
                foreach (int sn in wormAutoPathArr)
                {
                    if (pathSector.HasWarp(sn, ship.HasQuantumTunneler))
                    {
                        pathSector = app.galaxyManager.sectorOps.GetSector(galaxyID, sn);
                    }
                    else
                    {
                        pathValid = false;
                        break;
                    }
                }

                if (!pathValid)
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            if ((usingWormDrive || usingAutopilot) && wormAutoPathArr.Count == 0)
            {
                return ProtocolCodes.FAILURE;
            }

            int fuelNeeded = CalculateFuelCost(ship, galaxy, usingWormDrive, wormAutoPathArr.Count);
                

            if (player.turnsLeft >= turnsNeeded && ship.fuelHolds >= fuelNeeded)
            {
                ShipActionResult sar = new ShipActionResult(ship.shipID, ship.currentSectorNumber ?? 0);

                Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);
                int startSector = currentSector.sectorNumber;

                List<Ship> otherShipsInSector = currentSector.GetShipsInSector(true, true, true, false);

                bool gravitySpherePresent = otherShipsInSector.Where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != ship.owningPlayerID && s.ShipHasInventory("artifactGravitySphere", false)).ToList().Count > 0;
                bool quantumKeyPresent = otherShipsInSector.Where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != ship.owningPlayerID && (ship.owningCorporationID == 0 || s.owningCorporationID != ship.owningCorporationID) && s.ShipHasInventory("artifactQuantumKey", false)).ToList().Count > 0;

                // Process tractor beam effects
                var tractorResult = ProcessTractorBeamEffects(galaxy, player, ship, currentSector, sar);
                String tractorBeamResults = tractorResult.tractorReport;
                bool playerFrozenFromTractorBeam = tractorResult.playerFrozen;
                sar = tractorResult.sar;

                // If ship was destroyed/disabled by tractor beam, return now
                if (ship.destroyed || ship.disabled)
                {
                    return tractorBeamResults + Constants.TW_SEPARATOR + sar.ToJson();
                }

                if (playerFrozenFromTractorBeam)
                {
                    // Surviving ion-cannon damage must be committed even though the move itself is rejected.
                    Ship.SaveShip(ship);
                    sar.actionTerminated = true;
                    return tractorBeamResults + Constants.TW_SEPARATOR + sar.ToJson(true);
                }

                if (currentSector.HasWarp(toSn, ship.HasQuantumTunneler) || usingWormDrive || usingCompass)
                {
                    Sector toSector = galaxyManager.sectorOps.GetSector(galaxyID, toSn);

                    // Execute the move
                    ExecuteMove(galaxyCache, galaxy, player, ship, currentSector, toSector, toSn, turnsNeeded, fuelNeeded, gravitySpherePresent, quantumKeyPresent, otherShipsInSector);

                    // The currentSector now becomes the toSector for entry phase
                    currentSector = toSector;

                    // Handle sector entry
                    String entryResult = HandleSectorEntry(galaxyID, galaxy, galaxyCache, player, ship, currentSector, startSector, usingWormDrive, tractorBeamResults, sar, user);

                    // Check if ship was destroyed during entry
                    if (ship.destroyed || ship.disabled)
                    {
                        return entryResult;
                    }

                    // Handle autopilot continuation
                    if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR && usingAutopilot)
                    {
                        if (wormAutoPathArr[0] == currentSector.sectorNumber)
                        {
                            wormAutoPathArr.RemoveAt(0);

                            if (wormAutoPathArr.Count == 0)
                            {
                                return entryResult; // we reached our final sector
                            }
                            else
                            {
                                // Neither standard nor express should skip over hostile stuff
                                if (currentSector.IsThereEnemyPresenceForPlayer(player.playerID, player.corporationID, true, true))
                                {
                                    return entryResult;
                                }

                                if (autopilotMode == "standard")
                                {
                                    if (currentSector.planets.Count > 0)
                                    {
                                        return entryResult;
                                    }

                                    if (currentSector.hasPort)
                                    {
                                        return entryResult;
                                    }

                                    List<Ship> currentSectorShips = currentSector.GetShipsInSector(true, true, true, true, true);

                                    foreach (Ship css in currentSectorShips)
                                    {
                                        if (css.owningPlayerID != player.playerID || (css.owningCorporationID > 0 && css.owningCorporationID != player.corporationID))
                                        {
                                            return entryResult;
                                        }
                                    }
                                }

                                return MoveShip(galaxyID, shipID, wormAutoPathArr[0], false, true, string.Join("_", wormAutoPathArr), autopilotMode, usingCompass, user);
                            }
                        }
                        else
                        {
                            return ProtocolCodes.FAILURE;
                        }
                    }
                    else
                    {
                        return entryResult;
                    }
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }
            }
            else
            {
                if (player.turnsLeft < turnsNeeded)
                {
                    return ProtocolCodes.NOT_ENOUGH_TURNS;
                }
                else
                {
                    return ProtocolCodes.NOT_ENOUGH_FUEL;
                }
            }
        }

        public String ContinueShipMove(long galaxyID, long shipID, int toSN, int startStatus, String stepAction, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, toSN);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID && !ship.IsBeingTowed)
                {
                    ShipActionResult sar = new ShipActionResult(ship.shipID, ship.currentSectorNumber ?? 0);

                    String entryResult = sector.DoShipSectorEntryPhase(galaxy, player, ship, ship.sectorEntryStatus, ship.sectorEntryReport, stepAction, false, sar);
                    sar.sectorEntryStatus = ship.sectorEntryStatus;
                    sar.stoppingSector = ship.currentSectorNumber ?? 0;

                    entryResult += Constants.TW_SEPARATOR + sar.ToJson();

                    if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR && ship.IsTowingShip)
                    {
                        // we successfully entered the sector (there may be info displayed, but we lived an are in the sector with no further choices to be made)
                        FinishTowedShipMove(ship, galaxy, sector);
                    }

                    return entryResult;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ClearSectorEntryReport(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null)
                {
                    if (ship.sectorEntryStatus != Constants.SECTOR_ENTRY_STATUS_IN_SECTOR)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    if (ship.sectorEntryReport != "" && !ship.sectorEntryReport.Contains("NOENTRYREPORT"))
                    {
                        ship.sectorEntryReport = "";
                        Ship.SaveShip(ship);
                    }

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ClearLandingReport(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null)
                {
                    if (ship.landingReport != "" && ship.landingReport != "NOLANDINGREPORT")
                    {
                        ship.landingReport = "";
                        Ship.SaveShip(ship);
                    }

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public Ship GetTowedShip(long galaxyID, int sectorNumber, Player towingPlayer, long towedShipID)
        {
            foreach (Ship pship in towingPlayer.ships.Values)
            {
                if (pship.shipID == towedShipID)
                {
                    return pship;
                }
            }

            List<Ship> ships = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber).GetShipsInSector(true, true, true, true, true);

            foreach (Ship pship in ships)
            {
                if (pship.shipID == towedShipID)
                {
                    return pship;
                }
            }

            return null;
        }

        public void FinishTowedShipMove(Ship towingShip, Galaxy galaxy, Sector finishSector) 
        {
            if (towingShip == null || towingShip.towingShipID == 0)
            {
                return;
            }

            Ship towedShip = null;

            Player towingPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(towingShip.galaxyID, towingShip.owningPlayerID);

            foreach (Ship pship in towingPlayer.ships.Values)
            {
                if (pship.shipID == towingShip.towingShipID)
                {
                    towedShip = pship;
                    break;
                }
            }

            if (towedShip == null)
            {
                List<Ship> ships = galaxyManager.sectorOps.GetSector(towingShip.galaxyID, towingShip.Location.IsInCore ? towingShip.lastSectorNumber.Value : 0).GetShipsInSector(true, true, true, true);

                foreach (Ship pship in ships)
                {
                    if (pship.shipID == towingShip.towingShipID)
                    {
                        towedShip = pship;
                        break;
                    }
                }

            }

            if (towedShip != null)
            {
                galaxyManager.sectorOps.GetSector(towingShip.galaxyID, towingShip.Location.IsInCore ? towingShip.lastSectorNumber.Value : 0).lastScanShipCount--;
                if (finishSector.lastScanShipCount == -1) 
                {
                    finishSector.lastScanShipCount = 0;
                }

                finishSector.lastScanShipCount++;

                towedShip.lastLocationType = LocationType.Core; towedShip.lastSectorNumber = towingShip.lastSectorNumber;
                towedShip.locationType = LocationType.Core; towedShip.currentSectorNumber = towingShip.currentSectorNumber;
                towedShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                towedShip.sectorEntryReport = "";

                Ship.SaveShip(towedShip);

                Player towedPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(towedShip.galaxyID, towedShip.owningPlayerID);

                if (towedShip.piloted && towedPlayer.currentShipID == towedShip.shipID)
                {
                    towedPlayer.lastLocationType = LocationType.Core; towedPlayer.lastSectorNumber = towedShip.lastSectorNumber;
                    towedPlayer.locationType = LocationType.Core; towedPlayer.currentSectorNumber = towedShip.currentSectorNumber;
                    Player.SavePlayer(towedPlayer);

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, towedPlayer, finishSector);

                    if (towedShip.trackerAttached)
                    {
                        if (towedShip.trackerOwningCorporationID > 0)
                        {
                            List<Player> corpPlayers = galaxyManager.corpOps.GetCorporationPlayerListFromDatabase(towedShip.galaxyID, towedShip.trackerOwningCorporationID);

                            foreach (Player trackingPlayer in corpPlayers)
                            {
                                galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, trackingPlayer, finishSector);

                                Message trackerMsg = new Message(towedShip.galaxyID, 0, trackingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newvisitedsector");
                                trackerMsg.sectorNumber = finishSector.sectorNumber;
                                galaxyManager.messenger.SendPlayerMessage(towedShip.galaxyID, trackingPlayer.playerID, trackerMsg);
                            }
                        }
                        else if (towedShip.trackerOwningPlayerID > 0)
                        {
                            Player trackingPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(towedShip.galaxyID, towedShip.trackerOwningPlayerID);
                            galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, trackingPlayer, finishSector);

                            Message trackerMsg = new Message(towedShip.galaxyID, 0, trackingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newvisitedsector");
                            trackerMsg.sectorNumber = finishSector.sectorNumber;
                            galaxyManager.messenger.SendPlayerMessage(towedShip.galaxyID, trackingPlayer.playerID, trackerMsg);
                        }
                    }

                    Message msg = new Message(towedPlayer.galaxyID, 0, towedPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "playermoved");
                    msg.fromSectorNumber = towedPlayer.lastSectorNumber ?? 0;
                    msg.toSectorNumber = towedPlayer.currentSectorNumber ?? 0;
                    msg.text = "YOU HAVE BEEN TOWED TO SECTOR #" + msg.toSectorNumber;
                    galaxyManager.messenger.SendPlayerMessage(towedPlayer.galaxyID, towedPlayer.playerID, msg);

                    string discoveredHomeworldKey = towedPlayer.RecordHomeworldVisit(
                        finishSector,
                        galaxyManager.GetGalaxyCache(towedPlayer.galaxyID).alienClasses.Values);
                    if (!String.IsNullOrWhiteSpace(discoveredHomeworldKey))
                    {
                        Player.SavePlayer(towedPlayer);
                    }
                }

                galaxyManager.sectorOps.GetSector(towingShip.galaxyID, towingShip.Location.IsInCore ? towingShip.currentSectorNumber.Value : 0).SendSectorEntryMessage(towedPlayer, towedShip);


            }
        }
        
        public String ActivateCloakingDevice(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && ship.HasCloakingDevice && !ship.IsBeingTowed)
                {
                    Inventory inv = ship.GetInventory("itemCloakingDevice", false);

                    if (inv != null)
                    {
                        ship.cloaked = true;
                        ship.daysCloaked = 0.0;

                        Ship.SaveShip(ship);

                        inv.count--;

                        if (inv.TotalCount == 0)
                        {
                            Inventory.DeleteInventory(inv.inventoryID);
                            ship.RemoveInventory(inv.inventoryID);
                        }
                        else
                        {
                            Inventory.SaveInventory(inv);
                        }
                    }
                    else
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " cloaks and disappears!");

                    return inv.inventoryID.ToString();
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeactivateCloakingDevice(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    ship.cloaked = false;
                    ship.daysCloaked = 0.0;

                    Ship.SaveShip(ship);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String LaunchSubspaceProbe(long galaxyID, long shipID, int sectorNumber, long inventoryID, int startSector, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            List<VisitedSectorData> newVisitedSectors = new List<VisitedSectorData>();
            bool probeDestroyed = false;

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    Inventory inv = ship.GetInventoryItemByID(inventoryID);

                    if (inv == null)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    if (player.turnsLeft < galaxy.GetIntProperty("turnsToLaunchSubspaceProbe"))
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    inv.count--;

                    if (inv.TotalCount == 0)
                    {
                        Inventory.DeleteInventory(inv.inventoryID);
                        ship.RemoveInventory(inv.inventoryID);
                    }
                    else
                    {
                        Inventory.SaveInventory(inv);
                    }

                    String probeLog = "You launched a subspace probe. The probe path (" + inv.itemKey.Replace("itemSubspaceProbe", "") + ") was: ";

                    int newSectorTarget = inv.itemKey == "itemSubspaceProbeMini" ? 5 : inv.itemKey == "itemSubspaceProbeCarbon" ? 5 : inv.itemKey == "itemSubspaceProbeNitro" ? 10 : inv.itemKey == "itemSubspaceProbeBlade" ? 20 : 0;
                    bool probeIsWormholeCapable = inv.itemKey == "itemSubspaceProbeNitro" || inv.itemKey == "itemSubspaceProbeBlade";
                    bool dumbProbe = inv.itemKey == "itemSubspaceProbeMini";
                    int hopMax = dumbProbe ? newSectorTarget : 0;

                    player.turnsLeft -= galaxy.GetIntProperty("turnsToLaunchSubspaceProbe");
                    Player.SavePlayer(player);

                    if (player.visitedSectorData == null || !player.visitedSectorDataLoaded)
                    {
                        galaxyManager.playerOps.GetVisitedSectorDataDictionary(galaxyID, player);
                    }

                    Dictionary<int, VisitedSectorData> vsds = player.visitedSectorData;
                    Sector currentSector = sector;

                    int totalHopsTaken = 0;

                    // Loop up to target max or until the probe is destroyed
                    do
                    {
                        List<Warp> availableWarps = currentSector.warps;
                        availableWarps = ListUtil.Shuffle(availableWarps, app.GetRandom());

                        Warp selectedWarp = null;
                        bool foundUsableWarp = false;

                        // look for start sector if we have one
                        if (startSector > 0)
                        {
                            Warp warp = currentSector.GetWarp(startSector, probeIsWormholeCapable);

                            if (warp != null)
                            {
                                if (probeIsWormholeCapable || warp.warpType == Constants.WARP_TYPE_STANDARD)
                                {
                                    selectedWarp = warp;
                                    startSector = 0; // now that the start sector is used, we disable it from future jumps
                                    foundUsableWarp = true;                                   
                                }
                            }
                        }

                        // Look for unexplored sectors next
                        if (!foundUsableWarp)
                        {
                            foreach (Warp warp in availableWarps)
                            {
                                if (!vsds.ContainsKey(warp.sectorNumberTo))
                                {
                                    if (probeIsWormholeCapable || warp.warpType == Constants.WARP_TYPE_STANDARD)
                                    {
                                        selectedWarp = warp;
                                        foundUsableWarp = true;
                                        break;
                                    }
                                }
                            }
                        }

                        // If no unexplored sectors are found, choose the first available explored sector
                        if (!foundUsableWarp && availableWarps.Count > 0)
                        {
                            foreach (Warp warp in availableWarps)
                            {
                                if (probeIsWormholeCapable || warp.warpType == Constants.WARP_TYPE_STANDARD)
                                {
                                    selectedWarp = warp;
                                    foundUsableWarp = true;
                                    break;
                                }
                            }                            
                        }

                        if (!foundUsableWarp)
                        {
                            probeLog += " NO PATH FOUND";

                            probeDestroyed = true;
                            break;
                        }

                        if (selectedWarp != null)
                        {
                            // Move to the new sector
                            currentSector = galaxyManager.sectorOps.GetSector(galaxyID, selectedWarp.sectorNumberTo);

                            totalHopsTaken++;

                            probeLog += " " + selectedWarp.sectorNumberTo.ToString();

                            bool newSector = !vsds.ContainsKey(selectedWarp.sectorNumberTo);

                            VisitedSectorData newVsd = galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, currentSector);
                            // Update visited sector data, as long as it isn't already in the list
                            if (newSector)
                            {
                                probeLog += "N";

                                newVisitedSectors.Add(newVsd);
                            }
                            vsds[selectedWarp.sectorNumberTo] = newVsd;

                            // Check for mines, fighters, etc.
                            if (currentSector.IsThereEnemyPresenceForPlayer(player.playerID, player.corporationID, true, true))
                            {
                                probeLog += "! --> probe is destroyed due to enemy presence in sector " + selectedWarp.sectorNumberTo + "!";

                                probeDestroyed = true;
                                break;
                            }                         
                        }

                        if (dumbProbe)
                        {
                            if (totalHopsTaken >= hopMax)
                            {
                                probeLog += " --> probe expires due to hop max (" + hopMax + " hops)!";
                                break;
                            }
                        }
                        else
                        {
                            if (newVisitedSectors.Count >= newSectorTarget)
                            {
                                probeLog += " --> probe expires after reaching new sector target (" + newSectorTarget + " new sectors)!";
                                break;
                            }
                        }
                    }
                    while (!probeDestroyed);

                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, true, probeLog);

                    // Build the return string
                    String vsdStr = "";
                    foreach (VisitedSectorData vsd in newVisitedSectors)
                    {
                        if (vsdStr != "")
                        {
                            vsdStr += "|";
                        }
                        vsdStr += vsd.ToString();
                    }

                    return vsdStr;
                }
            }
            return ProtocolCodes.FAILURE;
        }


        public String DeployMarkerBeacon(long galaxyID, long playerID, int sectorNumber, long shipID, long inventoryID, String message, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    Inventory inv = ship.GetInventoryItemByID(inventoryID);

                    if (inv == null || inv.count == 0)
                    {
                        return ProtocolCodes.NOT_ENOUGH_BEACONS;
                    }

                    if (sector.IsImperialSpace || sector.safeZone)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
                    lock (galaxyCache.GetSectorCacheLock(sectorNumber))
                    {
                        if (sector.Beacons.Any(beacon => beacon.itemCount > 0))
                        {
                            return ProtocolCodes.BEACON_ALREADY_DEPLOYED;
                        }

                        if (player.turnsLeft < galaxy.GetIntProperty("turnsToDeployMarkerBeacon"))
                        {
                            return ProtocolCodes.NOT_ENOUGH_TURNS;
                        }

                        SectorItem si = new SectorItem();
                        si.galaxyID = galaxyID;
                        si.sectorNumber = sectorNumber;
                        si.itemKey = inv.itemKey;
                        si.owningPlayerID = playerID;
                        si.owningPlayerName = player.playerName;
                        si.owningCorporationID = player.corporationID;
                        si.itemCount = 1;
                        si.damagedCount = 0;
                        si.itemData = message;
                        si.deployDate = DateTime.Now;

                        SectorItem.SaveSectorItem(si);

                        sector.sectorItems.Add(si);

                        inv.count--;
                        if (inv.TotalCount == 0)
                        {
                            Inventory.DeleteInventory(inv.inventoryID);
                            ship.RemoveInventory(inv.inventoryID);
                        }
                        else
                        {
                            Inventory.SaveInventory(inv);
                        }

                        player.turnsLeft -= galaxy.GetIntProperty("turnsToDeployMarkerBeacon");
                        Player.SavePlayer(player);

                        return si.sectorItemID.ToString();
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String RecoverMines(long galaxyID, long playerID, int sectorNumber, long shipID, long sectorItemID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    SectorItem si = sector.GetSectorItem(sectorItemID);

                    if (si != null)
                    {
                        if (si.itemData == "personal" && si.owningPlayerID != playerID)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (si.itemData == "corporate" && si.owningCorporationID != player.corporationID)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (player.turnsLeft < galaxy.GetIntProperty("turnsToRecoverMines"))
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        int minesOnBoard = si.itemKey == "itemSentryMine" ?  ship.GetInventoryCount("itemSentryMine", false) : ship.GetInventoryCount("itemTrackingMine", false);

                        int freeSlots = ship.shipClass.maxMines - minesOnBoard;

                        if (freeSlots == 0)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        int amountToRecover = si.itemCount > freeSlots ? freeSlots : si.itemCount;

                        Inventory inv = ship.GetInventory(si.itemKey, false);
                        if (inv != null)
                        { // we already have some of this item on the ship
                            si.itemCount -= amountToRecover;
                            inv.count += amountToRecover;
                            Inventory.SaveInventory(inv);
                        }
                        else
                        {
                            si.itemCount -= amountToRecover;
                            inv = Inventory.CreateInventory(si.itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                            inv.count = amountToRecover;
                            Inventory.SaveInventory(inv);
                            ship.inventory.Add(inv);
                        }

                        if (si.itemCount == 0)
                        {
                            sector.RemoveSectorItem(si.sectorItemID);
                            SectorItem.DeleteSectorItem(si.sectorItemID);
                        }
                        else
                        {
                            SectorItem.SaveSectorItem(si);
                        }

                        return inv.inventoryID.ToString();
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeployMines(long galaxyID, long playerID, int sectorNumber, long shipID, String itemKey, int deployCount, String ownership, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null && sector.territoryID != 1)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    int turnsNeeded = galaxy.GetIntProperty("turnsToDeployMines");
                    int maxMinesPerSector = galaxy.GetIntProperty("maxMinesPerSector");
                    if (sector.ring == 1)
                    {
                        maxMinesPerSector = Convert.ToInt32(Math.Floor(maxMinesPerSector * .1));
                    }

                    int minesInSector = sector.Mines.Sum(mine => Math.Max(0, mine.itemCount));
                    int freeSlots = maxMinesPerSector - minesInSector;

                    if (deployCount <= 0 || minesInSector >= maxMinesPerSector || deployCount > freeSlots)
                    {
                        return "SECTORMAXREACHED";
                    }

                    if (ship.GetInventoryCount(itemKey, false) < deployCount)
                    {
                        return ProtocolCodes.NOT_ENOUGH_MINES;
                    }

                    if (player.turnsLeft < turnsNeeded)
                    {
                        return ProtocolCodes.NOT_ENOUGH_TURNS;
                    }

                    if (sector.IsImperialSpace || sector.safeZone)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    foreach (SectorItem existingSi in sector.Mines)
                    {
                        if (itemKey == "itemSentryMine")
                        {
                            if (existingSi.owningPlayerID != player.playerID && existingSi.itemKey == itemKey)
                            {
                                return ProtocolCodes.FAILURE;
                            }
                        }
                    }

                    int finalAmountToDeploy = deployCount;

                    SectorItem si = new SectorItem();
                    si.galaxyID = galaxyID;
                    si.sectorNumber = sectorNumber;
                    si.itemKey = itemKey;
                    si.owningPlayerID = playerID;
                    si.owningPlayerName = player.playerName;
                    si.owningCorporationID = ownership == "corporate" ? player.corporationID : 0;
                    si.owningCorporationName = ownership == "corporate" && player.corporation != null ? player.corporation.corporationName : "";
                    si.itemCount = finalAmountToDeploy;
                    si.damagedCount = 0;
                    si.itemData = ownership;
                    si.deployDate = DateTime.Now;

                    bool usedExisting = false;

                    foreach (SectorItem existingSi in sector.Mines)
                    {
                        bool isMatch = false;
                        if (ownership == "corporate")
                        {
                            isMatch = existingSi.owningCorporationID > 0 && existingSi.owningCorporationID == player.corporationID && existingSi.itemKey == si.itemKey;
                        }
                        else
                        {
                            isMatch = existingSi.owningPlayerID == playerID && existingSi.itemKey == si.itemKey && existingSi.owningCorporationID == 0;
                        }

                        if (isMatch)
                        {
                            si = existingSi;
                            si.itemCount += finalAmountToDeploy;
                            si.owningPlayerName = player.playerName;
                            si.itemData = ownership;
                            if (ownership == "corporate")
                            {
                                si.owningCorporationID = player.corporationID;
                                si.owningCorporationName = player.corporation != null ? player.corporation.corporationName : "";
                            }
                            else
                            {
                                si.owningCorporationID = 0;
                                si.owningCorporationName = "";
                            }
                            usedExisting = true;
                            break;
                        }
                    }

                    SectorItem.SaveSectorItem(si);

                    if (!usedExisting)
                    {
                        sector.sectorItems.Add(si);
                    }

                    ship.SpendInventoryByKey(itemKey, finalAmountToDeploy);

                    player.turnsLeft -= turnsNeeded;
                    Player.SavePlayer(player);

                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " deploys mines!");

                    return si.sectorItemID.ToString();
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String UpdateSectorItemData(long galaxyID, int sectorNumber, long sectorItemID, String ownership, String mode, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                SectorItem si = sector.GetSectorItem(sectorItemID);

                if (si != null && (si.owningPlayerID == player.playerID || (si.owningCorporationID > 0 && player.corporationID == si.owningCorporationID)))
                {
                    si.itemData = ownership + (mode != null && mode != "" && mode != "_" && mode != "NONE" ? "|" + mode : "");    
                    if (ownership == "corporate")
                    {
                        si.owningCorporationID = player.corporationID;
                        si.owningCorporationName = player.corporation != null ? player.corporation.corporationName : "";
                    }
                    else
                    {
                        si.owningCorporationID = 0;
                        si.owningCorporationName = "";
                    }
                    SectorItem.SaveSectorItem(si);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeployFighters(long galaxyID, long playerID, int sectorNumber, long shipID, String itemKey, int deployCount, String ownership, String mode, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null && sector.territoryID != 1)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    int turnsNeeded = galaxy.GetIntProperty("turnsToDeployFighters");

                    if (ship.fighters < deployCount)
                    {
                        return ProtocolCodes.NOT_ENOUGH_FIGHTERS;
                    }

                    if (player.turnsLeft < turnsNeeded)
                    {
                        return ProtocolCodes.NOT_ENOUGH_TURNS;
                    }

                    if (sector.IsImperialSpace || sector.safeZone)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    foreach (SectorItem existingSi in sector.Fighters)
                    {
                        bool isOwner = existingSi.owningPlayerID == player.playerID;
                        bool isCorpOwner = existingSi.owningCorporationID > 0 && player.corporationID > 0 && existingSi.owningCorporationID == player.corporationID;
                        if (!isOwner && !isCorpOwner)
                        {                            
                            return ProtocolCodes.FAILURE;
                        }
                    }

                    SectorItem si = new SectorItem();

                    si.galaxyID = galaxyID;
                    si.sectorNumber = sectorNumber;
                    si.itemKey = "fighters";
                    si.owningPlayerID = playerID;
                    si.owningPlayerName = player.playerName;
                    si.owningCorporationID = ownership == "corporate" ? player.corporationID : 0;
                    si.owningCorporationName = ownership == "corporate" && player.corporation != null ? player.corporation.corporationName : "";
                    si.itemCount = deployCount;
                    si.damagedCount = 0;
                    si.itemData = ownership + "|" + mode;
                    si.deployDate = DateTime.Now;

                    bool usedExisting = false;

                    foreach (SectorItem existingSi in sector.Fighters)
                    {
                        bool isMatch = false;
                        if (ownership == "corporate")
                        {
                            isMatch = existingSi.owningCorporationID > 0 && existingSi.owningCorporationID == player.corporationID && existingSi.itemKey == si.itemKey;
                        }
                        else
                        {
                            isMatch = existingSi.owningPlayerID == playerID && existingSi.itemKey == si.itemKey && (existingSi.owningCorporationID == 0 || string.IsNullOrEmpty(existingSi.owningCorporationName));
                        }

                        if (isMatch)
                        {
                            si = existingSi;
                            si.itemCount += deployCount;
                            si.itemData = ownership + "|" + mode;
                            if (ownership == "corporate")
                            {
                                si.owningCorporationID = player.corporationID;
                                si.owningCorporationName = player.corporation != null ? player.corporation.corporationName : "";
                            }
                            else
                            {
                                si.owningCorporationID = 0;
                                si.owningCorporationName = "";
                            }
                            
                            usedExisting = true;
                            break;
                        }
                    }

                    SectorItem.SaveSectorItem(si);

                    if (!usedExisting)
                    {
                        sector.sectorItems.Add(si);
                    }

                    ship.fighters -= deployCount;
                    Ship.SaveShip(ship);

                    player.turnsLeft -= turnsNeeded;
                    Player.SavePlayer(player);

                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " deploys fighters!");

                    return si.sectorItemID.ToString();
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String RecoverFighters(long galaxyID, long playerID, int sectorNumber, long shipID, long sectorItemID, int cnt, SectorumUser user)
        {
            if (cnt <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    SectorItem si = sector.GetSectorItem(sectorItemID);

                    if (si != null)
                    {
                        if (si.itemData.StartsWith("personal") && si.owningPlayerID != playerID)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (si.itemData.StartsWith("corporate") && si.owningCorporationID != player.corporationID)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (player.turnsLeft < galaxy.GetIntProperty("turnsToRecoverFighters"))
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (si.itemKey != "fighters") 
                        {
                            return "0"; 
                        }

                        if (ship.fighters + cnt > ship.shipClass.maxFighters || cnt > si.itemCount)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        ship.fighters += cnt;
                        player.turnsLeft -= galaxy.GetIntProperty("turnsToRecoverFighters");


                        si.itemCount -= cnt;

                        if (si.itemCount == 0)
                        {
                            sector.RemoveSectorItem(si.sectorItemID);
                            SectorItem.DeleteSectorItem(si.sectorItemID);
                        }
                        else
                        {
                            SectorItem.SaveSectorItem(si);
                        }

                        Ship.SaveShip(ship);
                        Player.SavePlayer(player);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DestroySectorItem(long galaxyID, long playerID, int sectorNumber, long shipID, long sectorItemID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    SectorItem si = sector.GetSectorItem(sectorItemID);
                    if (si == null)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    int turnsToDestroy = 1;

                    String itemKey = si.itemKey;

                    if (si.IsPveObjective)
                    {
                        turnsToDestroy = galaxy.GetIntProperty("turnsToAttack");
                    }
                    else if (itemKey == "itemMarkerBeacon")
                    {
                        turnsToDestroy = galaxy.GetIntProperty("turnsToDestroyMarkerBeacon");
                    }

                    if (player.turnsLeft >= turnsToDestroy)
                    {
                        if (si.IsPveObjective)
                        {
                            int damage = Math.Max(100, ship.fighters / 5);
                            return galaxyManager.pveObjectiveService.DamageAndClearObjective(galaxyID, player, ship, sector, si, damage, turnsToDestroy);
                        }

                        // Special logic for Marker Beacons
                        if (itemKey == "itemMarkerBeacon")
                        {
                            bool isOwner = (si.owningPlayerID == player.playerID) || (player.corporationID > 0 && si.owningCorporationID == player.corporationID);
                            
                            if (isOwner)
                            {
                                // Recover the beacon to inventory
                                Inventory inv = ship.GetInventory("itemMarkerBeacon", false);
                                if (inv == null)
                                {
                                    inv = new Inventory();
                                    inv.galaxyID = galaxyID;
                                    inv.shipID = ship.shipID;
                                    inv.itemKey = "itemMarkerBeacon";
                                    inv.count = 1;
                                    Inventory.SaveInventory(inv);
                                    ship.inventory.Add(inv);
                                }
                                else
                                {
                                    inv.count += 1;
                                    Inventory.SaveInventory(inv);
                                }
                            }
                            else
                            {
                                // Destroying someone else's beacon costs 1 fighter
                                if (ship.fighters < 1)
                                {
                                    return ProtocolCodes.FAILURE;
                                }
                                ship.fighters -= 1;
                            }
                        }

                        // Default deletion behavior for non-PvE objectives (e.g. Marker Beacons)
                        SectorItem.DeleteSectorItem(sectorItemID);
                        sector.RemoveSectorItem(sectorItemID);

                        player.turnsLeft -= turnsToDestroy;
                        Player.SavePlayer(player);

                        return ProtocolCodes.SUCCESS;
                    }

                }
            }

            return ProtocolCodes.FAILURE;
        }

        public List<String> RunGravityScanner(long galaxyID, long shipID, int targetSectorNumber, SectorumUser user)
        {
            List<String> scanResults = new List<String>();
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

                    if (targetSectorNumber != 0)
                    {
                        Sector sectorToScan = galaxyManager.sectorOps.GetSector(galaxyID, targetSectorNumber);

                        if (sectorToScan != null) {
                            scanResults.Add("Sector #" + targetSectorNumber + ',' + PerformScan(galaxy, player, ship, sectorToScan));
                        }
                    }
                    else
                    {
                        List<Warp> scanList = new List<Warp>();      
                        
                        if (currentSector != null)
                        {
                            Warp currentSectorWarp = new Warp();
                            currentSectorWarp.sectorNumberFrom = currentSector.sectorNumber;
                            currentSectorWarp.sectorNumberTo = currentSector.sectorNumber;
                            scanList.Add(currentSectorWarp);

                            foreach (Warp warp in currentSector.warps)
                            {
                                scanList.Add(warp);
                            }
                        }

                        foreach (Warp warp in scanList)
                        {
                            Sector sectorToScan = galaxyManager.sectorOps.GetSector(galaxyID, warp.sectorNumberTo);

                            if (sectorToScan != null)
                            {
                                scanResults.Add(sectorToScan.sectorName + ',' + PerformScan(galaxy, player, ship, sectorToScan));
                            }
                        }
                    }
                }
            }

            return scanResults.Count > 0 ? scanResults : new List<String> { "0" };
        }

        private String PerformScan(Galaxy galaxy, Player player, Ship ship, Sector targetSector)
        {
            if (targetSector == null || !ship.HasGravityScanner)
            {
                return ProtocolCodes.FAILURE;
            }

            if (player.turnsLeft < galaxy.GetGravityScannerTurnCost())
            {
                return "Not enough turns";
            }

            int density = 0;
            bool foundAnomaly = false;

            // Calculate density based on various conditions
            density += Convert.ToInt32(targetSector.navHaz * 21);  // Added density for each 1% navhaz

            if (targetSector.hasPort)
            {
                density += 100;
            }

            foreach (Planet p in targetSector.planets)
            {
                density += 500;
            }

            foreach (SectorItem si in targetSector.sectorItems)
            {
                switch (si.itemKey)
                {
                    case "itemMarkerBeacon":
                        density += 1;
                        break;
                    case "itemSentryMine":
                        density += (10 * si.TotalCount);
                        break;
                    case "itemTrackingMine":
                        density += (2 * si.TotalCount);
                        foundAnomaly = true;
                        break;
                    case "itemHiddenCache":
                        density += 25;
                        foundAnomaly = true;
                        break;
                    case "fighters":
                        density += (si.itemCount * 5);
                        break;
                }
            }

            List<Ship> ships = targetSector.GetShipsInSector(true, true, true, false);
            foreach (Ship s in ships)
            {
                if (s.cloaked)
                {
                    foundAnomaly = true;
                }
                else
                {
                    density += s.piloted ? 40 : 38;
                }
            }

            // Return the scan result
            if (foundAnomaly)
            {
                return "ANOMALY" + (density > 0 ? density.ToString() : "EMPTY");
            }
            else
            {
                return density > 0 ? density.ToString() : "EMPTY";
            }
        }



        public String RunSpectrographicScanner(long galaxyID, long shipID, int targetSectorNumber, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector targetSector = galaxyManager.sectorOps.GetSector(galaxyID, targetSectorNumber);

            if (player != null && targetSector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

                    if (currentSector != null && (currentSector.HasWarp(targetSectorNumber) || (ship.Location.IsInCore && ship.currentSectorNumber == targetSectorNumber)))
                    {

                        if (ship.HasSpectrographicScanner)
                        {
                            if (player.turnsLeft >= galaxy.GetIntProperty("turnsToRunSpectrographicScanner"))
                            {
                                player.turnsLeft -= galaxy.GetIntProperty("turnsToRunSpectrographicScanner");
                                galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, targetSector);

                                Player.SavePlayer(player);

                                targetSector = (Sector)targetSector.Clone();
                                targetSector.CleanHiddenData(true, true, player);

                                if (targetSector.hasPort)
                                {
                                    targetSector.port.numberOfShipsAtPort = targetSector.port.GetNumberOfShipsAtPort();
                                }

                                foreach (Planet p in targetSector.planets)
                                {
                                    p.numberOfShipsOnPlanet = p.GetNumberOfShipsOnPlanet();
                                }

                                List<Ship> ships = targetSector.GetShipsInSector(true, true, true, true);

                                foreach (Ship s in ships)
                                {
                                    if (!s.cloaked)
                                    {
                                        if (targetSector.ships.Where((s2) => s2.shipID == s.shipID).ToList().Count == 0)
                                        {
                                            targetSector.ships.Add(s);
                                        }
                                    }
                                }

                                return JsonConvert.SerializeObject(targetSector);
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DockShip(long galaxyID, long shipID, int sectorNumber, long portID, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID && ship.currentPlanetID == 0 && ship.currentPortID == 0 && !ship.IsBeingTowed)
                {
                    if (sector.hasPort && sector.portID == portID && sector.port.portBuildDaysRemaining == 0)
                    {
                        Port port = sector.port;

                        if (port.portType == Constants.PORT_TYPE_STANDARD && port.currentShipID > 0)
                        {
                            return "PORTOCCUPIED";
                        }

                        if (DoBattleInProgressCheck(galaxyID, player.playerID) != "")
                        {
                            return ProtocolCodes.IN_BATTLE;
                        }

                        if (player.turnsLeft < galaxy.GetIntProperty("turnsToPort"))
                        {
                            return ProtocolCodes.NOT_ENOUGH_TURNS;
                        }

                        if (port.lastShipID != shipID)
                        {
                            if (port.lastShipID == 0)
                            {
                                player.experience += 10;
                            }
                            else
                            {
                                player.experience += 1;
                            }
                        }

                        port.currentShipID = shipID;
                        port.lastShipID = shipID;
                        Port.SavePort(port);

                        ship.currentPortID = portID;
                        ship.dockDate = DateTime.Now;

                        if (ship.failedOfferPortID != portID)
                        {
                            ship.failedOfferPortID = 0;
                            ship.failedOfferCount = 0;
                        }

                        ship.portCount++;
                        Ship.SaveShip(ship);

                        player.turnsLeft -= galaxy.GetIntProperty("turnsToPort");
                        Player.SavePlayer(player);

                        Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipdocked");
                        msg.sectorNumber = sectorNumber;
                        msg.shipID = ship.shipID;
                        msg.portID = port.portID;
                        msg.shipName = ship.shipName;

                        ship = (Ship)ship.Clone();
                        ship.CleanHiddenData();
                        msg.obj = ship;

                        app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                        if (ship.IsTowingShip)
                        {
                            Ship towedShip = GetTowedShip(galaxyID, sectorNumber, player, ship.towingShipID);

                            if (towedShip != null)
                            {
                                towedShip.currentPortID = port.portID;
                                towedShip.dockDate = DateTime.Now;
                                towedShip.portCount++;
                                Ship.SaveShip(towedShip);

                                msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipdocked");
                                msg.sectorNumber = sectorNumber;
                                msg.shipID = towedShip.shipID;
                                msg.portID = port.portID;
                                msg.shipName = towedShip.shipName;

                                towedShip = (Ship)towedShip.Clone();
                                ship.CleanHiddenData();
                                msg.obj = towedShip;

                                app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);
                            }
                        }

                        int fuelPrice = port.portType == Constants.PORT_TYPE_STANDARD ? port.GetFuelPrice() : 0;
                        int organicsPrice = port.portType == Constants.PORT_TYPE_STANDARD ? port.GetOrganicsPrice() : 0;
                        int equipmentPrice = port.portType == Constants.PORT_TYPE_STANDARD ? port.GetEquipmentPrice() : 0;

                        return "DOCKSUCCESSFUL|" + fuelPrice + "|" + organicsPrice + "|" + equipmentPrice;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DisembarkShip(long galaxyID, long shipID, int sectorNumber, long portID, SectorumUser user, bool forcedDisembark = false)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID && !ship.IsBeingTowed)
                {
                    if (sector.hasPort && sector.portID == portID)
                    {
                        if (player.turnsLeft < galaxy.GetIntProperty("turnsToDisembark") && !forcedDisembark)
                        {
                            return ProtocolCodes.NOT_ENOUGH_TURNS;
                        }

                        Port port = sector.port;

                        port.currentShipID = 0;
                        Port.SavePort(port);

                        ship.currentPortID = 0;
                        ship.dockDate = new DateTime(2000, 1, 1);
                        Ship.SaveShip(ship);

                        if (!forcedDisembark)
                        {
                            player.turnsLeft -= galaxy.GetIntProperty("turnsToDisembark");
                        }

                        Player.SavePlayer(player);

                        Message msg = new Message(galaxyID, forcedDisembark ? 0 : player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipdisembarked");
                        msg.sectorNumber = sectorNumber;
                        msg.shipID = ship.shipID;
                        msg.portID = port.portID;
                        msg.shipName = ship.shipName;

                        ship = (Ship)ship.Clone();
                        ship.CleanHiddenData();
                        msg.obj = ship;

                        app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                        if (ship.IsTowingShip)
                        {
                            Ship towedShip = GetTowedShip(galaxyID, sectorNumber, player, ship.towingShipID);

                            if (towedShip != null)
                            {
                                towedShip.currentPortID = 0;
                                towedShip.dockDate = new DateTime(2000, 1, 1);
                                Ship.SaveShip(towedShip);

                                msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipdisembarked");
                                msg.sectorNumber = sectorNumber;
                                msg.shipID = towedShip.shipID;
                                msg.portID = port.portID;
                                msg.shipName = towedShip.shipName;

                                towedShip = (Ship)towedShip.Clone();
                                ship.CleanHiddenData();
                                msg.obj = towedShip;

                                app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);
                            }
                        }

                        galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, shipID, sectorNumber, user);

                        return ProtocolCodes.DISEMBARK_SUCCESSFUL;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String LandShip(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID && ship.currentPlanetID == 0 && ship.currentPortID == 0 && !ship.IsBeingTowed)
                {
                    if (player.turnsLeft < galaxy.GetIntProperty("turnsToLand"))
                    {
                        return ProtocolCodes.NOT_ENOUGH_TURNS;
                    }

                    if (DoBattleInProgressCheck(galaxyID, player.playerID) != "")
                    {
                        return ProtocolCodes.IN_BATTLE;
                    }

                    ship.inCitadelOnCurrentPlanet = false;
                    ship.currentPlanetID = planet.planetID;
                    ship.landingCount++;
                    ship.sectorEntryReport = "";
                    ship.landingReport = "";
                    // Ship.SaveShip(ship); // the ship is saved in the landing phase check below

                    player.turnsLeft -= galaxy.GetIntProperty("turnsToLand");
                    Player.SavePlayer(player);

                    ShipActionResult sar = new ShipActionResult(ship.shipID, sectorNumber);
                    sar.planetID = planet.planetID;

                    String landResult = planet.DoShipLandingPhase(galaxy, player, ship, sar);

                    return landResult + Constants.TW_SEPARATOR + sar.ToJson();
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String LaunchShip(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && ship.currentPlanetID == planetID && !ship.IsBeingTowed)
                {
                    if (player.turnsLeft < galaxy.GetIntProperty("turnsToLaunch"))
                    {
                        return ProtocolCodes.NOT_ENOUGH_TURNS;
                    }

                    ship.inCitadelOnCurrentPlanet = false;
                    ship.currentPlanetID = 0;
                    ship.landingReport = "";
                    Ship.SaveShip(ship);

                    player.turnsLeft -= galaxy.GetIntProperty("turnsToLaunch");
                    Player.SavePlayer(player);

                    Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shiplaunched");
                    msg.sectorNumber = sectorNumber;
                    msg.shipID = ship.shipID;
                    msg.planetID = planetID;
                    msg.shipName = ship.shipName;

                    ship = (Ship)ship.Clone();
                    ship.CleanHiddenData();
                    msg.obj = ship;

                    app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                    if (ship.IsTowingShip)
                    {
                        Ship towedShip = GetTowedShip(galaxyID, sectorNumber, player, ship.towingShipID);

                        if (towedShip != null)
                        {
                            towedShip.inCitadelOnCurrentPlanet = false;
                            towedShip.currentPlanetID = 0;
                            towedShip.landingReport = "";
                            Ship.SaveShip(towedShip);

                            msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shiplaunched");
                            msg.sectorNumber = sectorNumber;
                            msg.shipID = towedShip.shipID;
                            msg.planetID = planetID;
                            msg.shipName = towedShip.shipName;

                            towedShip = (Ship)towedShip.Clone();
                            towedShip.CleanHiddenData();
                            msg.obj = towedShip;

                            app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);
                        }
                    }

                    galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, shipID, sectorNumber, user);

                    return ProtocolCodes.LAUNCH_SUCCESSFUL;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String RemoveTrackingMine(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    int cost = galaxy.GetIntProperty("itemTrackerRemoval");

                    if (ship.credits >= cost)
                    {
                        ship.trackerAttached = false;
                        ship.trackerOwningPlayerID = 0;
                        ship.trackerOwningCorporationID = 0;
                        ship.credits -= cost;
                        Ship.SaveShip(ship);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String FireMineDisruptors(long galaxyID, long shipID, int targetSectorNumber, int cnt, String ownership, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector targetSector = galaxyManager.sectorOps.GetSector(galaxyID, targetSectorNumber);

            if (player != null && targetSector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

                    if (currentSector != null && currentSector.HasWarp(targetSectorNumber) && !currentSector.IsImperialSpace && !currentSector.safeZone)
                    {
                        if (ship.GetInventoryCount("itemMineDisruptor", false) >= cnt)
                        {
                            List<SectorItem> sentryMines = new List<SectorItem>();
                            bool protectedMineBlocked = false;

                            foreach (SectorItem si in targetSector.SentryMines)
                            {
                                if (si.owningPlayerID == player.playerID)
                                {
                                    continue;
                                }

                                if (ownership == "corporate" && si.owningCorporationID == player.corporationID)
                                {
                                    continue;
                                }

                                if (!CanDisruptSectorItem(galaxy, player, si))
                                {
                                    protectedMineBlocked = true;
                                    continue;
                                }

                                sentryMines.Add(si);
                            }

                            if (sentryMines.Count == 0)
                            {
                                return protectedMineBlocked ? "YOU CANNOT CLEAR ANOTHER PLAYER'S MINES IN A PVE GALAXY." : "NONE";
                            }

                            galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " deploys mine disruptors.");

                            int minesDestroyed = 0;

                            ship.SpendInventoryByKey("itemMineDisruptor", cnt);

                            int disruptorsRemaining = (cnt * (app.GetRandom().Next(5) + 6));

                            // sentry
                            foreach (SectorItem si in sentryMines)
                            {
                                if (disruptorsRemaining >= si.itemCount)
                                {
                                    minesDestroyed += si.itemCount;
                                    disruptorsRemaining -= si.itemCount;

                                    targetSector.RemoveSectorItem(si.sectorItemID);
                                    SectorItem.DeleteSectorItem(si.sectorItemID);
                                }
                                else
                                {
                                    int disruptorsSpent = disruptorsRemaining;

                                    si.itemCount -= disruptorsSpent;
                                    minesDestroyed += disruptorsSpent;
                                    disruptorsRemaining -= disruptorsSpent;

                                    SectorItem.SaveSectorItem(si);
                                }

                                if (disruptorsRemaining == 0)
                                {
                                    break;
                                }
                            }

                            return minesDestroyed > 0 ? minesDestroyed.ToString() : "NONE";
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String LaunchPhotonMissiles(long galaxyID, long shipID, int targetSectorNumber, int cnt, String ownership, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector targetSector = galaxyManager.sectorOps.GetSector(galaxyID, targetSectorNumber);

            if (player != null && targetSector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);

                    if (currentSector != null && currentSector.HasWarp(targetSectorNumber) && !currentSector.IsImperialSpace && !currentSector.safeZone)
                    {
                        if (ship.GetInventoryCount("itemPhotonMissile", false) >= cnt)
                        {
                            ship.SpendInventoryByKey("itemPhotonMissile", cnt);

                            int secondsToDisrupt = cnt * galaxy.GetIntProperty("photonMissileDisruptionLengthSeconds");

                            if (targetSector.photonMissileDisruptionEnds < DateTime.Now)
                            {
                                targetSector.photonMissileDisruptionEnds = DateTime.Now.AddSeconds(secondsToDisrupt);
                            }
                            else
                            {
                                targetSector.photonMissileDisruptionEnds = targetSector.photonMissileDisruptionEnds.AddSeconds(secondsToDisrupt);
                            }

                            Message msg = new Message(galaxyID, 52, 0, Constants.MESSAGE_TYPE_SECTOR, "photonmissilelaunched");                            
                            msg.sectorNumber = targetSector.sectorNumber;
                            msg.data = DateTime.Now.AddSeconds(15).ToString("yyyy-MM-dd HH:mm:ss");
                            galaxyManager.messenger.SendSectorMessage(galaxyID, targetSector.sectorNumber, msg);

                            Sector.SaveSector(targetSector);

                            galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " fires photon missiles!");

                            return ProtocolCodes.SUCCESS;
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ReRegisterShip(long galaxyID, long shipID, String shipName, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null && !shipName.IsNullOrWhiteSpace())
            {
                Ship ship = player.ships[shipID];

                if (ship != null)
                {
                    Ship existingShip = GetShipFromDatabase(galaxyID, 0, shipName);

                    if (existingShip != null)
                    {
                        return ProtocolCodes.NAME_ALREADY_EXISTS;
                    }
                    else
                    {
                        int price = galaxy.GetIntProperty("itemReregisterShip");

                        if (!ship.freeNameChangeUsed)
                        {
                            price = 0;
                        }

                        if (ship.credits < price)
                        {
                            return ProtocolCodes.NOT_ENOUGH_CREDITS;
                        }

                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, ship.shipName + " changes its name to " + shipName);

                        ship.shipName = shipName;
                        ship.freeNameChangeUsed = true;
                        ship.credits -= price;
                        Ship.SaveShip(ship);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        /// <summary>
        /// Returns a NON-CACHED version of a ship from the database.
        /// </summary>
        /// <returns></returns>
        public Ship GetShipFromDatabase(long galaxyID, long shipID, String shipName)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetShip", new Dictionary<string, dynamic> {
                { "@GalaxyID", galaxyID },
                { "@ShipID", shipID },
                { "@ShipName", shipName },
            });

            if (dt.Rows.Count > 0)
            {
                Ship ship = Ship.LoadShip(dt.Rows[0]);
                GalaxyCache gc = galaxyManager.galaxyCaches[galaxyID];
                ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;
                return ship;
            }

            return null;
        }

        /// <summary>
        /// Returns a NON-CACHED version of a ship from the database using an existing transaction, preventing deadlocks.
        /// </summary>
        public Ship GetShipFromDatabase(long galaxyID, long shipID, String shipName, SqlConnection connection, SqlTransaction transaction)
        {
            DataTable dt = db.ExecuteSQL(connection, transaction, "EXEC GetShip @GalaxyID, @ShipID, @ShipName", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ShipID", shipID },
                { "@ShipName", shipName ?? "" }
            });

            if (dt.Rows.Count > 0)
            {
                Ship ship = Ship.LoadShip(dt.Rows[0]);
                GalaxyCache gc = galaxyManager.galaxyCaches[galaxyID];
                ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;
                return ship;
            }

            return null;
        }

        public String ScanShip(long galaxyID, long sourceShipID, long targetShipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship sourceShip = player.ships[sourceShipID];

                if (sourceShip != null && player.currentShipID == sourceShip.shipID && sourceShip.HasShipScanner && player.turnsLeft >= galaxy.GetIntProperty("turnsToScanShips"))
                {
                    Ship targetShip = GetShipFromDatabase(galaxyID, targetShipID, "");

                    if (targetShip != null && (sourceShip.Location == targetShip.Location) && !targetShip.cloaked)
                    {
                        targetShip.CleanHiddenData(true);
                        player.turnsLeft -= galaxy.GetIntProperty("turnsToScanShips");
                        Player.SavePlayer(player);

                        LoadInventoryForShip(targetShip);

                        Message msg = new Message(galaxyID, player.playerID, targetShip.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "shipscanned");
                        msg.sectorNumber = targetShip.currentSectorNumber ?? 0;
                        msg.shipID = targetShipID;
                        msg.portID = 0;
                        msg.shipName = targetShip.shipName;
                        msg.data = sourceShip.shipName;

                        app.galaxyManager.messenger.SendPlayerMessage(galaxyID, targetShip.owningPlayerID, msg, true);

                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, sourceShip.shipName + " scans " + targetShip.shipName + "...");

                        return JsonConvert.SerializeObject(targetShip);
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }


        public String TransferInventoryBetweenShips(long galaxyID, long fromShipID, long toShipID, long toPlayerID, String itemKey, int amountToTransfer, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship fromShip = player.ships[fromShipID];

                if (fromShip != null && (player.GetShip(fromShip.shipID) != null || fromShip.disabled))
                {
                    Player toPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, toPlayerID); // get the player from the ship database object
                    Ship toShip = toPlayer.GetShip(toShipID); // switch to the cached version of the ship
                    toShip.EnsureValidShipClass();

                    if (toShip != null && (fromShip.Location == toShip.Location) && !toShip.cloaked)
                    {
                        if (fromShip.owningCorporationID > 0 && !string.IsNullOrEmpty(fromShip.password) && fromShip.shipID != player.currentShipID)
                        {
                            return ProtocolCodes.INVALID_TRANSFER;
                        }
                        if (toShip.owningCorporationID > 0 && !string.IsNullOrEmpty(toShip.password) && toShip.shipID != player.currentShipID)
                        {
                            return ProtocolCodes.INVALID_TRANSFER;
                        }

                        bool fromShipHasInventory = false;
                        bool toShipCanReceiveInventory = false;
                        int toShipMaxHolds = toShip.shipClass.maxHolds;
                        String invName = "";
                        long invID = 0;

                        if (itemKey == "credit")
                        {
                            fromShipHasInventory = fromShip.credits >= amountToTransfer;
                            invName = "credit(s)";
                            toShipCanReceiveInventory = true;
                        }
                        else if (itemKey == "fuel")
                        {
                            fromShipHasInventory = fromShip.fuelHolds >= amountToTransfer;
                            toShipCanReceiveInventory = toShip.EmptyHolds > 0;
                            if (amountToTransfer > toShip.EmptyHolds)
                            {
                                amountToTransfer = toShip.EmptyHolds;
                            }

                            invName = "fuel";
                        }
                        else if (itemKey == "organics")
                        {
                            fromShipHasInventory = fromShip.organicsHolds >= amountToTransfer;
                            toShipCanReceiveInventory = toShip.EmptyHolds > 0;
                            if (amountToTransfer > toShip.EmptyHolds)
                            {
                                amountToTransfer = toShip.EmptyHolds;
                            }

                            invName = "organics";
                        }
                        else if (itemKey == "equipment")
                        {
                            fromShipHasInventory = fromShip.equipmentHolds >= amountToTransfer;
                            toShipCanReceiveInventory = toShip.EmptyHolds > 0;
                            if (amountToTransfer > toShip.EmptyHolds)
                            {
                                amountToTransfer = toShip.EmptyHolds;
                            }

                            invName = "equipment";
                        }
                        else if (itemKey == "colonist")
                        {
                            fromShipHasInventory = fromShip.colonistHolds >= amountToTransfer;
                            toShipCanReceiveInventory = toShip.EmptyHolds > 0;
                            if (amountToTransfer > toShip.EmptyHolds)
                            {
                                amountToTransfer = toShip.EmptyHolds;
                            }

                            invName = "colonist(s)";
                        }
                        else if (itemKey == "hold")
                        {
                            fromShipHasInventory = fromShip.EmptyHolds >= amountToTransfer;
                            if (toShip.totalHolds < toShip.shipClass.maxHolds)
                            {
                                toShipCanReceiveInventory = true;

                                if ((toShip.totalHolds + amountToTransfer) > toShip.shipClass.maxHolds)
                                {
                                    amountToTransfer = toShip.shipClass.maxHolds - toShip.totalHolds;
                                }
                            }
                            else
                            {
                                toShipCanReceiveInventory = false;
                            }

                            invName = "hold(s)";
                        }
                        else if (itemKey == "fighter")
                        {
                            fromShipHasInventory = fromShip.fighters >= amountToTransfer;
                            if (toShip.fighters < toShip.shipClass.maxFighters)
                            {
                                toShipCanReceiveInventory = true;
                                if ((toShip.fighters + amountToTransfer) > toShip.shipClass.maxFighters)
                                {
                                    amountToTransfer = toShip.shipClass.maxFighters - toShip.fighters;
                                }
                            }
                            else
                            {
                                toShipCanReceiveInventory = false;
                            }

                            invName = "fighter(s)";
                        }
                        else if (itemKey == "shield")
                        {
                            fromShipHasInventory = fromShip.shields >= amountToTransfer;
                            if (toShip.shields < toShip.shipClass.maxShields)
                            {
                                toShipCanReceiveInventory = true;
                                if ((toShip.shields + amountToTransfer) > toShip.shipClass.maxShields)
                                {
                                    amountToTransfer = toShip.shipClass.maxShields - toShip.shields;
                                }
                            }
                            else
                            {
                                toShipCanReceiveInventory = false;
                            }

                            invName = "shield(s)";
                        }
                        else if (itemKey.StartsWith("item") || itemKey.StartsWith("tradegood") || itemKey.StartsWith("artifact") || itemKey.ToLower().StartsWith("crew"))
                        {

                            fromShipHasInventory = fromShip.GetInventoryCount(itemKey, false) >= amountToTransfer;
                            if (toShip.shipClass.IsShipClassAllowedToHaveItem(itemKey))
                            {
                                int maxAllowed = toShip.shipClass.GetInventoryItemMax(itemKey);
                                int amountOnToShip = toShip.GetInventoryCount(itemKey, false);

                                if (maxAllowed > 0)
                                {
                                    if (amountOnToShip < maxAllowed)
                                    {
                                        toShipCanReceiveInventory = true;

                                        if ((amountOnToShip + amountToTransfer) > maxAllowed)
                                        {
                                            amountToTransfer = maxAllowed - amountOnToShip;
                                        }
                                    }
                                    else
                                    {
                                        toShipCanReceiveInventory = false;
                                    }
                                }
                                else
                                {
                                    toShipCanReceiveInventory = true;
                                }
                            }
                            else
                            {
                                toShipCanReceiveInventory = false;
                            }

                            if (itemKey.StartsWith("tradegood"))
                            {
                                invName = galaxyManager.alienOps.GetTradeGoodNameForTradeGoodItemKey(galaxyID, itemKey);
                            }
                            else if (itemKey.StartsWith("artifact"))
                            {
                                invName = StringUtil.FormatVariableNameForDisplay(itemKey.Replace("artifact", "")) + "(s)";
                            }
                            else
                            {
                                invName = StringUtil.FormatVariableNameForDisplay(itemKey.Substring(4)) + "(s)";
                            }
                        }

                        if (fromShipHasInventory && toShipCanReceiveInventory && amountToTransfer > 0)
                        {
                            if (itemKey == "credit")
                            {
                                fromShip.credits -= amountToTransfer;
                                toShip.credits += amountToTransfer;
                            }
                            else if (itemKey == "fuel")
                            {
                                fromShip.fuelHolds -= amountToTransfer;
                                toShip.fuelHolds += amountToTransfer;
                            }
                            else if (itemKey == "organics")
                            {
                                fromShip.organicsHolds -= amountToTransfer;
                                toShip.organicsHolds += amountToTransfer;
                            }
                            else if (itemKey == "equipment")
                            {
                                fromShip.equipmentHolds -= amountToTransfer;
                                toShip.equipmentHolds += amountToTransfer;
                            }
                            else if (itemKey == "colonist")
                            {
                                fromShip.colonistHolds -= amountToTransfer;
                                toShip.colonistHolds += amountToTransfer;
                            }
                            else if (itemKey == "hold")
                            {
                                fromShip.totalHolds -= amountToTransfer;
                                toShip.totalHolds += amountToTransfer;
                            }
                            else if (itemKey == "fighter")
                            {
                                fromShip.fighters -= amountToTransfer;
                                toShip.fighters += amountToTransfer;
                            }
                            else if (itemKey == "shield")
                            {
                                fromShip.shields -= amountToTransfer;
                                toShip.shields += amountToTransfer;
                            }
                            else if (itemKey.StartsWith("item") || itemKey.StartsWith("tradegood") || itemKey.StartsWith("artifact") || itemKey.ToLower().StartsWith("crew"))
                            {
                                Inventory fromInv = fromShip.GetInventory(itemKey, false);
                                fromInv.count -= amountToTransfer;
                                if (fromInv.count == 0)
                                {
                                    fromShip.RemoveInventory(fromInv.inventoryID);
                                    Inventory.DeleteInventory(fromInv.inventoryID);
                                }
                                else
                                {
                                    Inventory.SaveInventory(fromInv);
                                }

                                Inventory toInv = null;
                                if (!itemKey.ToLower().StartsWith("crew"))
                                {
                                    toInv = toShip.GetInventory(itemKey, false);
                                }

                                if (toInv != null)
                                {
                                    toInv.count += amountToTransfer;
                                    Inventory.SaveInventory(toInv);
                                }
                                else
                                {
                                    toInv = Inventory.CreateInventory(itemKey, galaxyID, toShip.shipID, 0, 0, toShip.owningPlayerID, fromInv.itemDetails, false);
                                    toInv.count = amountToTransfer;
                                    Inventory.SaveInventory(toInv);
                                    toShip.inventory.Add(toInv);
                                }
                                invID = toInv.inventoryID;
                            }

                            Ship.SaveShip(fromShip);
                            Ship.SaveShip(toShip);

                            if (fromShip.owningPlayerID != toShip.owningPlayerID)
                            {
                                Message msg = new Message(galaxyID, fromShip.owningPlayerID, toShip.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "inventorytransferred");
                                msg.text = fromShip.shipName.ToUpper() + " TRANSFERRED " + amountToTransfer + " " + invName.ToUpper() + " TO " + toShip.shipName.ToUpper() + "!";
                                msg.data = itemKey + "_" + amountToTransfer + "_" + invID;
                                msg.fromShipID = fromShip.shipID;
                                msg.toShipID = toShip.shipID;
                                msg.sectorNumber = fromShip.currentSectorNumber ?? 0;
                                app.galaxyManager.messenger.SendPlayerMessage(galaxyID, toShip.owningPlayerID, msg, true);
                            }

                            return invID > 0 ? invID.ToString() : "1";
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetShipPassword(long galaxyID, long shipID, String newPassword, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (ship.owningCorporationID > 0)
                    {
                        // Corporate ship passwords are an administrative control. Read the
                        // corporation from the database here so a recent CEO transfer is
                        // respected even when the player snapshot is cached.
                        Corporation corporation = galaxyManager.corpOps.GetCorporationFromDatabase(
                            galaxyID,
                            ship.owningCorporationID,
                            "");

                        if (corporation == null
                            || corporation.corporationID != player.corporationID
                            || corporation.owningPlayerID != player.playerID)
                        {
                            return ProtocolCodes.FAILURE;
                        }
                    }

                    ship.password = (newPassword == "" || newPassword == "CLEAR") ? "" : newPassword;
                    Ship.SaveShip(ship);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String BoardShip(long galaxyID, long shipToBoardID, int sectorNumber, String oldPassword, String newPassword, int claimAsCorporate, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedPlayerShip = null;
                Ship committedBoardedShip = null;
                ShipOwnershipApprovalBoardingResult approvalRequest = null;
                long previousOwnerID = 0;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    approvalRequest = null;
                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID, sectorNumber);
                    if (shipToBoardID != player.currentShipID)
                    {
                        LoadLockedShip(connection, transaction, galaxyID, shipToBoardID);
                    }
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    Ship shipToBoard = playerShip != null && playerShip.shipID == shipToBoardID ? playerShip : LoadLockedShip(connection, transaction, galaxyID, shipToBoardID);

                    if (lockedPlayer == null || playerShip == null || shipToBoard == null
                        || lockedPlayer.currentShipID != playerShip.shipID
                        || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                        || playerShip.owningPlayerID != lockedPlayer.playerID)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "BOARD_SHIP", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (playerShip != null && shipToBoard != null && playerShip.shipID != shipToBoard.shipID)
                    {
                        shipToBoard.EnsureValidShipClass();

                        if ((playerShip.Location == shipToBoard.Location) && playerShip.currentPortID == shipToBoard.currentPortID && playerShip.currentPlanetID == shipToBoard.currentPlanetID && !shipToBoard.piloted && !playerShip.IsTowingShip)
                        {
                            int normalizedClaimAsCorporate = ShipOwnershipApprovalService.NormalizeClaimAsCorporate(lockedPlayer, claimAsCorporate);
                            Corporation owningCorporation = shipToBoard.owningCorporationID > 0
                                ? LoadLockedCorporation(connection, transaction, galaxyID, shipToBoard.owningCorporationID)
                                : null;
                            if (shipToBoard.owningCorporationID > 0 && owningCorporation == null)
                            {
                                return localResponse;
                            }

                            bool isCorporationCEO = ShipOwnershipApprovalService.IsCorporationCEO(owningCorporation, lockedPlayer);
                            bool hasCorporatePasswordMutation = shipToBoard.owningCorporationID > 0 && !String.IsNullOrEmpty(newPassword);
                            if (hasCorporatePasswordMutation && !isCorporationCEO)
                            {
                                // BoardShip retains its legacy argument for personal hulls, but a
                                // corporate password may only be changed through the CEO-authorized
                                // path. In particular, CLEAR cannot be smuggled through boarding.
                                localResponse = ProtocolCodes.FAILURE;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            bool playerOwnsCorporateShip = shipToBoard.owningCorporationID > 0 && shipToBoard.owningCorporationID == lockedPlayer.corporationID;
                            bool playerOwnsPersonalShip = shipToBoard.owningCorporationID == 0 && shipToBoard.owningPlayerID == lockedPlayer.playerID;
                            if (!playerOwnsCorporateShip && !playerOwnsPersonalShip && !String.IsNullOrEmpty(shipToBoard.password) && oldPassword != shipToBoard.password)
                            {
                                localResponse = ProtocolCodes.INVALID_PASSWORD;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            bool ownershipChanged = ShipEquipmentService.BoardingChangesEffectiveOwnership(shipToBoard, lockedPlayer, normalizedClaimAsCorporate);
                            if (ShipOwnershipApprovalService.RequiresApproval(shipToBoard, lockedPlayer, owningCorporation, normalizedClaimAsCorporate))
                            {
                                approvalRequest = galaxyManager.shipOwnershipApproval.GetOrCreateBoardingApproval(
                                    connection,
                                    transaction,
                                    galaxyID,
                                    shipToBoard,
                                    lockedPlayer,
                                    owningCorporation,
                                    normalizedClaimAsCorporate);
                                localResponse = approvalRequest.Response;
                                if (!approvalRequest.Approved)
                                {
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                            }

                            previousOwnerID = shipToBoard.owningPlayerID;

                            playerShip.piloted = false;
                            Ship.SaveShip(playerShip, connection, transaction);

                            shipToBoard.piloted = true;
                            shipToBoard.owningPlayerID = lockedPlayer.playerID;
                            shipToBoard.password = ownershipChanged ? "" : ShipEquipmentService.ResolveBoardingPassword(shipToBoard.password, newPassword);
                            shipToBoard.owningPlayerName = lockedPlayer.playerName;
                            shipToBoard.owningCorporationID = (normalizedClaimAsCorporate == 1) ? lockedPlayer.corporationID : 0;
                            shipToBoard.owningCorporationName = (normalizedClaimAsCorporate == 1) ? lockedPlayer.corporationName : "";
                            Ship.SaveShip(shipToBoard, connection, transaction);

                            lockedPlayer.currentShipID = shipToBoard.shipID;
                            Player.SavePlayer(lockedPlayer, connection, transaction);
                            committedPlayerShip = playerShip;
                            committedBoardedShip = shipToBoard;

                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null
                    && approvalRequest != null
                    && approvalRequest.ShouldNotifyCEO
                    && response == ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_REQUIRED + "|" + approvalRequest.ApprovalID)
                {
                    ShipOwnershipApprovalBoardingResult capturedApprovalRequest = approvalRequest;
                    RunPostCommitSafely(galaxyID, user != null ? user.userID : 0, player.playerID, "shipownershipapproval", () =>
                        galaxyManager.shipOwnershipApproval.SendBoardingApprovalNotification(galaxyID, capturedApprovalRequest));
                }
                if (replayResponse == null && response == ProtocolCodes.SUCCESS && committedPlayerShip != null && committedBoardedShip != null)
                {
                    if (previousOwnerID > 0 && previousOwnerID != player.playerID)
                    {
                        Player previousOwner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, previousOwnerID);
                        previousOwner?.ships.TryRemove(committedBoardedShip.shipID, out _);
                    }

                    player.ships[committedPlayerShip.shipID] = committedPlayerShip;
                    player.ships[committedBoardedShip.shipID] = committedBoardedShip;
                    player.currentShipID = committedBoardedShip.shipID;

                    foreach (Ship cachedShip in GetAllShipsInCache(galaxyID))
                    {
                        if (cachedShip.shipID == committedPlayerShip.shipID)
                        {
                            cachedShip.piloted = false;
                        }
                        else if (cachedShip.shipID == committedBoardedShip.shipID)
                        {
                            cachedShip.piloted = true;
                            cachedShip.owningPlayerID = committedBoardedShip.owningPlayerID;
                            cachedShip.password = committedBoardedShip.password;
                            cachedShip.owningPlayerName = committedBoardedShip.owningPlayerName;
                            cachedShip.owningCorporationID = committedBoardedShip.owningCorporationID;
                            cachedShip.owningCorporationName = committedBoardedShip.owningCorporationName;
                        }
                    }

                    foreach (Ship changedShip in new[] { committedBoardedShip, committedPlayerShip })
                    {
                        Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                        msg.shipID = changedShip.shipID;
                        msg.sectorNumber = changedShip.currentSectorNumber ?? 0;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, changedShip.currentSectorNumber ?? 0, msg);
                    }

                    if (committedPlayerShip.currentSectorNumber >= 1 && committedPlayerShip.currentSectorNumber <= 10 && committedPlayerShip.currentPortID == 0 && committedPlayerShip.currentPlanetID == 0)
                    {
                        galaxyManager.galaxyOps.CheckAndRelocateOvercrowdedFedspaceShip(galaxy, committedPlayerShip, committedPlayerShip.currentSectorNumber ?? 0);
                    }
                }
                return replayResponse ?? response;
            }


            return ProtocolCodes.FAILURE;
        }

        public String TowShip(long galaxyID, long shipToTowID, int sectorNumber, String password, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedTowingShip = null;
                Ship committedTowedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID, sectorNumber);
                    if (shipToTowID != player.currentShipID)
                    {
                        LoadLockedShip(connection, transaction, galaxyID, shipToTowID);
                    }
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    Ship shipToTow = playerShip != null && playerShip.shipID == shipToTowID ? playerShip : LoadLockedShip(connection, transaction, galaxyID, shipToTowID);

                    if (lockedPlayer == null || playerShip == null || shipToTow == null
                        || lockedPlayer.currentShipID != playerShip.shipID
                        || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                        || playerShip.owningPlayerID != lockedPlayer.playerID)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "TOW_SHIP", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (playerShip != null && shipToTow != null && playerShip.shipID != shipToTow.shipID)
                    {
                        shipToTow.EnsureValidShipClass();

                        if ((playerShip.Location == shipToTow.Location) && playerShip.currentPortID == shipToTow.currentPortID && playerShip.currentPlanetID == shipToTow.currentPlanetID && playerShip.towingShipID == 0 && playerShip.beingTowedByShipID == 0 && shipToTow.beingTowedByShipID == 0 && shipToTow.towingShipID == 0)
                        {
                            bool playerOwnsCorporateShip = shipToTow.owningCorporationID > 0 && lockedPlayer.corporationID > 0 && shipToTow.owningCorporationID == lockedPlayer.corporationID;
                            bool playerOwnsPersonalShip = shipToTow.owningCorporationID == 0 && shipToTow.owningPlayerID == lockedPlayer.playerID;
                            if (!playerOwnsCorporateShip && !playerOwnsPersonalShip && !shipToTow.disabled && shipToTow.password.Length > 0 && password != shipToTow.password)
                            {
                                localResponse = ProtocolCodes.INVALID_PASSWORD;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            shipToTow.beingTowedByShipID = playerShip.shipID;
                            if (shipToTow.disabled)
                            {
                                shipToTow.owningPlayerID = player.playerID;
                                shipToTow.owningPlayerName = player.playerName;
                                shipToTow.owningCorporationID = player.corporationID;
                                shipToTow.owningCorporationName = player.corporationName;
                                shipToTow.password = "";
                            }

                            Ship.SaveShip(shipToTow, connection, transaction);

                            playerShip.towingShipID = shipToTow.shipID;
                            Ship.SaveShip(playerShip, connection, transaction);


                            committedTowingShip = playerShip;
                            committedTowedShip = shipToTow;

                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null && response == ProtocolCodes.SUCCESS)
                {
                    if (committedTowedShip != null && committedTowedShip.owningPlayerID == player.playerID)
                    {
                        player.ships[committedTowedShip.shipID] = committedTowedShip;
                    }
                    if (committedTowingShip != null && committedTowingShip.owningPlayerID == player.playerID)
                    {
                        player.ships[committedTowingShip.shipID] = committedTowingShip;
                    }
                    SynchronizeTowStateAndNotify(galaxyID, player.playerID, committedTowingShip, committedTowedShip);
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String ReleaseTow(long galaxyID, long shipID, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                string replayResponse = null;
                Ship committedTowingShip = null;
                Ship committedTowedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID, player.currentSectorNumber ?? 0);
                    if (shipID != player.currentShipID)
                    {
                        LoadLockedShip(connection, transaction, galaxyID, shipID);
                    }
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    Ship ship = playerShip != null && playerShip.shipID == shipID ? playerShip : LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (lockedPlayer == null || playerShip == null || ship == null
                        || shipID != lockedPlayer.currentShipID
                        || playerShip.shipID != lockedPlayer.currentShipID
                        || playerShip.owningPlayerID != lockedPlayer.playerID)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "RELEASE_TOW", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (ship != null && ship.towingShipID > 0)
                    {
                        Ship towedShip = LoadLockedShip(connection, transaction, galaxyID, ship.towingShipID);
                        if (towedShip == null) { return localResponse; }
                        towedShip.beingTowedByShipID = 0;
                        Ship.SaveShip(towedShip, connection, transaction);

                        ship.towingShipID = 0;
                        Ship.SaveShip(ship, connection, transaction);

                        committedTowingShip = ship;
                        committedTowedShip = towedShip;

                        localResponse = ProtocolCodes.SUCCESS;
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    }
                    return localResponse;
                });
                if (replayResponse == null && response == ProtocolCodes.SUCCESS)
                {
                    if (committedTowedShip != null && committedTowedShip.owningPlayerID == player.playerID)
                    {
                        player.ships[committedTowedShip.shipID] = committedTowedShip;
                    }
                    if (committedTowingShip != null && committedTowingShip.owningPlayerID == player.playerID)
                    {
                        player.ships[committedTowingShip.shipID] = committedTowingShip;
                    }
                    SynchronizeTowStateAndNotify(galaxyID, player.playerID, committedTowingShip, committedTowedShip);
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String BreakTow(long galaxyID, long shipID, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                string replayResponse = null;
                Ship committedTowingShip = null;
                Ship committedTowedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID, player.currentSectorNumber ?? 0);
                    if (shipID != player.currentShipID)
                    {
                        LoadLockedShip(connection, transaction, galaxyID, shipID);
                    }
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    Ship ship = playerShip != null && playerShip.shipID == shipID ? playerShip : LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (lockedPlayer == null || playerShip == null || ship == null
                        || shipID != lockedPlayer.currentShipID
                        || playerShip.shipID != lockedPlayer.currentShipID
                        || playerShip.owningPlayerID != lockedPlayer.playerID)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "BREAK_TOW", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (ship != null && ship.beingTowedByShipID > 0)
                    {
                        Ship towingShip = LoadLockedShip(connection, transaction, galaxyID, ship.beingTowedByShipID);
                        if (towingShip == null) { return localResponse; }

                        ship.beingTowedByShipID = 0;
                        Ship.SaveShip(ship, connection, transaction);

                        towingShip.towingShipID = 0;
                        Ship.SaveShip(towingShip, connection, transaction);
                        

                        committedTowingShip = towingShip;
                        committedTowedShip = ship;

                        localResponse = ProtocolCodes.SUCCESS;
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    }
                    return localResponse;
                });
                if (replayResponse == null && response == ProtocolCodes.SUCCESS)
                {
                    SynchronizeTowStateAndNotify(galaxyID, player.playerID, committedTowingShip, committedTowedShip);
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        private void SynchronizeTowStateAndNotify(long galaxyID, long playerID, Ship towingShip, Ship towedShip)
        {
            if (towingShip == null || towedShip == null)
            {
                return;
            }

            foreach (Ship cachedShip in GetAllShipsInCache(galaxyID))
            {
                if (cachedShip.shipID == towingShip.shipID)
                {
                    cachedShip.towingShipID = towingShip.towingShipID;
                }
                else if (cachedShip.shipID == towedShip.shipID)
                {
                    cachedShip.beingTowedByShipID = towedShip.beingTowedByShipID;
                }
            }

            foreach (Ship changedShip in new[] { towingShip, towedShip })
            {
                Message msg = new Message(galaxyID, playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                msg.shipID = changedShip.shipID;
                msg.sectorNumber = changedShip.currentSectorNumber ?? 0;
                galaxyManager.messenger.SendSectorMessage(galaxyID, changedShip.currentSectorNumber ?? 0, msg);
            }
        }

        public String PlaceShip(long galaxyID, long shipID, int toSectorNumber, long playerID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = playerID > 0 ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, playerID) : galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);            

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null)
                {
                    Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, toSectorNumber);

                    if (sector == null)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    player.lastLocationType = LocationType.Core; player.lastSectorNumber = player.currentSectorNumber;
                    player.locationType = LocationType.Core; player.currentSectorNumber = toSectorNumber;
                    Player.SavePlayer(player);

                    ship.lastLocationType = LocationType.Core; ship.lastSectorNumber = ship.currentSectorNumber;
                    ship.locationType = LocationType.Core; ship.currentSectorNumber = toSectorNumber;
                    ship.currentPlanetID = 0;
                    ship.currentPortID = 0;
                    ship.dockDate = new DateTime(2000, 1, 1);
                    ship.inCitadelOnCurrentPlanet = false;
                    ship.sectorEntryStatus = 1;
                    ship.sectorEntryReport = "";
                    ship.landingReport = "";
                    ship.failedOfferCount = 0;
                    ship.failedOfferPortID = 0;
                    Ship.SaveShip(ship);

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, sector);

                    return ProtocolCodes.SUCCESS;
                }
            }
            return ProtocolCodes.FAILURE;
        }

        public String JettisonCargo(long galaxyID, long shipID, int sectorNumber, String itemKey, int invID, int amount, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && (ship.Location.IsInCore && ship.currentSectorNumber == sector.sectorNumber) && !sector.IsImperialSpace && !sector.safeZone)
                {
                    if (invID > 0)
                    {
                        Inventory inv = ship.GetInventoryItemByID(invID);

                        if (inv != null)
                        {
                            inv.count -= amount;
                            if (inv.count <= 0)
                            {
                                ship.RemoveInventory(invID);
                                Inventory.DeleteInventory(invID);
                            }
                            else
                            {
                                Inventory.SaveInventory(inv);
                            }

                            return ProtocolCodes.SUCCESS;
                        }
                    }
                    else
                    {
                        if (itemKey == "fuel")
                        {
                            ship.fuelHolds -= amount;
                            if (ship.fuelHolds < 0)
                            {
                                ship.fuelHolds = 0;
                            }
                        }
                        else if (itemKey == "organics")
                        {
                            ship.organicsHolds -= amount;
                            if (ship.organicsHolds < 0)
                            {
                                ship.organicsHolds = 0;
                            }
                        }
                        else if (itemKey == "equipment")
                        {
                            ship.equipmentHolds -= amount;
                            if (ship.equipmentHolds < 0)
                            {
                                ship.equipmentHolds = 0;
                            }
                        }
                        else if (itemKey == "shields")
                        {
                            ship.shields -= amount;
                            if (ship.shields < 0)
                            {
                                ship.shields = 0;
                            }
                        }
                        else if (itemKey == "fighters")
                        {
                            ship.fighters -= amount;
                            if (ship.fighters < 0)
                            {
                                ship.fighters = 0;
                            }
                        }
                        else if (itemKey == "colonists")
                        {
                            if (amount > ship.colonistHolds)
                            {
                                amount = ship.colonistHolds;
                            }

                            ship.colonistHolds -= amount;                           

                            player.alignment -= amount;
                            Player.SavePlayer(player);
                            
                            Ship.SaveShip(ship);

                            List<string> messages = new List<string>
                            {
                                "WE HOPE YOU ARE HAPPY WITH YOURSELF. YOU JUST MURDERED [AMOUNT] INNOCENT PEOPLE. YOU MONSTER.",
                                "YOU DID THIS. [AMOUNT] INNOCENT COLONISTS ARE DEAD BECAUSE OF YOU.",
                                "YOUR ACTIONS RESULTED IN THE DEATH OF [AMOUNT] CIVILIANS. HISTORY WILL REMEMBER THIS.",
                                "THE FEDERATION DOES NOT EXCUSE MASS MURDER. [AMOUNT] LIVES WERE LOST.",
                                "YOU CALL THIS NECESSARY? [AMOUNT] COLONISTS PAID THE PRICE.",
                                "FEDERATION RECORD UPDATED. CIVILIAN CASUALTIES: [AMOUNT].",
                                "INCIDENT LOGGED. [AMOUNT] NON-COMBATANT DEATHS ATTRIBUTED TO YOUR DECISION.",
                                "THE FEDERATION DOES NOT AUTHORIZE COLONIST TERMINATION. CASUALTIES: [AMOUNT].",
                                "THIS ACTION VIOLATES FEDERATION COLONIAL PROTECTION STATUTES.",
                                "THE FEDERATION WAS FOUNDED TO PROTECT COLONISTS, NOT BURY THEM. [AMOUNT] ARE DEAD.",
                                "NO STRATEGIC GOAL JUSTIFIES THE DEATH OF [AMOUNT] INNOCENTS.",
                                "YOU CROSSED A LINE. [AMOUNT] COLONISTS WILL NEVER GO HOME.",
                                "THE FEDERATION WILL NOT FORGET WHAT YOU HAVE DONE HERE.",
                                "COLONY STATUS: SILENT. POPULATION LOST: [AMOUNT].",
                                "SURVIVOR TRANSMISSIONS HAVE CEASED. [AMOUNT] DEAD.",
                                "THIS WORLD WILL BE REMEMBERED BY A NUMBER. [AMOUNT].",
                                "THE COLONISTS TRUSTED YOU."
                            };

                            string selectedMessage = messages[app.GetRandom().Next(messages.Count)];
                            selectedMessage = selectedMessage.Replace("[AMOUNT]", amount.ToString());

                            return "1" + Constants.TW_SEPARATOR + selectedMessage;
                        }

                        Ship.SaveShip(ship);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetTrackedShips(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetTrackedShips", new Dictionary<String, dynamic>() {
                         { "@GalaxyID", galaxyID },
                         { "@TrackerOwningPlayerID", player.playerID },
                         { "@TrackerOwningCorporationID", player.corporationID },
                        });

                List<Ship> ships = new List<Ship>();

                foreach (DataRow row in dt.Rows)
                {
                    Ship ship = Ship.LoadShip(row);
                    GalaxyCache gc = galaxyManager.galaxyCaches[galaxyID];
                    ship.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(ship.shipClassKey, out ShipClass sc)) ? sc : null;
                    ship.PrepareForSerialization(); // safe because right out of db
                    ships.Add(ship);
                }

                return JsonConvert.SerializeObject(ships);
            }

            return ProtocolCodes.FAILURE;
        }

        public String SaveTradeRoute(long galaxyID, long shipID, String tradeRouteName, String goodsAllocation, String tradeRoutePath, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && !ship.piloted && player.currentShipID != ship.shipID)
                {
                    if (tradeRoutePath != null && tradeRoutePath.StartsWith(ship.currentSectorNumber + "_"))
                    {
                        if (ship.tradeRoutePath == "" && ship.lastRouteEarnings == 0)
                        {
                            // this is a new path for this ship
                            int setupCost = ship.totalHolds * 50;

                            if (player.CurrentShip.credits < setupCost)
                            {
                                return ProtocolCodes.FAILURE;
                            }

                            player.CurrentShip.credits -= setupCost;
                            Ship.SaveShip(player.CurrentShip);
                        }

                        ship.tradeRouteName = tradeRouteName;
                        ship.tradeRouteGoodsAllocation = goodsAllocation;
                        ship.tradeRoutePath = tradeRoutePath;
                        ship.lastRouteResult = "N/A";
                        ship.lastRouteEarnings = 0;

                        Ship.SaveShip(ship);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeleteTradeRoute(long galaxyID, long shipID, SectorumUser user) 
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null)
                {
                    ship.tradeRouteName = "";
                    ship.tradeRouteGoodsAllocation = "";
                    ship.tradeRoutePath = "";
                    ship.lastRouteResult = "";
                    ship.lastRouteEarnings = 0;

                    Ship.SaveShip(ship);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SaveColonyRoute(long galaxyID, long shipID, String colonyRouteName, String colonyRoutePath, long colonyRoutePlanetID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && !ship.piloted && player.currentShipID != ship.shipID)
                {
                    if (colonyRoutePath != null && colonyRoutePath.StartsWith("1_"))
                    {
                        // Validate the target planet is owned by the player or their corp
                        string[] pathParts = colonyRoutePath.Split('_');
                        int destSectorNumber = Convert.ToInt32(pathParts[pathParts.Length - 1]);
                        Sector destSector = galaxyManager.sectorOps.GetSector(galaxyID, destSectorNumber);

                        if (destSector != null)
                        {
                            Planet destPlanet = destSector.GetPlanet(colonyRoutePlanetID);

                            if (destPlanet != null && (destPlanet.owningPlayerID == player.playerID || (destPlanet.owningCorporationID > 0 && destPlanet.owningCorporationID == player.corporationID)))
                            {
                                if (ship.colonyRoutePath == "" && ship.lastColonyRouteColonists == 0)
                                {
                                    // this is a new route for this ship - charge setup cost
                                    int setupCost = ship.totalHolds * 50;

                                    if (player.CurrentShip.credits < setupCost)
                                    {
                                        return ProtocolCodes.FAILURE;
                                    }

                                    player.CurrentShip.credits -= setupCost;
                                    Ship.SaveShip(player.CurrentShip);
                                }

                                ship.colonyRouteName = colonyRouteName;
                                ship.colonyRoutePath = colonyRoutePath;
                                ship.colonyRoutePlanetID = colonyRoutePlanetID;
                                ship.lastColonyRouteResult = "N/A";
                                ship.lastColonyRouteColonists = 0;

                                Ship.SaveShip(ship);

                                return ProtocolCodes.SUCCESS;
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeleteColonyRoute(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null)
                {
                    ship.colonyRouteName = "";
                    ship.colonyRoutePath = "";
                    ship.colonyRoutePlanetID = 0;
                    ship.lastColonyRouteResult = "";
                    ship.lastColonyRouteColonists = 0;

                    Ship.SaveShip(ship);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String BuyShipInventoryItem(long galaxyID, long shipID, int sectorNumber, String itemKey, int amountToBuy, SectorumUser user)
        {
            if (amountToBuy <= 0 || amountToBuy > 100)
            {
                return ProtocolCodes.INVALID_TRANSFER;
            }
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == shipID && (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber))
                {
                    long authoritativePrice = 10000L * amountToBuy; // Alien trade-good prices are fixed
                    if (ship.credits >= authoritativePrice)
                    {
                        if (itemKey != "")
                        {
                            int invItemMax = ship.shipClass.GetInventoryItemMax(itemKey);

                            if (invItemMax == 0 || (ship.GetInventoryCount(itemKey, true) + amountToBuy) <= invItemMax)
                            {
                                if (itemKey.StartsWith("tradegood"))
                                {
                                    AlienClass alienClass = galaxyCache.alienClasses[itemKey.Replace("tradegood", "")];

                                    if (alienClass != null)
                                    {
                                        // we have an alien trade good; validate that there is an alien in the sector
                                        if (sector.HasAlienPresence(alienClass))
                                        {
                                            Inventory inv = ship.GetInventory(itemKey, false);

                                            if (inv != null)
                                            {
                                                inv.count += amountToBuy;
                                                Inventory.SaveInventory(inv);
                                            }
                                            else
                                            {
                                                inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                                                inv.count = amountToBuy;
                                                Inventory.SaveInventory(inv);
                                                ship.inventory.Add(inv);
                                            }

                                            ship.credits -= authoritativePrice;                                                                                     

                                            return inv.inventoryID.ToString();
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SellShipInventoryItem(long galaxyID, long shipID, long inventoryID, int sellPrice, int amountToSell, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == shipID)
                {
                    Inventory inv = ship.GetInventoryItemByID(inventoryID);

                    if (inv != null)
                    {
                        amountToSell = amountToSell > inv.count ? inv.count : amountToSell;

                        if (inv.itemKey.StartsWith("tradegood"))
                        {
                            String alienClassKey = inv.itemKey.Replace("tradegood", "");
                            int? remaining = galaxyManager.alienRelationshipService.ReduceDebt(player, alienClassKey, 1);

                            if (remaining == null || remaining == 0)
                            {
                                if (galaxyManager.alienRelationshipService.AddTradeAlly(player, alienClassKey))
                                {
                                    Player.SavePlayer(player);
                                }
                            }
                        }

                        inv.count -= amountToSell;

                        if (inv.count == 0)
                        {
                            ship.RemoveInventory(inventoryID);
                            Inventory.DeleteInventory(inventoryID);
                        }
                        else
                        {
                            Inventory.SaveInventory(inv);
                        }

                        ship.credits += sellPrice;

                        Ship.SaveShip(ship);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public bool IsCrewMemberInUse(long galaxyID, String crewName)
        {
            DataTable dt = db.ExecuteStoredProcedure("IsCrewMemberInUse", new Dictionary<String, dynamic>() {
            { "@GalaxyID", galaxyID },
            { "@CrewMemberName", crewName },
            });

            if (dt.Rows.Count > 0)
            {
                return (int)dt.Rows[0]["CrewExists"] == 1;
            }

            return false;
        }

        public String SetStealthMode(long galaxyID, long shipID, bool enabled, SectorumUser user)
        {

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == shipID)
                {
                    if (ship.shipClass.stealthCapable)
                    {
                        ship.stealthModeEnabled = enabled;
                        Ship.SaveShip(ship);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }
             
            return ProtocolCodes.FAILURE;
        }

        public void ClearStagnantDockedShips(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            DataTable dt = db.ExecuteStoredProcedure("GetStagnantDockedShips", new Dictionary<string, dynamic> {
                { "@GalaxyID", galaxyID }
            });

            // now update any cached data that may have contained a ship that was expelled
            foreach (DataRow dr in dt.Rows)
            {
                long shipID = (long)dr["StagnantShipID"];
                long playerID = (long)dr["OwningPlayerID"];
                long userID = (long)dr["UserID"];
                long portID = (long)dr["CurrentPortID"];
                int sectorNumber = dr["CurrentSectorNumber"] != DBNull.Value ? (int)dr["CurrentSectorNumber"] : 0;

                SectorumUser user = new SectorumUser();
                user.userID = userID;

                DisembarkShip(galaxyID, shipID, sectorNumber, portID, user, true);
            }
        }

        public String DoCommunicationsOfficerChecks(long galaxyID, long shipID, int sectorNumber, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == shipID && (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber))
                {
                    List<Sector> nearbySectors = galaxyManager.sectorOps.GetSectorsXJumpsAway(galaxy, sectorNumber, 2, false, false, false, false, true);

                    bool nearbyAdventures = false;

                    foreach (Sector ns in nearbySectors)
                    {
                        if (ns.adventureType != "")
                        {
                            nearbyAdventures = true;
                            break;
                        }
                    }

                    bool nearbyShips = false;

                    foreach (Sector ns in nearbySectors)
                    {
                        if (ns.lastScanShipCount == -1)
                        {
                            // this forces a last scan ship count to be set (we are using that value to try to run the getships command as little as possible)
                            // the last ships scan value will sometimes be a little off, but it gets reset pretty often under normal operations, so hopefully
                            // it will be ok; plus, i'm ok with comm officer scans not being perfect data
                            ns.GetShipsInSector(true, true, true, false); 
                        }

                        if (ns.lastScanShipCount > 0)
                        {
                            nearbyShips = true;
                            break;
                        }
                    }

                    return sectorNumber + "." + (nearbyAdventures ? "1" : "0") + "." + (nearbyShips ? "1" : "0");
                }
            }

            return ProtocolCodes.FAILURE;
        }
    }
}
