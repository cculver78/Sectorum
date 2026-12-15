using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Http;


using Sectorum;
using Sectorum.Util;
using System.Text;
using System.Reflection.Emit;
using Sectorum.Models;
using System.Web.ModelBinding;
using System.Web.SessionState;
using Microsoft.Ajax.Utilities;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using System.Threading;
using static System.Collections.Specialized.BitVector32;
using System.Diagnostics;
using Antlr.Runtime.Misc;
using System.Web.UI.WebControls;
using System.Configuration;
using System.Data;
using Sectorum.Services;
using static System.Net.Mime.MediaTypeNames;
using System.Net.Sockets;
using System.Web.UI;
using Google.Apis.Auth;

namespace Sectorum.Controllers
{
    public class ServerController : ApiController
    {
        static int requestCount = 0;
        static DateTime lastHousekeepingCheck = DateTime.MinValue;

        static readonly object _googleAccountLock = new object();
        private const string SessionHeaderName = "X-Sectorum-Session";

        // Rate limiting for galaxy password attempts: key = "userID_galaxyID"
        static Dictionary<string, (int attempts, DateTime lockoutUntil)> _passwordAttempts = new Dictionary<string, (int, DateTime)>();
        static readonly object _passwordAttemptsLock = new object();
        private const int MAX_PASSWORD_ATTEMPTS = 3;
        private static readonly TimeSpan PASSWORD_LOCKOUT_DURATION = TimeSpan.FromMinutes(5);

        SectorumApp app = SectorumApp.Instance;

        private bool IsPrivilegedAdmin(SectorumUser user)
        {
            return user != null && user.isAdmin;
        }

        private bool CanUseSwarmInterface(SectorumUser user)
        {
            if (IsPrivilegedAdmin(user))
            {
                return true;
            }
            if (user == null || user.userID == 0)
            {
                return false;
            }
            return SectorumApp.Instance.paymentService.HasActiveEntitlement(user.userID, "command_interface");
        }

        private string GetRequestAppSource()
        {
            IEnumerable<String> appSourceValues;
            if (Request != null && Request.Headers != null && Request.Headers.TryGetValues("App-Source", out appSourceValues))
            {
                return appSourceValues != null ? appSourceValues.FirstOrDefault() : "";
            }
            return "";
        }

        private bool IsAuthorizedSchedulerRequest(SectorumUser user)
        {
            if (IsPrivilegedAdmin(user))
            {
                return true;
            }

            String configuredSecret = ConfigurationManager.AppSettings["SchedulerSecret"];
            if (String.IsNullOrWhiteSpace(configuredSecret))
            {
                return false;
            }

            IEnumerable<String> headerValues;
            if (!Request.Headers.TryGetValues("X-Sectorum-Scheduler-Secret", out headerValues))
            {
                return false;
            }

            String providedSecret = headerValues.FirstOrDefault();
            return !String.IsNullOrWhiteSpace(providedSecret) && providedSecret == configuredSecret;
        }

        private string GetSessionGuidFromHeader()
        {
            IEnumerable<string> values;
            if (!Request.Headers.TryGetValues(SessionHeaderName, out values))
            {
                return "";
            }

            string guid = values.FirstOrDefault();
            if (String.IsNullOrWhiteSpace(guid) || guid.Length > 50)
            {
                return "";
            }

            return guid.Trim();
        }

        [HttpGet]
        [Route("server/ServerAlive")]
        public String ServerAlive()
        {
            String qs = Request.RequestUri.Query;

            if (qs == null || !qs.Contains("override=1"))
            {
                return "";
            }

            // this call will trigger the exturn timing check
            SectorumApp appTemp = SectorumApp.Instance;

            return ProtocolCodes.SUCCESS;
        }

        [HttpPost]
        [Route("server/Login/")]
        public async Task<String> Login()
        {
            try
            {
                if (Services.ThrottlingService.IsIpThrottled("login", 10, TimeSpan.FromMinutes(15)))
                {
                    return ProtocolCodes.FAILURE;
                }

                if (!app.Initialized)
                {
                    return ProtocolCodes.FAILURE;
                }

                IEnumerable<String> appSourceValues;
                Request.Headers.TryGetValues("App-Source", out appSourceValues);
                String appSource = appSourceValues != null ? appSourceValues.FirstOrDefault() : "";

                if (!InputValidator.ValidateAppSource(appSource, out string appSourceError))
                {
                    LogError(new ArgumentException(appSourceError), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.INVALID_APP_SOURCE;
                }

                String data = await GetRawPostData();

                string[] arr = data.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries);

                if (arr.Length < 2)
                {
                    LogError(new ArgumentException("Invalid login data format"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }

                String loginID = arr[0];
                String password = arr[1];

                bool isLoginIdValid = InputValidator.ValidateLoginId(loginID, out string loginIdError);
                bool isPasswordValid = InputValidator.ValidatePassword(password, out string passwordError);

                if (!isLoginIdValid || !isPasswordValid)
                {
                    string errorMessage = loginIdError ?? passwordError;
                    LogError(new ArgumentException($"Invalid login credentials: {errorMessage}"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }
                else
                {
                    // First fetch user by login ID (including banned users)
                    SectorumUser user = app.securityManager.GetUserIncludingBanned(loginID);

                    if (user == null)
                    {
                        // User not found
                        return ProtocolCodes.FAILURE;
                    }

                    // Check if account is banned before validating password
                    if (!user.active)
                    {
                        return ProtocolCodes.ACCOUNT_BANNED;
                    }

                    // Validate password
                    if (!app.securityManager.VerifyAndUpgradePassword(user, password))
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    // Check if email is verified (skip for admin users)
                    if (!user.emailVerified && !user.isAdmin && !string.IsNullOrEmpty(user.email))
                    {
                        return ProtocolCodes.EMAIL_NOT_VERIFIED;
                    }


                    Guid g = Guid.NewGuid();
                    user.sessionGUID = g.ToString().Replace("-", ""); // Full GUID without dashes for maximum entropy

                    Dictionary<String, dynamic> session = SectorumApp.Instance.GetSession(user.sessionGUID);
                    session["guid"] = user.sessionGUID;
                    session["last.updated"] = DateTime.Now;
                    session["user"] = user;

                    user.lastLoginDate = DateTime.Now;
                    user.lastLoginIP = GetUserIP(System.Web.HttpContext.Current.Request);

                    String userLogonMessage = user.userLogonMessage;
                    user.userLogonMessage = "";

                    SectorumUser.SaveUser(user);

                    user.galaxies = app.galaxyManager.galaxyOps.GetGalaxiesForUser(user.userID);
                    user.selectedTheme = app.paymentService.GetEffectiveSelectedTheme(user.userID, isPrivilegedAdmin: IsPrivilegedAdmin(user));

                    user = (SectorumUser)user.Clone();
                    user.password = "";
                    user.securityAnswer = "";
                    user.userLogonMessage = userLogonMessage;

                    return JsonConvert.SerializeObject(user);
                }
            }
            catch (Exception ex)
            {
                LogError(ex, null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }
        }

        [HttpPost]
        [Route("server/CreateAccount/")]
        public async Task<String> CreateAccount()
        {
            try
            {
                if (!app.Initialized)
                {
                    return ProtocolCodes.FAILURE;
                }

                IEnumerable<String> appSourceValues;
                Request.Headers.TryGetValues("App-Source", out appSourceValues);
                String appSource = appSourceValues != null ? appSourceValues.FirstOrDefault() : "";

                if (!InputValidator.ValidateAppSource(appSource, out string appSourceError))
                {
                    LogError(new ArgumentException(appSourceError), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.INVALID_APP_SOURCE;
                }

                if (!SwarmAuthorizationPolicy.CanCreateAccount(appSource))
                {
                    return ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED;
                }

                String data = await GetRawPostData();

                string[] arr = data.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.None);

                if (arr.Length < 5)
                {
                    LogError(new ArgumentException("Invalid account creation data format"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }

                String loginID = arr[0];
                String password = arr[1];
                String securityQuestion = arr[2];
                String securityAnswer = arr[3];
                String email = arr.Length > 5 ? arr[5] : "";  // Email is optional for backward compatibility

                if (!InputValidator.ValidateLoginId(loginID, out string loginIdError))
                {
                    LogError(new ArgumentException($"Invalid login ID: {loginIdError}"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }

                if (!InputValidator.ValidatePassword(password, out string passwordError))
                {
                    LogError(new ArgumentException($"Invalid password: {passwordError}"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }

                if (!InputValidator.ValidateSecurityQuestion(securityQuestion, out string questionError))
                {
                    LogError(new ArgumentException($"Invalid security question: {questionError}"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }

                if (!InputValidator.ValidateSecurityAnswer(securityAnswer, out string answerError))
                {
                    LogError(new ArgumentException($"Invalid security answer: {answerError}"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }

                if (!InputValidator.ValidateEmail(email, out string emailError))
                {
                    LogError(new ArgumentException($"Invalid email: {emailError}"), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.FAILURE;
                }
                else
                {
                    SectorumUser existingUser = app.securityManager.GetUser(loginID, "", "");

                    if (existingUser != null)
                    {
                        return ProtocolCodes.LOGIN_ALREADY_EXISTS;
                    }

                    // Check if email is already in use
                    if (!string.IsNullOrWhiteSpace(email))
                    {
                        SectorumUser emailUser = app.securityManager.GetUserByEmail(email);
                        if (emailUser != null)
                        {
                            return "EMAIL ALREADY IN USE. FORGOT PASSWORD?";
                        }
                    }
                    
                    {
                        SectorumUser user = new SectorumUser();
                        user.loginID = loginID;
                        user.password = PasswordHasher.Hash(password);
                        user.securityQuestion = securityQuestion;
                        user.securityAnswer = PasswordHasher.Hash(securityAnswer.Trim().ToLowerInvariant());
                        user.seed = "";
                        user.email = email;
                        user.active = true; // Ensure new users are active (not banned)
                        
                        // If email is provided, generate verification token and mark as unverified
                        if (!string.IsNullOrWhiteSpace(email))
                        {
                            user.emailVerified = false;
                            user.emailVerificationToken = Guid.NewGuid().ToString("N"); // 32 char hex string
                        }
                        else
                        {
                            // No email provided - auto-verify for backward compatibility
                            user.emailVerified = true;
                        }

                        SectorumUser.SaveUser(user);

                        if (user.userID > 0)
                        {
                            // Send verification email if email was provided
                            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrEmpty(user.emailVerificationToken))
                            {
                                Services.EmailService.SendVerificationEmail(email, user.emailVerificationToken, user.loginID);
                            }

                            // If email verification is required, don't auto-login
                            if (!user.emailVerified)
                            {
                                // Return a special response indicating account created but needs verification
                                return ProtocolCodes.VERIFICATION_EMAIL_SENT;
                            }

                            // No email verification needed - create session and login
                            Guid g = Guid.NewGuid();
                            user.sessionGUID = g.ToString().Replace("-", ""); // Full GUID without dashes for maximum entropy

                            Dictionary<String, dynamic> session = SectorumApp.Instance.GetSession(user.sessionGUID);
                            session["guid"] = user.sessionGUID;
                            session["last.updated"] = DateTime.Now;
                            session["user"] = user;

                            user.lastLoginDate = DateTime.Now;
                            user.lastLoginIP = GetUserIP(System.Web.HttpContext.Current.Request);

                            SectorumUser.SaveUser(user);

                            user.galaxies = new List<long>();

                            user = (SectorumUser)user.Clone();
                            user.password = "";
                            user.securityAnswer = "";

                            return JsonConvert.SerializeObject(user);
                        }
                        else
                        {
                            LogError(new ArgumentException(), null, System.Web.HttpContext.Current.Request);
                            return ProtocolCodes.FAILURE;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                String data = GetRawPostData().Result;
                string[] arr = data.Split(new string[] { Constants.TW_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries);

                String loginID = arr[0];
                LogError(ex, new SectorumUser() { loginID = loginID }, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }
        }

        [HttpPost]
        [Route("server/GoogleLogin/")]
        public async Task<String> GoogleLogin()
        {
            try
            {
                if (!app.Initialized)
                {
                    return ProtocolCodes.FAILURE;
                }

                IEnumerable<String> appSourceValues;
                Request.Headers.TryGetValues("App-Source", out appSourceValues);
                String appSource = appSourceValues != null ? appSourceValues.FirstOrDefault() : "";

                if (!InputValidator.ValidateAppSource(appSource, out string appSourceError))
                {
                    LogError(new ArgumentException(appSourceError), null, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.INVALID_APP_SOURCE;
                }

                if (!GoogleIdentityService.HasConfiguredClientIds())
                {
                    return ProtocolCodes.GOOGLE_SIGN_IN_NOT_CONFIGURED;
                }

                String idToken = await GetRawPostData();
                GoogleIdentity identity = await new GoogleIdentityService().ValidateAsync(idToken);
                SectorumUser user;

                // Linking and creation are serialized in-process. The database's filtered
                // unique index remains the final guard when multiple web servers are used.
                lock (_googleAccountLock)
                {
                    user = app.securityManager.GetUserByGoogleSubject(identity.Subject);
                    SectorumUser emailUser = app.securityManager.GetUserByEmail(identity.Email);
                    if (user != null && emailUser != null && emailUser.userID != user.userID)
                    {
                        return ProtocolCodes.INVALID_GOOGLE_TOKEN;
                    }

                    if (user == null)
                    {
                        user = emailUser;
                        if (user != null &&
                            !String.IsNullOrWhiteSpace(user.googleSubject) &&
                            !String.Equals(user.googleSubject, identity.Subject, StringComparison.Ordinal))
                        {
                            return ProtocolCodes.INVALID_GOOGLE_TOKEN;
                        }
                    }

                    if (user != null && !user.active)
                    {
                        return ProtocolCodes.ACCOUNT_BANNED;
                    }

                    // SWARM may authenticate existing Google-linked accounts,
                    // but it must never provision a new Sectorum account.
                    // Reject unknown identities before constructing a candidate
                    // user, so this invariant does not depend on entitlement
                    // lookup behavior for a not-yet-persisted user.
                    if (user == null && !SwarmAuthorizationPolicy.CanCreateAccount(appSource))
                    {
                        return ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED;
                    }

                    if (user == null)
                    {
                        String loginID = CreateAvailableGoogleLoginID(identity.Email);
                        user = new SectorumUser
                        {
                            loginID = loginID,
                            password = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                            securityQuestion = "Google account recovery",
                            securityAnswer = Guid.NewGuid().ToString("N"),
                            seed = FunEncryption.DoFunEncrypt(loginID, loginID),
                            email = identity.Email,
                            emailVerified = true,
                            googleSubject = identity.Subject,
                            active = true
                        };
                    }
                    else
                    {
                        user.googleSubject = identity.Subject;
                        user.email = identity.Email;
                        user.emailVerified = true;
                        user.emailVerificationToken = "";
                    }

                    BeginUserSession(user);
                    SectorumUser.SaveUser(user);
                }

                user.galaxies = app.galaxyManager.galaxyOps.GetGalaxiesForUser(user.userID);
                user.selectedTheme = app.paymentService.GetEffectiveSelectedTheme(user.userID, isPrivilegedAdmin: IsPrivilegedAdmin(user));
                String userLogonMessage = user.userLogonMessage;
                user.userLogonMessage = "";
                SectorumUser.SaveUser(user);

                SectorumUser responseUser = (SectorumUser)user.Clone();
                responseUser.password = "";
                responseUser.securityAnswer = "";
                responseUser.googleSubject = "";
                responseUser.userLogonMessage = userLogonMessage;
                return JsonConvert.SerializeObject(responseUser);
            }
            catch (InvalidJwtException)
            {
                return ProtocolCodes.INVALID_GOOGLE_TOKEN;
            }
            catch (GoogleIdentityException)
            {
                return ProtocolCodes.INVALID_GOOGLE_TOKEN;
            }
            catch (FormatException)
            {
                return ProtocolCodes.INVALID_GOOGLE_TOKEN;
            }
            catch (InvalidOperationException ex)
            {
                LogError(ex, null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.GOOGLE_SIGN_IN_NOT_CONFIGURED;
            }
            catch (Exception ex)
            {
                app.logToDisk($"GOOGLE LOGIN ACCOUNT SETUP ERROR: {ex}");
                LogError(ex, null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.GOOGLE_ACCOUNT_SETUP_FAILED;
            }
        }

        internal String CreateAvailableGoogleLoginID(String email)
        {
            String baseLoginID = GoogleIdentityService.CreateLoginIdBase(email);
            String candidate = baseLoginID;
            int suffix = 2;

            while (app.securityManager.GetUserIncludingBanned(candidate) != null)
            {
                String suffixText = suffix.ToString();
                int baseLength = Math.Min(baseLoginID.Length, 50 - suffixText.Length);
                candidate = baseLoginID.Substring(0, baseLength) + suffixText;
                suffix++;
            }

            return candidate;
        }

        private void BeginUserSession(SectorumUser user)
        {
            user.sessionGUID = Guid.NewGuid().ToString("N");
            Dictionary<String, dynamic> session = SectorumApp.Instance.GetSession(user.sessionGUID);
            session["guid"] = user.sessionGUID;
            session["last.updated"] = DateTime.Now;
            session["user"] = user;
            user.lastLoginDate = DateTime.Now;
            user.lastLoginIP = GetUserIP(System.Web.HttpContext.Current.Request);
        }



        private string GetUserIP(System.Web.HttpRequest request)
        {
            string ip;

            ip = System.Web.HttpContext.Current.Request.ServerVariables["HTTP_X_FORWARDED_FOR"];

            if (string.IsNullOrEmpty(ip))
            {
                ip = System.Web.HttpContext.Current.Request.ServerVariables["REMOTE_ADDR"];
            }

            return ip;
        }

        [HttpPost]
        [Route("server/PostCommand/")]
        public async Task<String> PostCommand()
        {
            if (!app.Initialized)
            {
                return ProtocolCodes.FAILURE;

            }
            IEnumerable<String> appSourceValues;
            Request.Headers.TryGetValues("App-Source", out appSourceValues);
            String appSource = appSourceValues != null ? appSourceValues.FirstOrDefault() : "";

            if (!IsAuthorizedSchedulerRequest(null) && !InputValidator.ValidateAppSource(appSource, out string appSourceError))
            {
                LogError(new ArgumentException(appSourceError), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.INVALID_APP_SOURCE;
            }

            // Session identifiers must not be supplied in the body or URL.  This
            // legacy route now accepts the same two-field payload as SecureCommand
            // so clients can migrate without a second command format.
            String data = await GetRawPostData();
            if (string.IsNullOrEmpty(data))
            {
                LogError(new ArgumentException("Invalid PostCommand data format"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            string type;
            int sepIdx = data.IndexOf("___TWALT___");
            if (sepIdx >= 0)
            {
                type = data.Substring(0, sepIdx);
                data = data.Substring(sepIdx + "___TWALT___".Length);
            }
            else
            {
                type = data;
                data = "";
            }

            if (!InputValidator.ValidateCommandType(type, out string typeError))
            {
                LogError(new ArgumentException($"Invalid command type: {typeError}"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            if (!InputValidator.ValidateCommandArgs(data, out string argsError))
            {
                LogError(new ArgumentException($"Invalid command args: {argsError}"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            return ExecutePostedCommand(type, data);
        }

        [HttpPost]
        [Route("server/Command")]
        public async Task<String> SecureCommand()
        {
            if (!app.Initialized)
            {
                return ProtocolCodes.FAILURE;
            }

            IEnumerable<String> appSourceValues;
            Request.Headers.TryGetValues("App-Source", out appSourceValues);
            String appSource = appSourceValues != null ? appSourceValues.FirstOrDefault() : "";
            if (!IsAuthorizedSchedulerRequest(null) && !InputValidator.ValidateAppSource(appSource, out string appSourceError))
            {
                LogError(new ArgumentException(appSourceError), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.INVALID_APP_SOURCE;
            }

            String body = await GetRawPostData();
            if (string.IsNullOrEmpty(body))
            {
                LogError(new ArgumentException("Invalid secure command data format"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            string type;
            string args;
            int sepIdx = body.IndexOf("___TWALT___");
            if (sepIdx >= 0)
            {
                type = body.Substring(0, sepIdx);
                args = body.Substring(sepIdx + "___TWALT___".Length);
            }
            else
            {
                type = body;
                args = "";
            }

            return ExecutePostedCommand(type, args);
        }

        private String ExecutePostedCommand(String type, String args)
        {
            if (!InputValidator.ValidateCommandType(type, out string typeError)
                || !InputValidator.ValidateCommandArgs(args, out string argsError))
            {
                LogError(new ArgumentException("Invalid posted command"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            return Command(type, args, GetSessionGuidFromHeader(), 0);
        }

        [HttpGet]
        [Route("server/Command/{type}")]
        public String Command(String type)
        {
            return Command(type, "", "");
        }

        [HttpGet]
        [Route("server/Command/{type}/{args}")]
        public String Command(String type, String args)
        {
            return Command(type, args, "");
        }

        [HttpGet]
        [Route("server/Command/{type}/{args}/{guid}")]
        public String Command(String type, String args, String guid)
        {
            return Command(type, args, guid, 0);
        }

        [HttpGet]
        [Route("server/Command/{type}/{args}/{guid}/{throttle}")]
        public String Command(String type, String args, String guid, int throttle)
        {
            if (!SectorumApp.Instance.Initialized)
            {
                return ProtocolCodes.FAILURE;
            }

            if (DateTime.Now - SectorumApp.Instance.initDate < TimeSpan.FromSeconds(2))
            {
                return ProtocolCodes.FAILURE;
            }

            if (Settings.FORCE_SERVER_RESPONSE_DELAY > 0 || throttle > 0)
            {
                if (throttle > 0)
                {
                    Thread.Sleep(throttle);
                }
                else
                {
                    Thread.Sleep(Settings.FORCE_SERVER_RESPONSE_DELAY);
                }
            }

            requestCount++;

            SectorumApp app = SectorumApp.Instance;

            IEnumerable<String> appSourceValues;
            Request.Headers.TryGetValues("App-Source", out appSourceValues);
            String appSource = appSourceValues != null ? appSourceValues.FirstOrDefault() : "";

            if (!InputValidator.ValidateCommandType(type, out string typeError))
            {
                LogError(new ArgumentException($"Invalid command type: {typeError}"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            if (!InputValidator.ValidateCommandArgs(args, out string argsError))
            {
                LogError(new ArgumentException($"Invalid command args: {argsError}"), null, System.Web.HttpContext.Current.Request);
                return ProtocolCodes.FAILURE;
            }

            type = type.ToLower();

            SectorumUser user = null;

            if (guid != null && guid.Length > 0)
            {
                user = GetUserForGUID(guid);
            }

            // Commands are POST-only for user/browser sessions. Scheduled maintenance
            // tasks (exturns, turn ticks) authenticate via X-Sectorum-Scheduler-Secret header.
            MutationPolicy policy = MutationRegistry.GetPolicy(type);
            if (Request.Method == System.Net.Http.HttpMethod.Get)
            {
                bool isAuthorizedScheduler = policy != null
                    && policy.AuthRequired == AuthRequirement.SchedulerCredential
                    && IsAuthorizedSchedulerRequest(user);

                if (!isAuthorizedScheduler)
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            string[] parsedArgs = args != null ? args.Split(new[] { '|', '¦' }) : new string[0];
            RequestIdentity identity = RequestIdentity.Extract(System.Web.HttpContext.Current.Request, type, parsedArgs);
            if (!identity.IsValid
                || (policy != null
                    && policy.RequestIdRequired == IdRequirement.IdempotentRequestId
                    && !identity.HasRequestId))
            {
                return ProtocolCodes.INVALID_REQUEST_ID;
            }
            CommandArgs ca = new CommandArgs(args, identity);

            string[] adminCommands = "eadmc,creategalaxy,runbigbang,resetgalaxy,updategalaxy,runexturn,cleargalaxycache,activategalaxy,updategalaxystatus,geterrorlog,getgamestats,apl,updateserverstatus,getfeedback,deletefeedback,runsql,rzp,injectkaren,injecttom,injectblorp,canceldirectorevent".Split(',');

            string[] noUserCommands = "resumesession,resetservercache,getgalaxies,getgalaxynames,getgalaxylogmessages,getseedforloginid,getseedandsecurityquestionforloginid,validatesecurityquestionresponseforloginid,resetforgottenpassword,requestpasswordresetemail,getserverversion,runexturns,runexturnswarning,runturntick,getstaticwebsitestats,getserverstatus,checkexturn,rungalaxydirector,getdirectorevents".Split(',');

            // Billing bootstrap and session restoration: authenticated SWARM users
            // without command_interface can use only these commands. resumesession
            // is required so a valid unentitled session can survive a page reload.
            string[] swarmBillingBootstrapCommands = { "getbillingplans", "startcheckout",
                "getsubscriptions", "billingportal", "getswarmaccessstatus", "resumesession" };

            if (SwarmAuthorizationPolicy.IsSwarmSource(appSource) && !CanUseSwarmInterface(user))
            {
                if (user != null && user.userID > 0
                    && swarmBillingBootstrapCommands.Contains(type))
                {
                    // Allow — authenticated user performing billing bootstrap
                }
                else
                {
                    return ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED;
                }
            }

            if (adminCommands.Contains(type))
            {
                if (!IsPrivilegedAdmin(user))
                {
                    LogError(new UnauthorizedAccessException("Attempted admin command without privilege: " + type), user, System.Web.HttpContext.Current.Request);
                    return ProtocolCodes.SESSION_EXPIRED;
                }
            }

            // Handle resumesession before the user null check - it validates via GUID
            if (type == "resumesession")
            {
                if (user != null && user.userID > 0)
                {
                    user.galaxies = app.galaxyManager.galaxyOps.GetGalaxiesForUser(user.userID);
                    user.selectedTheme = app.paymentService.GetEffectiveSelectedTheme(user.userID, isPrivilegedAdmin: IsPrivilegedAdmin(user));
                    SectorumUser clone = (SectorumUser)user.Clone();
                    clone.password = "";
                    clone.securityAnswer = "";
                    return JsonConvert.SerializeObject(clone);
                }
                return ProtocolCodes.SESSION_EXPIRED;
            }

            if ((user == null || user.userID == 0) && !noUserCommands.Contains(type))
            {
                // Session expired or missing - no need to pollute the error log for this normal occurrence
                return ProtocolCodes.SESSION_EXPIRED;
            }

            String serverCommands = "resetservercache,eadmc,runexturn,cleargalaxycache,logroadmapvote,getroadmapvotes,postfeedback,getfeedback,deletefeedback,getserverversion,runexturns,geterrorlog,runexturnswarning,runturntick,getstaticwebsitestats,updateserverstatus,getserverstatus,runsql,checkexturn,rungalaxydirector,getdirectorevents,canceldirectorevent";
            String userCommands = "resetpassword,getseedforloginid,changeloginid,getseedandsecurityquestionforloginid,validatesecurityquestionresponseforloginid,resetforgottenpassword,requestpasswordresetemail,startcheckout,billingportal,getuserbillingstatus,getsubscriptions,getbillingplans,getswarmaccessstatus,getaccountlogostatus,deleteaccountlogo,getplayerpicturestatus,cancelpendingpicture,getthemestatus,selecttheme";
            String galaxyCommands = "getgalaxy,getgalaxies,joingalaxy,creategalaxy,runbigbang,resetgalaxy,deletegalaxy,updategalaxy,getactiveplayerdata,getgalaxynames,playerlaunchedgalaxy,playerleftgalaxy,getgalaxylogmessages,activategalaxy,updategalaxystatus,getgamestats,getactiveplayerlist,searchgalaxylog,newssincelastlogin,injectkaren,injecttom,injectblorp,createprivategalaxy,getprivategalaxystatus,validategalaxypassword,updateprivategalaxypassword,nameastar,getstarnamingstatus,getvisiblenamedstars,geteligiblestars,getgalaxypulse,getawayactivity";
            String sectorCommands = "getsector,getshipsinsector,getshipinsector,doesplayerhavefighterbeaconinsector,doesplayerhavewormdrivebeaconinsector,savemapnote,deletemapnote,getmapnotes,getportsforsector,getsectorsinsamering,getshortestpath";
            String playerCommands = "getplayer,setplayername,addeventtoplayer,reregistername,getplayerlist,getvisitedsectordata,getupdatedexperienceandalignment,doesplayerhaveactiveunclaimedbounties,clearplayerarrivalmessage,startcasinogame,savecasinogamedata,playerendscasinogame,getplayerplanets,getplayerfightersandmines,getportsownedbyplayer,deductturnsfromplayer,goonadventure,apl,rvp,rzp,settippreference,redeemunionvoucher,getholoprediction,getplayerknownobjectives,resetplayeringalaxy";
            String corporationCommands = "formcorporation,sendshareholderinvite,getplayershareholderinvites,answershareholderinvite,clearshareholderinvite,leavecorporation,getcorporationmembers,getcorporationplanets,electnewceo,dissolvecorporation,getcorporationslist,getcorpfightersandmines,applylogotocorporation,removelogofromcorporation,pvecorpobjectivegetdata,pvecorpobjectiveclaim,getshipownershipapprovals,decideshipownershipapproval,cancelshipownershipapproval";
            String messagingCommands = "clearplayermessages,getplayermessages";
            String shipCommands = "clearshippassword,getplayerships,getshipclasses,getplayership,setshipname,moveship,continueshipmove,clearsectorentryreport,dockship,disembarkship,landship,launchship,clearlandingreport,firebloommissile,launchsubspaceprobe,deploymarkerbeacon,destroysectoritem,rungravityscanner,runspectrographicscanner,deploymines,deployfighters,recovermines,recoverfighters,removetrackingmine,activatecloakingdevice,deactivatecloakingdevice,fireminedisruptors,launchphotonmissiles,reregistership,scanship,attackship,attackfighters,raidship,attackport,transferinventorybetweenships,setshippassword,validateshipboardpassword,boardship,towship,releasetow,breaktow,placeship,jettisoncargo,gettrackedships,updatesectoritemdata,savetraderoute,deletetraderoute,buyshipinventoryitem,sellshipinventoryitem,setstealthmode,docommunicationsofficerchecks,navsentinelscan,getouterrimregion,getouterrimmap,getouterrimsector,getouterrimgateways,traversegateway,moveouterrimship,surveyouterrimsector,getresearchdashboard,startresearchproject";
            String portCommands = "grantcommission,getporttradequote,makebuyfromportoffer,makeselltoportoffer,buyinventoryitem,sellinventoryitem,transactwithbank,withdrawportownerprofit,getpendingportcommissionhistory,buyship,sellship,robportcredits,stealportholds,upgradeport,buyport,sellport,buildport,upgradeportsecurity,upgradeportdefense,postbounty,getactivebounties,claimbounty,withdrawbounty,posttavernwallmessage,deletetavernwallmessage,gettavernwallmessages,casinocommand,takeloan,repayloan,repairship,playerwinsorlosesmoney,getportforsector,getrepoitems,buyrepoitem,sellartifact,getartifactexchangeinventory,getitemrecoveries,purchaseitemrecovery,renameport,voidmarketgetdata,voidmarketcreatelisting,voidmarketpurchaselisting,voidmarketcollectpayouts,voidmarketleavetip,pvecontractgetdata,pvecontractaccept,pvecontractclaim,pvecontractcancel";
            String planetCommands = "getplanetswithcitadelinrange,attackcolonists,movecolonistsonplanet,movegoodsonplanet,transfercredits,upgradecitadel,rushcitadel,setcombatcomputerpct,setfighterproductionenabled,setmedicalpopulationcontrol,setioncannonmode,saveplanetclaim,getplanetclasses,deployredmatterdevice,deactivateredmatterdevice,setcitadelpassword,validatecitadelpassword,renameplanet,settradeagreementdetails,entercitadel,moveplanetandshipsonplanet,toggletractorbeam,getplanetfromsector,transferinventorybetweenshipandplanet";
            String communicationCommands = "sendemail,deleteemail,getemailforplayer,setemailopenstatus,sendchatmessage,getchatmessages,sendhail,playerhasunreademail";
            String alienCommands = "getalienclasses,alienshipswarpedaway,alientradegoodpurchased";
            String questCommands = "getquestsforplayer,assignnewquest,deletequestbyid,evaluatequests,rewardquest,updatequestonaction,acceptquest,updatequestdata";

            String response = null;
            // Serialize this account's galaxy traffic with reset and exturn settlement.
            // Pure read commands remain lock-free; authoritative mutating commands acquire
            // in-process Monitor and cross-process SQL PlayerMutationScope.
            bool isMutatingCommand = MutationRegistry.IsMutatingCommand(type);
            // Multi-player combat commands acquire every human participant together in
            // ShipCombatService, ordered by PlayerID. Taking the generic caller lock
            // first would break that ordering for reciprocal combat actions.
            bool locksCombatParticipants = type == "attackship" || type == "raidship" || type == "attackport";
            object playerMutationLock = isMutatingCommand && !locksCombatParticipants && user != null && user.userID > 0 && ca.long0 > 0
                ? MutationRegistry.GetPlayerMutationLock(ca.long0, user.userID)
                : null;
            bool playerMutationLockEntered = false;
            PlayerMutationScope playerMutationScope = null;
            Stopwatch playerMutationWaitTimer = null;

            try
            {
                if (playerMutationLock != null)
                {
                    playerMutationWaitTimer = Stopwatch.StartNew();
                    if (!Monitor.TryEnter(playerMutationLock, 10000))
                    {
                        LogError(new TimeoutException($"Timed out waiting for the in-process player mutation lock for command {type} on galaxy {ca.long0}, user {user.userID}"), user, System.Web.HttpContext.Current.Request);
                        return ProtocolCodes.FAILURE;
                    }
                    playerMutationLockEntered = true;

                    int remainingTimeoutMs = Math.Max(0, 10000 - (int)Math.Min(10000L, playerMutationWaitTimer.ElapsedMilliseconds));
                    playerMutationScope = new PlayerMutationScope(ca.long0, user.userID, 0, timeoutMs: remainingTimeoutMs, acquireInProcessLock: false);
                    if (!playerMutationScope.IsAcquired)
                    {
                        LogError(new Exception($"Failed to acquire player mutation applock for command {type} on galaxy {ca.long0}, user {user.userID}"), user, System.Web.HttpContext.Current.Request);
                        return ProtocolCodes.FAILURE;
                    }

                    // A different worker may have changed this player's row while its
                    // process-local cache was idle. Replace the cache snapshot under the
                    // shared lock before dispatching a full-object mutation.
                    app.galaxyManager.playerOps.ReloadPlayerForMutation(ca.long0, user.userID);
                }

                if (serverCommands.Split(',').ToList().Contains(type))
                {
                    response = DoServerCommand(type, ca, user);
                }
                else if (userCommands.Split(',').ToList().Contains(type))
                {
                    response = DoUserCommand(type, ca, user);
                }
                else if (galaxyCommands.Split(',').ToList().Contains(type))
                {
                    response = DoGalaxyCommand(type, ca, user);
                }
                else if (sectorCommands.Split(',').ToList().Contains(type))
                {
                    response = DoSectorCommand(type, ca, user);
                }
                else if (playerCommands.Split(',').ToList().Contains(type))
                {
                    response = DoPlayerCommand(type, ca, user);
                }
                else if (corporationCommands.Split(',').ToList().Contains(type))
                {
                    response = DoCorporationCommand(type, ca, user);
                }
                else if (messagingCommands.Split(',').ToList().Contains(type))
                {
                    response = DoMessagingCommand(type, ca, user);
                }
                else if (shipCommands.Split(',').ToList().Contains(type))
                {
                    response = DoShipCommand(type, ca, user);
                }
                else if (portCommands.Split(',').ToList().Contains(type))
                {
                    response = DoPortCommand(type, ca, user);
                }
                else if (planetCommands.Split(',').ToList().Contains(type))
                {
                    response = DoPlanetCommand(type, ca, user);
                }
                else if (communicationCommands.Split(',').ToList().Contains(type))
                {
                    response = DoCommunicationCommand(type, ca, user);
                }
                else if (alienCommands.Split(',').ToList().Contains(type))
                {
                    response = DoAlienCommand(type, ca, user);
                }
                else if (questCommands.Split(',').ToList().Contains(type))
                {
                    response = DoQuestCommand(type, ca, user);
                }


                if (response == null)
                {
                    LogError(new Exception("Command (" + type + ") not handled."), user, System.Web.HttpContext.Current.Request);
                }

                // have the app call the app.DoHouseKeepingCheck every 10 requests or regardless after 5 minutes
                if (requestCount > 0 && ((requestCount % 10 == 0) || (DateTime.Now - lastHousekeepingCheck).TotalMinutes >= 5.0))
                {
                    lastHousekeepingCheck = DateTime.Now;
                    app.DoHousekeepingCheck();
                }
            }
            catch (Exception ex)
            {
                LogError(ex, user, System.Web.HttpContext.Current.Request);

                if (user != null && user.isAdmin)
                {
                    throw ex;
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }
            }
            finally
            {
                if (playerMutationScope != null)
                {
                    playerMutationScope.Dispose();
                }
                if (playerMutationLockEntered)
                {
                    Monitor.Exit(playerMutationLock);
                }
            }
            return response ?? "0";
        }

        public String DoServerCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "resetservercache")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                app.galaxyManager.ClearCache();
                app.sessions.Clear();

                return ProtocolCodes.SUCCESS;
            }
            else if (type == "eadmc") // execute ADMIN debug menu command (NOTE WE WILL HAVE BASIC DEBUG COMMANDS FOR USERS LATER ON)
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.ExecuteAdminDebugMenuCommand(args.long0, args.long1, args.int2, args.string3, args.string4, false, user);
            }
            else if (type == "runexturns")
            {
                if (IsAuthorizedSchedulerRequest(user))
                {
                    return app.galaxyManager.galaxyOps.RunExturns(args.string0);
                }
            }
            else if (type == "runexturnswarning")
            {
                if (IsAuthorizedSchedulerRequest(user))
                {
                    return app.galaxyManager.galaxyOps.RunExturnsWarning(args.string0);
                }
            }
            else if (type == "runturntick")
            {
                if (IsAuthorizedSchedulerRequest(user))
                {
                    return app.galaxyManager.galaxyOps.RunTurnTick();
                }
            }
            else if (type == "rungalaxydirector")
            {
                bool isScheduler = IsAuthorizedSchedulerRequest(user);
                bool isAdmin = IsPrivilegedAdmin(user);
                if (isScheduler || isAdmin)
                {
                    bool dryRun = args.int1 == 1;
                    bool force = args.int2 == 1;
                    bool allowForce = bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["GalaxyDirectorAllowForcedLiveRuns"], out bool configuredAllowForce)
                        && configuredAllowForce;
                    if (!GalaxyDirectorService.IsForcedLiveRunAllowed(force, dryRun, isAdmin, allowForce))
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    DateTime? schedulerLocalTime = null;
                    if (isScheduler)
                    {
                        IEnumerable<string> localClockValues;
                        string localClockValue = Request.Headers.TryGetValues("X-Sectorum-Scheduler-Local-Time", out localClockValues)
                            ? localClockValues.FirstOrDefault()
                            : null;
                        if (!string.IsNullOrWhiteSpace(localClockValue))
                        {
                            if (!DateTime.TryParseExact(localClockValue, "yyyy-MM-dd'T'HH:mm:ss",
                                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime parsedLocalTime))
                            {
                                return ProtocolCodes.FAILURE;
                            }
                            schedulerLocalTime = DateTime.SpecifyKind(parsedLocalTime, DateTimeKind.Unspecified);
                        }
                    }
                    return app.galaxyManager.galaxyDirectorService.RunScheduledDirector(args.long0, dryRun, force, schedulerLocalTime);
                }
            }
            else if (type == "getdirectorevents")
            {
                if (IsAuthorizedSchedulerRequest(user) || IsPrivilegedAdmin(user))
                {
                    return app.galaxyManager.galaxyDirectorService.GetDirectorEvents(args.long0, args.int1 == 1);
                }
            }
            else if (type == "canceldirectorevent")
            {
                if (IsPrivilegedAdmin(user))
                {
                    return app.galaxyManager.galaxyDirectorService.CancelEvent(args.long0, user);
                }
            }
            else if (type == "runexturn")
            {
                if (!IsPrivilegedAdmin(user) && !(app.galaxyManager.galaxyOps.GetGalaxy(args.long0)?.ownerUserID == user.userID))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.galaxyOps.RunGalaxyExturn(args.long0);
            }
            else if (type == "cleargalaxycache")
            {
                if (!IsPrivilegedAdmin(user) && !(app.galaxyManager.galaxyOps.GetGalaxy(args.long0)?.ownerUserID == user.userID))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.ClearGalaxyCache(args.long0);
            }
            else if (type == "logroadmapvote")
            {
                return app.galaxyManager.serverOps.LogRoadmapVote(args.string0, user);
            }
            else if (type == "getroadmapvotes")
            {
                return app.galaxyManager.serverOps.GetRoadmapVotes(user);
            }
            else if (type == "postfeedback")
            {
                return app.galaxyManager.serverOps.PostFeedback(args.long0, args.string1, user);
            }
            else if (type == "getfeedback")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.serverOps.GetFeedback();
            }
            else if (type == "deletefeedback")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.serverOps.DeleteFeedback(args.long0);
            }
            else if (type == "getserverversion")
            {
                return app.ServerVersion;
            }
            else if (type == "geterrorlog")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                String sd = args.string0;
                String ed = args.string1;

                if (!DateTime.TryParse(sd, out DateTime startDate))
                {
                    startDate = DateTime.Now.AddDays(-1);
                }
                if (!DateTime.TryParse(ed, out DateTime endDate))
                {
                    endDate = DateTime.Now;
                }

                return app.galaxyManager.GetErrorLog(startDate, endDate, user);
            }
            else if (type == "getstaticwebsitestats")
            {
                return app.galaxyManager.GetStaticWebsiteStats();
            }
            else if (type == "updateserverstatus")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.serverOps.UpdateServerStatus(args.int0 == 1, args.int1 == 1, args.string2, args.string3, user);
            }
            else if (type == "getserverstatus")
            {
                return app.galaxyManager.serverOps.GetServerStatus();
            }
            else if (type == "runsql")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.RunSQL(args.string0, user);
            }
            else if (type == "checkexturn")
            {
                // This command triggers the housekeeping check and returns the exturn log
                app.DoHousekeepingCheck();
                return ExturnLogger.GetRecentLogs();
            }

            return null;
        }

        public String DoUserCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "resetpassword")
            {
                return app.securityManager.ResetPassword(args.string0, args.string1, args.string2, user);
            }
            else if (type == "getseedforloginid")
            {
                return app.securityManager.GetSeedForLoginID(args.string0);
            }
            else if (type == "changeloginid")
            {
                return app.securityManager.ChangeLoginID(args.string0, args.string1, args.string2, user);
            }
            else if (type == "getseedandsecurityquestionforloginid")
            {
                return app.securityManager.GetSeedAndSecurityQuestionForLoginID(args.string0);
            }
            else if (type == "getaccountlogostatus")
            {
                Sectorum.Database.DatabaseHelper db = new Sectorum.Database.DatabaseHelper();
                PaymentService ps = new PaymentService();
                long galaxyID = args.long0;
                long playerID = args.long1;

                if (galaxyID > 0)
                {
                    Player pl = app.galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
                    if (pl == null || (playerID > 0 && playerID != pl.playerID))
                    {
                        return ProtocolCodes.FAILURE;
                    }
                    playerID = pl.playerID;
                }

                bool hasSub = ps.HasActiveEntitlement(user.userID, Sectorum.Services.PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC);
                bool hasCosmetic = galaxyID > 0 && ps.HasActiveGalaxyCosmeticEntitlement(user.userID, galaxyID, Sectorum.Services.PlanRegistry.COSMETIC_CUSTOM_CORPORATION_LOGO);

                System.Data.DataTable dt = null;
                if (galaxyID > 0 && playerID > 0)
                {
                    dt = db.ExecuteSQL(@"
                        SELECT TOP 1 l.ModerationStatus, l.FileStatus, l.SubmissionDate, l.ModerationNote
                        FROM dbo.UserCorporationLogo l
                        WHERE l.GalaxyID = @GalaxyID AND l.PlayerID = @PlayerID
                        ORDER BY l.SubmissionDate DESC, l.LogoID DESC",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", playerID } });
                }

                if (galaxyID <= 0 && (dt == null || dt.Rows.Count == 0))
                {
                    dt = db.ExecuteSQL(@"
                        SELECT TOP 1 l.ModerationStatus, l.FileStatus, l.SubmissionDate, l.ModerationNote
                        FROM dbo.UserCorporationLogo l
                        WHERE l.UserID = @UserID
                        ORDER BY l.SubmissionDate DESC, l.LogoID DESC",
                        new Dictionary<string, object> { { "@UserID", user.userID } });
                }

                int revision = 0;
                if (galaxyID > 0 && playerID > 0)
                {
                    System.Data.DataTable pProfileDt = db.ExecuteSQL("SELECT CurrentRevision FROM dbo.PlayerCorporationLogoProfile WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                        new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", playerID } });
                    if (pProfileDt.Rows.Count > 0) revision = Convert.ToInt32(pProfileDt.Rows[0]["CurrentRevision"]);
                }

                if (revision == 0 && galaxyID <= 0)
                {
                    System.Data.DataTable profileDt = db.ExecuteSQL("SELECT CurrentRevision FROM dbo.UserCorporationLogoProfile WHERE UserID = @UserID",
                        new Dictionary<string, object> { { "@UserID", user.userID } });
                    if (profileDt.Rows.Count > 0) revision = Convert.ToInt32(profileDt.Rows[0]["CurrentRevision"]);
                }

                string moderationStatus = "";
                string fileStatus = "";
                string uploadDate = "";
                string moderationNote = "";
                if (dt.Rows.Count > 0)
                {
                    moderationStatus = dt.Rows[0]["ModerationStatus"] != DBNull.Value ? (string)dt.Rows[0]["ModerationStatus"] : "";
                    fileStatus = dt.Rows[0]["FileStatus"] != DBNull.Value ? (string)dt.Rows[0]["FileStatus"] : "";
                    uploadDate = dt.Rows[0]["SubmissionDate"] != DBNull.Value ? ((DateTime)dt.Rows[0]["SubmissionDate"]).ToString("o") : "";
                    moderationNote = dt.Rows[0]["ModerationNote"] != DBNull.Value ? (string)dt.Rows[0]["ModerationNote"] : "";
                }

                var result = new {
                    moderationStatus,
                    fileStatus,
                    revision,
                    uploadDate,
                    moderationNote,
                    isSubscriptionActive = hasSub,
                    hasGalaxyCosmeticEntitlement = hasCosmetic,
                    hasAccess = hasSub || hasCosmetic,
                    galaxyID = galaxyID,
                    playerID = playerID
                };
                return Newtonsoft.Json.JsonConvert.SerializeObject(result);
            }
            else if (type == "deleteaccountlogo")
            {
                long galaxyID = args.long0;
                long playerID = args.long1;

                if (galaxyID > 0)
                {
                    Player player = app.galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
                    if (player == null || (playerID > 0 && playerID != player.playerID))
                    {
                        return ProtocolCodes.FAILURE;
                    }
                    playerID = player.playerID;
                }
                else if (playerID > 0)
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.DeleteAccountLogo(user.userID, galaxyID > 0 ? (long?)galaxyID : null, playerID > 0 ? (long?)playerID : null);
            }
            else if (type == "getplayerpicturestatus")
            {
                Sectorum.Database.DatabaseHelper db = new Sectorum.Database.DatabaseHelper();
                PaymentService ps = new PaymentService();

                bool hasSub = ps.HasActiveEntitlement(user.userID, Sectorum.Services.PlanRegistry.ENTITLEMENT_PRIVATE_GALAXY_BASIC);
                bool hasCosmetic = ps.HasActiveUserCosmeticEntitlement(user.userID, Sectorum.Services.PlanRegistry.COSMETIC_CUSTOM_PLAYER_PICTURE);
                bool hasAccess = hasSub || hasCosmetic || user.isSuperAdmin;

                System.Data.DataTable dt = db.ExecuteStoredProcedure("GetUserPlayerPictureStatus", new Dictionary<string, dynamic>
                {
                    { "@UserID", user.userID }
                });

                int currentRevision = 0;
                DateTime? entitlementExpiredDate = null;
                DateTime? scheduledDeletionDate = null;
                long? approvedPictureId = null;
                string approvedModerationStatus = null;
                string approvedSubmissionDate = null;
                long? pendingPictureId = null;
                string pendingModerationStatus = null;
                string pendingSubmissionDate = null;
                string moderationNote = "";
                long? rejectedPictureId = null;
                string rejectedReviewDate = null;
                string rejectedModerationNote = null;
                DateTime? rejectedReviewDateValue = null;

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    if (row["CurrentRevision"] != DBNull.Value) currentRevision = Convert.ToInt32(row["CurrentRevision"]);
                    if (row["EntitlementExpiredDate"] != DBNull.Value) entitlementExpiredDate = (DateTime)row["EntitlementExpiredDate"];
                    if (row["ScheduledDeletionDate"] != DBNull.Value) scheduledDeletionDate = (DateTime)row["ScheduledDeletionDate"];

                    if (row["ApprovedPictureID"] != DBNull.Value) approvedPictureId = (long)row["ApprovedPictureID"];
                    if (row["ApprovedModerationStatus"] != DBNull.Value) approvedModerationStatus = (string)row["ApprovedModerationStatus"];
                    if (row["ApprovedSubmissionDate"] != DBNull.Value) approvedSubmissionDate = ((DateTime)row["ApprovedSubmissionDate"]).ToString("o");

                    if (row["PendingPictureID"] != DBNull.Value) pendingPictureId = (long)row["PendingPictureID"];
                    if (row["PendingModerationStatus"] != DBNull.Value) pendingModerationStatus = (string)row["PendingModerationStatus"];
                    if (row["PendingSubmissionDate"] != DBNull.Value) pendingSubmissionDate = ((DateTime)row["PendingSubmissionDate"]).ToString("o");

                    moderationNote = row["ModerationNote"] != DBNull.Value ? (string)row["ModerationNote"] : "";
                    if (row["RejectedPictureID"] != DBNull.Value) rejectedPictureId = (long)row["RejectedPictureID"];
                    if (row["RejectedReviewDate"] != DBNull.Value)
                    {
                        rejectedReviewDateValue = (DateTime)row["RejectedReviewDate"];
                        rejectedReviewDate = rejectedReviewDateValue.Value.ToString("o");
                    }
                    if (row["RejectedModerationNote"] != DBNull.Value) rejectedModerationNote = (string)row["RejectedModerationNote"];
                }

                DateTime? rejectionCooldownExpiry = rejectedReviewDateValue?.AddHours(1);
                string rejectionCooldownUntil = rejectionCooldownExpiry.HasValue && rejectionCooldownExpiry.Value > DateTime.Now
                    ? rejectionCooldownExpiry.Value.ToUniversalTime().ToString("o")
                    : null;

                var result = new
                {
                    hasAccess,
                    hasCosmetic,
                    isSubscriptionActive = hasSub,
                    currentRevision,
                    entitlementExpiredDate = entitlementExpiredDate.HasValue ? entitlementExpiredDate.Value.ToString("o") : null,
                    scheduledDeletionDate = scheduledDeletionDate.HasValue ? scheduledDeletionDate.Value.ToString("o") : null,
                    approvedPictureId,
                    approvedModerationStatus,
                    approvedSubmissionDate,
                    pendingPictureId,
                    pendingModerationStatus,
                    pendingSubmissionDate,
                    moderationNote,
                    rejectedPictureId,
                    rejectedReviewDate,
                    rejectedModerationNote,
                    rejectionCooldownUntil
                };

                return Newtonsoft.Json.JsonConvert.SerializeObject(result);
            }
            else if (type == "cancelpendingpicture")
            {
                Sectorum.Database.DatabaseHelper db = new Sectorum.Database.DatabaseHelper();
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
                    return Newtonsoft.Json.JsonConvert.SerializeObject(new { success = false, message = "No pending picture found." });
                }

                string uploadDir = System.IO.Path.Combine(app.dataDirectory, "UserContent", "PlayerPictures");
                foreach (DataRow row in dt.Rows)
                {
                    string fileKey = row["FileKey"] != DBNull.Value ? (string)row["FileKey"] : null;
                    long picId = (long)row["PictureID"];
                    if (!string.IsNullOrEmpty(fileKey))
                    {
                        try
                        {
                            string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");
                            int otherRefs = Convert.ToInt32(db.ExecuteScalar(@"
                                SELECT COUNT(*) FROM dbo.UserPlayerPicture
                                WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND PictureID <> @PictureID",
                                new Dictionary<string, object> { { "@FileKey", fileKey }, { "@PictureID", picId } }));

                            if (otherRefs == 0 && System.IO.File.Exists(path))
                            {
                                System.IO.File.Delete(path);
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

                return Newtonsoft.Json.JsonConvert.SerializeObject(new { success = true, message = "Pending picture canceled." });
            }
            else if (type == "validatesecurityquestionresponseforloginid")
            {
                return app.securityManager.ValidateSecurityQuestionResponseForLoginID(args.string0, args.string1);
            }
            else if (type == "resetforgottenpassword")
            {
                return app.securityManager.ResetForgottenPassword(args.string0, args.string1, args.string2);
            }
            else if (type == "requestpasswordresetemail")
            {
                return app.securityManager.RequestPasswordResetEmail(args.string0);
            }
            else if (type == "startcheckout")
            {
                string planKey = args.string0;
                if (!Sectorum.Services.PlanRegistry.IsValidPlanKey(planKey))
                {
                    throw new ArgumentException("Invalid plan key.");
                }

                long? galaxyID = args.long1 > 0 ? (long?)args.long1 : null;
                long? playerID = args.long2 > 0 ? (long?)args.long2 : null;

                return app.paymentService.StartStripeCheckout(user.userID, planKey, null, null, galaxyID ?? 0, playerID ?? 0);
            }
            else if (type == "billingportal")
            {
                try
                {
                    return app.paymentService.CreateStripePortalSession(user.userID, null);
                }
                catch (Exception ex) when (ex.Message.Contains("No Stripe customer"))
                {
                    return ProtocolCodes.NO_STRIPE_CUSTOMER;
                }
            }
            else if (type == "getuserbillingstatus")
            {
                Sectorum.Database.DatabaseHelper db = new Sectorum.Database.DatabaseHelper();
                System.Data.DataTable dt = db.ExecuteStoredProcedure("GetUserEntitlements", new Dictionary<string, dynamic>
                {
                    { "@UserID", user.userID }
                });

                bool hasBasic = false;
                string status = "none";
                string currentPeriodEnd = "";
                string hostedPlanKey = "";

                foreach (System.Data.DataRow row in dt.Rows)
                {
                    string entKey = row["EntitlementKey"] != DBNull.Value ? (string)row["EntitlementKey"] : "";
                    if (entKey == "private_galaxy_basic")
                    {
                        status = row["Status"] != DBNull.Value ? (string)row["Status"] : "unknown";
                        hostedPlanKey = entKey;
                        
                        DateTime? cpEnd = null;
                        if (row["CurrentPeriodEnd"] != DBNull.Value)
                        {
                            cpEnd = (DateTime)row["CurrentPeriodEnd"];
                            currentPeriodEnd = cpEnd.Value.ToString("o");
                        }

                        status = Sectorum.Services.PaymentService.GetEffectiveEntitlementStatus(status, cpEnd);
                        hasBasic = Sectorum.Services.PaymentService.IsEntitlementActiveStatus(status, cpEnd);

                        break;
                    }
                }

                var statusInfo = new Dictionary<string, object>
                {
                    { "hasPrivateGalaxyBasic", hasBasic },
                    { "status", status },
                    { "currentPeriodEnd", currentPeriodEnd },
                    { "hostedPlanKey", hostedPlanKey }
                };

                return JsonConvert.SerializeObject(statusInfo);
            }
            else if (type == "getsubscriptions")
            {
                var subscriptions = app.paymentService.GetUserSubscriptions(user.userID);
                var result = new Dictionary<string, object>
                {
                    { "subscriptions", subscriptions }
                };
                return JsonConvert.SerializeObject(result);
            }
            else if (type == "getbillingplans")
            {
                var catalog = app.paymentService.GetBillingPlanCatalog();
                return JsonConvert.SerializeObject(new { plans = catalog });
            }
            else if (type == "getswarmaccessstatus")
            {
                bool authorized = CanUseSwarmInterface(user);
                bool isAdmin = IsPrivilegedAdmin(user);
                return JsonConvert.SerializeObject(new { authorized, isAdmin });
            }
            else if (type == "getthemestatus")
            {
                bool isAdmin = IsPrivilegedAdmin(user);
                string selectedTheme = app.paymentService.GetEffectiveSelectedTheme(user.userID, isPrivilegedAdmin: isAdmin);
                List<string> ownedThemes = app.paymentService.GetOwnedThemeKeys(user.userID);
                var planCatalog = app.paymentService.GetBillingPlanCatalog();

                var themeCatalog = new List<object>();
                foreach (string key in PlanRegistry.AllThemeKeys)
                {
                    bool isFree = key.Equals(PlanRegistry.THEME_DARK_ELECTRIC, StringComparison.OrdinalIgnoreCase);
                    bool isOwned = ownedThemes.Contains(key, StringComparer.OrdinalIgnoreCase);
                    var plan = PlanRegistry.GetPlan(key);
                    var catalogEntry = planCatalog != null
                        ? planCatalog.FirstOrDefault(p => p.PlanKey.Equals(key, StringComparison.OrdinalIgnoreCase))
                        : null;

                    string displayPrice = catalogEntry != null
                        ? $"${catalogEntry.Amount / 100.0:0.00}"
                        : (isFree ? null : "$1.00");

                    themeCatalog.Add(new
                    {
                        key = key,
                        displayName = plan != null ? plan.DisplayName : "Dark Electric",
                        isFree = isFree,
                        isOwned = isOwned,
                        price = displayPrice,
                        amountMinorUnits = catalogEntry?.Amount ?? (isFree ? 0 : 100),
                        currency = catalogEntry?.Currency ?? "usd",
                        available = isFree || (catalogEntry != null && catalogEntry.Available)
                    });
                }

                return JsonConvert.SerializeObject(new
                {
                    selectedTheme = selectedTheme,
                    ownedThemes = ownedThemes,
                    isAdmin = isAdmin,
                    catalog = themeCatalog
                });
            }
            else if (type == "selecttheme")
            {
                string requestedTheme = args.string0;
                string effectiveTheme;
                string error;
                bool success = app.paymentService.SetSelectedTheme(user.userID, requestedTheme, out effectiveTheme, out error, IsPrivilegedAdmin(user));

                if (!success)
                {
                    return JsonConvert.SerializeObject(new
                    {
                        success = false,
                        error = error,
                        selectedTheme = effectiveTheme
                    });
                }

                return JsonConvert.SerializeObject(new
                {
                    success = true,
                    selectedTheme = effectiveTheme
                });
            }
            return null;
        }

        public String DoGalaxyCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "getgalaxy")
            {
                Galaxy galaxy = app.galaxyManager.galaxyOps.GetGalaxy(args.long0);

                if (args.int1 == 1) // 1 means return properties, 0 means dont
                {
                    return JsonConvert.SerializeObject(galaxy);
                }
                else
                {
                    galaxy = (Galaxy)galaxy.Clone();
                    galaxy.properties.Clear();
                    galaxy.propertyTypes.Clear();

                    return JsonConvert.SerializeObject(galaxy);
                }
            }
            else if (type == "createprivategalaxy")
            {
                return app.galaxyManager.galaxyOps.CreatePrivateGalaxy(args.string0, args.string1, args.string2, user.userID);
            }
            else if (type == "getgalaxies")
            {
                Dictionary<long, Galaxy> galaxies = app.galaxyManager.galaxyOps.GetGalaxies();

                List<Galaxy> galaxiesList = new List<Galaxy>();

                if (galaxies != null)
                {
                    foreach (Galaxy g in galaxies.Values)
                    {
                        galaxiesList.Add(g);
                    }
                }

                return JsonConvert.SerializeObject(galaxiesList);
            }
            else if (type == "getgamestats")
            {

                Galaxy galaxy = app.galaxyManager.galaxyOps.GetGalaxy(args.long0);
                String gameStats = app.galaxyManager.galaxyOps.GetGameStats(args.long0, user, false);
                galaxy.gameStats = gameStats;
                Galaxy.SaveGalaxy(galaxy);

                return gameStats;
            }
            else if (type == "getgalaxynames")
            {
                List<Galaxy> galaxies = app.galaxyManager.galaxyOps.GetGalaxyNames();

                return JsonConvert.SerializeObject(galaxies);
            }
            else if (type == "validategalaxypassword")
            {
                Galaxy galaxy = app.galaxyManager.galaxyOps.GetGalaxy(args.long0);
                if (galaxy == null)
                {
                    return ProtocolCodes.FAILURE;
                }

                // Super admins bypass password check
                if (user.isSuperAdmin)
                {
                    return ProtocolCodes.SUCCESS;
                }

                // If no password set, allow entry
                if (galaxy.password == null || galaxy.password.Length == 0)
                {
                    return ProtocolCodes.SUCCESS;
                }

                string attemptKey = user.userID + "_" + args.long0;
                lock (_passwordAttemptsLock)
                {
                    // Rate limiting: check lockout
                    if (_passwordAttempts.ContainsKey(attemptKey))
                    {
                        var entry = _passwordAttempts[attemptKey];
                        if (entry.attempts >= MAX_PASSWORD_ATTEMPTS && DateTime.UtcNow < entry.lockoutUntil)
                        {
                            return ProtocolCodes.PASSWORD_LOCKED_OUT;
                        }
                        // Reset if lockout expired
                        if (DateTime.UtcNow >= entry.lockoutUntil)
                        {
                            _passwordAttempts.Remove(attemptKey);
                        }
                    }

                    // Validate password and update the attempt count atomically so
                    // simultaneous requests cannot overwrite each other's failures.
                    if (FunEncryption.DoFunDecrypt(args.string1) == FunEncryption.DoFunDecrypt(galaxy.password))
                    {
                        // Correct — clear any previous attempts
                        _passwordAttempts.Remove(attemptKey);
                        return ProtocolCodes.SUCCESS;
                    }
                    else
                    {
                        // Wrong password — increment attempts
                        int currentAttempts = 1;
                        if (_passwordAttempts.ContainsKey(attemptKey))
                        {
                            currentAttempts = _passwordAttempts[attemptKey].attempts + 1;
                        }
                        _passwordAttempts[attemptKey] = (currentAttempts, DateTime.UtcNow.Add(PASSWORD_LOCKOUT_DURATION));

                        if (currentAttempts >= MAX_PASSWORD_ATTEMPTS)
                        {
                            return ProtocolCodes.PASSWORD_LOCKED_OUT;
                        }

                        return ProtocolCodes.INVALID_PASSWORD;
                    }
                }
            }
            else if (type == "updateprivategalaxypassword")
            {
                return app.galaxyManager.galaxyOps.UpdatePrivateGalaxyPassword(args.long0, args.string1, user);
            }
            else if (type == "getprivategalaxystatus")
            {
                Dictionary<long, Galaxy> galaxies = app.galaxyManager.galaxyOps.GetGalaxies();
                Galaxy hostedGalaxy = null;
                if (galaxies != null)
                {
                    foreach (Galaxy g in galaxies.Values)
                    {
                        if (g.ownerUserID == user.userID && g.isPrivateHosted)
                        {
                            hostedGalaxy = g;
                            break;
                        }
                    }
                }

                if (hostedGalaxy == null)
                {
                    return "\"NONE\"";
                }

                var statusInfo = new Dictionary<string, object>
                {
                    { "galaxyID", hostedGalaxy.galaxyID },
                    { "galaxyName", hostedGalaxy.galaxyName },
                    { "privateHostedStatus", hostedGalaxy.privateHostedStatus },
                    { "lockedForBilling", hostedGalaxy.lockedForBilling },
                    { "readyForJoin", hostedGalaxy.readyForJoin },
                    { "bigBangComplete", hostedGalaxy.bigBangComplete }
                };

                return JsonConvert.SerializeObject(statusInfo);
            }
            else if (type == "joingalaxy")
            {
                String result = app.galaxyManager.galaxyOps.JoinGalaxy(args.long0, user.userID, args.string1, args.string2, args.string3, false, true, args.string4);

                if (result == "SUCCESS")
                {
                    user.galaxies = app.galaxyManager.galaxyOps.GetGalaxiesForUser(user.userID);

                    return result;
                }
                else
                {
                    return result;
                }
            }
            else if (type == "creategalaxy")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                app.galaxyManager.galaxyOps.CreateGalaxy(args.string0);

                return ProtocolCodes.SUCCESS;
            }
            else if (type == "runbigbang")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                if (ConfigurationManager.AppSettings["UseNewBigBang"] == "true")
                {
                    // do your new function
                }
                else
                {
                    BigBangGenerator bbg = new BigBangGenerator();
                    bbg.RunBigBang(args.long0, 0);

                    return ProtocolCodes.SUCCESS;
                }

                return ProtocolCodes.FAILURE;
            }
            else if (type == "resetgalaxy")
            {
                if (!IsPrivilegedAdmin(user) && !(app.galaxyManager.galaxyOps.GetGalaxy(args.long0)?.ownerUserID == user.userID))
                {
                    return ProtocolCodes.FAILURE;
                }

                app.galaxyManager.galaxyOps.ResetGalaxy(args.long0);

                return ProtocolCodes.SUCCESS;
            }
            else if (type == "deletegalaxy")
            {
                Galaxy galaxy = app.galaxyManager.galaxyOps.GetGalaxy(args.long0);
                if (!IsPrivilegedAdmin(user)
                    && (galaxy == null || galaxy.ownerUserID != user.userID || !galaxy.isPrivateHosted))
                {
                    return ProtocolCodes.FAILURE;
                }

                app.galaxyManager.galaxyOps.DeleteGalaxy(args.long0);

                return ProtocolCodes.SUCCESS;
            }
            else if (type == "updategalaxy")
            {
                // Defer to UpdateGalaxy's internal permission check which parses the ID from args.arr


                return app.galaxyManager.galaxyOps.UpdateGalaxy(args.arr, user);
            }
            else if (type == "getactiveplayerdata")
            {
                return app.galaxyManager.galaxyOps.GetActivePlayerData(args.long0);
            }
            else if (type == "playerlaunchedgalaxy")
            {
                return app.galaxyManager.galaxyOps.PlayerLaunchedGalaxy(args.long0, user, SwarmAuthorizationPolicy.IsSwarmSource(GetRequestAppSource()));
            }
            else if (type == "playerleftgalaxy")
            {
                return app.galaxyManager.galaxyOps.PlayerLeftGalaxy(args.long0, user);
            }
            else if (type == "getgalaxylogmessages")
            {
                return app.galaxyManager.GetGalaxyLogMessages(args.long0, args.long1, args.long2);
            }
            else if (type == "activategalaxy")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.galaxyOps.ActivateGalaxy(args.long0, user);
            }
            else if (type == "updategalaxystatus")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.galaxyOps.UpdateGalaxyStatus(args.long0, args.int1 == 1, args.int2 == 1, args.string3, args.string4, user);
            }
            else if (type == "getactiveplayerlist")
            {
                return app.galaxyManager.galaxyOps.GetActivePlayerList(args.long0, user);
            }
            else if (type == "searchgalaxylog")
            {
                return app.galaxyManager.galaxyOps.SearchGalaxyLog(args.long0, args.string1, args.string2, user);
            }
            else if (type == "newssincelastlogin")
            {
                return app.galaxyManager.galaxyOps.NewsSinceLastLogin(args.long0, user);
            }
            else if (type == "getgalaxypulse")
            {
                return app.galaxyManager.galaxyDirectorService.GetGalaxyPulse(args.long0, user);
            }
            else if (type == "getawayactivity")
            {
                return app.galaxyManager.galaxyDirectorService.GetSinceYouWereAwaySummary(args.long0, user);
            }
            else if (type == "injectkaren")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                BigBangGenerator bbg = new BigBangGenerator();
                return bbg.InjectKaren(args.long0);
            }
            else if (type == "injecttom")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                BigBangGenerator bbg = new BigBangGenerator();
                return bbg.InjectTom(args.long0);
            }
            else if (type == "injectblorp")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                BigBangGenerator bbg = new BigBangGenerator();
                return bbg.InjectBlorp(args.long0);
            }

            else if (type == "nameastar" || type == "getstarnamingstatus" || type == "getvisiblenamedstars" || type == "geteligiblestars")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                Galaxy galaxy = app.galaxyManager.galaxyOps.GetGalaxy(args.long0);
                var svc = new Sectorum.Services.StarNamingService();
                return svc.ProcessCommand(type, args, user, galaxy, player, args.Identity);
            }

            return null;
        }

        public String DoSectorCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "getsector")
            {
                Sector sector = app.galaxyManager.sectorOps.GetSector(args.long0, args.int1, refreshPveObjectives: true);

                if (sector == null) {
                    return ProtocolCodes.FAILURE;
                }

                sector = (Sector)sector.Clone(); // we clone the sector because we are going to clean data from it
                if (sector.hasPort)
                {
                    // Port inventory drives both the visible price and trade eligibility.
                    // Refresh the cloned response from the database so a cached sector
                    // cannot advertise a price that settlement would immediately reject.
                    app.galaxyManager.sectorOps.LoadPortForSector(sector);
                }

                // remove variables a player should not know about (port rnds and other ships, or perhaps planet details due to lack of equipment)
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null)
                {
                    // this can happen whena player is killed and their player id is invalidated
                    return ProtocolCodes.FAILURE;
                }

                Ship ship = player.GetShip(player.currentShipID);
                app.galaxyManager.shipOps.LoadInventoryForShip(ship);

                Inventory inv = ship.GetInventory("itemQuantumTunneler", false);
                if (inv == null)
                {
                    sector.warps = sector.warps.Where((warp) => warp.warpType == Constants.WARP_TYPE_STANDARD).ToList();
                }
                if (sector.hasPort && sector.port.portType == Constants.PORT_TYPE_STANDARD)
                {
                    // we always keep the port json updated with the most current price (it changes every day)
                    // but because some sectors can stay in memory between calendar days, we just update the price
                    // every time a user requests a sector
                    sector.port.fuelPrice = sector.port.GetFuelPrice();
                    sector.port.organicsPrice = sector.port.GetOrganicsPrice();
                    sector.port.equipmentPrice = sector.port.GetEquipmentPrice();

                    sector.port.fuelBuyPrice = sector.port.fuelPrice;
                    sector.port.organicsBuyPrice = sector.port.organicsPrice;
                    sector.port.equipmentBuyPrice = sector.port.equipmentPrice;

                    sector.port.fuelSellPrice = sector.port.fuelPrice;
                    sector.port.organicsSellPrice = sector.port.organicsPrice;
                    sector.port.equipmentSellPrice = sector.port.equipmentPrice;

                    if (ship.ShipHasInventory("artifactMerchantsAmulet", false))
                    {
                        sector.port.fuelBuyPrice = Convert.ToInt32(Math.Floor(sector.port.fuelPrice * .9));
                        sector.port.organicsBuyPrice = Convert.ToInt32(Math.Floor(sector.port.organicsPrice * .9));
                        sector.port.equipmentBuyPrice = Convert.ToInt32(Math.Floor(sector.port.equipmentPrice * .9));
                    }

                    Ship previewShip = app.galaxyManager.shipOps.GetShipFromDatabase(args.long0, ship.shipID, "");
                    if (previewShip != null)
                    {
                        app.galaxyManager.shipOps.LoadInventoryForShip(previewShip);
                    }
                    app.galaxyManager.portOps.PopulateTradePreviews(
                        app.galaxyManager.galaxyOps.GetGalaxy(args.long0),
                        sector.port,
                        previewShip ?? ship);
                }
                else if (sector.hasPort
                    && (sector.port.portType == Constants.PORT_TYPE_CLASS_0
                        || sector.port.portType == Constants.PORT_TYPE_STARDOCK))
                {
                    sector.port.fightersPrice = sector.port.GetFightersPrice();
                    sector.port.shieldsPrice = sector.port.GetShieldsPrice();
                    sector.port.holdsPrice = sector.port.GetHoldsPrice();

                    if (ship.ShipHasInventory("crewCargoSpecialist", false))
                    {
                        sector.port.holdsPrice = Convert.ToInt32(Math.Floor(sector.port.holdsPrice * .9));
                    }
                }

                sector.navHazExplored = app.galaxyManager.GetGalaxyCache(args.long0).exploredNavHazSectors.Contains(player.playerID.ToString() + "." + args.int1.ToString());

                // Cloaked contacts must never be disclosed by general sector telemetry.
                // Retain only the requesting player's ship; the client sources that ship
                // from the authenticated player payload rather than the contact list.
                sector.ships = sector.ships
                    .Where(candidate => !candidate.cloaked || candidate.shipID == ship.shipID)
                    .ToList();

                // Clean each non-friendly planet independently. A Planet Scanner reveals
                // ordinary planets from orbit, while Level 5+ planetary shields still
                // mask surface telemetry until the ship lands or owns the planet.
                sector.CleanHiddenData(true, true, player, ship.HasPlanetScanner);

                sector.PrepareForSerialization();

                String json = JsonConvert.SerializeObject(sector);

                return json;
            }
            else if (type == "getsectorsinsamering")
            {
                return app.galaxyManager.sectorOps.GetSectorsInSameRing(args.long0, args.int1, user);
            }
            else if (type == "getportsforsector")
            {
                return app.galaxyManager.sectorOps.GetPortsForSector(args.long0, user);
            }
            else if (type == "getshipsinsector")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);

                List<Ship> ships = app.galaxyManager.sectorOps.GetShipsInSector(args.long0, args.int1, args.int2 == 1, args.int3 == 1, args.int4 == 1, true, true, player.CurrentShip == null || !player.CurrentShip.ShipHasInventory("artifactVoltaicStone", false), user);

                // note: the ships collection from this call is right out of database - it is not cached/shared data - and therefore doesn't need to be cloned

                foreach (Ship ship in ships)
                {
                    ship.PrepareForSerialization();
                }

                String json = JsonConvert.SerializeObject(ships);

                return json;
            }
            else if (type == "getshipinsector")
            {
                // GALAXY, SECTOR, SHIPID
                List<Ship> ships = app.galaxyManager.sectorOps.GetShipsInSector(args.long0, args.int1, true, true, true, true, true, false, user);
                ships = ships.Where((s) => s.shipID == args.long2).ToList();

                if (ships.Count == 1)
                {
                    Ship ship = ships[0];
                    ship = (Ship)ship.Clone();

                    ship.password = ship.password.Length > 0 ? "LOCKED" : "";

                    Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);

                    if (player != null)
                    {
                        if (!ShipInventoryService.CanPlayerTransferFromShip(player, ship))
                        {
                            ship.CleanHiddenData();
                        }

                        ship.PrepareForSerialization();

                        String json = JsonConvert.SerializeObject(ship);

                        return json;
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
            else if (type == "doesplayerhavefighterbeaconinsector")
            {
                return app.galaxyManager.sectorOps.DoesPlayerHaveFighterBeaconInSector(args.long0, args.int1, user);
            }
            else if (type == "doesplayerhavewormdrivebeaconinsector")
            {
                return app.galaxyManager.sectorOps.DoesPlayerHaveWormDriveBeaconInSector(args.long0, args.int1, user);
            }
            else if (type == "getshortestpath")
            {
                return app.galaxyManager.sectorOps.GetShortestPath(args.long0, args.int1, args.int2, args.int3 == 1, args.int4 == 1, user);
            }
            else if (type == "savemapnote")
            {
                return app.galaxyManager.sectorOps.SaveMapNote(args.long0, args.long1, args.int2, args.int3 == 1, args.int4 == 1, args.int5 == 1, args.string6, user);
            }
            else if (type == "deletemapnote")
            {
                return app.galaxyManager.sectorOps.DeleteMapNote(args.long0, args.long1, user);
            }
            else if (type == "getmapnotes")
            {
                return app.galaxyManager.sectorOps.GetMapNotes(args.long0, user);
            }

            return null;
        }

        public String DoPlayerCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "resetplayeringalaxy")
            {
                return app.galaxyManager.playerOps.ResetCharacterInGalaxy(args.long0, user);
            }
            else if (type == "getplayer")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);

                if (player == null)
                {
                    return ProtocolCodes.FAILURE;
                }

                player = (Player)player.Clone();

                PictureController.PopulatePlayerPictureMetadata(player);

                foreach (Ship ship in player.ships.Values)
                {
                    ship.password = ship.password.Length > 0 ? "LOCKED" : "";
                }

                player.PrepareForSerialization();

                return JsonConvert.SerializeObject(player);
            }
            else if (type == "rvp")
            {
                return app.galaxyManager.playerOps.RevivePlayer(args.long0, args.long1, "", user);
            }
            else if (type == "setplayername")
            {
                return app.galaxyManager.playerOps.SetPlayerName(args.long0, user, args.string1);
            }
            else if (type == "deductturnsfromplayer")
            {
                return app.galaxyManager.playerOps.DeductTurnsFromPlayer(args.long0, args.int1, user);
            }
            else if (type == "addeventtoplayer")
            {
                return app.galaxyManager.playerOps.AddEventToPlayer(args.long0, args.string1, user);
            }
            else if (type == "reregistername")
            {
                return app.galaxyManager.playerOps.ReRegisterName(args.long0, args.long1, args.string2, user);
            }
            else if (type == "getplayerlist")
            {
                List<Player> players = app.galaxyManager.playerOps.GetPlayerList(args.long0, user);

                foreach (Player player in players)
                {
                    player.PrepareForSerialization(); // safe because straight from db
                }

                return JsonConvert.SerializeObject(players);
            }
            else if (type == "getvisitedsectordata")
            {
                return app.galaxyManager.playerOps.GetVisitedSectorData(args.long0, user);
            }
            else if (type == "getplayerknownobjectives")
            {
                return app.galaxyManager.playerOps.GetPlayerKnownObjectives(args.long0, user);
            }
            else if (type == "getupdatedexperienceandalignment")
            {
                return app.galaxyManager.playerOps.GetUpdatedExperienceAndAlignment(args.long0, user);
            }
            else if (type == "doesplayerhaveactiveunclaimedbounties")
            {
                return app.galaxyManager.playerOps.DoesPlayerHaveActiveUnclaimedBounties(args.long0, user);
            }
            else if (type == "clearplayerarrivalmessage")
            {
                return app.galaxyManager.playerOps.ClearPlayerArrivalMessage(args.long0, user);
            }
            else if (type == "startcasinogame")
            {
                return app.galaxyManager.playerOps.StartCasinoGame(args.long0, args.string1, args.long2, user);
            }
            else if (type == "savecasinogamedata")
            {
                return app.galaxyManager.playerOps.SaveCasinoGameData(args.long0, args.string1, args.string2, user);
            }
            else if (type == "playerendscasinogame")
            {
                return app.galaxyManager.playerOps.PlayerEndsCasinoGame(args.long0, args.long1, args.string2, args.long3, user);
            }
            else if (type == "getplayerplanets")
            {
                List<Planet> planets = app.galaxyManager.playerOps.GetPlayerPlanets(args.long0, user);

                foreach (Planet planet in planets)
                {
                    planet.PrepareForSerialization(); // safe because getplayerplanets comes straight from db
                }

                return JsonConvert.SerializeObject(planets);
            }
            else if (type == "getplayerfightersandmines")
            {
                return app.galaxyManager.playerOps.GetPlayerFightersAndMines(args.long0, user);
            }
            else if (type == "getportsownedbyplayer")
            {
                List<Port> ports = app.galaxyManager.playerOps.GetPortsOwnedByPlayer(args.long0, user);

                foreach (Port port in ports)
                {
                    port.PrepareForSerialization(); // safe because straight from db
                }

                return JsonConvert.SerializeObject(ports);
            }
            else if (type == "goonadventure")
            {
                return app.galaxyManager.playerOps.GoOnAdventure(args.long0, args.long1, args.int2, args.int3 == 1, user);
            }
            else if (type == "apl")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.playerOps.AssumePlayer(args.long0, args.string1, user);
            }
            else if (type == "rzp")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                // resurrect player by name (rather than by long ID) (discretely named so it's not as obvious in the compiled javascript)
                return app.galaxyManager.playerOps.RevivePlayer(args.long0, 0, args.string1, user);
            }
            else if (type == "settippreference")
            {
                return app.galaxyManager.playerOps.SetTipPreference(args.long0, args.int1 == 1, user);
            }
            else if (type == "redeemunionvoucher")
            {
                return app.galaxyManager.playerOps.RedeemUnionVoucher(args.long0, user, args.Identity);
            }
            else if (type == "getholoprediction")
            {
                return app.galaxyManager.playerOps.GetHoloPrediction(args.long0, user);
            }

            return null;
        }

        public String DoCorporationCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "formcorporation")
            {
                return app.galaxyManager.corpOps.FormCorporation(args.long0, args.string1, user);
            }
            else if (type == "getcorpfightersandmines")
            {
                return app.galaxyManager.corpOps.GetCorpFightersAndMines(args.long0, args.long1, args.long2, user);
            }
            else if (type == "getcorporationslist")
            {
                return app.galaxyManager.corpOps.GetCorporationsList(args.long0, user);
            }
            else if (type == "sendshareholderinvite")
            {
                return app.galaxyManager.corpOps.SendShareholderInvite(args.long0, args.long1, args.string2, user);
            }
            else if (type == "getplayershareholderinvites")
            {
                return app.galaxyManager.corpOps.GetPlayerShareholderInvites(args.long0, user);
            }
            else if (type == "answershareholderinvite")
            {
                return app.galaxyManager.corpOps.AnswerShareholderInvite(args.long0, args.long1, args.int2 == 1, user);
            }
            else if (type == "clearshareholderinvite")
            {
                return app.galaxyManager.corpOps.ClearShareholderInvite(args.long0, args.long1, args.string2, user);
            }
            else if (type == "leavecorporation")
            {
                return app.galaxyManager.corpOps.LeaveCorporation(args.long0, args.long1, args.long2, user);
            }
            else if (type == "getcorporationmembers")
            {
                return app.galaxyManager.corpOps.GetCorporationMembers(args.long0, args.long1, user);
            }
            else if (type == "getcorporationplanets")
            {
                return app.galaxyManager.corpOps.GetCorporationPlanets(args.long0, args.long1, user);
            }
            else if (type == "electnewceo")
            {
                return app.galaxyManager.corpOps.ElectNewCeo(args.long0, args.long1, args.long2, user);
            }
            else if (type == "dissolvecorporation")
            {
                return app.galaxyManager.corpOps.DissolveCorporation(args.long0, args.long1, user);
            }
            else if (type == "applylogotocorporation")
            {
                return app.galaxyManager.corpOps.ApplyCustomLogo(args.long0, args.long1, user);
            }
            else if (type == "removelogofromcorporation")
            {
                return app.galaxyManager.corpOps.RemoveCustomLogo(args.long0, args.long1, user);
            }
            else if (type == "pvecorpobjectivegetdata")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player != null) return app.galaxyManager.pveContractService.GetCorporationObjectives(args.long0, player);
            }
            else if (type == "pvecorpobjectiveclaim")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                Ship ship = player?.GetShip(args.long1);
                if (player != null && ship != null && ship.owningPlayerID == player.playerID) return app.galaxyManager.pveContractService.ClaimCorporationObjective(args.long0, player, ship, args.long2);
            }
            else if (type == "getshipownershipapprovals")
            {
                return app.galaxyManager.shipOwnershipApproval.GetShipOwnershipApprovals(args.long0, user);
            }
            else if (type == "decideshipownershipapproval")
            {
                return app.galaxyManager.shipOwnershipApproval.DecideShipOwnershipApproval(args.long0, args.long1, args.int2 == 1, user, args.Identity);
            }
            else if (type == "cancelshipownershipapproval")
            {
                return app.galaxyManager.shipOwnershipApproval.CancelShipOwnershipApproval(args.long0, args.long1, user, args.Identity);
            }
            return null;
        }

        public String DoMessagingCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "clearplayermessages")
            {
                app.galaxyManager.messenger.CleanPlayerMessageQueue(args.long0, args.long1);

                return ProtocolCodes.SUCCESS;
            }
            else if (type == "getplayermessages")
            {
                List<Message> msgs = app.galaxyManager.messenger.GetPlayerMessages(args.long0, args.long1);

                List<Message> clonedMsgs = new List<Message>();

                foreach (Message msg in msgs)
                {
                    Message mclone = (Message)msg.Clone();
                    mclone.PrepareForSerialization();
                    clonedMsgs.Add(mclone);
                }

                return JsonConvert.SerializeObject(clonedMsgs);
            }
            return null;
        }

        public String DoShipCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "clearshippassword")
            {
                return app.galaxyManager.shipOps.ClearShipPassword(args.long0, args.long1, args.long2, user);
            }
            else if (type == "getplayerships")

            {
                List<Ship> ships = app.galaxyManager.shipOps.GetPlayerShips(args.long0, user);

                List<Ship> shipsToReturn = new List<Ship>();

                foreach (Ship ship in ships)
                {
                    Ship newShip = (Ship)ship.Clone();
                    newShip.PrepareForSerialization();
                    shipsToReturn.Add(newShip);
                }

                return JsonConvert.SerializeObject(shipsToReturn);
            }
            else if (type == "getshipclasses")
            {
                return JsonConvert.SerializeObject(app.galaxyManager.shipOps.GetShipClasses(args.long0));
            }
            else if (type == "getplayership")
            {
                List<Ship> ships = app.galaxyManager.shipOps.GetPlayerShips(args.long0, user);

                Ship ship = ships.Find((s) => s.shipID == args.long1);
                ship = (Ship)ship.Clone();
                ship.PrepareForSerialization();

                return JsonConvert.SerializeObject(ship);
            }
            else if (type == "setshipname")
            {
                app.galaxyManager.shipOps.SetShipName(args.long0, args.long1, args.long2, args.string3);

                return ProtocolCodes.SUCCESS;
            }
            else if (type == "getouterrimregion")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null || player.currentOuterRimRegionID != args.long1) return ProtocolCodes.FAILURE;
                return JsonConvert.SerializeObject(app.galaxyManager.outerRimService.GetRegion(args.long0, args.long1));
            }
            else if (type == "getouterrimmap")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null || player.currentOuterRimRegionID != args.long1) return ProtocolCodes.FAILURE;
                var map = app.galaxyManager.outerRimService.GetMap(args.long0, args.long1, player.playerID);
                return JsonConvert.SerializeObject(new { sectors = map.Sectors, warps = map.Warps });
            }
            else if (type == "getouterrimsector")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null || player.currentOuterRimRegionID != args.long1) return ProtocolCodes.FAILURE;
                return JsonConvert.SerializeObject(app.galaxyManager.outerRimService.GetSector(args.long0, args.long1, args.int2, player.playerID));
            }
            else if (type == "getouterrimgateways")
            {
                if (app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user) == null) return ProtocolCodes.FAILURE;
                return JsonConvert.SerializeObject(app.galaxyManager.outerRimService.GetGateways(args.long0));
            }
            else if (type == "traversegateway")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null) return ProtocolCodes.FAILURE;
                app.galaxyManager.outerRimService.TraverseGateway(args.long0, player.currentShipID, player.playerID, args.long1, args.string2);
                return ProtocolCodes.SUCCESS;
            }
            else if (type == "moveouterrimship")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null) return ProtocolCodes.FAILURE;
                app.galaxyManager.outerRimService.MoveWithinRegion(args.long0, player, args.int1);
                return ProtocolCodes.SUCCESS;
            }
            else if (type == "surveyouterrimsector")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null) return ProtocolCodes.FAILURE;
                app.galaxyManager.outerRimService.SurveyCurrentSector(args.long0, player, args.int1);
                return ProtocolCodes.SUCCESS;
            }
            else if (type == "getresearchdashboard")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null) return ProtocolCodes.FAILURE;
                var dashboard = app.galaxyManager.researchService.GetDashboard(args.long0, player.playerID);
                return JsonConvert.SerializeObject(new {
                    projects = dashboard.Projects,
                    progress = dashboard.Progress,
                    requirements = dashboard.Requirements
                });
            }
            else if (type == "startresearchproject")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                if (player == null) return ProtocolCodes.FAILURE;
                return app.galaxyManager.researchService.StartProject(args.long0, player.playerID, args.long1)
                    ? ProtocolCodes.SUCCESS
                    : ProtocolCodes.FAILURE;
            }
            else if (type == "moveship")
            {
                return app.galaxyManager.shipMovement.MoveShip(args.long0, args.long1, args.int2, args.int3 == 1, args.int4 == 1, args.string5, args.string6, args.int7 == 1, args.int8 == 1, args.int9, user);
            }
            else if (type == "continueshipmove")
            {
                return app.galaxyManager.shipMovement.ContinueShipMove(args.long0, args.long1, args.int2, args.int3, args.string4, user);
            }
            else if (type == "clearsectorentryreport")
            {
                return app.galaxyManager.shipMovement.ClearSectorEntryReport(args.long0, args.long1, user);
            }
            else if (type == "clearlandingreport")
            {
                return app.galaxyManager.shipMovement.ClearLandingReport(args.long0, args.long1, user);
            }
            else if (type == "dockship")
            {
                // int galaxyID, int shipID, int sectorNumber, int portID

                return app.galaxyManager.shipDocking.DockShip(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "disembarkship")
            {
                // int galaxyID, int shipID, int sectorNumber, int portID
                return app.galaxyManager.shipDocking.DisembarkShip(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "landship")
            {
                // int galaxyID, int shipID, int sectorNumber, int planetID

                return app.galaxyManager.shipDocking.LandShip(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "launchship")
            {
                // int galaxyID, int shipID, int sectorNumber, int planetID

                return app.galaxyManager.shipDocking.LaunchShip(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "firebloommissile")
            {
                return app.galaxyManager.shipEquipment.FireBloomMissile(args.long0, args.long1, args.int2, args.long3, args.int4, user);
            }
            else if (type == "launchsubspaceprobe")
            {
                return app.galaxyManager.shipEquipment.LaunchSubspaceProbe(args.long0, args.long1, args.int2, args.long3, args.int4, user);
            }
            else if (type == "deploymarkerbeacon")
            {
                return app.galaxyManager.shipEquipment.DeployMarkerBeacon(args.long0, args.long1, args.int2, args.long3, args.long4, args.string5, user);
            }
            else if (type == "destroysectoritem")
            {
                return app.galaxyManager.shipDeployment.DestroySectorItem(args.long0, args.long1, args.int2, args.long3, args.long4, user);
            }
            else if (type == "rungravityscanner")
            {
                List<String> scanResults = app.galaxyManager.shipEquipment.RunGravityScanner(args.long0, args.long1, args.int2, user);
                return string.Join(Constants.TW_SEPARATOR, scanResults);
            }
            else if (type == "runspectrographicscanner")
            {
                return app.galaxyManager.shipEquipment.RunSpectrographicScanner(args.long0, args.long1, args.int2, user);
            }
            else if (type == "deploymines")
            {
                return app.galaxyManager.shipDeployment.DeployMines(args.long0, args.long1, args.int2, args.long3, args.string4, args.int5, args.string6, user, args.Identity);
            }
            else if (type == "deployfighters")
            {
                return app.galaxyManager.shipDeployment.DeployFighters(args.long0, args.long1, args.int2, args.long3, args.string4, args.int5, args.string6, args.string7, user, args.Identity);
            }
            else if (type == "recovermines")
            {
                return app.galaxyManager.shipDeployment.RecoverMines(args.long0, args.long1, args.int2, args.long3, args.long4, user, args.Identity);
            }
            else if (type == "recoverfighters")
            {
                return app.galaxyManager.shipDeployment.RecoverFighters(args.long0, args.long1, args.int2, args.long3, args.long4, args.int5, user, args.Identity);
            }
            else if (type == "removetrackingmine")
            {
                return app.galaxyManager.shipEquipment.RemoveTrackingMine(args.long0, args.long1, user);
            }
            else if (type == "activatecloakingdevice")
            {
                return app.galaxyManager.shipEquipment.ActivateCloakingDevice(args.long0, args.long1, user);
            }
            else if (type == "deactivatecloakingdevice")
            {
                return app.galaxyManager.shipEquipment.DeactivateCloakingDevice(args.long0, args.long1, user);
            }
            else if (type == "fireminedisruptors")
            {
                return app.galaxyManager.shipEquipment.FireMineDisruptors(args.long0, args.long1, args.int2, args.int3, args.string4, user);
            }
            else if (type == "launchphotonmissiles")
            {
                return app.galaxyManager.shipEquipment.LaunchPhotonMissiles(args.long0, args.long1, args.int2, args.int3, args.string4, user);
            }
            else if (type == "reregistership")
            {
                return app.galaxyManager.shipOps.ReRegisterShip(args.long0, args.long1, args.string2, user);
            }
            else if (type == "scanship")
            {
                return app.galaxyManager.shipEquipment.ScanShip(args.long0, args.long1, args.long2, user);
            }
            else if (type == "attackfighters")
            {
                return app.galaxyManager.shipCombat.AttackFighters(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "attackship")
            {
                return app.galaxyManager.shipCombat.AttackShip(args.long0, args.long1, args.long2, args.int3, args.int4 == 1, user);
            }
            else if (type == "raidship")
            {
                return app.galaxyManager.shipCombat.RaidShip(args.long0, args.long1, args.long2, args.string3, args.int4 == 1, user);
            }
            else if (type == "attackport")
            {
                return app.galaxyManager.shipCombat.AttackPort(args.long0, args.long1, args.int2, user);
            }
            else if (type == "transferinventorybetweenships")
            {
                return app.galaxyManager.shipInventory.TransferInventoryBetweenShips(args.long0, args.long1, args.long2, args.long3, args.string4, args.int5, user, args.Identity, args.long6);
            }
            else if (type == "setshippassword")
            {
                return app.galaxyManager.shipOps.SetShipPassword(args.long0, args.long1, args.string2, user);
            }
            else if (type == "validateshipboardpassword")
            {
                return app.galaxyManager.shipEquipment.ValidateShipBoardPassword(args.long0, args.long1, args.int2, args.string3, user);
            }
            else if (type == "boardship")
            {
                return app.galaxyManager.shipOps.BoardShip(args.long0, args.long1, args.int2, args.string3, args.string4, args.int5, user, args.Identity);
            }
            else if (type == "towship")
            {
                return app.galaxyManager.shipOps.TowShip(args.long0, args.long1, args.int2, args.string3, user, args.Identity);
            }
            else if (type == "releasetow")
            {
                return app.galaxyManager.shipOps.ReleaseTow(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "breaktow")
            {
                return app.galaxyManager.shipOps.BreakTow(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "placeship")
            {
                if (!IsPrivilegedAdmin(user))
                {
                    return ProtocolCodes.FAILURE;
                }

                return app.galaxyManager.shipMovement.PlaceShip(args.long0, args.long1, args.int2, 0, user);
            }
            else if (type == "jettisoncargo")
            {
                return app.galaxyManager.shipInventory.JettisonCargo(args.long0, args.long1, args.int2, args.string3, args.int4, args.int5, user, args.Identity);
            }
            else if (type == "gettrackedships")
            {
                return app.galaxyManager.shipOps.GetTrackedShips(args.long0, user);
            }
            else if (type == "updatesectoritemdata")
            {
                return app.galaxyManager.shipDeployment.UpdateSectorItemData(args.long0, args.int1, args.long2, args.string3, args.string4, user);
            }
            else if (type == "savetraderoute")
            {
                return app.galaxyManager.shipOps.SaveTradeRoute(args.long0, args.long1, args.string2, args.string3, args.string4, user);
            }
            else if (type == "deletetraderoute")
            {
                return app.galaxyManager.shipOps.DeleteTradeRoute(args.long0, args.long1, user);
            }
            else if (type == "savecolonyroute")
            {
                return app.galaxyManager.shipOps.SaveColonyRoute(args.long0, args.long1, args.string2, args.string3, args.long4, user);
            }
            else if (type == "deletecolonyroute")
            {
                return app.galaxyManager.shipOps.DeleteColonyRoute(args.long0, args.long1, user);
            }
            else if (type == "buyshipinventoryitem")
            {
                return app.galaxyManager.shipInventory.BuyShipInventoryItem(args.long0, args.long1, args.int2, args.string3, args.int4, user, args.Identity);
            }
            else if (type == "sellshipinventoryitem")
            {
                return app.galaxyManager.shipInventory.SellShipInventoryItem(args.long0, args.long1, args.long2, args.int3, args.int4, user, args.Identity);
            }
            else if (type == "setstealthmode")
            {
                return app.galaxyManager.shipEquipment.SetStealthMode(args.long0, args.long1, args.int2 == 1, user);
            }
            else if (type == "docommunicationsofficerchecks")
            {
                return app.galaxyManager.shipOps.DoCommunicationsOfficerChecks(args.long0, args.long1, args.int2, user);
            }
            else if (type == "navsentinelscan")
            {
                return app.galaxyManager.shipEquipment.NavSentinelScan(args.long0, args.long1, args.int2, user);
            }

            return null;
        }

        public String DoPortCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "makebuyfromportoffer")
            {
                return app.galaxyManager.portOps.MakeBuyFromPortOffer(args.long0, args.long1, args.long2, args.int3, args.string4, args.int5, args.int6, user, args.Identity, args.string8);
            }
            else if (type == "getporttradequote")
            {
                return app.galaxyManager.portOps.GetPortTradeQuote(args.long0, args.long1, args.long2, args.int3, args.string4, args.int5, args.int6 == 1, user);
            }
            else if (type == "makeselltoportoffer")
            {
                return app.galaxyManager.portOps.MakeSellToPortOffer(args.long0, args.long1, args.long2, args.int3, args.string4, args.int5, args.int6, user, args.Identity, args.string8);
            }
            else if (type == "buyinventoryitem")
            {
                if (args.arr.Length >= 8)
                {
                    // Legacy clients include a display price in argument 7. It is ignored.
                    return app.galaxyManager.portOps.BuyInventoryItem(args.long0, args.long1, args.int2, args.long3, args.string4, args.string5, args.int6, user, args.Identity);
                }
                if (args.arr.Length >= 7)
                {
                    return app.galaxyManager.portOps.BuyInventoryItem(args.long0, args.long1, args.int2, args.long3, args.string4, args.string5, args.int6, user, args.Identity);
                }
                return app.galaxyManager.portOps.BuyInventoryItem(args.long0, args.long1, args.int2, args.string3, args.int4, user, args.Identity);
            }
            else if (type == "sellinventoryitem")
            {
                // A seventh legacy display-price argument is tolerated but ignored.
                return app.galaxyManager.portOps.SellInventoryItem(args.long0, args.long1, args.int2, args.long3, args.long4, args.int5, user, args.Identity);
            }
            else if (type == "transactwithbank")
            {
                return app.galaxyManager.portOps.TransactWithBank(args.long0, args.long1, args.int2, args.long3, args.string4, args.int5, args.long6, user, args.Identity);
            }
            else if (type == "withdrawportownerprofit")
            {
                return app.galaxyManager.portOps.WithdrawPortOwnerProfit(args.long0, args.long1, args.long2, args.int3, args.long4, user, args.Identity);
            }
            else if (type == "getpendingportcommissionhistory")
            {
                return app.galaxyManager.portOps.GetPendingPortCommissionHistory(args.long0, args.long1, user);
            }
            else if (type == "buyship")
            {
                bool transferItems = args.arr.Length < 7 || args.int6 == 1;
                return app.galaxyManager.portOps.BuyShip(args.long0, args.long1, args.int2, args.string3, args.int4 == 1, args.string5, user, transferItems, args.Identity);
            }
            else if (type == "sellship")
            {
                return app.galaxyManager.portOps.SellShip(args.long0, args.long1, args.int2, user, args.Identity);
            }
            else if (type == "repairship")
            {
                return app.galaxyManager.portOps.RepairShip(args.long0, args.long1, args.int2, user, args.Identity);
            }
            else if (type == "robportcredits")
            {
                return app.galaxyManager.portOps.RobPortCredits(args.long0, args.long1, args.long2, args.int3, args.long4, user);
            }
            else if (type == "stealportholds")
            {
                return app.galaxyManager.portOps.StealPortHolds(args.long0, args.long1, args.long2, args.int3, args.int4, args.int5, args.int6, user);
            }
            else if (type == "upgradeport")
            {
                return app.galaxyManager.portOps.UpgradePort(args.long0, args.long1, args.long2, args.int3, args.int4, args.int5, args.int6, user, args.Identity);
            }
            else if (type == "upgradeportsecurity")
            {
                return app.galaxyManager.portOps.UpgradeSecurity(args.long0, args.long1, args.long2, args.int3, args.int4, user);
            }
            else if (type == "upgradeportdefense")
            {
                return app.galaxyManager.portOps.UpgradeDefense(args.long0, args.long1, args.long2, args.int3, args.int4, user);
            }
            else if (type == "buyport")
            {
                return app.galaxyManager.portOps.BuyPort(args.long0, args.long1, args.long2, args.int3, user, args.Identity);
            }
            else if (type == "sellport")
            {
                return app.galaxyManager.portOps.SellPort(args.long0, args.long1, args.long2, args.int3, user, args.Identity);
            }
            else if (type == "buildport")
            {
                return app.galaxyManager.portOps.BuildPort(args.long0, args.long1, args.int2, args.int3, args.int4, args.int5, user, args.Identity);
            }
            else if (type == "renameport")
            {
                return app.galaxyManager.portOps.RenamePort(args.long0, args.long1, args.int2, args.long3, args.string4, user);
            }
            else if (type == "postbounty")
            {
                return app.galaxyManager.portOps.PostBounty(args.long0, args.long1, args.int2, args.int3, args.int4, args.long5, args.string6, args.int7, args.string8, user, args.Identity);
            }
            else if (type == "getactivebounties")
            {
                return app.galaxyManager.portOps.GetActiveBounties(args.long0, args.int1 == 1, args.int2 == 1, user);
            }
            else if (type == "claimbounty")
            {
                return app.galaxyManager.portOps.ClaimBounty(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "withdrawbounty")
            {
                return app.galaxyManager.portOps.WithdrawBounty(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "posttavernwallmessage")
            {
                return app.galaxyManager.portOps.PostTavernWallMessage(args.long0, args.long1, args.int2, args.string3, user);
            }
            else if (type == "deletetavernwallmessage")
            {
                return app.galaxyManager.portOps.DeleteTavernWallMessage(args.long0, args.long1, user);
            }
            else if (type == "gettavernwallmessages")
            {
                return app.galaxyManager.portOps.GetTavernWallMessages(args.long0, args.long1, args.int2, user);
            }
            else if (type == "playerwinsorlosesmoney")
            {
                return app.galaxyManager.portOps.PlayerWinsOrLosesMoney(args.long0, args.long1, args.long2, args.string3, user, args.Identity);
            }
            else if (type == "casinocommand")
            {
                return app.galaxyManager.portOps.CasinoCommand(args.long0, args.long1, args.int2, args.string3, args.string4 == "_E_" ? "" : args.string4, args.string5 == "_E_" ? "" : args.string5, args.string6 == "_E_" ? "" : args.string6, args.string7 == "_E_" ? "" : args.string7, args.string8 == "_E_" ? "" : args.string8, user);
            }
            else if (type == "grantcommission")
            {
                return app.galaxyManager.portOps.GrantCommission(args.long0, user);
            }
            else if (type == "takeloan")
            {
                return app.galaxyManager.portOps.TakeLoan(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "repayloan")
            {
                return app.galaxyManager.portOps.RepayLoan(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "getrepoitems")
            {
                return JsonConvert.SerializeObject(app.galaxyManager.portOps.GetRepoItems(args.long0));
            }
            else if (type == "buyrepoitem")
            {
                // galaxyID, shipID, sectorNumber, portID, itemKey, amountToBuy.
                // A seventh legacy price argument is tolerated but ignored.
                return app.galaxyManager.portOps.BuyRepoItem(args.long0, args.long1, args.int2, args.long3, args.string4, args.int5, user, args.Identity);
            }
            else if (type == "sellartifact")
            {
                // galaxyID, shipID, sectorNumber, portID, inventoryID
                return app.galaxyManager.portOps.SellArtifact(args.long0, args.long1, args.int2, args.long3, args.long4, user, args.Identity);
            }
            else if (type == "getartifactexchangeinventory")
            {
                // galaxyID, shipID
                return app.galaxyManager.portOps.GetArtifactExchangeInventory(args.long0, args.long1, user);
            }
            else if (type == "getitemrecoveries")
            {
                return app.galaxyManager.portOps.GetItemRecoveries(args.long0, args.long1, user);
            }
            else if (type == "purchaseitemrecovery")
            {
                return app.galaxyManager.portOps.PurchaseItemRecovery(args.long0, args.long1, args.long2, user, args.Identity);
            }
            else if (type == "voidmarketgetdata")
            {
                return app.galaxyManager.voidMarketOps.GetMarketData(args.long0, args.long1, args.int2, user);
            }
            else if (type == "voidmarketcreatelisting")
            {
                // galaxyID, shipID, sectorNumber, inventoryID, quantity, price
                return app.galaxyManager.voidMarketOps.CreateListing(args.long0, args.long1, args.int2, args.long3, args.int4, args.long5, user, args.Identity);
            }
            else if (type == "voidmarketpurchaselisting")
            {
                // galaxyID, shipID, sectorNumber, listingID
                return app.galaxyManager.voidMarketOps.PurchaseListing(args.long0, args.long1, args.int2, args.long3, user, args.Identity);
            }
            else if (type == "voidmarketcollectpayouts")
            {
                // galaxyID, shipID, sectorNumber
                return app.galaxyManager.voidMarketOps.CollectPayouts(args.long0, args.long1, args.int2, user, args.Identity);
            }
            else if (type == "voidmarketleavetip")
            {
                // galaxyID, shipID, sectorNumber, message, isAnonymous
                return app.galaxyManager.voidMarketOps.LeaveTip(args.long0, args.long1, args.int2, args.string3, args.int4 == 1, user, args.Identity);
            }
            else if (type == "pvecontractgetdata")
            {
                // galaxyID, shipID, portID
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                Ship ship = player?.GetShip(args.long1);
                if (player != null) return app.galaxyManager.pveContractService.GetContractData(args.long0, player, ship, args.long2);
            }
            else if (type == "pvecontractaccept")
            {
                // galaxyID, shipID, contractID
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                Ship ship = player?.GetShip(args.long1);
                if (player != null) return app.galaxyManager.pveContractService.AcceptContract(args.long0, player, ship, args.long2, args.Identity);
            }
            else if (type == "pvecontractclaim")
            {
                // galaxyID, shipID, contractID
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                Ship ship = player?.GetShip(args.long1);
                if (player != null && ship != null && ship.owningPlayerID == player.playerID) return app.galaxyManager.pveContractService.ClaimContract(args.long0, player, ship, args.long2, args.Identity);
            }
            else if (type == "pvecontractcancel")
            {
                // galaxyID, shipID, contractID
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);
                Ship ship = player?.GetShip(args.long1);
                if (player != null) return app.galaxyManager.pveContractService.CancelContract(args.long0, player, ship, args.long2, args.Identity);
            }
            else if (type == "getportforsector")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);

                if (player != null)
                {
                    Ship ship = player.CurrentShip;

                    Sector sector = app.galaxyManager.sectorOps.GetSector(args.long0, args.int1);

                    if (sector != null && (ship.Location.IsInCore && ship.currentSectorNumber == sector.sectorNumber))
                    {
                        if (sector.port != null)
                        {
                            Port port = sector.port;

                            if (port.owningPlayerID == player.playerID)
                            {
                                return JsonConvert.SerializeObject(port);
                            }
                            else
                            {
                                port.CleanHiddenData(ship.currentPortID == port.portID);

                                return JsonConvert.SerializeObject(port);
                            }
                        }
                    }
                }
            }

            return null;
        }

        public String DoPlanetCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "movecolonistsonplanet")
            {
                return app.galaxyManager.planetOps.MoveColonistsOnPlanet(args.long0, args.long1, args.int2, args.long3, args.string4, args.string5, args.int6, user, args.Identity);
            }
            else if (type == "toggletractorbeam")
            {
                return app.galaxyManager.planetOps.ToggleTractorBeam(args.long0, args.int1, args.long2, args.string3, user);
            }
            else if (type == "movegoodsonplanet")
            {
                return app.galaxyManager.planetOps.MoveGoodsOnPlanet(args.long0, args.long1, args.int2, args.long3, args.string4, args.string5, args.int6, user, args.Identity);
            }
            else if (type == "transfercredits")
            {
                return app.galaxyManager.planetOps.TransferCredits(args.long0, args.long1, args.int2, args.long3, args.string4, args.string5, args.long6, user, args.Identity);
            }
            else if (type == "upgradecitadel")
            {
                return app.galaxyManager.planetOps.UpgradeCitadel(args.long0, args.int1, args.long2, user);
            }
            else if (type == "rushcitadel")
            {
                return app.galaxyManager.planetOps.RushCitadel(args.long0, args.int1, args.long2, user, args.Identity);
            }
            else if (type == "moveplanetandshipsonplanet")
            {
                return app.galaxyManager.planetOps.MovePlanetAndShipsOnPlanet(args.long0, args.int1, args.int2, args.int3, args.int4, args.int5, user, args.Identity);
            }
            else if (type == "setcombatcomputerpct")
            {
                return app.galaxyManager.planetOps.SetCombatComputerPct(args.long0, args.int1, args.long2, args.int3, user);
            }
            else if (type == "setfighterproductionenabled")
            {
                return app.galaxyManager.planetOps.SetFighterProductionEnabled(args.long0, args.int1, args.long2, args.int3 == 1, user);
            }
            else if (type == "setmedicalpopulationcontrol")
            {
                return app.galaxyManager.planetOps.SetMedicalPopulationControlEnabled(args.long0, args.int1, args.long2, args.int3 == 1, user);
            }
            else if (type == "setioncannonmode")
            {
                return app.galaxyManager.planetOps.SetIonCannonMode(args.long0, args.int1, args.long2, args.int3, args.int4, user);
            }
            else if (type == "saveplanetclaim")
            {
                return app.galaxyManager.planetOps.SavePlanetClaim(args.long0, args.int1, args.long2, args.int3 == 1, args.int4 == 1, user);
            }
            else if (type == "getplanetclasses")
            {
                return JsonConvert.SerializeObject(app.galaxyManager.planetOps.GetPlanetClasses(args.long0));
            }
            else if (type == "getplanetswithcitadelinrange")
            {
                return app.galaxyManager.planetOps.GetPlanetsWithCitadelInRange(args.long0, args.int1, user);
            }
            else if (type == "attackcolonists")
            {
                return app.galaxyManager.planetOps.AttackColonists(args.long0, args.long1, args.int2, args.long3, args.int4, user);
            }
            else if (type == "deployredmatterdevice")
            {
                return app.galaxyManager.planetOps.DeployRedMatterDevice(args.long0, args.long1, args.int2, args.long3, args.long4, user);
            }
            else if (type == "deactivateredmatterdevice")
            {
                return app.galaxyManager.planetOps.DeactivateRedMatterDevice(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "setcitadelpassword")
            {
                return app.galaxyManager.planetOps.SetCitadelPassword(args.long0, args.long1, args.int2, args.long3, args.string4, user);
            }
            else if (type == "validatecitadelpassword")
            {
                return app.galaxyManager.planetOps.ValidateCitadelPassword(args.long0, args.long1, args.int2, args.long3, args.string4, user);
            }
            else if (type == "renameplanet")
            {
                return app.galaxyManager.planetOps.RenamePlanet(args.long0, args.long1, args.int2, args.long3, args.string4, user);
            }
            else if (type == "settradeagreementdetails")
            {
                int fuelBuyWeight = 100;
                int organicsBuyWeight = 100;
                int equipmentBuyWeight = 100;
                bool importAllocationIsPercentage = false;
                string importAllocation = args.string8;

                if (importAllocation != null && importAllocation.StartsWith("PCT:", StringComparison.OrdinalIgnoreCase))
                {
                    importAllocationIsPercentage = true;
                    importAllocation = importAllocation.Substring(4);
                }

                if (importAllocation != null)
                {
                    string[] arr = importAllocation.Split(',');
                    if (arr.Length >= 3)
                    {
                        int.TryParse(arr[0], out fuelBuyWeight);
                        int.TryParse(arr[1], out organicsBuyWeight);
                        int.TryParse(arr[2], out equipmentBuyWeight);
                    }
                }

                return app.galaxyManager.planetOps.SetTradeAgreementDetails(args.long0, args.long1, args.int2, args.long3, args.int4, args.int5, args.int6, args.int7 == 1, fuelBuyWeight, organicsBuyWeight, equipmentBuyWeight, user, args.Identity, importAllocationIsPercentage);
            }
            else if (type == "entercitadel")
            {
                return app.galaxyManager.planetOps.EnterCitadel(args.long0, args.long1, args.int2, args.long3, user);
            }
            else if (type == "getplanetfromsector")
            {
                Player player = app.galaxyManager.playerOps.GetPlayerFromUser(args.long0, user);

                if (player != null)
                {
                    Ship ship = player.CurrentShip;
                    app.galaxyManager.shipOps.LoadInventoryForShip(ship);

                    Sector sector = app.galaxyManager.sectorOps.GetSector(args.long0, args.int1);

                    if (sector != null && (ship.Location.IsInCore && ship.currentSectorNumber == sector.sectorNumber))
                    {
                        Planet planet = sector.GetPlanet(args.long2);

                        if (planet != null)
                        {
                            planet = (Planet)planet.Clone();

                            bool isTerra = planet.sectorNumber == 1 && planet.planetName == "TERRA";
                            bool isOwner = planet.owningPlayerID == player.playerID
                                || (planet.owningCorporationID > 0 && planet.owningCorporationID == player.corporationID);

                            if (isTerra || isOwner)
                            {
                                return JsonConvert.SerializeObject(planet);
                            }
                            else
                            {
                                planet.CleanHiddenData(ship.currentPlanetID == planet.planetID, ship.HasPlanetScanner);

                                return JsonConvert.SerializeObject(planet);
                            }
                        }
                    }
                }
            }
            else if (type == "transferinventorybetweenshipandplanet")
            {
                return app.galaxyManager.planetOps.TransferInventoryBetweenShipAndPlanet(args.long0, args.long1, args.int2, args.long3, args.string4, args.int5, args.int6 == 1, user, args.Identity, args.long7);
            }

            return null;
        }

        public String DoCommunicationCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "sendemail")
            {
                return app.galaxyManager.communicationsOps.SendEmail(args.long0, args.string1, args.string2, args.string3, args.string4, user);
            }
            else if (type == "deleteemail")
            {
                return app.galaxyManager.communicationsOps.DeleteEmail(args.long0, args.long1, user);
            }
            else if (type == "getemailforplayer")
            {
                List<Email> emails = app.galaxyManager.communicationsOps.GetEmailForPlayer(args.long0, user);

                foreach (Email email in emails)
                {
                    email.PrepareForSerialization(); // safe because out of database
                }

                return JsonConvert.SerializeObject(emails);
            }
            else if (type == "setemailopenstatus")
            {
                return app.galaxyManager.communicationsOps.SetEmailOpenStatus(args.long0, args.long1, args.int2 == 1, user);
            }
            else if (type == "sendchatmessage")
            {
                return app.galaxyManager.communicationsOps.SendChatMessage(args.long0, args.long1, args.long2, args.string3, user);
            }
            else if (type == "getchatmessages")
            {
                List<ChatMessage> msgs = app.galaxyManager.communicationsOps.GetChatMessages(args.long0, args.long1, user);

                List<ChatMessage> clonedMsgs = new List<ChatMessage>();

                foreach (ChatMessage msg in msgs)
                {
                    ChatMessage cm = (ChatMessage)msg.Clone();
                    cm.PrepareForSerialization();
                    clonedMsgs.Add(cm);
                }

                return JsonConvert.SerializeObject(clonedMsgs);
            }
            else if (type == "sendhail")
            {
                return app.galaxyManager.communicationsOps.SendHail(args.long0, args.long1, args.long2, args.string3, user);
            }
            else if (type == "playerhasunreademail")
            {
                return app.galaxyManager.communicationsOps.PlayerHasUnreadEmail(args.long0, user);
            }

            return null;
        }

        public String DoAlienCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "getalienclasses")
            {
                return JsonConvert.SerializeObject(app.galaxyManager.alienOps.GetAlienClasses(args.long0));
            }
            else if (type == "alienshipswarpedaway")
            {
                return app.galaxyManager.alienOps.AlienShipsWarpedAway(args.long0, args.int1, args.string2, user);
            }
            else if (type == "alientradegoodpurchased")
            {
                return app.galaxyManager.alienOps.AlienTradeGoodPurchased(args.long0, args.int1, args.long2, user, args.Identity);
            }

            return null;
        }

        public String DoQuestCommand(String type, CommandArgs args, SectorumUser user)
        {
            if (type == "getquestsforplayer")
            {
                return app.galaxyManager.questManager.GetQuestsForPlayer(args.long0, args.long1, user, true);
            }
            else if (type == "deletequestbyid")
            {
                return app.galaxyManager.questManager.DeleteQuestByID(args.long0, args.long1, args.int2, user);
            }
            else if (type == "assignnewquest")
            {
                return app.galaxyManager.questManager.AssignNewQuest(args.long0, args.long1, args.string2, user);
            }
            else if (type == "evaluatequests")
            {
                return app.galaxyManager.questManager.EvaluateQuests(args.long0, args.long1, user);
            }
            else if (type == "rewardquest")
            {
                return app.galaxyManager.questManager.RewardQuest(args.long0, args.long1, user, args.Identity);
            }
            else if (type == "acceptquest")
            {
                return app.galaxyManager.questManager.AcceptQuest(args.long0, args.long1, user);
            }
            else if (type == "updatequestdata")
            {
                return app.galaxyManager.questManager.UpdateQuestData(args.long0, args.long1, args.string2, user);
            }

            return null;
        }

        /*******************************************************
         * UTILS
         ******************************************************/

        private SectorumUser GetUserForGUID(String guid)
        {
            var session = app.GetSession(guid);

            if (session != null)
            {
                if (session.ContainsKey("user"))
                {
                    return session["user"];
                }
                else
                {
                    // see if we can get user from DB using the guid
                    SectorumUser user = app.securityManager.GetUser(null, null, guid);

                    if (user != null)
                    {
                        if ((DateTime.Now - user.lastLoginDate).Days < app.SessionTokenTimeout)
                        {
                            session["guid"] = user.sessionGUID;
                            session["last.updated"] = DateTime.Now;
                            session["user"] = user;

                            return user;
                        }
                        else
                        {
                            return null;
                        }
                    }
                    else
                    {
                        return null;
                    }
                }
            }

            return null;
        }

        private bool ValidateSession(String guid)
        {
            return app.securityManager.ValidateGuid(guid);
        }

        private bool ValidateAdmin(String guid)
        {
            return app.securityManager.ValidateAdmin(guid);
        }

        /// <summary>
        /// Public contact form endpoint - validates reCAPTCHA v3 and sends contact email
        /// </summary>
        [HttpPost]
        [Route("server/Contact")]
        public async Task<IHttpActionResult> Contact()
        {
            try
            {
                string data = await GetRawPostData();
                dynamic request = JsonConvert.DeserializeObject(data);

                string name = request?.name;
                string email = request?.email;
                string message = request?.message;
                string recaptchaToken = request?.recaptchaToken;
                string website = request?.website;
                long formLoadedAtMs = (long)(request?.formLoadedAt ?? 0L);

                // Honeypot: reject if filled, generic error, log only
                if (!string.IsNullOrWhiteSpace(website))
                {
                    SectorumApp.Instance.logToDisk("CONTACT FORM: Rejected (honeypot filled)");
                    return Json(new { success = false, error = "An error occurred. Please try again." });
                }

                // Reject submissions faster than 4 seconds
                if (formLoadedAtMs <= 0)
                {
                    SectorumApp.Instance.logToDisk("CONTACT FORM: Rejected (missing formLoadedAt)");
                    return Json(new { success = false, error = "An error occurred. Please try again." });
                }
                var loadedAt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(formLoadedAtMs);
                double elapsedMs = (DateTime.UtcNow - loadedAt).TotalMilliseconds;
                if (elapsedMs < 4000)
                {
                    SectorumApp.Instance.logToDisk($"CONTACT FORM: Rejected (submission too fast: {elapsedMs:F0}ms)");
                    return Json(new { success = false, error = "An error occurred. Please try again." });
                }

                const string genericError = "An error occurred. Please try again later.";

                // Validate required fields
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(message))
                {
                    SectorumApp.Instance.logToDisk("CONTACT FORM: Rejected (missing required fields)");
                    return Json(new { success = false, error = genericError });
                }

                name = ValidateAndNormalizeContactName(name);
                if (name == null)
                {
                    SectorumApp.Instance.logToDisk("CONTACT FORM: Rejected (invalid name - gibberish detected)");
                    return Json(new { success = false, error = genericError });
                }

                // Validate message isn't gibberish
                if (IsGibberishText(message))
                {
                    SectorumApp.Instance.logToDisk("CONTACT FORM: Rejected (message appears to be gibberish)");
                    return Json(new { success = false, error = genericError });
                }

                if (string.IsNullOrWhiteSpace(recaptchaToken))
                {
                    SectorumApp.Instance.logToDisk("CONTACT FORM: Rejected (missing recaptcha token)");
                    return Json(new { success = false, error = genericError });
                }

                // Verify reCAPTCHA
                bool captchaValid = await VerifyRecaptcha(recaptchaToken);
                if (!captchaValid)
                {
                    return Json(new { success = false, error = genericError });
                }

                // Send email
                bool emailSent = EmailService.SendContactFormEmail(name, email, message);
                if (!emailSent)
                {
                    SectorumApp.Instance.logToDisk($"CONTACT FORM: Email send failed for {email}");
                    return Json(new { success = false, error = genericError });
                }

                SectorumApp.Instance.logToDisk($"CONTACT FORM: Message received from {name} ({email})");
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"CONTACT FORM ERROR: {ex.Message}");
                return Json(new { success = false, error = "An error occurred. Please try again later." });
            }
        }

        /// <summary>
        /// Validates and normalizes the contact form name. Returns null if invalid.
        /// Rejects: too long, no letters, or gibberish (6+ consecutive consonants, unnatural mixed case, very low vowel ratio).
        /// Logic aligned with PHP is_gibberish: consonants include y; mixed case &gt;30% upper when letters&gt;10; vowel/consonant &lt;0.2 when consonants&gt;5.
        /// </summary>
        private static string ValidateAndNormalizeContactName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            if (name.Length > 100) return null;
            if (!name.Any(char.IsLetter)) return null;

            const string consonants = "bcdfghjklmnpqrstvwxyz";
            const string vowels = "aeiou";

            // 6+ consecutive consonants (include y)
            int run = 0;
            foreach (char c in name.ToLowerInvariant())
            {
                if (consonants.IndexOf(c) >= 0) { run++; if (run >= 6) return null; }
                else run = 0;
            }

            // Unnatural mixed case: both upper and lower present, total letters > 10, and >30% uppercase
            int upper = name.Count(char.IsUpper);
            int lower = name.Count(c => char.IsLetter(c) && char.IsLower(c));
            int totalLetters = upper + lower;
            if (upper > 0 && lower > 0 && totalLetters > 10 && (upper / (double)totalLetters) > 0.3) return null;

            // Very low vowel ratio: consonants > 5 and vowel/consonant < 0.2
            int vowelCount = name.Count(c => vowels.IndexOf(char.ToLowerInvariant(c)) >= 0);
            int consonantCount = name.Count(c => consonants.IndexOf(char.ToLowerInvariant(c)) >= 0);
            if (consonantCount > 5 && (vowelCount / (double)Math.Max(consonantCount, 1)) < 0.2) return null;

            return name;
        }

        /// <summary>
        /// Checks if text appears to be gibberish/random characters.
        /// Detects: 5+ consecutive consonants, very low vowel ratio, unnatural mixed case.
        /// Returns true if text appears to be gibberish.
        /// </summary>
        private static bool IsGibberishText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            // Extract just letters for analysis
            string letters = new string(text.Where(char.IsLetter).ToArray());
            if (letters.Length < 8) return false; // Too short to reliably detect

            const string consonants = "bcdfghjklmnpqrstvwxyz";
            const string vowels = "aeiou";

            string lower = letters.ToLowerInvariant();

            // Check for 5+ consecutive consonants anywhere in the text
            int maxRun = 0;
            int run = 0;
            foreach (char c in lower)
            {
                if (consonants.IndexOf(c) >= 0)
                {
                    run++;
                    if (run > maxRun) maxRun = run;
                }
                else
                {
                    run = 0;
                }
            }
            if (maxRun >= 5) return true;

            // Check vowel ratio - natural text typically has 35-45% vowels
            int vowelCount = lower.Count(c => vowels.IndexOf(c) >= 0);
            int consonantCount = lower.Count(c => consonants.IndexOf(c) >= 0);
            double vowelRatio = vowelCount / (double)Math.Max(letters.Length, 1);

            // Very low vowel ratio indicates gibberish
            if (vowelRatio < 0.15 && consonantCount > 8) return true;

            // Check for unnatural mixed case pattern (randomized case)
            int upperCount = letters.Count(char.IsUpper);
            int lowerCount = letters.Count(char.IsLower);
            if (upperCount > 0 && lowerCount > 0 && letters.Length > 12)
            {
                double upperRatio = upperCount / (double)letters.Length;
                // Natural text is mostly lowercase (90%+) or has consistent capitalization
                // Random case typically has 20-50% uppercase scattered throughout
                if (upperRatio > 0.2 && upperRatio < 0.8) return true;
            }

            return false;
        }

        /// <summary>
        /// Verify reCAPTCHA Enterprise token by creating an assessment via REST API
        /// </summary>
        private async Task<bool> VerifyRecaptcha(string token)
{
    try
    {
        string projectId = ConfigurationManager.AppSettings["RecaptchaProjectId"];
        string siteKey = ConfigurationManager.AppSettings["RecaptchaSiteKey"];
        string apiKey = ConfigurationManager.AppSettings["RecaptchaApiKey"];
        
        if (string.IsNullOrEmpty(projectId) || string.IsNullOrEmpty(siteKey) || string.IsNullOrEmpty(apiKey))
        {
            SectorumApp.Instance.logToDisk("RECAPTCHA: Enterprise not configured (missing project ID, site key, or API key)");
            return false;
        }

        SectorumApp.Instance.logToDisk($"[reCAPTCHA] Creating assessment for project={projectId}");

        using (var client = new HttpClient())
        {
            // Build the assessment request body
            var requestBody = new
            {
                @event = new
                {
                    token = token,
                    siteKey = siteKey
                }
            };

            string jsonBody = JsonConvert.SerializeObject(requestBody);
            var content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");

            // Call the reCAPTCHA Enterprise API
            string url = $"https://recaptchaenterprise.googleapis.com/v1/projects/{projectId}/assessments?key={apiKey}";
            var response = await client.PostAsync(url, content);
            var responseString = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                SectorumApp.Instance.logToDisk($"RECAPTCHA API ERROR: {responseString}");
                return false;
            }

            dynamic jsonResponse = JsonConvert.DeserializeObject(responseString);

            // Check if token is valid
            bool valid = jsonResponse?.tokenProperties?.valid ?? false;
            if (!valid)
            {
                string reason = jsonResponse?.tokenProperties?.invalidReason ?? "UNKNOWN";
                SectorumApp.Instance.logToDisk($"RECAPTCHA: Invalid token - {reason}");
                return false;
            }

            // Verify action
            string action = jsonResponse?.tokenProperties?.action ?? "";
            if (action != "submit")
            {
                SectorumApp.Instance.logToDisk($"RECAPTCHA: Invalid action - {action}");
                return false;
            }

            // Get the score
            float score = (float)(jsonResponse?.riskAnalysis?.score ?? 0.0);
            SectorumApp.Instance.logToDisk($"[reCAPTCHA] SUCCESS - score: {score} for action: {action}");

            if (score < 0.6f)
            {
                SectorumApp.Instance.logToDisk($"RECAPTCHA: Low score - {score}");
                return false;
            }

            return true;
        }
    }
    catch (Exception ex)
    {
        SectorumApp.Instance.logToDisk($"RECAPTCHA ERROR: {ex.Message}");
        return false;
    }
}
        private async Task<String> GetRawPostData()
        {
            return await this.Request.Content.ReadAsStringAsync();
        }

        private void LogError(Exception ex, SectorumUser user, System.Web.HttpRequest request)
        {
            SectorumService svc = new SectorumService();          
			
            String args = "";
            String url = request != null && request.Url != null ? request.Url.AbsoluteUri : "UNKNOWN_OR_BACKGROUND";

            string ip = request != null ? request.UserHostAddress : "UNKNOWN_IP";
            url = $"[{ip}] {url}";

            svc.LogError(0, user != null ? user.userID : 0, 0, url, args, ex.Message, ex.StackTrace);
        }
    }
}
