using System;
using System.Data;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PveGalaxyFixTests
    {
        [Test]
        public void PlanetExplosionMessageIncludesSectorAndPlanetIdentity()
        {
            Message message = Message.CreatePlanetExplosion(29, 441, 1421, "Planet destroyed");

            Assert.AreEqual(29, message.galaxyID);
            Assert.AreEqual("planetexplodes", message.key);
            Assert.AreEqual(441, message.sectorNumber);
            Assert.AreEqual(1421, message.planetID);
            Assert.AreEqual("Planet destroyed", message.text);
        }

        [Test]
        public void RaidCooldownSurvivesFreshShipResponse()
        {
            GalaxyCache cache = new GalaxyCache(new Galaxy { galaxyID = 7 });
            DateTime raidTime = new DateTime(2026, 7, 27, 12, 0, 0);

            cache.RecordRaidCooldown(42, 1367, raidTime);

            Assert.AreEqual(240, cache.GetRaidCooldownSecondsRemaining(42, 1367, raidTime.AddMinutes(1)));
            Assert.AreEqual(0, cache.GetRaidCooldownSecondsRemaining(42, 9999, raidTime.AddMinutes(1)));
            Assert.AreEqual(0, cache.GetRaidCooldownSecondsRemaining(42, 1367, raidTime.AddMinutes(5)));
        }

        [Test]
        public void AuthoritativePveRefreshReplacesStaleActiveObjective()
        {
            Sector sector = new Sector();
            sector.sectorItems.Add(CreateObjective(10, "active", 1000));
            sector.sectorItems.Add(new SectorItem { sectorItemID = 20, itemKey = "itemMarkerBeacon" });

            sector.ReplacePveObjectives(new[] { CreateObjective(10, "cleared", 0) });

            Assert.AreEqual(0, sector.PveObjectives.Count);
            Assert.AreEqual(1, sector.Beacons.Count);
            Assert.AreEqual(1, sector.SerializedSectorItems.Count);
            Assert.AreEqual("itemMarkerBeacon", sector.SerializedSectorItems[0].itemKey);
        }

        [Test]
        public void TargetedContractObjectiveIncludesCaptainAndLiveSector()
        {
            DataTable table = new DataTable();
            table.Columns.Add("ObjectiveID", typeof(long));
            table.Columns.Add("ContractID", typeof(long));
            table.Columns.Add("ObjectiveType", typeof(string));
            table.Columns.Add("TargetID", typeof(long));
            table.Columns.Add("TargetName", typeof(string));
            table.Columns.Add("TargetSectorNumber", typeof(int));
            table.Columns.Add("RequiredAmount", typeof(int));
            table.Columns.Add("CurrentAmount", typeof(int));
            table.Rows.Add(1L, 2L, "PirateKill", 99L, "Pirate (Black Mara)", 441, 1, 0);

            PveContractObjective objective = PveContractObjective.LoadPveContractObjective(table.Rows[0]);

            Assert.AreEqual("Pirate (Black Mara)", objective.targetName);
            Assert.AreEqual(441, objective.targetSectorNumber);
        }

        [Test]
        public void ContractLoaderIncludesIssuingPortDetails()
        {
            DataTable table = new DataTable();
            table.Columns.Add("ContractID", typeof(long));
            table.Columns.Add("GalaxyID", typeof(long));
            table.Columns.Add("PortID", typeof(long));
            table.Columns.Add("IssuingPortName", typeof(string));
            table.Columns.Add("IssuingSectorNumber", typeof(int));
            table.Columns.Add("PlayerID", typeof(long));
            table.Columns.Add("ContractTitle", typeof(string));
            table.Columns.Add("ContractDescription", typeof(string));
            table.Columns.Add("RewardCredits", typeof(int));
            table.Columns.Add("RewardXP", typeof(int));
            table.Columns.Add("State", typeof(string));
            table.Columns.Add("GeneratedDate", typeof(DateTime));
            table.Columns.Add("AcceptedDate", typeof(DateTime));
            table.Columns.Add("ExpiryDate", typeof(DateTime));
            table.Rows.Add(27L, 29L, 8953L, "Oroboro Space Station", 815, 7L,
                "Bounty: Eliminate 2 Pirates", "Eliminate pirate ships.", 4600, 35,
                "Completed", DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow.AddHours(24));

            PveContract contract = PveContract.LoadPveContract(table.Rows[0]);

            Assert.AreEqual("Oroboro Space Station", contract.issuingPortName);
            Assert.AreEqual(815, contract.issuingSectorNumber);
        }

        [Test]
        public void PirateDepartureIsAuthoritativeForShipAndNpcOwner()
        {
            Player pirate = new Player
            {
                playerID = 99,
                npc = true,
                currentShipID = 700,
                currentSectorNumber = 441
            };
            Ship cachedShip = new Ship
            {
                shipID = 700,
                owningPlayerID = 99,
                currentSectorNumber = 441,
                active = true,
                piloted = true,
                npcFaction = Ship.FACTION_PIRATE
            };
            pirate.ships[cachedShip.shipID] = cachedShip;

            Assert.IsTrue(AlienOps.IsEligibleNpcDeparture(cachedShip, pirate, false));

            Ship movedShip = (Ship)cachedShip.Clone();
            movedShip.RelocateToSector(108);
            AlienOps.SynchronizeNpcOwnerLocation(pirate, movedShip, 441);

            Assert.AreEqual(441, pirate.lastSectorNumber);
            Assert.AreEqual(108, pirate.currentSectorNumber);
            Assert.AreEqual(108, cachedShip.currentSectorNumber);
        }

        [Test]
        public void MultiTargetContractsPayAnEscalatingCompletionPremium()
        {
            Assert.AreEqual(2000, PveContractService.CalculateScaledContractReward(2000, 1, 1));
            Assert.AreEqual(4600, PveContractService.CalculateScaledContractReward(2000, 2, 1));
            Assert.AreEqual(7800, PveContractService.CalculateScaledContractReward(2000, 3, 1));
            Assert.AreEqual(15600, PveContractService.CalculateScaledContractReward(2000, 3, 2));
        }

        [Test]
        public void PveObjectiveDefenseScalesByThreatTypeAndIntegrity()
        {
            Galaxy galaxy = new Galaxy();
            galaxy.properties["pveObjectiveDefenseDamage"] = "15";
            galaxy.properties["pveExtremeObjectiveDefenseDamage"] = "30";
            PveObjectiveState state = new PveObjectiveState
            {
                currentHealth = 1000,
                maximumHealth = 1000
            };

            Assert.AreEqual(15, PveObjectiveService.CalculateObjectiveDefenseDamage(
                galaxy,
                new SectorItem { itemKey = "itemPirateNest" },
                state,
                1));
            Assert.AreEqual(38, PveObjectiveService.CalculateObjectiveDefenseDamage(
                galaxy,
                new SectorItem { itemKey = "itemAlienOutpost" },
                state,
                2));

            state.currentHealth = 500;
            Assert.AreEqual(8, PveObjectiveService.CalculateObjectiveDefenseDamage(
                galaxy,
                new SectorItem { itemKey = "itemPirateNest" },
                state,
                1));
        }

        [Test]
        public void PveObjectiveReturnFireConsumesShieldsBeforeFighters()
        {
            PveObjectiveService.CalculateObjectiveDefenseLosses(
                10,
                20,
                15,
                out int shieldsLost,
                out int fightersLost,
                out int remainingShields,
                out int remainingFighters);

            Assert.AreEqual(10, shieldsLost);
            Assert.AreEqual(5, fightersLost);
            Assert.AreEqual(0, remainingShields);
            Assert.AreEqual(15, remainingFighters);
        }

        private static SectorItem CreateObjective(long id, string state, int health)
        {
            return new SectorItem
            {
                sectorItemID = id,
                itemKey = "itemPirateNest",
                itemCount = health,
                itemData = new PveObjectiveState
                {
                    version = 1,
                    instanceID = "objective-" + id,
                    generation = 1,
                    state = state,
                    currentHealth = health,
                    maximumHealth = 1000
                }.ToJson()
            };
        }
    }
}
