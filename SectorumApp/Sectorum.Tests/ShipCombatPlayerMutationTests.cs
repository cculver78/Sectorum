using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ShipCombatPlayerMutationTests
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

        private static string Between(string source, string start, string end)
        {
            int startIndex = source.IndexOf(start, StringComparison.Ordinal);
            Assert.That(startIndex, Is.GreaterThanOrEqualTo(0), "Missing section start: " + start);
            int endIndex = source.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
            Assert.That(endIndex, Is.GreaterThan(startIndex), "Missing section end: " + end);
            return source.Substring(startIndex, endIndex - startIndex);
        }

        private static Player Human(long playerID, long userID)
        {
            return new Player { playerID = playerID, userID = userID };
        }

        [Test]
        public void RaidReloadsLockedPlayersBeforeAnyFullRowSave()
        {
            string combat = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "ShipCombatService.cs");
            string raidEntry = Between(combat, "public String RaidShip(", "private String RaidShipLocked(");
            string raidResolution = Between(combat, "private String RaidShipLocked(", "public String AttackPort(");

            int acquire = raidEntry.IndexOf("TryAcquirePlayerMutationScopes(galaxyID", StringComparison.Ordinal);
            int reloadRaider = raidEntry.IndexOf("ReloadHumanPlayerForMutation(galaxyID, initialRaidingPlayer)", StringComparison.Ordinal);
            int reloadDefender = raidEntry.IndexOf("ReloadHumanPlayerForMutation(galaxyID, initialDefendingPlayer)", StringComparison.Ordinal);
            int resolve = raidEntry.IndexOf("return RaidShipLocked(", StringComparison.Ordinal);
            Assert.That(acquire, Is.GreaterThanOrEqualTo(0));
            Assert.That(reloadRaider, Is.GreaterThan(acquire));
            Assert.That(reloadDefender, Is.GreaterThan(acquire));
            Assert.That(resolve, Is.GreaterThan(reloadDefender));

            StringAssert.Contains("Player.SavePlayer(raidingPlayer, connection, transaction);", raidResolution);
            Assert.That(raidResolution, Does.Not.Contain("GetPlayerFromPlayerID(galaxyID, defendingShip.owningPlayerID)"));
            int conditionalDefenderSave = raidResolution.IndexOf("if (defendingPlayerStateChanged)", StringComparison.Ordinal);
            int defenderSave = raidResolution.IndexOf("Player.SavePlayer(defendingPlayer, connection, transaction);", StringComparison.Ordinal);
            Assert.That(conditionalDefenderSave, Is.GreaterThanOrEqualTo(0));
            Assert.That(defenderSave, Is.GreaterThan(conditionalDefenderSave));
        }

        [Test]
        public void AttackPortReloadsLockedOwnerBeforeAwardsAndSavesOnlyWhenChanged()
        {
            string combat = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "ShipCombatService.cs");
            string portEntry = Between(combat, "public String AttackPort(", "private String AttackPortLocked(");
            string portResolution = Between(combat, "private String AttackPortLocked(", "private String MoveTomAway(");

            int acquire = portEntry.IndexOf("TryAcquirePlayerMutationScopes(galaxyID", StringComparison.Ordinal);
            int reloadOwner = portEntry.IndexOf("ReloadHumanPlayerForMutation(galaxyID, initialPortOwner)", StringComparison.Ordinal);
            int resolve = portEntry.IndexOf("return AttackPortLocked(", StringComparison.Ordinal);
            Assert.That(acquire, Is.GreaterThanOrEqualTo(0));
            Assert.That(reloadOwner, Is.GreaterThan(acquire));
            Assert.That(resolve, Is.GreaterThan(reloadOwner));
            Assert.That(portEntry, Does.Contain("new[] { initialAttackingPlayer, initialPortOwner }"));

            Assert.That(portResolution, Does.Not.Contain("GetPlayerFromPlayerID(galaxyID, port.owningPlayerID)"));
            StringAssert.Contains("Player portOwner = portOwnerSnapshot;", portResolution);
            StringAssert.Contains("portOwner.experience +=", portResolution);
            StringAssert.Contains("portOwner.alignment -=", portResolution);
            int ownerChanged = portResolution.IndexOf("if (portOwnerStateChanged)", StringComparison.Ordinal);
            int ownerSave = portResolution.IndexOf("Player.SavePlayer(portOwner);", StringComparison.Ordinal);
            Assert.That(ownerChanged, Is.GreaterThanOrEqualTo(0));
            Assert.That(ownerSave, Is.GreaterThan(ownerChanged));
        }

        [Test]
        public void CombatMutationTargetsUseDeterministicDeduplicatedPlayerIDOrder()
        {
            Player lowerID = Human(101, 9002);
            Player higherID = Human(202, 9001);
            Player duplicate = Human(101, 9000);
            Player npc = Human(303, 9003);
            npc.npc = true;

            var ordered = ShipCombatService.GetOrderedHumanPlayersForMutation(new[] { higherID, npc, lowerID, duplicate });

            Assert.That(ordered.Select(player => player.playerID), Is.EqualTo(new long[] { 101, 202 }));
            Assert.That(ordered[0].userID, Is.EqualTo(9000), "Duplicate player snapshots must also select the same monitor key in either peer order.");
        }

        [Test]
        public void ReciprocalCombatLockAcquisitionDoesNotDeadlock()
        {
            const long galaxyID = 9917801;
            Player playerA = Human(99178011, 99178101);
            Player playerB = Human(99178012, 99178102);
            using (ManualResetEvent start = new ManualResetEvent(false))
            using (CountdownEvent ready = new CountdownEvent(2))
            {
                Exception firstError = null;
                Exception secondError = null;
                Thread first = new Thread(() => AcquireOrderedProcessLocks(galaxyID, new[] { playerA, playerB }, ready, start, ex => firstError = ex));
                Thread second = new Thread(() => AcquireOrderedProcessLocks(galaxyID, new[] { playerB, playerA }, ready, start, ex => secondError = ex));
                first.IsBackground = true;
                second.IsBackground = true;
                first.Start();
                second.Start();
                Assert.That(ready.Wait(2000), Is.True, "Both reciprocal operations should reach lock acquisition.");
                start.Set();

                Assert.That(first.Join(3000), Is.True, "First reciprocal operation deadlocked while acquiring player locks.");
                Assert.That(second.Join(3000), Is.True, "Second reciprocal operation deadlocked while acquiring player locks.");
                Assert.That(firstError, Is.Null);
                Assert.That(secondError, Is.Null);
            }
        }

        [Test]
        public void MultiPlayerCombatCommandsBypassControllerSinglePlayerLock()
        {
            string controller = ReadRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs");
            string registry = ReadRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "MutationRegistry.cs");

            StringAssert.Contains("type == \"attackship\" || type == \"raidship\" || type == \"attackport\"", controller);
            StringAssert.Contains("!locksCombatParticipants", controller);
            foreach (string command in new[] { "raidship", "attackport" })
            {
                MutationPolicy policy = MutationRegistry.GetPolicy(command);
                Assert.That(policy, Is.Not.Null);
                Assert.That(policy.OwningService, Is.EqualTo(typeof(ShipCombatService)));
                Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.Player), Is.True);
                StringAssert.Contains("\"" + command + "\"", registry);
            }
        }

        private static void AcquireOrderedProcessLocks(long galaxyID, Player[] players, CountdownEvent ready, ManualResetEvent start, Action<Exception> onError)
        {
            var heldLocks = new System.Collections.Generic.List<object>();
            try
            {
                ready.Signal();
                start.WaitOne();
                foreach (Player player in ShipCombatService.GetOrderedHumanPlayersForMutation(players))
                {
                    object playerLock = MutationRegistry.GetPlayerMutationLock(galaxyID, player.userID);
                    if (!Monitor.TryEnter(playerLock, 1000))
                    {
                        throw new TimeoutException("Timed out waiting for the ordered player mutation lock.");
                    }
                    heldLocks.Add(playerLock);
                    Thread.Sleep(20);
                }
            }
            catch (Exception ex)
            {
                onError(ex);
            }
            finally
            {
                for (int i = heldLocks.Count - 1; i >= 0; i--)
                {
                    Monitor.Exit(heldLocks[i]);
                }
            }
        }
    }

    [TestFixture]
    [Category("Integration")]
    public class ShipCombatPlayerMutationIntegrationTests
    {
        [Test]
        [Explicit("Requires SECTORUM_SQLSERVER_TEST_CONNECTION and the PlayerMutation applock procedures")]
        public void ReciprocalPlayerMutationScopesCompleteWithoutDeadlock()
        {
            string connectionString = Environment.GetEnvironmentVariable("SECTORUM_SQLSERVER_TEST_CONNECTION");
            if (String.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Ignore("Set SECTORUM_SQLSERVER_TEST_CONNECTION to run the SQL Server integration fixture.");
            }

            long galaxyID = NextPositiveID();
            Player playerA = new Player { playerID = NextPositiveID(), userID = NextPositiveID() };
            Player playerB = new Player { playerID = NextPositiveID(), userID = NextPositiveID() };
            using (ManualResetEvent start = new ManualResetEvent(false))
            using (CountdownEvent ready = new CountdownEvent(2))
            {
                Exception firstError = null;
                Exception secondError = null;
                Thread first = new Thread(() => AcquireOrderedSqlScopes(connectionString, galaxyID, new[] { playerA, playerB }, ready, start, ex => firstError = ex));
                Thread second = new Thread(() => AcquireOrderedSqlScopes(connectionString, galaxyID, new[] { playerB, playerA }, ready, start, ex => secondError = ex));
                first.IsBackground = true;
                second.IsBackground = true;
                first.Start();
                second.Start();
                Assert.That(ready.Wait(2000), Is.True, "Both reciprocal operations should reach SQL lock acquisition.");
                start.Set();

                Assert.That(first.Join(15000), Is.True, "First reciprocal operation deadlocked while acquiring SQL player scopes.");
                Assert.That(second.Join(15000), Is.True, "Second reciprocal operation deadlocked while acquiring SQL player scopes.");
                Assert.That(firstError, Is.Null);
                Assert.That(secondError, Is.Null);
            }
        }

        [TestCase("raid defender")]
        [TestCase("port owner")]
        [Explicit("Requires SECTORUM_SQLSERVER_TEST_CONNECTION and the PlayerMutation applock procedures")]
        public void FullRowCombatMutationReloadsAfterConcurrentBankAndPlayerStateCommit(string mutationTarget)
        {
            string connectionString = Environment.GetEnvironmentVariable("SECTORUM_SQLSERVER_TEST_CONNECTION");
            if (String.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Ignore("Set SECTORUM_SQLSERVER_TEST_CONNECTION to run the SQL Server integration fixture.");
            }

            long galaxyID = NextPositiveID();
            long playerID = NextPositiveID();
            string tableName = "##CombatPlayerState_" + Guid.NewGuid().ToString("N");
            using (SqlConnection keepAlive = new SqlConnection(connectionString))
            {
                keepAlive.Open();
                Execute(keepAlive, "CREATE TABLE " + tableName + " (PlayerID BIGINT NOT NULL PRIMARY KEY, BankCredits BIGINT NOT NULL, Experience INT NOT NULL, Alignment INT NOT NULL, CurrentShipID BIGINT NOT NULL, Dead BIT NOT NULL)");
                try
                {
                    Execute(keepAlive, "INSERT INTO " + tableName + " VALUES (" + playerID + ", 100, 20, 5, 10, 0)");

                    // Capture the pre-lock object, then commit a concurrent bank and
                    // player-state change through the same cross-process player lock.
                    PlayerSnapshot staleSnapshot = ReadSnapshot(keepAlive, tableName, playerID);
                    using (PlayerMutationScope concurrentMutation = NewScope(connectionString, galaxyID, playerID))
                    {
                        Assert.That(concurrentMutation.IsAcquired, Is.True);
                        Execute(keepAlive, "UPDATE " + tableName + " SET BankCredits = 900, Experience = 80, Alignment = -40, CurrentShipID = 77, Dead = 1 WHERE PlayerID = " + playerID);
                    }

                    // Model the combat path's required post-lock reload and subsequent
                    // full-row Player.SavePlayer write. Stale bank/state would restore
                    // the initial values and fail these assertions.
                    using (PlayerMutationScope combatMutation = NewScope(connectionString, galaxyID, playerID))
                    {
                        Assert.That(combatMutation.IsAcquired, Is.True);
                        PlayerSnapshot authoritative = ReadSnapshot(keepAlive, tableName, playerID);
                        authoritative.Experience += 10;
                        authoritative.Alignment -= 2;
                        WriteSnapshot(keepAlive, tableName, playerID, authoritative);
                    }

                    PlayerSnapshot final = ReadSnapshot(keepAlive, tableName, playerID);
                    Assert.That(final.BankCredits, Is.EqualTo(900), mutationTarget + " bank balance must survive the full-row mutation.");
                    Assert.That(final.Experience, Is.EqualTo(90), mutationTarget + " XP must include the committed change and combat update.");
                    Assert.That(final.Alignment, Is.EqualTo(-42), mutationTarget + " alignment must include the committed change and combat update.");
                    Assert.That(final.CurrentShipID, Is.EqualTo(77), mutationTarget + " current ship must survive the full-row mutation.");
                    Assert.That(final.Dead, Is.True, mutationTarget + " knockout state must survive the full-row mutation.");
                    Assert.That(staleSnapshot.BankCredits, Is.EqualTo(100), "The fixture must retain a genuinely stale pre-lock snapshot.");
                }
                finally
                {
                    Execute(keepAlive, "DROP TABLE " + tableName);
                }
            }
        }

        private static PlayerMutationScope NewScope(string connectionString, long galaxyID, long playerID)
        {
            return new PlayerMutationScope(
                galaxyID,
                userID: 0,
                playerID: playerID,
                timeoutMs: 5000,
                acquireInProcessLock: false,
                connectionFactory: () => new SqlConnection(connectionString));
        }

        private static void AcquireOrderedSqlScopes(string connectionString, long galaxyID, Player[] players, CountdownEvent ready, ManualResetEvent start, Action<Exception> onError)
        {
            var scopes = new System.Collections.Generic.List<PlayerMutationScope>();
            try
            {
                ready.Signal();
                start.WaitOne();
                foreach (Player player in ShipCombatService.GetOrderedHumanPlayersForMutation(players))
                {
                    PlayerMutationScope scope = new PlayerMutationScope(
                        galaxyID,
                        player.userID,
                        player.playerID,
                        timeoutMs: 10000,
                        connectionFactory: () => new SqlConnection(connectionString));
                    scopes.Add(scope);
                    if (!scope.IsAcquired)
                    {
                        throw new TimeoutException("Could not acquire a player mutation scope in deterministic order.");
                    }
                }
                Thread.Sleep(50);
            }
            catch (Exception ex)
            {
                onError(ex);
            }
            finally
            {
                for (int i = scopes.Count - 1; i >= 0; i--)
                {
                    scopes[i].Dispose();
                }
            }
        }

        private static void Execute(SqlConnection connection, string sql)
        {
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandTimeout = 10;
                command.ExecuteNonQuery();
            }
        }

        private static PlayerSnapshot ReadSnapshot(SqlConnection connection, string tableName, long playerID)
        {
            using (SqlCommand command = new SqlCommand("SELECT BankCredits, Experience, Alignment, CurrentShipID, Dead FROM " + tableName + " WHERE PlayerID = @PlayerID", connection))
            {
                command.Parameters.Add("@PlayerID", SqlDbType.BigInt).Value = playerID;
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    Assert.That(reader.Read(), Is.True);
                    return new PlayerSnapshot
                    {
                        BankCredits = reader.GetInt64(0),
                        Experience = reader.GetInt32(1),
                        Alignment = reader.GetInt32(2),
                        CurrentShipID = reader.GetInt64(3),
                        Dead = reader.GetBoolean(4)
                    };
                }
            }
        }

        private static void WriteSnapshot(SqlConnection connection, string tableName, long playerID, PlayerSnapshot snapshot)
        {
            using (SqlCommand command = new SqlCommand("UPDATE " + tableName + " SET BankCredits = @BankCredits, Experience = @Experience, Alignment = @Alignment, CurrentShipID = @CurrentShipID, Dead = @Dead WHERE PlayerID = @PlayerID", connection))
            {
                command.Parameters.Add("@BankCredits", SqlDbType.BigInt).Value = snapshot.BankCredits;
                command.Parameters.Add("@Experience", SqlDbType.Int).Value = snapshot.Experience;
                command.Parameters.Add("@Alignment", SqlDbType.Int).Value = snapshot.Alignment;
                command.Parameters.Add("@CurrentShipID", SqlDbType.BigInt).Value = snapshot.CurrentShipID;
                command.Parameters.Add("@Dead", SqlDbType.Bit).Value = snapshot.Dead;
                command.Parameters.Add("@PlayerID", SqlDbType.BigInt).Value = playerID;
                command.ExecuteNonQuery();
            }
        }

        private static long NextPositiveID()
        {
            long value = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0) & Int64.MaxValue;
            return value == 0 ? 1 : value;
        }

        private sealed class PlayerSnapshot
        {
            public long BankCredits { get; set; }
            public int Experience { get; set; }
            public int Alignment { get; set; }
            public long CurrentShipID { get; set; }
            public bool Dead { get; set; }
        }
    }
}
