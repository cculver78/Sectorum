using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using Sectorum.Models;

namespace Sectorum.Services
{
    /// <summary>
    /// Centralized service for all alien relationship debt operations.
    /// Owns the PlayerAlienDebt table and treats Player.EnemyAliens as a derived compatibility cache.
    /// All hostile-action code paths must go through this service rather than modifying EnemyAliens directly.
    /// </summary>
    public class AlienRelationshipService : SectorumService
    {
        /// <summary>
        /// Normalize an alien class key for consistent DB lookups and inserts.
        /// Prevents accidental "Nyx" vs "nyx" row duplication.
        /// </summary>
        private static string NormalizeKey(string alienClassKey)
        {
            return (alienClassKey ?? "").Trim().ToLowerInvariant();
        }

        // ──────────────────────────────────────────────
        //  Core Debt Operations
        // ──────────────────────────────────────────────

        /// <summary>
        /// Add hostility debt for a player against a specific alien species.
        /// Applies lazy date-decay first (prevents stale debt from compounding),
        /// then inserts or accumulates the new debt.
        /// Removes the species from TradeAllies and rebuilds the EnemyAliens cache.
        /// </summary>
        public void AddDebt(Player player, string alienClassKey, int amount, SqlConnection conn = null, SqlTransaction tx = null)
        {
            string key = NormalizeKey(alienClassKey);
            if (string.IsNullOrEmpty(key) || amount <= 0) return;

            // Apply any overdue decay before adding new debt
            ApplyDateDecay(player, key, conn, tx);

            string sql = @"
                MERGE INTO PlayerAlienDebt WITH (HOLDLOCK) AS target
                USING (SELECT @GalaxyID AS GalaxyID, @PlayerID AS PlayerID, @AlienClassKey AS AlienClassKey) AS source
                ON target.GalaxyID = source.GalaxyID AND target.PlayerID = source.PlayerID AND target.AlienClassKey = source.AlienClassKey
                WHEN MATCHED THEN
                    UPDATE SET Debt = target.Debt + @Amount
                WHEN NOT MATCHED THEN
                    INSERT (GalaxyID, PlayerID, AlienClassKey, Debt, CreatedDate, LastDecayDate)
                    VALUES (@GalaxyID, @PlayerID, @AlienClassKey, @Amount, GETDATE(), CAST(GETDATE() AS DATE));";

            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
                { "@AlienClassKey", key },
                { "@Amount", amount }
            };

            NonQuery(sql, parameters, conn, tx);

            // Remove from trade allies and rebuild enemy cache
            RemoveTradeAlly(player, key);
            RebuildEnemyAliensCache(player, conn, tx);
        }

        /// <summary>
        /// Reduce hostility debt for a player against a specific alien species.
        /// Applies lazy date-decay first, then reduces by the specified amount.
        /// If debt reaches zero, the row is deleted and the species is removed from the EnemyAliens cache.
        /// Returns: null if no debt existed, 0 if debt was fully forgiven, >0 if debt remains.
        /// </summary>
        public int? ReduceDebt(Player player, string alienClassKey, int amount, SqlConnection conn = null, SqlTransaction tx = null)
        {
            string key = NormalizeKey(alienClassKey);
            if (string.IsNullOrEmpty(key) || amount <= 0) return null;

            // Apply any overdue decay before reducing
            ApplyDateDecay(player, key, conn, tx);

            // Read current debt
            int currentDebt = ReadRawDebt(player, key, conn, tx);
            if (currentDebt <= 0) return null; // no debt existed (row was already deleted by decay or never existed)

            int newDebt = Math.Max(0, currentDebt - amount);
            UpdateDebt(player, key, newDebt, null, conn, tx);
            RebuildEnemyAliensCache(player, conn, tx);

            return newDebt;
        }

        /// <summary>
        /// Get the current debt for a player against a specific alien species.
        /// Applies lazy date-decay first so the returned value is always current.
        /// Returns 0 if no debt exists.
        /// </summary>
        public int GetCurrentDebt(Player player, string alienClassKey, SqlConnection conn = null, SqlTransaction tx = null)
        {
            string key = NormalizeKey(alienClassKey);
            if (string.IsNullOrEmpty(key)) return 0;

            ApplyDateDecay(player, key, conn, tx);
            return ReadRawDebt(player, key, conn, tx);
        }

        // ──────────────────────────────────────────────
        //  Date-Based Decay
        // ──────────────────────────────────────────────

        /// <summary>
        /// Apply calendar-day decay for a single alien species debt row.
        /// daysElapsed = (today - LastDecayDate).Days; debt -= daysElapsed.
        /// Idempotent: same-day rerun = zero decay.
        /// If debt reaches zero, the row is deleted.
        /// </summary>
        public void ApplyDateDecay(Player player, string alienClassKey, SqlConnection conn = null, SqlTransaction tx = null)
        {
            string key = NormalizeKey(alienClassKey);
            if (string.IsNullOrEmpty(key)) return;

            string sql = @"
                SELECT Debt, LastDecayDate FROM PlayerAlienDebt
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND AlienClassKey = @AlienClassKey;";

            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
                { "@AlienClassKey", key }
            };

            DataTable dt = Query(sql, parameters, conn, tx);
            if (dt.Rows.Count == 0) return;

            int debt = Convert.ToInt32(dt.Rows[0]["Debt"]);
            DateTime lastDecayDate = Convert.ToDateTime(dt.Rows[0]["LastDecayDate"]).Date;
            DateTime today = DateTime.Today;
            int daysElapsed = (today - lastDecayDate).Days;

            if (daysElapsed <= 0) return; // same day — no decay

            int newDebt = Math.Max(0, debt - daysElapsed);
            UpdateDebt(player, key, newDebt, today, conn, tx);
        }

        /// <summary>
        /// Apply date decay to ALL debt rows for a player (for exturn bulk processing).
        /// Rebuilds the EnemyAliens cache once at the end and persists via SavePlayer.
        /// </summary>
        public void ApplyAllDateDecay(Player player, SqlConnection conn = null, SqlTransaction tx = null)
        {
            string sql = @"
                SELECT AlienClassKey, Debt, LastDecayDate FROM PlayerAlienDebt
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;";

            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID }
            };

            DataTable dt = Query(sql, parameters, conn, tx);
            if (dt.Rows.Count == 0) return;

            DateTime today = DateTime.Today;
            bool anyChanged = false;

            foreach (DataRow row in dt.Rows)
            {
                string key = Convert.ToString(row["AlienClassKey"]);
                int debt = Convert.ToInt32(row["Debt"]);
                DateTime lastDecayDate = Convert.ToDateTime(row["LastDecayDate"]).Date;
                int daysElapsed = (today - lastDecayDate).Days;

                if (daysElapsed <= 0) continue;

                int newDebt = Math.Max(0, debt - daysElapsed);
                anyChanged = true;
                UpdateDebt(player, key, newDebt, today, conn, tx);
            }

            if (anyChanged)
            {
                RebuildEnemyAliensCache(player, conn, tx);

                // Persist updated EnemyAliens cache when invoked standalone;
                // callers managing their own transaction will persist Player in their final commit.
                if (conn == null)
                    Player.SavePlayer(player);
            }
        }

        // ──────────────────────────────────────────────
        //  EnemyAliens Compatibility Cache
        // ──────────────────────────────────────────────

        /// <summary>
        /// Rebuild player.enemyAliens from all positive-debt rows in PlayerAlienDebt.
        /// Sorted alphabetically for deterministic output.
        /// </summary>
        public void RebuildEnemyAliensCache(Player player, SqlConnection conn = null, SqlTransaction tx = null)
        {
            string sql = @"
                SELECT AlienClassKey FROM PlayerAlienDebt
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND Debt > 0
                ORDER BY AlienClassKey;";

            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID }
            };

            DataTable dt = Query(sql, parameters, conn, tx);

            List<string> keys = new List<string>();
            foreach (DataRow row in dt.Rows)
            {
                keys.Add(Convert.ToString(row["AlienClassKey"]));
            }

            player.enemyAliens = string.Join(",", keys);
        }

        /// <summary>
        /// Get all positive debts for a player, calculating effective debt on the fly without writing to the DB.
        /// Useful for serialization / UI.
        /// </summary>
        public Dictionary<string, int> GetAllDebts(Player player, SqlConnection conn = null, SqlTransaction tx = null)
        {
            var debts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            string sql = @"
                SELECT AlienClassKey, Debt, LastDecayDate FROM PlayerAlienDebt
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND Debt > 0;";

            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID }
            };

            DataTable dt = Query(sql, parameters, conn, tx);
            DateTime today = DateTime.Today;

            foreach (DataRow row in dt.Rows)
            {
                string key = Convert.ToString(row["AlienClassKey"]);
                int debt = Convert.ToInt32(row["Debt"]);
                DateTime lastDecayDate = Convert.ToDateTime(row["LastDecayDate"]).Date;
                int daysElapsed = (today - lastDecayDate).Days;
                
                int effectiveDebt = Math.Max(0, debt - Math.Max(0, daysElapsed));
                if (effectiveDebt > 0)
                {
                    debts[key] = effectiveDebt;
                }
            }

            return debts;
        }

        // ──────────────────────────────────────────────
        //  Trade Ally Helpers
        // ──────────────────────────────────────────────

        /// <summary>
        /// Remove a species from the player's TradeAllies list.
        /// </summary>
        public static void RemoveTradeAlly(Player player, string alienClassKey)
        {
            string key = NormalizeKey(alienClassKey);
            player.tradeAllies = string.Join(",", (player.tradeAllies ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(k => k.Trim())
                .Where(k => k.Length > 0 && !string.Equals(k, key, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>
        /// Add a species to the player's TradeAllies list if not already present and not an enemy.
        /// Returns true if an ally was added, false otherwise.
        /// </summary>
        public bool AddTradeAlly(Player player, string alienClassKey)
        {
            string key = NormalizeKey(alienClassKey);
            if (string.IsNullOrEmpty(key)) return false;

            // Do not add if player is still an enemy
            if (player.enemyAliens.Contains(key)) return false;

            List<string> allies = (player.tradeAllies ?? "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(k => k.Trim())
                .Where(k => k.Length > 0)
                .ToList();

            if (!allies.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)))
            {
                allies.Add(key);
                player.tradeAllies = string.Join(",", allies);
                return true;
            }

            return false;
        }

        // ──────────────────────────────────────────────
        //  Internal Helpers
        // ──────────────────────────────────────────────

        /// <summary>
        /// Execute a SQL query respecting optional connection and transaction.
        /// </summary>
        private DataTable Query(string sql, Dictionary<string, object> parameters, SqlConnection conn, SqlTransaction tx)
        {
            return conn != null ? db.ExecuteSQL(conn, tx, sql, parameters) : db.ExecuteSQL(sql, parameters);
        }

        /// <summary>
        /// Execute a SQL command respecting optional connection and transaction.
        /// </summary>
        private int NonQuery(string sql, Dictionary<string, object> parameters, SqlConnection conn, SqlTransaction tx)
        {
            return conn != null ? db.ExecuteNonQuery(conn, tx, sql, parameters) : db.ExecuteNonQuery(sql, parameters);
        }

        /// <summary>
        /// Update or delete a debt row. If newDebt <= 0, the row is deleted.
        /// If decayDate is provided, LastDecayDate is updated as well.
        /// </summary>
        private void UpdateDebt(Player player, string key, int newDebt, DateTime? decayDate, SqlConnection conn, SqlTransaction tx)
        {
            if (newDebt <= 0)
            {
                DeleteDebtRow(player, key, conn, tx);
                return;
            }

            string sql = decayDate.HasValue
                ? @"UPDATE PlayerAlienDebt SET Debt = @NewDebt, LastDecayDate = @DecayDate
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND AlienClassKey = @AlienClassKey;"
                : @"UPDATE PlayerAlienDebt SET Debt = @NewDebt
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND AlienClassKey = @AlienClassKey;";

            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
                { "@AlienClassKey", key },
                { "@NewDebt", newDebt }
            };

            if (decayDate.HasValue)
            {
                parameters.Add("@DecayDate", decayDate.Value);
            }

            NonQuery(sql, parameters, conn, tx);
        }

        /// <summary>
        /// Read the raw debt value from the database without applying decay.
        /// Returns 0 if no row exists.
        /// </summary>
        private int ReadRawDebt(Player player, string key, SqlConnection conn, SqlTransaction tx)
        {
            string sql = @"SELECT Debt FROM PlayerAlienDebt
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND AlienClassKey = @AlienClassKey;";
            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
                { "@AlienClassKey", key }
            };

            DataTable dt = Query(sql, parameters, conn, tx);
            return dt.Rows.Count > 0 ? Convert.ToInt32(dt.Rows[0]["Debt"]) : 0;
        }

        /// <summary>
        /// Delete a debt row for a player/species combination.
        /// </summary>
        private void DeleteDebtRow(Player player, string key, SqlConnection conn, SqlTransaction tx)
        {
            string sql = @"DELETE FROM PlayerAlienDebt
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND AlienClassKey = @AlienClassKey;";
            var parameters = new Dictionary<string, object>
            {
                { "@GalaxyID", player.galaxyID },
                { "@PlayerID", player.playerID },
                { "@AlienClassKey", key }
            };

            NonQuery(sql, parameters, conn, tx);
        }
    }
}
