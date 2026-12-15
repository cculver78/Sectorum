using System;
using System.Collections.Generic;
using System.Data;
using Newtonsoft.Json;

namespace Sectorum.Models
{
    public class GalaxyDirectorCycle
    {
        public long CycleID { get; set; }
        public long GalaxyID { get; set; }
        public DateTime ScheduledCycleTime { get; set; }
        public string ExecutionMode { get; set; } = "Scheduled"; // Scheduled, DryRun, DebugForced
        public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = "Success"; // Success, NoAction, Failed, Skipped, DryRun
        public string ModelProvider { get; set; } = "Gemini";
        public string ModelName { get; set; } = "";
        public string SnapshotJson { get; set; } = "";
        public string PromptText { get; set; } = "";
        public string RawResponse { get; set; } = "";
        public string ProposalJson { get; set; } = "";
        public string ExecutionResultJson { get; set; } = "";
        public int ExecutionDurationMs { get; set; }
        public string ErrorMessage { get; set; } = "";
        public int DecisionCount { get; set; } = 1;
        public int AcceptedCount { get; set; } = 0;
        public int RejectedCount { get; set; } = 0;

        public static GalaxyDirectorCycle Load(DataRow row)
        {
            var cycle = new GalaxyDirectorCycle
            {
                CycleID = Convert.ToInt64(row["CycleID"]),
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                ScheduledCycleTime = Convert.ToDateTime(row["ScheduledCycleTime"]),
                ExecutionMode = row.Table.Columns.Contains("ExecutionMode") ? row["ExecutionMode"]?.ToString() ?? "Scheduled" : "Scheduled",
                ExecutedAtUtc = Convert.ToDateTime(row["ExecutedAtUtc"]),
                Status = row["Status"]?.ToString() ?? "",
                ModelProvider = row["ModelProvider"]?.ToString() ?? "",
                ModelName = row["ModelName"]?.ToString() ?? "",
                SnapshotJson = row["SnapshotJson"] != DBNull.Value ? row["SnapshotJson"].ToString() : "",
                PromptText = row["PromptText"] != DBNull.Value ? row["PromptText"].ToString() : "",
                RawResponse = row["RawResponse"] != DBNull.Value ? row["RawResponse"].ToString() : "",
                ProposalJson = row["ProposalJson"] != DBNull.Value ? row["ProposalJson"].ToString() : "",
                ExecutionResultJson = row["ExecutionResultJson"] != DBNull.Value ? row["ExecutionResultJson"].ToString() : "",
                ExecutionDurationMs = row["ExecutionDurationMs"] != DBNull.Value ? Convert.ToInt32(row["ExecutionDurationMs"]) : 0,
                ErrorMessage = row["ErrorMessage"] != DBNull.Value ? row["ErrorMessage"].ToString() : "",
                DecisionCount = row.Table.Columns.Contains("DecisionCount") && row["DecisionCount"] != DBNull.Value ? Convert.ToInt32(row["DecisionCount"]) : 1,
                AcceptedCount = row.Table.Columns.Contains("AcceptedCount") && row["AcceptedCount"] != DBNull.Value ? Convert.ToInt32(row["AcceptedCount"]) : 0,
                RejectedCount = row.Table.Columns.Contains("RejectedCount") && row["RejectedCount"] != DBNull.Value ? Convert.ToInt32(row["RejectedCount"]) : 0
            };
            return cycle;
        }
    }

    public class GalaxyDirectorDecision
    {
        public long DecisionID { get; set; }
        public long? CycleID { get; set; }
        public long GalaxyID { get; set; }
        public int DecisionIndex { get; set; }
        public string ActionType { get; set; } = "";
        public string Category { get; set; } = "";
        public string ProposalJson { get; set; } = "";
        public string ValidationStatus { get; set; } = "Accepted"; // Accepted, Rejected, DryRun
        public string RejectionReason { get; set; } = "";
        public long? CreatedEventID { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public static GalaxyDirectorDecision Load(DataRow row)
        {
            return new GalaxyDirectorDecision
            {
                DecisionID = Convert.ToInt64(row["DecisionID"]),
                CycleID = row["CycleID"] != DBNull.Value ? Convert.ToInt64(row["CycleID"]) : (long?)null,
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                DecisionIndex = Convert.ToInt32(row["DecisionIndex"]),
                ActionType = row["ActionType"]?.ToString() ?? "",
                Category = row["Category"]?.ToString() ?? "",
                ProposalJson = row["ProposalJson"] != DBNull.Value ? row["ProposalJson"].ToString() : "",
                ValidationStatus = row["ValidationStatus"]?.ToString() ?? "Accepted",
                RejectionReason = row["RejectionReason"] != DBNull.Value ? row["RejectionReason"].ToString() : "",
                CreatedEventID = row["CreatedEventID"] != DBNull.Value ? Convert.ToInt64(row["CreatedEventID"]) : (long?)null,
                CreatedAtUtc = Convert.ToDateTime(row["CreatedAtUtc"])
            };
        }
    }

    public class GalaxyDirectorEvent
    {
        public long DirectorEventID { get; set; }
        public long GalaxyID { get; set; }
        public long? CycleID { get; set; }
        public string ActionType { get; set; } = ""; // POST_NEWS, POST_RUMOR, SEND_NPC_MESSAGE, CREATE_CONTRACT, CREATE_DISCOVERY, CREATE_MARKET_EVENT, CREATE_OUTER_RIM, CONTINUE_EVENT, CONCLUDE_EVENT
        public string EventCategory { get; set; } = "Storyline"; // Storyline, Rumor, Distress, Economic, Mystery, Scientific, Pirate
        public string Status { get; set; } = "Active"; // Scheduled, Active, Completed, Expired, Cancelled, Superseded
        public string Phase { get; set; } = "Active"; // Rumor, Active, Escalating, Investigating, ObjectiveAvailable, Resolved, Failed, Expired, Concluded
        public string Visibility { get; set; } = "Public"; // Public, Regional, Discovered, ParticipantOnly, Corporation, Hidden
        public string PublicClue { get; set; } = "";
        public bool IsMajorEvent { get; set; }
        public string CooperativeObjectiveType { get; set; } = ""; // CommodityDelivery, SectorSurvey, AnomalyInvestigation
        public int? CooperativeTargetAmount { get; set; }
        public int CooperativeCurrentAmount { get; set; }
        public long? CorporationID { get; set; }
        public string Title { get; set; } = "";
        public string NarrativeText { get; set; } = "";
        public string ParametersJson { get; set; } = "";
        public string AssociatedNpcName { get; set; } = "";
        public int? AssociatedSectorNumber { get; set; }
        public string AssociatedDiscoveryType { get; set; } = "";
        public long? AssociatedPortID { get; set; }
        public long? AssociatedContractID { get; set; }
        public string AssociatedCommodity { get; set; } = "";
        public long? ParentEventID { get; set; }
        public string StorylineID { get; set; } = "";
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddHours(24);
        public DateTime? CompletedAtUtc { get; set; }
        public string ResolutionSummary { get; set; } = "";

        public static GalaxyDirectorEvent Load(DataRow row)
        {
            var evt = new GalaxyDirectorEvent
            {
                DirectorEventID = Convert.ToInt64(row["DirectorEventID"]),
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                CycleID = row["CycleID"] != DBNull.Value ? Convert.ToInt64(row["CycleID"]) : (long?)null,
                ActionType = row["ActionType"]?.ToString() ?? "",
                EventCategory = row["EventCategory"]?.ToString() ?? "",
                Status = row["Status"]?.ToString() ?? "",
                Phase = row.Table.Columns.Contains("Phase") && row["Phase"] != DBNull.Value ? row["Phase"].ToString() : "Active",
                Visibility = row.Table.Columns.Contains("Visibility") && row["Visibility"] != DBNull.Value ? row["Visibility"].ToString() : "Public",
                PublicClue = row.Table.Columns.Contains("PublicClue") && row["PublicClue"] != DBNull.Value ? row["PublicClue"].ToString() : "",
                IsMajorEvent = row.Table.Columns.Contains("IsMajorEvent") && row["IsMajorEvent"] != DBNull.Value && Convert.ToBoolean(row["IsMajorEvent"]),
                CooperativeObjectiveType = row.Table.Columns.Contains("CooperativeObjectiveType") && row["CooperativeObjectiveType"] != DBNull.Value ? row["CooperativeObjectiveType"].ToString() : "",
                CooperativeTargetAmount = row.Table.Columns.Contains("CooperativeTargetAmount") && row["CooperativeTargetAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeTargetAmount"]) : (int?)null,
                CooperativeCurrentAmount = row.Table.Columns.Contains("CooperativeCurrentAmount") && row["CooperativeCurrentAmount"] != DBNull.Value ? Convert.ToInt32(row["CooperativeCurrentAmount"]) : 0,
                CorporationID = row.Table.Columns.Contains("CorporationID") && row["CorporationID"] != DBNull.Value ? Convert.ToInt64(row["CorporationID"]) : (long?)null,
                Title = row["Title"]?.ToString() ?? "",
                NarrativeText = row["NarrativeText"]?.ToString() ?? "",
                ParametersJson = row["ParametersJson"] != DBNull.Value ? row["ParametersJson"].ToString() : "",
                AssociatedNpcName = row["AssociatedNpcName"] != DBNull.Value ? row["AssociatedNpcName"].ToString() : "",
                AssociatedSectorNumber = row["AssociatedSectorNumber"] != DBNull.Value ? Convert.ToInt32(row["AssociatedSectorNumber"]) : (int?)null,
                AssociatedDiscoveryType = row.Table.Columns.Contains("AssociatedDiscoveryType") && row["AssociatedDiscoveryType"] != DBNull.Value ? row["AssociatedDiscoveryType"].ToString() : "",
                AssociatedPortID = row["AssociatedPortID"] != DBNull.Value ? Convert.ToInt64(row["AssociatedPortID"]) : (long?)null,
                AssociatedContractID = row.Table.Columns.Contains("AssociatedContractID") && row["AssociatedContractID"] != DBNull.Value ? Convert.ToInt64(row["AssociatedContractID"]) : (long?)null,
                AssociatedCommodity = row["AssociatedCommodity"] != DBNull.Value ? row["AssociatedCommodity"].ToString() : "",
                ParentEventID = row["ParentEventID"] != DBNull.Value ? Convert.ToInt64(row["ParentEventID"]) : (long?)null,
                StorylineID = row["StorylineID"] != DBNull.Value ? row["StorylineID"].ToString() : "",
                CreatedAtUtc = Convert.ToDateTime(row["CreatedAtUtc"]),
                ExpiresAtUtc = Convert.ToDateTime(row["ExpiresAtUtc"]),
                CompletedAtUtc = row["CompletedAtUtc"] != DBNull.Value ? Convert.ToDateTime(row["CompletedAtUtc"]) : (DateTime?)null,
                ResolutionSummary = row["ResolutionSummary"] != DBNull.Value ? row["ResolutionSummary"].ToString() : ""
            };
            return evt;
        }
    }

    public class GalaxyDirectorMarketModifier
    {
        public long ModifierID { get; set; }
        public long GalaxyID { get; set; }
        public long DirectorEventID { get; set; }
        public long PortID { get; set; }
        public string Commodity { get; set; } = ""; // fuel, organics, equipment
        public int PriceModifierPct { get; set; } // -30 to +30
        public string Status { get; set; } = "Active"; // Active, Expired, Cancelled
        public DateTime ExpiresAtUtc { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public static GalaxyDirectorMarketModifier Load(DataRow row)
        {
            return new GalaxyDirectorMarketModifier
            {
                ModifierID = Convert.ToInt64(row["ModifierID"]),
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                DirectorEventID = Convert.ToInt64(row["DirectorEventID"]),
                PortID = Convert.ToInt64(row["PortID"]),
                Commodity = row["Commodity"]?.ToString() ?? "",
                PriceModifierPct = Convert.ToInt32(row["PriceModifierPct"]),
                Status = row["Status"]?.ToString() ?? "",
                ExpiresAtUtc = Convert.ToDateTime(row["ExpiresAtUtc"]),
                CreatedAtUtc = Convert.ToDateTime(row["CreatedAtUtc"])
            };
        }
    }

    public class DirectorDecisionSet
    {
        [JsonProperty("decisions")]
        public List<DirectorDecisionProposal> Decisions { get; set; } = new List<DirectorDecisionProposal>();

        [JsonProperty("galaxyAssessment")]
        public string GalaxyAssessment { get; set; } = "";

        [JsonProperty("cycleReasoning")]
        public string CycleReasoning { get; set; } = "";
    }

    public class DirectorDecisionProposal
    {
        [JsonProperty("decisionIndex")]
        public int DecisionIndex { get; set; } // 1-based index within the cycle

        [JsonProperty("decision")]
        public string Decision { get; set; } // CREATE_EVENT, NO_ACTION, CONTINUE_EVENT, CONCLUDE_EVENT

        [JsonProperty("actionType")]
        public string ActionType { get; set; } // NO_ACTION, POST_NEWS, POST_RUMOR, SEND_NPC_MESSAGE, CREATE_CONTRACT, CREATE_DISCOVERY, CREATE_MARKET_EVENT, CONTINUE_EVENT, CONCLUDE_EVENT

        [JsonProperty("storylineId")]
        public string StorylineId { get; set; } = "";

        [JsonProperty("parentEventId")]
        public long? ParentEventId { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; } = "";

        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("phase")]
        public string Phase { get; set; } // Rumor, Active, Escalating, Investigating, ObjectiveAvailable, Resolved, Failed, Expired, Concluded

        [JsonProperty("visibility")]
        public string Visibility { get; set; } // Public, Regional, Discovered, ParticipantOnly, Corporation, Hidden

        [JsonProperty("publicClue")]
        public string PublicClue { get; set; }

        [JsonProperty("isMajorEvent")]
        public bool? IsMajorEvent { get; set; }

        [JsonProperty("npcNarrativeFact")]
        public string NpcNarrativeFact { get; set; }

        [JsonProperty("narrative")]
        public string Narrative { get; set; } = "";

        [JsonProperty("reasoning")]
        public string Reasoning { get; set; } = "";

        [JsonProperty("parameters")]
        public DirectorActionParameters Parameters { get; set; }
    }

    public class DirectorProposal : DirectorDecisionProposal
    {
    }

    public class DirectorActionParameters
    {
        [JsonProperty("npcName")]
        public string NpcName { get; set; }

        [JsonProperty("sectorNumber")]
        public int? SectorNumber { get; set; }

        [JsonProperty("portId")]
        public long? PortId { get; set; }

        [JsonProperty("commodity")]
        public string Commodity { get; set; } // fuel, organics, equipment

        [JsonProperty("marketModifierPct")]
        public int? MarketModifierPct { get; set; } // -30 to +30

        [JsonProperty("durationHours")]
        public int? DurationHours { get; set; } // 4 to 24

        [JsonProperty("outerRimTheme")]
        public string OuterRimTheme { get; set; } // Ruins, Nebular, Biohazard, MachineGraveyard

        [JsonProperty("durationDays")]
        public int? DurationDays { get; set; } // 3 to 5

        [JsonProperty("contractObjectiveType")]
        public string ContractObjectiveType { get; set; } // PirateKill, AlienKill, ObjectiveCleared

        [JsonProperty("contractRequiredAmount")]
        public int? ContractRequiredAmount { get; set; } // 1 to 5

        [JsonProperty("discoveryType")]
        public string DiscoveryType { get; set; } // derelictship, alienartifact, derelictresearchstation, abandonedship, stasispod, derelictspacestation

        [JsonProperty("cooperativeObjectiveType")]
        public string CooperativeObjectiveType { get; set; } // CommodityDelivery, SectorSurvey, AnomalyInvestigation

        [JsonProperty("cooperativeTargetAmount")]
        public int? CooperativeTargetAmount { get; set; }

        [JsonProperty("corporationId")]
        public long? CorporationId { get; set; }
    }

    public class DirectorWorldSnapshot
    {
        public GalaxySummaryDto Galaxy { get; set; } = new GalaxySummaryDto();
        public ActivitySummaryDto Activity { get; set; } = new ActivitySummaryDto();
        public List<EconomyAnomalyDto> EconomyAnomalies { get; set; } = new List<EconomyAnomalyDto>();
        public List<EligibleDirectorPortDto> EligiblePorts { get; set; } = new List<EligibleDirectorPortDto>();
        public List<ExplorationCandidateDto> ExplorationCandidates { get; set; } = new List<ExplorationCandidateDto>();
        public List<NotableNpcDto> NotableNpcs { get; set; } = new List<NotableNpcDto>();
        public List<ActiveDirectorEventDto> ActiveStorylinesAndEvents { get; set; } = new List<ActiveDirectorEventDto>();
        public RecentHistoryDto RecentHistory { get; set; } = new RecentHistoryDto();
        public DirectorOuterRimStatusDto OuterRim { get; set; } = new DirectorOuterRimStatusDto();
        public DirectorBudgetDto Budgets { get; set; } = new DirectorBudgetDto();
        public List<EligibleDirectorCorporationDto> EligibleCorporations { get; set; } = new List<EligibleDirectorCorporationDto>();
    }

    public class GalaxySummaryDto
    {
        public long GalaxyId { get; set; }
        public string GalaxyName { get; set; } = "";
        public double Age { get; set; }
        public int SectorCount { get; set; }
        public double DiscoveredPercentage { get; set; }
        public int TotalPorts { get; set; }
        public int TotalPlanets { get; set; }
        public DateTime CurrentCycleTimeLocal { get; set; }
        public DateTime LastExturnTimeUtc { get; set; }
        public DateTime? PreviousDirectorRunTimeUtc { get; set; }
    }

    public class ActivitySummaryDto
    {
        public int ActivePlayersCount24h { get; set; }
        public int RecentDirectorSectorsVisitedCount { get; set; }
        public int RecentPvEKillsCount { get; set; }
        public int RecentColonizationsCount { get; set; }
        public int RecentTradesCount { get; set; }
        public List<string> RecentNotableLogs { get; set; } = new List<string>();
    }

    public class EconomyAnomalyDto
    {
        public long PortId { get; set; }
        public string PortName { get; set; } = "";
        public int SectorNumber { get; set; }
        public string Commodity { get; set; } = "";
        public int CurrentStock { get; set; }
        public int Capacity { get; set; }
        public double StockPercentage { get; set; }
        public string Condition { get; set; } = ""; // Depleted, Overflowing
    }

    public class ExplorationCandidateDto
    {
        public int SectorNumber { get; set; }
        public int Ring { get; set; }
        public string Description { get; set; } = "";
    }

    public class EligibleDirectorPortDto
    {
        public long PortId { get; set; }
        public string PortName { get; set; } = "";
        public int SectorNumber { get; set; }
        public bool CanIssueContracts { get; set; }
        public List<string> TradableCommodities { get; set; } = new List<string>();
    }

    public class EligibleDirectorCorporationDto
    {
        public long CorporationId { get; set; }
        public string CorporationName { get; set; } = "";
    }

    public class NotableNpcDto
    {
        public string Name { get; set; } = "";
        public string ShipName { get; set; } = "";
        public string Faction { get; set; } = "";
        public int SectorNumber { get; set; }
        public List<string> NarrativeMemories { get; set; } = new List<string>();
    }

    public class ActiveDirectorEventDto
    {
        public long EventId { get; set; }
        public string StorylineId { get; set; } = "";
        public string Title { get; set; } = "";
        public string ActionType { get; set; } = "";
        public string Status { get; set; } = "";
        public string Phase { get; set; } = "Active";
        public string Visibility { get; set; } = "Public";
        public string PublicClue { get; set; } = "";
        public bool IsMajorEvent { get; set; }
        public string CooperativeObjectiveType { get; set; } = "";
        public int? CooperativeTargetAmount { get; set; }
        public int CooperativeCurrentAmount { get; set; }
        public long? CorporationID { get; set; }
        public long? ParentEventId { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string AssociatedNpc { get; set; } = "";
        public int? AssociatedSector { get; set; }
        public long? AssociatedPortId { get; set; }
        public string AssociatedCommodity { get; set; } = "";
        public string AssociatedDiscoveryType { get; set; } = "";
        public long? AssociatedContractId { get; set; }
        public string UnderlyingState { get; set; } = "";
        public double RemainingHours { get; set; }
        public bool PlayerInteracted { get; set; }
        public string InteractionSummary { get; set; } = "No recorded player interaction.";
        public int VisitorCount { get; set; }
        public int InvestigationCount { get; set; }
        public int ContractAcceptanceCount { get; set; }
        public int ObjectiveProgress { get; set; }
        public int ObjectiveRequired { get; set; }
        public int PlayerTradeCount { get; set; }
        public int PlayerTradeQuantity { get; set; }
        public int AutomatedTradeCount { get; set; }
        public int AutomatedTradeQuantity { get; set; }
        public int InitialCommodityStock { get; set; }
        public int CurrentCommodityStock { get; set; }
    }

    public class RecentHistoryDto
    {
        public List<string> RecentEventTypes { get; set; } = new List<string>();
        public List<string> RecentNpcs { get; set; } = new List<string>();
        public List<int> RecentSectors { get; set; } = new List<int>();
        public List<string> RecentCommodities { get; set; } = new List<string>();
        public List<string> RecentHeadlines { get; set; } = new List<string>();
        public List<string> NpcsOnCooldown { get; set; } = new List<string>();
        public List<int> SectorsOnCooldown { get; set; } = new List<int>();
        public bool IsMajorEventActive { get; set; }
        public DateTime? LastMajorEventCompletedAtUtc { get; set; }
        public double DaysSinceLastMajorEvent { get; set; } = 999;
    }

    public class DirectorBudgetDto
    {
        public int MajorStorylineSlotsAvailable { get; set; } = 1;
        public int RegionalMediumEventSlotsAvailable { get; set; } = 3;
        public int MinorEventSlotsAvailable { get; set; } = 5;
        public int ContractSlotsAvailable { get; set; } = 2;
        public int DiscoverySlotsAvailable { get; set; } = 2;
        public int MarketEventSlotsAvailable { get; set; } = 2;
        public int OuterRimRegionSlotsAvailable { get; set; }
        public int NarrativeSignalSlotsAvailable { get; set; } = 4;
        public int MaxDecisionsPerCycle { get; set; } = 4;

        [JsonIgnore]
        public int MajorEventSlotsAvailable
        {
            get => MajorStorylineSlotsAvailable;
            set => MajorStorylineSlotsAvailable = value;
        }
    }

    public class DirectorOuterRimStatusDto
    {
        public bool CanSchedule { get; set; }
        public bool HasQueuedRegion { get; set; }
        public bool HasActiveRegion { get; set; }
        public string CurrentRegionName { get; set; } = "";
        public string CurrentTheme { get; set; } = "";
        public DateTime? ExpiresAtUtc { get; set; }
        public DateTime? NextAvailableAtUtc { get; set; }
    }

    public class DirectorExecutionResult
    {
        public bool Success { get; set; }
        public string Status { get; set; } = "Success"; // Success, NoAction, Skipped, DryRun, Failed
        public long GalaxyId { get; set; }
        public long CycleId { get; set; }
        public long? EventId { get; set; }
        public string ActionType { get; set; } = "";
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public List<string> ValidationWarnings { get; set; } = new List<string>();
    }

    public class GalaxyPulseItemDto
    {
        [JsonProperty("eventId")]
        public long EventId { get; set; }
        [JsonProperty("storylineId")]
        public string StorylineId { get; set; } = "";
        [JsonProperty("title")]
        public string Title { get; set; } = "";
        [JsonProperty("category")]
        public string Category { get; set; } = "";
        [JsonProperty("phase")]
        public string Phase { get; set; } = "Active";
        [JsonProperty("narrative")]
        public string Narrative { get; set; } = "";
        [JsonProperty("locationDisplay")]
        public string LocationDisplay { get; set; } = "";
        [JsonProperty("sectorNumber")]
        public int? SectorNumber { get; set; } // Null if Regional/Hidden and not yet discovered
        [JsonProperty("portId")]
        public long? PortId { get; set; }
        [JsonProperty("portName")]
        public string PortName { get; set; } = "";
        [JsonProperty("commodity")]
        public string Commodity { get; set; } = "";
        [JsonProperty("priceModifierPct")]
        public int? PriceModifierPct { get; set; }
        [JsonProperty("remainingHours")]
        public double RemainingHours { get; set; }
        [JsonProperty("expiresAtUtc")]
        public DateTime ExpiresAtUtc { get; set; }
        [JsonProperty("isMajorEvent")]
        public bool IsMajorEvent { get; set; }
        [JsonProperty("cooperativeProgress")]
        public CooperativeProgressDto CooperativeProgress { get; set; }
        [JsonProperty("isRelevantToPlayer")]
        public bool IsRelevantToPlayer { get; set; }
        [JsonProperty("relevanceReason")]
        public string RelevanceReason { get; set; } = "";
    }

    public class CooperativeProgressDto
    {
        [JsonProperty("objectiveType")]
        public string ObjectiveType { get; set; } = "";
        [JsonProperty("targetAmount")]
        public int TargetAmount { get; set; }
        [JsonProperty("currentAmount")]
        public int CurrentAmount { get; set; }
        [JsonProperty("progressPct")]
        public double ProgressPct => TargetAmount > 0 ? Math.Min(100.0, Math.Round((double)CurrentAmount / TargetAmount * 100.0, 1)) : 0;
        [JsonProperty("unit")]
        public string Unit { get; set; } = "";
    }

    public class SinceYouWereAwaySummaryDto
    {
        [JsonProperty("previousConnectionUtc")]
        public DateTime PreviousConnectionUtc { get; set; }
        [JsonProperty("currentConnectionUtc")]
        public DateTime CurrentConnectionUtc { get; set; }
        [JsonProperty("items")]
        public List<AwaySummaryItemDto> Items { get; set; } = new List<AwaySummaryItemDto>();
        [JsonProperty("totalActiveEvents")]
        public int TotalActiveEvents { get; set; }
    }

    public class AwaySummaryItemDto
    {
        [JsonProperty("eventId")]
        public long EventId { get; set; }
        [JsonProperty("headline")]
        public string Headline { get; set; } = "";
        [JsonProperty("category")]
        public string Category { get; set; } = "";
        [JsonProperty("significance")]
        public string Significance { get; set; } = "General"; // Major, Relevant, General
        [JsonProperty("isRelevantToPlayer")]
        public bool IsRelevantToPlayer { get; set; }
        [JsonProperty("relevanceBadge")]
        public string RelevanceBadge { get; set; } = "";
    }
}
