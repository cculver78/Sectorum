/* SQL Server: public-news association export for the dashboard.
   Set SourceTimeZone to the database server timezone used by GETDATE().
   Confirm this setting before exporting. LogDate is a timezone-free DATETIME.
   This does NOT establish that a referenced player was online or acted.
   Export query results as UTF-8 CSV with headers, standard CSV quoting.
   No LoginID, email, password, IP, or session token is exported.
*/
DECLARE @StartLocal DATETIME = '2026-09-17T00:00:00';
DECLARE @EndLocal DATETIME = '2026-10-01T00:00:00'; -- exclusive
DECLARE @SourceTimeZone SYSNAME = 'Eastern Standard Time'; -- VERIFY server timezone

SELECT
    CONVERT(VARCHAR(20), p.UserID) AS player_id, -- stable account, not character ID
    CONVERT(VARCHAR(33), CAST(
        (gl.LogDate AT TIME ZONE @SourceTimeZone AT TIME ZONE 'UTC')
        AS DATETIME2(3)), 126) + 'Z' AS [timestamp],
    g.GalaxyName AS galaxy,
    'public_news' AS event_type,
    p.PlayerName AS player_name,
    gl.Message AS [message],
    'log_association' AS evidence_mode,
    gl.GalaxyLogID AS event_id
FROM dbo.GalaxyLog AS gl
JOIN dbo.Player AS p
    ON p.PlayerID = gl.PlayerID
   AND p.GalaxyID = gl.GalaxyID
JOIN dbo.Galaxy AS g
    ON g.GalaxyID = gl.GalaxyID
WHERE gl.LogDate >= @StartLocal
  AND gl.LogDate < @EndLocal
  AND gl.SystemMessage = 0
  AND gl.PersonalMessage = 0
  AND p.NPC = 0
  AND p.IsAlien = 0
  AND p.UserID > 0
  AND LOWER(LTRIM(RTRIM(p.PlayerName))) <> 'dark helmet'
ORDER BY gl.LogDate, gl.GalaxyLogID;

/* Limitations:
   - PlayerID may identify the affected player, not an active actor.
   - Logs whose Player row was deleted/reset, or PlayerID = 0, are excluded.
   - Current PlayerName is used; historical names may differ.
   - "Dark Helmet" is excluded by current PlayerName.
   - Log cleanup may remove older entries. Missing days do not establish zero play.
   - No current Active filter: that would exclude historically active players.
   - One row per GalaxyLogID, but one incident may generate several news rows.
   - Returning/active counts are labeled news associations in the dashboard.
   - LastLoginDate is a latest-login snapshot, not historical sessions.
   - UpdatedDate on Player/Ship is not a valid human-action timestamp.
   For confirmed engagement, instrument authenticated successful commands with
   account ID, UTC timestamp, galaxy, event type, and a unique event ID. Audit log
   EventType semantics must be inspected before counting retries/errors as actions.
*/
