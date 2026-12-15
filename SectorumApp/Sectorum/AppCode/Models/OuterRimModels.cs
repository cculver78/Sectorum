using System;
using System.Collections.Generic;
using Sectorum.Models;
using Newtonsoft.Json;

namespace Sectorum.Models
{
    public class OuterRimRegion
    {
        public long RegionID { get; set; }
        public long GalaxyID { get; set; }
        public long? DirectorEventID { get; set; }
        public string RegionName { get; set; }
        public string Theme { get; set; } // Ruins, Nebular, Biohazard, MachineGraveyard
        public string Status { get; set; } = "Active"; // Dormant, Signal, Active, Collapsing, Collapsed
        public int AnchorCoreSectorNumber { get; set; } = 1;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAtUtc { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }
        public DateTime? ClosingWarningSentAtUtc { get; set; }
        public string MetadataJson { get; set; }
    }

    public class OuterRimSector
    {
        public long OuterRimSectorID { get; set; }
        public long RegionID { get; set; }
        public long GalaxyID { get; set; }
        public int LocalSectorNumber { get; set; }
        public int Col { get; set; }
        public int Row { get; set; }
        public string SectorName { get; set; }
        public int SectorType { get; set; }
        public double NavHaz { get; set; } = 0.0;
        public string HazardType { get; set; } // Radiation, GravShear, IonStorm, HullStress
        public int HazardSeverity { get; set; } = 0;
        public bool HasRuins { get; set; } = false;
        public bool HasDerelict { get; set; } = false;
        public bool HasOutpost { get; set; } = false;
        public int SurveyTier { get; set; }
    }

    public class OuterRimWarp
    {
        public long OuterRimWarpID { get; set; }
        public long RegionID { get; set; }
        public long GalaxyID { get; set; }
        public long FromOuterRimSectorID { get; set; }
        public long ToOuterRimSectorID { get; set; }
        public int FromLocalSectorNumber { get; set; }
        public int ToLocalSectorNumber { get; set; }
        public int WarpType { get; set; } = 1; // Standard, Unstable, OneWay, ResearchGated
        public string RequiredResearchKey { get; set; }
    }

    public class OuterRimGateway
    {
        public long GatewayID { get; set; }
        public long RegionID { get; set; }
        public long GalaxyID { get; set; }
        public int CoreSectorNumber { get; set; }
        public int EntryLocalSectorNumber { get; set; }
        public string GatewayType { get; set; } = "StableRelay"; // StableRelay, UnstableWormhole, OneWayRift, AncientJumpGate, EmergencyCorridor
        public int StabilityPct { get; set; } = 100;
        public int GatewayStabilityHours { get; set; } = 48;
        public bool IsActive { get; set; } = true;
        public int PassageCount { get; set; } = 0;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAtUtc { get; set; }
    }

    public class OuterRimSurvey
    {
        public long SurveyID { get; set; }
        public long GalaxyID { get; set; }
        public long RegionID { get; set; }
        public int LocalSectorNumber { get; set; }
        public long PlayerID { get; set; }
        public int SurveyTier { get; set; } = 1; // 0=Unknown, 1=Detected, 2=Surveyed, 3=Mapped, 4=Analyzed
        public DateTime SurveyedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class OuterRimMapData
    {
        public List<OuterRimSector> Sectors { get; set; } = new List<OuterRimSector>();
        public List<OuterRimMapWarp> Warps { get; set; } = new List<OuterRimMapWarp>();
    }

    public class OuterRimMapWarp
    {
        public int FromSector { get; set; }
        public int ToSector { get; set; }
        public bool IsOneWay { get; set; }
    }
}
