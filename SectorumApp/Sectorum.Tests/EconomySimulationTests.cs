using System;
using System.Collections.Generic;

using NUnit.Framework;
using Sectorum;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class EconomySimulationTests
    {
        [Test]
        public void SameSeedProducesSameGalaxyReport()
        {
            Galaxy galaxy = CreateGalaxy();
            List<Port> ports = CreatePorts();

            EconomySimulationResult first = EconomySimulation.Run(galaxy, ports, 30, 1337, 250);
            EconomySimulationResult second = EconomySimulation.Run(galaxy, ports, 30, 1337, 250);

            Assert.AreEqual(first.NetCurrency, second.NetCurrency);
            Assert.AreEqual(first.CommodityThroughput, second.CommodityThroughput);
            Assert.AreEqual(first.RobbableCreditsCreated, second.RobbableCreditsCreated);
            Assert.AreEqual(first.DailyNetCurrency, second.DailyNetCurrency);
        }

        [Test]
        public void SimulationDoesNotCreateNegativeReplacementLedgers()
        {
            Galaxy galaxy = CreateGalaxy();
            List<Port> ports = CreatePorts();

            EconomySimulationResult report = EconomySimulation.Run(galaxy, ports, 50, 42, 1000);

            Assert.That(report.RobbableCreditsCreated, Is.GreaterThanOrEqualTo(0));
            Assert.That(report.ZeroInventoryPct, Is.InRange(0, 100));
            Assert.That(report.FullInventoryPct, Is.InRange(0, 100));
            Assert.That(report.CommodityThroughput, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void ScaleReportsCoverTheRequiredGalaxySizes()
        {
            Galaxy galaxy = CreateGalaxy();
            foreach (int portCount in new[] { 100, 500, 1000 })
            {
                EconomySimulationResult report = EconomySimulation.Run(galaxy, CreatePorts(portCount), 5, 20261002 + portCount, portCount * 2);

                Assert.AreEqual(portCount, report.PortCount);
                Assert.AreEqual(5, report.Days);
                Assert.AreEqual(5, report.DailyNetCurrency.Count);
                Assert.That(report.NetCurrency, Is.EqualTo(report.CreditsCreated - report.CreditsRemoved));
                Assert.That(report.ZeroInventoryPct, Is.InRange(0, 100));
                Assert.That(report.FullInventoryPct, Is.InRange(0, 100));
            }
        }

        [Test]
        public void PayloadHashChangesWhenEconomicRequestChanges()
        {
            string first = RequestIdentity.ComputeCanonicalPayloadHash(new[] { "buy", "fuel", "10", "1000" });
            string same = RequestIdentity.ComputeCanonicalPayloadHash(new[] { "buy", "fuel", "10", "1000" });
            string changed = RequestIdentity.ComputeCanonicalPayloadHash(new[] { "buy", "fuel", "11", "1000" });

            Assert.AreEqual(first, same);
            Assert.AreNotEqual(first, changed);
        }

        [Test]
        public void OversizedRequestIDsAreHashedInsteadOfTruncated()
        {
            string sharedPrefix = new string('a', 100);
            string first = EconomicLedgerService.NormalizeRequestID(sharedPrefix + "first");
            string second = EconomicLedgerService.NormalizeRequestID(sharedPrefix + "second");

            Assert.That(first.Length, Is.LessThanOrEqualTo(100));
            Assert.That(second.Length, Is.LessThanOrEqualTo(100));
            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void AgreementSimulationTracksTreasuryGrowthAndBothCommissionLegs()
        {
            Galaxy galaxy = CreateGalaxy();
            List<Port> ports = CreatePorts();
            Port port = ports[3];
            EconomySimulationAgreement agreement = new EconomySimulationAgreement {
                PortID = port.portID,
                FuelProduction = 100,
                OrganicsProduction = 100,
                EquipmentProduction = 100,
                FuelSellPct = 100,
                OrganicsSellPct = 100,
                EquipmentSellPct = 100,
                FuelBuyWeight = 1,
                OrganicsBuyWeight = 1,
                EquipmentBuyWeight = 1,
                TraderPlayerID = 777,
            };

            EconomySimulationResult report = EconomySimulation.Run(galaxy, ports, 1, 19, 1, new[] { agreement });

            Assert.That(report.TreasuryGrowth, Is.GreaterThanOrEqualTo(0));
            Assert.That(report.OwnerCommissionTotal, Is.GreaterThan(0));
            Assert.That(agreement.Treasury, Is.EqualTo(report.TreasuryGrowth));
        }

        private static Galaxy CreateGalaxy()
        {
            Galaxy galaxy = new Galaxy { galaxyID = 7 };
            galaxy.properties["fuelBasePrice"] = "24";
            galaxy.properties["organicsBasePrice"] = "91";
            galaxy.properties["equipmentBasePrice"] = "50";
            galaxy.properties["portDailyVarianceRangePct"] = "0";
            galaxy.properties["robberyFundingPct"] = "5";
            galaxy.properties["robberyCashCap"] = "100000";
            galaxy.properties["ownedPortTradeCommissionPct"] = "5";
            return galaxy;
        }

        private static List<Port> CreatePorts()
        {
            return CreatePorts(8);
        }

        private static List<Port> CreatePorts(int count)
        {
            List<Port> ports = new List<Port>();
            for (int i = 0; i < count; i++)
            {
                bool buysFuel = i % 2 == 0;
                ports.Add(new Port {
                    galaxyID = 7,
                    portID = 100 + i,
                    portType = Constants.PORT_TYPE_STANDARD,
                    owningPlayerID = i % 3 == 0 ? 900 + i : 0,
                    fuelMarketType = buysFuel ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER,
                    organicsMarketType = buysFuel ? Constants.MARKET_TYPE_SELL_TO_PLAYER : Constants.MARKET_TYPE_BUY_FROM_PLAYER,
                    equipmentMarketType = Constants.MARKET_TYPE_SELL_TO_PLAYER,
                    fuelOnPort = 400,
                    organicsOnPort = 400,
                    equipmentOnPort = 400,
                    fuelMaxHolds = 1000,
                    organicsMaxHolds = 1000,
                    equipmentMaxHolds = 1000,
                    productivityPct = 10,
                });
            }

            return ports;
        }
    }
}
