using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum;

namespace Sectorum.Services
{
    public class AlienOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public AlienOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }



        public Dictionary<String, AlienClass> GetAlienClasses(long galaxyID)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            if (gc != null)
            {
                Dictionary<String, AlienClass> result = new Dictionary<string, AlienClass>();
                Dictionary<String, AlienClass> repairedClasses = new Dictionary<string, AlienClass>();
                foreach (KeyValuePair<String, AlienClass> entry in gc.alienClasses)
                {
                    AlienClass alienClass = (AlienClass)entry.Value.Clone();
                    Planet homeworld = null;
                    if (alienClass.homeworldPlanetID > 0)
                    {
                        homeworld = galaxyManager.planetOps.GetPlanetFromDatabase(galaxyID, alienClass.homeworldPlanetID, "");
                    }
                    if (homeworld == null && !String.IsNullOrWhiteSpace(alienClass.homeworldName))
                    {
                        homeworld = galaxyManager.planetOps.GetPlanetFromDatabase(galaxyID, 0, alienClass.homeworldName);
                    }

                    if (homeworld != null)
                    {
                        alienClass.homeworldPlanetID = homeworld.planetID;
                        alienClass.homeworldSectorNumber = homeworld.sectorNumber;
                        alienClass.homeworldName = homeworld.planetName;
                        alienClass.homeworldClass = homeworld.planetClassKey;
                    }
                    else
                    {
                        alienClass.homeworldPlanetID = 0;
                        // homeworldSectorNumber intentionally preserved — it records
                        // the last authoritative sector even after the planet is
                        // destroyed, so quest visits still award credit
                    }

                    bool metadataChanged = alienClass.homeworldPlanetID != entry.Value.homeworldPlanetID
                        || alienClass.homeworldSectorNumber != entry.Value.homeworldSectorNumber
                        || alienClass.homeworldName != entry.Value.homeworldName
                        || alienClass.homeworldClass != entry.Value.homeworldClass;
                    if (metadataChanged)
                    {
                        AlienClass.SaveAlienClass(alienClass);
                        repairedClasses[entry.Key] = (AlienClass)alienClass.Clone();
                    }
                    result[entry.Key] = alienClass;
                }

                foreach (KeyValuePair<String, AlienClass> repair in repairedClasses)
                {
                    gc.alienClasses[repair.Key] = repair.Value;
                }

                return result;
            }
            else
            {
                return new Dictionary<String, AlienClass>();
            }
        }

        public String AlienShipsWarpedAway(long galaxyID, int sectorNumber, String shipIDs, SectorumUser user, bool adminOverride = false)
        {
            // this ship is called by the PLAYER from the client, telling us the ships have warped way (the client triggers
            // this after a few seconds)

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (adminOverride || (player != null && sector != null && (player.Location.IsInCore && player.currentSectorNumber == sector.sectorNumber)))
            {
                if (shipIDs != null && shipIDs != "")
                {
                    List<String> shipIDStrings = shipIDs.Split('_').ToList();

                    if (sector.sectorNumber == -1)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    int numberofHopsToMove = app.GetRandom().Next(3) + 1;

                    Sector jumpSector = galaxyManager.sectorOps.GetSectorHopsAway(galaxy, sector, numberofHopsToMove);
                    int movedShipCount = 0;

                    foreach (String str in shipIDStrings)
                    {
                        int shipID = Convert.ToInt32(str);

                        if (shipID > 0)
                        {
                            Ship ship = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, shipID, "");

                            if (ship == null)
                            {
                                continue;
                            }

                            // NPC classification remains on captured hulls as
                            // historical metadata. Require an operational hull
                            // that is still authoritatively owned by an NPC.
                            if (!ship.active || ship.disabled || !ship.piloted)
                            {
                                continue;
                            }

                            Player shipOwner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, ship.owningPlayerID);
                            if (!IsEligibleNpcDeparture(ship, shipOwner, adminOverride))
                            {
                                continue;
                            }

                            if (ship.IsPoliceShip || ship.npcFaction == Ship.FACTION_POLICE)
                            {
                                jumpSector = galaxyManager.sectorOps.GetSectorHopsAway(galaxy, sector, 1); // police ships only move 1 hop
                            }

                            if (jumpSector != null && (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber))
                            {
                                if (sector.lastScanShipCount > 0)
                                {
                                    sector.lastScanShipCount--;
                                }

                                if (jumpSector.lastScanShipCount == -1)
                                {
                                    jumpSector.lastScanShipCount = 0;
                                }

                                jumpSector.lastScanShipCount++;

                                ship.RelocateToSector(jumpSector.sectorNumber);
                                Ship.SaveShip(ship);

                                ResolveHostileNpcEntry(galaxy, shipOwner, ship, jumpSector);
                                if (!ship.active || ship.disabled || ship.destroyed || (!ship.Location.IsInCore || ship.currentSectorNumber != jumpSector.sectorNumber))
                                {
                                    continue;
                                }
                                movedShipCount++;

                                if (shipOwner.currentShipID == ship.shipID)
                                {
                                    SynchronizeNpcOwnerLocation(shipOwner, ship, sectorNumber);
                                    Player.SavePlayer(shipOwner);
                                }

                                if (player == null)
                                {
                                    player = new Player();
                                }

                                jumpSector.SendSectorEntryMessage(player, ship);
                            }
                        }

                    }

                    return movedShipCount > 0 ? ProtocolCodes.SUCCESS : ProtocolCodes.FAILURE;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        private bool IsHostileToAnyPlayerInSector(Ship npcShip, Sector destination)
        {
            if (npcShip.IsPirateShip || npcShip.npcFaction == Ship.FACTION_PIRATE)
            {
                return true;
            }

            AlienClass alienClass = npcShip.GetAlienClassForShip();
            if (alienClass == null)
            {
                return false;
            }

            HashSet<long> playerIDs = new HashSet<long>();
            foreach (Planet planet in destination.planets)
            {
                if (!planet.npc && planet.owningPlayerID > 0) playerIDs.Add(planet.owningPlayerID);
            }
            foreach (SectorItem item in destination.sectorItems)
            {
                if (item.owningPlayerID > 0)
                {
                    playerIDs.Add(item.owningPlayerID);
                }
                else if (item.owningCorporationID > 0)
                {
                    Corporation corp = galaxyManager.corpOps.GetCorporationFromDatabase(destination.galaxyID, item.owningCorporationID, "");
                    if (corp != null && corp.owningPlayerID > 0)
                    {
                        playerIDs.Add(corp.owningPlayerID);
                    }
                }
            }
            foreach (Ship ship in destination.GetShipsInSector(true, true, true, true))
            {
                if (ship.owningPlayerID > 0 && !ship.owningPlayerIsAlien && !ship.owningPlayerIsNpc) playerIDs.Add(ship.owningPlayerID);
            }

            foreach (long playerID in playerIDs)
            {
                Player target = galaxyManager.playerOps.GetPlayerFromPlayerID(destination.galaxyID, playerID)
                    ?? galaxyManager.playerOps.GetPlayerFromDatabase(destination.galaxyID, 0, playerID, "");
                // Defenses belong to the player, not their currently piloted ship.
                // Crew, cargo, and pacifying artifacts aboard that ship therefore
                // cannot make an otherwise hostile alien safe from these assets.
                if (target != null && alienClass.ClassDislikesPlayerWithoutShipModifiers(target)) return true;
            }
            return false;
        }

        public bool ResolveHostileNpcEntry(Galaxy galaxy, Player npcPlayer, Ship npcShip, Sector destination)
        {
            if (!IsHostileToAnyPlayerInSector(npcShip, destination))
            {
                return true; // Not hostile — survived trivially
            }

            ShipActionResult sar = new ShipActionResult(npcShip.shipID, destination.sectorNumber);
            String report = destination.DoShipSectorEntryPhase(galaxy, npcPlayer, npcShip, 0, "", "", false, sar);
            int guard = 0;
            while (npcShip.active && !npcShip.disabled && !npcShip.destroyed && guard++ < 4)
            {
                int status = npcShip.sectorEntryStatus;
                if (status == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE || status == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE)
                {
                    report = destination.DoShipSectorEntryPhase(galaxy, npcPlayer, npcShip, status, report, "ATTACK", false, sar);
                }
                else if (status == Constants.SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL)
                {
                    destination.DoShipSectorEntryPhase(galaxy, npcPlayer, npcShip, status, report, "STAY IN SECTOR", false, sar);
                    break;
                }
                else
                {
                    break;
                }
            }

            // The sector-entry report is an internal state transcript used to
            // advance challenge phases. Publishing it as a galaxy log entry
            // exposes NPC prompts and combat calculations in Recent Activity.

            bool survived = npcShip.active && !npcShip.disabled && !npcShip.destroyed;
            if (survived)
            {
                // Persist any damage taken (reduced fighters/shields) so it is not
                // lost if no subsequent Ship.SaveShip call occurs in the caller.
                Ship.SaveShip(npcShip);
            }
            // Destroyed/disabled ships are already persisted by HandleShipDestroyedOrDisabled
            // → Player.DoShipDestroyedOrDisabled → Ship.SaveShip/DeleteShip.

            return survived;
        }

        public static bool IsEligibleNpcDeparture(Ship ship, Player shipOwner, bool adminOverride)
        {
            if (ship == null || shipOwner == null || !ship.active || ship.disabled || !ship.piloted)
            {
                return false;
            }

            bool hasNpcOwner = shipOwner.isAlien || shipOwner.npc;
            if (!hasNpcOwner)
            {
                return false;
            }

            return adminOverride
                || ship.npcFaction == Ship.FACTION_ALIEN
                || ship.npcFaction == Ship.FACTION_PIRATE
                || ship.npcFaction == Ship.FACTION_POLICE
                || ship.IsPoliceShip
                || shipOwner.isAlien;
        }

        public static void SynchronizeNpcOwnerLocation(Player shipOwner, Ship movedShip, int originSectorNumber)
        {
            if (shipOwner == null || movedShip == null || shipOwner.currentShipID != movedShip.shipID)
            {
                return;
            }

            shipOwner.lastLocationType = LocationType.Core; shipOwner.lastSectorNumber = originSectorNumber;
            shipOwner.locationType = LocationType.Core; shipOwner.currentSectorNumber = movedShip.currentSectorNumber;

            Ship cachedShip = shipOwner.GetShip(movedShip.shipID);
            if (cachedShip != null && !ReferenceEquals(cachedShip, movedShip))
            {
                cachedShip.RelocateToSector(movedShip.currentSectorNumber ?? 0);
            }
        }

        public Ship CreateAlienShip(GalaxyCache galaxyCache, Galaxy galaxy, Player player, AlienClass alienClass, Sector sector, Random rnd, int npcRole)
        {
            Ship newShip = new Ship();

            newShip.galaxyID = galaxy.galaxyID;
            newShip.owningPlayerID = player.playerID;
            int pveThreatLevel = galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);
            int rareShipChance = 30;
            if (pveThreatLevel == 1)
            {
                rareShipChance = 45;
            }
            else if (pveThreatLevel >= 2)
            {
                rareShipChance = 60;
            }

            newShip.shipClassKey = rnd.Next(100) < rareShipChance ? alienClass.rareShipClass : alienClass.commonShipClass;

            ShipClass shipClass = galaxyCache.shipClasses[newShip.shipClassKey];

            newShip.shipMake = 0;
            newShip.npcRole = npcRole;
            newShip.npcFaction = (int)Ship.FACTION_ALIEN;
            newShip.shipName = alienClass.alienClassName + " Ship";
            newShip.locationType = LocationType.Core; newShip.currentSectorNumber = sector.sectorNumber;
            newShip.piloted = true;
            newShip.currentPortID = 0;
            newShip.portCount = 0;
            newShip.currentPlanetID = 0;
            newShip.landingCount = 0;
            newShip.killCount = 0;
            newShip.password = Guid.NewGuid().ToString("N");
            newShip.credits = rnd.Next(20000);
            newShip.originalOwnerName = player.playerName;
            newShip.hasAlienTradeGood = true;

            double fillPct = alienClass.isAggressive ? .5 : alienClass.isPassive ? .1 : .25;

            double ringPct = (sector.ring * 1.0) / (galaxy.maxRings * 1.0);
            if (ringPct <= .33)
            {
                fillPct *= .5;
            }
            else if (ringPct >= .66)
            {
                fillPct *= 2;
            }

            fillPct += (.025 * galaxy.age);

            if (pveThreatLevel == 1)
            {
                fillPct *= 1.15;
            }
            else if (pveThreatLevel >= 2)
            {
                fillPct *= 1.30;
            }

            if (fillPct > 1.0)
            {
                fillPct = 1.0;
            }

            newShip.fighters = Convert.ToInt32(rnd.Next(shipClass.maxFighters) * fillPct) + Convert.ToInt32(shipClass.maxFighters * fillPct);
            newShip.shields = Convert.ToInt32(rnd.Next(shipClass.maxShields) * fillPct) + Convert.ToInt32(shipClass.maxShields * fillPct);

            if (newShip.fighters > shipClass.maxFighters)
            {
                newShip.fighters = shipClass.maxFighters;
            }

            if (newShip.shields > shipClass.maxShields)
            {
                newShip.shields = shipClass.maxShields;
            }

            Ship.SaveShip(newShip);

            Inventory inv = Inventory.CreateInventory("itemEscapePod", galaxy.galaxyID, newShip.shipID, 0, 0, player.playerID, "", false);
            inv.count = 1;
            Inventory.SaveInventory(inv);
            newShip.inventory.Add(inv);

            return newShip;
        }

        public AlienClass GetRandomAlienClass(long galaxyID)
        {
            AlienClass alienClass = null;



            return alienClass;
        }

        public List<Ship> GetAlienShips(long galaxyID, bool excludeTerritoryShips)
        {
            List<Ship> ships = new List<Ship>();

            DataTable dt = db.ExecuteStoredProcedure("GetAlienShips", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@ExcludeTerritoryShips", excludeTerritoryShips },
            });

            foreach (DataRow dr in dt.Rows)
            {
                Ship ship = Ship.LoadShip(dr);
                ships.Add(ship);
            }

            return ships;
        }

        public String AlienTradeGoodPurchased(long galaxyID, int playerShipID, long alienShipID, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                string replayResponse = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, playerShipID);

                    if (playerShip != null && playerShip.owningPlayerID == player.playerID)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "ALIEN_TRADE_GOOD_PURCHASED", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        Ship alienShip = LoadLockedShip(connection, transaction, galaxyID, alienShipID);

                        if (alienShip != null && (alienShip.Location == playerShip.Location))
                        {
                            alienShip.hasAlienTradeGood = false;
                            alienShip.credits += 10000;
                            Ship.SaveShip(alienShip, connection, transaction);
                            localResponse = ProtocolCodes.SUCCESS;
                        }

                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    }
                    return localResponse;
                });
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public AlienClass GetAlienClassForTradeGood(long galaxyID, String itemKey)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            AlienClass ac = gc.alienClasses[itemKey.Replace("tradegood", "").ToLower()];

            return ac;
        }

        public String GetTradeGoodNameForTradeGoodItemKey(long galaxyID, String itemKey)
        {
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);

            AlienClass ac = gc.alienClasses[itemKey.Replace("tradegood", "").ToLower()];

            return ac.artifactName;
        }
    }
}
