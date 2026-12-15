using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Web.Http;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;
using Sectorum.Models;
using Sectorum.Database;
using System.Data;
using Sectorum.Services;

namespace Sectorum.Controllers
{
    [RoutePrefix("pictures")]
    public class PictureController : ApiController
    {
        private SectorumApp app = SectorumApp.Instance;

        public static void PopulatePlayerPictureMetadata(Player player)
        {
            if (player == null || player.userID <= 0)
            {
                return;
            }

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL(@"
                SELECT
                    CASE WHEN EXISTS (
                        SELECT 1
                        FROM dbo.SectorumUser su
                        INNER JOIN dbo.UserPlayerPicture pic ON pic.UserID = su.UserID
                            AND pic.ModerationStatus = 'Approved' AND pic.FileStatus = 'Stored'
                        WHERE su.UserID = @UserID AND su.Active = 1
                          AND (su.IsSuperAdmin = 1
                               OR EXISTS (
                                   SELECT 1 FROM dbo.UserEntitlement ue
                                   WHERE ue.UserID = su.UserID AND ue.EntitlementKey = 'private_galaxy_basic'
                                     AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                                          OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                               )
                               OR EXISTS (
                                   SELECT 1 FROM dbo.UserCosmeticEntitlement uce
                                   WHERE uce.UserID = su.UserID AND uce.CosmeticKey = 'custom_player_picture' AND uce.Status = 'active'
                               ))
                    ) THEN 1 ELSE 0 END AS HasCustomPlayerPicture,
                    ISNULL((SELECT CurrentRevision FROM dbo.UserPlayerPictureProfile WHERE UserID = @UserID), 0) AS PlayerPictureRevision",
                new Dictionary<string, object> { { "@UserID", player.userID } });

            if (dt.Rows.Count > 0)
            {
                player.hasCustomPlayerPicture = Convert.ToBoolean(dt.Rows[0]["HasCustomPlayerPicture"]);
                player.playerPictureRevision = Convert.ToInt32(dt.Rows[0]["PlayerPictureRevision"]);
            }
        }

        [HttpPost]
        [Route("upload")]
        public async Task<HttpResponseMessage> UploadPicture()
        {
            string savedFilePath = null;
            bool pictureRecordCreated = false;

            if (!Request.Content.IsMimeMultipartContent())
            {
                return Request.CreateResponse(HttpStatusCode.UnsupportedMediaType);
            }

            const long maxUploadBytes = 2L * 1024 * 1024;
            const long multipartAllowanceBytes = 64L * 1024;
            if (Request.Content.Headers.ContentLength.HasValue &&
                Request.Content.Headers.ContentLength.Value > maxUploadBytes + multipartAllowanceBytes)
            {
                return Request.CreateResponse(HttpStatusCode.RequestEntityTooLarge, "File size exceeds 2MB limit.");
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

            PaymentService ps = new PaymentService();
            if (!ps.HasCustomPlayerPictureEntitlement(user.userID))
            {
                return Request.CreateResponse(HttpStatusCode.Forbidden, "Requires Custom Player Picture Entitlement.");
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
                if (fileBytes.Length > maxUploadBytes)
                {
                    return Request.CreateResponse(HttpStatusCode.BadRequest, "File size exceeds 2MB limit.");
                }

                string contentHash = GetSha256Hash(fileBytes);
                string originalFileName = file.Headers.ContentDisposition.FileName?.Trim('\"');

                // Abuse controls — skip for super admins
                if (!user.isSuperAdmin)
                {
                    DatabaseHelper abuseDb = new DatabaseHelper();

                    // Daily upload limit (5 per 24 hours per user)
                    DataTable dailyDt = abuseDb.ExecuteSQL(@"
                        SELECT COUNT(*) AS UploadCount FROM dbo.UserPlayerPicture
                        WHERE UserID = @UserID AND SubmissionDate >= DATEADD(DAY, -1, GETDATE())",
                        new Dictionary<string, object> { { "@UserID", user.userID } });

                    if (dailyDt.Rows.Count > 0 && (int)dailyDt.Rows[0]["UploadCount"] >= 5)
                    {
                        return Request.CreateResponse((HttpStatusCode)429, "Daily upload limit reached. Try again later.");
                    }

                    // Rejection cooldown (1 hour)
                    DataTable cooldownDt = abuseDb.ExecuteSQL(@"
                        SELECT TOP 1 ReviewDate FROM dbo.UserPlayerPicture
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

                    // Content hash blocking (abusive images blocked by admin)
                    DataTable hashDt = abuseDb.ExecuteSQL(@"
                        SELECT 1 FROM dbo.UserPlayerPicture
                        WHERE ContentHash = @Hash AND IsAbusiveBlocked = 1",
                        new Dictionary<string, object> { { "@Hash", contentHash } });
                    if (hashDt.Rows.Count > 0)
                    {
                        return Request.CreateResponse(HttpStatusCode.Forbidden, "This image has been blocked.");
                    }
                }

                byte[] processedBytes;
                int width = 256;
                int height = 256;

                var imageConfiguration = new Configuration(new SixLabors.ImageSharp.Formats.Png.PngConfigurationModule(),
                                                           new SixLabors.ImageSharp.Formats.Jpeg.JpegConfigurationModule(),
                                                           new SixLabors.ImageSharp.Formats.Webp.WebpConfigurationModule());
                imageConfiguration.MemoryAllocator = SixLabors.ImageSharp.Memory.MemoryAllocator.Create(
                    new SixLabors.ImageSharp.Memory.MemoryAllocatorOptions { MaximumPoolSizeMegabytes = 32 });

                SixLabors.ImageSharp.Formats.IImageFormat imageFormat;
                var imageInfo = Image.Identify(imageConfiguration, fileBytes, out imageFormat);
                if (imageInfo == null)
                {
                    return Request.CreateResponse(HttpStatusCode.BadRequest, "The uploaded file is not a supported image.");
                }
                if (imageInfo.Width > 4096 || imageInfo.Height > 4096)
                {
                    return Request.CreateResponse(HttpStatusCode.BadRequest, "Image dimensions exceed 4096x4096 limit.");
                }

                using (var image = Image.Load(imageConfiguration, fileBytes))
                {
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
                string uploadDir = Path.Combine(app.dataDirectory, "UserContent", "PlayerPictures");
                Directory.CreateDirectory(uploadDir);
                string savePath = Path.Combine(uploadDir, fileKey + ".png");
                savedFilePath = savePath;

                File.WriteAllBytes(savePath, processedBytes);

                DatabaseHelper db = new DatabaseHelper();
                DataTable canceledDt = db.ExecuteSQL(@"
                    BEGIN TRAN;

                    IF NOT EXISTS (SELECT 1 FROM dbo.UserPlayerPictureProfile WHERE UserID = @UserID)
                    BEGIN
                        INSERT INTO dbo.UserPlayerPictureProfile (UserID, CurrentRevision) VALUES (@UserID, 1);
                    END

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT PictureID, UserID, 0, 'UserReplace', 'Pending', 'Canceled', 'Stored', 'PendingDeletion', 'Replaced by new upload'
                    FROM dbo.UserPlayerPicture
                    WHERE UserID = @UserID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                    OUTPUT inserted.PictureID, inserted.FileKey
                    WHERE UserID = @UserID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                    INSERT INTO dbo.UserPlayerPicture (
                        UserID, FileKey, OriginalFilename, MimeType, ContentHash, FileStatus, ModerationStatus, Width, Height, FileSize, SubmissionDate
                    )
                    OUTPUT inserted.PictureID
                    VALUES (
                        @UserID, @FileKey, @OriginalFilename, 'image/png', @ContentHash, 'Stored', 'Pending', @Width, @Height, @FileSize, GETDATE()
                    );

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT PictureID, UserID, 0, 'UserUpload', NULL, 'Pending', NULL, 'Stored', 'Uploaded new picture'
                    FROM dbo.UserPlayerPicture
                    WHERE FileKey = @FileKey;

                    COMMIT TRAN;", new Dictionary<string, object>
                {
                    { "@UserID", user.userID },
                    { "@FileKey", fileKey },
                    { "@OriginalFilename", originalFileName ?? "picture.png" },
                    { "@ContentHash", contentHash },
                    { "@Width", width },
                    { "@Height", height },
                    { "@FileSize", processedBytes.Length }
                });
                pictureRecordCreated = true;

                // Post-commit: delete old canceled pending files from disk with reference counting guard
                foreach (DataRow canceledRow in canceledDt.Rows)
                {
                    string oldFileKey = canceledRow["FileKey"] != DBNull.Value ? (string)canceledRow["FileKey"] : null;
                    long oldPictureId = (long)canceledRow["PictureID"];
                    if (!string.IsNullOrEmpty(oldFileKey))
                    {
                        try
                        {
                            string oldPath = Path.Combine(uploadDir, oldFileKey + ".png");

                            int otherRefs = Convert.ToInt32(db.ExecuteScalar(@"
                                SELECT COUNT(*) FROM dbo.UserPlayerPicture
                                WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND PictureID <> @PictureID",
                                new Dictionary<string, object> { { "@FileKey", oldFileKey }, { "@PictureID", oldPictureId } }));

                            if (otherRefs == 0 && File.Exists(oldPath))
                            {
                                File.Delete(oldPath);
                            }

                            db.ExecuteNonQuery(@"
                                UPDATE dbo.UserPlayerPicture
                                SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                                WHERE PictureID = @PictureID", new Dictionary<string, object> { { "@PictureID", oldPictureId } });
                        }
                        catch
                        {
                            db.ExecuteNonQuery(@"
                                UPDATE dbo.UserPlayerPicture SET FileStatus = 'DeleteFailed' WHERE PictureID = @PictureID",
                                new Dictionary<string, object> { { "@PictureID", oldPictureId } });
                        }
                    }
                }

                // Auto-approve for super admins
                if (user.isSuperAdmin)
                {
                    DataTable newPicDt = db.ExecuteSQL(
                        "SELECT TOP 1 PictureID FROM dbo.UserPlayerPicture WHERE UserID = @UserID AND FileStatus = 'Stored' AND ModerationStatus = 'Pending' ORDER BY SubmissionDate DESC",
                        new Dictionary<string, object> { { "@UserID", user.userID } });

                    if (newPicDt.Rows.Count > 0)
                    {
                        long newPicId = (long)newPicDt.Rows[0]["PictureID"];
                        ModeratePlayerPicture(newPicId, user.userID, true, "Auto-approved (super admin)");
                    }
                    return Request.CreateResponse(HttpStatusCode.OK, new { success = true, message = "Picture uploaded and auto-approved." });
                }

                EmailService.SendPlayerPictureModerationEmail(user.userID, user.loginID, originalFileName ?? "picture.png");
                return Request.CreateResponse(HttpStatusCode.OK, new { success = true, message = "Picture uploaded and pending moderation." });
            }
            catch (UnknownImageFormatException)
            {
                return Request.CreateResponse(HttpStatusCode.BadRequest, "The uploaded file is not a supported image.");
            }
            catch (Exception ex)
            {
                if (!pictureRecordCreated && !string.IsNullOrEmpty(savedFilePath))
                {
                    try
                    {
                        if (File.Exists(savedFilePath)) File.Delete(savedFilePath);
                    }
                    catch (Exception cleanupException)
                    {
                        app.logToDisk($"Failed to remove unreferenced player picture upload: {cleanupException.Message}");
                    }
                }
                app.logToDisk($"Picture upload error: {ex.Message}");
                return Request.CreateResponse(HttpStatusCode.InternalServerError, "Error processing picture: " + ex.Message);
            }
        }

        [HttpGet]
        [Route("users/{userID:long}/picture")]
        public HttpResponseMessage GetPlayerPicture(long userID)
        {
            if (userID <= 0)
            {
                return Request.CreateResponse(HttpStatusCode.BadRequest);
            }

            DatabaseHelper db = new DatabaseHelper();

            // Public serving requires BOTH:
            // 1. ModerationStatus = 'Approved' and FileStatus = 'Stored'
            // 2. Effective player picture entitlement (active subscription or active UserCosmeticEntitlement)
            DataTable dt = db.ExecuteSQL(@"
                SELECT TOP 1 p.PictureID, p.FileKey, ISNULL(prof.CurrentRevision, 1) AS CurrentRevision
                FROM dbo.SectorumUser su
                INNER JOIN dbo.UserPlayerPicture p ON su.UserID = p.UserID AND p.ModerationStatus = 'Approved' AND p.FileStatus = 'Stored'
                LEFT JOIN dbo.UserPlayerPictureProfile prof ON su.UserID = prof.UserID
                LEFT JOIN dbo.UserEntitlement ue ON su.UserID = ue.UserID
                    AND ue.EntitlementKey = 'private_galaxy_basic'
                    AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                         OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                LEFT JOIN dbo.UserCosmeticEntitlement uce ON su.UserID = uce.UserID
                    AND uce.CosmeticKey = 'custom_player_picture'
                    AND uce.Status = 'active'
                WHERE su.UserID = @UserID
                  AND su.Active = 1
                  AND (su.IsSuperAdmin = 1 OR ue.UserEntitlementID IS NOT NULL OR uce.UserCosmeticEntitlementID IS NOT NULL)",
                new Dictionary<string, object>
                {
                    { "@UserID", userID }
                });

            if (dt.Rows.Count == 0)
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            string fileKey = (string)dt.Rows[0]["FileKey"];
            int revision = Convert.ToInt32(dt.Rows[0]["CurrentRevision"]);
            string filePath = Path.Combine(app.dataDirectory, "UserContent", "PlayerPictures", fileKey + ".png");

            if (!File.Exists(filePath))
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            string etag = $"\"{fileKey}_{revision}\"";
            var clientIfNoneMatch = Request.Headers.IfNoneMatch.FirstOrDefault();
            if (clientIfNoneMatch != null && clientIfNoneMatch.Tag == etag)
            {
                return Request.CreateResponse(HttpStatusCode.NotModified);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StreamContent(new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read));
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            response.Headers.ETag = new EntityTagHeaderValue(etag);
            response.Headers.CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = TimeSpan.Zero,
                MustRevalidate = true
            };

            return response;
        }

        [HttpGet]
        [Route("user/picture/{pictureId:long}")]
        public HttpResponseMessage GetUserPicturePreview(long pictureId)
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

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL(@"
                SELECT PictureID, UserID, FileKey, ModerationStatus, FileStatus
                FROM dbo.UserPlayerPicture
                WHERE PictureID = @PictureID AND FileStatus = 'Stored'",
                new Dictionary<string, object> { { "@PictureID", pictureId } });

            if (dt.Rows.Count == 0)
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            long ownerUserId = (long)dt.Rows[0]["UserID"];
            if (ownerUserId != user.userID && !user.isSuperAdmin)
            {
                return Request.CreateResponse(HttpStatusCode.Forbidden);
            }

            string fileKey = (string)dt.Rows[0]["FileKey"];
            string filePath = Path.Combine(app.dataDirectory, "UserContent", "PlayerPictures", fileKey + ".png");

            if (!File.Exists(filePath))
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StreamContent(new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read));
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            response.Headers.CacheControl = new CacheControlHeaderValue { Private = true, NoCache = true };

            return response;
        }

        [HttpPost]
        [Route("user/cancel-pending")]
        public HttpResponseMessage CancelPendingPicture()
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

            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL(@"
                BEGIN TRAN;

                INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                SELECT PictureID, UserID, 0, 'UserCancel', 'Pending', 'Canceled', 'Stored', 'PendingDeletion', 'Canceled by user'
                FROM dbo.UserPlayerPicture
                WHERE UserID = @UserID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                UPDATE dbo.UserPlayerPicture
                SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                OUTPUT inserted.PictureID, inserted.FileKey
                WHERE UserID = @UserID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                COMMIT TRAN;", new Dictionary<string, object> { { "@UserID", user.userID } });

            if (dt.Rows.Count == 0)
            {
                return Request.CreateResponse(HttpStatusCode.OK, new { success = false, message = "No pending picture found to cancel." });
            }

            string uploadDir = Path.Combine(app.dataDirectory, "UserContent", "PlayerPictures");
            foreach (DataRow row in dt.Rows)
            {
                string fileKey = row["FileKey"] != DBNull.Value ? (string)row["FileKey"] : null;
                long picId = (long)row["PictureID"];
                if (!string.IsNullOrEmpty(fileKey))
                {
                    try
                    {
                        string path = Path.Combine(uploadDir, fileKey + ".png");
                        int otherRefs = Convert.ToInt32(db.ExecuteScalar(@"
                            SELECT COUNT(*) FROM dbo.UserPlayerPicture
                            WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND PictureID <> @PictureID",
                            new Dictionary<string, object> { { "@FileKey", fileKey }, { "@PictureID", picId } }));

                        if (otherRefs == 0 && File.Exists(path))
                        {
                            File.Delete(path);
                        }

                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserPlayerPicture
                            SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                            WHERE PictureID = @PictureID", new Dictionary<string, object> { { "@PictureID", picId } });
                    }
                    catch
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserPlayerPicture SET FileStatus = 'DeleteFailed' WHERE PictureID = @PictureID",
                            new Dictionary<string, object> { { "@PictureID", picId } });
                    }
                }
            }

            return Request.CreateResponse(HttpStatusCode.OK, new { success = true, message = "Pending picture submission canceled." });
        }

        [HttpGet]
        [Route("admin/{fileKey}")]
        public HttpResponseMessage GetAdminPicture(string fileKey)
        {
            var adminSession = System.Web.HttpContext.Current?.Session;
            if (adminSession == null || !(adminSession["AdminUser"] is SectorumUser adminUser) || !adminUser.isAdmin)
            {
                return Request.CreateResponse(HttpStatusCode.Unauthorized);
            }

            string filePath = Path.Combine(app.dataDirectory, "UserContent", "PlayerPictures", fileKey + ".png");
            if (!File.Exists(filePath))
            {
                return Request.CreateResponse(HttpStatusCode.NotFound);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StreamContent(new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read));
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            response.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

            return response;
        }

        public static void ModeratePlayerPicture(long pictureID, long adminUserID, bool approve, string reason = "")
        {
            DatabaseHelper db = new DatabaseHelper();
            DataTable picDt = db.ExecuteSQL(@"
                SELECT PictureID, UserID, ModerationStatus, FileStatus, FileKey
                FROM dbo.UserPlayerPicture WHERE PictureID = @PictureID",
                new Dictionary<string, object> { { "@PictureID", pictureID } });

            if (picDt.Rows.Count == 0) return;

            long userId = (long)picDt.Rows[0]["UserID"];
            string oldStatus = (string)picDt.Rows[0]["ModerationStatus"];
            string fileStatus = (string)picDt.Rows[0]["FileStatus"];
            if (oldStatus != "Pending" || fileStatus != "Stored")
            {
                throw new InvalidOperationException("Only stored pending pictures can be approved or rejected.");
            }

            if (approve)
            {
                // Keep previous approved assets for the grace-period cleanup worker.
                db.ExecuteNonQuery(@"
                    BEGIN TRAN;

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT PictureID, UserID, @AdminUserID, 'AutoSupersede', ModerationStatus, 'Superseded', FileStatus, 'PendingDeletion', 'Superseded by newly approved picture'
                    FROM dbo.UserPlayerPicture
                    WHERE UserID = @UserID AND ModerationStatus = 'Approved' AND PictureID <> @PictureID;

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Superseded', FileStatus = 'PendingDeletion'
                    WHERE UserID = @UserID AND ModerationStatus = 'Approved' AND PictureID <> @PictureID;

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Approved',
                        ReviewDate = GETDATE(),
                        ReviewingAdminID = @AdminUserID,
                        ModerationNote = @Reason
                    WHERE PictureID = @PictureID;

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    VALUES (@PictureID, @UserID, @AdminUserID, 'Approve', @OldStatus, 'Approved', 'Stored', 'Stored', @Reason);

                    UPDATE dbo.UserPlayerPictureProfile
                    SET CurrentRevision = CurrentRevision + 1, UpdatedDate = GETDATE()
                    WHERE UserID = @UserID;

                    COMMIT TRAN;", new Dictionary<string, object>
                {
                    { "@PictureID", pictureID },
                    { "@UserID", userId },
                    { "@AdminUserID", adminUserID },
                    { "@OldStatus", oldStatus },
                    { "@Reason", reason ?? "" }
                });
            }
            else
            {
                db.ExecuteNonQuery(@"
                    BEGIN TRAN;

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Rejected',
                        FileStatus = 'PendingDeletion',
                        ReviewDate = GETDATE(),
                        ReviewingAdminID = @AdminUserID,
                        ModerationNote = @Reason
                    WHERE PictureID = @PictureID AND ModerationStatus = 'Pending' AND FileStatus = 'Stored';

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    VALUES (@PictureID, @UserID, @AdminUserID, 'Reject', @OldStatus, 'Rejected', 'Stored', 'PendingDeletion', @Reason);

                    COMMIT TRAN;", new Dictionary<string, object>
                {
                    { "@PictureID", pictureID },
                    { "@UserID", userId },
                    { "@AdminUserID", adminUserID },
                    { "@OldStatus", oldStatus },
                    { "@Reason", reason ?? "" }
                });
            }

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
