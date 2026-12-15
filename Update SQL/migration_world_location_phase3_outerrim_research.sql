-- World location production procedures, Outer Rim, and commander research schema.
-- Apply after migration_world_location_phase2.sql. Safe to rerun.
-- SQL Server is the only supported runtime database; PostgreSQL and SQLite migrations are not applicable.
USE sectorum
GO

IF OBJECT_ID(N'dbo.OuterRimRegion', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OuterRimRegion
(
	RegionID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	GalaxyID BIGINT NOT NULL,
	DirectorEventID BIGINT NULL,
	RegionName NVARCHAR(100) NOT NULL,
	Theme NVARCHAR(50) NOT NULL,
	Status NVARCHAR(20) NOT NULL DEFAULT 'Active',
	AnchorCoreSectorNumber INT NOT NULL,
	CreatedAtUtc DATETIME NOT NULL DEFAULT GETUTCDATE(),
	ExpiresAtUtc DATETIME NOT NULL,
	ResolvedAtUtc DATETIME NULL,
	MetadataJson NVARCHAR(MAX) NULL
)
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimRegion_Galaxy_Status' AND object_id = OBJECT_ID(N'dbo.OuterRimRegion'))
    CREATE INDEX IDX_OuterRimRegion_Galaxy_Status ON dbo.OuterRimRegion(GalaxyID, Status, ExpiresAtUtc)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.OuterRimSector', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OuterRimSector
(
	OuterRimSectorID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	RegionID BIGINT NOT NULL,
	GalaxyID BIGINT NOT NULL,
	LocalSectorNumber INT NOT NULL,
	Col INT NOT NULL,
	Row INT NOT NULL,
	SectorName NVARCHAR(100) NOT NULL,
	SectorType INT NOT NULL,
	NavHaz FLOAT NOT NULL DEFAULT 0,
	HazardType NVARCHAR(50) NULL,
	HazardSeverity INT NOT NULL DEFAULT 0,
	HasRuins BIT NOT NULL DEFAULT 0,
	HasDerelict BIT NOT NULL DEFAULT 0,
	HasOutpost BIT NOT NULL DEFAULT 0,
	CONSTRAINT UX_OuterRimSector_Region_Local UNIQUE (GalaxyID, RegionID, LocalSectorNumber)
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimSector_Region' AND object_id = OBJECT_ID(N'dbo.OuterRimSector'))
    CREATE INDEX IDX_OuterRimSector_Region ON dbo.OuterRimSector(GalaxyID, RegionID, LocalSectorNumber)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.OuterRimWarp', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OuterRimWarp
(
	OuterRimWarpID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	RegionID BIGINT NOT NULL,
	GalaxyID BIGINT NOT NULL,
	FromOuterRimSectorID BIGINT NOT NULL,
	ToOuterRimSectorID BIGINT NOT NULL,
	FromLocalSectorNumber INT NOT NULL,
	ToLocalSectorNumber INT NOT NULL,
	WarpType INT NOT NULL DEFAULT 1,
	RequiredResearchKey NVARCHAR(100) NULL,
	CONSTRAINT UX_OuterRimWarp_Direction UNIQUE (GalaxyID, RegionID, FromLocalSectorNumber, ToLocalSectorNumber)
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimWarp_Region' AND object_id = OBJECT_ID(N'dbo.OuterRimWarp'))
    CREATE INDEX IDX_OuterRimWarp_Region ON dbo.OuterRimWarp(GalaxyID, RegionID, FromLocalSectorNumber)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.OuterRimGateway', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OuterRimGateway
(
	GatewayID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	RegionID BIGINT NOT NULL,
	GalaxyID BIGINT NOT NULL,
	CoreSectorNumber INT NOT NULL,
	EntryLocalSectorNumber INT NOT NULL,
	GatewayType NVARCHAR(50) NOT NULL DEFAULT 'StableRelay',
	StabilityPct INT NOT NULL DEFAULT 100,
	GatewayStabilityHours INT NOT NULL DEFAULT 48,
	IsActive BIT NOT NULL DEFAULT 1,
	PassageCount INT NOT NULL DEFAULT 0,
	CreatedAtUtc DATETIME NOT NULL DEFAULT GETUTCDATE(),
	ExpiresAtUtc DATETIME NOT NULL,
	CONSTRAINT CHK_OuterRimGateway_Stability CHECK (StabilityPct BETWEEN 0 AND 100),
	CONSTRAINT CHK_OuterRimGateway_PassageCount CHECK (PassageCount >= 0)
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimGateway_Galaxy_Active' AND object_id = OBJECT_ID(N'dbo.OuterRimGateway'))
    CREATE INDEX IDX_OuterRimGateway_Galaxy_Active ON dbo.OuterRimGateway(GalaxyID, IsActive, ExpiresAtUtc)
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimGateway_Region' AND object_id = OBJECT_ID(N'dbo.OuterRimGateway'))
    CREATE INDEX IDX_OuterRimGateway_Region ON dbo.OuterRimGateway(GalaxyID, RegionID)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.OuterRimSurvey', N'U') IS NULL
BEGIN
CREATE TABLE dbo.OuterRimSurvey
(
	SurveyID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	GalaxyID BIGINT NOT NULL,
	RegionID BIGINT NOT NULL,
	LocalSectorNumber INT NOT NULL,
	PlayerID BIGINT NOT NULL,
	SurveyTier INT NOT NULL DEFAULT 1,
	SurveyedAtUtc DATETIME NOT NULL DEFAULT GETUTCDATE(),
	CONSTRAINT UX_OuterRimSurvey_PlayerSector UNIQUE (GalaxyID, PlayerID, RegionID, LocalSectorNumber),
	CONSTRAINT CHK_OuterRimSurvey_Tier CHECK (SurveyTier BETWEEN 0 AND 4)
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_OuterRimSurvey_Region' AND object_id = OBJECT_ID(N'dbo.OuterRimSurvey'))
    CREATE INDEX IDX_OuterRimSurvey_Region ON dbo.OuterRimSurvey(GalaxyID, RegionID, PlayerID)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.ResearchProject', N'U') IS NULL
BEGIN
CREATE TABLE dbo.ResearchProject
(
	ProjectID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	Category NVARCHAR(50) NOT NULL,
	ProjectKey NVARCHAR(100) NOT NULL,
	Title NVARCHAR(150) NOT NULL,
	Description NVARCHAR(1000) NOT NULL,
	UnlockKey NVARCHAR(100) NULL,
	IsCorporationProject BIT NOT NULL DEFAULT 0,
	IsGalaxyWide BIT NOT NULL DEFAULT 0
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ResearchProject_ProjectKey' AND object_id = OBJECT_ID(N'dbo.ResearchProject'))
    CREATE UNIQUE INDEX UX_ResearchProject_ProjectKey ON dbo.ResearchProject(ProjectKey)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.ResearchProjectRequirement', N'U') IS NULL
BEGIN
CREATE TABLE dbo.ResearchProjectRequirement
(
	RequirementID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	ProjectID BIGINT NOT NULL,
	RequirementType NVARCHAR(50) NOT NULL,
	TargetAmount INT NOT NULL DEFAULT 1,
	TargetEntityKey NVARCHAR(100) NULL,
	ParametersJson NVARCHAR(MAX) NULL,
	CONSTRAINT FK_ResearchProjectRequirement_Project FOREIGN KEY (ProjectID) REFERENCES dbo.ResearchProject(ProjectID),
	CONSTRAINT CHK_ResearchProjectRequirement_Target CHECK (TargetAmount > 0)
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_ResearchProjectRequirement_Project' AND object_id = OBJECT_ID(N'dbo.ResearchProjectRequirement'))
    CREATE INDEX IDX_ResearchProjectRequirement_Project ON dbo.ResearchProjectRequirement(ProjectID)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.CommanderResearchProgress', N'U') IS NULL
BEGIN
CREATE TABLE dbo.CommanderResearchProgress
(
	ProgressID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	PlayerID BIGINT NOT NULL,
	GalaxyID BIGINT NOT NULL,
	ProjectID BIGINT NOT NULL,
	Status NVARCHAR(20) NOT NULL DEFAULT 'Eligible',
	CompletedAtUtc DATETIME NULL,
	CONSTRAINT UX_CommanderResearchProgress_PlayerProject UNIQUE (GalaxyID, PlayerID, ProjectID),
	CONSTRAINT FK_CommanderResearchProgress_Project FOREIGN KEY (ProjectID) REFERENCES dbo.ResearchProject(ProjectID),
	CONSTRAINT CHK_CommanderResearchProgress_Status CHECK (Status IN ('Locked', 'Eligible', 'InProgress', 'Completed'))
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_CommanderResearchProgress_Player' AND object_id = OBJECT_ID(N'dbo.CommanderResearchProgress'))
    CREATE INDEX IDX_CommanderResearchProgress_Player ON dbo.CommanderResearchProgress(GalaxyID, PlayerID, Status)
GO
--------------------------------------------
IF OBJECT_ID(N'dbo.CommanderResearchRequirementProgress', N'U') IS NULL
BEGIN
CREATE TABLE dbo.CommanderResearchRequirementProgress
(
	ProgressReqID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
	GalaxyID BIGINT NOT NULL,
	PlayerID BIGINT NOT NULL,
	RequirementID BIGINT NOT NULL,
	CurrentAmount INT NOT NULL DEFAULT 0,
	IsSatisfied BIT NOT NULL DEFAULT 0,
	LastUpdatedAtUtc DATETIME NOT NULL DEFAULT GETUTCDATE(),
	CONSTRAINT UX_CommanderResearchRequirementProgress_PlayerReq UNIQUE (GalaxyID, PlayerID, RequirementID),
	CONSTRAINT FK_CommanderResearchRequirementProgress_Requirement FOREIGN KEY (RequirementID) REFERENCES dbo.ResearchProjectRequirement(RequirementID),
	CONSTRAINT CHK_CommanderResearchRequirementProgress_Amount CHECK (CurrentAmount >= 0)
)
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_CommanderResearchRequirementProgress_Player' AND object_id = OBJECT_ID(N'dbo.CommanderResearchRequirementProgress'))
    CREATE INDEX IDX_CommanderResearchRequirementProgress_Player ON dbo.CommanderResearchRequirementProgress(GalaxyID, PlayerID)
GO
IF NOT EXISTS (SELECT 1 FROM dbo.ResearchProject WHERE ProjectKey = 'outer_rim_survey_protocol')
BEGIN
	INSERT INTO dbo.ResearchProject (Category, ProjectKey, Title, Description, UnlockKey, IsCorporationProject, IsGalaxyWide)
	VALUES ('ScientificResearch', 'outer_rim_survey_protocol', 'Outer Rim Survey Protocol',
		'Survey five distinct Outer Rim sectors to establish a reliable navigation baseline.', 'outer_rim_survey_protocol', 0, 0)
END
GO
IF NOT EXISTS (
	SELECT 1 FROM dbo.ResearchProjectRequirement req
	INNER JOIN dbo.ResearchProject project ON project.ProjectID = req.ProjectID
	WHERE project.ProjectKey = 'outer_rim_survey_protocol' AND req.RequirementType = 'SurveyOuterRimSectors')
BEGIN
	INSERT INTO dbo.ResearchProjectRequirement (ProjectID, RequirementType, TargetAmount)
	SELECT ProjectID, 'SurveyOuterRimSectors', 5
	FROM dbo.ResearchProject WHERE ProjectKey = 'outer_rim_survey_protocol'
END
GO

CREATE OR ALTER PROCEDURE dbo.SaveShip
  @ShipID BIGINT OUTPUT,
  @GalaxyID BIGINT,
  @OwningPlayerID BIGINT,
  @OwningCorporationID BIGINT,
  @ShipClassKey NVARCHAR(100),
  @ShipMake INT,
  @ShipName NVARCHAR(100),
  @LocationType NVARCHAR(20),
  @CurrentSectorNumber INT,
  @CurrentOuterRimRegionID BIGINT = NULL,
  @CurrentOuterRimSectorNumber INT = NULL,
  @LastLocationType NVARCHAR(20),
  @LastSectorNumber INT,
  @LastOuterRimRegionID BIGINT = NULL,
  @LastOuterRimSectorNumber INT = NULL,
  @SectorEntryStatus INT,
  @SectorEntryReport NVARCHAR(MAX) NULL,
  @LandingReport NVARCHAR(MAX) NULL,
  @TotalHolds INT,
  @Fighters INT,
  @Shields INT,
  @CurrentPortID BIGINT,
  @DockDate DATETIME,
  @FailedOfferPortID BIGINT,
  @FailedOfferCount INT,
  @PortCount INT,
  @CurrentPlanetID BIGINT,
  @LandingCount INT,
  @KillCount INT,
  @FuelHolds INT,
  @OrganicsHolds INT,
  @EquipmentHolds INT,
  @ColonistHolds INT,
  @Credits BIGINT,
  @TrackerAttached BIT,
  @TrackerOwningPlayerID BIGINT,
  @TrackerOwningCorporationID BIGINT,
  @Cloaked BIT,
  @DaysCloaked FLOAT,
  @FreeNameChangeUsed BIT,
  @Piloted BIT,
  @Password NVARCHAR(250) NULL,
  @TowingShipID BIGINT,
  @BeingTowedByShipID BIGINT,
  @Disabled BIT,
  @Active BIT,
  @OriginalOwnerName NVARCHAR(100),
  @TradeRouteName NVARCHAR(100),
  @TradeRouteGoodsAllocation NVARCHAR(20),
  @TradeRoutePath NVARCHAR(200),
  @LastRouteResult NVARCHAR(100),
  @LastRouteEarnings INT,
  @StealthModeEnabled BIT,
  @HasAlienTradeGood BIT,
  @ColonyRouteName NVARCHAR(100),
  @ColonyRoutePath NVARCHAR(200),
  @ColonyRoutePlanetID BIGINT,
  @LastColonyRouteResult NVARCHAR(100),
  @LastColonyRouteColonists INT,
  @NpcRole INT,
  @NpcFaction INT
AS
BEGIN
	SET NOCOUNT ON;

	DECLARE @RequestedPlanetID BIGINT = @CurrentPlanetID;
	DECLARE @RequestedPortID BIGINT = @CurrentPortID;
	DECLARE @StartedTransaction BIT = 0;

	BEGIN TRY
		IF @@TRANCOUNT = 0 AND (@RequestedPlanetID <> 0 OR @RequestedPortID <> 0)
		BEGIN
			BEGIN TRANSACTION;
			SET @StartedTransaction = 1;
		END

		-- A ship can occupy open space, one planet, or one port. Planet takes
		-- precedence if a caller supplies two valid location IDs. Holding the
		-- referenced row through the save prevents a concurrent location move
		-- from reintroducing a sector mismatch.
		SET @CurrentPlanetID = 0;
		SET @CurrentPortID = 0;

		IF @RequestedPlanetID <> 0
		BEGIN
			SELECT @CurrentPlanetID = p.PlanetID,
				@CurrentSectorNumber = p.SectorNumber
			FROM dbo.Planet p WITH (REPEATABLEREAD, ROWLOCK)
			WHERE p.GalaxyID = @GalaxyID
				AND p.PlanetID = @RequestedPlanetID;
		END

		IF @CurrentPlanetID = 0 AND @RequestedPortID <> 0
		BEGIN
			SELECT @CurrentPortID = p.PortID,
				@CurrentSectorNumber = p.SectorNumber
			FROM dbo.Port p WITH (REPEATABLEREAD, ROWLOCK)
			WHERE p.GalaxyID = @GalaxyID
				AND p.PortID = @RequestedPortID;
		END

		IF @ShipID = 0
		BEGIN
	INSERT INTO Ship
	(
		GalaxyID, OwningPlayerID, OwningCorporationID, ShipClassKey, ShipMake, ShipName,
		LocationType, CurrentSectorNumber, CurrentOuterRimRegionID, CurrentOuterRimSectorNumber,
		LastLocationType, LastSectorNumber, LastOuterRimRegionID, LastOuterRimSectorNumber,
		SectorEntryStatus, SectorEntryReport, LandingReport,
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
		@OwningPlayerID,
		@OwningCorporationID,
		@ShipClassKey,
		@ShipMake,
		@ShipName,
		@LocationType,
		@CurrentSectorNumber,
		@CurrentOuterRimRegionID,
		@CurrentOuterRimSectorNumber,
		@LastLocationType,
		@LastSectorNumber,
		@LastOuterRimRegionID,
		@LastOuterRimSectorNumber,
		@SectorEntryStatus,
		@SectorEntryReport,
		@LandingReport,
		@TotalHolds,
		@Fighters,
		@Shields,
		@CurrentPortID,
		@DockDate,
		@FailedOfferPortID,
		@FailedOfferCount,
		@PortCount,
		@CurrentPlanetID,
		@LandingCount,
		@KillCount,
		@FuelHolds,
		@OrganicsHolds,
		@EquipmentHolds,
		@ColonistHolds,
		@Credits,
		@TrackerAttached,
		@TrackerOwningPlayerID,
		@TrackerOwningCorporationID,
		@Cloaked,
		@DaysCloaked,
		@FreeNameChangeUsed,
		@Piloted,
		@Password,
		@TowingShipID,
		@BeingTowedByShipID,
		@Disabled,
		GETDATE(),
		GETDATE(),
		1,
		@OriginalOwnerName,
		@TradeRouteName,
		@TradeRouteGoodsAllocation,
		@TradeRoutePath,
		@LastRouteResult,
		@LastRouteEarnings,
		@StealthModeEnabled,
		@HasAlienTradeGood,
		@ColonyRouteName,
		@ColonyRoutePath,
		@ColonyRoutePlanetID,
		@LastColonyRouteResult,
		@LastColonyRouteColonists,
		@NpcRole,
		@NpcFaction
	)

	SET @ShipID = SCOPE_IDENTITY()
		END
		ELSE
		BEGIN
	UPDATE Ship SET
		OwningPlayerID = @OwningPlayerID,
		OwningCorporationID = @OwningCorporationID,
		ShipClassKey =	@ShipClassKey,
		ShipMake = @ShipMake,
		ShipName = @ShipName,
		LocationType = @LocationType,
		CurrentSectorNumber = @CurrentSectorNumber,
		CurrentOuterRimRegionID = @CurrentOuterRimRegionID,
		CurrentOuterRimSectorNumber = @CurrentOuterRimSectorNumber,
		LastLocationType = @LastLocationType,
		LastSectorNumber = @LastSectorNumber,
		LastOuterRimRegionID = @LastOuterRimRegionID,
		LastOuterRimSectorNumber = @LastOuterRimSectorNumber,
		SectorEntryStatus = @SectorEntryStatus,
		SectorEntryReport = @SectorEntryReport,
		LandingReport = @LandingReport,
		TotalHolds = @TotalHolds,
		Fighters = @Fighters,
		Shields = @Shields,
		CurrentPortID = @CurrentPortID,
		DockDate = @DockDate,
		FailedOfferPortID = @FailedOfferPortID,
		FailedOfferCount = @FailedOfferCount,
		PortCount = @PortCount,
		CurrentPlanetID = @CurrentPlanetID,
		LandingCount = @LandingCount,
		KillCount = @KillCount,
		FuelHolds = @FuelHolds,
		OrganicsHolds = @OrganicsHolds,
		EquipmentHolds = @EquipmentHolds,
		ColonistHolds = @ColonistHolds,
		Credits = @Credits,
		TrackerAttached = @TrackerAttached,
		TrackerOwningPlayerID = @TrackerOwningPlayerID,
		TrackerOwningCorporationID = @TrackerOwningCorporationID,
		Cloaked = @Cloaked,
		DaysCloaked = @DaysCloaked,
		FreeNameChangeUsed = @FreeNameChangeUsed,
		Piloted = @Piloted,
		Password = @Password,
		TowingShipID = @TowingShipID,
		BeingTowedByShipID = @BeingTowedByShipID,
		Disabled = @Disabled,
		UpdatedDate = GETDATE(),
		Active = @Active,
		OriginalOwnerName = @OriginalOwnerName,
		TradeRouteName = @TradeRouteName,
		TradeRouteGoodsAllocation = @TradeRouteGoodsAllocation,
		TradeRoutePath = @TradeRoutePath,
		LastRouteResult = @LastRouteResult,
		LastRouteEarnings = @LastRouteEarnings,
		StealthModeEnabled = @StealthModeEnabled,
		HasAlienTradeGood = @HasAlienTradeGood,
		ColonyRouteName = @ColonyRouteName,
		ColonyRoutePath = @ColonyRoutePath,
		ColonyRoutePlanetID = @ColonyRoutePlanetID,
		LastColonyRouteResult = @LastColonyRouteResult,
		LastColonyRouteColonists = @LastColonyRouteColonists,
		NpcRole = @NpcRole,
		NpcFaction = @NpcFaction
	WHERE ShipID = @ShipID
		END

		IF @StartedTransaction = 1
			COMMIT TRANSACTION;

		SELECT @CurrentSectorNumber AS CurrentSectorNumber,
			@CurrentPlanetID AS CurrentPlanetID,
			@CurrentPortID AS CurrentPortID;
	END TRY
	BEGIN CATCH
		IF @StartedTransaction = 1 AND XACT_STATE() <> 0
			ROLLBACK TRANSACTION;
		THROW;
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.SavePlayer
	@PlayerID BIGINT,
	@GalaxyID BIGINT,
	@UserID BIGINT,
	@PlayerName NVARCHAR(100),
	@CurrentShipID BIGINT,
	@BankCredits BIGINT,
	@LocationType NVARCHAR(20),
  @CurrentSectorNumber INT,
  @CurrentOuterRimRegionID BIGINT = NULL,
  @CurrentOuterRimSectorNumber INT = NULL,
	@LastLocationType NVARCHAR(20),
  @LastSectorNumber INT,
  @LastOuterRimRegionID BIGINT = NULL,
  @LastOuterRimSectorNumber INT = NULL,
	@CorporationID BIGINT,
	@TurnsLeft INT,
	@KillCount INT,
	@DeathCount INT,
	@EventsSeen NVARCHAR(MAX),
	@FreeNameChangeUsed BIT,
	@Alignment INT,
	@Experience BIGINT,
	@CurrentLevel INT,
	@Active BIT,
	@Dead BIT,
	@Commissioned BIT,
	@PlayerArrivalMessage NVARCHAR(500),
	@ActiveCasinoGame NVARCHAR(20),
	@CasinoGameStarted DATETIME,
	@CasinoGameData NVARCHAR(MAX),
	@OutstandingLoanBalance BIGINT,
	@LoanDaysOutstanding INT,
	@LifetimeLoansTaken INT,
	@WantedByMafia BIT,
	@NPC BIT,
	@IsAlien BIT,
	@AlienClass NVARCHAR(20),
	@TradeAllies NVARCHAR(100),
	@HomeworldsReached NVARCHAR(100),
	@EnemyAliens NVARCHAR(100),
	@ArtifactsCollected INT,
	@AdventuresExplored INT,
	@Achievements NVARCHAR(200),
	@SaveAchievements BIT,
	@ActiveQuestID BIGINT,
	@QuestsCompleted INT,
	@HomeworldsDefeated INT,
	@DiscoveredCaprica BIT,
	@ShowTips BIT,
	@TurnBonusesClaimed NVARCHAR(500),
	@LoginStreak INT,
	@LastTurnRegenDate DATETIME
AS
BEGIN
	IF @PlayerID <> 0
	BEGIN
		UPDATE Player SET
			UserID = @UserID,
			PlayerName = @PlayerName,
			CurrentShipID = @CurrentShipID,
			BankCredits = @BankCredits,
			LocationType = @LocationType,
		CurrentSectorNumber = @CurrentSectorNumber,
		CurrentOuterRimRegionID = @CurrentOuterRimRegionID,
		CurrentOuterRimSectorNumber = @CurrentOuterRimSectorNumber,
			LastLocationType = @LastLocationType,
		LastSectorNumber = @LastSectorNumber,
		LastOuterRimRegionID = @LastOuterRimRegionID,
		LastOuterRimSectorNumber = @LastOuterRimSectorNumber,
			CorporationID = @CorporationID,
			TurnsLeft = @TurnsLeft,
			KillCount = @KillCount,
			DeathCount = @DeathCount,
			EventsSeen = @EventsSeen,
			FreeNameChangeUsed = @FreeNameChangeUsed,
			Alignment = @Alignment,
			Experience = @Experience,
			CurrentLevel = @CurrentLevel,
			Active = @Active,
			Dead = @Dead,
			Commissioned = @Commissioned,
			PlayerArrivalMessage = @PlayerArrivalMessage,
			UpdatedDate = GETDATE(),
			ActiveCasinoGame = @ActiveCasinoGame,
			CasinoGameStarted = @CasinoGameStarted,
			CasinoGameData = @CasinoGameData,
			OutstandingLoanBalance = @OutstandingLoanBalance,
			LoanDaysOutstanding = @LoanDaysOutstanding,
			LifetimeLoansTaken = @LifetimeLoansTaken,
			WantedByMafia = @WantedByMafia,
			NPC = @NPC,
			IsAlien = @IsAlien,
			AlienClass = @AlienClass,
			TradeAllies = @TradeAllies,
			HomeworldsReached = @HomeworldsReached,
			EnemyAliens = @EnemyAliens,
			ArtifactsCollected = @ArtifactsCollected,
			AdventuresExplored = @AdventuresExplored,
			Achievements = (CASE WHEN @SaveAchievements = 1 THEN @Achievements ELSE Achievements END),
			ActiveQuestID = @ActiveQuestID,
			QuestsCompleted = @QuestsCompleted,
			HomeworldsDefeated = @HomeworldsDefeated,
			DiscoveredCaprica = @DiscoveredCaprica,
			ShowTips = @ShowTips,
			TurnBonusesClaimed = @TurnBonusesClaimed,
			LoginStreak = @LoginStreak,
			LastTurnRegenDate = @LastTurnRegenDate

		WHERE PlayerID = @PlayerID
	END
END
GO

-- Keep planet relocation compatible with the world-location check constraints.
-- Older deployments of the Exturn/towing migration only changed CurrentSectorNumber,
-- leaving a former Outer Rim LastLocationType paired with core-only sector columns.
CREATE OR ALTER PROCEDURE dbo.MovePlanetAndShipsOnPlanet
	@GalaxyID BIGINT,
	@PlanetID BIGINT,
	@CurrentSectorNumber INT,
	@DestinationSectorNumber INT,
	@FuelCost INT,
	@TurnsNeeded INT,
	@MovingPlayerID BIGINT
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
			IF @StartedTransaction = 1 AND @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
			ELSE IF @SavepointCreated = 1 AND XACT_STATE() = 1 ROLLBACK TRANSACTION MovePlanetAndShips;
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
			IF @StartedTransaction = 1 AND @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
			ELSE IF @SavepointCreated = 1 AND XACT_STATE() = 1 ROLLBACK TRANSACTION MovePlanetAndShips;
			SELECT CAST(0 AS BIT) AS MoveSucceeded, CAST(0 AS BIGINT) AS ShipID,
				CAST(0 AS BIGINT) AS OwningPlayerID, CAST(0 AS INT) AS PreviousSectorNumber;
			RETURN;
		END;

		UPDATE Ship
		SET LastLocationType = LocationType,
			LastSectorNumber = CurrentSectorNumber,
			LastOuterRimRegionID = CurrentOuterRimRegionID,
			LastOuterRimSectorNumber = CurrentOuterRimSectorNumber,
			LocationType = 'Core',
			CurrentSectorNumber = @DestinationSectorNumber,
			CurrentOuterRimRegionID = NULL,
			CurrentOuterRimSectorNumber = NULL,
			UpdatedDate = GETDATE()
		OUTPUT inserted.ShipID, inserted.OwningPlayerID, deleted.CurrentSectorNumber
			INTO @MovedShips (ShipID, OwningPlayerID, PreviousSectorNumber)
		WHERE GalaxyID = @GalaxyID AND CurrentPlanetID = @PlanetID;

		UPDATE p
		SET LastLocationType = p.LocationType,
			LastSectorNumber = p.CurrentSectorNumber,
			LastOuterRimRegionID = p.CurrentOuterRimRegionID,
			LastOuterRimSectorNumber = p.CurrentOuterRimSectorNumber,
			LocationType = 'Core',
			CurrentSectorNumber = @DestinationSectorNumber,
			CurrentOuterRimRegionID = NULL,
			CurrentOuterRimSectorNumber = NULL,
			UpdatedDate = GETDATE()
		FROM Player p
		JOIN @MovedShips ms ON ms.OwningPlayerID = p.PlayerID
		JOIN Ship s ON s.ShipID = ms.ShipID AND s.GalaxyID = @GalaxyID
		WHERE p.GalaxyID = @GalaxyID AND p.CurrentShipID = ms.ShipID AND s.Piloted = 1;

		UPDATE AlienClass
		SET HomeworldSectorNumber = @DestinationSectorNumber
		WHERE GalaxyID = @GalaxyID AND HomeworldPlanetID = @PlanetID;

		IF @StartedTransaction = 1 COMMIT TRANSACTION;

		IF EXISTS (SELECT 1 FROM @MovedShips)
			SELECT CAST(1 AS BIT) AS MoveSucceeded, ShipID, OwningPlayerID, PreviousSectorNumber FROM @MovedShips;
		ELSE
			SELECT CAST(1 AS BIT) AS MoveSucceeded, CAST(0 AS BIGINT) AS ShipID,
				CAST(0 AS BIGINT) AS OwningPlayerID, CAST(0 AS INT) AS PreviousSectorNumber;
	END TRY
	BEGIN CATCH
		IF @StartedTransaction = 1 AND @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
		ELSE IF @SavepointCreated = 1 AND XACT_STATE() = 1 ROLLBACK TRANSACTION MovePlanetAndShips;
		THROW;
	END CATCH;
END;
GO
