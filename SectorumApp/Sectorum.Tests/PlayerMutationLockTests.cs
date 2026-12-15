using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PlayerMutationLockTests
    {
        private static string FindRepositoryFile(params string[] relativeParts)
        {
            DirectoryInfo current = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (current != null)
            {
                string candidate = relativeParts.Aggregate(current.FullName, Path.Combine);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
                current = current.Parent;
            }

            Assert.Fail("Could not locate repository file: " + Path.Combine(relativeParts));
            return null;
        }

        [Test]
        public void PureReadCommandsAreLockFreePerMutationPolicy()
        {
            // Authoritative mutating commands return true
            Assert.That(MutationRegistry.IsMutatingCommand("moveship"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("attackship"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("buyport"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("transactwithbank"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("transfercredits"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("resetplayeringalaxy"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("buyshipinventoryitem"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("deploymines"), Is.True);
            Assert.That(MutationRegistry.IsMutatingCommand("transferinventorybetweenshipandplanet"), Is.True);

            // Pure read commands return false and remain lock-free
            Assert.That(MutationRegistry.IsMutatingCommand("getplayer"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand("getsector"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand("getshipsinsector"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand("getgalaxy"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand("getmapnotes"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand("gettavernwallmessages"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand("getdirectorevents"), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand(null), Is.False);
            Assert.That(MutationRegistry.IsMutatingCommand(""), Is.False);
        }

        [Test]
        public void ScopeReleasesInProcessMonitorExactlyOnceOnApplockFailure()
        {
            long galaxyID = 9991;
            long userID = 8881;
            object inProcessLock = MutationRegistry.GetPlayerMutationLock(galaxyID, userID);

            // Simulate SQL connection failure during applock acquisition
            // Constructor should catch, release the in-process monitor, and throw or set IsAcquired = false
            bool constructorThrew = false;
            try
            {
                using (var scope = new PlayerMutationScope(
                    galaxyID,
                    userID,
                    playerID: 7771,
                    timeoutMs: 100,
                    acquireInProcessLock: true,
                    connectionFactory: () => throw new InvalidOperationException("Simulated connection failure")))
                {
                    // Unreachable
                }
            }
            catch (InvalidOperationException)
            {
                constructorThrew = true;
            }

            Assert.That(constructorThrew, Is.True, "Constructor must propagate initial connection failure.");

            // Verify from another thread: Monitor is reentrant, so a same-thread check
            // could succeed even if the constructor leaked one level of ownership.
            bool acquired = false;
            Thread verifier = new Thread(() =>
            {
                acquired = Monitor.TryEnter(inProcessLock, 1000);
                if (acquired)
                {
                    Monitor.Exit(inProcessLock);
                }
            });
            verifier.Start();
            Assert.That(verifier.Join(1500), Is.True, "Lock verifier thread should finish promptly.");
            Assert.That(acquired, Is.True, "In-process lock must be released when constructor fails.");
        }

        [Test]
        public void ScopeHonorsZeroTimeoutForInProcessContention()
        {
            long galaxyID = 9993;
            long userID = 8883;
            object inProcessLock = MutationRegistry.GetPlayerMutationLock(galaxyID, userID);
            bool acquired = true;
            bool connectionFactoryCalled = false;

            Monitor.Enter(inProcessLock);
            try
            {
                Thread contender = new Thread(() =>
                {
                    try
                    {
                        using (var scope = new PlayerMutationScope(
                            galaxyID,
                            userID,
                            playerID: 7773,
                            timeoutMs: 0,
                            acquireInProcessLock: true,
                            connectionFactory: () =>
                            {
                                connectionFactoryCalled = true;
                                return null;
                            }))
                        {
                            acquired = scope.IsAcquired;
                        }
                    }
                    catch
                    {
                        acquired = true;
                    }
                });
                contender.Start();
                Assert.That(contender.Join(1000), Is.True, "A zero-timeout contender should return without waiting for the monitor.");
            }
            finally
            {
                Monitor.Exit(inProcessLock);
            }

            Assert.That(acquired, Is.False);
            Assert.That(connectionFactoryCalled, Is.False, "The SQL connection should not be opened after local lock timeout.");
        }

        [Test]
        public void ScopeDisposeDoesNotDoubleExitMonitorWhenAcquireInProcessLockIsFalse()
        {
            long galaxyID = 0;
            long userID = 8882;
            object inProcessLock = MutationRegistry.GetPlayerMutationLock(galaxyID, userID);

            Monitor.Enter(inProcessLock);
            try
            {
                // In ServerController, the monitor is already held by the caller and acquireInProcessLock is false
                using (var scope = new PlayerMutationScope(
                    galaxyID,
                    userID,
                    playerID: 0,
                    timeoutMs: 100,
                    acquireInProcessLock: false))
                {
                    Assert.That(scope.InProcessLockHeld, Is.False, "Scope must not claim ownership of caller's monitor.");
                }

                // If scope.Dispose() had incorrectly called Monitor.Exit(), the lock count would be altered
                // Verify we still hold the monitor
                Assert.That(Monitor.IsEntered(inProcessLock), Is.True, "Caller monitor must remain held after scope disposal.");
            }
            finally
            {
                Monitor.Exit(inProcessLock);
            }

            // Verify completely exited
            Assert.That(Monitor.IsEntered(inProcessLock), Is.False);
        }

        [Test]
        public void ServerControllerIntegratesPlayerMutationScopeWithoutRedundantWrapping()
        {
            string controllerPath = FindRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs");
            string controller = File.ReadAllText(controllerPath);

            // 1. Checks IsMutatingCommand before obtaining lock
            StringAssert.Contains("bool isMutatingCommand = MutationRegistry.IsMutatingCommand(type);", controller);
            StringAssert.Contains("isMutatingCommand && user != null && user.userID > 0 && ca.long0 > 0", controller);

            // 2. Acquires PlayerMutationScope with acquireInProcessLock: false (no redundant monitor wrapping)
            StringAssert.Contains("playerMutationScope = new PlayerMutationScope(ca.long0, user.userID, 0, timeoutMs: 10000, acquireInProcessLock: false);", controller);

            // 3. Disposes PlayerMutationScope in finally before Monitor.Exit
            StringAssert.Contains("playerMutationScope.Dispose();", controller);

            // 4. MutationInventoryTests regression assertions preserved
            StringAssert.Contains("MutationRegistry.GetPlayerMutationLock(ca.long0, user.userID)", controller);
            StringAssert.Contains("ReloadPlayerForMutation(ca.long0, user.userID)", controller);
            Assert.That(Regex.IsMatch(controller, @"try\s*\{\s*if \(playerMutationLock != null\)\s*\{\s*if \(!Monitor\.TryEnter\(playerMutationLock,\s*10000\)\)"), Is.True);
            StringAssert.Contains("if (playerMutationLockEntered)", controller);
        }

        [Test]
        public void BackgroundShipCombatRetaliationIsProtectedByPlayerMutationScope()
        {
            string combatServicePath = FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "ShipCombatService.cs");
            string combatService = File.ReadAllText(combatServicePath);

            StringAssert.Contains("using (PlayerMutationScope scope = new PlayerMutationScope(galaxyID, currentPlayer.userID, currentPlayer.playerID, timeoutMs: 5000))", combatService);
            StringAssert.Contains("result = AttackShipInternal(galaxyID, hostileShipID, defendingShipID, 0, true, user);", combatService);
        }

        [Test]
        public void GalaxyOpsExturnSplitsTransactionAndAppliesPlayerMutationScope()
        {
            string galaxyOpsPath = FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "GalaxyOps.cs");
            string galaxyOps = File.ReadAllText(galaxyOpsPath);

            // 1. Dual in-process and SQL applock scope
            StringAssert.Contains("using (PlayerMutationScope scope = new PlayerMutationScope(galaxy.galaxyID, player.userID, player.playerID, timeoutMs: 0, acquireInProcessLock: true, db: db))", galaxyOps);

            // 2. Short claim transaction (< 3 ms) with ClaimToken
            StringAssert.Contains("claimToken = Guid.NewGuid().ToString(\"N\");", galaxyOps);
            StringAssert.Contains("ExturnPhaseLedger.TryClaim(db, connection, transaction, galaxy.galaxyID, exturnID, player.playerID, \"PLAYER_SETTLEMENT\", claimToken)", galaxyOps);

            // 3. DoExturn runs without a long-lived outer SQL transaction
            StringAssert.Contains("player.DoExturn(galaxy, exturnPct);", galaxyOps);

            // 4. Short persist transaction (< 5 ms) fenced by ClaimToken
            StringAssert.Contains("ExturnPhaseLedger.Complete(db, connection, transaction, galaxy.galaxyID, exturnID, player.playerID, \"PLAYER_SETTLEMENT\", \"COMPLETED\", claimToken);", galaxyOps);

            // 5. Safe claim release on error requiring matching ClaimToken
            StringAssert.Contains("ExturnPhaseLedger.ReleaseClaim(db, galaxy.galaxyID, exturnID, player.playerID, \"PLAYER_SETTLEMENT\", claimToken, ex.Message);", galaxyOps);

            // 6. Turn regen protected by PlayerMutationScope
            StringAssert.Contains("using (PlayerMutationScope scope = new PlayerMutationScope(galaxy.galaxyID, userID, playerID, timeoutMs: 30000, db: db))", galaxyOps);

            // 7. MutationInventoryTests regression assertions preserved
            StringAssert.Contains("new PlayerMutationScope(galaxy.galaxyID, player.userID, player.playerID, timeoutMs: 0, acquireInProcessLock: true, db: db)", galaxyOps);
            StringAssert.Contains("SELECT PlayerID FROM dbo.Player WITH (UPDLOCK, HOLDLOCK)", galaxyOps);
            StringAssert.Contains("if (currentPlayer.Rows.Count == 0)", galaxyOps);
        }

        [Test]
        public void InterruptedTokenedPlayerSettlementIsNotAutomaticallyReclaimed()
        {
            string migrationPath = FindRepositoryFile("Update SQL", "migration_exturn_applock_and_towing_fix.sql");
            string migration = File.ReadAllText(migrationPath);
            StringAssert.Contains("IF @ExistingStatus = 'COMPLETED' OR @ExistingClaimToken IS NOT NULL", migration);
            StringAssert.Contains("DoExturn contains non-idempotent operations", migration);

            string galaxyOpsPath = FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "GalaxyOps.cs");
            string galaxyOps = File.ReadAllText(galaxyOpsPath);
            StringAssert.Contains("if (!ExturnPhaseLedger.IsComplete(db, galaxy.galaxyID, exturnID, player.playerID, \"PLAYER_SETTLEMENT\"))", galaxyOps);
        }

        [Test]
        public void AlienRelationshipServiceAvoidsRedundantIntermediateSavePlayer()
        {
            string servicePath = FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "AlienRelationshipService.cs");
            string service = File.ReadAllText(servicePath);

            StringAssert.Contains("if (conn == null)\n                    Player.SavePlayer(player);", service.Replace("\r\n", "\n"));
        }
    }
}
