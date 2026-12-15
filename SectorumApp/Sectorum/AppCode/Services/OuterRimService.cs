using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Configuration;
using Newtonsoft.Json;
using Sectorum;
using Sectorum.Database;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class OuterRimService
    {
        private readonly DatabaseHelper db = new DatabaseHelper();
        private readonly GalaxyManager galaxyManager;

        private sealed class LifecycleNotice
        {
            public long GalaxyID { get; set; }
            public GalaxyLog Log { get; set; }
            public string Message { get; set; }
        }

        public OuterRimService(GalaxyManager galaxyManager)
        {
            this.galaxyManager = galaxyManager;
        }

        // Configuration helper for emergency recovery sector
        private int GetEmergencyRecoverySector()
        {
            if (int.TryParse(ConfigurationManager.AppSettings["OuterRimEmergencyRecoverySector"], out int sector))
            {
                return sector;
            }
            return 1; // Default to Sector 1 if not configured
        }

        public OuterRimRegion CreateRegion(long galaxyId, string templateName, int coreSectorNumber, int durationHours)
        {
            templateName = templateName?.Trim();
            if (galaxyId <= 0 || string.IsNullOrWhiteSpace(templateName) || templateName.Length > 50
                || coreSectorNumber <= 0 || durationHours <= 0)
                throw new ArgumentException("A galaxy, theme, core sector, and positive duration are required.");

            DateTime now = DateTime.UtcNow;
            DateTime expiresAt = now.AddHours(durationHours);
            long regionId = 0;
            db.ExecuteTransaction((connection, transaction) =>
            {
                regionId = CreateRegionInTransaction(connection, transaction, galaxyId,
                    templateName + " Cluster", templateName, coreSectorNumber, now, expiresAt, null);
            });

            return GetRegion(regionId);
        }

        public OuterRimGateway OpenGateway(long regionId, int coreSectorNumber, string gatewayType, int stabilityHours)
        {
            gatewayType = gatewayType?.Trim();
            if (regionId <= 0 || coreSectorNumber <= 0 || string.IsNullOrWhiteSpace(gatewayType)
                || gatewayType.Length > 50 || stabilityHours <= 0)
                throw new ArgumentException("A region, core sector, gateway type, and positive stability duration are required.");

            DateTime now = DateTime.UtcNow;
            DateTime expiresAt = now.AddHours(stabilityHours);
            long gatewayId = 0;
            db.ExecuteTransaction((connection, transaction) =>
            {
                gatewayId = OpenGatewayInTransaction(connection, transaction, regionId, coreSectorNumber,
                    gatewayType, stabilityHours, now, expiresAt);
            });

            return GetGateway(gatewayId);
        }

        private long CreateRegionInTransaction(SqlConnection connection, SqlTransaction transaction,
            long galaxyId, string regionName, string theme, int coreSectorNumber,
            DateTime now, DateTime expiresAt, long? directorEventId)
        {
            EnsureCoreSectorExists(connection, transaction, galaxyId, coreSectorNumber);
            Random rng = new Random();
            int numSectors = rng.Next(10, 20);
            string[] hazards = { "Radiation", "GravShear", "IonStorm", "HullStress" };
            double hazardChance = 0.3;
            double ruinsChance = 0.2;
            switch ((theme ?? "").Trim())
            {
                case "Ruins":
                    hazards = new[] { "Radiation", "GravShear" };
                    hazardChance = 0.2;
                    ruinsChance = 0.55;
                    break;
                case "Nebular":
                    hazards = new[] { "GravShear", "IonStorm" };
                    hazardChance = 0.45;
                    ruinsChance = 0.05;
                    break;
                case "Biohazard":
                    hazards = new[] { "Radiation", "HullStress" };
                    hazardChance = 0.45;
                    ruinsChance = 0.1;
                    break;
                case "MachineGraveyard":
                    hazards = new[] { "IonStorm", "HullStress" };
                    hazardChance = 0.4;
                    ruinsChance = 0.45;
                    break;
            }

            long regionId = Convert.ToInt64(db.ExecuteScalar(connection, transaction, @"
                INSERT INTO OuterRimRegion
                    (GalaxyID, DirectorEventID, RegionName, Theme, Status, AnchorCoreSectorNumber, CreatedAtUtc, ExpiresAtUtc)
                OUTPUT INSERTED.RegionID
                VALUES (@Gal, @EventID, @Name, @Theme, 'Active', @Anchor, @Now, @Exp)",
                new Dictionary<string, object> {
                    { "@Gal", galaxyId }, { "@EventID", (object)directorEventId ?? DBNull.Value },
                    { "@Name", regionName }, { "@Theme", theme }, { "@Anchor", coreSectorNumber },
                    { "@Now", now }, { "@Exp", expiresAt }
                }));

            for (int i = 1; i <= numSectors; i++)
            {
                string hazType = null;
                int severity = 0;
                if (rng.NextDouble() < hazardChance)
                {
                    hazType = hazards[rng.Next(hazards.Length)];
                    severity = rng.Next(1, 4);
                }

                db.ExecuteNonQuery(connection, transaction, @"
                    INSERT INTO OuterRimSector (RegionID, GalaxyID, LocalSectorNumber, Col, Row, SectorName, SectorType, NavHaz, HazardType, HazardSeverity, HasRuins)
                    VALUES (@Reg, @Gal, @Loc, @Col, @Row, @Name, 1, 0, @HazT, @HazS, @Ruins)",
                    new Dictionary<string, object> {
                        { "@Reg", regionId }, { "@Gal", galaxyId }, { "@Loc", i },
                        { "@Col", rng.Next(0, 100) }, { "@Row", rng.Next(0, 100) },
                        { "@Name", "OR-" + regionId + "-" + i },
                        { "@HazT", (object)hazType ?? DBNull.Value }, { "@HazS", severity },
                        { "@Ruins", rng.NextDouble() < ruinsChance }
                    });
            }

            for (int i = 1; i < numSectors; i++)
            {
                InsertWarp(connection, transaction, galaxyId, regionId, i, i + 1);
                InsertWarp(connection, transaction, galaxyId, regionId, i + 1, i);
            }

            return regionId;
        }

        private long OpenGatewayInTransaction(SqlConnection connection, SqlTransaction transaction,
            long regionId, int coreSectorNumber, string gatewayType, int stabilityHours,
            DateTime now, DateTime expiresAt)
        {
            object result = db.ExecuteScalar(connection, transaction, @"
                INSERT INTO OuterRimGateway (RegionID, GalaxyID, CoreSectorNumber, EntryLocalSectorNumber, GatewayType, StabilityPct, GatewayStabilityHours, IsActive, CreatedAtUtc, ExpiresAtUtc)
                OUTPUT INSERTED.GatewayID
                SELECT r.RegionID, r.GalaxyID, @Core, entry.LocalSectorNumber, @Type, 100, @Hours, 1, @Now,
                    CASE WHEN @Exp < r.ExpiresAtUtc THEN @Exp ELSE r.ExpiresAtUtc END
                FROM OuterRimRegion r WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Sector core WITH (HOLDLOCK)
                    ON core.GalaxyID = r.GalaxyID AND core.SectorNumber = @Core
                INNER JOIN OuterRimSector entry WITH (HOLDLOCK)
                    ON entry.GalaxyID = r.GalaxyID AND entry.RegionID = r.RegionID
                        AND entry.LocalSectorNumber = 1
                WHERE r.RegionID = @Reg AND r.Status = 'Active' AND r.ExpiresAtUtc > @Now",
                new Dictionary<string, object> {
                    { "@Reg", regionId }, { "@Core", coreSectorNumber }, { "@Type", gatewayType },
                    { "@Hours", stabilityHours }, { "@Now", now }, { "@Exp", expiresAt }
                });
            if (result == null || result == DBNull.Value)
                throw new InvalidOperationException("The Outer Rim region or core gateway sector is unavailable.");
            return Convert.ToInt64(result);
        }

        public void ProcessExturnLifecycle(long galaxyId)
        {
            if (galaxyId <= 0) return;
            NotifyClosingRegions(galaxyId);
            EvacuateExpiredRegions(galaxyId);
            ActivateQueuedRegions(galaxyId);
        }

        private void ActivateQueuedRegions(long galaxyId)
        {
            DataTable queuedRows = db.ExecuteSQL(@"
                SELECT ScheduleID FROM OuterRimDirectorSchedule
                WHERE GalaxyID = @GalaxyID AND Status = 'Queued'
                ORDER BY ScheduleID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId } });

            foreach (DataRow queuedRow in queuedRows.Rows)
            {
                long scheduleId = Convert.ToInt64(queuedRow["ScheduleID"]);
                LifecycleNotice notice = null;
                try
                {
                    db.ExecuteTransaction((connection, transaction) =>
                    {
                        DataTable scheduleRows = db.ExecuteSQL(connection, transaction, @"
                            SELECT s.ScheduleID, s.DirectorEventID, s.Theme, s.DurationDays,
                                   e.Title, e.NarrativeText
                            FROM OuterRimDirectorSchedule s WITH (UPDLOCK, HOLDLOCK)
                            INNER JOIN GalaxyDirectorEvent e WITH (HOLDLOCK)
                                ON e.DirectorEventID = s.DirectorEventID AND e.GalaxyID = s.GalaxyID
                            WHERE s.GalaxyID = @GalaxyID AND s.ScheduleID = @ScheduleID AND s.Status = 'Queued'",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@ScheduleID", scheduleId } });
                        if (scheduleRows.Rows.Count == 0) return;

                        object activeRegion = db.ExecuteScalar(connection, transaction, @"
                            SELECT TOP 1 RegionID FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                            WHERE GalaxyID = @GalaxyID AND Status IN ('Active', 'Collapsing')",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyId } });
                        if (activeRegion != null && activeRegion != DBNull.Value)
                            throw new InvalidOperationException("Another Outer Rim region is still active.");

                        object lastResolved = db.ExecuteScalar(connection, transaction, @"
                            SELECT MAX(COALESCE(s.ClosedAtUtc, r.ResolvedAtUtc))
                            FROM OuterRimRegion r
                            LEFT JOIN OuterRimDirectorSchedule s ON s.RegionID = r.RegionID
                            WHERE r.GalaxyID = @GalaxyID AND r.Status = 'Collapsed'",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyId } });
                        if (lastResolved != null && lastResolved != DBNull.Value
                            && Convert.ToDateTime(lastResolved).AddDays(7) > DateTime.UtcNow)
                        {
                            db.ExecuteNonQuery(connection, transaction, @"
                                UPDATE OuterRimDirectorSchedule SET Status = 'Cancelled'
                                WHERE ScheduleID = @ScheduleID AND GalaxyID = @GalaxyID AND Status = 'Queued';
                                UPDATE GalaxyDirectorEvent SET Status = 'Cancelled', Phase = 'Expired',
                                    CompletedAtUtc = GETUTCDATE(), ResolutionSummary = 'Outer Rim recovery period was extended before the scheduled opening.'
                                WHERE DirectorEventID = (SELECT DirectorEventID FROM OuterRimDirectorSchedule WHERE ScheduleID = @ScheduleID)
                                    AND GalaxyID = @GalaxyID AND Status = 'Scheduled';",
                                new Dictionary<string, object> { { "@ScheduleID", scheduleId }, { "@GalaxyID", galaxyId } });
                            return;
                        }

                        DataRow schedule = scheduleRows.Rows[0];
                        string theme = Convert.ToString(schedule["Theme"]);
                        string regionName = Convert.ToString(schedule["Title"]);
                        int durationDays = Convert.ToInt32(schedule["DurationDays"]);
                        long directorEventId = Convert.ToInt64(schedule["DirectorEventID"]);
                        DateTime now = DateTime.UtcNow;
                        DateTime expiresAt = now.AddDays(durationDays);

                        object anchorResult = db.ExecuteScalar(connection, transaction, @"
                            SELECT TOP 1 s.SectorNumber
                            FROM dbo.Sector s WITH (HOLDLOCK)
                            WHERE s.GalaxyID = @GalaxyID AND s.Ring > 0 AND s.SafeZone = 0
                                AND s.HomeSector = 0 AND s.HasPort = 0
                                AND NOT EXISTS (
                                    SELECT 1 FROM Player p
                                    WHERE p.GalaxyID = s.GalaxyID AND p.LocationType = 'Core'
                                        AND p.CurrentSectorNumber = s.SectorNumber)
                                AND NOT EXISTS (
                                    SELECT 1 FROM Ship sh
                                    WHERE sh.GalaxyID = s.GalaxyID AND sh.LocationType = 'Core'
                                        AND sh.CurrentSectorNumber = s.SectorNumber)
                            ORDER BY NEWID()",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyId } });
                        if (anchorResult == null || anchorResult == DBNull.Value)
                            throw new InvalidOperationException("No safe core sector is available for the Outer Rim gateway.");
                        int anchorSector = Convert.ToInt32(anchorResult);

                        long regionId = CreateRegionInTransaction(connection, transaction, galaxyId,
                            regionName, theme, anchorSector, now, expiresAt, directorEventId);
                        int durationHours = checked(durationDays * 24);
                        OpenGatewayInTransaction(connection, transaction, regionId, anchorSector,
                            "AncientJumpGate", durationHours, now, expiresAt);

                        int activated = db.ExecuteNonQuery(connection, transaction, @"
                            UPDATE OuterRimDirectorSchedule
                            SET Status = 'Active', RegionID = @RegionID, ActivatedAtUtc = @Now, ExpiresAtUtc = @ExpiresAt
                            WHERE ScheduleID = @ScheduleID AND GalaxyID = @GalaxyID AND Status = 'Queued'",
                            new Dictionary<string, object> {
                                { "@RegionID", regionId }, { "@Now", now }, { "@ExpiresAt", expiresAt },
                                { "@ScheduleID", scheduleId }, { "@GalaxyID", galaxyId }
                            });
                        if (activated != 1) throw new InvalidOperationException("Outer Rim schedule changed before activation.");

                        string parametersJson = JsonConvert.SerializeObject(new {
                            outerRimTheme = theme,
                            durationDays,
                            regionId,
                            anchorSectorNumber = anchorSector
                        });
                        int eventActivated = db.ExecuteNonQuery(connection, transaction, @"
                            UPDATE GalaxyDirectorEvent
                            SET Status = 'Active', Phase = 'Active', Visibility = 'Public',
                                AssociatedSectorNumber = @AnchorSector, ParametersJson = @ParametersJson,
                                ExpiresAtUtc = @ExpiresAt
                            WHERE DirectorEventID = @EventID AND GalaxyID = @GalaxyID AND Status = 'Scheduled'",
                            new Dictionary<string, object> {
                                { "@AnchorSector", anchorSector }, { "@ParametersJson", parametersJson },
                                { "@ExpiresAt", expiresAt }, { "@EventID", directorEventId }, { "@GalaxyID", galaxyId }
                            });
                        if (eventActivated != 1) throw new InvalidOperationException("The scheduled Director event could not be activated.");

                        string message = $"Outer Rim signal confirmed: {regionName} ({theme}) opened through a gateway in Sector {anchorSector}. It is expected to collapse in {durationDays} days.";
                        GalaxyLog log = InsertLifecycleLog(connection, transaction, galaxyId, message, DateTime.Now);
                        notice = new LifecycleNotice { GalaxyID = galaxyId, Log = log, Message = message };
                    });
                }
                catch (Exception ex)
                {
                    SectorumApp.Instance.logToDisk("Failed to activate queued Outer Rim schedule " + scheduleId + ": " + ex.Message);
                }

                PublishLifecycleNotice(notice);
            }
        }

        private void NotifyClosingRegions(long galaxyId)
        {
            DataTable regionRows = db.ExecuteSQL(@"
                SELECT RegionID FROM OuterRimRegion
                WHERE GalaxyID = @GalaxyID AND Status = 'Active' AND ClosingWarningSentAtUtc IS NULL
                    AND ExpiresAtUtc > GETUTCDATE() AND ExpiresAtUtc <= DATEADD(HOUR, 24, GETUTCDATE())
                ORDER BY ExpiresAtUtc",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId } });

            foreach (DataRow candidate in regionRows.Rows)
            {
                long regionId = Convert.ToInt64(candidate["RegionID"]);
                LifecycleNotice notice = null;
                try
                {
                    db.ExecuteTransaction((connection, transaction) =>
                    {
                        DataTable lockedRows = db.ExecuteSQL(connection, transaction, @"
                            SELECT RegionName, AnchorCoreSectorNumber, ExpiresAtUtc
                            FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                            WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID AND Status = 'Active'
                                AND ClosingWarningSentAtUtc IS NULL
                                AND ExpiresAtUtc > GETUTCDATE()
                                AND ExpiresAtUtc <= DATEADD(HOUR, 24, GETUTCDATE())",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", regionId } });
                        if (lockedRows.Rows.Count == 0) return;

                        DataRow region = lockedRows.Rows[0];
                        string message = $"Outer Rim region '{Convert.ToString(region["RegionName"])}' is destabilizing and will collapse within 24 hours. Return through the gateway in Sector {Convert.ToInt32(region["AnchorCoreSectorNumber"])}; any commanders still inside will be evacuated during Exturn.";
                        int updated = db.ExecuteNonQuery(connection, transaction, @"
                            UPDATE OuterRimRegion SET ClosingWarningSentAtUtc = GETUTCDATE()
                            WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID AND ClosingWarningSentAtUtc IS NULL",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", regionId } });
                        if (updated == 1)
                        {
                            GalaxyLog log = InsertLifecycleLog(connection, transaction, galaxyId, message, DateTime.Now);
                            notice = new LifecycleNotice { GalaxyID = galaxyId, Log = log, Message = message };
                        }
                    });
                }
                catch (Exception ex)
                {
                    SectorumApp.Instance.logToDisk("Failed to issue Outer Rim closing warning for region " + regionId + ": " + ex.Message);
                }

                PublishLifecycleNotice(notice);
            }
        }

        private GalaxyLog InsertLifecycleLog(SqlConnection connection, SqlTransaction transaction,
            long galaxyId, string message, DateTime logDate)
        {
            object result = db.ExecuteScalar(connection, transaction, @"
                INSERT INTO GalaxyLog (GalaxyID, PlayerID, LogDate, SystemMessage, PersonalMessage, ShowAtLogin, MessageViewed, Message)
                VALUES (@GalaxyID, 0, @LogDate, 0, 0, 0, 0, @Message);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyId }, { "@LogDate", logDate }, { "@Message", message }
                });
            return new GalaxyLog {
                galaxyLogID = Convert.ToInt64(result),
                galaxyID = galaxyId,
                galaxyName = galaxyManager.galaxyOps.GetGalaxy(galaxyId)?.galaxyName ?? "",
                playerID = 0,
                logDate = logDate,
                systemMessage = false,
                personalMessage = false,
                showAtLogin = false,
                messageViewed = false,
                message = message
            };
        }

        private void PublishLifecycleNotice(LifecycleNotice notice)
        {
            if (notice == null) return;
            try
            {
                GalaxyCache cache = galaxyManager.GetGalaxyCache(notice.GalaxyID);
                if (cache != null)
                {
                    cache.logEntries.Insert(0, notice.Log);
                    cache.TrimLog();
                }
                var message = new Message(notice.GalaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "alert", notice.Message);
                galaxyManager.messenger.SendGalaxyMessage(notice.GalaxyID, message, false);
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk("Failed to publish Outer Rim lifecycle notice: " + ex.Message);
            }
        }

        public void TraverseGateway(long galaxyId, long shipId, long playerId, long gatewayId, string direction)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyId, playerId);
            if (player == null)
                throw new InvalidOperationException("Player not found.");
            if (player.currentShipID != shipId)
                throw new InvalidOperationException("Only your current ship can traverse a gateway.");
            if (string.IsNullOrWhiteSpace(direction))
                throw new ArgumentException("Traversal direction is required.", nameof(direction));

            OuterRimGateway traversedGateway = null;
            Ship traversedShip = null;
            db.ExecuteTransaction((connection, transaction) =>
            {
                // Keep the region -> gateway -> player -> ship lock order shared
                // with gateway creation, movement, and region evacuation.
                DataTable gatewayRegionRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT RegionID FROM OuterRimGateway
                    WHERE GatewayID = @GatewayID AND GalaxyID = @GalaxyID",
                    new Dictionary<string, object> { { "@GatewayID", gatewayId }, { "@GalaxyID", galaxyId } });
                if (gatewayRegionRows.Rows.Count == 0)
                    throw new InvalidOperationException("Gateway is unstable or has collapsed.");

                long gatewayRegionId = Convert.ToInt64(gatewayRegionRows.Rows[0]["RegionID"]);
                DataTable regionRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT RegionID FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID
                        AND Status = 'Active' AND ExpiresAtUtc > GETUTCDATE()",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", gatewayRegionId } });
                if (regionRows.Rows.Count == 0)
                    throw new InvalidOperationException("Gateway is unstable or has collapsed.");

                DataTable gatewayRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT * FROM OuterRimGateway WITH (UPDLOCK, HOLDLOCK)
                    WHERE GatewayID = @GatewayID AND GalaxyID = @GalaxyID AND RegionID = @RegionID
                      AND IsActive = 1 AND ExpiresAtUtc > GETUTCDATE()",
                    new Dictionary<string, object> {
                        { "@GatewayID", gatewayId }, { "@GalaxyID", galaxyId }, { "@RegionID", gatewayRegionId }
                    });
                if (gatewayRows.Rows.Count == 0)
                    throw new InvalidOperationException("Gateway is unstable or has collapsed.");

                DataRow gatewayRow = gatewayRows.Rows[0];
                traversedGateway = LoadGateway(gatewayRow);

                DataTable playerRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT PlayerID, CurrentShipID, LocationType, CurrentSectorNumber,
                        CurrentOuterRimRegionID, CurrentOuterRimSectorNumber
                    FROM Player WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", playerId } });
                if (playerRows.Rows.Count == 0 || Convert.ToInt64(playerRows.Rows[0]["CurrentShipID"]) != shipId)
                    throw new InvalidOperationException("Your current ship changed. Reload and try again.");
                DataRow playerRow = playerRows.Rows[0];

                DataTable shipLockRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT ShipID FROM Ship WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@ShipID", shipId } });
                if (shipLockRows.Rows.Count == 0)
                    throw new InvalidOperationException("Ship not found.");
                Ship ship = galaxyManager.shipOps.GetShipFromDatabase(galaxyId, shipId, "", connection, transaction);
                if (ship == null)
                    throw new InvalidOperationException("Ship not found.");
                if (ship.owningPlayerID != playerId)
                    throw new InvalidOperationException("You do not own this ship.");
                if (ship.IsTowingShip || ship.IsBeingTowed)
                    throw new InvalidOperationException("Ships in a tow relationship cannot traverse a gateway.");
                if (ship.currentPortID != 0 || ship.currentPlanetID != 0)
                    throw new InvalidOperationException("Your ship must be in open space to traverse a gateway.");
                if (ship.sectorEntryStatus != Constants.SECTOR_ENTRY_STATUS_IN_SECTOR)
                    throw new InvalidOperationException("Resolve the current sector-entry encounter before traversing a gateway.");

                if (direction.Equals("Enter", StringComparison.OrdinalIgnoreCase))
                {
                    if (Convert.ToString(playerRow["LocationType"]) != "Core"
                        || playerRow["CurrentSectorNumber"] == DBNull.Value
                        || Convert.ToInt32(playerRow["CurrentSectorNumber"]) != traversedGateway.CoreSectorNumber
                        || !ship.Location.IsInCore || ship.currentSectorNumber != traversedGateway.CoreSectorNumber)
                        throw new InvalidOperationException("Your ship and commander must be at the gateway entrance.");

                    ship.locationType = LocationType.OuterRim;
                    ship.currentOuterRimRegionID = traversedGateway.RegionID;
                    ship.currentOuterRimSectorNumber = traversedGateway.EntryLocalSectorNumber;
                    ship.currentSectorNumber = null;
                    ship.lastLocationType = LocationType.Core;
                    ship.lastSectorNumber = traversedGateway.CoreSectorNumber;
                    ship.lastOuterRimRegionID = null;
                    ship.lastOuterRimSectorNumber = null;

                    int updatedPlayer = db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE Player SET
                            LastLocationType = 'Core', LastSectorNumber = @CoreSector,
                            LastOuterRimRegionID = NULL, LastOuterRimSectorNumber = NULL,
                            LocationType = 'OuterRim', CurrentSectorNumber = NULL,
                            CurrentOuterRimRegionID = @RegionID, CurrentOuterRimSectorNumber = @EntrySector
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND CurrentShipID = @ShipID
                            AND LocationType = 'Core' AND CurrentSectorNumber = @CoreSector",
                        new Dictionary<string, object> {
                            { "@CoreSector", traversedGateway.CoreSectorNumber }, { "@RegionID", traversedGateway.RegionID },
                            { "@EntrySector", traversedGateway.EntryLocalSectorNumber }, { "@GalaxyID", galaxyId },
                            { "@PlayerID", playerId }, { "@ShipID", shipId }
                        });
                    if (updatedPlayer != 1)
                        throw new InvalidOperationException("Your location changed. Reload and try again.");
                }
                else if (direction.Equals("Exit", StringComparison.OrdinalIgnoreCase))
                {
                    if (Convert.ToString(playerRow["LocationType"]) != "OuterRim"
                        || playerRow["CurrentOuterRimRegionID"] == DBNull.Value
                        || Convert.ToInt64(playerRow["CurrentOuterRimRegionID"]) != traversedGateway.RegionID
                        || playerRow["CurrentOuterRimSectorNumber"] == DBNull.Value
                        || Convert.ToInt32(playerRow["CurrentOuterRimSectorNumber"]) != traversedGateway.EntryLocalSectorNumber
                        || !ship.Location.IsInOuterRim || ship.currentOuterRimRegionID != traversedGateway.RegionID
                        || ship.currentOuterRimSectorNumber != traversedGateway.EntryLocalSectorNumber
                        )
                        throw new InvalidOperationException("Your ship and commander must be at the gateway exit.");

                    ship.locationType = LocationType.Core;
                    ship.currentSectorNumber = traversedGateway.CoreSectorNumber;
                    ship.currentOuterRimRegionID = null;
                    ship.currentOuterRimSectorNumber = null;
                    ship.lastLocationType = LocationType.OuterRim;
                    ship.lastOuterRimRegionID = traversedGateway.RegionID;
                    ship.lastOuterRimSectorNumber = traversedGateway.EntryLocalSectorNumber;
                    ship.lastSectorNumber = null;

                    int updatedPlayer = db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE Player SET
                            LastLocationType = 'OuterRim', LastSectorNumber = NULL,
                            LastOuterRimRegionID = @RegionID, LastOuterRimSectorNumber = @EntrySector,
                            LocationType = 'Core', CurrentSectorNumber = @CoreSector,
                            CurrentOuterRimRegionID = NULL, CurrentOuterRimSectorNumber = NULL
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND CurrentShipID = @ShipID
                            AND LocationType = 'OuterRim' AND CurrentOuterRimRegionID = @RegionID
                            AND CurrentOuterRimSectorNumber = @EntrySector",
                        new Dictionary<string, object> {
                            { "@RegionID", traversedGateway.RegionID }, { "@EntrySector", traversedGateway.EntryLocalSectorNumber },
                            { "@CoreSector", traversedGateway.CoreSectorNumber }, { "@GalaxyID", galaxyId },
                            { "@PlayerID", playerId }, { "@ShipID", shipId }
                        });
                    if (updatedPlayer != 1)
                        throw new InvalidOperationException("Your location changed. Reload and try again.");
                }
                else
                {
                    throw new ArgumentException("Invalid traversal direction.", nameof(direction));
                }

                int updated = db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE OuterRimGateway SET PassageCount = PassageCount + 1
                    WHERE GatewayID = @GatewayID AND GalaxyID = @GalaxyID AND IsActive = 1 AND ExpiresAtUtc > GETUTCDATE()",
                    new Dictionary<string, object> { { "@GatewayID", gatewayId }, { "@GalaxyID", galaxyId } });
                if (updated != 1)
                    throw new InvalidOperationException("Gateway is no longer available.");

                Ship.SaveShip(ship, connection, transaction);
                traversedShip = ship;
            });

            Ship cachedShip = player.GetShip(shipId);
            if (direction.Equals("Enter", StringComparison.OrdinalIgnoreCase))
            {
                player.lastLocationType = LocationType.Core;
                player.lastSectorNumber = traversedGateway.CoreSectorNumber;
                player.lastOuterRimRegionID = null;
                player.lastOuterRimSectorNumber = null;
                player.locationType = LocationType.OuterRim;
                player.currentSectorNumber = null;
                player.currentOuterRimRegionID = traversedGateway.RegionID;
                player.currentOuterRimSectorNumber = traversedGateway.EntryLocalSectorNumber;
            }
            else
            {
                player.lastLocationType = LocationType.OuterRim;
                player.lastSectorNumber = null;
                player.lastOuterRimRegionID = traversedGateway.RegionID;
                player.lastOuterRimSectorNumber = traversedGateway.EntryLocalSectorNumber;
                player.locationType = LocationType.Core;
                player.currentSectorNumber = traversedGateway.CoreSectorNumber;
                player.currentOuterRimRegionID = null;
                player.currentOuterRimSectorNumber = null;
            }
            if (cachedShip != null && traversedShip != null)
            {
                cachedShip.locationType = traversedShip.locationType;
                cachedShip.currentSectorNumber = traversedShip.currentSectorNumber;
                cachedShip.currentOuterRimRegionID = traversedShip.currentOuterRimRegionID;
                cachedShip.currentOuterRimSectorNumber = traversedShip.currentOuterRimSectorNumber;
                cachedShip.lastLocationType = traversedShip.lastLocationType;
                cachedShip.lastSectorNumber = traversedShip.lastSectorNumber;
                cachedShip.lastOuterRimRegionID = traversedShip.lastOuterRimRegionID;
                cachedShip.lastOuterRimSectorNumber = traversedShip.lastOuterRimSectorNumber;
                cachedShip.currentPortID = traversedShip.currentPortID;
                cachedShip.currentPlanetID = traversedShip.currentPlanetID;
            }

            galaxyManager.GetGalaxyCache(galaxyId)?.RemoveSector(traversedGateway.CoreSectorNumber);

            try
            {
                galaxyManager.researchService.RecordGameplayMilestone(galaxyId, playerId, "TraverseGateway", traversedGateway.GatewayType, 1);
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk("Failed to record Outer Rim gateway research progress: " + ex.Message);
            }
        }

        public void MoveWithinRegion(long galaxyId, Player player, int destinationSectorNumber)
        {
            if (player == null || player.galaxyID != galaxyId || player.playerID <= 0 || player.currentShipID <= 0
                || player.locationType != LocationType.OuterRim || !player.currentOuterRimRegionID.HasValue
                || !player.currentOuterRimSectorNumber.HasValue || destinationSectorNumber <= 0)
                throw new InvalidOperationException("You must be in an Outer Rim sector to navigate there.");

            long regionId = player.currentOuterRimRegionID.Value;
            int originSectorNumber = player.currentOuterRimSectorNumber.Value;
            if (destinationSectorNumber == originSectorNumber)
                throw new InvalidOperationException("Your ship is already in that sector.");

            Ship movedShip = null;
            int remainingTurns = 0;
            db.ExecuteTransaction((connection, transaction) =>
            {
                DataTable regionRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT RegionID FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID
                        AND Status = 'Active' AND ExpiresAtUtc > GETUTCDATE()",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", regionId } });
                if (regionRows.Rows.Count == 0)
                    throw new InvalidOperationException("This Outer Rim region is no longer active.");

                DataTable playerRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT CurrentShipID, LocationType, CurrentOuterRimRegionID, CurrentOuterRimSectorNumber, TurnsLeft
                    FROM Player WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", player.playerID } });
                if (playerRows.Rows.Count == 0)
                    throw new InvalidOperationException("Player not found.");

                DataRow playerRow = playerRows.Rows[0];
                if (Convert.ToInt64(playerRow["CurrentShipID"]) != player.currentShipID
                    || Convert.ToString(playerRow["LocationType"]) != "OuterRim"
                    || playerRow["CurrentOuterRimRegionID"] == DBNull.Value
                    || Convert.ToInt64(playerRow["CurrentOuterRimRegionID"]) != regionId
                    || playerRow["CurrentOuterRimSectorNumber"] == DBNull.Value
                    || Convert.ToInt32(playerRow["CurrentOuterRimSectorNumber"]) != originSectorNumber)
                    throw new InvalidOperationException("Your location changed. Reload and try again.");

                int warpCount = Convert.ToInt32(db.ExecuteScalar(connection, transaction, @"
                    SELECT COUNT(1) FROM OuterRimWarp w WITH (HOLDLOCK)
                    WHERE w.GalaxyID = @GalaxyID AND w.RegionID = @RegionID
                        AND w.FromLocalSectorNumber = @FromSector AND w.ToLocalSectorNumber = @ToSector
                        AND (w.WarpType IN (1, 3) OR (w.WarpType = 4 AND EXISTS (
                            SELECT 1 FROM ResearchProject rp
                            INNER JOIN CommanderResearchProgress progress ON progress.ProjectID = rp.ProjectID
                            WHERE rp.UnlockKey = w.RequiredResearchKey AND progress.GalaxyID = @GalaxyID
                                AND progress.PlayerID = @PlayerID AND progress.Status = 'Completed')))
                        AND EXISTS (SELECT 1 FROM OuterRimSector target WITH (HOLDLOCK)
                            WHERE target.GalaxyID = w.GalaxyID AND target.RegionID = w.RegionID
                                AND target.LocalSectorNumber = w.ToLocalSectorNumber)",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyId }, { "@RegionID", regionId }, { "@PlayerID", player.playerID },
                        { "@FromSector", originSectorNumber }, { "@ToSector", destinationSectorNumber }
                    }));
                if (warpCount == 0)
                    throw new InvalidOperationException("No navigable warp connects those Outer Rim sectors.");

                // Lock the authoritative ship row before loading and saving its current state.
                DataTable shipRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT ShipID FROM Ship WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@ShipID", player.currentShipID } });
                if (shipRows.Rows.Count == 0)
                    throw new InvalidOperationException("Your current ship could not be found.");

                Ship ship = galaxyManager.shipOps.GetShipFromDatabase(galaxyId, player.currentShipID, "", connection, transaction);
                if (ship == null || ship.owningPlayerID != player.playerID
                    || ship.IsTowingShip || ship.IsBeingTowed
                    || ship.currentPortID != 0 || ship.currentPlanetID != 0
                    || !ship.Location.IsInOuterRim || ship.currentOuterRimRegionID != regionId
                    || ship.currentOuterRimSectorNumber != originSectorNumber)
                    throw new InvalidOperationException("Your current ship must be in open space at your current Outer Rim location.");

                galaxyManager.shipOps.LoadInventoryForShip(ship, connection, transaction);
                int turnsNeeded = ship.shipClass == null ? 1 : ship.shipClass.turnsPerWarp;
                if (ship.ShipHasInventory("crewChiefEngineer", false)) turnsNeeded--;
                if (ship.ShipHasInventory("artifactNebularPrism", false)) turnsNeeded--;
                turnsNeeded = Math.Max(1, turnsNeeded);
                int turnsLeft = Convert.ToInt32(playerRow["TurnsLeft"]);
                if (turnsLeft < turnsNeeded)
                    throw new InvalidOperationException("You do not have enough turns to make this warp.");

                int updatedPlayer = db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE Player
                    SET TurnsLeft = TurnsLeft - @Turns,
                        LastLocationType = 'OuterRim', LastSectorNumber = NULL,
                        LastOuterRimRegionID = @RegionID, LastOuterRimSectorNumber = @FromSector,
                        LocationType = 'OuterRim', CurrentSectorNumber = NULL,
                        CurrentOuterRimRegionID = @RegionID, CurrentOuterRimSectorNumber = @ToSector
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND CurrentShipID = @ShipID
                        AND LocationType = 'OuterRim' AND CurrentOuterRimRegionID = @RegionID
                        AND CurrentOuterRimSectorNumber = @FromSector AND TurnsLeft >= @Turns",
                    new Dictionary<string, object> {
                        { "@Turns", turnsNeeded }, { "@RegionID", regionId }, { "@FromSector", originSectorNumber },
                        { "@ToSector", destinationSectorNumber }, { "@GalaxyID", galaxyId },
                        { "@PlayerID", player.playerID }, { "@ShipID", player.currentShipID }
                    });
                if (updatedPlayer != 1)
                    throw new InvalidOperationException("Your location or turn count changed. Reload and try again.");

                ship.locationType = LocationType.OuterRim;
                ship.lastLocationType = LocationType.OuterRim;
                ship.lastSectorNumber = null;
                ship.lastOuterRimRegionID = regionId;
                ship.lastOuterRimSectorNumber = originSectorNumber;
                ship.currentSectorNumber = null;
                ship.currentOuterRimRegionID = regionId;
                ship.currentOuterRimSectorNumber = destinationSectorNumber;
                ship.landingReport = "";
                Ship.SaveShip(ship, connection, transaction);

                movedShip = ship;
                remainingTurns = turnsLeft - turnsNeeded;
            });

            player.turnsLeft = remainingTurns;
            player.lastLocationType = LocationType.OuterRim;
            player.lastSectorNumber = null;
            player.lastOuterRimRegionID = regionId;
            player.lastOuterRimSectorNumber = originSectorNumber;
            player.locationType = LocationType.OuterRim;
            player.currentSectorNumber = null;
            player.currentOuterRimRegionID = regionId;
            player.currentOuterRimSectorNumber = destinationSectorNumber;
            Ship cachedShip = player.GetShip(player.currentShipID);
            if (cachedShip != null && movedShip != null)
            {
                cachedShip.locationType = movedShip.locationType;
                cachedShip.lastLocationType = movedShip.lastLocationType;
                cachedShip.lastSectorNumber = movedShip.lastSectorNumber;
                cachedShip.lastOuterRimRegionID = movedShip.lastOuterRimRegionID;
                cachedShip.lastOuterRimSectorNumber = movedShip.lastOuterRimSectorNumber;
                cachedShip.currentSectorNumber = movedShip.currentSectorNumber;
                cachedShip.currentOuterRimRegionID = movedShip.currentOuterRimRegionID;
                cachedShip.currentOuterRimSectorNumber = movedShip.currentOuterRimSectorNumber;
                cachedShip.landingReport = movedShip.landingReport;
            }
        }

        public void EvacuateRegion(long regionId)
        {
            if (regionId <= 0) return;
            OuterRimRegion region = GetRegion(regionId);
            if (region == null) return;

            int resolvedSector = 0;
            var strandedShips = new Dictionary<long, int?>();
            var strandedPlayers = new Dictionary<long, int?>();
            LifecycleNotice collapseNotice = null;
            db.ExecuteTransaction((connection, transaction) =>
            {
                // Region -> gateway -> player -> ship is the shared order used
                // by traversal, movement, gateway creation, and evacuation.
                DataTable regionRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT RegionID, AnchorCoreSectorNumber, Status,
                        CASE WHEN ExpiresAtUtc <= GETUTCDATE() THEN 1 ELSE 0 END AS IsExpired
                    FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID",
                    new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });
                if (regionRows.Rows.Count == 0) return;

                db.ExecuteSQL(connection, transaction, @"
                    SELECT GatewayID FROM OuterRimGateway WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID",
                    new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });

                DataTable fallbackRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT TOP 1 candidate.SectorNumber
                    FROM (
                        SELECT g.CoreSectorNumber AS SectorNumber, 1 AS Priority
                        FROM OuterRimGateway g
                        WHERE g.GalaxyID = @GalaxyID AND g.RegionID = @RegionID
                            AND g.IsActive = 1 AND g.ExpiresAtUtc > GETUTCDATE()
                        UNION ALL
                        SELECT r.AnchorCoreSectorNumber, 2
                        FROM OuterRimRegion r WHERE r.GalaxyID = @GalaxyID AND r.RegionID = @RegionID
                        UNION ALL SELECT @EmergencySector, 3
                        UNION ALL SELECT MIN(SectorNumber), 4 FROM dbo.Sector WHERE GalaxyID = @GalaxyID
                    ) candidate
                    INNER JOIN dbo.Sector validSector WITH (HOLDLOCK)
                        ON validSector.GalaxyID = @GalaxyID AND validSector.SectorNumber = candidate.SectorNumber
                    ORDER BY candidate.Priority, candidate.SectorNumber",
                    new Dictionary<string, object> {
                        { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId },
                        { "@EmergencySector", GetEmergencyRecoverySector() }
                    });

                DataTable playerRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT PlayerID, CurrentOuterRimSectorNumber FROM Player WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND LocationType = 'OuterRim' AND CurrentOuterRimRegionID = @RegionID",
                    new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });
                DataTable shipRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT ShipID, CurrentOuterRimSectorNumber FROM Ship WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND LocationType = 'OuterRim' AND CurrentOuterRimRegionID = @RegionID",
                    new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });

                string regionStatus = Convert.ToString(regionRows.Rows[0]["Status"]);
                bool expired = Convert.ToInt32(regionRows.Rows[0]["IsExpired"]) == 1;
                bool hasLiveGateway = Convert.ToInt32(db.ExecuteScalar(connection, transaction, @"
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM OuterRimGateway WITH (HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID
                            AND IsActive = 1 AND ExpiresAtUtc > GETUTCDATE()) THEN 1 ELSE 0 END",
                    new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } })) == 1;
                bool shouldCollapse = regionStatus == "Collapsing"
                    || (regionStatus == "Active" && (expired || !hasLiveGateway))
                    || (regionStatus == "Collapsed" && (playerRows.Rows.Count > 0 || shipRows.Rows.Count > 0));
                if (!shouldCollapse) return;

                if (fallbackRows.Rows.Count == 0)
                    throw new InvalidOperationException("No valid core sector is available for Outer Rim evacuation.");
                resolvedSector = Convert.ToInt32(fallbackRows.Rows[0]["SectorNumber"]);

                foreach (DataRow row in shipRows.Rows)
                {
                    strandedShips[Convert.ToInt64(row["ShipID"])] = row["CurrentOuterRimSectorNumber"] == DBNull.Value
                        ? (int?)null : Convert.ToInt32(row["CurrentOuterRimSectorNumber"]);
                }

                foreach (DataRow row in playerRows.Rows)
                {
                    strandedPlayers[Convert.ToInt64(row["PlayerID"])] = row["CurrentOuterRimSectorNumber"] == DBNull.Value
                        ? (int?)null : Convert.ToInt32(row["CurrentOuterRimSectorNumber"]);
                }

                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE Ship SET
                        LastLocationType = 'OuterRim', LastSectorNumber = NULL,
                        LastOuterRimRegionID = @RegionID, LastOuterRimSectorNumber = CurrentOuterRimSectorNumber,
                        LocationType = 'Core', CurrentSectorNumber = @CoreSector,
                        CurrentOuterRimRegionID = NULL, CurrentOuterRimSectorNumber = NULL,
                        CurrentPortID = 0, CurrentPlanetID = 0
                    WHERE GalaxyID = @GalaxyID AND LocationType = 'OuterRim' AND CurrentOuterRimRegionID = @RegionID",
                    new Dictionary<string, object> {
                        { "@RegionID", regionId }, { "@CoreSector", resolvedSector }, { "@GalaxyID", region.GalaxyID }
                    });
                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE Player SET
                        LastLocationType = 'OuterRim', LastSectorNumber = NULL,
                        LastOuterRimRegionID = @RegionID, LastOuterRimSectorNumber = CurrentOuterRimSectorNumber,
                        LocationType = 'Core', CurrentSectorNumber = @CoreSector,
                        CurrentOuterRimRegionID = NULL, CurrentOuterRimSectorNumber = NULL
                    WHERE GalaxyID = @GalaxyID AND LocationType = 'OuterRim' AND CurrentOuterRimRegionID = @RegionID",
                    new Dictionary<string, object> {
                        { "@RegionID", regionId }, { "@CoreSector", resolvedSector }, { "@GalaxyID", region.GalaxyID }
                    });
                db.ExecuteNonQuery(connection, transaction, @"
                    UPDATE OuterRimGateway SET IsActive = 0
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID",
                    new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });
                if (regionStatus != "Collapsed")
                {
                    db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE OuterRimRegion SET Status = 'Collapsed', ResolvedAtUtc = ISNULL(ResolvedAtUtc, GETUTCDATE())
                        WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID",
                        new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });
                    db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE OuterRimDirectorSchedule
                        SET Status = 'Completed', ClosedAtUtc = GETUTCDATE()
                        WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID AND Status = 'Active'",
                        new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });
                    db.ExecuteNonQuery(connection, transaction, @"
                        UPDATE e
                        SET Status = 'Completed', Phase = 'Expired', CompletedAtUtc = GETUTCDATE(),
                            ResolutionSummary = 'Outer Rim region collapsed.'
                        FROM GalaxyDirectorEvent e
                        INNER JOIN OuterRimDirectorSchedule s ON s.DirectorEventID = e.DirectorEventID
                        WHERE s.GalaxyID = @GalaxyID AND s.RegionID = @RegionID AND e.Status = 'Active'",
                        new Dictionary<string, object> { { "@GalaxyID", region.GalaxyID }, { "@RegionID", regionId } });

                    string message = $"Outer Rim region '{region.RegionName}' has collapsed. The gateway in Sector {resolvedSector} is closed.";
                    GalaxyLog log = InsertLifecycleLog(connection, transaction, region.GalaxyID, message, DateTime.Now);
                    collapseNotice = new LifecycleNotice { GalaxyID = region.GalaxyID, Log = log, Message = message };
                }
            });

            if (resolvedSector == 0) return;
            SyncCachedEvacuatedLocations(region.GalaxyID, regionId, resolvedSector, strandedShips, strandedPlayers);
            PublishLifecycleNotice(collapseNotice);
            foreach (long playerId in strandedPlayers.Keys)
            {
                string evacMsg = $"The Outer Rim region {region.RegionName} collapsed. You were safely evacuated to Sector {resolvedSector}.";
                try
                {
                    galaxyManager.AddGalaxyLogEntry(region.GalaxyID, playerId, true, evacMsg, showAtLogin: true);
                    Message msg = new Message(region.GalaxyID, 0, playerId, Constants.MESSAGE_TYPE_PLAYER, "outerrimevacuation", evacMsg);
                    galaxyManager.messenger.SendPlayerMessage(region.GalaxyID, playerId, msg, false);
                }
                catch (Exception ex)
                {
                    SectorumApp.Instance.logToDisk("Failed to notify evacuated player " + playerId + ": " + ex.Message);
                }
            }
        }

        public void EvacuateExpiredRegions(long galaxyId)
        {
            if (galaxyId <= 0) return;

            DataTable rows = db.ExecuteSQL(@"
                SELECT r.RegionID
                FROM OuterRimRegion r
                WHERE r.GalaxyID = @GalaxyID
                    AND (
                        (r.Status IN ('Active', 'Collapsing') AND (
                            r.Status = 'Collapsing' OR r.ExpiresAtUtc <= GETUTCDATE()
                            OR NOT EXISTS (SELECT 1 FROM OuterRimGateway g
                                WHERE g.GalaxyID = r.GalaxyID AND g.RegionID = r.RegionID
                                    AND g.IsActive = 1 AND g.ExpiresAtUtc > GETUTCDATE())))
                        OR (r.Status = 'Collapsed' AND (
                            EXISTS (SELECT 1 FROM Ship s WHERE s.GalaxyID = r.GalaxyID
                                AND s.LocationType = 'OuterRim' AND s.CurrentOuterRimRegionID = r.RegionID)
                            OR EXISTS (SELECT 1 FROM Player p WHERE p.GalaxyID = r.GalaxyID
                                AND p.LocationType = 'OuterRim' AND p.CurrentOuterRimRegionID = r.RegionID))))",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId } });

            foreach (DataRow row in rows.Rows)
            {
                long regionId = Convert.ToInt64(row["RegionID"]);
                try
                {
                    EvacuateRegion(regionId);
                }
                catch (Exception ex)
                {
                    SectorumApp.Instance.logToDisk("Failed to evacuate expired Outer Rim region " + regionId + ": " + ex.Message);
                }
            }
        }

        public void SurveyCurrentSector(long galaxyId, Player player, int localSectorNumber)
        {
            if (player == null || player.galaxyID != galaxyId || player.currentShipID <= 0
                || player.locationType != LocationType.OuterRim || !player.currentOuterRimRegionID.HasValue
                || player.currentOuterRimSectorNumber != localSectorNumber)
                throw new InvalidOperationException("You must be in the Outer Rim sector you are surveying.");

            string scannerType = "BasicScan";
            int surveyResult = 0;
            db.ExecuteTransaction((connection, transaction) =>
            {
                DataTable regionRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT RegionID FROM OuterRimRegion WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID AND Status = 'Active' AND ExpiresAtUtc > GETUTCDATE()",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", player.currentOuterRimRegionID.Value } });
                if (regionRows.Rows.Count == 0)
                    throw new InvalidOperationException("This Outer Rim region is no longer active.");

                int sectorCount = Convert.ToInt32(db.ExecuteScalar(connection, transaction, @"
                    SELECT COUNT(1) FROM OuterRimSector WITH (HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID AND LocalSectorNumber = @SectorNumber",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyId }, { "@RegionID", player.currentOuterRimRegionID.Value },
                        { "@SectorNumber", localSectorNumber }
                    }));
                if (sectorCount == 0)
                    throw new InvalidOperationException("Outer Rim sector not found.");

                bool hasAnomaly = Convert.ToBoolean(db.ExecuteScalar(connection, transaction, @"
                    SELECT CASE WHEN HasRuins = 1 OR HasDerelict = 1 OR HasOutpost = 1 OR HazardType IS NOT NULL
                        THEN 1 ELSE 0 END
                    FROM OuterRimSector WITH (HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID AND LocalSectorNumber = @SectorNumber",
                    new Dictionary<string, object> {
                        { "@GalaxyID", galaxyId }, { "@RegionID", player.currentOuterRimRegionID.Value },
                        { "@SectorNumber", localSectorNumber }
                    }));

                DataTable playerRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT CurrentShipID, LocationType, CurrentOuterRimRegionID, CurrentOuterRimSectorNumber
                    FROM Player WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@PlayerID", player.playerID } });
                if (playerRows.Rows.Count == 0 || Convert.ToInt64(playerRows.Rows[0]["CurrentShipID"]) != player.currentShipID
                    || Convert.ToString(playerRows.Rows[0]["LocationType"]) != "OuterRim"
                    || playerRows.Rows[0]["CurrentOuterRimRegionID"] == DBNull.Value
                    || Convert.ToInt64(playerRows.Rows[0]["CurrentOuterRimRegionID"]) != player.currentOuterRimRegionID.Value
                    || playerRows.Rows[0]["CurrentOuterRimSectorNumber"] == DBNull.Value
                    || Convert.ToInt32(playerRows.Rows[0]["CurrentOuterRimSectorNumber"]) != localSectorNumber)
                    throw new InvalidOperationException("Your location changed. Reload and try again.");

                DataTable shipRows = db.ExecuteSQL(connection, transaction, @"
                    SELECT ShipID FROM Ship WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@ShipID", player.currentShipID } });
                if (shipRows.Rows.Count == 0)
                    throw new InvalidOperationException("Your current ship could not be found.");

                Ship ship = galaxyManager.shipOps.GetShipFromDatabase(galaxyId, player.currentShipID, "", connection, transaction);
                if (ship == null || ship.owningPlayerID != player.playerID
                    || ship.currentPortID != 0 || ship.currentPlanetID != 0
                    || !ship.Location.IsInOuterRim || ship.currentOuterRimRegionID != player.currentOuterRimRegionID
                    || ship.currentOuterRimSectorNumber != localSectorNumber)
                    throw new InvalidOperationException("Your current ship must be present in this sector to survey it.");

                galaxyManager.shipOps.LoadInventoryForShip(ship, connection, transaction);
                if (ship.HasSpectrographicScanner)
                    scannerType = "Scientific";

                surveyResult = UpsertSurvey(connection, transaction, galaxyId, player.playerID,
                    player.currentOuterRimRegionID.Value, localSectorNumber, GetSurveyTier(scannerType), hasAnomaly);
            });

            RecordSurveyMilestones(galaxyId, player.playerID, surveyResult);
        }

        private int UpsertSurvey(SqlConnection connection, SqlTransaction transaction, long galaxyId,
            long playerId, long regionId, int localSectorNumber, int tier, bool hasAnomaly)
        {
            DataTable rows = db.ExecuteSQL(connection, transaction, @"
                SELECT SurveyTier FROM OuterRimSurvey WITH (UPDLOCK, HOLDLOCK)
                WHERE GalaxyID = @Gal AND PlayerID = @Player AND RegionID = @Reg AND LocalSectorNumber = @Loc",
                new Dictionary<string, object> {
                    { "@Gal", galaxyId }, { "@Reg", regionId }, { "@Loc", localSectorNumber }, { "@Player", playerId }
                });

            if (rows.Rows.Count == 0)
            {
                db.ExecuteNonQuery(connection, transaction, @"
                    INSERT INTO OuterRimSurvey (GalaxyID, RegionID, LocalSectorNumber, PlayerID, SurveyTier, SurveyedAtUtc)
                    VALUES (@Gal, @Reg, @Loc, @Player, @Tier, GETUTCDATE())",
                    new Dictionary<string, object> {
                        { "@Gal", galaxyId }, { "@Reg", regionId }, { "@Loc", localSectorNumber },
                        { "@Player", playerId }, { "@Tier", tier }
                    });
                return 1 | (tier == 4 && hasAnomaly ? 2 : 0);
            }

            int existingTier = Convert.ToInt32(rows.Rows[0]["SurveyTier"]);
            if (tier <= existingTier)
                return 0;

            db.ExecuteNonQuery(connection, transaction, @"
                UPDATE OuterRimSurvey SET SurveyTier = @Tier, SurveyedAtUtc = GETUTCDATE()
                WHERE GalaxyID = @Gal AND PlayerID = @Player AND RegionID = @Reg AND LocalSectorNumber = @Loc",
                new Dictionary<string, object> {
                    { "@Gal", galaxyId }, { "@Reg", regionId }, { "@Loc", localSectorNumber },
                    { "@Player", playerId }, { "@Tier", tier }
                });
            return existingTier < 4 && tier == 4 && hasAnomaly ? 2 : 0;
        }

        private static int GetSurveyTier(string scannerType)
        {
            if (string.Equals(scannerType, "Scientific", StringComparison.Ordinal)) return 4;
            if (string.Equals(scannerType, "DeepScan", StringComparison.Ordinal)) return 3;
            return 1;
        }

        private void RecordSurveyMilestones(long galaxyId, long playerId, int surveyResult)
        {
            try
            {
                if ((surveyResult & 1) != 0)
                    galaxyManager.researchService.RecordGameplayMilestone(galaxyId, playerId, "SurveyOuterRimSectors", null, 1);
                if ((surveyResult & 2) != 0)
                    galaxyManager.researchService.RecordGameplayMilestone(galaxyId, playerId, "AnalyzeAnomaly", null, 1);
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk("Failed to record Outer Rim survey research progress: " + ex.Message);
            }
        }

        // --- Helpers ---
        public List<OuterRimGateway> GetGateways(long galaxyId)
        {
            DataTable rows = db.ExecuteSQL(@"
                SELECT g.* FROM OuterRimGateway g
                INNER JOIN OuterRimRegion r ON r.GalaxyID = g.GalaxyID AND r.RegionID = g.RegionID
                WHERE g.GalaxyID = @GalaxyID AND g.IsActive = 1 AND g.ExpiresAtUtc > GETUTCDATE()
                    AND r.Status = 'Active' AND r.ExpiresAtUtc > GETUTCDATE()
                ORDER BY g.CreatedAtUtc DESC, g.GatewayID DESC",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId } });

            return rows.Rows.Cast<DataRow>().Select(LoadGateway).ToList();
        }

        public OuterRimMapData GetMap(long galaxyId, long regionId, long playerId)
        {
            var result = new OuterRimMapData();
            DataTable sectorRows = db.ExecuteSQL(@"
                SELECT s.*, ISNULL(sv.SurveyTier, 0) AS SurveyTier
                FROM OuterRimSector s
                LEFT JOIN OuterRimSurvey sv ON sv.GalaxyID = s.GalaxyID
                    AND sv.RegionID = s.RegionID AND sv.LocalSectorNumber = s.LocalSectorNumber
                    AND sv.PlayerID = @PlayerID
                WHERE s.GalaxyID = @GalaxyID AND s.RegionID = @RegionID
                ORDER BY s.LocalSectorNumber",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", regionId }, { "@PlayerID", playerId } });

            foreach (DataRow row in sectorRows.Rows)
                result.Sectors.Add(LoadSector(row));

            DataTable warpRows = db.ExecuteSQL(@"
                SELECT FromLocalSectorNumber AS FromSector, ToLocalSectorNumber AS ToSector,
                    CASE WHEN WarpType = 3 THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END AS IsOneWay
                FROM OuterRimWarp
                WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID
                ORDER BY FromLocalSectorNumber, ToLocalSectorNumber",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", regionId } });

            foreach (DataRow row in warpRows.Rows)
            {
                result.Warps.Add(new OuterRimMapWarp
                {
                    FromSector = Convert.ToInt32(row["FromSector"]),
                    ToSector = Convert.ToInt32(row["ToSector"]),
                    IsOneWay = Convert.ToBoolean(row["IsOneWay"])
                });
            }

            return result;
        }

        public OuterRimSector GetSector(long galaxyId, long regionId, int localSectorNumber, long playerId)
        {
            DataTable rows = db.ExecuteSQL(@"
                SELECT s.*, ISNULL(sv.SurveyTier, 0) AS SurveyTier
                FROM OuterRimSector s
                LEFT JOIN OuterRimSurvey sv ON sv.GalaxyID = s.GalaxyID
                    AND sv.RegionID = s.RegionID AND sv.LocalSectorNumber = s.LocalSectorNumber
                    AND sv.PlayerID = @PlayerID
                WHERE s.GalaxyID = @GalaxyID AND s.RegionID = @RegionID AND s.LocalSectorNumber = @LocalSectorNumber",
                new Dictionary<string, object> {
                    { "@GalaxyID", galaxyId }, { "@RegionID", regionId },
                    { "@LocalSectorNumber", localSectorNumber }, { "@PlayerID", playerId }
                });
            return rows.Rows.Count == 0 ? null : LoadSector(rows.Rows[0]);
        }

        public OuterRimRegion GetRegion(long galaxyId, long regionId)
        {
            DataTable rows = db.ExecuteSQL(@"
                SELECT * FROM OuterRimRegion WHERE GalaxyID = @GalaxyID AND RegionID = @RegionID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@RegionID", regionId } });
            return rows.Rows.Count == 0 ? null : LoadRegion(rows.Rows[0]);
        }

        public OuterRimRegion GetRegion(long regionId)
        {
            DataTable dt = db.ExecuteSQL("SELECT * FROM OuterRimRegion WHERE RegionID = @ID",
                new Dictionary<string, object> { { "@ID", regionId } });
            if (dt.Rows.Count == 0) return null;
            return LoadRegion(dt.Rows[0]);
        }

        public OuterRimGateway GetGateway(long gatewayId)
        {
            DataTable dt = db.ExecuteSQL("SELECT * FROM OuterRimGateway WHERE GatewayID = @ID",
                new Dictionary<string, object> { { "@ID", gatewayId } });
            if (dt.Rows.Count == 0) return null;
            return LoadGateway(dt.Rows[0]);
        }

        private static OuterRimRegion LoadRegion(DataRow row)
        {
            return new OuterRimRegion
            {
                RegionID = Convert.ToInt64(row["RegionID"]),
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                DirectorEventID = row["DirectorEventID"] == DBNull.Value ? (long?)null : Convert.ToInt64(row["DirectorEventID"]),
                RegionName = Convert.ToString(row["RegionName"]),
                Theme = Convert.ToString(row["Theme"]),
                Status = Convert.ToString(row["Status"]),
                AnchorCoreSectorNumber = Convert.ToInt32(row["AnchorCoreSectorNumber"]),
                CreatedAtUtc = Convert.ToDateTime(row["CreatedAtUtc"]),
                ExpiresAtUtc = Convert.ToDateTime(row["ExpiresAtUtc"]),
                ResolvedAtUtc = row["ResolvedAtUtc"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["ResolvedAtUtc"]),
                ClosingWarningSentAtUtc = row.Table.Columns.Contains("ClosingWarningSentAtUtc") && row["ClosingWarningSentAtUtc"] != DBNull.Value
                    ? Convert.ToDateTime(row["ClosingWarningSentAtUtc"]) : (DateTime?)null,
                MetadataJson = row["MetadataJson"] == DBNull.Value ? null : Convert.ToString(row["MetadataJson"])
            };
        }

        private static OuterRimSector LoadSector(DataRow row)
        {
            int surveyTier = Convert.ToInt32(row["SurveyTier"]);
            return new OuterRimSector
            {
                OuterRimSectorID = Convert.ToInt64(row["OuterRimSectorID"]),
                RegionID = Convert.ToInt64(row["RegionID"]),
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                LocalSectorNumber = Convert.ToInt32(row["LocalSectorNumber"]),
                Col = Convert.ToInt32(row["Col"]),
                Row = Convert.ToInt32(row["Row"]),
                SectorName = Convert.ToString(row["SectorName"]),
                SectorType = Convert.ToInt32(row["SectorType"]),
                NavHaz = surveyTier == 0 ? 0 : Convert.ToDouble(row["NavHaz"]),
                HazardType = surveyTier == 0 || row["HazardType"] == DBNull.Value ? null : Convert.ToString(row["HazardType"]),
                HazardSeverity = surveyTier == 0 ? 0 : Convert.ToInt32(row["HazardSeverity"]),
                HasRuins = surveyTier > 0 && Convert.ToBoolean(row["HasRuins"]),
                HasDerelict = surveyTier > 0 && Convert.ToBoolean(row["HasDerelict"]),
                HasOutpost = surveyTier > 0 && Convert.ToBoolean(row["HasOutpost"]),
                SurveyTier = surveyTier
            };
        }

        private static OuterRimGateway LoadGateway(DataRow row)
        {
            return new OuterRimGateway
            {
                GatewayID = Convert.ToInt64(row["GatewayID"]),
                RegionID = Convert.ToInt64(row["RegionID"]),
                GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                CoreSectorNumber = Convert.ToInt32(row["CoreSectorNumber"]),
                EntryLocalSectorNumber = Convert.ToInt32(row["EntryLocalSectorNumber"]),
                GatewayType = Convert.ToString(row["GatewayType"]),
                StabilityPct = Convert.ToInt32(row["StabilityPct"]),
                GatewayStabilityHours = Convert.ToInt32(row["GatewayStabilityHours"]),
                IsActive = Convert.ToBoolean(row["IsActive"]),
                PassageCount = Convert.ToInt32(row["PassageCount"]),
                CreatedAtUtc = Convert.ToDateTime(row["CreatedAtUtc"]),
                ExpiresAtUtc = Convert.ToDateTime(row["ExpiresAtUtc"])
            };
        }

        private void InsertWarp(SqlConnection connection, SqlTransaction transaction, long galaxyId,
            long regionId, int fromSector, int toSector)
        {
            db.ExecuteNonQuery(connection, transaction, @"
                INSERT INTO OuterRimWarp (RegionID, GalaxyID, FromOuterRimSectorID, ToOuterRimSectorID, FromLocalSectorNumber, ToLocalSectorNumber)
                SELECT @Reg, @Gal, fromSector.OuterRimSectorID, toSector.OuterRimSectorID, @From, @To
                FROM OuterRimSector fromSector
                INNER JOIN OuterRimSector toSector ON toSector.RegionID = fromSector.RegionID
                    AND toSector.LocalSectorNumber = @To
                WHERE fromSector.RegionID = @Reg AND fromSector.GalaxyID = @Gal
                    AND fromSector.LocalSectorNumber = @From",
                new Dictionary<string, object> {
                    { "@Reg", regionId }, { "@Gal", galaxyId }, { "@From", fromSector }, { "@To", toSector }
                });
        }

        private void EnsureCoreSectorExists(SqlConnection connection, SqlTransaction transaction,
            long galaxyId, int sectorNumber)
        {
            int count = Convert.ToInt32(db.ExecuteScalar(connection, transaction, @"
                SELECT COUNT(1) FROM dbo.Sector WITH (HOLDLOCK)
                WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber",
                new Dictionary<string, object> { { "@GalaxyID", galaxyId }, { "@SectorNumber", sectorNumber } }));
            if (count == 0)
                throw new InvalidOperationException("The configured core sector does not exist in this galaxy.");
        }

        private void SyncCachedEvacuatedLocations(long galaxyId, long regionId, int coreSectorNumber,
            IDictionary<long, int?> strandedShips, IDictionary<long, int?> strandedPlayers)
        {
            if (coreSectorNumber <= 0) return;
            GalaxyCache cache = galaxyManager.GetGalaxyCache(galaxyId);
            if (cache?.playersByUserID == null) return;

            foreach (Player cachedPlayer in cache.playersByUserID.Values.Distinct())
            {
                if (strandedPlayers.ContainsKey(cachedPlayer.playerID))
                {
                    cachedPlayer.lastLocationType = LocationType.OuterRim;
                    cachedPlayer.lastSectorNumber = null;
                    cachedPlayer.lastOuterRimRegionID = regionId;
                    cachedPlayer.lastOuterRimSectorNumber = strandedPlayers[cachedPlayer.playerID];
                    cachedPlayer.locationType = LocationType.Core;
                    cachedPlayer.currentSectorNumber = coreSectorNumber;
                    cachedPlayer.currentOuterRimRegionID = null;
                    cachedPlayer.currentOuterRimSectorNumber = null;
                }

                if (cachedPlayer.ships == null) continue;
                foreach (Ship cachedShip in cachedPlayer.ships.Values)
                {
                    if (cachedShip == null || !strandedShips.ContainsKey(cachedShip.shipID)) continue;
                    cachedShip.lastLocationType = LocationType.OuterRim;
                    cachedShip.lastSectorNumber = null;
                    cachedShip.lastOuterRimRegionID = regionId;
                    cachedShip.lastOuterRimSectorNumber = strandedShips[cachedShip.shipID];
                    cachedShip.locationType = LocationType.Core;
                    cachedShip.currentSectorNumber = coreSectorNumber;
                    cachedShip.currentOuterRimRegionID = null;
                    cachedShip.currentOuterRimSectorNumber = null;
                    cachedShip.currentPortID = 0;
                    cachedShip.currentPlanetID = 0;
                }
            }

            cache.RemoveSector(coreSectorNumber);
        }
    }
}
