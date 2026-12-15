using System;
using System.Data.SqlClient;

using NUnit.Framework;
using Sectorum.Database;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    [Category("Integration")]
    public class EconomicLedgerIntegrationTests
    {
        [Test]
        [Explicit("Requires SECTORUM_SQLSERVER_TEST_CONNECTION and the port economy migration")]
        public void SqlServerRequestLedgerReplaysWithoutASecondMutation()
        {
            string connectionString = Environment.GetEnvironmentVariable("SECTORUM_SQLSERVER_TEST_CONNECTION");
            if (String.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Ignore("Set SECTORUM_SQLSERVER_TEST_CONNECTION to run the SQL Server integration fixture.");
            }

            DatabaseHelper database = new DatabaseHelper();
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (SqlTransaction transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    long galaxyID = -910000000 - DateTime.UtcNow.Ticks % 1000000;
                    string requestID = "integration-ledger-" + Guid.NewGuid().ToString("N");
                    string hash = RequestIdentity.ComputeCanonicalPayloadHash(new[] { "integration" });
                    RequestIdentity identity = new RequestIdentity(requestID, hash, false);

                    EconomicRequestClaim first = EconomicLedgerService.TryClaimRequest(database, connection, transaction, galaxyID, 11, "INTEGRATION", identity);
                    Assert.IsTrue(first.ShouldExecute);
                    EconomicLedgerService.CompleteRequest(database, connection, transaction, galaxyID, 11, identity, "COMMITTED_RESPONSE");

                    EconomicRequestClaim replay = EconomicLedgerService.TryClaimRequest(database, connection, transaction, galaxyID, 11, "INTEGRATION", identity);
                    Assert.IsFalse(replay.ShouldExecute);
                    Assert.AreEqual("COMMITTED_RESPONSE", replay.StoredResponse);
                    transaction.Rollback();
                }
            }
        }
    }
}
