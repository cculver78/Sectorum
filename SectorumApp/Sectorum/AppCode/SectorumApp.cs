using Sectorum;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web;
using System.Configuration;
using Sectorum.Services;
using Sectorum.Models;
using System.Data;

namespace Sectorum
{
    public class SectorumApp
    {
        private static SectorumApp _instance;
        private static Object _lockObj = "";

        public SecurityManager securityManager;
        public GalaxyManager galaxyManager;
        public PaymentService paymentService;

        public Dictionary<String, Dictionary<String, dynamic>> sessions = new Dictionary<String, Dictionary<String, dynamic>>();

        public DateTime lastHousekeepingCheck = DateTime.Parse("1/1/2000");
        public int housekeepingCheckInterval = 5;
        public DateTime initDate = DateTime.MaxValue;
        public int housekeepingRunCount = 0;

        public Dictionary<String, String> properties = null;

        private SectorumApp()
        {            
        }

        public static SectorumApp Instance
        {
            get
            {
                if (_instance != null)
                {
                    return _instance;
                }

                lock (_lockObj)
                {
                    if (_instance != null)
                    {
                        return _instance;
                    }

                    lock (_lockObj)
                    {
                        _instance = new SectorumApp();
                        _instance.securityManager = new SecurityManager();
                        _instance.galaxyManager = new GalaxyManager();
                        _instance.paymentService = new PaymentService();

                        _instance.galaxyManager.galaxyOps.GetGalaxies();

                        _instance.InitHousekeepingProcess();
                        _instance.DoHousekeepingCheck();                        


                        _instance.galaxyManager.galaxyOps.LoadRedMatterPlanets();

                        // AUTO-FIX: Set all legacy users to active if they are 0/null, since we started enforcing this check
                        // We do this once on startup to ensure no one is accidentally banned by the new logic.
                        // Future bans will explicitly set it to 0, but we assume everyone existing is active.
                        // We check if we need to run this to avoid overhead, or just run it blindly as it's cheap.
                         Sectorum.Database.DatabaseHelper db = new Sectorum.Database.DatabaseHelper();
                         db.ExecuteNonQuery("UPDATE SectorumUser SET Active = 1 WHERE Active IS NULL OR Active = 0");
                         db.ExecuteNonQuery("UPDATE Player SET Active = 1 WHERE Active IS NULL OR Active = 0");
                         _instance.galaxyManager.galaxyOps.MigrateExistingGalaxiesHostileSettings();

                        _instance.initDate = DateTime.Now;
                    }
                }

                return _instance;
            }
        }

        public bool Initialized
        {
            get
            {
                return lastHousekeepingCheck > DateTime.Parse("1/1/2000");
            }
        }

        public string dataDirectory
        {
            get
            {
                string dd = ConfigurationManager.AppSettings["DataDirectory"];
                if (!dd.EndsWith(Path.DirectorySeparatorChar.ToString()))
                {
                    dd += Path.DirectorySeparatorChar;
                }

                return dd;
            }
        }

        /// <summary>
        /// Get a property from the config file with a default value
        /// </summary>
        public string GetProperty(string key, string defaultValue = "")
        {
            string value = ConfigurationManager.AppSettings[key];
            return !string.IsNullOrEmpty(value) ? value : defaultValue;
        }

        public void logToDisk(String msg)
        {
            try
            {
                string logsDir = Path.Combine(dataDirectory, "Logs");
                DirectoryInfo di = new DirectoryInfo(logsDir);
                if (!di.Exists)
                {
                    di.Create();
                }

                DateTime dt = DateTime.Now;
                string logFile = Path.Combine(logsDir, "log_" + dt.Month + "_" + dt.Day + "_" + dt.Year + ".txt");

                FileInfo fi = new FileInfo(logFile);
                if (!fi.Exists)
                {
                    fi.Create();
                }

                File.AppendAllText(fi.FullName, "\n" + DateTime.Now.ToString() + ": " + msg);
            }
            catch (Exception)
            {
                // not much to do here! we failed logging the error logging
            }
        }

        public String getTodaysLogs()
        {
            string logsDir = Path.Combine(dataDirectory, "Logs");
            DirectoryInfo di = new DirectoryInfo(logsDir);
            if (!di.Exists)
            {
                di.Create();
            }

            DateTime dt = DateTime.Now;
            string logFile = Path.Combine(logsDir, "log_" + dt.Month + "_" + dt.Day + "_" + dt.Year + ".txt");

            FileInfo fi = new FileInfo(logFile);
            if (!fi.Exists)
            {
                fi.Create();
            }

            return File.ReadAllText(logFile);
        }

        public void logFeedback(String fb)
        {
            string feedbackDir = Path.Combine(dataDirectory, "Feedback");
            DirectoryInfo di = new DirectoryInfo(feedbackDir);
            if (!di.Exists)
            {
                di.Create();
            }

            String nowStr = DateTime.Now.ToString("MM_dd_yyyy_HH_mm_ss");
            string feedbackFile = Path.Combine(feedbackDir, nowStr + ".txt");

            File.WriteAllText(feedbackFile, fb);
            
        }

        public String DatabaseUser
        {
            get
            {
                return ConfigurationManager.AppSettings["DatabaseUser"];
            }
        }

        public String DatabaseServer
        {
            get
            {
                return ConfigurationManager.AppSettings["DatabaseServer"];
            }
        }

        public String DatabaseName
        {
            get
            {
                return ConfigurationManager.AppSettings["DatabaseName"];
            }
        }

        public String ServerVersion
        {
            get
            {
                return ConfigurationManager.AppSettings["ServerVersion"] != null ? ConfigurationManager.AppSettings["ServerVersion"] : "0.0.0";
            }
        }

        public String DatabasePassword
        {
            get
            {
                return ConfigurationManager.AppSettings["DatabasePassword"];
            }
        }

        public String StripeSecretKey
        {
            get
            {
                if (properties != null && properties.ContainsKey("Stripe_SecretKey") && !string.IsNullOrWhiteSpace(properties["Stripe_SecretKey"]))
                {
                    return properties["Stripe_SecretKey"];
                }
                return ConfigurationManager.AppSettings["StripeSecretKey"];
            }
        }

        public String StripeWebhookSecret
        {
            get
            {
                if (properties != null && properties.ContainsKey("Stripe_WebhookSecret") && !string.IsNullOrWhiteSpace(properties["Stripe_WebhookSecret"]))
                {
                    return properties["Stripe_WebhookSecret"];
                }
                return ConfigurationManager.AppSettings["StripeWebhookSecret"];
            }
        }

        public int SessionTokenTimeout
        {
            get
            {
                int days = 30;

                int.TryParse(ConfigurationManager.AppSettings["SessionTokenTimeout"], out days);

                if (days <= 0)
                {
                    days = 30;
                }

                return days;
            }
        }

        public Dictionary<String, dynamic> GetSession(String guid)
        {
            if (sessions == null)
            {
                sessions = new Dictionary<string, Dictionary<string, dynamic>>();
            }

            if (sessions.ContainsKey(guid))
            {
                return sessions[guid];
            }
            else
            {
                if (sessions == null)
                {
                    sessions = new Dictionary<string, Dictionary<string, dynamic>>();
                }

                sessions[guid] = new Dictionary<String, dynamic>();
                return sessions[guid];
            }
        }

        public void InitHousekeepingProcess()
        {
            if (lastHousekeepingCheck == DateTime.MinValue || lastHousekeepingCheck == DateTime.Parse("1/1/2000"))
            {
                lastHousekeepingCheck = DateTime.Now;
                housekeepingRunCount = 0;
            }
        }

        public void DoHousekeepingCheck()
        {
            TimeSpan ts = DateTime.Now - lastHousekeepingCheck;

            if (ts.TotalMinutes > housekeepingCheckInterval)
            {
                lock (_lockObj) 
                {
                    DoHousekeeping();
                }
            }
        }

        public void DoHousekeeping()
        {
            if (galaxyManager != null)
            {
                TimeSpan ts = DateTime.Now - lastHousekeepingCheck;

                if (ts.TotalMinutes > housekeepingCheckInterval)
                {                    
                    try
                    {
                        galaxyManager.GetStaticWebsiteStats(true);
                        galaxyManager.messenger.ClearExpiredMessages();
                        galaxyManager.ClearExpiredSectors();
                        galaxyManager.ClearExpiredPlayers();
                        galaxyManager.ClearStagnantDockedShips();
                        LogoMigrationService.ProcessPendingLogoFileCopies();
                        galaxyManager.ClearExpiredLogos();
                        galaxyManager.ClearExpiredPlayerPictures();
                        Services.ThrottlingService.Cleanup();

                        if (housekeepingRunCount % 12 == 0)
                        {
                            Services.EconomicLedgerService.CleanupExpiredRecords(new Database.DatabaseHelper());
                        }

                        if (housekeepingRunCount > 0 && housekeepingRunCount % 5 == 0) // about every 25 minutes or so
                        {
                            galaxyManager.UpdatePlayerAchievements();
                            galaxyManager.UpdateGameStats();
                        }
                    }
                    catch (Exception ex)
                    {
                        SectorumService svc = new SectorumService();
                        svc.LogError(0, 0, 0, "HOUSEKEEPING", "", ex.Message, ex.StackTrace);
                    }

                    lastHousekeepingCheck = DateTime.Now;
                    housekeepingRunCount++;
                }
            }
        }

        public Random GetRandom()
        {
            return new Random(Guid.NewGuid().GetHashCode());
        }

        public String GetStringProperty(String key, String defaultValue = "")
        {
            if (properties == null)
            {
                galaxyManager.serverOps.GetServerProperties();
            }

            if (properties.ContainsKey(key))
            {
                return properties[key];
            }
            else
            {
                return defaultValue;
            }
        }

        public int GetIntProperty(String key, int defaultValue = 0)
        {
            if (properties == null)
            {
                galaxyManager.serverOps.GetServerProperties();

            }

            if (properties.ContainsKey(key))
            {
                return int.Parse(properties[key]);
            }
            else
            {
                return defaultValue;
            }
        }

        public double GetDoubleProperty(String key, double defaultValue = 0.0)
        {
            if (properties == null)
            {
                galaxyManager.serverOps.GetServerProperties();
            }

            if (properties.ContainsKey(key))
            {
                return double.Parse(properties[key]);
            }
            else
            {
                return defaultValue;
            }
        }

        public DateTime GetNextTickDate()
        {
            try
            {
                String file = dataDirectory + "next_tick.txt";
                if (File.Exists(file))
                {
                    String content = File.ReadAllText(file).Trim();
                    DateTime dt;
                    if (DateTime.TryParse(content, out dt))
                    {
                        return dt;
                    }
                }
            }
            catch (Exception)
            {
                // ignore
            }

            return DateTime.MinValue;
        }
    }
}
