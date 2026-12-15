-- AI Galaxy Director schema hardening migration
-- Supported runtime: Microsoft SQL Server only (run in SSMS against sectorum).
-- This migration is idempotent. It intentionally stops if existing scheduled
-- cycle rows violate the uniqueness rule; resolve the reported duplicates
-- explicitly before rerunning rather than deleting audit history automatically.

USE sectorum;
GO

IF OBJECT_ID('dbo.GalaxyDirectorCycle', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GalaxyDirectorCycle
    (
        CycleID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        ScheduledCycleTime DATETIME NOT NULL,
        ExecutedAtUtc DATETIME NOT NULL CONSTRAINT DF_GalaxyDirectorCycle_ExecutedAtUtc DEFAULT GETUTCDATE(),
        ExecutionMode NVARCHAR(20) NOT NULL CONSTRAINT DF_GalaxyDirectorCycle_ExecutionMode DEFAULT 'Scheduled',
        Status NVARCHAR(50) NOT NULL,
        ModelProvider NVARCHAR(50) NOT NULL,
        ModelName NVARCHAR(100) NOT NULL,
        SnapshotJson NVARCHAR(MAX) NULL,
        PromptText NVARCHAR(MAX) NULL,
        RawResponse NVARCHAR(MAX) NULL,
        ProposalJson NVARCHAR(MAX) NULL,
        ExecutionResultJson NVARCHAR(MAX) NULL,
        ExecutionDurationMs INT NOT NULL CONSTRAINT DF_GalaxyDirectorCycle_Duration DEFAULT 0,
        ErrorMessage NVARCHAR(1000) NULL
    );
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorCycle', 'ExecutionMode') IS NULL
    ALTER TABLE dbo.GalaxyDirectorCycle ADD ExecutionMode NVARCHAR(20) NOT NULL
        CONSTRAINT DF_GalaxyDirectorCycle_ExecutionMode DEFAULT 'Scheduled' WITH VALUES;
GO

IF EXISTS
(
    SELECT 1 FROM dbo.GalaxyDirectorCycle
    WHERE ExecutionMode = 'Scheduled'
    GROUP BY GalaxyID, ScheduledCycleTime
    HAVING COUNT_BIG(*) > 1
)
    THROW 51000, 'Duplicate scheduled GalaxyDirectorCycle slots exist. Review the audit rows and resolve duplicates before creating the unique index.', 1;
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorCycle_GalaxyTime' AND object_id = OBJECT_ID('dbo.GalaxyDirectorCycle'))
    DROP INDEX IDX_GalaxyDirectorCycle_GalaxyTime ON dbo.GalaxyDirectorCycle;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_GalaxyDirectorCycle_Slot' AND object_id = OBJECT_ID('dbo.GalaxyDirectorCycle'))
    CREATE UNIQUE INDEX UX_GalaxyDirectorCycle_Slot
        ON dbo.GalaxyDirectorCycle(GalaxyID, ScheduledCycleTime)
        WHERE ExecutionMode = 'Scheduled';
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorCycle_Status' AND object_id = OBJECT_ID('dbo.GalaxyDirectorCycle'))
    CREATE INDEX IDX_GalaxyDirectorCycle_Status ON dbo.GalaxyDirectorCycle(GalaxyID, Status);
GO

IF OBJECT_ID('dbo.GalaxyDirectorEvent', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GalaxyDirectorEvent
    (
        DirectorEventID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        CycleID BIGINT NOT NULL,
        ActionType NVARCHAR(50) NOT NULL,
        EventCategory NVARCHAR(50) NOT NULL,
        Status NVARCHAR(50) NOT NULL,
        Title NVARCHAR(200) NOT NULL,
        NarrativeText NVARCHAR(MAX) NOT NULL,
        ParametersJson NVARCHAR(MAX) NOT NULL,
        AssociatedNpcName NVARCHAR(100) NULL,
        AssociatedSectorNumber INT NULL,
        AssociatedDiscoveryType NVARCHAR(50) NULL,
        AssociatedPortID BIGINT NULL,
        AssociatedCommodity NVARCHAR(50) NULL,
        AssociatedContractID BIGINT NULL,
        ParentEventID BIGINT NULL,
        StorylineID NVARCHAR(100) NULL,
        CreatedAtUtc DATETIME NOT NULL CONSTRAINT DF_GalaxyDirectorEvent_CreatedAtUtc DEFAULT GETUTCDATE(),
        ExpiresAtUtc DATETIME NOT NULL,
        CompletedAtUtc DATETIME NULL,
        ResolutionSummary NVARCHAR(1000) NULL
    );
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'AssociatedDiscoveryType') IS NULL
    ALTER TABLE dbo.GalaxyDirectorEvent ADD AssociatedDiscoveryType NVARCHAR(50) NULL;
GO
IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'AssociatedContractID') IS NULL
    ALTER TABLE dbo.GalaxyDirectorEvent ADD AssociatedContractID BIGINT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_GalaxyDirectorEvent_Cycle')
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CONSTRAINT FK_GalaxyDirectorEvent_Cycle
        FOREIGN KEY (CycleID) REFERENCES dbo.GalaxyDirectorCycle(CycleID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_GalaxyDirectorEvent_Parent')
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CONSTRAINT FK_GalaxyDirectorEvent_Parent
        FOREIGN KEY (ParentEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_GalaxyDirectorEvent_Contract')
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CONSTRAINT FK_GalaxyDirectorEvent_Contract
        FOREIGN KEY (AssociatedContractID) REFERENCES dbo.PveContract(ContractID) ON DELETE SET NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorEvent_GalaxyStatus' AND object_id = OBJECT_ID('dbo.GalaxyDirectorEvent'))
    CREATE INDEX IDX_GalaxyDirectorEvent_GalaxyStatus ON dbo.GalaxyDirectorEvent(GalaxyID, Status, ExpiresAtUtc);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorEvent_Storyline' AND object_id = OBJECT_ID('dbo.GalaxyDirectorEvent'))
    CREATE INDEX IDX_GalaxyDirectorEvent_Storyline ON dbo.GalaxyDirectorEvent(GalaxyID, StorylineID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorEvent_Discovery' AND object_id = OBJECT_ID('dbo.GalaxyDirectorEvent'))
    CREATE INDEX IDX_GalaxyDirectorEvent_Discovery ON dbo.GalaxyDirectorEvent(GalaxyID, ActionType, AssociatedSectorNumber, Status, ExpiresAtUtc);
GO

IF OBJECT_ID('dbo.GalaxyDirectorMarketModifier', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GalaxyDirectorMarketModifier
    (
        ModifierID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        DirectorEventID BIGINT NOT NULL,
        PortID BIGINT NOT NULL,
        Commodity NVARCHAR(32) NOT NULL,
        PriceModifierPct INT NOT NULL,
        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_GalaxyDirectorMarketModifier_Status DEFAULT 'Active',
        ExpiresAtUtc DATETIME NOT NULL,
        CreatedAtUtc DATETIME NOT NULL CONSTRAINT DF_GalaxyDirectorMarketModifier_CreatedAtUtc DEFAULT GETUTCDATE(),
        CONSTRAINT CK_GalaxyDirectorMarketModifier_Pct CHECK (PriceModifierPct BETWEEN -30 AND 30 AND PriceModifierPct <> 0),
        CONSTRAINT CK_GalaxyDirectorMarketModifier_Commodity CHECK (Commodity IN ('fuel', 'organics', 'equipment')),
        CONSTRAINT FK_GalaxyDirectorMarketModifier_Event FOREIGN KEY (DirectorEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID)
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_GalaxyDirectorMarketModifier_Pct')
    ALTER TABLE dbo.GalaxyDirectorMarketModifier ADD CONSTRAINT CK_GalaxyDirectorMarketModifier_Pct
        CHECK (PriceModifierPct BETWEEN -30 AND 30 AND PriceModifierPct <> 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_GalaxyDirectorMarketModifier_Commodity')
    ALTER TABLE dbo.GalaxyDirectorMarketModifier ADD CONSTRAINT CK_GalaxyDirectorMarketModifier_Commodity
        CHECK (Commodity IN ('fuel', 'organics', 'equipment'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_GalaxyDirectorMarketModifier_Event')
    ALTER TABLE dbo.GalaxyDirectorMarketModifier ADD CONSTRAINT FK_GalaxyDirectorMarketModifier_Event
        FOREIGN KEY (DirectorEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorMarketModifier_Active' AND object_id = OBJECT_ID('dbo.GalaxyDirectorMarketModifier'))
    CREATE INDEX IDX_GalaxyDirectorMarketModifier_Active ON dbo.GalaxyDirectorMarketModifier(GalaxyID, PortID, Commodity, Status, ExpiresAtUtc);
GO
IF EXISTS
(
    SELECT 1 FROM dbo.GalaxyDirectorMarketModifier WHERE Status = 'Active'
    GROUP BY GalaxyID, PortID, Commodity HAVING COUNT_BIG(*) > 1
)
    THROW 51001, 'Multiple active Galaxy Director modifiers exist for one port commodity. Resolve them before creating the unique active modifier index.', 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_GalaxyDirectorMarketModifier_Active' AND object_id = OBJECT_ID('dbo.GalaxyDirectorMarketModifier'))
    CREATE UNIQUE INDEX UX_GalaxyDirectorMarketModifier_Active
        ON dbo.GalaxyDirectorMarketModifier(GalaxyID, PortID, Commodity)
        WHERE Status = 'Active';
GO

IF OBJECT_ID('dbo.GalaxyDirectorEventInteraction', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GalaxyDirectorEventInteraction
    (
        DirectorEventID BIGINT NOT NULL,
        PlayerID BIGINT NOT NULL,
        InteractionType NVARCHAR(20) NOT NULL,
        CreatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_GalaxyDirectorEventInteraction_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_GalaxyDirectorEventInteraction PRIMARY KEY (DirectorEventID, PlayerID, InteractionType),
        CONSTRAINT CK_GalaxyDirectorEventInteraction_Type CHECK (InteractionType IN ('Visited', 'Investigated')),
        CONSTRAINT FK_GalaxyDirectorEventInteraction_Event FOREIGN KEY (DirectorEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID)
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorEventInteraction_Event' AND object_id = OBJECT_ID('dbo.GalaxyDirectorEventInteraction'))
    CREATE INDEX IDX_GalaxyDirectorEventInteraction_Event ON dbo.GalaxyDirectorEventInteraction(DirectorEventID, InteractionType, CreatedAtUtc);
GO
