-- ============================================================================
-- SQL Migration: 2.0.7 (Ship ownership approval workflow)
-- Target Engine: Microsoft SQL Server (SSMS)
-- ============================================================================

IF OBJECT_ID(N'[dbo].[ShipOwnershipApproval]', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ShipOwnershipApproval
    (
        ShipOwnershipApprovalID BIGINT IDENTITY(1,1) NOT NULL,
        GalaxyID BIGINT NOT NULL,
        ShipID BIGINT NOT NULL,
        CorporationID BIGINT NOT NULL,
        RequestingPlayerID BIGINT NOT NULL,
        RequestedClaimAsCorporate BIT NOT NULL,
        RequestedCorporationID BIGINT NOT NULL,
        Status NVARCHAR(20) NOT NULL,
        RequestedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        ExpiresAt DATETIME2 NOT NULL,
        DecidedAt DATETIME2 NULL,
        DecidedByPlayerID BIGINT NULL,
        CONSTRAINT PK_ShipOwnershipApproval PRIMARY KEY (ShipOwnershipApprovalID),
        CONSTRAINT CK_ShipOwnershipApproval_Status
            CHECK (Status IN ('PENDING', 'APPROVED', 'REJECTED', 'CANCELLED', 'EXPIRED', 'CONSUMED'))
    );
END
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IDX_ShipOwnershipApproval_CorporationStatus'
      AND object_id = OBJECT_ID(N'dbo.ShipOwnershipApproval')
)
BEGIN
    CREATE INDEX IDX_ShipOwnershipApproval_CorporationStatus
    ON dbo.ShipOwnershipApproval(GalaxyID, CorporationID, Status, RequestedAt DESC);
END
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IDX_ShipOwnershipApproval_Request'
      AND object_id = OBJECT_ID(N'dbo.ShipOwnershipApproval')
)
BEGIN
    CREATE INDEX IDX_ShipOwnershipApproval_Request
    ON dbo.ShipOwnershipApproval
       (GalaxyID, ShipID, CorporationID, RequestingPlayerID,
        RequestedClaimAsCorporate, RequestedCorporationID, Status, RequestedAt DESC);
END
GO

-- ResetGalaxy and DeleteGalaxy are also updated in General/dbcreate.txt.
-- The deployed application removes this table's galaxy rows immediately after
-- those procedures return so existing installations do not retain stale queue
-- records while their stored procedures are being refreshed.
