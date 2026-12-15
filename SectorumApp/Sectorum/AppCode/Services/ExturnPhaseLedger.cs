using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

using Sectorum.Database;

namespace Sectorum.Services
{
    /// <summary>
    /// Database-backed phase claims for exturn work. Completed claims are immutable.
    /// Tokenless legacy phases can be retried transactionally; interrupted tokened
    /// player settlements are not reclaimed because their operations are not idempotent.
    /// Manages short-transaction claims fenced by unique ClaimTokens and session-scoped
    /// cross-process SQL application locks.
    /// </summary>
    public static class ExturnPhaseLedger
    {
        public static bool IsComplete(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string exturnID, long phaseInstance, string phaseName)
        {
            object result = database.ExecuteScalar(connection, transaction, @"
SELECT COUNT(1)
FROM PortExturnPhaseLedger WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND ExturnID = @ExturnID AND PhaseInstance = @PhaseInstance
  AND PhaseName = @PhaseName AND Status = 'COMPLETED';", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ExturnID", exturnID },
                { "@PhaseInstance", phaseInstance },
                { "@PhaseName", phaseName },
            });

            return result != null && Convert.ToInt32(result) == 1;
        }

        public static bool IsComplete(DatabaseHelper database, long galaxyID, string exturnID, long phaseInstance, string phaseName)
        {
            object result = database.ExecuteScalar(@"
SELECT COUNT(1)
FROM PortExturnPhaseLedger
WHERE GalaxyID = @GalaxyID AND ExturnID = @ExturnID AND PhaseInstance = @PhaseInstance
  AND PhaseName = @PhaseName AND Status = 'COMPLETED';", new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ExturnID", exturnID },
                { "@PhaseInstance", phaseInstance },
                { "@PhaseName", phaseName },
            });

            return result != null && Convert.ToInt32(result) == 1;
        }

        public static bool TryClaim(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string exturnID, long phaseInstance, string phaseName, string claimToken = null)
        {
            using (SqlCommand cmd = new SqlCommand("dbo.ClaimExturnPhase", connection, transaction))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 30;
                cmd.Parameters.AddWithValue("@GalaxyID", galaxyID);
                cmd.Parameters.AddWithValue("@ExturnID", exturnID ?? "");
                cmd.Parameters.AddWithValue("@PhaseInstance", phaseInstance);
                cmd.Parameters.AddWithValue("@PhaseName", phaseName ?? "");
                cmd.Parameters.AddWithValue("@ClaimToken", (object)claimToken ?? DBNull.Value);

                SqlParameter outParam = new SqlParameter("@Claimed", SqlDbType.Bit)
                {
                    Direction = ParameterDirection.Output
                };
                cmd.Parameters.Add(outParam);

                cmd.ExecuteNonQuery();

                return outParam.Value != DBNull.Value && (bool)outParam.Value;
            }
        }

        public static bool Complete(DatabaseHelper database, SqlConnection connection, SqlTransaction transaction, long galaxyID, string exturnID, long phaseInstance, string phaseName, string result, string claimToken = null)
        {
            using (SqlCommand cmd = new SqlCommand("dbo.CompleteExturnPhase", connection, transaction))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 30;
                cmd.Parameters.AddWithValue("@GalaxyID", galaxyID);
                cmd.Parameters.AddWithValue("@ExturnID", exturnID ?? "");
                cmd.Parameters.AddWithValue("@PhaseInstance", phaseInstance);
                cmd.Parameters.AddWithValue("@PhaseName", phaseName ?? "");
                cmd.Parameters.AddWithValue("@ClaimToken", (object)claimToken ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Result", result ?? "");

                SqlParameter outParam = new SqlParameter("@Completed", SqlDbType.Bit)
                {
                    Direction = ParameterDirection.Output
                };
                cmd.Parameters.Add(outParam);

                cmd.ExecuteNonQuery();

                return outParam.Value != DBNull.Value && (bool)outParam.Value;
            }
        }

        public static void ReleaseClaim(DatabaseHelper database, long galaxyID, string exturnID, long phaseInstance, string phaseName, string claimToken, string errorMessage)
        {
            using (SqlConnection conn = database.GetDatabaseConnection())
            {
                conn.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.ReleaseExturnPhaseClaim", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.AddWithValue("@GalaxyID", galaxyID);
                    cmd.Parameters.AddWithValue("@ExturnID", exturnID ?? "");
                    cmd.Parameters.AddWithValue("@PhaseInstance", phaseInstance);
                    cmd.Parameters.AddWithValue("@PhaseName", phaseName ?? "");
                    cmd.Parameters.AddWithValue("@ClaimToken", claimToken ?? "");
                    cmd.Parameters.AddWithValue("@ErrorMessage", errorMessage ?? "");

                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static bool AcquirePlayerLock(SqlConnection connection, long galaxyID, long playerID, long userID, int timeoutMs, out long resolvedPlayerID)
        {
            using (SqlCommand cmd = new SqlCommand("dbo.AcquirePlayerMutationLock", connection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = Math.Max(30, (timeoutMs / 1000) + 15);
                cmd.Parameters.AddWithValue("@GalaxyID", galaxyID);
                cmd.Parameters.AddWithValue("@PlayerID", playerID);
                cmd.Parameters.AddWithValue("@UserID", userID);
                cmd.Parameters.AddWithValue("@TimeoutMs", timeoutMs);

                SqlParameter outParam = new SqlParameter("@LockAcquired", SqlDbType.Bit)
                {
                    Direction = ParameterDirection.Output
                };
                cmd.Parameters.Add(outParam);

                SqlParameter resolvedPlayerParam = new SqlParameter("@ResolvedPlayerID", SqlDbType.BigInt)
                {
                    Direction = ParameterDirection.Output
                };
                cmd.Parameters.Add(resolvedPlayerParam);

                cmd.ExecuteNonQuery();

                resolvedPlayerID = resolvedPlayerParam.Value != DBNull.Value ? Convert.ToInt64(resolvedPlayerParam.Value) : 0;
                return outParam.Value != DBNull.Value && (bool)outParam.Value;
            }
        }

        public static void ReleasePlayerLock(SqlConnection connection, long galaxyID, long playerID, long userID = 0)
        {
            if (connection != null && connection.State == ConnectionState.Open)
            {
                using (SqlCommand cmd = new SqlCommand("dbo.ReleasePlayerMutationLock", connection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.AddWithValue("@GalaxyID", galaxyID);
                    cmd.Parameters.AddWithValue("@PlayerID", playerID);
                    cmd.Parameters.AddWithValue("@UserID", userID);

                    cmd.ExecuteNonQuery();
                }
            }
        }
    }
}
