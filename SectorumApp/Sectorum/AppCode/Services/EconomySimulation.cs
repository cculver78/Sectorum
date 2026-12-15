using System;
using System.Collections.Generic;
using System.Linq;

using Sectorum.Models;

namespace Sectorum.Services
{
    public sealed class EconomySimulationAgreement
    {
        public long PortID { get; set; }
        public int FuelProduction { get; set; }
        public int OrganicsProduction { get; set; }
        public int EquipmentProduction { get; set; }
        public int FuelSellPct { get; set; }
        public int OrganicsSellPct { get; set; }
        public int EquipmentSellPct { get; set; }
        public int FuelBuyWeight { get; set; }
        public int OrganicsBuyWeight { get; set; }
        public int EquipmentBuyWeight { get; set; }
        public long TraderPlayerID { get; set; }
        public long Treasury { get; set; }
    }

    public sealed class EconomySimulationResult
    {
        public int Days { get; set; }
        public int PortCount { get; set; }
        public int ActivePlayerCount { get; set; }
        public long CreditsCreated { get; set; }
        public long CreditsRemoved { get; set; }
        public long CommodityThroughput { get; set; }
        public long OwnerCommissionTotal { get; set; }
        public long RobbableCreditsCreated { get; set; }
        // Port-only simulations do not contain planets or agreement proceeds;
        // this remains zero until a planet settlement model is supplied.
        public long TreasuryGrowth { get; set; }
        public double AverageRouteLifespanDays { get; set; }
        public double AverageRecoveryDays { get; set; }
        public double MedianRouteProfitability { get; set; }
        public double TopOnePercentRouteProfitability { get; set; }
        public double ZeroInventoryPct { get; set; }
        public double FullInventoryPct { get; set; }
        public List<long> DailyNetCurrency { get; private set; } = new List<long>();

        public long NetCurrency => CreditsCreated - CreditsRemoved;
    }

    /// <summary>
    /// In-memory, deterministic economy harness. It deliberately models only
    /// port settlement and directional recovery; it never writes game state or
    /// calls the live database.
    /// </summary>
    public static class EconomySimulation
    {
        public static EconomySimulationResult Run(Galaxy galaxy, IList<Port> sourcePorts, int days, int seed, int activePlayerCount, IList<EconomySimulationAgreement> agreements = null)
        {
            if (galaxy == null || sourcePorts == null)
            {
                throw new ArgumentNullException();
            }

            List<Port> ports = sourcePorts.Select(p => (Port)p.Clone()).ToList();
            Random random = new Random(seed);
            EconomySimulationResult result = new EconomySimulationResult {
                Days = Math.Max(0, days),
                PortCount = ports.Count,
                ActivePlayerCount = Math.Max(0, activePlayerCount),
            };
            List<double> routeProfits = new List<double>();
            List<int> routeLifespans = new List<int>();
            Dictionary<long, int> routeStartDays = new Dictionary<long, int>();
            List<int> recoveryDays = new List<int>();
            Dictionary<string, int> boundaryDays = new Dictionary<string, int>();
            DateTime startDate = new DateTime(2026, 1, 1);

            for (int day = 0; day < result.Days; day++)
            {
                long createdToday = 0;
                long removedToday = 0;
                foreach (Port port in ports)
                {
                    if (port.portType != Constants.PORT_TYPE_STANDARD)
                    {
                        continue;
                    }

                    ApplyDirectionalRecovery(port);
                    if (agreements != null)
                    {
                        foreach (EconomySimulationAgreement agreement in agreements.Where(a => a != null && a.PortID == port.portID))
                        {
                            SimulateAgreement(galaxy, port, agreement, startDate.AddDays(day), result);
                        }
                    }

                    int playerDemand = Math.Max(1, result.ActivePlayerCount / Math.Max(1, ports.Count));
                    long routeProfit = 0;
                    SimulateCommodity(galaxy, port, "fuel", playerDemand, random, startDate.AddDays(day), ref createdToday, ref removedToday, ref routeProfit, result, boundaryDays, recoveryDays, day);
                    SimulateCommodity(galaxy, port, "organics", playerDemand, random, startDate.AddDays(day), ref createdToday, ref removedToday, ref routeProfit, result, boundaryDays, recoveryDays, day);
                    SimulateCommodity(galaxy, port, "equipment", playerDemand, random, startDate.AddDays(day), ref createdToday, ref removedToday, ref routeProfit, result, boundaryDays, recoveryDays, day);
                    routeProfits.Add(routeProfit);
                    if (routeProfit != 0 && !routeStartDays.ContainsKey(port.portID))
                    {
                        routeStartDays[port.portID] = day;
                    }
                    else if (routeProfit == 0 && routeStartDays.ContainsKey(port.portID))
                    {
                        routeLifespans.Add(day - routeStartDays[port.portID]);
                        routeStartDays.Remove(port.portID);
                    }
                }

                result.CreditsCreated += createdToday;
                result.CreditsRemoved += removedToday;
                result.DailyNetCurrency.Add(createdToday - removedToday);
            }

            foreach (int startDay in routeStartDays.Values)
            {
                routeLifespans.Add(Math.Max(0, result.Days - startDay));
            }

            if (routeProfits.Count > 0)
            {
                routeProfits.Sort();
                result.MedianRouteProfitability = Median(routeProfits);
                int topCount = Math.Max(1, (int)Math.Ceiling(routeProfits.Count * .01));
                result.TopOnePercentRouteProfitability = routeProfits.Skip(Math.Max(0, routeProfits.Count - topCount)).Average();
            }

            result.AverageRouteLifespanDays = routeLifespans.Count == 0 ? 0 : routeLifespans.Average();
            result.AverageRecoveryDays = recoveryDays.Count == 0 ? 0 : recoveryDays.Average();
            int inventorySlots = ports.Count * 3;
            int zeroSlots = 0;
            int fullSlots = 0;
            foreach (Port port in ports)
            {
                CountBoundary(port.fuelOnPort, port.fuelMaxHolds, ref zeroSlots, ref fullSlots);
                CountBoundary(port.organicsOnPort, port.organicsMaxHolds, ref zeroSlots, ref fullSlots);
                CountBoundary(port.equipmentOnPort, port.equipmentMaxHolds, ref zeroSlots, ref fullSlots);
            }

            result.ZeroInventoryPct = inventorySlots == 0 ? 0 : zeroSlots * 100.0 / inventorySlots;
            result.FullInventoryPct = inventorySlots == 0 ? 0 : fullSlots * 100.0 / inventorySlots;
            return result;
        }

        private static void SimulateAgreement(Galaxy galaxy, Port port, EconomySimulationAgreement agreement, DateTime marketDate, EconomySimulationResult result)
        {
            int[] production = { Math.Max(0, agreement.FuelProduction), Math.Max(0, agreement.OrganicsProduction), Math.Max(0, agreement.EquipmentProduction) };
            int[] sellPct = {
                Math.Max(0, Math.Min(100, agreement.FuelSellPct)),
                Math.Max(0, Math.Min(100, agreement.OrganicsSellPct)),
                Math.Max(0, Math.Min(100, agreement.EquipmentSellPct))
            };
            int[] buyWeights = { Math.Max(0, agreement.FuelBuyWeight), Math.Max(0, agreement.OrganicsBuyWeight), Math.Max(0, agreement.EquipmentBuyWeight) };
            int[] marketTypes = { port.fuelMarketType, port.organicsMarketType, port.equipmentMarketType };
            string[] goodsTypes = { "fuel", "organics", "equipment" };
            long creditsEarned = 0;

            for (int i = 0; i < goodsTypes.Length; i++)
            {
                if (marketTypes[i] != Constants.MARKET_TYPE_BUY_FROM_PLAYER)
                {
                    continue;
                }

                int requested = Convert.ToInt32(Math.Floor(production[i] * (sellPct[i] / 100.0)));
                int inventory = PortEconomy.GetCommodityInventory(port, goodsTypes[i]);
                int capacity = PortEconomy.GetCommodityCapacity(port, goodsTypes[i]);
                int quantity = Math.Min(requested, Math.Max(0, capacity - inventory));
                if (quantity <= 0)
                {
                    continue;
                }

                long total = PortEconomy.GetMarginalTotal(galaxy, port, goodsTypes[i], quantity, false, marketDate);
                SetCommodityInventory(port, goodsTypes[i], inventory + quantity);
                creditsEarned += total;
                result.CreditsCreated += total;
                result.CommodityThroughput += quantity;
                AddOwnerCommission(galaxy, port, agreement.TraderPlayerID, total, result);
            }

            long creditsRemaining = creditsEarned;
            int totalBuyWeight = 0;
            for (int i = 0; i < goodsTypes.Length; i++)
            {
                if (marketTypes[i] == Constants.MARKET_TYPE_SELL_TO_PLAYER)
                {
                    totalBuyWeight += buyWeights[i];
                }
            }

            for (int i = 0; i < goodsTypes.Length; i++)
            {
                if (creditsRemaining <= 0 || totalBuyWeight <= 0 || marketTypes[i] != Constants.MARKET_TYPE_SELL_TO_PLAYER || buyWeights[i] <= 0)
                {
                    continue;
                }

                long budget = i == goodsTypes.Length - 1
                    ? creditsRemaining
                    : Convert.ToInt64(Math.Floor(creditsEarned * (buyWeights[i] / (double)totalBuyWeight)));
                int inventory = PortEconomy.GetCommodityInventory(port, goodsTypes[i]);
                long firstUnitPrice = Math.Max(1, PortEconomy.GetMarginalTotal(galaxy, port, goodsTypes[i], 1, true, marketDate));
                int quantity = Math.Min(inventory, Convert.ToInt32(Math.Min(Int32.MaxValue, budget / firstUnitPrice)));
                while (quantity > 0 && PortEconomy.GetMarginalTotal(galaxy, port, goodsTypes[i], quantity, true, marketDate) > budget)
                {
                    quantity--;
                }

                if (quantity <= 0)
                {
                    continue;
                }

                long total = PortEconomy.GetMarginalTotal(galaxy, port, goodsTypes[i], quantity, true, marketDate);
                SetCommodityInventory(port, goodsTypes[i], inventory - quantity);
                creditsRemaining -= total;
                result.CreditsRemoved += total;
                result.CommodityThroughput += quantity;
                result.RobbableCreditsCreated += PortEconomy.AddRobbableCredits(galaxy, port, total, agreement.TraderPlayerID);
                AddOwnerCommission(galaxy, port, agreement.TraderPlayerID, total, result);
            }

            long deposited = Math.Max(0, creditsRemaining);
            agreement.Treasury += deposited;
            result.TreasuryGrowth += deposited;
        }

        private static void AddOwnerCommission(Galaxy galaxy, Port port, long traderPlayerID, long tradeValue, EconomySimulationResult result)
        {
            if (port.owningPlayerID > 0 && port.owningPlayerID != traderPlayerID && tradeValue > 0)
            {
                result.OwnerCommissionTotal += Math.Max(0, Convert.ToInt64(Math.Floor(tradeValue * galaxy.GetDoubleProperty("ownedPortTradeCommissionPct", 5.0) / 100.0)));
            }
        }

        private static void SimulateCommodity(Galaxy galaxy, Port port, string goodsType, int playerDemand, Random random, DateTime marketDate, ref long createdToday, ref long removedToday, ref long routeProfit, EconomySimulationResult result, Dictionary<string, int> boundaryDays, List<int> recoveryDays, int day)
        {
            int inventory = PortEconomy.GetCommodityInventory(port, goodsType);
            int capacity = PortEconomy.GetCommodityCapacity(port, goodsType);
            int marketType = PortEconomy.GetCommodityMarketType(port, goodsType);
            if (capacity <= 0)
            {
                return;
            }

            int quantity = Math.Min(Math.Max(1, playerDemand), Math.Max(1, capacity / 20));
            quantity = random.Next(quantity + 1);
            if (marketType == Constants.MARKET_TYPE_SELL_TO_PLAYER)
            {
                quantity = Math.Min(quantity, inventory);
                if (quantity > 0)
                {
                    long total = PortEconomy.GetMarginalTotal(galaxy, port, goodsType, quantity, true, marketDate);
                    inventory -= quantity;
                    SetCommodityInventory(port, goodsType, inventory);
                    removedToday += total;
                    routeProfit -= total;
                    result.CommodityThroughput += quantity;
                    if (port.owningPlayerID > 0)
                    {
                        long commission = (long)Math.Floor(total * galaxy.GetDoubleProperty("ownedPortTradeCommissionPct", 5.0) / 100.0);
                        result.OwnerCommissionTotal += Math.Max(0, commission);
                    }
                    long before = port.robbableCredits;
                    long funding = PortEconomy.CalculateRobberyFunding(total, galaxy.GetDoubleProperty("robberyFundingPct", 5.0), galaxy.GetIntProperty("robberyCashCap", 100000), before);
                    port.robbableCredits = Math.Min(galaxy.GetIntProperty("robberyCashCap", 100000), Math.Max(0, before) + funding);
                    result.RobbableCreditsCreated += funding;
                }
            }
            else if (marketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER)
            {
                quantity = Math.Min(quantity, Math.Max(0, capacity - inventory));
                if (quantity > 0)
                {
                    long total = PortEconomy.GetMarginalTotal(galaxy, port, goodsType, quantity, false, marketDate);
                    inventory += quantity;
                    SetCommodityInventory(port, goodsType, inventory);
                    createdToday += total;
                    routeProfit += total;
                    result.CommodityThroughput += quantity;
                }
            }

            string boundaryKey = port.portID + ":" + goodsType;
            bool atBoundary = inventory == 0 || inventory == capacity;
            if (atBoundary && !boundaryDays.ContainsKey(boundaryKey))
            {
                boundaryDays[boundaryKey] = day;
            }
            else if (!atBoundary && boundaryDays.ContainsKey(boundaryKey))
            {
                recoveryDays.Add(Math.Max(0, day - boundaryDays[boundaryKey]));
                boundaryDays.Remove(boundaryKey);
            }
        }

        private static void ApplyDirectionalRecovery(Port port)
        {
            double productivity = Math.Max(0, port.productivityPct) / 100.0;
            int amountFuel = Convert.ToInt32(Math.Floor(Math.Max(0, port.fuelMaxHolds) * productivity));
            int amountOrganics = Convert.ToInt32(Math.Floor(Math.Max(0, port.organicsMaxHolds) * productivity));
            int amountEquipment = Convert.ToInt32(Math.Floor(Math.Max(0, port.equipmentMaxHolds) * productivity));
            ApplyRecovery(ref port.fuelOnPort, port.fuelMaxHolds, port.fuelMarketType, amountFuel);
            ApplyRecovery(ref port.organicsOnPort, port.organicsMaxHolds, port.organicsMarketType, amountOrganics);
            ApplyRecovery(ref port.equipmentOnPort, port.equipmentMaxHolds, port.equipmentMarketType, amountEquipment);
        }

        private static void ApplyRecovery(ref int inventory, int capacity, int marketType, int amount)
        {
            if (marketType == Constants.MARKET_TYPE_SELL_TO_PLAYER)
            {
                inventory = Math.Min(capacity, inventory + amount);
            }
            else if (marketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER)
            {
                inventory = Math.Max(0, inventory - amount);
            }
        }

        private static void SetCommodityInventory(Port port, string goodsType, int value)
        {
            if (goodsType == "fuel") port.fuelOnPort = value;
            else if (goodsType == "organics") port.organicsOnPort = value;
            else if (goodsType == "equipment") port.equipmentOnPort = value;
        }

        private static void CountBoundary(int inventory, int capacity, ref int zero, ref int full)
        {
            if (inventory <= 0) zero++;
            if (capacity > 0 && inventory >= capacity) full++;
        }

        private static double Median(List<double> values)
        {
            int middle = values.Count / 2;
            return values.Count % 2 == 0 ? (values[middle - 1] + values[middle]) / 2.0 : values[middle];
        }
    }
}
