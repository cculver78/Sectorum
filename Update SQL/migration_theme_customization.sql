-- ============================================================================
-- SQL Migration: Account-Wide Visual Theme Customization ($0.99)
-- Target Engine: Microsoft SQL Server (SSMS)
--
-- Adds dbo.UserThemePreference table for account-wide theme selection.
-- Reuses dbo.UserCosmeticEntitlement and dbo.UserCosmeticPurchaseHistory
-- for theme purchase entitlements and Stripe audit tracking.
--
-- Note: The application runtime uses SQL Server through System.Data.SqlClient;
-- PostgreSQL and SQLite are not supported runtime engines and require no migration.
-- ============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserThemePreference' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserThemePreference (
        UserID BIGINT NOT NULL PRIMARY KEY,
        SelectedThemeKey VARCHAR(64) NOT NULL DEFAULT 'dark_electric',
        UpdatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO
