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
using System.Data.SqlClient;

namespace Sectorum.Services
{
    public class ShipInventoryService : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public ShipInventoryService(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public static bool CanPlayerTransferFromShip(Player player, Ship ship)
        {
            if (player == null || ship == null)
            {
                return false;
            }

            return ship.owningPlayerID == player.playerID
                || (ship.owningCorporationID > 0 && ship.owningCorporationID == player.corporationID);
        }

        public String TransferInventoryBetweenShips(long galaxyID, long fromShipID, long toShipID, long toPlayerID, String itemKey, int amountToTransfer, SectorumUser user, RequestIdentity identity = null, long sourceInventoryID = 0)
        {
            string response = ProtocolCodes.FAILURE;
            string replayResponse = null;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            EconomicRequestClaim existingRequest = player == null ? null : EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "TRANSFER_INVENTORY_BETWEEN_SHIPS", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }

            response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player?.playerID ?? 0, "TRANSFER_INVENTORY_BETWEEN_SHIPS", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE;
                }

                string localResponse = TransferInventoryBetweenShipsLocked(galaxyID, fromShipID, toShipID, toPlayerID, itemKey, amountToTransfer, user, sourceInventoryID, connection, transaction);
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player?.playerID ?? 0, identity, localResponse);
                return localResponse;
            });
            return replayResponse ?? response;
        }

        private String TransferInventoryBetweenShipsLocked(long galaxyID, long fromShipID, long toShipID, long toPlayerID, String itemKey, int amountToTransfer, SectorumUser user, long sourceInventoryID, SqlConnection connection, SqlTransaction transaction)
        {
            if (fromShipID <= 0 || toShipID <= 0 || fromShipID == toShipID || amountToTransfer <= 0)
            {
                return ProtocolCodes.INVALID_TRANSFER;
            }

            // Hold both hull rows and their inventory range until every debit and
            // credit is persisted. This prevents concurrent transfers from using
            // the same pre-transfer cargo or credit balance.
            db.ExecuteSQL(connection, transaction, @"
SELECT ShipID FROM Ship WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
WHERE GalaxyID = @GalaxyID AND ShipID IN (@FromShipID, @ToShipID);
SELECT InventoryID FROM Inventory WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
WHERE GalaxyID = @GalaxyID AND ShipID IN (@FromShipID, @ToShipID);", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@FromShipID", fromShipID },
                { "@ToShipID", toShipID },
            });

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship fromShip = player.GetShip(fromShipID);
                if (fromShip == null)
                {
                    fromShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, fromShipID, "", connection, transaction);
                    if (CanPlayerTransferFromShip(player, fromShip))
                    {
                        galaxyManager.shipOps.LoadInventoryForShip(fromShip, connection, transaction);

                        if (fromShip.owningPlayerID == player.playerID)
                        {
                            player.ships[fromShip.shipID] = fromShip;
                        }
                    }
                }

                if (CanPlayerTransferFromShip(player, fromShip))
                {
                    Player toPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, toPlayerID); // get the player from the ship database object
                    if (toPlayer == null)
                    {
                        return ProtocolCodes.INVALID_TRANSFER;
                    }

                    Ship toShip = toPlayer.GetShip(toShipID); // switch to the cached version of the ship
                    if (toShip == null)
                    {
                        toShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, toShipID, "", connection, transaction);
                    }

                    if (toShip == null)
                    {
                        return ProtocolCodes.INVALID_TRANSFER;
                    }

                    toShip.EnsureValidShipClass();

                    if ((fromShip.Location == toShip.Location)
                        && fromShip.currentPortID == toShip.currentPortID
                        && fromShip.currentPlanetID == toShip.currentPlanetID
                        && !toShip.cloaked)
                    {
                        if (fromShip.owningCorporationID > 0 && !string.IsNullOrEmpty(fromShip.password) && fromShip.shipID != player.currentShipID && fromShip.owningCorporationID != player.corporationID)
                        {
                            return ProtocolCodes.INVALID_TRANSFER;
                        }
                        if (toShip.owningCorporationID > 0 && !string.IsNullOrEmpty(toShip.password) && toShip.shipID != player.currentShipID && toShip.owningCorporationID != player.corporationID)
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

                            if (sourceInventoryID > 0)
                            {
                                Inventory sourceInventory = fromShip.GetInventoryItemByID(sourceInventoryID);
                                fromShipHasInventory = sourceInventory != null && String.Equals(sourceInventory.itemKey, itemKey, StringComparison.OrdinalIgnoreCase) && sourceInventory.count >= amountToTransfer;
                            }
                            else
                            {
                                fromShipHasInventory = fromShip.GetInventoryCount(itemKey, false) >= amountToTransfer;
                            }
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
                                Inventory fromInv = sourceInventoryID > 0 ? fromShip.GetInventoryItemByID(sourceInventoryID) : fromShip.GetInventory(itemKey, false);
                                if (fromInv == null || !String.Equals(fromInv.itemKey, itemKey, StringComparison.OrdinalIgnoreCase) || fromInv.count < amountToTransfer)
                                {
                                    return "0";
                                }

                                fromInv.count -= amountToTransfer;
                                if (fromInv.count == 0)
                                {
                                    fromShip.RemoveInventory(fromInv.inventoryID);
                                    Inventory.DeleteInventory(fromInv.inventoryID, connection, transaction);
                                }
                                else
                                {
                                    Inventory.SaveInventory(fromInv, connection, transaction);
                                }

                                Inventory toInv = null;
                                if (!itemKey.ToLower().StartsWith("crew"))
                                {
                                    toInv = toShip.GetInventory(itemKey, false);
                                }

                                if (toInv != null)
                                {
                                    toInv.count += amountToTransfer;
                                    Inventory.SaveInventory(toInv, connection, transaction);
                                }
                                else
                                {
                                    toInv = Inventory.CreateInventory(itemKey, galaxyID, toShip.shipID, 0, 0, toShip.owningPlayerID, fromInv.itemDetails, false);
                                    toInv.count = amountToTransfer;
                                    Inventory.SaveInventory(toInv, connection, transaction);
                                    toShip.inventory.Add(toInv);
                                }
                                invID = toInv.inventoryID;
                            }

                            Ship.SaveShip(fromShip, connection, transaction);
                            Ship.SaveShip(toShip, connection, transaction);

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

            return "0";
        }

        public String JettisonCargo(long galaxyID, long shipID, int sectorNumber, String itemKey, int invID, int amount, SectorumUser user, RequestIdentity identity = null)
        {
            if (amount <= 0)
            {
                return ProtocolCodes.INVALID_TRANSFER;
            }

            string replayResponse = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = "0";

                Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
                Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
                Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

                if (player != null && sector != null)
                {
                    Ship ship = player.GetShip(shipID);
                    if (ship == null)
                    {
                        ship = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, shipID, "");
                    }

                    if (ship != null && (ship.Location.IsInCore && ship.currentSectorNumber == sector.sectorNumber) && !sector.IsImperialSpace && !sector.safeZone)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "JETTISON_CARGO", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        if (invID > 0)
                        {
                            Inventory inv = ship.GetInventoryItemByID(invID);

                            if (inv != null)
                            {
                                inv.count -= amount;
                                if (inv.count <= 0)
                                {
                                    ship.RemoveInventory(invID);
                                    db.ExecuteNonQuery(connection, transaction, "DELETE FROM Inventory WHERE InventoryID = @InventoryID;", new Dictionary<string, object> { { "@InventoryID", invID } });
                                }
                                else
                                {
                                    Inventory.SaveInventory(inv, connection, transaction);
                                }

                                localResponse = "1";
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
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
                                Player.SavePlayer(player, connection, transaction);

                                Ship.SaveShip(ship, connection, transaction);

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

                                localResponse = "1" + Constants.TW_SEPARATOR + selectedMessage;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            Ship.SaveShip(ship, connection, transaction);

                            localResponse = "1";
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                }

                return localResponse;
            });
            return replayResponse ?? response;
        }

        public String BuyShipInventoryItem(long galaxyID, long shipID, int sectorNumber, String itemKey, int amountToBuy, SectorumUser user, RequestIdentity identity = null)
        {
            // Alien trade-good prices are game rules, not client input. The
            // legacy client still supplies a displayed price for compatibility,
            // but it is deliberately ignored.
            const int AlienTradeGoodBuyPrice = 10000;
            if (amountToBuy <= 0 || amountToBuy > 100)
            {
                return ProtocolCodes.INVALID_TRANSFER;
            }
            long authoritativePrice = (long)AlienTradeGoodBuyPrice * amountToBuy;

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = "0";

                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (ship != null && player.currentShipID == shipID && (ship.Location.IsInCore && ship.currentSectorNumber == sectorNumber))
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "BUY_SHIP_INVENTORY_ITEM", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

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
                                            if (sector.HasAlienPresence(alienClass, connection, transaction))
                                            {
                                                Inventory inv = ship.GetInventory(itemKey, false);

                                                if (inv != null)
                                                {
                                                    inv.count += amountToBuy;
                                                    Inventory.SaveInventory(inv, connection, transaction);
                                                }
                                                else
                                                {
                                                    inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                                                    inv.count = amountToBuy;
                                                    Inventory.SaveInventory(inv, connection, transaction);
                                                    ship.inventory.Add(inv);
                                                }

                                                ship.credits -= authoritativePrice;
                                                Ship.SaveShip(ship, connection, transaction);
                                                committedShip = ship;

                                                localResponse = inv.inventoryID.ToString();
                                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                                return localResponse;
                                            }
                                        }
                                    }
                                }
                            }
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

            return "0";
        }

        public String SellShipInventoryItem(long galaxyID, long shipID, long inventoryID, int sellPrice, int amountToSell, SectorumUser user, RequestIdentity identity = null)
        {
            const int AlienTradeGoodSellPrice = 25000;
            if (amountToSell <= 0 || amountToSell > 100)
            {
                return ProtocolCodes.INVALID_TRANSFER;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                string replayResponse = null;
                Ship committedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = "0";

                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (ship != null && player.currentShipID == shipID)
                    {
                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, player.playerID, "SELL_SHIP_INVENTORY_ITEM", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        Inventory inv = ship.GetInventoryItemByID(inventoryID);

                        if (inv != null)
                        {
                            amountToSell = amountToSell > inv.count ? inv.count : amountToSell;

                            if (inv.itemKey.StartsWith("tradegood"))
                            {
                                String alienClassKey = inv.itemKey.Replace("tradegood", "");
                                int? remaining = galaxyManager.alienRelationshipService.ReduceDebt(player, alienClassKey, 1, connection, transaction);

                                if (remaining == null || remaining == 0)
                                {
                                    if (galaxyManager.alienRelationshipService.AddTradeAlly(player, alienClassKey))
                                    {
                                        Player.SavePlayer(player, connection, transaction);
                                    }
                                }
                            }

                            inv.count -= amountToSell;

                            if (inv.count == 0)
                            {
                                ship.RemoveInventory(inventoryID);
                                db.ExecuteNonQuery(connection, transaction, "DELETE FROM Inventory WHERE InventoryID = @InventoryID;", new Dictionary<string, object> { { "@InventoryID", inventoryID } });
                            }
                            else
                            {
                                Inventory.SaveInventory(inv, connection, transaction);
                            }

                            ship.credits += (long)AlienTradeGoodSellPrice * amountToSell;

                            Ship.SaveShip(ship, connection, transaction);
                            committedShip = ship;

                            localResponse = "1";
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

            return "0";
        }
    }
}
