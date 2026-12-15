-- Phase 2 Migration: Location Abstraction (WorldLocation)
USE sectorum
GO

-- 1. Add Location columns to dbo.Player
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Player]') AND name = 'LocationType')
    ALTER TABLE dbo.Player ADD LocationType NVARCHAR(20) NOT NULL DEFAULT 'Core';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Player]') AND name = 'CurrentOuterRimRegionID')
    ALTER TABLE dbo.Player ADD CurrentOuterRimRegionID BIGINT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Player]') AND name = 'CurrentOuterRimSectorNumber')
    ALTER TABLE dbo.Player ADD CurrentOuterRimSectorNumber INT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Player]') AND name = 'LastLocationType')
    ALTER TABLE dbo.Player ADD LastLocationType NVARCHAR(20) NOT NULL DEFAULT 'Core';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Player]') AND name = 'LastOuterRimRegionID')
    ALTER TABLE dbo.Player ADD LastOuterRimRegionID BIGINT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Player]') AND name = 'LastOuterRimSectorNumber')
    ALTER TABLE dbo.Player ADD LastOuterRimSectorNumber INT NULL;
GO

-- Allow NULLs in existing SectorNumber columns
IF COLUMNPROPERTY(OBJECT_ID('dbo.Player'), 'CurrentSectorNumber', 'AllowsNull') = 0
    ALTER TABLE dbo.Player ALTER COLUMN CurrentSectorNumber INT NULL;
IF COLUMNPROPERTY(OBJECT_ID('dbo.Player'), 'LastSectorNumber', 'AllowsNull') = 0
    ALTER TABLE dbo.Player ALTER COLUMN LastSectorNumber INT NULL;
GO

-- Add Constraints to dbo.Player
IF NOT EXISTS (SELECT * FROM sys.check_constraints WHERE name = 'CHK_Player_CurrentLocation' AND parent_object_id = OBJECT_ID('dbo.Player'))
BEGIN
    ALTER TABLE dbo.Player ADD CONSTRAINT CHK_Player_CurrentLocation CHECK (
        (LocationType = 'Core' AND CurrentSectorNumber IS NOT NULL AND CurrentOuterRimRegionID IS NULL AND CurrentOuterRimSectorNumber IS NULL) OR
        (LocationType = 'OuterRim' AND CurrentSectorNumber IS NULL AND CurrentOuterRimRegionID IS NOT NULL AND CurrentOuterRimSectorNumber IS NOT NULL)
    );
END
IF NOT EXISTS (SELECT * FROM sys.check_constraints WHERE name = 'CHK_Player_LastLocation' AND parent_object_id = OBJECT_ID('dbo.Player'))
BEGIN
    ALTER TABLE dbo.Player ADD CONSTRAINT CHK_Player_LastLocation CHECK (
        (LastLocationType = 'Core' AND LastSectorNumber IS NOT NULL AND LastOuterRimRegionID IS NULL AND LastOuterRimSectorNumber IS NULL) OR
        (LastLocationType = 'OuterRim' AND LastSectorNumber IS NULL AND LastOuterRimRegionID IS NOT NULL AND LastOuterRimSectorNumber IS NOT NULL)
    );
END
GO

-- 2. Add Location columns to dbo.Ship
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ship]') AND name = 'LocationType')
    ALTER TABLE dbo.Ship ADD LocationType NVARCHAR(20) NOT NULL DEFAULT 'Core';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ship]') AND name = 'CurrentOuterRimRegionID')
    ALTER TABLE dbo.Ship ADD CurrentOuterRimRegionID BIGINT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ship]') AND name = 'CurrentOuterRimSectorNumber')
    ALTER TABLE dbo.Ship ADD CurrentOuterRimSectorNumber INT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ship]') AND name = 'LastLocationType')
    ALTER TABLE dbo.Ship ADD LastLocationType NVARCHAR(20) NOT NULL DEFAULT 'Core';
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ship]') AND name = 'LastOuterRimRegionID')
    ALTER TABLE dbo.Ship ADD LastOuterRimRegionID BIGINT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ship]') AND name = 'LastOuterRimSectorNumber')
    ALTER TABLE dbo.Ship ADD LastOuterRimSectorNumber INT NULL;
GO

-- Allow NULLs in existing SectorNumber columns
IF COLUMNPROPERTY(OBJECT_ID('dbo.Ship'), 'CurrentSectorNumber', 'AllowsNull') = 0
    ALTER TABLE dbo.Ship ALTER COLUMN CurrentSectorNumber INT NULL;
IF COLUMNPROPERTY(OBJECT_ID('dbo.Ship'), 'LastSectorNumber', 'AllowsNull') = 0
    ALTER TABLE dbo.Ship ALTER COLUMN LastSectorNumber INT NULL;
GO

-- Add Constraints to dbo.Ship
IF NOT EXISTS (SELECT * FROM sys.check_constraints WHERE name = 'CHK_Ship_CurrentLocation' AND parent_object_id = OBJECT_ID('dbo.Ship'))
BEGIN
    ALTER TABLE dbo.Ship ADD CONSTRAINT CHK_Ship_CurrentLocation CHECK (
        (LocationType = 'Core' AND CurrentSectorNumber IS NOT NULL AND CurrentOuterRimRegionID IS NULL AND CurrentOuterRimSectorNumber IS NULL) OR
        (LocationType = 'OuterRim' AND CurrentSectorNumber IS NULL AND CurrentOuterRimRegionID IS NOT NULL AND CurrentOuterRimSectorNumber IS NOT NULL)
    );
END
IF NOT EXISTS (SELECT * FROM sys.check_constraints WHERE name = 'CHK_Ship_LastLocation' AND parent_object_id = OBJECT_ID('dbo.Ship'))
BEGIN
    ALTER TABLE dbo.Ship ADD CONSTRAINT CHK_Ship_LastLocation CHECK (
        (LastLocationType = 'Core' AND LastSectorNumber IS NOT NULL AND LastOuterRimRegionID IS NULL AND LastOuterRimSectorNumber IS NULL) OR
        (LastLocationType = 'OuterRim' AND LastSectorNumber IS NULL AND LastOuterRimRegionID IS NOT NULL AND LastOuterRimSectorNumber IS NOT NULL)
    );
END
GO
