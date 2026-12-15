using System;
using System.Diagnostics;
using System.Data;
using System.Data.SqlClient;
using System.Threading;
using Sectorum.Database;

namespace Sectorum.Services
{
    /// <summary>
    /// Coordinates single-process monitor and cross-process SQL Server session application lock
    /// (sp_getapplock) serialization for player state mutations.
    /// Ensures that nightly Exturn settlement, web commands, turn regeneration, and background retaliation
    /// cannot execute concurrent conflicting mutations against the same player row.
    /// </summary>
    public sealed class PlayerMutationScope : IDisposable
    {
        private readonly object _inProcessLock;
        private bool _inProcessLockHeld;
        private SqlConnection _conn;
        private bool _sqlLockAcquired;
        private bool _disposed;
        private readonly long _galaxyID;
        private long _playerID;
        private readonly long _userID;

        public bool IsAcquired => _sqlLockAcquired;
        public bool InProcessLockHeld => _inProcessLockHeld;

        public PlayerMutationScope(
            long galaxyID,
            long userID,
            long playerID = 0,
            int timeoutMs = 5000,
            bool acquireInProcessLock = true,
            DatabaseHelper db = null,
            Func<SqlConnection> connectionFactory = null)
        {
            _galaxyID = galaxyID;
            _userID = userID;
            _playerID = playerID;
            int lockTimeoutMs = Math.Max(0, timeoutMs);
            Stopwatch lockWaitTimer = Stopwatch.StartNew();

            if (acquireInProcessLock && galaxyID > 0 && userID > 0)
            {
                _inProcessLock = MutationRegistry.GetPlayerMutationLock(galaxyID, userID);
            }

            try
            {
                // 1. Enter in-process Monitor if requested
                if (_inProcessLock != null)
                {
                    _inProcessLockHeld = Monitor.TryEnter(_inProcessLock, lockTimeoutMs);
                    if (!_inProcessLockHeld)
                    {
                        return;
                    }
                }

                // If galaxy or player identification is absent, no SQL lock is needed/possible
                if (_galaxyID <= 0 || (_playerID <= 0 && _userID <= 0))
                {
                    _sqlLockAcquired = true;
                    return;
                }

                // 2. Open dedicated SQL Server connection for session-scoped application lock
                if (connectionFactory != null)
                {
                    _conn = connectionFactory();
                }
                else
                {
                    DatabaseHelper helper = db ?? new DatabaseHelper();
                    _conn = helper.GetDatabaseConnection();
                }

                if (_conn == null)
                {
                    throw new InvalidOperationException("Failed to acquire database connection for PlayerMutationScope.");
                }

                if (_conn.State != ConnectionState.Open)
                {
                    _conn.Open();
                }

                // 3. Acquire session-scoped SQL application lock
                int remainingTimeoutMs = Math.Max(0, lockTimeoutMs - (int)Math.Min(lockTimeoutMs, lockWaitTimer.ElapsedMilliseconds));
                long resolvedPlayerID;
                _sqlLockAcquired = ExturnPhaseLedger.AcquirePlayerLock(_conn, _galaxyID, _playerID, _userID, remainingTimeoutMs, out resolvedPlayerID);
                _playerID = resolvedPlayerID;

                if (!_sqlLockAcquired)
                {
                    // Lock acquisition failed (timeout or conflict).
                    // Release the in-process monitor immediately on failure so Dispose does not double-release.
                    if (_inProcessLockHeld)
                    {
                        Monitor.Exit(_inProcessLock);
                        _inProcessLockHeld = false;
                    }

                    if (_conn != null)
                    {
                        _conn.Dispose();
                        _conn = null;
                    }
                }
            }
            catch
            {
                // Exception safety: guarantee in-process Monitor and SQL resources are never leaked on constructor failure
                if (_sqlLockAcquired)
                {
                    try
                    {
                        ExturnPhaseLedger.ReleasePlayerLock(_conn, _galaxyID, _playerID);
                    }
                    catch
                    {
                        // Ignore secondary cleanup error during exception unwind
                    }
                    _sqlLockAcquired = false;
                }

                if (_conn != null)
                {
                    try { _conn.Dispose(); } catch { }
                    _conn = null;
                }

                if (_inProcessLockHeld)
                {
                    try { Monitor.Exit(_inProcessLock); } catch { }
                    _inProcessLockHeld = false;
                }

                throw;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            try
            {
                if (_sqlLockAcquired)
                {
                    try
                    {
                        ExturnPhaseLedger.ReleasePlayerLock(_conn, _galaxyID, _playerID);
                    }
                    catch
                    {
                        // Connection disposal will also release session-scoped locks in SQL Server
                    }
                    _sqlLockAcquired = false;
                }
            }
            finally
            {
                if (_conn != null)
                {
                    try { _conn.Dispose(); } catch { }
                    _conn = null;
                }

                if (_inProcessLockHeld)
                {
                    try { Monitor.Exit(_inProcessLock); } catch { }
                    _inProcessLockHeld = false;
                }
            }
        }
    }
}
