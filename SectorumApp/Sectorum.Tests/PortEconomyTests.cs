using System;
using System.Collections.Generic;

using NUnit.Framework;
using Sectorum;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PortEconomyTests
    {
        [Test]
        public void ShipUpgradesAreNotRestrictedByCommodityTradeLimit()
        {
            Assert.AreEqual(10000, PortOps.GetRequestedQuantityLimit("fuel", 120000, 10000));
            Assert.AreEqual(120000, PortOps.GetRequestedQuantityLimit("fighter", 120000, 10000));
            Assert.AreEqual(120000, PortOps.GetRequestedQuantityLimit("shield", 120000, 10000));
            Assert.AreEqual(120000, PortOps.GetRequestedQuantityLimit("hold", 120000, 10000));
        }

        [Test]
        public void DailyVarianceIsDeterministicAndBounded()
        {
            DateTime date = new DateTime(2026, 8, 2);
            int first = PortEconomy.GetDailyVariancePct(7, 313, date);
            int second = PortEconomy.GetDailyVariancePct(7, 313, date);

            Assert.AreEqual(first, second);
            Assert.That(first, Is.InRange(-5, 5));

            foreach (int range in new[] { 0, 2, 5, 10 })
            {
                int variance = PortEconomy.GetDailyVariancePct(7, 313, date, range);
                Assert.That(variance, Is.InRange(-range, range));
            }
        }

        [Test]
        public void MarginalTotalUsesInventoryAndDirection()
        {
            Galaxy galaxy = CreateGalaxy();

            Port port = new Port {
                galaxyID = 7,
                portID = 313,
                fuelOnPort = 800,
                fuelMaxHolds = 1000
            };

            long portSaleTotal = PortEconomy.GetMarginalTotal(galaxy, port, "fuel", 10, true);
            long portPurchaseTotal = PortEconomy.GetMarginalTotal(galaxy, port, "fuel", 10, false);

            Assert.That(portSaleTotal, Is.GreaterThan(0));
            Assert.That(portPurchaseTotal, Is.GreaterThan(0));
            Assert.That(portSaleTotal, Is.LessThan(portPurchaseTotal));
            Assert.That(PortEconomy.GetMarginalTotal(galaxy, port, "fuel", 201, true), Is.EqualTo(0));
            Assert.That(PortEconomy.GetMarginalTotal(galaxy, port, "fuel", 201, false), Is.EqualTo(0));
            Assert.That(PortEconomy.GetMarginalTotal(galaxy, CreateFuelPort(0, 0), "fuel", 1, false), Is.EqualTo(0));
        }

        [Test]
        public void BoundaryPricesMatchTheApprovedCurveForEveryCommodityAndDirection()
        {
            Galaxy galaxy = CreateGalaxy();
            decimal[] levels = { 0m, .10m, .25m, .50m, .75m, .90m, 1m };
            Dictionary<string, int[]> expectedSales = new Dictionary<string, int[]> {
                { "fuel", new[] { 29, 28, 26, 23, 20, 18, 17 } },
                { "organics", new[] { 109, 105, 98, 86, 75, 68, 64 } },
                { "equipment", new[] { 60, 58, 54, 48, 41, 38, 35 } },
            };
            Dictionary<string, int[]> expectedPurchases = new Dictionary<string, int[]> {
                { "fuel", new[] { 31, 30, 28, 25, 22, 20, 19 } },
                { "organics", new[] { 118, 114, 107, 96, 84, 77, 73 } },
                { "equipment", new[] { 65, 63, 59, 53, 46, 43, 40 } },
            };

            foreach (string goodsType in new[] { "fuel", "organics", "equipment" })
            {
                for (int i = 0; i < levels.Length; i++)
                {
                    Port salePort = CreatePortAtUtilization(goodsType, levels[i], true);
                    Port purchasePort = CreatePortAtUtilization(goodsType, levels[i], false);
                    Assert.AreEqual(expectedSales[goodsType][i], PortEconomy.GetMarginalTotal(galaxy, salePort, goodsType, 1, true), goodsType + " sale at " + levels[i]);
                    Assert.AreEqual(expectedPurchases[goodsType][i], PortEconomy.GetMarginalTotal(galaxy, purchasePort, goodsType, 1, false), goodsType + " purchase at " + levels[i]);
                }
            }
        }

        [Test]
        public void AdvertisedUnitPriceRemainsFixedWithinATrade()
        {
            Galaxy galaxy = CreateGalaxy();
            Port sellingPort = CreateFuelPort(8000, 10000);
            Port buyingPort = CreateFuelPort(1000, 10000);

            Assert.AreEqual(
                PortEconomy.GetMarginalTotal(galaxy, sellingPort, "fuel", 1, true) * 1000,
                PortEconomy.GetMarginalTotal(galaxy, sellingPort, "fuel", 1000, true));
            Assert.AreEqual(
                PortEconomy.GetMarginalTotal(galaxy, buyingPort, "fuel", 1, false) * 1000,
                PortEconomy.GetMarginalTotal(galaxy, buyingPort, "fuel", 1000, false));
        }

        [Test]
        public void PerUnitMerchantDiscountRemainsFixedWithinATrade()
        {
            Galaxy galaxy = CreateGalaxy();
            Port port = CreateFuelPort(8000, 10000);
            long unitPrice = PortEconomy.GetMarginalTotal(galaxy, port, "fuel", 1, true, PortEconomy.GetMarketDate(), 10);
            long total = PortEconomy.GetMarginalTotal(galaxy, port, "fuel", 1000, true, PortEconomy.GetMarketDate(), 10);

            Assert.AreEqual(unitPrice * 1000, total);
        }

        [Test]
        public void DirectorMarketModifierIsAppliedOnceToBothTradeDirections()
        {
            Galaxy galaxy = CreateGalaxy();
            Port sellingPort = CreateFuelPort(8000, 10000);
            Port buyingPort = CreateFuelPort(1000, 10000);
            DateTime marketDate = new DateTime(2026, 8, 2);

            Assert.AreEqual(23, PortEconomy.GetMarginalTotal(galaxy, sellingPort, "fuel", 1, true, marketDate, 0, 20));
            Assert.AreEqual(36, PortEconomy.GetMarginalTotal(galaxy, buyingPort, "fuel", 1, false, marketDate, 0, 20));
            Assert.AreEqual(0, PortEconomy.GetMarginalTotal(galaxy, sellingPort, "fuel", 1, true, marketDate, 0, 31));
        }

        [Test]
        public void DirectorModifierIdentityAndExpiryChangeQuoteVersion()
        {
            Galaxy galaxy = CreateGalaxy();
            Port port = CreateFuelPort(8000, 10000);
            Ship ship = new Ship { shipID = 88 };
            DateTime marketDate = new DateTime(2026, 8, 2);

            string original = PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate, "none");
            string active = PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate, "12:20:638950000000000000");
            string renewed = PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate, "13:20:638950000000000000");
            string expired = PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate, "none");

            Assert.AreNotEqual(original, active);
            Assert.AreNotEqual(active, renewed);
            Assert.AreEqual(original, expired);
        }

        [Test]
        public void ProportionalAllocationUsesLargestRemainderAndStablePlanetIDTieBreak()
        {
            Dictionary<long, int> equal = PortEconomy.AllocateProportionally(
                new Dictionary<long, int> { { 20, 1000 }, { 10, 1000 } }, 1000);
            Assert.AreEqual(500, equal[10]);
            Assert.AreEqual(500, equal[20]);

            Dictionary<long, int> tiedRemainder = PortEconomy.AllocateProportionally(
                new Dictionary<long, int> { { 20, 999 }, { 10, 1001 } }, 1000);
            Assert.AreEqual(501, tiedRemainder[10]);
            Assert.AreEqual(499, tiedRemainder[20]);
        }

        [Test]
        public void QuoteVersionIgnoresUnrelatedShipBalanceChanges()
        {
            Galaxy galaxy = CreateGalaxy();
            Port port = CreateFuelPort(8000, 10000);
            Ship ship = new Ship { shipID = 88, currentPortID = port.portID, totalHolds = 100, credits = 50000 };
            DateTime marketDate = new DateTime(2026, 8, 2);

            string initial = PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate);
            Assert.AreEqual(initial, PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate));
            port.fuelOnPort--;
            Assert.AreNotEqual(initial, PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate));
            port.fuelOnPort++;
            ship.credits--;
            Assert.AreEqual(initial, PortEconomy.GetQuoteVersion(galaxy, port, ship, "fuel", true, marketDate));
        }

        [Test]
        public void RobberyFundingIsPercentageBasedAndCapped()
        {
            Assert.AreEqual(500, PortEconomy.CalculateRobberyFunding(10000, 5, 100000, 0));
            Assert.AreEqual(100, PortEconomy.CalculateRobberyFunding(10000, 5, 100000, 99900));
            Assert.AreEqual(0, PortEconomy.CalculateRobberyFunding(10000, 5, 100000, 100000));
        }

        [Test]
        public void ExternalPurchasesFundRobbableCreditsButOwnerSelfTradeDoesNot()
        {
            Galaxy galaxy = new Galaxy { galaxyID = 7 };
            galaxy.properties["robberyFundingPct"] = "5";
            galaxy.properties["robberyCashCap"] = "1000";

            Port port = new Port {
                galaxyID = 7,
                portID = 313,
                portType = Constants.PORT_TYPE_STANDARD,
                owningPlayerID = 42
            };

            Assert.AreEqual(500, PortEconomy.AddRobbableCredits(galaxy, port, 10000, 99));
            Assert.AreEqual(500, port.robbableCredits);
            Assert.AreEqual(0, PortEconomy.AddRobbableCredits(galaxy, port, 10000, 42));
            Assert.AreEqual(500, port.robbableCredits);
            Assert.AreEqual(500, PortEconomy.AddRobbableCredits(galaxy, port, 10000, 99));
            Assert.AreEqual(1000, port.robbableCredits);
        }

        [Test]
        public void ExternalPortCommissionUsesConfiguredPercentage()
        {
            Galaxy galaxy = new Galaxy();
            galaxy.properties["ownedPortTradeCommissionPct"] = "5";

            Assert.AreEqual(500, PortCommissionService.CalculateCommission(galaxy, 10000));
            Assert.AreEqual(2, PortCommissionService.CalculateCommission(galaxy, 44));
            Assert.AreEqual(0, PortCommissionService.CalculateCommission(galaxy, 0));
        }

        [Test]
        public void MissedDirectionalIntervalsAreCappedAtThree()
        {
            Galaxy galaxy = CreateGalaxy();
            Port port = new Port {
                galaxyID = 7,
                portID = 313,
                portType = Constants.PORT_TYPE_STANDARD,
                fuelMarketType = Constants.MARKET_TYPE_SELL_TO_PLAYER,
                fuelOnPort = 0,
                fuelMaxHolds = 1000,
                productivityPct = 10,
                lastEconomyExturnAt = DateTime.UtcNow.AddDays(-10),
            };

            int applied = port.ApplyDueDirectionalEconomy(galaxy, 1.0, DateTime.UtcNow, TimeSpan.FromDays(1));

            Assert.AreEqual(3, applied);
            Assert.AreEqual(300, port.fuelOnPort);
        }

        [Test]
        public void AuthoritativelyReloadedPlanetsReceiveTheirProductionClass()
        {
            PlanetClass oceanic = new PlanetClass {
                classKey = "O",
                maxOrganicsProduction = 50000,
            };
            Planet planet = new Planet { planetID = 1383, planetClassKey = "O" };

            GalaxyOps.HydratePlanetClasses(
                new[] { planet },
                new Dictionary<string, PlanetClass> { { "O", oceanic } });

            Assert.AreSame(oceanic, planet.planetClass);
            Assert.AreEqual(50000, planet.planetClass.maxOrganicsProduction);
        }

        [Test]
        public void AuthoritativePlanetReloadFailsWhenClassMetadataIsMissing()
        {
            Planet planet = new Planet { planetID = 1383, planetClassKey = "O" };

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                GalaxyOps.HydratePlanetClasses(new[] { planet }, new Dictionary<string, PlanetClass>()));

            StringAssert.Contains("Planet class 'O' is unavailable", exception.Message);
        }

        [Test]
        public void AgreementProductionIsNotSuppressedByFullPlanetStorage()
        {
            int production = Planet.CalculateCommodityProductionAmount(85066, 1, 50000, 1.0, false);

            Assert.AreEqual(50000, production);
        }

        private static Galaxy CreateGalaxy()
        {
            Galaxy galaxy = new Galaxy { galaxyID = 7 };
            galaxy.properties["fuelBasePrice"] = "24";
            galaxy.properties["organicsBasePrice"] = "91";
            galaxy.properties["equipmentBasePrice"] = "50";
            galaxy.properties["portDailyVarianceRangePct"] = "0";
            return galaxy;
        }

        private static Port CreateFuelPort(int inventory, int capacity)
        {
            return new Port {
                galaxyID = 7,
                portID = 313,
                fuelOnPort = inventory,
                fuelMaxHolds = capacity,
            };
        }

        private static Port CreatePortAtUtilization(string goodsType, decimal utilization, bool sellsToPlayer)
        {
            const int capacity = 10000;
            int inventory = Convert.ToInt32(capacity * utilization);
            if (sellsToPlayer && inventory == 0)
            {
                inventory = 1;
            }
            if (!sellsToPlayer && inventory == capacity)
            {
                inventory = capacity - 1;
            }

            Port port = new Port { galaxyID = 7, portID = 313 };
            if (goodsType == "fuel")
            {
                port.fuelOnPort = inventory;
                port.fuelMaxHolds = capacity;
            }
            else if (goodsType == "organics")
            {
                port.organicsOnPort = inventory;
                port.organicsMaxHolds = capacity;
            }
            else
            {
                port.equipmentOnPort = inventory;
                port.equipmentMaxHolds = capacity;
            }
            return port;
        }
    }
}
