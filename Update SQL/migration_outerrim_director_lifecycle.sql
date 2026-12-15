-- Director scheduling and Exturn lifecycle for temporary Outer Rim regions.
-- Apply after migration_world_location_phase3_outerrim_research.sql. Safe to rerun.
-- SQL Server is the only supported runtime database; PostgreSQL and SQLite migrations are not applicable.
USE sectorum
GO

IF COL_LENGTH(N'dbo.OuterRimRegion', N'ClosingWarningSentAtUtc') IS NULL
    ALTER TABLE dbo.OuterRimRegion ADD ClosingWarningSentAtUtc DATETIME2 NULL
GO

IF OBJECT_ID(N'dbo.OuterRimDirectorSchedule', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OuterRimDirectorSchedule
    (
        ScheduleID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        DirectorEventID BIGINT NOT NULL,
        Theme NVARCHAR(50) NOT NULL,
        DurationDays TINYINT NOT NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Queued',
        RegionID BIGINT NULL,
        QueuedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        ActivatedAtUtc DATETIME2 NULL,
        ExpiresAtUtc DATETIME2 NULL,
        ClosedAtUtc DATETIME2 NULL,
        CONSTRAINT UX_OuterRimDirectorSchedule_Event UNIQUE (DirectorEventID),
        CONSTRAINT CK_OuterRimDirectorSchedule_Duration CHECK (DurationDays BETWEEN 3 AND 5),
        CONSTRAINT CK_OuterRimDirectorSchedule_Status CHECK (Status IN ('Queued', 'Active', 'Completed', 'Cancelled')),
        CONSTRAINT FK_OuterRimDirectorSchedule_Event FOREIGN KEY (DirectorEventID) REFERENCES dbo.GalaxyDirectorEvent(DirectorEventID),
        CONSTRAINT FK_OuterRimDirectorSchedule_Region FOREIGN KEY (RegionID) REFERENCES dbo.OuterRimRegion(RegionID)
    )
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_OuterRimDirectorSchedule_Galaxy_Open' AND object_id = OBJECT_ID(N'dbo.OuterRimDirectorSchedule'))
    CREATE UNIQUE INDEX UX_OuterRimDirectorSchedule_Galaxy_Open
        ON dbo.OuterRimDirectorSchedule(GalaxyID) WHERE Status IN ('Queued', 'Active')
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimDirectorSchedule_Status' AND object_id = OBJECT_ID(N'dbo.OuterRimDirectorSchedule'))
    CREATE INDEX IDX_OuterRimDirectorSchedule_Status
        ON dbo.OuterRimDirectorSchedule(GalaxyID, Status, QueuedAtUtc)
GO
