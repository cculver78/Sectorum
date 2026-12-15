using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using Sectorum.Models;

namespace Sectorum.Services
{
    /// <summary>
    /// Authoritative, deterministic calculations shared by direct trades and
    /// planetary trade agreements.
    /// </summary>
    public static class PortEconomy
    {
        public const int DefaultRobberyFundingPct = 5;
        public const long DefaultRobberyCashCap = 100000;

        public static int GetDailyVariancePct(long galaxyID, long portID, DateTime marketDate)
        {
            return GetDailyVariancePct(galaxyID, portID, marketDate, 5);
        }

        public static int GetDailyVariancePct(long galaxyID, long portID, DateTime marketDate, int rangePct)
        {
            rangePct = Math.Max(0, Math.Min(100, rangePct));
            if (rangePct == 0)
            {
                return 0;
            }

            unchecked
            {
                uint hash = 2166136261;
                hash = Mix(hash, galaxyID);
                hash = Mix(hash, portID);
                hash = Mix(hash, marketDate.Date.Ticks);

                return (int)(hash % (uint)((rangePct * 2) + 1)) - rangePct;
            }
        }

        public static DateTime GetMarketDate()
        {
            return DateTime.UtcNow.Date;
        }

        public static int GetCommodityBasePrice(Galaxy galaxy, string goodsType)
        {
            if (goodsType == "fuel")
            {
                return galaxy.GetIntProperty("fuelBasePrice");
            }

            if (goodsType == "organics")
            {
                return galaxy.GetIntProperty("organicsBasePrice");
            }

            if (goodsType == "equipment")
            {
                return galaxy.GetIntProperty("equipmentBasePrice");
            }

            return 0;
        }

        public static int GetCommodityInventory(Port port, string goodsType)
        {
            if (goodsType == "fuel")
            {
                return port.fuelOnPort;
            }

            if (goodsType == "organics")
            {
                return port.organicsOnPort;
            }

            if (goodsType == "equipment")
            {
                return port.equipmentOnPort;
            }

            return 0;
        }

        public static int GetCommodityCapacity(Port port, string goodsType)
        {
            if (goodsType == "fuel")
            {
                return port.fuelMaxHolds;
            }

            if (goodsType == "organics")
            {
                return port.organicsMaxHolds;
            }

            if (goodsType == "equipment")
            {
                return port.equipmentMaxHolds;
            }

            return 0;
        }

        public static int GetCommodityMarketType(Port port, string goodsType)
        {
            if (goodsType == "fuel")
            {
                return port.fuelMarketType;
            }

            if (goodsType == "organics")
            {
                return port.organicsMarketType;
            }

            if (goodsType == "equipment")
            {
                return port.equipmentMarketType;
            }

            return 0;
        }

        public static long GetMarginalTotal(Galaxy galaxy, Port port, string goodsType, int quantity, bool sellsToPlayer)
        {
            return GetMarginalTotal(galaxy, port, goodsType, quantity, sellsToPlayer, GetMarketDate());
        }

        public static long GetMarginalTotal(Galaxy galaxy, Port port, string goodsType, int quantity, bool sellsToPlayer, DateTime marketDate)
        {
            return GetMarginalTotal(galaxy, port, goodsType, quantity, sellsToPlayer, marketDate, 0);
        }

        public static long GetMarginalTotal(Galaxy galaxy, Port port, string goodsType, int quantity, bool sellsToPlayer, DateTime marketDate, int discountPct)
        {
            int directorModifierPct = SectorumApp.Instance?.galaxyManager?.galaxyDirectorService?.GetActiveMarketModifierPct(galaxy.galaxyID, port.portID, goodsType) ?? 0;
            return GetMarginalTotal(galaxy, port, goodsType, quantity, sellsToPlayer, marketDate, discountPct, directorModifierPct);
        }

        public static long GetMarginalTotal(Galaxy galaxy, Port port, string goodsType, int quantity, bool sellsToPlayer,
            DateTime marketDate, int discountPct, int directorModifierPct)
        {
            int inventory = GetCommodityInventory(port, goodsType);
            int capacity = GetCommodityCapacity(port, goodsType);
            int basePrice = GetCommodityBasePrice(galaxy, goodsType);

            if (quantity <= 0 || capacity <= 0 || basePrice <= 0)
            {
                return 0;
            }

            if (sellsToPlayer && quantity > inventory)
            {
                return 0;
            }

            if (!sellsToPlayer && quantity > capacity - inventory)
            {
                return 0;
            }

            int varianceRangePct = galaxy.GetIntProperty("portDailyVarianceRangePct", 5);
            int dailyVariancePct = GetDailyVariancePct(galaxy.galaxyID, port.portID, marketDate, varianceRangePct);
            if (directorModifierPct < -30 || directorModifierPct > 30)
            {
                return 0;
            }
            dailyVariancePct += directorModifierPct;
            decimal p0 = RoundHalfUp(basePrice * (1m + (dailyVariancePct / 100m)));
            decimal discountMultiplier = 1m - (Clamp(discountPct, 0, 100) / 100m);
            decimal midpointInventory = sellsToPlayer
                ? inventory - 0.5m
                : inventory + 0.5m;
            decimal u = Clamp(midpointInventory / capacity, 0m, 1m);
            decimal multiplier = sellsToPlayer
                ? 1.20m - (0.50m * u)
                : 1.30m - (0.50m * u);

            decimal unitPrice = RoundHalfUp(p0 * multiplier);
            unitPrice = Clamp(unitPrice, 1m, Math.Max(1m, basePrice * 4m));
            if (discountPct > 0)
            {
                unitPrice = Math.Max(1m, Math.Floor(unitPrice * discountMultiplier));
            }

            checked
            {
                return Convert.ToInt64(unitPrice) * quantity;
            }
        }

        public static string GetQuoteVersion(Galaxy galaxy, Port port, Ship ship, string goodsType, bool buying, DateTime marketDate)
        {
            string directorModifierVersion = SectorumApp.Instance?.galaxyManager?.galaxyDirectorService?.GetActiveMarketModifierVersion(galaxy.galaxyID, port.portID, goodsType) ?? "none";
            return GetQuoteVersion(galaxy, port, ship, goodsType, buying, marketDate, directorModifierVersion);
        }

        public static string GetQuoteVersion(Galaxy galaxy, Port port, Ship ship, string goodsType, bool buying, DateTime marketDate, string directorModifierVersion)
        {
            string payload = String.Join("|", new[] {
                galaxy.galaxyID.ToString(CultureInfo.InvariantCulture),
                port.portID.ToString(CultureInfo.InvariantCulture),
                port.sectorNumber.ToString(CultureInfo.InvariantCulture),
                goodsType ?? "",
                buying ? "BUY" : "SELL",
                marketDate.Date.Ticks.ToString(CultureInfo.InvariantCulture),
                GetCommodityMarketType(port, goodsType).ToString(CultureInfo.InvariantCulture),
                GetCommodityInventory(port, goodsType).ToString(CultureInfo.InvariantCulture),
                GetCommodityCapacity(port, goodsType).ToString(CultureInfo.InvariantCulture),
                directorModifierVersion,
                ship.shipID.ToString(CultureInfo.InvariantCulture),
                ship.ShipHasInventory("artifactMerchantsAmulet", false) ? "AMULET" : "NO_AMULET",
                ship.ShipHasInventory("crewCargoSpecialist", false) ? "CARGO_SPECIALIST" : "NO_CARGO_SPECIALIST",
            });

            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
                return String.Concat(hash.Take(12).Select(value => value.ToString("x2")));
            }
        }

        public static Dictionary<long, int> AllocateProportionally(IDictionary<long, int> requests, int availableQuantity)
        {
            Dictionary<long, int> allocations = requests == null
                ? new Dictionary<long, int>()
                : requests.Keys.ToDictionary(planetID => planetID, planetID => 0);
            if (requests == null || requests.Count == 0 || availableQuantity <= 0)
            {
                return allocations;
            }

            List<KeyValuePair<long, int>> eligible = requests
                .Where(request => request.Value > 0)
                .OrderBy(request => request.Key)
                .ToList();
            long totalRequested = eligible.Sum(request => (long)request.Value);
            int fill = Convert.ToInt32(Math.Min(availableQuantity, Math.Min(Int32.MaxValue, totalRequested)));
            if (fill <= 0)
            {
                return allocations;
            }

            List<Tuple<long, long>> remainders = new List<Tuple<long, long>>();
            int allocated = 0;
            foreach (KeyValuePair<long, int> request in eligible)
            {
                long scaled = (long)request.Value * fill;
                int share = Convert.ToInt32(scaled / totalRequested);
                allocations[request.Key] = share;
                allocated += share;
                remainders.Add(Tuple.Create(request.Key, scaled % totalRequested));
            }

            foreach (Tuple<long, long> remainder in remainders
                .OrderByDescending(item => item.Item2)
                .ThenBy(item => item.Item1)
                .Take(fill - allocated))
            {
                allocations[remainder.Item1]++;
            }

            return allocations;
        }

        public static int GetOneUnitPrice(Galaxy galaxy, Port port, string goodsType, bool sellsToPlayer)
        {
            long total = GetMarginalTotal(galaxy, port, goodsType, 1, sellsToPlayer);
            return total > Int32.MaxValue ? Int32.MaxValue : Convert.ToInt32(total);
        }

        public static long CalculateRobberyFunding(long purchaseTotal, double fundingPct, long cap, long currentBalance)
        {
            if (purchaseTotal <= 0 || fundingPct <= 0 || cap <= 0)
            {
                return 0;
            }

            long funding = Convert.ToInt64(Math.Floor(purchaseTotal * (fundingPct / 100.0)));
            if (funding <= 0)
            {
                return 0;
            }

            return Math.Max(0, Math.Min(funding, cap - Math.Max(0, currentBalance)));
        }

        public static long AddRobbableCredits(Galaxy galaxy, Port port, long purchaseTotal, long buyerPlayerID)
        {
            if (galaxy == null || port == null || port.portType != Constants.PORT_TYPE_STANDARD || purchaseTotal <= 0)
            {
                return 0;
            }

            if (port.owningPlayerID > 0 && port.owningPlayerID == buyerPlayerID)
            {
                return 0;
            }

            double fundingPct = galaxy.GetDoubleProperty("robberyFundingPct", DefaultRobberyFundingPct);
            long cap = galaxy.GetIntProperty("robberyCashCap", Convert.ToInt32(DefaultRobberyCashCap));
            long currentBalance = Math.Max(0, Math.Min(cap, port.robbableCredits));
            long funding = CalculateRobberyFunding(purchaseTotal, fundingPct, cap, currentBalance);
            port.robbableCredits = currentBalance + funding;
            return funding;
        }

        public static void AddRobbableCreditsToBalance(Galaxy galaxy, Port port, long amount)
        {
            if (galaxy == null || port == null || port.portType != Constants.PORT_TYPE_STANDARD || amount <= 0)
            {
                return;
            }

            long cap = galaxy.GetIntProperty("robberyCashCap", Convert.ToInt32(DefaultRobberyCashCap));
            long currentBalance = Math.Max(0, Math.Min(cap, port.robbableCredits));
            port.robbableCredits = Math.Min(cap, currentBalance + amount);
        }

        private static decimal RoundHalfUp(decimal value)
        {
            return Math.Floor(value + 0.5m);
        }

        private static decimal Clamp(decimal value, decimal min, decimal max)
        {
            return Math.Min(max, Math.Max(min, value));
        }

        private static uint Mix(uint hash, long value)
        {
            unchecked
            {
                for (int i = 0; i < sizeof(long); i++)
                {
                    hash ^= (byte)(value >> (i * 8));
                    hash *= 16777619;
                }

                return hash;
            }
        }
    }
}
