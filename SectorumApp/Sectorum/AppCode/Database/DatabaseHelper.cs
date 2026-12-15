using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Sectorum;

namespace Sectorum.Database
{
    public class DatabaseHelper
    {
        private const int DeadlockRetryAttempts = 3;
        private const int DeadlockRetryDelayMilliseconds = 50;

        public DatabaseHelper()
        {

        }

        public SqlConnection GetDatabaseConnection()
        {
            String dbs = SectorumApp.Instance.DatabaseServer;
            String dbn = SectorumApp.Instance.DatabaseName;
            String dbu = SectorumApp.Instance.DatabaseUser;
            String dbp = SectorumApp.Instance.DatabasePassword;


            String connStr = @"Data Source=" + dbs + ";Initial Catalog=" + dbn + ";User id=" + dbu + ";Password=" + dbp;
            SqlConnection conn = new SqlConnection(connStr);

            return conn;
        }

        public DataTable ExecuteStoredProcedure(String procName, Dictionary<String, dynamic> parameters = null, List<SqlParameter> outputParameters = null)
        {
            return ExecuteWithDeadlockRetry(() =>
            {
                DataTable dt = new DataTable();

                using (SqlConnection conn = GetDatabaseConnection())
                {
                    using (SqlCommand cmd = new SqlCommand(procName, conn))
                    {
                        List<SqlParameter> attemptOutputParameters = CloneOutputParameters(outputParameters);
                        cmd.CommandType = CommandType.StoredProcedure;
                        AddDynamicParameters(cmd, parameters);
                        AddOutputParameters(cmd, attemptOutputParameters);

                        using (SqlDataAdapter sda = new SqlDataAdapter(cmd))
                        {
                            sda.Fill(dt);
                        }

                        CopyOutputParameterValues(attemptOutputParameters, outputParameters);
                    }
                }

                return dt;
            });
        }

        public DataTable ExecuteStoredProcedure(SqlConnection conn, SqlTransaction transaction, String procName, Dictionary<String, dynamic> parameters = null, List<SqlParameter> outputParameters = null)
        {
            DataTable dt = new DataTable();

            using (SqlCommand cmd = new SqlCommand(procName, conn, transaction))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                AddDynamicParameters(cmd, parameters);
                AddOutputParameters(cmd, outputParameters);

                using (SqlDataAdapter sda = new SqlDataAdapter(cmd))
                {
                    sda.Fill(dt);
                }
            }

            return dt;
        }

        public DataTable ExecuteSQL(String sql)
        {
            return ExecuteWithDeadlockRetry(() =>
            {
                DataTable dt = new DataTable();
                using (SqlConnection conn = GetDatabaseConnection())
                {
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.CommandType = CommandType.Text;
                        using (SqlDataAdapter sda = new SqlDataAdapter(cmd))
                        {
                            sda.Fill(dt);
                        }
                    }
                }
                return dt;
            });
        }

        public DataTable ExecuteSQL(String sql, Dictionary<String, object> parameters)
        {
            return ExecuteWithDeadlockRetry(() =>
            {
                DataTable dt = new DataTable();
                using (SqlConnection conn = GetDatabaseConnection())
                {
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.CommandType = CommandType.Text;
                        AddObjectParameters(cmd, parameters);
                        using (SqlDataAdapter sda = new SqlDataAdapter(cmd))
                        {
                            sda.Fill(dt);
                        }
                    }
                }
                return dt;
            });
        }

        public DataTable ExecuteSQL(SqlConnection conn, SqlTransaction transaction, String sql, Dictionary<String, object> parameters = null)
        {
            DataTable dt = new DataTable();

            using (SqlCommand cmd = new SqlCommand(sql, conn, transaction))
            {
                cmd.CommandType = CommandType.Text;
                AddObjectParameters(cmd, parameters);

                using (SqlDataAdapter sda = new SqlDataAdapter(cmd))
                {
                    sda.Fill(dt);
                }
            }

            return dt;
        }

        public int ExecuteNonQuery(String sql, Dictionary<String, object> parameters = null)
        {
            return ExecuteWithDeadlockRetry(() =>
            {
                using (SqlConnection conn = GetDatabaseConnection())
                {
                    conn.Open();
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.CommandType = CommandType.Text;
                        AddObjectParameters(cmd, parameters);
                        return cmd.ExecuteNonQuery();
                    }
                }
            });
        }

        public int ExecuteNonQuery(SqlConnection conn, SqlTransaction transaction, String sql, Dictionary<String, object> parameters = null)
        {
            using (SqlCommand cmd = new SqlCommand(sql, conn, transaction))
            {
                cmd.CommandType = CommandType.Text;
                AddObjectParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        public object ExecuteScalar(String sql, Dictionary<String, object> parameters = null)
        {
            return ExecuteWithDeadlockRetry(() =>
            {
                using (SqlConnection conn = GetDatabaseConnection())
                {
                    conn.Open();
                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.CommandType = CommandType.Text;
                        AddObjectParameters(cmd, parameters);
                        return cmd.ExecuteScalar();
                    }
                }
            });
        }

        public object ExecuteScalar(SqlConnection conn, SqlTransaction transaction, String sql, Dictionary<String, object> parameters = null)
        {
            using (SqlCommand cmd = new SqlCommand(sql, conn, transaction))
            {
                cmd.CommandType = CommandType.Text;
                AddObjectParameters(cmd, parameters);
                return cmd.ExecuteScalar();
            }
        }

        public void ExecuteTransaction(Action<SqlConnection, SqlTransaction> operation)
        {
            ExecuteWithDeadlockRetry(() =>
            {
                using (SqlConnection conn = GetDatabaseConnection())
                {
                    conn.Open();
                    using (SqlTransaction transaction = conn.BeginTransaction(IsolationLevel.Serializable))
                    {
                        using (SqlCommand command = new SqlCommand("SET XACT_ABORT ON;", conn, transaction))
                        {
                            command.ExecuteNonQuery();
                        }
                        operation(conn, transaction);
                        transaction.Commit();
                    }
                }
            });
        }

        private static T ExecuteWithDeadlockRetry<T>(Func<T> operation)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return operation();
                }
                catch (SqlException ex) when (ex.Number == 1205 && attempt < DeadlockRetryAttempts)
                {
                    Thread.Sleep(DeadlockRetryDelayMilliseconds * attempt);
                }
            }
        }

        private static void ExecuteWithDeadlockRetry(Action operation)
        {
            ExecuteWithDeadlockRetry(() =>
            {
                operation();
                return true;
            });
        }

        private static void AddDynamicParameters(SqlCommand cmd, Dictionary<String, dynamic> parameters)
        {
            if (parameters == null)
            {
                return;
            }

            foreach (String p in parameters.Keys)
            {
                dynamic v = parameters[p];
                cmd.Parameters.Add(new SqlParameter(p, (object)v ?? DBNull.Value));
            }
        }

        private static void AddOutputParameters(SqlCommand cmd, List<SqlParameter> outputParameters)
        {
            if (outputParameters == null)
            {
                return;
            }

            foreach (SqlParameter sp in outputParameters)
            {
                cmd.Parameters.Add(sp);
            }
        }

        private static List<SqlParameter> CloneOutputParameters(List<SqlParameter> outputParameters)
        {
            if (outputParameters == null)
            {
                return null;
            }

            return outputParameters.Select(parameter => (SqlParameter)((ICloneable)parameter).Clone()).ToList();
        }

        private static void CopyOutputParameterValues(List<SqlParameter> source, List<SqlParameter> destination)
        {
            if (source == null || destination == null)
            {
                return;
            }

            for (int i = 0; i < source.Count && i < destination.Count; i++)
            {
                destination[i].Value = source[i].Value;
            }
        }

        private static void AddObjectParameters(SqlCommand cmd, Dictionary<String, object> parameters)
        {
            if (parameters == null)
            {
                return;
            }

            foreach (var p in parameters)
            {
                cmd.Parameters.AddWithValue(p.Key, p.Value ?? DBNull.Value);
            }
        }
    }
}
