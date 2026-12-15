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
    public class ShipDeploymentService : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public ShipDeploymentService(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public String DeployMines(long galaxyID, long playerID, int sectorNumber, long shipID, String itemKey, int deployCount, String ownership, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null && sector.territoryID != 1)
            {
                string replayResponse = null;
                Ship committedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (ship != null && player.currentShipID == ship.shipID)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "DEPLOY_MINES", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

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
                            localResponse = "SECTORMAXREACHED";
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        if (ship.GetInventoryCount(itemKey, false) < deployCount)
                        {
                            localResponse = ProtocolCodes.NOT_ENOUGH_MINES;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        if (player.turnsLeft < turnsNeeded)
                        {
                            localResponse = ProtocolCodes.NOT_ENOUGH_TURNS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        if (sector.IsImperialSpace || sector.safeZone ||
                            sector.portType == Constants.PORT_TYPE_REPO_DEPOT ||
                            sector.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE ||
                            sector.portType == Constants.PORT_TYPE_VOID_MARKET ||
                            sector.portType == Constants.PORT_TYPE_CLASS_0)
                        {
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        foreach (SectorItem existingSi in sector.Mines)
                        {
                            if (itemKey == "itemSentryMine")
                            {
                                if (existingSi.owningPlayerID != player.playerID && existingSi.itemKey == itemKey)
                                {
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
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

                        SectorItem.SaveSectorItem(si, connection, transaction);

                        if (!usedExisting)
                        {
                            sector.sectorItems.Add(si);
                        }

                        ship.SpendInventoryByKey(itemKey, finalAmountToDeploy, connection, transaction);

                        player.turnsLeft -= turnsNeeded;
                        Player.SavePlayer(player, connection, transaction);
                        committedShip = ship;

                        localResponse = si.sectorItemID.ToString();
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " deploys mines!");
                        return localResponse;
                    }
                    return localResponse;
                });
                if (replayResponse == null && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String RecoverMines(long galaxyID, long playerID, int sectorNumber, long shipID, long sectorItemID, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (ship != null && player.currentShipID == ship.shipID)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "RECOVER_MINES", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        SectorItem si = sector.GetSectorItem(sectorItemID);

                        if (si != null)
                        {
                            if (si.itemData == "personal" && si.owningPlayerID != playerID)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (si.itemData == "corporate" && si.owningCorporationID != player.corporationID)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (player.turnsLeft < galaxy.GetIntProperty("turnsToRecoverMines"))
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            int minesOnBoard = si.itemKey == "itemSentryMine" ? ship.GetInventoryCount("itemSentryMine", false) : ship.GetInventoryCount("itemTrackingMine", false);

                            int freeSlots = ship.shipClass.maxMines - minesOnBoard;

                            if (freeSlots == 0)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            int amountToRecover = si.itemCount > freeSlots ? freeSlots : si.itemCount;

                            Inventory inv = ship.GetInventory(si.itemKey, false);
                            if (inv != null)
                            { // we already have some of this item on the ship
                                si.itemCount -= amountToRecover;
                                inv.count += amountToRecover;
                                Inventory.SaveInventory(inv, connection, transaction);
                            }
                            else
                            {
                                si.itemCount -= amountToRecover;
                                inv = Inventory.CreateInventory(si.itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                                inv.count = amountToRecover;
                                Inventory.SaveInventory(inv, connection, transaction);
                                ship.inventory.Add(inv);
                            }

                            if (si.itemCount == 0)
                            {
                                sector.RemoveSectorItem(si.sectorItemID);
                                db.ExecuteNonQuery(connection, transaction, "DELETE FROM SectorItem WHERE SectorItemID = @SectorItemID;", new Dictionary<string, object> { { "@SectorItemID", si.sectorItemID } });
                            }
                            else
                            {
                                SectorItem.SaveSectorItem(si, connection, transaction);
                            }

                            committedShip = ship;

                            localResponse = inv.inventoryID.ToString();
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeployFighters(long galaxyID, long playerID, int sectorNumber, long shipID, String itemKey, int deployCount, String ownership, String mode, SectorumUser user, RequestIdentity identity = null)
        {
            if (deployCount <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null && sector.territoryID != 1)
            {
                string replayResponse = null;
                Ship committedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (ship != null && player.currentShipID == ship.shipID)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "DEPLOY_FIGHTERS", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        int turnsNeeded = galaxy.GetIntProperty("turnsToDeployFighters");

                        if (ship.fighters < deployCount)
                        {
                            localResponse = ProtocolCodes.NOT_ENOUGH_FIGHTERS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        if (player.turnsLeft < turnsNeeded)
                        {
                            localResponse = ProtocolCodes.NOT_ENOUGH_TURNS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        if (sector.IsImperialSpace || sector.safeZone ||
                            sector.portType == Constants.PORT_TYPE_REPO_DEPOT ||
                            sector.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE ||
                            sector.portType == Constants.PORT_TYPE_VOID_MARKET ||
                            sector.portType == Constants.PORT_TYPE_CLASS_0)
                        {
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        foreach (SectorItem existingSi in sector.Fighters)
                        {
                            bool isOwner = existingSi.owningPlayerID == player.playerID;
                            bool isCorpOwner = existingSi.owningCorporationID > 0 && player.corporationID > 0 && existingSi.owningCorporationID == player.corporationID;
                            if (!isOwner && !isCorpOwner)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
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

                        SectorItem.SaveSectorItem(si, connection, transaction);

                        if (!usedExisting)
                        {
                            sector.sectorItems.Add(si);
                        }

                        ship.fighters -= deployCount;
                        Ship.SaveShip(ship, connection, transaction);

                        player.turnsLeft -= turnsNeeded;
                        Player.SavePlayer(player, connection, transaction);
                        committedShip = ship;

                        localResponse = si.sectorItemID.ToString();
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " deploys fighters!");
                        return localResponse;
                    }
                    return localResponse;
                });
                if (replayResponse == null && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String RecoverFighters(long galaxyID, long playerID, int sectorNumber, long shipID, long sectorItemID, int cnt, SectorumUser user, RequestIdentity identity = null)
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
                string replayResponse = null;
                Ship committedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (ship != null && player.currentShipID == ship.shipID)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "RECOVER_FIGHTERS", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        SectorItem si = sector.GetSectorItem(sectorItemID);

                        if (si != null)
                        {
                            if (si.itemData.StartsWith("personal") && si.owningPlayerID != playerID)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (si.itemData.StartsWith("corporate") && si.owningCorporationID != player.corporationID)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (player.turnsLeft < galaxy.GetIntProperty("turnsToRecoverFighters"))
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (si.itemKey != "fighters")
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (ship.fighters + cnt > ship.shipClass.maxFighters || cnt > si.itemCount)
                            {
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            ship.fighters += cnt;
                            player.turnsLeft -= galaxy.GetIntProperty("turnsToRecoverFighters");


                            si.itemCount -= cnt;

                            if (si.itemCount == 0)
                            {
                                sector.RemoveSectorItem(si.sectorItemID);
                                db.ExecuteNonQuery(connection, transaction, "DELETE FROM SectorItem WHERE SectorItemID = @SectorItemID;", new Dictionary<string, object> { { "@SectorItemID", si.sectorItemID } });
                            }
                            else
                            {
                                SectorItem.SaveSectorItem(si, connection, transaction);
                            }

                            Ship.SaveShip(ship, connection, transaction);
                            Player.SavePlayer(player, connection, transaction);
                            committedShip = ship;

                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                }
                return replayResponse ?? response;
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
    }
}
