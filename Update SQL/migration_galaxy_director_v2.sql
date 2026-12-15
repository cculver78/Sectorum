-- Galaxy Director V2 schema expansion migration
-- Supported runtime: Microsoft SQL Server only (run in SSMS against sectorum).
-- This migration is idempotent.

USE sectorum;
GO

-- 1. Drop the existing cycle FK before altering CycleID nullability.
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_GalaxyDirectorEvent_Cycle' AND parent_object_id = OBJECT_ID('dbo.GalaxyDirectorEvent'))
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent DROP CONSTRAINT FK_GalaxyDirectorEvent_Cycle;
END
GO

-- 2. Allow NULL so audit pruning can set CycleID to NULL via FK ON DELETE SET NULL.
IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'CycleID') IS NOT NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ALTER COLUMN CycleID BIGINT NULL;
END
GO

-- 3. Add V2 columns to GalaxyDirectorEvent if missing
IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'Phase') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD Phase NVARCHAR(50) NOT NULL
        CONSTRAINT DF_GalaxyDirectorEvent_Phase DEFAULT 'Active' WITH VALUES;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'Visibility') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD Visibility NVARCHAR(50) NOT NULL
        CONSTRAINT DF_GalaxyDirectorEvent_Visibility DEFAULT 'Public' WITH VALUES;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'PublicClue') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD PublicClue NVARCHAR(500) NULL;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'IsMajorEvent') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD IsMajorEvent BIT NOT NULL
        CONSTRAINT DF_GalaxyDirectorEvent_IsMajor DEFAULT 0 WITH VALUES;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'CooperativeObjectiveType') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CooperativeObjectiveType NVARCHAR(50) NULL;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'CooperativeTargetAmount') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CooperativeTargetAmount INT NULL;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'CooperativeCurrentAmount') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CooperativeCurrentAmount INT NOT NULL
        CONSTRAINT DF_GalaxyDirectorEvent_CoopCurrent DEFAULT 0 WITH VALUES;
END
GO

IF COL_LENGTH('dbo.GalaxyDirectorEvent', 'CorporationID') IS NULL
BEGIN
    ALTER TABLE dbo.GalaxyDirectorEvent ADD CorporationID BIGINT NULL;
END
GO

-- 4. Recreate FK_GalaxyDirectorEvent_Cycle with ON DELETE SET NULL.
ALTER TABLE dbo.GalaxyDirectorEvent ADD CONSTRAINT FK_GalaxyDirectorEvent_Cycle
    FOREIGN KEY (CycleID) REFERENCES dbo.GalaxyDirectorCycle(CycleID) ON DELETE SET NULL;
GO

-- 5. Add V2 indexes to GalaxyDirectorEvent
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorEvent_Visibility' AND object_id = OBJECT_ID('dbo.GalaxyDirectorEvent'))
BEGIN
    CREATE INDEX IDX_GalaxyDirectorEvent_Visibility ON dbo.GalaxyDirectorEvent(GalaxyID, Visibility, Status, ExpiresAtUtc);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorEvent_Major' AND object_id = OBJECT_ID('dbo.GalaxyDirectorEvent'))
BEGIN
    CREATE INDEX IDX_GalaxyDirectorEvent_Major ON dbo.GalaxyDirectorEvent(GalaxyID, IsMajorEvent, Status);
END
GO

-- 6. Add connection tracking columns to Player table
IF COL_LENGTH('dbo.Player', 'LastConnectionUtc') IS NULL
BEGIN
    ALTER TABLE dbo.Player ADD LastConnectionUtc DATETIME NULL;
END
GO

IF COL_LENGTH('dbo.Player', 'PreviousConnectionUtc') IS NULL
BEGIN
    ALTER TABLE dbo.Player ADD PreviousConnectionUtc DATETIME NULL;
END
GO

-- 7. Create GalaxyDirectorNpcMemory table
IF OBJECT_ID('dbo.GalaxyDirectorNpcMemory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GalaxyDirectorNpcMemory
    (
        MemoryID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        NpcName NVARCHAR(100) NOT NULL,
        FactText NVARCHAR(500) NOT NULL,
        DirectorEventID BIGINT NULL,
        StorylineID NVARCHAR(100) NULL,
        CreatedAtUtc DATETIME NOT NULL CONSTRAINT DF_GalaxyDirectorNpcMemory_CreatedAtUtc DEFAULT GETUTCDATE(),
        CONSTRAINT FK_GalaxyDirectorNpcMemory_Event FOREIGN KEY (DirectorEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID) ON DELETE SET NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorNpcMemory_Npc' AND object_id = OBJECT_ID('dbo.GalaxyDirectorNpcMemory'))
BEGIN
    CREATE INDEX IDX_GalaxyDirectorNpcMemory_Npc ON dbo.GalaxyDirectorNpcMemory(GalaxyID, NpcName, CreatedAtUtc DESC);
END
GO

-- 8. Create GalaxyDirectorCooperativeContribution table with strict uniqueness
IF OBJECT_ID('dbo.GalaxyDirectorCooperativeContribution', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GalaxyDirectorCooperativeContribution
    (
        ContributionID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        DirectorEventID BIGINT NOT NULL,
        GalaxyID BIGINT NOT NULL,
        PlayerID BIGINT NOT NULL,
        SourceType NVARCHAR(50) NOT NULL,
        SourceID NVARCHAR(100) NOT NULL,
        Amount INT NOT NULL,
        ContributedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_GalaxyDirectorCoop_ContributedAtUtc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_GalaxyDirectorCoop_Event FOREIGN KEY (DirectorEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID) ON DELETE CASCADE,
        CONSTRAINT UX_GalaxyDirectorCoop_Source UNIQUE (DirectorEventID, SourceType, SourceID)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_GalaxyDirectorCoop_Player' AND object_id = OBJECT_ID('dbo.GalaxyDirectorCooperativeContribution'))
BEGIN
    CREATE INDEX IDX_GalaxyDirectorCoop_Player ON dbo.GalaxyDirectorCooperativeContribution(DirectorEventID, PlayerID);
END
GO
