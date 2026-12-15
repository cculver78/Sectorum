-- Install/update galaxy rejoin and character reset procedures.
-- JoinGalaxy explicitly creates a personal starter hull (OwningCorporationID=0).
-- SQL Server is the only database engine used by Sectorum's DatabaseHelper.
-- PostgreSQL and SQLite migrations are not applicable.
-- Ensure the Planet columns used by ResetPlayerInGalaxy exist before SQL Server
-- compiles the procedure. These guarded additions are safe to rerun.
IF COL_LENGTH('dbo.Planet', 'ImportAllocationIsPercentage') IS NULL
BEGIN
    ALTER TABLE dbo.Planet
        ADD ImportAllocationIsPercentage BIT NOT NULL
            CONSTRAINT DF_Planet_ImportAllocationIsPercentage DEFAULT ((0));
END
GO
IF COL_LENGTH('dbo.Planet', 'MedicalBonusSuspended') IS NULL
BEGIN
    ALTER TABLE dbo.Planet
        ADD MedicalBonusSuspended BIT NOT NULL
            CONSTRAINT DF_Planet_MedicalBonusSuspended DEFAULT ((0));
END
GO

CREATE OR ALTER PROCEDURE dbo.JoinGalaxy
	@UserID BIGINT,
	@GalaxyID BIGINT,
	@StartPlayerName NVARCHAR(100),
	@StartShipName NVARCHAR(100),
	@OverrideUserRestriction BIT,
	@CreateShip BIT,
	@PlayerID BIGINT OUTPUT
AS
BEGIN
	IF (NOT EXISTS (SELECT 1 FROM Player WHERE GalaxyID = @GalaxyID AND UserID = @UserID) OR @OverrideUserRestriction = 1)
	BEGIN
		DECLARE @tpd INT = (SELECT CONVERT(INT, PropValue) FROM GalaxyProperties WHERE GalaxyID = @GalaxyID AND PropName = 'turnsPerDay')
		DECLARE @sc INT = (SELECT CONVERT(INT, PropValue) FROM GalaxyProperties WHERE GalaxyID = @GalaxyID AND PropName = 'playerStartingCredits')
		DECLARE @sh INT = (SELECT CONVERT(INT, PropValue) FROM GalaxyProperties WHERE GalaxyID = @GalaxyID AND PropName = 'playerStartingHolds')
		DECLARE @sf INT = (SELECT CONVERT(INT, PropValue) FROM GalaxyProperties WHERE GalaxyID = @GalaxyID AND PropName = 'playerStartingFighters')
		
		INSERT INTO Player (
				GalaxyID,
				UserID,
				PlayerName,
				CurrentShipID,
				BankCredits,
				CurrentSectorNumber,
				LastSectorNumber,
				CorporationID,
				TurnsLeft,
				KillCount,
				DeathCount,
				EventsSeen,
				FreeNameChangeUsed,
				Alignment,
				Experience,
				CurrentLevel,
				CreatedDate,
				UpdatedDate,
				Active,
				Dead,
				Commissioned,
				PlayerArrivalMessage,
				ActiveCasinoGame,
				CasinoGameStarted,
				CasinoGameData,
				OutstandingLoanBalance,
				LoanDaysOutstanding,
				LifetimeLoansTaken,
				WantedByMafia,
				NPC,
				IsAlien,
				AlienClass,
				TradeAllies,
				HomeworldsReached,
				EnemyAliens,
				ArtifactsCollected,
				AdventuresExplored,
				Achievements,
				ActiveQuestID,
				QuestsCompleted,
				HomeworldsDefeated,
				DiscoveredCaprica,
				ShowTips,
				TurnBonusesClaimed,
				LoginStreak,
				LastTurnRegenDate,
				LastConnectionUtc,
				PreviousConnectionUtc
		)
		VALUES(
			@GalaxyID, 
			@UserID, 
			@StartPlayerName,
			0,
			0,
			1,
			1,
			0,
			@tpd,
			0,
			0,
			'', -- EventsSeen
			0,
			0,
			0,
			1,
			GETDATE(), -- CreatedDate
			GETDATE(), 
			1,
			0,
			0,
			'',
			'',
			'2000-1-1', -- CasinoGameStarted
			'',
			0,
			0,
			0,
			0,
			0,
			0,
			'', -- AlienClass
			'',
			'',
			'',
			0,
			0,
			'',
			0,
			0,
			0, -- HomeworldsDefeated
			0,
			1,
			'', -- TurnBonusesClaimed
			0, -- LoginStreak
			GETDATE(), -- LastTurnRegenDate
			NULL, -- LastConnectionUtc
			NULL  -- PreviousConnectionUtc
		)

		SET @PlayerID = SCOPE_IDENTITY()

		IF @CreateShip = 1
		BEGIN
			INSERT INTO Ship
			(
				GalaxyID, OwningPlayerID, OwningCorporationID, ShipClassKey, ShipMake, ShipName,
				CurrentSectorNumber, LastSectorNumber, SectorEntryStatus, SectorEntryReport, LandingReport,
				TotalHolds, Fighters, Shields, CurrentPortID, DockDate,
				FailedOfferPortID, FailedOfferCount, PortCount, CurrentPlanetID, LandingCount,
				KillCount, FuelHolds, OrganicsHolds, EquipmentHolds, ColonistHolds,
				Credits, TrackerAttached, TrackerOwningPlayerID, TrackerOwningCorporationID, Cloaked,
				DaysCloaked, FreeNameChangeUsed, Piloted, Password, TowingShipID,
				BeingTowedByShipID, Disabled, CreatedDate, UpdatedDate, Active,
				OriginalOwnerName, TradeRouteName, TradeRouteGoodsAllocation, TradeRoutePath, LastRouteResult,
				LastRouteEarnings, StealthModeEnabled, HasAlienTradeGood, ColonyRouteName, ColonyRoutePath,
				ColonyRoutePlanetID, LastColonyRouteResult, LastColonyRouteColonists, NpcRole, NpcFaction
			)
			VALUES
			(
				@GalaxyID,
				@PlayerID,
				0,
				'galacticmarauder',
				0,
				@StartShipName,
				CASE WHEN @StartPlayerName = 'NEUTRAL PLAYER' THEN -1 ELSE 1 END,
				CASE WHEN @StartPlayerName = 'NEUTRAL PLAYER' THEN -1 ELSE 1 END,
				1,
				'',
				'',
				@sf,
				@sh,
				0,
				0,
				'1/1/2000',
				0,				
				0,						
				0,
				0,
				0,			
				0,
				0,
				0,
				0,
				0,
				@sc,
				0,
				0,
				0,	
				0,
				0.0,	
				0,	
				1,
				'',		
				0,			
				0,
				0,
				GETDATE(),
				GETDATE(),
				1,
				@StartPlayerName,
				'',
				'',
				'',
				'',
				0,
				0,
				0,
				'', -- ColonyRouteName
				'', -- ColonyRoutePath
				0, -- ColonyRoutePlanetID
				'', -- LastColonyRouteResult
				0, -- LastColonyRouteColonists
				0, -- NpcRole
				0  -- NpcFaction
			)
			DECLARE @ShipID INT = SCOPE_IDENTITY()

			UPDATE Player SET CurrentShipID = @ShipID WHERE PlayerID = @PlayerID
		END
	END
	ELSE
	BEGIN
		SELECT @PlayerID = PlayerID FROM Player WHERE GalaxyID = @GalaxyID AND UserID = @UserID
	END
END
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
