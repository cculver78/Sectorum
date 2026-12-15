-- ======================================================================================
-- MIGRATION: Exturn SQL Blocking Resolution via Cross-Process Player Mutation AppLock,
--            Phase Ledger Lifecycle Stored Procedures, Towing Query Optimization,
--            and Nested Transaction Guarding.
-- ======================================================================================

USE sectorum;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- --------------------------------------------------------------------------------------
-- 1. Schema Update: Add ClaimToken to PortExturnPhaseLedger
-- --------------------------------------------------------------------------------------
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.PortExturnPhaseLedger') AND name = 'ClaimToken'
)
BEGIN
    PRINT 'Adding ClaimToken to dbo.PortExturnPhaseLedger...';
    ALTER TABLE dbo.PortExturnPhaseLedger ADD ClaimToken NVARCHAR(64) NULL;
END
ELSE
    PRINT 'ClaimToken column already exists on dbo.PortExturnPhaseLedger.';
GO

-- --------------------------------------------------------------------------------------
-- 2. Stored Procedures: Cross-Process Player Mutation Application Locks
-- --------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.AcquirePlayerMutationLock
    @GalaxyID BIGINT,
    @PlayerID BIGINT = 0,
    @UserID BIGINT = 0,
    @TimeoutMs INT = 5000,
    @LockAcquired BIT OUTPUT,
    @ResolvedPlayerID BIGINT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @LockAcquired = 0;
    SET @ResolvedPlayerID = @PlayerID;

    IF @PlayerID <= 0 AND @UserID > 0 AND @GalaxyID > 0
    BEGIN
        DECLARE @ResolvePlayerSql NVARCHAR(MAX) =
            N'SET LOCK_TIMEOUT ' + CONVERT(NVARCHAR(12), CASE WHEN @TimeoutMs < 0 THEN 0 ELSE @TimeoutMs END) + N';
              SELECT TOP (1) @ResolvedPlayerID = PlayerID
              FROM dbo.Player
              WHERE GalaxyID = @GalaxyID AND UserID = @UserID;';
        BEGIN TRY
            EXEC sys.sp_executesql
                @ResolvePlayerSql,
                N'@GalaxyID BIGINT, @UserID BIGINT, @ResolvedPlayerID BIGINT OUTPUT',
                @GalaxyID = @GalaxyID,
                @UserID = @UserID,
                @ResolvedPlayerID = @PlayerID OUTPUT;
        END TRY
        BEGIN CATCH
            IF ERROR_NUMBER() = 1222
            BEGIN
                SET @LockAcquired = 0;
                RETURN;
            END;
            THROW;
        END CATCH;
    END;

    SET @ResolvedPlayerID = @PlayerID;

    IF @GalaxyID <= 0 OR @PlayerID <= 0
    BEGIN
        -- If player does not exist (e.g. before joining galaxy), no player-level lock is required.
        SET @LockAcquired = 1;
        RETURN;
    END;

    DECLARE @Resource NVARCHAR(255) = N'Sectorum:PlayerMutation:' + CAST(@GalaxyID AS NVARCHAR(20)) + N':' + CAST(@PlayerID AS NVARCHAR(20));
    DECLARE @Result INT;

    EXEC @Result = sp_getapplock
        @Resource = @Resource,
        @LockMode = 'Exclusive',
        @LockOwner = 'Session',
        @LockTimeout = @TimeoutMs;

    -- Return 0 or 1 indicates granted synchronously or granted after wait
    SET @LockAcquired = CASE WHEN @Result >= 0 THEN 1 ELSE 0 END;
END;
GO

CREATE OR ALTER PROCEDURE dbo.ReleasePlayerMutationLock
    @GalaxyID BIGINT,
    @PlayerID BIGINT = 0,
    @UserID BIGINT = 0
AS
BEGIN
    SET NOCOUNT ON;

    IF @PlayerID <= 0 AND @UserID > 0 AND @GalaxyID > 0
    BEGIN
        SELECT TOP (1) @PlayerID = PlayerID
        FROM dbo.Player
        WHERE GalaxyID = @GalaxyID AND UserID = @UserID;
    END;

    IF @GalaxyID <= 0 OR @PlayerID <= 0
        RETURN;

    DECLARE @Resource NVARCHAR(255) = N'Sectorum:PlayerMutation:' + CAST(@GalaxyID AS NVARCHAR(20)) + N':' + CAST(@PlayerID AS NVARCHAR(20));
    EXEC sp_releaseapplock @Resource = @Resource, @LockOwner = 'Session';
END;
GO

-- --------------------------------------------------------------------------------------
-- 3. Stored Procedures: Exturn Phase Lifecycle (Claim, Complete, Release)
-- --------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.ClaimExturnPhase
    @GalaxyID BIGINT,
    @ExturnID NVARCHAR(64),
    @PhaseInstance BIGINT,
    @PhaseName NVARCHAR(80),
    @ClaimToken NVARCHAR(64),
    @Claimed BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @Claimed = 0;

    DECLARE @ExistingStatus NVARCHAR(20);
    DECLARE @ExistingClaimToken NVARCHAR(64);

    -- HOLDLOCK protects the missing-key range until the caller commits its short claim transaction.
    SELECT @ExistingStatus = Status, @ExistingClaimToken = ClaimToken
    FROM dbo.PortExturnPhaseLedger WITH (UPDLOCK, HOLDLOCK)
    WHERE GalaxyID = @GalaxyID
      AND ExturnID = @ExturnID
      AND PhaseInstance = @PhaseInstance
      AND PhaseName = @PhaseName;

    IF @ExistingStatus = 'COMPLETED' OR @ExistingClaimToken IS NOT NULL
    BEGIN
        SET @Claimed = 0;
        RETURN;
    END;

    IF @ExistingStatus IS NOT NULL
    BEGIN
        -- Tokenless legacy port and planet phases remain retryable inside their caller transaction.
        UPDATE dbo.PortExturnPhaseLedger
        SET
            Status = 'IN_PROGRESS',
            Attempts = Attempts + 1,
            StartedAt = SYSUTCDATETIME(),
            ClaimToken = @ClaimToken,
            Result = NULL
        WHERE GalaxyID = @GalaxyID
          AND ExturnID = @ExturnID
          AND PhaseInstance = @PhaseInstance
          AND PhaseName = @PhaseName;

        SET @Claimed = CASE WHEN @@ROWCOUNT = 1 THEN 1 ELSE 0 END;
        RETURN;
    END;

    -- A tokened player settlement that was interrupted is deliberately not reclaimed:
    -- DoExturn contains non-idempotent operations, so automatic replay could duplicate effects.
    BEGIN TRY
        INSERT INTO dbo.PortExturnPhaseLedger WITH (ROWLOCK)
        (
            GalaxyID, ExturnID, PhaseInstance, PhaseName,
            Status, Attempts, StartedAt, ClaimToken
        )
        VALUES
        (
            @GalaxyID, @ExturnID, @PhaseInstance, @PhaseName,
            'IN_PROGRESS', 1, SYSUTCDATETIME(), @ClaimToken
        );

        SET @Claimed = 1;
    END TRY
    BEGIN CATCH
        -- Unique constraint violation UX_PORT_EXTURN_PHASE means another worker claimed simultaneously
        IF ERROR_NUMBER() IN (2601, 2627)
            SET @Claimed = 0;
        ELSE
            THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.CompleteExturnPhase
    @GalaxyID BIGINT,
    @ExturnID NVARCHAR(64),
    @PhaseInstance BIGINT,
    @PhaseName NVARCHAR(80),
    @ClaimToken NVARCHAR(64),
    @Result NVARCHAR(1000),
    @Completed BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    -- Marks COMPLETED only if ClaimToken matches the claiming worker
    UPDATE dbo.PortExturnPhaseLedger WITH (ROWLOCK)
    SET
        Status = 'COMPLETED',
        CompletedAt = SYSUTCDATETIME(),
        Result = @Result
    WHERE GalaxyID = @GalaxyID
      AND ExturnID = @ExturnID
      AND PhaseInstance = @PhaseInstance
      AND PhaseName = @PhaseName
      AND ((@ClaimToken IS NULL AND ClaimToken IS NULL) OR ClaimToken = @ClaimToken)
      AND Status = 'IN_PROGRESS';

    SET @Completed = CASE WHEN @@ROWCOUNT = 1 THEN 1 ELSE 0 END;
END;
GO

CREATE OR ALTER PROCEDURE dbo.ReleaseExturnPhaseClaim
    @GalaxyID BIGINT,
    @ExturnID NVARCHAR(64),
    @PhaseInstance BIGINT,
    @PhaseName NVARCHAR(80),
    @ClaimToken NVARCHAR(64),
    @ErrorMessage NVARCHAR(1000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    -- Mark as FAILED only if ClaimToken matches the claiming worker
    UPDATE dbo.PortExturnPhaseLedger WITH (ROWLOCK)
    SET
        Status = 'FAILED',
        Result = @ErrorMessage
    WHERE GalaxyID = @GalaxyID
      AND ExturnID = @ExturnID
      AND PhaseInstance = @PhaseInstance
      AND PhaseName = @PhaseName
      AND ClaimToken = @ClaimToken
      AND Status = 'IN_PROGRESS';
END;
GO

-- --------------------------------------------------------------------------------------
-- 4. Towing Procedure Optimization: Explicit GalaxyID Join Predicate
-- --------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.GetShipsNeedingToBeTowed
    @GalaxyID BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        s.*,
        p.PlayerName
    FROM dbo.Ship s
    INNER JOIN dbo.Player p
        ON s.OwningPlayerID = p.PlayerID
        AND p.GalaxyID = @GalaxyID
    WHERE
        s.GalaxyID = @GalaxyID
        AND s.CurrentSectorNumber BETWEEN 1 AND 10
        AND (
            s.Piloted = 0
            OR p.Alignment < 0
            OR s.Fighters >= 99
        );
END;
GO

-- --------------------------------------------------------------------------------------
-- 5. Covering Index Optimization on dbo.Player for Towing and Seek Queries
-- --------------------------------------------------------------------------------------
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('dbo.Player') AND name = 'UX_Player_PlayerID'
)
BEGIN
    PRINT 'Rebuilding UX_Player_PlayerID with covering INCLUDE columns...';
    CREATE UNIQUE NONCLUSTERED INDEX UX_Player_PlayerID
    ON dbo.Player (PlayerID)
    INCLUDE (GalaxyID, PlayerName, Alignment)
    WITH (DROP_EXISTING = ON);
END
ELSE
BEGIN
    PRINT 'Creating UX_Player_PlayerID with covering INCLUDE columns...';
    CREATE UNIQUE NONCLUSTERED INDEX UX_Player_PlayerID
    ON dbo.Player (PlayerID)
    INCLUDE (GalaxyID, PlayerName, Alignment);
END;
GO

-- --------------------------------------------------------------------------------------
-- 6. Guard Stored Procedures Against Nested Transaction (@@TRANCOUNT) Inflation
-- --------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.MovePlanetAndShipsOnPlanet
	@GalaxyID BIGINT,
	@PlanetID BIGINT,
	@CurrentSectorNumber INT,
	@DestinationSectorNumber INT,
	@MovingPlayerID BIGINT,
	@FuelCost BIGINT,
	@TurnsNeeded INT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	DECLARE @MovedShips TABLE
	(
		ShipID BIGINT NOT NULL,
		OwningPlayerID BIGINT NOT NULL,
		PreviousSectorNumber INT NOT NULL
	);

	DECLARE @StartedTransaction BIT = 0;
	DECLARE @SavepointCreated BIT = 0;

	BEGIN TRY
		IF @@TRANCOUNT = 0
		BEGIN
			BEGIN TRANSACTION;
			SET @StartedTransaction = 1;
		END;
		ELSE
		BEGIN
			SAVE TRANSACTION MovePlanetAndShips;
			SET @SavepointCreated = 1;
		END;

		UPDATE Planet WITH (UPDLOCK, ROWLOCK)
		SET SectorNumber = @DestinationSectorNumber,
			Fuel = Fuel - @FuelCost,
			TradeAgreementActive = 0
		WHERE GalaxyID = @GalaxyID
			AND PlanetID = @PlanetID
			AND SectorNumber = @CurrentSectorNumber
			AND Fuel >= @FuelCost;

		IF @@ROWCOUNT <> 1
		BEGIN
			IF @StartedTransaction = 1
				ROLLBACK TRANSACTION;
			ELSE IF @SavepointCreated = 1 AND XACT_STATE() = 1
				ROLLBACK TRANSACTION MovePlanetAndShips;
			SELECT CAST(0 AS BIT) AS MoveSucceeded, CAST(0 AS BIGINT) AS ShipID,
				CAST(0 AS BIGINT) AS OwningPlayerID, CAST(0 AS INT) AS PreviousSectorNumber;
			RETURN;
		END;

		UPDATE Player WITH (UPDLOCK, ROWLOCK)
		SET TurnsLeft = TurnsLeft - @TurnsNeeded
		WHERE GalaxyID = @GalaxyID
			AND PlayerID = @MovingPlayerID
			AND TurnsLeft >= @TurnsNeeded;

		IF @@ROWCOUNT <> 1
		BEGIN
			IF @StartedTransaction = 1
				ROLLBACK TRANSACTION;
			ELSE IF @SavepointCreated = 1 AND XACT_STATE() = 1
				ROLLBACK TRANSACTION MovePlanetAndShips;
			SELECT CAST(0 AS BIT) AS MoveSucceeded, CAST(0 AS BIGINT) AS ShipID,
				CAST(0 AS BIGINT) AS OwningPlayerID, CAST(0 AS INT) AS PreviousSectorNumber;
			RETURN;
		END;

		INSERT INTO @MovedShips (ShipID, OwningPlayerID, PreviousSectorNumber)
		SELECT ShipID, OwningPlayerID, CurrentSectorNumber
		FROM Ship
		WHERE GalaxyID = @GalaxyID
			AND CurrentPlanetID = @PlanetID;

		UPDATE Ship
		SET CurrentSectorNumber = @DestinationSectorNumber
		WHERE GalaxyID = @GalaxyID
			AND CurrentPlanetID = @PlanetID;

		IF @StartedTransaction = 1
			COMMIT TRANSACTION;

		IF EXISTS (SELECT 1 FROM @MovedShips)
		BEGIN
			SELECT CAST(1 AS BIT) AS MoveSucceeded, ShipID, OwningPlayerID, PreviousSectorNumber
			FROM @MovedShips;
		END
		ELSE
		BEGIN
			SELECT CAST(1 AS BIT) AS MoveSucceeded, CAST(0 AS BIGINT) AS ShipID,
				CAST(0 AS BIGINT) AS OwningPlayerID, CAST(0 AS INT) AS PreviousSectorNumber;
		END;
	END TRY
	BEGIN CATCH
		IF @StartedTransaction = 1 AND @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;
		ELSE IF @SavepointCreated = 1 AND XACT_STATE() = 1
			ROLLBACK TRANSACTION MovePlanetAndShips;
		THROW;
	END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.ResetPlayerInGalaxy
	@GalaxyID BIGINT,
	@PlayerID BIGINT,
	@UserID BIGINT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	DECLARE @StartedTransaction BIT = 0;

	BEGIN TRY
		IF @@TRANCOUNT = 0
		BEGIN
			BEGIN TRANSACTION;
			SET @StartedTransaction = 1;
		END;

		DECLARE @PlayerFound BIT = 0;
		DECLARE @CorporationID BIGINT = 0;
		SELECT @PlayerFound = 1, @CorporationID = CorporationID
		FROM dbo.Player WITH (UPDLOCK, HOLDLOCK)
		WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND UserID = @UserID
			AND NPC = 0 AND IsAlien = 0;

		IF @PlayerFound = 0
		BEGIN
			IF @StartedTransaction = 1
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
			IF @StartedTransaction = 1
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

		IF @StartedTransaction = 1
			COMMIT TRANSACTION;
		SELECT '1' AS ResultCode;
	END TRY
	BEGIN CATCH
		IF @StartedTransaction = 1 AND @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
		THROW;
	END CATCH
END
GO

-- This application uses SQL Server (System.Data.SqlClient and T-SQL); this migration is
-- intentionally limited to SQL Server so it can be run as a single SSMS script.
