using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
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
    public class ShipMovementService : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public ShipMovementService(GalaxyManager gm)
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

        #region MoveShip Helper Methods

        /// <summary>
        /// Validates preconditions for moving a ship. Returns an error string if invalid, empty string if valid.
        /// </summary>
        private String ValidateMoveRequest(Ship ship, Player player, long galaxyID, int toSn, bool usingWormDrive, bool usingAutopilot, bool usingCompass, String preferredPath)
        {
            if (!ship.Location.IsInCore)
            {
                return ProtocolCodes.FAILURE + "|NOT_IN_CORE";
            }

            if (usingWormDrive && (preferredPath == "NONE" || preferredPath == "" || !ship.HasWormDrive || ship.IsTowingShip))
            {
                return ProtocolCodes.FAILURE + "|WORMDRIVE_INVALID|path=" + preferredPath + "|hasWD=" + ship.HasWormDrive + "|towing=" + ship.IsTowingShip;
            }

            if (usingAutopilot && (preferredPath == "NONE" || preferredPath == ""))
            {
                return ProtocolCodes.FAILURE + "|AUTOPILOT_NO_PATH|path=" + preferredPath;
            }

            if (ship.currentPlanetID > 0 || ship.currentPortID > 0 || ship.IsBeingTowed)
            {
                return ProtocolCodes.FAILURE + "|NOT_IN_OPEN_SPACE|portID=" + ship.currentPortID + "|planetID=" + ship.currentPlanetID + "|towed=" + ship.IsBeingTowed;
            }

            if (usingCompass && (ship.IsTowingShip || ship.IsBeingTowed))
            {
                return ProtocolCodes.FAILURE + "|COMPASS_TOWING";
            }

            if (usingCompass)
            {
                if (!ship.ShipHasInventory("artifactCelestialCompass", false))
                {
                    return ProtocolCodes.FAILURE + "|NO_COMPASS";
                }

                if (player.visitedSectorData == null || !player.visitedSectorDataLoaded)
                {
                    galaxyManager.playerOps.GetVisitedSectorDataDictionary(galaxyID, player);
                }

                if (!player.visitedSectorData.ContainsKey(toSn))
                {
                    return ProtocolCodes.FAILURE + "|SECTOR_NOT_VISITED|sn=" + toSn;
                }
            }

            if (galaxyManager.shipCombat.DoBattleInProgressCheck(galaxyID, player.playerID) != "")
            {
                return ProtocolCodes.IN_BATTLE;
            }

            if (ship == null || player.currentShipID != ship.shipID)
            {
                return ProtocolCodes.FAILURE + "|SHIP_MISMATCH|shipID=" + ship?.shipID + "|currentShipID=" + player.currentShipID;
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
            Sector currentSector, int startSector, bool usingWormDrive, String tractorBeamResults, ShipActionResult sar, SectorumUser user, bool usingCompass)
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
            if (usingCompass)
            {
                sar.data = "COMPASS";
            }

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
                galaxyManager.shipOps.CheckForKarenHail(galaxyID, currentSector, ship);
                galaxyManager.shipOps.CheckForScrapsInteraction(galaxyID, currentSector, ship);
            }

            // The towing ship has physically reached this sector even when entry hazards
            // leave it waiting on a stay/retreat decision. Keep the tow visible beside it;
            // a later retreat moves both ships back through ContinueShipMove.
            if (ship.IsTowingShip)
            {
                FinishTowedShipMove(ship, galaxy, currentSector);
            }

            return entryResult;
        }

        #endregion

        public String MoveShip(long galaxyID, long shipID, int toSn, bool usingWormDrive, bool usingAutopilot, String preferredPath, String autopilotMode, bool usingCompass, bool allowRedSectors, int requestedDestinationSector, SectorumUser user)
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
                        return ProtocolCodes.FAILURE + "|PATH_PARSE_ERROR|segment=" + s;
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
                    return ProtocolCodes.FAILURE + "|PATH_INVALID_WARP";
                }
            }

            if ((usingWormDrive || usingAutopilot) && wormAutoPathArr.Count == 0)
            {
                return ProtocolCodes.FAILURE + "|WORM_AUTO_EMPTY_PATH";
            }

            if (usingAutopilot && !MapRoutePolicy.DoesPathTerminateAtRequestedDestination(wormAutoPathArr, requestedDestinationSector))
            {
                return ProtocolCodes.FAILURE + "|" + ProtocolCodes.AUTOPILOT_DESTINATION_MISMATCH
                    + "|requested=" + requestedDestinationSector
                    + "|pathEnd=" + wormAutoPathArr[wormAutoPathArr.Count - 1];
            }

            if (usingAutopilot)
            {
                HashSet<int> redSectors = galaxyManager.sectorOps.GetPlayerRedMapNoteSectors(galaxyID, player.playerID);
                if (redSectors.Contains(toSn) && MapRoutePolicy.IsRedSectorBlocked(toSn, wormAutoPathArr.Count, requestedDestinationSector, allowRedSectors))
                {
                    return ProtocolCodes.FAILURE + "|" + ProtocolCodes.AUTOPILOT_RED_SECTOR + "|sector=" + toSn;
                }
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
                    String entryResult = HandleSectorEntry(galaxyID, galaxy, galaxyCache, player, ship, currentSector, startSector, usingWormDrive, tractorBeamResults, sar, user, usingCompass);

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
                                // The final Express destination is a real arrival,
                                // so a hostile encounter there must still warn the
                                // commander. Intermediate Express hops are handled
                                // below without scheduling a stale warning.
                                galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, currentSector.sectorNumber, user);
                                return entryResult; // we reached our final sector
                            }
                            else
                            {
                                if (autopilotMode == "standard")
                                {
                                    if (currentSector.planets.Count > 0)
                                    {
                                        galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, currentSector.sectorNumber, user);
                                        return entryResult;
                                    }

                                    if (currentSector.hasPort)
                                    {
                                        galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, currentSector.sectorNumber, user);
                                        return entryResult;
                                    }

                                    List<Ship> currentSectorShips = currentSector.GetShipsInSector(true, true, true, true, true);

                                    foreach (Ship css in currentSectorShips)
                                    {
                                        if (css.owningPlayerID != player.playerID || (css.owningCorporationID > 0 && css.owningCorporationID != player.corporationID))
                                        {
                                            galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, currentSector.sectorNumber, user);
                                            return entryResult;
                                        }
                                    }

                                    // Nav Sentinel autopilot pre-scan: check next sector for lethal dangers before moving into it
                                    if (ship.ShipHasInventory("itemNavSentinel", false) && (ship.HasGravityScanner || ship.HasSpectrographicScanner))
                                    {
                                        Sector nextSector = galaxyManager.sectorOps.GetSector(galaxyID, wormAutoPathArr[0]);

                                        if (nextSector != null)
                                        {
                                            bool navSentinelDanger = false;
                                            List<String> threats = new List<String>();

                                            if (nextSector.navHaz > 0)
                                            {
                                                navSentinelDanger = true;
                                                if (ship.HasSpectrographicScanner)
                                                {
                                                    threats.Add("Navigation hazard (" + nextSector.navHaz.ToString("F1") + "%)");
                                                }
                                            }

                                            foreach (SectorItem si in nextSector.sectorItems)
                                            {
                                                if (si.itemKey == "fighters" && si.itemCount > 0)
                                                {
                                                    bool isEnemy = (si.itemData.Contains("personal") && si.owningPlayerID != player.playerID) ||
                                                                   (si.itemData.Contains("corporate") && si.owningCorporationID != player.corporationID);
                                                    if (isEnemy)
                                                    {
                                                        navSentinelDanger = true;
                                                        if (ship.HasSpectrographicScanner)
                                                        {
                                                            threats.Add("Enemy fighters (" + si.itemCount + ")");
                                                        }
                                                    }
                                                }
                                                else if (si.itemKey == "itemSentryMine" && si.itemCount > 0)
                                                {
                                                    bool isEnemy = (si.itemData.Contains("personal") && si.owningPlayerID != player.playerID) ||
                                                                   (si.itemData.Contains("corporate") && si.owningCorporationID != player.corporationID);
                                                    if (isEnemy)
                                                    {
                                                        navSentinelDanger = true;
                                                        if (ship.HasSpectrographicScanner)
                                                        {
                                                            threats.Add("Sentry mines (" + si.itemCount + ")");
                                                        }
                                                    }
                                                }
                                            }

                                            if (navSentinelDanger)
                                            {
                                                String navSentinelWarning = "";
                                                if (ship.HasSpectrographicScanner)
                                                {
                                                    navSentinelWarning = "\n\nNAV SENTINEL: Autopilot disengaged — danger detected in Sector #" + wormAutoPathArr[0] + ":\n• " + string.Join("\n• ", threats);
                                                }
                                                else
                                                {
                                                    navSentinelWarning = "\n\nNAV SENTINEL: Autopilot disengaged — anomaly detected in Sector #" + wormAutoPathArr[0] + ".";
                                                }

                                                // Append warning to entry result and stop autopilot
                                                galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, currentSector.sectorNumber, user);
                                                String[] entryParts = entryResult.Split(new String[] { Constants.TW_SEPARATOR }, StringSplitOptions.None);
                                                if (entryParts.Length >= 2)
                                                {
                                                    return entryParts[0] + navSentinelWarning + Constants.TW_SEPARATOR + entryParts[1];
                                                }
                                                else
                                                {
                                                    return entryResult + navSentinelWarning;
                                                }
                                            }
                                        }
                                    }
                                }

                                return MoveShip(galaxyID, shipID, wormAutoPathArr[0], false, true, string.Join("_", wormAutoPathArr), autopilotMode, usingCompass, allowRedSectors, requestedDestinationSector, user);
                            }
                        }
                        else
                        {
                            return ProtocolCodes.FAILURE;
                        }
                    }
                    else
                    {
                        if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR)
                        {
                            galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, currentSector.sectorNumber, user);
                        }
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
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID &&
                    (ship.Location.IsInCore && ship.currentSectorNumber == toSN) &&
                    ship.currentPlanetID == 0 && ship.currentPortID == 0 &&
                    !ship.IsBeingTowed)
                {
                    ShipActionResult sar = new ShipActionResult(ship.shipID, ship.currentSectorNumber ?? 0);

                    // The persisted ship status is authoritative. Never trust a
                    // client-supplied starting phase to skip an unresolved entry.
                    String entryResult = sector.DoShipSectorEntryPhase(galaxy, player, ship, ship.sectorEntryStatus, ship.sectorEntryReport, stepAction, false, sar);
                    sar.sectorEntryStatus = ship.sectorEntryStatus;
                    sar.stoppingSector = ship.currentSectorNumber ?? 0;

                    entryResult += Constants.TW_SEPARATOR + sar.ToJson();

                    if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR && ship.IsTowingShip)
                    {
                        // Stay keeps the tow in the destination; retreat changes the towing
                        // ship's current sector, so resolve the authoritative final sector
                        // before moving the tow.
                        Sector finishSector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);
                        if (finishSector != null)
                        {
                            FinishTowedShipMove(ship, galaxy, finishSector);
                        }
                    }

                    if (ship.sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR)
                    {
                        galaxyManager.shipCombat.ScheduleHostileEncounter(galaxyID, ship.shipID, ship.currentSectorNumber ?? 0, user);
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

            if (towingPlayer != null && towingPlayer.ships != null)
            {
                foreach (Ship pship in towingPlayer.ships.Values)
                {
                    if (pship.shipID == towingShip.towingShipID)
                    {
                        towedShip = pship;
                        break;
                    }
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

            if (ShouldRelocateTowedShip(towingShip, towedShip))
            {
                galaxyManager.sectorOps.GetSector(towingShip.galaxyID, towingShip.Location.IsInCore ? towingShip.lastSectorNumber.Value : 0).lastScanShipCount--;
                if (finishSector.lastScanShipCount == -1)
                {
                    finishSector.lastScanShipCount = 0;
                }

                finishSector.lastScanShipCount++;

                towedShip.RelocateToSector(towingShip.currentSectorNumber ?? 0);

                Ship.SaveShip(towedShip);

                Player towedPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(towedShip.galaxyID, towedShip.owningPlayerID);

                if (towedShip.piloted && towedPlayer != null && towedPlayer.currentShipID == towedShip.shipID)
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

                if (towedPlayer != null)
                {
                    galaxyManager.sectorOps.GetSector(towingShip.galaxyID, towingShip.Location.IsInCore ? towingShip.currentSectorNumber.Value : 0).SendSectorEntryMessage(towedPlayer, towedShip);
                }


            }
        }

        internal static bool ShouldRelocateTowedShip(Ship towingShip, Ship towedShip)
        {
            return towingShip != null
                && towedShip != null
                && (towingShip.Location != towedShip.Location);
        }

        public String TowShip(long galaxyID, long shipToTowID, int sectorNumber, String password, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship playerShip = player.GetShip(player.currentShipID);
                Ship shipToTow = null;

                List<Ship> shipsInSector = sector.GetShipsInSector(true, true, true, false);
                foreach (Ship ship in shipsInSector)
                {
                    if (ship.shipID == shipToTowID)
                    {
                        shipToTow = ship;
                        break;
                    }
                }

                if (playerShip != null && shipToTow != null && playerShip.shipID != shipToTow.shipID)
                {
                    shipToTow.EnsureValidShipClass();

                    if (!shipToTow.piloted && (playerShip.Location == shipToTow.Location) && playerShip.currentPortID == shipToTow.currentPortID && playerShip.currentPlanetID == shipToTow.currentPlanetID && playerShip.towingShipID == 0 && playerShip.beingTowedByShipID == 0 && shipToTow.beingTowedByShipID == 0 && shipToTow.towingShipID == 0)
                    {
                        bool playerOwnsCorporateShip = shipToTow.owningCorporationID > 0 && shipToTow.owningCorporationID == player.corporationID;
                        bool playerOwnsPersonalShip = shipToTow.owningCorporationID == 0 && shipToTow.owningPlayerID == player.playerID;
                        if (!playerOwnsCorporateShip && !playerOwnsPersonalShip && !shipToTow.disabled && shipToTow.password.Length > 0 && password != shipToTow.password)
                        {
                            return ProtocolCodes.INVALID_PASSWORD;
                        }

                        shipToTow.beingTowedByShipID = playerShip.shipID;
                        if (shipToTow.disabled)
                        {
                            Player formerOwner = shipToTow.owningPlayerID == player.playerID
                                ? null
                                : galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, shipToTow.owningPlayerID);
                            if (formerOwner != null)
                            {
                                formerOwner.ships.TryRemove(shipToTow.shipID, out _);
                                if (formerOwner.currentShipID == shipToTow.shipID)
                                {
                                    formerOwner.currentShipID = 0;
                                    Player.SavePlayer(formerOwner);
                                }
                            }

                            shipToTow.AssignDisabledCaptureTo(player);
                        }

                        Ship.SaveShip(shipToTow);

                        playerShip.towingShipID = shipToTow.shipID;
                        Ship.SaveShip(playerShip);


                        if (player.playerID == shipToTow.owningPlayerID && player.GetShip(shipToTow.shipID) == null)
                        {
                            // this means we added a new ship to our collection when we started towing it
                            galaxyManager.shipOps.LoadInventoryForShip(shipToTow);
                            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                            shipToTow.shipClass = (gc?.shipClasses != null && gc.shipClasses.TryGetValue(shipToTow.shipClassKey, out ShipClass sc)) ? sc : null;
                            player.ships[shipToTow.shipID] = shipToTow;
                        }

                        List<Ship> shipsInCache = galaxyManager.shipOps.GetAllShipsInCache(galaxyID);
                        foreach (Ship cachedShip in shipsInCache)
                        {
                            if (cachedShip.shipID == shipToTow.shipID)
                            {
                                cachedShip.beingTowedByShipID = playerShip.shipID;
                                if (shipToTow.disabled)
                                {
                                    cachedShip.AssignDisabledCaptureTo(player);
                                    cachedShip.disabled = true;
                                }
                            }

                            if (cachedShip.shipID == playerShip.shipID)
                            {
                                cachedShip.towingShipID = shipToTow.shipID;
                            }
                        }

                        Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                        msg.shipID = shipToTow.shipID;
                        msg.sectorNumber = shipToTow.currentSectorNumber ?? 0;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, shipToTow.currentSectorNumber ?? 0, msg);

                        msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                        msg.shipID = playerShip.shipID;
                        msg.sectorNumber = playerShip.currentSectorNumber ?? 0;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, playerShip.currentSectorNumber ?? 0, msg);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ReleaseTow(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && ship.towingShipID > 0)
                {
                    Ship towedShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, ship.towingShipID, "");
                    towedShip.beingTowedByShipID = 0;
                    Ship.SaveShip(towedShip);

                    ship.towingShipID = 0;
                    Ship.SaveShip(ship);

                    List<Ship> shipsInCache = galaxyManager.shipOps.GetAllShipsInCache(galaxyID);
                    foreach (Ship cachedShip in shipsInCache)
                    {
                        if (cachedShip.shipID == towedShip.shipID)
                        {
                            cachedShip.beingTowedByShipID = 0;
                        }

                        if (cachedShip.shipID == ship.shipID)
                        {
                            cachedShip.towingShipID = 0;
                        }
                    }

                    Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                    msg.shipID = towedShip.shipID;
                    msg.sectorNumber = towedShip.currentSectorNumber ?? 0;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, towedShip.currentSectorNumber ?? 0, msg);

                    msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                    msg.shipID = ship.shipID;
                    msg.sectorNumber = ship.currentSectorNumber ?? 0;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, ship.currentSectorNumber ?? 0, msg);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String BreakTow(long galaxyID, long shipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && ship.beingTowedByShipID > 0)
                {
                    Ship towingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, ship.beingTowedByShipID, "");

                    ship.beingTowedByShipID = 0;
                    Ship.SaveShip(ship);

                    towingShip.towingShipID = 0;
                    Ship.SaveShip(towingShip);


                    List<Ship> shipsInCache = galaxyManager.shipOps.GetAllShipsInCache(galaxyID);
                    foreach (Ship cachedShip in shipsInCache)
                    {
                        if (cachedShip.shipID == towingShip.shipID)
                        {
                            cachedShip.towingShipID = 0;
                        }

                        if (cachedShip.shipID == ship.shipID)
                        {
                            cachedShip.beingTowedByShipID = 0;
                        }
                    }

                    Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                    msg.shipID = towingShip.shipID;
                    msg.sectorNumber = towingShip.currentSectorNumber ?? 0;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, towingShip.currentSectorNumber ?? 0, msg);

                    msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                    msg.shipID = ship.shipID;
                    msg.sectorNumber = ship.currentSectorNumber ?? 0;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, ship.currentSectorNumber ?? 0, msg);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String PlaceShip(long galaxyID, long shipID, int toSectorNumber, long playerID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = playerID > 0 ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, playerID) : galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.GetShip(shipID);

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

                    ship.RelocateToSector(toSectorNumber);
                    ship.failedOfferCount = 0;
                    ship.failedOfferPortID = 0;
                    Ship.SaveShip(ship);

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, sector);

                    return ProtocolCodes.SUCCESS;
                }
            }
            return ProtocolCodes.FAILURE;
        }
    }
}
