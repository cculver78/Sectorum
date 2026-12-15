using NUnit.Framework;
using Sectorum.Services;
using System.IO;
using System.Linq;

namespace Sectorum.Tests
{
    [TestFixture]
    public class MutationInventoryAuditTests
    {
        [Test]
        public void CanonicalPayloadExcludesRequestIdAndNormalizesNumbers()
        {
            string first = RequestIdentity.ComputeCanonicalPayloadHash(
                new[] { "7", "42", "1.00", "request-one", "quote" }, 3);
            string retry = RequestIdentity.ComputeCanonicalPayloadHash(
                new[] { "7.0", "42", "1", "request-two", "quote" }, 3);

            Assert.That(retry, Is.EqualTo(first));
        }

        [Test]
        public void RequestIdsAreTrimmedCaseInsensitiveAndLengthLimited()
        {
            string normalized;
            Assert.That(RequestIdentity.TryNormalizeId("  AbC-123  ", out normalized), Is.True);
            Assert.That(normalized, Is.EqualTo("abc-123"));
            Assert.That(RequestIdentity.TryNormalizeId(new string('x', 101), out normalized), Is.False);
        }

        [Test]
        public void QuestRewardsUseTheSharedTransactionalLedger()
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Services", "QuestManager.cs"));
            int methodStart = source.IndexOf("public string RewardQuest", System.StringComparison.Ordinal);
            int methodEnd = source.IndexOf("void SetQuestsAsCompleted", methodStart, System.StringComparison.Ordinal);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            Assert.That(method, Does.Contain("ExecuteMutationWithRetry"));
            Assert.That(method, Does.Contain("TryClaimRequest"));
            Assert.That(method, Does.Contain("WITH (UPDLOCK, ROWLOCK, HOLDLOCK)"));
            Assert.That(method, Does.Contain("Quest.SaveQuest(quest, connection, transaction)"));
            Assert.That(method, Does.Contain("Ship.SaveShip(ship, connection, transaction)"));
        }

        [TestCase("UpgradePort", "UPGRADE_PORT")]
        [TestCase("BuyPort", "BUY_PORT")]
        [TestCase("SellPort", "SELL_PORT")]
        [TestCase("BuildPort", "BUILD_PORT")]
        public void PortOwnershipMutationsUseTheSharedTransactionalLedger(string methodName, string commandName)
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Services", "PortOps.cs"));
            int methodStart = source.IndexOf("public String " + methodName, System.StringComparison.Ordinal);
            int methodEnd = source.IndexOf("\n        public String ", methodStart + 1, System.StringComparison.Ordinal);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            Assert.That(method, Does.Contain("ExecuteMutationWithRetry"));
            Assert.That(method, Does.Contain("TryClaimRequest"));
            Assert.That(method, Does.Contain(commandName));
            Assert.That(method, Does.Contain("LoadLockedPlayer"));
            Assert.That(method, Does.Contain("LoadLockedShip"));
        }

        [Test]
        public void LegacyCasinoSettlementCannotApplyClientCalculatedCredits()
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Services", "PortOps.cs"));
            int methodStart = source.IndexOf("public String PlayerWinsOrLosesMoney", System.StringComparison.Ordinal);
            int methodEnd = source.IndexOf("public String CasinoCommand", methodStart, System.StringComparison.Ordinal);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            Assert.That(method, Does.Contain("LEGACY_CASINO_DISABLED"));
            Assert.That(method, Does.Contain("TryClaimRequest"));
            Assert.That(method, Does.Not.Contain("FunEncryption"));
            Assert.That(method, Does.Not.Contain("ship.credits"));
        }

        [TestCase("BuyShipInventoryItem", "BUY_SHIP_INVENTORY_ITEM")]
        [TestCase("SellShipInventoryItem", "SELL_SHIP_INVENTORY_ITEM")]
        public void ShipInventoryMutationsSyncCommittedShipToPlayerCache(string methodName, string commandName)
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Services", "ShipInventoryService.cs"));
            int methodStart = source.IndexOf("public String " + methodName, System.StringComparison.Ordinal);
            int methodEnd = source.IndexOf("return \"0\";", methodStart, System.StringComparison.Ordinal);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            Assert.That(method, Does.Contain("ExecuteMutationWithRetry"));
            Assert.That(method, Does.Contain("TryClaimRequest"));
            Assert.That(method, Does.Contain(commandName));
            Assert.That(method, Does.Contain("LoadLockedShip"));
            Assert.That(method, Does.Contain("committedShip = ship;"));
            Assert.That(method, Does.Contain("player.ships[committedShip.shipID] = committedShip;"));
        }

        [Test]
        public void ShipCombatRaidSyncsCommittedRaidingAndDefendingShipsToPlayerCache()
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Services", "ShipCombatService.cs"));
            int methodStart = source.IndexOf("public ShipActionResult RaidShip", System.StringComparison.Ordinal);
            int methodEnd = source.IndexOf("public ShipActionResult AttackShip", methodStart, System.StringComparison.Ordinal);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            Assert.That(method, Does.Contain("LoadLockedShip"));
            Assert.That(method, Does.Contain("committedRaidingShip = freshRaiding;"));
            Assert.That(method, Does.Contain("committedDefendingShip = freshDefending;"));
            Assert.That(method, Does.Contain("raidingPlayer.ships[committedRaidingShip.shipID] = committedRaidingShip;"));
            Assert.That(method, Does.Contain("defendingPlayer.ships[committedDefendingShip.shipID] = committedDefendingShip;"));
        }

        [Test]
        public void TransactionalMutationDependenciesExposeConnectionOverloads()
        {
            string ship = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Models", "Ship.cs"));
            string sectorItem = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Models", "SectorItem.cs"));

            Assert.That(ship, Does.Contain("SpendInventoryByKey(String itemKey, int amount, SqlConnection connection, SqlTransaction transaction)"));
            Assert.That(ship, Does.Contain("MoveCargoAndInventoryToNewPurchasedShip(Ship oldShip, Ship newShip, SqlConnection connection, SqlTransaction transaction)"));
            Assert.That(ship, Does.Contain("DeleteShip(long galaxyID, long shipID, SqlConnection connection, SqlTransaction transaction)"));
            Assert.That(sectorItem, Does.Contain("SaveSectorItem(SectorItem si, SqlConnection connection, SqlTransaction transaction)"));
        }

        [Test]
        public void RepoRecoveryIsDeliveredAsLoginNewsInsteadOfSectorEntryTelemetry()
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs"));
            int repoStart = source.IndexOf("// Not enough money or no ship found. Standard repo.", System.StringComparison.Ordinal);
            int repoEnd = source.IndexOf("dead = false;", repoStart, System.StringComparison.Ordinal);
            string repoBranch = source.Substring(repoStart, repoEnd - repoStart);

            Assert.That(repoBranch, Does.Contain("AddGalaxyLogEntry(\n                        galaxyID,\n                        playerID,\n                        true,"));
            Assert.That(repoBranch, Does.Contain("showAtLogin: true"));
            Assert.That(repoBranch, Does.Contain("Your previous ship was repossessed. Here is a basic replacement ship."));
            Assert.That(repoBranch, Does.Not.Contain("sectorEntryReport ="));

            string emailMethodStart = source.Substring(
                source.IndexOf("private void SendRepoManEmail", System.StringComparison.Ordinal));
            Assert.That(emailMethodStart, Does.Contain(
                "new Message(galaxyID, lenny.playerID, playerID, Constants.MESSAGE_TYPE_PLAYER, \"newemail\")"));
        }

        [Test]
        public void ShipLossReleasesTowFromAuthoritativeStateBeforeHullLifecycleChanges()
        {
            string source = File.ReadAllText(FindRepositoryFile(
                "SectorumApp", "Sectorum", "AppCode", "Models", "Player.cs"));

            int cleanupStart = source.IndexOf(
                "private void ClearTowingRelationships", System.StringComparison.Ordinal);
            int cleanupEnd = source.IndexOf(
                "private void RemoveEscapePodAndHalveCredits", cleanupStart, System.StringComparison.Ordinal);
            string cleanup = source.Substring(cleanupStart, cleanupEnd - cleanupStart);

            Assert.That(cleanup, Does.Contain("UPDATE dbo.Ship"));
            Assert.That(cleanup, Does.Contain("TowingShipID = CASE"));
            Assert.That(cleanup, Does.Contain("BeingTowedByShipID = CASE"));
            Assert.That(cleanup, Does.Contain("{ \"@GalaxyID\", galaxyID }"));
            Assert.That(cleanup, Does.Contain("{ \"@ShipID\", ship.shipID }"));
            Assert.That(cleanup, Does.Not.Contain("GetShipInSector"));
            Assert.That(cleanup, Does.Contain("cachedShip.towingShipID == ship.shipID"));
            Assert.That(cleanup, Does.Contain("cachedShip.beingTowedByShipID == ship.shipID"));

            int destructionStart = source.IndexOf(
                "public void DoShipDestroyedOrDisabled", System.StringComparison.Ordinal);
            int cleanupCall = source.IndexOf(
                "ClearTowingRelationships(gm, ship);", destructionStart, System.StringComparison.Ordinal);
            int lifecycleBranch = source.IndexOf(
                "if (currentShipID == ship.shipID", destructionStart, System.StringComparison.Ordinal);

            Assert.That(cleanupCall, Is.GreaterThan(destructionStart));
            Assert.That(cleanupCall, Is.LessThan(lifecycleBranch),
                "Tow cleanup must run before the destroyed hull can be deleted or deactivated.");
            Assert.That(source.Substring(destructionStart).Split(
                new[] { "ClearTowingRelationships(gm, ship);" },
                System.StringSplitOptions.None).Length - 1, Is.EqualTo(1));
        }

        private static string FindRepositoryFile(params string[] relativeParts)
        {
            DirectoryInfo current = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (current != null)
            {
                string candidate = Path.Combine(new[] { current.FullName }.Concat(relativeParts).ToArray());
                if (File.Exists(candidate))
                {
                    return candidate;
                }
                current = current.Parent;
            }

            Assert.Fail("Could not locate repository file: " + string.Join("/", relativeParts));
            return null;
        }
    }
}
