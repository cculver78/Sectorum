BEGIN TRANSACTION;

DECLARE @StartDate datetime2 = '2026-01-11 00:00:00';
DECLARE @EndDate   datetime2 = '2028-07-12 00:00:00';

-- Preview rows first
SELECT
    gl.GalaxyLogID,
    gl.GalaxyID,
    gl.PlayerID,
    gl.LogDate,
    gl.Message
FROM dbo.GalaxyLog gl
INNER JOIN dbo.Player p
    ON p.PlayerID = gl.PlayerID
   AND p.GalaxyID = gl.GalaxyID
WHERE p.PlayerName = 'Dark Helmet'
  AND gl.LogDate >= @StartDate
  AND gl.LogDate < @EndDate
  AND (
       gl.Message LIKE 'Dark Helmet arrives%'
    OR gl.Message LIKE 'Dark Helmet warps into the fray%'
    OR gl.Message LIKE 'Dark Helmet has entered the galaxy%'
    OR gl.Message LIKE 'Dark Helmet glides in on%'
    OR gl.Message LIKE 'Dark Helmet emerges from hyperspace%'
    OR gl.Message LIKE 'Dark Helmet appears, altering%'
    OR gl.Message LIKE 'Dark Helmet cruises in%'
    OR gl.Message LIKE 'Dark Helmet drifts in%'
    OR gl.Message LIKE 'Dark Helmet drops out of warp%'
    OR gl.Message LIKE 'Dark Helmet slips through a rift%'
    OR gl.Message LIKE 'Dark Helmet descends like a comet%'
    OR gl.Message LIKE 'Dark Helmet floats in%'
    OR gl.Message LIKE 'Dark Helmet rises from the%'
    OR gl.Message LIKE 'Dark Helmet boots up their warp%'
    OR gl.Message LIKE 'Dark Helmet has arrived%'
    OR gl.Message LIKE 'Dark Helmet streaks across%'
  );

-- Delete the same rows
DELETE gl
FROM dbo.GalaxyLog gl
INNER JOIN dbo.Player p
    ON p.PlayerID = gl.PlayerID
   AND p.GalaxyID = gl.GalaxyID
WHERE p.PlayerName = 'Dark Helmet'
  AND gl.LogDate >= @StartDate
  AND gl.LogDate < @EndDate
  AND (
       gl.Message LIKE 'Dark Helmet arrives%'
    OR gl.Message LIKE 'Dark Helmet warps into the fray%'
    OR gl.Message LIKE 'Dark Helmet glides in on%'
    OR gl.Message LIKE 'Dark Helmet has entered the galaxy%'
    OR gl.Message LIKE 'Dark Helmet emerges from hyperspace%'
    OR gl.Message LIKE 'Dark Helmet appears, altering%'
    OR gl.Message LIKE 'Dark Helmet cruises in%'
    OR gl.Message LIKE 'Dark Helmet drifts in%'
    OR gl.Message LIKE 'Dark Helmet drops out of warp%'
    OR gl.Message LIKE 'Dark Helmet slips through a rift%'
    OR gl.Message LIKE 'Dark Helmet descends like a comet%'
    OR gl.Message LIKE 'Dark Helmet floats in%'
    OR gl.Message LIKE 'Dark Helmet has arrived%'
    OR gl.Message LIKE 'Dark Helmet rises from the%'
    OR gl.Message LIKE 'Dark Helmet boots up their warp%'
    OR gl.Message LIKE 'Dark Helmet streaks across%'
  );

SELECT @@ROWCOUNT AS DeletedRows;

-- Change to COMMIT after confirming the preview.
COMMIT TRANSACTION;
