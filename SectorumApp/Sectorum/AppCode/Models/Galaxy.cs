using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Web;
using Sectorum.Models;
using static System.Collections.Specialized.BitVector32;

namespace Sectorum.Models
{
    public class Galaxy : Entity, ICloneable
    {
        static String GALAXY_DEFAULTS = null;

        public long galaxyID = 0;
        public String galaxyName = "";        
        public bool bigBangComplete = false;
        public int cols = 0;
        public int rows = 0;
        public int maxRings = 0;
        public int maxAchievements = 0;
        public bool readyForJoin = false;       
        public int seed = 0;
        public int dataVersion = 1; // this lets the player know if they have to update their local galaxy data
        public double age = 0.0;
        public String version = "1.0";
        public bool locked = false; // locked to new logins
        public bool closed = false; // galaxy closed / everyone is kicked out
        public bool gameOver = false; // the victory conditions for this galaxy have been met
        public String alertMessage = "";
        public String gameStats = "";

        [JsonIgnore]
        public DateTime lastExturnStarted = DateTime.Parse("01/01/2000 12:00 AM");

        [JsonIgnore]
        public DateTime lastExturnCompleted = DateTime.Parse("01/01/2000 12:00 AM");

        public bool exturnWarningActive = false;

        public bool privateGame = false;
        public String description = "";
        public int eliminationMode = Constants.ELIMINATION_MODE_STANDARD;

        [JsonIgnore]
        public String password = "";

        [JsonIgnore]
        public long ownerUserID = 0;
        public string ownerUsername = "";
        public bool isPrivateHosted = false;
        [JsonIgnore]
        public string privateHostedStatus = "";
        public bool lockedForBilling = false;
        [JsonIgnore]
        public string hostedPlanKey = "";
        [JsonIgnore]
        public DateTime? hostedCreatedDate = null;
        [JsonIgnore]
        public DateTime? hostedArchivedDate = null;
        public bool hostedDisplayNameApproved = true;
        [JsonIgnore]
        public string hostedModerationNote = "";


        public int centerCol = 0;
        public int centerRow = 0;

        public Dictionary<String, String> propertyTypes = new Dictionary<string, string>();
        public Dictionary<String, String> properties = new Dictionary<string, string>();

        public bool exturnRunning = false;

        // these come from updating statistics run every minute or so
        public int activePlayers = 0;
        public int totalPlayers = 0;

        public DateTime NextTickDate
        {
            get
            {
                return SectorumApp.Instance.GetNextTickDate();
            }
        }

        public Galaxy() : base()
        {
            SetDefaultProperties();
        }

        private void SetDefaultProperties()
        {
            properties = new Dictionary<string, string>();
            propertyTypes = new Dictionary<string, string>();

            string dd = SectorumApp.Instance.dataDirectory;
            string defaultsPath = dd + "galaxydefaults.txt";
            FileInfo fi = new FileInfo(defaultsPath);

            if (fi.Exists)
            {
                GALAXY_DEFAULTS = File.ReadAllText(defaultsPath);
            }
            else
            {
                GALAXY_DEFAULTS = "";
            }

            string currentPropertyType = "";

            string[] lines = GALAXY_DEFAULTS.Split('\n');

            foreach (String line in lines)
            {
                string l = line.Trim();

                if (l.Length == 0)
                {
                    continue;
                }

                if (System.Text.RegularExpressions.Regex.IsMatch(l, @"^#\s*[A-Za-z][A-Za-z0-9_-]*$"))
                {
                    currentPropertyType = l.Substring(1).Trim();
                    continue;
                }

                // Other hash-prefixed lines are comments, including disabled
                // property examples such as "# someProperty=1".
                if (l.StartsWith("#"))
                {
                    continue;
                }

                string[] arr = l.Split(new[] { '=' }, 2);

                if (arr.Length != 2 || currentPropertyType.Length == 0)
                {
                    continue;
                }

                string propName = arr[0].Trim();
                string propValue = arr[1].Trim();

                // Legacy absolute count; replaced by planetsPerGalaxyPct (% per sector at Big Bang).
                if (propName == "numberOfPlanets")
                {
                    continue;
                }

                // Roaming hostiles density defaults are mode/threat-aware and evaluated dynamically via GetDefaultAlienDensity() and GetDefaultPirateDensity() unless explicitly overridden.
                if (propName == "roamingAliensPer100Sectors" || propName == "piratesPer100Sectors")
                {
                    continue;
                }

                properties[propName] = propValue;

                String propertyTypeNames = "";

                if (propertyTypes.ContainsKey(currentPropertyType))
                {
                    propertyTypeNames = propertyTypes[currentPropertyType];
                }

                if (propertyTypeNames.Length > 0)
                {
                    propertyTypeNames += ",";
                }

                propertyTypeNames += propName;
                propertyTypes[currentPropertyType] = propertyTypeNames;
            }

            if (!properties.ContainsKey("planetsPerGalaxyPct"))
            {
                properties["planetsPerGalaxyPct"] = "1";
            }

            NormalizePlanetGalaxyPropertyMetadata();
        }

        public static Galaxy LoadGalaxy(DataRow row)
        {
            Galaxy galaxy = new Galaxy();
            galaxy.galaxyID = (long)row["GalaxyID"];
            galaxy.galaxyName = (string)row["GalaxyName"];
            galaxy.cols = (int)row["Cols"];
            galaxy.rows = (int)row["Rows"];
            galaxy.maxRings = (int)row["MaxRings"];
            galaxy.maxAchievements = (int)row["MaxAchievements"];
            galaxy.readyForJoin = (bool)row["ReadyForJoin"];
            galaxy.bigBangComplete = (bool)row["BigBangComplete"];
            galaxy.dataVersion = (int)row["DataVersion"];
            galaxy.age = (double)row["Age"];
            galaxy.lastExturnStarted = (DateTime)row["LastExturnStarted"];
            galaxy.lastExturnCompleted = (DateTime)row["LastExturnCompleted"];
            galaxy.seed = (int)row["Seed"];
            galaxy.eliminationMode = (int)row["EliminationMode"];
            galaxy.version = (String)row["Version"];
            galaxy.privateGame = (bool)row["Private"];
            galaxy.password = row["Password"] != DBNull.Value ? (string)row["Password"] : "";
            galaxy.description = (string)row["Description"];
            galaxy.locked = (bool)row["Locked"];
            galaxy.closed = (bool)row["Closed"];
            galaxy.gameOver = (bool)row["GameOver"];
            galaxy.alertMessage = (String)row["AlertMessage"];
            galaxy.gameStats = (String)row["GameStats"];

            galaxy.ownerUserID = row["OwnerUserID"] != DBNull.Value ? (long)row["OwnerUserID"] : 0;
            galaxy.isPrivateHosted = row["IsPrivateHosted"] != DBNull.Value ? (bool)row["IsPrivateHosted"] : false;
            galaxy.privateHostedStatus = row["PrivateHostedStatus"] != DBNull.Value ? (string)row["PrivateHostedStatus"] : "";
            galaxy.lockedForBilling = row["LockedForBilling"] != DBNull.Value ? (bool)row["LockedForBilling"] : false;
            galaxy.hostedPlanKey = row["HostedPlanKey"] != DBNull.Value ? (string)row["HostedPlanKey"] : "";
            galaxy.hostedCreatedDate = row["HostedCreatedDate"] != DBNull.Value ? (DateTime?)row["HostedCreatedDate"] : null;
            galaxy.hostedArchivedDate = row["HostedArchivedDate"] != DBNull.Value ? (DateTime?)row["HostedArchivedDate"] : null;
            galaxy.hostedDisplayNameApproved = row["HostedDisplayNameApproved"] != DBNull.Value ? (bool)row["HostedDisplayNameApproved"] : true;
            galaxy.hostedModerationNote = row["HostedModerationNote"] != DBNull.Value ? (string)row["HostedModerationNote"] : "";

            LoadBaseData(galaxy, row);

            return galaxy;
        }

        public static long CreateGalaxy(String name)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@GalaxyID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = 0,
            };

            DataTable dt = db.ExecuteStoredProcedure("CreateGalaxy", new Dictionary<String, dynamic>() {                
                 { "@GalaxyName", name },
                }, new List<SqlParameter>() {
                        sp1
                    });
            
            long galaxyID = (long)sp1.Value;

            Galaxy galaxy = new Galaxy(); // create a new galaxy object to get the initial properties
            galaxy.galaxyID = galaxyID;
            galaxy.MigrateLegacyPlanetGalaxyProperties();

            foreach (String propName in galaxy.properties.Keys)
            {
                if (propName == "numberOfPlanets")
                {
                    continue;
                }

                String propValue = galaxy.properties[propName];

                db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<String, dynamic>()
                {
                    { "@GalaxyID", galaxyID },
                    { "@PropName", propName },
                    { "@PropValue", propValue },
                });
            }

            return galaxyID;
        }

        public static void SaveGalaxy(Galaxy galaxy, bool saveProps = true)
        {
            db.ExecuteStoredProcedure("SaveGalaxy", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxy.galaxyID },
                { "@GalaxyName", galaxy.galaxyName },
                { "@Active", galaxy.active },
                { "@Cols", galaxy.cols },
                { "@Rows", galaxy.rows },
                { "@MaxRings", galaxy.maxRings },
                { "@MaxAchievements", galaxy.maxAchievements },
                { "@BigBangComplete", galaxy.bigBangComplete },
                { "@ReadyForJoin", galaxy.readyForJoin },
                { "@DataVersion", galaxy.dataVersion },
                { "@Age", galaxy.age },
                { "@LastExturnStarted", galaxy.lastExturnStarted },
                { "@LastExturnCompleted", galaxy.lastExturnCompleted },
                { "@Seed", galaxy.seed },
                { "@EliminationMode", galaxy.eliminationMode },
                { "@Version", galaxy.version },
                { "@Private", galaxy.privateGame },
                { "@Password", galaxy.password },
                { "@Description", galaxy.description },
                { "@Locked", galaxy.locked },
                { "@Closed", galaxy.closed },
                { "@GameOver", galaxy.gameOver },
                { "@AlertMessage", galaxy.alertMessage },
                { "@GameStats", galaxy.gameStats },
                { "@OwnerUserID", galaxy.ownerUserID == 0 ? (object)DBNull.Value : galaxy.ownerUserID },
                { "@IsPrivateHosted", galaxy.isPrivateHosted },
                { "@PrivateHostedStatus", string.IsNullOrEmpty(galaxy.privateHostedStatus) ? (object)DBNull.Value : galaxy.privateHostedStatus },
                { "@LockedForBilling", galaxy.lockedForBilling },
                { "@HostedPlanKey", string.IsNullOrEmpty(galaxy.hostedPlanKey) ? (object)DBNull.Value : galaxy.hostedPlanKey },
                { "@HostedCreatedDate", galaxy.hostedCreatedDate.HasValue ? (object)galaxy.hostedCreatedDate.Value : DBNull.Value },
                { "@HostedArchivedDate", galaxy.hostedArchivedDate.HasValue ? (object)galaxy.hostedArchivedDate.Value : DBNull.Value },
                { "@HostedDisplayNameApproved", galaxy.hostedDisplayNameApproved },
                { "@HostedModerationNote", string.IsNullOrEmpty(galaxy.hostedModerationNote) ? (object)DBNull.Value : galaxy.hostedModerationNote },
            });

            if (saveProps)
            {
                galaxy.MigrateLegacyPlanetGalaxyProperties();

                foreach (String propName in galaxy.properties.Keys)
                {
                    if (propName == "numberOfPlanets")
                    {
                        continue;
                    }

                    String propValue = galaxy.properties[propName];

                    db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<String, dynamic>()
                {
                    { "@GalaxyID", galaxy.galaxyID },
                    { "@PropName", propName },
                    { "@PropValue", propValue },
                });
                }
            }
        }

        public String GetStringProperty(String key, String defaultValue = "")
        {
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
            if (properties.ContainsKey(key))
            {
                return double.Parse(properties[key]);
            }
            else
            {
                return defaultValue;
            }
        }

        public bool AllowsPvP()
        {
            return GetIntProperty("pvpEnabled", 1) == 1;
        }

        public int GetGravityScannerTurnCost()
        {
            // Gravity scans are free. Centralizing the rule prevents legacy
            // galaxy property rows from restoring the retired turn charge.
            return 0;
        }

        [JsonIgnore]
        public int PlayableSectorsCount
        {
            get
            {
                if (galaxyID > 0)
                {
                    DataTable result = db.ExecuteSQL($"SELECT COUNT(SectorID) AS SectorCount FROM dbo.Sector WHERE GalaxyID = {galaxyID} AND SectorNumber > 0 AND SectorType = {Constants.SECTOR_TYPE_NORMAL}");
                    if (result != null && result.Rows.Count > 0)
                    {
                        return Convert.ToInt32(result.Rows[0]["SectorCount"]);
                    }
                }

                return GetIntProperty("numberOfSectors", 1000);
            }
        }

        public int GetPirateTargetCount()
        {
            double density = GetDoubleProperty("piratesPer100Sectors", GetDefaultPirateDensity());
            return CalculateDensityTarget(PlayableSectorsCount, density);
        }

        public int GetRoamingAlienTargetCount()
        {
            double density = GetDoubleProperty("roamingAliensPer100Sectors", GetDefaultAlienDensity());
            return CalculateDensityTarget(PlayableSectorsCount, density);
        }

        public static int CalculateDensityTarget(int playableSectorCount, double density)
        {
            if (playableSectorCount <= 0 || density <= 0) return 0;
            return (int)Math.Ceiling(playableSectorCount / 100.0 * density);
        }

        public double GetDefaultPirateDensity()
        {
            bool pvp = GetIntProperty("pvpEnabled", 1) == 1;
            if (pvp) return 4.0;
            int threat = GetIntProperty("pveThreatLevel", 1);
            if (threat >= 2) return 9.0;
            return 6.0;
        }

        public double GetDefaultAlienDensity()
        {
            bool pvp = GetIntProperty("pvpEnabled", 1) == 1;
            if (pvp) return 20.0;
            int threat = GetIntProperty("pveThreatLevel", 1);
            if (threat >= 2) return 12.0;
            return 8.0;
        }

        private void NormalizePlanetGalaxyPropertyMetadata()
        {
            properties.Remove("numberOfPlanets");

            if (!properties.ContainsKey("planetsPerGalaxyPct"))
            {
                properties["planetsPerGalaxyPct"] = "1";
            }

            if (propertyTypes.ContainsKey("primary"))
            {
                List<String> primaryNames = propertyTypes["primary"]
                    .Split(',')
                    .Select((n) => n.Trim())
                    .Where((n) => n.Length > 0 && n != "numberOfPlanets")
                    .Distinct()
                    .ToList();

                if (!primaryNames.Contains("planetsPerGalaxyPct"))
                {
                    primaryNames.Add("planetsPerGalaxyPct");
                }

                propertyTypes["primary"] = String.Join(",", primaryNames);
            }
        }

        /// <summary>
        /// Renames legacy numberOfPlanets in DB to planetsPerGalaxyPct (% per sector at Big Bang).
        /// </summary>
        public void MigrateLegacyPlanetGalaxyProperties()
        {
            bool hadLegacy = properties.ContainsKey("numberOfPlanets");

            if (hadLegacy && !properties.ContainsKey("planetsPerGalaxyPct"))
            {
                int pct = 1;
                if (int.TryParse(properties["numberOfPlanets"], out int legacyVal) && legacyVal > 0 && legacyVal <= 100)
                {
                    pct = legacyVal;
                }

                properties["planetsPerGalaxyPct"] = pct.ToString();
            }

            NormalizePlanetGalaxyPropertyMetadata();

            // Force turnsToLaunch to 0 to fix regression where takeoff consumes a turn.
            if (properties.ContainsKey("turnsToLaunch") && properties["turnsToLaunch"] != "0")
            {
                properties["turnsToLaunch"] = "0";
                if (galaxyID > 0)
                {
                    db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<String, dynamic>()
                    {
                        { "@GalaxyID", galaxyID },
                        { "@PropName", "turnsToLaunch" },
                        { "@PropValue", "0" },
                    });
                }
            }

            if (!hadLegacy || galaxyID <= 0)
            {
                return;
            }

            db.ExecuteStoredProcedure("SaveGalaxyProperty", new Dictionary<String, dynamic>()
            {
                { "@GalaxyID", galaxyID },
                { "@PropName", "planetsPerGalaxyPct" },
                { "@PropValue", properties["planetsPerGalaxyPct"] },
            });

            db.ExecuteNonQuery(
                "DELETE FROM GalaxyProperties WHERE GalaxyID = @GalaxyID AND PropName = @PropName",
                new Dictionary<String, object>()
                {
                    { "@GalaxyID", galaxyID },
                    { "@PropName", "numberOfPlanets" },
                });
        }

        public object Clone()
        {
            Galaxy galaxy = (Galaxy)MemberwiseClone();
            galaxy.propertyTypes = new Dictionary<string, string>();
            galaxy.properties = new Dictionary<string, string>();

            foreach (String key in propertyTypes.Keys)
            {
                galaxy.propertyTypes[key] = propertyTypes[key];
            }

            foreach (String key in properties.Keys)
            {
                galaxy.properties[key] = properties[key];
            }

            return galaxy;
        }
    }
}
