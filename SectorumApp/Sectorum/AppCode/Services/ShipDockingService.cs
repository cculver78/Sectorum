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
    public class ShipDockingService : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public ShipDockingService(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public String DockShip(long galaxyID, long shipID, int sectorNumber, long portID, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID &&
                    (player.Location.IsInCore && player.currentSectorNumber == sectorNumber) &&
                    (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber) &&
                    ship.currentPlanetID == 0 && ship.currentPortID == 0 && !ship.IsBeingTowed)
                {
                    if (sector.hasPort && sector.portID == portID && sector.port.portBuildDaysRemaining == 0)
                    {
                        Port port = sector.port;

                        if (port.portType == Constants.PORT_TYPE_STANDARD && port.currentShipID > 0)
                        {
                            return "PORTOCCUPIED";
                        }

                        if (port.portType == Constants.PORT_TYPE_VOID_MARKET && player.alignment > Constants.VOID_MARKET_ALIGNMENT_THRESHOLD)
                        {
                            return "WRONGFREQUENCY";
                        }

                        if (galaxyManager.shipCombat.DoBattleInProgressCheck(galaxyID, player.playerID) != "")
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
                            Ship towedShip = galaxyManager.shipMovement.GetTowedShip(galaxyID, sectorNumber, player, ship.towingShipID);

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
                                towedShip.CleanHiddenData();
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
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID &&
                    (player.Location.IsInCore && player.currentSectorNumber == sectorNumber) &&
                    (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber) &&
                    ship.currentPortID == portID && !ship.IsBeingTowed)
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
                            Ship towedShip = galaxyManager.shipMovement.GetTowedShip(galaxyID, sectorNumber, player, ship.towingShipID);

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
                                towedShip.CleanHiddenData();
                                msg.obj = towedShip;

                                app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);
                            }
                        }

                        return ProtocolCodes.DISEMBARK_SUCCESSFUL;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String LandShip(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            if (galaxyCache == null)
            {
                return ProtocolCodes.FAILURE;
            }

            lock (galaxyCache.GetPlanetLocationLock(planetID))
            {
                return LandShipLocked(galaxyID, shipID, sectorNumber, planetID, user);
            }
        }

        private String LandShipLocked(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID &&
                    (player.Location.IsInCore && player.currentSectorNumber == sectorNumber) &&
                    (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber) &&
                    planet.sectorNumber == sectorNumber &&
                    ship.currentPlanetID == 0 && ship.currentPortID == 0 && !ship.IsBeingTowed)
                {
                    if (player.turnsLeft < galaxy.GetIntProperty("turnsToLand"))
                    {
                        return ProtocolCodes.NOT_ENOUGH_TURNS;
                    }

                    if (galaxyManager.shipCombat.DoBattleInProgressCheck(galaxyID, player.playerID) != "")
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
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            if (galaxyCache == null)
            {
                return ProtocolCodes.FAILURE;
            }

            lock (galaxyCache.GetPlanetLocationLock(planetID))
            {
                return LaunchShipLocked(galaxyID, shipID, sectorNumber, planetID, user);
            }
        }

        private String LaunchShipLocked(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID &&
                    (player.Location.IsInCore && player.currentSectorNumber == sectorNumber) &&
                    (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber) &&
                    ship.currentPlanetID == planetID && !ship.IsBeingTowed)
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
                        Ship towedShip = galaxyManager.shipMovement.GetTowedShip(galaxyID, sectorNumber, player, ship.towingShipID);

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

                    return ProtocolCodes.LAUNCH_SUCCESSFUL;
                }
            }

            return ProtocolCodes.FAILURE;
        }
    }
}
