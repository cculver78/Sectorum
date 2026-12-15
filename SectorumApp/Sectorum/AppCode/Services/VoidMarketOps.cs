using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using Newtonsoft.Json;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class VoidMarketOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public VoidMarketOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public String GetMarketData(long galaxyID, long shipID, int sectorNumber, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {

                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == ship.currentPortID && sector.port.portType == Constants.PORT_TYPE_VOID_MARKET)
                    {
                        if (player.alignment > Constants.VOID_MARKET_ALIGNMENT_THRESHOLD)
                        {
                            return "WRONG_FREQUENCY";
                        }

                        // Get listings for this port that are active
                        List<Dictionary<string, object>> listings = new List<Dictionary<string, object>>();
                        DataTable ldt = db.ExecuteSQL($"SELECT * FROM VoidMarketListing WHERE GalaxyID={galaxyID} AND PortID={sector.portID} AND Status='ACTIVE'");
                        foreach(DataRow row in ldt.Rows)
                        {
                            Dictionary<string, object> l = new Dictionary<string, object>();
                            l["listingID"] = Convert.ToInt64(row["ListingID"]);
                            l["sellerID"] = Convert.ToInt64(row["SellerID"]);
                            l["sellerName"] = row["SellerName"].ToString();
                            l["itemID"] = row["ItemID"].ToString();
                            l["itemName"] = row["ItemName"].ToString();
                            l["itemType"] = row["ItemType"].ToString();
                            l["quantity"] = Convert.ToInt32(row["Quantity"]);
                            l["priceCredits"] = Convert.ToInt64(row["PriceCredits"]);
                            l["feeRate"] = Convert.ToDouble(row["FeeRate"]);
                            l["createdAt"] = Convert.ToDateTime(row["CreatedAt"]);
                            listings.Add(l);
                        }

                        // Get payouts for this player
                        List<Dictionary<string, object>> payouts = new List<Dictionary<string, object>>();
                        DataTable pdt = db.ExecuteSQL($"SELECT * FROM VoidMarketPayout WHERE GalaxyID={galaxyID} AND SellerID={player.playerID} AND Status='PENDING'");
                        foreach(DataRow row in pdt.Rows)
                        {
                            Dictionary<string, object> p = new Dictionary<string, object>();
                            p["payoutID"] = Convert.ToInt64(row["PayoutID"]);
                            p["netPayoutCredits"] = Convert.ToInt64(row["NetPayoutCredits"]);
                            p["createdAt"] = Convert.ToDateTime(row["CreatedAt"]);
                            payouts.Add(p);
                        }

                        // Get recent tips
                        List<Dictionary<string, object>> tips = new List<Dictionary<string, object>>();
                        DataTable tdt = db.ExecuteSQL($"SELECT TOP {Constants.VOID_MARKET_TIP_BOARD_LIMIT} * FROM VoidMarketTip WHERE GalaxyID={galaxyID} AND PortID={sector.portID} ORDER BY CreatedAt DESC");
                        foreach(DataRow row in tdt.Rows)
                        {
                            Dictionary<string, object> t = new Dictionary<string, object>();
                            t["authorName"] = Convert.ToBoolean(row["IsAnonymous"]) ? "Anonymous" : row["AuthorName"].ToString();
                            t["message"] = row["Message"].ToString();
                            t["createdAt"] = Convert.ToDateTime(row["CreatedAt"]);
                            tips.Add(t);
                        }

                        Dictionary<string, object> result = new Dictionary<string, object>();
                        result["listings"] = listings;
                        result["payouts"] = payouts;
                        result["tips"] = tips;
                        result["feeRate"] = Constants.VOID_MARKET_FEE_RATE;

                        return JsonConvert.SerializeObject(result);
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String CreateListing(long galaxyID, long shipID, int sectorNumber, long inventoryID, int quantity, long price, SectorumUser user, RequestIdentity identity = null)
        {
            if (quantity <= 0 || quantity > 100
                || price < Constants.VOID_MARKET_MIN_PRICE
                || price > Constants.VOID_MARKET_MAX_PRICE)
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
                string listedItemName = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, sector.portID, shipID, player.playerID, sectorNumber);
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                    Port port = LoadLockedPort(connection, transaction, galaxyID, sector.portID);
                    if (lockedPlayer == null || ship == null || port == null
                        || lockedPlayer.currentShipID != shipID
                        || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                        || ship.owningPlayerID != lockedPlayer.playerID
                        || ship.currentPortID != port.portID
                        || port.sectorNumber != sectorNumber
                        || port.portType != Constants.PORT_TYPE_VOID_MARKET)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "VOID_MARKET_CREATE_LISTING", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (lockedPlayer.alignment <= Constants.VOID_MARKET_ALIGNMENT_THRESHOLD)
                    {
                        Inventory inv = ship.inventory.FirstOrDefault(i => i.inventoryID == inventoryID);
                        if (inv != null && inv.count >= quantity)
                        {
                            // Deduct from inventory
                            inv.decrementCount(quantity);
                            if (inv.TotalCount == 0)
                            {
                                Inventory.DeleteInventory(inv.inventoryID, connection, transaction);
                                ship.RemoveInventory(inv.inventoryID);
                            }
                            else
                            {
                                Inventory.SaveInventory(inv, connection, transaction);
                            }

                            string itemName = inv.itemKey;
                            // Better names if applicable
                            if (Constants.ARTIFACT_SELL_PRICES.ContainsKey(inv.itemKey)) {
                                itemName = "Artifact: " + inv.itemKey.Replace("artifact", "");
                            }

                            // Create listing
                            Dictionary<string, object> args = new Dictionary<string, object>
                            {
                                { "GalaxyID", galaxyID },
                                { "PortID", port.portID },
                                { "SellerID", lockedPlayer.playerID },
                                { "SellerName", lockedPlayer.playerName },
                                { "ItemID", inv.itemKey },
                                { "ItemName", itemName },
                                { "ItemType", "Inventory" },
                                { "Quantity", quantity },
                                { "PriceCredits", price },
                                { "FeeRate", Constants.VOID_MARKET_FEE_RATE },
                                { "Status", "ACTIVE" },
                                { "CreatedAt", DateTime.Now }
                            };

                            db.ExecuteNonQuery(connection, transaction, $"INSERT INTO VoidMarketListing (GalaxyID, PortID, SellerID, SellerName, ItemID, ItemName, ItemType, Quantity, PriceCredits, FeeRate, Status, CreatedAt) VALUES (@GalaxyID, @PortID, @SellerID, @SellerName, @ItemID, @ItemName, @ItemType, @Quantity, @PriceCredits, @FeeRate, @Status, @CreatedAt)", args);

                            committedShip = ship;
                            listedItemName = itemName;
                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null && response == ProtocolCodes.SUCCESS && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, $"{player.playerName} listed {quantity} {listedItemName} at the Void Market.");
                }
                return replayResponse ?? response;
            }
            return ProtocolCodes.FAILURE;
        }

        public String PurchaseListing(long galaxyID, long shipID, int sectorNumber, long listingID, SectorumUser user, RequestIdentity identity = null)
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
                    LockEconomicRows(connection, transaction, galaxyID, sector.portID, shipID, player.playerID, sectorNumber);

                    db.ExecuteSQL(connection, transaction, @"
                        SELECT ListingID FROM VoidMarketListing WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND ListingID = @ListingID;", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@ListingID", listingID },
                    });

                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                    Port port = LoadLockedPort(connection, transaction, galaxyID, sector.portID);
                    if (lockedPlayer == null || ship == null || port == null
                        || lockedPlayer.currentShipID != shipID
                        || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                        || ship.owningPlayerID != lockedPlayer.playerID
                        || ship.currentPortID != port.portID
                        || port.sectorNumber != sectorNumber
                        || port.portType != Constants.PORT_TYPE_VOID_MARKET)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "VOID_MARKET_PURCHASE_LISTING", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (lockedPlayer.alignment <= Constants.VOID_MARKET_ALIGNMENT_THRESHOLD)
                    {
                        DataTable ldt = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM VoidMarketListing WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PortID = @PortID AND ListingID = @ListingID AND Status = 'ACTIVE';", new Dictionary<string, object>
                        {
                            { "@GalaxyID", galaxyID },
                            { "@PortID", port.portID },
                            { "@ListingID", listingID }
                        });
                        if (ldt.Rows.Count > 0)
                        {
                            DataRow row = ldt.Rows[0];
                            long sellerID = Convert.ToInt64(row["SellerID"]);
                            if (sellerID == lockedPlayer.playerID)
                            {
                                localResponse = "CANNOT_BUY_OWN"; // Anti-money laundering
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            long price = Convert.ToInt64(row["PriceCredits"]);
                            string itemKey = row["ItemID"].ToString();
                            int quantity = Convert.ToInt32(row["Quantity"]);
                            int itemMaximum = ship.shipClass.GetInventoryItemMax(itemKey);
                            bool hasCapacity = quantity > 0
                                && ship.shipClass.IsShipClassAllowedToHaveItem(itemKey)
                                && (itemMaximum == 0 || checked(ship.GetInventoryCount(itemKey, true) + quantity) <= itemMaximum);
                            if (!hasCapacity)
                            {
                                localResponse = ProtocolCodes.INVALID_ITEM_FOR_CLASS;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            if (price > 0 && ship.credits >= price)
                            {
                                ship.credits = checked(ship.credits - price);
                                Ship.SaveShip(ship, connection, transaction);

                                // Update listing
                                Dictionary<string, object> uArgs = new Dictionary<string, object> {
                                    { "ListingID", listingID },
                                    { "BuyerID", lockedPlayer.playerID },
                                    { "BuyerName", lockedPlayer.playerName },
                                    { "SoldAt", DateTime.Now }
                                };
                                db.ExecuteNonQuery(connection, transaction, $"UPDATE VoidMarketListing SET Status='SOLD', BuyerID=@BuyerID, BuyerName=@BuyerName, SoldAt=@SoldAt WHERE ListingID=@ListingID", uArgs);

                                // Create payout
                                double feeRate = Convert.ToDouble(row["FeeRate"]);
                                long feeCredits = Convert.ToInt64(price * feeRate);
                                long netPayout = price - feeCredits;

                                Dictionary<string, object> pArgs = new Dictionary<string, object> {
                                    { "GalaxyID", galaxyID },
                                    { "ListingID", listingID },
                                    { "SellerID", sellerID },
                                    { "BuyerID", lockedPlayer.playerID },
                                    { "GrossPriceCredits", price },
                                    { "FeeCredits", feeCredits },
                                    { "NetPayoutCredits", netPayout },
                                    { "Status", "PENDING" },
                                    { "CreatedAt", DateTime.Now }
                                };
                                db.ExecuteNonQuery(connection, transaction, $"INSERT INTO VoidMarketPayout (GalaxyID, ListingID, SellerID, BuyerID, GrossPriceCredits, FeeCredits, NetPayoutCredits, Status, CreatedAt) VALUES (@GalaxyID, @ListingID, @SellerID, @BuyerID, @GrossPriceCredits, @FeeCredits, @NetPayoutCredits, @Status, @CreatedAt)", pArgs);

                                // Give item to buyer
                                // Check if player already has an inventory slot for this
                                Inventory existingInv = ship.inventory.FirstOrDefault(i => i.itemKey == itemKey);
                                if (existingInv != null)
                                {
                                    existingInv.count = checked(existingInv.count + quantity);
                                    Inventory.SaveInventory(existingInv, connection, transaction);
                                }
                                else
                                {
                                    Inventory inv = Inventory.CreateInventory(itemKey, galaxyID, ship.shipID, 0, 0, lockedPlayer.playerID, "", false);
                                    inv.count = quantity;
                                    Inventory.SaveInventory(inv, connection, transaction);
                                    ship.inventory.Add(inv);
                                }

                                committedShip = ship;
                                localResponse = ProtocolCodes.SUCCESS;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                            else
                            {
                                localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null && response == ProtocolCodes.SUCCESS && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                }
                return replayResponse ?? response;
            }
            return ProtocolCodes.FAILURE;
        }

        public String CollectPayouts(long galaxyID, long shipID, int sectorNumber, SectorumUser user, RequestIdentity identity = null)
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
                    LockEconomicRows(connection, transaction, galaxyID, sector.portID, shipID, player.playerID, sectorNumber);

                    db.ExecuteSQL(connection, transaction, @"
                        SELECT PayoutID FROM VoidMarketPayout WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND SellerID = @PlayerID AND Status='PENDING';", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@PlayerID", player.playerID },
                    });

                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                    Port port = LoadLockedPort(connection, transaction, galaxyID, sector.portID);
                    if (lockedPlayer == null || ship == null || port == null
                        || lockedPlayer.currentShipID != shipID
                        || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                        || ship.owningPlayerID != lockedPlayer.playerID
                        || ship.currentPortID != port.portID
                        || port.sectorNumber != sectorNumber
                        || port.portType != Constants.PORT_TYPE_VOID_MARKET)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "VOID_MARKET_COLLECT_PAYOUTS", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (lockedPlayer.alignment <= Constants.VOID_MARKET_ALIGNMENT_THRESHOLD)
                    {
                        DataTable pdt = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM VoidMarketPayout WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND SellerID = @PlayerID AND Status = 'PENDING';", new Dictionary<string, object>
                        {
                            { "@GalaxyID", galaxyID },
                            { "@PlayerID", lockedPlayer.playerID }
                        });
                        long totalPayout = 0;
                        foreach(DataRow row in pdt.Rows)
                        {
                            totalPayout = checked(totalPayout + Convert.ToInt64(row["NetPayoutCredits"]));
                        }

                        if (totalPayout > 0)
                        {
                            ship.credits = checked(ship.credits + totalPayout);
                            Ship.SaveShip(ship, connection, transaction);
                            committedShip = ship;

                            Dictionary<string, object> args = new Dictionary<string, object> {
                                { "GalaxyID", galaxyID },
                                { "SellerID", player.playerID },
                                { "CollectedAt", DateTime.Now }
                            };
                            db.ExecuteNonQuery(connection, transaction, $"UPDATE VoidMarketPayout SET Status='COLLECTED', CollectedAt=@CollectedAt WHERE GalaxyID=@GalaxyID AND SellerID=@SellerID AND Status='PENDING'", args);

                            localResponse = ProtocolCodes.SUCCESS + "|" + totalPayout.ToString();
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                        else
                        {
                            localResponse = ProtocolCodes.SUCCESS + "|0"; // It's fine if there are 0, just return success
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                if (replayResponse == null && response.StartsWith(ProtocolCodes.SUCCESS + "|", StringComparison.Ordinal) && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                }
                return replayResponse ?? response;
            }
            return ProtocolCodes.FAILURE;
        }

        public String LeaveTip(long galaxyID, long shipID, int sectorNumber, string message, bool isAnonymous, SectorumUser user, RequestIdentity identity = null)
        {
            message = (message ?? "").Trim();
            if (message.Length == 0)
            {
                return ProtocolCodes.FAILURE;
            }
            if (message.Length > Constants.VOID_MARKET_TIP_MAX_LENGTH)
            {
                message = message.Substring(0, Constants.VOID_MARKET_TIP_MAX_LENGTH);
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            if (player == null || sector == null)
            {
                return ProtocolCodes.FAILURE;
            }

            string replayResponse = null;
            Ship committedShip = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, sector.portID, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port port = LoadLockedPort(connection, transaction, galaxyID, sector.portID);
                if (lockedPlayer == null || ship == null || port == null
                    || lockedPlayer.currentShipID != shipID
                    || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                    || ship.owningPlayerID != lockedPlayer.playerID
                    || ship.currentPortID != port.portID
                    || port.sectorNumber != sectorNumber
                    || port.portType != Constants.PORT_TYPE_VOID_MARKET
                    || lockedPlayer.alignment > Constants.VOID_MARKET_ALIGNMENT_THRESHOLD)
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, lockedPlayer.playerID, "VOID_MARKET_LEAVE_TIP", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }
                if (ship.credits < Constants.VOID_MARKET_TIP_FEE)
                {
                    return ProtocolCodes.NOT_ENOUGH_CREDITS;
                }

                db.ExecuteNonQuery(connection, transaction, @"
INSERT INTO VoidMarketTip (GalaxyID, PortID, AuthorID, AuthorName, Message, IsAnonymous, CreatedAt)
VALUES (@GalaxyID, @PortID, @AuthorID, @AuthorName, @Message, @IsAnonymous, SYSUTCDATETIME());", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@PortID", port.portID },
                    { "@AuthorID", lockedPlayer.playerID },
                    { "@AuthorName", lockedPlayer.playerName },
                    { "@Message", message },
                    { "@IsAnonymous", isAnonymous }
                });
                ship.credits = checked(ship.credits - Constants.VOID_MARKET_TIP_FEE);
                Ship.SaveShip(ship, connection, transaction);
                committedShip = ship;
                localResponse = ProtocolCodes.SUCCESS;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && response == ProtocolCodes.SUCCESS && committedShip != null)
            {
                player.ships[committedShip.shipID] = committedShip;
            }
            return replayResponse ?? response;
        }
    }
}
