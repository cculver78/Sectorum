using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Web;
using System.Web.UI;
using Sectorum.Database;
using Sectorum.Models;
using System.Data;
using Microsoft.Ajax.Utilities;
using System.Web.UI.WebControls;
using Sectorum;
using Sectorum.Util;

namespace Sectorum.Services
{
    public class SecurityManager : SectorumService
    {
        public SecurityManager() : base()
        {
        }

        public SectorumUser GetUser(String loginID, String password, String guid)
        {
            SectorumUser user = null;

            DataTable dt = db.ExecuteStoredProcedure("GetUser", new Dictionary<String, dynamic>() {
                { "@LoginID", loginID },
                { "@SessionGUID", guid },
            });

            if (dt == null || dt.Rows.Count == 0)
            {
                return null;
            }

            user = SectorumUser.LoadUser(dt.Rows[0]);

            // Check if account is banned (active = false)
            if (!user.active)
            {
                return null;
            }

            if (password != null && password != "")
            {
                if (!VerifyAndUpgradePassword(user, password))
                {
                    return null;
                }

            }
            

            return user;
        }

        /// <summary>
        /// Gets a user by login ID without checking active status.
        /// Used for login to distinguish between "user not found" vs "user banned".
        /// </summary>
        public SectorumUser GetUserIncludingBanned(String loginID)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetUser", new Dictionary<String, dynamic>() {
                { "@LoginID", loginID },
                { "@SessionGUID", "" },
            });

            if (dt == null || dt.Rows.Count == 0)
            {
                return null;
            }

            return SectorumUser.LoadUser(dt.Rows[0]);
        }

        public SectorumUser GetUserByID(long userID)
        {
            SectorumUser user = null;

            DataTable dt = db.ExecuteStoredProcedure("GetUser", new Dictionary<String, dynamic>() {
                { "@LoginID", "" },
                { "@SessionGUID", "" },
                { "@UserID", userID }
            });

            if (dt == null || dt.Rows.Count == 0)
            {
                return null;
            }

            user = SectorumUser.LoadUser(dt.Rows[0]);           

            return user;
        }

        public SectorumUser GetUserByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            DataTable dt = db.ExecuteSQL("SELECT * FROM SectorumUser WHERE Email = @Email", new Dictionary<String, object>() {
                { "@Email", email }
            });

            if (dt == null || dt.Rows.Count == 0)
            {
                return null;
            }

            return SectorumUser.LoadUser(dt.Rows[0]);
        }

        public SectorumUser GetUserByGoogleSubject(string googleSubject)
        {
            if (string.IsNullOrWhiteSpace(googleSubject))
            {
                return null;
            }

            DataTable dt = db.ExecuteSQL("SELECT * FROM SectorumUser WHERE GoogleSubject = @GoogleSubject", new Dictionary<String, object>() {
                { "@GoogleSubject", googleSubject }
            });

            if (dt == null || dt.Rows.Count == 0)
            {
                return null;
            }

            return SectorumUser.LoadUser(dt.Rows[0]);
        }

        public SectorumUser GetUserByVerificationToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            DataTable dt = db.ExecuteSQL("SELECT * FROM SectorumUser WHERE EmailVerificationToken = @Token", new Dictionary<String, object>() {
                { "@Token", token }
            });

            if (dt == null || dt.Rows.Count == 0)
            {
                return null;
            }

            return SectorumUser.LoadUser(dt.Rows[0]);
        }

        public bool ValidateGuid(String guid)
        {            
            app.GetSession(guid);


            return app.sessions.ContainsKey(guid);
        }

        public bool ValidateAdmin(String guid)
        {
            if (guid.IsNullOrWhiteSpace())
            {
                return false;
            }

            if (app.sessions.ContainsKey(guid))
            {
                var session = app.sessions[guid];

                SectorumUser user = session["user"];

                return user.isAdmin;
            }
            else
            {
                return false;
            }
        }

        public bool VerifyAndUpgradePassword(SectorumUser user, string password)
        {
            if (user == null) return false;
            
            bool isModern = PasswordHasher.IsModernHash(user.password);
            
            if (PasswordHasher.Verify(password, user.password))
            {
                if (!isModern)
                {
                    user.password = PasswordHasher.Hash(password);
                    SectorumUser.SaveUser(user);
                }
                return true;
            }

            string legacySeed;
            try
            {
                legacySeed = FunEncryption.DoFunDecrypt(user.seed);
            }
            catch
            {
                return false;
            }

            if (!PasswordHasher.VerifyLegacySha1(password, legacySeed, user.password)) return false;

            user.password = PasswordHasher.Hash(password);
            SectorumUser.SaveUser(user);
            return true;
        }

        public void SetPassword(SectorumUser user, string password)
        {
            user.password = PasswordHasher.Hash(password);
        }

        private bool VerifyAndUpgradeSecurityAnswer(SectorumUser user, string answer)
        {
            if (user == null || String.IsNullOrWhiteSpace(answer)) return false;
            string normalizedAnswer = answer.Trim().ToLowerInvariant();
            
            bool isModern = PasswordHasher.IsModernHash(user.securityAnswer);
            
            if (PasswordHasher.Verify(normalizedAnswer, user.securityAnswer))
            {
                if (!isModern)
                {
                    user.securityAnswer = PasswordHasher.Hash(normalizedAnswer);
                    SectorumUser.SaveUser(user);
                }
                return true;
            }

            try
            {
                string legacySeed = FunEncryption.DoFunDecrypt(user.seed);
                if (!PasswordHasher.VerifyLegacySha1(normalizedAnswer, legacySeed, user.securityAnswer)) return false;
            }
            catch
            {
                return false;
            }

            user.securityAnswer = PasswordHasher.Hash(normalizedAnswer);
            try
            {
                user.securityQuestion = FunEncryption.DoFunDecrypt(user.securityQuestion);
            }
            catch
            {
                // Some legacy records already contain a plain-text question.
            }
            SectorumUser.SaveUser(user);
            return true;
        }

        public String ResetPassword(String loginID, String securityAnswer, String newPassword, SectorumUser user)
        {
            if (!InputValidator.ValidatePassword(newPassword, out _))
            {
                return ProtocolCodes.FAILURE;
            }

            if (String.Equals(loginID, user.loginID, StringComparison.OrdinalIgnoreCase))
            {
                if (VerifyAndUpgradeSecurityAnswer(user, securityAnswer))
                {
                    SetPassword(user, newPassword);
                    InvalidateSessionsForUser(user);
                    SectorumUser.SaveUser(user);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ResetForgottenPassword(String loginID, String securityAnswer, String newPassword)
        {
            if (!InputValidator.ValidatePassword(newPassword, out _))
            {
                return ProtocolCodes.FAILURE;
            }

            SectorumUser user = GetUser(loginID, null, null);

            if (user != null)
            {
                if (String.Equals(loginID, user.loginID, StringComparison.OrdinalIgnoreCase))
                {
                    if (VerifyAndUpgradeSecurityAnswer(user, securityAnswer))
                    {
                        SetPassword(user, newPassword);
                        InvalidateSessionsForUser(user);
                        SectorumUser.SaveUser(user);

                        return ProtocolCodes.SUCCESS;
                    }
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetSeedForLoginID(String loginID)
        {
            // Password and recovery protocols no longer derive secrets from a
            // client-visible seed. Keep the command inert for old callers rather
            // than disclosing legacy account material.
            return "";
        }

        public String GetSeedAndSecurityQuestionForLoginID(String loginID)
        {
            SectorumUser user = GetUser(loginID, null, null);

            if (user != null)
            {
                string hasEmail = (!string.IsNullOrEmpty(user.email) && user.emailVerified) ? "1" : "0";
                string question = user.securityQuestion;
                if (!PasswordHasher.IsModernHash(user.securityAnswer))
                {
                    try { question = FunEncryption.DoFunDecrypt(user.securityQuestion); }
                    catch { return ""; }
                }
                return question + Constants.TW_SEPARATOR + hasEmail;
            }
            else
            {
                return "";
            }
        }

        public String RequestPasswordResetEmail(String loginID)
        {
            if (ThrottlingService.IsIpThrottled("resetemail", 3, TimeSpan.FromHours(1)))
                return ProtocolCodes.FAILURE;

            SectorumUser user = GetUser(loginID, null, null);

            if (user != null && !String.IsNullOrEmpty(user.email) && user.emailVerified)
            {
                string token = PasswordResetService.GenerateResetToken(user, "PasswordReset");
                if (token != null && !EmailService.SendPasswordResetEmail(user.email, token, user.loginID))
                {
                    app.logToDisk("PASSWORD RESET: The reset email could not be sent.");
                }
            }

            // Do not disclose whether a login ID has a verified email address.
            return ProtocolCodes.SUCCESS;
        }

        public String ResetPasswordWithToken(String token, String newPassword)
        {
            if (string.IsNullOrWhiteSpace(token) ||
                !InputValidator.ValidatePassword(newPassword, out _))
            {
                return ProtocolCodes.FAILURE;
            }

            string passwordHash = PasswordHasher.Hash(newPassword);
            SectorumUser user = PasswordResetService.ConsumeResetTokenAndSetPassword(token, "PasswordReset", passwordHash);
            if (user == null) return ProtocolCodes.FAILURE;

            InvalidateSessionsForUser(user);
            return ProtocolCodes.SUCCESS;
        }

        private void InvalidateSessionsForUser(SectorumUser user)
        {
            if (user == null)
            {
                return;
            }

            List<string> sessionsToRemove = new List<string>();
            lock (app.sessions)
            {
                foreach (KeyValuePair<string, Dictionary<string, dynamic>> entry in app.sessions)
                {
                    if (entry.Value.ContainsKey("user")
                        && entry.Value["user"] is SectorumUser sessionUser
                        && sessionUser.userID == user.userID)
                    {
                        sessionsToRemove.Add(entry.Key);
                    }
                }

                foreach (string sessionId in sessionsToRemove)
                {
                    app.sessions.Remove(sessionId);
                }
            }

            user.sessionGUID = "";
        }

        public String ChangeLoginID(String oldLoginID, String securityAnswer, String newLoginID, SectorumUser user)
        {
            if (String.Equals(oldLoginID, user.loginID, StringComparison.OrdinalIgnoreCase))
            {
                if (VerifyAndUpgradeSecurityAnswer(user, securityAnswer))
                {
                    user.loginID = newLoginID;

                    SectorumUser.SaveUser(user);

                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String ValidateSecurityQuestionResponseForLoginID(String loginID, String securityQuestionResponse)
        {
            if (ThrottlingService.IsIpThrottled("securityquestion", 5, TimeSpan.FromMinutes(15)))
                return ProtocolCodes.FAILURE;
            SectorumUser user = GetUser(loginID, null, null);

            if (user != null)
            {
                if (VerifyAndUpgradeSecurityAnswer(user, securityQuestionResponse))
                {
                    return ProtocolCodes.SUCCESS;
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }
            }
            else
            {
                return ProtocolCodes.FAILURE;
            }
        }
    }
}
