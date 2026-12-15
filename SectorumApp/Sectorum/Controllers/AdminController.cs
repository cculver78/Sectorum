using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using Sectorum.Database;
using Sectorum.Models;
using Sectorum.Util;

namespace Sectorum.Controllers
{
    public class AdminController : Controller
    {
        private DatabaseHelper _db = new DatabaseHelper();

        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            string actionName = filterContext.ActionDescriptor.ActionName.ToLower();
            // Skip auth for login, error pages, and email verification
            string[] publicActions = { "login", "error", "notfound", "verifyemail", "resetpassword", "resetpasswordsuccess" };
            if (!publicActions.Contains(actionName))
            {
                if (Session["AdminUser"] == null)
                {
                    filterContext.Result = RedirectToAction("Login", "Admin");
                }
            }
            base.OnActionExecuting(filterContext);
        }

        public ActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public ActionResult Login(string username, string password)
        {
            if (Services.ThrottlingService.IsIpThrottled("admin-login", 10, TimeSpan.FromMinutes(15)))
            {
                ViewBag.Error = "Too many login attempts. Please try again later.";
                return View();
            }

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Username and password required.";
                return View();
            }

            // 1. Get the user by username first to retrieve the seed
            SectorumUser user = SectorumApp.Instance.securityManager.GetUser(username, null, null);

            if (user != null)
            {
                if (SectorumApp.Instance.securityManager.VerifyAndUpgradePassword(user, password))
                {
                    if (user.isAdmin)
                    {
                        Session["AdminUser"] = user;
                        return RedirectToAction("Index");
                    }
                    else
                    {
                        ViewBag.Error = "Access Denied. You are not an administrator.";
                        return View();
                    }
                }
                else
                {
                    ViewBag.Error = "Invalid credentials.";
                    return View();
                }
            }
            else
            {
                ViewBag.Error = "Invalid credentials.";
                return View();
            }
        }

        /// <summary>
        /// Port of FunEncryption.doFunDecrypt from Dart
        /// Decrypts the seed stored in the database
        /// </summary>
        private string DoFunDecrypt(string data)
        {
            try
            {
                string decStr = "";
                string specials = "._%*!@^#|";

                int lowestKeyIdx = 999999;

                for (int i = 0; i < specials.Length; i++)
                {
                    char s = specials[i];
                    int sidx = data.IndexOf(s);

                    if (sidx != -1 && sidx < lowestKeyIdx)
                    {
                        lowestKeyIdx = sidx;
                    }
                }

                string reversedKey = data.Substring(0, lowestKeyIdx);
                string keyStr = "";
                for (int i = reversedKey.Length - 1; i >= 0; i--)
                {
                    keyStr += reversedKey[i];
                }

                int key = int.Parse(keyStr);

                data = data.Substring(lowestKeyIdx + 1);

                foreach (char s in specials)
                {
                    data = data.Replace(s.ToString(), "");
                }

                // now we have data string with sequences c1c2ch
                int currPos = 0;
                bool c2bigger = true;

                while (currPos < data.Length)
                {
                    int c1 = int.Parse(data[currPos].ToString());
                    int c2 = int.Parse(data[currPos + 1].ToString());

                    int len = c2bigger ? c2 - c1 : c1 - c2;

                    string charCodeStr = data.Substring(currPos + 2, len);

                    int rawCode = int.Parse(charCodeStr);
                    int letterCode = rawCode - key;

                    decStr += (char)letterCode;

                    currPos = currPos + 2 + len;

                    c2bigger = !c2bigger;
                }

                return decStr;
            }
            catch
            {
                return data;
            }
        }

        public ActionResult Logout()
        {
            Session["AdminUser"] = null;
            return RedirectToAction("Login");
        }

        // GET: Admin
        public ActionResult Index()
        {
            // Fetch dashboard stats
            var stats = new Dictionary<string, object>();
            
            // User stats
            DataTable userStats = _db.ExecuteSQL("SELECT COUNT(*) AS Total, SUM(CASE WHEN Active = 1 THEN 1 ELSE 0 END) AS Active FROM SectorumUser");
            if (userStats.Rows.Count > 0)
            {
                stats["TotalUsers"] = userStats.Rows[0]["Total"];
                stats["ActiveUsers"] = userStats.Rows[0]["Active"];
            }
            
            // Player stats
            DataTable playerStats = _db.ExecuteSQL(@"
                SELECT 
                    COUNT(*) AS Total,
                    SUM(CASE WHEN Active = 1 AND Dead = 0 THEN 1 ELSE 0 END) AS ActiveAlive,
                    SUM(CASE WHEN Dead = 1 THEN 1 ELSE 0 END) AS Dead,
                    SUM(CASE WHEN Commissioned = 1 THEN 1 ELSE 0 END) AS Commissioned
                FROM Player");
            if (playerStats.Rows.Count > 0)
            {
                stats["TotalPlayers"] = playerStats.Rows[0]["Total"];
                stats["ActiveAlivePlayers"] = playerStats.Rows[0]["ActiveAlive"];
                stats["DeadPlayers"] = playerStats.Rows[0]["Dead"];
                stats["CommissionedPlayers"] = playerStats.Rows[0]["Commissioned"];
            }
            
            // Ship stats
            DataTable shipStats = _db.ExecuteSQL("SELECT COUNT(*) AS Total FROM Ship");
            if (shipStats.Rows.Count > 0)
            {
                stats["TotalShips"] = shipStats.Rows[0]["Total"];
            }
            
            // Planet stats
            DataTable planetStats = _db.ExecuteSQL(@"
                SELECT 
                    COUNT(*) AS Total,
                    SUM(CASE WHEN OwningPlayerID IS NOT NULL AND OwningPlayerID > 0 THEN 1 ELSE 0 END) AS PlayerOwned
                FROM Planet");
            if (planetStats.Rows.Count > 0)
            {
                stats["TotalPlanets"] = planetStats.Rows[0]["Total"];
                stats["PlayerOwnedPlanets"] = planetStats.Rows[0]["PlayerOwned"];
            }
            
            // Sector stats
            DataTable sectorStats = _db.ExecuteSQL("SELECT COUNT(*) AS Total FROM Sector");
            if (sectorStats.Rows.Count > 0)
            {
                stats["TotalSectors"] = sectorStats.Rows[0]["Total"];
            }
            
            // Recent logins (last 24 hours)
            DataTable recentLogins = _db.ExecuteSQL("SELECT COUNT(*) AS Recent FROM SectorumUser WHERE LastLoginDate >= DATEADD(hour, -24, GETDATE())");
            if (recentLogins.Rows.Count > 0)
            {
                stats["RecentLogins"] = recentLogins.Rows[0]["Recent"];
            }
            
            ViewBag.Stats = stats;
            return View();
        }

        public ActionResult Users()
        {
            DataTable dt = _db.ExecuteSQL("SELECT * FROM SectorumUser ORDER BY LastLoginDate DESC");
            return View(dt);
        }

        public ActionResult Subscriptions(string filter = "ALL")
        {
            string entitlementFilter = "";
            string normalizedFilter = (filter ?? "ALL").Trim().ToUpperInvariant();
            switch (normalizedFilter)
            {
                case "HOSTING":
                    entitlementFilter = " AND ue.EntitlementKey = 'private_galaxy_basic'";
                    break;
                case "SWARM":
                    entitlementFilter = " AND ue.EntitlementKey = 'command_interface'";
                    break;
                case "BUNDLE":
                    // Bundle subscriptions share a StripeSubscriptionID across both entitlement keys
                    entitlementFilter = " AND ue.StripeSubscriptionID IN (SELECT StripeSubscriptionID FROM UserEntitlement WHERE StripeSubscriptionID IS NOT NULL GROUP BY StripeSubscriptionID HAVING COUNT(DISTINCT EntitlementKey) > 1)";
                    break;
                default:
                    entitlementFilter = "";
                    break;
            }

            DataTable dt = _db.ExecuteSQL($@"
                SELECT 
                    su.UserID,
                    su.LoginID,
                    su.Email,
                    ue.UserEntitlementID,
                    ue.EntitlementKey,
                    ue.Source,
                    ue.Status,
                    ue.ProviderStatus,
                    ue.StripeCustomerID,
                    ue.StripeSubscriptionID,
                    ue.StripeCheckoutSessionID,
                    ue.CurrentPeriodEnd,
                    ue.CreatedDate,
                    ue.UpdatedDate
                FROM SectorumUser su
                LEFT JOIN UserEntitlement ue
                    ON ue.UserID = su.UserID
                    AND ue.Source <> 'stripe_checkout_pending'
                WHERE 1=1 {entitlementFilter}
                ORDER BY su.LoginID, ue.EntitlementKey");

            ViewBag.CurrentFilter = normalizedFilter;
            return View(dt);
        }

        public ActionResult Players()
        {
            DataTable dt = _db.ExecuteSQL("SELECT * FROM Player ORDER BY PlayerName");
            return View(dt);
        }

        public ActionResult Ships()
        {
            DataTable dt = _db.ExecuteSQL("SELECT * FROM Ship ORDER BY ShipName");
            return View(dt);
        }

        public ActionResult Planets()
        {
             DataTable dt = _db.ExecuteSQL("SELECT * FROM Planet ORDER BY PlanetName");
             return View(dt);
        }

        public ActionResult Sectors()
        {
             DataTable dt = _db.ExecuteSQL("SELECT * FROM Sector ORDER BY SectorNumber");
             return View(dt);
        }

        public ActionResult RoadmapVotes()
        {
             DataTable dt = _db.ExecuteSQL("SELECT * FROM Roadmap ORDER BY Votes DESC");
             return View(dt);
        }

        public ActionResult Logos()
        {
            DataTable dt = _db.ExecuteSQL(@"
                SELECT l.LogoID, l.UserID, su.LoginID, l.GalaxyID, g.GalaxyName, l.PlayerID, pl.PlayerName,
                    l.FileKey, l.Width, l.Height, l.FileSize, l.ModerationStatus, l.SubmissionDate,
                    (SELECT COUNT(*) FROM dbo.UserCorporationLogo r WHERE (
                        (l.PlayerID IS NOT NULL AND r.GalaxyID = l.GalaxyID AND r.PlayerID = l.PlayerID)
                        OR (l.PlayerID IS NULL AND r.GalaxyID IS NULL AND r.PlayerID IS NULL AND r.UserID = l.UserID))
                        AND r.ModerationStatus = 'Rejected') AS PriorRejections,
                    (SELECT TOP 1 FileKey FROM dbo.UserCorporationLogo a WHERE
                        ((l.PlayerID IS NOT NULL AND a.GalaxyID = l.GalaxyID AND a.PlayerID = l.PlayerID)
                        OR (l.PlayerID IS NULL AND a.GalaxyID IS NULL AND a.PlayerID IS NULL AND a.UserID = l.UserID))
                        AND a.ModerationStatus = 'Approved' AND a.FileStatus = 'Stored') AS CurrentApprovedFileKey,
                    CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.UserEntitlement ue 
                        WHERE ue.UserID = su.UserID AND ue.EntitlementKey IN ('private_galaxy_basic', 'sectorum_bundle')
                        AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                             OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                    ) OR EXISTS (
                        SELECT 1 FROM dbo.GalaxyCosmeticEntitlement gce
                        WHERE gce.UserID = su.UserID AND gce.GalaxyID = l.GalaxyID
                          AND gce.CosmeticKey = 'custom_corporation_logo' AND gce.Status = 'active'
                    ) THEN 1 ELSE 0 END AS HasActiveSubscription
                FROM dbo.UserCorporationLogo l
                JOIN dbo.SectorumUser su ON l.UserID = su.UserID
                LEFT JOIN dbo.Galaxy g ON l.GalaxyID = g.GalaxyID
                LEFT JOIN dbo.Player pl ON l.PlayerID = pl.PlayerID
                WHERE l.FileStatus = 'Stored' AND l.ModerationStatus = 'Pending'
                ORDER BY l.SubmissionDate ASC");
            return View(dt);
        }

        [HttpPost]
        public ActionResult ApproveLogo(long logoId)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                SectorumApp.Instance.galaxyManager.corpOps.ModerateCustomLogo(logoId, adminUserId, true, "Approved via Admin panel");
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult RejectLogo(long logoId, string reason)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                SectorumApp.Instance.galaxyManager.corpOps.ModerateCustomLogo(logoId, adminUserId, false, reason ?? "Rejected via Admin panel");
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult DisableLogo(long logoId)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                DatabaseHelper db = new DatabaseHelper();

                // Mark as Disabled and PendingDeletion, then clean up files
                db.ExecuteSQL(@"
                    BEGIN TRAN;
                    INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT LogoID, UserID, GalaxyID, PlayerID, @AdminUserID, 'Disable', ModerationStatus, 'Disabled', FileStatus, 'PendingDeletion', 'Disabled by admin'
                    FROM dbo.UserCorporationLogo WHERE LogoID = @LogoID;

                    UPDATE dbo.UserCorporationLogo 
                    SET ModerationStatus = 'Disabled', FileStatus = 'PendingDeletion', ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID
                    WHERE LogoID = @LogoID;

                    UPDATE c
                    SET CustomLogoID = NULL, CustomLogoUserID = NULL, CustomLogoAppliedDate = NULL
                    FROM dbo.Corporation c
                    WHERE c.CustomLogoID = @LogoID;
                    COMMIT TRAN;",
                    new Dictionary<string, object> { { "@LogoID", logoId }, { "@AdminUserID", adminUserId } });

                LogoController.InvalidateLogoCacheForUser(0);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult ImmediateDeleteLogo(long logoId)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                DatabaseHelper db = new DatabaseHelper();

                DataTable dt = db.ExecuteSQL(@"
                    BEGIN TRAN;
                    INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT LogoID, UserID, GalaxyID, PlayerID, @AdminUserID, 'ImmediateDelete', ModerationStatus, 'Disabled', FileStatus, 'Deleting', 'Immediately deleted by admin'
                    FROM dbo.UserCorporationLogo WHERE LogoID = @LogoID;

                    UPDATE dbo.UserCorporationLogo 
                    SET ModerationStatus = 'Disabled', FileStatus = 'Deleting', ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID
                    OUTPUT inserted.FileKey
                    WHERE LogoID = @LogoID;

                    UPDATE c
                    SET CustomLogoID = NULL, CustomLogoUserID = NULL, CustomLogoAppliedDate = NULL
                    FROM dbo.Corporation c
                    WHERE c.CustomLogoID = @LogoID;
                    COMMIT TRAN;",
                    new Dictionary<string, object> { { "@LogoID", logoId }, { "@AdminUserID", adminUserId } });

                if (dt.Rows.Count > 0)
                {
                    string fileKey = dt.Rows[0]["FileKey"] != DBNull.Value ? (string)dt.Rows[0]["FileKey"] : null;
                    if (!string.IsNullOrEmpty(fileKey))
                    {
                        string uploadDir = System.IO.Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "CorporationLogos");
                        string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");

                        // Reference-count check before deleting physical file
                        DataTable refDt = db.ExecuteSQL("SELECT COUNT(*) AS Cnt FROM dbo.UserCorporationLogo WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND LogoID <> @LogoID",
                            new Dictionary<string, object> { { "@FileKey", fileKey }, { "@LogoID", logoId } });
                        int refCount = (refDt.Rows.Count > 0 && refDt.Rows[0]["Cnt"] != DBNull.Value) ? Convert.ToInt32(refDt.Rows[0]["Cnt"]) : 0;

                        if (refCount == 0 && System.IO.File.Exists(path))
                        {
                            System.IO.File.Delete(path);
                        }

                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserCorporationLogo
                            SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                            WHERE LogoID = @LogoID", new Dictionary<string, object> { { "@LogoID", logoId } });
                    }
                }

                LogoController.InvalidateLogoCacheForUser(0);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public ActionResult PlayerPictures(string status = "Pending")
        {
            string statusFilter = "l.ModerationStatus = 'Pending'";
            if (string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase))
                statusFilter = "l.ModerationStatus = 'Approved'";
            else if (string.Equals(status, "Hidden", StringComparison.OrdinalIgnoreCase))
                statusFilter = "l.ModerationStatus = 'Hidden'";
            else if (string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                statusFilter = "1 = 1";

            ViewBag.ActiveFilter = status ?? "Pending";

            DataTable dt = _db.ExecuteSQL($@"
                SELECT l.PictureID, l.UserID, su.LoginID,
                    l.FileKey, l.Width, l.Height, l.FileSize, l.ModerationStatus, l.FileStatus,
                    l.IsAbusiveBlocked, l.SubmissionDate, l.ReviewDate, l.ModerationNote,
                    (SELECT COUNT(*) FROM dbo.UserPlayerPicture r
                     WHERE r.UserID = l.UserID AND r.ModerationStatus = 'Rejected') AS PriorRejections,
                    (SELECT TOP 1 a.FileKey FROM dbo.UserPlayerPicture a
                     WHERE a.UserID = l.UserID AND a.ModerationStatus = 'Approved' AND a.FileStatus = 'Stored') AS CurrentApprovedFileKey,
                    CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.UserEntitlement ue
                        WHERE ue.UserID = su.UserID AND ue.EntitlementKey IN ('private_galaxy_basic', 'sectorum_bundle')
                        AND ((ue.Status IN ('active', 'trialing') AND (ue.CurrentPeriodEnd IS NULL OR ue.CurrentPeriodEnd > GETDATE()))
                             OR (ue.Status = 'canceled' AND ue.CurrentPeriodEnd IS NOT NULL AND ue.CurrentPeriodEnd > GETDATE()))
                    ) OR EXISTS (
                        SELECT 1 FROM dbo.UserCosmeticEntitlement uce
                        WHERE uce.UserID = su.UserID
                          AND uce.CosmeticKey = 'custom_player_picture' AND uce.Status = 'active'
                    ) THEN 1 ELSE 0 END AS HasActiveEntitlement
                FROM dbo.UserPlayerPicture l
                JOIN dbo.SectorumUser su ON l.UserID = su.UserID
                WHERE l.FileStatus = 'Stored' AND {statusFilter}
                ORDER BY l.SubmissionDate ASC");
            return View(dt);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ApprovePlayerPicture(long pictureId)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                PictureController.ModeratePlayerPicture(pictureId, adminUserId, true, "Approved via Admin panel");
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RejectPlayerPicture(long pictureId, string reason)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                PictureController.ModeratePlayerPicture(pictureId, adminUserId, false, reason ?? "Rejected via Admin panel");
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult HidePlayerPicture(long pictureId, string reason)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                DatabaseHelper db = new DatabaseHelper();

                DataTable dt = db.ExecuteSQL(@"
                    SELECT PictureID, UserID, ModerationStatus, FileStatus FROM dbo.UserPlayerPicture WHERE PictureID = @PictureID",
                    new Dictionary<string, object> { { "@PictureID", pictureId } });

                if (dt.Rows.Count == 0) return Json(new { success = false, message = "Picture not found." });

                long userId = (long)dt.Rows[0]["UserID"];
                string oldStatus = (string)dt.Rows[0]["ModerationStatus"];
                string fileStatus = (string)dt.Rows[0]["FileStatus"];
                if (oldStatus != "Approved" || fileStatus != "Stored")
                {
                    return Json(new { success = false, message = "Only a stored approved picture can be hidden." });
                }

                db.ExecuteNonQuery(@"
                    BEGIN TRAN;
                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    VALUES (@PictureID, @UserID, @AdminUserID, 'Hide', @OldStatus, 'Hidden', 'Stored', 'Stored', @Reason);

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Hidden', ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID, ModerationNote = @Reason
                    WHERE PictureID = @PictureID;

                    UPDATE dbo.UserPlayerPictureProfile
                    SET CurrentRevision = CurrentRevision + 1, UpdatedDate = GETDATE()
                    WHERE UserID = @UserID;
                    COMMIT TRAN;",
                    new Dictionary<string, object>
                    {
                        { "@PictureID", pictureId },
                        { "@UserID", userId },
                        { "@AdminUserID", adminUserId },
                        { "@OldStatus", oldStatus },
                        { "@Reason", reason ?? "Hidden by admin" }
                    });

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RestorePlayerPicture(long pictureId)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                DatabaseHelper db = new DatabaseHelper();

                DataTable dt = db.ExecuteSQL(@"
                    SELECT PictureID, UserID, ModerationStatus, FileStatus FROM dbo.UserPlayerPicture WHERE PictureID = @PictureID",
                    new Dictionary<string, object> { { "@PictureID", pictureId } });

                if (dt.Rows.Count == 0) return Json(new { success = false, message = "Picture not found." });

                long userId = (long)dt.Rows[0]["UserID"];
                string oldStatus = (string)dt.Rows[0]["ModerationStatus"];
                string fileStatus = (string)dt.Rows[0]["FileStatus"];

                if (oldStatus != "Hidden" || fileStatus != "Stored")
                {
                    return Json(new { success = false, message = "Only stored hidden pictures can be restored." });
                }

                db.ExecuteNonQuery(@"
                    BEGIN TRAN;

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT PictureID, UserID, @AdminUserID, 'AutoSupersede', ModerationStatus, 'Superseded', FileStatus, 'PendingDeletion', 'Superseded by restored picture'
                    FROM dbo.UserPlayerPicture
                    WHERE UserID = @UserID AND ModerationStatus = 'Approved' AND PictureID <> @PictureID;

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Superseded', FileStatus = 'PendingDeletion'
                    WHERE UserID = @UserID AND ModerationStatus = 'Approved' AND PictureID <> @PictureID;

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Approved', ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID, ModerationNote = NULL
                    WHERE PictureID = @PictureID;

                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    VALUES (@PictureID, @UserID, @AdminUserID, 'Restore', 'Hidden', 'Approved', 'Stored', 'Stored', 'Restored by admin');

                    UPDATE dbo.UserPlayerPictureProfile
                    SET CurrentRevision = CurrentRevision + 1, UpdatedDate = GETDATE()
                    WHERE UserID = @UserID;
                    COMMIT TRAN;",
                    new Dictionary<string, object>
                    {
                        { "@PictureID", pictureId },
                        { "@UserID", userId },
                        { "@AdminUserId", adminUserId }
                    });

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeletePictureFile(long pictureId)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                DatabaseHelper db = new DatabaseHelper();

                DataTable dt = db.ExecuteSQL(@"
                    SELECT PictureID, UserID, FileKey, ModerationStatus, FileStatus FROM dbo.UserPlayerPicture WHERE PictureID = @PictureID",
                    new Dictionary<string, object> { { "@PictureID", pictureId } });

                if (dt.Rows.Count == 0) return Json(new { success = false, message = "Picture not found." });

                long userId = (long)dt.Rows[0]["UserID"];
                string fileKey = dt.Rows[0]["FileKey"] != DBNull.Value ? (string)dt.Rows[0]["FileKey"] : null;
                string oldStatus = (string)dt.Rows[0]["ModerationStatus"];

                db.ExecuteNonQuery(@"
                    BEGIN TRAN;
                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    VALUES (@PictureID, @UserID, @AdminUserID, 'DeleteFile', @OldStatus, 'Canceled', 'Stored', 'PendingDeletion', 'File deleted by admin');

                    UPDATE dbo.UserPlayerPicture
                    SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion', ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID
                    WHERE PictureID = @PictureID;

                    UPDATE dbo.UserPlayerPictureProfile
                    SET CurrentRevision = CurrentRevision + 1, UpdatedDate = GETDATE()
                    WHERE UserID = @UserID;
                    COMMIT TRAN;",
                    new Dictionary<string, object>
                    {
                        { "@PictureID", pictureId },
                        { "@UserID", userId },
                        { "@AdminUserID", adminUserId },
                        { "@OldStatus", oldStatus }
                    });

                DeletePlayerPictureFile(db, pictureId, fileKey);

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult BlockPictureHash(long pictureId, string reason)
        {
            try
            {
                long adminUserId = ((SectorumUser)Session["AdminUser"]).userID;
                DatabaseHelper db = new DatabaseHelper();

                DataTable dt = db.ExecuteSQL(@"
                    SELECT PictureID, UserID, FileKey, ContentHash, ModerationStatus, FileStatus FROM dbo.UserPlayerPicture WHERE PictureID = @PictureID",
                    new Dictionary<string, object> { { "@PictureID", pictureId } });

                if (dt.Rows.Count == 0) return Json(new { success = false, message = "Picture not found." });

                long userId = (long)dt.Rows[0]["UserID"];
                string fileKey = dt.Rows[0]["FileKey"] != DBNull.Value ? (string)dt.Rows[0]["FileKey"] : null;
                string oldStatus = (string)dt.Rows[0]["ModerationStatus"];

                db.ExecuteNonQuery(@"
                    BEGIN TRAN;
                    INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    VALUES (@PictureID, @UserID, @AdminUserID, 'BlockHash', @OldStatus, 'Canceled', 'Stored', 'PendingDeletion', @Reason);

                    UPDATE dbo.UserPlayerPicture
                    SET IsAbusiveBlocked = 1, ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion', ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID, ModerationNote = @Reason
                    WHERE PictureID = @PictureID;

                    UPDATE dbo.UserPlayerPictureProfile
                    SET CurrentRevision = CurrentRevision + 1, UpdatedDate = GETDATE()
                    WHERE UserID = @UserID;
                    COMMIT TRAN;",
                    new Dictionary<string, object>
                    {
                        { "@PictureID", pictureId },
                        { "@UserID", userId },
                        { "@AdminUserID", adminUserId },
                        { "@OldStatus", oldStatus },
                        { "@Reason", reason ?? "Abusive content blocked by admin" }
                    });

                DeletePlayerPictureFile(db, pictureId, fileKey);

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private void DeletePlayerPictureFile(DatabaseHelper db, long pictureId, string fileKey)
        {
            try
            {
                if (!string.IsNullOrEmpty(fileKey))
                {
                    string uploadDir = System.IO.Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "PlayerPictures");
                    string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");
                    int refCount = Convert.ToInt32(db.ExecuteScalar(@"
                        SELECT COUNT(*) FROM dbo.UserPlayerPicture
                        WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND PictureID <> @PictureID",
                        new Dictionary<string, object> { { "@FileKey", fileKey }, { "@PictureID", pictureId } }));

                    if (refCount == 0 && System.IO.File.Exists(path))
                    {
                        System.IO.File.Delete(path);
                    }
                }

                db.ExecuteNonQuery(@"
                    UPDATE dbo.UserPlayerPicture
                    SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL,
                        Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                    WHERE PictureID = @PictureID",
                    new Dictionary<string, object> { { "@PictureID", pictureId } });
            }
            catch
            {
                db.ExecuteNonQuery("UPDATE dbo.UserPlayerPicture SET FileStatus = 'DeleteFailed' WHERE PictureID = @PictureID",
                    new Dictionary<string, object> { { "@PictureID", pictureId } });
                throw;
            }
        }

        public ActionResult Fighters()
        {
            DataTable dt = _db.ExecuteSQL(@"
                SELECT si.SectorItemID, si.GalaxyID, g.GalaxyName, si.SectorNumber, 
                       si.OwningPlayerName, si.ItemCount, si.DeployDate
                FROM SectorItem si
                LEFT JOIN Galaxy g ON si.GalaxyID = g.GalaxyID
                WHERE si.ItemKey = 'fighters'
                ORDER BY si.GalaxyID, si.SectorNumber");
            return View(dt);
        }

        public ActionResult Mines()
        {
            DataTable dt = _db.ExecuteSQL(@"
                SELECT si.SectorItemID, si.GalaxyID, g.GalaxyName, si.SectorNumber, 
                       si.ItemKey, si.OwningPlayerName, si.ItemCount, si.DeployDate
                FROM SectorItem si
                LEFT JOIN Galaxy g ON si.GalaxyID = g.GalaxyID
                WHERE si.ItemKey LIKE '%Mine%'
                ORDER BY si.GalaxyID, si.SectorNumber");
            return View(dt);
        }

        public ActionResult Ports()
        {
            DataTable dt = _db.ExecuteSQL(@"
                SELECT p.PortID, p.GalaxyID, g.GalaxyName, p.SectorNumber, p.PortName, 
                       p.PortType, p.PortClassification, p.CreditsOnPort, p.FuelOnPort, 
                       p.OrganicsOnPort, p.EquipmentOnPort
                FROM Port p
                LEFT JOIN Galaxy g ON p.GalaxyID = g.GalaxyID
                ORDER BY p.GalaxyID, p.SectorNumber");
            return View(dt);
        }

        // Allowlist of editable tables with their key column and allowed editable columns
        private static readonly Dictionary<string, (string KeyColumn, HashSet<string> EditableColumns)> EditableTables = 
            new Dictionary<string, (string, HashSet<string>)>(StringComparer.OrdinalIgnoreCase)
        {
            { "SectorumUser", ("UserID", new HashSet<string>(StringComparer.OrdinalIgnoreCase) 
                { "LoginID", "IsSuperAdmin", "Active", "Email", "EmailVerified", "EmailVerificationToken" }) },
            { "Player", ("PlayerID", new HashSet<string>(StringComparer.OrdinalIgnoreCase) 
                { "WantedByMafia", "LifetimeLoansTaken", "LoanDaysOutstanding", "OutstandingLoanBalance", 
                  "Commissioned", "Dead", "Active", "CurrentLevel", "Experience", "Alignment", 
                  "KillCount", "DeathCount", "TurnsLeft", "CurrentSectorNumber", "BankCredits" }) },
            { "Ship", ("ShipID", new HashSet<string>(StringComparer.OrdinalIgnoreCase) 
                { "OwningPlayerID", "ShipName", "TotalHolds", "Fighters", "Shields", "Credits" }) },
            { "Planet", ("PlanetID", new HashSet<string>(StringComparer.OrdinalIgnoreCase) 
                { "SectorNumber", "PlanetName", "OwningPlayerID", "OwningCorporationID", "Treasury" }) },
            { "Sector", ("SectorID", new HashSet<string>(StringComparer.OrdinalIgnoreCase) 
                { "SectorName", "NavHaz" }) },
            { "SectorItem", ("SectorItemID", new HashSet<string>(StringComparer.OrdinalIgnoreCase) 
                { "ItemCount" }) }
        };

        [HttpPost]
        public ActionResult UpdateCell(string tableName, string columnName, string value, string keyValue)
        {
            try
            {
                // Validate table is in allowlist
                if (!EditableTables.TryGetValue(tableName, out var tableConfig))
                {
                    return Json(new { success = false, error = "Table not allowed" });
                }

                string keyColumn = tableConfig.KeyColumn;
                HashSet<string> editableColumns = tableConfig.EditableColumns;

                // Basic column name validation (alphanumeric/underscore only)
                if (!System.Text.RegularExpressions.Regex.IsMatch(columnName, @"^[a-zA-Z_][a-zA-Z0-9_]*$"))
                {
                    return Json(new { success = false, error = "Invalid column name" });
                }

                // Prevent editing the key column itself
                if (columnName.Equals(keyColumn, StringComparison.OrdinalIgnoreCase))
                {
                    return Json(new { success = false, error = "Cannot edit key column" });
                }

                // Check if column is in the editable allowlist (or if "*" means all non-key columns are allowed)
                if (!editableColumns.Contains("*") && !editableColumns.Contains(columnName))
                {
                    return Json(new { success = false, error = "Column not editable" });
                }

                // Build parameterized update
                string sql = $"UPDATE [{tableName}] SET [{columnName}] = @value WHERE [{keyColumn}] = @key";
                var parameters = new Dictionary<string, object>
                {
                    { "@value", value },
                    { "@key", keyValue }
                };

                int rowsAffected = _db.ExecuteNonQuery(sql, parameters);

                return Json(new { success = true, rowsAffected = rowsAffected });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        public ActionResult Error()
        {
            return View();
        }

        public ActionResult NotFound()
        {
            Response.StatusCode = 404;
            return View();
        }

        [AllowAnonymous]
        public ActionResult VerifyEmail(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                ViewBag.Success = false;
                ViewBag.Message = "Invalid verification link.";
                return View();
            }

            SectorumUser user = SectorumApp.Instance.securityManager.GetUserByVerificationToken(token);

            if (user == null)
            {
                ViewBag.Success = false;
                ViewBag.Message = "Invalid or expired verification link.";
                return View();
            }

            if (user.emailVerified)
            {
                ViewBag.Success = true;
                ViewBag.Message = "Your email has already been verified. You can now log in.";
                return View();
            }

            // Verify the user
            user.emailVerified = true;
            user.emailVerificationToken = ""; // Clear the token
            user.active = true; // Activate the account now that email is verified
            SectorumUser.SaveUser(user);

            ViewBag.Success = true;
            ViewBag.Message = "Your email has been verified! You can now log in to the game.";
            return View();
        }

        [AllowAnonymous]
        public ActionResult ResetPassword(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                ViewBag.Error = "Invalid reset link.";
                return View();
            }

            SectorumUser user = Services.PasswordResetService.GetUserForResetToken(token, "PasswordReset");
            if (user == null)
            {
                ViewBag.Error = "Invalid or expired reset link.";
                return View();
            }

            return View(new ResetPasswordViewModel { Token = token, LoginID = user.loginID });
        }

        [HttpPost]
        [AllowAnonymous]
        public ActionResult ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string result = SectorumApp.Instance.securityManager.ResetPasswordWithToken(model.Token, model.Password);

            if (result == "1")
            {
                ViewBag.Success = true;
                ViewBag.Message = "Password reset successfully! You can now log in to the game.";
                return View("ResetPasswordSuccess");
            }
            else
            {
                ViewBag.Error = "An error occurred while resetting the password.";
                return View(model);
            }
        }

        public ActionResult BanPlayer()
        {
            return View();
        }

        [HttpGet]
        public ActionResult GetGalaxies()
        {
            try
            {
                DataTable dt = _db.ExecuteSQL("SELECT GalaxyID, GalaxyName FROM Galaxy WHERE Active = 1 ORDER BY GalaxyName");
                var galaxies = new List<object>();
                foreach (DataRow row in dt.Rows)
                {
                    galaxies.Add(new { 
                        galaxyID = row["GalaxyID"], 
                        galaxyName = row["GalaxyName"] 
                    });
                }
                return Json(galaxies, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public ActionResult GetUserInfo(long userId)
        {
            try
            {
                // Get user info
                DataTable userDt = _db.ExecuteSQL($"SELECT UserID, LoginID, Active, Email FROM SectorumUser WHERE UserID = {userId}");
                if (userDt.Rows.Count == 0)
                {
                    return Json(new { error = "User not found" }, JsonRequestBehavior.AllowGet);
                }

                var userRow = userDt.Rows[0];
                var user = new {
                    userID = userRow["UserID"],
                    loginID = userRow["LoginID"],
                    active = userRow["Active"],
                    email = userRow["Email"]
                };

                // Get player records for this user
                DataTable playerDt = _db.ExecuteSQL($@"
                    SELECT p.PlayerID, p.PlayerName, p.GalaxyID, g.GalaxyName, p.Dead, p.Active
                    FROM Player p
                    JOIN Galaxy g ON p.GalaxyID = g.GalaxyID
                    WHERE p.UserID = {userId}
                    ORDER BY g.GalaxyName, p.PlayerName");

                var players = new List<object>();
                foreach (DataRow row in playerDt.Rows)
                {
                    players.Add(new {
                        playerID = row["PlayerID"],
                        playerName = row["PlayerName"],
                        galaxyID = row["GalaxyID"],
                        galaxyName = row["GalaxyName"],
                        dead = row["Dead"],
                        active = row["Active"]
                    });
                }

                return Json(new { user = user, players = players }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public ActionResult ExecuteBan(long userId, string targetType, string action, long? galaxyId = null)
        {
            try
            {
                // action should be "ban" or "unban"
                bool isBan = action?.ToLower() == "ban";
                int activeVal = isBan ? 0 : 1;
                int deadVal = isBan ? 1 : 0; // Only relevant for players
                
                string actionVerb = isBan ? "banned" : "unbanned";
                string activeStatus = isBan ? "inactive" : "active";

                if (targetType == "account")
                {
                    // Account level (SectorumUser)
                    int rowsAffected = _db.ExecuteNonQuery(
                        $"UPDATE SectorumUser SET Active = {activeVal} WHERE UserID = @userId",
                        new Dictionary<string, object> { { "@userId", userId } }
                    );

                    // For account level ban/unban, we also update all players
                    // If banning: Mark all dead and inactive
                    // If unbanning: Mark all active (but NOT dead - we don't resurrect dead players automatically? 
                    //    Actually, let's say unbanning an account re-activates players but maybe leaves them dead if they were legitimately dead?
                    //    Safest: If banning, set Dead=1, Active=0.
                    //    If unbanning, set Active=1. We shouldn't necessarily set Dead=0 because they might have been dead from gameplay.
                    
                    string playerSql = "";
                    if (isBan)
                    {
                        playerSql = "UPDATE Player SET Dead = 1, Active = 0 WHERE UserID = @userId";
                    }
                    else
                    {
                        // Resurrecting account: Make players active. 
                        // Should we resurrect them from death? Maybe not. Just enable access.
                        playerSql = "UPDATE Player SET Active = 1 WHERE UserID = @userId";
                    }

                    _db.ExecuteNonQuery(playerSql, new Dictionary<string, object> { { "@userId", userId } });

                    return Json(new { success = true, message = $"Account {actionVerb}. User and player records updated." });
                }
                else if (targetType == "galaxy" && galaxyId.HasValue)
                {
                    // Galaxy specific
                    string sql = "";
                    if (isBan)
                    {
                        sql = "UPDATE Player SET Dead = 1, Active = 0 WHERE UserID = @userId AND GalaxyID = @galaxyId";
                    }
                    else
                    {
                        // Unban from galaxy: Set Active = 1. Again, maybe keep Dead=1 if they were dead?
                        // For a "Unban", usually we implies full restoration. Let's ask or assume full restoration for now?
                        // The user probably wants to fix "oops I banned them". So let's revive them too.
                        // Actually, let's trigger Dead=0 too for unban to be safe/useful for accidental bans.
                        sql = "UPDATE Player SET Dead = 0, Active = 1 WHERE UserID = @userId AND GalaxyID = @galaxyId";
                    }

                    int rowsAffected = _db.ExecuteNonQuery(sql, new Dictionary<string, object> { 
                            { "@userId", userId },
                            { "@galaxyId", galaxyId.Value }
                        }
                    );

                    if (rowsAffected == 0)
                    {
                        return Json(new { success = false, error = "No player found for this user in the specified galaxy." });
                    }

                    return Json(new { success = true, message = $"Player {actionVerb} in galaxy." });
                }
                else
                {
                    return Json(new { success = false, error = "Invalid target type or missing galaxy ID." });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult ForceSyncEntitlements(long userId)
        {
            try
            {
                SectorumApp.Instance.paymentService.SyncUserEntitlements(userId);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult GiftSubscription(long userId, string entitlementKey = "private_galaxy_basic", int days = 30)
        {
            try
            {
                // Validate entitlement key against known keys
                var validKeys = Services.PlanRegistry.GetAllEntitlementKeys();
                if (!validKeys.Contains(entitlementKey))
                {
                    return Json(new { success = false, message = "Invalid entitlement key." });
                }

                DatabaseHelper db = new DatabaseHelper();
                db.ExecuteStoredProcedure("SaveUserEntitlement", new Dictionary<string, dynamic>
                {
                    { "@UserID", userId },
                    { "@EntitlementKey", entitlementKey },
                    { "@Source", "manual" },
                    { "@StripeCustomerID", DBNull.Value },
                    { "@StripeSubscriptionID", DBNull.Value },
                    { "@StripeCheckoutSessionID", "gifted_by_admin" },
                    { "@CurrentPeriodEnd", DateTime.Now.AddDays(days) },
                    { "@Status", "active" },
                    { "@ProviderStatus", "active" }
                });
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult SaveSubscriptionSettings(long userId, long? entitlementId, string planTier, string status, string currentPeriodEnd)
        {
            try
            {
                string normalizedPlanTier = string.IsNullOrWhiteSpace(planTier) ? "free" : planTier.Trim().ToLowerInvariant();
                string normalizedStatus = string.IsNullOrWhiteSpace(status) ? "inactive" : status.Trim().ToLowerInvariant();
                DateTime parsedEndDate;
                object endDateValue = DBNull.Value;

                if (!string.IsNullOrWhiteSpace(currentPeriodEnd))
                {
                    if (!DateTime.TryParse(currentPeriodEnd, out parsedEndDate))
                    {
                        return Json(new { success = false, message = "Invalid subscription end date." });
                    }

                    endDateValue = parsedEndDate.Date;
                }

                HashSet<string> allowedPlanTiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "free",
                    "private_galaxy_basic",
                    "command_interface"
                };
                HashSet<string> allowedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "active",
                    "trialing",
                    "past_due",
                    "canceled",
                    "inactive"
                };

                if (!allowedPlanTiers.Contains(normalizedPlanTier))
                {
                    return Json(new { success = false, message = "Invalid plan tier." });
                }

                if (!allowedStatuses.Contains(normalizedStatus))
                {
                    return Json(new { success = false, message = "Invalid status." });
                }

                DatabaseHelper db = new DatabaseHelper();

                if (entitlementId.HasValue && entitlementId.Value > 0)
                {
                    db.ExecuteNonQuery(@"
                        UPDATE UserEntitlement
                        SET EntitlementKey = @EntitlementKey,
                            Status = @Status,
                            ProviderStatus = @ProviderStatus,
                            CurrentPeriodEnd = @CurrentPeriodEnd,
                            UpdatedDate = GETDATE()
                        WHERE UserEntitlementID = @UserEntitlementID",
                        new Dictionary<string, object>
                        {
                            { "@EntitlementKey", normalizedPlanTier == "free" ? "private_galaxy_basic" : normalizedPlanTier },
                            { "@Status", normalizedPlanTier == "free" ? "inactive" : normalizedStatus },
                            { "@ProviderStatus", normalizedPlanTier == "free" ? "inactive" : normalizedStatus },
                            { "@CurrentPeriodEnd", endDateValue },
                            { "@UserEntitlementID", entitlementId.Value }
                        });
                }
                else if (normalizedPlanTier != "free")
                {
                    db.ExecuteStoredProcedure("SaveUserEntitlement", new Dictionary<string, dynamic>
                    {
                        { "@UserID", userId },
                        { "@EntitlementKey", normalizedPlanTier },
                        { "@Source", "manual" },
                        { "@StripeCustomerID", DBNull.Value },
                        { "@StripeSubscriptionID", DBNull.Value },
                        { "@StripeCheckoutSessionID", DBNull.Value },
                        { "@CurrentPeriodEnd", endDateValue },
                        { "@Status", normalizedStatus },
                        { "@ProviderStatus", normalizedStatus }
                    });
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public ActionResult UpdateBillingLock(long userId, bool isLocked)
        {
            try
            {
                SectorumApp.Instance.paymentService.UpdateGalaxyBillingLock(userId, isLocked);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private string MaskSecret(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= 8)
            {
                return string.IsNullOrEmpty(value) ? "" : "••••••••";
            }
            return "••••••••" + value.Substring(value.Length - 8);
        }

        public ActionResult NamedStars()
        {
            DataTable dt = _db.ExecuteSQL(@"
                SELECT ns.NamedStarID, ns.GalaxyID, g.GalaxyName, ns.UserID,
                       ns.PlayerNameAtNaming, ns.DisplayName, ns.StarIdentifier,
                       ns.BillingStatus, ns.ModerationStatus, ns.ModerationNote,
                       ns.PurchaseID, ns.Active, ns.CreatedDate, ds.Col, ds.Row, ds.SpectralClass
                FROM dbo.GalaxyNamedStar ns
                LEFT JOIN dbo.Galaxy g ON g.GalaxyID = ns.GalaxyID
                LEFT JOIN dbo.GalaxyDecorativeStar ds ON ds.DecorativeStarID = ns.DecorativeStarID
                ORDER BY ns.CreatedDate DESC");

            var rows = new List<NamedStarAdminRow>();
            foreach (DataRow row in dt.Rows)
            {
                rows.Add(new NamedStarAdminRow
                {
                    NamedStarID = Convert.ToInt64(row["NamedStarID"]),
                    GalaxyID = Convert.ToInt64(row["GalaxyID"]),
                    GalaxyName = Convert.ToString(row["GalaxyName"]),
                    UserID = Convert.ToInt64(row["UserID"]),
                    PlayerNameAtNaming = Convert.ToString(row["PlayerNameAtNaming"]),
                    DisplayName = Convert.ToString(row["DisplayName"]),
                    StarIdentifier = Convert.ToString(row["StarIdentifier"]),
                    BillingStatus = Convert.ToString(row["BillingStatus"]),
                    ModerationStatus = Convert.ToString(row["ModerationStatus"]),
                    ModerationNote = row["ModerationNote"] == DBNull.Value ? "" : Convert.ToString(row["ModerationNote"]),
                    PurchaseID = Convert.ToInt64(row["PurchaseID"]),
                    Active = Convert.ToBoolean(row["Active"]),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"]),
                    Col = row["Col"] == DBNull.Value ? 0 : Convert.ToInt32(row["Col"]),
                    Row = row["Row"] == DBNull.Value ? 0 : Convert.ToInt32(row["Row"]),
                    SpectralClass = row["SpectralClass"] == DBNull.Value ? "" : Convert.ToString(row["SpectralClass"])
                });
            }
            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ModerateNamedStar(long namedStarID, string action, string newDisplayName, string reason, bool returnNamingCredit = false)
        {
            try
            {
                reason = (reason ?? "").Trim();
                if (reason.Length > 500)
                {
                    return Json(new { success = false, message = "Reason cannot exceed 500 characters." });
                }

                if (action == "EditName" && !InputValidator.ValidateStarName((newDisplayName ?? "").Trim(), out string validationError))
                {
                    return Json(new { success = false, message = validationError });
                }

                var adminUser = Session["AdminUser"] as SectorumUser;
                if (adminUser == null || adminUser.userID <= 0)
                {
                    return Json(new { success = false, message = "Admin session expired." });
                }

                DataTable result = _db.ExecuteStoredProcedure("ModerateNamedStar", new Dictionary<string, dynamic>
                {
                    { "@NamedStarID", namedStarID },
                    { "@AdminUserID", adminUser.userID },
                    { "@Action", action ?? "" },
                    { "@NewDisplayName", string.IsNullOrWhiteSpace(newDisplayName) ? (object)DBNull.Value : newDisplayName.Trim() },
                    { "@Reason", string.IsNullOrWhiteSpace(reason) ? (object)DBNull.Value : reason.Trim() },
                    { "@ReturnNamingCredit", returnNamingCredit }
                });

                string resultCode = result.Rows.Count > 0 && result.Columns.Contains("ResultCode")
                    ? Convert.ToString(result.Rows[0]["ResultCode"])
                    : "FAILURE";
                if (resultCode != "SUCCESS")
                {
                    return Json(new { success = false, message = resultCode });
                }
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public ActionResult Billing()
        {
            var props = SectorumApp.Instance.galaxyManager.serverOps.GetServerProperties();

            var model = new BillingViewModel
            {
                StripeSecretKey = MaskSecret(props.ContainsKey("Stripe_SecretKey") ? props["Stripe_SecretKey"] : ""),
                StripeWebhookSecret = MaskSecret(props.ContainsKey("Stripe_WebhookSecret") ? props["Stripe_WebhookSecret"] : ""),
                PriceId = props.ContainsKey("Stripe_PriceId_PrivateGalaxyBasic") ? props["Stripe_PriceId_PrivateGalaxyBasic"] : "",
                SwarmPriceId = props.ContainsKey("Stripe_PriceId_SwarmAccess") ? props["Stripe_PriceId_SwarmAccess"] : "",
                BundlePriceId = props.ContainsKey("Stripe_PriceId_SectorumBundle") ? props["Stripe_PriceId_SectorumBundle"] : "",
                CustomLogoPriceId = props.ContainsKey("Stripe_PriceId_CustomCorporationLogo") ? props["Stripe_PriceId_CustomCorporationLogo"] : "",
                CustomPlayerPicturePriceId = props.ContainsKey("Stripe_PriceId_CustomPlayerPicture") ? props["Stripe_PriceId_CustomPlayerPicture"] : "",
                StarNaming1PriceId = props.ContainsKey("Stripe_PriceId_StarNaming1") ? props["Stripe_PriceId_StarNaming1"] : "",
                StarNaming5PriceId = props.ContainsKey("Stripe_PriceId_StarNaming5") ? props["Stripe_PriceId_StarNaming5"] : "",
                ThemeAmberTerminalPriceId = props.ContainsKey("Stripe_PriceId_Theme_AmberTerminal") ? props["Stripe_PriceId_Theme_AmberTerminal"] : "",
                ThemeGreenPhosphorPriceId = props.ContainsKey("Stripe_PriceId_Theme_GreenPhosphor") ? props["Stripe_PriceId_Theme_GreenPhosphor"] : "",
                ThemeFederationBluePriceId = props.ContainsKey("Stripe_PriceId_Theme_FederationBlue") ? props["Stripe_PriceId_Theme_FederationBlue"] : "",
                ThemeNebulaPurplePriceId = props.ContainsKey("Stripe_PriceId_Theme_NebulaPurple") ? props["Stripe_PriceId_Theme_NebulaPurple"] : "",
                ThemeCrimsonPiratePriceId = props.ContainsKey("Stripe_PriceId_Theme_CrimsonPirate") ? props["Stripe_PriceId_Theme_CrimsonPirate"] : "",
                ThemeRetroBbsPriceId = props.ContainsKey("Stripe_PriceId_Theme_RetroBbs") ? props["Stripe_PriceId_Theme_RetroBbs"] : "",
                CheckoutSuccessUrl = props.ContainsKey("Stripe_CheckoutSuccessUrl") ? props["Stripe_CheckoutSuccessUrl"] : "",
                CheckoutCancelUrl = props.ContainsKey("Stripe_CheckoutCancelUrl") ? props["Stripe_CheckoutCancelUrl"] : "",
                BillingPortalReturnUrl = props.ContainsKey("Stripe_BillingPortalReturnUrl") ? props["Stripe_BillingPortalReturnUrl"] : ""
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SaveBillingSettings(BillingViewModel model)
        {
            try
            {
                var serverOps = SectorumApp.Instance.galaxyManager.serverOps;

                // Only update secret keys if the user entered a new value (not the masked placeholder)
                if (!string.IsNullOrEmpty(model.StripeSecretKey) && !model.StripeSecretKey.StartsWith("••"))
                {
                    serverOps.SetServerProperty("Stripe_SecretKey", model.StripeSecretKey);
                }
                if (!string.IsNullOrEmpty(model.StripeWebhookSecret) && !model.StripeWebhookSecret.StartsWith("••"))
                {
                    serverOps.SetServerProperty("Stripe_WebhookSecret", model.StripeWebhookSecret);
                }

                serverOps.SetServerProperty("Stripe_PriceId_PrivateGalaxyBasic", model.PriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_SwarmAccess", model.SwarmPriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_SectorumBundle", model.BundlePriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_CustomCorporationLogo", model.CustomLogoPriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_CustomPlayerPicture", model.CustomPlayerPicturePriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_StarNaming1", model.StarNaming1PriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_StarNaming5", model.StarNaming5PriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_Theme_AmberTerminal", model.ThemeAmberTerminalPriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_Theme_GreenPhosphor", model.ThemeGreenPhosphorPriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_Theme_FederationBlue", model.ThemeFederationBluePriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_Theme_NebulaPurple", model.ThemeNebulaPurplePriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_Theme_CrimsonPirate", model.ThemeCrimsonPiratePriceId ?? "");
                serverOps.SetServerProperty("Stripe_PriceId_Theme_RetroBbs", model.ThemeRetroBbsPriceId ?? "");
                serverOps.SetServerProperty("Stripe_CheckoutSuccessUrl", model.CheckoutSuccessUrl ?? "");
                serverOps.SetServerProperty("Stripe_CheckoutCancelUrl", model.CheckoutCancelUrl ?? "");
                serverOps.SetServerProperty("Stripe_BillingPortalReturnUrl", model.BillingPortalReturnUrl ?? "");

                SectorumApp.Instance.paymentService.InitializeStripe();
                SectorumApp.Instance.paymentService.ClearBillingPriceCache();

                return Json(new { success = true, message = "Billing settings saved successfully." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
    }

    public class BillingViewModel
    {
        public string StripeSecretKey { get; set; }
        public string StripeWebhookSecret { get; set; }
        public string PriceId { get; set; }
        public string SwarmPriceId { get; set; }
        public string BundlePriceId { get; set; }
        public string CustomLogoPriceId { get; set; }
        public string CustomPlayerPicturePriceId { get; set; }
        public string StarNaming1PriceId { get; set; }
        public string StarNaming5PriceId { get; set; }
        public string ThemeAmberTerminalPriceId { get; set; }
        public string ThemeGreenPhosphorPriceId { get; set; }
        public string ThemeFederationBluePriceId { get; set; }
        public string ThemeNebulaPurplePriceId { get; set; }
        public string ThemeCrimsonPiratePriceId { get; set; }
        public string ThemeRetroBbsPriceId { get; set; }
        public string CheckoutSuccessUrl { get; set; }
        public string CheckoutCancelUrl { get; set; }
        public string BillingPortalReturnUrl { get; set; }
    }

    public class NamedStarAdminRow
    {
        public long NamedStarID { get; set; }
        public long GalaxyID { get; set; }
        public string GalaxyName { get; set; }
        public long UserID { get; set; }
        public string PlayerNameAtNaming { get; set; }
        public string DisplayName { get; set; }
        public string StarIdentifier { get; set; }
        public string BillingStatus { get; set; }
        public string ModerationStatus { get; set; }
        public string ModerationNote { get; set; }
        public long PurchaseID { get; set; }
        public bool Active { get; set; }
        public DateTime CreatedDate { get; set; }
        public int Col { get; set; }
        public int Row { get; set; }
        public string SpectralClass { get; set; }
    }

    public class ResetPasswordViewModel
    {
        public string Token { get; set; }
        public string LoginID { get; set; }
        
        [System.ComponentModel.DataAnnotations.Required]
        [System.ComponentModel.DataAnnotations.StringLength(100, ErrorMessage = "Password cannot exceed 100 characters")]
        public string Password { get; set; }

        [System.ComponentModel.DataAnnotations.Compare("Password", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; }
    }
}
