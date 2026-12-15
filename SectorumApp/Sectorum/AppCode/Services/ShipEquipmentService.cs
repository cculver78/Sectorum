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
using System.Drawing;
using Sectorum;

namespace Sectorum.Services
{
    public class ShipEquipmentService : SectorumService
    {
        private const double BloomMissileNavigationHazardConsumption = 5.0;
        public const string CLEAR_BOARDING_PASSWORD = "CLEAR";

        GalaxyManager galaxyManager = null;

        public ShipEquipmentService(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public static string ResolveBoardingPassword(string existingPassword, string requestedPassword)
        {
            if (requestedPassword == CLEAR_BOARDING_PASSWORD)
            {
                return "";
            }

            return string.IsNullOrEmpty(requestedPassword)
                ? existingPassword ?? ""
                : requestedPassword;
        }

        public static bool BoardingChangesEffectiveOwnership(Ship ship, Player player, int claimAsCorporate)
        {
            if (ship == null || player == null)
            {
                return true;
            }

            if (claimAsCorporate == 1)
            {
                return player.corporationID <= 0 || ship.owningCorporationID != player.corporationID;
            }

            return ship.owningCorporationID != 0 || ship.owningPlayerID != player.playerID;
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

        public String FireBloomMissile(long galaxyID, long shipID, int sectorNumber, long inventoryID, int claimAsCorporate, SectorumUser user)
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

                    if (inv == null)
                    {
                        return ProtocolCodes.NOT_ENOUGH_TORPEDOES;
                    }


                    if (sector.IsImperialSpace || sector.safeZone || sector.IsProtectedSpace)
                    {
                        return "PROTECTEDSPACE";
                    }

                    if (player.turnsLeft < galaxy.GetIntProperty("turnsToFireBloomMissile"))
                    {
                        return ProtocolCodes.NOT_ENOUGH_TURNS;
                    }

                    int existingPlanetCount = sector.planets != null ? sector.planets.Count : 0;
                    string rolledClass;
                    if (string.Equals(inv.itemDetails, "tutorial", StringComparison.OrdinalIgnoreCase))
                    {
                        rolledClass = "M"; // Force Earth-like/Class M planet for the tutorial missile
                    }
                    else
                    {
                        rolledClass = BloomPlanetClassPicker.RollBloomClass(existingPlanetCount, SectorumApp.Instance.GetRandom());
                    }
                    Planet planet = Planet.GeneratePlanet(galaxyID, sectorNumber, SectorumApp.Instance.GetRandom(), "", rolledClass, ship.ShipHasInventory("crewScienceOfficer", false));
                    planet.owningPlayerID = player.playerID;
                    planet.owningPlayerName = player.playerName;
                    planet.owningCorporationID = (claimAsCorporate == 1) ? player.corporationID : 0;
                    planet.owningCorporationName = (claimAsCorporate == 1) ? player.corporationName : "";
                    sector.planets.Add(planet);
                    Planet.SavePlanet(planet);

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

                    int alignmentGained = 0;
                    int experienceGained = 0;

                    if (player.IsGood)
                    {
                        alignmentGained = 10;
                        experienceGained = 25;
                    }
                    else if (player.IsEvil)
                    {
                        alignmentGained = -10;
                        experienceGained = 25;
                    }
                    else
                    {
                        alignmentGained = 10;
                        experienceGained = 25;
                    }

                    player.turnsLeft -= galaxy.GetIntProperty("turnsToFireBloomMissile");
                    player.alignment += alignmentGained;
                    player.experience += experienceGained;

                    Player.SavePlayer(player);

                    double navigationHazardConsumed = sector.ConsumeNavigationHazard(
                        BloomMissileNavigationHazardConsumption);
                    if (navigationHazardConsumed > 0)
                    {
                        Sector.SaveSector(sector);

                        Message navHazMessage = new Message(
                            galaxyID,
                            0,
                            0,
                            Constants.MESSAGE_TYPE_SECTOR,
                            "navhazupdate",
                            "",
                            sector.navHaz.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        navHazMessage.sectorNumber = sectorNumber;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, navHazMessage);
                    }

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, sector);

                    if (ship.trackerAttached)
                    {
                        if (ship.trackerOwningCorporationID > 0)
                        {
                            List<Player> corpPlayers = galaxyManager.corpOps.GetCorporationPlayerListFromDatabase(galaxyID, ship.trackerOwningCorporationID);

                            foreach (Player trackingPlayer in corpPlayers)
                            {
                                galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, trackingPlayer, sector);

                                Message trackerMsg = new Message(galaxyID, 0, trackingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newvisitedsector");
                                trackerMsg.sectorNumber = sector.sectorNumber;
                                galaxyManager.messenger.SendPlayerMessage(galaxyID, trackingPlayer.playerID, trackerMsg);
                            }
                        }
                        else if (ship.trackerOwningPlayerID > 0)
                        {
                            Player trackingPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, ship.trackerOwningPlayerID);
                            galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, trackingPlayer, sector);

                            Message trackerMsg = new Message(galaxyID, 0, trackingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "newvisitedsector");
                            trackerMsg.sectorNumber = sector.sectorNumber;
                            galaxyManager.messenger.SendPlayerMessage(galaxyID, trackingPlayer.playerID, trackerMsg);
                        }
                    }

                    string navigationHazardLog = navigationHazardConsumed > 0
                        ? " and clearing " + navigationHazardConsumed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "% navigation hazard debris"
                        : "";
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " fires a Bloom Missile, creating a new Class " + planet.planetClassKey + " Planet" + navigationHazardLog + "!");

                    Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "newplanet", "", "", planet);
                    msg.sectorNumber = sectorNumber;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                    return JsonConvert.SerializeObject(planet)
                        + Constants.TW_SEPARATOR + alignmentGained
                        + Constants.TW_SEPARATOR + experienceGained
                        + Constants.TW_SEPARATOR + JsonConvert.SerializeObject(sector.navHaz)
                        + Constants.TW_SEPARATOR + JsonConvert.SerializeObject(navigationHazardConsumed);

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

                        if (sectorToScan != null)
                        {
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
                    case "itemPirateNest":
                        density += 75;
                        break;
                    case "itemAlienOutpost":
                        density += 75;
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

        public String ScanShip(long galaxyID, long sourceShipID, long targetShipID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship sourceShip = player.ships[sourceShipID];

                if (sourceShip != null && player.currentShipID == sourceShip.shipID && sourceShip.HasShipScanner && player.turnsLeft >= galaxy.GetIntProperty("turnsToScanShips"))
                {
                    Ship targetShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, targetShipID, "");

                    if (targetShip != null && (sourceShip.Location == targetShip.Location) && !targetShip.cloaked)
                    {
                        targetShip.CleanHiddenData(true);
                        player.turnsLeft -= galaxy.GetIntProperty("turnsToScanShips");
                        Player.SavePlayer(player);

                        galaxyManager.shipOps.LoadInventoryForShip(targetShip);

                        Message msg = new Message(galaxyID, player.playerID, targetShip.owningPlayerID, Constants.MESSAGE_TYPE_PLAYER, "shipscanned");
                        msg.sectorNumber = targetShip.currentSectorNumber ?? 0;
                        msg.shipID = targetShipID;
                        msg.portID = 0;
                        msg.shipName = targetShip.shipName;
                        msg.data = sourceShip.shipName;

                        app.galaxyManager.messenger.SendPlayerMessage(galaxyID, targetShip.owningPlayerID, msg, true);

                        return JsonConvert.SerializeObject(targetShip);
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String BoardShip(long galaxyID, long shipToBoardID, int sectorNumber, String oldPassword, String newPassword, int claimAsCorporate, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship playerShip = player.GetShip(player.currentShipID);
                Ship shipToBoard = null;

                List<Ship> shipsInSector = sector.GetShipsInSector(true, true, true, false);
                foreach (Ship ship in shipsInSector)
                {
                    if (ship.shipID == shipToBoardID)
                    {
                        shipToBoard = ship;
                        break;
                    }
                }


                if (playerShip != null && shipToBoard != null && playerShip.shipID != shipToBoard.shipID)
                {
                    shipToBoard.EnsureValidShipClass();

                    if ((playerShip.Location == shipToBoard.Location) && playerShip.currentPortID == shipToBoard.currentPortID && playerShip.currentPlanetID == shipToBoard.currentPlanetID && !shipToBoard.piloted && !playerShip.IsTowingShip)
                    {
                        if (shipToBoard.owningCorporationID > 0 && !String.IsNullOrEmpty(newPassword))
                        {
                            Corporation owningCorporation = galaxyManager.corpOps.GetCorporationFromDatabase(galaxyID, shipToBoard.owningCorporationID, "");
                            if (!ShipOwnershipApprovalService.IsCorporationCEO(owningCorporation, player))
                            {
                                return ProtocolCodes.FAILURE;
                            }
                        }

                        bool playerOwnsCorporateShip = shipToBoard.owningCorporationID > 0 && shipToBoard.owningCorporationID == player.corporationID;
                        bool playerOwnsPersonalShip = shipToBoard.owningCorporationID == 0 && shipToBoard.owningPlayerID == player.playerID;
                        if (!playerOwnsCorporateShip && !playerOwnsPersonalShip && shipToBoard.password.Length > 0 && oldPassword != shipToBoard.password)
                        {
                            return ProtocolCodes.INVALID_PASSWORD;
                        }

                        if (shipToBoard.owningPlayerID != player.playerID)
                        {
                            // player is taking a ship away from another player
                            Player otherPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, shipToBoard.owningPlayerID);
                            if (otherPlayer != null)
                            {
                                otherPlayer.ships.TryRemove(shipToBoard.shipID, out _);
                            }
                        }

                        playerShip.piloted = false;
                        shipToBoard.credits += playerShip.credits;
                        playerShip.credits = 0;
                        Ship.SaveShip(playerShip);

                        bool ownershipChanged = BoardingChangesEffectiveOwnership(shipToBoard, player, claimAsCorporate);
                        shipToBoard.piloted = true;
                        shipToBoard.owningPlayerID = player.playerID;
                        shipToBoard.password = ownershipChanged ? "" : ResolveBoardingPassword(shipToBoard.password, newPassword);
                        shipToBoard.owningPlayerName = player.playerName;
                        shipToBoard.owningCorporationID = (claimAsCorporate == 1) ? player.corporationID : 0;
                        shipToBoard.owningCorporationName = (claimAsCorporate == 1) ? player.corporationName : "";
                        Ship.SaveShip(shipToBoard);

                        List<Ship> shipsInCache = galaxyManager.shipOps.GetAllShipsInCache(galaxyID);
                        foreach (Ship cachedShip in shipsInCache)
                        {
                            if (cachedShip.shipID == playerShip.shipID)
                            {
                                cachedShip.piloted = false;
                                cachedShip.credits = 0;
                            }

                            if (cachedShip.shipID == shipToBoard.shipID)
                            {
                                cachedShip.piloted = true;
                                cachedShip.owningPlayerID = player.playerID;
                                cachedShip.password = shipToBoard.password;
                                cachedShip.owningPlayerName = player.playerName;
                                cachedShip.owningCorporationID = (claimAsCorporate == 1) ? player.corporationID : 0;
                                cachedShip.owningCorporationName = (claimAsCorporate == 1) ? player.corporationName : "";
                                cachedShip.credits = shipToBoard.credits;
                            }
                        }

                        // update the player in-memory ship collection
                        if (player.GetShip(shipToBoard.shipID) == null)
                        {
                            player.ships[shipToBoard.shipID] = shipToBoard;
                        }
                        else
                        {
                            // we are moving into one of our own ships
                            player.ships[shipToBoard.shipID] = shipToBoard;
                        }

                        player.currentShipID = shipToBoard.shipID;
                        Player.SavePlayer(player);

                        Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                        msg.shipID = shipToBoard.shipID;
                        msg.sectorNumber = shipToBoard.currentSectorNumber ?? 0;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, shipToBoard.currentSectorNumber ?? 0, msg);

                        msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                        msg.shipID = playerShip.shipID;
                        msg.sectorNumber = playerShip.currentSectorNumber ?? 0;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, playerShip.currentSectorNumber ?? 0, msg);

                        if (playerShip.currentSectorNumber >= 1 && playerShip.currentSectorNumber <= 10 && playerShip.currentPortID == 0 && playerShip.currentPlanetID == 0)
                        {
                            galaxyManager.galaxyOps.CheckAndRelocateOvercrowdedFedspaceShip(galaxy, playerShip, playerShip.currentSectorNumber ?? 0);
                        }

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }


            return ProtocolCodes.FAILURE;
        }

        public String ValidateShipBoardPassword(long galaxyID, long shipToBoardID, int sectorNumber, String oldPassword, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship playerShip = player.GetShip(player.currentShipID);
                Ship shipToBoard = null;

                List<Ship> shipsInSector = sector.GetShipsInSector(true, true, true, false);
                foreach (Ship ship in shipsInSector)
                {
                    if (ship.shipID == shipToBoardID)
                    {
                        shipToBoard = ship;
                        break;
                    }
                }

                if (playerShip != null && shipToBoard != null && playerShip.shipID != shipToBoard.shipID)
                {
                    if ((playerShip.Location == shipToBoard.Location) && playerShip.currentPortID == shipToBoard.currentPortID && playerShip.currentPlanetID == shipToBoard.currentPlanetID && !shipToBoard.piloted && !playerShip.IsTowingShip)
                    {
                        bool playerOwnsCorporateShip = shipToBoard.owningCorporationID > 0 && shipToBoard.owningCorporationID == player.corporationID;
                        bool playerOwnsPersonalShip = shipToBoard.owningCorporationID == 0 && shipToBoard.owningPlayerID == player.playerID;
                        if (!playerOwnsCorporateShip && !playerOwnsPersonalShip && shipToBoard.password.Length > 0 && oldPassword != shipToBoard.password)
                        {
                            return ProtocolCodes.INVALID_PASSWORD;
                        }

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        /// <summary>
        /// Nav Sentinel pre-warp scan. Checks a target sector for lethal dangers (enemy fighters, sentry mines, navhaz).
        /// Returns "CLEAR" if safe, or "DANGER|hasSpectro|fighterCount|mineCount|navHaz" if threats found.
        /// </summary>
        public String NavSentinelScan(long galaxyID, long shipID, int targetSectorNumber, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            Ship ship = player.GetShip(shipID);

            if (ship == null || player.currentShipID != ship.shipID)
            {
                return ProtocolCodes.FAILURE;
            }

            if (!ship.ShipHasInventory("itemNavSentinel", false))
            {
                return ProtocolCodes.FAILURE;
            }

            bool hasSpectro = ship.HasSpectrographicScanner;
            bool hasGravity = ship.HasGravityScanner;

            if (!hasSpectro && !hasGravity)
            {
                return ProtocolCodes.FAILURE;
            }

            Sector targetSector = galaxyManager.sectorOps.GetSector(galaxyID, targetSectorNumber);

            if (targetSector == null)
            {
                return ProtocolCodes.FAILURE;
            }

            int enemyFighterCount = 0;
            int enemySentryMineCount = 0;
            double navHaz = targetSector.navHaz;

            foreach (SectorItem si in targetSector.sectorItems)
            {
                if (si.itemKey == "fighters" && si.itemCount > 0)
                {
                    bool isEnemy = false;

                    if (si.itemData.Contains("personal") && si.owningPlayerID != player.playerID)
                    {
                        isEnemy = true;
                    }
                    else if (si.itemData.Contains("corporate") && si.owningCorporationID != player.corporationID)
                    {
                        isEnemy = true;
                    }

                    if (isEnemy)
                    {
                        enemyFighterCount += si.itemCount;
                    }
                }
                else if (si.itemKey == "itemSentryMine" && si.itemCount > 0)
                {
                    bool isEnemy = false;

                    if (si.itemData.Contains("personal") && si.owningPlayerID != player.playerID)
                    {
                        isEnemy = true;
                    }
                    else if (si.itemData.Contains("corporate") && si.owningCorporationID != player.corporationID)
                    {
                        isEnemy = true;
                    }

                    if (isEnemy)
                    {
                        enemySentryMineCount += si.itemCount;
                    }
                }
            }

            if (enemyFighterCount > 0 || enemySentryMineCount > 0 || navHaz > 0)
            {
                return "DANGER|" + (hasSpectro ? "1" : "0") + "|" + enemyFighterCount + "|" + enemySentryMineCount + "|" + navHaz.ToString("F1");
            }

            return "CLEAR";
        }
    }
}
