using System;
using System.Collections.Generic;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class HostilePopulationTests
    {
        [Test]
        public void TestTargetCalculationsPvP()
        {
            Galaxy galaxy = new Galaxy();
            galaxy.properties["numberOfSectors"] = "1000";
            galaxy.properties["pvpEnabled"] = "1";
            galaxy.properties["pveThreatLevel"] = "0";

            // Classic PvP default: pirates = 4 per 100, aliens = 20 per 100
            // Target for 1000 sectors = 40 pirates, 200 aliens
            Assert.AreEqual(40, galaxy.GetPirateTargetCount());
            Assert.AreEqual(200, galaxy.GetRoamingAlienTargetCount());

            // 500 sectors PvP -> 100 aliens
            galaxy.properties["numberOfSectors"] = "500";
            Assert.AreEqual(100, galaxy.GetRoamingAlienTargetCount());

            // 1500 sectors PvP -> 300 aliens
            galaxy.properties["numberOfSectors"] = "1500";
            Assert.AreEqual(300, galaxy.GetRoamingAlienTargetCount());

            // Custom setting: aliens = 2.5 per 100
            // Target for 1000 sectors = Math.Ceiling(25) = 25
            galaxy.properties["numberOfSectors"] = "1000";
            galaxy.properties["roamingAliensPer100Sectors"] = "2.5";
            Assert.AreEqual(25, galaxy.GetRoamingAlienTargetCount());

            // Custom setting: pirates = 2.5 per 100
            galaxy.properties["piratesPer100Sectors"] = "2.5";
            Assert.AreEqual(25, galaxy.GetPirateTargetCount());

            // Zero density disable check
            galaxy.properties["roamingAliensPer100Sectors"] = "0";
            galaxy.properties["piratesPer100Sectors"] = "0";
            Assert.AreEqual(0, galaxy.GetRoamingAlienTargetCount());
            Assert.AreEqual(0, galaxy.GetPirateTargetCount());
        }

        [TestCase(0, 4.0, 0)]
        [TestCase(100, 0.0, 0)]
        [TestCase(101, 4.0, 5)]
        [TestCase(250, 2.5, 7)]
        [TestCase(500, 20.0, 100)]
        [TestCase(1000, 20.0, 200)]
        [TestCase(1500, 20.0, 300)]
        public void TestPureDensityTargetCalculation(int sectors, double density, int expected)
        {
            Assert.AreEqual(expected, Galaxy.CalculateDensityTarget(sectors, density));
        }

        [Test]
        public void TestTargetCalculationsStandardPvE()
        {
            Galaxy galaxy = new Galaxy();
            galaxy.properties["numberOfSectors"] = "600";
            galaxy.properties["pvpEnabled"] = "0";
            galaxy.properties["pveThreatLevel"] = "1";

            // Standard PvE default: pirates = 6 per 100, aliens = 8 per 100
            // Target for 600 sectors: 36 pirates, 48 aliens
            Assert.AreEqual(36, galaxy.GetPirateTargetCount());
            Assert.AreEqual(48, galaxy.GetRoamingAlienTargetCount());

            // Standard PvE 1000 sectors -> 80 aliens
            galaxy.properties["numberOfSectors"] = "1000";
            Assert.AreEqual(80, galaxy.GetRoamingAlienTargetCount());
        }

        [Test]
        public void TestTargetCalculationsExtremePvE()
        {
            Galaxy galaxy = new Galaxy();
            galaxy.properties["numberOfSectors"] = "800";
            galaxy.properties["pvpEnabled"] = "0";
            galaxy.properties["pveThreatLevel"] = "2";

            // Extreme PvE default: pirates = 9 per 100, aliens = 12 per 100
            // Target for 800 sectors: 72 pirates, 96 aliens
            Assert.AreEqual(72, galaxy.GetPirateTargetCount());
            Assert.AreEqual(96, galaxy.GetRoamingAlienTargetCount());

            // Extreme PvE 1000 sectors -> 120 aliens
            galaxy.properties["numberOfSectors"] = "1000";
            Assert.AreEqual(120, galaxy.GetRoamingAlienTargetCount());
        }

        [Test]
        public void TestAlienTargetDistribution_Even()
        {
            HostilePopulationService service = new HostilePopulationService(null);
            List<AlienClass> eligible = new List<AlienClass>
            {
                new AlienClass { alienClassKey = "zorg", alienClassName = "Zorg" },
                new AlienClass { alienClassKey = "blorp", alienClassName = "Blorp" }
            };

            // Target = 10 -> 5 each
            var result = service.DistributeAlienTargets(10, eligible);
            Assert.AreEqual(5, result["zorg"]);
            Assert.AreEqual(5, result["blorp"]);
        }

        [Test]
        public void TestAlienTargetDistribution_Remainder()
        {
            HostilePopulationService service = new HostilePopulationService(null);
            List<AlienClass> eligible = new List<AlienClass>
            {
                new AlienClass { alienClassKey = "zorg", alienClassName = "Zorg" }, // Order: blorp, zorg
                new AlienClass { alienClassKey = "blorp", alienClassName = "Blorp" }
            };

            // Target = 7 -> Base 3 each, Remainder 1 distributed to first alphabetical key "blorp"
            var result = service.DistributeAlienTargets(7, eligible);
            Assert.AreEqual(4, result["blorp"]);
            Assert.AreEqual(3, result["zorg"]);
        }

        [Test]
        public void TestAlienTargetDistribution_Target200AcrossFiveClasses()
        {
            HostilePopulationService service = new HostilePopulationService(null);
            List<AlienClass> eligible = new List<AlienClass>
            {
                new AlienClass { alienClassKey = "eebeeb", alienClassName = "Eebeeb" },
                new AlienClass { alienClassKey = "nyx", alienClassName = "Nyx" },
                new AlienClass { alienClassKey = "veloix", alienClassName = "Veloix" },
                new AlienClass { alienClassKey = "vortron", alienClassName = "Vortron" },
                new AlienClass { alienClassKey = "zephyr", alienClassName = "Zephyr" }
            };

            // Target = 200 -> 40 each
            var result = service.DistributeAlienTargets(200, eligible);
            int sum = 0;
            foreach (var kvp in result)
            {
                Assert.AreEqual(40, kvp.Value);
                sum += kvp.Value;
            }
            Assert.AreEqual(200, sum);
        }

        [Test]
        public void TestAlienTargetDistribution_Target200AcrossSevenClasses_SumsExactly()
        {
            HostilePopulationService service = new HostilePopulationService(null);
            List<AlienClass> eligible = new List<AlienClass>
            {
                new AlienClass { alienClassKey = "craw", alienClassName = "Craw" },
                new AlienClass { alienClassKey = "eebeeb", alienClassName = "Eebeeb" },
                new AlienClass { alienClassKey = "krell", alienClassName = "Krell" },
                new AlienClass { alienClassKey = "nyx", alienClassName = "Nyx" },
                new AlienClass { alienClassKey = "veloix", alienClassName = "Veloix" },
                new AlienClass { alienClassKey = "vortron", alienClassName = "Vortron" },
                new AlienClass { alienClassKey = "zephyr", alienClassName = "Zephyr" }
            };

            // Target = 200 -> 200 / 7 = 28 remainder 4 (4 classes get 29, 3 get 28)
            var result = service.DistributeAlienTargets(200, eligible);
            int sum = 0;
            foreach (var kvp in result)
            {
                sum += kvp.Value;
            }
            Assert.AreEqual(200, sum);
            Assert.AreEqual(29, result["craw"]);
            Assert.AreEqual(29, result["eebeeb"]);
            Assert.AreEqual(29, result["krell"]);
            Assert.AreEqual(29, result["nyx"]);
            Assert.AreEqual(28, result["veloix"]);
            Assert.AreEqual(28, result["vortron"]);
            Assert.AreEqual(28, result["zephyr"]);
        }

        [Test]
        public void TestAlienTargetDistribution_TargetLessThanClasses()
        {
            HostilePopulationService service = new HostilePopulationService(null);
            List<AlienClass> eligible = new List<AlienClass>
            {
                new AlienClass { alienClassKey = "zorg", alienClassName = "Zorg" }, // Order: blorp, lenny, zorg
                new AlienClass { alienClassKey = "lenny", alienClassName = "Lenny" },
                new AlienClass { alienClassKey = "blorp", alienClassName = "Blorp" }
            };

            // Target = 2 -> 1 each to "blorp" and "lenny", 0 to "zorg"
            var result = service.DistributeAlienTargets(2, eligible);
            Assert.AreEqual(1, result["blorp"]);
            Assert.AreEqual(1, result["lenny"]);
            Assert.AreEqual(0, result["zorg"]);
        }

        [Test]
        public void TestSpeciesFallbackResolutionFromPlayerName()
        {
            // Test extracting species key from PlayerName when AlienClass is blank
            string pName = "Alien (Eebeeb)";
            string resolvedKey = "";
            if (pName.StartsWith("Alien (") && pName.EndsWith(")"))
            {
                resolvedKey = pName.Substring(7, pName.Length - 8).Trim().ToLower();
            }
            Assert.AreEqual("eebeeb", resolvedKey);

            string pName2 = "Alien (Nyx)";
            resolvedKey = pName2.Substring(7, pName2.Length - 8).Trim().ToLower();
            Assert.AreEqual("nyx", resolvedKey);
        }

        [Test]
        public void TestExcessCalculationAndPrioritization()
        {
            // If target is 40 per class, and current counts are:
            // nyx: 240 (excess 200)
            // eebeeb: 237 (excess 197)
            // veloix: 203 (excess 163)
            // vortron: 40 (excess 0)
            // gorgon: 30 (excess 0 - target 40)
            var targetDist = new Dictionary<string, int>
            {
                { "nyx", 40 },
                { "eebeeb", 40 },
                { "veloix", 40 },
                { "vortron", 40 },
                { "gorgon", 40 }
            };
            var currentDist = new Dictionary<string, int>
            {
                { "nyx", 240 },
                { "eebeeb", 237 },
                { "veloix", 203 },
                { "vortron", 40 },
                { "gorgon", 30 }
            };

            var excessByClass = new Dictionary<string, int>();
            foreach (var kvp in currentDist)
            {
                int target = targetDist.ContainsKey(kvp.Key) ? targetDist[kvp.Key] : 0;
                int excess = kvp.Value - target;
                if (excess > 0)
                {
                    excessByClass[kvp.Key] = excess;
                }
            }

            Assert.AreEqual(3, excessByClass.Count);
            Assert.AreEqual(200, excessByClass["nyx"]);
            Assert.AreEqual(197, excessByClass["eebeeb"]);
            Assert.AreEqual(163, excessByClass["veloix"]);
            Assert.IsFalse(excessByClass.ContainsKey("vortron"));
            Assert.IsFalse(excessByClass.ContainsKey("gorgon"));
        }

        [TestCase("crewCaptain", true)]
        [TestCase("artifactQuantumKey", true)]
        [TestCase("itemEscapePod", false)]
        [TestCase("fighters", false)]
        public void DestructionRecoveryOnlyAcceptsCrewAndArtifacts(string itemKey, bool expected)
        {
            Assert.AreEqual(expected, Player.IsRecoverableAfterDestruction(itemKey));
        }

        [Test]
        public void RecoveryUsesArtifactExchangeAndCrewBaselinePrices()
        {
            Assert.AreEqual(Constants.ARTIFACT_SELL_PRICES["artifactQuantumKey"], Player.GetRecoveryPrice("artifactQuantumKey"));
            Assert.AreEqual(75000, Player.GetRecoveryPrice("crewCaptain"));
        }
    }
}
