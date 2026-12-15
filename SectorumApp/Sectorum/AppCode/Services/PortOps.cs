using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using Sectorum.Casino;
using Sectorum;

namespace Sectorum.Services
{
    public class PortOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public PortOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        private HashSet<String> GetUsedPortNames(long galaxyID)
        {
            HashSet<String> usedNames = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

            DataTable dt = db.ExecuteSQL("SELECT PortName FROM Port WHERE GalaxyID = @GalaxyID", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID }
            });

            foreach (DataRow row in dt.Rows)
            {
                usedNames.Add(row["PortName"].ToString());
            }

            return usedNames;
        }

        private class GoodsPriceInfo
        {
            public int quantityOnPort;
            public int portPrice;
            public bool shipHasRoom;
            public int marketType;
            public int maxGoodsAllowed;
        }

        private GoodsPriceInfo GetBuyGoodsPriceInfo(String goodsType, Port port, Sector sector, Ship ship, int quantityDemanded)
        {
            GoodsPriceInfo info = new GoodsPriceInfo();

            if (goodsType == "fuel")
            {
                info.quantityOnPort = port.fuelOnPort;
                long fuelTotal = GetBuyTotalPrice(port, ship, "fuel", quantityDemanded);
                info.portPrice = Convert.ToInt32(Math.Min(Int32.MaxValue, fuelTotal));
                info.shipHasRoom = quantityDemanded <= ship.EmptyHolds;
                info.marketType = port.fuelMarketType;
                info.maxGoodsAllowed = port.fuelMaxHolds;
            }
            else if (goodsType == "organics")
            {
                info.quantityOnPort = port.organicsOnPort;
                long organicsTotal = GetBuyTotalPrice(port, ship, "organics", quantityDemanded);
                info.portPrice = Convert.ToInt32(Math.Min(Int32.MaxValue, organicsTotal));
                info.shipHasRoom = quantityDemanded <= ship.EmptyHolds;
                info.marketType = port.organicsMarketType;
                info.maxGoodsAllowed = port.organicsMaxHolds;
            }
            else if (goodsType == "equipment")
            {
                info.quantityOnPort = port.equipmentOnPort;
                long equipmentTotal = GetBuyTotalPrice(port, ship, "equipment", quantityDemanded);
                info.portPrice = Convert.ToInt32(Math.Min(Int32.MaxValue, equipmentTotal));
                info.shipHasRoom = quantityDemanded <= ship.EmptyHolds;
                info.marketType = port.equipmentMarketType;
                info.maxGoodsAllowed = port.equipmentMaxHolds;
            }

            return info;
        }

        private class SellGoodsPriceInfo
        {
            public int quantityOnShip;
            public int portPrice;
            public int marketType;
            public int quantityOnPort;
            public int maxGoodsAllowed;
        }

        private SellGoodsPriceInfo GetSellGoodsPriceInfo(String goodsType, Port port, Ship ship, int quantitySelling)
        {
            SellGoodsPriceInfo info = new SellGoodsPriceInfo();

            if (goodsType == "fuel")
            {
                info.quantityOnShip = ship.fuelHolds;
                info.portPrice = Convert.ToInt32(Math.Min(Int32.MaxValue, port.GetMarginalGoodsPrice("fuel", quantitySelling, false)));
                info.marketType = port.fuelMarketType;
                info.quantityOnPort = port.fuelOnPort;
                info.maxGoodsAllowed = port.fuelMaxHolds;
            }
            else if (goodsType == "organics")
            {
                info.quantityOnShip = ship.organicsHolds;
                info.portPrice = Convert.ToInt32(Math.Min(Int32.MaxValue, port.GetMarginalGoodsPrice("organics", quantitySelling, false)));
                info.marketType = port.organicsMarketType;
                info.quantityOnPort = port.organicsOnPort;
                info.maxGoodsAllowed = port.organicsMaxHolds;
            }
            else if (goodsType == "equipment")
            {
                info.quantityOnShip = ship.equipmentHolds;
                info.portPrice = Convert.ToInt32(Math.Min(Int32.MaxValue, port.GetMarginalGoodsPrice("equipment", quantitySelling, false)));
                info.marketType = port.equipmentMarketType;
                info.quantityOnPort = port.equipmentOnPort;
                info.maxGoodsAllowed = port.equipmentMaxHolds;
            }

            return info;
        }

        private bool IsPlayerManagedPort(Port port)
        {
            return port != null && port.portType == Constants.PORT_TYPE_STANDARD;
        }

        private String BuildReducedQuote(Galaxy galaxy, Port port, Ship ship, string goodsType, bool buying, int requestedQuantity, int maximumQuantity, long totalPrice, string reason)
        {
            long averageUnitPrice = maximumQuantity > 0 ? totalPrice / maximumQuantity : 0;
            DateTime marketDate = PortEconomy.GetMarketDate();
            string direction = buying ? "BUY" : "SELL";
            string quoteVersion = PortEconomy.GetQuoteVersion(galaxy, port, ship, goodsType, buying, marketDate);
            return $"REDUCED_QUOTE|{requestedQuantity}|{maximumQuantity}|{totalPrice}|{averageUnitPrice}|{reason}|{direction}|{marketDate:yyyy-MM-dd}|{quoteVersion}";
        }

        private int GetMaximumBuyQuantity(Galaxy galaxy, Port port, Ship ship, String goodsType, int requestedQuantity, long availableCredits, out string reductionReason)
        {
            reductionReason = "CONFIGURED_TRADE_LIMIT";
            int tradeLimit = Math.Max(1, galaxy.GetIntProperty("portTradeLimit", 10000));
            int maximum = GetRequestedQuantityLimit(goodsType, requestedQuantity, tradeLimit);

            if (goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment")
            {
                int inventory = Math.Max(0, PortEconomy.GetCommodityInventory(port, goodsType));
                int cargoSpace = Math.Max(0, ship.EmptyHolds);
                if (inventory < maximum)
                {
                    maximum = inventory;
                    reductionReason = "PORT_INVENTORY_LIMIT";
                }
                if (cargoSpace < maximum)
                {
                    maximum = cargoSpace;
                    reductionReason = "SHIP_CARGO_SPACE_LIMIT";
                }
            }
            else if (goodsType == "hold")
            {
                int capacity = Math.Max(0, ship.shipClass.maxHolds - ship.totalHolds);
                if (capacity < maximum)
                {
                    maximum = capacity;
                    reductionReason = "SHIP_CARGO_QUANTITY_LIMIT";
                }
            }
            else if (goodsType == "shield")
            {
                int capacity = Math.Max(0, ship.shipClass.maxShields - ship.shields);
                if (capacity < maximum)
                {
                    maximum = capacity;
                    reductionReason = "SHIP_CARGO_QUANTITY_LIMIT";
                }
            }
            else if (goodsType == "fighter")
            {
                int capacity = Math.Max(0, ship.shipClass.maxFighters - ship.fighters);
                if (capacity < maximum)
                {
                    maximum = capacity;
                    reductionReason = "SHIP_CARGO_QUANTITY_LIMIT";
                }
            }
            else
            {
                return 0;
            }

            while (maximum > 0)
            {
                long total = GetBuyTotalPrice(port, ship, goodsType, maximum);
                if (total <= availableCredits)
                {
                    break;
                }

                maximum--;
                reductionReason = "SHIP_CREDIT_LIMIT";
            }

            return maximum;
        }

        public static int GetRequestedQuantityLimit(string goodsType, int requestedQuantity, int configuredTradeLimit)
        {
            int requested = Math.Max(0, requestedQuantity);
            bool ordinaryCommodity = goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment";
            return ordinaryCommodity ? Math.Min(requested, Math.Max(1, configuredTradeLimit)) : requested;
        }

        private long GetBuyTotalPrice(Port port, Ship ship, String goodsType, int quantity)
        {
            if (goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment")
            {
                int discountPct = ship.ShipHasInventory("artifactMerchantsAmulet", false) ? 10 : 0;
                Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(port.galaxyID);
                return PortEconomy.GetMarginalTotal(galaxy, port, goodsType, quantity, true, PortEconomy.GetMarketDate(), discountPct);
            }

            int price = goodsType == "hold" ? port.GetHoldsPrice() : goodsType == "shield" ? port.GetShieldsPrice() : port.GetFightersPrice();
            if (goodsType == "hold" && ship.ShipHasInventory("crewCargoSpecialist", false))
            {
                price = Convert.ToInt32(Math.Floor(price * .9));
            }
            return (long)price * quantity;
        }

        private String BuildFullQuote(Galaxy galaxy, Port port, Ship ship, string goodsType, bool buying, int quantity, long totalPrice)
        {
            long averageUnitPrice = quantity > 0 ? totalPrice / quantity : 0;
            DateTime marketDate = PortEconomy.GetMarketDate();
            string direction = buying ? "BUY" : "SELL";
            string quoteVersion = PortEconomy.GetQuoteVersion(galaxy, port, ship, goodsType, buying, marketDate);
            return $"FULL_QUOTE|{quantity}|{quantity}|{totalPrice}|{averageUnitPrice}|{direction}|{marketDate:yyyy-MM-dd}|{quoteVersion}";
        }

        private String BuildPriceChangedQuote(Galaxy galaxy, Port port, Ship ship, string goodsType, bool buying, int quantity, long totalPrice)
        {
            return BuildPriceChangedQuote(galaxy, port, ship, goodsType, buying, quantity, quantity, totalPrice, "QUOTE_TOTAL_CHANGED");
        }

        private String BuildPriceChangedQuote(Galaxy galaxy, Port port, Ship ship, string goodsType, bool buying, int requestedQuantity, int maximumQuantity, long totalPrice, string reason)
        {
            DateTime marketDate = PortEconomy.GetMarketDate();
            string direction = buying ? "BUY" : "SELL";
            string quoteVersion = PortEconomy.GetQuoteVersion(galaxy, port, ship, goodsType, buying, marketDate);
            return $"PRICE_CHANGED|{requestedQuantity}|{maximumQuantity}|{totalPrice}|{(maximumQuantity > 0 ? totalPrice / maximumQuantity : 0)}|{reason}|{direction}|{marketDate:yyyy-MM-dd}|{quoteVersion}";
        }

        private String BuildPortTradeQuote(Galaxy galaxy, Port port, Ship ship, String goodsType, int quantity, bool buying)
        {
            if (galaxy == null || port == null || ship == null || quantity <= 0)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }
            bool ordinaryCommodity = goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment";
            if (ordinaryCommodity && port.portType != Constants.PORT_TYPE_STANDARD)
            {
                return ProtocolCodes.INVALID_PORT_TYPE;
            }
            int marketType = PortEconomy.GetCommodityMarketType(port, goodsType);
            if (goodsType == "hold" || goodsType == "shield" || goodsType == "fighter")
            {
                marketType = Constants.MARKET_TYPE_SELL_TO_PLAYER;
            }

            if (buying && marketType != Constants.MARKET_TYPE_SELL_TO_PLAYER)
            {
                return ProtocolCodes.INVALID_MARKET_DIRECTION;
            }
            if (!buying && marketType != Constants.MARKET_TYPE_BUY_FROM_PLAYER)
            {
                return ProtocolCodes.INVALID_MARKET_DIRECTION;
            }

            string reductionReason;
            int maximum;
            if (buying)
            {
                maximum = GetMaximumBuyQuantity(galaxy, port, ship, goodsType, quantity, ship.credits, out reductionReason);
            }
            else
            {
                int quantityOnShip = goodsType == "fuel" ? ship.fuelHolds : goodsType == "organics" ? ship.organicsHolds : goodsType == "equipment" ? ship.equipmentHolds : 0;
                int quantityOnPort = PortEconomy.GetCommodityInventory(port, goodsType);
                int capacity = PortEconomy.GetCommodityCapacity(port, goodsType);
                int tradeLimit = Math.Max(1, galaxy.GetIntProperty("portTradeLimit", 10000));
                maximum = Math.Min(quantity, tradeLimit);
                reductionReason = "CONFIGURED_TRADE_LIMIT";
                if (quantityOnShip < maximum)
                {
                    maximum = Math.Max(0, quantityOnShip);
                    reductionReason = "SHIP_CARGO_QUANTITY_LIMIT";
                }
                int room = Math.Max(0, capacity - quantityOnPort);
                if (room < maximum)
                {
                    maximum = room;
                    reductionReason = "PORT_CAPACITY_LIMIT";
                }
            }

            if (maximum < quantity)
            {
                long reducedTotal = maximum > 0
                    ? (buying ? GetBuyTotalPrice(port, ship, goodsType, maximum) : port.GetMarginalGoodsPrice(goodsType, maximum, false))
                    : 0;
                return BuildReducedQuote(galaxy, port, ship, goodsType, buying, quantity, maximum, reducedTotal, reductionReason);
            }

            long total = buying ? GetBuyTotalPrice(port, ship, goodsType, quantity) : port.GetMarginalGoodsPrice(goodsType, quantity, false);
            return BuildFullQuote(galaxy, port, ship, goodsType, buying, quantity, total);
        }

        public String GetPortTradeQuote(long galaxyID, long shipID, long portID, int sectorNumber, String goodsType, int quantity, bool buying, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (galaxy == null || player == null || quantity <= 0)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            String response = ProtocolCodes.FAILURE;
            db.ExecuteTransaction((connection, transaction) => {
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID);
                Port lockedPort = LoadLockedPort(connection, transaction, galaxyID, portID);
                Ship lockedShip = LoadLockedShip(connection, transaction, galaxyID, shipID);
                if (lockedPort == null || lockedShip == null
                    || lockedPort.sectorNumber != sectorNumber
                    || (!lockedShip.Location.IsInCore || lockedShip.currentSectorNumber != sectorNumber)
                    || lockedShip.owningPlayerID != player.playerID
                    || (lockedShip.currentPortID != 0 && lockedShip.currentPortID != portID)
                    || !IsLockedCurrentShip(connection, transaction, galaxyID, player.playerID, shipID))
                {
                    response = ProtocolCodes.INVALID_PORT;
                    return;
                }

                response = BuildPortTradeQuote(galaxy, lockedPort, lockedShip, goodsType, quantity, buying);
            });
            return response;
        }

        public void PopulateTradePreviews(Galaxy galaxy, Port port, Ship ship)
        {
            if (galaxy == null || port == null || ship == null || port.portType != Constants.PORT_TYPE_STANDARD)
            {
                return;
            }

            foreach (String goodsType in new[] { "fuel", "organics", "equipment" })
            {
                bool buying = PortEconomy.GetCommodityMarketType(port, goodsType) == Constants.MARKET_TYPE_SELL_TO_PLAYER;
                int unitPrice = Convert.ToInt32(Math.Min(
                    Int32.MaxValue,
                    buying ? GetBuyTotalPrice(port, ship, goodsType, 1) : port.GetMarginalGoodsPrice(goodsType, 1, false)));
                int requested = Math.Max(1, galaxy.GetIntProperty("portTradeLimit", 10000));
                int quantity;
                long total;
                if (buying)
                {
                    string reductionReason;
                    quantity = GetMaximumBuyQuantity(galaxy, port, ship, goodsType, requested, ship.credits, out reductionReason);
                    total = quantity > 0 ? GetBuyTotalPrice(port, ship, goodsType, quantity) : 0;
                }
                else
                {
                    int onShip = goodsType == "fuel" ? ship.fuelHolds : goodsType == "organics" ? ship.organicsHolds : ship.equipmentHolds;
                    int room = Math.Max(0, PortEconomy.GetCommodityCapacity(port, goodsType) - PortEconomy.GetCommodityInventory(port, goodsType));
                    quantity = Math.Min(requested, Math.Min(Math.Max(0, onShip), room));
                    total = quantity > 0 ? port.GetMarginalGoodsPrice(goodsType, quantity, false) : 0;
                }

                if (goodsType == "fuel")
                {
                    if (buying)
                    {
                        port.fuelBuyPrice = unitPrice;
                    }
                    else
                    {
                        port.fuelSellPrice = unitPrice;
                    }
                    port.fuelPreviewQuantity = quantity;
                    port.fuelPreviewTotal = total;
                }
                else if (goodsType == "organics")
                {
                    if (buying)
                    {
                        port.organicsBuyPrice = unitPrice;
                    }
                    else
                    {
                        port.organicsSellPrice = unitPrice;
                    }
                    port.organicsPreviewQuantity = quantity;
                    port.organicsPreviewTotal = total;
                }
                else
                {
                    if (buying)
                    {
                        port.equipmentBuyPrice = unitPrice;
                    }
                    else
                    {
                        port.equipmentSellPrice = unitPrice;
                    }
                    port.equipmentPreviewQuantity = quantity;
                    port.equipmentPreviewTotal = total;
                }
            }
        }

        private void AddPortPurchaseValue(Galaxy galaxy, Port port, Player buyer, long purchaseTotal)
        {
            if (port.portType == Constants.PORT_TYPE_STANDARD)
            {
                PortEconomy.AddRobbableCredits(galaxy, port, purchaseTotal, buyer.playerID);
                return;
            }

            port.creditsOnPort += purchaseTotal;
        }

        private void SavePortActionState(Port port, Ship ship, Player player, Action<SqlConnection, SqlTransaction> additionalSave = null)
        {
            db.ExecuteTransaction((connection, transaction) => {
                Port.SavePort(port, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                Player.SavePlayer(player, false, connection, transaction);
                additionalSave?.Invoke(connection, transaction);
            });
        }

        private Sector SynchronizePortMutationCache(long galaxyID, int sectorNumber, Player cachedPlayer, Player committedPlayer, Ship committedShip, Port committedPort)
        {
            cachedPlayer.turnsLeft = committedPlayer.turnsLeft;
            cachedPlayer.bankCredits = committedPlayer.bankCredits;
            cachedPlayer.alignment = committedPlayer.alignment;
            cachedPlayer.experience = committedPlayer.experience;
            cachedPlayer.ships[committedShip.shipID] = committedShip;

            Sector cachedSector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            if (cachedSector != null)
            {
                cachedSector.port = committedPort;
            }
            return cachedSector;
        }

        private bool IsLockedCurrentShip(SqlConnection connection, SqlTransaction transaction, long galaxyID, long playerID, long shipID)
        {
            object currentShipID = db.ExecuteScalar(connection, transaction, @"
SELECT CurrentShipID
FROM Player WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID },
            });
            return currentShipID != null && currentShipID != DBNull.Value && Convert.ToInt64(currentShipID) == shipID;
        }

        private sealed class TradeExperienceState
        {
            public int Alignment { get; set; }
            public long Experience { get; set; }
            public int CurrentLevel { get; set; }
        }

        private TradeExperienceState ApplyTradeExperience(SqlConnection connection, SqlTransaction transaction, Player player, int experienceGained)
        {
            DataTable rows = db.ExecuteSQL(connection, transaction, @"
SELECT Alignment, Experience
FROM Player WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object> {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
            });
            if (rows.Rows.Count == 0)
            {
                throw new InvalidOperationException("Trade player row was not found under lock.");
            }

            TradeExperienceState state = new TradeExperienceState {
                Alignment = Convert.ToInt32(rows.Rows[0]["Alignment"]),
                Experience = checked(Convert.ToInt64(rows.Rows[0]["Experience"]) + experienceGained),
            };
            int cachedAlignment = player.alignment;
            long cachedExperience = player.experience;
            int cachedLevel = player.currentLevel;
            try
            {
                player.alignment = state.Alignment;
                player.experience = state.Experience;
                state.CurrentLevel = player.GetPlayerLevel().level;
            }
            finally
            {
                player.alignment = cachedAlignment;
                player.experience = cachedExperience;
                player.currentLevel = cachedLevel;
            }
            db.ExecuteNonQuery(connection, transaction, @"
UPDATE Player
SET Alignment = @Alignment, Experience = @Experience, CurrentLevel = @CurrentLevel
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object> {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
                { "@Alignment", state.Alignment },
                { "@Experience", state.Experience },
                { "@CurrentLevel", state.CurrentLevel },
            });
            return state;
        }

        public string RepayLoan(long galaxyID, long paybackAmount, SectorumUser user, RequestIdentity identity = null)
        {
            if (paybackAmount <= 0)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = player == null ? null : galaxyManager.sectorOps.GetSector(galaxyID, player.Location.IsInCore ? player.currentSectorNumber.Value : 0);

            if (player != null)
            {
                string replayResponse = null;
                Player lockedPlayer = null;
                Ship lockedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, sector != null && sector.hasPort ? sector.portID : 0, player.currentShipID, player.playerID, player.currentSectorNumber ?? 0);
                    lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    lockedShip = lockedPlayer == null ? null : LoadLockedShip(connection, transaction, galaxyID, lockedPlayer.currentShipID);
                    if (lockedPlayer == null || lockedShip == null || sector == null) return localResponse;

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "REPAY_LOAN", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (sector.sectorNumber == lockedPlayer.currentSectorNumber && sector.hasPort && sector.portID == lockedShip.currentPortID)
                    {
                        Port port = sector.port;

                        // Check if the port is Stardock
                        if (port.portType == Constants.PORT_TYPE_STARDOCK
                            && lockedPlayer.outstandingLoanBalance > 0
                            && lockedShip.credits >= Math.Min(paybackAmount, lockedPlayer.outstandingLoanBalance))
                        {
                            // Repay loan
                            long actualPayback = Math.Min(paybackAmount, lockedPlayer.outstandingLoanBalance);
                            if (actualPayback <= 0)
                            {
                                localResponse = ProtocolCodes.FAILURE;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }

                            lockedPlayer.outstandingLoanBalance -= actualPayback;
                            lockedShip.credits -= actualPayback;
                            lockedShip.dockDate = DateTime.Now;

                            if (lockedPlayer.outstandingLoanBalance == 0)
                            {
                                lockedPlayer.loanDaysOutstanding = 0;
                                List<string> evts = lockedPlayer.eventsSeen.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                                if (evts.Contains("repomanloaner_active"))
                                {
                                    evts.Remove("repomanloaner_active");
                                    lockedPlayer.eventsSeen = string.Join(",", evts);
                                }
                            }

                            Player.SavePlayer(lockedPlayer, connection, transaction);
                            Ship.SaveShip(lockedShip, connection, transaction);

                            localResponse = ProtocolCodes.SUCCESS; // Indicating success
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                });
                if (lockedPlayer != null && lockedShip != null && response == ProtocolCodes.SUCCESS && replayResponse == null)
                {
                    player.outstandingLoanBalance = lockedPlayer.outstandingLoanBalance;
                    player.loanDaysOutstanding = lockedPlayer.loanDaysOutstanding;
                    player.eventsSeen = lockedPlayer.eventsSeen;
                    player.ships[lockedShip.shipID] = lockedShip;
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE; // Error
        }

        public string TakeLoan(long galaxyID, long loanAmountRequested, SectorumUser user, RequestIdentity identity = null)
        {
            if (loanAmountRequested <= 0)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = player == null ? null : galaxyManager.sectorOps.GetSector(galaxyID, player.Location.IsInCore ? player.currentSectorNumber.Value : 0);

            if (player != null)
            {
                string replayResponse = null;
                Player lockedPlayer = null;
                Ship lockedShip = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, sector != null && sector.hasPort ? sector.portID : 0, player.currentShipID, player.playerID, player.currentSectorNumber ?? 0);
                    
                    lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    lockedShip = lockedPlayer == null ? null : LoadLockedShip(connection, transaction, galaxyID, lockedPlayer.currentShipID);
                    if (lockedPlayer == null || lockedShip == null || sector == null) return localResponse;

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "TAKE_LOAN", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (sector.sectorNumber == lockedPlayer.currentSectorNumber && sector.hasPort && sector.portID == lockedShip.currentPortID)
                    {
                        Port port = sector.port;

                        if (port.portType != Constants.PORT_TYPE_STARDOCK)
                        {
                            localResponse = ProtocolCodes.INVALID_PORT_TYPE;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }

                        int maximumLoan = lockedPlayer.GetMaxLoanForPlayer(lockedShip);
                        int maximumOutstandingDays = galaxy.GetIntProperty("casinoLoanMaxDays", 5);
                        if (loanAmountRequested <= maximumLoan && lockedPlayer.loanDaysOutstanding <= maximumOutstandingDays)
                        {
                            // Give loan
                            // First automatically add day 0 interest
                            double casinoInterestRate = galaxy.GetDoubleProperty("casinoInterestRate");
                            long loanAmountRequestedWithInterest = 0;
                            if (casinoInterestRate > 0)
                            {
                                double interestRateDecimal = casinoInterestRate / 100.0;
                                if (lockedPlayer.IsEvil)
                                {
                                    interestRateDecimal *= .5;
                                }
                                double interestAmount = loanAmountRequested * interestRateDecimal * (lockedPlayer.IsEvil ? 1.5 : 3);
                                loanAmountRequestedWithInterest = checked(loanAmountRequested + (long)Math.Round(interestAmount));
                            }
                            else
                            {
                                loanAmountRequestedWithInterest = loanAmountRequested;
                            }

                            lockedPlayer.outstandingLoanBalance = checked(lockedPlayer.outstandingLoanBalance + loanAmountRequestedWithInterest);
                            lockedShip.credits = checked(lockedShip.credits + loanAmountRequested);
                            lockedShip.dockDate = DateTime.Now;

                            lockedPlayer.lifetimeLoansTaken = checked(lockedPlayer.lifetimeLoansTaken + 1);
                            Player.SavePlayer(lockedPlayer, connection, transaction);
                            Ship.SaveShip(lockedShip, connection, transaction);

                            localResponse = ProtocolCodes.SUCCESS; // Indicating success
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                });
                if (lockedPlayer != null && lockedShip != null && response == ProtocolCodes.SUCCESS && replayResponse == null)
                {
                    player.outstandingLoanBalance = lockedPlayer.outstandingLoanBalance;
                    player.lifetimeLoansTaken = lockedPlayer.lifetimeLoansTaken;
                    player.ships[lockedShip.shipID] = lockedShip;
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE; // Error
        }

        public string GrantCommission(long galaxyID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player == null)
            {
                return ProtocolCodes.GRANTCOMMISSION_NO_PLAYER;
            }

            Ship ship = player.GetShip(player.currentShipID);
            if (ship == null)
            {
                return ProtocolCodes.GRANTCOMMISSION_NO_SHIP;
            }
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, player.Location.IsInCore ? player.currentSectorNumber.Value : 0);

            if (sector == null)
            {
                return ProtocolCodes.GRANTCOMMISSION_NO_SECTOR;
            }

            if (!sector.hasPort || sector.portID != ship.currentPortID)
            {
                return ProtocolCodes.GRANTCOMMISSION_NOT_DOCKED;
            }

            Port port = sector.port;

            if (port == null)
            {
                return ProtocolCodes.GRANTCOMMISSION_NOT_DOCKED;
            }

            if (port.portType != Constants.PORT_TYPE_STARDOCK)
            {
                return ProtocolCodes.GRANTCOMMISSION_NOT_STARDOCK;
            }

            if (player.alignment < 500)
            {
                return ProtocolCodes.GRANTCOMMISSION_LOW_ALIGNMENT;
            }

            player.commissioned = true;

            if (player.alignment < 1000)
            {
                player.alignment = 1000;
            }

            Player.SavePlayer(player);

            return ProtocolCodes.SUCCESS;
        }


        public String MakeBuyFromPortOffer(long galaxyID, long shipID, long portID, int sectorNumber, String goodsType, int quantityDemanded, int totalPriceOffered, SectorumUser user, RequestIdentity identity = null, string quoteVersion = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            EconomicRequestClaim existingRequest = player == null ? null : EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "MAKE_BUY_FROM_PORT_OFFER", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    ship.EnsureValidShipClass();

                    if (sector.hasPort && sector.portID == portID && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        int quantityOnPort = 0;
                        int portPrice = 0;
                        bool shipHasRoom = false;
                        int marketType = 0;
                        int maxGoodsAllowed = 0;
                        bool authoritativeCommodityTrade = port.portType == Constants.PORT_TYPE_STANDARD
                            && (goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment");

                        if (goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment")
                        {
                            GoodsPriceInfo priceInfo = GetBuyGoodsPriceInfo(goodsType, port, sector, ship, quantityDemanded);
                            quantityOnPort = priceInfo.quantityOnPort;
                            portPrice = priceInfo.portPrice;
                            shipHasRoom = priceInfo.shipHasRoom;
                            marketType = priceInfo.marketType;
                            maxGoodsAllowed = priceInfo.maxGoodsAllowed;
                        }
                        else if (goodsType == "hold")
                        {
                            quantityOnPort = 999999;

                            int holdsPrice = port.GetHoldsPrice();

                            if (ship.ShipHasInventory("crewCargoSpecialist", false))
                            {
                                holdsPrice = Convert.ToInt32(Math.Floor(holdsPrice * .9));
                            }

                            portPrice = holdsPrice * quantityDemanded;
                            shipHasRoom = (ship.totalHolds + quantityDemanded) <= ship.shipClass.maxHolds;
                            marketType = Constants.MARKET_TYPE_SELL_TO_PLAYER;
                            maxGoodsAllowed = 999999;
                        }
                        else if (goodsType == "shield")
                        {
                            quantityOnPort = 999999;
                            portPrice = port.GetShieldsPrice() * quantityDemanded;
                            shipHasRoom = (ship.shields + quantityDemanded) <= ship.shipClass.maxShields;
                            marketType = Constants.MARKET_TYPE_SELL_TO_PLAYER;
                            maxGoodsAllowed = 999999;
                        }
                        else if (goodsType == "fighter")
                        {
                            quantityOnPort = 999999;
                            portPrice = port.GetFightersPrice() * quantityDemanded;
                            shipHasRoom = (ship.fighters + quantityDemanded) <= ship.shipClass.maxFighters;
                            marketType = Constants.MARKET_TYPE_SELL_TO_PLAYER;
                            maxGoodsAllowed = 999999;
                        }

                        if (quantityDemanded <= 0)
                        {
                            return ProtocolCodes.INVALID_QUANTITY;
                        }
                        else if (marketType != Constants.MARKET_TYPE_SELL_TO_PLAYER)
                        {
                            return ProtocolCodes.INVALID_MARKET_TYPE;
                        }

                        string reductionReason;
                        int maximumQuantity = GetMaximumBuyQuantity(galaxy, port, ship, goodsType, quantityDemanded, ship.credits, out reductionReason);
                        if (!authoritativeCommodityTrade && maximumQuantity < quantityDemanded)
                        {
                            long reducedTotal = GetBuyTotalPrice(port, ship, goodsType, maximumQuantity);
                            return BuildReducedQuote(galaxy, port, ship, goodsType, true, quantityDemanded, maximumQuantity, reducedTotal, reductionReason);
                        }

                        if (!authoritativeCommodityTrade && totalPriceOffered > ship.credits)
                        {
                            return ProtocolCodes.INSUFFICIENT_CREDITS;
                        }
                        else if (!authoritativeCommodityTrade && !shipHasRoom)
                        {
                            return ProtocolCodes.INSUFFICIENT_ROOM;
                        }
                        if (authoritativeCommodityTrade || totalPriceOffered == portPrice)
                        {
                            string tradeID = identity?.NormalizedRequestId ?? Guid.NewGuid().ToString("N");
                            string response = "OFFERACCEPTED|0|1";
                            string replayResponse = null;
                            TradeExperienceState experienceState = null;
                            long settledTotalPrice = totalPriceOffered;
                            response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) => {
                                string localResponse = ProtocolCodes.FAILURE;
                                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID);
                                port = LoadLockedPort(connection, transaction, galaxyID, portID);
                                ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                                if (port == null || ship == null || port.sectorNumber != sectorNumber || ship.owningPlayerID != player.playerID || ship.currentPortID != portID
                                    || !IsLockedCurrentShip(connection, transaction, galaxyID, player.playerID, shipID))
                                {
                                    return ProtocolCodes.INVALID_PORT;
                                }
                                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                                    db, connection, transaction, galaxyID, player.playerID,
                                    "MAKE_BUY_FROM_PORT_OFFER", identity);
                                if (!claim.ShouldExecute)
                                {
                                    replayResponse = claim.StoredResponse;
                                    return localResponse;
                                }

                                int lockedMarketType = (goodsType == "hold" || goodsType == "shield" || goodsType == "fighter")
                                    ? Constants.MARKET_TYPE_SELL_TO_PLAYER
                                    : PortEconomy.GetCommodityMarketType(port, goodsType);
                                bool lockedOrdinaryCommodity = goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment";
                                if ((lockedOrdinaryCommodity && port.portType != Constants.PORT_TYPE_STANDARD)
                                    || lockedMarketType != Constants.MARKET_TYPE_SELL_TO_PLAYER)
                                {
                                    localResponse = ProtocolCodes.INVALID_MARKET_TYPE;
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                int lockedMaximumQuantity = GetMaximumBuyQuantity(galaxy, port, ship, goodsType, quantityDemanded, ship.credits, out reductionReason);
                                if (lockedMaximumQuantity < quantityDemanded)
                                {
                                    localResponse = BuildReducedQuote(galaxy, port, ship, goodsType, true, quantityDemanded, lockedMaximumQuantity, GetBuyTotalPrice(port, ship, goodsType, lockedMaximumQuantity), reductionReason);
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                long lockedPortPrice = GetBuyTotalPrice(port, ship, goodsType, quantityDemanded);
                                string lockedQuoteVersion = PortEconomy.GetQuoteVersion(galaxy, port, ship, goodsType, true, PortEconomy.GetMarketDate());
                                if ((!string.IsNullOrWhiteSpace(quoteVersion) && !string.Equals(quoteVersion, lockedQuoteVersion, StringComparison.Ordinal))
                                    || lockedPortPrice != totalPriceOffered)
                                {
                                    localResponse = BuildPriceChangedQuote(galaxy, port, ship, goodsType, true, quantityDemanded, lockedPortPrice);
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                                settledTotalPrice = lockedPortPrice;

                                if (goodsType == "fuel")
                                {
                                    port.fuelOnPort -= quantityDemanded;
                                    ship.fuelHolds += quantityDemanded;
                                }
                                else if (goodsType == "equipment")
                                {
                                    port.equipmentOnPort -= quantityDemanded;
                                    ship.equipmentHolds += quantityDemanded;
                                }
                                else if (goodsType == "organics")
                                {
                                    port.organicsOnPort -= quantityDemanded;
                                    ship.organicsHolds += quantityDemanded;
                                }
                                else if (goodsType == "hold")
                                {
                                    ship.totalHolds += quantityDemanded;
                                }
                                else if (goodsType == "shield")
                                {
                                    ship.shields += quantityDemanded;
                                }
                                else if (goodsType == "fighter")
                                {
                                    ship.fighters += quantityDemanded;
                                }

                                ship.credits -= settledTotalPrice;
                                AddPortPurchaseValue(galaxy, port, player, settledTotalPrice);
                                experienceState = ApplyTradeExperience(connection, transaction, player, 1);
                                ship.dockDate = DateTime.Now;

                                long commission = PortCommissionService.ApplyExternalCommission(galaxyManager, galaxy, port, player.playerID, settledTotalPrice, tradeID, "DIRECT_PURCHASE", connection, transaction);
                                Port.SavePort(port, connection, transaction);
                                Ship.SaveShip(ship, connection, transaction);
                                localResponse = $"OFFERACCEPTED|0|1|{quantityDemanded}|{settledTotalPrice}";
                                EconomicLedgerService.RecordPortTrade(db, connection, transaction, galaxyID, tradeID, player.playerID, portID, "DIRECT_PURCHASE", goodsType, quantityDemanded, settledTotalPrice, commission, "DIRECT_PURCHASE");
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            });

                            if (replayResponse != null)
                            {
                                return replayResponse;
                            }

                            if (!response.StartsWith("OFFERACCEPTED|"))
                            {
                                return response;
                            }

                            player.ships[shipID] = ship;
                            if (experienceState != null)
                            {
                                player.alignment = experienceState.Alignment;
                                player.experience = experienceState.Experience;
                                player.currentLevel = experienceState.CurrentLevel;
                            }
                            sector.port = port;

                            app.galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "porttrade", player, port, null, sector, ship, user, galaxyManager);
                            if (goodsType == "hold" || goodsType == "shield" || goodsType == "fighter")
                            {
                                app.galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "buyupgrade", player, port, null, sector, ship, user, galaxyManager);
                            }

                            return response;
                        }
                        else
                        {
                            if (totalPriceOffered > 0)
                            {
                                return BuildPriceChangedQuote(galaxy, port, ship, goodsType, true, quantityDemanded, portPrice);
                            }
                            ship.failedOfferCount++;
                            ship.dockDate = DateTime.Now;
                            Ship.SaveShip(ship);

                            /*

                            // player didn't offer enough, so we return a new demand that's a little higher than what we'd accept to see if we can get more credits
                            double fillPct = quantityOnPort / maxGoodsAllowed;

                            int priceRaise = 0;

                            if (ship.failedOfferCount == 1)
                            {
                                priceRaise = Convert.ToInt32(Math.Floor(portPrice * .025));
                            }
                            else if (ship.failedOfferCount == 2)
                            {
                                priceRaise = Convert.ToInt32(Math.Floor(portPrice * .05));
                            }
                            else if (ship.failedOfferCount > 2)
                            {
                                priceRaise = Convert.ToInt32(Math.Floor(portPrice * .1 * (ship.failedOfferCount - 2)));
                            }

                            if (fillPct > .5)
                            {
                                priceRaise = Convert.ToInt32(Math.Floor(priceRaise * .5));
                            }

                            return (portPrice + priceRaise).ToString();
                            */

                            return portPrice.ToString();
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String MakeSellToPortOffer(long galaxyID, long shipID, long portID, int sectorNumber, String goodsType, int quantitySelling, int totalPriceOffered, SectorumUser user, RequestIdentity identity = null, string quoteVersion = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            EconomicRequestClaim existingRequest = player == null ? null : EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "MAKE_SELL_TO_PORT_OFFER", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.GetShip(shipID);

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == portID && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        int quantityOnShip = 0;
                        int portPrice = 0;
                        int marketType = 0;
                        int quantityOnPort = 0;
                        int maxGoodsAllowed = 0;
                        bool authoritativeCommodityTrade = port.portType == Constants.PORT_TYPE_STANDARD
                            && (goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment");

                        if (goodsType == "fuel" || goodsType == "organics" || goodsType == "equipment")
                        {
                            SellGoodsPriceInfo priceInfo = GetSellGoodsPriceInfo(goodsType, port, ship, quantitySelling);
                            quantityOnShip = priceInfo.quantityOnShip;
                            portPrice = priceInfo.portPrice;
                            marketType = priceInfo.marketType;
                            quantityOnPort = priceInfo.quantityOnPort;
                            maxGoodsAllowed = priceInfo.maxGoodsAllowed;
                        }                        


                        if (quantitySelling <= 0)
                        {
                            return ProtocolCodes.INVALID_QUANTITY;
                        }
                        else if (marketType != Constants.MARKET_TYPE_BUY_FROM_PLAYER)
                        {
                            return ProtocolCodes.INVALID_MARKET_TYPE;
                        }

                        int tradeLimit = Math.Max(1, galaxy.GetIntProperty("portTradeLimit", 10000));
                        int maximumQuantity = Math.Min(quantitySelling, tradeLimit);
                        string reductionReason = "CONFIGURED_TRADE_LIMIT";
                        if (quantityOnShip < maximumQuantity)
                        {
                            maximumQuantity = Math.Max(0, quantityOnShip);
                            reductionReason = "SHIP_CARGO_QUANTITY_LIMIT";
                        }
                        int portRoom = Math.Max(0, maxGoodsAllowed - quantityOnPort);
                        if (portRoom < maximumQuantity)
                        {
                            maximumQuantity = portRoom;
                            reductionReason = "PORT_CAPACITY_LIMIT";
                        }
                        if (!authoritativeCommodityTrade && maximumQuantity < quantitySelling)
                        {
                            long reducedTotal = maximumQuantity > 0
                                ? port.GetMarginalGoodsPrice(goodsType, maximumQuantity, false)
                                : 0;
                            return BuildReducedQuote(galaxy, port, ship, goodsType, false, quantitySelling, maximumQuantity, reducedTotal, reductionReason);
                        }

                        // TODO: GOOD ALIGNMNET WILL LESSEN THE PENALTIES FOR BAD OFFERS (AND REVERSE FOR BAD ALIGNMENT)
                        /*
                        if (ship.failedOfferCount == 1)
                        {
                            portPrice -= Convert.ToInt32(Math.Floor(portPrice * .025));
                        }
                        else if (ship.failedOfferCount == 2)
                        {
                            portPrice -= Convert.ToInt32(Math.Floor(portPrice * .05));
                        }
                        else if (ship.failedOfferCount > 2)
                        {
                            portPrice -= Convert.ToInt32(Math.Floor(portPrice * .1 * (ship.failedOfferCount - 2)));
                        }*/

                        if (authoritativeCommodityTrade || totalPriceOffered == portPrice)
                        {
                            string tradeID = identity?.NormalizedRequestId ?? Guid.NewGuid().ToString("N");
                            string response = "OFFERACCEPTED|0|1";
                            string replayResponse = null;
                            TradeExperienceState experienceState = null;
                            long settledTotalPrice = totalPriceOffered;
                            response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) => {
                                string localResponse = ProtocolCodes.FAILURE;
                                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID);
                                port = LoadLockedPort(connection, transaction, galaxyID, portID);
                                ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                                if (port == null || ship == null || port.sectorNumber != sectorNumber || ship.owningPlayerID != player.playerID || ship.currentPortID != portID
                                    || !IsLockedCurrentShip(connection, transaction, galaxyID, player.playerID, shipID))
                                {
                                    return ProtocolCodes.INVALID_PORT;
                                }
                                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                                    db, connection, transaction, galaxyID, player.playerID,
                                    "MAKE_SELL_TO_PORT_OFFER", identity);
                                if (!claim.ShouldExecute)
                                {
                                    replayResponse = claim.StoredResponse;
                                    return localResponse;
                                }

                                if (port.portType != Constants.PORT_TYPE_STANDARD
                                    || PortEconomy.GetCommodityMarketType(port, goodsType) != Constants.MARKET_TYPE_BUY_FROM_PLAYER)
                                {
                                    localResponse = ProtocolCodes.INVALID_MARKET_TYPE;
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                int lockedQuantityOnShip = goodsType == "fuel" ? ship.fuelHolds : goodsType == "organics" ? ship.organicsHolds : ship.equipmentHolds;
                                int lockedQuantityOnPort = PortEconomy.GetCommodityInventory(port, goodsType);
                                int lockedMaximumQuantity = Math.Min(quantitySelling, tradeLimit);
                                reductionReason = "CONFIGURED_TRADE_LIMIT";
                                if (lockedQuantityOnShip < lockedMaximumQuantity)
                                {
                                    lockedMaximumQuantity = Math.Max(0, lockedQuantityOnShip);
                                    reductionReason = "SHIP_CARGO_QUANTITY_LIMIT";
                                }
                                int lockedPortRoom = Math.Max(0, PortEconomy.GetCommodityCapacity(port, goodsType) - lockedQuantityOnPort);
                                if (lockedPortRoom < lockedMaximumQuantity)
                                {
                                    lockedMaximumQuantity = lockedPortRoom;
                                    reductionReason = "PORT_CAPACITY_LIMIT";
                                }
                                if (lockedMaximumQuantity < quantitySelling)
                                {
                                    localResponse = BuildReducedQuote(galaxy, port, ship, goodsType, false, quantitySelling, lockedMaximumQuantity, lockedMaximumQuantity > 0 ? port.GetMarginalGoodsPrice(goodsType, lockedMaximumQuantity, false) : 0, reductionReason);
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                long lockedPortPrice = port.GetMarginalGoodsPrice(goodsType, quantitySelling, false);
                                string lockedQuoteVersion = PortEconomy.GetQuoteVersion(galaxy, port, ship, goodsType, false, PortEconomy.GetMarketDate());
                                if ((!string.IsNullOrWhiteSpace(quoteVersion) && !string.Equals(quoteVersion, lockedQuoteVersion, StringComparison.Ordinal))
                                    || lockedPortPrice != totalPriceOffered)
                                {
                                    localResponse = BuildPriceChangedQuote(galaxy, port, ship, goodsType, false, quantitySelling, lockedPortPrice);
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                                settledTotalPrice = lockedPortPrice;

                                if (goodsType == "fuel")
                                {
                                    port.fuelOnPort += quantitySelling;
                                    ship.fuelHolds -= quantitySelling;
                                }
                                else if (goodsType == "equipment")
                                {
                                    port.equipmentOnPort += quantitySelling;
                                    ship.equipmentHolds -= quantitySelling;
                                }
                                else if (goodsType == "organics")
                                {
                                    port.organicsOnPort += quantitySelling;
                                    ship.organicsHolds -= quantitySelling;
                                }

                                ship.credits += settledTotalPrice;
                                experienceState = ApplyTradeExperience(connection, transaction, player, 1);
                                ship.dockDate = DateTime.Now;

                                long commission = PortCommissionService.ApplyExternalCommission(galaxyManager, galaxy, port, player.playerID, settledTotalPrice, tradeID, "DIRECT_SALE", connection, transaction);
                                Port.SavePort(port, connection, transaction);
                                Ship.SaveShip(ship, connection, transaction);
                                localResponse = $"OFFERACCEPTED|0|1|{quantitySelling}|{settledTotalPrice}";
                                EconomicLedgerService.RecordPortTrade(db, connection, transaction, galaxyID, tradeID, player.playerID, portID, "DIRECT_SALE", goodsType, quantitySelling, settledTotalPrice, commission, "DIRECT_SALE");
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            });

                            if (replayResponse != null)
                            {
                                if (replayResponse.StartsWith("OFFERACCEPTED|", StringComparison.Ordinal))
                                {
                                    app.galaxyManager.galaxyDirectorService.CheckCooperativeTradeContribution(
                                        galaxyID, portID, player.playerID, goodsType, tradeID, quantitySelling);
                                }
                                return replayResponse;
                            }

                            if (!response.StartsWith("OFFERACCEPTED|"))
                            {
                                return response;
                            }

                            player.ships[shipID] = ship;
                            if (experienceState != null)
                            {
                                player.alignment = experienceState.Alignment;
                                player.experience = experienceState.Experience;
                                player.currentLevel = experienceState.CurrentLevel;
                            }
                            sector.port = port;

                            app.galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "porttrade", player, port, null, sector, ship, user, galaxyManager);
                            app.galaxyManager.galaxyDirectorService.CheckCooperativeTradeContribution(galaxyID, portID, player.playerID, goodsType, tradeID, quantitySelling);
                            if (goodsType == "organics")
                            {
                                app.galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "sellorganics:" + quantitySelling, player, port, null, sector, ship, user, galaxyManager);
                            }

                            return response;
                        }
                        else
                        {
                            if (totalPriceOffered > 0)
                            {
                                return BuildPriceChangedQuote(galaxy, port, ship, goodsType, false, quantitySelling, portPrice);
                            }
                            ship.failedOfferCount++;
                            ship.dockDate = DateTime.Now;
                            Ship.SaveShip(ship);

                            /*

                            double fillPct = quantityOnPort / maxGoodsAllowed;

                            int priceDrop = 0;

                            if (ship.failedOfferCount == 1)
                            {
                                priceDrop = Convert.ToInt32(Math.Floor(portPrice * .025));
                            }
                            else if (ship.failedOfferCount == 2)
                            {
                                priceDrop = Convert.ToInt32(Math.Floor(portPrice * .05));
                            }
                            else if (ship.failedOfferCount > 2)
                            {
                                priceDrop = Convert.ToInt32(Math.Floor(portPrice * .1 * (ship.failedOfferCount - 2)));
                            }

                            if (fillPct < .5)
                            {
                                priceDrop = Convert.ToInt32(Math.Floor(priceDrop * .5));
                            }

                            return (portPrice - priceDrop).ToString();*/

                            return portPrice.ToString();
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String BuyInventoryItem(long galaxyID, long shipID, int sectorNumber, String itemKey, int amountToBuy, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Ship ship = player == null ? null : player.GetShip(shipID);
            if (ship == null || ship.currentPortID <= 0)
            {
                return ProtocolCodes.FAILURE;
            }

            return BuyInventoryItem(galaxyID, shipID, sectorNumber, ship.currentPortID, itemKey, "", amountToBuy, user, identity);
        }

        public String BuyInventoryItem(long galaxyID, long shipID, int sectorNumber, long portID, String itemKey, String itemDetails, int amountToBuy, SectorumUser user, RequestIdentity identity = null)
        {
            if (amountToBuy <= 0 || amountToBuy > 100)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedShip = null;
                Port committedPort = null;
                bool updateBuyQuest = false;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Port port = LoadLockedPort(connection, transaction, galaxyID, portID);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (lockedPlayer != null && ship != null
                        && lockedPlayer.currentShipID == ship.shipID
                        && (lockedPlayer.Location.IsInCore && lockedPlayer.currentSectorNumber == sectorNumber)
                        && ship.owningPlayerID == lockedPlayer.playerID)
                    {
                        if (port != null && port.sectorNumber == sectorNumber && port.portID == ship.currentPortID)
                        {
                            EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                                db, connection, transaction, galaxyID, player.playerID, "BUY_INVENTORY_ITEM", identity);
                            if (!claim.ShouldExecute)
                            {
                                replayResponse = claim.StoredResponse;
                                return localResponse;
                            }

                            int serverPrice = galaxy.GetIntProperty(itemKey);

                            if (itemKey == "itemCloakingDevice" && ship.ShipHasInventory("crewCaptain", false)) 
                            {
                                serverPrice = Convert.ToInt32(Math.Floor(serverPrice * .5));
                            }

                            if (itemKey.ToLower().StartsWith("crew"))
                            {
                                if (amountToBuy != 1)
                                {
                                    localResponse = ProtocolCodes.INVALID_QUANTITY;
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                // this means we are hiring a merc from the tavern
                                List<String> tavernMercs = port.mercs.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries).ToList();

                                String origMerc = "";
                                String hiredMerc = "";

                                bool playerCanHireAgain = true;

                                foreach (String merc in tavernMercs)
                                {
                                    String[] mercFields = merc.Split('|');
                                    if (mercFields.Length == 6
                                        && String.Equals(mercFields[1], itemKey, StringComparison.OrdinalIgnoreCase)
                                        && mercFields[5] == "0")
                                    {
                                        hiredMerc = merc;
                                        origMerc = merc;
                                    }

                                    if (merc.EndsWith("|" + player.playerID))
                                    {
                                        playerCanHireAgain = false;
                                    }
                                }

                                List<String> mercArray = hiredMerc.Split('|').ToList();
                                int mercPrice;
                                if (hiredMerc != ""
                                    && playerCanHireAgain
                                    && mercArray.Count == 6
                                    && Int32.TryParse(mercArray[4], out mercPrice)
                                    && mercPrice > 0
                                    && ship.credits >= mercPrice)
                                {
                                    String name = mercArray[0];
                                    String desc = mercArray[2];
                                    String race = mercArray[3];                                                                
                                    String purchasedBy = mercArray[5];

                                    if (purchasedBy != "0")
                                    {
                                        localResponse = ProtocolCodes.FAILURE;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }

                                    Inventory inv = null;
                                    if (!itemKey.ToLower().StartsWith("crew"))
                                    {
                                        inv = ship.GetInventory(itemKey, false);
                                    }

                                    if (inv != null)
                                    {
                                        inv.count += amountToBuy;
                                        Inventory.SaveInventory(inv, connection, transaction);
                                    }
                                    else
                                    {
                                        inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, name + "|" + desc + "|" + race, false);
                                        inv.count = amountToBuy;
                                        Inventory.SaveInventory(inv, connection, transaction);
                                        ship.inventory.Add(inv);
                                    }

                                    ship.credits = checked(ship.credits - mercPrice);
                                    ship.dockDate = DateTime.Now;
                                    Ship.SaveShip(ship, connection, transaction);

                                    hiredMerc = hiredMerc.Replace("|0", "|" + player.playerID);
                                    port.mercs = port.mercs.Replace(origMerc, hiredMerc);
                                    Port.SavePort(port, connection, transaction);

                                    committedShip = ship;
                                    committedPort = port;
                                    localResponse = inv.inventoryID.ToString();
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                            }
                            else
                            {
                                if (ship.shipClass.IsShipClassAllowedToHaveItem(itemKey))
                                {
                                    if (serverPrice > 0)
                                    {
                                        long totalPrice = checked((long)serverPrice * amountToBuy);

                                        if (ship.credits >= totalPrice)
                                        {
                                            int invItemMax = ship.shipClass.GetInventoryItemMax(itemKey);

                                            if (invItemMax == 0 || (ship.GetInventoryCount(itemKey, true) + amountToBuy) <= invItemMax)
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

                                                ship.credits -= totalPrice;
                                                ship.dockDate = DateTime.Now;
                                                Ship.SaveShip(ship, connection, transaction);

                                                if (itemKey == "itemSpectrographicScanner" && !ship.ShipHasInventory("itemGravityScanner", false))
                                                {
                                                    Inventory gravInv = Inventory.CreateInventory("itemGravityScanner", galaxyID, shipID, 0, 0, player.playerID, "", false);
                                                    gravInv.count = 1;
                                                    Inventory.SaveInventory(gravInv, connection, transaction);
                                                    ship.inventory.Add(gravInv);
                                                }

                                                committedShip = ship;
                                                committedPort = port;
                                                updateBuyQuest = true;
                                                localResponse = inv.inventoryID.ToString();
                                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                                return localResponse;
                                            }
                                            else
                                            {
                                                localResponse = "MAXITEMSREACHED";
                                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                                return localResponse;
                                            }
                                        }
                                        else
                                        {
                                            localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                            return localResponse;
                                        }
                                    }
                                    else
                                    {
                                        localResponse = "INCORRECTPRICE";
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }
                                }
                                else
                                {
                                    localResponse = ProtocolCodes.INVALID_ITEM_FOR_CLASS;
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                            }
                        }
                    }
                    return localResponse;
                });

                if (replayResponse == null && committedShip != null)
                {
                    player.ships[committedShip.shipID] = committedShip;
                    if (committedPort != null)
                    {
                        sector.port = committedPort;
                    }
                    if (updateBuyQuest)
                    {
                        app.galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "buyupgrade", player, committedPort, null, sector, committedShip, user, galaxyManager);
                    }
                }
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SellInventoryItem(long galaxyID, long shipID, int sectorNumber, long portID, long inventoryID, int amountToSell, SectorumUser user, RequestIdentity identity = null)
        {
            if (amountToSell <= 0 || amountToSell > 100)
            {
                return ProtocolCodes.INVALID_QUANTITY;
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
                    LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                    Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                    Port port = LoadLockedPort(connection, transaction, galaxyID, portID);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);

                    if (lockedPlayer != null && ship != null
                        && lockedPlayer.currentShipID == ship.shipID
                        && (lockedPlayer.Location.IsInCore && lockedPlayer.currentSectorNumber == sectorNumber)
                        && ship.owningPlayerID == lockedPlayer.playerID)
                    {
                        if (port != null && port.sectorNumber == sectorNumber && port.portID == ship.currentPortID)
                        {
                            EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                                db, connection, transaction, galaxyID, player.playerID, "SELL_INVENTORY_ITEM", identity);
                            if (!claim.ShouldExecute)
                            {
                                replayResponse = claim.StoredResponse;
                                return localResponse;
                            }

                            Inventory inv = ship.GetInventoryItemByID(inventoryID);

                            if (inv != null)
                            {
                                int serverPrice = galaxy.GetIntProperty(inv.itemKey);
                                int salePrice = Convert.ToInt32(Math.Floor(serverPrice / 2.0));

                                if (amountToSell <= inv.TotalCount)
                                {
                                    inv.decrementCount(amountToSell);

                                    if (inv.TotalCount == 0)
                                    {
                                        db.ExecuteNonQuery(connection, transaction, "DELETE FROM Inventory WHERE InventoryID = @InventoryID;", new Dictionary<string, object> { { "@InventoryID", inv.inventoryID } });
                                        ship.RemoveInventory(inv.inventoryID);
                                    }
                                    else
                                    {
                                        Inventory.SaveInventory(inv, connection, transaction);
                                    }

                                    ship.credits = checked(ship.credits + checked((long)salePrice * amountToSell));
                                    ship.dockDate = DateTime.Now;
                                    Ship.SaveShip(ship, connection, transaction);
                                    committedShip = ship;

                                    localResponse = ProtocolCodes.SUCCESS;
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                                else
                                {
                                    localResponse = ProtocolCodes.INVALID_QUANTITY;
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                    return localResponse;
                                }
                            }
                            else
                            {
                                localResponse = ProtocolCodes.INVALID_ITEM;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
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

            return ProtocolCodes.FAILURE;
        }

        public Dictionary<String, int> GetRepoItems(long galaxyID)
        {
            Dictionary<String, int> repoItems = new Dictionary<String, int>();

            try
            {
                DataTable dt = db.ExecuteStoredProcedure("GetRepoItems", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID }
                });

                foreach (DataRow row in dt.Rows)
                {
                    string itemKey = row["ItemKey"].ToString();
                    int totalCount = Convert.ToInt32(row["TotalCount"]);
                    repoItems[itemKey] = totalCount;
                }
            }
            catch (Exception ex)
            {
                // Log error but don't crash
                LogError(galaxyID, 0, 0, "GetRepoDepotItemCounts", "", ex.Message, ex.StackTrace);
            }

            return repoItems;
        }

        public String BuyRepoItem(long galaxyID, long shipID, int sectorNumber, long portID, String itemKey, int amountToBuy, SectorumUser user, RequestIdentity identity = null)
        {
            if (amountToBuy <= 0 || amountToBuy > 100)
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (galaxy == null || player == null || sector == null)
            {
                return ProtocolCodes.FAILURE;
            }

            string replayResponse = null;
            Ship lockedShip = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                lockedShip = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port lockedPort = LoadLockedPort(connection, transaction, galaxyID, portID);
                if (lockedPlayer == null || lockedShip == null || lockedPort == null
                    || lockedPlayer.currentShipID != shipID
                    || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                    || lockedShip.owningPlayerID != player.playerID
                    || lockedShip.currentPortID != portID
                    || lockedPort.sectorNumber != sectorNumber
                    || lockedPort.portType != Constants.PORT_TYPE_REPO_DEPOT)
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "BUY_REPO_ITEM", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                int unitPrice = Convert.ToInt32(Math.Floor(galaxy.GetIntProperty(itemKey) * 0.75));
                int itemLimit = lockedShip.shipClass.GetInventoryItemMax(itemKey);
                if (unitPrice <= 0)
                {
                    localResponse = ProtocolCodes.INVALID_ITEM;
                }
                else if (!lockedShip.shipClass.IsShipClassAllowedToHaveItem(itemKey))
                {
                    localResponse = ProtocolCodes.INVALID_ITEM_FOR_CLASS;
                }
                else if (itemLimit > 0 && checked(lockedShip.GetInventoryCount(itemKey, true) + amountToBuy) > itemLimit)
                {
                    localResponse = "MAXITEMSREACHED";
                }
                else
                {
                    long requestedCost = checked((long)unitPrice * amountToBuy);
                    if (lockedShip.credits < requestedCost)
                    {
                        localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                    }
                    else
                    {
                        SqlParameter amountBoughtParameter = new SqlParameter("@AmountBought", SqlDbType.Int)
                        {
                            Direction = ParameterDirection.Output
                        };
                        db.ExecuteStoredProcedure(connection, transaction, "BuyRepoItem", new Dictionary<String, dynamic>
                        {
                            { "@GalaxyID", galaxyID },
                            { "@ItemKey", itemKey },
                            { "@AmountToBuy", amountToBuy }
                        }, new List<SqlParameter> { amountBoughtParameter });

                        int amountBought = Convert.ToInt32(amountBoughtParameter.Value);
                        if (amountBought <= 0)
                        {
                            localResponse = ProtocolCodes.ITEM_OUT_OF_STOCK;
                        }
                        else
                        {
                            Inventory inventory = lockedShip.GetInventory(itemKey, false);
                            if (inventory == null)
                            {
                                inventory = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                                lockedShip.inventory.Add(inventory);
                            }
                            inventory.count = checked(inventory.count + amountBought);
                            Inventory.SaveInventory(inventory, connection, transaction);

                            lockedShip.credits -= checked((long)unitPrice * amountBought);
                            lockedShip.dockDate = DateTime.Now;
                            Ship.SaveShip(lockedShip, connection, transaction);
                            localResponse = inventory.inventoryID + "|" + amountBought;
                        }
                    }
                }

                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && lockedShip != null && response != ProtocolCodes.FAILURE)
            {
                player.ships[lockedShip.shipID] = lockedShip;
            }
            return replayResponse ?? response;
        }

        public String SellArtifact(long galaxyID, long shipID, int sectorNumber, long portID, long inventoryID, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            if (player == null || sector == null)
            {
                return ProtocolCodes.FAILURE;
            }

            string replayResponse = null;
            Ship lockedShip = null;
            Player lockedPlayer = null;
            string soldPortName = null;
            int committedSellPrice = 0;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                lockedShip = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port lockedPort = LoadLockedPort(connection, transaction, galaxyID, portID);
                if (lockedPlayer == null || lockedShip == null || lockedPort == null
                    || lockedPlayer.currentShipID != shipID
                    || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                    || lockedShip.owningPlayerID != player.playerID
                    || lockedShip.currentPortID != portID
                    || lockedPort.sectorNumber != sectorNumber
                    || lockedPort.portType != Constants.PORT_TYPE_ARTIFACT_EXCHANGE)
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "SELL_ARTIFACT", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                Inventory inventory = lockedShip.GetInventoryItemByID(inventoryID);
                int sellPrice;
                if (inventory == null || inventory.count <= 0 || !Constants.ARTIFACT_SELL_PRICES.TryGetValue(inventory.itemKey, out sellPrice))
                {
                    localResponse = ProtocolCodes.INVALID_ITEM;
                }
                else
                {
                    committedSellPrice = sellPrice;
                    inventory.decrementCount(1);
                    if (inventory.TotalCount == 0)
                    {
                        db.ExecuteNonQuery(connection, transaction, "DELETE FROM Inventory WHERE InventoryID = @InventoryID;", new Dictionary<string, object>
                        {
                            { "@InventoryID", inventory.inventoryID }
                        });
                        lockedShip.RemoveInventory(inventory.inventoryID);
                    }
                    else
                    {
                        Inventory.SaveInventory(inventory, connection, transaction);
                    }

                    lockedShip.credits = checked(lockedShip.credits + committedSellPrice);
                    lockedShip.dockDate = DateTime.Now;
                    lockedPlayer.artifactsCollected = Math.Max(0, lockedPlayer.artifactsCollected - 1);
                    Ship.SaveShip(lockedShip, connection, transaction);
                    Player.SavePlayer(lockedPlayer, connection, transaction);
                    soldPortName = lockedPort.portName;
                    localResponse = ProtocolCodes.SUCCESS + "|" + committedSellPrice;
                }

                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse == null && response.StartsWith(ProtocolCodes.SUCCESS + "|", StringComparison.Ordinal) && lockedShip != null && lockedPlayer != null)
            {
                player.ships[lockedShip.shipID] = lockedShip;
                player.artifactsCollected = lockedPlayer.artifactsCollected;
                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " sold an artifact at " + soldPortName + " for " + committedSellPrice.ToString("N0") + " credits.");
            }
            return replayResponse ?? response;
        }

        public String GetArtifactExchangeInventory(long galaxyID, long shipID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    List<Dictionary<string, object>> artifacts = new List<Dictionary<string, object>>();

                    foreach (Inventory inv in ship.inventory)
                    {
                        if (inv.itemKey.StartsWith("artifact") && Constants.ARTIFACT_SELL_PRICES.ContainsKey(inv.itemKey))
                        {
                            Dictionary<string, object> artifactInfo = new Dictionary<string, object>();
                            artifactInfo["inventoryID"] = inv.inventoryID;
                            artifactInfo["itemKey"] = inv.itemKey;
                            artifactInfo["itemDetails"] = inv.itemDetails;
                            artifactInfo["count"] = inv.count;
                            artifactInfo["sellPrice"] = Constants.ARTIFACT_SELL_PRICES[inv.itemKey];
                            artifacts.Add(artifactInfo);
                        }
                    }

                    return JsonConvert.SerializeObject(artifacts);
                }
            }

            return "[]";
        }

        public String GetItemRecoveries(long galaxyID, long shipID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null || player.currentShipID != shipID)
            {
                return "[]";
            }

            Ship ship = player.ships[shipID];
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);
            if (sector == null || ship.currentPortID != sector.portID || sector.port == null || sector.port.portType != Constants.PORT_TYPE_ARTIFACT_EXCHANGE)
            {
                return "[]";
            }

            DataTable dt = db.ExecuteStoredProcedure("GetActiveItemRecoveries", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID },
                { "@Now", DateTime.UtcNow },
            });

            return JsonConvert.SerializeObject(dt);
        }

        public String PurchaseItemRecovery(long galaxyID, long shipID, long recoveryID, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null || player.currentShipID != shipID)
            {
                return ProtocolCodes.FAILURE;
            }

            Ship ship = player.ships[shipID];
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, ship.Location.IsInCore ? ship.currentSectorNumber.Value : 0);
            if (sector == null || ship.currentPortID != sector.portID || sector.port == null || sector.port.portType != Constants.PORT_TYPE_ARTIFACT_EXCHANGE)
            {
                return ProtocolCodes.INVALID_PORT_TYPE;
            }

            string replayResponse = null;
            Player lockedPlayer = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                lockedPlayer = null;
                LockEconomicRows(connection, transaction, galaxyID, sector.portID, shipID, player.playerID, sector.sectorNumber);

                lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                Ship lockedShip = LoadLockedShip(connection, transaction, galaxyID, shipID);
                if (lockedPlayer == null || lockedPlayer.currentShipID != shipID || lockedShip == null
                    || lockedShip.owningPlayerID != lockedPlayer.playerID)
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, lockedPlayer.playerID, "PURCHASE_ITEM_RECOVERY", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                DataTable dt = db.ExecuteStoredProcedure(connection, transaction, "LockItemRecovery", new Dictionary<String, dynamic>() {
                    { "@RecoveryID", recoveryID },
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", lockedPlayer.playerID },
                    { "@Now", DateTime.UtcNow },
                });
                if (dt.Rows.Count == 0)
                {
                    localResponse = ProtocolCodes.NO_TARGET;
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                    return localResponse;
                }

                DataRow row = dt.Rows[0];
                String itemKey = (String)row["ItemKey"];
                String itemDetails = (String)row["ItemDetails"];
                int price = (int)row["RecoveryPrice"];
                if (lockedShip.credits < price)
                {
                    localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                    return localResponse;
                }

                int maxAllowed = lockedShip.shipClass.GetInventoryItemMax(itemKey);
                if (maxAllowed > 0 && lockedShip.GetInventoryCount(itemKey, true) >= maxAllowed)
                {
                    localResponse = "MAXITEMSREACHED";
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                    return localResponse;
                }

                Inventory inv = itemKey.StartsWith("crew", StringComparison.OrdinalIgnoreCase) ? null : lockedShip.GetInventory(itemKey, false);
                if (inv == null)
                {
                    inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, lockedPlayer.playerID, itemDetails, false);
                    lockedShip.inventory.Add(inv);
                }
                else
                {
                    inv.count++;
                }

                lockedShip.credits -= price;
                lockedShip.dockDate = DateTime.Now;
                Inventory.SaveInventory(inv, connection, transaction);
                Ship.SaveShip(lockedShip, connection, transaction);
                db.ExecuteStoredProcedure(connection, transaction, "CompleteItemRecovery", new Dictionary<String, dynamic>() {
                    { "@RecoveryID", recoveryID },
                    { "@ClaimedAt", DateTime.UtcNow },
                });

                if (itemKey.StartsWith("artifact", StringComparison.OrdinalIgnoreCase))
                {
                    lockedPlayer.artifactsCollected++;
                    Player.SavePlayer(lockedPlayer, connection, transaction);
                }
                localResponse = ProtocolCodes.SUCCESS + "|" + price + "|" + itemKey;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                return localResponse;
            });
            if (lockedPlayer != null)
            {
                player.bankCredits = lockedPlayer.bankCredits;
                player.artifactsCollected = lockedPlayer.artifactsCollected;
            }
            return replayResponse ?? response;
        }

        public String TransactWithBank(long galaxyID, long shipID, int sectorNumber, long portID, String action, int amountToMove, long destinationPlayerID, SectorumUser user, RequestIdentity identity = null)
        {
            if (amountToMove <= 0 || String.IsNullOrWhiteSpace(action))
            {
                return ProtocolCodes.INVALID_QUANTITY;
            }

            action = action.Trim().ToLowerInvariant();
            if (action != "deposit" && action != "withdraw" && action != "transfer")
            {
                return ProtocolCodes.FAILURE;
            }

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            if (player == null || sector == null || !sector.hasPort || sector.portID != portID)
            {
                return ProtocolCodes.FAILURE;
            }

            if (action == "transfer" && (destinationPlayerID <= 0 || destinationPlayerID == player.playerID))
            {
                return ProtocolCodes.FAILURE;
            }

            string replayResponse = null;
            Player lockedPlayer = null;
            Player lockedDestination = null;
            Ship lockedShip = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                IEnumerable<long> playersToLock = action == "transfer"
                    ? new[] { player.playerID, destinationPlayerID }
                    : new[] { player.playerID };
                LockEconomicRowsForPlayers(connection, transaction, galaxyID, portID, shipID, playersToLock, sectorNumber);
                lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                lockedDestination = action == "transfer"
                    ? LoadLockedPlayer(connection, transaction, galaxyID, destinationPlayerID)
                    : null;
                lockedShip = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port lockedPort = LoadLockedPort(connection, transaction, galaxyID, portID);

                if (lockedPlayer == null || lockedShip == null || lockedPort == null
                    || lockedPlayer.currentShipID != shipID
                    || (!lockedPlayer.Location.IsInCore || lockedPlayer.currentSectorNumber != sectorNumber)
                    || lockedShip.owningPlayerID != player.playerID
                    || lockedShip.currentPortID != portID
                    || lockedPort.sectorNumber != sectorNumber
                    || lockedPort.portType != Constants.PORT_TYPE_STARDOCK
                    || (action == "transfer" && lockedDestination == null))
                {
                    return localResponse;
                }

                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "TRANSACT_WITH_BANK", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                if (action == "deposit" && lockedShip.credits >= amountToMove)
                {
                    lockedShip.credits -= amountToMove;
                    lockedPlayer.bankCredits = checked(lockedPlayer.bankCredits + amountToMove);
                    lockedShip.dockDate = DateTime.Now;
                    Ship.SaveShip(lockedShip, connection, transaction);
                    Player.SavePlayer(lockedPlayer, connection, transaction);
                    localResponse = ProtocolCodes.SUCCESS;
                }
                else if (action == "withdraw" && lockedPlayer.bankCredits >= amountToMove)
                {
                    lockedPlayer.bankCredits -= amountToMove;
                    lockedShip.credits = checked(lockedShip.credits + amountToMove);
                    lockedShip.dockDate = DateTime.Now;
                    Ship.SaveShip(lockedShip, connection, transaction);
                    Player.SavePlayer(lockedPlayer, connection, transaction);
                    localResponse = ProtocolCodes.SUCCESS;
                }
                else if (action == "transfer" && lockedPlayer.bankCredits >= amountToMove)
                {
                    lockedPlayer.bankCredits -= amountToMove;
                    lockedDestination.bankCredits = checked(lockedDestination.bankCredits + amountToMove);
                    Player.SavePlayer(lockedPlayer, connection, transaction);
                    Player.SavePlayer(lockedDestination, connection, transaction);
                    localResponse = ProtocolCodes.SUCCESS;
                }
                else
                {
                    localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                }

                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });

            if (response == ProtocolCodes.SUCCESS && replayResponse == null && lockedPlayer != null)
            {
                player.bankCredits = lockedPlayer.bankCredits;
                if (lockedShip != null)
                {
                    player.ships[lockedShip.shipID] = lockedShip;
                }

                if (lockedDestination != null)
                {
                    Player cachedDestination = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, lockedDestination.playerID);
                    if (cachedDestination != null)
                    {
                        cachedDestination.bankCredits = lockedDestination.bankCredits;
                    }
                }
            }

            return replayResponse ?? response;
        }

        public String WithdrawPortOwnerProfit(long galaxyID, long shipID, long portID, int sectorNumber, long amount, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            EconomicRequestClaim existingRequest = player == null ? null : EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "WITHDRAW_PORT_OWNER_PROFIT", identity);
            if (existingRequest != null && !existingRequest.ShouldExecute)
            {
                return existingRequest.StoredResponse;
            }
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player == null || sector == null || amount <= 0 || sector.port == null || sector.port.portID != portID)
            {
                return ProtocolCodes.FAILURE;
            }

            Ship ship = player.GetShip(shipID);
            Port port = sector.port;
            if (ship == null || player.currentShipID != ship.shipID || ship.currentPortID != port.portID || port.owningPlayerID != player.playerID || amount > port.ownerProfitCredits)
            {
                return ProtocolCodes.FAILURE;
            }

            string response = ProtocolCodes.SUCCESS;
            string replayResponse = null;
            long committedBankCredits = player.bankCredits;
            response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) => {
                string localResponse = ProtocolCodes.SUCCESS;
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID);
                port = LoadLockedPort(connection, transaction, galaxyID, portID);
                ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                DataTable playerRows = db.ExecuteSQL(connection, transaction, @"
SELECT CurrentShipID, BankCredits
FROM Player WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                });
                if (port == null || ship == null || playerRows.Rows.Count == 0
                    || port.sectorNumber != sectorNumber || port.owningPlayerID != player.playerID
                    || ship.owningPlayerID != player.playerID || ship.currentPortID != portID
                    || Convert.ToInt64(playerRows.Rows[0]["CurrentShipID"]) != shipID
                    || amount > port.ownerProfitCredits)
                {
                    return ProtocolCodes.FAILURE;
                }
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "WITHDRAW_PORT_OWNER_PROFIT", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                try
                {
                    committedBankCredits = checked(Convert.ToInt64(playerRows.Rows[0]["BankCredits"]) + amount);
                }
                catch (OverflowException)
                {
                    localResponse = ProtocolCodes.FAILURE;
                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                    return localResponse;
                }
                port.ownerProfitCredits -= amount;
                ship.dockDate = DateTime.Now;
                Port.SavePort(port, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                db.ExecuteNonQuery(connection, transaction, @"
UPDATE Player SET BankCredits = @BankCredits
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                    { "@BankCredits", committedBankCredits },
                });
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });

            if (replayResponse != null)
            {
                return replayResponse;
            }

            if (response != ProtocolCodes.SUCCESS)
            {
                return response;
            }

            player.bankCredits = committedBankCredits;
            player.ships[shipID] = ship;
            sector.port = port;

            galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " withdraws port-owner profit.");
            return response;
        }

        public String GetPendingPortCommissionHistory(long galaxyID, long portID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null)
            {
                return ProtocolCodes.SESSION_EXPIRED;
            }

            DataTable owner = db.ExecuteSQL(@"
SELECT OwningPlayerID
FROM Port
WHERE GalaxyID = @GalaxyID AND PortID = @PortID;", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@PortID", portID },
            });
            if (owner.Rows.Count == 0 || Convert.ToInt64(owner.Rows[0]["OwningPlayerID"]) != player.playerID)
            {
                return ProtocolCodes.FAILURE;
            }

            return PortCommissionService.GetHistory(db, galaxyID, portID);
        }

        public String BuyShip(long galaxyID, long shipID, int sectorNumber, String shipClassKey, bool withTradeIn, String newShipName, SectorumUser user, bool transferItems = true, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                Ship committedOldShip = null;
                Ship committedNewShip = null;
                Player lockedPlayer = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    // ExecuteMutationWithRetry can invoke this delegate again after a
                    // transient database failure. Do not let an uncommitted attempt
                    // update the in-memory fleet after a later attempt fails.
                    committedOldShip = null;
                    committedNewShip = null;
                    lockedPlayer = null;
                    LockEconomicRows(connection, transaction, galaxyID, sector.hasPort ? sector.port.portID : 0, shipID, player.playerID, sectorNumber);
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                    Port port = sector.hasPort ? LoadLockedPort(connection, transaction, galaxyID, sector.port.portID) : null;
                    lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);

                    if (ship != null && lockedPlayer != null && lockedPlayer.currentShipID == ship.shipID)
                    {
                        DataTable ownedShips = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Ship
WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID;", new Dictionary<string, object>
                        {
                            { "@GalaxyID", galaxyID },
                            { "@PlayerID", lockedPlayer.playerID }
                        });
                        foreach (DataRow ownedShipRow in ownedShips.Rows)
                        {
                            Ship ownedShip = Ship.LoadShip(ownedShipRow);
                            lockedPlayer.ships[ownedShip.shipID] = ownedShip;
                        }

                        EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                            db, connection, transaction, galaxyID, lockedPlayer.playerID, "BUY_SHIP", identity);
                        if (!claim.ShouldExecute)
                        {
                            replayResponse = claim.StoredResponse;
                            return localResponse;
                        }

                        if (port != null && port.portID == ship.currentPortID)
                        {
                            if (port.portType == Constants.PORT_TYPE_STARDOCK)
                            {
                                ShipClass classToBuy = gc.shipClasses[shipClassKey];

                                if (classToBuy.key == "imperialsovereign" && !lockedPlayer.commissioned)
                                {
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                Corporation lockedCorporation = classToBuy.key == "executiveleviathan"
                                    ? LoadLockedCorporation(connection, transaction, galaxyID, lockedPlayer.corporationID)
                                    : null;
                                if (classToBuy.key == "executiveleviathan" && (lockedPlayer.corporationID == 0
                                    || lockedCorporation == null
                                    || lockedCorporation.owningPlayerID != lockedPlayer.playerID))
                                {
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                if (!classToBuy.purchasable)
                                {
                                    EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                                    return localResponse;
                                }

                                int purchasePrice = classToBuy.shipBaseCost;

                                bool pityDiscount = lockedPlayer.QualifiesForPityShip(ship) && classToBuy.key == "pulseexplorer";

                                if (pityDiscount)
                                {
                                    purchasePrice = 0;
                                }

                                if (withTradeIn)
                                {
                                    ShipClass classToTradeIn = ship.shipClass;
                                    int tradeInPrice = Convert.ToInt32(Math.Floor(classToTradeIn.shipBaseCost * .5));

                                    if (ship.credits + tradeInPrice >= purchasePrice)
                                    {
                                        ship.credits += tradeInPrice;
                                        ship.credits -= purchasePrice;
                                    }
                                    else
                                    {
                                        localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                                        return localResponse;
                                    }
                                }
                                else
                                {
                                    if (ship.credits >= purchasePrice)
                                    {
                                        ship.credits -= purchasePrice;
                                    }
                                    else
                                    {
                                        localResponse = ProtocolCodes.NOT_ENOUGH_CREDITS;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                                        return localResponse;
                                    }
                                }

                                ship.dockDate = DateTime.Now;

                                Ship newShip = new Ship();

                                newShip.galaxyID = galaxyID;
                                newShip.owningPlayerID = lockedPlayer.playerID;
                                newShip.shipClassKey = classToBuy.key;
                                newShip.shipClass = classToBuy;
                                newShip.shipMake = 0;
                                // Keep shipyard purchases named even when a client does not
                                // provide an optional name. This matches the legacy Flutter
                                // client, which uses the shared random ship-name list.
                                newShip.shipName = String.IsNullOrWhiteSpace(newShipName)
                                    ? NameUtil.GetShipName()
                                    : newShipName;
                                newShip.locationType = LocationType.Core; newShip.currentSectorNumber = sectorNumber;
                                // A trade-in replaces the commanded hull. Without a
                                // trade-in, this is an additional shipyard purchase:
                                // leave the current ship commanded and store the new
                                // hull as an unmanned ship at the Stardock.
                                newShip.piloted = withTradeIn;
                                newShip.currentPortID = port.portID;
                                newShip.portCount = 0;
                                newShip.currentPlanetID = 0;
                                newShip.landingCount = 0;
                                newShip.killCount = 0;
                                newShip.password = "";
                                newShip.credits = ship.credits;
                                newShip.originalOwnerName = lockedPlayer.playerName;
                                newShip.dockDate = DateTime.Now;
                                newShip.totalHolds = classToBuy.minHolds;

                                if (pityDiscount)
                                {
                                    newShip.totalHolds = 10;
                                    newShip.fighters = 10;
                                    newShip.shields = 10;
                                }

                                // we save here before doing other things so we can get a shipid (inv transfer needs it)
                                Ship.SaveShip(newShip, connection, transaction);

                                // move cargo and inventory to new ship if requested
                                if (transferItems)
                                {
                                    Ship.MoveCargoAndInventoryToNewPurchasedShip(ship, newShip, connection, transaction);
                                }
                                else
                                {
                                    ship.credits = 0;
                                }

                                if (withTradeIn)
                                {
                                    // Transfer fighters from old ship to new ship up to capacity; refund excess at 50%
                                    int fightersToTransfer = Math.Min(ship.fighters, classToBuy.maxFighters - newShip.fighters);
                                    if (fightersToTransfer > 0)
                                    {
                                        newShip.fighters += fightersToTransfer;
                                        ship.fighters -= fightersToTransfer;
                                    }
                                    int excessFighters = ship.fighters;
                                    newShip.credits += (excessFighters * Convert.ToInt32(galaxy.GetDoubleProperty("fightersBasePrice") * .5));

                                    // Transfer shields from old ship to new ship up to capacity; refund excess at 50%
                                    int shieldsToTransfer = Math.Min(ship.shields, classToBuy.maxShields - newShip.shields);
                                    if (shieldsToTransfer > 0)
                                    {
                                        newShip.shields += shieldsToTransfer;
                                        ship.shields -= shieldsToTransfer;
                                    }
                                    int excessShields = ship.shields;
                                    newShip.credits += (excessShields * Convert.ToInt32(galaxy.GetDoubleProperty("shieldsBasePrice") * .5));

                                    // Refund holds at 50%
                                    newShip.credits += (ship.totalHolds * Convert.ToInt32(galaxy.GetDoubleProperty("holdsBasePrice") * .5));

                                    // Add 50% value of non-moveable inventory items left on old ship (scanners, escape pod, etc.)
                                    foreach (Inventory inv in ship.inventory)
                                    {
                                        if (Ship.UNMOVEABLE_ITEM_KEYS.Contains(inv.itemKey))
                                        {
                                            int itemPrice = galaxy.GetIntProperty(inv.itemKey);
                                            newShip.credits += Convert.ToInt32(Math.Floor(itemPrice * inv.TotalCount * .5));
                                        }
                                    }

                                    // If items were not transferred, refund moveable inventory at 50%
                                    if (!transferItems)
                                    {
                                        foreach (Inventory inv in ship.inventory)
                                        {
                                            if (!Ship.UNMOVEABLE_ITEM_KEYS.Contains(inv.itemKey))
                                            {
                                                int itemPrice = galaxy.GetIntProperty(inv.itemKey);
                                                if (itemPrice > 0)
                                                {
                                                    newShip.credits += Convert.ToInt32(Math.Floor(itemPrice * inv.TotalCount * .5));
                                                }
                                            }
                                        }
                                    }

                                    Message msg = new Message(galaxyID, lockedPlayer.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "removeship");
                                    msg.shipID = ship.shipID;
                                    galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                                    Ship.DeleteShip(galaxyID, shipID, connection, transaction);
                                }
                                else
                                {
                                    Message msg = new Message(galaxyID, lockedPlayer.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                                    msg.shipID = ship.shipID;
                                    galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                                    msg = new Message(galaxyID, lockedPlayer.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "addship");
                                    msg.sectorNumber = sectorNumber;
                                    msg.shipID = newShip.shipID;
                                    galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                                    ship.piloted = true;
                                    Ship.SaveShip(ship, connection, transaction);
                                    // A non-trade-in purchase creates a second hull.
                                    // Keep the commanded old hull in the player's
                                    // fleet cache as well as in SQL.
                                    committedOldShip = ship;
                                }


                                Ship.SaveShip(newShip, connection, transaction);
                                committedNewShip = newShip;

                                lockedPlayer.currentShipID = withTradeIn ? newShip.shipID : lockedPlayer.currentShipID;
                                Player.SavePlayer(lockedPlayer, connection, transaction);

                                if (newShip.shipClass.defaultEscapePod && !newShip.HasEscapePod)
                                {
                                    Inventory inv = Inventory.CreateInventory("itemEscapePod", galaxyID, newShip.shipID, 0, 0, lockedPlayer.playerID, "", false);
                                    inv.count = 1;
                                    Inventory.SaveInventory(inv, connection, transaction);
                                    newShip.inventory.Add(inv);
                                }

                                port.currentShipID = withTradeIn ? newShip.shipID : ship.shipID;
                                Port.SavePort(port, connection, transaction);

                                localResponse = JsonConvert.SerializeObject(newShip);
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                                return localResponse;
                            }
                        }
                    }
                    return localResponse;
                });

                if (replayResponse == null && response != ProtocolCodes.FAILURE && committedNewShip != null && lockedPlayer != null)
                {
                    // The old hull is deleted only in the explicit trade-in branch.
                    // Keep both objects synchronized after the transaction commits;
                    // otherwise getplayer can serialize a fleet that omits the
                    // perfectly valid ship the player just retained.
                    if (withTradeIn)
                    {
                        player.ships.TryRemove(shipID, out _);
                    }
                    else if (committedOldShip != null)
                    {
                        player.ships[committedOldShip.shipID] = committedOldShip;
                    }

                    player.ships[committedNewShip.shipID] = committedNewShip;
                    player.currentShipID = lockedPlayer.currentShipID;
                    player.bankCredits = lockedPlayer.bankCredits;
                }

                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String SellShip(long galaxyID, long shipIDToSell, int sectorNumber, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                bool towStateChanged = false;
                Ship committedPlayerShip = null;
                long committedSoldShipID = 0;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    towStateChanged = false;
                    committedPlayerShip = null;
                    committedSoldShipID = 0;
                    LockEconomicRows(connection, transaction, galaxyID, sector.hasPort ? sector.port.portID : 0, player.currentShipID, player.playerID, sectorNumber);
                    if (shipIDToSell != player.currentShipID)
                    {
                        LoadLockedShip(connection, transaction, galaxyID, shipIDToSell);
                    }
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    Ship shipToSell = playerShip.shipID == shipIDToSell ? playerShip : LoadLockedShip(connection, transaction, galaxyID, shipIDToSell);

                    if (playerShip == null || shipToSell == null)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "SELL_SHIP", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    shipToSell.EnsureValidShipClass();

                    if (playerShip != null && shipToSell != null && playerShip.currentPortID > 0 && playerShip.currentPortID == sector.portID && sector.port.portType == Constants.PORT_TYPE_STARDOCK && !shipToSell.piloted && (playerShip.Location == shipToSell.Location) && shipToSell.currentPlanetID == 0)
                    {
                        int salePrice = Convert.ToInt32(Math.Floor(shipToSell.shipClass.shipBaseCost * .5));

                        // Add 50% value of non-moveable inventory items (scanners, escape pod, etc.)
                        foreach (Inventory inv in shipToSell.inventory)
                        {
                            if (Ship.UNMOVEABLE_ITEM_KEYS.Contains(inv.itemKey))
                            {
                                int itemPrice = galaxy.GetIntProperty(inv.itemKey);
                                salePrice += Convert.ToInt32(Math.Floor(itemPrice * inv.TotalCount * .5));
                            }
                        }

                        if (playerShip.towingShipID == shipToSell.shipID)
                        {
                            playerShip.towingShipID = 0;
                            towStateChanged = true;
                        }

                        // Carried credits belong to the player and must not vanish
                        // when the sold hull is deleted.
                        playerShip.credits += salePrice + shipToSell.credits;
                        playerShip.dockDate = DateTime.Now;

                        Ship.SaveShip(playerShip, connection, transaction);

                        Ship.DeleteShip(galaxyID, shipIDToSell, connection, transaction);

                        committedPlayerShip = playerShip;
                        committedSoldShipID = shipToSell.shipID;

                        Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "removeship");
                        msg.shipID = shipIDToSell;
                        galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                        localResponse = ProtocolCodes.SUCCESS;
                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                        return localResponse;
                    }
                    return localResponse;
                });

                if (replayResponse == null && response == ProtocolCodes.SUCCESS && committedPlayerShip != null)
                {
                    player.ships.TryRemove(committedSoldShipID, out _);
                    player.ships[committedPlayerShip.shipID] = committedPlayerShip;

                    if (towStateChanged)
                    {
                        foreach (Ship cachedShip in galaxyManager.shipOps.GetAllShipsInCache(galaxyID))
                        {
                            if (cachedShip.shipID == committedPlayerShip.shipID)
                            {
                                cachedShip.towingShipID = 0;
                            }
                        }
                    }

                    Message shipChangedMsg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
                    shipChangedMsg.shipID = committedPlayerShip.shipID;
                    shipChangedMsg.sectorNumber = committedPlayerShip.currentSectorNumber ?? 0;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, committedPlayerShip.currentSectorNumber ?? 0, shipChangedMsg);
                }

                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String RepairShip(long galaxyID, long shipIDToRepair, int sectorNumber, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, sector.hasPort ? sector.port.portID : 0, player.currentShipID, player.playerID, sectorNumber);
                    if (shipIDToRepair != player.currentShipID)
                    {
                        LoadLockedShip(connection, transaction, galaxyID, shipIDToRepair);
                    }
                    Ship playerShip = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    Ship shipToRepair = playerShip.shipID == shipIDToRepair ? playerShip : LoadLockedShip(connection, transaction, galaxyID, shipIDToRepair);

                    if (playerShip == null || shipToRepair == null)
                    {
                        return localResponse;
                    }

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "REPAIR_SHIP", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    shipToRepair.EnsureValidShipClass();

                    if (playerShip != null && shipToRepair != null && playerShip.currentPortID > 0 && playerShip.currentPortID == sector.portID && sector.port.portType == Constants.PORT_TYPE_STARDOCK && !shipToRepair.piloted && shipToRepair.disabled && (playerShip.Location == shipToRepair.Location) && shipToRepair.currentPlanetID == 0)
                    {
                        int repairPrice = Convert.ToInt32(Math.Floor(shipToRepair.shipClass.shipBaseCost * .2));
                        if (playerShip.ShipHasInventory("artifactStellarForge", false))
                        {
                            repairPrice = Convert.ToInt32(Math.Floor(shipToRepair.shipClass.shipBaseCost * .1));
                        }

                        if (playerShip.credits >= repairPrice)
                        {
                            playerShip.credits -= repairPrice;
                            playerShip.dockDate = DateTime.Now;

                            Ship.SaveShip(playerShip, connection, transaction);

                            shipToRepair.disabled = false;
                            Ship.SaveShip(shipToRepair, connection, transaction);
                            player.ships[shipToRepair.shipID] = shipToRepair;

                            List<Ship> shipsInCache = galaxyManager.shipOps.GetAllShipsInCache(galaxyID);
                            foreach (Ship cachedShip in shipsInCache)
                            {
                                if (cachedShip.shipID == shipToRepair.shipID)
                                {
                                    cachedShip.disabled = false;
                                }
                            }

                            Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shiprepaired");
                            msg.shipID = shipIDToRepair;
                            galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String RobPortCredits(long galaxyID, long shipID, long portID, int sectorNumber, long creditsToRob, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        int turnsToRobSteal = galaxy.GetIntProperty("turnsToRobSteal");

                        if (!IsPlayerManagedPort(port))
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        if (player.turnsLeft >= turnsToRobSteal && creditsToRob > 0 && creditsToRob <= port.robbableCredits)
                        {
                            double bustRate = galaxy.GetDoubleProperty("portBustChance");
                            double safeNumberToRob = (3.0 / galaxy.GetDoubleProperty("portRobFactor")) * player.experience;
                            double robStealAlignmentThreshold = galaxy.GetDoubleProperty("robStealAlignmentThreshold");

                            if (player.alignment > robStealAlignmentThreshold)
                            {
                                bustRate = 100.0;
                            }

                            if (creditsToRob < safeNumberToRob)
                            {
                                bustRate *= (creditsToRob / safeNumberToRob);
                            }
                            else if (creditsToRob > safeNumberToRob)
                            {
                                double diff = creditsToRob - safeNumberToRob;
                                bustRate *= (1 + (diff / safeNumberToRob));
                            }

                            if (port.lastPlayerToSteal == player.playerID)
                            {
                                bustRate = 100.0;
                            }

                            bustRate += port.portSecurityLevel;

                            player.turnsLeft -= turnsToRobSteal;
                            port.lastPlayerToSteal = player.playerID;

                            if ((app.GetRandom().NextDouble() * 100.0) < bustRate)
                            {
                                // fail                
                                long creditsToLose = Convert.ToInt64((galaxy.GetDoubleProperty("robFailStuffLost") / 100.0) * creditsToRob);

                                bool hasStuffToLose = true;

                                Random rnd = app.GetRandom();

                                int fuelLost = 0;
                                int organicsLost = 0;
                                int equipmentLost = 0;
                                int colonistsLost = 0;
                                int shieldsLost = 0;
                                int fightersLost = 0;
                                int emptyHoldsLost = 0;
                                long creditsLost = 0;

                                do
                                {
                                    int stuff = rnd.Next(7) + 1;

                                    if (stuff == 1) // fuel
                                    {
                                        if (ship.fuelHolds > 0 && ship.totalHolds > 1)
                                        {
                                            fuelLost++;
                                            ship.fuelHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.fuelOnPort++;
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("fuelBasePrice");
                                        }
                                    }
                                    else if (stuff == 2) // organics
                                    {
                                        if (ship.organicsHolds > 0 && ship.totalHolds > 1)
                                        {
                                            organicsLost++;
                                            ship.organicsHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.organicsOnPort++;
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("organicsBasePrice");
                                        }
                                    }
                                    else if (stuff == 3) // equipment
                                    {
                                        if (ship.equipmentHolds > 0 && ship.totalHolds > 1)
                                        {
                                            equipmentLost++;
                                            ship.equipmentHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.equipmentOnPort++;
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("equipmentBasePrice");
                                        }
                                    }
                                    else if (stuff == 4) // colonist holds
                                    {
                                        if (ship.colonistHolds > 0 && ship.totalHolds > 1)
                                        {
                                            colonistsLost++;
                                            ship.colonistHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                // NOTE: they sell the empty hold, and return the people back to Terra - we are NOT selling people
                                                PortEconomy.AddRobbableCreditsToBalance(galaxy, port, galaxy.GetIntProperty("holdsBasePrice"));
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("holdsBasePrice");
                                        }
                                    }
                                    else if (stuff == 5) // shields
                                    {
                                        if (ship.shields > 0)
                                        {
                                            shieldsLost++;
                                            ship.shields--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                PortEconomy.AddRobbableCreditsToBalance(galaxy, port, galaxy.GetIntProperty("shieldsBasePrice"));
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("shieldsBasePrice");
                                        }
                                    }
                                    else if (stuff == 6) // fighters
                                    {
                                        if (ship.fighters > 0)
                                        {
                                            fightersLost++;
                                            ship.fighters--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                PortEconomy.AddRobbableCreditsToBalance(galaxy, port, galaxy.GetIntProperty("fightersBasePrice"));
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("fightersBasePrice");
                                        }
                                    }
                                    else if (stuff == 7) // empty holds
                                    {
                                        if (ship.EmptyHolds > 0)
                                        {
                                            emptyHoldsLost++;
                                            ship.totalHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                PortEconomy.AddRobbableCreditsToBalance(galaxy, port, galaxy.GetIntProperty("holdsBasePrice"));
                                            }
                                            creditsToLose -= galaxy.GetIntProperty("holdsBasePrice");
                                        }
                                    }

                                    hasStuffToLose = ship.totalHolds > 1 || ship.shields > 0 || ship.fighters > 0;

                                } while (hasStuffToLose && creditsToLose > 0);

                                if (creditsToLose < 0)
                                {
                                    creditsToLose = 0;
                                }

                                if (creditsToLose > 0)
                                {
                                    if (creditsToLose >= ship.credits)
                                    {
                                        creditsLost = ship.credits;
                                        creditsToLose -= ship.credits;
                                        ship.credits = 0;
                                        PortEconomy.AddRobbableCreditsToBalance(galaxy, port, creditsLost);
                                    }
                                    else
                                    {
                                        creditsLost = creditsToLose;
                                        creditsToLose = 0;
                                        ship.credits -= creditsLost;
                                        PortEconomy.AddRobbableCreditsToBalance(galaxy, port, creditsLost);
                                    }
                                }

                                Bounty postedBounty = null;
                                // If there's still unpaid debt after stripping cargo and credits, the port posts a bounty
                                if (creditsToLose > 0)
                                {
                                    long bountyReward = creditsToLose * 2;

                                    Bounty bounty = new Bounty();
                                    bounty.galaxyID = galaxyID;
                                    bounty.bountySource = Constants.BOUNTY_SOURCE_POLICE;
                                    bounty.bountyType = Constants.BOUNTY_TYPE_KILL;
                                    bounty.offeringPlayerID = 0; // port-issued, not player-issued
                                    bounty.targetName = player.playerName;
                                    bounty.targetPlayerID = player.playerID;
                                    bounty.reward = bountyReward;
                                    bounty.details = "Wanted for attempted robbery of " + port.portName + ".";
                                    bounty.datePosted = DateTime.Now;
                                    bounty.expireDate = bounty.datePosted.AddDays(7);

                                    // Port funds the bounty from its own credits
                                    if (port.robbableCredits >= bountyReward)
                                    {
                                        port.robbableCredits -= bountyReward;
                                    }
                                    else
                                    {
                                        bounty.reward = port.robbableCredits;
                                        port.robbableCredits = 0;
                                    }

                                    postedBounty = bounty;
                                }

                                int alignmentChange = 0;
                                int experienceChange = Convert.ToInt32(-1 * (galaxy.GetDoubleProperty("robFailXPLoss") / 100.0) * player.experience);

                                player.GiveAlignmentAndExperience(alignmentChange, experienceChange);

                                SavePortActionState(port, ship, player, (connection, transaction) => {
                                    if (postedBounty != null)
                                    {
                                        Bounty.SaveBounty(postedBounty, connection, transaction);
                                    }
                                });
                                if (postedBounty != null)
                                {
                                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, port.portName + " has posted a bounty on " + player.playerName + "!");
                                }

                                return "FAIL"
                                    + Constants.TW_SEPARATOR + alignmentChange
                                    + Constants.TW_SEPARATOR + experienceChange
                                    + Constants.TW_SEPARATOR + fuelLost
                                    + Constants.TW_SEPARATOR + organicsLost
                                    + Constants.TW_SEPARATOR + equipmentLost
                                    + Constants.TW_SEPARATOR + colonistsLost
                                    + Constants.TW_SEPARATOR + shieldsLost
                                    + Constants.TW_SEPARATOR + fightersLost
                                    + Constants.TW_SEPARATOR + emptyHoldsLost
                                    + Constants.TW_SEPARATOR + creditsLost;
                            }
                            else
                            {
                                // success
                                port.robbableCredits -= creditsToRob;
                                ship.credits += creditsToRob;

                                int alignmentChange = 0;
                                int experienceChange = 0;

                                player.GiveAlignmentAndExperience(alignmentChange, experienceChange);

                                SavePortActionState(port, ship, player);

                                DoBountyCompletionCheck(galaxyID, player.playerID, 0, 0, 0, 0, 0, port.portID, 0, creditsToRob);

                                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " robs a port!");

                                return "SUCCESS" + Constants.TW_SEPARATOR + alignmentChange + Constants.TW_SEPARATOR + experienceChange;
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String StealPortHolds(long galaxyID, long shipID, long portID, int sectorNumber, int fuelToSteal, int organicsToSteal, int equipmentToSteal, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        int turnsToRobSteal = galaxy.GetIntProperty("turnsToRobSteal");

                        if (!IsPlayerManagedPort(port))
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        int totalItemsToSteal = fuelToSteal + organicsToSteal + equipmentToSteal;

                        if (player.turnsLeft >= turnsToRobSteal && totalItemsToSteal > 0 && totalItemsToSteal <= ship.EmptyHolds && fuelToSteal <= port.fuelOnPort && organicsToSteal <= port.organicsOnPort && equipmentToSteal <= port.equipmentOnPort)
                        {
                            double bustRate = galaxy.GetDoubleProperty("portBustChance");
                            double safeNumberToSteal = (double)player.experience / (30.0 * (galaxy.GetDoubleProperty("portStealFactor") / 100.0));
                            double robStealAlignmentThreshold = galaxy.GetDoubleProperty("robStealAlignmentThreshold");

                            if (player.alignment > robStealAlignmentThreshold)
                            {
                                bustRate = 100.0;
                            }

                            if (totalItemsToSteal < safeNumberToSteal)
                            {
                                bustRate *= (totalItemsToSteal / safeNumberToSteal);
                            }
                            else if (totalItemsToSteal > safeNumberToSteal)
                            {
                                double diff = totalItemsToSteal - safeNumberToSteal;
                                bustRate *= (1 + (diff / safeNumberToSteal));
                            }

                            if (port.lastPlayerToSteal == player.playerID)
                            {
                                bustRate = 100.0;
                            }

                            bustRate += port.portSecurityLevel;

                            player.turnsLeft -= turnsToRobSteal;
                            port.lastPlayerToSteal = player.playerID;

                            if ((app.GetRandom().NextDouble() * 100.0) < bustRate)
                            {
                                // fail                
                                int holdsToLose = Convert.ToInt32((galaxy.GetDoubleProperty("stealFailHoldsLoss") / 100.0) * ship.totalHolds);

                                Random rnd = app.GetRandom();

                                int fuelLost = 0;
                                int organicsLost = 0;
                                int equipmentLost = 0;
                                int colonistsLost = 0;
                                int emptyHoldsLost = 0;

                                bool hasStuffToLose = false;

                                do
                                {
                                    int stuff = rnd.Next(5) + 1;

                                    if (stuff == 1) // fuel
                                    {
                                        if (ship.fuelHolds > 0 && ship.totalHolds > 1)
                                        {
                                            fuelLost++;
                                            ship.fuelHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.fuelOnPort++;
                                            }
                                            holdsToLose--;
                                        }
                                    }
                                    else if (stuff == 2) // organics
                                    {
                                        if (ship.organicsHolds > 0 && ship.totalHolds > 1)
                                        {
                                            organicsLost++;
                                            ship.organicsHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.organicsOnPort++;
                                            }
                                            holdsToLose--;
                                        }
                                    }
                                    else if (stuff == 3) // equipment
                                    {
                                        if (ship.equipmentHolds > 0 && ship.totalHolds > 1)
                                        {
                                            equipmentLost++;
                                            ship.equipmentHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.equipmentOnPort++;
                                            }
                                            holdsToLose--;
                                        }
                                    }
                                    else if (stuff == 4) // colonists
                                    {
                                        if (ship.colonistHolds > 0 && ship.totalHolds > 1)
                                        {
                                            colonistsLost++;
                                            ship.colonistHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.robbableCredits = Math.Min(port.robbableCredits + galaxy.GetIntProperty("holdsBasePrice"),
                                                    galaxy.GetIntProperty("robberyCashCap", Convert.ToInt32(PortEconomy.DefaultRobberyCashCap)));
                                            }
                                            holdsToLose--;
                                        }
                                    }
                                    else if (stuff == 5) // empty holds
                                    {
                                        if (ship.EmptyHolds > 0 && ship.totalHolds > 1)
                                        {
                                            emptyHoldsLost++;
                                            ship.totalHolds--;
                                            if (port.portType == Constants.PORT_TYPE_STANDARD)
                                            {
                                                port.robbableCredits = Math.Min(port.robbableCredits + galaxy.GetIntProperty("holdsBasePrice"),
                                                    galaxy.GetIntProperty("robberyCashCap", Convert.ToInt32(PortEconomy.DefaultRobberyCashCap)));
                                            }
                                            holdsToLose--;
                                        }
                                    }

                                    hasStuffToLose = ship.totalHolds > 1;

                                } while (hasStuffToLose && holdsToLose > 0);


                                int alignmentChange = 0;
                                int experienceChange = Convert.ToInt32(-1 * (galaxy.GetDoubleProperty("stealFailXPLoss") / 100.0) * player.experience);

                                player.GiveAlignmentAndExperience(alignmentChange, experienceChange);

                                SavePortActionState(port, ship, player);

                                return "FAIL"
                                    + Constants.TW_SEPARATOR + alignmentChange
                                    + Constants.TW_SEPARATOR + experienceChange
                                    + Constants.TW_SEPARATOR + fuelLost
                                    + Constants.TW_SEPARATOR + organicsLost
                                    + Constants.TW_SEPARATOR + equipmentLost
                                    + Constants.TW_SEPARATOR + colonistsLost
                                    + Constants.TW_SEPARATOR + emptyHoldsLost;
                            }
                            else
                            {
                                // success
                                port.fuelOnPort -= fuelToSteal;
                                port.organicsOnPort -= organicsToSteal;
                                port.equipmentOnPort -= equipmentToSteal;

                                ship.fuelHolds += fuelToSteal;
                                ship.organicsHolds += organicsToSteal;
                                ship.equipmentHolds += equipmentToSteal;

                                int alignmentChange = 0;
                                int experienceChange = 0;

                                player.GiveAlignmentAndExperience(alignmentChange, experienceChange);

                                SavePortActionState(port, ship, player);

                                DoBountyCompletionCheck(galaxyID, player.playerID, 0, 0, 0, 0, 0, 0, port.portID, fuelToSteal + organicsToSteal + equipmentToSteal);

                                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " steals from a port!");

                                return "SUCCESS" + Constants.TW_SEPARATOR + alignmentChange + Constants.TW_SEPARATOR + experienceChange;
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String UpgradePort(long galaxyID, long shipID, long portID, int sectorNumber, int fuelUpgrades, int organicsUpgrades, int equipmentUpgrades, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (galaxy == null || player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            EconomicRequestClaim existing = EconomicLedgerService.GetExistingRequest(db, galaxyID, player.playerID, "UPGRADE_PORT", identity);
            if (existing != null && !existing.ShouldExecute)
            {
                return existing.StoredResponse;
            }

            string replayResponse = null;
            Player committedPlayer = null;
            Ship committedShip = null;
            Port committedPort = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(db, connection, transaction, galaxyID, player.playerID, "UPGRADE_PORT", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return localResponse;
                }

                Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port port = LoadLockedPort(connection, transaction, galaxyID, portID);
                Sector sector = LoadLockedSector(connection, transaction, galaxyID, sectorNumber);
                int turnsRequired = galaxy.GetIntProperty("turnsToUpgradePort");
                if (lockedPlayer == null || ship == null || port == null || sector == null
                    || lockedPlayer.currentShipID != ship.shipID || ship.owningPlayerID != lockedPlayer.playerID
                    || ship.currentPortID != port.portID || (!ship.Location.IsInCore || ship.currentSectorNumber != sector.sectorNumber)
                    || !sector.hasPort || sector.portID != port.portID || lockedPlayer.turnsLeft < turnsRequired
                    || !IsPlayerManagedPort(port) || port.portBuildDaysRemaining != 0
                    || fuelUpgrades < 0 || organicsUpgrades < 0 || equipmentUpgrades < 0)
                {
                    return localResponse;
                }

                long upgrades = checked((long)fuelUpgrades + organicsUpgrades + equipmentUpgrades);
                int maxDays = galaxy.GetIntProperty("maxPortUpgradeDays", 30);
                int maxPerPurchase = galaxy.GetIntProperty("maxPortUpgradesPerPurchase", 5);
                double pending = port.pendingUpgrades + port.pendingFuelUpgrades + port.pendingOrganicsUpgrades + port.pendingEquipmentUpgrades;
                int availableDays = Math.Max(0, maxDays - Convert.ToInt32(Math.Ceiling(pending)));
                long unitCost = galaxy.GetIntProperty("portUpgradeCost");
                if (port.owningPlayerID == lockedPlayer.playerID)
                {
                    unitCost = checked(unitCost * 80 / 100);
                }
                long totalCost = checked(upgrades * unitCost);
                if (upgrades <= 0 || upgrades > maxPerPurchase || upgrades > availableDays || totalCost < 0 || ship.credits < totalCost)
                {
                    return localResponse;
                }

                ship.credits = checked(ship.credits - totalCost);
                port.pendingFuelUpgrades += fuelUpgrades;
                port.pendingOrganicsUpgrades += organicsUpgrades;
                port.pendingEquipmentUpgrades += equipmentUpgrades;
                long newHolds = checked(
                    (long)Math.Floor(port.fuelMaxHolds * (fuelUpgrades / 100.0))
                    + (long)Math.Floor(port.organicsMaxHolds * (organicsUpgrades / 100.0))
                    + (long)Math.Floor(port.equipmentMaxHolds * (equipmentUpgrades / 100.0)));
                int alignmentGained = checked((int)Math.Floor(newHolds * .1));
                int xpGained = checked((int)Math.Floor(newHolds * .2));
                lockedPlayer.GiveAlignmentAndExperience(alignmentGained, xpGained);
                lockedPlayer.turnsLeft -= turnsRequired;

                Port.SavePort(port, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                Player.SavePlayer(lockedPlayer, connection, transaction);
                localResponse = "SUCCESS|" + alignmentGained + "|" + xpGained;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                committedPlayer = lockedPlayer;
                committedShip = ship;
                committedPort = port;
                return localResponse;
            });

            if (replayResponse == null && committedPlayer != null)
            {
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "UpgradePort", () =>
                {
                    SynchronizePortMutationCache(galaxyID, sectorNumber, player, committedPlayer, committedShip, committedPort);
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " upgrades a port.");
                });
            }
            return replayResponse ?? response;
        }

        public String UpgradeSecurity(long galaxyID, long shipID, long portID, int sectorNumber, int upgrades, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        if (IsPlayerManagedPort(port) && port.portBuildDaysRemaining == 0 && port.owningPlayerID == player.playerID
                            && upgrades > 0 && (port.portSecurityLevel + upgrades) <= 50)
                        {
                            int upgradeCost = galaxy.GetIntProperty("portSecurityUpgradeCost");

                            if (ship.credits >= (upgrades * upgradeCost))
                            {
                                ship.credits -= (upgrades * upgradeCost);
                                port.portSecurityLevel += upgrades;

                                int alignmentGained = upgrades;
                                int xpGained = upgrades * 2;

                                player.GiveAlignmentAndExperience(alignmentGained, xpGained);

                                SavePortActionState(port, ship, player);

                                return "SUCCESS|" + alignmentGained + "|" + xpGained;
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String UpgradeDefense(long galaxyID, long shipID, long portID, int sectorNumber, int upgrades, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        if (IsPlayerManagedPort(port) && port.portBuildDaysRemaining == 0 && port.owningPlayerID == player.playerID
                            && upgrades > 0 && (port.portDefenseLevel + upgrades) <= 50)
                        {
                            int upgradeCost = galaxy.GetIntProperty("portDefenseUpgradeCost");

                            if (ship.credits >= (upgrades * upgradeCost))
                            {
                                ship.credits -= (upgrades * upgradeCost);
                                port.portDefenseLevel += upgrades;

                                int alignmentGained = upgrades;
                                int xpGained = upgrades * 2;

                                player.GiveAlignmentAndExperience(alignmentGained, xpGained);

                                SavePortActionState(port, ship, player);

                                return "SUCCESS|" + alignmentGained + "|" + xpGained;
                            }
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String BuyPort(long galaxyID, long shipID, long portID, int sectorNumber, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (galaxy == null || player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            EconomicRequestClaim existing = EconomicLedgerService.GetExistingRequest(db, galaxyID, player.playerID, "BUY_PORT", identity);
            if (existing != null && !existing.ShouldExecute) return existing.StoredResponse;

            string replayResponse = null;
            Player committedPlayer = null;
            Ship committedShip = null;
            Port committedPort = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(db, connection, transaction, galaxyID, player.playerID, "BUY_PORT", identity);
                if (!claim.ShouldExecute) { replayResponse = claim.StoredResponse; return localResponse; }

                Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port port = LoadLockedPort(connection, transaction, galaxyID, portID);
                Sector sector = LoadLockedSector(connection, transaction, galaxyID, sectorNumber);
                int turnsRequired = galaxy.GetIntProperty("turnsToBuyPort");
                if (lockedPlayer == null || ship == null || port == null || sector == null
                    || lockedPlayer.currentShipID != ship.shipID || ship.owningPlayerID != lockedPlayer.playerID
                    || ship.currentPortID != port.portID || (!ship.Location.IsInCore || ship.currentSectorNumber != sector.sectorNumber)
                    || !sector.hasPort || sector.portID != port.portID || port.owningPlayerID != 0
                    || !IsPlayerManagedPort(port) || sector.IsImperialSpace || sector.safeZone
                    || port.portBuildDaysRemaining != 0 || lockedPlayer.turnsLeft < turnsRequired)
                {
                    return localResponse;
                }

                long purchaseCost = port.getPortValue();
                if (purchaseCost < 0 || ship.credits < purchaseCost) return localResponse;
                ship.credits = checked(ship.credits - purchaseCost);
                port.owningPlayerID = lockedPlayer.playerID;
                lockedPlayer.turnsLeft -= turnsRequired;
                Port.SavePort(port, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                Player.SavePlayer(lockedPlayer, connection, transaction);
                localResponse = "SUCCESS|0|0";
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                committedPlayer = lockedPlayer;
                committedShip = ship;
                committedPort = port;
                return localResponse;
            });

            if (replayResponse == null && committedPlayer != null)
            {
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "BuyPort", () =>
                {
                    Sector cachedSector = SynchronizePortMutationCache(galaxyID, sectorNumber, player, committedPlayer, committedShip, committedPort);
                    if (cachedSector != null) galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, cachedSector);
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " buys a port.");
                });
            }
            return replayResponse ?? response;
        }

        public String SellPort(long galaxyID, long shipID, long portID, int sectorNumber, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (galaxy == null || player == null)
            {
                return ProtocolCodes.FAILURE;
            }

            EconomicRequestClaim existing = EconomicLedgerService.GetExistingRequest(db, galaxyID, player.playerID, "SELL_PORT", identity);
            if (existing != null && !existing.ShouldExecute) return existing.StoredResponse;

            string replayResponse = null;
            Player committedPlayer = null;
            Ship committedShip = null;
            Port committedPort = null;
            long ownerProfitSettlement = 0;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, portID, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(db, connection, transaction, galaxyID, player.playerID, "SELL_PORT", identity);
                if (!claim.ShouldExecute) { replayResponse = claim.StoredResponse; return localResponse; }

                Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Port port = LoadLockedPort(connection, transaction, galaxyID, portID);
                Sector sector = LoadLockedSector(connection, transaction, galaxyID, sectorNumber);
                int turnsRequired = galaxy.GetIntProperty("turnsToSellPort");
                if (lockedPlayer == null || ship == null || port == null || sector == null
                    || lockedPlayer.currentShipID != ship.shipID || ship.owningPlayerID != lockedPlayer.playerID
                    || ship.currentPortID != port.portID || (!ship.Location.IsInCore || ship.currentSectorNumber != sector.sectorNumber)
                    || !sector.hasPort || sector.portID != port.portID || port.owningPlayerID != lockedPlayer.playerID
                    || !IsPlayerManagedPort(port) || port.portBuildDaysRemaining != 0 || lockedPlayer.turnsLeft < turnsRequired)
                {
                    return localResponse;
                }

                long portValue = port.getPortValue();
                double saleFactor = galaxy.GetDoubleProperty("portSaleFactor") / 100.0;
                if (portValue < 0 || saleFactor < 0 || saleFactor > 1) return localResponse;
                long saleValue = checked(Convert.ToInt64(Math.Floor(portValue * saleFactor)));
                ownerProfitSettlement = Math.Max(0, port.ownerProfitCredits);
                ship.credits = checked(ship.credits + saleValue);
                lockedPlayer.bankCredits = checked(lockedPlayer.bankCredits + ownerProfitSettlement);
                lockedPlayer.turnsLeft -= turnsRequired;
                port.owningPlayerID = 0;
                port.ownerProfitCredits = 0;
                Ship.SaveShip(ship, connection, transaction);
                Port.SavePort(port, connection, transaction);
                Player.SavePlayer(lockedPlayer, connection, transaction);
                localResponse = "SUCCESS|0|0";
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                committedPlayer = lockedPlayer;
                committedShip = ship;
                committedPort = port;
                return localResponse;
            });

            if (replayResponse == null && committedPlayer != null)
            {
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "SellPort", () =>
                {
                    Sector cachedSector = SynchronizePortMutationCache(galaxyID, sectorNumber, player, committedPlayer, committedShip, committedPort);
                    if (cachedSector != null) galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, cachedSector);
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " sells a port and settles " + ownerProfitSettlement + " credits of owner profit into the bank.");
                });
            }
            return replayResponse ?? response;
        }

        public String BuildPort(long galaxyID, long shipID, int sectorNumber, int portClassification, int startProductivity, int startCredits, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (galaxy == null || player == null) return ProtocolCodes.FAILURE;

            EconomicRequestClaim existing = EconomicLedgerService.GetExistingRequest(db, galaxyID, player.playerID, "BUILD_PORT", identity);
            if (existing != null && !existing.ShouldExecute) return existing.StoredResponse;

            string replayResponse = null;
            Player committedPlayer = null;
            Ship committedShip = null;
            Port committedPort = null;
            Sector committedSector = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                string localResponse = ProtocolCodes.FAILURE;
                LockEconomicRows(connection, transaction, galaxyID, 0, shipID, player.playerID, sectorNumber);
                Player lockedPlayer = LoadLockedPlayer(connection, transaction, galaxyID, player.playerID);
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(db, connection, transaction, galaxyID, player.playerID, "BUILD_PORT", identity);
                if (!claim.ShouldExecute) { replayResponse = claim.StoredResponse; return localResponse; }

                Ship ship = LoadLockedShip(connection, transaction, galaxyID, shipID);
                Sector sector = LoadLockedSector(connection, transaction, galaxyID, sectorNumber);
                int turnsRequired = galaxy.GetIntProperty("turnsToBuildPort");
                if (lockedPlayer == null || ship == null || sector == null
                    || lockedPlayer.currentShipID != ship.shipID || ship.owningPlayerID != lockedPlayer.playerID
                    || (!ship.Location.IsInCore || ship.currentSectorNumber != sector.sectorNumber) || ship.currentPortID != 0
                    || lockedPlayer.turnsLeft < turnsRequired || sector.hasPort || sector.IsImperialSpace || sector.safeZone
                    || !Constants.PORT_CLASSIFICATION_MAP.ContainsKey(portClassification)
                    || startProductivity <= 0 || startCredits < 0)
                {
                    return localResponse;
                }

                string classification = Constants.PORT_CLASSIFICATION_MAP[portClassification];
                int startingFuel = classification[0] == 'B' ? 175 : 250;
                int startingOrganics = classification[1] == 'B' ? 175 : 250;
                int startingEquipment = classification[2] == 'B' ? 175 : 250;
                long totalBuildCost = checked(10000L
                    + (long)startingFuel * galaxy.GetIntProperty("fuelBasePrice")
                    + (long)startingOrganics * galaxy.GetIntProperty("organicsBasePrice")
                    + (long)startingEquipment * galaxy.GetIntProperty("equipmentBasePrice")
                    + (long)startProductivity * 35000L
                    + startCredits);
                if (totalBuildCost < 0 || ship.credits < totalBuildCost) return localResponse;

                int[] experienceByClass = { 25, 29, 34, 20, 16, 12, 7, 45 };
                int[] alignmentByClass = { 12, 14, 16, 10, 8, 6, 4, 20 };
                int[] buildDaysByClass = { 6, 7, 8, 5, 4, 3, 2, 10 };
                int classIndex = portClassification - 1;
                ship.credits = checked(ship.credits - totalBuildCost);

                Port port = new Port
                {
                    galaxyID = galaxyID,
                    sectorNumber = sectorNumber,
                    portName = NameUtil.GetPortName(app.GetRandom(), GetUsedPortNames(galaxyID)),
                    portType = Constants.PORT_TYPE_STANDARD,
                    owningPlayerID = lockedPlayer.playerID,
                    owningPlayerName = lockedPlayer.playerName,
                    portClassification = classification,
                    fuelMarketType = classification[0] == 'B' ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER,
                    organicsMarketType = classification[1] == 'B' ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER,
                    equipmentMarketType = classification[2] == 'B' ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER,
                    fuelOnPort = startingFuel,
                    organicsOnPort = startingOrganics,
                    equipmentOnPort = startingEquipment,
                    fuelMaxHolds = startingFuel * 10,
                    organicsMaxHolds = startingOrganics * 10,
                    equipmentMaxHolds = startingEquipment * 10,
                    creditsOnPort = startCredits,
                    robbableCredits = Math.Min(startCredits, galaxy.GetIntProperty("robberyCashCap", Convert.ToInt32(PortEconomy.DefaultRobberyCashCap))),
                    productivityPct = startProductivity,
                    portBuildDaysRemaining = buildDaysByClass[classIndex]
                };
                port.fuelPriceVariance = port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 75 : -75;
                port.organicsPriceVariance = port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 75 : -75;
                port.equipmentPriceVariance = port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 75 : -75;

                int alignmentGained = alignmentByClass[classIndex];
                int xpGained = experienceByClass[classIndex];
                lockedPlayer.GiveAlignmentAndExperience(alignmentGained, xpGained);
                lockedPlayer.turnsLeft -= turnsRequired;
                Port.SavePort(port, connection, transaction);
                sector.portID = port.portID;
                sector.hasPort = true;
                sector.portType = port.portType;
                sector.portClassification = port.portClassification;
                Sector.SaveSector(sector, connection, transaction);
                Ship.SaveShip(ship, connection, transaction);
                Player.SavePlayer(lockedPlayer, connection, transaction);
                localResponse = "SUCCESS|" + alignmentGained + "|" + xpGained;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, lockedPlayer.playerID, identity, localResponse);
                committedPlayer = lockedPlayer;
                committedShip = ship;
                committedPort = port;
                committedSector = sector;
                return localResponse;
            });

            if (replayResponse == null && committedPlayer != null)
            {
                RunPostCommitSafely(galaxyID, user.userID, player.playerID, "BuildPort", () =>
                {
                    Sector cachedSector = SynchronizePortMutationCache(galaxyID, sectorNumber, player, committedPlayer, committedShip, committedPort);
                    if (cachedSector != null)
                    {
                        cachedSector.portID = committedSector.portID;
                        cachedSector.hasPort = true;
                        cachedSector.portType = committedSector.portType;
                        cachedSector.portClassification = committedSector.portClassification;
                        cachedSector.port = committedPort;
                        galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, player, cachedSector);
                    }
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " builds a new port!");
                });
            }
            return replayResponse ?? response;
        }

        public String PostBounty(long galaxyID, long shipID, int sectorNumber, int bountySource, int bountyType, long reward, String targetName, int expireDays, String jobDetails, SectorumUser user, RequestIdentity identity = null)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                string replayResponse = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    LockEconomicRows(connection, transaction, galaxyID, sector.hasPort ? sector.portID : 0, player.currentShipID, player.playerID, sectorNumber);
                    
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    if (ship == null || ship.shipID != shipID) return localResponse;

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "POST_BOUNTY", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    if (sector.hasPort && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        if (port.portType == Constants.PORT_TYPE_STARDOCK)
                        {
                            if (reward > 0 && ship.credits >= reward && (bountySource == 1 || bountySource == 2) && (bountyType >= 1 && bountyType <= 7))
                            {
                                Bounty bounty = new Bounty();
                                bounty.galaxyID = galaxyID;
                                bounty.bountySource = bountySource;
                                bounty.bountyType = bountyType;
                                bounty.offeringPlayerID = player.playerID;
                                bounty.targetName = targetName != null ? targetName.Trim() : "";
                                bounty.reward = reward;
                                bounty.details = jobDetails ?? "";
                                bounty.datePosted = DateTime.Now;

                                if (expireDays > 0)
                                {
                                    bounty.expireDate = bounty.datePosted.AddDays(expireDays);
                                }

                                // so far so good, now we check for the target name
                                if (bountyType == Constants.BOUNTY_TYPE_ROB_CREDITS || bountyType == Constants.BOUNTY_TYPE_STEAL_INVENTORY || bountyType == Constants.BOUNTY_TYPE_DESTROY_PORT)
                                {
                                    // name a port sector number
                                    int targetSectorNumber = 0;
                                    int.TryParse(targetName, out targetSectorNumber);

                                    Sector targetSector = galaxyManager.sectorOps.GetSector(galaxyID, targetSectorNumber);

                                    if (targetSector != null && targetSector.hasPort)
                                    {
                                        Player owningPlayer = targetSector.port.owningPlayerID > 0 ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetSector.port.owningPlayerID) : null;

                                        if (bountySource == Constants.BOUNTY_SOURCE_POLICE && owningPlayer == null || owningPlayer.alignment >= 0)
                                        {
                                            localResponse = ProtocolCodes.INVALID_TARGET;
                                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                            return localResponse;
                                        }

                                        if (bountySource == Constants.BOUNTY_SOURCE_UNDERGROUND && owningPlayer != null && owningPlayer.alignment < 0)
                                        {
                                            localResponse = ProtocolCodes.INVALID_TARGET;
                                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                            return localResponse;
                                        }

                                        bounty.targetPortID = targetSector.port.portID;
                                    }
                                    else
                                    {
                                        localResponse = ProtocolCodes.INVALID_TARGET;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }

                                }
                                else if (bountyType == Constants.BOUNTY_TYPE_DESTROY_PLANET || bountyType == Constants.BOUNTY_TYPE_CLAIM_PLANET)
                                {
                                    // name a planet
                                    Planet planet = galaxyManager.planetOps.GetPlanetFromDatabase(galaxyID, 0, targetName);

                                    if (planet != null)
                                    {
                                        Player owningPlayer = planet.owningPlayerID > 0 ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, planet.owningPlayerID) : null;

                                        if (bountySource == Constants.BOUNTY_SOURCE_POLICE && owningPlayer == null || owningPlayer.alignment >= 0)
                                        {
                                            localResponse = ProtocolCodes.INVALID_TARGET;
                                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                            return localResponse;
                                        }

                                        if (bountySource == Constants.BOUNTY_SOURCE_UNDERGROUND && owningPlayer != null && owningPlayer.alignment < 0)
                                        {
                                            localResponse = ProtocolCodes.INVALID_TARGET;
                                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                            return localResponse;
                                        }

                                        bounty.targetPlanetID = planet.planetID;
                                    }
                                    else
                                    {
                                        localResponse = ProtocolCodes.INVALID_TARGET;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }
                                }
                                else
                                {
                                    // name a player
                                    Player targetPlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, targetName);

                                    if (targetPlayer == null)
                                    {
                                        localResponse = ProtocolCodes.INVALID_TARGET;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }

                                    if (bountySource == Constants.BOUNTY_SOURCE_POLICE && targetPlayer.alignment >= 0)
                                    {
                                        localResponse = ProtocolCodes.INVALID_TARGET;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }

                                    if (bountySource == Constants.BOUNTY_SOURCE_UNDERGROUND && targetPlayer.alignment < 0)
                                    {
                                        localResponse = ProtocolCodes.INVALID_TARGET;
                                        EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                        return localResponse;
                                    }

                                    bounty.targetPlayerID = targetPlayer.playerID;
                                }

                                Bounty.SaveBounty(bounty, connection, transaction);
                                ship.credits -= bounty.reward;
                                ship.dockDate = DateTime.Now;
                                Ship.SaveShip(ship, connection, transaction);

                                galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, "A new bounty has been posted!");

                                localResponse = ProtocolCodes.SUCCESS;
                                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                                return localResponse;
                            }
                        }
                    }
                    return localResponse;
                });
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public List<Bounty> GetActiveBountiesList(long galaxyID, bool targetRed, bool targetBlue)
        {
            List<Bounty> bounties = new List<Bounty>();

            int bountySource = 0;

            if (targetRed && targetBlue)
            {
                // if both are true or both are false, we send in 0, which means "all"
                bountySource = 0;
            }
            else if (targetRed)
            {
                bountySource = Constants.BOUNTY_SOURCE_POLICE;
            }
            else if (targetBlue)
            {
                bountySource = Constants.BOUNTY_SOURCE_UNDERGROUND;
            }

            DataTable dt = db.ExecuteStoredProcedure("GetBounties", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                 { "@BountySource", bountySource },
                });

            if (dt.Rows.Count > 0)
            {
                foreach (DataRow dr in dt.Rows)
                {
                    Bounty bounty = Bounty.LoadBounty(dr);
                    bounties.Add(bounty);
                }
            }

            return bounties;
        }

        public String GetActiveBounties(long galaxyID, bool targetRed, bool targetBlue, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            List<Bounty> bounties = new List<Bounty>();

            if (player != null)
            {
                bounties = GetActiveBountiesList(galaxyID, targetRed, targetBlue);
            }

            return JsonConvert.SerializeObject(bounties);
        }

        public Bounty GetBounty(long galaxyID, long bountyID)
        {
            List<Bounty> bounties = GetActiveBountiesList(galaxyID, false, false);

            foreach (Bounty b in bounties)
            {
                if (b.bountyID == bountyID)
                {
                    return b;
                }
            }

            return null;
        }

        public void DoBountyCompletionCheck(long galaxyID, long claimingPlayerID, long playerIDKilled, long playerIDPodded, long planetIDClaimed, long planetIDDestroyed, long portIDDestroyed, long portIDRobbedCredits, long portIDStoleHolds, long amountTaken)
        {
            List<Bounty> bounties = GetActiveBountiesList(galaxyID, false, false);

            DateTime now = DateTime.Now;

            // first clear expired bounties
            List<long> expiredBountyIDs = new List<long>();
            foreach (Bounty bounty in bounties)
            {
                if (bounty.expireDate > bounty.datePosted && bounty.expireDate < now)
                {
                    expiredBountyIDs.Add(bounty.bountyID);

                    db.ExecuteStoredProcedure("DeleteBounty", new Dictionary<String, dynamic>() {
                        { "@BountyID", bounty.bountyID },
                    });
                }
            }

            bounties.RemoveAll((b) => expiredBountyIDs.Contains(b.bountyID));

            foreach (Bounty bounty in bounties)
            {
                bool bountyIsSatisfied = false;

                if (bounty.bountyType == Constants.BOUNTY_TYPE_KILL)
                {
                    if (playerIDKilled == bounty.targetPlayerID)
                    {
                        bountyIsSatisfied = true;
                    }
                }
                else if (bounty.bountyType == Constants.BOUNTY_TYPE_POD_OR_KILL)
                {
                    if (playerIDKilled == bounty.targetPlayerID || playerIDPodded == bounty.targetPlayerID)
                    {
                        bountyIsSatisfied = true;
                    }
                }
                else if (bounty.bountyType == Constants.BOUNTY_TYPE_ROB_CREDITS)
                {
                    if (portIDRobbedCredits == bounty.targetPortID && (bounty.targetAmount == 0 || amountTaken > bounty.targetAmount))
                    {
                        bountyIsSatisfied = true;
                    }
                }
                else if (bounty.bountyType == Constants.BOUNTY_TYPE_STEAL_INVENTORY)
                {
                    if (portIDStoleHolds == bounty.targetPortID && (bounty.targetAmount == 0 || amountTaken > bounty.targetAmount))
                    {
                        bountyIsSatisfied = true;
                    }
                }
                else if (bounty.bountyType == Constants.BOUNTY_TYPE_DESTROY_PORT)
                {
                    if (portIDDestroyed == bounty.targetPortID)
                    {
                        bountyIsSatisfied = true;
                    }
                }
                else if (bounty.bountyType == Constants.BOUNTY_TYPE_DESTROY_PLANET)
                {
                    if (planetIDDestroyed == bounty.targetPlanetID)
                    {
                        bountyIsSatisfied = true;
                    }
                }
                else if (bounty.bountyType == Constants.BOUNTY_TYPE_CLAIM_PLANET)
                {
                    if (planetIDClaimed == bounty.targetPlanetID)
                    {
                        bountyIsSatisfied = true;
                    }
                }

                if (bountyIsSatisfied)
                {
                    bounty.completed = true;
                    bounty.rewardReservedForPlayerID = claimingPlayerID;
                    Bounty.SaveBounty(bounty);

                    Message msg = new Message(galaxyID, -1, claimingPlayerID, Constants.MESSAGE_TYPE_PLAYER, "bountycompleted");
                    msg.data = "BOUNTY COMPLETED FOR $" + bounty.reward + "! GO TO STARDOCK TO CLAIM!";
                    app.galaxyManager.messenger.SendPlayerMessage(galaxyID, claimingPlayerID, msg, true);
                }
            }
        }

        public String ClaimBounty(long galaxyID, long bountyID, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                string replayResponse = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    
                    db.ExecuteSQL(connection, transaction, @"
                        SELECT BountyID FROM Bounty WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND BountyID = @BountyID;", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@BountyID", bountyID },
                    });

                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID);
                    
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    if (ship == null) return localResponse;

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "CLAIM_BOUNTY", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    DataTable dt = db.ExecuteSQL(connection, transaction, @"
                        SELECT * FROM Bounty WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND BountyID = @BountyID;", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@BountyID", bountyID },
                    });

                    if (dt.Rows.Count > 0)
                    {
                        Bounty bounty = Bounty.LoadBounty(dt.Rows[0]);
                        if (bounty != null && bounty.completed && bounty.rewardReservedForPlayerID == player.playerID)
                        {
                            long reward = bounty.reward;

                            if (ship.ShipHasInventory("crewBountyHunter", false)) 
                            {
                                reward = Convert.ToInt64(reward * 1.5);
                            }

                            ship.credits += reward;
                            ship.dockDate = DateTime.Now;
                            Ship.SaveShip(ship, connection, transaction);

                            db.ExecuteStoredProcedure(connection, transaction, "DeleteBounty", new Dictionary<String, dynamic>() {
                                { "@BountyID", bounty.bountyID },
                            });

                            galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " claims a bounty and earns " + reward + " credits!");

                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String WithdrawBounty(long galaxyID, long bountyID, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                string replayResponse = null;
                string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
                {
                    string localResponse = ProtocolCodes.FAILURE;
                    
                    db.ExecuteSQL(connection, transaction, @"
                        SELECT BountyID FROM Bounty WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND BountyID = @BountyID;", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@BountyID", bountyID },
                    });

                    LockEconomicRows(connection, transaction, galaxyID, 0, player.currentShipID, player.playerID);
                    
                    Ship ship = LoadLockedShip(connection, transaction, galaxyID, player.currentShipID);
                    if (ship == null) return localResponse;

                    EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                        db, connection, transaction, galaxyID, player.playerID, "WITHDRAW_BOUNTY", identity);
                    if (!claim.ShouldExecute)
                    {
                        replayResponse = claim.StoredResponse;
                        return localResponse;
                    }

                    DataTable dt = db.ExecuteSQL(connection, transaction, @"
                        SELECT * FROM Bounty WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND BountyID = @BountyID;", new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID },
                        { "@BountyID", bountyID },
                    });

                    if (dt.Rows.Count > 0)
                    {
                        Bounty bounty = Bounty.LoadBounty(dt.Rows[0]);
                        if (bounty != null && !bounty.completed && bounty.bountyID == bountyID && bounty.offeringPlayerID == player.playerID)
                        {
                            ship.credits += bounty.reward;
                            Ship.SaveShip(ship, connection, transaction);

                            db.ExecuteStoredProcedure(connection, transaction, "DeleteBounty", new Dictionary<String, dynamic>() {
                                { "@BountyID", bounty.bountyID },
                            });

                            localResponse = ProtocolCodes.SUCCESS;
                            EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                            return localResponse;
                        }
                    }
                    return localResponse;
                });
                return replayResponse ?? response;
            }

            return ProtocolCodes.FAILURE;
        }

        public String PostTavernWallMessage(long galaxyID, long tavernPortID, int tavernSource, String message, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                TavernWallMessage twm = new TavernWallMessage();
                twm.galaxyID = galaxyID;
                twm.tavernPortID = tavernPortID;
                twm.tavernSource = tavernSource;
                twm.postingPlayerID = player.playerID;
                twm.message = message;
                twm.datePosted = DateTime.Now;

                TavernWallMessage.SaveTavernWallMessage(twm);

                // Tavern Wall announcements are intentionally anonymous. Do not
                // associate the news entry with the posting player or name them
                // in its display text.
                galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, "Someone posted on the Tavern Wall! \"" + message.Replace("\"", "") + "\"");

                return twm.tavernWallMessageID.ToString();
            }

            return ProtocolCodes.FAILURE;
        }

        public String DeleteTavernWallMessage(long galaxyID, long tavernWallMessageID, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                TavernWallMessage.DeleteTavernWallMessage(tavernWallMessageID, player.playerID);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetTavernWallMessages(long galaxyID, long tavernPortID, int tavernSource, SectorumUser user)
        {

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                List<TavernWallMessage> messages = new List<TavernWallMessage>();

                DataTable dt = db.ExecuteStoredProcedure("GetTavernWallMessages", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@TavernPortID", tavernPortID },
                    { "@TavernSource", tavernSource },
                });

                if (dt.Rows.Count > 0)
                {
                    foreach (DataRow dr in dt.Rows)
                    {
                        TavernWallMessage msg = TavernWallMessage.LoadTavernWallMessage(dr);
                        msg.PrepareForSerialization();
                        messages.Add(msg);
                    }
                }

                return JsonConvert.SerializeObject(messages);
            }

            return ProtocolCodes.FAILURE;
        }

        public String PlayerWinsOrLosesMoney(long galaxyID, long portID, long amount, String validationString, SectorumUser user, RequestIdentity identity = null)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            if (player == null) return ProtocolCodes.FAILURE;

            EconomicRequestClaim existing = EconomicLedgerService.GetExistingRequest(
                db, galaxyID, player.playerID, "LEGACY_CASINO_SETTLEMENT", identity);
            if (existing != null && !existing.ShouldExecute) return existing.StoredResponse;

            string replayResponse = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                LockEconomicRows(connection, transaction, galaxyID, portID, player.currentShipID, player.playerID);
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "LEGACY_CASINO_SETTLEMENT", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE + "_LEGACY_CASINO_DISABLED";
                }

                string localResponse = ProtocolCodes.FAILURE + "_LEGACY_CASINO_DISABLED";
                EconomicLedgerService.CompleteRequest(
                    db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });
            return replayResponse ?? response;
        }

        public String CasinoCommand(long galaxyID, long shipID, int sectorNumber, String game, String arg1, String arg2, String arg3, String arg4, String arg5, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player != null && sector != null)
            {
                Ship ship = player.ships[shipID];

                if (ship != null && player.currentShipID == ship.shipID)
                {
                    if (sector.hasPort && sector.portID == ship.currentPortID)
                    {
                        Port port = sector.port;

                        CasinoGame casinoGame = CasinoGameFactory.GetCasinoGame(game);

                        Dictionary<String, String> casinoData = new Dictionary<String, String>(); 

                        if (player.casinoData.ContainsKey(game))
                        {
                            casinoData = player.casinoData[game];
                        }
                        else
                        {
                            player.casinoData[game] = casinoData;
                        }

                        try
                        {
                            return casinoGame.RunGameCommand(player, user, casinoData, arg1, arg2, arg3, arg4, arg5);
                        }
                        catch (Exception ex)
                        {
                            LogError(0, user.userID, player.playerID, "RunCasinoCommand", $"game={game}, args={arg1},{arg2},{arg3},{arg4},{arg5}", ex.Message, ex.StackTrace);
                            return ProtocolCodes.FAILURE;
                        }
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String RenamePort(long galaxyID, long shipID, int sectorNumber, long portID, String newPortName, SectorumUser user)
        {
            const int maxPortNameLength = 24;

            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            Port port = sector != null ? sector.port : null;
            Ship ship = player?.GetShip(shipID);

            newPortName = (newPortName ?? "").Trim();
            bool validName = newPortName.Length > 0 &&
                             newPortName.Length <= maxPortNameLength &&
                             newPortName.All(c => (c >= 'A' && c <= 'Z') ||
                                                  (c >= 'a' && c <= 'z') ||
                                                  (c >= '0' && c <= '9') ||
                                                  c == ' ' ||
                                                  c == '-' ||
                                                  c == '#' ||
                                                  c == '_');
            bool activeShipContext = player != null &&
                                     ship != null &&
                                     player.currentShipID == ship.shipID;

            if (player != null && sector != null && port != null && activeShipContext && validName && port.portID == portID && port.owningPlayerID == player.playerID && IsPlayerManagedPort(port))
            {
                DataTable dt = db.ExecuteSQL("SELECT * FROM Port WHERE GalaxyID = @GalaxyID AND UPPER(PortName) = UPPER(@PortName)", new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID },
                    { "@PortName", newPortName }
                });

                if (dt.Rows.Count > 0)
                {
                    return "NAMEALREADYEXISTS";
                }
                else
                {
                    galaxyManager.AddGalaxyLogEntry(galaxyID, player.playerID, false, player.playerName + " renames a port.");

                    port.portName = newPortName;
                    Port.SavePort(port);

                    Message msg = new Message(galaxyID, player.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "portrenamed", newPortName);
                    msg.portID = portID;
                    galaxyManager.messenger.SendSectorMessage(galaxyID, sectorNumber, msg);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public bool CanAccessPveContractBoard(Galaxy galaxy, Player player, Ship ship, long portID)
        {
            return galaxy != null && player != null && ship != null
                && galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy) > 0
                && galaxy.galaxyID == player.galaxyID && ship.galaxyID == galaxy.galaxyID
                && ship.owningPlayerID == player.playerID && player.currentShipID == ship.shipID
                && portID > 0 && ship.currentPortID == portID && ship.currentPlanetID == 0;
        }
    }
}
