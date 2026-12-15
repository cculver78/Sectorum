-- ============================================================================
-- SQL Migration: 2.0.10 (Personal News retention)
-- Target Engine: Microsoft SQL Server (SSMS)
--
-- News Since Last Login is stored in GalaxyLog with ShowAtLogin = 1. Keep
-- those records for 30 days so commanders can review them from Communications,
-- while preserving the existing short retention window for ordinary log rows.
-- ============================================================================

CREATE OR ALTER PROCEDURE dbo.PurgeOldGalaxyLogs
	@GalaxyID BIGINT,
	@DaysToKeep INT
AS
BEGIN
	SET NOCOUNT ON;

	DELETE FROM GalaxyLog
	WHERE GalaxyID = @GalaxyID
		AND (
			(ShowAtLogin = 0 AND LogDate < DATEADD(DAY, -@DaysToKeep, GETDATE()))
			OR
			(ShowAtLogin = 1 AND LogDate < DATEADD(DAY, -30, GETDATE()))
		);
END
GO
