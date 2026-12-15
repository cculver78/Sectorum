-- ============================================================================
-- SQL Migration: Galaxy-Scoped Custom Corporation Logo ($0.99)
-- Target Engine: Microsoft SQL Server (SSMS)
--
-- Adds GalaxyCosmeticEntitlement, PlayerCorporationLogoProfile, LogoFileMigrationQueue,
-- adds GalaxyID and PlayerID columns to UserCorporationLogo / ModerationLog,
-- adds CustomLogoID to Corporation, updates unique indexes,
-- and safely migrates legacy logos by cloning records for multi-galaxy corporation assignments.
-- The application runtime uses SQL Server through System.Data.SqlClient; PostgreSQL and SQLite are not supported runtime engines.
-- ============================================================================

-- 1. Create GalaxyCosmeticEntitlement table and indexes
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyCosmeticEntitlement' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyCosmeticEntitlement (
        GalaxyCosmeticEntitlementID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserID BIGINT NOT NULL,
        GalaxyID BIGINT NOT NULL,
        CosmeticKey VARCHAR(64) NOT NULL,
        Source VARCHAR(64) NOT NULL,
        StripeCustomerID VARCHAR(128) NULL,
        StripeCheckoutSessionID VARCHAR(128) NULL,
        StripePaymentIntentID VARCHAR(128) NULL,
        Status VARCHAR(32) NOT NULL,
        PurchaseDate DATETIME NOT NULL DEFAULT GETDATE(),
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE UNIQUE INDEX UX_GalaxyCosmeticEntitlement_User_Galaxy_Key 
    ON dbo.GalaxyCosmeticEntitlement(UserID, GalaxyID, CosmeticKey);

    CREATE INDEX IDX_GalaxyCosmeticEntitlement_User 
    ON dbo.GalaxyCosmeticEntitlement(UserID, CosmeticKey);

    CREATE INDEX IDX_GalaxyCosmeticEntitlement_PaymentIntent
    ON dbo.GalaxyCosmeticEntitlement(StripePaymentIntentID)
    WHERE StripePaymentIntentID IS NOT NULL;

    CREATE INDEX IDX_GalaxyCosmeticEntitlement_SessionID
    ON dbo.GalaxyCosmeticEntitlement(StripeCheckoutSessionID)
    WHERE StripeCheckoutSessionID IS NOT NULL;
END
GO

-- 2. Create Stored Procedure SaveGalaxyCosmeticEntitlement
IF NOT EXISTS (SELECT * FROM sys.procedures WHERE name = 'SaveGalaxyCosmeticEntitlement' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    EXEC('
    CREATE PROCEDURE dbo.SaveGalaxyCosmeticEntitlement
        @UserID BIGINT,
        @GalaxyID BIGINT,
        @CosmeticKey VARCHAR(64),
        @Source VARCHAR(64),
        @StripeCustomerID VARCHAR(128) = NULL,
        @StripeCheckoutSessionID VARCHAR(128) = NULL,
        @StripePaymentIntentID VARCHAR(128) = NULL,
        @Status VARCHAR(32)
    AS
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.GalaxyCosmeticEntitlement WHERE UserID = @UserID AND GalaxyID = @GalaxyID AND CosmeticKey = @CosmeticKey)
        BEGIN
            UPDATE dbo.GalaxyCosmeticEntitlement SET
                Source = @Source,
                StripeCustomerID = ISNULL(@StripeCustomerID, StripeCustomerID),
                StripeCheckoutSessionID = ISNULL(@StripeCheckoutSessionID, StripeCheckoutSessionID),
                StripePaymentIntentID = ISNULL(@StripePaymentIntentID, StripePaymentIntentID),
                Status = @Status,
                UpdatedDate = GETDATE()
            WHERE UserID = @UserID AND GalaxyID = @GalaxyID AND CosmeticKey = @CosmeticKey;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.GalaxyCosmeticEntitlement (
                UserID, GalaxyID, CosmeticKey, Source, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID, Status, PurchaseDate, UpdatedDate
            )
            VALUES (
                @UserID, @GalaxyID, @CosmeticKey, @Source, @StripeCustomerID, @StripeCheckoutSessionID, @StripePaymentIntentID, @Status, GETDATE(), GETDATE()
            );
        END
    END');
END
GO

-- 3. Create Stored Procedure GetActiveGalaxyCosmeticEntitlement
IF NOT EXISTS (SELECT * FROM sys.procedures WHERE name = 'GetActiveGalaxyCosmeticEntitlement' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    EXEC('
    CREATE PROCEDURE dbo.GetActiveGalaxyCosmeticEntitlement
        @UserID BIGINT,
        @GalaxyID BIGINT,
        @CosmeticKey VARCHAR(64)
    AS
    BEGIN
        SELECT * FROM dbo.GalaxyCosmeticEntitlement
        WHERE UserID = @UserID AND GalaxyID = @GalaxyID AND CosmeticKey = @CosmeticKey AND Status = ''active'';
    END');
END
GO

-- 4. Create PlayerCorporationLogoProfile table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PlayerCorporationLogoProfile' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.PlayerCorporationLogoProfile (
        GalaxyID BIGINT NOT NULL,
        PlayerID BIGINT NOT NULL,
        UserID BIGINT NOT NULL,
        CurrentRevision INT NOT NULL DEFAULT 0,
        EntitlementExpiredDate DATETIME NULL,
        ScheduledDeletionDate DATETIME NULL,
        FilesDeletedDate DATETIME NULL,
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE(),
        PRIMARY KEY (GalaxyID, PlayerID)
    );

    CREATE INDEX IDX_PlayerCorpLogoProfile_Deletion
    ON dbo.PlayerCorporationLogoProfile(ScheduledDeletionDate)
    WHERE ScheduledDeletionDate IS NOT NULL;
END
GO

-- 5. Create LogoFileMigrationQueue table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LogoFileMigrationQueue' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.LogoFileMigrationQueue (
        QueueID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        SourceFileKey VARCHAR(128) NOT NULL,
        TargetFileKey VARCHAR(128) NOT NULL,
        Copied BIT NOT NULL DEFAULT 0,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_LogoFileMigrationQueue_Pending ON dbo.LogoFileMigrationQueue(Copied)
    WHERE Copied = 0;
END
GO

-- 6. Add GalaxyID, PlayerID columns to UserCorporationLogo and UserCorporationLogoModerationLog
IF COL_LENGTH('dbo.UserCorporationLogo', 'GalaxyID') IS NULL
BEGIN
    ALTER TABLE dbo.UserCorporationLogo ADD GalaxyID BIGINT NULL;
END
GO
IF COL_LENGTH('dbo.UserCorporationLogo', 'PlayerID') IS NULL
BEGIN
    ALTER TABLE dbo.UserCorporationLogo ADD PlayerID BIGINT NULL;
END
GO
IF COL_LENGTH('dbo.UserCorporationLogoModerationLog', 'GalaxyID') IS NULL
BEGIN
    ALTER TABLE dbo.UserCorporationLogoModerationLog ADD GalaxyID BIGINT NULL;
END
GO
IF COL_LENGTH('dbo.UserCorporationLogoModerationLog', 'PlayerID') IS NULL
BEGIN
    ALTER TABLE dbo.UserCorporationLogoModerationLog ADD PlayerID BIGINT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_UserCorpLogo_GalaxyPlayer' AND object_id = OBJECT_ID('dbo.UserCorporationLogo'))
BEGIN
    CREATE INDEX IDX_UserCorpLogo_GalaxyPlayer
    ON dbo.UserCorporationLogo(GalaxyID, PlayerID)
    WHERE GalaxyID IS NOT NULL AND PlayerID IS NOT NULL;
END
GO

-- 7. Add CustomLogoID column to Corporation
IF COL_LENGTH('dbo.Corporation', 'CustomLogoID') IS NULL
BEGIN
    ALTER TABLE dbo.Corporation ADD CustomLogoID BIGINT NULL;
END
GO

-- 8. Update Unique Indexes on UserCorporationLogo
IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_UserCorpLogo_Approved' AND object_id = OBJECT_ID('dbo.UserCorporationLogo'))
    DROP INDEX UX_UserCorpLogo_Approved ON dbo.UserCorporationLogo;
GO
IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_UserCorpLogo_Pending' AND object_id = OBJECT_ID('dbo.UserCorporationLogo'))
    DROP INDEX UX_UserCorpLogo_Pending ON dbo.UserCorporationLogo;
GO

CREATE UNIQUE INDEX UX_UserCorpLogo_Approved
ON dbo.UserCorporationLogo(GalaxyID, PlayerID)
WHERE ModerationStatus = 'Approved' AND FileStatus = 'Stored' AND GalaxyID IS NOT NULL AND PlayerID IS NOT NULL;
GO

CREATE UNIQUE INDEX UX_UserCorpLogo_Pending
ON dbo.UserCorporationLogo(GalaxyID, PlayerID)
WHERE ModerationStatus = 'Pending' AND FileStatus = 'Stored' AND GalaxyID IS NOT NULL AND PlayerID IS NOT NULL;
GO

-- 9. Data Migration: Clone multi-galaxy legacy logo records
DECLARE @AppliedAssignments TABLE (
    RowNumber INT IDENTITY(1,1) PRIMARY KEY,
    LegacyLogoID BIGINT,
    UserID BIGINT,
    GalaxyID BIGINT,
    OwningPlayerID BIGINT,
    OriginalFilename NVARCHAR(256),
    MimeType VARCHAR(64),
    ContentHash VARCHAR(128),
    Width INT,
    Height INT,
    FileSize INT,
    SourceFileKey VARCHAR(128),
    NewFileKey VARCHAR(128),
    ModerationStatus VARCHAR(32),
    ReviewDate DATETIME,
    ReviewingAdminID BIGINT,
    ModerationNote NVARCHAR(1000),
    SubmissionDate DATETIME
);

INSERT INTO @AppliedAssignments (
    LegacyLogoID, UserID, GalaxyID, OwningPlayerID,
    OriginalFilename, MimeType, ContentHash, Width, Height, FileSize,
    SourceFileKey, NewFileKey, ModerationStatus, ReviewDate, ReviewingAdminID,
    ModerationNote, SubmissionDate
)
SELECT DISTINCT
    l.LogoID AS LegacyLogoID,
    l.UserID,
    c.GalaxyID,
    c.OwningPlayerID,
    l.OriginalFilename,
    l.MimeType,
    l.ContentHash,
    l.Width,
    l.Height,
    l.FileSize,
    l.FileKey AS SourceFileKey,
    LOWER(REPLACE(CONVERT(VARCHAR(36), NEWID()), '-', '')) AS NewFileKey,
    l.ModerationStatus,
    l.ReviewDate,
    l.ReviewingAdminID,
    l.ModerationNote,
    l.SubmissionDate
FROM dbo.Corporation c
INNER JOIN dbo.UserCorporationLogo l 
    ON l.UserID = c.CustomLogoUserID
   AND l.ModerationStatus = 'Approved'
   AND l.FileStatus = 'Stored'
WHERE c.CustomLogoAppliedDate IS NOT NULL
  AND c.CustomLogoID IS NULL
  AND c.OwningPlayerID > 0
  AND c.GalaxyID > 0;

DECLARE @MigRowNum INT = 1;
DECLARE @MigTotalRows INT = (SELECT COUNT(*) FROM @AppliedAssignments);

WHILE @MigRowNum <= @MigTotalRows
BEGIN
    DECLARE @CurLegacyLogoID BIGINT, @CurUserID BIGINT, @CurGalaxyID BIGINT, @CurPlayerID BIGINT;
    DECLARE @CurOrigFilename NVARCHAR(256), @CurMimeType VARCHAR(64), @CurHash VARCHAR(128);
    DECLARE @CurWidth INT, @CurHeight INT, @CurFileSize INT;
    DECLARE @CurSourceFileKey VARCHAR(128), @CurNewFileKey VARCHAR(128);
    DECLARE @CurModStatus VARCHAR(32), @CurRevDate DATETIME, @CurRevAdmin BIGINT;
    DECLARE @CurModNote NVARCHAR(1000), @CurSubDate DATETIME;
    DECLARE @NewLogoID BIGINT = NULL;

    SELECT 
        @CurLegacyLogoID = LegacyLogoID,
        @CurUserID = UserID,
        @CurGalaxyID = GalaxyID,
        @CurPlayerID = OwningPlayerID,
        @CurOrigFilename = OriginalFilename,
        @CurMimeType = MimeType,
        @CurHash = ContentHash,
        @CurWidth = Width,
        @CurHeight = Height,
        @CurFileSize = FileSize,
        @CurSourceFileKey = SourceFileKey,
        @CurNewFileKey = NewFileKey,
        @CurModStatus = ModerationStatus,
        @CurRevDate = ReviewDate,
        @CurRevAdmin = ReviewingAdminID,
        @CurModNote = ModerationNote,
        @CurSubDate = SubmissionDate
    FROM @AppliedAssignments
    WHERE RowNumber = @MigRowNum;

    SELECT @NewLogoID = LogoID 
    FROM dbo.UserCorporationLogo
    WHERE GalaxyID = @CurGalaxyID AND PlayerID = @CurPlayerID 
      AND ModerationStatus = 'Approved' AND FileStatus = 'Stored';

    IF @NewLogoID IS NULL
    BEGIN
        INSERT INTO dbo.UserCorporationLogo (
            UserID, GalaxyID, PlayerID, FileKey, OriginalFilename, MimeType,
            ContentHash, FileStatus, ModerationStatus, Width, Height, FileSize,
            ReviewDate, ReviewingAdminID, ModerationNote, SubmissionDate
        )
        VALUES (
            @CurUserID, @CurGalaxyID, @CurPlayerID, @CurNewFileKey, @CurOrigFilename, @CurMimeType,
            @CurHash, 'Stored', @CurModStatus, @CurWidth, @CurHeight, @CurFileSize,
            @CurRevDate, @CurRevAdmin, @CurModNote, @CurSubDate
        );
        SET @NewLogoID = SCOPE_IDENTITY();

        INSERT INTO dbo.LogoFileMigrationQueue (SourceFileKey, TargetFileKey, Copied)
        VALUES (@CurSourceFileKey, @CurNewFileKey, 0);
    END;

    UPDATE dbo.Corporation
    SET CustomLogoID = @NewLogoID
    WHERE GalaxyID = @CurGalaxyID 
      AND OwningPlayerID = @CurPlayerID 
      AND CustomLogoUserID = @CurUserID
      AND CustomLogoAppliedDate IS NOT NULL
      AND CustomLogoID IS NULL;

    IF NOT EXISTS (SELECT 1 FROM dbo.PlayerCorporationLogoProfile WHERE GalaxyID = @CurGalaxyID AND PlayerID = @CurPlayerID)
    BEGIN
        INSERT INTO dbo.PlayerCorporationLogoProfile (
            GalaxyID, PlayerID, UserID, CurrentRevision, EntitlementExpiredDate,
            ScheduledDeletionDate, FilesDeletedDate, UpdatedDate
        )
        SELECT @CurGalaxyID, @CurPlayerID, @CurUserID, COALESCE(up.CurrentRevision, 1),
            up.EntitlementExpiredDate, up.ScheduledDeletionDate, up.FilesDeletedDate, GETDATE()
        FROM (VALUES (1)) AS seed(n)
        LEFT JOIN dbo.UserCorporationLogoProfile up ON up.UserID = @CurUserID;
    END;

    SET @MigRowNum = @MigRowNum + 1;
END;

-- Unapplied legacy logos: migrate only unambiguous single-player users
UPDATE l
SET l.GalaxyID = p.GalaxyID,
    l.PlayerID = p.PlayerID
FROM dbo.UserCorporationLogo l
INNER JOIN (
    SELECT UserID, MAX(GalaxyID) AS GalaxyID, MAX(PlayerID) AS PlayerID
    FROM dbo.Player
    GROUP BY UserID
    HAVING COUNT(DISTINCT GalaxyID) = 1 AND COUNT(DISTINCT PlayerID) = 1
) p ON l.UserID = p.UserID
WHERE l.GalaxyID IS NULL;

INSERT INTO dbo.PlayerCorporationLogoProfile (GalaxyID, PlayerID, UserID, CurrentRevision, EntitlementExpiredDate, ScheduledDeletionDate, FilesDeletedDate, UpdatedDate)
SELECT DISTINCT l.GalaxyID, l.PlayerID, l.UserID, COALESCE(up.CurrentRevision, 1),
    up.EntitlementExpiredDate, up.ScheduledDeletionDate, up.FilesDeletedDate, GETDATE()
FROM dbo.UserCorporationLogo l
LEFT JOIN dbo.UserCorporationLogoProfile up ON up.UserID = l.UserID
WHERE l.GalaxyID IS NOT NULL AND l.PlayerID IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM dbo.PlayerCorporationLogoProfile p
      WHERE p.GalaxyID = l.GalaxyID AND p.PlayerID = l.PlayerID
  );
GO

-- 9. Update SaveCorporation to support CustomLogoID
CREATE OR ALTER PROCEDURE dbo.SaveCorporation
	@CorporationID BIGINT OUTPUT,
	@GalaxyID BIGINT,
	@OwningPlayerID BIGINT,
	@CorporationName NVARCHAR(100),
	@Invites NVARCHAR(1000),
	@CustomLogoUserID BIGINT = NULL,
	@CustomLogoAppliedDate DATETIME = NULL,
	@CustomLogoID BIGINT = NULL
AS
BEGIN
	IF @CorporationID = 0
	BEGIN
		INSERT INTO Corporation (GalaxyID, OwningPlayerID, CorporationName, Invites, CustomLogoUserID, CustomLogoAppliedDate, CustomLogoID) VALUES
		(			
			@GalaxyID,
			@OwningPlayerID,
			@CorporationName,
			@Invites,
			@CustomLogoUserID,
			@CustomLogoAppliedDate,
			@CustomLogoID
		)

		SET @CorporationID = SCOPE_IDENTITY()
	END
	ELSE
	BEGIN
		UPDATE Corporation SET
			OwningPlayerID = @OwningPlayerID,
			CorporationName = @CorporationName,
			Invites = @Invites,
			CustomLogoUserID = @CustomLogoUserID,
			CustomLogoAppliedDate = @CustomLogoAppliedDate,
			CustomLogoID = @CustomLogoID
		WHERE CorporationID = @CorporationID
	END
END
GO

-- Update the reset procedure to clean up character-scoped logo assets while preserving galaxy entitlements.
CREATE OR ALTER PROCEDURE dbo.ResetPlayerInGalaxy
    @GalaxyID BIGINT,
    @PlayerID BIGINT,
    @UserID BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @PlayerFound BIT = 0;
        DECLARE @CorporationID BIGINT = 0;
        SELECT @PlayerFound = 1, @CorporationID = CorporationID
        FROM dbo.Player WITH (UPDLOCK, HOLDLOCK)
        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND UserID = @UserID
            AND NPC = 0 AND IsAlien = 0;

        IF @PlayerFound = 0
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'PLAYERNOTFOUND' AS ResultCode;
            RETURN;
        END;

        -- A legacy corporation leader reference is also protected. Never orphan a
        -- corporation or pick a replacement leader as part of a reset.
        IF @CorporationID > 0 OR EXISTS
        (
            SELECT 1 FROM dbo.Corporation WITH (UPDLOCK, HOLDLOCK)
            WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID
        )
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'PLAYER_IN_CORPORATION' AS ResultCode;
            RETURN;
        END;

        DECLARE @PersonalShips TABLE (ShipID BIGINT PRIMARY KEY);
        DECLARE @PersonalPlanets TABLE (PlanetID BIGINT PRIMARY KEY);
        DECLARE @PersonalPorts TABLE (PortID BIGINT PRIMARY KEY);

        INSERT INTO @PersonalShips (ShipID)
        SELECT ShipID FROM dbo.Ship WITH (UPDLOCK, HOLDLOCK)
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID AND OwningCorporationID = 0;

        INSERT INTO @PersonalPlanets (PlanetID)
        SELECT PlanetID FROM dbo.Planet WITH (UPDLOCK, HOLDLOCK)
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID AND OwningCorporationID = 0;

        INSERT INTO @PersonalPorts (PortID)
        SELECT PortID FROM dbo.Port WITH (UPDLOCK, HOLDLOCK)
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID;

        -- Remove approvals that belong to the player or a deleted personal hull;
        -- keep the corporation's own approval history while detaching the decider.
        DELETE FROM dbo.ShipOwnershipApproval
        WHERE GalaxyID = @GalaxyID AND (RequestingPlayerID = @PlayerID
            OR ShipID IN (SELECT ShipID FROM @PersonalShips));
        UPDATE dbo.ShipOwnershipApproval SET DecidedByPlayerID = NULL
        WHERE GalaxyID = @GalaxyID AND DecidedByPlayerID = @PlayerID;

        DELETE FROM dbo.ItemRecovery
        WHERE GalaxyID = @GalaxyID AND (PlayerID = @PlayerID OR SourceShipID IN (SELECT ShipID FROM @PersonalShips));

        DELETE FROM dbo.Inventory
        WHERE GalaxyID = @GalaxyID
            AND (ShipID IN (SELECT ShipID FROM @PersonalShips)
                OR PlanetID IN (SELECT PlanetID FROM @PersonalPlanets)
                OR (OwningPlayerID = @PlayerID
                    AND ShipID NOT IN (SELECT ShipID FROM dbo.Ship WHERE GalaxyID = @GalaxyID AND OwningCorporationID > 0)
                    AND PlanetID NOT IN (SELECT PlanetID FROM dbo.Planet WHERE GalaxyID = @GalaxyID AND OwningCorporationID > 0)));
        UPDATE dbo.Inventory SET OwningPlayerID = 0
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID
            AND (ShipID IN (SELECT ShipID FROM dbo.Ship WHERE GalaxyID = @GalaxyID AND OwningCorporationID > 0)
                OR PlanetID IN (SELECT PlanetID FROM dbo.Planet WHERE GalaxyID = @GalaxyID AND OwningCorporationID > 0));

        -- Detach surviving corporate hulls and trackers before deleting personal ships.
        UPDATE dbo.Ship SET OwningPlayerID = 0
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID AND OwningCorporationID > 0;

        UPDATE dbo.Ship
        SET TrackerOwningPlayerID = 0,
            TrackerAttached = CASE WHEN TrackerOwningCorporationID > 0 THEN TrackerAttached ELSE 0 END,
            TrackerOwningCorporationID = CASE WHEN TrackerOwningCorporationID > 0 THEN TrackerOwningCorporationID ELSE 0 END
        WHERE GalaxyID = @GalaxyID AND TrackerOwningPlayerID = @PlayerID;

        UPDATE ship SET
            TowingShipID = CASE WHEN ship.TowingShipID IN (SELECT ShipID FROM @PersonalShips) THEN 0 ELSE ship.TowingShipID END,
            BeingTowedByShipID = CASE WHEN ship.BeingTowedByShipID IN (SELECT ShipID FROM @PersonalShips) THEN 0 ELSE ship.BeingTowedByShipID END,
            ColonyRoutePlanetID = CASE WHEN ship.ColonyRoutePlanetID IN (SELECT PlanetID FROM @PersonalPlanets) THEN 0 ELSE ship.ColonyRoutePlanetID END
        FROM dbo.Ship ship
        WHERE ship.GalaxyID = @GalaxyID AND ship.OwningPlayerID <> @PlayerID
            AND (ship.TowingShipID IN (SELECT ShipID FROM @PersonalShips)
                OR ship.BeingTowedByShipID IN (SELECT ShipID FROM @PersonalShips)
                OR ship.ColonyRoutePlanetID IN (SELECT PlanetID FROM @PersonalPlanets));

        DELETE FROM dbo.Ship WHERE GalaxyID = @GalaxyID AND ShipID IN (SELECT ShipID FROM @PersonalShips);

        -- Keep planet identity and natural/homeworld state, but abandon each personal
        -- colony with its resources, defenses, citadel access and agreements cleared.
        UPDATE dbo.Planet SET
            OwningPlayerID = 0,
            LastOfficialOwningPlayerID = CASE WHEN LastOfficialOwningPlayerID = @PlayerID THEN 0 ELSE LastOfficialOwningPlayerID END,
            OwningCorporationID = 0,
            ColonistsOnFuel = 0,
            ColonistsOnOrganics = 0,
            ColonistsOnEquipment = 0,
            UnassignedColonists = 0,
            Fuel = 0,
            Organics = 0,
            Equipment = 0,
            Fighters = 0,
            CitadelLevel = 0,
            CitadelPassword = '',
            PlanetaryShields = 0,
            Treasury = 0,
            CitadelUpgrading = 0,
            CitadelUpgradeDaysRemaining = 0,
            CombatComputerPct = 0,
            IonCannonSectorPct = 0,
            IonCannonGroundPct = 0,
            TractorBeamEnabled = 0,
            FighterProductionEnabled = 0,
            RedMatterDeviceExplodes = '20000101',
            RedMatterDeviceDeployedBy = 0,
            FuelTradePct = 0,
            OrganicsTradePct = 0,
            EquipmentTradePct = 0,
            FuelBuyWeight = 0,
            OrganicsBuyWeight = 0,
            EquipmentBuyWeight = 0,
            ImportAllocationIsPercentage = 0,
            TradeAgreementActive = 0,
            TradeAgreementLastRun = 0,
            MedicalBonus = 0,
            MedicalBonusSuspended = 0,
            ProductionBonus = 0,
            CitadelRushedToday = 0
        WHERE GalaxyID = @GalaxyID AND PlanetID IN (SELECT PlanetID FROM @PersonalPlanets);

        -- A corporate planet or ship survives even if old data still names this
        -- player as its responsible captain. Clear only that stale player reference.
        UPDATE dbo.Planet SET OwningPlayerID = 0
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID AND OwningCorporationID > 0;
        UPDATE dbo.Planet SET LastOfficialOwningPlayerID = 0
        WHERE GalaxyID = @GalaxyID AND LastOfficialOwningPlayerID = @PlayerID;
        UPDATE dbo.Planet SET RedMatterDeviceDeployedBy = 0
        WHERE GalaxyID = @GalaxyID AND RedMatterDeviceDeployedBy = @PlayerID AND OwningCorporationID > 0;
        UPDATE dbo.Planet SET RedMatterDeviceDeployedBy = 0, RedMatterDeviceExplodes = '20000101'
        WHERE GalaxyID = @GalaxyID AND RedMatterDeviceDeployedBy = @PlayerID AND OwningCorporationID = 0
            AND PlanetID NOT IN (SELECT PlanetID FROM @PersonalPlanets);

        DELETE FROM dbo.SectorItem
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID AND OwningCorporationID = 0;
        UPDATE dbo.SectorItem SET OwningPlayerID = 0, OwningPlayerName = ''
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID AND OwningCorporationID > 0;

        -- Ports are neutralized using the existing sell-port ownership semantics;
        -- commodity stock and the port itself remain part of the galaxy economy.
        UPDATE dbo.Port SET OwningPlayerID = 0, OwnerProfitCredits = 0
        WHERE GalaxyID = @GalaxyID AND OwningPlayerID = @PlayerID;
        UPDATE dbo.Port SET CurrentShipID = 0
        WHERE GalaxyID = @GalaxyID AND CurrentShipID IN (SELECT ShipID FROM @PersonalShips);
        UPDATE dbo.Port SET LastShipID = 0
        WHERE GalaxyID = @GalaxyID AND LastShipID IN (SELECT ShipID FROM @PersonalShips);
        UPDATE dbo.Port SET LastPlayerToSteal = 0
        WHERE GalaxyID = @GalaxyID AND LastPlayerToSteal = @PlayerID;

        DELETE FROM dbo.PlayerAlienDebt WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.VisitedSectorData WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.MapNotes WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.Quest WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.PvePlayerStats WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.PveCorporationContribution WHERE PlayerID = @PlayerID
            AND ObjectiveID IN (SELECT ObjectiveID FROM dbo.PveCorporationObjective WHERE GalaxyID = @GalaxyID);
        DELETE FROM dbo.PveContractObjective
        WHERE ContractID IN (SELECT ContractID FROM dbo.PveContract WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID);
        DELETE FROM dbo.PveContract WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.RepoItem WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
        DELETE FROM dbo.EconomicRequestLedger WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND CompletedAt IS NULL;

        DELETE FROM dbo.Bounty WHERE GalaxyID = @GalaxyID
            AND (OfferingPlayerID = @PlayerID OR TargetPlayerID = @PlayerID OR RewardReservedForPlayerID = @PlayerID
                OR TargetPortID IN (SELECT PortID FROM @PersonalPorts)
                OR TargetPlanetID IN (SELECT PlanetID FROM @PersonalPlanets));
        DELETE FROM dbo.Email WHERE GalaxyID = @GalaxyID AND (FromPlayerID = @PlayerID OR ToPlayerID = @PlayerID);
        DELETE FROM dbo.TavernWallMessage WHERE GalaxyID = @GalaxyID AND PostingPlayerID = TRY_CONVERT(INT, @PlayerID);
        DELETE FROM dbo.GalaxyLog WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND (ShowAtLogin = 1 OR PersonalMessage = 1);
        UPDATE dbo.Feedback SET PlayerID = NULL WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

        DELETE FROM dbo.PendingPortCommission
        WHERE GalaxyID = @GalaxyID AND ResolvedAt IS NULL
            AND (MissingOwnerPlayerID = @PlayerID OR ResolvedOwnerPlayerID = @PlayerID);
        UPDATE dbo.PendingPortCommission SET
            MissingOwnerPlayerID = CASE WHEN MissingOwnerPlayerID = @PlayerID THEN 0 ELSE MissingOwnerPlayerID END,
            ResolvedOwnerPlayerID = CASE WHEN ResolvedOwnerPlayerID = @PlayerID THEN 0 ELSE ResolvedOwnerPlayerID END
        WHERE GalaxyID = @GalaxyID AND ResolvedAt IS NOT NULL
            AND (MissingOwnerPlayerID = @PlayerID OR ResolvedOwnerPlayerID = @PlayerID);

        DELETE FROM dbo.VoidMarketListing WHERE GalaxyID = @GalaxyID AND SellerID = @PlayerID AND Status = 'ACTIVE';
        UPDATE dbo.VoidMarketListing SET
            SellerID = CASE WHEN SellerID = @PlayerID THEN 0 ELSE SellerID END,
            SellerName = CASE WHEN SellerID = @PlayerID THEN 'Former captain' ELSE SellerName END,
            BuyerID = CASE WHEN BuyerID = @PlayerID THEN 0 ELSE BuyerID END,
            BuyerName = CASE WHEN BuyerID = @PlayerID THEN 'Former captain' ELSE BuyerName END
        WHERE GalaxyID = @GalaxyID AND Status <> 'ACTIVE' AND (SellerID = @PlayerID OR BuyerID = @PlayerID);
        DELETE FROM dbo.VoidMarketPayout WHERE GalaxyID = @GalaxyID AND SellerID = @PlayerID AND Status = 'PENDING';
        UPDATE dbo.VoidMarketPayout SET
            SellerID = CASE WHEN SellerID = @PlayerID THEN 0 ELSE SellerID END,
            BuyerID = CASE WHEN BuyerID = @PlayerID THEN 0 ELSE BuyerID END
        WHERE GalaxyID = @GalaxyID AND (SellerID = @PlayerID OR BuyerID = @PlayerID);
        UPDATE dbo.VoidMarketTip SET AuthorID = 0, AuthorName = 'Former captain', IsAnonymous = 1
        WHERE GalaxyID = @GalaxyID AND AuthorID = @PlayerID;

        -- Clean up character-scoped logo files and profiles for old PlayerID.
        -- NOTE: GalaxyCosmeticEntitlement is intentionally NOT touched because it belongs to (UserID, GalaxyID).
        UPDATE dbo.UserCorporationLogo
        SET FileStatus = 'PendingDeletion'
        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

        DELETE FROM dbo.PlayerCorporationLogoProfile
        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

        DELETE FROM dbo.Player WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND UserID = @UserID;

        COMMIT TRANSACTION;
        SELECT '1' AS ResultCode;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
