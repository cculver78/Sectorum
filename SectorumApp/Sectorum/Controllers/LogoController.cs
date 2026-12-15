using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;
using Sectorum.Models;
using Sectorum.Database;
using System.Data;
using Sectorum.Services;
using System.Collections.Concurrent;

namespace Sectorum.Controllers
{
    [RoutePrefix("logos")]
    public class LogoController : ApiController
    {
        private SectorumApp app = SectorumApp.Instance;

        // B2: Server-side logo resolution cache
        private static readonly ConcurrentDictionary<string, CachedLogoEntry> _logoCache = new ConcurrentDictionary<string, CachedLogoEntry>();
        private static readonly TimeSpan _logoCacheTtl = TimeSpan.FromMinutes(5);

        private class CachedLogoEntry
        {
            public string FileKey { get; set; }
            public DateTime ExpiresAt { get; set; }
        }

        public static void InvalidateLogoCache(long galaxyID, long corporationID)
        {
            string key = $"logo:{galaxyID}:{corporationID}";
            _logoCache.TryRemove(key, out _);
        }

        public static void InvalidateLogoCacheForUser(long userID)
        {
            // Clear all cached entries — brute force but correct since we don't index by userID
            _logoCache.Clear();
        }

        [HttpPost]
        [Route("upload")]
        public async Task<HttpResponseMessage> UploadLogo()
        {
            if (!Request.Content.IsMimeMultipartContent())
            {
                return Request.CreateResponse(HttpStatusCode.UnsupportedMediaType);
            }

            IEnumerable<string> sessionHeaders;
            if (!Request.Headers.TryGetValues("X-Sectorum-Session", out sessionHeaders))
            {
                return Request.CreateResponse(HttpStatusCode.Unauthorized);
            }
            string sessionGuid = sessionHeaders.FirstOrDefault();
            SectorumUser user = GetUserFromSession(sessionGuid);
            if (user == null)
            {
                return Request.CreateResponse(HttpStatusCode.Unauthorized);
            }

            long galaxyID = 0;
            IEnumerable<string> galaxyHeaders;
            if (Request.Headers.TryGetValues("X-Sectorum-GalaxyID", out galaxyHeaders))
            {
                long.TryParse(galaxyHeaders.FirstOrDefault(), out galaxyID);
            }
            if (galaxyID <= 0)
            {
                var galaxyParam = Request.GetQueryNameValuePairs().FirstOrDefault(p => p.Key.Equals("galaxyId", StringComparison.OrdinalIgnoreCase)).Value;
                if (!string.IsNullOrEmpty(galaxyParam))
                {
                    long.TryParse(galaxyParam, out galaxyID);
                }
            }

            Player player = null;
            if (galaxyID > 0)
            {
                player = app.galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
                if (player == null)
                {
                    return Request.CreateResponse(HttpStatusCode.BadRequest, "No active commander found in this galaxy.");
                }
            }

            PaymentService ps = new PaymentService();
            if (!ps.HasCustomLogoEntitlement(user.userID, galaxyID))
            {
                return Request.CreateResponse(HttpStatusCode.Forbidden, "Requires Custom Logo Entitlement.");
            }

            try
            {
                var provider = new MultipartMemoryStreamProvider();
                await Request.Content.ReadAsMultipartAsync(provider);

                var file = provider.Contents.FirstOrDefault(c => c.Headers.ContentDisposition.Name.Trim('\"') == "file");
                if (file == null)
                {
                    return Request.CreateResponse(HttpStatusCode.BadRequest, "No file uploaded.");
                }

                byte[] fileBytes = await file.ReadAsByteArrayAsync();
                if (fileBytes.Length > 2 * 1024 * 1024)
                {
                    return Request.CreateResponse(HttpStatusCode.BadRequest, "File size exceeds 2MB limit.");
                }

                string contentHash = GetSha256Hash(fileBytes);
                string originalFileName = file.Headers.ContentDisposition.FileName?.Trim('\"');

                // Abuse controls — skip for super admins
                if (!user.isSuperAdmin)
                {
                    DatabaseHelper abuseDb = new DatabaseHelper();

                    // Daily upload limit (scoped to player if in galaxy)
                    DataTable dailyDt = (galaxyID > 0 && player != null)
                        ? abuseDb.ExecuteSQL(@"
                            SELECT COUNT(*) AS UploadCount FROM dbo.UserCorporationLogo
                            WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND SubmissionDate >= DATEADD(DAY, -1, GETDATE())",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } })
                        : abuseDb.ExecuteSQL(@"
                            SELECT COUNT(*) AS UploadCount FROM dbo.UserCorporationLogo
                            WHERE UserID = @UserID AND SubmissionDate >= DATEADD(DAY, -1, GETDATE())",
                            new Dictionary<string, object> { { "@UserID", user.userID } });

                    if (dailyDt.Rows.Count > 0 && (int)dailyDt.Rows[0]["UploadCount"] >= 5)
                    {
                        return Request.CreateResponse((HttpStatusCode)429, "Daily upload limit reached. Try again later.");
                    }

                    // Rejection cooldown (1 hour)
                    DataTable cooldownDt = (galaxyID > 0 && player != null)
                        ? abuseDb.ExecuteSQL(@"
                            SELECT TOP 1 ReviewDate FROM dbo.UserCorporationLogo
                            WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ModerationStatus = 'Rejected' AND ReviewDate IS NOT NULL
                            ORDER BY ReviewDate DESC",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } })
                        : abuseDb.ExecuteSQL(@"
                            SELECT TOP 1 ReviewDate FROM dbo.UserCorporationLogo
                            WHERE UserID = @UserID AND ModerationStatus = 'Rejected' AND ReviewDate IS NOT NULL
                            ORDER BY ReviewDate DESC",
                            new Dictionary<string, object> { { "@UserID", user.userID } });

                    if (cooldownDt.Rows.Count > 0 && cooldownDt.Rows[0]["ReviewDate"] != DBNull.Value)
                    {
                        DateTime lastRejection = (DateTime)cooldownDt.Rows[0]["ReviewDate"];
                        if ((DateTime.Now - lastRejection).TotalHours < 1)
                        {
                            return Request.CreateResponse((HttpStatusCode)429, "Upload temporarily blocked after a rejection. Try again later.");
                        }
                    }

                    // Content hash blocking (disabled/abusive images)
                    DataTable hashDt = abuseDb.ExecuteSQL(@"
                        SELECT 1 FROM dbo.UserCorporationLogo 
                        WHERE ContentHash = @Hash AND ModerationStatus = 'Disabled'",
                        new Dictionary<string, object> { { "@Hash", contentHash } });
                    if (hashDt.Rows.Count > 0)
                    {
                        return Request.CreateResponse(HttpStatusCode.Forbidden, "This image has been blocked.");
                    }
                }

                byte[] processedBytes;
                int width = 128;
                int height = 128;

                var imageConfiguration = new Configuration(new SixLabors.ImageSharp.Formats.Png.PngConfigurationModule(),
                                                           new SixLabors.ImageSharp.Formats.Jpeg.JpegConfigurationModule(),
                                                           new SixLabors.ImageSharp.Formats.Webp.WebpConfigurationModule());
                imageConfiguration.MemoryAllocator = SixLabors.ImageSharp.Memory.MemoryAllocator.Create(
                    new SixLabors.ImageSharp.Memory.MemoryAllocatorOptions { MaximumPoolSizeMegabytes = 32 });

                using (var image = Image.Load(imageConfiguration, fileBytes))
                {
                    if (image.Width > 4096 || image.Height > 4096)
                    {
                        return Request.CreateResponse(HttpStatusCode.BadRequest, "Image dimensions exceed 4096x4096 limit.");
                    }

                    image.Mutate(x => x.Resize(new ResizeOptions
                    {
                        Size = new Size(width, height),
                        Mode = ResizeMode.Crop
                    }));
                    
                    using (var ms = new MemoryStream())
                    {
                        image.Save(ms, new PngEncoder());
                        processedBytes = ms.ToArray();
                    }
                }

                string fileKey = Guid.NewGuid().ToString("N");
                string uploadDir = Path.Combine(app.dataDirectory, "UserContent", "CorporationLogos");
                Directory.CreateDirectory(uploadDir);
                string savePath = Path.Combine(uploadDir, fileKey + ".png");

                File.WriteAllBytes(savePath, processedBytes);

                DatabaseHelper db = new DatabaseHelper();
                DataTable canceledDt;

                if (galaxyID > 0 && player != null)
                {
                    canceledDt = db.ExecuteSQL(@"
                        BEGIN TRAN;

                        IF NOT EXISTS (SELECT 1 FROM dbo.PlayerCorporationLogoProfile WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID)
                        BEGIN
                            INSERT INTO dbo.PlayerCorporationLogoProfile (GalaxyID, PlayerID, UserID, CurrentRevision) VALUES (@GalaxyID, @PlayerID, @UserID, 1)
                        END
                        ELSE
                        BEGIN
                            UPDATE dbo.PlayerCorporationLogoProfile
                            SET CurrentRevision = CurrentRevision + 1,
                                EntitlementExpiredDate = NULL,
                                ScheduledDeletionDate = NULL,
                                FilesDeletedDate = NULL,
                                UpdatedDate = GETDATE()
                            WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND UserID = @UserID
                        END

                        INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT LogoID, UserID, GalaxyID, PlayerID, 0, 'UserReplace', 'Pending', 'Canceled', 'Stored', 'PendingDeletion', 'Replaced by new upload'
                        FROM dbo.UserCorporationLogo
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                        UPDATE dbo.UserCorporationLogo
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        OUTPUT inserted.LogoID, inserted.FileKey
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                        INSERT INTO dbo.UserCorporationLogo (
                            UserID, GalaxyID, PlayerID, FileKey, OriginalFilename, MimeType, ContentHash, FileStatus, ModerationStatus, Width, Height, FileSize, SubmissionDate
                        )
                        OUTPUT inserted.LogoID
                        VALUES (
                            @UserID, @GalaxyID, @PlayerID, @FileKey, @OriginalFilename, 'image/png', @ContentHash, 'Stored', 'Pending', @Width, @Height, @FileSize, GETDATE()
                        );

                        COMMIT TRAN;", new Dictionary<string, object>
                    {
                        { "@UserID", user.userID },
                        { "@GalaxyID", galaxyID },
                        { "@PlayerID", player.playerID },
                        { "@FileKey", fileKey },
                        { "@OriginalFilename", originalFileName ?? "logo.png" },
                        { "@ContentHash", contentHash },
                        { "@Width", width },
                        { "@Height", height },
                        { "@FileSize", processedBytes.Length }
                    });
                }
                else
                {
                    canceledDt = db.ExecuteSQL(@"
                        BEGIN TRAN;

                        IF NOT EXISTS (SELECT 1 FROM dbo.UserCorporationLogoProfile WHERE UserID = @UserID)
                        BEGIN
                            INSERT INTO dbo.UserCorporationLogoProfile (UserID, CurrentRevision) VALUES (@UserID, 1)
                        END
                        ELSE
                        BEGIN
                            UPDATE dbo.UserCorporationLogoProfile
                            SET CurrentRevision = CurrentRevision + 1,
                                EntitlementExpiredDate = NULL,
                                ScheduledDeletionDate = NULL,
                                FilesDeletedDate = NULL,
                                UpdatedDate = GETDATE()
                            WHERE UserID = @UserID
                        END

                        INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT LogoID, UserID, 0, 'UserReplace', 'Pending', 'Canceled', 'Stored', 'PendingDeletion', 'Replaced by new upload'
                        FROM dbo.UserCorporationLogo
                        WHERE UserID = @UserID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                        UPDATE dbo.UserCorporationLogo
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        OUTPUT inserted.LogoID, inserted.FileKey
                        WHERE UserID = @UserID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                        INSERT INTO dbo.UserCorporationLogo (
                            UserID, FileKey, OriginalFilename, MimeType, ContentHash, FileStatus, ModerationStatus, Width, Height, FileSize, SubmissionDate
                        )
                        OUTPUT inserted.LogoID
                        VALUES (
                            @UserID, @FileKey, @OriginalFilename, 'image/png', @ContentHash, 'Stored', 'Pending', @Width, @Height, @FileSize, GETDATE()
                        );

                        COMMIT TRAN;", new Dictionary<string, object>
                    {
                        { "@UserID", user.userID },
                        { "@FileKey", fileKey },
                        { "@OriginalFilename", originalFileName ?? "logo.png" },
                        { "@ContentHash", contentHash },
                        { "@Width", width },
                        { "@Height", height },
                        { "@FileSize", processedBytes.Length }
                    });
                }

                // Post-commit: delete old canceled pending files from disk with reference counting guard
                foreach (DataRow canceledRow in canceledDt.Rows)
                {
                    string oldFileKey = canceledRow["FileKey"] != DBNull.Value ? (string)canceledRow["FileKey"] : null;
                    long oldLogoId = (long)canceledRow["LogoID"];
                    if (!string.IsNullOrEmpty(oldFileKey))
                    {
                        try
                        {
                            string oldPath = Path.Combine(uploadDir, oldFileKey + ".png");

                            // Safe reference counting check: only delete file if no other stored row references it
                            int otherRefs = Convert.ToInt32(db.ExecuteScalar(@"
                                SELECT COUNT(*) FROM dbo.UserCorporationLogo
                                WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND LogoID <> @LogoID",
                                new Dictionary<string, object> { { "@FileKey", oldFileKey }, { "@LogoID", oldLogoId } }));

                            if (otherRefs == 0 && File.Exists(oldPath))
                            {
                                File.Delete(oldPath);
                            }

                            db.ExecuteNonQuery(@"
                                UPDATE dbo.UserCorporationLogo
                                SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                                WHERE LogoID = @LogoID", new Dictionary<string, object> { { "@LogoID", oldLogoId } });
                        }
                        catch
                        {
                            db.ExecuteNonQuery(@"
                                UPDATE dbo.UserCorporationLogo SET FileStatus = 'DeleteFailed' WHERE LogoID = @LogoID",
                                new Dictionary<string, object> { { "@LogoID", oldLogoId } });
                        }
                    }
                }

                // Auto-approve for super admins
                if (user.isSuperAdmin)
                {
                    DataTable newLogoDt = (galaxyID > 0 && player != null)
                        ? db.ExecuteSQL(
                            "SELECT TOP 1 LogoID FROM dbo.UserCorporationLogo WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND FileStatus = 'Stored' AND ModerationStatus = 'Pending' ORDER BY SubmissionDate DESC",
                            new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } })
                        : db.ExecuteSQL(
                            "SELECT TOP 1 LogoID FROM dbo.UserCorporationLogo WHERE UserID = @UserID AND FileStatus = 'Stored' AND ModerationStatus = 'Pending' ORDER BY SubmissionDate DESC",
                            new Dictionary<string, object> { { "@UserID", user.userID } });

                    if (newLogoDt.Rows.Count > 0)
                    {
                        long newLogoId = (long)newLogoDt.Rows[0]["LogoID"];
                        app.galaxyManager.corpOps.ModerateCustomLogo(newLogoId, user.userID, true, "Auto-approved (super admin)");
                    }
                    return Request.CreateResponse(HttpStatusCode.OK, new { success = true, message = "Logo uploaded and auto-approved." });
                }

                long? scopeGalaxyID = galaxyID > 0 && player != null ? (long?)galaxyID : null;
                long? scopePlayerID = player != null ? (long?)player.playerID : null;
                EmailService.SendCorporationLogoModerationEmail(
                    user.userID,
                    user.loginID,
                    originalFileName ?? "logo.png",
                    scopeGalaxyID,
                    scopePlayerID);
                return Request.CreateResponse(HttpStatusCode.OK, new { success = true, message = "Logo uploaded and pending moderation." });
            }
            catch (Exception ex)
            {
                app.logToDisk($"Logo upload error: {ex.Message}");
                return Request.CreateResponse(HttpStatusCode.InternalServerError, "Error processing upload.");
            }
        }

        [HttpGet]
        [Route("galaxies/{galaxyID:long}/corporations/{corporationID:long}/logo")]
        public HttpResponseMessage GetCorporationLogo(long galaxyID, long corporationID, [FromUri] int rev = 0)
        {
            // Check cache first
            string cacheKey = $"logo:{galaxyID}:{corporationID}";
            CachedLogoEntry cached;
            if (_logoCache.TryGetValue(cacheKey, out cached) && cached.ExpiresAt > DateTime.UtcNow)
            {
                if (cached.FileKey == null)
                {
                    return Request.CreateResponse(HttpStatusCode.NotFound);
                }

                string cachedFilePath = Path.Combine(app.dataDirectory, "UserContent", "CorporationLogos", cached.FileKey + ".png");
                if (File.Exists(cachedFilePath))
                {
                    var cachedResponse = new HttpResponseMessage(HttpStatusCode.OK);
                    cachedResponse.Content = new StreamContent(new FileStream(cachedFilePath, FileMode.Open, FileAccess.Read));
                    cachedResponse.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    cachedResponse.Headers.CacheControl = new CacheControlHeaderValue { Public = true, MaxAge = TimeSpan.FromMinutes(5), MustRevalidate = true };
                    return cachedResponse;
                }
            }

            DatabaseHelper db = new DatabaseHelper();
            
            // Corporation logos are bound to a specific player and galaxy.
            DataTable dt = db.ExecuteSQL(@"
                SELECT TOP 1 pl.UserID, l.FileKey, ISNULL(p.CurrentRevision, 1) AS CurrentRevision
                FROM dbo.Corporation c
                INNER JOIN dbo.Player pl ON c.OwningPlayerID = pl.PlayerID AND c.GalaxyID = pl.GalaxyID
                INNER JOIN dbo.SectorumUser su ON pl.UserID = su.UserID AND su.Active = 1
                LEFT JOIN dbo.UserCorporationLogo l ON c.CustomLogoID = l.LogoID
                    AND l.UserID = pl.UserID AND l.GalaxyID = c.GalaxyID AND l.PlayerID = pl.PlayerID
                LEFT JOIN dbo.PlayerCorporationLogoProfile p ON pl.GalaxyID = p.GalaxyID AND pl.PlayerID = p.PlayerID
                LEFT JOIN dbo.UserEntitlement ue ON su.UserID = ue.UserID
                    AND ue.EntitlementKey = 'private_galaxy_basic' 
                    AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                         OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                LEFT JOIN dbo.GalaxyCosmeticEntitlement gce ON su.UserID = gce.UserID
                    AND gce.GalaxyID = c.GalaxyID
                    AND gce.CosmeticKey = 'custom_corporation_logo'
                    AND gce.Status = 'active'
                WHERE c.GalaxyID = @GalaxyID 
                  AND c.CorporationID = @CorporationID
                  AND c.CustomLogoAppliedDate IS NOT NULL
                  AND l.LogoID IS NOT NULL
                  AND l.ModerationStatus = 'Approved' 
                  AND l.FileStatus = 'Stored'
                  AND (ue.UserEntitlementID IS NOT NULL OR gce.GalaxyCosmeticEntitlementID IS NOT NULL)
                  AND (p.EntitlementExpiredDate IS NULL OR gce.GalaxyCosmeticEntitlementID IS NOT NULL)",
                new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@CorporationID", corporationID }
                });

            if (dt.Rows.Count == 0)
            {
                app.logToDisk($"Corporation logo not resolved: GalaxyID={galaxyID}, CorporationID={corporationID}. Check CustomLogoID, applied date, approved stored logo, and active entitlement.");
                _logoCache[cacheKey] = new CachedLogoEntry { FileKey = null, ExpiresAt = DateTime.UtcNow.Add(_logoCacheTtl) };
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            string fileKey = (string)dt.Rows[0]["FileKey"];
            string filePath = Path.Combine(app.dataDirectory, "UserContent", "CorporationLogos", fileKey + ".png");

            // Safe copy fallback if pending copy in queue has not run yet
            if (!File.Exists(filePath))
            {
                TryCopyQueuedLogoFile(db, fileKey, filePath);
            }

            if (!File.Exists(filePath))
            {
                app.logToDisk($"Corporation logo file missing: GalaxyID={galaxyID}, CorporationID={corporationID}, OwnerUserID={dt.Rows[0]["UserID"]}, FileKey={fileKey}.");
                _logoCache[cacheKey] = new CachedLogoEntry { FileKey = null, ExpiresAt = DateTime.UtcNow.Add(_logoCacheTtl) };
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            _logoCache[cacheKey] = new CachedLogoEntry { FileKey = fileKey, ExpiresAt = DateTime.UtcNow.Add(_logoCacheTtl) };
            app.logToDisk($"Corporation logo served: GalaxyID={galaxyID}, CorporationID={corporationID}, OwnerUserID={dt.Rows[0]["UserID"]}, FileKey={fileKey}.");

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StreamContent(new FileStream(filePath, FileMode.Open, FileAccess.Read));
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            response.Headers.CacheControl = new CacheControlHeaderValue { Public = true, MaxAge = TimeSpan.FromMinutes(5), MustRevalidate = true };

            return response;
        }

        [HttpGet]
        [Route("user/logo")]
        public HttpResponseMessage GetUserLogo([FromUri] long galaxyId = 0)
        {
            IEnumerable<string> sessionHeaders;
            if (!Request.Headers.TryGetValues("X-Sectorum-Session", out sessionHeaders))
            {
                return Request.CreateResponse(HttpStatusCode.Unauthorized);
            }
            string sessionGuid = sessionHeaders.FirstOrDefault();
            SectorumUser user = GetUserFromSession(sessionGuid);
            if (user == null)
            {
                return Request.CreateResponse(HttpStatusCode.Unauthorized);
            }

            if (galaxyId <= 0)
            {
                IEnumerable<string> galaxyHeaders;
                if (Request.Headers.TryGetValues("X-Sectorum-GalaxyID", out galaxyHeaders))
                {
                    long.TryParse(galaxyHeaders.FirstOrDefault(), out galaxyId);
                }
            }

            DatabaseHelper db = new DatabaseHelper();
            Player player = null;
            if (galaxyId > 0)
            {
                player = app.galaxyManager.playerOps.GetPlayerFromUser(galaxyId, user);
                if (player == null)
                {
                    return Request.CreateResponse(HttpStatusCode.NotFound);
                }
            }

            DataTable dt = galaxyId > 0
                ? db.ExecuteSQL(@"
                    SELECT TOP 1 FileKey
                    FROM dbo.UserCorporationLogo
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND FileStatus = 'Stored'
                    ORDER BY CASE ModerationStatus WHEN 'Pending' THEN 1 WHEN 'Approved' THEN 2 ELSE 3 END ASC, SubmissionDate DESC",
                    new Dictionary<string, object>
                    {
                        { "@GalaxyID", galaxyId },
                        { "@PlayerID", player.playerID }
                    })
                : db.ExecuteSQL(@"
                    SELECT TOP 1 FileKey
                    FROM dbo.UserCorporationLogo
                    WHERE UserID = @UserID AND FileStatus = 'Stored'
                    ORDER BY CASE ModerationStatus WHEN 'Pending' THEN 1 WHEN 'Approved' THEN 2 ELSE 3 END ASC, SubmissionDate DESC",
                    new Dictionary<string, object>
                    {
                        { "@UserID", user.userID }
                    });

            if (dt.Rows.Count == 0)
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            string fileKey = (string)dt.Rows[0]["FileKey"];
            string filePath = Path.Combine(app.dataDirectory, "UserContent", "CorporationLogos", fileKey + ".png");

            // Safe copy fallback if pending copy in queue has not run yet
            if (!File.Exists(filePath))
            {
                TryCopyQueuedLogoFile(db, fileKey, filePath);
            }

            if (!File.Exists(filePath))
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StreamContent(new FileStream(filePath, FileMode.Open, FileAccess.Read));
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            response.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

            return response;
        }

        private static void TryCopyQueuedLogoFile(DatabaseHelper db, string targetFileKey, string targetPath)
        {
            try
            {
                DataTable queueDt = db.ExecuteSQL(
                    "SELECT TOP 1 SourceFileKey FROM dbo.LogoFileMigrationQueue WHERE TargetFileKey = @TargetKey",
                    new Dictionary<string, object> { { "@TargetKey", targetFileKey } });

                if (queueDt.Rows.Count > 0)
                {
                    string srcKey = (string)queueDt.Rows[0]["SourceFileKey"];
                    string srcPath = Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "CorporationLogos", srcKey + ".png");
                    if (File.Exists(srcPath) && !File.Exists(targetPath))
                    {
                        File.Copy(srcPath, targetPath, overwrite: true);
                        db.ExecuteNonQuery(
                            "UPDATE dbo.LogoFileMigrationQueue SET Copied = 1 WHERE TargetFileKey = @TargetKey",
                            new Dictionary<string, object> { { "@TargetKey", targetFileKey } });
                    }
                }
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"TryCopyQueuedLogoFile failed for {targetFileKey}: {ex.Message}");
            }
        }

        [HttpGet]
        [Route("admin/{fileKey}")]
        public HttpResponseMessage GetAdminLogo(string fileKey)
        {
            // B5: Verify admin session — the request comes from the admin MVC page loaded in the same browser
            var session = HttpContext.Current?.Session;
            if (session == null || session["AdminUser"] == null)
            {
                return Request.CreateResponse(HttpStatusCode.Unauthorized);
            }

            string filePath = Path.Combine(app.dataDirectory, "UserContent", "CorporationLogos", fileKey + ".png");
            if (!File.Exists(filePath))
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StreamContent(new FileStream(filePath, FileMode.Open, FileAccess.Read));
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            response.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

            return response;
        }

        private SectorumUser GetUserFromSession(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            var dict = app.GetSession(guid);
            if (dict != null && dict.ContainsKey("user"))
            {
                return dict["user"] as SectorumUser;
            }
            return null;
        }

        private string GetSha256Hash(byte[] data)
        {
            using (var sha256 = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(data);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
