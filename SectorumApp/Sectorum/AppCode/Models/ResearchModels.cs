using System;
using System.Collections.Generic;
using Sectorum.Models;
using Newtonsoft.Json;

namespace Sectorum.Models
{
    public class ResearchProject
    {
        public long ProjectID { get; set; }
        public string Category { get; set; } // PropulsionNavigation, Xenotechnology, PlanetaryEngineering, IndustrialEngineering, DefensiveSystems, ScientificResearch
        public string ProjectKey { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string UnlockKey { get; set; }
        public bool IsCorporationProject { get; set; } = false;
        public bool IsGalaxyWide { get; set; } = false;
    }

    public class ResearchProjectDashboardItem : ResearchProject
    {
        public string State { get; set; } = "Locked";
    }

    public class ResearchDashboard
    {
        public List<ResearchProjectDashboardItem> Projects { get; set; } = new List<ResearchProjectDashboardItem>();
        public List<CommanderResearchProgress> Progress { get; set; } = new List<CommanderResearchProgress>();
        public List<ResearchRequirementDashboardItem> Requirements { get; set; } = new List<ResearchRequirementDashboardItem>();
    }

    public class ResearchProjectRequirement
    {
        public long RequirementID { get; set; }
        public long ProjectID { get; set; }
        public string RequirementType { get; set; } // SurveyOuterRimSectors, RecoverArtifact, AlienContact, DeliverCommodity, AnalyzeAnomaly
        public int TargetAmount { get; set; } = 1;
        public string TargetEntityKey { get; set; }
        public string ParametersJson { get; set; }
    }

    public class CommanderResearchProgress
    {
        public long ProgressID { get; set; }
        public long PlayerID { get; set; }
        public long GalaxyID { get; set; }
        public long ProjectID { get; set; }
        public string Status { get; set; } = "InProgress"; // Locked, Eligible, InProgress, Completed
        public DateTime? CompletedAtUtc { get; set; }
    }

    public class CommanderResearchRequirementProgress
    {
        public long ProgressReqID { get; set; }
        public long GalaxyID { get; set; }
        public long PlayerID { get; set; }
        public long RequirementID { get; set; }
        public int CurrentAmount { get; set; } = 0;
        public bool IsSatisfied { get; set; } = false;
        public DateTime LastUpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class ResearchRequirementDashboardItem : CommanderResearchRequirementProgress
    {
        public long ProjectID { get; set; }
        public string RequirementType { get; set; }
        public int TargetAmount { get; set; }
    }

    public class CorporationResearchProgress
    {
        public long CorpProgressID { get; set; }
        public long CorporationID { get; set; }
        public long GalaxyID { get; set; }
        public long ProjectID { get; set; }
        public string Status { get; set; } = "InProgress";
        public string ProgressJson { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
    }

    public class ResearchFacility
    {
        public long FacilityID { get; set; }
        public long GalaxyID { get; set; }
        public long PlanetID { get; set; }
        public long OwningPlayerID { get; set; }
        public long OwningCorporationID { get; set; } = 0;
        public string FacilityType { get; set; } = "Laboratory"; // Laboratory, XenologyLab, PropulsionBay
        public int FacilityLevel { get; set; } = 1;
        public bool IsUpgrading { get; set; } = false;
        public DateTime? UpgradeEndsAtUtc { get; set; }
        public long? ActiveProjectID { get; set; }
        public int ProcessedDataUnits { get; set; } = 0;
        public int ArtifactStorageCapacity { get; set; } = 5;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
