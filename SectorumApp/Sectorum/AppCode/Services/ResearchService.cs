using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class ResearchService
    {
        private const string StarterProjectKey = "outer_rim_survey_protocol";
        private readonly DatabaseHelper db = new DatabaseHelper();
        private static readonly ConcurrentDictionary<string, bool> unlockCache = new ConcurrentDictionary<string, bool>();

        public ResearchService() { }

        public ResearchService(GalaxyManager galaxyManager) : this() { }

        public ResearchDashboard GetDashboard(long galaxyId, long playerId)
        {
            var dashboard = new ResearchDashboard();
            DataTable projectRows = db.ExecuteSQL(@"
                SELECT rp.ProjectID, rp.Category, rp.ProjectKey, rp.Title, rp.Description, rp.UnlockKey,
                    rp.IsCorporationProject, rp.IsGalaxyWide,
                    ISNULL(crp.Status, CASE WHEN rp.ProjectKey = @StarterProjectKey THEN 'Eligible' ELSE 'Locked' END) AS State
                FROM ResearchProject rp
                LEFT JOIN CommanderResearchProgress crp
                    ON crp.ProjectID = rp.ProjectID AND crp.GalaxyID = @GalaxyID AND crp.PlayerID = @PlayerID
                WHERE rp.IsCorporationProject = 0
                ORDER BY rp.Category, rp.ProjectID",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@StarterProjectKey", StarterProjectKey }
                });

            foreach (DataRow row in projectRows.Rows)
            {
                dashboard.Projects.Add(new ResearchProjectDashboardItem
                {
                    ProjectID = Convert.ToInt64(row["ProjectID"]),
                    Category = Convert.ToString(row["Category"]),
                    ProjectKey = Convert.ToString(row["ProjectKey"]),
                    Title = Convert.ToString(row["Title"]),
                    Description = Convert.ToString(row["Description"]),
                    UnlockKey = row["UnlockKey"] == DBNull.Value ? null : Convert.ToString(row["UnlockKey"]),
                    IsCorporationProject = Convert.ToBoolean(row["IsCorporationProject"]),
                    IsGalaxyWide = Convert.ToBoolean(row["IsGalaxyWide"]),
                    State = Convert.ToString(row["State"])
                });
            }

            DataTable progressRows = db.ExecuteSQL(@"
                SELECT ProgressID, PlayerID, GalaxyID, ProjectID, Status, CompletedAtUtc
                FROM CommanderResearchProgress WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID
                ORDER BY ProjectID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId } });
            foreach (DataRow row in progressRows.Rows)
            {
                dashboard.Progress.Add(new CommanderResearchProgress
                {
                    ProgressID = Convert.ToInt64(row["ProgressID"]),
                    PlayerID = Convert.ToInt64(row["PlayerID"]),
                    GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                    ProjectID = Convert.ToInt64(row["ProjectID"]),
                    Status = Convert.ToString(row["Status"]),
                    CompletedAtUtc = row["CompletedAtUtc"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["CompletedAtUtc"])
                });
            }

            DataTable requirementRows = db.ExecuteSQL(@"
                SELECT progress.ProgressReqID, progress.GalaxyID, progress.PlayerID, progress.RequirementID,
                    progress.CurrentAmount, progress.IsSatisfied, progress.LastUpdatedAtUtc,
                    requirement.ProjectID, requirement.RequirementType, requirement.TargetAmount
                FROM CommanderResearchRequirementProgress progress
                INNER JOIN ResearchProjectRequirement requirement ON requirement.RequirementID = progress.RequirementID
                WHERE progress.GalaxyID = @GalaxyID AND progress.PlayerID = @PlayerID
                ORDER BY requirement.ProjectID, requirement.RequirementID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId } });
            foreach (DataRow row in requirementRows.Rows)
            {
                dashboard.Requirements.Add(new ResearchRequirementDashboardItem
                {
                    ProgressReqID = Convert.ToInt64(row["ProgressReqID"]),
                    GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                    PlayerID = Convert.ToInt64(row["PlayerID"]),
                    RequirementID = Convert.ToInt64(row["RequirementID"]),
                    CurrentAmount = Convert.ToInt32(row["CurrentAmount"]),
                    IsSatisfied = Convert.ToBoolean(row["IsSatisfied"]),
                    LastUpdatedAtUtc = Convert.ToDateTime(row["LastUpdatedAtUtc"]),
                    ProjectID = Convert.ToInt64(row["ProjectID"]),
                    RequirementType = Convert.ToString(row["RequirementType"]),
                    TargetAmount = Convert.ToInt32(row["TargetAmount"])
                });
            }

            return dashboard;
        }

        public void RecordGameplayMilestone(long galaxyId, long playerId, string requirementType, string entityKey, int amount)
        {
            if (galaxyId <= 0 || playerId <= 0 || string.IsNullOrWhiteSpace(requirementType) || amount <= 0)
                return;

            var completedUnlocks = new List<string>();
            db.ExecuteTransaction((connection, transaction) =>
            {
                DataTable rows = db.ExecuteSQL(connection, transaction, @"
                    SELECT crp.ProjectID, crrp.RequirementID, crrp.CurrentAmount, req.TargetAmount
                    FROM CommanderResearchRequirementProgress crrp WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN ResearchProjectRequirement req ON req.RequirementID = crrp.RequirementID
                    INNER JOIN CommanderResearchProgress crp ON crp.ProjectID = req.ProjectID
                        AND crp.PlayerID = crrp.PlayerID AND crp.GalaxyID = crrp.GalaxyID
                    INNER JOIN ResearchProject rp ON rp.ProjectID = crp.ProjectID
                    WHERE crrp.GalaxyID = @GalaxyID AND crrp.PlayerID = @PlayerID
                        AND rp.IsCorporationProject = 0 AND req.RequirementType = @RequirementType
                        AND (req.TargetEntityKey IS NULL OR req.TargetEntityKey = @EntityKey)
                        AND crrp.IsSatisfied = 0 AND crp.Status = 'InProgress'",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyId }, { "@PlayerID", playerId },
                        { "@RequirementType", requirementType }, { "@EntityKey", (object)entityKey ?? DBNull.Value }
                    });

                foreach (DataRow row in rows.Rows)
                {
                    long projectId = Convert.ToInt64(row["ProjectID"]);
                    long requirementId = Convert.ToInt64(row["RequirementID"]);
                    int targetAmount = Convert.ToInt32(row["TargetAmount"]);
                    int currentAmount = Convert.ToInt32(row["CurrentAmount"]);
                    int newAmount = (int)Math.Min(targetAmount, (long)currentAmount + amount);
                    bool isSatisfied = newAmount >= targetAmount;

                    db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE CommanderResearchRequirementProgress
                        SET CurrentAmount = @Amount, IsSatisfied = @IsSatisfied, LastUpdatedAtUtc = GETUTCDATE()
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND RequirementID = @RequirementID",
                        new Dictionary<string, object> {
                            { "@Amount", newAmount }, { "@IsSatisfied", isSatisfied },
                            { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@RequirementID", requirementId }
                        });

                    if (isSatisfied)
                    {
                        string unlockKey = EvaluateProjectCompletion(connection, transaction, galaxyId, playerId, projectId);
                        if (!string.IsNullOrWhiteSpace(unlockKey)) completedUnlocks.Add(unlockKey);
                    }
                }
            });

            foreach (string unlockKey in completedUnlocks)
                unlockCache[GetUnlockCacheKey(galaxyId, playerId, unlockKey)] = true;
        }

        public void EvaluateProjectCompletion(long galaxyId, long playerId, long projectId)
        {
            string unlockKey = null;
            db.ExecuteTransaction((connection, transaction) =>
            {
                unlockKey = EvaluateProjectCompletion(connection, transaction, galaxyId, playerId, projectId);
            });

            if (!string.IsNullOrWhiteSpace(unlockKey))
                unlockCache[GetUnlockCacheKey(galaxyId, playerId, unlockKey)] = true;
        }

        private string EvaluateProjectCompletion(SqlConnection connection, SqlTransaction transaction,
            long galaxyId, long playerId, long projectId)
        {
            DataTable statusRows = db.ExecuteSQL(connection, transaction, @"
                SELECT Status FROM CommanderResearchProgress WITH (UPDLOCK, HOLDLOCK)
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ProjectID = @ProjectID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@ProjectID", projectId } });
            if (statusRows.Rows.Count == 0 || Convert.ToString(statusRows.Rows[0]["Status"]) != "InProgress")
                return null;

            int incompleteRequirements = Convert.ToInt32(db.ExecuteScalar(connection, transaction, @"
                SELECT COUNT(1)
                FROM ResearchProjectRequirement req
                LEFT JOIN CommanderResearchRequirementProgress progress
                    ON progress.RequirementID = req.RequirementID AND progress.GalaxyID = @GalaxyID AND progress.PlayerID = @PlayerID
                WHERE req.ProjectID = @ProjectID AND ISNULL(progress.IsSatisfied, 0) = 0",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@ProjectID", projectId } }));
            if (incompleteRequirements > 0)
                return null;

            int updated = db.ExecuteNonQuery(connection, transaction, @"
                UPDATE CommanderResearchProgress SET Status = 'Completed', CompletedAtUtc = GETUTCDATE()
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ProjectID = @ProjectID AND Status = 'InProgress'",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@ProjectID", projectId } });
            if (updated == 0)
                return null;

            return Convert.ToString(db.ExecuteScalar(connection, transaction,
                "SELECT UnlockKey FROM ResearchProject WHERE ProjectID = @ProjectID",
                new Dictionary<string, object> { { "@ProjectID", projectId } }));
        }

        public bool HasUnlock(long galaxyId, long playerId, string unlockKey)
        {
            if (galaxyId <= 0 || playerId <= 0 || string.IsNullOrWhiteSpace(unlockKey))
                return false;

            string cacheKey = GetUnlockCacheKey(galaxyId, playerId, unlockKey);
            if (unlockCache.TryGetValue(cacheKey, out bool cachedResult))
                return cachedResult;

            int count = Convert.ToInt32(db.ExecuteScalar(@"
                SELECT COUNT(1)
                FROM CommanderResearchProgress crp
                INNER JOIN ResearchProject rp ON rp.ProjectID = crp.ProjectID
                WHERE crp.GalaxyID = @GalaxyID AND crp.PlayerID = @PlayerID
                    AND crp.Status = 'Completed' AND rp.UnlockKey = @UnlockKey",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@UnlockKey", unlockKey } }));

            bool hasUnlock = count > 0;
            unlockCache[cacheKey] = hasUnlock;
            return hasUnlock;
        }

        // Compatibility overload for legacy callers. New code should pass a galaxy ID.
        public bool HasUnlock(long playerId, string unlockKey)
        {
            if (playerId <= 0 || string.IsNullOrWhiteSpace(unlockKey)) return false;

            string suffix = "_" + playerId + "_" + unlockKey;
            if (unlockCache.Any(pair => pair.Value && pair.Key.EndsWith(suffix, StringComparison.Ordinal)))
                return true;

            int count = Convert.ToInt32(db.ExecuteScalar(@"
                SELECT COUNT(1)
                FROM CommanderResearchProgress crp
                INNER JOIN ResearchProject rp ON rp.ProjectID = crp.ProjectID
                WHERE crp.PlayerID = @PlayerID AND crp.Status = 'Completed' AND rp.UnlockKey = @UnlockKey",
                new Dictionary<string, object> { { "@PlayerID", playerId }, { "@UnlockKey", unlockKey } }));
            return count > 0;
        }

        public void InvalidateCache(long galaxyId, long playerId)
        {
            string prefix = galaxyId + "_" + playerId + "_";
            foreach (string key in unlockCache.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)))
                unlockCache.TryRemove(key, out _);
        }

        // Compatibility overload for legacy callers that invalidate all galaxies for a player.
        public void InvalidateCache(long playerId)
        {
            string playerSegment = "_" + playerId + "_";
            foreach (string key in unlockCache.Keys.Where(key => key.IndexOf(playerSegment, StringComparison.Ordinal) >= 0))
                unlockCache.TryRemove(key, out _);
        }

        public void RevealProject(long galaxyId, long playerId, long projectId)
        {
            if (galaxyId <= 0 || playerId <= 0 || projectId <= 0)
                return;

            db.ExecuteTransaction((connection, transaction) =>
            {
                db.ExecuteNonQuery(connection, transaction, @"
                    INSERT INTO CommanderResearchProgress (GalaxyID, PlayerID, ProjectID, Status)
                    SELECT @GalaxyID, @PlayerID, @ProjectID, 'Eligible'
                    WHERE NOT EXISTS (
                        SELECT 1 FROM CommanderResearchProgress WITH (UPDLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ProjectID = @ProjectID)",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@ProjectID", projectId } });

                EnsureRequirementProgress(connection, transaction, galaxyId, playerId, projectId);
            });
        }

        public bool StartProject(long galaxyId, long playerId, long projectId)
        {
            bool started = false;
            db.ExecuteTransaction((connection, transaction) =>
            {
                db.ExecuteNonQuery(connection, transaction, @"
                    INSERT INTO CommanderResearchProgress (GalaxyID, PlayerID, ProjectID, Status)
                    SELECT @GalaxyID, @PlayerID, @ProjectID, 'Eligible'
                    WHERE EXISTS (SELECT 1 FROM ResearchProject WHERE ProjectID = @ProjectID AND ProjectKey = @StarterProjectKey)
                        AND NOT EXISTS (
                            SELECT 1 FROM CommanderResearchProgress WITH (UPDLOCK, HOLDLOCK)
                            WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ProjectID = @ProjectID)",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyId }, { "@PlayerID", playerId },
                        { "@ProjectID", projectId }, { "@StarterProjectKey", StarterProjectKey }
                    });

                int updated = db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE CommanderResearchProgress
                    SET Status = 'InProgress'
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ProjectID = @ProjectID AND Status = 'Eligible'",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@ProjectID", projectId } });

                if (updated == 1)
                {
                    EnsureRequirementProgress(connection, transaction, galaxyId, playerId, projectId);
                    started = true;
                }
            });
            return started;
        }

        private void EnsureRequirementProgress(SqlConnection connection, SqlTransaction transaction,
            long galaxyId, long playerId, long projectId)
        {
            db.ExecuteNonQuery(connection, transaction, @"
                INSERT INTO CommanderResearchRequirementProgress (GalaxyID, PlayerID, RequirementID, CurrentAmount, IsSatisfied)
                SELECT @GalaxyID, @PlayerID, req.RequirementID, 0, 0
                FROM ResearchProjectRequirement req
                WHERE req.ProjectID = @ProjectID
                    AND NOT EXISTS (
                        SELECT 1 FROM CommanderResearchRequirementProgress progress WITH (UPDLOCK, HOLDLOCK)
                        WHERE progress.GalaxyID = @GalaxyID AND progress.PlayerID = @PlayerID
                            AND progress.RequirementID = req.RequirementID)",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId }, { "@ProjectID", projectId } });
        }

        private static string GetUnlockCacheKey(long galaxyId, long playerId, string unlockKey)
        {
            return galaxyId + "_" + playerId + "_" + unlockKey;
        }
    }
}
