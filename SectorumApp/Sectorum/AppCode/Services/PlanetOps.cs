using Microsoft.Ajax.Utilities;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Numerics;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using System.Web;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using System.Xml.Linq;
using System.Web.Http.Results;
using Newtonsoft.Json;
using Sectorum;

namespace Sectorum.Services
{
    public class PlanetOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public PlanetOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        private Player GetPlanetOwner(long galaxyID, Planet planet)
        {
            if (planet == null || planet.owningPlayerID <= 0)
            {
                return null;
            }

            Player owner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.owningPlayerID);
            if (owner == null)
            {
                owner = galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, planet.owningPlayerID, "");
            }

            return owner;
        }

        private bool IsProtectedPlayerPlanetAction(Galaxy galaxy, Player actor, Planet planet)
        {
            if (galaxy == null || galaxy.AllowsPvP() || actor == null || planet == null)
            {
                return false;
            }

            // The actor owns the planet personally or via corporation — always allowed
            if (planet.IsPlanetSafeForPlayer(actor))
            {
                return false;
            }

            Player owner = GetPlanetOwner(galaxy.galaxyID, planet);
            return owner != null && !Player.CanPlayerHarmPlayer(galaxy, actor, owner);
        }

        public Dictionary<String, PlanetClass> GetPlanetClasses(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (gc != null)
            {
                return gc.planetClasses;
            }
            else
            {
                return new Dictionary<String, PlanetClass>();
            }
        }

        public String MoveColonistsOnPlanet(long galaxyID, long shipID, int sectorNumber, long planetID, String from, String to, int numberToMove, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedShip = null;
                Planet committedPlanet = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                    Planet planet = LoadLockedPlanet(connection, transaction, galaxyID, planetID);

                    if (planet != null && (planet.sectorNumber == 1 || planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                    {
                        if (ship != null && (ship.currentPlanetID == planet.planetID || planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                        {
                            EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                                db, connection, transaction, galaxyID, player.playerID, "MOVE_COLONISTS_ON_PLANET", identity);
                            if (!claim.ShouldExecute)
                            {
                                replayResponse = claim.StoredResponse;
                                return localResponse;
                            }

                            int numberOfSourceColonists = 0;
                            int numberOfDestinationColonistSlots = 0;

                            if (from == "ship")
                            {
                                numberOfSourceColonists = ship.colonistHolds;
                            }
                            else if (from == "fuel")
                            {
                                numberOfSourceColonists = planet.colonistsOnFuel;
                            }
                            else if (from == "organics")
                            {
                                numberOfSourceColonists = planet.colonistsOnOrganics;
                            }
                            else if (from == "equipment")
                            {
                                numberOfSourceColonists = planet.colonistsOnEquipment;
                            }
                            else if (from == "unassigned")
                            {
                                numberOfSourceColonists = planet.unassignedColonists;
                            }

                            if (to == "ship")
                            {
                                numberOfDestinationColonistSlots = ship.EmptyHolds;
                            }
                            else if (to == "fuel")
                            {
                                numberOfDestinationColonistSlots = planet.planetClass.maxColonistsForFuel - planet.colonistsOnFuel;
                            }
                            else if (to == "organics")
                            {
                                numberOfDestinationColonistSlots = planet.planetClass.maxColonistsForOrganics - planet.colonistsOnOrganics;
                            }
                            else if (to == "equipment")
                            {
                                numberOfDestinationColonistSlots = planet.planetClass.maxColonistsForEquipment - planet.colonistsOnEquipment;
                            }
                            else if (to == "unassigned")
                            {
                                numberOfDestinationColonistSlots = numberToMove;
                            }

                            if (numberOfDestinationColonistSlots <= 0)
                            {
                                localResponse = "NOROOM";
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (numberOfSourceColonists <= 0)
                            {
                                localResponse = "NOSUPPLY";
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (numberOfSourceColonists < numberToMove)
                            {
                                numberToMove = numberOfSourceColonists;
                            }

                            if (numberToMove > numberOfDestinationColonistSlots)
                            {
                                numberToMove = numberOfDestinationColonistSlots;
                            }

                            // now we have our number moved
                            if (numberToMove > 0)
                            {
                                if (from == "ship")
                                {
                                    ship.colonistHolds -= numberToMove;
                                }
                                else if (from == "fuel")
                                {
                                    planet.colonistsOnFuel -= numberToMove;
                                }
                                else if (from == "organics")
                                {
                                    planet.colonistsOnOrganics -= numberToMove;
                                }
                                else if (from == "equipment")
                                {
                                    planet.colonistsOnEquipment -= numberToMove;
                                }
                                else if (from == "unassigned")
                                {
                                    planet.unassignedColonists -= numberToMove;
                                }

                                if (to == "ship")
                                {
                                    ship.colonistHolds += numberToMove;
                                }
                                else if (to == "fuel")
                                {
                                    planet.colonistsOnFuel += numberToMove;
                                }
                                else if (to == "organics")
                                {
                                    planet.colonistsOnOrganics += numberToMove;
                                }
                                else if (to == "equipment")
                                {
                                    planet.colonistsOnEquipment += numberToMove;
                                }
                                else if (to == "unassigned")
                                {
                                    planet.unassignedColonists += numberToMove;
                                }

                                if (from.StartsWith("ship") || to.StartsWith("ship"))
                                {
                                    Ship.SaveShip(ship, connection, transaction);
                                    committedShip = ship;
                                }

                                Planet.SavePlanet(planet, connection, transaction);
                                committedPlanet = planet;

                                localResponse = numberToMove.ToString();
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                            else
                            {
                                localResponse = ProtocolCodes.INVALID_TRANSFER;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                        }
                    }
                    return localResponse;
                });

                if (replayResponse == null)
                {
                    if (committedShip != null)
                    {
                        player.ships[committedShip.shipID] = committedShip;
                    }
                    if (committedPlanet != null)
                    {
                        int planetIndex = sector.planets.FindIndex(existing => existing.planetID == committedPlanet.planetID);
                        if (planetIndex >= 0)
                        {
                            sector.planets[planetIndex] = committedPlanet;
                        }
                    }
                }

                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String MoveGoodsOnPlanet(long galaxyID, long shipID, int sectorNumber, long planetID, String from, String to, int numberToMove, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedShip = null;
                Planet committedPlanet = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                    Planet planet = LoadLockedPlanet(connection, transaction, galaxyID, planetID);

                    if (planet != null && (planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                    {
                        if (ship != null && (ship.currentPlanetID == planet.planetID || planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                        {
                            EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                                db, connection, transaction, galaxyID, player.playerID, "MOVE_GOODS_ON_PLANET", identity);
                            if (!claim.ShouldExecute)
                            {
                                replayResponse = claim.StoredResponse;
                                return localResponse;
                            }

                            int numberOfSourceGoods = 0;
                            int numberOfDestinationGoodsSlots = 0;

                            if (from == "shipfuel")
                            {
                                numberOfSourceGoods = ship.fuelHolds;
                            }
                            else if (from == "shiporganics")
                            {
                                numberOfSourceGoods = ship.organicsHolds;
                            }
                            else if (from == "shipequipment")
                            {
                                numberOfSourceGoods = ship.equipmentHolds;
                            }
                            else if (from == "shipfighters")
                            {
                                numberOfSourceGoods = ship.fighters;
                            }
                            else if (from == "shipshields")
                            {
                                numberOfSourceGoods = ship.shields;
                            }
                            else if (from == "planetfuel")
                            {
                                numberOfSourceGoods = planet.fuel;
                            }
                            else if (from == "planetorganics")
                            {
                                numberOfSourceGoods = planet.organics;
                            }
                            else if (from == "planetequipment")
                            {
                                numberOfSourceGoods = planet.equipment;
                            }
                            else if (from == "planetfighters")
                            {
                                numberOfSourceGoods = planet.fighters;
                            }
                            else if (from == "planetshields")
                            {
                                numberOfSourceGoods = planet.planetaryShields;
                            }

                            if (to == "shipfuel")
                            {
                                numberOfDestinationGoodsSlots = ship.EmptyHolds;
                            }
                            else if (to == "shiporganics")
                            {
                                numberOfDestinationGoodsSlots = ship.EmptyHolds;
                            }
                            else if (to == "shipequipment")
                            {
                                numberOfDestinationGoodsSlots = ship.EmptyHolds;
                            }
                            else if (to == "shipfighters")
                            {
                                numberOfDestinationGoodsSlots = ship.shipClass.maxFighters - ship.fighters;
                            }
                            else if (to == "shipshields")
                            {
                                numberOfDestinationGoodsSlots = ship.shipClass.maxShields - ship.shields;
                            }
                            else if (to == "planetfuel")
                            {
                                numberOfDestinationGoodsSlots = planet.planetClass.maxFuel - planet.fuel;
                            }
                            else if (to == "planetorganics")
                            {
                                numberOfDestinationGoodsSlots = planet.planetClass.maxOrganics - planet.organics;
                            }
                            else if (to == "planetequipment")
                            {
                                numberOfDestinationGoodsSlots = planet.planetClass.maxEquipment - planet.equipment;
                            }
                            else if (to == "planetfighters")
                            {
                                numberOfDestinationGoodsSlots = numberOfSourceGoods;
                            }
                            else if (to == "planetshields")
                            {
                                numberOfDestinationGoodsSlots = numberOfSourceGoods;
                            }

                            if (numberOfDestinationGoodsSlots <= 0)
                            {
                                localResponse = "NOROOM";
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (numberOfSourceGoods <= 0)
                            {
                                localResponse = "NOSUPPLY";
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (numberOfSourceGoods < numberToMove)
                            {
                                numberToMove = numberOfSourceGoods;
                            }

                            // shields / planetary shields have a special relationship - they are 10:1,
                            // and so we adjust them here
                            if (from == "shipshields")
                            {
                                numberToMove = (Convert.ToInt32(Math.Floor(((numberToMove * 1.0) / 10.0))) * 10);
                            }
                            else if (from == "planetshields")
                            {
                                if ((numberToMove * 10) > numberOfDestinationGoodsSlots)
                                {
                                    numberToMove = Convert.ToInt32(Math.Floor((numberOfDestinationGoodsSlots * 1.0) / 10.0));
                                }
                            }

                            if (numberToMove > numberOfDestinationGoodsSlots)
                            {
                                numberToMove = numberOfDestinationGoodsSlots;
                            }

                            // now we have our number moved
                            if (numberToMove > 0)
                            {
                                if (from == "shipfuel")
                                {
                                    ship.fuelHolds -= numberToMove;
                                }
                                else if (from == "shiporganics")
                                {
                                    ship.organicsHolds -= numberToMove;
                                }
                                else if (from == "shipequipment")
                                {
                                    ship.equipmentHolds -= numberToMove;
                                }
                                else if (from == "shipfighters")
                                {
                                    ship.fighters -= numberToMove;
                                }
                                else if (from == "shipshields")
                                {
                                    ship.shields -= numberToMove;
                                }
                                else if (from == "planetfuel")
                                {
                                    planet.fuel -= numberToMove;
                                }
                                else if (from == "planetorganics")
                                {
                                    planet.organics -= numberToMove;
                                }
                                else if (from == "planetequipment")
                                {
                                    planet.equipment -= numberToMove;
                                }
                                else if (from == "planetfighters")
                                {
                                    planet.fighters -= numberToMove;
                                }
                                else if (from == "planetshields")
                                {
                                    planet.planetaryShields -= numberToMove;
                                }



                                if (to == "shipfuel")
                                {
                                    ship.fuelHolds += numberToMove;
                                }
                                else if (to == "shiporganics")
                                {
                                    ship.organicsHolds += numberToMove;
                                }
                                else if (to == "shipequipment")
                                {
                                    ship.equipmentHolds += numberToMove;
                                }
                                else if (to == "shipfighters")
                                {
                                    ship.fighters += numberToMove;
                                }
                                else if (to == "shipshields")
                                {
                                    ship.shields += (numberToMove * 10);
                                }
                                else if (to == "planetfuel")
                                {
                                    planet.fuel += numberToMove;
                                }
                                else if (to == "planetorganics")
                                {
                                    planet.organics += numberToMove;
                                }
                                else if (to == "planetequipment")
                                {
                                    planet.equipment += numberToMove;
                                }
                                else if (to == "planetfighters")
                                {
                                    planet.fighters += numberToMove;
                                }
                                else if (to == "planetshields")
                                {
                                    planet.planetaryShields += (numberToMove / 10);
                                }

                                if (from.StartsWith("ship") || to.StartsWith("ship"))
                                {
                                    Ship.SaveShip(ship, connection, transaction);
                                    committedShip = ship;
                                }

                                Planet.SavePlanet(planet, connection, transaction);
                                committedPlanet = planet;

                                localResponse = numberToMove.ToString();
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                            else
                            {
                                localResponse = ProtocolCodes.INVALID_TRANSFER;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                        }
                    }
                    return localResponse;
                });

                if (replayResponse == null)
                {
                    if (committedShip != null)
                    {
                        player.ships[committedShip.shipID] = committedShip;
                    }
                    if (committedPlanet != null)
                    {
                        int planetIndex = sector.planets.FindIndex(existing => existing.planetID == committedPlanet.planetID);
                        if (planetIndex >= 0)
                        {
                            sector.planets[planetIndex] = committedPlanet;
                        }
                    }
                }

                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String TransferCredits(long galaxyID, long shipID, int sectorNumber, long planetID, String from, String to, long numberToMove, SectorumUser user, RequestIdentity identity = null)
        {
            if (numberToMove <= 0 || from == to)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            bool safePlanet = planet != null && player != null && planet.IsPlanetSafeForPlayer(player);

            if (player != null && sector != null && planet != null && planet.citadelLevel > 0 && safePlanet)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && ship.currentPlanetID == planet.planetID && ship.inCitadelOnCurrentPlanet)
                {
                    string response = ProtocolCodes.SUCCESS;
                    string replayResponse = null;
                    Ship committedShip = null;
                    Planet committedPlanet = null;

                    response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) => {
                        string localResponse = ProtocolCodes.SUCCESS;
                        DataTable lockedRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Planet WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlanetID = @PlanetID;", new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID },
                            { "@PlanetID", planetID },
                        });
                        if (lockedRows.Rows.Count == 0)
                        {
                            return ProtocolCodes.FAILURE;
                        }
                        Planet lockedPlanet = Planet.LoadPlanet(lockedRows.Rows[0]);
                        bool wasInCitadel = ship.inCitadelOnCurrentPlanet;
                        ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                        if (ship == null || lockedPlanet.sectorNumber != sectorNumber || ship.currentPlanetID != planetID || !wasInCitadel)
                        {
                            return ProtocolCodes.FAILURE;
                        }
                        ship.inCitadelOnCurrentPlanet = wasInCitadel;

                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "TRANSFER_CREDITS", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        long numberOfSourceCredits = 0;

                        if (from == "shiptreasury")
                        {
                            numberOfSourceCredits = ship.credits;
                        }
                        else if (from == "planettreasury")
                        {
                            numberOfSourceCredits = lockedPlanet.treasury;
                        }

                        if (numberOfSourceCredits <= 0)
                        {
                            localResponse = "NOSUPPLY";
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        long actualMove = numberToMove;
                        if (numberOfSourceCredits < numberToMove)
                        {
                            actualMove = numberOfSourceCredits;
                        }

                        if (actualMove > 0)
                        {
                            if (from == "shiptreasury")
                            {
                                ship.credits -= actualMove;
                            }
                            else if (from == "planettreasury")
                            {
                                lockedPlanet.treasury -= actualMove;
                            }

                            if (to == "shiptreasury")
                            {
                                ship.credits += actualMove;
                            }
                            else if (to == "planettreasury")
                            {
                                lockedPlanet.treasury += actualMove;
                            }

                            if (from == "shiptreasury" || to == "shiptreasury")
                            {
                                Ship.SaveShip(ship, connection, transaction);
                                committedShip = ship;
                            }

                            Planet.SavePlanet(lockedPlanet, connection, transaction);
                            committedPlanet = lockedPlanet;
                        }

                        localResponse = actualMove.ToString();
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    });

                    if (replayResponse == null)
                    {
                        if (committedShip != null)
                        {
                            player.ships[committedShip.shipID] = committedShip;
                        }
                        if (committedPlanet != null)
                        {
                            int planetIndex = sector.planets.FindIndex(existing => existing.planetID == committedPlanet.planetID);
                            if (planetIndex >= 0)
                            {
                                sector.planets[planetIndex] = committedPlanet;
                            }
                        }
                    }

                    return replayResponse ?? response;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public static int NormalizeTradeAgreementValue(string portClassification, int commodityIndex, bool importingFromPort, int value)
        {
            string classification = (portClassification ?? "").Trim().ToUpperInvariant();
            if (classification.Length != 3 || commodityIndex < 0 || commodityIndex >= 3)
            {
                return 0;
            }

            char requiredMarket = importingFromPort ? 'S' : 'B';
            return classification[commodityIndex] == requiredMarket ? Math.Max(0, value) : 0;
        }

        public String UpgradeCitadel(long galaxyID, int sectorNumber, long planetID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && (planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
            {
                player.CurrentShip.inCitadelOnCurrentPlanet = true;

                if (planet.citadelLevel < 6)
                {
                    PlanetClassLevel pcl = planet.planetClass.GetPlanetClassLevel(planet.citadelLevel + 1);

                    if (planet.citadelUpgrading)
                    {
                        return "ALREADYUPGRADING";
                    }

                    if (planet.TotalColonists < pcl.colonists)
                    {
                        return ProtocolCodes.NOT_ENOUGH_COLONISTS;
                    }

                    if (planet.fuel < pcl.fuel)
                    {
                        return ProtocolCodes.NOT_ENOUGH_FUEL;
                    }

                    if (planet.organics < pcl.organics)
                    {
                        return ProtocolCodes.NOT_ENOUGH_ORGANICS;
                    }

                    if (planet.equipment < pcl.equipment)
                    {
                        return ProtocolCodes.NOT_ENOUGH_EQUIPMENT;
                    }

                    planet.fuel -= pcl.fuel;
                    planet.organics -= pcl.organics;
                    planet.equipment -= pcl.equipment;

                    planet.citadelUpgrading = true;
                    planet.citadelUpgradeDaysRemaining = pcl.daysToConstruct;

                    if (planet.owningPlayerID == 0 && planet.owningCorporationID == 0)
                    {
                        planet.owningPlayerID = player.playerID;
                    }

                    Planet.SavePlanet(planet);

                    player.experience += 5 * (planet.citadelLevel + 1);

                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + (planet.citadelLevel == 0 ? " builds a Citadel!" : " upgrades a Citadel!"));

                    return ProtocolCodes.SUCCESS;
                }
                else
                {
                    return "MAXLEVELREACHED";
                }
            }

            return ProtocolCodes.FAILURE;
        }

        private static readonly Dictionary<int, long> RUSH_COST_PER_LEVEL = new Dictionary<int, long>()
        {
            { 1, 25000 },
            { 2, 75000 },
            { 3, 200000 },
            { 4, 500000 },
            { 5, 1000000 },
            { 6, 2500000 }
        };

        public String RushCitadel(long galaxyID, int sectorNumber, long planetID, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            if (player == null || sector == null)
            {
                return ProtocolCodes.FAILURE;
            }

            EconomicRequestClaim existingRequest = EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "RUSH_CITADEL", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }

            string replayResponse = null;
            Ship committedShip = null;
            Planet committedPlanet = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                Ship ship = lockedPlayer == null ? null : LoadLockedShip(connection, transaction, galaxyID, lockedPlayer.currentShipID);
                Planet planet = LoadLockedPlanet(connection, transaction, galaxyID, planetID);
                if (lockedPlayer == null || ship == null || planet == null
                    || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                    || ship.owningPlayerID != lockedPlayer.playerID
                    || ship.currentPlanetID != planetID
                    || planet.sectorNumber != sectorNumber
                    || (planet.owningPlayerID != lockedPlayer.playerID
                        && (planet.owningCorporationID <= 0 || planet.owningCorporationID != lockedPlayer.corporationID)))
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, lockedPlayer.playerID, "RUSH_CITADEL", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }
                if (!planet.citadelUpgrading)
                {
                    return "NOTUPGRADING";
                }
                if (planet.citadelRushedToday)
                {
                    return "ALREADYRUSHED";
                }

                long cost;
                if (!RUSH_COST_PER_LEVEL.TryGetValue(planet.citadelLevel + 1, out cost))
                {
                    return localResponse;
                }
                if (ship.credits < cost)
                {
                    return ProtocolCodes.NOT_ENOUGH_CREDITS;
                }

                ship.credits = checked(ship.credits - cost);
                planet.citadelUpgradeDaysRemaining -= 1.0;
                planet.citadelRushedToday = true;
                if (planet.citadelUpgradeDaysRemaining <= 0)
                {
                    planet.citadelUpgradeDaysRemaining = 0;
                    planet.citadelUpgrading = false;
                    planet.citadelLevel++;
                }

                Planet.SavePlanet(planet, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                committedPlanet = planet;
                committedShip = ship;
                localResponse = ProtocolCodes.SUCCESS;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && response == ProtocolCodes.SUCCESS && committedShip != null && committedPlanet != null)
            {
                player.ships[committedShip.shipID] = committedShip;
                int planetIndex = sector.planets.FindIndex(existing => existing.planetID == committedPlanet.planetID);
                if (planetIndex >= 0)
                {
                    sector.planets[planetIndex] = committedPlanet;
                }
            }
            return replayResponse ?? response;
        }

        public String MovePlanetAndShipsOnPlanet(long galaxyID, int planetID, int currentSectorNumber, int destinationSectorNumber, int fuelCost, int turnsNeeded, SectorumUser user, RequestIdentity identity = null)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            if (galaxyCache == null)
            {
                return ProtocolCodes.FAILURE;
            }

            lock (galaxyCache.GetPlanetLocationLock(planetID))
            {
                return MovePlanetAndShipsOnPlanetLocked(galaxyID, planetID, currentSectorNumber, destinationSectorNumber, fuelCost, turnsNeeded, user, identity);
            }
        }

        private String MovePlanetAndShipsOnPlanetLocked(long galaxyID, int planetID, int currentSectorNumber, int destinationSectorNumber, int fuelCost, int turnsNeeded, SectorumUser user, RequestIdentity identity)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, currentSectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;
            Sector destinationSector = galaxyManager.sectorOps.GetSector(galaxyID, destinationSectorNumber);

            if (player == null || sector == null || planet == null || destinationSector == null || galaxy == null)
            {
                return ProtocolCodes.FAILURE;
            }

            bool hasQuantumTunneler = player.CurrentShip != null && player.CurrentShip.HasQuantumTunneler;
            int calculatedSp = galaxyManager.sectorOps.CalculateShortestPathLength(galaxyID, currentSectorNumber, destinationSectorNumber, hasQuantumTunneler);
            if (calculatedSp <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            fuelCost = calculatedSp * galaxy.GetIntProperty("fuelPerWormDrivePlanetJump");
            turnsNeeded = galaxy.GetIntProperty("turnsPerPlanetWormJump");

            if (planet.citadelLevel >= 4 && planet.fuel >= fuelCost && player.turnsLeft >= turnsNeeded && (planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)) && destinationSector.DoesPlayerHaveFighterBeaconInSector(player))
            {
                string replayResponse = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID, currentSectorNumber, destinationSectorNumber);
                    
                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "MOVE_PLANET_AND_SHIPS", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    DataTable movedShips = db.ExecuteStoredProcedure(connection, transaction, "MovePlanetAndShipsOnPlanet", new Dictionary<String, dynamic>() {
                        { "@GalaxyID", galaxyID },
                        { "@PlanetID", planet.planetID },
                        { "@CurrentSectorNumber", currentSectorNumber },
                        { "@DestinationSectorNumber", destinationSectorNumber },
                        { "@FuelCost", fuelCost },
                        { "@TurnsNeeded", turnsNeeded },
                        { "@MovingPlayerID", player.playerID },
                    });

                    if (movedShips.Rows.Count == 0 || !(bool)movedShips.Rows[0]["MoveSucceeded"])
                    {
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    }

                    localResponse = ProtocolCodes.SUCCESS;
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                });

                if (response == ProtocolCodes.SUCCESS || replayResponse == ProtocolCodes.SUCCESS)
                {
                    // Update cache state if success
                    planet.sectorNumber = destinationSectorNumber;
                    planet.fuel -= fuelCost;
                    planet.tradeAgreementActive = false;
                    player.turnsLeft -= turnsNeeded;

                    // The SQL transaction has committed. Evict both cached sectors
                    // before any secondary bookkeeping can fail, then reload both
                    // sectors from the authoritative post-move rows.
                    GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                    gc.RemoveSector(currentSectorNumber);
                    gc.RemoveSector(destinationSectorNumber);
                    sector = galaxyManager.sectorOps.GetSector(galaxyID, currentSectorNumber);
                    destinationSector = galaxyManager.sectorOps.GetSector(galaxyID, destinationSectorNumber);

                    // Sync the in-memory alien class cache with the sector change
                    // the stored procedure already committed to the DB
                    if (planet.isHomeworld && !String.IsNullOrWhiteSpace(planet.alienClassKey))
                    {
                        if (gc != null && gc.alienClasses.TryGetValue(planet.alienClassKey, out AlienClass movedAlienClass))
                        {
                            movedAlienClass.homeworldSectorNumber = destinationSectorNumber;
                        }
                    }

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, destinationSector);

                    // Refresh cached ship positions for all ships still on the planet
                    DataTable movedShips = db.ExecuteSQL("SELECT ShipID, OwningPlayerID FROM Ship WHERE GalaxyID = @GalaxyID AND CurrentPlanetID = @PlanetID", new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlanetID", planet.planetID } });

                    foreach (DataRow row in movedShips.Rows)
                    {
                        long shipID = (long)row["ShipID"];
                        if (shipID == 0)
                        {
                            continue;
                        }

                        long owningPlayerID = (long)row["OwningPlayerID"];
                        int previousSectorNumber = currentSectorNumber;
                        Player shipOwner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, owningPlayerID);
                        if (shipOwner != null && shipOwner.ships != null &&
                            shipOwner.ships.TryGetValue(shipID, out Ship cachedShip))
                        {
                            cachedShip.lastLocationType = LocationType.Core; cachedShip.lastSectorNumber = previousSectorNumber;
                            cachedShip.locationType = LocationType.Core; cachedShip.currentSectorNumber = destinationSectorNumber;

                            if (shipOwner.currentShipID == shipID)
                            {
                                shipOwner.lastLocationType = LocationType.Core; shipOwner.lastSectorNumber = shipOwner.currentSectorNumber;
                                shipOwner.locationType = LocationType.Core; shipOwner.currentSectorNumber = destinationSectorNumber;
                                galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, shipOwner, sector);
                                galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, shipOwner, destinationSector);
                            }
                        }
                    }

                    List<string> planetMoveMessages = new List<string>
                    {
                        $"{player.playerName} has just relocated a planet for a better view of the galaxy!",
                        $"In a daring move, {player.playerName} nudged a planet, changing its orbit!",
                        $"{player.playerName}'s latest prank: Swapping the orbits of a planet with its moon!",
                        $"{player.playerName} decided a planet needed a vacation and moved it closer to the beachy rings of Saturn!",
                        $"{player.playerName} introduced alien tourists to a planet after a dramatic orbit shift!"
                    };

                    Random random = new Random();
                    string moveMsg = planetMoveMessages[random.Next(planetMoveMessages.Count)];

                    // Step 5: Send a notification to each player in both sectors about the planet move
                    Message msg = new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "planetmoved");
                    msg.text = "THE PLANET " + planet.planetName.ToUpper() + " HAS WARPED FROM THE SECTOR!";
                    msg.planetID = planet.planetID;
                    msg.fromSectorNumber = currentSectorNumber;
                    msg.toSectorNumber = destinationSectorNumber;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, currentSectorNumber, msg);
                    galaxyManager.messenger.SendSectorMessage(galaxyID, destinationSectorNumber, msg);
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, moveMsg);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ToggleTractorBeam(long galaxyID, int sectorNumber, long planetID, String tractorBeamMode, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && planet != null && planet.citadelLevel >= 6 && planet.IsPlanetSafeForPlayer(player))
            {
                if (tractorBeamMode == "ON")
                {
                    planet.tractorBeamEnabled = true;
                }
                else
                {
                    planet.tractorBeamEnabled = false;
                }
                Planet.SavePlanet(planet);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetFighterProductionEnabled(long galaxyID, int sectorNumber, long planetID, bool enabled, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && planet.citadelLevel >= 2 && planet.IsPlanetSafeForPlayer(player))
            {
                planet.fighterProductionEnabled = enabled;
                Planet.SavePlanet(planet);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetMedicalPopulationControlEnabled(long galaxyID, int sectorNumber, long planetID, bool enabled, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;
            Ship currentShip = player?.CurrentShip;

            if (player != null
                && sector != null
                && planet != null
                && currentShip != null
                && (currentShip.Location.IsInCore && currentShip.currentSectorNumber == sectorNumber)
                && currentShip.currentPlanetID == planetID
                && planet.IsPlanetSafeForPlayer(player)
                && planet.IsOwnedBy(player))
            {
                if (!planet.medicalBonus && !enabled)
                {
                    return ProtocolCodes.FAILURE;
                }

                if (enabled && !planet.medicalBonus)
                {
                    planet.ActivateCrewBonuses(player, player.CurrentShip);
                    if (!planet.medicalBonus)
                    {
                        return ProtocolCodes.FAILURE;
                    }
                }

                planet.medicalBonusSuspended = !enabled;
                Planet.SavePlanet(planet);
                db.ExecuteSQL(@"
IF COL_LENGTH('dbo.Planet', 'MedicalBonusSuspended') IS NOT NULL
BEGIN
    UPDATE dbo.Planet
    SET MedicalBonusSuspended = @MedicalBonusSuspended
    WHERE GalaxyID = @GalaxyID AND PlanetID = @PlanetID;
END", new Dictionary<string, object> {
                    { "@MedicalBonusSuspended", planet.medicalBonusSuspended },
                    { "@GalaxyID", galaxyID },
                    { "@PlanetID", planetID },
                });

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetCombatComputerPct(long galaxyID, int sectorNumber, long planetID, int pct, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && planet.citadelLevel >= 2 && player.CurrentShip.inCitadelOnCurrentPlanet && planet.IsPlanetSafeForPlayer(player))
            {
                planet.combatComputerPct = pct;
                Planet.SavePlanet(planet);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetIonCannonMode(long galaxyID, int sectorNumber, long planetID, int sectorPct, int groundPct, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && planet.citadelLevel >= 3 && player.CurrentShip.inCitadelOnCurrentPlanet && planet.IsPlanetSafeForPlayer(player))
            {
                planet.ionCannonSectorPct = sectorPct;
                planet.ionCannonGroundPct = groundPct;
                Planet.SavePlanet(planet);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        /// <summary>
        /// Returns a protocol code if the claimer cannot take ownership while hostile ships remain on the surface.
        /// </summary>
        private String GetPlanetClaimBlockReason(Sector sector, Planet planet, Player claimer)
        {
            List<Ship> shipsOnPlanet = sector.GetShipsInSector(true, true, true, false)
                .Where(s => s.piloted && s.currentPlanetID == planet.planetID)
                .ToList();

            foreach (Ship landedShip in shipsOnPlanet)
            {
                if (landedShip.owningPlayerID == claimer.playerID)
                {
                    continue;
                }

                if (claimer.corporationID > 0 && landedShip.owningCorporationID == claimer.corporationID)
                {
                    continue;
                }

                if (landedShip.inCitadelOnCurrentPlanet)
                {
                    continue;
                }

                if (planet.owningPlayerID > 0 && landedShip.owningPlayerID == planet.owningPlayerID)
                {
                    return ProtocolCodes.PLANET_OWNER_ON_PLANET;
                }

                return ProtocolCodes.HOSTILE_SHIPS_ON_PLANET;
            }

            return "";
        }

        public String SavePlanetClaim(long galaxyID, int sectorNumber, long planetID, bool personal, bool corporate, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;
            Ship ship = player != null ? player.CurrentShip : null;

            bool youOwnPlanet = planet != null && player != null && planet.owningPlayerID == player.playerID;
            bool someoneElseOwnsIt = planet != null && player != null && (planet.owningPlayerID != player.playerID && (planet.owningCorporationID == 0 || planet.owningCorporationID != player.corporationID));

            if (player != null && sector != null && !sector.safeZone && planet != null && !planet.npc && ship != null && (ship.currentPlanetID == planet.planetID || youOwnPlanet))
            {
                int alignmentGained = 0;
                int experienceGained = 0;                

                if (personal || corporate)
                {
                    bool newOwner = (personal && planet.owningPlayerID != player.playerID)
                        || (corporate && planet.owningCorporationID != player.corporationID);

                    if (newOwner)
                    {
                        if (someoneElseOwnsIt && IsProtectedPlayerPlanetAction(galaxy, player, planet))
                        {
                            return "THIS PLANET IS PROTECTED FROM PLAYER CONQUEST IN PVE MODE.";
                        }

                        String claimBlock = GetPlanetClaimBlockReason(sector, planet, player);
                        if (claimBlock != "")
                        {
                            return claimBlock;
                        }
                    }

                    if (player.playerID != planet.lastOfficialOwningPlayerID)
                    {
                        experienceGained += planet.owningPlayerID > 0 ? 15 : 5;
                    }

                    planet.owningPlayerID = personal ? player.playerID : 0;
                    planet.owningPlayerName = personal ? player.playerName : "";

                    planet.owningCorporationID = corporate ? player.corporationID : 0;

                    if (newOwner)
                    {
                        planet.citadelPassword = "";

                        // Evict all hostile ships landed on this planet
                        List<Ship> shipsOnPlanet = sector.GetShipsInSector(true, true, true, false)
                            .Where(s => s.currentPlanetID == planet.planetID)
                            .ToList();

                        foreach (Ship landedShip in shipsOnPlanet)
                        {
                            if (landedShip.owningPlayerID == player.playerID)
                            {
                                continue;
                            }

                            if (player.corporationID > 0 && landedShip.owningCorporationID == player.corporationID)
                            {
                                continue;
                            }

                            landedShip.currentPlanetID = 0;
                            landedShip.inCitadelOnCurrentPlanet = false;
                            landedShip.landingReport = "EVICTED FROM PLANET CITADEL/SURFACE BECAUSE OWNERSHIP WAS CONQUERED";
                            Ship.SaveShip(landedShip);

                            // Update player state if they are currently piloting this ship
                            Player evictedPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, landedShip.owningPlayerID);
                            if (evictedPlayer != null && evictedPlayer.currentShipID == landedShip.shipID)
                            {
                                evictedPlayer.lastLocationType = LocationType.Core; evictedPlayer.lastSectorNumber = evictedPlayer.currentSectorNumber;
                                Player.SavePlayer(evictedPlayer);
                            }

                            // Send a sector message about the launch
                            Message evictMsg = new Message(galaxyID, player.playerID, landedShip.owningPlayerID, Constants.MESSAGE_TYPE_SECTOR, "shiplaunched");
                            evictMsg.sectorNumber = sectorNumber;
                            evictMsg.shipID = landedShip.shipID;
                            evictMsg.planetID = planet.planetID;
                            evictMsg.shipName = landedShip.shipName;

                            Ship cleanShip = (Ship)landedShip.Clone();
                            cleanShip.CleanHiddenData();
                            evictMsg.obj = cleanShip;

                            app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, evictMsg);
                        }
                    }

                    planet.ActivateCrewBonuses(player, ship);

                    if (corporate && player.corporationID > 0)
                    {
                        if (player.corporation != null)
                        {
                            planet.owningCorporationName = player.corporation.corporationName;
                        }
                        else
                        {
                            Corporation corp = galaxyManager.corpOps.GetCorporationFromDatabase(galaxyID, player.corporationID, "");
                            planet.owningCorporationName = corp.corporationName;
                        }
                    }
                    else
                    {
                        planet.owningCorporationName = "";
                    }

                    Planet.SavePlanet(planet);

                    galaxyManager.portOps.DoBountyCompletionCheck(galaxyID, player.playerID, 0, 0, planet.planetID, 0, 0, 0, 0, 0);

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, sector);

                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " claims ownership of a planet!");

                    if (planet.isHomeworld && planet.alienClassKey != "")
                    {
                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " conquers the " + planet.alienClassKey.Substring(0, 1).ToUpper() + planet.alienClassKey.Substring(1) + " homeworld!");

                        player.homeworldsDefeated++;
                        galaxyManager.alienRelationshipService.AddDebt(player, planet.alienClassKey, 5);
                        Player.SavePlayer(player);
                        planet.isHomeworld = false;
                        planet.alienClassKey = "";
                        Planet.SavePlanet(planet);
                    }
                }
                else
                {
                    // releasing planet
                    planet.owningPlayerID = 0;
                    planet.owningCorporationID = 0;
                    planet.owningPlayerName = "";
                    planet.owningCorporationName = "";
                    planet.citadelPassword = "";
                    Planet.SavePlanet(planet);

                    galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, sector);

                    if (youOwnPlanet)
                    {
                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " gives up ownership of a planet!");
                    }
                }

                Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "planetownershipchanged", "", "");
                msg.sectorNumber = sectorNumber;
                msg.planetID = planetID;
                msg.data = planet.owningPlayerID + "|" + planet.owningPlayerName + "|" + planet.owningCorporationID + "|" + planet.owningCorporationName;

                // Force a reload of the sector to ensure data consistency
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                if (gc != null)
                {
                    gc.RemoveSector(sectorNumber);
                }

                if (alignmentGained != 0 || experienceGained != 0)
                {
                    player.GiveAlignmentAndExperience(alignmentGained, experienceGained);
                    Player.SavePlayer(player);
                }

                app.galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                return "1" + "|" + alignmentGained + "|" + experienceGained;

            }
                
            return ProtocolCodes.FAILURE;
        }        

        public Planet GetPlanetFromDatabase(long galaxyID, long planetID, String planetName)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetPlanet", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                 { "@PlanetID", planetID },
                 { "@PlanetName", planetName }
                });

            if (dt.Rows.Count > 0)
            {
                Planet planet = Planet.LoadPlanet(dt.Rows[0]);

                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                planet.planetClass = gc.planetClasses[planet.planetClassKey];
                return planet;
            }

            return null;
        }

        public String GetPlanetsWithCitadelInRange(long galaxyID, int sectorNumber, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (galaxy == null || player == null || sector == null || player.turnsLeft < 100)
            {
                return ProtocolCodes.FAILURE;
            }

            List<Planet> planets = new List<Planet>();

            DataTable dt = db.ExecuteStoredProcedure("GetPlanetsWithCitadelInRange", new Dictionary<String, dynamic>()
            {
                { "@GalaxyID", galaxyID },
                { "@currentCol", sector.col },
                { "@currentRow", sector.row },
                });

            foreach (DataRow row in dt.Rows)
            {
                Planet p = Planet.LoadPlanet(row);
                planets.Add(p);
                int sn = (int)row["SectorNumber"];
                Sector otherSector = galaxyManager.sectorOps.GetSector(galaxyID, sn);
                // Add the sector to the VSD visited sector data
                galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, otherSector);
                // Add a map note to that sector
                String noteToSet = "Citadel LV: " + row["CitadelLevel"];
                player.ChangeMapLightAndNote(galaxyID, sn, "red", noteToSet);
            }

            player.turnsLeft -= 100;
            Player.SavePlayer(player);

            return JsonConvert.SerializeObject(planets);
        }

        public String AttackColonists(long galaxyID, long shipID, int sectorNumber, long planetID, int fightersToUse, SectorumUser user)
        {
            Random random = new Random();
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && galaxy != null)
            {
                if (player.HasRookieProtection(galaxy))
                {
                    return "ROOKIE_BLOCK";
                }
                if (planet != null && planet.owningPlayerID > 0)
                {
                    Player planetOwner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.owningPlayerID);
                    if (planetOwner != null && planetOwner.HasRookieProtection(galaxy))
                    {
                        return "ROOKIE_PROTECTED_TARGET";
                    }
                }
            }

            Ship ship = player?.GetShip(shipID);

            if (ship == null || player == null || sector == null || sector.IsImperialSpace || sector.safeZone || planet == null || planet.npc || fightersToUse <= 0 || fightersToUse > ship.fighters || player.turnsLeft < ship.shipClass.turnsPerWarp || ship.currentPlanetID != planet.planetID)
            {
                return ProtocolCodes.FAILURE;
            }

            if (IsProtectedPlayerPlanetAction(galaxy, player, planet))
            {
                return "YOU CANNOT BOMB ANOTHER PLAYER'S PLANET IN A PVE GALAXY.";
            }

            int totalColonists = planet.colonistsOnFuel + planet.colonistsOnEquipment + planet.colonistsOnOrganics + planet.unassignedColonists;
            int actualKills = 0;
            int fightersLost = 0;

            for (int i = 0; i < fightersToUse; i++)
            {
                int killsByThisFighter = random.Next(700, 1001); // Random kills between 700 and 1000
                actualKills += Math.Min(killsByThisFighter, totalColonists - actualKills); // Ensure we don't exceed total colonists

                if (actualKills / 1000 > fightersLost)
                {
                    fightersLost++;
                }

                if (actualKills == totalColonists)
                {
                    break; // Stop if all colonists are killed
                }
            }

            // Distribute the kills among the different colonist types
            int killsRemaining = actualKills;
            int fuelKills = 0;
            int equipmentKills = 0;
            int organicsKills = 0;
            int unassignedKills = 0;

            while (killsRemaining > 0)
            {
                int colonistType = random.Next(1, 5); // Randomly select a colonist type (1 to 4)

                switch (colonistType)
                {
                    case 1: // Fuel
                        if (planet.colonistsOnFuel > 0)
                        {
                            planet.colonistsOnFuel--;
                            fuelKills++;
                            killsRemaining--;
                        }
                        break;
                    case 2: // Equipment
                        if (planet.colonistsOnEquipment > 0)
                        {
                            planet.colonistsOnEquipment--;
                            equipmentKills++;
                            killsRemaining--;
                        }
                        break;
                    case 3: // Organics
                        if (planet.colonistsOnOrganics > 0)
                        {
                            planet.colonistsOnOrganics--;
                            organicsKills++;
                            killsRemaining--;
                        }
                        break;
                    case 4: // Unassigned
                        if (planet.unassignedColonists > 0)
                        {
                            planet.unassignedColonists--;
                            unassignedKills++;
                            killsRemaining--;
                        }
                        break;
                }
            }

            int playerAlignmentChange = (int)Math.Ceiling(actualKills / 100.0);
            player.alignment -= playerAlignmentChange;

            fightersLost = (int)Math.Ceiling(actualKills / 1000.0); // Rounds up to ensure at least 1 fighter is lost
            ship.fighters -= fightersLost;

            Player.SavePlayer(player);
            Planet.SavePlanet(planet);
            Ship.SaveShip(ship);

            return $"{fightersLost}{Constants.TW_SEPARATOR}{playerAlignmentChange}{Constants.TW_SEPARATOR}{fuelKills}{Constants.TW_SEPARATOR}{organicsKills}{Constants.TW_SEPARATOR}{equipmentKills}{Constants.TW_SEPARATOR}{unassignedKills}";
        }

        public String DeployRedMatterDevice(long galaxyID, long shipID, int sectorNumber, long planetID, long deviceID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && galaxy != null)
            {
                if (player.HasRookieProtection(galaxy))
                {
                    return "ROOKIE_BLOCK";
                }
                if (planet != null && planet.owningPlayerID > 0)
                {
                    Player planetOwner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.owningPlayerID);
                    if (planetOwner != null && planetOwner.HasRookieProtection(galaxy))
                    {
                        return "ROOKIE_PROTECTED_TARGET";
                    }
                }
            }

            if (player != null && galaxy != null && sector != null && !sector.IsImperialSpace && !sector.safeZone && planet != null && !planet.npc && player.turnsLeft >= galaxy.GetIntProperty("turnsToDeployRedMatterDevice"))
            {
                Ship ship = player.GetShip(shipID);

                Inventory inv = ship != null ? ship.GetInventoryItemByID(deviceID) : null;

                if (ship != null && ship.currentPlanetID == planet.planetID && inv != null)
                {
                    if (IsProtectedPlayerPlanetAction(galaxy, player, planet))
                    {
                        return "YOU CANNOT DEPLOY RED MATTER ON ANOTHER PLAYER'S PLANET IN A PVE GALAXY.";
                    }

                    // we are on the planet - only one red matter device allowed at a time
                    if (planet.redMatterDeviceDeployedBy == 0)
                    {
                        inv.count--;
                        if (inv.count == 0)
                        {
                            ship.RemoveInventory(inv.inventoryID);
                            Inventory.DeleteInventory(deviceID);
                        }
                        else
                        {
                            Inventory.SaveInventory(inv);
                        }

                        planet.redMatterDeviceDeployedBy = player.playerID;
                        planet.redMatterDeviceExplodes = DateTime.Now.AddMinutes(1);// galaxy.GetIntProperty("redMatterDeviceDelay"));                        

                        Planet.SavePlanet(planet);
                        galaxyManager.GetGalaxyCache(galaxyID).CreateRedMatterPlanetTimer(planet);

                        int alignmentHit = (planet.TotalColonists == 0) ? 10 : 100;

                        if (planet.owningPlayerID > 0)
                        {
                            Player owningPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.owningPlayerID);

                            player.alignment -= alignmentHit * (owningPlayer.alignment < 0 ? -1 : 1);

                            player.experience += 100;
                        }
                        else
                        {
                            player.alignment -= alignmentHit;
                            player.experience += 100;
                        }
                        player.turnsLeft -= galaxy.GetIntProperty("turnsToDeployRedMatterDevice");
                        Player.SavePlayer(player);

                        Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_GALAXY, "redmatterset");
                        msg.text = player.playerName.ToUpper() + " HAS PLANTED A RED MATTER DEVICE ON " + planet.planetName.ToUpper() + "! IT WILL EXPLODE IN " + galaxy.GetIntProperty("redMatterDeviceDelay") + " MINUTES!";
                        msg.planetID = planet.planetID;
                        msg.playerID = player.playerID;
                        msg.playerName = player.playerName;
                        msg.data = planet.redMatterDeviceExplodes.ToString("yyyy-MM-dd HH:mm:ss");
                        galaxyManager.messenger.SendGalaxyMessage(galaxyID, msg, false);

                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " has deployed a RED MATTER DEVICE on " + planet.planetName + "!!!!");

                        return planet.redMatterDeviceExplodes.ToString("yyyy-MM-dd HH:mm:ss");
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeactivateRedMatterDevice(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && planet.redMatterDeviceDeployedBy > 0 && player.turnsLeft >= galaxy.GetIntProperty("turnsToDeactivateRedMatterDevice"))
            {
                Ship ship = player.ships[shipID];

                if (ship != null && ship.currentPlanetID == planet.planetID)
                {
                    bool stopped = gc.StopRedMatterPlanetTimer(planet);

                    if (stopped)
                    {
                        planet.redMatterDeviceDeployedBy = 0;
                        planet.redMatterDeviceExplodes = new DateTime(2000, 1, 1);
                        Planet.SavePlanet(planet);

                        player.turnsLeft -= galaxy.GetIntProperty("turnsToDeployRedMatterDevice");

                        int alignmentRefund = (planet.TotalColonists == 0) ? 10 : 100;

                        if (planet.owningPlayerID > 0)
                        {
                            Player owningPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.owningPlayerID);

                            player.alignment += alignmentRefund * (owningPlayer.alignment < 0 ? -1 : 1);

                            player.experience += 100;
                        }
                        else
                        {
                            player.alignment += alignmentRefund;
                            player.experience += 100;
                        }

                        Player.SavePlayer(player);

                        Message msg = new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "redmatterdevicestopped");
                        msg.text = "THE RED MATTER DEVICE ON " + planet.planetName.ToUpper() + " HAS BEEN STOPPED!";
                        msg.planetID = planet.planetID;
                        galaxyManager.messenger.SendGalaxyMessage(galaxyID, msg, false);

                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " deactivates the RED MATTER DEVICE on " + planet.planetName + " just in time!");

                        return ProtocolCodes.SUCCESS;
                    }
                    else
                    {
                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public void RedMatterDeviceExplodes(long galaxyID, int sectorNumber, long planetID)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (planet != null)
            {
                bool orphanedCorporateDevice = planet.redMatterDeviceDeployedBy == 0
                    && planet.owningCorporationID > 0
                    && planet.redMatterDeviceExplodes.Year > 2000;
                if (planet.redMatterDeviceDeployedBy == 0 && !orphanedCorporateDevice)
                {
                    // the only time this would happen is if someone deactivated it ms before it exploded, and the planet might have a different state in the db than in memory
                    // so we double check on last time before killing everyone
                    return;
                }

                // Check if there are colonists on the planet
                if (planet.TotalColonists > 0)
                {
                    double colonistRatio = (double)planet.TotalColonists / (double)planet.planetClass.maxColonists;
                    int chance = 10 + (int)(40 * colonistRatio);  // 10% min + up to 40% based on colonist ratio

                    Random rand = SectorumApp.Instance.GetRandom();
                    int randomValue = rand.Next(1, 101);  // Generate a random number between 1 and 100

                    if (randomValue <= chance) // Colonists will disarm the device
                    {
                        planet.redMatterDeviceDeployedBy = 0;
                        Planet.SavePlanet(planet);
                        Message disarmMsg = new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "redmatterdevicestopped");
                        disarmMsg.text = "THE RED MATTER DEVICE ON " + planet.planetName.ToUpper() + " HAS BEEN DISARMED BY THE COLONISTS!";
                        disarmMsg.planetID = planet.planetID;
                        galaxyManager.messenger.SendGalaxyMessage(galaxyID, disarmMsg, false);
                        galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, "Colonists managed to disarm the RED MATTER DEVICE on " + planet.planetName + " just in time!");
                        return;
                    }
                }

                Player deployingPlayer = planet.redMatterDeviceDeployedBy > 0
                    ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.redMatterDeviceDeployedBy)
                    : null;

                List<Ship> ships = sector.GetShipsInSector(true, true, true, false);

                List<Ship> shipsToDestroy = new List<Ship>();

                foreach (Ship ship in ships)
                {
                    if (ship.currentPlanetID == planetID)
                    {
                        shipsToDestroy.Add(ship);
                    }
                }

                double alignmentKillFactor = galaxy.GetDoubleProperty("alignmentKillFactor") / 100.0;
                double experienceKillFactor = galaxy.GetDoubleProperty("experienceKillFactor") / 100.0;

                // IMPORTANT: WE HAVE TO SEND THE GALAXY-WIDE MESSAGE ***BEFORE*** WE KILL THE PLAYERS OR THOSE PLAYERS WON'T RECEIVE A MESSAGE SAYING THEY ARE DEAD; THIS IS BECAUSE
                // THE "DOSHIPDESTROYED" CODE REMOVES DEAD PLAYERS FROM ALL CACHES; THEREFORE, WE HAVE TO SEND MESSAGES OUT BEFORE THOSE PLAYERS ARE REMOVED FROM THE CACHES SO THAT
                // IF THE PLAYER IS CURRENTLY IN THE GAME, THEY WILL RECEIVE A NOTIFICATION

                Message msg = Message.CreatePlanetExplosion(
                    galaxyID,
                    sector.sectorNumber,
                    planetID,
                    "A RED MATTER DEVICE HAS EXPLODED! " + planet.planetName.ToUpper() + " IS DESTROYED! ALL PLAYERS AND COLONISTS ON THIS PLANET ARE KILLED!");

                galaxyManager.messenger.SendGalaxyMessage(galaxyID, msg);

                if (planet.isHomeworld && planet.alienClassKey != "")
                {
                    string homeworldName = planet.alienClassKey.Substring(0, 1).ToUpper() + planet.alienClassKey.Substring(1);
                    if (deployingPlayer != null)
                    {
                        galaxyManager.AddGalaxyLogEntry(galaxyID, deployingPlayer.playerID, false, deployingPlayer.playerName + " destroys the " + homeworldName + " homeworld!");
                        deployingPlayer.homeworldsDefeated++;
                        Player.SavePlayer(deployingPlayer);
                    }
                    else
                    {
                        galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, "A red matter device destroys the " + homeworldName + " homeworld!");
                    }

                    // Clear the planet reference but preserve the sector —
                    // quest credit is awarded for visiting the sector, not
                    // requiring the planet to still exist
                    GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                    if (gc != null && gc.alienClasses.TryGetValue(planet.alienClassKey, out AlienClass destroyedAlienClass))
                    {
                        destroyedAlienClass.homeworldPlanetID = 0;
                        AlienClass.SaveAlienClass(destroyedAlienClass);
                    }
                }


                // destroy the ships
                foreach (Ship ship in shipsToDestroy)
                {
                    Player owningPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, ship.owningPlayerID);

                    if (owningPlayer == null)
                    {
                        // Corporate hulls can remain after their former responsible captain resets.
                        // The planet still destroys an unmanned hull, but it has no pilot to pod.
                        ship.currentPlanetID = 0;
                        ship.currentPortID = 0;
                        ship.disabled = true;
                        ship.piloted = false;
                        Ship.SaveShip(ship);
                        continue;
                    }

                    owningPlayer.DoShipDestroyedOrDisabled(galaxy, ship, false, false, "", deployingPlayer != null ? deployingPlayer.playerID : 0, "PLANET EXPLOSION", false);

                    if (deployingPlayer != null && deployingPlayer.playerID != owningPlayer.playerID)
                    {
                        deployingPlayer.experience += Convert.ToInt32(owningPlayer.experience * experienceKillFactor);
                        deployingPlayer.alignment -= Convert.ToInt32(owningPlayer.alignment * alignmentKillFactor);
                        Player.SavePlayer(deployingPlayer);
                    }
                }

                // remove bounties targeting this planet
                List<Bounty> bounties = galaxyManager.portOps.GetActiveBountiesList(galaxyID, true, true);
                List<Bounty> bountiesToRemove = new List<Bounty>();
                foreach (Bounty bounty in bounties)
                {
                    if (bounty.targetPlanetID == planet.planetID)
                    {
                        bountiesToRemove.Add(bounty);
                    }
                }

                foreach (Bounty bounty in bountiesToRemove)
                {
                    Player bountyPostingPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, bounty.offeringPlayerID);
                    if (bountyPostingPlayer != null && bountyPostingPlayer.CurrentShip != null)
                    {
                        bountyPostingPlayer.CurrentShip.credits += bounty.reward;
                        Ship.SaveShip(bountyPostingPlayer.CurrentShip);
                    }

                    Bounty.DeleteBounty(bounty.bountyID);
                }


                // destroy the planet
                sector.planets.RemoveAll((p) => p.planetID == planetID);
                Planet.DeletePlanet(planetID);
                
                sector.navHaz += 10;
                if (sector.navHaz > 100)
                {
                    sector.navHaz = 100;
                }
                Sector.SaveSector(sector);

                galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, "A RED MATTER DEVICE HAS EXPLODED! " + planet.planetName.ToUpper() + " IS DESTROYED! ALL PLAYERS AND COLONISTS ON THIS PLANET ARE KILLED!");

            }
        }

        public String TransferInventoryBetweenShipAndPlanet(long galaxyID, long shipID, int sectorNumber, long planetID, String itemKey, int amountToTransfer, bool shipSourceMode, SectorumUser user, RequestIdentity identity = null, long sourceInventoryID = 0)
        {
            if (amountToTransfer <= 0 || amountToTransfer > 100 || String.IsNullOrWhiteSpace(itemKey))
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            if (player == null || sector == null)
            {
                return ProtocolCodes.FAILURE;
            }

            string replayResponse = null;
            Ship committedShip = null;
            Planet committedPlanet = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Planet planet = LoadLockedPlanet(connection, transaction, galaxyID, planetID);
                if (lockedPlayer == null || ship == null || planet == null
                    || lockedPlayer.currentShipID != shipID
                    || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                    || ship.owningPlayerID != lockedPlayer.playerID
                    || (!ship.Location.IsInCore || ship.currentSectorNumber != sectorNumber)
                    || ship.currentPlanetID != planetID
                    || planet.sectorNumber != sectorNumber)
                {
                    return localResponse;
                }

                bool ownsPlanet = planet.owningPlayerID == lockedPlayer.playerID
                    || (planet.owningCorporationID > 0 && planet.owningCorporationID == lockedPlayer.corporationID);
                if (!ownsPlanet)
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, lockedPlayer.playerID, "TRANSFER_INVENTORY_SHIP_PLANET", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                Inventory source = sourceInventoryID > 0
                    ? (shipSourceMode ? ship.GetInventoryItemByID(sourceInventoryID) : planet.GetInventoryItemByID(sourceInventoryID))
                    : (shipSourceMode ? ship.GetInventory(itemKey, false) : planet.GetInventory(itemKey, false));
                if (source == null
                    || !String.Equals(source.itemKey, itemKey, StringComparison.OrdinalIgnoreCase)
                    || source.count < amountToTransfer)
                {
                    return localResponse;
                }

                if (!shipSourceMode)
                {
                    if (!ship.shipClass.IsShipClassAllowedToHaveItem(itemKey))
                    {
                        return ProtocolCodes.INVALID_ITEM_FOR_CLASS;
                    }
                    int maximum = ship.shipClass.GetInventoryItemMax(itemKey);
                    if (maximum > 0 && checked(ship.GetInventoryCount(itemKey, false) + amountToTransfer) > maximum)
                    {
                        return "NOROOM";
                    }
                }

                source.count -= amountToTransfer;
                if (source.count == 0)
                {
                    if (shipSourceMode)
                    {
                        ship.RemoveInventory(source.inventoryID);
                    }
                    else
                    {
                        planet.RemoveInventory(source.inventoryID);
                    }
                    Inventory.DeleteInventory(source.inventoryID, connection, transaction);
                }
                else
                {
                    Inventory.SaveInventory(source, connection, transaction);
                }

                Inventory destination = itemKey.StartsWith("crew", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : (shipSourceMode ? planet.GetInventory(itemKey, false) : ship.GetInventory(itemKey, false));
                if (destination == null)
                {
                    destination = Inventory.CreateInventory(
                        itemKey,
                        galaxyID,
                        shipSourceMode ? 0 : shipID,
                        shipSourceMode ? planetID : 0,
                        0,
                        lockedPlayer.playerID,
                        source.itemDetails,
                        false);
                    destination.count = amountToTransfer;
                    Inventory.SaveInventory(destination, connection, transaction);
                    if (shipSourceMode)
                    {
                        planet.inventory.Add(destination);
                    }
                    else
                    {
                        ship.inventory.Add(destination);
                    }
                }
                else
                {
                    destination.count = checked(destination.count + amountToTransfer);
                    Inventory.SaveInventory(destination, connection, transaction);
                }

                Ship.SaveShip(ship, connection, transaction);
                Planet.SavePlanet(planet, connection, transaction);
                committedShip = ship;
                committedPlanet = planet;
                localResponse = destination.inventoryID.ToString();
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && committedShip != null && committedPlanet != null)
            {
                player.ships[committedShip.shipID] = committedShip;
                int planetIndex = sector.planets.FindIndex(existing => existing.planetID == committedPlanet.planetID);
                if (planetIndex >= 0)
                {
                    sector.planets[planetIndex] = committedPlanet;
                }
            }

            return replayResponse ?? response;
        }

        public String SetCitadelPassword(long galaxyID, long shipID, int sectorNumber, long planetID, String password, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && (planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)) && (planet.citadelLevel > 0 || planet.citadelUpgrading))
            {
                Ship ship = player.ships[shipID];

                if (ship != null && (ship.currentPlanetID == planet.planetID || planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                {
                    if (!string.IsNullOrWhiteSpace(password))
                    {
                        String decryptedPassword = FunEncryption.DoFunDecrypt(password);

                        if (decryptedPassword == "___EMPTY___")
                        {
                            planet.citadelPassword = "";
                        }
                        else
                        {
                            planet.citadelPassword = password;
                        }

                        Planet.SavePlanet(planet);

                        player.CurrentShip.inCitadelOnCurrentPlanet = true;

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ValidateCitadelPassword(long galaxyID, long shipID, int sectorNumber, long planetID, String password, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && (ship.currentPlanetID == planet.planetID || player.playerID == planet.owningPlayerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                {
                    ship.inCitadelOnCurrentPlanet = false;

                    if (!string.IsNullOrWhiteSpace(password))
                    {
                        if (FunEncryption.DoFunDecrypt(password) == FunEncryption.DoFunDecrypt(planet.citadelPassword))
                        {
                            ship.inCitadelOnCurrentPlanet = true;

                            return "Y";
                        }
                        else
                        {
                            return "N";
                        }
                    }
                    else
                    {
                        return "N";
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String EnterCitadel(long galaxyID, long shipID, int sectorNumber, long planetID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null)
            {
                Ship ship = player.ships[shipID];

                bool isOwner = player.playerID == planet.owningPlayerID;
                bool isCorpOwner = planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID;
                if (ship != null && (ship.currentPlanetID == planet.planetID || isOwner || isCorpOwner) && (planet.citadelPassword == "" || isOwner || isCorpOwner))
                {
                    ship.inCitadelOnCurrentPlanet = true;

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String RenamePlanet(long galaxyID, long shipID, int sectorNumber, long planetID, String newPlanetName, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            if (player != null && sector != null && planet != null && (planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
            {
                Planet existingPlanet = GetPlanetFromDatabase(galaxyID, 0, newPlanetName);

                if (existingPlanet != null)
                {
                    return "NAMEALREADYEXISTS";
                }
                else
                {
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " renames a planet.");

                    planet.planetName = newPlanetName;
                    Planet.SavePlanet(planet);

                    Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "planetrenamed", newPlanetName);
                    msg.planetID = planetID;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String SetTradeAgreementDetails(long galaxyID, long shipID, int sectorNumber, long planetID, int fuelTradePct, int organicsTradePct, int equipmentTradePct, bool tradeAgreementActive, int fuelBuyWeight, int organicsBuyWeight, int equipmentBuyWeight, SectorumUser user, RequestIdentity identity = null, bool importAllocationIsPercentage = false)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            EconomicRequestClaim existingRequest = player == null ? null : EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "SET_TRADE_AGREEMENT_DETAILS", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Planet planet = sector != null ? sector.GetPlanet(planetID) : null;

            string portClassification = sector?.port?.portClassification ?? "";
            fuelTradePct = NormalizeTradeAgreementValue(portClassification, 0, false, fuelTradePct);
            organicsTradePct = NormalizeTradeAgreementValue(portClassification, 1, false, organicsTradePct);
            equipmentTradePct = NormalizeTradeAgreementValue(portClassification, 2, false, equipmentTradePct);
            fuelBuyWeight = NormalizeTradeAgreementValue(portClassification, 0, true, fuelBuyWeight);
            organicsBuyWeight = NormalizeTradeAgreementValue(portClassification, 1, true, organicsBuyWeight);
            equipmentBuyWeight = NormalizeTradeAgreementValue(portClassification, 2, true, equipmentBuyWeight);
            if (importAllocationIsPercentage
                && (fuelBuyWeight > 100
                    || organicsBuyWeight > 100
                    || equipmentBuyWeight > 100
                    || (long)fuelBuyWeight + organicsBuyWeight + equipmentBuyWeight > 100))
            {
                return "INVALIDTRADEALLOCATION";
            }

            if (player != null && sector != null && planet != null && (planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
            {
                Ship ship = player.ships[shipID];

                if (ship != null && (ship.currentPlanetID == planet.planetID || planet.owningPlayerID == player.playerID || (planet.owningCorporationID > 0 && player.corporationID == planet.owningCorporationID)))
                {
                    bool newTradeAgreementActivated = false;

                    string response = ProtocolCodes.SUCCESS;
                    string replayResponse = null;
                    response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) => {
                        string localResponse = ProtocolCodes.SUCCESS;
                        DataTable lockedRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Planet WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlanetID = @PlanetID;", new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID },
                            { "@PlanetID", planetID },
                        });
                        if (lockedRows.Rows.Count == 0)
                        {
                            return ProtocolCodes.FAILURE;
                        }
                        Planet lockedPlanet = Planet.LoadPlanet(lockedRows.Rows[0]);
                        if (lockedPlanet.sectorNumber != sectorNumber
                            || (lockedPlanet.owningPlayerID != player.playerID
                                && (lockedPlanet.owningCorporationID <= 0 || player.corporationID != lockedPlanet.owningCorporationID)))
                        {
                            return ProtocolCodes.FAILURE;
                        }
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "SET_TRADE_AGREEMENT_DETAILS", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        newTradeAgreementActivated = !lockedPlanet.tradeAgreementActive && tradeAgreementActive;
                        lockedPlanet.fuelTradePct = Math.Max(0, Math.Min(100, fuelTradePct));
                        lockedPlanet.organicsTradePct = Math.Max(0, Math.Min(100, organicsTradePct));
                        lockedPlanet.equipmentTradePct = Math.Max(0, Math.Min(100, equipmentTradePct));
                        lockedPlanet.fuelBuyWeight = Math.Max(0, fuelBuyWeight);
                        lockedPlanet.organicsBuyWeight = Math.Max(0, organicsBuyWeight);
                        lockedPlanet.equipmentBuyWeight = Math.Max(0, equipmentBuyWeight);
                        lockedPlanet.importAllocationIsPercentage = importAllocationIsPercentage;
                        lockedPlanet.tradeAgreementActive = tradeAgreementActive;
                        Planet.SavePlanet(lockedPlanet, connection, transaction);
                        db.ExecuteSQL(connection, transaction, @"
IF COL_LENGTH('dbo.Planet', 'ImportAllocationIsPercentage') IS NOT NULL
BEGIN
    UPDATE dbo.Planet
    SET ImportAllocationIsPercentage = @ImportAllocationIsPercentage
    WHERE GalaxyID = @GalaxyID AND PlanetID = @PlanetID;
END", new Dictionary<string, object> {
                            { "@ImportAllocationIsPercentage", importAllocationIsPercentage },
                            { "@GalaxyID", galaxyID },
                            { "@PlanetID", planetID },
                        });
                        planet = lockedPlanet;
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    });

                    if (replayResponse != null)
                    {
                        return replayResponse;
                    }

                    int cachedPlanetIndex = sector.planets.FindIndex(cachedPlanet => cachedPlanet.planetID == planetID);
                    if (cachedPlanetIndex >= 0)
                    {
                        sector.planets[cachedPlanetIndex] = planet;
                    }

                    if (newTradeAgreementActivated && sector.hasPort)
                    {
                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " establishes a new trade agreement.");
                    }

                    return response;
                }
            }

            return ProtocolCodes.FAILURE;
        }
    }
}
