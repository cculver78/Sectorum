using System;
using System.Net;
using System.Net.Mail;

namespace Sectorum.Services
{
    /// <summary>
    /// Email service for sending verification and notification emails
    /// </summary>
    public class EmailService
    {
        private static string SmtpServer => SectorumApp.Instance.GetProperty("SmtpServer", "");
        private static int SmtpPort => int.Parse(SectorumApp.Instance.GetProperty("SmtpPort", "587"));
        private static string SmtpUsername => SectorumApp.Instance.GetProperty("SmtpUsername", "");
        private static string SmtpPassword => SectorumApp.Instance.GetProperty("SmtpPassword", "");
        private static string FromEmail => SectorumApp.Instance.GetProperty("SmtpFromEmail", "noreply@sectorum.net");
        private static string FromName => SectorumApp.Instance.GetProperty("SmtpFromName", "Sectorum");
        private static string BaseUrl => SectorumApp.Instance.GetProperty("BaseUrl", "https://game.sectorum.net/api");

        /// <summary>
        /// Send a verification email to the user
        /// </summary>
        public static bool SendVerificationEmail(string toEmail, string token, string loginId)
        {
            SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SendVerificationEmail called for {toEmail}");
            SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SmtpServer={SmtpServer}, SmtpPort={SmtpPort}, SmtpUsername={SmtpUsername}");
            
            if (string.IsNullOrEmpty(SmtpServer) || string.IsNullOrEmpty(SmtpUsername))
            {
                // SMTP not configured - log and skip
                SectorumApp.Instance.logToDisk("EMAIL SERVICE: SMTP not configured. Skipping verification email.");
                return false;
            }

            try
            {
                string verificationUrl = $"{BaseUrl}/Admin/VerifyEmail?token={token}";

                string subject = "Verify Your Sectorum Account";
                string body = $@"
<html>
<body style='font-family: Arial, sans-serif; background-color: #1a1a2e; color: #ffffff; padding: 20px;'>
    <div style='max-width: 600px; margin: 0 auto; background: linear-gradient(135deg, #16213e, #0f3460); border-radius: 10px; padding: 30px;'>
        <h1 style='color: #e94560; text-align: center;'>Welcome to Sectorum!</h1>
        <p>Hello {loginId},</p>
        <p>Thank you for creating an account. Please verify your email address by clicking the button below:</p>
        <div style='text-align: center; margin: 30px 0;'>
            <a href='{verificationUrl}' style='background: linear-gradient(135deg, #e94560, #0f3460); color: white; padding: 15px 30px; text-decoration: none; border-radius: 25px; font-size: 16px;'>Verify Email</a>
        </div>
        <p style='color: #a0a0a0; font-size: 12px;'>If the button doesn't work, copy and paste this link into your browser:</p>
        <p style='color: #a0a0a0; font-size: 12px; word-break: break-all;'>{verificationUrl}</p>
        <hr style='border-color: #333;' />
        <p style='color: #666; font-size: 11px; text-align: center;'>This email was sent by Sectorum. If you didn't create an account, please ignore this email.</p>
    </div>
</body>
</html>";

                using (var client = new SmtpClient(SmtpServer, SmtpPort))
                {
                    client.EnableSsl = true;
                    client.Credentials = new NetworkCredential(SmtpUsername, SmtpPassword);

                    var message = new MailMessage();
                    message.From = new MailAddress(FromEmail, FromName);
                    message.To.Add(toEmail);
                    message.Subject = subject;
                    message.Body = body;
                    message.IsBodyHtml = true;

                    client.Send(message);
                }

                SectorumApp.Instance.logToDisk($"EMAIL SERVICE: Verification email sent to {toEmail}");
                return true;
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE ERROR: {ex.Message}");
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE STACK: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    SectorumApp.Instance.logToDisk($"EMAIL SERVICE INNER: {ex.InnerException.Message}");
                }
                return false;
            }
        }

        /// <summary>
        /// Send a password reset email to the user
        /// </summary>
        public static bool SendPasswordResetEmail(string toEmail, string token, string loginId)
        {
            SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SendPasswordResetEmail called for {toEmail}");
            
            if (string.IsNullOrEmpty(SmtpServer) || string.IsNullOrEmpty(SmtpUsername))
            {
                SectorumApp.Instance.logToDisk("EMAIL SERVICE: SMTP not configured. Skipping password reset email.");
                return false;
            }

            try
            {
                string resetUrl = $"{BaseUrl}/Admin/ResetPassword?token={token}";

                string subject = "Reset Your Sectorum Password";
                string body = $@"
<html>
<body style='font-family: Arial, sans-serif; background-color: #1a1a2e; color: #ffffff; padding: 20px;'>
    <div style='max-width: 600px; margin: 0 auto; background: linear-gradient(135deg, #16213e, #0f3460); border-radius: 10px; padding: 30px;'>
        <h1 style='color: #e94560; text-align: center;'>Password Reset Request</h1>
        <p>Hello {loginId},</p>
        <p>We received a request to reset your password for Sectorum.</p>
        <p>Click the button below to reset your password:</p>
        <div style='text-align: center; margin: 30px 0;'>
            <a href='{resetUrl}' style='background: linear-gradient(135deg, #e94560, #0f3460); color: white; padding: 15px 30px; text-decoration: none; border-radius: 25px; font-size: 16px;'>Reset Password</a>
        </div>
        <p style='color: #a0a0a0; font-size: 12px;'>If the button doesn't work, copy and paste this link into your browser:</p>
        <p style='color: #a0a0a0; font-size: 12px; word-break: break-all;'>{resetUrl}</p>
        <hr style='border-color: #333;' />
        <p style='color: #666; font-size: 11px; text-align: center;'>If you didn't request a password reset, you can safely ignore this email.</p>
    </div>
</body>
</html>";

                using (var client = new SmtpClient(SmtpServer, SmtpPort))
                {
                    client.EnableSsl = true;
                    client.Credentials = new NetworkCredential(SmtpUsername, SmtpPassword);

                    var message = new MailMessage();
                    message.From = new MailAddress(FromEmail, FromName);
                    message.To.Add(toEmail);
                    message.Subject = subject;
                    message.Body = body;
                    message.IsBodyHtml = true;

                    client.Send(message);
                }

                SectorumApp.Instance.logToDisk($"EMAIL SERVICE: Password reset email sent to {toEmail}");
                return true;
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE ERROR: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Check if email service is configured
        /// </summary>
        public static bool IsConfigured()
        {
            return !string.IsNullOrEmpty(SmtpServer) && !string.IsNullOrEmpty(SmtpUsername);
        }

        /// <summary>
        /// Notify the administrator that a player picture is waiting for moderation.
        /// </summary>
        public static bool SendPlayerPictureModerationEmail(long userID, string loginID, string originalFileName)
        {
            return SendModerationQueueEmail(
                "player picture",
                userID,
                loginID,
                originalFileName,
                "Admin/PlayerPictures?status=Pending",
                null);
        }

        /// <summary>
        /// Notify the administrator that a corporation logo is waiting for moderation.
        /// </summary>
        public static bool SendCorporationLogoModerationEmail(long userID, string loginID, string originalFileName, long? galaxyID, long? playerID)
        {
            string scope = galaxyID.HasValue && playerID.HasValue
                ? $"Galaxy ID: {galaxyID.Value}; Player ID: {playerID.Value}"
                : "Account-wide logo";

            return SendModerationQueueEmail(
                "corporation logo",
                userID,
                loginID,
                originalFileName,
                "Admin/Logos",
                scope);
        }

        private static bool SendModerationQueueEmail(string itemName, long userID, string loginID, string originalFileName, string reviewPath, string scope)
        {
            SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SendModerationQueueEmail called for {itemName}, user {userID}");

            if (!IsConfigured())
            {
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SMTP not configured. Skipping {itemName} moderation email.");
                return false;
            }

            try
            {
                string adminEmail = SectorumApp.Instance.GetProperty("AdminEmail", FromEmail);
                string reviewUrl = $"{BaseUrl.TrimEnd('/')}/{reviewPath.TrimStart('/')}";
                string safeItemName = WebUtility.HtmlEncode(itemName);
                string safeLoginID = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(loginID) ? "Unknown" : loginID);
                string safeFileName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(originalFileName) ? "unknown" : originalFileName);
                string safeScope = string.IsNullOrWhiteSpace(scope) ? "" : $"<p><strong>Scope:</strong> {WebUtility.HtmlEncode(scope)}</p>";
                string safeReviewUrl = WebUtility.HtmlEncode(reviewUrl);
                string subject = $"Sectorum {itemName} awaiting moderation (User {userID})";
                string body = $@"
<html>
<body style='font-family: Arial, sans-serif; background-color: #f0f0f0; color: #333; padding: 20px;'>
    <div style='max-width: 600px; margin: 0 auto; background: #ffffff; border-radius: 10px; padding: 30px;'>
        <h2 style='color: #0f3460; border-bottom: 2px solid #e94560; padding-bottom: 10px;'>{safeItemName} Awaiting Moderation</h2>
        <p><strong>Account:</strong> {safeLoginID} (User ID: {userID})</p>
        <p><strong>Filename:</strong> {safeFileName}</p>
        {safeScope}
        <p><strong>Submitted:</strong> {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>
        <p><a href='{safeReviewUrl}'>Open the pending {safeItemName} queue</a></p>
        <hr style='border-color: #eee;' />
        <p style='color: #666; font-size: 11px;'>Sent from Sectorum Game Server</p>
    </div>
</body>
</html>";

                using (var client = new SmtpClient(SmtpServer, SmtpPort))
                using (var message = new MailMessage())
                {
                    client.EnableSsl = true;
                    client.Credentials = new NetworkCredential(SmtpUsername, SmtpPassword);

                    message.From = new MailAddress(FromEmail, FromName);
                    message.To.Add(adminEmail);
                    message.Subject = subject;
                    message.Body = body;
                    message.IsBodyHtml = true;

                    client.Send(message);
                }

                SectorumApp.Instance.logToDisk($"EMAIL SERVICE: {itemName} moderation email sent to {adminEmail}");
                return true;
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE ERROR: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Send a feedback email to the admin
        /// </summary>
        public static bool SendFeedbackEmail(string feedback, string username, string playerEmail, bool emailVerified, long galaxyId, string galaxyName, string playerName, int sectorNumber, long shipId, string shipName, string gameSnapshot = null)
        {
            SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SendFeedbackEmail called for user {username} in galaxy {galaxyId}");
            
            if (string.IsNullOrEmpty(SmtpServer) || string.IsNullOrEmpty(SmtpUsername))
            {
                SectorumApp.Instance.logToDisk("EMAIL SERVICE: SMTP not configured. Skipping feedback email.");
                return false;
            }

            try
            {
                string adminEmail = SectorumApp.Instance.GetProperty("AdminEmail", FromEmail);
                string subject = $"Sectorum Feedback from {username}";
                string body = BuildFeedbackEmailBody(feedback, username, playerEmail, emailVerified, galaxyId, galaxyName, playerName, sectorNumber, shipId, shipName, DateTime.Now, gameSnapshot);

                using (var client = new SmtpClient(SmtpServer, SmtpPort))
                {
                    client.EnableSsl = true;
                    client.Credentials = new NetworkCredential(SmtpUsername, SmtpPassword);

                    var message = new MailMessage();
                    message.From = new MailAddress(FromEmail, FromName);
                    message.To.Add(adminEmail);
                    message.Subject = subject;
                    message.Body = body;
                    message.IsBodyHtml = true;
                    AddVerifiedFeedbackReplyTo(message, playerEmail, emailVerified);

                    client.Send(message);
                }

                SectorumApp.Instance.logToDisk($"EMAIL SERVICE: Feedback email sent to {adminEmail}");
                return true;
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE ERROR: {ex.Message}");
                return false;
            }
        }

        internal static string BuildFeedbackEmailBody(string feedback, string username, string playerEmail, bool emailVerified, long galaxyId, string galaxyName, string playerName, int sectorNumber, long shipId, string shipName, DateTime sentAt, string gameSnapshot = null)
        {
            string emailDisplay = "<span style='color: #666;'>Not provided</span>";
            if (!string.IsNullOrWhiteSpace(playerEmail))
            {
                string encodedEmail = WebUtility.HtmlEncode(playerEmail);
                emailDisplay = emailVerified
                    ? $"<a href='mailto:{encodedEmail}'>{encodedEmail}</a> <span style='color: #2e7d32;'>(Verified)</span>"
                    : $"{encodedEmail} <span style='color: #b26a00;'>(Unverified)</span>";
            }

            string encodedSnapshot = string.IsNullOrWhiteSpace(gameSnapshot)
                ? ""
                : $"<p><strong>Game Snapshot:</strong><br>{WebUtility.HtmlEncode(gameSnapshot).Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "<br>")}</p>";
            string encodedFeedback = WebUtility.HtmlEncode(feedback ?? "")
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Replace("\n", "<br>");

            return $@"
<html>
<body style='font-family: Arial, sans-serif; background-color: #f0f0f0; color: #333; padding: 20px;'>
    <div style='max-width: 600px; margin: 0 auto; background-color: #ffffff; border-radius: 10px; padding: 30px; box-shadow: 0 0 10px rgba(0,0,0,0.1);'>
        <h2 style='color: #0f3460; border-bottom: 2px solid #e94560; padding-bottom: 10px;'>New Feedback Received</h2>
        <p><strong>User:</strong> {WebUtility.HtmlEncode(username ?? "")}</p>
        <p><strong>Email:</strong> {emailDisplay}</p>
        <p><strong>Player Name:</strong> {WebUtility.HtmlEncode(playerName ?? "")}</p>
        <p><strong>Galaxy Name:</strong> {WebUtility.HtmlEncode(galaxyName ?? "")} (ID: {galaxyId})</p>
        <p><strong>Sector:</strong> {sectorNumber}</p>
        <p><strong>Ship:</strong> {WebUtility.HtmlEncode(shipName ?? "")} (ID: {shipId})</p>
        <p><strong>Time:</strong> {sentAt}</p>
        {encodedSnapshot}
        <div style='background-color: #f9f9f9; border-left: 4px solid #e94560; padding: 15px; margin: 20px 0;'>
            {encodedFeedback}
        </div>
        <hr style='border-color: #eee;' />
        <p style='color: #666; font-size: 11px;'>Sent from Sectorum Game Server</p>
    </div>
</body>
</html>";
        }

        internal static void AddVerifiedFeedbackReplyTo(MailMessage message, string playerEmail, bool emailVerified)
        {
            if (message == null || !emailVerified || string.IsNullOrWhiteSpace(playerEmail))
            {
                return;
            }

            message.ReplyToList.Add(new MailAddress(playerEmail));
        }

        /// <summary>
        /// Send a contact form email to the admin
        /// </summary>
        public static bool SendContactFormEmail(string name, string email, string message)
        {
            SectorumApp.Instance.logToDisk($"EMAIL SERVICE: SendContactFormEmail called from {name} ({email})");
            
            if (string.IsNullOrEmpty(SmtpServer) || string.IsNullOrEmpty(SmtpUsername))
            {
                SectorumApp.Instance.logToDisk("EMAIL SERVICE: SMTP not configured. Skipping contact form email.");
                return false;
            }

            try
            {
                string adminEmail = SectorumApp.Instance.GetProperty("AdminEmail", FromEmail);
                string subject = "Sectorum Contact Form";
                string body = $@"
<html>
<body style='font-family: Arial, sans-serif; background-color: #1a1a2e; color: #ffffff; padding: 20px;'>
    <div style='max-width: 600px; margin: 0 auto; background: linear-gradient(135deg, #16213e, #0f3460); border-radius: 10px; padding: 30px;'>
        <h1 style='color: #00d2ff; text-align: center; margin-bottom: 30px;'>New Contact Form Message</h1>
        <div style='background: rgba(255,255,255,0.05); border-radius: 8px; padding: 20px; margin-bottom: 20px;'>
            <p style='margin: 0 0 10px 0;'><strong style='color: #00d2ff;'>From:</strong> {System.Net.WebUtility.HtmlEncode(name)}</p>
            <p style='margin: 0;'><strong style='color: #00d2ff;'>Email:</strong> <a href='mailto:{System.Net.WebUtility.HtmlEncode(email)}' style='color: #9d50bb;'>{System.Net.WebUtility.HtmlEncode(email)}</a></p>
        </div>
        <div style='background: rgba(255,255,255,0.05); border-radius: 8px; padding: 20px;'>
            <p style='color: #00d2ff; margin: 0 0 10px 0;'><strong>Message:</strong></p>
            <p style='margin: 0; line-height: 1.6;'>{System.Net.WebUtility.HtmlEncode(message).Replace("\n", "<br>")}</p>
        </div>
        <hr style='border-color: #333; margin: 30px 0;' />
        <p style='color: #666; font-size: 11px; text-align: center;'>Sent from Sectorum Contact Form at {DateTime.Now}</p>
    </div>
</body>
</html>";

                using (var client = new SmtpClient(SmtpServer, SmtpPort))
                {
                    client.EnableSsl = true;
                    client.Credentials = new NetworkCredential(SmtpUsername, SmtpPassword);

                    var mailMessage = new MailMessage();
                    mailMessage.From = new MailAddress(FromEmail, FromName);
                    mailMessage.To.Add(adminEmail);
                    mailMessage.ReplyToList.Add(new MailAddress(email, name));
                    mailMessage.Subject = subject;
                    mailMessage.Body = body;
                    mailMessage.IsBodyHtml = true;

                    client.Send(mailMessage);
                }

                SectorumApp.Instance.logToDisk($"EMAIL SERVICE: Contact form email sent to {adminEmail}");
                return true;
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"EMAIL SERVICE ERROR: {ex.Message}");
                return false;
            }
        }
    }
}
