-- ============================================================================
-- SQL Migration: Account-Wide Custom Player / Commander Picture ($1.00)
-- Target Engine: Microsoft SQL Server (SSMS)
--
-- Adds UserCosmeticEntitlement, UserCosmeticPurchaseHistory,
-- UserPlayerPictureProfile, UserPlayerPicture, and UserPlayerPictureModerationLog,
-- adds stored procedures for account cosmetic lifecycle,
-- and updates GetCorporationMembers to expose picture metadata.
--
-- Note: The application runtime uses SQL Server through System.Data.SqlClient;
-- PostgreSQL and SQLite are not supported runtime engines and require no migration.
-- ============================================================================

-- 1. Create UserCosmeticEntitlement table and indexes
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserCosmeticEntitlement' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserCosmeticEntitlement (
        UserCosmeticEntitlementID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserID BIGINT NOT NULL,
        CosmeticKey VARCHAR(64) NOT NULL,
        Source VARCHAR(64) NOT NULL,
        StripeCustomerID VARCHAR(128) NULL,
        StripeCheckoutSessionID VARCHAR(128) NULL,
        StripePaymentIntentID VARCHAR(128) NULL,
        Status VARCHAR(32) NOT NULL,
        PurchaseDate DATETIME NOT NULL DEFAULT GETDATE(),
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE UNIQUE INDEX UX_UserCosmeticEntitlement_User_Key
    ON dbo.UserCosmeticEntitlement(UserID, CosmeticKey);

    CREATE INDEX IDX_UserCosmeticEntitlement_User
    ON dbo.UserCosmeticEntitlement(UserID);

    CREATE INDEX IDX_UserCosmeticEntitlement_PaymentIntent
    ON dbo.UserCosmeticEntitlement(StripePaymentIntentID)
    WHERE StripePaymentIntentID IS NOT NULL;

    CREATE INDEX IDX_UserCosmeticEntitlement_SessionID
    ON dbo.UserCosmeticEntitlement(StripeCheckoutSessionID)
    WHERE StripeCheckoutSessionID IS NOT NULL;
END
GO

-- 2. Create UserCosmeticPurchaseHistory table for payment auditability
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserCosmeticPurchaseHistory' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserCosmeticPurchaseHistory (
        PurchaseHistoryID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserID BIGINT NOT NULL,
        CosmeticKey VARCHAR(64) NOT NULL,
        Action VARCHAR(32) NOT NULL, -- purchase, payment success, refund, dispute, reservation, or cancellation event
        StripeCustomerID VARCHAR(128) NULL,
        StripeCheckoutSessionID VARCHAR(128) NULL,
        StripePaymentIntentID VARCHAR(128) NULL,
        StripeChargeID VARCHAR(128) NULL,
        StripeEventID VARCHAR(128) NULL,
        AmountMinorUnits BIGINT NULL,
        AmountRefundedMinorUnits BIGINT NULL,
        Currency VARCHAR(8) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_UserCosmeticPurchaseHistory_User
    ON dbo.UserCosmeticPurchaseHistory(UserID, CosmeticKey);

    CREATE INDEX IDX_UserCosmeticPurchaseHistory_PaymentIntent
    ON dbo.UserCosmeticPurchaseHistory(StripePaymentIntentID)
    WHERE StripePaymentIntentID IS NOT NULL;

    CREATE UNIQUE INDEX UX_UserCosmeticPurchaseHistory_EventID
    ON dbo.UserCosmeticPurchaseHistory(StripeEventID)
    WHERE StripeEventID IS NOT NULL;
END
GO

-- Keep the migration safe to rerun if this audit table was created by an earlier build.
IF COL_LENGTH('dbo.UserCosmeticPurchaseHistory', 'StripeChargeID') IS NULL
    ALTER TABLE dbo.UserCosmeticPurchaseHistory ADD StripeChargeID VARCHAR(128) NULL;
IF COL_LENGTH('dbo.UserCosmeticPurchaseHistory', 'StripeEventID') IS NULL
    ALTER TABLE dbo.UserCosmeticPurchaseHistory ADD StripeEventID VARCHAR(128) NULL;
IF COL_LENGTH('dbo.UserCosmeticPurchaseHistory', 'AmountMinorUnits') IS NULL
    ALTER TABLE dbo.UserCosmeticPurchaseHistory ADD AmountMinorUnits BIGINT NULL;
IF COL_LENGTH('dbo.UserCosmeticPurchaseHistory', 'AmountRefundedMinorUnits') IS NULL
    ALTER TABLE dbo.UserCosmeticPurchaseHistory ADD AmountRefundedMinorUnits BIGINT NULL;
IF COL_LENGTH('dbo.UserCosmeticPurchaseHistory', 'Currency') IS NULL
    ALTER TABLE dbo.UserCosmeticPurchaseHistory ADD Currency VARCHAR(8) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IDX_UserCosmeticPurchaseHistory_ChargeID' AND object_id = OBJECT_ID('dbo.UserCosmeticPurchaseHistory'))
    CREATE INDEX IDX_UserCosmeticPurchaseHistory_ChargeID ON dbo.UserCosmeticPurchaseHistory(StripeChargeID) WHERE StripeChargeID IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_UserCosmeticPurchaseHistory_EventID' AND object_id = OBJECT_ID('dbo.UserCosmeticPurchaseHistory'))
    CREATE UNIQUE INDEX UX_UserCosmeticPurchaseHistory_EventID ON dbo.UserCosmeticPurchaseHistory(StripeEventID) WHERE StripeEventID IS NOT NULL;
GO

-- 3. Create UserPlayerPictureProfile table and index
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserPlayerPictureProfile' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserPlayerPictureProfile (
        UserID BIGINT NOT NULL PRIMARY KEY,
        CurrentRevision INT NOT NULL DEFAULT 0,
        EntitlementExpiredDate DATETIME NULL,
        ScheduledDeletionDate DATETIME NULL,
        FilesDeletedDate DATETIME NULL,
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_UserPlayerPictureProfile_Deletion
    ON dbo.UserPlayerPictureProfile(ScheduledDeletionDate)
    WHERE ScheduledDeletionDate IS NOT NULL;
END
GO

-- 4. Create UserPlayerPicture table and indexes
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserPlayerPicture' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserPlayerPicture (
        PictureID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserID BIGINT NOT NULL,
        ModerationStatus VARCHAR(32) NOT NULL, -- 'Pending', 'Approved', 'Rejected', 'Hidden', 'Superseded', 'Canceled'
        FileStatus VARCHAR(32) NOT NULL,       -- 'Stored', 'PendingDeletion', 'Deleting', 'Deleted', 'DeleteFailed'
        FileKey VARCHAR(128) NULL,
        OriginalFilename NVARCHAR(255) NULL,
        MimeType VARCHAR(64) NULL,
        Width INT NULL,
        Height INT NULL,
        FileSize INT NULL,
        ContentHash VARCHAR(128) NOT NULL,
        IsAbusiveBlocked BIT NOT NULL DEFAULT 0,
        SubmissionDate DATETIME NOT NULL DEFAULT GETDATE(),
        ReviewDate DATETIME NULL,
        ReviewingAdminID BIGINT NULL,
        ModerationNote NVARCHAR(500) NULL,
        FilesDeletedDate DATETIME NULL
    );

    CREATE INDEX IDX_UserPlayerPicture_UserID
    ON dbo.UserPlayerPicture(UserID);

    CREATE INDEX IDX_UserPlayerPicture_FileCleanup
    ON dbo.UserPlayerPicture(FileStatus, UserID);

    CREATE UNIQUE INDEX UX_UserPlayerPicture_Approved
    ON dbo.UserPlayerPicture(UserID)
    WHERE ModerationStatus = 'Approved' AND FileStatus = 'Stored';

    CREATE UNIQUE INDEX UX_UserPlayerPicture_Pending
    ON dbo.UserPlayerPicture(UserID)
    WHERE ModerationStatus = 'Pending' AND FileStatus = 'Stored';

    CREATE INDEX IDX_UserPlayerPicture_BlockedHash
    ON dbo.UserPlayerPicture(ContentHash)
    WHERE IsAbusiveBlocked = 1;
END
GO

-- 5. Create UserPlayerPictureModerationLog table and indexes
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserPlayerPictureModerationLog' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserPlayerPictureModerationLog (
        ModerationLogID BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        PictureID BIGINT NOT NULL,
        UserID BIGINT NOT NULL,
        AdminUserID BIGINT NOT NULL,
        Action VARCHAR(32) NOT NULL, -- 'Approve', 'Reject', 'Hide', 'Restore', 'UserUpload', 'UserReplace', 'UserCancel', 'AutoSupersede', 'DeleteFile', 'BlockHash', 'GraceDeletion'
        PreviousModerationStatus VARCHAR(32) NULL,
        NewModerationStatus VARCHAR(32) NULL,
        PreviousFileStatus VARCHAR(32) NULL,
        NewFileStatus VARCHAR(32) NULL,
        Reason NVARCHAR(500) NULL,
        ActionDate DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX IDX_UserPlayerPictureModLog_Picture
    ON dbo.UserPlayerPictureModerationLog(PictureID);

    CREATE INDEX IDX_UserPlayerPictureModLog_User
    ON dbo.UserPlayerPictureModerationLog(UserID);
END
GO

-- 6. Stored Procedure: SaveUserCosmeticEntitlement
IF OBJECT_ID('dbo.SaveUserCosmeticEntitlement', 'P') IS NOT NULL
    DROP PROCEDURE dbo.SaveUserCosmeticEntitlement;
GO
IF NOT EXISTS (SELECT * FROM sys.procedures WHERE name = 'SaveUserCosmeticEntitlement' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    EXEC('
    CREATE PROCEDURE dbo.SaveUserCosmeticEntitlement
        @UserID BIGINT,
        @CosmeticKey VARCHAR(64),
        @Source VARCHAR(64),
        @StripeCustomerID VARCHAR(128) = NULL,
        @StripeCheckoutSessionID VARCHAR(128) = NULL,
        @StripePaymentIntentID VARCHAR(128) = NULL,
        @Status VARCHAR(32),
        @AmountMinorUnits BIGINT = NULL,
        @Currency VARCHAR(8) = NULL,
        @StripeEventID VARCHAR(128) = NULL
    AS
    BEGIN
        SET NOCOUNT ON;
        DECLARE @EffectiveStatus VARCHAR(32) = @Status;
        DECLARE @HistoryAction VARCHAR(32) = @Status;
        DECLARE @HistoryNotes NVARCHAR(500) = @Source;

        -- Stripe can deliver charge/dispute events before checkout.session.completed.
        -- Keep a payment that was already revoked from being reactivated by fulfillment.
        IF @Status = ''active'' AND @StripePaymentIntentID IS NOT NULL
        BEGIN
            SELECT TOP 1 @EffectiveStatus = Action
            FROM dbo.UserCosmeticPurchaseHistory
            WHERE StripePaymentIntentID = @StripePaymentIntentID
              AND Action IN (''refunded'', ''revoked'')
            ORDER BY CreatedDate DESC, PurchaseHistoryID DESC;

            IF @EffectiveStatus <> ''active''
            BEGIN
                SET @HistoryAction = ''checkout_completed_revoked'';
                SET @HistoryNotes = ''Checkout completed after payment revocation; source='' + @Source;
            END
        END

        IF EXISTS (SELECT 1 FROM dbo.UserCosmeticEntitlement WHERE UserID = @UserID AND CosmeticKey = @CosmeticKey)
        BEGIN
            UPDATE dbo.UserCosmeticEntitlement SET
                Source = @Source,
                StripeCustomerID = ISNULL(@StripeCustomerID, StripeCustomerID),
                StripeCheckoutSessionID = ISNULL(@StripeCheckoutSessionID, StripeCheckoutSessionID),
                StripePaymentIntentID = ISNULL(@StripePaymentIntentID, StripePaymentIntentID),
                Status = @EffectiveStatus,
                UpdatedDate = GETDATE()
            WHERE UserID = @UserID AND CosmeticKey = @CosmeticKey;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.UserCosmeticEntitlement (
                UserID, CosmeticKey, Source, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID, Status, PurchaseDate, UpdatedDate
            )
            VALUES (
                @UserID, @CosmeticKey, @Source, @StripeCustomerID, @StripeCheckoutSessionID, @StripePaymentIntentID, @EffectiveStatus, GETDATE(), GETDATE()
            );
        END

        -- Record in audit purchase history whenever the transaction creates or updates payment identifiers
        IF @EffectiveStatus IN (''active'', ''refunded'', ''revoked'', ''pending'', ''canceled'')
           AND (@StripeEventID IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.UserCosmeticPurchaseHistory WHERE StripeEventID = @StripeEventID))
        BEGIN
            INSERT INTO dbo.UserCosmeticPurchaseHistory (
                UserID, CosmeticKey, Action, StripeCustomerID, StripeCheckoutSessionID, StripePaymentIntentID,
                AmountMinorUnits, Currency, StripeEventID, Notes, CreatedDate
            )
            VALUES (
                @UserID, @CosmeticKey, @HistoryAction, @StripeCustomerID, @StripeCheckoutSessionID, @StripePaymentIntentID,
                @AmountMinorUnits, @Currency, @StripeEventID, @HistoryNotes, GETDATE()
            );
        END
    END');
END
GO

-- 7. Stored Procedure: GetActiveUserCosmeticEntitlement
IF NOT EXISTS (SELECT * FROM sys.procedures WHERE name = 'GetActiveUserCosmeticEntitlement' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    EXEC('
    CREATE PROCEDURE dbo.GetActiveUserCosmeticEntitlement
        @UserID BIGINT,
        @CosmeticKey VARCHAR(64)
    AS
    BEGIN
        SET NOCOUNT ON;
        SELECT * FROM dbo.UserCosmeticEntitlement
        WHERE UserID = @UserID AND CosmeticKey = @CosmeticKey AND Status = ''active'';
    END');
END
GO

-- 8. Stored Procedure: GetUserPlayerPictureStatus
IF OBJECT_ID('dbo.GetUserPlayerPictureStatus', 'P') IS NOT NULL
    DROP PROCEDURE dbo.GetUserPlayerPictureStatus;
GO
IF NOT EXISTS (SELECT * FROM sys.procedures WHERE name = 'GetUserPlayerPictureStatus' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    EXEC('
    CREATE PROCEDURE dbo.GetUserPlayerPictureStatus
        @UserID BIGINT
    AS
    BEGIN
        SET NOCOUNT ON;
        SELECT
            ISNULL(p.CurrentRevision, 0) AS CurrentRevision,
            p.EntitlementExpiredDate,
            p.ScheduledDeletionDate,
            app.PictureID AS ApprovedPictureID,
            app.ModerationStatus AS ApprovedModerationStatus,
            app.SubmissionDate AS ApprovedSubmissionDate,
            pend.PictureID AS PendingPictureID,
            pend.ModerationStatus AS PendingModerationStatus,
            pend.SubmissionDate AS PendingSubmissionDate,
            COALESCE(pend.ModerationNote, app.ModerationNote, '''') AS ModerationNote,
            rejected.PictureID AS RejectedPictureID,
            rejected.ReviewDate AS RejectedReviewDate,
            rejected.ModerationNote AS RejectedModerationNote
        FROM dbo.SectorumUser su
        LEFT JOIN dbo.UserPlayerPictureProfile p ON su.UserID = p.UserID
        OUTER APPLY (
            SELECT TOP 1 app.PictureID, app.ModerationStatus, app.SubmissionDate, app.ModerationNote
            FROM dbo.UserPlayerPicture app
            WHERE su.UserID = app.UserID
              AND app.ModerationStatus IN (''Approved'', ''Hidden'') AND app.FileStatus = ''Stored''
            ORDER BY CASE WHEN app.ModerationStatus = ''Approved'' THEN 0 ELSE 1 END,
                     app.SubmissionDate DESC, app.PictureID DESC
        ) app
        LEFT JOIN dbo.UserPlayerPicture pend ON su.UserID = pend.UserID
            AND pend.ModerationStatus = ''Pending'' AND pend.FileStatus = ''Stored''
        OUTER APPLY (
            SELECT TOP 1 r.PictureID, r.ReviewDate, r.ModerationNote
            FROM dbo.UserPlayerPicture r
            WHERE r.UserID = su.UserID AND r.ModerationStatus = ''Rejected''
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.UserPlayerPicture newer
                  WHERE newer.UserID = r.UserID AND newer.SubmissionDate > r.SubmissionDate
              )
            ORDER BY r.ReviewDate DESC, r.PictureID DESC
        ) rejected
        WHERE su.UserID = @UserID;
    END');
END
GO

-- 9. Update GetCorporationMembers to supply picture metadata
CREATE OR ALTER PROCEDURE dbo.GetCorporationMembers
	@GalaxyID BIGINT,
	@CorporationID BIGINT
AS
BEGIN
	SET NOCOUNT ON;
	SELECT p.*, c.CorporationName AS CorporationName,
	       CASE WHEN pic.PictureID IS NOT NULL AND EXISTS (
                SELECT 1 FROM dbo.SectorumUser su
                WHERE su.UserID = p.UserID AND su.Active = 1
                  AND (su.IsSuperAdmin = 1
                       OR EXISTS (
                           SELECT 1 FROM dbo.UserEntitlement ue
                           WHERE ue.UserID = su.UserID AND ue.EntitlementKey = 'private_galaxy_basic'
                             AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                                  OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                       )
                       OR EXISTS (
                           SELECT 1 FROM dbo.UserCosmeticEntitlement ent
                           WHERE ent.UserID = su.UserID AND ent.CosmeticKey = 'custom_player_picture' AND ent.Status = 'active'
                       ))
           ) THEN 1 ELSE 0 END AS HasCustomPlayerPicture,
	       ISNULL(prof.CurrentRevision, 0) AS PlayerPictureRevision
	FROM Player p
	LEFT JOIN Corporation c ON (c.CorporationID = p.CorporationID)
    LEFT JOIN dbo.UserPlayerPictureProfile prof ON p.UserID = prof.UserID
	LEFT JOIN dbo.UserPlayerPicture pic ON p.UserID = pic.UserID AND pic.ModerationStatus = 'Approved' AND pic.FileStatus = 'Stored'
	WHERE p.GalaxyID = @GalaxyID AND p.CorporationID = @CorporationID AND p.Active = 1;
END
GO
