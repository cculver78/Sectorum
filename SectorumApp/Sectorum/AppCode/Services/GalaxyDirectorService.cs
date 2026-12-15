using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class GalaxyDirectorService : SectorumService
    {
        private const int MaxConcurrentScheduledCycles = 4;
        public const int MaxTotalActiveEvents = 5;
        public const int MaxActiveContracts = 2;
        public const int MaxActiveDiscoveries = 2;
        public const int MaxActiveMarketEvents = 2;
        public const int MaxActiveStorylines = 2;
        public const int MaxEventDurationHours = 24;
        public const int MinEventDurationHours = 4;
        public const int MaxMarketModifierPct = 30;
        public const int CooldownHoursForNpc = 24;
        public const int CooldownHoursForSector = 24;

        private static readonly string[] AllowedActions =
        {
            "NO_ACTION",
            "POST_NEWS",
            "POST_RUMOR",
            "SEND_NPC_MESSAGE",
            "CREATE_CONTRACT",
            "CREATE_DISCOVERY",
            "CREATE_MARKET_EVENT",
            "CREATE_OUTER_RIM",
            "CONTINUE_EVENT",
            "CONCLUDE_EVENT"
        };

        private static readonly string[] AllowedCategories =
        {
            "Storyline", "Rumor", "Distress", "Economic", "Mystery", "Scientific", "Pirate"
        };

        private static readonly string[] AllowedCommodities = { "fuel", "organics", "equipment" };
        private static readonly string[] AllowedOuterRimThemes = { "Ruins", "Nebular", "Biohazard", "MachineGraveyard" };

        private static readonly string[] AllowedDiscoveryTypes =
        {
            "derelictship",
            "alienartifact",
            "derelictresearchstation",
            "abandonedship",
            "stasispod",
            "derelictspacestation"
        };

        private static readonly ConcurrentDictionary<long, object> _galaxyLocks = new ConcurrentDictionary<long, object>();
        private readonly GalaxyManager _galaxyManager;
        private IAiGalaxyDirectorProvider _geminiProvider;
        private IAiGalaxyDirectorProvider _chatGptProvider;
        private IAiGalaxyDirectorProvider _customProvider;

        private sealed class RecordedDirectorDecision
        {
            public int DecisionIndex { get; set; }
            public string ValidationStatus { get; set; }
            public string RejectionReason { get; set; }
            public string ProposalJson { get; set; }
            public long? CreatedEventID { get; set; }
            public string ActionType { get; set; }
            public string Title { get; set; }
        }

        public GalaxyDirectorService(GalaxyManager galaxyManager) : base()
        {
            _galaxyManager = galaxyManager ?? throw new ArgumentNullException(nameof(galaxyManager));
            _geminiProvider = new GeminiGalaxyDirectorProvider();

            try
            {
                var tokenManager = new ChatGptTokenRefreshManager(new ChatGptCredentialStore());
                _chatGptProvider = new ChatGptGalaxyDirectorProvider(tokenManager);
            }
            catch
            {
                _chatGptProvider = null;
            }
        }

        public void SetCustomProvider(IAiGalaxyDirectorProvider provider)
        {
            _customProvider = provider;
        }

        public IAiGalaxyDirectorProvider GetActiveProvider()
        {
            if (_customProvider != null) return _customProvider;

            string setting = ConfigurationManager.AppSettings["GalaxyDirectorProvider"]
                ?? ConfigurationManager.AppSettings["AiNpcChatProvider"];

            if (string.Equals(setting, "ChatGPT", StringComparison.OrdinalIgnoreCase) && _chatGptProvider != null)
            {
                return _chatGptProvider;
            }

            return _geminiProvider;
        }

        public static DateTime GetTargetSlotTime(DateTime nowLocal)
        {
            int hour = nowLocal.Hour;
            int slotHour;
            if (hour >= 2 && hour < 6) slotHour = 4;
            else if (hour >= 6 && hour < 10) slotHour = 8;
            else if (hour >= 10 && hour < 14) slotHour = 12;
            else if (hour >= 14 && hour < 18) slotHour = 16;
            else if (hour >= 18 && hour < 22) slotHour = 20;
            else slotHour = 0; // Midnight / Exturn window

            return new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, slotHour, 0, 0, DateTimeKind.Unspecified);
        }

        public static bool IsForcedLiveRunAllowed(bool force, bool dryRun, bool isAdmin, bool allowForcedLiveRuns)
        {
            return !force || dryRun || (isAdmin && allowForcedLiveRuns);
        }

        public string RunScheduledDirector(long targetGalaxyID = 0, bool dryRun = false, bool force = false, DateTime? operationalLocalTime = null)
        {
            bool isEnabled = bool.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorEnabled"], out bool en) ? en : true;
            bool allowForcedLiveRuns = bool.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorAllowForcedLiveRuns"], out bool allowForce) && allowForce;
            if (!isEnabled && !force)
            {
                return JsonConvert.SerializeObject(new { status = "Disabled", message = "Galaxy Director is disabled in configuration." });
            }
            if (force && !dryRun && !allowForcedLiveRuns)
            {
                return JsonConvert.SerializeObject(new { status = "Rejected", message = "Forced live runs are disabled. Enable GalaxyDirectorAllowForcedLiveRuns only in a development environment." });
            }

            DateTime nowLocal = DateTime.SpecifyKind(operationalLocalTime ?? DateTime.Now, DateTimeKind.Unspecified);
            DateTime slotTime = force && !dryRun ? nowLocal : GetTargetSlotTime(nowLocal);

            if (slotTime.Hour == 0)
            {
                return JsonConvert.SerializeObject(new { status = "Skipped", message = "Midnight cycle is reserved for daily Exturn simulation." });
            }

            List<long> targetGalaxies = new List<long>();
            if (targetGalaxyID > 0)
            {
                targetGalaxies.Add(targetGalaxyID);
            }
            else
            {
                foreach (GalaxyCache gc in _galaxyManager.galaxyCaches.Values)
                {
                    Galaxy g = gc.galaxy;
                    if (g != null && g.bigBangComplete && g.readyForJoin && !g.gameOver && !g.locked && !g.closed)
                    {
                        targetGalaxies.Add(g.galaxyID);
                    }
                }
            }

            var results = new ConcurrentBag<DirectorExecutionResult>();
            Parallel.ForEach(targetGalaxies, new ParallelOptions
            {
                MaxDegreeOfParallelism = MaxConcurrentScheduledCycles
            }, galaxyId =>
            {
                try
                {
                    DirectorExecutionResult result = EvaluateGalaxy(galaxyId, slotTime, dryRun, force);
                    results.Add(result);
                }
                catch (Exception ex)
                {
                    results.Add(new DirectorExecutionResult
                    {
                        Success = false,
                        Status = "Failed",
                        GalaxyId = galaxyId,
                        Message = "Exception evaluating galaxy " + galaxyId + ": " + ex.Message
                    });
                }
            });

            return JsonConvert.SerializeObject(results.OrderBy(result => result.GalaxyId).ToList());
        }

        public DirectorExecutionResult EvaluateGalaxy(long galaxyID, DateTime scheduledSlotTime, bool dryRun = false, bool force = false)
        {
            object syncRoot = _galaxyLocks.GetOrAdd(galaxyID, _ => new object());
            lock (syncRoot)
            {
                Stopwatch stopwatch = Stopwatch.StartNew();
                Galaxy galaxy = _galaxyManager.galaxyOps.GetGalaxy(galaxyID);
                if (galaxy == null)
                {
                    return new DirectorExecutionResult { Success = false, Status = "Failed", GalaxyId = galaxyID, Message = "Galaxy not found: " + galaxyID };
                }

                IAiGalaxyDirectorProvider provider = GetActiveProvider();
                string providerName = provider.ProviderName;
                string modelName = provider.ProviderName;
                string executionMode = dryRun ? "DryRun" : force ? "DebugForced" : "Scheduled";
                long cycleId;
                try
                {
                    cycleId = StartCycle(galaxyID, scheduledSlotTime, executionMode, providerName, modelName);
                }
                catch (Exception startEx)
                {
                    return new DirectorExecutionResult { Success = false, Status = "Failed", GalaxyId = galaxyID, Message = "Could not claim Director cycle: " + startEx.Message };
                }

                if (cycleId == 0)
                {
                    object existing = db.ExecuteScalar(@"SELECT TOP 1 Status FROM GalaxyDirectorCycle
                        WHERE GalaxyID = @GalaxyID AND ScheduledCycleTime = @SlotTime
                          AND ExecutionMode = 'Scheduled' ORDER BY CycleID DESC",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@SlotTime", scheduledSlotTime } });
                    return new DirectorExecutionResult
                    {
                        Success = existing != null && (Convert.ToString(existing) == "Success"
                            || Convert.ToString(existing) == "NoAction"
                            || Convert.ToString(existing) == "Processing"
                            || Convert.ToString(existing) == "DryRun"),
                        Status = "Skipped",
                        GalaxyId = galaxyID,
                        Message = $"Cycle for local operational slot {scheduledSlotTime:yyyy-MM-dd HH:mm} already claimed (status {existing ?? "unknown"})."
                    };
                }

                string snapshotJson = null;
                string systemPrompt = "";
                string rawAiResponse = null;
                DirectorDecisionSet decisionSet = null;
                List<string> warnings = new List<string>();
                try
                {
                    DirectorWorldSnapshot snapshot = BuildWorldSnapshot(galaxy, scheduledSlotTime);
                    snapshotJson = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
                    systemPrompt = BuildSystemPrompt(snapshot.Budgets.MaxDecisionsPerCycle);
                    using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
                    {
                        rawAiResponse = provider.GenerateDirectorProposalAsync(systemPrompt, snapshotJson, cts.Token).GetAwaiter().GetResult();
                    }
                    decisionSet = ParseDecisionSet(rawAiResponse);
                    if (decisionSet.Decisions.Count > snapshot.Budgets.MaxDecisionsPerCycle)
                        throw new InvalidOperationException($"AI response proposed {decisionSet.Decisions.Count} decisions; the configured limit is {snapshot.Budgets.MaxDecisionsPerCycle}.");
                    
                    int acceptedCount = 0;
                    int rejectedCount = 0;
                    bool executedAnyEvent = false;
                    long? lastEventId = null;
                    string lastActionType = "";
                    string lastTitle = "";

                    Dictionary<int, RecordedDirectorDecision> recordedDecisions = GetRecordedDecisions(cycleId);
                    foreach (RecordedDirectorDecision recorded in recordedDecisions.Values.OrderBy(decision => decision.DecisionIndex))
                    {
                        if (recorded.ValidationStatus == "Rejected")
                        {
                            rejectedCount++;
                            if (!string.IsNullOrWhiteSpace(recorded.RejectionReason))
                            {
                                warnings.Add($"Decision {recorded.DecisionIndex} rejected: {recorded.RejectionReason}");
                            }
                        }
                        else if (recorded.ValidationStatus == "Accepted" || recorded.ValidationStatus == "DryRun")
                        {
                            acceptedCount++;
                        }

                        if (recorded.CreatedEventID.HasValue)
                        {
                            executedAnyEvent = true;
                            lastEventId = recorded.CreatedEventID.Value;
                            lastActionType = recorded.ActionType ?? "";
                            lastTitle = recorded.Title ?? "";
                        }
                    }

                    for (int i = 0; i < decisionSet.Decisions.Count; i++)
                    {
                        var proposal = decisionSet.Decisions[i];
                        proposal.DecisionIndex = i + 1;
                        if (recordedDecisions.ContainsKey(proposal.DecisionIndex))
                        {
                            RecordedDirectorDecision recorded = recordedDecisions[proposal.DecisionIndex];
                            if (recorded.ValidationStatus == "Accepted" || recorded.ValidationStatus == "DryRun")
                            {
                                if (!string.IsNullOrWhiteSpace(recorded.ProposalJson))
                                {
                                    try
                                    {
                                        DirectorDecisionProposal recordedProposal = JsonConvert.DeserializeObject<DirectorDecisionProposal>(recorded.ProposalJson);
                                        if (recordedProposal != null)
                                        {
                                            ApplyDryRunDecision(snapshot, recordedProposal, proposal.DecisionIndex);
                                        }
                                    }
                                    catch (JsonException)
                                    {
                                        // Legacy or damaged decision JSON must not block retrying later indexes.
                                    }
                                }
                            }

                            if (recorded.CreatedEventID.HasValue)
                            {
                                try
                                {
                                    snapshot = BuildWorldSnapshot(galaxy, scheduledSlotTime);
                                }
                                catch
                                {
                                    // Retain the in-memory reservation when refreshing fails.
                                }
                            }

                            continue;
                        }

                        string validationError = ValidateProposal(galaxy, proposal, snapshot, warnings);
                        string proposalJson = JsonConvert.SerializeObject(proposal);

                        if (validationError != null)
                        {
                            rejectedCount++;
                            warnings.Add($"Decision {proposal.DecisionIndex} rejected: {validationError}");
                            InsertDecision(cycleId, galaxyID, proposal.DecisionIndex, proposal.ActionType, proposal.Category, proposalJson, "Rejected", validationError, null);
                            continue;
                        }

                        if (dryRun)
                        {
                            acceptedCount++;
                            InsertDecision(cycleId, galaxyID, proposal.DecisionIndex, proposal.ActionType, proposal.Category, proposalJson, "DryRun", null, null);
                            ApplyDryRunDecision(snapshot, proposal, proposal.DecisionIndex);
                            continue;
                        }

                        if (proposal.ActionType == "NO_ACTION")
                        {
                            acceptedCount++;
                            InsertDecision(cycleId, galaxyID, proposal.DecisionIndex, proposal.ActionType, proposal.Category, proposalJson, "Accepted", null, null);
                            continue;
                        }

                        try
                        {
                            DirectorExecutionArtifacts artifacts = ExecuteProposal(galaxy, proposal, cycleId, proposalJson);
                            acceptedCount++;
                            executedAnyEvent = true;
                            lastEventId = artifacts.Event.DirectorEventID;
                            lastActionType = artifacts.Event.ActionType;
                            lastTitle = artifacts.Event.Title;

                            try
                            {
                                PublishExecutionArtifacts(galaxy, artifacts);
                            }
                            catch { }

                            // Validate later decisions against the state produced by earlier ones.
                            // This keeps per-cycle batches within the same active-event budgets
                            // that would apply if the decisions had arrived in separate cycles.
                            ApplyDryRunDecision(snapshot, proposal, proposal.DecisionIndex);
                            try
                            {
                                snapshot = BuildWorldSnapshot(galaxy, scheduledSlotTime);
                            }
                            catch
                            {
                                // The in-memory reservation still prevents this batch from
                                // exceeding its budgets if a refreshed snapshot is unavailable.
                            }
                        }
                        catch (DirectorDecisionProposalRejectedException rejected)
                        {
                            rejectedCount++;
                            warnings.Add($"Decision {proposal.DecisionIndex} rejected: {rejected.Message}");
                            InsertDecision(cycleId, galaxyID, proposal.DecisionIndex, proposal.ActionType, proposal.Category, proposalJson, "Rejected", rejected.Message, null);
                        }
                    }

                    PerformMaintenance(galaxyID);

                    string overallStatus = dryRun ? "DryRun"
                        : executedAnyEvent ? "Success"
                        : rejectedCount > 0 ? "Rejected" : "NoAction";
                    int totalDecisionCount = Math.Max(decisionSet.Decisions.Count,
                        recordedDecisions.Keys.DefaultIfEmpty(0).Max());
                    UpdateCycle(cycleId, overallStatus, snapshotJson, systemPrompt, rawAiResponse, JsonConvert.SerializeObject(decisionSet),
                        JsonConvert.SerializeObject(new { accepted = acceptedCount, rejected = rejectedCount }), (int)stopwatch.ElapsedMilliseconds, null, totalDecisionCount, acceptedCount, rejectedCount);

                    return new DirectorExecutionResult
                    {
                        Success = acceptedCount > 0,
                        Status = overallStatus,
                        GalaxyId = galaxyID,
                        CycleId = cycleId,
                        EventId = lastEventId,
                        ActionType = lastActionType,
                        Title = lastTitle,
                        Message = $"Processed {totalDecisionCount} decisions. {acceptedCount} accepted, {rejectedCount} rejected.",
                        ValidationWarnings = warnings
                    };
                }
                catch (Exception runEx)
                {
                    try
                    {
                        UpdateCycle(cycleId, "Failed", snapshotJson, systemPrompt, rawAiResponse,
                            decisionSet != null ? JsonConvert.SerializeObject(decisionSet) : null, null,
                            (int)stopwatch.ElapsedMilliseconds, runEx.Message);
                    }
                    catch { }

                    return new DirectorExecutionResult
                    {
                        Success = false,
                        Status = "Failed",
                        GalaxyId = galaxyID,
                        CycleId = cycleId,
                        Message = "Director cycle failed; previously committed decisions remain recorded for retry: " + runEx.Message,
                        ValidationWarnings = warnings
                    };
                }
            }
        }

        public void PerformMaintenance(long galaxyID)
        {
            DateTime nowUtc = DateTime.UtcNow;
            List<int> clearedDiscoverySectors = new List<int>();

            db.ExecuteTransaction((connection, transaction) =>
            {
                DataTable expiringDiscoveries = db.ExecuteSQL(connection, transaction, @"
                    SELECT AssociatedSectorNumber, AssociatedDiscoveryType
                    FROM GalaxyDirectorEvent WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND ActionType = 'CREATE_DISCOVERY'
                      AND Status = 'Active' AND ExpiresAtUtc <= @Now
                      AND AssociatedSectorNumber IS NOT NULL AND AssociatedDiscoveryType IS NOT NULL",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Now", nowUtc } });

                foreach (DataRow row in expiringDiscoveries.Rows)
                {
                    int sectorNumber = Convert.ToInt32(row["AssociatedSectorNumber"]);
                    string discoveryType = Convert.ToString(row["AssociatedDiscoveryType"]);
                    int cleared = db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE Sector SET AdventureType = ''
                        WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber AND AdventureType = @DiscoveryType",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@SectorNumber", sectorNumber }, { "@DiscoveryType", discoveryType }
                        });
                    if (cleared > 0) clearedDiscoverySectors.Add(sectorNumber);
                }

                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE GalaxyDirectorEvent
                    SET Status = CASE
                            WHEN ActionType = 'CREATE_DISCOVERY' AND EXISTS (
                                SELECT 1 FROM GalaxyDirectorEventInteraction i
                                WHERE i.DirectorEventID = GalaxyDirectorEvent.DirectorEventID AND i.InteractionType = 'Investigated')
                                THEN 'Completed'
                            WHEN ActionType = 'CREATE_CONTRACT' AND EXISTS (
                                SELECT 1 FROM PveContract c WHERE c.ContractID = GalaxyDirectorEvent.AssociatedContractID
                                  AND c.GalaxyID = GalaxyDirectorEvent.GalaxyID AND c.State IN ('Completed', 'Claimed'))
                                THEN 'Completed'
                            ELSE 'Expired' END,
                        CompletedAtUtc = CASE
                            WHEN ActionType = 'CREATE_DISCOVERY' AND EXISTS (
                                SELECT 1 FROM GalaxyDirectorEventInteraction i
                                WHERE i.DirectorEventID = GalaxyDirectorEvent.DirectorEventID AND i.InteractionType = 'Investigated') THEN @Now
                            WHEN ActionType = 'CREATE_CONTRACT' AND EXISTS (
                                SELECT 1 FROM PveContract c WHERE c.ContractID = GalaxyDirectorEvent.AssociatedContractID
                                  AND c.GalaxyID = GalaxyDirectorEvent.GalaxyID AND c.State IN ('Completed', 'Claimed')) THEN @Now
                            ELSE CompletedAtUtc END,
                        ResolutionSummary = CASE
                            WHEN ActionType = 'CREATE_DISCOVERY' AND EXISTS (
                                SELECT 1 FROM GalaxyDirectorEventInteraction i
                                WHERE i.DirectorEventID = GalaxyDirectorEvent.DirectorEventID AND i.InteractionType = 'Investigated')
                                THEN 'Exploration objective was investigated.'
                            WHEN ActionType = 'CREATE_CONTRACT' AND EXISTS (
                                SELECT 1 FROM PveContract c WHERE c.ContractID = GalaxyDirectorEvent.AssociatedContractID
                                  AND c.GalaxyID = GalaxyDirectorEvent.GalaxyID AND c.State IN ('Completed', 'Claimed'))
                                THEN 'PvE contract objective completed.'
                            ELSE 'Event expired without resolution.' END
                    WHERE GalaxyID = @GalaxyID AND Status = 'Active' AND ExpiresAtUtc <= @Now",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Now", nowUtc } });

                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE e
                    SET Status = 'Completed', CompletedAtUtc = @Now,
                        ResolutionSummary = 'Exploration objective was investigated.'
                    FROM GalaxyDirectorEvent e
                    INNER JOIN Sector s ON s.GalaxyID = e.GalaxyID AND s.SectorNumber = e.AssociatedSectorNumber
                    WHERE EXISTS (SELECT 1 FROM GalaxyDirectorEventInteraction i
                                  WHERE i.DirectorEventID = e.DirectorEventID AND i.InteractionType = 'Investigated')
                      AND e.GalaxyID = @GalaxyID AND e.ActionType = 'CREATE_DISCOVERY' AND e.Status = 'Active'
                      AND e.ExpiresAtUtc > @Now AND e.AssociatedDiscoveryType IS NOT NULL
                      AND s.AdventureType <> e.AssociatedDiscoveryType",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Now", nowUtc } });

                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE e
                    SET Status = CASE WHEN c.State IN ('Completed', 'Claimed') THEN 'Completed' ELSE 'Expired' END,
                        CompletedAtUtc = CASE WHEN c.State IN ('Completed', 'Claimed') THEN @Now ELSE CompletedAtUtc END,
                        ResolutionSummary = CASE
                            WHEN c.State IN ('Completed', 'Claimed') THEN 'PvE contract objective completed.'
                            WHEN c.State = 'Accepted' THEN 'PvE contract expired before completion.'
                            ELSE 'PvE contract expired without acceptance.' END
                    FROM GalaxyDirectorEvent e
                    LEFT JOIN PveContract c ON c.ContractID = e.AssociatedContractID AND c.GalaxyID = e.GalaxyID
                    WHERE e.GalaxyID = @GalaxyID AND e.ActionType = 'CREATE_CONTRACT' AND e.Status = 'Active'
                      AND (c.ContractID IS NULL OR c.State IN ('Completed', 'Claimed', 'Cancelled', 'Expired'))",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Now", nowUtc } });

                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE m
                    SET Status = CASE WHEN m.ExpiresAtUtc <= @Now THEN 'Expired' ELSE 'Cancelled' END
                    FROM GalaxyDirectorMarketModifier m
                    LEFT JOIN GalaxyDirectorEvent e ON e.DirectorEventID = m.DirectorEventID AND e.GalaxyID = m.GalaxyID
                    WHERE m.GalaxyID = @GalaxyID AND m.Status = 'Active'
                      AND (m.ExpiresAtUtc <= @Now OR e.Status <> 'Active' OR e.DirectorEventID IS NULL)",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Now", nowUtc } });
            });

            foreach (int sectorNumber in clearedDiscoverySectors)
            {
                Sector sector = _galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
                if (sector != null) sector.adventureType = "";
            }
        }

        public static int GetAuditRetentionDays()
        {
            string configVal = ConfigurationManager.AppSettings["GalaxyDirectorAuditRetentionDays"];
            if (int.TryParse(configVal, out int days) && days > 0)
            {
                return days;
            }
            return 30;
        }

        private static int GetNpcMemoryLimit()
        {
            string configVal = ConfigurationManager.AppSettings["GalaxyDirectorNpcMemoryLimit"];
            return int.TryParse(configVal, out int limit) && limit > 0 ? limit : 5;
        }

        public int PurgeOldAuditCycles(long galaxyId, int? configuredDaysToKeep = null)
        {
            int daysToKeep = configuredDaysToKeep ?? GetAuditRetentionDays();
            if (daysToKeep <= 0) daysToKeep = 30;

            DateTime cutoffUtc = DateTime.UtcNow.AddDays(-daysToKeep);
            return db.ExecuteNonQuery(@"
                DELETE FROM GalaxyDirectorCycle
                WHERE GalaxyID = @GalaxyID AND ExecutedAtUtc < @Cutoff",
                new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyId },
                    { "@Cutoff", cutoffUtc }
                });
        }

        public DirectorWorldSnapshot BuildWorldSnapshot(Galaxy galaxy, DateTime scheduledSlotTime)
        {
            var snapshot = new DirectorWorldSnapshot();
            long galaxyID = galaxy.galaxyID;
            DateTime nowUtc = DateTime.UtcNow;
            DateTime yesterdayUtc = nowUtc.AddDays(-1);
            DateTime threeDaysAgoUtc = nowUtc.AddDays(-3);

            snapshot.Galaxy.GalaxyId = galaxyID;
            snapshot.Galaxy.GalaxyName = galaxy.galaxyName;
            snapshot.Galaxy.Age = galaxy.age;
            snapshot.Galaxy.SectorCount = galaxy.cols * galaxy.rows;
            snapshot.Galaxy.CurrentCycleTimeLocal = DateTime.SpecifyKind(scheduledSlotTime, DateTimeKind.Unspecified);
            snapshot.Galaxy.LastExturnTimeUtc = galaxy.lastExturnCompleted;
            int galaxyPveThreatLevel = _galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);

            object previousRun = db.ExecuteScalar(@"SELECT TOP 1 ExecutedAtUtc FROM GalaxyDirectorCycle
                WHERE GalaxyID = @GalaxyID AND Status IN ('Success', 'NoAction') ORDER BY CycleID DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            if (previousRun != null && previousRun != DBNull.Value)
            {
                snapshot.Galaxy.PreviousDirectorRunTimeUtc = Convert.ToDateTime(previousRun);
            }

            snapshot.Galaxy.TotalPorts = Convert.ToInt32(db.ExecuteScalar(
                "SELECT COUNT(*) FROM Port WHERE GalaxyID = @GalaxyID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } }) ?? 0);
            snapshot.Galaxy.TotalPlanets = Convert.ToInt32(db.ExecuteScalar(
                "SELECT COUNT(*) FROM Planet WHERE GalaxyID = @GalaxyID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } }) ?? 0);

            int discoveredSectors = Convert.ToInt32(db.ExecuteScalar(
                "SELECT COUNT(DISTINCT SectorNumber) FROM VisitedSectorData WHERE GalaxyID = @GalaxyID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } }) ?? 0);
            snapshot.Galaxy.DiscoveredPercentage = snapshot.Galaxy.SectorCount > 0
                ? Math.Round((double)discoveredSectors / snapshot.Galaxy.SectorCount * 100.0, 1)
                : 0.0;

            snapshot.Activity.ActivePlayersCount24h = Convert.ToInt32(db.ExecuteScalar(@"
                SELECT COUNT(*)
                FROM Player p
                INNER JOIN SectorumUser u ON u.UserID = p.UserID
                WHERE p.GalaxyID = @GalaxyID AND p.NPC = 0 AND u.LastLoginDate >= @Since",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Since", DateTime.Now.AddDays(-1) } }) ?? 0);
            snapshot.Activity.RecentDirectorSectorsVisitedCount = Convert.ToInt32(db.ExecuteScalar(@"
                SELECT COUNT(DISTINCT e.AssociatedSectorNumber)
                FROM GalaxyDirectorEventInteraction i
                INNER JOIN GalaxyDirectorEvent e ON e.DirectorEventID = i.DirectorEventID
                WHERE e.GalaxyID = @GalaxyID AND i.InteractionType = 'Visited' AND i.CreatedAtUtc >= @Since",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Since", yesterdayUtc } }) ?? 0);

            DataTable logs = db.ExecuteSQL(@"
                SELECT TOP 6 Message FROM GalaxyLog
                WHERE GalaxyID = @GalaxyID AND LogDate >= @Since AND PersonalMessage = 0 AND SystemMessage = 0
                ORDER BY GalaxyLogID DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Since", yesterdayUtc } });
            foreach (DataRow row in logs.Rows)
            {
                string message = row["Message"]?.ToString();
                if (!string.IsNullOrWhiteSpace(message)) snapshot.Activity.RecentNotableLogs.Add(message);
            }

            DataTable ports = db.ExecuteSQL(@"
                SELECT TOP 100 PortID, PortName, SectorNumber, PortType,
                    FuelOnPort, FuelMaxHolds, FuelMarketType,
                    OrganicsOnPort, OrganicsMaxHolds, OrganicsMarketType,
                    EquipmentOnPort, EquipmentMaxHolds, EquipmentMarketType
                FROM Port WHERE GalaxyID = @GalaxyID AND PortType = @StandardPortType
                ORDER BY PortID",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyID }, { "@StandardPortType", Constants.PORT_TYPE_STANDARD }
                });
            foreach (DataRow row in ports.Rows)
            {
                var port = new EligibleDirectorPortDto
                {
                    PortId = Convert.ToInt64(row["PortID"]),
                    PortName = Convert.ToString(row["PortName"]),
                    SectorNumber = Convert.ToInt32(row["SectorNumber"]),
                    CanIssueContracts = galaxyPveThreatLevel > 0
                };
                if (Convert.ToInt32(row["FuelMarketType"]) != Constants.MARKET_TYPE_NONE) port.TradableCommodities.Add("fuel");
                if (Convert.ToInt32(row["OrganicsMarketType"]) != Constants.MARKET_TYPE_NONE) port.TradableCommodities.Add("organics");
                if (Convert.ToInt32(row["EquipmentMarketType"]) != Constants.MARKET_TYPE_NONE) port.TradableCommodities.Add("equipment");
                snapshot.EligiblePorts.Add(port);

                CheckCommodityAnomaly(snapshot.EconomyAnomalies, port.PortId, port.PortName, port.SectorNumber,
                    "fuel", Convert.ToInt32(row["FuelOnPort"]), Convert.ToInt32(row["FuelMaxHolds"]));
                CheckCommodityAnomaly(snapshot.EconomyAnomalies, port.PortId, port.PortName, port.SectorNumber,
                    "organics", Convert.ToInt32(row["OrganicsOnPort"]), Convert.ToInt32(row["OrganicsMaxHolds"]));
                CheckCommodityAnomaly(snapshot.EconomyAnomalies, port.PortId, port.PortName, port.SectorNumber,
                    "equipment", Convert.ToInt32(row["EquipmentOnPort"]), Convert.ToInt32(row["EquipmentMaxHolds"]));
            }
            snapshot.EconomyAnomalies = snapshot.EconomyAnomalies
                .OrderBy(a => a.StockPercentage)
                .Take(8)
                .ToList();

            DataTable candidateRows = db.ExecuteSQL(@"
                SELECT TOP 10 s.SectorNumber, s.Ring
                FROM Sector s
                WHERE s.GalaxyID = @GalaxyID AND s.Ring > 0 AND s.SafeZone = 0 AND s.HomeSector = 0
                  AND s.HasPort = 0 AND (s.AdventureType IS NULL OR s.AdventureType = '')
                  AND NOT EXISTS (SELECT 1 FROM Player p INNER JOIN Ship sh ON sh.GalaxyID = p.GalaxyID AND sh.ShipID = p.CurrentShipID
                                  WHERE p.GalaxyID = s.GalaxyID AND p.NPC = 0 AND sh.CurrentSectorNumber = s.SectorNumber)
                ORDER BY NEWID()",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            foreach (DataRow row in candidateRows.Rows)
            {
                int sectorNumber = Convert.ToInt32(row["SectorNumber"]);
                int ring = Convert.ToInt32(row["Ring"]);
                snapshot.ExplorationCandidates.Add(new ExplorationCandidateDto
                {
                    SectorNumber = sectorNumber,
                    Ring = ring,
                    Description = $"Ring {ring} remote sector {sectorNumber}"
                });
            }

            DataTable npcs = db.ExecuteSQL(@"
                SELECT p.PlayerName, p.IsAlien, s.ShipName, s.CurrentSectorNumber
                FROM Player p
                INNER JOIN Ship s ON s.ShipID = p.CurrentShipID AND s.GalaxyID = p.GalaxyID
                WHERE p.GalaxyID = @GalaxyID AND p.NPC = 1 AND p.Active = 1
                  AND (p.PlayerName IN ('Tinfoil Tom', 'Blorp', 'Karen', 'Scraps') OR p.IsAlien = 1)
                  AND s.CurrentSectorNumber > 0",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            foreach (DataRow row in npcs.Rows)
            {
                snapshot.NotableNpcs.Add(new NotableNpcDto
                {
                    Name = Convert.ToString(row["PlayerName"]),
                    ShipName = row["ShipName"] != DBNull.Value ? Convert.ToString(row["ShipName"]) : "Vessel",
                    Faction = Convert.ToBoolean(row["IsAlien"]) ? "Alien" : "Independent",
                    SectorNumber = Convert.ToInt32(row["CurrentSectorNumber"])
                });
            }

            try
            {
                DataTable memTable = db.ExecuteSQL(@"
                    SELECT NpcName, FactText FROM GalaxyDirectorNpcMemory
                    WHERE GalaxyID = @GalaxyID ORDER BY CreatedAtUtc DESC",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
                foreach (NotableNpcDto npc in snapshot.NotableNpcs)
                {
                    foreach (DataRow mrow in memTable.Rows)
                    {
                        if (string.Equals(Convert.ToString(mrow["NpcName"]), npc.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            if (npc.NarrativeMemories.Count < GetNpcMemoryLimit())
                            {
                                npc.NarrativeMemories.Add(Convert.ToString(mrow["FactText"]));
                            }
                        }
                    }
                }
            }
            catch
            {
                // Silently skip if table is empty or being created
            }

            DataTable events = db.ExecuteSQL(@"
                SELECT TOP 50 DirectorEventID, StorylineID, Title, ActionType, Status, ParentEventID,
                       AssociatedNpcName, AssociatedSectorNumber, AssociatedDiscoveryType,
                       AssociatedPortID, AssociatedCommodity, AssociatedContractID, CreatedAtUtc, ExpiresAtUtc, ParametersJson,
                       Phase, Visibility, PublicClue, IsMajorEvent, CooperativeObjectiveType,
                       CooperativeTargetAmount, CooperativeCurrentAmount, CorporationID
                FROM GalaxyDirectorEvent
                WHERE GalaxyID = @GalaxyID
                  AND (Status IN ('Active', 'Completed') OR CreatedAtUtc >= @Since)
                ORDER BY DirectorEventID DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Since", threeDaysAgoUtc } });
            foreach (DataRow row in events.Rows)
            {
                DateTime expiresAtUtc = Convert.ToDateTime(row["ExpiresAtUtc"]);
                var eventDto = new ActiveDirectorEventDto
                {
                    EventId = Convert.ToInt64(row["DirectorEventID"]),
                    StorylineId = Convert.ToString(row["StorylineID"]),
                    Title = Convert.ToString(row["Title"]),
                    ActionType = Convert.ToString(row["ActionType"]),
                    Status = Convert.ToString(row["Status"]) == "Active" && expiresAtUtc <= nowUtc
                        ? "Expired"
                        : Convert.ToString(row["Status"]),
                    Phase = row.Table.Columns.Contains("Phase") && row["Phase"] != DBNull.Value ? row["Phase"].ToString() : "Active",
                    Visibility = row.Table.Columns.Contains("Visibility") && row["Visibility"] != DBNull.Value ? row["Visibility"].ToString() : "Public",
                    PublicClue = row.Table.Columns.Contains("PublicClue") && row["PublicClue"] != DBNull.Value ? row["PublicClue"].ToString() : "",
                    IsMajorEvent = row.Table.Columns.Contains("IsMajorEvent") && row["IsMajorEvent"] != DBNull.Value && Convert.ToBoolean(row["IsMajorEvent"]),
                    CooperativeObjectiveType = row.Table.Columns.Contains("CooperativeObjectiveType") && row["CooperativeObjectiveType"] != DBNull.Value ? row["CooperativeObjectiveType"].ToString() : "",
                    CooperativeTargetAmount = row.Table.Columns.Contains("CooperativeTargetAmount") && row["CooperativeTargetAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeTargetAmount"]) : (int?)null,
                    CooperativeCurrentAmount = row.Table.Columns.Contains("CooperativeCurrentAmount") && row["CooperativeCurrentAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeCurrentAmount"]) : 0,
                    CorporationID = row.Table.Columns.Contains("CorporationID") && row["CorporationID"] != DBNull.Value ? Convert.ToInt64(row["CorporationID"]) : (long?)null,
                    ParentEventId = row["ParentEventID"] != DBNull.Value ? Convert.ToInt64(row["ParentEventID"]) : (long?)null,
                    AssociatedNpc = row["AssociatedNpcName"] != DBNull.Value ? Convert.ToString(row["AssociatedNpcName"]) : "",
                    AssociatedSector = row["AssociatedSectorNumber"] != DBNull.Value ? Convert.ToInt32(row["AssociatedSectorNumber"]) : (int?)null,
                    AssociatedDiscoveryType = row["AssociatedDiscoveryType"] != DBNull.Value ? Convert.ToString(row["AssociatedDiscoveryType"]) : "",
                    AssociatedPortId = row["AssociatedPortID"] != DBNull.Value ? Convert.ToInt64(row["AssociatedPortID"]) : (long?)null,
                    AssociatedCommodity = row["AssociatedCommodity"] != DBNull.Value ? Convert.ToString(row["AssociatedCommodity"]) : "",
                    AssociatedContractId = row["AssociatedContractID"] != DBNull.Value ? Convert.ToInt64(row["AssociatedContractID"]) : (long?)null,
                    CreatedAtUtc = Convert.ToDateTime(row["CreatedAtUtc"]),
                    RemainingHours = Math.Max(0, (expiresAtUtc - nowUtc).TotalHours)
                };
                PopulateInteractionSummary(galaxyID, eventDto, row["ParametersJson"]?.ToString());
                snapshot.ActiveStorylinesAndEvents.Add(eventDto);
            }

            DataTable recentEvents = db.ExecuteSQL(@"
                SELECT ActionType, AssociatedNpcName, AssociatedSectorNumber, AssociatedCommodity, Title
                FROM GalaxyDirectorEvent WHERE GalaxyID = @GalaxyID AND CreatedAtUtc >= @Since",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Since", threeDaysAgoUtc } });
            foreach (DataRow row in recentEvents.Rows)
            {
                AddDistinct(snapshot.RecentHistory.RecentEventTypes, row["ActionType"]?.ToString());
                AddDistinct(snapshot.RecentHistory.RecentNpcs, row["AssociatedNpcName"]?.ToString());
                if (row["AssociatedSectorNumber"] != DBNull.Value)
                {
                    int sectorNumber = Convert.ToInt32(row["AssociatedSectorNumber"]);
                    if (!snapshot.RecentHistory.RecentSectors.Contains(sectorNumber)) snapshot.RecentHistory.RecentSectors.Add(sectorNumber);
                }
                AddDistinct(snapshot.RecentHistory.RecentCommodities, row["AssociatedCommodity"]?.ToString());
                AddDistinct(snapshot.RecentHistory.RecentHeadlines, row["Title"]?.ToString());
            }

            foreach (ActiveDirectorEventDto directorEvent in snapshot.ActiveStorylinesAndEvents)
            {
                if (directorEvent.CreatedAtUtc < yesterdayUtc) continue;
                AddDistinct(snapshot.RecentHistory.NpcsOnCooldown, directorEvent.AssociatedNpc);
                if (directorEvent.AssociatedSector.HasValue
                    && !snapshot.RecentHistory.SectorsOnCooldown.Contains(directorEvent.AssociatedSector.Value))
                {
                    snapshot.RecentHistory.SectorsOnCooldown.Add(directorEvent.AssociatedSector.Value);
                }
            }

            bool majorActive = snapshot.ActiveStorylinesAndEvents.Any(e => e.Status == "Active" && e.IsMajorEvent);
            snapshot.RecentHistory.IsMajorEventActive = majorActive;

            object lastMajorEvent = db.ExecuteScalar(@"
                SELECT TOP 1 COALESCE(CompletedAtUtc, CreatedAtUtc) FROM GalaxyDirectorEvent
                WHERE GalaxyID = @GalaxyID AND IsMajorEvent = 1
                ORDER BY COALESCE(CompletedAtUtc, CreatedAtUtc) DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            if (lastMajorEvent != null && lastMajorEvent != DBNull.Value)
            {
                DateTime lastComp = Convert.ToDateTime(lastMajorEvent);
                snapshot.RecentHistory.LastMajorEventCompletedAtUtc = lastComp;
                snapshot.RecentHistory.DaysSinceLastMajorEvent = Math.Max(0, (nowUtc - lastComp).TotalDays);
            }
            else
            {
                snapshot.RecentHistory.DaysSinceLastMajorEvent = 999;
            }

            try
            {
                DataTable corps = db.ExecuteSQL(@"
                    SELECT CorporationID, CorporationName FROM Corporation
                    WHERE GalaxyID = @GalaxyID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
                foreach (DataRow crow in corps.Rows)
                {
                    snapshot.EligibleCorporations.Add(new EligibleDirectorCorporationDto
                    {
                        CorporationId = Convert.ToInt64(crow["CorporationID"]),
                        CorporationName = Convert.ToString(crow["CorporationName"])
                    });
                }
            }
            catch
            {
                // Silently skip if table is empty
            }

            snapshot.OuterRim = BuildOuterRimStatus(galaxyID, nowUtc);
            RefreshContentBudgets(snapshot);
            return snapshot;
        }

        private DirectorOuterRimStatusDto BuildOuterRimStatus(long galaxyID, DateTime nowUtc)
        {
            var status = new DirectorOuterRimStatusDto();
            DataTable queued = db.ExecuteSQL(@"
                SELECT TOP 1 e.Title, s.Theme
                FROM OuterRimDirectorSchedule s
                INNER JOIN GalaxyDirectorEvent e ON e.DirectorEventID = s.DirectorEventID
                WHERE s.GalaxyID = @GalaxyID AND s.Status = 'Queued'
                ORDER BY s.ScheduleID DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            status.HasQueuedRegion = queued.Rows.Count > 0;

            DataTable active = db.ExecuteSQL(@"
                SELECT TOP 1 RegionName, Theme, ExpiresAtUtc
                FROM OuterRimRegion
                WHERE GalaxyID = @GalaxyID AND Status IN ('Active', 'Collapsing')
                ORDER BY CreatedAtUtc DESC, RegionID DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            status.HasActiveRegion = active.Rows.Count > 0;
            if (status.HasActiveRegion)
            {
                DataRow row = active.Rows[0];
                status.CurrentRegionName = Convert.ToString(row["RegionName"]);
                status.CurrentTheme = Convert.ToString(row["Theme"]);
                status.ExpiresAtUtc = Convert.ToDateTime(row["ExpiresAtUtc"]);
            }

            object lastResolved = db.ExecuteScalar(@"
                SELECT MAX(COALESCE(s.ClosedAtUtc, r.ResolvedAtUtc))
                FROM OuterRimRegion r
                LEFT JOIN OuterRimDirectorSchedule s ON s.RegionID = r.RegionID
                WHERE r.GalaxyID = @GalaxyID AND r.Status = 'Collapsed'",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            if (lastResolved != null && lastResolved != DBNull.Value)
            {
                DateTime nextAvailable = Convert.ToDateTime(lastResolved).AddDays(7);
                if (nextAvailable > nowUtc) status.NextAvailableAtUtc = nextAvailable;
            }

            status.CanSchedule = !status.HasQueuedRegion && !status.HasActiveRegion && !status.NextAvailableAtUtc.HasValue;
            return status;
        }

        private void RefreshContentBudgets(DirectorWorldSnapshot snapshot)
        {
            int activeContracts = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && e.ActionType == "CREATE_CONTRACT");
            int activeDiscoveries = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && e.ActionType == "CREATE_DISCOVERY");
            int activeMarkets = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && e.ActionType == "CREATE_MARKET_EVENT");
            int activeStorylines = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && !string.IsNullOrWhiteSpace(e.StorylineId));
            int activeMinors = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && !e.IsMajorEvent);
            int activeRegional = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && e.Visibility == "Regional");

            int maxDecisions = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxDecisionsPerCycle"], out int md) && md > 0 ? md : 4;
            int maxMajorStorylines = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxMajorStorylines"], out int mms) && mms > 0 ? mms : 1;
            int maxRegional = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxRegionalEvents"], out int mre) && mre > 0 ? mre : 3;
            int maxMinor = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxMinorEvents"], out int mme) && mme > 0 ? mme : 5;
            int maxMarket = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxMarketEvents"], out int mkt) && mkt > 0 ? mkt : MaxActiveMarketEvents;
            int maxSignals = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxNarrativeSignals"], out int mns) && mns > 0 ? mns : 4;
            int maxActiveMajor = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMaxActiveMajorEvents"], out int mam) && mam > 0 ? mam : 1;
            int majorCooldownDays = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMajorEventCooldownDays"], out int mcd) && mcd > 0 ? mcd : 7;
            bool majorEventsEnabled = !bool.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorMajorEventsEnabled"], out bool meEn) || meEn;

            int activeMajor = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active" && e.IsMajorEvent);
            bool majorEventAvailable = majorEventsEnabled && activeMajor < maxActiveMajor
                && snapshot.RecentHistory.DaysSinceLastMajorEvent >= majorCooldownDays;

            snapshot.Budgets.MaxDecisionsPerCycle = maxDecisions;
            snapshot.Budgets.MajorStorylineSlotsAvailable = majorEventAvailable
                ? Math.Max(0, Math.Min(maxMajorStorylines, MaxActiveStorylines) - activeStorylines)
                : 0;
            snapshot.Budgets.RegionalMediumEventSlotsAvailable = Math.Max(0, maxRegional - activeRegional);
            snapshot.Budgets.MinorEventSlotsAvailable = Math.Max(0, maxMinor - activeMinors);
            snapshot.Budgets.ContractSlotsAvailable = Math.Max(0, Math.Min(maxRegional, MaxActiveContracts) - activeContracts);
            snapshot.Budgets.DiscoverySlotsAvailable = Math.Max(0, Math.Min(maxMinor, MaxActiveDiscoveries) - activeDiscoveries);
            snapshot.Budgets.MarketEventSlotsAvailable = Math.Max(0, Math.Min(maxMarket, MaxActiveMarketEvents) - activeMarkets);
            snapshot.Budgets.OuterRimRegionSlotsAvailable = snapshot.OuterRim != null && snapshot.OuterRim.CanSchedule ? 1 : 0;
            snapshot.Budgets.NarrativeSignalSlotsAvailable = maxSignals;
        }

        private void ApplyDryRunDecision(DirectorWorldSnapshot snapshot, DirectorDecisionProposal proposal, int decisionIndex)
        {
            if (snapshot == null || proposal == null || proposal.ActionType == "NO_ACTION") return;

            ActiveDirectorEventDto parent = proposal.ParentEventId.HasValue
                ? snapshot.ActiveStorylinesAndEvents.FirstOrDefault(e => e.EventId == proposal.ParentEventId.Value)
                : null;
            if (parent != null && (proposal.ActionType == "CONTINUE_EVENT" || proposal.ActionType == "CONCLUDE_EVENT"))
                parent.Status = proposal.ActionType == "CONTINUE_EVENT" ? "Superseded" : "Completed";

            if (proposal.ActionType != "CONCLUDE_EVENT")
            {
                DirectorActionParameters parameters = proposal.Parameters ?? new DirectorActionParameters();
                snapshot.ActiveStorylinesAndEvents.Add(new ActiveDirectorEventDto
                {
                    EventId = long.MinValue + decisionIndex,
                    StorylineId = proposal.StorylineId ?? "",
                    Title = proposal.Title ?? "",
                    ActionType = proposal.ActionType,
                    Status = proposal.ActionType == "CREATE_OUTER_RIM" ? "Scheduled" : "Active",
                    Visibility = proposal.Visibility ?? "Public",
                    IsMajorEvent = proposal.IsMajorEvent == true,
                    AssociatedNpc = parameters.NpcName ?? "",
                    AssociatedSector = parameters.SectorNumber,
                    AssociatedPortId = parameters.PortId,
                    AssociatedCommodity = parameters.Commodity ?? ""
                });

                if (!string.IsNullOrWhiteSpace(parameters.NpcName))
                    AddDistinct(snapshot.RecentHistory.NpcsOnCooldown, parameters.NpcName);
                if (parameters.SectorNumber.HasValue && !snapshot.RecentHistory.SectorsOnCooldown.Contains(parameters.SectorNumber.Value))
                    snapshot.RecentHistory.SectorsOnCooldown.Add(parameters.SectorNumber.Value);
            }

            if (proposal.ActionType == "CREATE_OUTER_RIM" && snapshot.OuterRim != null)
            {
                snapshot.OuterRim.CanSchedule = false;
                snapshot.Budgets.OuterRimRegionSlotsAvailable = 0;
            }

            RefreshContentBudgets(snapshot);
        }

        private static void AddDistinct(List<string> values, string value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !values.Contains(value, StringComparer.OrdinalIgnoreCase)) values.Add(value);
        }

        private void PopulateInteractionSummary(long galaxyID, ActiveDirectorEventDto eventDto, string parametersJson)
        {
            switch (eventDto.ActionType)
            {
                case "CREATE_DISCOVERY":
                    DataTable discoveryStats = db.ExecuteSQL(@"
                        SELECT COUNT(DISTINCT CASE WHEN InteractionType = 'Visited' THEN PlayerID END) AS Visitors,
                               COUNT(DISTINCT CASE WHEN InteractionType = 'Investigated' THEN PlayerID END) AS Investigators
                        FROM GalaxyDirectorEventInteraction WHERE DirectorEventID = @EventID",
                        new Dictionary<string, object> { { "@EventID", eventDto.EventId } });
                    if (discoveryStats.Rows.Count > 0)
                    {
                        eventDto.VisitorCount = Convert.ToInt32(discoveryStats.Rows[0]["Visitors"]);
                        eventDto.InvestigationCount = Convert.ToInt32(discoveryStats.Rows[0]["Investigators"]);
                    }
                    eventDto.PlayerInteracted = eventDto.VisitorCount > 0 || eventDto.InvestigationCount > 0;
                    eventDto.InteractionSummary = eventDto.Status == "Completed"
                        ? $"Discovery investigated and completed by {eventDto.InvestigationCount} captain(s); {eventDto.VisitorCount} captain(s) visited."
                        : eventDto.Status == "Expired"
                            ? $"Discovery expired after {eventDto.VisitorCount} captain(s) visited and {eventDto.InvestigationCount} investigated."
                            : eventDto.VisitorCount == 0
                                ? "No captain has visited this discovery yet."
                                : $"{eventDto.VisitorCount} captain(s) visited; {eventDto.InvestigationCount} investigated it. The discovery is still active.";
                    break;

                case "CREATE_CONTRACT":
                    if (eventDto.AssociatedContractId.HasValue)
                    {
                        DataTable contract = db.ExecuteSQL(@"
                            SELECT c.State, CASE WHEN c.PlayerID IS NULL THEN 0 ELSE 1 END AS Acceptances,
                                   ISNULL(SUM(o.CurrentAmount), 0) AS Progress, ISNULL(SUM(o.RequiredAmount), 0) AS Required
                            FROM PveContract c LEFT JOIN PveContractObjective o ON o.ContractID = c.ContractID
                            WHERE c.GalaxyID = @GalaxyID AND c.ContractID = @ContractID
                            GROUP BY c.State, c.PlayerID",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@ContractID", eventDto.AssociatedContractId.Value } });
                        if (contract.Rows.Count > 0)
                        {
                            DataRow row = contract.Rows[0];
                            eventDto.ContractAcceptanceCount = Convert.ToInt32(row["Acceptances"]);
                            eventDto.ObjectiveProgress = Convert.ToInt32(row["Progress"]);
                            eventDto.ObjectiveRequired = Convert.ToInt32(row["Required"]);
                            string state = Convert.ToString(row["State"]);
                            eventDto.PlayerInteracted = eventDto.ContractAcceptanceCount > 0;
                            eventDto.InteractionSummary = state == "Offered"
                                ? "No captain has accepted the contract yet."
                                : state == "Accepted"
                                    ? $"One captain accepted; objective progress is {eventDto.ObjectiveProgress}/{eventDto.ObjectiveRequired}."
                                    : $"Contract state is {state}; objective progress is {eventDto.ObjectiveProgress}/{eventDto.ObjectiveRequired}.";
                        }
                        else
                        {
                            eventDto.InteractionSummary = eventDto.Status == "Expired"
                                ? "The contract expired or was removed before a current contract record could be loaded."
                                : "The linked contract record is unavailable; no further objective progress can be reported.";
                        }
                    }
                    break;

                case "CREATE_MARKET_EVENT":
                    if (eventDto.AssociatedPortId.HasValue && !string.IsNullOrWhiteSpace(eventDto.AssociatedCommodity))
                    {
                        DataTable directTrades = db.ExecuteSQL(@"
                            SELECT COUNT(*) AS TradeCount, ISNULL(SUM(Quantity), 0) AS Quantity
                            FROM PortTradeLedger
                            WHERE GalaxyID = @GalaxyID AND PortID = @PortID AND GoodsType = @Commodity AND CreatedAt >= @Since",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID }, { "@PortID", eventDto.AssociatedPortId.Value },
                                { "@Commodity", eventDto.AssociatedCommodity }, { "@Since", eventDto.CreatedAtUtc }
                            });
                        if (directTrades.Rows.Count > 0)
                        {
                            eventDto.PlayerTradeCount = Convert.ToInt32(directTrades.Rows[0]["TradeCount"]);
                            eventDto.PlayerTradeQuantity = Convert.ToInt32(Math.Min(Int32.MaxValue, Convert.ToInt64(directTrades.Rows[0]["Quantity"])));
                        }
                        DataTable automatedTrades = db.ExecuteSQL(@"
                            SELECT COUNT(*) AS TradeCount, ISNULL(SUM(AcceptedQuantity), 0) AS Quantity
                            FROM PortAgreementTradeLedger
                            WHERE GalaxyID = @GalaxyID AND PortID = @PortID AND GoodsType = @Commodity AND CreatedAt >= @Since",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID }, { "@PortID", eventDto.AssociatedPortId.Value },
                                { "@Commodity", eventDto.AssociatedCommodity }, { "@Since", eventDto.CreatedAtUtc }
                            });
                        if (automatedTrades.Rows.Count > 0)
                        {
                            eventDto.AutomatedTradeCount = Convert.ToInt32(automatedTrades.Rows[0]["TradeCount"]);
                            eventDto.AutomatedTradeQuantity = Convert.ToInt32(Math.Min(Int32.MaxValue, Convert.ToInt64(automatedTrades.Rows[0]["Quantity"])));
                        }
                        eventDto.InitialCommodityStock = ReadIntFromJson(parametersJson, "initialStock");
                        eventDto.CurrentCommodityStock = GetCommodityStock(galaxyID, eventDto.AssociatedPortId.Value, eventDto.AssociatedCommodity);
                        int totalTrades = eventDto.PlayerTradeCount + eventDto.AutomatedTradeCount;
                        eventDto.PlayerInteracted = eventDto.PlayerTradeCount > 0;
                        eventDto.InteractionSummary = totalTrades == 0
                            ? $"No recorded direct or planetary-agreement trades in {eventDto.AssociatedCommodity}; port stock changed from {eventDto.InitialCommodityStock} to {eventDto.CurrentCommodityStock} across all supply and demand systems."
                            : $"{eventDto.PlayerTradeCount} direct player trade(s) for {eventDto.PlayerTradeQuantity} unit(s), {eventDto.AutomatedTradeCount} planetary-agreement trade(s) for {eventDto.AutomatedTradeQuantity} unit(s); total port stock changed from {eventDto.InitialCommodityStock} to {eventDto.CurrentCommodityStock}.";
                    }
                    break;

                default:
                    eventDto.PlayerInteracted = eventDto.Status == "Completed";
                    eventDto.InteractionSummary = eventDto.Status == "Completed"
                        ? "The narrative event was concluded."
                        : eventDto.Status == "Expired"
                            ? "The narrative event expired without a recorded mechanical objective."
                            : "Narrative event; no event-specific player objective is tracked.";
                    break;
            }
        }

        private int GetCommodityStock(long galaxyID, long portID, string commodity)
        {
            string stockColumn = commodity == "fuel" ? "FuelOnPort"
                : commodity == "organics" ? "OrganicsOnPort"
                : commodity == "equipment" ? "EquipmentOnPort" : null;
            if (stockColumn == null) return 0;
            object value = db.ExecuteScalar("SELECT " + stockColumn + " FROM Port WHERE GalaxyID = @GalaxyID AND PortID = @PortID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PortID", portID } });
            return value == null || value == DBNull.Value ? 0 : Convert.ToInt32(value);
        }

        private int GetCommodityStock(SqlConnection connection, SqlTransaction transaction, long galaxyID, long portID, string commodity)
        {
            string stockColumn = commodity == "fuel" ? "FuelOnPort"
                : commodity == "organics" ? "OrganicsOnPort"
                : commodity == "equipment" ? "EquipmentOnPort" : null;
            if (stockColumn == null) throw new InvalidOperationException("Unsupported market commodity.");
            object stock = db.ExecuteScalar(connection, transaction,
                "SELECT " + stockColumn + " FROM Port WITH (UPDLOCK, HOLDLOCK) WHERE GalaxyID = @GalaxyID AND PortID = @PortID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PortID", portID } });
            if (stock == null || stock == DBNull.Value) throw new InvalidOperationException("Market port disappeared before event creation.");
            return Convert.ToInt32(stock);
        }

        public void RecordDiscoveryInteraction(long galaxyID, long playerID, int sectorNumber, string interactionType)
        {
            if (galaxyID <= 0 || playerID <= 0 || sectorNumber <= 0
                || (interactionType != "Visited" && interactionType != "Investigated")) return;
            try
            {
                db.ExecuteNonQuery(@"
                    INSERT INTO GalaxyDirectorEventInteraction (DirectorEventID, PlayerID, InteractionType, CreatedAtUtc)
                    SELECT e.DirectorEventID, @PlayerID, @InteractionType, SYSUTCDATETIME()
                    FROM GalaxyDirectorEvent e
                    WHERE e.GalaxyID = @GalaxyID AND e.ActionType = 'CREATE_DISCOVERY'
                      AND e.Status = 'Active' AND e.ExpiresAtUtc > SYSUTCDATETIME()
                      AND e.AssociatedSectorNumber = @SectorNumber
                      AND (@InteractionType <> 'Investigated' OR e.AssociatedDiscoveryType = (
                          SELECT s.AdventureType FROM Sector s WHERE s.GalaxyID = e.GalaxyID AND s.SectorNumber = e.AssociatedSectorNumber))
                      AND NOT EXISTS (SELECT 1 FROM GalaxyDirectorEventInteraction i
                          WHERE i.DirectorEventID = e.DirectorEventID AND i.PlayerID = @PlayerID AND i.InteractionType = @InteractionType)",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID }, { "@PlayerID", playerID },
                        { "@SectorNumber", sectorNumber }, { "@InteractionType", interactionType }
                    });

                if (interactionType == "Visited")
                {
                    DataTable coopEvents = db.ExecuteSQL(@"
                        SELECT DirectorEventID FROM GalaxyDirectorEvent
                        WHERE GalaxyID = @GalaxyID AND Status = 'Active' AND Phase <> 'Resolved' AND CooperativeObjectiveType = 'SectorSurvey'
                          AND AssociatedSectorNumber = @SectorNumber AND ExpiresAtUtc > SYSUTCDATETIME()",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@SectorNumber", sectorNumber } });
                    foreach (DataRow crow in coopEvents.Rows)
                    {
                        long eventId = Convert.ToInt64(crow["DirectorEventID"]);
                        RecordCooperativeContribution(galaxyID, eventId, playerID, "Survey", $"survey:{galaxyID}:{sectorNumber}:{playerID}", 1);
                    }
                }
                else if (interactionType == "Investigated")
                {
                    DataTable coopEvents = db.ExecuteSQL(@"
                        SELECT DirectorEventID FROM GalaxyDirectorEvent
                        WHERE GalaxyID = @GalaxyID AND Status = 'Active' AND Phase <> 'Resolved'
                          AND CooperativeObjectiveType = 'AnomalyInvestigation'
                          AND AssociatedSectorNumber = @SectorNumber AND ExpiresAtUtc > SYSUTCDATETIME()",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@SectorNumber", sectorNumber } });
                    foreach (DataRow crow in coopEvents.Rows)
                    {
                        long eventId = Convert.ToInt64(crow["DirectorEventID"]);
                        RecordCooperativeContribution(galaxyID, eventId, playerID, "Investigation", $"investigation:{eventId}:{playerID}", 1);
                    }
                }
            }
            catch
            {
                // Telemetry must not block ordinary movement or exploration.
            }
        }

        public void CheckCooperativeTradeContribution(long galaxyID, long portID, long playerID, string goodsType, string tradeID, int quantity)
        {
            if (galaxyID <= 0 || portID <= 0 || playerID <= 0 || string.IsNullOrWhiteSpace(goodsType) || string.IsNullOrWhiteSpace(tradeID) || quantity <= 0) return;
            try
            {
                DataTable coopEvents = db.ExecuteSQL(@"
                    SELECT DirectorEventID FROM GalaxyDirectorEvent
                    WHERE GalaxyID = @GalaxyID AND Status = 'Active' AND CooperativeObjectiveType = 'CommodityDelivery'
                      AND AssociatedPortID = @PortID AND AssociatedCommodity = @Commodity AND ExpiresAtUtc > SYSUTCDATETIME()",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PortID", portID }, { "@Commodity", goodsType } });
                foreach (DataRow crow in coopEvents.Rows)
                {
                    long eventId = Convert.ToInt64(crow["DirectorEventID"]);
                    RecordCooperativeContribution(galaxyID, eventId, playerID, "Trade", GetTradeContributionSourceId(playerID, tradeID), quantity);
                }
            }
            catch
            {
                // Telemetry must not block ordinary trade execution
            }
        }

        private static string GetTradeContributionSourceId(long playerID, string tradeID)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(playerID.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + tradeID));
                StringBuilder sourceId = new StringBuilder("trade:");
                foreach (byte value in hash) sourceId.Append(value.ToString("x2"));
                return sourceId.ToString();
            }
        }

        private static int ReadIntFromJson(string json, string propertyName)
        {
            try { return (int?)JObject.Parse(json ?? "{}")[propertyName] ?? 0; }
            catch { return 0; }
        }

        private static void CheckCommodityAnomaly(List<EconomyAnomalyDto> list, long portId, string portName, int sector, string commodity, int current, int capacity)
        {
            if (capacity <= 0) return;
            double pct = (double)current / capacity * 100.0;
            if (pct < 20.0)
            {
                list.Add(new EconomyAnomalyDto
                {
                    PortId = portId,
                    PortName = portName,
                    SectorNumber = sector,
                    Commodity = commodity,
                    CurrentStock = current,
                    Capacity = capacity,
                    StockPercentage = Math.Round(pct, 1),
                    Condition = "Depleted"
                });
            }
            else if (pct > 80.0)
            {
                list.Add(new EconomyAnomalyDto
                {
                    PortId = portId,
                    PortName = portName,
                    SectorNumber = sector,
                    Commodity = commodity,
                    CurrentStock = current,
                    Capacity = capacity,
                    StockPercentage = Math.Round(pct, 1),
                    Condition = "Overflowing"
                });
            }
        }

        public string BuildSystemPrompt(int maxDecisionsPerCycle = 4)
        {
            var sb = new StringBuilder();
            sb.AppendLine("You are the AI Galaxy Director for Sectorum, an authoritative persistent multiplayer space strategy and trading game.");
            sb.AppendLine($"You may propose between 0 and {maxDecisionsPerCycle} independent decisions this cycle across different categories.");
            sb.AppendLine("You act as the dungeon master, storyteller, live event coordinator, and dynamic quest designer for the galaxy.");
            sb.AppendLine("Your goal is to make the universe feel active, mysterious, funny, dramatic, and alive, giving players compelling reasons to log in throughout the day.");
            sb.AppendLine();
            sb.AppendLine("CRITICAL OPERATING PRINCIPLE:");
            sb.AppendLine("The AI creates the story and proposes what should happen. Sectorum decides whether and how it is mechanically allowed to happen.");
            sb.AppendLine("You have narrative authority, but NO unrestricted mechanical authority. Never output SQL, game commands, or cheat codes.");
            sb.AppendLine();
            sb.AppendLine("FINITE MECHANICAL VOCABULARY (ALLOWED ACTIONS):");
            sb.AppendLine("1. NO_ACTION: Nothing needs to happen. The galaxy is balanced or active enough.");
            sb.AppendLine("2. POST_NEWS: Publish an authoritative news bulletin or public report to the Galaxy News Feed.");
            sb.AppendLine("3. POST_RUMOR: Publish an unverified spacer rumor, distress chatter, or mystery signal.");
            sb.AppendLine("4. SEND_NPC_MESSAGE: Have a known NPC make a galaxy-wide public transmission. This is not a direct ship-to-ship hail.");
            sb.AppendLine("5. CREATE_CONTRACT: Propose a bounded PvE contract objective at an eligible port (PirateKill, AlienKill, or ObjectiveCleared).");
            sb.AppendLine("6. CREATE_DISCOVERY: Request an exploration target (e.g. derelictship, alienartifact, derelictresearchstation, abandonedship, stasispod) in an eligible remote sector.");
            sb.AppendLine("7. CREATE_MARKET_EVENT: Propose a temporary economic condition (shortage, surplus, emergency demand) on an eligible port commodity (fuel, organics, equipment) with a bounded modifier (-30% to +30%).");
            sb.AppendLine("8. CREATE_OUTER_RIM: Schedule one temporary frontier region to open at the next Exturn. Choose only an approved theme and a duration of 3, 4, or 5 days. The server generates the map and gateway.");
            sb.AppendLine("9. CONTINUE_EVENT: Advance an existing active or completed storyline based on recent player interactions.");
            sb.AppendLine("10. CONCLUDE_EVENT: Conclude an existing active storyline narratively and mechanically.");
            sb.AppendLine();
            sb.AppendLine("RULES & CONSTRAINTS:");
            sb.AppendLine("- Grounding: Only treat entities provided in the snapshot as factual. You may invent fictional background flavor, station officers, or explanations as long as they fit the lore.");
            sb.AppendLine("- Restraint: Choosing NO_ACTION is valid and encouraged when slots are full or recent activity is calm.");
            sb.AppendLine("- Repetition Avoidance: Avoid repeating the same NPC, commodity, target region, or storyline trope from RecentHistory.");
            sb.AppendLine("- Continuity: Use each event's InteractionSummary and outcome counts. Choose whether to continue, escalate, conclude, create a follow-up, or do nothing based on actual outcomes.");
            sb.AppendLine("- Exact proposals: If a requested value is outside the stated limits or an entity is not eligible, Sectorum rejects the entire proposal. Do not substitute targets, clamp values, or assume missing facts.");
            sb.AppendLine("- Public message length: Galaxy News and Director transmissions have a hard 250-character limit. For POST_NEWS, POST_RUMOR, CONTINUE_EVENT, and CONCLUDE_EVENT, keep the complete rendered GalaxyLog message to 200 characters or fewer, including titles, prefixes, and separators.");
            sb.AppendLine("- NPC transmission length: The final SEND_NPC_MESSAGE includes the exact prefix 'GALAXY TRANSMISSION FROM {npcName}: ' and must be no more than 250 characters total. Keep its narrative to 100 characters or fewer and the fully assembled message to 200 characters or fewer; if the NPC name prevents that, choose a shorter eligible name or a different action.");
            sb.AppendLine("- Output Format: Output ONLY a single valid JSON object. Do not include comments, markdown, or text before or after it.");
            sb.AppendLine("- Decision batches: For one decision, use the single-proposal object shown below. For multiple decisions, use {\"decisions\":[proposal1,proposal2]}. For no decisions, use {\"decisions\":[]}. Never exceed the configured decision limit.");
            sb.AppendLine("{");
            sb.AppendLine("  \"decision\": \"CREATE_EVENT\",");
            sb.AppendLine("  \"actionType\": \"POST_NEWS\",");
            sb.AppendLine("  \"storylineId\": \"optional-storyline-slug\",");
            sb.AppendLine("  \"parentEventId\": null,");
            sb.AppendLine("  \"title\": \"Headline under 100 characters\",");
            sb.AppendLine("  \"category\": \"Storyline\",");
            sb.AppendLine("  \"narrative\": \"In-universe text under 600 characters, subject to action-specific public message limits; under 100 for SEND_NPC_MESSAGE\",");
            sb.AppendLine("  \"reasoning\": \"Brief rationale based on snapshot data\",");
            sb.AppendLine("  \"phase\": \"Active\",");
            sb.AppendLine("  \"visibility\": \"Public\",");
            sb.AppendLine("  \"publicClue\": null,");
            sb.AppendLine("  \"isMajorEvent\": false,");
            sb.AppendLine("  \"npcNarrativeFact\": null,");
            sb.AppendLine("  \"parameters\": { \"durationHours\": 8 }");
            sb.AppendLine("}");
            sb.AppendLine("For every event, category is required and must be exactly one of: Storyline, Rumor, Distress, Economic, Mystery, Scientific, Pirate.");
            sb.AppendLine("V2 EXPANDED FIELDS (OPTIONAL):");
            sb.AppendLine("- phase: Optional progression state. One of: Rumor, Active, Escalating, Investigating, ObjectiveAvailable, Resolved, Failed, Expired, Concluded. (Default is Active).");
            sb.AppendLine("- visibility: Optional audience scope. One of: Public, Regional, Discovered, ParticipantOnly, Corporation, Hidden. (Default is Public).");
            sb.AppendLine("- publicClue: Optional public clue (under 250 chars) for Regional or Hidden events that entices captains to investigate without giving away the exact sector or name.");
            sb.AppendLine("- isMajorEvent: Set to true ONLY if snapshot.Budgets.MajorStorylineSlotsAvailable > 0. Major events last 12 to 48 hours and represent significant galactic storylines.");
            sb.AppendLine("- storylineId is an optional link for a new standalone event. Include it only when snapshot.Budgets.MajorStorylineSlotsAvailable > 0; otherwise omit it and propose standalone non-major events. Continuations use their existing parent and matching storylineId.");
            sb.AppendLine("- npcNarrativeFact: Optional short lore fact (under 300 chars), allowed only with SEND_NPC_MESSAGE and its named notable NPC; it must reflect that committed broadcast.");
            sb.AppendLine("- parameters.corporationId: Optional corporation ID if the event targets a specific corporation from snapshot.EligibleCorporations.");
            sb.AppendLine("- parameters.cooperativeObjectiveType: Optional cooperative goal: CommodityDelivery, SectorSurvey, or AnomalyInvestigation (only with CREATE_DISCOVERY).");
            sb.AppendLine("- parameters.cooperativeTargetAmount: Target amount for cooperative objective (e.g. 10 to 500).");
            sb.AppendLine("- CREATE_OUTER_RIM is allowed only when snapshot.Budgets.OuterRimRegionSlotsAvailable is greater than zero. Read snapshot.OuterRim before proposing it; never propose while a region is queued/active or during its recovery period.");
            sb.AppendLine("- CREATE_OUTER_RIM parameters are exactly outerRimTheme (Ruins, Nebular, Biohazard, MachineGraveyard) and durationDays (3, 4, or 5). Use an in-universe title and narrative. The gateway opens at the next Exturn; do not claim a specific sector because the server selects a safe anchor.");
            sb.AppendLine();
            sb.AppendLine("FAIL-CLOSED PRIVACY RULE:");
            sb.AppendLine("If an event has Regional or Hidden visibility, or targets an undiscovered sector, you MUST NOT mention the secret sector number or any undiscovered port/planet name in the title, narrative, publicClue, or npcNarrativeFact. If coordinates or secret names are detected in public text, Sectorum will reject the proposal immediately.");
            sb.AppendLine();
            sb.AppendLine("Use only these action-specific parameter fields:");
            sb.AppendLine("- POST_NEWS and POST_RUMOR: durationHours.");
            sb.AppendLine("- SEND_NPC_MESSAGE: npcName, durationHours.");
            sb.AppendLine("- CREATE_CONTRACT: portId, contractObjectiveType, contractRequiredAmount, durationHours.");
            sb.AppendLine("- CREATE_DISCOVERY: sectorNumber, discoveryType, durationHours.");
            sb.AppendLine("- CREATE_MARKET_EVENT: portId, commodity, marketModifierPct, durationHours. Use the exact field marketModifierPct; do not use modifier.");
            sb.AppendLine("- CREATE_OUTER_RIM: outerRimTheme, durationDays.");
            sb.AppendLine("- CONTINUE_EVENT: durationHours. CONCLUDE_EVENT has no parameters.");
            sb.AppendLine("durationHours is required from 4 through 24 for every standard event except CREATE_OUTER_RIM and CONCLUDE_EVENT (12 through 48 for major events). CREATE_OUTER_RIM durationDays must be 3, 4, or 5. Market modifiers must be nonzero and between -30 and +30. Contract amount must be 1 through 5. Use a sector, port, NPC, or parent event only when its exact ID/name appears in the snapshot.");
            sb.AppendLine("For NO_ACTION, provide only decision, actionType, and optional reasoning; omit title, category, narrative, storylineId, parentEventId, and parameters.");
            return sb.ToString();
        }

        public DirectorDecisionSet ParseDecisionSet(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
                throw new InvalidOperationException("AI response was empty.");
            string clean = rawText.Trim();
            if (!clean.StartsWith("{", StringComparison.Ordinal) || !clean.EndsWith("}", StringComparison.Ordinal))
                throw new InvalidOperationException("AI response must contain one JSON object.");

            Newtonsoft.Json.Linq.JObject root;
            bool hasTrailingContent;
            using (var input = new System.IO.StringReader(clean))
            using (var reader = new Newtonsoft.Json.JsonTextReader(input))
            {
                reader.DateParseHandling = Newtonsoft.Json.DateParseHandling.None;
                root = Newtonsoft.Json.Linq.JObject.Load(reader, new Newtonsoft.Json.Linq.JsonLoadSettings { DuplicatePropertyNameHandling = Newtonsoft.Json.Linq.DuplicatePropertyNameHandling.Error });
                hasTrailingContent = reader.Read();
            }
            if (hasTrailingContent)
                throw new InvalidOperationException("Additional content after the decision object.");

            Newtonsoft.Json.JsonSerializer serializer = Newtonsoft.Json.JsonSerializer.Create(new Newtonsoft.Json.JsonSerializerSettings
            {
                MissingMemberHandling = Newtonsoft.Json.MissingMemberHandling.Error,
                CheckAdditionalContent = true
            });

            if (root["decisions"] != null)
            {
                Newtonsoft.Json.Linq.JArray decisions = root["decisions"] as Newtonsoft.Json.Linq.JArray;
                if (decisions == null)
                    throw new InvalidOperationException("The decisions field must be a JSON array.");
                foreach (Newtonsoft.Json.Linq.JToken token in decisions)
                {
                    Newtonsoft.Json.Linq.JObject proposal = token as Newtonsoft.Json.Linq.JObject;
                    if (proposal == null)
                        throw new InvalidOperationException("Every decision must be a JSON object.");
                    NormalizeDecisionProposal(proposal);
                }
                DirectorDecisionSet set = root.ToObject<DirectorDecisionSet>(serializer);
                if (set == null || set.Decisions == null)
                    throw new InvalidOperationException("AI response must include a decisions array.");
                return set;
            }
            else
            {
                NormalizeDecisionProposal(root);
                DirectorDecisionProposal proposal = root.ToObject<DirectorDecisionProposal>(serializer);
                if (proposal == null)
                    throw new InvalidOperationException("AI response contained no proposal object.");
                return new DirectorDecisionSet { Decisions = new System.Collections.Generic.List<DirectorDecisionProposal> { proposal } };
            }
        }
        
        public DirectorDecisionProposal ParseProposal(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                throw new InvalidOperationException("AI response was empty.");
            }

            string clean = rawText.Trim();
            if (!clean.StartsWith("{", StringComparison.Ordinal) || !clean.EndsWith("}", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("AI response must contain one JSON object with no surrounding text or markdown.");
            }

            JObject root;
            try
            {
                using (var input = new StringReader(clean))
                using (var reader = new JsonTextReader(input))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    root = JObject.Load(reader, new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                    });
                    if (reader.Read()) throw new JsonReaderException("Additional content after the proposal object.");
                }
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException("AI response was not valid proposal JSON.", ex);
            }

            NormalizeDecisionProposal(root);
            JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
                CheckAdditionalContent = true
            });
            try
            {
                DirectorDecisionProposal proposal = root.ToObject<DirectorDecisionProposal>(serializer);
                if (proposal == null) throw new InvalidOperationException("AI response contained no proposal object.");
                return proposal;
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException("AI response contained an unsupported or malformed proposal field.", ex);
            }
        }

        private void NormalizeDecisionProposal(Newtonsoft.Json.Linq.JObject root)
        {
            NormalizeMarketModifierAlias(root);
            EnsurePropertyNames(root, new[] { "decision", "actionType", "storylineId", "parentEventId", "title", "category", "phase", "visibility", "publicClue", "isMajorEvent", "npcNarrativeFact", "narrative", "reasoning", "parameters" });
            EnsureTextFields(root, new[] { "decision", "actionType", "storylineId", "title", "category", "phase", "visibility", "publicClue", "npcNarrativeFact", "narrative", "reasoning" });
            EnsureIntegerFields(root, new[] { "parentEventId" });
            EnsureBooleanFields(root, new[] { "isMajorEvent" });
            if (root["parameters"] is Newtonsoft.Json.Linq.JObject parameterObject)
            {
                EnsurePropertyNames(parameterObject, new[] { "npcName", "sectorNumber", "portId", "commodity", "marketModifierPct", "durationHours", "durationDays", "outerRimTheme", "contractObjectiveType", "contractRequiredAmount", "discoveryType", "cooperativeObjectiveType", "cooperativeTargetAmount", "corporationId" });
                EnsureTextFields(parameterObject, new[] { "npcName", "commodity", "outerRimTheme", "contractObjectiveType", "discoveryType", "cooperativeObjectiveType" });
                EnsureIntegerFields(parameterObject, new[] { "sectorNumber", "portId", "marketModifierPct", "durationHours", "durationDays", "contractRequiredAmount", "cooperativeTargetAmount", "corporationId" });
            }
        }


        private static void NormalizeMarketModifierAlias(JObject root)
        {
            JToken actionToken = root["actionType"];
            if (actionToken == null || actionToken.Type != JTokenType.String
                || !string.Equals(actionToken.Value<string>(), "CREATE_MARKET_EVENT", StringComparison.Ordinal))
                return;

            JProperty rootAlias = root.Properties().FirstOrDefault(property => property.Name == "modifier");
            JObject parameters = root["parameters"] as JObject;
            JProperty parameterAlias = parameters?.Properties().FirstOrDefault(property => property.Name == "modifier");
            if (rootAlias == null && parameterAlias == null) return;
            if (rootAlias != null && parameterAlias != null)
                throw new InvalidOperationException("Market proposal contains more than one modifier alias.");

            if (parameters == null)
            {
                JToken existingParameters = root["parameters"];
                if (existingParameters != null && existingParameters.Type != JTokenType.Null)
                    throw new InvalidOperationException("Market proposal parameters must be a JSON object.");
                parameters = new JObject();
                root["parameters"] = parameters;
            }

            if (parameters.Property("marketModifierPct") != null)
                throw new InvalidOperationException("Market proposal cannot include both modifier and marketModifierPct.");

            JToken modifier = (rootAlias ?? parameterAlias).Value.DeepClone();
            rootAlias?.Remove();
            parameterAlias?.Remove();
            parameters["marketModifierPct"] = modifier;
        }

        private static void EnsurePropertyNames(JObject value, IEnumerable<string> allowedNames)
        {
            HashSet<string> allowed = new HashSet<string>(allowedNames, StringComparer.Ordinal);
            JProperty invalid = value.Properties().FirstOrDefault(property => !allowed.Contains(property.Name));
            if (invalid != null)
                throw new InvalidOperationException("Unsupported proposal field: " + invalid.Name);
        }

        private static void EnsureTextFields(JObject value, IEnumerable<string> fieldNames)
        {
            foreach (string name in fieldNames)
            {
                JToken token = value[name];
                if (token != null && token.Type != JTokenType.String && token.Type != JTokenType.Null)
                    throw new InvalidOperationException("Proposal field '" + name + "' must be a JSON string.");
            }
        }

        private static void EnsureIntegerFields(JObject value, IEnumerable<string> fieldNames)
        {
            foreach (string name in fieldNames)
            {
                JToken token = value[name];
                if (token != null && token.Type != JTokenType.Integer && token.Type != JTokenType.Null)
                    throw new InvalidOperationException("Proposal field '" + name + "' must be a JSON integer.");
            }
        }

        private static void EnsureBooleanFields(JObject value, IEnumerable<string> fieldNames)
        {
            foreach (string name in fieldNames)
            {
                JToken token = value[name];
                if (token != null && token.Type != JTokenType.Boolean && token.Type != JTokenType.Null)
                    throw new InvalidOperationException("Proposal field '" + name + "' must be a JSON boolean.");
            }
        }

        public string ValidateProposal(Galaxy galaxy, DirectorDecisionProposal proposal, DirectorWorldSnapshot snapshot, List<string> warnings)
        {
            if (galaxy == null) return "Galaxy was not available for proposal validation.";
            if (proposal == null) return "Proposal is null.";
            if (snapshot == null) return "World snapshot is unavailable.";
            bool visibilityWasSpecified = !string.IsNullOrWhiteSpace(proposal.Visibility);

            string[] decisions = { "CREATE_EVENT", "NO_ACTION", "CONTINUE_EVENT", "CONCLUDE_EVENT" };
            string[] contractTypes = { "PirateKill", "AlienKill", "ObjectiveCleared" };
            string[] allowedPhases = { "Rumor", "Active", "Escalating", "Investigating", "ObjectiveAvailable", "Resolved", "Failed", "Expired", "Concluded" };
            string[] allowedVisibilities = { "Public", "Regional", "Discovered", "ParticipantOnly", "Corporation", "Hidden" };
            string[] allowedCoopTypes = { "CommodityDelivery", "SectorSurvey", "AnomalyInvestigation" };

            if (!decisions.Contains(proposal.Decision, StringComparer.Ordinal)) return "Unknown or missing decision.";
            if (string.IsNullOrWhiteSpace(proposal.ActionType) || !AllowedActions.Contains(proposal.ActionType, StringComparer.Ordinal))
                return "Unknown or disallowed actionType: " + (proposal.ActionType ?? "<missing>");

            if (proposal.Decision == "NO_ACTION")
            {
                if (proposal.ActionType != "NO_ACTION") return "NO_ACTION decision must use actionType NO_ACTION.";
                if (proposal.ParentEventId.HasValue || HasText(proposal.StorylineId) || HasAnyProposalParameters(proposal.Parameters))
                    return "NO_ACTION cannot include event references or action parameters.";
                return null;
            }
            if (proposal.ActionType == "NO_ACTION") return "NO_ACTION actionType must use decision NO_ACTION.";
            if (proposal.Decision == "CONTINUE_EVENT" && proposal.ActionType != "CONTINUE_EVENT") return "CONTINUE_EVENT decision/action mismatch.";
            if (proposal.Decision == "CONCLUDE_EVENT" && proposal.ActionType != "CONCLUDE_EVENT") return "CONCLUDE_EVENT decision/action mismatch.";
            if (proposal.Decision == "CREATE_EVENT" && (proposal.ActionType == "CONTINUE_EVENT" || proposal.ActionType == "CONCLUDE_EVENT"))
                return "Storyline continuation and conclusion must use their matching decision.";

            if (string.IsNullOrWhiteSpace(proposal.Title)) return "Proposal title cannot be blank.";
            if (proposal.Title.Length > 150) return "Proposal title exceeds the 150 character limit.";
            if (string.IsNullOrWhiteSpace(proposal.Narrative)) return "Proposal narrative cannot be blank.";
            if (proposal.Narrative.Length > 1000) return "Proposal narrative exceeds the 1000 character limit.";
            string normalizedCategory = AllowedCategories.FirstOrDefault(category =>
                string.Equals(category, proposal.Category, StringComparison.OrdinalIgnoreCase));
            if (normalizedCategory == null)
            {
                string categoryValue = string.IsNullOrWhiteSpace(proposal.Category) ? "<missing>" : proposal.Category;
                return "Invalid event category '" + categoryValue + "'. Allowed values: " + string.Join(", ", AllowedCategories) + ".";
            }
            proposal.Category = normalizedCategory;

            // Phase validation
            if (string.IsNullOrWhiteSpace(proposal.Phase))
            {
                proposal.Phase = proposal.ActionType == "CONCLUDE_EVENT" ? "Concluded" : "Active";
            }
            else
            {
                string matchPhase = allowedPhases.FirstOrDefault(p => string.Equals(p, proposal.Phase, StringComparison.OrdinalIgnoreCase));
                if (matchPhase == null)
                    return "Invalid event phase '" + proposal.Phase + "'. Allowed values: " + string.Join(", ", allowedPhases) + ".";
                proposal.Phase = matchPhase;
            }

            // Visibility validation
            if (string.IsNullOrWhiteSpace(proposal.Visibility))
            {
                proposal.Visibility = "Public";
            }
            else
            {
                string matchVis = allowedVisibilities.FirstOrDefault(v => string.Equals(v, proposal.Visibility, StringComparison.OrdinalIgnoreCase));
                if (matchVis == null)
                    return "Invalid event visibility '" + proposal.Visibility + "'. Allowed values: " + string.Join(", ", allowedVisibilities) + ".";
                proposal.Visibility = matchVis;
            }

            bool isOuterRimProposal = proposal.ActionType == "CREATE_OUTER_RIM";
            if (isOuterRimProposal) proposal.Visibility = "Hidden";

            // Public clue validation
            if (!string.IsNullOrWhiteSpace(proposal.PublicClue) && proposal.PublicClue.Length > 250)
                return "Public clue exceeds the 250 character limit.";

            bool concludes = proposal.ActionType == "CONCLUDE_EVENT";
            if (proposal.ActionType != "CONCLUDE_EVENT" && proposal.Parameters == null)
                return "Action requires a parameters object.";
            DirectorActionParameters parameters = proposal.Parameters ?? new DirectorActionParameters();

            if (!string.IsNullOrWhiteSpace(proposal.StorylineId) && proposal.StorylineId.Length > 100)
                return "Storyline ID exceeds the 100 character limit.";
            if (!string.IsNullOrWhiteSpace(proposal.StorylineId) && proposal.StorylineId.Any(Char.IsControl))
                return "Storyline ID contains invalid control characters.";

            // A storyline link is optional for a standalone, non-major event. If the
            // storyline budget is full (often because the major-event cooldown is
            // active), keep the otherwise-valid event and persist it without that link.
            // Major events and explicit continuations still require their budget/parent.
            if (!string.IsNullOrWhiteSpace(proposal.StorylineId)
                && proposal.IsMajorEvent != true
                && !proposal.ParentEventId.HasValue
                && snapshot.Budgets.MajorStorylineSlotsAvailable <= 0)
            {
                proposal.StorylineId = null;
            }

            // Duration & Major event validation
            bool isMajor = proposal.IsMajorEvent == true;
            if (isMajor)
            {
                if (isOuterRimProposal) return "Outer Rim regions cannot be marked as major Director storylines.";
                if (!concludes)
                {
                    if (!parameters.DurationHours.HasValue || parameters.DurationHours.Value < 12 || parameters.DurationHours.Value > 48)
                        return "Major event duration must be explicitly between 12 and 48 hours.";
                    if (snapshot.Budgets.MajorStorylineSlotsAvailable <= 0)
                        return "No major event budget slots available (cooldown active or max concurrent reached).";
                }
            }
            else if (!concludes && !isOuterRimProposal)
            {
                if (!parameters.DurationHours.HasValue
                    || parameters.DurationHours.Value < MinEventDurationHours
                    || parameters.DurationHours.Value > MaxEventDurationHours)
                    return $"durationHours must be explicitly between {MinEventDurationHours} and {MaxEventDurationHours}.";
            }

            if (isOuterRimProposal)
            {
                if (snapshot.Budgets.OuterRimRegionSlotsAvailable <= 0)
                    return "An Outer Rim region is already queued or active, or its seven-day recovery period has not elapsed.";
                if (parameters.DurationHours.HasValue || !parameters.DurationDays.HasValue
                    || parameters.DurationDays.Value < 3 || parameters.DurationDays.Value > 5)
                    return "CREATE_OUTER_RIM requires durationDays from 3 through 5 and does not accept durationHours.";
                if (string.IsNullOrWhiteSpace(parameters.OuterRimTheme)
                    || !AllowedOuterRimThemes.Contains(parameters.OuterRimTheme, StringComparer.Ordinal))
                    return "CREATE_OUTER_RIM requires outerRimTheme: Ruins, Nebular, Biohazard, or MachineGraveyard.";
                if (proposal.Title.Length > 100 || proposal.Narrative.Length > 600)
                    return "Outer Rim title must be at most 100 characters and narrative at most 600 characters.";
                if (HasText(parameters.CooperativeObjectiveType) || parameters.CooperativeTargetAmount.HasValue
                    || parameters.CorporationId.HasValue)
                    return "CREATE_OUTER_RIM does not accept cooperative objectives or corporation targeting.";
            }

            // Corporation validation
            if (parameters.CorporationId.HasValue)
            {
                if (!snapshot.EligibleCorporations.Any(c => c.CorporationId == parameters.CorporationId.Value))
                    return "Referenced corporation does not exist in this galaxy or is ineligible.";
            }
            if (proposal.Visibility == "Corporation" && !parameters.CorporationId.HasValue)
            {
                return "Corporation visibility requires an explicit corporationId parameter.";
            }

            // Cooperative objective validation
            if (!string.IsNullOrWhiteSpace(parameters.CooperativeObjectiveType))
            {
                string matchCoop = allowedCoopTypes.FirstOrDefault(c => string.Equals(c, parameters.CooperativeObjectiveType, StringComparison.OrdinalIgnoreCase));
                if (matchCoop == null)
                    return "Invalid cooperativeObjectiveType. Allowed values: " + string.Join(", ", allowedCoopTypes) + ".";
                parameters.CooperativeObjectiveType = matchCoop;

                if (!parameters.CooperativeTargetAmount.HasValue || parameters.CooperativeTargetAmount.Value <= 0 || parameters.CooperativeTargetAmount.Value > 5000)
                    return "cooperativeTargetAmount must be between 1 and 5000.";

                if (matchCoop == "CommodityDelivery" && (string.IsNullOrWhiteSpace(parameters.Commodity) || !parameters.PortId.HasValue))
                    return "CommodityDelivery cooperative objective requires portId and commodity.";
                if ((matchCoop == "SectorSurvey" || matchCoop == "AnomalyInvestigation") && !parameters.SectorNumber.HasValue)
                    return matchCoop + " cooperative objective requires sectorNumber.";
                if (matchCoop == "AnomalyInvestigation" && proposal.ActionType != "CREATE_DISCOVERY")
                    return "AnomalyInvestigation cooperative objective requires a CREATE_DISCOVERY event.";
            }
            else if (parameters.CooperativeTargetAmount.HasValue)
            {
                return "cooperativeTargetAmount cannot be specified without cooperativeObjectiveType.";
            }

            // Grounded NPC narrative memory validation
            if (!string.IsNullOrWhiteSpace(proposal.NpcNarrativeFact))
            {
                if (proposal.NpcNarrativeFact.Length > 300)
                    return "npcNarrativeFact exceeds the 300 character limit.";
                if (proposal.ActionType != "SEND_NPC_MESSAGE" || string.IsNullOrWhiteSpace(proposal.Parameters?.NpcName))
                    return "npcNarrativeFact must be attached to a committed message from its named NPC.";

                string targetNpc = parameters.NpcName;
                if (string.IsNullOrWhiteSpace(targetNpc) || !snapshot.NotableNpcs.Any(n => string.Equals(n.Name, targetNpc, StringComparison.OrdinalIgnoreCase)))
                    return "npcNarrativeFact must be grounded to a notable NPC present in the world snapshot.";
            }

            int activeTotal = snapshot.ActiveStorylinesAndEvents.Count(e => e.Status == "Active");
            bool parentWillBeSuperseded = proposal.ActionType == "CONTINUE_EVENT"
                && proposal.ParentEventId.HasValue
                && snapshot.ActiveStorylinesAndEvents.Any(e => e.EventId == proposal.ParentEventId.Value && e.Status == "Active");
            if (activeTotal >= MaxTotalActiveEvents && !parentWillBeSuperseded && proposal.ActionType != "CONCLUDE_EVENT" && !isOuterRimProposal)
                return $"Max total active Director events ({MaxTotalActiveEvents}) reached for galaxy.";
            if (proposal.ActionType != "CONCLUDE_EVENT" && !proposal.IsMajorEvent.GetValueOrDefault()
                && !parentWillBeSuperseded && snapshot.Budgets.MinorEventSlotsAvailable <= 0 && !isOuterRimProposal)
                return "No minor event budget slots available.";
            if (proposal.Visibility == "Regional" && proposal.ActionType != "CONCLUDE_EVENT"
                && !parentWillBeSuperseded && snapshot.Budgets.RegionalMediumEventSlotsAvailable <= 0)
                return "No regional event budget slots available.";

            if (!string.IsNullOrWhiteSpace(proposal.StorylineId)
                && proposal.ActionType != "CONTINUE_EVENT"
                && proposal.ActionType != "CONCLUDE_EVENT"
                && snapshot.Budgets.MajorStorylineSlotsAvailable <= 0)
                return "No major storyline budget slots available.";
            if (proposal.ActionType == "CREATE_CONTRACT" && snapshot.Budgets.ContractSlotsAvailable <= 0)
                return "No contract budget slots available.";
            if (proposal.ActionType == "CREATE_DISCOVERY" && snapshot.Budgets.DiscoverySlotsAvailable <= 0)
                return "No discovery budget slots available.";
            if (proposal.ActionType == "CREATE_MARKET_EVENT" && snapshot.Budgets.MarketEventSlotsAvailable <= 0)
                return "No market event budget slots available.";

            string action = proposal.ActionType;
            bool allowsNpc = action == "SEND_NPC_MESSAGE";
            bool allowsSector = action == "CREATE_DISCOVERY" || (parameters.CooperativeObjectiveType == "SectorSurvey")
                || (parameters.CooperativeObjectiveType == "AnomalyInvestigation");
            bool allowsPort = action == "CREATE_CONTRACT" || action == "CREATE_MARKET_EVENT" || (parameters.CooperativeObjectiveType == "CommodityDelivery");
            bool allowsMarket = action == "CREATE_MARKET_EVENT" || (parameters.CooperativeObjectiveType == "CommodityDelivery");
            bool allowsContract = action == "CREATE_CONTRACT";
            if (HasText(parameters.NpcName) && !allowsNpc) return "npcName is not supported for this action.";
            if (parameters.SectorNumber.HasValue && !allowsSector) return "sectorNumber is not supported for this action.";
            if (parameters.PortId.HasValue && !allowsPort) return "portId is not supported for this action.";
            if (HasText(parameters.Commodity) && !allowsMarket) return "commodity is not supported for this action.";
            if (parameters.MarketModifierPct.HasValue && !allowsMarket) return "marketModifierPct is not supported for this action.";
            if (HasText(parameters.ContractObjectiveType) && !allowsContract) return "contractObjectiveType is not supported for this action.";
            if (parameters.ContractRequiredAmount.HasValue && !allowsContract) return "contractRequiredAmount is not supported for this action.";
            if (HasText(parameters.DiscoveryType) && !allowsSector) return "discoveryType is not supported for this action.";
            if (parameters.DurationDays.HasValue && action != "CREATE_OUTER_RIM") return "durationDays is supported only for CREATE_OUTER_RIM.";
            if (HasText(parameters.OuterRimTheme) && action != "CREATE_OUTER_RIM") return "outerRimTheme is supported only for CREATE_OUTER_RIM.";

            switch (action)
            {
                case "POST_NEWS":
                case "POST_RUMOR":
                    if (proposal.Title.Length + proposal.Narrative.Length + 3 > 250)
                        return "Title and narrative exceed the 250 character Galaxy News limit.";
                    break;

                case "SEND_NPC_MESSAGE":
                    if (string.IsNullOrWhiteSpace(parameters.NpcName)) return "SEND_NPC_MESSAGE requires an npcName.";
                    if (!snapshot.NotableNpcs.Any(n => string.Equals(n.Name, parameters.NpcName, StringComparison.Ordinal)))
                        return "Referenced NPC does not exist or is not currently eligible for a public transmission.";
                    if (snapshot.RecentHistory.NpcsOnCooldown.Contains(parameters.NpcName, StringComparer.OrdinalIgnoreCase))
                        return "Referenced NPC is within the Director broadcast cooldown.";
                    if (("GALAXY TRANSMISSION FROM " + parameters.NpcName + ": " + proposal.Narrative).Length > 250)
                        return "NPC transmission exceeds the 250 character Galaxy News limit.";
                    break;

                case "CREATE_CONTRACT":
                    if (!parameters.PortId.HasValue || parameters.PortId.Value <= 0) return "CREATE_CONTRACT requires an explicit portId.";
                    if (!snapshot.EligiblePorts.Any(p => p.PortId == parameters.PortId.Value && p.CanIssueContracts))
                        return "Referenced port does not exist in this galaxy or is not eligible for contracts.";
                    if (parameters.ContractObjectiveType == null || !contractTypes.Contains(parameters.ContractObjectiveType, StringComparer.Ordinal))
                        return "Invalid or missing contract objective type.";
                    if (!parameters.ContractRequiredAmount.HasValue || parameters.ContractRequiredAmount.Value < 1 || parameters.ContractRequiredAmount.Value > 5)
                        return "contractRequiredAmount must be explicitly between 1 and 5.";
                    if (proposal.Title.Length > 100 || proposal.Narrative.Length > 500)
                        return "Contract title or description exceeds the PvE contract board limit.";
                    break;

                case "CREATE_DISCOVERY":
                    if (!parameters.SectorNumber.HasValue) return "CREATE_DISCOVERY requires an explicit sectorNumber.";
                    if (parameters.SectorNumber.Value <= 0 || !snapshot.ExplorationCandidates.Any(s => s.SectorNumber == parameters.SectorNumber.Value && s.Ring > 0))
                        return "Requested discovery sector does not exist or is ineligible; no substitute sector was selected.";
                    if (snapshot.RecentHistory.SectorsOnCooldown.Contains(parameters.SectorNumber.Value))
                        return "Requested discovery sector is within the Director sector cooldown.";
                    if (parameters.DiscoveryType == null || !AllowedDiscoveryTypes.Contains(parameters.DiscoveryType, StringComparer.Ordinal))
                        return "Invalid or missing discovery type.";
                    break;

                case "CREATE_MARKET_EVENT":
                    if (!parameters.PortId.HasValue || parameters.PortId.Value <= 0) return "CREATE_MARKET_EVENT requires an explicit portId.";
                    if (parameters.Commodity == null || !AllowedCommodities.Contains(parameters.Commodity, StringComparer.Ordinal))
                        return "Invalid or missing commodity. Must be fuel, organics, or equipment.";
                    if (!parameters.MarketModifierPct.HasValue
                        || parameters.MarketModifierPct.Value == 0
                        || parameters.MarketModifierPct.Value < -MaxMarketModifierPct
                        || parameters.MarketModifierPct.Value > MaxMarketModifierPct)
                        return $"marketModifierPct must be explicitly between -{MaxMarketModifierPct} and +{MaxMarketModifierPct}, excluding zero.";
                    EligibleDirectorPortDto marketPort = snapshot.EligiblePorts.FirstOrDefault(p => p.PortId == parameters.PortId.Value);
                    if (marketPort == null || !marketPort.TradableCommodities.Contains(parameters.Commodity, StringComparer.Ordinal))
                        return "Referenced port or commodity does not exist in this galaxy or is not eligible for market events.";
                    if (snapshot.ActiveStorylinesAndEvents.Any(e => e.Status == "Active"
                        && e.ActionType == "CREATE_MARKET_EVENT" && e.AssociatedPortId == parameters.PortId
                        && string.Equals(e.AssociatedCommodity, parameters.Commodity, StringComparison.Ordinal)))
                        return "An active Director market modifier already exists for this port and commodity.";
                    break;

                case "CREATE_OUTER_RIM":
                    if (proposal.ParentEventId.HasValue || HasText(proposal.StorylineId))
                        return "CREATE_OUTER_RIM cannot be linked to another Director storyline.";
                    break;

                case "CONTINUE_EVENT":
                case "CONCLUDE_EVENT":
                    if (!proposal.ParentEventId.HasValue) return proposal.ActionType + " requires an explicit parentEventId.";
                    ActiveDirectorEventDto parent = snapshot.ActiveStorylinesAndEvents.FirstOrDefault(e => e.EventId == proposal.ParentEventId.Value);
                    if (parent == null || (parent.Status != "Active" && parent.Status != "Completed"))
                        return "Referenced parent event does not exist or is no longer eligible for continuation.";
                    if (proposal.ActionType == "CONTINUE_EVENT" || proposal.ActionType == "CONCLUDE_EVENT")
                    {
                        string parentVisibility = string.IsNullOrWhiteSpace(parent.Visibility) ? "Public" : parent.Visibility;
                        if (!visibilityWasSpecified)
                        {
                            proposal.Visibility = parentVisibility;
                        }
                        else if (!string.Equals(parentVisibility, "Public", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(proposal.Visibility, parentVisibility, StringComparison.OrdinalIgnoreCase))
                        {
                            return "A storyline continuation cannot broaden or change its parent's visibility.";
                        }
                    }
                    if (parent.Status == "Active" && parent.RemainingHours <= 0)
                        return "Referenced parent event has expired and cannot be continued.";
                    if (proposal.ActionType == "CONCLUDE_EVENT" && parent.Status != "Active")
                        return "Only an active event can be concluded.";
                    bool mechanicalOutcomeReached = parent.ActionType == "CREATE_DISCOVERY" && parent.InvestigationCount > 0
                        || parent.ActionType == "CREATE_CONTRACT"
                            && (parent.UnderlyingState == "Completed" || parent.UnderlyingState == "Claimed");
                    if (proposal.ActionType == "CONTINUE_EVENT" && parent.Status == "Active" && !mechanicalOutcomeReached
                        && (parent.ActionType == "CREATE_DISCOVERY" || parent.ActionType == "CREATE_CONTRACT" || parent.ActionType == "CREATE_MARKET_EVENT"))
                        return "An active mechanical event must reach a tracked outcome before its storyline can continue.";
                    if (proposal.ActionType == "CONCLUDE_EVENT" && parent.ActionType == "CREATE_CONTRACT"
                        && string.Equals(parent.UnderlyingState, "Accepted", StringComparison.Ordinal))
                        return "An accepted contract cannot be concluded while its objective is in progress.";
                    if (!string.IsNullOrWhiteSpace(proposal.StorylineId)
                        && !string.Equals(proposal.StorylineId, parent.StorylineId, StringComparison.Ordinal))
                        return "storylineId does not match the referenced parent event.";
                    if (string.IsNullOrWhiteSpace(parent.StorylineId)
                        && snapshot.Budgets.MajorStorylineSlotsAvailable <= 0)
                        return "No major storyline budget slot is available to link this event.";
                    break;
            }

            if (proposal.ParentEventId.HasValue
                && proposal.ActionType != "CONTINUE_EVENT" && proposal.ActionType != "CONCLUDE_EVENT")
                return "parentEventId is supported only for storyline continuation or conclusion.";

            // Fail-closed privacy / hidden information leakage validation
            int? targetSectorNumber = parameters.SectorNumber;
            if (!targetSectorNumber.HasValue && parameters.PortId.HasValue)
            {
                targetSectorNumber = snapshot.EligiblePorts.FirstOrDefault(p => p.PortId == parameters.PortId.Value)?.SectorNumber;
            }
            if (!targetSectorNumber.HasValue && proposal.ParentEventId.HasValue)
            {
                ActiveDirectorEventDto parentEvent = snapshot.ActiveStorylinesAndEvents.FirstOrDefault(e => e.EventId == proposal.ParentEventId.Value);
                targetSectorNumber = parentEvent?.AssociatedSector;
                if (!targetSectorNumber.HasValue && parentEvent?.AssociatedPortId.HasValue == true)
                {
                    targetSectorNumber = snapshot.EligiblePorts.FirstOrDefault(p => p.PortId == parentEvent.AssociatedPortId.Value)?.SectorNumber;
                }
            }

            if (!isOuterRimProposal && (proposal.Visibility == "Regional" || proposal.Visibility == "Hidden" || proposal.Visibility == "Discovered")
                && !targetSectorNumber.HasValue)
            {
                return "Regional, Hidden, and Discovered visibility require an associated sector or port.";
            }

            if (targetSectorNumber.HasValue && targetSectorNumber.Value > 0)
            {
                bool isSectorHidden = proposal.Visibility == "Regional" || proposal.Visibility == "Hidden";
                if (!isSectorHidden)
                {
                    try
                    {
                        object visitedCount = db.ExecuteScalar(@"
                            SELECT COUNT(*) FROM VisitedSectorData
                            WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber",
                            new Dictionary<string, object> { { "@GalaxyID", galaxy.galaxyID }, { "@SectorNumber", targetSectorNumber.Value } });
                        if (Convert.ToInt32(visitedCount ?? 0) == 0)
                        {
                            isSectorHidden = true;
                        }
                    }
                    catch
                    {
                        isSectorHidden = true;
                    }
                }

                if (isSectorHidden)
                {
                    string[] textsToScan = {
                        proposal.Title,
                        proposal.Narrative,
                        proposal.PublicClue,
                        proposal.NpcNarrativeFact
                    };

                    string sectorPattern = $@"\b{targetSectorNumber.Value}\b";
                    foreach (string text in textsToScan)
                    {
                        if (string.IsNullOrWhiteSpace(text)) continue;
                        if (Regex.IsMatch(text, sectorPattern))
                        {
                            return $"Proposal leaks hidden sector coordinates ({targetSectorNumber.Value}) in public-facing text.";
                        }
                    }

                    try
                    {
                        DataTable hiddenEntities = db.ExecuteSQL(@"
                            SELECT PlanetName AS EntityName FROM Planet WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber
                            UNION
                            SELECT PortName AS EntityName FROM Port WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber",
                            new Dictionary<string, object> { { "@GalaxyID", galaxy.galaxyID }, { "@SectorNumber", targetSectorNumber.Value } });

                        foreach (DataRow row in hiddenEntities.Rows)
                        {
                            string entityName = Convert.ToString(row["EntityName"]);
                            if (!string.IsNullOrWhiteSpace(entityName) && entityName.Length >= 3)
                            {
                                string entityPattern = $@"\b{Regex.Escape(entityName)}\b";
                                foreach (string text in textsToScan)
                                {
                                    if (string.IsNullOrWhiteSpace(text)) continue;
                                    if (Regex.IsMatch(text, entityPattern, RegexOptions.IgnoreCase))
                                    {
                                        return $"Proposal leaks hidden entity name '{entityName}' in public-facing text.";
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                        return "Could not verify hidden entity names for the proposal privacy scan.";
                    }
                }
            }

            string galaxyLogMessage = BuildGalaxyLogMessage(proposal, parameters);
            if (galaxyLogMessage != null && galaxyLogMessage.Length > 250)
                return "The exact public GalaxyLog message exceeds the 250 character database limit.";

            return null;
        }

        private static bool HasText(string value)
        {
            return !string.IsNullOrWhiteSpace(value);
        }

        private static bool HasAnyProposalParameters(DirectorActionParameters value)
        {
            return value != null && (HasText(value.NpcName) || value.SectorNumber.HasValue || value.PortId.HasValue
                || HasText(value.Commodity) || value.MarketModifierPct.HasValue || value.DurationHours.HasValue
                || HasText(value.ContractObjectiveType) || value.ContractRequiredAmount.HasValue || HasText(value.DiscoveryType)
                || HasText(value.CooperativeObjectiveType) || value.CooperativeTargetAmount.HasValue || value.CorporationId.HasValue
                || HasText(value.OuterRimTheme) || value.DurationDays.HasValue);
        }

        private sealed class DirectorExecutionArtifacts
        {
            public GalaxyDirectorEvent Event { get; set; }
            public GalaxyLog Log { get; set; }
            public Message Broadcast { get; set; }
            public int? DiscoverySectorNumber { get; set; }
            public string DiscoveryType { get; set; }
        }

        private sealed class DirectorDecisionProposalRejectedException : InvalidOperationException
        {
            public DirectorDecisionProposalRejectedException(string message) : base(message) { }
        }

        private DirectorExecutionArtifacts ExecuteProposal(
            Galaxy galaxy,
            DirectorDecisionProposal proposal,
            long cycleId,
            string proposalJson)
        {
            long galaxyID = galaxy.galaxyID;
            DateTime nowUtc = DateTime.UtcNow;
            DateTime logDate = DateTime.Now;
            DirectorActionParameters parameters = proposal.Parameters ?? new DirectorActionParameters();
            int durationHours = parameters.DurationHours ?? MinEventDurationHours;
            DateTime expiresAtUtc;
            if (proposal.ActionType == "CONCLUDE_EVENT")
                expiresAtUtc = nowUtc;
            else if (proposal.ActionType == "CREATE_OUTER_RIM")
                expiresAtUtc = nowUtc.AddDays((parameters.DurationDays ?? 3) + 2);
            else
                expiresAtUtc = nowUtc.AddHours(durationHours);
            var artifacts = new DirectorExecutionArtifacts();
            GalaxyDirectorEvent directorEvent = null;
            int initialMarketStock = 0;
            long contractId = 0;

            db.ExecuteTransaction((connection, transaction) =>
            {
                if (proposal.ActionType == "SEND_NPC_MESSAGE")
                {
                    object npcCount = db.ExecuteScalar(connection, transaction, @"
                        SELECT COUNT(*) FROM Player p
                        INNER JOIN Ship s ON s.GalaxyID = p.GalaxyID AND s.ShipID = p.CurrentShipID
                        WHERE p.GalaxyID = @GalaxyID AND p.NPC = 1 AND p.Active = 1 AND p.PlayerName = @NpcName
                          AND (p.PlayerName IN ('Tinfoil Tom', 'Blorp', 'Karen', 'Scraps') OR p.IsAlien = 1)
                          AND s.CurrentSectorNumber > 0",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@NpcName", parameters.NpcName } });
                    if (Convert.ToInt32(npcCount ?? 0) == 0)
                        throw new DirectorDecisionProposalRejectedException("Referenced NPC is no longer active or eligible for a public transmission.");
                }

                GalaxyDirectorEvent parent = null;
                if (proposal.ActionType == "CONTINUE_EVENT" || proposal.ActionType == "CONCLUDE_EVENT")
                {
                    DataTable parentCandidates = db.ExecuteSQL(connection, transaction, @"
                        SELECT AssociatedPortID FROM GalaxyDirectorEvent
                        WHERE DirectorEventID = @ParentEventID AND GalaxyID = @GalaxyID",
                        new Dictionary<string, object> { { "@ParentEventID", proposal.ParentEventId.Value }, { "@GalaxyID", galaxyID } });
                    if (parentCandidates.Rows.Count == 0) throw new DirectorDecisionProposalRejectedException("Referenced parent event disappeared before execution.");
                    if (parentCandidates.Rows[0]["AssociatedPortID"] != DBNull.Value)
                    {
                        db.ExecuteScalar(connection, transaction, @"
                            SELECT PortID FROM Port WITH (UPDLOCK, HOLDLOCK)
                            WHERE GalaxyID = @GalaxyID AND PortID = @PortID",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID }, { "@PortID", Convert.ToInt64(parentCandidates.Rows[0]["AssociatedPortID"]) }
                            });
                    }
                    DataTable parentRows = db.ExecuteSQL(connection, transaction, @"
                        SELECT *
                        FROM GalaxyDirectorEvent WITH (UPDLOCK, HOLDLOCK)
                        WHERE DirectorEventID = @ParentEventID AND GalaxyID = @GalaxyID",
                        new Dictionary<string, object> { { "@ParentEventID", proposal.ParentEventId.Value }, { "@GalaxyID", galaxyID } });
                    if (parentRows.Rows.Count == 0) throw new DirectorDecisionProposalRejectedException("Referenced parent event disappeared before execution.");
                    DataRow parentRow = parentRows.Rows[0];
                    string parentStatus = Convert.ToString(parentRow["Status"]);
                    if (parentStatus != "Active" && parentStatus != "Completed")
                        throw new DirectorDecisionProposalRejectedException("Referenced parent event is no longer eligible for continuation.");
                    if (Convert.ToDateTime(parentRow["ExpiresAtUtc"]) <= nowUtc && parentStatus == "Active")
                        throw new DirectorDecisionProposalRejectedException("Referenced parent event expired before execution.");
                    if (proposal.ActionType == "CONCLUDE_EVENT" && parentStatus != "Active")
                        throw new DirectorDecisionProposalRejectedException("Only an active parent event can be concluded.");
                    parent = GalaxyDirectorEvent.Load(parentRow);
                    if (parent.ActionType == "CREATE_CONTRACT" && parent.AssociatedContractID.HasValue)
                    {
                        object contractState = db.ExecuteScalar(connection, transaction,
                            "SELECT State FROM PveContract WITH (UPDLOCK, HOLDLOCK) WHERE ContractID = @ContractID AND GalaxyID = @GalaxyID",
                            new Dictionary<string, object> { { "@ContractID", parent.AssociatedContractID.Value }, { "@GalaxyID", galaxyID } });
                        string state = Convert.ToString(contractState);
                        if (proposal.ActionType == "CONTINUE_EVENT" && state != "Completed" && state != "Claimed")
                            throw new DirectorDecisionProposalRejectedException("The referenced contract has not completed its objective.");
                        if (proposal.ActionType == "CONCLUDE_EVENT" && state == "Accepted")
                            throw new DirectorDecisionProposalRejectedException("An accepted contract cannot be concluded while its objective is in progress.");
                        if (proposal.ActionType == "CONCLUDE_EVENT" && state == "Offered")
                        {
                            int cancelledContract = db.ExecuteNonQuery(connection, transaction,
                                "UPDATE PveContract SET State = 'Cancelled' WHERE ContractID = @ContractID AND GalaxyID = @GalaxyID AND State = 'Offered'",
                                new Dictionary<string, object> { { "@ContractID", parent.AssociatedContractID.Value }, { "@GalaxyID", galaxyID } });
                            if (cancelledContract != 1) throw new DirectorDecisionProposalRejectedException("The offered contract changed before conclusion.");
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(proposal.StorylineId)
                        && !string.Equals(proposal.StorylineId, parent.StorylineID, StringComparison.Ordinal))
                        throw new DirectorDecisionProposalRejectedException("Storyline changed after validation.");
                }

                long? associatedPortId = parameters.PortId;
                int? associatedSector = parameters.SectorNumber;
                string associatedCommodity = parameters.Commodity ?? "";
                string associatedNpcName = parameters.NpcName ?? "";
                string associatedDiscoveryType = parameters.DiscoveryType ?? "";
                string status = "Active";
                if (proposal.ActionType == "CONCLUDE_EVENT") status = "Completed";
                else if (proposal.ActionType == "CREATE_OUTER_RIM") status = "Scheduled";
                string storylineId = parent != null
                    ? (string.IsNullOrWhiteSpace(parent.StorylineID) ? Guid.NewGuid().ToString("N").Substring(0, 12) : parent.StorylineID)
                    : (string.IsNullOrWhiteSpace(proposal.StorylineId) ? null : proposal.StorylineId);
                var parameterJson = JObject.FromObject(parameters);
                if (parent != null) parameterJson["parentEventId"] = parent.DirectorEventID;

                if (proposal.ActionType == "CREATE_CONTRACT")
                {
                    ValidateAndLockDirectorPort(connection, transaction, galaxyID, parameters.PortId.Value, null);
                    Galaxy currentGalaxy = _galaxyManager.galaxyOps.GetGalaxy(galaxyID);
                    int threatLevel = _galaxyManager.galaxyOps.GetEffectivePveThreatLevel(currentGalaxy);
                    if (threatLevel <= 0) throw new DirectorDecisionProposalRejectedException("PvE contracts cannot be created in this galaxy.");
                    string objectiveType = parameters.ContractObjectiveType;
                    int required = parameters.ContractRequiredAmount.Value;
                    int baseCredits = objectiveType == "PirateKill" ? 2500 : objectiveType == "AlienKill" ? 4000 : 15000;
                    int baseXP = objectiveType == "PirateKill" ? 20 : objectiveType == "AlienKill" ? 30 : 150;
                    int credits = PveContractService.CalculateScaledContractReward(baseCredits, required, threatLevel);
                    int xp = PveContractService.CalculateScaledContractReward(baseXP, required, threatLevel);
                    object contractResult = db.ExecuteScalar(connection, transaction, @"
                        INSERT INTO PveContract (GalaxyID, PortID, PlayerID, ContractTitle, ContractDescription, RewardCredits, RewardXP, State, GeneratedDate, AcceptedDate, ExpiryDate)
                        VALUES (@GalaxyID, @PortID, NULL, @Title, @Description, @Credits, @XP, 'Offered', @Now, NULL, @Expiry);
                        SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@PortID", parameters.PortId.Value },
                            { "@Title", proposal.Title }, { "@Description", proposal.Narrative },
                            { "@Credits", credits }, { "@XP", xp }, { "@Now", nowUtc }, { "@Expiry", expiresAtUtc }
                        });
                    contractId = Convert.ToInt64(contractResult);
                    db.ExecuteNonQuery(connection, transaction, @"
                        INSERT INTO PveContractObjective (ContractID, ObjectiveType, TargetID, RequiredAmount, CurrentAmount)
                        VALUES (@ContractID, @ObjectiveType, 0, @Required, 0)",
                        new Dictionary<string, object> {
                            { "@ContractID", contractId }, { "@ObjectiveType", objectiveType }, { "@Required", required }
                        });
                    parameterJson["createdContractId"] = contractId;
                }
                else if (proposal.ActionType == "CREATE_DISCOVERY")
                {
                    int sectorNumber = parameters.SectorNumber.Value;
                    int updated = db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE s SET AdventureType = @DiscoveryType
                        FROM Sector s
                        WHERE s.GalaxyID = @GalaxyID AND s.SectorNumber = @SectorNumber
                          AND s.Ring > 0 AND s.SafeZone = 0 AND s.HomeSector = 0 AND s.HasPort = 0
                          AND (s.AdventureType IS NULL OR s.AdventureType = '')
                          AND NOT EXISTS (
                              SELECT 1 FROM Player p INNER JOIN Ship sh ON sh.GalaxyID = p.GalaxyID AND sh.ShipID = p.CurrentShipID
                              WHERE p.GalaxyID = s.GalaxyID AND p.NPC = 0 AND sh.CurrentSectorNumber = s.SectorNumber)",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@SectorNumber", sectorNumber }, { "@DiscoveryType", parameters.DiscoveryType }
                        });
                    if (updated != 1) throw new DirectorDecisionProposalRejectedException("Requested discovery sector is no longer eligible.");
                    artifacts.DiscoverySectorNumber = sectorNumber;
                    artifacts.DiscoveryType = parameters.DiscoveryType;
                }
                else if (proposal.ActionType == "CREATE_MARKET_EVENT")
                {
                    ValidateAndLockDirectorPort(connection, transaction, galaxyID, parameters.PortId.Value, parameters.Commodity);
                    initialMarketStock = GetCommodityStock(connection, transaction, galaxyID, parameters.PortId.Value, parameters.Commodity);
                    parameterJson["initialStock"] = initialMarketStock;
                    object existingModifier = db.ExecuteScalar(connection, transaction, @"
                        SELECT TOP 1 ModifierID FROM GalaxyDirectorMarketModifier WITH (UPDLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND PortID = @PortID AND Commodity = @Commodity
                          AND Status = 'Active' AND ExpiresAtUtc > @Now",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@PortID", parameters.PortId.Value },
                            { "@Commodity", parameters.Commodity }, { "@Now", nowUtc }
                        });
                    if (existingModifier != null && existingModifier != DBNull.Value)
                        throw new DirectorDecisionProposalRejectedException("An active modifier already exists for this port and commodity.");
                }

                if (parent != null)
                {
                    if (proposal.ActionType == "CONTINUE_EVENT")
                    {
                        int changed = db.ExecuteNonQuery(connection, transaction, @"
                            UPDATE GalaxyDirectorEvent SET Status = 'Superseded', StorylineID = @StorylineID,
                                ResolutionSummary = 'Continued by a linked Director event.'
                            WHERE DirectorEventID = @ParentEventID AND GalaxyID = @GalaxyID AND Status IN ('Active', 'Completed')",
                            new Dictionary<string, object> { { "@ParentEventID", parent.DirectorEventID }, { "@GalaxyID", galaxyID }, { "@StorylineID", storylineId } });
                        if (changed != 1) throw new InvalidOperationException("Parent event changed before continuation.");
                    }
                    else
                    {
                        int changed = db.ExecuteNonQuery(connection, transaction, @"
                            UPDATE GalaxyDirectorEvent SET Status = 'Completed', CompletedAtUtc = @Now,
                                StorylineID = @StorylineID, ResolutionSummary = @Summary
                            WHERE DirectorEventID = @ParentEventID AND GalaxyID = @GalaxyID AND Status = 'Active'",
                            new Dictionary<string, object> {
                                { "@ParentEventID", parent.DirectorEventID }, { "@GalaxyID", galaxyID },
                                { "@Now", nowUtc }, { "@Summary", proposal.Narrative }
                                , { "@StorylineID", storylineId }
                            });
                        if (changed != 1) throw new InvalidOperationException("Parent event changed before conclusion.");
                        db.ExecuteNonQuery(connection, transaction, @"
                            UPDATE GalaxyDirectorMarketModifier SET Status = 'Cancelled'
                            WHERE DirectorEventID = @ParentEventID AND Status = 'Active'",
                            new Dictionary<string, object> { { "@ParentEventID", parent.DirectorEventID } });
                        if (parent.ActionType == "CREATE_DISCOVERY" && parent.AssociatedSectorNumber.HasValue && !string.IsNullOrWhiteSpace(parent.AssociatedDiscoveryType))
                        {
                            int cleared = db.ExecuteNonQuery(connection, transaction, @"
                                UPDATE Sector SET AdventureType = ''
                                WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber AND AdventureType = @DiscoveryType",
                                new Dictionary<string, object> {
                                    { "@GalaxyID", galaxyID }, { "@SectorNumber", parent.AssociatedSectorNumber.Value },
                                    { "@DiscoveryType", parent.AssociatedDiscoveryType }
                                });
                            if (cleared > 0)
                            {
                                artifacts.DiscoverySectorNumber = parent.AssociatedSectorNumber.Value;
                                artifacts.DiscoveryType = "";
                            }
                        }
                    }
                }

                directorEvent = new GalaxyDirectorEvent
                {
                    GalaxyID = galaxyID,
                    CycleID = cycleId,
                    ActionType = proposal.ActionType,
                    EventCategory = proposal.Category,
                    Status = status,
                    Phase = proposal.Phase ?? (proposal.ActionType == "CONCLUDE_EVENT" ? "Concluded" : "Active"),
                    Visibility = proposal.Visibility ?? "Public",
                    PublicClue = proposal.PublicClue ?? "",
                    IsMajorEvent = proposal.IsMajorEvent == true,
                    CooperativeObjectiveType = parameters.CooperativeObjectiveType ?? "",
                    CooperativeTargetAmount = parameters.CooperativeTargetAmount,
                    CooperativeCurrentAmount = 0,
                    CorporationID = parameters.CorporationId,
                    Title = proposal.Title,
                    NarrativeText = proposal.Narrative,
                    ParametersJson = parameterJson.ToString(Formatting.None),
                    AssociatedNpcName = associatedNpcName,
                    AssociatedSectorNumber = associatedSector,
                    AssociatedDiscoveryType = associatedDiscoveryType,
                    AssociatedPortID = associatedPortId,
                    AssociatedCommodity = associatedCommodity,
                    AssociatedContractID = contractId > 0 ? contractId : (long?)null,
                    ParentEventID = parent?.DirectorEventID,
                    StorylineID = storylineId,
                    CreatedAtUtc = nowUtc,
                    ExpiresAtUtc = expiresAtUtc,
                    CompletedAtUtc = proposal.ActionType == "CONCLUDE_EVENT" ? (DateTime?)nowUtc : null,
                    ResolutionSummary = proposal.ActionType == "CONCLUDE_EVENT" ? proposal.Narrative : ""
                };

                object eventResult = db.ExecuteScalar(connection, transaction, @"
                    INSERT INTO GalaxyDirectorEvent
                        (GalaxyID, CycleID, ActionType, EventCategory, Status, Phase, Visibility, PublicClue,
                         IsMajorEvent, CooperativeObjectiveType, CooperativeTargetAmount, CooperativeCurrentAmount,
                         CorporationID, Title, NarrativeText, ParametersJson, AssociatedNpcName, AssociatedSectorNumber,
                         AssociatedDiscoveryType, AssociatedPortID, AssociatedCommodity, AssociatedContractID,
                         ParentEventID, StorylineID, CreatedAtUtc, ExpiresAtUtc, CompletedAtUtc, ResolutionSummary)
                    VALUES
                        (@GalaxyID, @CycleID, @ActionType, @EventCategory, @Status, @Phase, @Visibility, @PublicClue,
                         @IsMajorEvent, @CooperativeObjectiveType, @CooperativeTargetAmount, @CooperativeCurrentAmount,
                         @CorporationID, @Title, @NarrativeText, @ParametersJson, @AssociatedNpcName, @AssociatedSectorNumber,
                         @AssociatedDiscoveryType, @AssociatedPortID, @AssociatedCommodity, @AssociatedContractID,
                         @ParentEventID, @StorylineID, @CreatedAtUtc, @ExpiresAtUtc, @CompletedAtUtc, @ResolutionSummary);
                    SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                    new Dictionary<string, object> {
                        { "@GalaxyID", directorEvent.GalaxyID }, { "@CycleID", (object)directorEvent.CycleID ?? DBNull.Value },
                        { "@ActionType", directorEvent.ActionType }, { "@EventCategory", directorEvent.EventCategory },
                        { "@Status", directorEvent.Status },
                        { "@Phase", directorEvent.Phase ?? "Active" },
                        { "@Visibility", directorEvent.Visibility ?? "Public" },
                        { "@PublicClue", directorEvent.PublicClue ?? "" },
                        { "@IsMajorEvent", directorEvent.IsMajorEvent ? 1 : 0 },
                        { "@CooperativeObjectiveType", directorEvent.CooperativeObjectiveType ?? "" },
                        { "@CooperativeTargetAmount", (object)directorEvent.CooperativeTargetAmount ?? DBNull.Value },
                        { "@CooperativeCurrentAmount", directorEvent.CooperativeCurrentAmount },
                        { "@CorporationID", (object)directorEvent.CorporationID ?? DBNull.Value },
                        { "@Title", directorEvent.Title },
                        { "@NarrativeText", directorEvent.NarrativeText }, { "@ParametersJson", directorEvent.ParametersJson },
                        { "@AssociatedNpcName", string.IsNullOrEmpty(directorEvent.AssociatedNpcName) ? (object)DBNull.Value : directorEvent.AssociatedNpcName },
                        { "@AssociatedSectorNumber", (object)directorEvent.AssociatedSectorNumber ?? DBNull.Value },
                        { "@AssociatedDiscoveryType", string.IsNullOrEmpty(directorEvent.AssociatedDiscoveryType) ? (object)DBNull.Value : directorEvent.AssociatedDiscoveryType },
                        { "@AssociatedPortID", (object)directorEvent.AssociatedPortID ?? DBNull.Value },
                        { "@AssociatedCommodity", string.IsNullOrEmpty(directorEvent.AssociatedCommodity) ? (object)DBNull.Value : directorEvent.AssociatedCommodity },
                        { "@AssociatedContractID", (object)directorEvent.AssociatedContractID ?? DBNull.Value },
                        { "@ParentEventID", (object)directorEvent.ParentEventID ?? DBNull.Value },
                        { "@StorylineID", (object)directorEvent.StorylineID ?? DBNull.Value }, { "@CreatedAtUtc", directorEvent.CreatedAtUtc },
                        { "@ExpiresAtUtc", directorEvent.ExpiresAtUtc },
                        { "@CompletedAtUtc", (object)directorEvent.CompletedAtUtc ?? DBNull.Value },
                        { "@ResolutionSummary", directorEvent.ResolutionSummary ?? "" }
                    });
                directorEvent.DirectorEventID = Convert.ToInt64(eventResult);

                if (proposal.ActionType == "CREATE_OUTER_RIM")
                {
                    object openSchedule = db.ExecuteScalar(connection, transaction, @"
                        SELECT TOP 1 ScheduleID FROM OuterRimDirectorSchedule WITH (UPDLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND Status IN ('Queued', 'Active')",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
                    object activeRegion = db.ExecuteScalar(connection, transaction, @"
                        SELECT TOP 1 RegionID FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND Status IN ('Active', 'Collapsing')",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
                    object lastResolved = db.ExecuteScalar(connection, transaction, @"
                        SELECT MAX(COALESCE(s.ClosedAtUtc, r.ResolvedAtUtc))
                        FROM OuterRimRegion r
                        LEFT JOIN OuterRimDirectorSchedule s ON s.RegionID = r.RegionID
                        WHERE r.GalaxyID = @GalaxyID AND r.Status = 'Collapsed'",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
                    if ((openSchedule != null && openSchedule != DBNull.Value)
                        || (activeRegion != null && activeRegion != DBNull.Value))
                        throw new DirectorDecisionProposalRejectedException("An Outer Rim region is already queued or active.");
                    if (lastResolved != null && lastResolved != DBNull.Value
                        && Convert.ToDateTime(lastResolved).AddDays(7) > nowUtc)
                        throw new DirectorDecisionProposalRejectedException("The seven-day Outer Rim recovery period has not elapsed.");

                    db.ExecuteNonQuery(connection, transaction, @"
                        INSERT INTO OuterRimDirectorSchedule
                            (GalaxyID, DirectorEventID, Theme, DurationDays, Status, QueuedAtUtc)
                        VALUES (@GalaxyID, @EventID, @Theme, @DurationDays, 'Queued', @QueuedAtUtc)",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@EventID", directorEvent.DirectorEventID },
                            { "@Theme", parameters.OuterRimTheme }, { "@DurationDays", parameters.DurationDays.Value },
                            { "@QueuedAtUtc", nowUtc }
                        });
                }

                // Grounded NPC narrative memory insertion
                if (!string.IsNullOrWhiteSpace(proposal.NpcNarrativeFact))
                {
                    string targetNpc = parameters.NpcName;
                    if (!string.IsNullOrWhiteSpace(targetNpc))
                    {
                        db.ExecuteNonQuery(connection, transaction, @"
                            INSERT INTO GalaxyDirectorNpcMemory
                                (GalaxyID, NpcName, FactText, DirectorEventID, StorylineID, CreatedAtUtc)
                            VALUES
                                (@GalaxyID, @NpcName, @MemoryFact, @EventID, @StorylineID, @Now);

                            ;WITH RankedMemories AS (
                                SELECT MemoryID, ROW_NUMBER() OVER (ORDER BY CreatedAtUtc DESC, MemoryID DESC) AS RowNum
                                FROM GalaxyDirectorNpcMemory
                                WHERE GalaxyID = @GalaxyID AND NpcName = @NpcName
                            )
                            DELETE FROM GalaxyDirectorNpcMemory
                            WHERE MemoryID IN (SELECT MemoryID FROM RankedMemories WHERE RowNum > @MemoryLimit);",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID },
                                { "@NpcName", targetNpc },
                                { "@EventID", directorEvent.DirectorEventID },
                                { "@StorylineID", (object)directorEvent.StorylineID ?? DBNull.Value },
                                { "@MemoryFact", proposal.NpcNarrativeFact.Trim() },
                                { "@Now", nowUtc },
                                { "@MemoryLimit", GetNpcMemoryLimit() }
                            });
                    }
                }

                string logMessage = BuildGalaxyLogMessage(proposal, parameters);
                if (!string.IsNullOrWhiteSpace(logMessage))
                {
                    object logId = db.ExecuteScalar(connection, transaction, @"
                        INSERT INTO GalaxyLog (GalaxyID, PlayerID, LogDate, SystemMessage, PersonalMessage, ShowAtLogin, MessageViewed, Message)
                        VALUES (@GalaxyID, 0, @LogDate, 0, 0, 0, 0, @Message);
                        SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@LogDate", logDate }, { "@Message", logMessage }
                        });
                    artifacts.Log = new GalaxyLog
                    {
                        galaxyLogID = Convert.ToInt64(logId),
                        galaxyID = galaxyID,
                        galaxyName = galaxy.galaxyName,
                        playerID = 0,
                        logDate = logDate,
                        systemMessage = false,
                        personalMessage = false,
                        showAtLogin = false,
                        messageViewed = false,
                        message = logMessage
                    };
                }

                if (proposal.ActionType == "CREATE_MARKET_EVENT")
                {
                    db.ExecuteNonQuery(connection, transaction, @"
                        INSERT INTO GalaxyDirectorMarketModifier
                            (GalaxyID, DirectorEventID, PortID, Commodity, PriceModifierPct, Status, ExpiresAtUtc, CreatedAtUtc)
                        VALUES (@GalaxyID, @EventID, @PortID, @Commodity, @PriceModifierPct, 'Active', @ExpiresAtUtc, @CreatedAtUtc)",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@EventID", directorEvent.DirectorEventID },
                            { "@PortID", parameters.PortId.Value }, { "@Commodity", parameters.Commodity },
                            { "@PriceModifierPct", parameters.MarketModifierPct.Value },
                            { "@ExpiresAtUtc", directorEvent.ExpiresAtUtc }, { "@CreatedAtUtc", nowUtc }
                        });
                }

                if (proposal.ActionType == "SEND_NPC_MESSAGE")
                {
                    artifacts.Broadcast = new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "alert",
                        "GALAXY TRANSMISSION FROM " + parameters.NpcName + ": " + proposal.Narrative);
                }

                InsertDecision(connection, transaction, cycleId, galaxyID, proposal.DecisionIndex,
                    proposal.ActionType, proposal.Category, proposalJson, "Accepted", null, directorEvent.DirectorEventID);
            });

            artifacts.Event = directorEvent;
            return artifacts;
        }

        private string ValidateAndLockDirectorPort(SqlConnection connection, SqlTransaction transaction, long galaxyID, long portID, string commodity)
        {
            if (portID <= 0) throw new DirectorDecisionProposalRejectedException("A positive port ID is required.");
            string marketColumn = commodity == "fuel" ? "FuelMarketType"
                : commodity == "organics" ? "OrganicsMarketType"
                : commodity == "equipment" ? "EquipmentMarketType" : null;
            string marketProjection = marketColumn == null ? "0 AS RequestedCommodityMarketType" : marketColumn + " AS RequestedCommodityMarketType";
            DataTable rows = db.ExecuteSQL(connection, transaction, @"
                SELECT PortID, PortName, PortType, " + marketProjection + @"
                FROM Port WITH (UPDLOCK, HOLDLOCK)
                WHERE GalaxyID = @GalaxyID AND PortID = @PortID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PortID", portID } });
            if (rows.Rows.Count == 0) throw new DirectorDecisionProposalRejectedException("Referenced port no longer exists in this galaxy.");
            DataRow row = rows.Rows[0];
            if (Convert.ToInt32(row["PortType"]) != Constants.PORT_TYPE_STANDARD)
                throw new DirectorDecisionProposalRejectedException("Referenced port is not a standard starport.");
            if (marketColumn != null && Convert.ToInt32(row["RequestedCommodityMarketType"]) == Constants.MARKET_TYPE_NONE)
                throw new DirectorDecisionProposalRejectedException("Requested commodity is not traded at the referenced port.");
            return Convert.ToString(row["PortName"]);
        }

        private static string BuildGalaxyLogMessage(DirectorDecisionProposal proposal, DirectorActionParameters parameters)
        {
            if (proposal.ActionType == "CREATE_OUTER_RIM") return null;
            if (proposal.Visibility == "Corporation" || proposal.Visibility == "ParticipantOnly") return null;
            if (proposal.Visibility == "Regional" || proposal.Visibility == "Discovered" || proposal.Visibility == "Hidden")
            {
                return !string.IsNullOrWhiteSpace(proposal.PublicClue)
                    ? proposal.PublicClue
                    : "Long-range sensors have detected activity in an uncharted region.";
            }

            switch (proposal.ActionType)
            {
                case "POST_NEWS": return proposal.Title + " — " + proposal.Narrative;
                case "POST_RUMOR": return "Spacer Rumor: " + proposal.Title + " — " + proposal.Narrative;
                case "SEND_NPC_MESSAGE": return "Galaxy Transmission from " + parameters.NpcName + ": " + proposal.Narrative;
                case "CREATE_CONTRACT": return "Contract Bulletin: Authorities at a starport post a new mission: '" + proposal.Title + "'.";
                case "CREATE_DISCOVERY": return "Exploration Dispatch: Long-range subspace telemetry detects an anomalous signature in the outer regions.";
                case "CREATE_MARKET_EVENT":
                    string trend = parameters.MarketModifierPct.Value > 0
                        ? "high demand (+" + parameters.MarketModifierPct.Value + "%)"
                        : "market surplus (" + parameters.MarketModifierPct.Value + "%)";
                    return "Market Advisory: A starport reports " + trend + " on " + parameters.Commodity
                        + " for " + parameters.DurationHours.Value + " hours.";
                case "CONTINUE_EVENT": return "Developing Situation: " + proposal.Title + " — " + proposal.Narrative;
                case "CONCLUDE_EVENT": return "Storyline Concluded: " + proposal.Title + " — " + proposal.Narrative;
                default: return null;
            }
        }

        private void PublishExecutionArtifacts(Galaxy galaxy, DirectorExecutionArtifacts artifacts)
        {
            if (artifacts == null) return;
            if (artifacts.Log != null)
            {
                GalaxyCache cache = _galaxyManager.GetGalaxyCache(galaxy.galaxyID);
                if (cache != null)
                {
                    cache.logEntries.Insert(0, artifacts.Log);
                    cache.TrimLog();
                }
            }
            if (artifacts.DiscoverySectorNumber.HasValue)
            {
                Sector sector = _galaxyManager.sectorOps.GetSector(galaxy.galaxyID, artifacts.DiscoverySectorNumber.Value);
                if (sector != null) sector.adventureType = artifacts.DiscoveryType ?? "";
            }
            if (artifacts.Broadcast != null)
            {
                _galaxyManager.messenger.SendGalaxyMessage(galaxy.galaxyID, artifacts.Broadcast, false);
            }
        }

        public int GetActiveMarketModifierPct(long galaxyID, long portID, string commodity)
        {
            DirectorMarketModifierState state = GetActiveMarketModifier(galaxyID, portID, commodity);
            return state?.PriceModifierPct ?? 0;
        }

        public string GetActiveMarketModifierVersion(long galaxyID, long portID, string commodity)
        {
            DirectorMarketModifierState state = GetActiveMarketModifier(galaxyID, portID, commodity);
            return state == null ? "none" : state.ModifierID + ":" + state.PriceModifierPct + ":" + state.ExpiresAtUtc.Ticks;
        }

        private sealed class DirectorMarketModifierState
        {
            public long ModifierID { get; set; }
            public int PriceModifierPct { get; set; }
            public DateTime ExpiresAtUtc { get; set; }
        }

        private DirectorMarketModifierState GetActiveMarketModifier(long galaxyID, long portID, string commodity)
        {
            if (galaxyID <= 0 || portID <= 0 || !AllowedCommodities.Contains(commodity, StringComparer.Ordinal)) return null;
            try
            {
                DataTable rows = db.ExecuteSQL(@"
                    SELECT TOP 1 m.ModifierID, m.PriceModifierPct, m.ExpiresAtUtc
                    FROM GalaxyDirectorMarketModifier m
                    INNER JOIN GalaxyDirectorEvent e ON e.DirectorEventID = m.DirectorEventID AND e.GalaxyID = m.GalaxyID
                    WHERE m.GalaxyID = @GalaxyID AND m.PortID = @PortID AND m.Commodity = @Commodity
                      AND m.Status = 'Active' AND e.Status = 'Active'
                      AND m.ExpiresAtUtc > @Now AND e.ExpiresAtUtc > @Now
                      AND m.PriceModifierPct BETWEEN -@MaxPct AND @MaxPct
                    ORDER BY m.CreatedAtUtc DESC, m.ModifierID DESC",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID }, { "@PortID", portID }, { "@Commodity", commodity },
                        { "@Now", DateTime.UtcNow }, { "@MaxPct", MaxMarketModifierPct }
                    });
                if (rows.Rows.Count == 0) return null;
                return new DirectorMarketModifierState
                {
                    ModifierID = Convert.ToInt64(rows.Rows[0]["ModifierID"]),
                    PriceModifierPct = Convert.ToInt32(rows.Rows[0]["PriceModifierPct"]),
                    ExpiresAtUtc = Convert.ToDateTime(rows.Rows[0]["ExpiresAtUtc"])
                };
            }
            catch
            {
                // Market calculation must never fail because Director data is unavailable.
                return null;
            }
        }

        public string GetDirectorEvents(long galaxyID, bool activeOnly = true)
        {
            string sql = activeOnly
                ? "SELECT * FROM GalaxyDirectorEvent WHERE GalaxyID = @GalaxyID AND Status = 'Active' AND ExpiresAtUtc > SYSUTCDATETIME() ORDER BY DirectorEventID DESC"
                : "SELECT TOP 50 * FROM GalaxyDirectorEvent WHERE GalaxyID = @GalaxyID ORDER BY DirectorEventID DESC";

            DataTable dt = db.ExecuteSQL(sql, new Dictionary<string, object> { { "@GalaxyID", galaxyID } });
            var list = new List<GalaxyDirectorEvent>();
            foreach (DataRow row in dt.Rows) list.Add(GalaxyDirectorEvent.Load(row));
            return JsonConvert.SerializeObject(list);
        }

        public string CancelEvent(long eventID, SectorumUser user = null)
        {
            GalaxyDirectorEvent cancelledEvent = null;
            bool discoveryCleared = false;
            DateTime nowUtc = DateTime.UtcNow;
            db.ExecuteTransaction((connection, transaction) =>
            {
                DataTable candidates = db.ExecuteSQL(connection, transaction, @"
                    SELECT GalaxyID, AssociatedPortID FROM GalaxyDirectorEvent
                    WHERE DirectorEventID = @EventID AND Status = 'Active'",
                    new Dictionary<string, object> { { "@EventID", eventID } });
                if (candidates.Rows.Count == 0) return;
                long galaxyID = Convert.ToInt64(candidates.Rows[0]["GalaxyID"]);
                if (candidates.Rows[0]["AssociatedPortID"] != DBNull.Value)
                {
                    db.ExecuteScalar(connection, transaction, @"
                        SELECT PortID FROM Port WITH (UPDLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND PortID = @PortID",
                        new Dictionary<string, object> {
                            { "@GalaxyID", galaxyID }, { "@PortID", Convert.ToInt64(candidates.Rows[0]["AssociatedPortID"]) }
                        });
                }
                DataTable rows = db.ExecuteSQL(connection, transaction, @"
                    SELECT * FROM GalaxyDirectorEvent WITH (UPDLOCK, HOLDLOCK)
                    WHERE DirectorEventID = @EventID AND Status = 'Active'",
                    new Dictionary<string, object> { { "@EventID", eventID } });
                if (rows.Rows.Count == 0) return;
                cancelledEvent = GalaxyDirectorEvent.Load(rows.Rows[0]);

                if (cancelledEvent.AssociatedContractID.HasValue)
                {
                    db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE PveContract SET State = 'Cancelled'
                        WHERE ContractID = @ContractID AND GalaxyID = @GalaxyID AND State IN ('Offered', 'Accepted')",
                        new Dictionary<string, object> {
                            { "@ContractID", cancelledEvent.AssociatedContractID.Value }, { "@GalaxyID", cancelledEvent.GalaxyID }
                        });
                }
                if (cancelledEvent.ActionType == "CREATE_DISCOVERY"
                    && cancelledEvent.AssociatedSectorNumber.HasValue
                    && !string.IsNullOrWhiteSpace(cancelledEvent.AssociatedDiscoveryType))
                {
                    discoveryCleared = db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE Sector SET AdventureType = ''
                        WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber AND AdventureType = @DiscoveryType",
                        new Dictionary<string, object> {
                            { "@GalaxyID", cancelledEvent.GalaxyID },
                            { "@SectorNumber", cancelledEvent.AssociatedSectorNumber.Value },
                            { "@DiscoveryType", cancelledEvent.AssociatedDiscoveryType }
                        }) > 0;
                }

                int updated = db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE GalaxyDirectorEvent
                    SET Status = 'Cancelled', CompletedAtUtc = @Now, ResolutionSummary = 'Cancelled by administrator.'
                    WHERE DirectorEventID = @EventID AND GalaxyID = @GalaxyID AND Status = 'Active'",
                    new Dictionary<string, object> {
                        { "@EventID", eventID }, { "@GalaxyID", cancelledEvent.GalaxyID }, { "@Now", nowUtc }
                    });
                if (updated != 1) throw new InvalidOperationException("Director event changed while it was being cancelled.");
                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE GalaxyDirectorMarketModifier SET Status = 'Cancelled'
                    WHERE DirectorEventID = @EventID AND GalaxyID = @GalaxyID AND Status = 'Active'",
                    new Dictionary<string, object> { { "@EventID", eventID }, { "@GalaxyID", cancelledEvent.GalaxyID } });
            });

            if (cancelledEvent == null) return ProtocolCodes.FAILURE;
            if (discoveryCleared && cancelledEvent.AssociatedSectorNumber.HasValue)
            {
                Sector sector = _galaxyManager.sectorOps.GetSector(cancelledEvent.GalaxyID, cancelledEvent.AssociatedSectorNumber.Value);
                if (sector != null && sector.adventureType == cancelledEvent.AssociatedDiscoveryType) sector.adventureType = "";
            }
            return ProtocolCodes.SUCCESS;
        }

        private long StartCycle(long galaxyID, DateTime slotTime, string executionMode, string providerName, string modelName)
        {
            var cycleParameters = new Dictionary<string, object> {
                { "@GalaxyID", galaxyID },
                { "@ScheduledCycleTime", DateTime.SpecifyKind(slotTime, DateTimeKind.Unspecified) },
                { "@ExecutionMode", executionMode },
                { "@ModelProvider", providerName ?? "" },
                { "@ModelName", modelName ?? "" }
            };

            if (executionMode == "Scheduled")
            {
                // A failed or rejected evaluation did not commit an event. Reclaim its slot in place so
                // a later scheduler retry can recover while the unique index still serializes
                // concurrent requests for this galaxy and slot. Rejected decisions have no event
                // side effects, so clear those rows atomically; accepted rows stay as idempotency
                // records and are skipped if a prior attempt committed them before failing.
                object reclaimedCycle = db.ExecuteScalar(@"
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;
                    DECLARE @ReclaimedCycles TABLE (CycleID BIGINT NOT NULL);
                    BEGIN TRANSACTION;
                    UPDATE GalaxyDirectorCycle WITH (UPDLOCK, ROWLOCK)
                    SET ExecutedAtUtc = SYSUTCDATETIME(), Status = 'Processing',
                        ModelProvider = @ModelProvider, ModelName = @ModelName,
                        SnapshotJson = NULL, PromptText = NULL, RawResponse = NULL,
                        ProposalJson = NULL, ExecutionResultJson = NULL,
                        ExecutionDurationMs = 0, ErrorMessage = NULL
                    OUTPUT INSERTED.CycleID INTO @ReclaimedCycles
                    WHERE GalaxyID = @GalaxyID AND ScheduledCycleTime = @ScheduledCycleTime
                      AND ExecutionMode = @ExecutionMode AND Status IN ('Failed', 'Rejected');

                    DELETE decision
                    FROM GalaxyDirectorDecision AS decision
                    INNER JOIN @ReclaimedCycles AS reclaimed ON reclaimed.CycleID = decision.CycleID
                    WHERE decision.ValidationStatus = 'Rejected';

                    COMMIT TRANSACTION;
                    SELECT TOP (1) CycleID FROM @ReclaimedCycles;",
                    cycleParameters);
                if (reclaimedCycle != null && reclaimedCycle != DBNull.Value)
                {
                    return Convert.ToInt64(reclaimedCycle);
                }
            }

            try
            {
                object result = db.ExecuteScalar(@"
                    INSERT INTO GalaxyDirectorCycle
                        (GalaxyID, ScheduledCycleTime, ExecutedAtUtc, ExecutionMode, Status, ModelProvider, ModelName,
                         ExecutionDurationMs)
                    VALUES
                        (@GalaxyID, @ScheduledCycleTime, SYSUTCDATETIME(), @ExecutionMode, 'Processing', @ModelProvider, @ModelName, 0);
                    SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                    cycleParameters);
                return result == null || result == DBNull.Value ? 0 : Convert.ToInt64(result);
            }
            catch (SqlException ex) when ((ex.Number == 2601 || ex.Number == 2627) && executionMode == "Scheduled")
            {
                // The filtered unique index is the cross-process, cross-IIS-worker claim for this slot.
                return 0;
            }
        }

        
        private Dictionary<int, RecordedDirectorDecision> GetRecordedDecisions(long cycleId)
        {
            DataTable rows = db.ExecuteSQL(@"
                SELECT d.DecisionIndex, d.ValidationStatus, d.RejectionReason, d.ProposalJson, d.CreatedEventID, d.ActionType, e.Title
                FROM GalaxyDirectorDecision d
                LEFT JOIN GalaxyDirectorEvent e ON e.DirectorEventID = d.CreatedEventID AND e.GalaxyID = d.GalaxyID
                WHERE d.CycleID = @CycleID",
                new Dictionary<string, object> { { "@CycleID", cycleId } });

            var decisions = new Dictionary<int, RecordedDirectorDecision>();
            foreach (DataRow row in rows.Rows)
            {
                decisions[Convert.ToInt32(row["DecisionIndex"])] = new RecordedDirectorDecision
                {
                    DecisionIndex = Convert.ToInt32(row["DecisionIndex"]),
                    ValidationStatus = Convert.ToString(row["ValidationStatus"]),
                    RejectionReason = row["RejectionReason"] == DBNull.Value ? "" : Convert.ToString(row["RejectionReason"]),
                    ProposalJson = row["ProposalJson"] == DBNull.Value ? "" : Convert.ToString(row["ProposalJson"]),
                    CreatedEventID = row["CreatedEventID"] == DBNull.Value ? (long?)null : Convert.ToInt64(row["CreatedEventID"]),
                    ActionType = Convert.ToString(row["ActionType"]),
                    Title = row["Title"] == DBNull.Value ? "" : Convert.ToString(row["Title"])
                };
            }

            return decisions;
        }

        private void InsertDecision(long cycleId, long galaxyId, int decisionIndex, string actionType, string category, string proposalJson, string validationStatus, string rejectionReason, long? createdEventId)
        {
            InsertDecision(null, null, cycleId, galaxyId, decisionIndex, actionType, category, proposalJson,
                validationStatus, rejectionReason, createdEventId);
        }

        private void InsertDecision(SqlConnection connection, SqlTransaction transaction, long cycleId, long galaxyId,
            int decisionIndex, string actionType, string category, string proposalJson, string validationStatus,
            string rejectionReason, long? createdEventId)
        {
            string sql = @"
                INSERT INTO GalaxyDirectorDecision (CycleID, GalaxyID, DecisionIndex, ActionType, Category, ProposalJson, ValidationStatus, RejectionReason, CreatedEventID, CreatedAtUtc)
                VALUES (@CycleID, @GalaxyID, @Idx, @Action, @Cat, @Prop, @Status, @Rej, @EvtId, @Now)";
            var parameters = new Dictionary<string, object>
            {
                { "@CycleID", cycleId },
                { "@GalaxyID", galaxyId },
                { "@Idx", decisionIndex },
                { "@Action", (object)actionType ?? "" },
                { "@Cat", (object)category ?? "" },
                { "@Prop", (object)proposalJson ?? "" },
                { "@Status", validationStatus },
                { "@Rej", (object)rejectionReason ?? DBNull.Value },
                { "@EvtId", (object)createdEventId ?? DBNull.Value },
                { "@Now", DateTime.UtcNow }
            };

            if (connection == null)
                db.ExecuteNonQuery(sql, parameters);
            else
                db.ExecuteNonQuery(connection, transaction, sql, parameters);
        }

        private void UpdateCycle(long cycleId, string status, string snapshotJson, string promptText, string rawResponse,
            string proposalJson, string executionResultJson, int durationMs, string errorMessage, int decisionCount = 1, int acceptedCount = 0, int rejectedCount = 0)
        {
            string safeError = errorMessage;
            if (safeError != null && safeError.Length > 1000) safeError = safeError.Substring(0, 1000);
            int updated = db.ExecuteNonQuery(@"
                UPDATE GalaxyDirectorCycle
                SET Status = @Status, SnapshotJson = @SnapshotJson, PromptText = @PromptText,
                    RawResponse = @RawResponse, ProposalJson = @ProposalJson,
                    ExecutionResultJson = @ExecutionResultJson, ExecutionDurationMs = @DurationMs, ErrorMessage = @ErrorMessage,
                    DecisionCount = @DecCount, AcceptedCount = @AccCount, RejectedCount = @RejCount
                WHERE CycleID = @CycleID AND Status = 'Processing'",
                new Dictionary<string, object> {
                    { "@CycleID", cycleId }, { "@Status", status },
                    { "@SnapshotJson", (object)snapshotJson ?? DBNull.Value }, { "@PromptText", (object)promptText ?? DBNull.Value },
                    { "@RawResponse", (object)rawResponse ?? DBNull.Value }, { "@ProposalJson", (object)proposalJson ?? DBNull.Value },
                    { "@ExecutionResultJson", (object)executionResultJson ?? DBNull.Value }, { "@DurationMs", durationMs },
                    { "@ErrorMessage", (object)safeError ?? DBNull.Value },
                    { "@DecCount", decisionCount }, { "@AccCount", acceptedCount }, { "@RejCount", rejectedCount }
                });
            if (updated != 1) throw new InvalidOperationException("Director cycle audit row was not in a claimable Processing state.");
        }

        public int RecordCooperativeContribution(long galaxyID, long eventID, long playerID, string sourceType, string sourceId, int amount)
        {
            if (galaxyID <= 0 || eventID <= 0 || playerID <= 0 || string.IsNullOrWhiteSpace(sourceType) || string.IsNullOrWhiteSpace(sourceId) || amount <= 0)
                return 0;

            int newTotal = 0;
            try
            {
                db.ExecuteTransaction((connection, transaction) =>
                {
                    DataTable rows = db.ExecuteSQL(connection, transaction, @"
                        SELECT DirectorEventID, Status, Phase, CooperativeObjectiveType, CooperativeTargetAmount,
                               CooperativeCurrentAmount, ExpiresAtUtc, Title
                        FROM GalaxyDirectorEvent WITH (UPDLOCK, HOLDLOCK)
                        WHERE DirectorEventID = @EventID AND GalaxyID = @GalaxyID",
                        new Dictionary<string, object> { { "@EventID", eventID }, { "@GalaxyID", galaxyID } });

                    if (rows.Rows.Count == 0) return;
                    DataRow row = rows.Rows[0];
                    string status = Convert.ToString(row["Status"]);
                    string oldPhase = Convert.ToString(row["Phase"]);
                    if (status != "Active" || string.Equals(oldPhase, "Resolved", StringComparison.OrdinalIgnoreCase)
                        || Convert.ToDateTime(row["ExpiresAtUtc"]) <= DateTime.UtcNow)
                    {
                        newTotal = row["CooperativeCurrentAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeCurrentAmount"]) : 0;
                        return;
                    }

                    int targetAmount = row["CooperativeTargetAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeTargetAmount"]) : 0;
                    int currentAmount = row["CooperativeCurrentAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeCurrentAmount"]) : 0;
                    if (targetAmount <= 0)
                    {
                        newTotal = currentAmount;
                        return;
                    }

                    if (currentAmount >= targetAmount)
                    {
                        newTotal = currentAmount;
                        return;
                    }

                    // The locked event row serializes contributions for this event; the unique index
                    // remains a database-level guard if another writer bypasses this service.
                    int inserted = db.ExecuteNonQuery(connection, transaction, @"
                            INSERT INTO GalaxyDirectorCooperativeContribution
                                (DirectorEventID, GalaxyID, PlayerID, SourceType, SourceID, Amount, ContributedAtUtc)
                            SELECT @EventID, @GalaxyID, @PlayerID, @SourceType, @SourceID, @Amount, SYSUTCDATETIME()
                            WHERE NOT EXISTS (
                                SELECT 1 FROM GalaxyDirectorCooperativeContribution
                                WHERE DirectorEventID = @EventID AND SourceType = @SourceType AND SourceID = @SourceID
                            )",
                            new Dictionary<string, object> {
                                { "@EventID", eventID }, { "@GalaxyID", galaxyID }, { "@PlayerID", playerID },
                                { "@SourceType", sourceType }, { "@SourceID", sourceId }, { "@Amount", amount }
                            });
                    if (inserted == 0)
                    {
                        // Duplicate contribution: already recorded, do not increment again.
                        newTotal = currentAmount;
                        return;
                    }

                    newTotal = currentAmount + Math.Min(amount, targetAmount - currentAmount);
                    string newPhase = newTotal >= targetAmount ? "Resolved" : oldPhase;

                    db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE GalaxyDirectorEvent
                        SET CooperativeCurrentAmount = @NewAmount,
                            Phase = @NewPhase,
                            Status = CASE WHEN @NewPhase = 'Resolved' THEN 'Completed' ELSE Status END,
                            CompletedAtUtc = CASE WHEN @NewPhase = 'Resolved' THEN COALESCE(CompletedAtUtc, SYSUTCDATETIME()) ELSE CompletedAtUtc END
                        WHERE DirectorEventID = @EventID AND GalaxyID = @GalaxyID",
                        new Dictionary<string, object> {
                            { "@EventID", eventID }, { "@GalaxyID", galaxyID },
                            { "@NewAmount", newTotal }, { "@NewPhase", newPhase }
                        });

                    if (newTotal >= targetAmount && oldPhase != "Resolved")
                    {
                        string title = Convert.ToString(row["Title"]);
                        db.ExecuteNonQuery(connection, transaction, @"
                            INSERT INTO GalaxyLog (GalaxyID, PlayerID, LogDate, SystemMessage, PersonalMessage, ShowAtLogin, MessageViewed, Message)
                            VALUES (@GalaxyID, 0, GETDATE(), 0, 0, 0, 0, @Message)",
                            new Dictionary<string, object> {
                                { "@GalaxyID", galaxyID },
                                { "@Message", "Cooperative Effort Succeeded: The galactic objective for '" + title + "' has been achieved!" }
                            });
                    }
                });
            }
            catch
            {
                // Fail-safe: telemetry and contributions must never crash game action
            }

            return newTotal;
        }

        public string GetGalaxyPulse(long galaxyID, SectorumUser user)
        {
            if (galaxyID <= 0) return "[]";
            try
            {
                Player player = null;
                if (user != null)
                {
                    try { player = _galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user); }
                    catch { /* Guest or test without player */ }
                }

                HashSet<int> visitedSectors = new HashSet<int>();
                HashSet<long> participatedEvents = new HashSet<long>();
                if (player != null)
                {
                    try
                    {
                        DataTable visitedDt = db.ExecuteSQL(@"
                            SELECT SectorNumber FROM VisitedSectorData WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } });
                        foreach (DataRow r in visitedDt.Rows) visitedSectors.Add(Convert.ToInt32(r["SectorNumber"]));
                    }
                    catch { }

                    try
                    {
                        DataTable participationDt = db.ExecuteSQL(@"
                            SELECT DirectorEventID FROM GalaxyDirectorEventInteraction WHERE PlayerID = @PlayerID
                            UNION
                            SELECT DirectorEventID FROM GalaxyDirectorCooperativeContribution WHERE PlayerID = @PlayerID",
                            new Dictionary<string, object> { { "@PlayerID", player.playerID } });
                        foreach (DataRow r in participationDt.Rows) participatedEvents.Add(Convert.ToInt64(r["DirectorEventID"]));
                    }
                    catch { }
                }

                DataTable eventsDt = db.ExecuteSQL(@"
                    SELECT e.*, m.PriceModifierPct, p.PortName, p.SectorNumber AS PortSectorNumber
                    FROM GalaxyDirectorEvent e
                    LEFT JOIN GalaxyDirectorMarketModifier m ON m.DirectorEventID = e.DirectorEventID AND m.Status = 'Active'
                    LEFT JOIN Port p ON p.PortID = e.AssociatedPortID AND p.GalaxyID = e.GalaxyID
                    WHERE e.GalaxyID = @GalaxyID AND e.Status = 'Active' AND e.ExpiresAtUtc > SYSUTCDATETIME()
                    ORDER BY e.IsMajorEvent DESC, e.DirectorEventID DESC",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID } });

                var pulseItems = new List<GalaxyPulseItemDto>();
                DateTime nowUtc = DateTime.UtcNow;

                foreach (DataRow row in eventsDt.Rows)
                {
                    GalaxyDirectorEvent evt = GalaxyDirectorEvent.Load(row);
                    string visibility = evt.Visibility ?? "Public";

                    int? targetSectorNumber = evt.AssociatedSectorNumber;
                    if (!targetSectorNumber.HasValue && row["PortSectorNumber"] != DBNull.Value)
                        targetSectorNumber = Convert.ToInt32(row["PortSectorNumber"]);
                    bool isDiscoveredByPlayer = targetSectorNumber.HasValue && visitedSectors.Contains(targetSectorNumber.Value);
                    bool isCorpMember = evt.CorporationID.HasValue && player != null && player.corporationID > 0 && player.corporationID == evt.CorporationID.Value;

                    // Visibility gates:
                    if (visibility == "Corporation" && !isCorpMember) continue;
                    bool hasParticipated = participatedEvents.Contains(evt.DirectorEventID);
                    if (visibility == "ParticipantOnly" && !hasParticipated) continue;

                    bool hideCoordinates = visibility == "Hidden"
                                        || (targetSectorNumber.HasValue && !isDiscoveredByPlayer)
                                        || ((visibility == "Regional" || visibility == "Discovered") && !isDiscoveredByPlayer);

                    string titleToDisplay = evt.Title;
                    string narrativeToDisplay = evt.NarrativeText;
                    string locationDisplay = "Galactic";

                    if (hideCoordinates)
                    {
                        string safeClue = !string.IsNullOrWhiteSpace(evt.PublicClue)
                            ? evt.PublicClue
                            : "Long-range sensors have detected activity in an uncharted region.";
                        titleToDisplay = safeClue;
                        narrativeToDisplay = safeClue;
                        locationDisplay = "Uncharted Region";
                    }
                    else if (targetSectorNumber.HasValue)
                    {
                        string portName = row["PortName"] != DBNull.Value ? Convert.ToString(row["PortName"]) : "";
                        locationDisplay = !string.IsNullOrWhiteSpace(portName)
                            ? $"Sector {targetSectorNumber.Value} ({portName})"
                            : $"Sector {targetSectorNumber.Value}";
                    }

                    int? modifierPct = row["PriceModifierPct"] != DBNull.Value ? Convert.ToInt32(row["PriceModifierPct"]) : (int?)null;
                    double remainingHours = Math.Max(0, Math.Round((evt.ExpiresAtUtc - nowUtc).TotalHours, 1));

                    CooperativeProgressDto coopDto = null;
                    if (evt.CooperativeTargetAmount.HasValue && evt.CooperativeTargetAmount.Value > 0)
                    {
                        string unit = evt.CooperativeObjectiveType == "CommodityDelivery" ? "units"
                            : evt.CooperativeObjectiveType == "SectorSurvey" ? "sectors"
                            : evt.CooperativeObjectiveType == "PirateSuppression" ? "hostiles"
                            : "anomalies";

                        coopDto = new CooperativeProgressDto
                        {
                            ObjectiveType = evt.CooperativeObjectiveType,
                            TargetAmount = evt.CooperativeTargetAmount.Value,
                            CurrentAmount = evt.CooperativeCurrentAmount,
                            Unit = unit
                        };
                    }

                    bool isRelevant = isCorpMember
                        || hasParticipated
                        || (targetSectorNumber.HasValue && isDiscoveredByPlayer);

                    string relevanceReason = isCorpMember ? "Corporate Interest"
                        : hasParticipated ? "You Participated"
                        : (targetSectorNumber.HasValue && isDiscoveredByPlayer) ? "Near Discovered Space"
                        : "";

                    pulseItems.Add(new GalaxyPulseItemDto
                    {
                        EventId = evt.DirectorEventID,
                        StorylineId = evt.StorylineID,
                        Title = titleToDisplay,
                        Category = evt.EventCategory,
                        Phase = evt.Phase,
                        Narrative = narrativeToDisplay,
                        LocationDisplay = locationDisplay,
                        SectorNumber = hideCoordinates ? (int?)null : targetSectorNumber,
                        PortId = hideCoordinates ? (long?)null : evt.AssociatedPortID,
                        PortName = hideCoordinates ? "" : (row["PortName"] != DBNull.Value ? Convert.ToString(row["PortName"]) : ""),
                        Commodity = hideCoordinates ? "" : evt.AssociatedCommodity,
                        PriceModifierPct = hideCoordinates ? (int?)null : modifierPct,
                        RemainingHours = remainingHours,
                        ExpiresAtUtc = DateTime.SpecifyKind(evt.ExpiresAtUtc, DateTimeKind.Utc),
                        IsMajorEvent = evt.IsMajorEvent,
                        CooperativeProgress = coopDto,
                        IsRelevantToPlayer = isRelevant,
                        RelevanceReason = relevanceReason
                    });
                }

                return JsonConvert.SerializeObject(pulseItems);
            }
            catch
            {
                return JsonConvert.SerializeObject(new List<GalaxyPulseItemDto>());
            }
        }

        public string GetSinceYouWereAwaySummary(long galaxyID, SectorumUser user)
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (galaxyID <= 0) return JsonConvert.SerializeObject(new SinceYouWereAwaySummaryDto
            {
                PreviousConnectionUtc = nowUtc.AddHours(-24),
                CurrentConnectionUtc = nowUtc
            });
            try
            {
                Player player = null;
                if (user != null)
                {
                    try { player = _galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user); }
                    catch { }
                }

                DateTime currentConnectionUtc = player?.lastConnectionUtc ?? nowUtc;
                if (currentConnectionUtc > nowUtc) currentConnectionUtc = nowUtc;
                DateTime awaySinceUtc = player?.previousConnectionUtc ?? nowUtc.AddHours(-24);
                if (awaySinceUtc > currentConnectionUtc) awaySinceUtc = currentConnectionUtc.AddHours(-24);

                var summary = new SinceYouWereAwaySummaryDto
                {
                    PreviousConnectionUtc = awaySinceUtc,
                    CurrentConnectionUtc = currentConnectionUtc
                };

                if (player == null || (bool.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorReturnSummaryEnabled"], out bool enabled) && !enabled))
                    return JsonConvert.SerializeObject(summary);

                HashSet<int> visitedSectors = new HashSet<int>();
                DataTable visitedDt = db.ExecuteSQL(@"
                    SELECT SectorNumber FROM VisitedSectorData WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } });
                foreach (DataRow visitedRow in visitedDt.Rows)
                    visitedSectors.Add(Convert.ToInt32(visitedRow["SectorNumber"]));

                DataTable eventsDt = db.ExecuteSQL(@"
                    SELECT e.DirectorEventID, e.ActionType, e.EventCategory, e.Status, e.Phase, e.Visibility,
                           e.Title, e.PublicClue, e.IsMajorEvent, COALESCE(e.AssociatedSectorNumber, p.SectorNumber) AS TargetSectorNumber,
                           e.AssociatedPortID, e.AssociatedCommodity, e.CorporationID, e.CreatedAtUtc, e.CompletedAtUtc,
                           CASE WHEN EXISTS (SELECT 1 FROM GalaxyDirectorEventInteraction i
                                             WHERE i.DirectorEventID = e.DirectorEventID AND i.PlayerID = @PlayerID)
                                  OR EXISTS (SELECT 1 FROM GalaxyDirectorCooperativeContribution c
                                             WHERE c.DirectorEventID = e.DirectorEventID AND c.PlayerID = @PlayerID)
                                THEN 1 ELSE 0 END AS HasParticipated
                    FROM GalaxyDirectorEvent e
                    LEFT JOIN Port p ON p.PortID = e.AssociatedPortID AND p.GalaxyID = e.GalaxyID
                    WHERE e.GalaxyID = @GalaxyID
                      AND e.Status NOT IN ('Cancelled', 'Superseded')
                      AND ((e.CreatedAtUtc >= @AwaySince AND e.CreatedAtUtc <= @CurrentConnection)
                           OR (e.CompletedAtUtc IS NOT NULL AND e.CompletedAtUtc >= @AwaySince AND e.CompletedAtUtc <= @CurrentConnection))
                    ORDER BY e.IsMajorEvent DESC, e.CreatedAtUtc DESC",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID }, { "@AwaySince", awaySinceUtc },
                        { "@CurrentConnection", currentConnectionUtc }, { "@PlayerID", player.playerID }
                    });

                foreach (DataRow row in eventsDt.Rows)
                {
                    long eventId = Convert.ToInt64(row["DirectorEventID"]);
                    string title = Convert.ToString(row["Title"]);
                    string category = Convert.ToString(row["EventCategory"]);
                    bool isMajor = row["IsMajorEvent"] != DBNull.Value && Convert.ToBoolean(row["IsMajorEvent"]);
                    long? corpId = row["CorporationID"] != DBNull.Value ? Convert.ToInt64(row["CorporationID"]) : (long?)null;
                    string visibility = row["Visibility"] != DBNull.Value ? Convert.ToString(row["Visibility"]) : "Public";
                    int? targetSector = row["TargetSectorNumber"] != DBNull.Value ? Convert.ToInt32(row["TargetSectorNumber"]) : (int?)null;
                    bool isDiscovered = targetSector.HasValue && visitedSectors.Contains(targetSector.Value);
                    bool hasParticipated = row["HasParticipated"] != DBNull.Value && Convert.ToBoolean(row["HasParticipated"]);
                    bool isRelevant = player != null && player.corporationID > 0 && corpId.HasValue && player.corporationID == corpId.Value;
                    isRelevant = isRelevant || hasParticipated || isDiscovered;

                    if (visibility == "Corporation" && !(player.corporationID > 0 && corpId.HasValue && player.corporationID == corpId.Value)) continue;
                    if (visibility == "ParticipantOnly" && !hasParticipated) continue;

                    bool hideDetails = visibility == "Hidden"
                        || ((visibility == "Regional" || visibility == "Discovered") && (!targetSector.HasValue || !isDiscovered))
                        || (targetSector.HasValue && !isDiscovered);
                    string safeClue = row["PublicClue"] != DBNull.Value ? Convert.ToString(row["PublicClue"]) : "";
                    string headline = hideDetails
                        ? (!string.IsNullOrWhiteSpace(safeClue) ? safeClue : "An uncharted signal was detected in the galaxy.")
                        : title;
                    string badge = isMajor ? "Major Galaxy Event" : isRelevant ? "Relevant to You" : "Galaxy Notice";

                    summary.Items.Add(new AwaySummaryItemDto
                    {
                        EventId = eventId,
                        Headline = headline,
                        Category = category,
                        Significance = isMajor ? "Major" : isRelevant ? "Relevant" : "General",
                        IsRelevantToPlayer = isRelevant,
                        RelevanceBadge = badge
                    });
                }

                object activeCount = db.ExecuteScalar(@"
                    SELECT COUNT(*) FROM GalaxyDirectorEvent e
                    WHERE e.GalaxyID = @GalaxyID AND e.Status = 'Active' AND e.ExpiresAtUtc > SYSUTCDATETIME()
                      AND (COALESCE(e.Visibility, 'Public') NOT IN ('Corporation', 'ParticipantOnly')
                           OR (e.Visibility = 'Corporation' AND e.CorporationID = @CorporationID)
                           OR (e.Visibility = 'ParticipantOnly' AND (
                               EXISTS (SELECT 1 FROM GalaxyDirectorEventInteraction i WHERE i.DirectorEventID = e.DirectorEventID AND i.PlayerID = @PlayerID)
                               OR EXISTS (SELECT 1 FROM GalaxyDirectorCooperativeContribution c WHERE c.DirectorEventID = e.DirectorEventID AND c.PlayerID = @PlayerID))))",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyID }, { "@CorporationID", player.corporationID }, { "@PlayerID", player.playerID }
                    });
                summary.TotalActiveEvents = Convert.ToInt32(activeCount ?? 0);

                return JsonConvert.SerializeObject(summary);
            }
            catch
            {
                return JsonConvert.SerializeObject(new SinceYouWereAwaySummaryDto
                {
                    PreviousConnectionUtc = nowUtc.AddHours(-24),
                    CurrentConnectionUtc = nowUtc
                });
            }
        }
    }
}
