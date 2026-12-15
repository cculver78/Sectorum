using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PvpGalaxyFixTests
    {
        [Test]
        public void CreateVisitedSectorDataUsesPortClassification()
        {
            Sector sector = new Sector
            {
                galaxyID = 7,
                sectorNumber = 988,
                portClassification = "",
                port = new Port
                {
                    portID = 12,
                    portType = 1,
                    portClassification = "SBB"
                }
            };

            VisitedSectorData result = sector.CreateVisitedSectorData(new Player { playerID = 42 });

            Assert.AreEqual("SBB", result.portClassification);
            Assert.AreEqual(1, result.portType);
        }

        [Test]
        public void ShipActionResultSerializesRaidSynchronizationFields()
        {
            ShipActionResult result = new ShipActionResult(10, 20)
            {
                raidCooldownSecondsRemaining = 300,
                stoppingSector = 108,
                targetShipID = 1367
            };

            StringAssert.Contains("\"raidCooldownSecondsRemaining\":300", result.ToJson());
            StringAssert.Contains("\"stoppingSector\":108", result.ToJson());
            StringAssert.Contains("\"targetShipID\":1367", result.ToJson());
        }

        [Test]
        public void GravityScannerRemainsFreeWithLegacyGalaxyTurnCost()
        {
            Galaxy galaxy = new Galaxy();
            galaxy.properties["pvpEnabled"] = "1";
            galaxy.properties["turnsToRunGravityScanner"] = "5";

            Assert.AreEqual(0, galaxy.GetGravityScannerTurnCost());

            galaxy.properties["pvpEnabled"] = "0";
            Assert.AreEqual(0, galaxy.GetGravityScannerTurnCost());
        }

        [Test]
        public void ForcedRelocationClearsPlanetAndPortState()
        {
            Ship ship = new Ship
            {
                currentSectorNumber = 441,
                lastSectorNumber = 881,
                currentPortID = 395,
                currentPlanetID = 1421,
                inCitadelOnCurrentPlanet = true,
                dockDate = new System.DateTime(2026, 7, 17),
                landingReport = "landing battle",
                sectorEntryStatus = 4,
                sectorEntryReport = "sector battle"
            };

            ship.RelocateToSector(108);

            Assert.AreEqual(441, ship.lastSectorNumber);
            Assert.AreEqual(108, ship.currentSectorNumber);
            Assert.AreEqual(0, ship.currentPortID);
            Assert.AreEqual(0, ship.currentPlanetID);
            Assert.IsFalse(ship.inCitadelOnCurrentPlanet);
            Assert.AreEqual(new System.DateTime(2000, 1, 1), ship.dockDate);
            Assert.AreEqual("", ship.landingReport);
            Assert.AreEqual(Constants.SECTOR_ENTRY_STATUS_IN_SECTOR, ship.sectorEntryStatus);
            Assert.AreEqual("", ship.sectorEntryReport);

            ship.RelocateToSector(108);
            Assert.AreEqual(441, ship.lastSectorNumber, "Replaying the same relocation must preserve the origin sector.");
        }

        [Test]
        public void CapturedShipCanBeUsedAsTransferSource()
        {
            Player player = new Player { playerID = 42, corporationID = 8 };

            Assert.IsTrue(ShipInventoryService.CanPlayerTransferFromShip(player, new Ship { owningPlayerID = 42 }));
            Assert.IsTrue(ShipInventoryService.CanPlayerTransferFromShip(player, new Ship { owningCorporationID = 8 }));
            Assert.IsFalse(ShipInventoryService.CanPlayerTransferFromShip(player, new Ship { owningPlayerID = 99 }));
            Assert.IsFalse(ShipInventoryService.CanPlayerTransferFromShip(player, null));
            Assert.IsFalse(ShipInventoryService.CanPlayerTransferFromShip(null, new Ship { owningPlayerID = 42 }));
        }

        [Test]
        public void BoardingPreservesPasswordUnlessClearIsExplicit()
        {
            const string existingPassword = "stored-password-hash";
            const string replacementPassword = "replacement-password-hash";

            Assert.AreEqual(existingPassword, ShipEquipmentService.ResolveBoardingPassword(existingPassword, ""));
            Assert.AreEqual(existingPassword, ShipEquipmentService.ResolveBoardingPassword(existingPassword, null));
            Assert.AreEqual(replacementPassword, ShipEquipmentService.ResolveBoardingPassword(existingPassword, replacementPassword));
            Assert.AreEqual("", ShipEquipmentService.ResolveBoardingPassword(existingPassword, ShipEquipmentService.CLEAR_BOARDING_PASSWORD));
            Assert.AreEqual("", ShipEquipmentService.ResolveBoardingPassword("", ""));
        }

        [Test]
        public void CorporateCaptainChangeDoesNotChangeEffectiveOwnership()
        {
            Ship corporateShip = new Ship { owningPlayerID = 99, owningCorporationID = 8 };
            Player corporationMember = new Player { playerID = 42, corporationID = 8 };

            Assert.IsFalse(ShipEquipmentService.BoardingChangesEffectiveOwnership(corporateShip, corporationMember, 1));
            Assert.IsTrue(ShipEquipmentService.BoardingChangesEffectiveOwnership(corporateShip, corporationMember, 0));
            Assert.IsTrue(ShipEquipmentService.BoardingChangesEffectiveOwnership(
                new Ship { owningPlayerID = 99, owningCorporationID = 7 }, corporationMember, 1));
        }

        [Test]
        public void CorporateOwnershipApprovalRequiresTheCurrentCeoForAnEffectiveChange()
        {
            Corporation corporation = new Corporation
            {
                corporationID = 8,
                owningPlayerID = 7,
            };
            Player ceo = new Player { playerID = 7, corporationID = 8 };
            Player member = new Player { playerID = 42, corporationID = 8 };
            Ship corporateShip = new Ship { owningPlayerID = 99, owningCorporationID = 8 };

            Assert.AreEqual(1, ShipOwnershipApprovalService.NormalizeClaimAsCorporate(member, 1));
            Assert.AreEqual(0, ShipOwnershipApprovalService.NormalizeClaimAsCorporate(new Player { playerID = 42 }, 1));
            Assert.IsTrue(ShipOwnershipApprovalService.IsCorporationCEO(corporation, ceo));
            Assert.IsFalse(ShipOwnershipApprovalService.IsCorporationCEO(corporation, member));
            Assert.IsTrue(ShipOwnershipApprovalService.RequiresApproval(corporateShip, member, corporation, 0));
            Assert.IsFalse(ShipOwnershipApprovalService.RequiresApproval(corporateShip, member, corporation, 1));
            Assert.IsFalse(ShipOwnershipApprovalService.RequiresApproval(corporateShip, ceo, corporation, 0));
            Assert.IsFalse(ShipOwnershipApprovalService.RequiresApproval(
                new Ship { owningPlayerID = 99, owningCorporationID = 0 }, member, corporation, 0));
        }

        [Test]
        public void PlanetTradeAgreementOnlyUsesSupportedPortMarkets()
        {
            Assert.AreEqual(25, PlanetOps.NormalizeTradeAgreementValue("BSS", 0, false, 25));
            Assert.AreEqual(0, PlanetOps.NormalizeTradeAgreementValue("BSS", 0, true, 25));
            Assert.AreEqual(25, PlanetOps.NormalizeTradeAgreementValue("BSS", 1, true, 25));
            Assert.AreEqual(0, PlanetOps.NormalizeTradeAgreementValue("BSS", 1, false, 25));
            Assert.AreEqual(0, PlanetOps.NormalizeTradeAgreementValue("STARDOCK", 0, false, 25));
        }

        [Test]
        public void DisabledShipCaptureAssignsAuthoritativeOwnerImmediately()
        {
            Player capturingPlayer = new Player
            {
                playerID = 42,
                playerName = "CAPTAIN",
                corporationID = 8,
                corporationName = "TEST CORP",
                alignment = 250,
                experience = 5000
            };
            Ship capturedShip = new Ship
            {
                owningPlayerID = 99,
                owningPlayerName = "PIRATE",
                disabled = true,
                piloted = true,
                active = false,
                password = "npc-password",
                npcRole = Ship.ROLE_ROAMING_HOSTILE,
                npcFaction = Ship.FACTION_PIRATE
            };

            capturedShip.AssignDisabledCaptureTo(capturingPlayer);

            Assert.AreEqual(42, capturedShip.owningPlayerID);
            Assert.AreEqual("CAPTAIN", capturedShip.owningPlayerName);
            Assert.AreEqual(8, capturedShip.owningCorporationID);
            Assert.AreEqual("TEST CORP", capturedShip.owningCorporationName);
            Assert.IsTrue(capturedShip.disabled);
            Assert.IsFalse(capturedShip.piloted);
            Assert.IsTrue(capturedShip.active);
            Assert.AreEqual("", capturedShip.password);
            Assert.AreEqual(Ship.ROLE_ROAMING_HOSTILE, capturedShip.npcRole);
            Assert.AreEqual(Ship.FACTION_PIRATE, capturedShip.npcFaction);
            Assert.IsTrue(ShipInventoryService.CanPlayerTransferFromShip(capturingPlayer, capturedShip));
        }

        [Test]
        public void NpcMovementRequiresCurrentOperationalOwnedHull()
        {
            Player pirate = new Player { playerID = 99, currentShipID = 700 };
            Ship ship = new Ship
            {
                shipID = 700,
                owningPlayerID = 99,
                active = true,
                piloted = true
            };

            Assert.IsTrue(ship.IsOperationalNpcShipFor(pirate));

            ship.disabled = true;
            Assert.IsFalse(ship.IsOperationalNpcShipFor(pirate));

            ship.disabled = false;
            ship.owningPlayerID = 42;
            Assert.IsFalse(ship.IsOperationalNpcShipFor(pirate));

            ship.owningPlayerID = 99;
            pirate.currentShipID = 701;
            Assert.IsFalse(ship.IsOperationalNpcShipFor(pirate));

            pirate.currentShipID = 700;
            ship.piloted = false;
            Assert.IsFalse(ship.IsOperationalNpcShipFor(pirate));

            ship.piloted = true;
            ship.active = false;
            Assert.IsFalse(ship.IsOperationalNpcShipFor(pirate));
        }

        [Test]
        public void CrewBonusesActivateForPersonalPlanetOwner()
        {
            Player player = new Player { playerID = 42, corporationID = 8 };
            Planet planet = new Planet { owningPlayerID = 42 };
            Ship ship = CreateShipWithCrew("crewMedicalOfficer", "crewOperationsExpert");

            Assert.IsTrue(planet.ActivateCrewBonuses(player, ship));
            Assert.IsTrue(planet.medicalBonus);
            Assert.IsTrue(planet.productionBonus);
            Assert.IsFalse(planet.ActivateCrewBonuses(player, ship), "Repeated activation should be idempotent.");
        }

        [Test]
        public void MedicalPopulationControlCanBeSuspendedWithoutClearingThePermanentBonus()
        {
            Planet planet = new Planet
            {
                owningPlayerID = 42,
                medicalBonus = true,
                medicalBonusSuspended = true
            };

            Assert.IsFalse(planet.MedicalPopulationControlActive);
            Assert.IsFalse(planet.ActivateCrewBonuses(
                new Player { playerID = 42 },
                CreateShipWithCrew("crewMedicalOfficer")));
            Assert.IsTrue(planet.medicalBonus);

            planet.medicalBonusSuspended = false;
            Assert.IsTrue(planet.MedicalPopulationControlActive);
        }

        [Test]
        public void CrewBonusesActivateForCorporationMemberRegardlessOfShipRegistration()
        {
            Player player = new Player { playerID = 42, corporationID = 8 };
            Planet planet = new Planet { owningCorporationID = 8 };
            Ship capturedShip = CreateShipWithCrew("crewOperationsExpert");
            capturedShip.owningPlayerID = 999;
            capturedShip.owningCorporationID = 0;

            Assert.IsTrue(planet.ActivateCrewBonuses(player, capturedShip));
            Assert.IsTrue(planet.productionBonus);
        }

        [Test]
        public void CrewBonusesDoNotActivateForUnownedOrUnrelatedPlanets()
        {
            Player player = new Player { playerID = 42, corporationID = 8 };
            Ship ship = CreateShipWithCrew("crewMedicalOfficer", "crewOperationsExpert");
            Planet unownedPlanet = new Planet();
            Planet unrelatedPlanet = new Planet { owningPlayerID = 99, owningCorporationID = 7 };

            Assert.IsFalse(unownedPlanet.ActivateCrewBonuses(player, ship));
            Assert.IsFalse(unownedPlanet.medicalBonus);
            Assert.IsFalse(unownedPlanet.productionBonus);
            Assert.IsFalse(unrelatedPlanet.ActivateCrewBonuses(player, ship));
            Assert.IsFalse(unrelatedPlanet.medicalBonus);
            Assert.IsFalse(unrelatedPlanet.productionBonus);
        }

        [Test]
        public void CorporateOnlyPlanetIsEligibleToExecuteTradeAgreement()
        {
            Planet corporatePlanet = new Planet
            {
                owningPlayerID = 0,
                owningCorporationID = 8,
                tradeAgreementActive = true
            };
            Planet personalPlanet = new Planet
            {
                owningPlayerID = 42,
                owningCorporationID = 0,
                tradeAgreementActive = true
            };
            Port completedPort = new Port { portBuildDaysRemaining = 0 };

            Assert.IsTrue(corporatePlanet.CanExecuteTradeAgreement(completedPort));
            Assert.AreEqual(
                personalPlanet.CanExecuteTradeAgreement(completedPort),
                corporatePlanet.CanExecuteTradeAgreement(completedPort));
        }

        [Test]
        public void TradeAgreementEligibilityRejectsInvalidRunConditions()
        {
            Planet planet = new Planet { owningCorporationID = 8, tradeAgreementActive = true };

            Assert.IsFalse(planet.CanExecuteTradeAgreement(null));
            Assert.IsFalse(planet.CanExecuteTradeAgreement(new Port { portBuildDaysRemaining = 1 }));

            planet.tradeAgreementActive = false;
            Assert.IsFalse(planet.CanExecuteTradeAgreement(new Port { portBuildDaysRemaining = 0 }));

            planet.tradeAgreementActive = true;
            planet.owningCorporationID = 0;
            Assert.IsFalse(planet.CanExecuteTradeAgreement(new Port { portBuildDaysRemaining = 0 }));
        }

        [Test]
        public void TradeAgreementSaleQuantityCannotExceedPortCredits()
        {
            Assert.AreEqual(4, Planet.LimitTradeQuantityByCredits(10, 25, 100));
            Assert.AreEqual(10, Planet.LimitTradeQuantityByCredits(10, 25, 1000));
            Assert.AreEqual(0, Planet.LimitTradeQuantityByCredits(10, 25, 0));
            Assert.AreEqual(0, Planet.LimitTradeQuantityByCredits(10, 0, 1000));
        }

        [Test]
        public void RealPlayerShipDoesNotBlockAnotherPlayerInPve()
        {
            Galaxy pveGalaxy = new Galaxy();
            pveGalaxy.properties["pvpEnabled"] = "0";
            Galaxy pvpGalaxy = new Galaxy();
            pvpGalaxy.properties["pvpEnabled"] = "1";
            Player target = new Player { playerID = 42, corporationID = 8 };
            Player otherPlayer = new Player { playerID = 99 };
            Ship otherShip = new Ship { owningPlayerID = 99 };

            Assert.IsFalse(Sector.CanNonAlienShipThreatenPlayer(pveGalaxy, target, otherShip, otherPlayer));
            Assert.IsTrue(Sector.CanNonAlienShipThreatenPlayer(pvpGalaxy, target, otherShip, otherPlayer));

            otherShip.owningCorporationID = 8;
            Assert.IsFalse(Sector.CanNonAlienShipThreatenPlayer(pvpGalaxy, target, otherShip, otherPlayer));
        }

        [Test]
        public void TowedShipRelocationRunsOnlyWhenSectorIsOutOfSync()
        {
            Ship towingShip = new Ship { currentSectorNumber = 108 };
            Ship towedShip = new Ship { currentSectorNumber = 441 };

            Assert.IsTrue(ShipMovementService.ShouldRelocateTowedShip(towingShip, towedShip));

            towedShip.locationType = LocationType.Core; towedShip.currentSectorNumber = 108;
            Assert.IsFalse(ShipMovementService.ShouldRelocateTowedShip(towingShip, towedShip));
        }

        [Test]
        public void LandingWithoutCrewDoesNotClearExistingBonuses()
        {
            Player player = new Player { playerID = 42 };
            Planet planet = new Planet
            {
                owningPlayerID = 42,
                medicalBonus = true,
                productionBonus = true
            };

            Assert.IsFalse(planet.ActivateCrewBonuses(player, new Ship()));
            Assert.IsTrue(planet.medicalBonus);
            Assert.IsTrue(planet.productionBonus);
        }

        [Test]
        public void HomeworldVisitUsesHistoricSectorWhenPlanetIsGone()
        {
            Player player = new Player { homeworldsReached = "zorg" };
            Sector sector = new Sector { sectorNumber = 993 };
            AlienClass[] alienClasses =
            {
                new AlienClass { alienClassKey = "blorp", homeworldSectorNumber = 993 }
            };

            string discoveredKey = player.RecordHomeworldVisit(sector, alienClasses);

            Assert.AreEqual("blorp", discoveredKey);
            Assert.AreEqual("zorg,blorp", player.homeworldsReached);
            Assert.AreEqual("", player.RecordHomeworldVisit(sector, alienClasses));
        }

        [Test]
        public void HomeworldVisitStillUsesExistingPlanetMetadata()
        {
            Player player = new Player();
            Sector sector = new Sector { sectorNumber = 44 };
            sector.planets.Add(new Planet { isHomeworld = true, alienClassKey = "zorg" });

            string discoveredKey = player.RecordHomeworldVisit(sector, new AlienClass[0]);

            Assert.AreEqual("zorg", discoveredKey);
            Assert.AreEqual("zorg", player.homeworldsReached);
        }

        [Test]
        public void HomeworldVisitDoesNotGuessUnpairedClass()
        {
            // Strategy C (unpaired class heuristic) was removed — visiting a
            // home sector with no matching AlienClass.homeworldSectorNumber
            // should NOT award credit by guessing from unpaired classes.
            Player player = new Player();
            Sector sector = new Sector { sectorNumber = 993, homeSector = true };
            AlienClass[] alienClasses =
            {
                new AlienClass { alienClassKey = "zorg", homeworldSectorNumber = 120 },
                new AlienClass { alienClassKey = "blorp", homeworldSectorNumber = 0 }
            };

            Assert.AreEqual("", player.RecordHomeworldVisit(sector, alienClasses));
            Assert.AreEqual("", player.homeworldsReached);
        }

        [Test]
        public void HomeworldVisitAwardsCreditAfterPlanetMove()
        {
            // After a planet moves from sector 993 to 674, the AlienClass
            // homeworldSectorNumber is updated to 674. Visiting 674 should
            // award credit; visiting 993 should not.
            Player player = new Player();
            AlienClass[] alienClasses =
            {
                new AlienClass { alienClassKey = "gorgon", homeworldSectorNumber = 674 }
            };

            Sector oldSector = new Sector { sectorNumber = 993 };
            Assert.AreEqual("", player.RecordHomeworldVisit(oldSector, alienClasses));

            Sector newSector = new Sector { sectorNumber = 674 };
            string discoveredKey = player.RecordHomeworldVisit(newSector, alienClasses);
            Assert.AreEqual("gorgon", discoveredKey);
            Assert.AreEqual("gorgon", player.homeworldsReached);
        }

        [Test]
        public void HomeworldVisitAwardsCreditAfterMoveAndDestroy()
        {
            // Full regression chain:
            // 1. Homeworld planet is in sector 993
            // 2. Player moves it to sector 674 → AlienClass updates to 674
            // 3. Planet is destroyed → homeworldPlanetID = 0, sector stays 674
            // 4. Another player enters sector 674 → credit awarded
            Player player = new Player { homeworldsReached = "zorg" };

            // After move + destruction: no planet, but sector is preserved
            AlienClass[] alienClasses =
            {
                new AlienClass { alienClassKey = "gorgon", homeworldSectorNumber = 674, homeworldPlanetID = 0 }
            };

            // The sector has no homeworld planet (it was destroyed)
            Sector sector = new Sector { sectorNumber = 674 };

            string discoveredKey = player.RecordHomeworldVisit(sector, alienClasses);
            Assert.AreEqual("gorgon", discoveredKey);
            Assert.AreEqual("zorg,gorgon", player.homeworldsReached);

            // Second visit should not duplicate
            Assert.AreEqual("", player.RecordHomeworldVisit(sector, alienClasses));
        }

        private static Ship CreateShipWithCrew(params string[] crewKeys)
        {
            Ship ship = new Ship();

            foreach (string crewKey in crewKeys)
            {
                ship.inventory.Add(new Inventory { itemKey = crewKey, count = 1 });
            }

            return ship;
        }
    }
}
