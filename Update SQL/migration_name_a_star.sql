-------------------------------------------------------------------------------
-- Name a Star Project Migration
-------------------------------------------------------------------------------

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyDecorativeStar' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyDecorativeStar (
        DecorativeStarID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        StarIdentifier VARCHAR(64) NOT NULL,
        Col INT NOT NULL,
        Row INT NOT NULL,
        SubColOffset FLOAT NOT NULL DEFAULT 0.5,
        SubRowOffset FLOAT NOT NULL DEFAULT 0.5,
        StarMagnitude INT NOT NULL DEFAULT 1,
        SpectralClass VARCHAR(4) NOT NULL DEFAULT 'G',
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE UNIQUE INDEX UX_GalaxyDecorativeStar_Identifier
        ON dbo.GalaxyDecorativeStar(GalaxyID, StarIdentifier);

    CREATE UNIQUE INDEX UX_GalaxyDecorativeStar_Coords
        ON dbo.GalaxyDecorativeStar(GalaxyID, Col, Row);
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyStarNamingPurchase' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyStarNamingPurchase (
        PurchaseID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserID BIGINT NOT NULL,
        GalaxyID BIGINT NOT NULL,
        PlanKey VARCHAR(64) NOT NULL,
        CreditsPurchased INT NOT NULL,
        CreditsRemaining INT NOT NULL,
        PaymentStatus VARCHAR(32) NOT NULL DEFAULT 'paid',
        DisputeStatus VARCHAR(32) NOT NULL DEFAULT 'none',
        CreditStatus VARCHAR(32) NOT NULL DEFAULT 'available',
        StripeCustomerID VARCHAR(128) NULL,
        StripeCheckoutSessionID VARCHAR(128) NULL,
        StripePaymentIntentID VARCHAR(128) NULL,
        StripeChargeID VARCHAR(128) NULL,
        AmountMinorUnits BIGINT NULL,
        AmountRefundedMinorUnits BIGINT NULL,
        Currency VARCHAR(8) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_StarNamingPurchase_User_Galaxy
        ON dbo.GalaxyStarNamingPurchase(UserID, GalaxyID, CreditStatus);

    CREATE UNIQUE INDEX UX_StarNamingPurchase_PaymentIntent
        ON dbo.GalaxyStarNamingPurchase(StripePaymentIntentID)
        WHERE StripePaymentIntentID IS NOT NULL;

    CREATE UNIQUE INDEX UX_StarNamingPurchase_SessionID
        ON dbo.GalaxyStarNamingPurchase(StripeCheckoutSessionID)
        WHERE StripeCheckoutSessionID IS NOT NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyStarNamingPaymentEvent' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyStarNamingPaymentEvent (
        PaymentEventID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        PurchaseID BIGINT NULL,
        UserID BIGINT NOT NULL,
        GalaxyID BIGINT NOT NULL,
        EventType VARCHAR(64) NOT NULL,
        StripeEventID VARCHAR(128) NOT NULL,
        StripeCheckoutSessionID VARCHAR(128) NULL,
        StripePaymentIntentID VARCHAR(128) NULL,
        StripeChargeID VARCHAR(128) NULL,
        AmountMinorUnits BIGINT NULL,
        AmountRefundedMinorUnits BIGINT NULL,
        Currency VARCHAR(8) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE UNIQUE INDEX UX_StarNamingPaymentEvent_EventID
        ON dbo.GalaxyStarNamingPaymentEvent(StripeEventID);

    CREATE INDEX IDX_StarNamingPaymentEvent_Purchase
        ON dbo.GalaxyStarNamingPaymentEvent(PurchaseID)
        WHERE PurchaseID IS NOT NULL;

    CREATE INDEX IDX_StarNamingPaymentEvent_PaymentIntent
        ON dbo.GalaxyStarNamingPaymentEvent(StripePaymentIntentID)
        WHERE StripePaymentIntentID IS NOT NULL;

    CREATE INDEX IDX_StarNamingPaymentEvent_SessionID
        ON dbo.GalaxyStarNamingPaymentEvent(StripeCheckoutSessionID)
        WHERE StripeCheckoutSessionID IS NOT NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyStarNamingTransaction' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyStarNamingTransaction (
        TransactionID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserID BIGINT NOT NULL,
        GalaxyID BIGINT NOT NULL,
        PurchaseID BIGINT NULL,
        NamedStarID BIGINT NULL,
        PaymentEventID BIGINT NULL,
        TransactionType VARCHAR(32) NOT NULL,
        CreditDelta INT NOT NULL,
        StripePaymentIntentID VARCHAR(128) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_StarNamingTx_User_Galaxy
        ON dbo.GalaxyStarNamingTransaction(UserID, GalaxyID, CreatedDate);

    CREATE INDEX IDX_StarNamingTx_Purchase
        ON dbo.GalaxyStarNamingTransaction(PurchaseID)
        WHERE PurchaseID IS NOT NULL;

    CREATE INDEX IDX_StarNamingTx_NamedStar
        ON dbo.GalaxyStarNamingTransaction(NamedStarID)
        WHERE NamedStarID IS NOT NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyNamedStar' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyNamedStar (
        NamedStarID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        GalaxyID BIGINT NOT NULL,
        DecorativeStarID BIGINT NOT NULL,
        StarIdentifier VARCHAR(64) NOT NULL,
        UserID BIGINT NOT NULL,
        PlayerID BIGINT NOT NULL,
        PlayerNameAtNaming NVARCHAR(100) NOT NULL,
        DisplayName NVARCHAR(32) NOT NULL,
        OriginalDisplayName NVARCHAR(32) NOT NULL,
        PurchaseID BIGINT NOT NULL,
        FundingTransactionID BIGINT NOT NULL,
        BillingStatus VARCHAR(32) NOT NULL DEFAULT 'funded',
        ModerationStatus VARCHAR(32) NOT NULL DEFAULT 'Approved',
        ModeratedByUserID BIGINT NULL,
        ModeratedDate DATETIME NULL,
        ModerationNote NVARCHAR(500) NULL,
        Active BIT NOT NULL DEFAULT 1,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE UNIQUE INDEX UX_GalaxyNamedStar_DecorativeStar
        ON dbo.GalaxyNamedStar(DecorativeStarID)
        WHERE Active = 1 AND BillingStatus = 'funded' AND ModerationStatus <> 'Revoked';

    CREATE UNIQUE INDEX UX_GalaxyNamedStar_NamePerGalaxy
        ON dbo.GalaxyNamedStar(GalaxyID, DisplayName)
        WHERE Active = 1 AND BillingStatus = 'funded' AND ModerationStatus <> 'Revoked';

    CREATE INDEX IDX_GalaxyNamedStar_Render
        ON dbo.GalaxyNamedStar(GalaxyID)
        INCLUDE (DecorativeStarID, DisplayName, PlayerNameAtNaming)
        WHERE Active = 1 AND BillingStatus = 'funded' AND ModerationStatus = 'Approved';

    CREATE INDEX IDX_GalaxyNamedStar_User
        ON dbo.GalaxyNamedStar(UserID, GalaxyID);

    CREATE INDEX IDX_GalaxyNamedStar_Purchase
        ON dbo.GalaxyNamedStar(PurchaseID);
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GalaxyNamedStarModerationLog' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.GalaxyNamedStarModerationLog (
        ModerationLogID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        NamedStarID BIGINT NOT NULL,
        GalaxyID BIGINT NOT NULL,
        UserID BIGINT NOT NULL,
        AdminUserID BIGINT NOT NULL,
        Action VARCHAR(32) NOT NULL,
        PreviousDisplayName NVARCHAR(32) NULL,
        NewDisplayName NVARCHAR(32) NULL,
        PreviousModerationStatus VARCHAR(32) NULL,
        NewModerationStatus VARCHAR(32) NULL,
        Reason NVARCHAR(500) NULL,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_NamedStarModLog_Star ON dbo.GalaxyNamedStarModerationLog(NamedStarID);
    CREATE INDEX IDX_NamedStarModLog_User ON dbo.GalaxyNamedStarModerationLog(UserID);
    CREATE INDEX IDX_NamedStarModLog_Galaxy ON dbo.GalaxyNamedStarModerationLog(GalaxyID);
END
GO

-------------------------------------------------------------------------------
-- Stored Procedures
-------------------------------------------------------------------------------

IF OBJECT_ID('dbo.GetStarNamingStatus', 'P') IS NOT NULL
    DROP PROCEDURE dbo.GetStarNamingStatus;
GO
CREATE PROCEDURE dbo.GetStarNamingStatus
    @GalaxyID BIGINT,
    @UserID BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    -- Totals
    SELECT
        ISNULL(SUM(CreditsPurchased), 0) AS TotalPurchased,
        ISNULL(SUM(CreditsPurchased - CreditsRemaining), 0) AS TotalConsumed,
        ISNULL(SUM(CreditsRemaining), 0) AS CreditsRemaining
    FROM dbo.GalaxyStarNamingPurchase
    WHERE UserID = @UserID AND GalaxyID = @GalaxyID AND CreditStatus IN ('available', 'exhausted');

    -- Named stars
    SELECT
        ns.NamedStarID,
        ns.DecorativeStarID,
        ds.StarIdentifier,
        ds.Col,
        ds.Row,
        ds.SubColOffset,
        ds.SubRowOffset,
        ns.DisplayName,
        ns.OriginalDisplayName,
        ns.PlayerNameAtNaming,
        ds.StarMagnitude,
        ds.SpectralClass,
        ns.BillingStatus,
        ns.ModerationStatus,
        ns.CreatedDate
    FROM dbo.GalaxyNamedStar ns
    JOIN dbo.GalaxyDecorativeStar ds ON ns.DecorativeStarID = ds.DecorativeStarID
    WHERE ns.UserID = @UserID AND ns.GalaxyID = @GalaxyID AND ns.Active = 1
    ORDER BY ns.CreatedDate DESC;
END
GO

IF OBJECT_ID('dbo.GetVisibleNamedStars', 'P') IS NOT NULL
    DROP PROCEDURE dbo.GetVisibleNamedStars;
GO
CREATE PROCEDURE dbo.GetVisibleNamedStars
    @GalaxyID BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        ns.NamedStarID,
        ns.DecorativeStarID,
        ds.StarIdentifier,
        ds.Col,
        ds.Row,
        ds.SubColOffset,
        ds.SubRowOffset,
        ns.DisplayName,
        ns.PlayerNameAtNaming,
        ds.StarMagnitude,
        ds.SpectralClass
    FROM dbo.GalaxyNamedStar ns
    JOIN dbo.GalaxyDecorativeStar ds ON ns.DecorativeStarID = ds.DecorativeStarID
    WHERE ns.GalaxyID = @GalaxyID
      AND ns.Active = 1
      AND ns.BillingStatus = 'funded'
      AND ns.ModerationStatus = 'Approved';
END
GO

IF OBJECT_ID('dbo.GetEligibleDecorativeStars', 'P') IS NOT NULL
    DROP PROCEDURE dbo.GetEligibleDecorativeStars;
GO
CREATE PROCEDURE dbo.GetEligibleDecorativeStars
    @GalaxyID BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ds.DecorativeStarID, ds.StarIdentifier, ds.Col, ds.Row, ds.SubColOffset, ds.SubRowOffset, ds.StarMagnitude, ds.SpectralClass
    FROM dbo.GalaxyDecorativeStar ds
    WHERE ds.GalaxyID = @GalaxyID
      AND NOT EXISTS (
          SELECT 1 FROM dbo.GalaxyNamedStar ns
          WHERE ns.DecorativeStarID = ds.DecorativeStarID
            AND ns.Active = 1
            AND ns.BillingStatus = 'funded'
            AND ns.ModerationStatus <> 'Revoked'
      );
END
GO

IF OBJECT_ID('dbo.ClaimAndNameStar', 'P') IS NOT NULL
    DROP PROCEDURE dbo.ClaimAndNameStar;
GO
CREATE PROCEDURE dbo.ClaimAndNameStar
    @GalaxyID BIGINT,
    @UserID BIGINT,
    @PlayerID BIGINT,
    @PlayerName NVARCHAR(100),
    @DecorativeStarID BIGINT,
    @DisplayName NVARCHAR(32)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @LockResource NVARCHAR(255) = 'StarNamingBalance:' + CAST(@UserID AS NVARCHAR(20)) + ':' + CAST(@GalaxyID AS NVARCHAR(20));
        DECLARE @LockResult INT;
        EXEC @LockResult = sp_getapplock @Resource = @LockResource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000;

        IF @LockResult < 0
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'LOCK_TIMEOUT' AS ResultCode;
            RETURN;
        END

        DECLARE @LockedForBilling BIT;
        DECLARE @GalaxyClosed BIT;
        DECLARE @GalaxyGameOver BIT;
        SELECT @LockedForBilling = LockedForBilling, @GalaxyClosed = Closed, @GalaxyGameOver = GameOver
        FROM dbo.Galaxy WITH (HOLDLOCK)
        WHERE GalaxyID = @GalaxyID;

        IF @GalaxyClosed IS NULL OR @GalaxyGameOver IS NULL OR @GalaxyClosed = 1 OR @GalaxyGameOver = 1
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'GALAXY_CLOSED' AS ResultCode;
            RETURN;
        END

        IF @LockedForBilling = 1
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'GALAXY_LOCKED_FOR_BILLING' AS ResultCode;
            RETURN;
        END

        DECLARE @StarIdentifier VARCHAR(64);
        SELECT @StarIdentifier = StarIdentifier
        FROM dbo.GalaxyDecorativeStar WITH (UPDLOCK, HOLDLOCK)
        WHERE DecorativeStarID = @DecorativeStarID AND GalaxyID = @GalaxyID;

        IF @StarIdentifier IS NULL
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'STAR_NOT_FOUND' AS ResultCode;
            RETURN;
        END

        DECLARE @ClaimLockResource NVARCHAR(255) = 'StarNamingClaim:' + CAST(@GalaxyID AS NVARCHAR(20)) + ':' + CAST(@DecorativeStarID AS NVARCHAR(20));
        EXEC @LockResult = sp_getapplock @Resource = @ClaimLockResource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000;
        IF @LockResult < 0
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'LOCK_TIMEOUT' AS ResultCode;
            RETURN;
        END

        IF EXISTS (SELECT 1 FROM dbo.GalaxyNamedStar WITH (UPDLOCK, HOLDLOCK)
                   WHERE DecorativeStarID = @DecorativeStarID AND Active = 1
                     AND BillingStatus = 'funded' AND ModerationStatus <> 'Revoked')
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'STAR_ALREADY_CLAIMED' AS ResultCode;
            RETURN;
        END

        IF EXISTS (SELECT 1 FROM dbo.GalaxyNamedStar WITH (UPDLOCK, HOLDLOCK)
                   WHERE GalaxyID = @GalaxyID AND DisplayName = @DisplayName AND Active = 1
                     AND BillingStatus = 'funded' AND ModerationStatus <> 'Revoked')
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'NAME_ALREADY_EXISTS' AS ResultCode;
            RETURN;
        END

        DECLARE @PurchaseID BIGINT = NULL;
        SELECT TOP 1 @PurchaseID = PurchaseID
        FROM dbo.GalaxyStarNamingPurchase WITH (UPDLOCK, ROWLOCK)
        WHERE UserID = @UserID AND GalaxyID = @GalaxyID AND PaymentStatus = 'paid'
          AND CreditStatus = 'available' AND CreditsRemaining > 0
        ORDER BY CreatedDate ASC, PurchaseID ASC;

        IF @PurchaseID IS NULL
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'INSUFFICIENT_CREDITS' AS ResultCode;
            RETURN;
        END

        UPDATE dbo.GalaxyStarNamingPurchase
        SET CreditsRemaining = CreditsRemaining - 1, UpdatedDate = GETDATE()
        WHERE PurchaseID = @PurchaseID AND PaymentStatus = 'paid'
          AND CreditStatus = 'available' AND CreditsRemaining > 0;

        IF @@ROWCOUNT <> 1
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'INSUFFICIENT_CREDITS' AS ResultCode;
            RETURN;
        END

        UPDATE dbo.GalaxyStarNamingPurchase
        SET CreditStatus = 'exhausted', UpdatedDate = GETDATE()
        WHERE PurchaseID = @PurchaseID AND CreditsRemaining = 0;

        DECLARE @FundingTransactionID BIGINT;
        INSERT INTO dbo.GalaxyStarNamingTransaction (UserID, GalaxyID, PurchaseID, TransactionType, CreditDelta, CreatedDate)
        VALUES (@UserID, @GalaxyID, @PurchaseID, 'star_consumption', -1, GETDATE());
        SET @FundingTransactionID = SCOPE_IDENTITY();

        DECLARE @NamedStarID BIGINT;
        INSERT INTO dbo.GalaxyNamedStar (GalaxyID, DecorativeStarID, StarIdentifier, UserID, PlayerID, PlayerNameAtNaming, DisplayName, OriginalDisplayName, PurchaseID, FundingTransactionID, BillingStatus, ModerationStatus, Active, CreatedDate, UpdatedDate)
        VALUES (@GalaxyID, @DecorativeStarID, @StarIdentifier, @UserID, @PlayerID, @PlayerName, @DisplayName, @DisplayName, @PurchaseID, @FundingTransactionID, 'funded', 'Approved', 1, GETDATE(), GETDATE());
        SET @NamedStarID = SCOPE_IDENTITY();

        UPDATE dbo.GalaxyStarNamingTransaction
        SET NamedStarID = @NamedStarID
        WHERE TransactionID = @FundingTransactionID;

        COMMIT TRANSACTION;
        SELECT 'SUCCESS' AS ResultCode, @NamedStarID AS NamedStarID;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID('dbo.RevokeNamedStarForBillingReversal', 'P') IS NOT NULL
    DROP PROCEDURE dbo.RevokeNamedStarForBillingReversal;
GO
CREATE PROCEDURE dbo.RevokeNamedStarForBillingReversal
    @StripePaymentIntentID VARCHAR(128),
    @StripeChargeID VARCHAR(128),
    @StripeEventID VARCHAR(128),
    @EventType VARCHAR(64),
    @AmountMinorUnits BIGINT,
    @AmountRefunded BIGINT,
    @Currency VARCHAR(8),
    @UserID BIGINT,
    @GalaxyID BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF EXISTS (SELECT 1 FROM dbo.GalaxyStarNamingPaymentEvent WITH (UPDLOCK, HOLDLOCK) WHERE StripeEventID = @StripeEventID)
        BEGIN
            COMMIT TRANSACTION;
            RETURN;
        END

        DECLARE @PurchaseID BIGINT;
        DECLARE @CreditsRemaining INT;

        SELECT @PurchaseID = PurchaseID, @UserID = UserID, @GalaxyID = GalaxyID, @CreditsRemaining = CreditsRemaining
        FROM dbo.GalaxyStarNamingPurchase WITH (UPDLOCK, ROWLOCK)
        WHERE StripePaymentIntentID = @StripePaymentIntentID;

        DECLARE @PaymentEventID BIGINT;
        INSERT INTO dbo.GalaxyStarNamingPaymentEvent
            (PurchaseID, UserID, GalaxyID, EventType, StripeEventID, StripePaymentIntentID, StripeChargeID, AmountMinorUnits, AmountRefundedMinorUnits, Currency, CreatedDate)
        VALUES
            (@PurchaseID, ISNULL(@UserID, 0), ISNULL(@GalaxyID, 0), @EventType, @StripeEventID, @StripePaymentIntentID, @StripeChargeID,
             @AmountMinorUnits, @AmountRefunded, @Currency, GETDATE());
        SET @PaymentEventID = SCOPE_IDENTITY();

        IF @PurchaseID IS NOT NULL
        BEGIN
            UPDATE dbo.GalaxyStarNamingPurchase
            SET PaymentStatus = CASE WHEN @EventType = 'charge.refunded' THEN 'refunded' ELSE PaymentStatus END,
                DisputeStatus = CASE WHEN @EventType = 'charge.dispute.lost' THEN 'lost' ELSE DisputeStatus END,
                CreditStatus = 'revoked',
                CreditsRemaining = 0,
                AmountRefundedMinorUnits = COALESCE(@AmountRefunded, AmountRefundedMinorUnits),
                UpdatedDate = GETDATE()
            WHERE PurchaseID = @PurchaseID;

            IF @CreditsRemaining > 0
            BEGIN
                INSERT INTO dbo.GalaxyStarNamingTransaction
                    (UserID, GalaxyID, PurchaseID, PaymentEventID, TransactionType, CreditDelta, StripePaymentIntentID, CreatedDate)
                VALUES
                    (@UserID, @GalaxyID, @PurchaseID, @PaymentEventID,
                     CASE WHEN @EventType = 'charge.dispute.lost' THEN 'dispute_clawback' ELSE 'refund_clawback' END,
                     -@CreditsRemaining, @StripePaymentIntentID, GETDATE());
            END

            UPDATE dbo.GalaxyNamedStar
            SET BillingStatus = CASE WHEN @EventType = 'charge.dispute.lost' THEN 'disputed' ELSE 'refunded' END,
                Active = 0,
                UpdatedDate = GETDATE()
            WHERE PurchaseID = @PurchaseID AND Active = 1 AND BillingStatus = 'funded';
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID('dbo.HandlePartialRefundException', 'P') IS NOT NULL
    DROP PROCEDURE dbo.HandlePartialRefundException;
GO
CREATE PROCEDURE dbo.HandlePartialRefundException
    @StripePaymentIntentID VARCHAR(128),
    @StripeChargeID VARCHAR(128),
    @StripeEventID VARCHAR(128),
    @AmountMinorUnits BIGINT,
    @AmountRefunded BIGINT,
    @Currency VARCHAR(8),
    @UserID BIGINT,
    @GalaxyID BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF EXISTS (SELECT 1 FROM dbo.GalaxyStarNamingPaymentEvent WITH (UPDLOCK, HOLDLOCK) WHERE StripeEventID = @StripeEventID)
        BEGIN
            COMMIT TRANSACTION;
            RETURN;
        END

        DECLARE @PurchaseID BIGINT;
        DECLARE @CreditsRemaining INT;
        SELECT @PurchaseID = PurchaseID, @UserID = UserID, @GalaxyID = GalaxyID
             , @CreditsRemaining = CreditsRemaining
        FROM dbo.GalaxyStarNamingPurchase WITH (UPDLOCK, ROWLOCK)
        WHERE StripePaymentIntentID = @StripePaymentIntentID;

        DECLARE @PaymentEventID BIGINT;
        INSERT INTO dbo.GalaxyStarNamingPaymentEvent
            (PurchaseID, UserID, GalaxyID, EventType, StripeEventID, StripePaymentIntentID, StripeChargeID, AmountMinorUnits, AmountRefundedMinorUnits, Currency, Notes, CreatedDate)
        VALUES
            (@PurchaseID, ISNULL(@UserID, 0), ISNULL(@GalaxyID, 0), 'charge.refund_partial', @StripeEventID,
             @StripePaymentIntentID, @StripeChargeID, @AmountMinorUnits, @AmountRefunded, @Currency, 'partial refund review', GETDATE());
        SET @PaymentEventID = SCOPE_IDENTITY();

        IF @PurchaseID IS NOT NULL
        BEGIN
            UPDATE dbo.GalaxyStarNamingPurchase
            SET PaymentStatus = CASE WHEN PaymentStatus = 'refunded' THEN PaymentStatus ELSE 'partial_refund_review' END,
                CreditStatus = 'revoked',
                CreditsRemaining = 0,
                AmountRefundedMinorUnits = @AmountRefunded,
                Notes = ISNULL(Notes + '; ', '') + 'Partial refund exception occurred. Manual review required.',
                UpdatedDate = GETDATE()
            WHERE PurchaseID = @PurchaseID;

            IF @CreditsRemaining > 0
            BEGIN
                INSERT INTO dbo.GalaxyStarNamingTransaction
                    (UserID, GalaxyID, PurchaseID, PaymentEventID, TransactionType, CreditDelta, StripePaymentIntentID, CreatedDate)
                VALUES
                    (@UserID, @GalaxyID, @PurchaseID, @PaymentEventID, 'refund_clawback', -@CreditsRemaining, @StripePaymentIntentID, GETDATE());
            END
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID('dbo.ModerateNamedStar', 'P') IS NOT NULL
    DROP PROCEDURE dbo.ModerateNamedStar;
GO
CREATE PROCEDURE dbo.ModerateNamedStar
    @NamedStarID BIGINT,
    @AdminUserID BIGINT,
    @Action VARCHAR(32),
    @NewDisplayName NVARCHAR(32) = NULL,
    @Reason NVARCHAR(500) = NULL,
    @ReturnNamingCredit BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @UserID BIGINT;
        DECLARE @GalaxyID BIGINT;
        DECLARE @PurchaseID BIGINT;
        DECLARE @CurrentDisplayName NVARCHAR(32);
        DECLARE @CurrentModerationStatus VARCHAR(32);
        DECLARE @CurrentBillingStatus VARCHAR(32);
        DECLARE @CurrentActive BIT;

        SELECT @UserID = UserID, @GalaxyID = GalaxyID, @PurchaseID = PurchaseID, @CurrentDisplayName = DisplayName,
               @CurrentModerationStatus = ModerationStatus, @CurrentBillingStatus = BillingStatus, @CurrentActive = Active
        FROM dbo.GalaxyNamedStar WITH (UPDLOCK, ROWLOCK)
        WHERE NamedStarID = @NamedStarID;

        IF @UserID IS NULL
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'STAR_NOT_FOUND' AS ResultCode;
            RETURN;
        END

        IF @Action NOT IN ('EditName', 'Hide', 'Restore', 'Revoke')
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'INVALID_ACTION' AS ResultCode;
            RETURN;
        END

        IF @Action = 'Revoke' AND @CurrentModerationStatus = 'Revoked'
        BEGIN
            COMMIT TRANSACTION;
            SELECT 'ALREADY_REVOKED' AS ResultCode;
            RETURN;
        END

        IF @Action = 'EditName'
        BEGIN
            IF @NewDisplayName IS NOT NULL AND @NewDisplayName <> ''
            BEGIN
                UPDATE dbo.GalaxyNamedStar
                SET DisplayName = @NewDisplayName, ModeratedByUserID = @AdminUserID, ModeratedDate = GETDATE(), ModerationNote = @Reason, UpdatedDate = GETDATE()
                WHERE NamedStarID = @NamedStarID;

                INSERT INTO dbo.GalaxyNamedStarModerationLog (NamedStarID, GalaxyID, UserID, AdminUserID, Action, PreviousDisplayName, NewDisplayName, Reason, CreatedDate)
                VALUES (@NamedStarID, @GalaxyID, @UserID, @AdminUserID, @Action, @CurrentDisplayName, @NewDisplayName, @Reason, GETDATE());
            END
        END
        ELSE IF @Action = 'Hide'
        BEGIN
            UPDATE dbo.GalaxyNamedStar
            SET ModerationStatus = 'Hidden', ModeratedByUserID = @AdminUserID, ModeratedDate = GETDATE(), ModerationNote = @Reason, UpdatedDate = GETDATE()
            WHERE NamedStarID = @NamedStarID;

            INSERT INTO dbo.GalaxyNamedStarModerationLog (NamedStarID, GalaxyID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, Reason, CreatedDate)
            VALUES (@NamedStarID, @GalaxyID, @UserID, @AdminUserID, @Action, @CurrentModerationStatus, 'Hidden', @Reason, GETDATE());
        END
        ELSE IF @Action = 'Restore'
        BEGIN
            IF @CurrentModerationStatus <> 'Hidden' OR @CurrentBillingStatus <> 'funded' OR @CurrentActive <> 1
            BEGIN
                COMMIT TRANSACTION;
                SELECT 'STAR_NOT_RESTORABLE' AS ResultCode;
                RETURN;
            END

            UPDATE dbo.GalaxyNamedStar
            SET ModerationStatus = 'Approved', ModeratedByUserID = @AdminUserID, ModeratedDate = GETDATE(), ModerationNote = @Reason, UpdatedDate = GETDATE()
            WHERE NamedStarID = @NamedStarID;

            INSERT INTO dbo.GalaxyNamedStarModerationLog (NamedStarID, GalaxyID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, Reason, CreatedDate)
            VALUES (@NamedStarID, @GalaxyID, @UserID, @AdminUserID, @Action, @CurrentModerationStatus, 'Approved', @Reason, GETDATE());
        END
        ELSE IF @Action = 'Revoke'
        BEGIN
            UPDATE dbo.GalaxyNamedStar
            SET ModerationStatus = 'Revoked', Active = 0, ModeratedByUserID = @AdminUserID, ModeratedDate = GETDATE(), ModerationNote = @Reason, UpdatedDate = GETDATE()
            WHERE NamedStarID = @NamedStarID;

            INSERT INTO dbo.GalaxyNamedStarModerationLog (NamedStarID, GalaxyID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, Reason, CreatedDate)
            VALUES (@NamedStarID, @GalaxyID, @UserID, @AdminUserID, @Action, @CurrentModerationStatus, 'Revoked', @Reason, GETDATE());

            IF @ReturnNamingCredit = 1
            BEGIN
                DECLARE @PaymentStatus VARCHAR(32);
                DECLARE @CreditStatus VARCHAR(32);

                SELECT @PaymentStatus = PaymentStatus, @CreditStatus = CreditStatus
                FROM dbo.GalaxyStarNamingPurchase WITH (UPDLOCK, ROWLOCK)
                WHERE PurchaseID = @PurchaseID;

                IF @PaymentStatus = 'paid' AND @CreditStatus IN ('available', 'exhausted')
                BEGIN
                    UPDATE dbo.GalaxyStarNamingPurchase
                    SET CreditsRemaining = CreditsRemaining + 1, CreditStatus = 'available', UpdatedDate = GETDATE()
                    WHERE PurchaseID = @PurchaseID;

                    INSERT INTO dbo.GalaxyStarNamingTransaction (UserID, GalaxyID, PurchaseID, NamedStarID, TransactionType, CreditDelta, CreatedDate)
                    VALUES (@UserID, @GalaxyID, @PurchaseID, @NamedStarID, 'admin_credit_return', 1, GETDATE());
                END
                ELSE
                BEGIN
                    -- Cannot return credit if financially reversed. Log it.
                    INSERT INTO dbo.GalaxyStarNamingTransaction (UserID, GalaxyID, PurchaseID, NamedStarID, TransactionType, CreditDelta, Notes, CreatedDate)
                    VALUES (@UserID, @GalaxyID, @PurchaseID, @NamedStarID, 'admin_credit_return_skipped', 0, 'Credit return skipped: original purchase was refunded/disputed or expired.', GETDATE());
                END
            END
        END

        COMMIT TRANSACTION;
        SELECT 'SUCCESS' AS ResultCode;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID('dbo.GenerateGalaxyDecorativeStars', 'P') IS NOT NULL
    DROP PROCEDURE dbo.GenerateGalaxyDecorativeStars;
GO
CREATE PROCEDURE dbo.GenerateGalaxyDecorativeStars
    @GalaxyID BIGINT,
    @Seed INT,
    @StarCount INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StarCount IS NULL
    BEGIN
        SELECT @StarCount = TRY_CONVERT(INT, PropValue)
        FROM dbo.ServerProperties
        WHERE PropName = 'StarNaming_DefaultPoolSize';
    END

    SET @StarCount = CASE WHEN @StarCount IS NULL OR @StarCount < 1 THEN 250 ELSE @StarCount END;
    IF @StarCount > 5000 SET @StarCount = 5000;

    IF EXISTS (SELECT 1 FROM dbo.GalaxyDecorativeStar WHERE GalaxyID = @GalaxyID)
        RETURN;

    ;WITH CandidateCoordinates AS
    (
        SELECT DISTINCT s.Col, s.Row
        FROM dbo.Sector s
        WHERE s.GalaxyID = @GalaxyID AND s.SectorNumber > 0
    ),
    CandidateStars AS
    (
        SELECT TOP (@StarCount)
            ROW_NUMBER() OVER (ORDER BY CHECKSUM(@Seed, @GalaxyID, c.Col, c.Row), c.Col, c.Row) AS StarNumber,
            c.Col,
            c.Row
        FROM CandidateCoordinates c
        ORDER BY CHECKSUM(@Seed, @GalaxyID, c.Col, c.Row), c.Col, c.Row
    )
    INSERT INTO dbo.GalaxyDecorativeStar
        (GalaxyID, StarIdentifier, Col, Row, SubColOffset, SubRowOffset, StarMagnitude, SpectralClass)
    SELECT
        @GalaxyID,
        'STAR-G' + CONVERT(VARCHAR(20), @GalaxyID) + '-' + RIGHT('0000' + CONVERT(VARCHAR(10), c.StarNumber), 4),
        c.Col,
        c.Row,
        0.5,
        0.5,
        1 + ABS(CONVERT(BIGINT, CHECKSUM(@Seed, c.Col, c.Row))) % 3,
        CASE ABS(CONVERT(BIGINT, CHECKSUM(@Seed, c.Row, c.Col))) % 7
            WHEN 0 THEN 'O' WHEN 1 THEN 'B' WHEN 2 THEN 'A' WHEN 3 THEN 'F'
            WHEN 4 THEN 'G' WHEN 5 THEN 'K' ELSE 'M'
        END
    FROM CandidateStars c;
END
GO

DECLARE @DefaultStarCount INT = 250;
SELECT @DefaultStarCount = TRY_CONVERT(INT, PropValue)
FROM dbo.ServerProperties
WHERE PropName = 'StarNaming_DefaultPoolSize';
SET @DefaultStarCount = CASE WHEN @DefaultStarCount IS NULL OR @DefaultStarCount < 1 THEN 250 ELSE @DefaultStarCount END;
IF @DefaultStarCount > 5000 SET @DefaultStarCount = 5000;

DECLARE @GalaxyID BIGINT;
DECLARE @Seed INT;
DECLARE GalaxyCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT GalaxyID, Seed
    FROM dbo.Galaxy
    WHERE Active = 1 AND BigBangComplete = 1;
OPEN GalaxyCursor;
FETCH NEXT FROM GalaxyCursor INTO @GalaxyID, @Seed;
WHILE @@FETCH_STATUS = 0
BEGIN
    EXEC dbo.GenerateGalaxyDecorativeStars @GalaxyID = @GalaxyID, @Seed = @Seed, @StarCount = @DefaultStarCount;
    FETCH NEXT FROM GalaxyCursor INTO @GalaxyID, @Seed;
END
CLOSE GalaxyCursor;
DEALLOCATE GalaxyCursor;
