using System;
using System.Data;
using System.Data.SqlClient;

using NUnit.Framework;

namespace Sectorum.Tests
{
    [TestFixture]
    [Category("Integration")]
    public class PlayerMutationAppLockIntegrationTests
    {
        [Test]
        [Explicit("Requires SECTORUM_SQLSERVER_TEST_CONNECTION and the Exturn applock migration")]
        public void SqlApplicationLockSerializesOnePlayerAndAllowsAnother()
        {
            string connectionString = Environment.GetEnvironmentVariable("SECTORUM_SQLSERVER_TEST_CONNECTION");
            if (String.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Ignore("Set SECTORUM_SQLSERVER_TEST_CONNECTION to run the SQL Server integration fixture.");
            }

            long galaxyID = NextPositiveID();
            long playerID = NextPositiveID();
            long unrelatedPlayerID = NextPositiveID();

            using (SqlConnection firstConnection = new SqlConnection(connectionString))
            using (SqlConnection secondConnection = new SqlConnection(connectionString))
            {
                firstConnection.Open();
                secondConnection.Open();

                bool firstLockAcquired = false;
                bool unrelatedLockAcquired = false;
                try
                {
                    long resolvedPlayerID;
                    firstLockAcquired = Acquire(firstConnection, galaxyID, playerID, 0, out resolvedPlayerID);
                    Assert.That(firstLockAcquired, Is.True);
                    Assert.That(resolvedPlayerID, Is.EqualTo(playerID));

                    Assert.That(Acquire(secondConnection, galaxyID, playerID, 100, out resolvedPlayerID), Is.False,
                        "A second SQL session must not enter the same player's mutation scope.");

                    unrelatedLockAcquired = Acquire(secondConnection, galaxyID, unrelatedPlayerID, 0, out resolvedPlayerID);
                    Assert.That(unrelatedLockAcquired, Is.True,
                        "A lock held for one player must not block an unrelated player.");
                    Assert.That(resolvedPlayerID, Is.EqualTo(unrelatedPlayerID));
                }
                finally
                {
                    if (firstLockAcquired)
                    {
                        Release(firstConnection, galaxyID, playerID);
                    }
                    if (unrelatedLockAcquired)
                    {
                        Release(secondConnection, galaxyID, unrelatedPlayerID);
                    }
                }
            }
        }

        private static bool Acquire(SqlConnection connection, long galaxyID, long playerID, int timeoutMs, out long resolvedPlayerID)
        {
            using (SqlCommand command = new SqlCommand("dbo.AcquirePlayerMutationLock", connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.CommandTimeout = 10;
                command.Parameters.AddWithValue("@GalaxyID", galaxyID);
                command.Parameters.AddWithValue("@PlayerID", playerID);
                command.Parameters.AddWithValue("@UserID", 0L);
                command.Parameters.AddWithValue("@TimeoutMs", timeoutMs);

                SqlParameter acquired = new SqlParameter("@LockAcquired", SqlDbType.Bit)
                {
                    Direction = ParameterDirection.Output
                };
                command.Parameters.Add(acquired);

                SqlParameter resolved = new SqlParameter("@ResolvedPlayerID", SqlDbType.BigInt)
                {
                    Direction = ParameterDirection.Output
                };
                command.Parameters.Add(resolved);

                command.ExecuteNonQuery();
                resolvedPlayerID = Convert.ToInt64(resolved.Value);
                return Convert.ToBoolean(acquired.Value);
            }
        }

        private static void Release(SqlConnection connection, long galaxyID, long playerID)
        {
            using (SqlCommand command = new SqlCommand("dbo.ReleasePlayerMutationLock", connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.CommandTimeout = 10;
                command.Parameters.AddWithValue("@GalaxyID", galaxyID);
                command.Parameters.AddWithValue("@PlayerID", playerID);
                command.Parameters.AddWithValue("@UserID", 0L);
                command.ExecuteNonQuery();
            }
        }

        private static long NextPositiveID()
        {
            long value = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0) & Int64.MaxValue;
            return value == 0 ? 1 : value;
        }
    }
}
