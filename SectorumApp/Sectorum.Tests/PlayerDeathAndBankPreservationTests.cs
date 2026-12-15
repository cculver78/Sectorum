using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PlayerDeathAndBankPreservationTests
    {
        private static string FindRepositoryFile(params string[] relativeParts)
        {
            DirectoryInfo current = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (current != null)
            {
                string candidate = relativeParts.Aggregate(current.FullName, Path.Combine);
                if (File.Exists(candidate)) return candidate;
                current = current.Parent;
            }

            Assert.Fail("Could not locate repository file: " + Path.Combine(relativeParts));
            return null;
        }

        private static string ReadRepositoryFile(params string[] relativeParts)
        {
            return File.ReadAllText(FindRepositoryFile(relativeParts));
        }

        [Test]
        public void NoEscapePodDeath_PreservesBankCredits_AndAppliesDailyKnockout()
        {
            string player = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs");
            int standardDeath = player.IndexOf("else if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD && !forcePermadeath)", StringComparison.Ordinal);
            int hardcoreDeath = player.IndexOf("// HARDCORE MODE", standardDeath, StringComparison.Ordinal);

            Assert.That(standardDeath, Is.GreaterThanOrEqualTo(0));
            Assert.That(hardcoreDeath, Is.GreaterThan(standardDeath));
            string standardBranch = player.Substring(standardDeath, hardcoreDeath - standardDeath);

            StringAssert.Contains("PrepareShipForDeactivation(ship, disabled);", standardBranch);
            StringAssert.Contains("CreateStartingShip(galaxy, gc, ship, sectorNumber, sectorEntryReport)", standardBranch);
            StringAssert.Contains("UpdatePlayerStateAfterNewShip(newShip, sectorNumber, true);", standardBranch);
            StringAssert.Contains("Player.SavePlayer(this);", standardBranch);
            Assert.That(standardBranch, Does.Not.Contain("bankCredits ="));
            StringAssert.Contains("dead = true;", player);
            StringAssert.Contains("deathCount++;", player);
        }

        [Test]
        public void EscapePodDeath_PreservesBankCredits_AndDoesNotKnockOut()
        {
            string player = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs");
            int escapeDeath = player.IndexOf("// Easy mode / escape pod exit", StringComparison.Ordinal);
            int standardDeath = player.IndexOf("else if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD", escapeDeath, StringComparison.Ordinal);
            Assert.That(escapeDeath, Is.GreaterThanOrEqualTo(0));
            Assert.That(standardDeath, Is.GreaterThan(escapeDeath));

            string escapeBranch = player.Substring(escapeDeath, standardDeath - escapeDeath);
            StringAssert.Contains("UpdatePlayerStateAfterNewShip(newShip, sectorNumber, false);", escapeBranch);
            StringAssert.Contains("CreateEscapePodShip(gc, ship, destinationSector, sectorEntryReport, disabled)", escapeBranch);
            StringAssert.Contains("Player.SavePlayer(this);", escapeBranch);
            Assert.That(escapeBranch, Does.Not.Contain("bankCredits ="));
        }

        [Test]
        public void CombatDestruction_DoesNotOverwriteFreshBankBalanceFromStaleCache()
        {
            string combat = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "ShipCombatService.cs");
            string controller = ReadRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs");

            StringAssert.Contains("GetPlayerFromDatabase(galaxyID, 0, defendingShip.owningPlayerID, \"\")", combat);
            StringAssert.Contains("ReloadPlayerForMutation(galaxyID, defendingPlayer.userID, defendingPlayer.playerID)", combat);
            StringAssert.Contains("OrderBy(player => player.playerID)", combat);
            StringAssert.Contains("playerMutationLocksHeld: true", combat);
            StringAssert.Contains("bool locksCombatParticipants = type == \"attackship\" || type == \"raidship\" || type == \"attackport\";", controller);
            Assert.That(combat, Does.Not.Contain("defendingPlayer = defendingPlayer.isAlien || defendingPlayer.npc"));
            StringAssert.Contains("bool defenderWasCurrentShip = defendingPlayer.currentShipID == defendingShip.shipID;", combat);
            StringAssert.Contains("&& defenderWasCurrentShip;", combat);
            Assert.That(
                combat.IndexOf("bool defenderWasCurrentShip = defendingPlayer.currentShipID == defendingShip.shipID;", StringComparison.Ordinal),
                Is.LessThan(combat.IndexOf("defendingPlayer.DoShipDestroyedOrDisabled(galaxy, defendingShip", StringComparison.Ordinal)));
            StringAssert.Contains("defenderDeathPathSavedPlayer", combat);
            StringAssert.Contains("Player.SavePlayer(defendingPlayer);", combat);
        }

        [Test]
        public void BuyShip_DoesNotOverwriteCommittedBankBalance()
        {
            string portOps = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "PortOps.cs");
            int methodStart = portOps.IndexOf("public String BuyShip(", StringComparison.Ordinal);
            int methodEnd = portOps.IndexOf("public String SellShip(", methodStart, StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(methodEnd, Is.GreaterThan(methodStart));
            string buyShip = portOps.Substring(methodStart, methodEnd - methodStart);

            StringAssert.Contains("LoadLockedPlayer(connection, transaction, galaxyID, player.playerID)", buyShip);
            StringAssert.Contains("SELECT * FROM Ship", buyShip);
            StringAssert.Contains("Player.SavePlayer(lockedPlayer, connection, transaction);", buyShip);
            StringAssert.Contains("lockedPlayer.QualifiesForPityShip(ship)", buyShip);
            StringAssert.Contains("withTradeIn", buyShip);
            StringAssert.Contains("withTradeIn ? newShip.shipID : lockedPlayer.currentShipID", buyShip);
            StringAssert.Contains("player.bankCredits = lockedPlayer.bankCredits;", buyShip);
            Assert.That(buyShip, Does.Not.Contain("Player.SavePlayer(player, connection, transaction)"));
            Assert.That(buyShip, Does.Not.Contain("lockedPlayer.ships = player.ships"));
        }

        [Test]
        public void RelatedPortMutations_DoNotSaveStalePlayerSnapshots()
        {
            string portOps = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "PortOps.cs");
            int recoveryStart = portOps.IndexOf("public String PurchaseItemRecovery(", StringComparison.Ordinal);
            int recoveryEnd = portOps.IndexOf("public String TransactWithBank(", recoveryStart, StringComparison.Ordinal);
            int sellStart = portOps.IndexOf("public String SellShip(", StringComparison.Ordinal);
            int sellEnd = portOps.IndexOf("public String RepairShip(", sellStart, StringComparison.Ordinal);
            Assert.That(recoveryStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(recoveryEnd, Is.GreaterThan(recoveryStart));
            Assert.That(sellStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(sellEnd, Is.GreaterThan(sellStart));

            string recovery = portOps.Substring(recoveryStart, recoveryEnd - recoveryStart);
            string sellShip = portOps.Substring(sellStart, sellEnd - sellStart);
            StringAssert.Contains("LoadLockedPlayer(connection, transaction, galaxyID, player.playerID)", recovery);
            StringAssert.Contains("Player.SavePlayer(lockedPlayer, connection, transaction);", recovery);
            Assert.That(recovery, Does.Not.Contain("Player.SavePlayer(player, connection, transaction)"));
            Assert.That(sellShip, Does.Not.Contain("Player.SavePlayer(player, connection, transaction)"));
        }

        [Test]
        public void PlayerInitiatedCombat_UsesSafeDefenderMutationLocking()
        {
            MutationPolicy policy = MutationRegistry.GetPolicy("attackship");
            Assert.That(policy, Is.Not.Null);
            Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.Player), Is.True);
            Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.Ship), Is.True);

            string combat = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "ShipCombatService.cs");
            string controller = ReadRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs");
            StringAssert.Contains(".OrderBy(player => player.playerID)", combat);
            StringAssert.Contains("new PlayerMutationScope(", combat);
            StringAssert.Contains("playerMutationLocksHeld: true", combat);
            StringAssert.Contains("isMutatingCommand && !locksCombatParticipants", controller);
            StringAssert.Contains("result = AttackShipInternal(galaxyID, hostileShipID, defendingShipID, 0, true, user);", combat);
        }

        [Test]
        public void FleetCache_RemovesDestroyedOrDeactivatedHull()
        {
            string player = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs");
            int methodStart = player.IndexOf("private void PrepareShipForDeactivation(", StringComparison.Ordinal);
            int methodEnd = player.IndexOf("private void PreserveRecoverableInventory(", methodStart, StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(methodEnd, Is.GreaterThan(methodStart));
            StringAssert.Contains("ships.TryRemove(ship.shipID, out _);", player.Substring(methodStart, methodEnd - methodStart));
        }

        [Test]
        public void NextExturn_ClearsStandardKnockout_WithoutCreatingNewCharacter()
        {
            string player = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs");
            int exturnStart = player.IndexOf("public void DoExturn(", StringComparison.Ordinal);
            int exturnEnd = player.IndexOf("public void ", exturnStart + 1, StringComparison.Ordinal);
            Assert.That(exturnStart, Is.GreaterThanOrEqualTo(0));
            string exturn = exturnEnd > exturnStart ? player.Substring(exturnStart, exturnEnd - exturnStart) : player.Substring(exturnStart);

            StringAssert.Contains("dead = false;", exturn);
            Assert.That(exturn, Does.Not.Contain("CreatePlayer"));
            Assert.That(exturn, Does.Not.Contain("JoinGalaxy"));
        }

        [Test]
        public void DestroyedShipCredits_AreLostWithoutPodAndCarriedByEscapePodWithPod()
        {
            string player = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs");
            StringAssert.Contains("newShip.credits = oldShip.credits;", player);
            StringAssert.Contains("// No escape pod: carried credits are explicitly lost on destruction.", player);
            StringAssert.Contains("ship.credits = 0;", player);
            Assert.That(player, Does.Not.Contain("oldShip.credits * .5"));
        }

        [Test]
        public void PityShipClaim_CarriesEscapePodCreditsAndDoesNotTouchBankCredits()
        {
            string portOps = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "PortOps.cs");
            int start = portOps.IndexOf("public String BuyShip(", StringComparison.Ordinal);
            int end = portOps.IndexOf("public String SellShip(", start, StringComparison.Ordinal);
            string buyShip = portOps.Substring(start, end - start);
            StringAssert.Contains("bool pityDiscount = lockedPlayer.QualifiesForPityShip(ship) && classToBuy.key == \"pulseexplorer\";", buyShip);
            StringAssert.Contains("newShip.credits = ship.credits;", buyShip);
            Assert.That(buyShip, Does.Not.Contain("bankCredits ="));
        }

        [Test]
        public void SellingDeactivatedShip_AddsRemainingCarriedCreditsToActiveShip()
        {
            string portOps = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "PortOps.cs");
            int start = portOps.IndexOf("public String SellShip(", StringComparison.Ordinal);
            int end = portOps.IndexOf("public String RepairShip(", start, StringComparison.Ordinal);
            string sellShip = portOps.Substring(start, end - start);
            StringAssert.Contains("playerShip.credits += salePrice + shipToSell.credits;", sellShip);
            Assert.That(sellShip, Does.Not.Contain("bankCredits ="));
        }
    }
}
