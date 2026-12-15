-- Phase 1 Migration: Galaxy Director Multi-Decision & Content Budget Engine
-- SQL Server is Sectorum's only supported runtime database; PostgreSQL and SQLite migrations are not applicable.
USE sectorum
GO

-- 1. Add count columns to GalaxyDirectorCycle. Each column is guarded so an
-- interrupted or repeated migration does not fail on already-applied changes.
IF OBJECT_ID(N'dbo.GalaxyDirectorCycle', N'U') IS NULL
    THROW 50001, 'GalaxyDirectorCycle must exist before the phase 1 migration is applied.', 1;

IF COL_LENGTH(N'dbo.GalaxyDirectorCycle', N'DecisionCount') IS NULL
    ALTER TABLE dbo.GalaxyDirectorCycle ADD DecisionCount INT NOT NULL CONSTRAINT DF_GalaxyDirectorCycle_DecisionCount DEFAULT 1;
IF COL_LENGTH(N'dbo.GalaxyDirectorCycle', N'AcceptedCount') IS NULL
    ALTER TABLE dbo.GalaxyDirectorCycle ADD AcceptedCount INT NOT NULL CONSTRAINT DF_GalaxyDirectorCycle_AcceptedCount DEFAULT 0;
IF COL_LENGTH(N'dbo.GalaxyDirectorCycle', N'RejectedCount') IS NULL
    ALTER TABLE dbo.GalaxyDirectorCycle ADD RejectedCount INT NOT NULL CONSTRAINT DF_GalaxyDirectorCycle_RejectedCount DEFAULT 0;
GO

-- 2. Create GalaxyDirectorDecision audit table
IF OBJECT_ID(N'dbo.GalaxyDirectorDecision', N'U') IS NULL
BEGIN
CREATE TABLE dbo.GalaxyDirectorDecision
(
	DecisionID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	CycleID BIGINT NULL,
	GalaxyID BIGINT NOT NULL,
	DecisionIndex INT NOT NULL,
	ActionType NVARCHAR(50) NOT NULL,
	Category NVARCHAR(50) NOT NULL,
	ProposalJson NVARCHAR(MAX) NULL,
	ValidationStatus NVARCHAR(50) NOT NULL,
	RejectionReason NVARCHAR(1000) NULL,
	CreatedEventID BIGINT NULL,
	CreatedAtUtc DATETIME NOT NULL DEFAULT GETUTCDATE()
)
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_GalaxyDirectorDecision_CycleIdx' AND object_id = OBJECT_ID(N'dbo.GalaxyDirectorDecision'))
    CREATE UNIQUE INDEX UX_GalaxyDirectorDecision_CycleIdx
    ON dbo.GalaxyDirectorDecision(CycleID, DecisionIndex)
    WHERE CycleID IS NOT NULL;
GO
