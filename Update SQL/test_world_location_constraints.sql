-- ==============================================================================
-- Test Script: Verify Ship world-location CHECK constraints
-- Execute this against a disposable test database after migration_world_location_phase2.sql.
-- ==============================================================================
USE sectorum;
GO

IF OBJECT_ID('tempdb..#InsertWorldLocationTestShip') IS NOT NULL
    DROP PROCEDURE #InsertWorldLocationTestShip;
GO

CREATE PROCEDURE #InsertWorldLocationTestShip
    @ShipName NVARCHAR(100),
    @LocationType NVARCHAR(20),
    @CurrentSectorNumber INT,
    @CurrentOuterRimRegionID BIGINT,
    @CurrentOuterRimSectorNumber INT
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO sectorum.dbo.Ship (
        GalaxyID, OwningPlayerID, OwningCorporationID, ShipClassKey, ShipMake, ShipName,
        LocationType, CurrentSectorNumber, CurrentOuterRimRegionID, CurrentOuterRimSectorNumber,
        LastLocationType, LastSectorNumber, LastOuterRimRegionID, LastOuterRimSectorNumber,
        SectorEntryStatus, TotalHolds, Fighters, Shields, CurrentPortID, DockDate,
        FailedOfferPortID, FailedOfferCount, PortCount, CurrentPlanetID, LandingCount, KillCount,
        FuelHolds, OrganicsHolds, EquipmentHolds, ColonistHolds, Credits, TrackerAttached,
        TrackerOwningPlayerID, TrackerOwningCorporationID, Cloaked, DaysCloaked, FreeNameChangeUsed,
        Piloted, Password, TowingShipID, BeingTowedByShipID, Disabled, CreatedDate, UpdatedDate,
        Active, OriginalOwnerName, TradeRouteGoodsAllocation, TradeRoutePath, TradeRouteName,
        LastRouteResult, LastRouteEarnings, StealthModeEnabled, HasAlienTradeGood, ColonyRouteName,
        ColonyRoutePath, ColonyRoutePlanetID, LastColonyRouteResult, LastColonyRouteColonists
    )
    VALUES (
        1, 1, 0, N'TestClass', 0, @ShipName,
        @LocationType, @CurrentSectorNumber, @CurrentOuterRimRegionID, @CurrentOuterRimSectorNumber,
        N'Core', 1, NULL, NULL,
        0, 0, 0, 0, 0, GETUTCDATE(),
        0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0,
        0, N'', 0, 0, 0, GETUTCDATE(), GETUTCDATE(),
        1, N'', N'', N'', N'',
        N'', 0, 0, 0, N'',
        N'', 0, N'', 0
    );
END;
GO

SET NOCOUNT ON;
DECLARE @Errors INT = 0;
DECLARE @RunTag NVARCHAR(36) = CONVERT(NVARCHAR(36), NEWID());
DECLARE @CoreShipName NVARCHAR(100) = N'WorldLocation Core ' + @RunTag;
DECLARE @OuterRimShipName NVARCHAR(100) = N'WorldLocation Outer Rim ' + @RunTag;
DECLARE @MixedShipName NVARCHAR(100) = N'WorldLocation Mixed ' + @RunTag;
DECLARE @IncompleteShipName NVARCHAR(100) = N'WorldLocation Incomplete ' + @RunTag;

PRINT '---------------------------------------------------';
PRINT 'Test 1: Valid Core State (Should Succeed)';
BEGIN TRY
    EXEC #InsertWorldLocationTestShip
        @ShipName = @CoreShipName,
        @LocationType = N'Core',
        @CurrentSectorNumber = 123,
        @CurrentOuterRimRegionID = NULL,
        @CurrentOuterRimSectorNumber = NULL;
    PRINT '[PASS] Valid Core state accepted.';
END TRY
BEGIN CATCH
    PRINT '[FAIL] Valid Core state rejected! Error: ' + ERROR_MESSAGE();
    SET @Errors = @Errors + 1;
END CATCH

PRINT '---------------------------------------------------';
PRINT 'Test 2: Valid Outer Rim State (Should Succeed)';
BEGIN TRY
    EXEC #InsertWorldLocationTestShip
        @ShipName = @OuterRimShipName,
        @LocationType = N'OuterRim',
        @CurrentSectorNumber = NULL,
        @CurrentOuterRimRegionID = 999,
        @CurrentOuterRimSectorNumber = 5;
    PRINT '[PASS] Valid Outer Rim state accepted.';
END TRY
BEGIN CATCH
    PRINT '[FAIL] Valid Outer Rim state rejected! Error: ' + ERROR_MESSAGE();
    SET @Errors = @Errors + 1;
END CATCH

PRINT '---------------------------------------------------';
PRINT 'Test 3: Mixed Core + Outer Rim State (Should Fail)';
BEGIN TRY
    EXEC #InsertWorldLocationTestShip
        @ShipName = @MixedShipName,
        @LocationType = N'Core',
        @CurrentSectorNumber = 123,
        @CurrentOuterRimRegionID = 999,
        @CurrentOuterRimSectorNumber = NULL;
    PRINT '[FAIL] Mixed state accepted when it should have failed!';
    SET @Errors = @Errors + 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() = 547 AND ERROR_MESSAGE() LIKE '%CHK_Ship_CurrentLocation%'
        PRINT '[PASS] Mixed state correctly rejected by CHK_Ship_CurrentLocation.';
    ELSE
    BEGIN
        PRINT '[FAIL] Mixed state failed for an unexpected reason: ' + ERROR_MESSAGE();
        SET @Errors = @Errors + 1;
    END
END CATCH

PRINT '---------------------------------------------------';
PRINT 'Test 4: Incomplete Outer Rim State (Should Fail)';
BEGIN TRY
    EXEC #InsertWorldLocationTestShip
        @ShipName = @IncompleteShipName,
        @LocationType = N'OuterRim',
        @CurrentSectorNumber = NULL,
        @CurrentOuterRimRegionID = 999,
        @CurrentOuterRimSectorNumber = NULL;
    PRINT '[FAIL] Incomplete Outer Rim state accepted when it should have failed!';
    SET @Errors = @Errors + 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() = 547 AND ERROR_MESSAGE() LIKE '%CHK_Ship_CurrentLocation%'
        PRINT '[PASS] Incomplete Outer Rim state correctly rejected by CHK_Ship_CurrentLocation.';
    ELSE
    BEGIN
        PRINT '[FAIL] Incomplete Outer Rim state failed for an unexpected reason: ' + ERROR_MESSAGE();
        SET @Errors = @Errors + 1;
    END
END CATCH

DELETE FROM dbo.Ship
WHERE ShipName IN (@CoreShipName, @OuterRimShipName, @MixedShipName, @IncompleteShipName);

PRINT '---------------------------------------------------';
IF @Errors = 0
    PRINT 'ALL CONSTRAINT TESTS PASSED.';
ELSE
    PRINT 'SOME TESTS FAILED! Errors: ' + CAST(@Errors AS VARCHAR(10));
PRINT '---------------------------------------------------';

DROP PROCEDURE #InsertWorldLocationTestShip;
GO
