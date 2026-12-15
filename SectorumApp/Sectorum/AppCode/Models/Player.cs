using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Sectorum.Util;
using Sectorum.Services;
using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using System.Numerics;
using System.Web.Mvc.Razor;
using System.Web.Helpers;
using static System.Net.Mime.MediaTypeNames;
using System.Runtime.InteropServices.ComTypes;
using static System.Collections.Specialized.BitVector32;
using System.Web.Http.Results;
using Newtonsoft.Json.Linq;
using System.Web.Security;

namespace Sectorum.Models
{
    public class Player : Entity, ICloneable
    {
        public long playerID { get; set; }
        public long galaxyID { get; set; }
        public long userID { get; set; }
        public bool hasCustomPlayerPicture { get; set; }
        public int playerPictureRevision { get; set; }
        public String playerName { get; set; } = "";
        public long currentShipID { get; set; }
        public long bankCredits { get; set; }
        public LocationType locationType { get; set; } = LocationType.Core;
        public int? currentSectorNumber { get; set; } = 0;
        public long? currentOuterRimRegionID { get; set; }
        public int? currentOuterRimSectorNumber { get; set; }
        
        public LocationType lastLocationType { get; set; } = LocationType.Core;
        public int? lastSectorNumber { get; set; } = 0;
        public long? lastOuterRimRegionID { get; set; }
        public int? lastOuterRimSectorNumber { get; set; }

        [JsonIgnore]
        public WorldLocation Location => locationType == LocationType.Core
            ? WorldLocation.Core(currentSectorNumber ?? 0)
            : WorldLocation.OuterRim(currentOuterRimRegionID.Value, currentOuterRimSectorNumber.Value);
        public long corporationID { get; set; }
        public int turnsLeft { get; set; }
        public int killCount { get; set; }
        public int deathCount { get; set; }
        public String eventsSeen { get; set; } = "";
        public bool freeNameChangeUsed { get; set; }
        public int alignment { get; set; }
        public long experience { get; set; }
        public int currentLevel { get; set; } = 1;
        public bool dead { get; set; }
        public bool commissioned { get; set; }
        public String playerArrivalMessage { get; set; } = "";
        public String activeCasinoGame { get; set; } = "";
        public DateTime casinoGameStarted { get; set; } = new DateTime(2000, 1, 1);
        public String casinoGameData { get; set; } = "";
        public long outstandingLoanBalance { get; set; }
        public int loanDaysOutstanding { get; set; }
        public int lifetimeLoansTaken { get; set; }
        public bool wantedByMafia { get; set; }
        public bool npc { get; set; }
        public bool isAlien { get; set; }
        public String alienClass { get; set; } = "";
        public String tradeAllies { get; set; } = "";
        public String homeworldsReached { get; set; } = "";
        public Dictionary<string, int> alienDebts { get; set; } = new Dictionary<string, int>();

        public string RecordHomeworldVisit(Sector sector, IEnumerable<AlienClass> alienClasses)
        {
            if (sector == null)
            {
                return "";
            }

            string alienClassKey = (sector.planets ?? new List<Planet>())
                .Where(planet => planet.isHomeworld && !String.IsNullOrWhiteSpace(planet.alienClassKey))
                .Select(planet => planet.alienClassKey)
                .FirstOrDefault();
            if (String.IsNullOrWhiteSpace(alienClassKey) && alienClasses != null)
            {
                List<AlienClass> classes = alienClasses.ToList();
                alienClassKey = classes
                    .Where(alienClass => alienClass.homeworldSectorNumber == sector.sectorNumber)
                    .Select(alienClass => alienClass.alienClassKey)
                    .FirstOrDefault();
            }
            if (String.IsNullOrWhiteSpace(alienClassKey))
            {
                return "";
            }

            List<string> reached = (homeworldsReached ?? "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .ToList();
            if (reached.Any(key => key.Equals(alienClassKey, StringComparison.OrdinalIgnoreCase)))
            {
                return "";
            }

            reached.Add(alienClassKey);
            homeworldsReached = String.Join(",", reached);
            return alienClassKey;
        }
        public String enemyAliens { get; set; } = "";
        public int artifactsCollected { get; set; }
        public int adventuresExplored { get; set; }
        public String achievements { get; set; } = "";
        public long activeQuestID { get; set; }
        public int questsCompleted { get; set; }
        public int homeworldsDefeated { get; set; }
        public bool discoveredCaprica { get; set; }
        public bool showTips { get; set; }
        public String turnBonusesClaimed { get; set; } = "";
        public int loginStreak { get; set; }
        public DateTime lastTurnRegenDate { get; set; } = new DateTime(2000, 1, 1);
        public DateTime? lastConnectionUtc { get; set; }
        public DateTime? previousConnectionUtc { get; set; }

        //////////////////////////////////////
        // NON-DATABASE VALUES, TEMP VARIABLES / BROUGHT IN BY JOINS

        private long runningMoneyRepoTotal;
        private string emailMsg = "";
        private long totalRepaymentNeeded;
        private string itemsRepod;
        private int fuelRepoPrice;
        private int equipmentRepoPrice;
        private int organicsRepoPrice;
        private int holdsRepoPrice;
        private int fightersRepoPrice;
        private int shieldsRepoPrice;
        
        public DateTime lastActivity { get; set; } = new DateTime(2000, 1, 1);

        public ConcurrentDictionary<long, Ship> ships { get; set; } = new ConcurrentDictionary<long, Ship>();
        public Corporation corporation { get; set; }

        // brought in by some joins
        public String corporationName { get; set; } = "";

        // the visited sector data is only loaded for the active player upon launching the game; it is not brought back from normal queries because it can be large
        // and it is NOT passed back through normal player json
        [JsonIgnore]
        public Dictionary<int, VisitedSectorData> visitedSectorData = new Dictionary<int, VisitedSectorData>();

        [JsonIgnore]
        public bool visitedSectorDataLoaded { get; set; } = false;

        [JsonIgnore]
        public Dictionary<String, Dictionary<String, String>> casinoData = new Dictionary<string, Dictionary<string, string>>();

        public Player() : base()
        {
        }

        [JsonIgnore]
        public PlayerLevel PlayerLevel
        {
            get
            {
                return GetPlayerLevel();
            }
        }

        public PlayerLevel NextPlayerLevel
        {
            get
            {
                return GetNextPlayerLevel();
            }
        }

        [JsonIgnore]
        public bool IsGood
        {
            get
            {
                return alignment >= 100;
            }
        }

        [JsonIgnore]
        public bool IsEvil
        {
            get
            {
                return alignment <= -100;
            }
        }

        [JsonIgnore]
        public bool IsNeutral
        {
            get
            {
                return alignment > -100 && alignment < 100;
            }
        }

        [JsonIgnore]
        public Ship CurrentShip
        {
            get
            {
                return GetShip(currentShipID);
            }
        }

        public Ship GetShip(long shipID)
        {
            if (ships.TryGetValue(shipID, out Ship ship))
            {
                ship.EnsureValidShipClass();
                return ship;
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// True when the player is stranded in an escape pod with no other operational ships.
        /// Disabled hulks and eliminated ships (sector -1) do not count against pity eligibility.
        /// </summary>
        public bool QualifiesForPityShip(Ship currentShip)
        {
            if (currentShip == null || currentShip.shipClassKey != "escapepod")
            {
                return false;
            }

            foreach (Ship s in ships.Values)
            {
                if (s.shipID == currentShip.shipID)
                {
                    continue;
                }

                if (s.disabled)
                {
                    continue;
                }

                if (s.currentSectorNumber < 0)
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        public bool HasRookieProtection(Galaxy galaxy)
        {
            if (npc || isAlien) return false;

            int durationHours = galaxy.GetIntProperty("rookieProtectionDurationHours", 48);
            if ((DateTime.Now - createdDate).TotalHours >= durationHours) return false;

            int maxLevel = galaxy.GetIntProperty("rookieProtectionMaxLevel", 5);
            if (currentLevel >= maxLevel) return false;

            int maxAlignment = galaxy.GetIntProperty("rookieProtectionMaxAlignment", 100);
            if (Math.Abs(alignment) >= maxAlignment) return false;

            return true;
        }

        public static bool IsRealPlayer(Player player)
        {
            return player != null && !player.npc && !player.isAlien;
        }

        public static bool CanPlayerHarmPlayer(Galaxy galaxy, Player attacker, Player target)
        {
            if (attacker == null || target == null)
            {
                return false;
            }

            // A player can always act on their own assets
            if (attacker.playerID == target.playerID)
            {
                return true;
            }

            if (!IsRealPlayer(attacker) || !IsRealPlayer(target))
            {
                return true;
            }

            return galaxy == null || galaxy.AllowsPvP();
        }

        public static bool CanAssetHarmPlayer(Galaxy galaxy, Player assetOwner, Player target)
        {
            if (target == null)
            {
                return false;
            }

            if (!IsRealPlayer(target))
            {
                return true;
            }

            if (assetOwner == null)
            {
                return galaxy == null || galaxy.AllowsPvP();
            }

            // A player's own assets can always affect themselves
            if (assetOwner.playerID == target.playerID)
            {
                return true;
            }

            if (!IsRealPlayer(assetOwner))
            {
                return true;
            }

            return galaxy == null || galaxy.AllowsPvP();
        }

        public bool HasTurns()
        {
            if (this.turnsLeft > 0)
            {
                return true;
            }
            return false;
        }


        // reduces players turn by given amount or 1 as default
        public bool ReduceTurns(int adjust = 1)
        {
            if (turnsLeft - adjust < 0)
            {
                turnsLeft -= adjust;
                return true;
            }
            return false;
        }

        public static void SavePlayer(Player player, bool saveAchievements = false)
        {
            SavePlayer(player, saveAchievements, null, null);
        }

        public static void SavePlayer(Player player, SqlConnection connection, SqlTransaction transaction)
        {
            SavePlayer(player, false, connection, transaction);
        }

        private static void NormalizeLocationColumnsForSave(Player player)
        {
            if (player.locationType == LocationType.Core)
            {
                if (!player.currentSectorNumber.HasValue) player.currentSectorNumber = 0;
                player.currentOuterRimRegionID = null;
                player.currentOuterRimSectorNumber = null;
            }
            else if (player.locationType == LocationType.OuterRim)
            {
                player.currentSectorNumber = null;
            }
            else
            {
                throw new InvalidOperationException("Player has an invalid current location type.");
            }

            if (player.lastLocationType == LocationType.Core)
            {
                if (!player.lastSectorNumber.HasValue) player.lastSectorNumber = 0;
                player.lastOuterRimRegionID = null;
                player.lastOuterRimSectorNumber = null;
            }
            else if (player.lastLocationType == LocationType.OuterRim)
            {
                player.lastSectorNumber = null;
            }
            else
            {
                throw new InvalidOperationException("Player has an invalid previous location type.");
            }
        }

        public static void SavePlayer(Player player, bool saveAchievements, SqlConnection connection, SqlTransaction transaction)
        {
            NormalizeLocationColumnsForSave(player);
            player.currentLevel = player.GetPlayerLevel().level;

            try
            {
                // Transactional callers must not trigger an unrelated inventory write or log
                // outside their transaction. The legacy voucher grant remains on standalone saves.
                if (connection == null && player.createdDate.Date == DateTime.UtcNow.Date && !player.turnBonusesClaimed.Contains("unionVoucher"))
                {
                    var gc = SectorumApp.Instance.galaxyManager.GetGalaxyCache(player.galaxyID);
                    if (gc != null && gc.galaxy != null && gc.galaxy.GetIntProperty("experimentalFeatures", 0) == 1 && player.currentShipID > 0)
                    {
                        int turnsPerDay = gc.galaxy.GetIntProperty("turnsPerDay");
                        if (player.turnsLeft <= turnsPerDay * 0.2)
                        {
                            player.turnBonusesClaimed += "unionVoucher,";
                            Ship ship = player.GetShip(player.currentShipID);
                            if (ship != null && !ship.ShipHasInventory("itemUnionVoucher", false))
                            {
                                Inventory inv = Inventory.CreateInventory("itemUnionVoucher", player.galaxyID, player.currentShipID, 0, 0, player.playerID, "", false);
                                Inventory.SaveInventory(inv);
                                ship.inventory.Add(inv);

                                SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(player.galaxyID, player.playerID, true,
                                    "Union Shift Completed! You have been awarded a Union Voucher in your ship inventory. Redeem it tomorrow for a massive shift bonus!", showAtLogin: true);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk("Error in SavePlayer Union Voucher check: " + ex.Message);
            }

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@PlayerID", player.playerID },
                { "@GalaxyID", player.galaxyID },
                { "@UserID", player.userID },
                { "@PlayerName", player.playerName },
                { "@CurrentShipID", player.currentShipID },
                { "@BankCredits", player.bankCredits },
                { "@LocationType", player.locationType.ToString() },
                { "@CurrentSectorNumber", (object)player.currentSectorNumber ?? DBNull.Value },
                { "@CurrentOuterRimRegionID", (object)player.currentOuterRimRegionID ?? DBNull.Value },
                { "@CurrentOuterRimSectorNumber", (object)player.currentOuterRimSectorNumber ?? DBNull.Value },
                { "@LastLocationType", player.lastLocationType.ToString() },
                { "@LastSectorNumber", (object)player.lastSectorNumber ?? DBNull.Value },
                { "@LastOuterRimRegionID", (object)player.lastOuterRimRegionID ?? DBNull.Value },
                { "@LastOuterRimSectorNumber", (object)player.lastOuterRimSectorNumber ?? DBNull.Value },
                { "@CorporationID", player.corporationID },
                { "@TurnsLeft", player.turnsLeft },
                { "@KillCount", player.killCount },
                { "@DeathCount", player.deathCount },
                { "@EventsSeen", player.eventsSeen },
                { "@FreeNameChangeUsed", player.freeNameChangeUsed },
                { "@Alignment", player.alignment },
                { "@Experience", player.experience },
                { "@CurrentLevel", player.currentLevel },
                { "@Active", player.active },
                { "@Dead", player.dead },
                { "@Commissioned", player.commissioned },
                { "@PlayerArrivalMessage", player.playerArrivalMessage },
                { "@ActiveCasinoGame", player.activeCasinoGame },
                { "@CasinoGameStarted", player.casinoGameStarted },
                { "@CasinoGameData", player.casinoGameData },
                { "@OutstandingLoanBalance", player.outstandingLoanBalance },
                { "@LoanDaysOutstanding", player.loanDaysOutstanding },
                { "@LifetimeLoansTaken", player.lifetimeLoansTaken },
                { "@WantedByMafia", player.wantedByMafia },
                { "@NPC", player.npc },
                { "@IsAlien", player.isAlien },
                { "@AlienClass", player.alienClass },
                { "@TradeAllies", player.tradeAllies },
                { "@HomeworldsReached", player.homeworldsReached },
                { "@EnemyAliens", player.enemyAliens },
                { "@ArtifactsCollected", player.artifactsCollected },
                { "@AdventuresExplored", player.adventuresExplored },
                { "@Achievements", player.achievements },
                { "@SaveAchievements", saveAchievements },
                { "@ActiveQuestID", player.activeQuestID },
                { "@QuestsCompleted", player.questsCompleted },
                { "@HomeworldsDefeated", player.homeworldsDefeated },
                { "@DiscoveredCaprica", player.discoveredCaprica },
                { "@ShowTips", player.showTips },
                { "@TurnBonusesClaimed", player.turnBonusesClaimed },
                { "@LoginStreak", player.loginStreak },
                { "@LastTurnRegenDate", player.lastTurnRegenDate },
            };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SavePlayer", parameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SavePlayer", parameters);
            }
        }

        public VisitedSectorData GetVisitedSectorDataForSector(int sectorNumber)
        {
            if (visitedSectorData.ContainsKey(sectorNumber))
            {
                return visitedSectorData[sectorNumber];
            }
            else
            {
                return null;
            }
        }

        // returns replaced VSD if one existed
        public void AddOrReplaceVisitedSectorData(VisitedSectorData vsd)
        {
            visitedSectorData[vsd.sectorNumber] = vsd;
        }

        public void SaveVisitedSectorData(VisitedSectorData vsd)
        {
            db.ExecuteStoredProcedure("SaveVisitedSectorData", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@PlayerID", playerID },
                 { "@SectorNumber", vsd.sectorNumber },
                 { "@VisitedSectorData", vsd.ToString() },
             });
        }

        private void SaveRepoItem(String itemKey, int itemCount)
        {
            db.ExecuteStoredProcedure("SaveRepoItem", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@PlayerID", playerID },
                 { "@ItemKey", itemKey },
                 { "@ItemCount", itemCount },
             });
        }

        public static Player LoadPlayer(DataRow row)
        {
            Player player = new Player();
            player.playerID = (long)row["PlayerID"];
            player.galaxyID = (long)row["GalaxyID"];
            player.userID = (long)row["UserID"];
            if (row.Table.Columns.Contains("HasCustomPlayerPicture") && row["HasCustomPlayerPicture"] != DBNull.Value)
            {
                player.hasCustomPlayerPicture = Convert.ToBoolean(row["HasCustomPlayerPicture"]);
            }
            if (row.Table.Columns.Contains("PlayerPictureRevision") && row["PlayerPictureRevision"] != DBNull.Value)
            {
                player.playerPictureRevision = Convert.ToInt32(row["PlayerPictureRevision"]);
            }
            player.playerName = (string)row["PlayerName"];
            player.currentShipID = (long)row["CurrentShipID"];
            player.bankCredits = (long)row["BankCredits"];
            player.locationType = row["LocationType"] != DBNull.Value ? (LocationType)Enum.Parse(typeof(LocationType), (string)row["LocationType"]) : LocationType.Core;
            player.currentSectorNumber = row["CurrentSectorNumber"] != DBNull.Value ? (int)row["CurrentSectorNumber"] : (int?)null;
            player.currentOuterRimRegionID = row.Table.Columns.Contains("CurrentOuterRimRegionID") && row["CurrentOuterRimRegionID"] != DBNull.Value ? (long)row["CurrentOuterRimRegionID"] : (long?)null;
            player.currentOuterRimSectorNumber = row.Table.Columns.Contains("CurrentOuterRimSectorNumber") && row["CurrentOuterRimSectorNumber"] != DBNull.Value ? (int)row["CurrentOuterRimSectorNumber"] : (int?)null;
            player.lastLocationType = row.Table.Columns.Contains("LastLocationType") && row["LastLocationType"] != DBNull.Value ? (LocationType)Enum.Parse(typeof(LocationType), (string)row["LastLocationType"]) : LocationType.Core;
            player.lastSectorNumber = row["LastSectorNumber"] != DBNull.Value ? (int)row["LastSectorNumber"] : (int?)null;
            player.lastOuterRimRegionID = row.Table.Columns.Contains("LastOuterRimRegionID") && row["LastOuterRimRegionID"] != DBNull.Value ? (long)row["LastOuterRimRegionID"] : (long?)null;
            player.lastOuterRimSectorNumber = row.Table.Columns.Contains("LastOuterRimSectorNumber") && row["LastOuterRimSectorNumber"] != DBNull.Value ? (int)row["LastOuterRimSectorNumber"] : (int?)null;
            player.corporationID = (long)row["CorporationID"];
            player.turnsLeft = (int)row["TurnsLeft"];
            player.killCount = (int)row["KillCount"];
            player.deathCount = (int)row["DeathCount"];
            player.eventsSeen = (String)row["EventsSeen"];
            player.freeNameChangeUsed = (bool)row["FreeNameChangeUsed"];
            player.alignment = (int)row["Alignment"];
            player.experience = (long)row["Experience"];
            player.currentLevel = (int)row["CurrentLevel"];
            player.dead = (bool)row["Dead"];
            player.commissioned = (bool)row["Commissioned"];
            player.playerArrivalMessage = (String)row["PlayerArrivalMessage"];
            player.activeCasinoGame = (string)row["ActiveCasinoGame"];
            player.casinoGameStarted = (DateTime)row["CasinoGameStarted"];
            player.casinoGameData = (string)row["CasinoGameData"];
            player.outstandingLoanBalance = (long)row["OutstandingLoanBalance"];
            player.loanDaysOutstanding = (int)row["LoanDaysOutstanding"];
            player.lifetimeLoansTaken = (int)row["LifetimeLoansTaken"];
            player.wantedByMafia = (bool)row["WantedByMafia"];
            player.npc = (bool)row["NPC"];
            player.isAlien = (bool)row["IsAlien"];
            player.alienClass = (String)row["AlienClass"];
            player.tradeAllies = (String)row["TradeAllies"];
            player.homeworldsReached = (String)row["HomeworldsReached"];
            player.enemyAliens = (String)row["EnemyAliens"];
            player.artifactsCollected = (int)row["ArtifactsCollected"];
            player.adventuresExplored = (int)row["AdventuresExplored"];
            player.achievements = (String)row["Achievements"];
            player.activeQuestID = (long)row["ActiveQuestID"];
            player.questsCompleted = (int)row["QuestsCompleted"];
            player.homeworldsDefeated = (int)row["HomeworldsDefeated"];
            player.discoveredCaprica = (bool)row["DiscoveredCaprica"];
            player.showTips = (bool)row["ShowTips"];
            player.turnBonusesClaimed = (String)row["TurnBonusesClaimed"];
            player.loginStreak = (int)row["LoginStreak"];
            player.lastTurnRegenDate = (DateTime)row["LastTurnRegenDate"];

            if (row.Table.Columns.Contains("LastConnectionUtc") && row["LastConnectionUtc"] != DBNull.Value)
            {
                player.lastConnectionUtc = DateTime.SpecifyKind(Convert.ToDateTime(row["LastConnectionUtc"]), DateTimeKind.Utc);
            }
            if (row.Table.Columns.Contains("PreviousConnectionUtc") && row["PreviousConnectionUtc"] != DBNull.Value)
            {
                player.previousConnectionUtc = DateTime.SpecifyKind(Convert.ToDateTime(row["PreviousConnectionUtc"]), DateTimeKind.Utc);
            }

            if (row.Table.Columns.Contains("CorporationName"))
            {
                player.corporationName = row["CorporationName"] != DBNull.Value ? (string)row["CorporationName"] : "";
            }

            LoadBaseData(player, row);

            return player;
        }

        public static void ClearPlayerArrivalMessage(Player player)
        {
            player.playerArrivalMessage = "";

            db.ExecuteStoredProcedure("ClearPlayerArrivalMessage", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", player.galaxyID },
                 { "@PlayerID", player.playerID },
             });
        }

        public void ReloadCasinoFieldsFromDatabase()
        {
            System.Data.DataTable dt = db.ExecuteSQL("SELECT ActiveCasinoGame, CasinoGameStarted, CasinoGameData FROM Player WHERE PlayerID = @PlayerID", new Dictionary<String, object>() {
                { "@PlayerID", this.playerID }
            });

            if (dt.Rows.Count > 0)
            {
                this.activeCasinoGame = dt.Rows[0]["ActiveCasinoGame"] == DBNull.Value ? "" : (string)dt.Rows[0]["ActiveCasinoGame"];
                this.casinoGameStarted = dt.Rows[0]["CasinoGameStarted"] == DBNull.Value ? new DateTime(2000, 1, 1) : (DateTime)dt.Rows[0]["CasinoGameStarted"];
                this.casinoGameData = dt.Rows[0]["CasinoGameData"] == DBNull.Value ? "" : (string)dt.Rows[0]["CasinoGameData"];
            }
        }

        public void DoExturn(Galaxy galaxy, double exturnPct)
        {
            SectorumApp app = SectorumApp.Instance;
            int turnsPerDay = galaxy.GetIntProperty("turnsPerDay");
            fuelRepoPrice = (int)Math.Ceiling(galaxy.GetIntProperty("fuelBasePrice") * 0.25);
            equipmentRepoPrice = (int)Math.Ceiling(galaxy.GetIntProperty("equipmentBasePrice") * 0.25);
            organicsRepoPrice = (int)Math.Ceiling(galaxy.GetIntProperty("organicsBasePrice") * 0.25);
            holdsRepoPrice = (int)Math.Ceiling(galaxy.GetIntProperty("holdsBasePrice") * 0.25);
            fightersRepoPrice = (int)Math.Ceiling(galaxy.GetIntProperty("fightersBasePrice") * 0.25);
            shieldsRepoPrice = (int)Math.Ceiling(galaxy.GetIntProperty("shieldsBasePrice") * 0.25);
            totalRepaymentNeeded = outstandingLoanBalance;
            runningMoneyRepoTotal = 0;
            itemsRepod = "";

            // Login streak bonus calculation (replaces old turn reset)
            int streakBonus = GetLoginStreakBonus(loginStreak);
            int maxTurnBank = galaxy.GetIntProperty("maxTurnBank");
            
            turnsLeft += streakBonus;
            if (turnsLeft > maxTurnBank)
            {
                turnsLeft = maxTurnBank;
            }
            
            // Reset daily turn bonuses so they can be earned again
            turnBonusesClaimed = "";

            bool fatalLoan = false;

            const long MaxLoanBalance = 2000000000; // 2 billion max loan amount, prevent int32 issues

            if (outstandingLoanBalance > 0)
            {
                int casinoInterestRate = galaxy.GetIntProperty("casinoInterestRate");
                double interestPct = casinoInterestRate / 100.0;
                if (IsEvil)
                {
                    interestPct *= .5;
                }
                long dailyInterestAmount = Convert.ToInt32(outstandingLoanBalance * interestPct);

                outstandingLoanBalance += dailyInterestAmount;

                // Cap the outstanding loan balance at MaxLoanBalance
                if (outstandingLoanBalance > MaxLoanBalance)
                {
                    outstandingLoanBalance = MaxLoanBalance;
					fatalLoan = true;
                }

                loanDaysOutstanding += 1;

                totalRepaymentNeeded = outstandingLoanBalance;
            }

            // Check if player has active repo man loaner contract
            bool hasActiveRepoQuest = eventsSeen.Split(',').Contains("repomanloaner_active");

            if (hasActiveRepoQuest && loanDaysOutstanding >= 3)
            {
                GalaxyCache gc = app.galaxyManager.GetGalaxyCache(galaxy.galaxyID);
                if (ships.Count == 0)
                {
                    app.galaxyManager.shipOps.LoadPlayerShips(galaxy.galaxyID, this);
                }

                Ship oldShip = CurrentShip;
                int oldSectorNumber = oldShip != null ? oldShip.currentSectorNumber ?? 0 : 1;

                long penaltyRate = 20; // 20% inconvenience fee
                long requiredAmount = (long)Math.Ceiling(outstandingLoanBalance * (1 + (penaltyRate / 100.0)));

                if (oldShip != null && oldShip.credits >= requiredAmount)
                {
                    // Player has the money! Lenny takes it and leaves the ship.
                    oldShip.credits -= requiredAmount;
                    Ship.SaveShip(oldShip);

                    // Clear the active repo event and loan
                    List<string> evts = eventsSeen.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    evts.Remove("repomanloaner_active");
                    eventsSeen = string.Join(",", evts);
                    outstandingLoanBalance = 0;
                    loanDaysOutstanding = 0;

                    Player.SavePlayer(this);

                    // Send the "Inconvenience" email
                    String emailSubject = "LOAN COLLECTED (with a little extra)";
                    String emailContent = $"Hey there, pilot! Lenny here. I was just about to send the boys to grab that ship, but I saw you're sitting on a nice pile of credits. Looks like you had the money and chose not to pay, so I'm taking your money anyway + {penaltyRate}% inconvenience for making me track you down. We're square now... for today. - Lenny 'The Ledger' Loomis";
                    SendRepoManEmail(emailSubject, emailContent);
                    
                    ExturnLogger.Log(galaxyID, $"Player {playerName} (PlayerID: {playerID}) paid {requiredAmount} credits (including {penaltyRate}% penalty) to Lenny Loomis to keep their loaner ship.");
                }
                else
                {
                    // Not enough money or no ship found. Standard repo.
                    if (oldShip != null)
                    {
                        oldShip.active = false;
                        oldShip.disabled = false;
                        oldShip.RelocateToSector(-1);
                        Ship.SaveShip(oldShip);
                        ExturnLogger.Log(galaxyID, $"Player {playerName} (PlayerID: {playerID}) had their ship '{oldShip.shipName}' (ID: {oldShip.shipID}) repossessed due to unpaid loans.");
                    }

                    // Create standard starting ship
                    Ship newShip = new Ship();
                    newShip.galaxyID = galaxyID;
                    newShip.owningPlayerID = playerID;
                    newShip.owningPlayerName = playerName;
                    newShip.owningCorporationID = corporationID;
                    newShip.owningCorporationName = corporationName;

                    String startingShipClass = galaxy.GetStringProperty("playerStartingShipClass");
                    newShip.shipClassKey = startingShipClass;
                    newShip.shipClass = gc.shipClasses.ContainsKey(startingShipClass) ? gc.shipClasses[startingShipClass] : gc.shipClasses["galacticmarauder"];

                    newShip.shipMake = 0;
                    newShip.shipName = NameUtil.GetShipName();
                    newShip.credits = galaxy.GetIntProperty("playerStartingCredits");
                    newShip.password = "";
                    newShip.totalHolds = galaxy.GetIntProperty("playerStartingHolds");
                    newShip.fighters = galaxy.GetIntProperty("playerStartingFighters");
                    newShip.currentSectorNumber = 1;
                    newShip.lastSectorNumber = oldSectorNumber;
                    newShip.originalOwnerName = playerName;

                    Ship.SaveShip(newShip);

                    Inventory inv = Inventory.CreateInventory("itemEscapePod", galaxyID, newShip.shipID, 0, 0, playerID, "", false);
                    inv.count = 1;
                    Inventory.SaveInventory(inv);
                    newShip.inventory.Add(inv);

                    // Update player state
                    ships[newShip.shipID] = newShip;
                    currentSectorNumber = newShip.currentSectorNumber;
                    lastSectorNumber = oldSectorNumber;
                    currentShipID = newShip.shipID;
                    outstandingLoanBalance = 0;
                    loanDaysOutstanding = 0;

                    // Clear the active repo event
                    List<string> evts = eventsSeen.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    evts.Remove("repomanloaner_active");
                    eventsSeen = string.Join(",", evts);

                    Player.SavePlayer(this);

                    // Send Lenny warning email
                    String emailSubject = "REPO NOTICE: Time's up!";
                    String emailContent = "Time's up! You couldn't make the 50,000 credits to pay off the loaner ship. My boys have reclaimed it. Here is a basic starting junker to keep you flying, but don't ask for any more favors! - Lenny Loomis";
                    SendRepoManEmail(emailSubject, emailContent);

                    app.galaxyManager.AddGalaxyLogEntry(
                        galaxyID,
                        playerID,
                        true,
                        "Your previous ship was repossessed. Here is a basic replacement ship.",
                        showAtLogin: true);
                }
            }

            dead = false;
            int casinoLoanMaxDays = galaxy.GetIntProperty("casinoLoanMaxDays");

            if (loanDaysOutstanding == casinoLoanMaxDays - 1 && outstandingLoanBalance != 0)
            {
                emailMsg = "Hey there! Just swung by to remind you about that little loan. Don't worry, I didn't take anything... today. But who knows what might happen tomorrow? - Lenny 'The Ledger' Loomis";
                SendRepoManEmail("Friendly reminder about your loan", emailMsg);
            }

            if (loanDaysOutstanding >= casinoLoanMaxDays && outstandingLoanBalance != 0 && !fatalLoan)
            {
                if (playerID <= 0)
                {
                    return;
                }

                if (ships.Count == 0)
                {
                    app.galaxyManager.shipOps.LoadPlayerShips(galaxyID, this);
                }

                if (CurrentShip != null)
                {
                    InvokeRepoManActions();
                    Player.SavePlayer(this);
                }
            }

            if (fatalLoan)
            {
                if (playerID <= 0)
                {
                    return;
                }

                if (ships.Count == 0)
                {
                    app.galaxyManager.shipOps.LoadPlayerShips(galaxyID, this);
                }

                if (CurrentShip == null)
                {
                    return;
                }

                dead = true;
                ExturnLogger.Log(galaxyID, $"Player {playerName} (PlayerID: {playerID}) was KILLED by Mafia due to outstanding loan balance of {outstandingLoanBalance}.");
                DoShipDestroyedOrDisabled(galaxy, CurrentShip, false, false, "No one takes our stuff and gets away with it. Dont't say we didn't warn you. The Mafia. 🕴️💰🔫", 0, "mafia", false, 0, true);
                return;
            }
            else if (loanDaysOutstanding > casinoLoanMaxDays + 3 && outstandingLoanBalance != 0)
            {
                if (wantedByMafia == false)
                {
                    emailMsg = "Just a friendly heads-up: the Mafia has added you to their VIP list for outstanding casino debts. Congrats... I guess? 🕴️💰🔫";
                    SendRepoManEmail("Congratulations! You're now a VIP", emailMsg);
                    wantedByMafia = true;
                }
            }

            // Tax player's bank account if they are alignment > 0 and have
            // more than the configured high-balance threshold in the bank.
            int bankTaxThreshold = galaxy.GetIntProperty("bankTaxThreshold", 1000000);
            if (bankCredits > bankTaxThreshold && alignment > 0)
            {
                int taxRate = galaxy.GetIntProperty("bankTaxRate");
                int taxAmount = (int)Math.Ceiling(bankCredits * (taxRate / 100.0));
                bankCredits -= taxAmount;
                if (bankCredits < 0)
                {
                    bankCredits = 0;
                }

                // For every 1500 in taxes, alignment goes up 1
                int alignmentAdjustment = (int)Math.Ceiling(taxAmount / 1500.0);
                alignment += alignmentAdjustment;

                // Send message about taxes
                String pam = $"Tax time! You are being taxed {taxAmount.ToString("N0")} credits({taxRate} %) to help support the Government's struggle against the alien scourge.";
                app.galaxyManager.AddGalaxyLogEntry(galaxyID, playerID, true, pam, showAtLogin: true);
            }

            // run trade routes
            DataTable dt = db.ExecuteStoredProcedure("GetShipsWithTradeRoutes", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxy.galaxyID },
                { "@PlayerID", playerID },
            });

            foreach (DataRow row in dt.Rows)
            {
                Ship ship = Ship.LoadShip(row);

                if (ship.tradeRoutePath != "" && ship.currentSectorNumber == ship.tradeRoutePathList.First()) // ship MUST be in designated start sector
                {
                    app.galaxyManager.shipOps.LoadInventoryForShip(ship);

                    ship.RunTradeRoute(this);
                    Ship.SaveShip(ship);
                }
            }

            // run colony routes
            DataTable dtColony = db.ExecuteStoredProcedure("GetShipsWithColonyRoutes", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxy.galaxyID },
                { "@PlayerID", playerID },
            });

            foreach (DataRow row in dtColony.Rows)
            {
                Ship ship = Ship.LoadShip(row);

                if (ship.colonyRoutePath != "" && ship.currentSectorNumber == ship.colonyRoutePathList.First()) // ship MUST be at Terra (sector 1)
                {
                    app.galaxyManager.shipOps.LoadInventoryForShip(ship);

                    ship.RunColonyRoute(this);
                    Ship.SaveShip(ship);
                }
            }

            app.galaxyManager.shipOps.LoadPlayerShips(galaxyID, this);

            foreach (Ship ship in ships.Values)
            {
                if (ship.ShipHasInventory("crewChiefEngineer", false))
                {
                    ShipClass sc = ship.shipClass;

                    int shields10Pct = Convert.ToInt32(Math.Floor(sc.maxShields * .1));

                    ship.shields += shields10Pct;
                    if (ship.shields > sc.maxShields)
                    {
                        ship.shields = sc.maxShields;
                    }

                    int fighters5Pct = Convert.ToInt32(Math.Floor(sc.maxFighters * .05));

                    ship.fighters += fighters5Pct;
                    if (ship.fighters > sc.maxFighters)
                    {
                        ship.fighters = sc.maxFighters;
                    }

                    Ship.SaveShip(ship);
                }
            }
            ExturnLogger.Log(galaxyID, $"Processed exturn for player {playerName} (PlayerID: {playerID}). Streak Bonus: {streakBonus} turns. Total turns: {turnsLeft}. Outstanding loan: {outstandingLoanBalance}.");
        }

        private void SendRepoManEmail(String subject, String message)
        {
            SectorumApp app = SectorumApp.Instance;
            Player lenny = app.galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, "Lenny");
            Email email = new Email();
            email.galaxyID = galaxyID;
            email.currentInboxID = lenny.playerID;
            email.folder = "sent";
            email.fromPlayerID = lenny.playerID;
            email.toPlayerID = playerID;
            email.toCorporationID = 0;
            email.fromPlayerName = lenny.playerName;
            email.toPlayerName = playerName;
            email.subject = subject;
            email.text = message;
            email.sendDate = DateTime.Now;
            email.opened = true;

            Email.SaveEmail(email);

            // now add it to the to player's "inbox"
            Email playerEmail = (Email)email.Clone();
            playerEmail.emailID = 0;
            playerEmail.currentInboxID = playerID;
            playerEmail.folder = "inbox";
            playerEmail.opened = false;

            Email.SaveEmail(playerEmail);

            Message msg = new Message(galaxyID, lenny.playerID, playerID, Constants.MESSAGE_TYPE_PLAYER, "newemail");
            msg.obj = playerEmail;

            app.galaxyManager.messenger.SendPlayerMessage(galaxyID, playerID, msg);
        }

        private void InvokeRepoManActions()
        {
            Ship ship = CurrentShip;
            List<Action> repoActions = new List<Action>
            {
                () => TakeCashForRepoMan(500),
                () => {
                    int fuelHolds = ship.fuelHolds;
                    TakeInventoryItemsForRepoMan(ref fuelHolds, fuelRepoPrice, "Fuel");
                    ship.fuelHolds = fuelHolds;
                },
                () => {
                    int organicsHolds = ship.organicsHolds;
                    TakeInventoryItemsForRepoMan(ref organicsHolds, organicsRepoPrice, "Organics");
                    ship.organicsHolds = organicsHolds;
                },
                () => {
                    int equipmentHolds = ship.equipmentHolds;
                    TakeInventoryItemsForRepoMan(ref equipmentHolds, equipmentRepoPrice, "Equipment");
                    ship.equipmentHolds = equipmentHolds;
                },
                () => {
                    int totalHolds = ship.totalHolds;
                    TakeInventoryItemsForRepoMan(ref totalHolds, holdsRepoPrice, "Ship Holds", 20);
                    ship.totalHolds = totalHolds;
                },
                () => {
                    int fighters = ship.fighters;
                    TakeInventoryItemsForRepoMan(ref fighters, fightersRepoPrice, "Fighters");
                    ship.fighters = fighters;
                },
                () => {
                    int shields = ship.shields;
                    TakeInventoryItemsForRepoMan(ref shields, shieldsRepoPrice, "Shields");
                    ship.shields = shields;
                }
            };

            Random rnd = new Random();
            repoActions = ListUtil.Shuffle(repoActions, rnd);

            // Execute the actions in random order
            foreach (var action in repoActions)
            {
                action();
            }

            // Trim the trailing comma and space from itemsRepod
            if (itemsRepod.EndsWith(", "))
            {
                itemsRepod = itemsRepod.Substring(0, itemsRepod.Length - 2);
            }

            // Check if the debt is fully repaid and handle accordingly
            if (runningMoneyRepoTotal >= outstandingLoanBalance)
            {
                // Debt is fully repaid
                outstandingLoanBalance = 0;
                loanDaysOutstanding = 0;
            }
            else
            {
                // Debt is not fully repaid
                outstandingLoanBalance -= runningMoneyRepoTotal;
            }

            if (itemsRepod != "0 credits")
            {
                emailMsg = "Guess Who Went Shopping in Your Inventory? Spoiler: It was me, the Repo Man! Here's my haul: " + itemsRepod + ". Don't worry, I left you some goodies. Call it a 'courtesy of business'! 😉";
            }
            else
            {
                emailMsg = "Lenny 'The Ledger' Loomis reporting! Well, this is awkward... I popped by to grab a few things, but it looks like your inventory's as empty as my last cup of joe. Not much for me to take today, but I've got my eye on you! Better stock up soon, or next time I might just take the cup!";
            }
            if (outstandingLoanBalance > 0)
            {
                emailMsg += "    --Don't forget, you still owe $" + outstandingLoanBalance;
            }

            SendRepoManEmail("Recent acquisitions by Lenny - See what's missing!", emailMsg);

            Ship.SaveShip(CurrentShip);
        }

        private void TakeCashForRepoMan(long amountToLeave)
        {
            // Calculate the maximum amount that can be taken, leaving 'amountToLeave' credits behind
            long maxCashCanBeTaken = Math.Max(CurrentShip.credits - amountToLeave, 0);

            // Take the lesser of the needed repayment amount and the max cash that can be taken
            long cashTaken = Math.Min(maxCashCanBeTaken, totalRepaymentNeeded);
            itemsRepod += $"{cashTaken} credits, ";
            CurrentShip.credits -= cashTaken;
            runningMoneyRepoTotal += cashTaken;
            totalRepaymentNeeded -= cashTaken;

            SaveRepoItem("credits", (int)cashTaken);
        }

        private void TakeInventoryItemsForRepoMan(ref int resourceAmount, int valuePerUnit, string resourceName, int minUnitsToLeave = 0)
        {
            if (totalRepaymentNeeded <= 0 || resourceAmount <= minUnitsToLeave)
            {
                return;
            }

            // Ensure we don't take more than the resource amount minus the 'optional' minimum units to leave
            int maxUnitsCanBeTaken = resourceAmount - minUnitsToLeave;

            int unitsToTake = Math.Min(maxUnitsCanBeTaken, (int)Math.Ceiling((double)totalRepaymentNeeded / valuePerUnit));
            resourceAmount -= unitsToTake;
            int valueTaken = unitsToTake * valuePerUnit;
            runningMoneyRepoTotal += valueTaken;
            totalRepaymentNeeded -= valueTaken;

            if (unitsToTake > 0)
            {
                itemsRepod += $"{unitsToTake} units of {resourceName}, ";
                SaveRepoItem(resourceName.ToLower().Replace(" ", ""), unitsToTake);
            }
        }

        /// <summary>
        /// Clears towing relationships when a ship is destroyed or disabled.
        ///
        /// The relationship must be cleared from the database before the ship
        /// lifecycle code deletes or deactivates it. A sector scan is not safe
        /// here: a related ship may be cloaked, have stale coordinates, belong
        /// to another player, or be absent from the sector cache altogether.
        /// </summary>
        private void ClearTowingRelationships(GalaxyManager gm, Ship ship)
        {
            if (gm == null || ship == null || ship.shipID <= 0)
            {
                return;
            }

            // Clear the lost ship and any rows that point at it in one
            // targeted database statement. This covers both relationship
            // directions even if only one side was persisted before the loss.
            db.ExecuteNonQuery(@"
                UPDATE dbo.Ship
                SET TowingShipID = CASE
                        WHEN ShipID = @ShipID OR TowingShipID = @ShipID THEN 0
                        ELSE TowingShipID
                    END,
                    BeingTowedByShipID = CASE
                        WHEN ShipID = @ShipID OR BeingTowedByShipID = @ShipID THEN 0
                        ELSE BeingTowedByShipID
                    END,
                    UpdatedDate = GETDATE()
                WHERE GalaxyID = @GalaxyID
                  AND (ShipID = @ShipID
                       OR TowingShipID = @ShipID
                       OR BeingTowedByShipID = @ShipID);",
                new Dictionary<String, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@ShipID", ship.shipID },
                });

            ship.towingShipID = 0;
            ship.beingTowedByShipID = 0;

            // The SQL update cannot update already-loaded objects. Clear every
            // cached copy so a later save cannot reintroduce the old pointer.
            foreach (Ship cachedShip in gm.shipOps.GetAllShipsInCache(galaxyID))
            {
                if (cachedShip.shipID == ship.shipID)
                {
                    cachedShip.towingShipID = 0;
                    cachedShip.beingTowedByShipID = 0;
                    continue;
                }

                if (cachedShip.towingShipID == ship.shipID)
                {
                    cachedShip.towingShipID = 0;
                }

                if (cachedShip.beingTowedByShipID == ship.shipID)
                {
                    cachedShip.beingTowedByShipID = 0;
                }
            }
        }

        /// <summary>
        /// Removes the escape pod inventory from a ship and halves its credits.
        /// Used when a ship is disabled.
        /// </summary>
        private void RemoveEscapePodAndHalveCredits(Ship ship)
        {
            Inventory inv = ship.GetInventory("itemEscapePod", false);
            if (inv != null)
            {
                Inventory.DeleteInventory(inv.inventoryID);
                ship.RemoveInventory(inv.inventoryID);
            }
            ship.credits = Convert.ToInt64(ship.credits * .5);
        }

        /// <summary>
        /// Prepares a ship for deactivation in standard or hardcore mode.
        /// Sets common properties and handles disabled vs destroyed state.
        /// </summary>
        private void PrepareShipForDeactivation(Ship ship, bool disabled)
        {
            ship.active = false;
            ship.inCitadelOnCurrentPlanet = false;

            if (disabled)
            {
                RemoveEscapePodAndHalveCredits(ship);
            }
            else
            {
                ship.RelocateToSector(-1);
            }

            ship.piloted = false;
            ship.disabled = disabled;
            Ship.SaveShip(ship);
            ships.TryRemove(ship.shipID, out _);
        }

        private void PreserveRecoverableInventory(Ship ship, String damageSource)
        {
            if (ship == null || ship.inventory == null)
            {
                return;
            }

            Random rnd = SectorumApp.Instance.GetRandom();
            foreach (Inventory inv in ship.inventory.ToList())
            {
                if (!IsRecoverableAfterDestruction(inv.itemKey))
                {
                    continue;
                }

                int price = GetRecoveryPrice(inv.itemKey);

                for (int i = 0; i < inv.TotalCount; i++)
                {
                    if (rnd.Next(100) >= 50)
                    {
                        continue;
                    }

                    db.ExecuteStoredProcedure("SaveItemRecovery", new Dictionary<String, dynamic>() {
                        { "@GalaxyID", galaxyID },
                        { "@PlayerID", playerID },
                        { "@SourceShipID", ship.shipID },
                        { "@ItemKey", inv.itemKey },
                        { "@ItemDetails", inv.itemDetails ?? "" },
                        { "@RecoveryPrice", price },
                        { "@DamageSource", damageSource ?? "" },
                        { "@ExpiresAt", DateTime.UtcNow.AddDays(7) },
                    });
                }
            }
        }

        public static bool IsRecoverableAfterDestruction(String itemKey)
        {
            return !String.IsNullOrWhiteSpace(itemKey) &&
                (itemKey.StartsWith("artifact", StringComparison.OrdinalIgnoreCase) ||
                 itemKey.StartsWith("crew", StringComparison.OrdinalIgnoreCase));
        }

        public static int GetRecoveryPrice(String itemKey)
        {
            return itemKey != null && Constants.ARTIFACT_SELL_PRICES.ContainsKey(itemKey)
                ? Constants.ARTIFACT_SELL_PRICES[itemKey]
                : 75000;
        }

        /// <summary>
        /// Creates an escape pod ship for the player after their ship is destroyed/disabled in easy mode.
        /// </summary>
        private Ship CreateEscapePodShip(GalaxyCache gc, Ship oldShip, Sector destinationSector, String sectorEntryReport, bool wasDisabled)
        {
            Ship newShip = new Ship();

            newShip.galaxyID = galaxyID;
            newShip.owningPlayerID = playerID;
            newShip.owningCorporationID = corporationID;
            newShip.owningCorporationName = corporationName;
            newShip.shipClassKey = "escapepod";
            newShip.shipClass = gc.shipClasses["escapepod"];
            newShip.fighters = newShip.shipClass.maxFighters;
            newShip.shields = newShip.shipClass.maxShields;
            newShip.shipMake = 0;
            newShip.shipName = "Escape Pod";
            newShip.password = "";
            newShip.originalOwnerName = playerName;
            // Disabled ships have already had the legacy half-credit penalty applied.
            // Destroyed ships reach here with credits only when they had an escape pod.
            newShip.credits = oldShip.credits;
            newShip.currentSectorNumber = destinationSector.sectorNumber;
            newShip.lastSectorNumber = newShip.currentSectorNumber;
            newShip.sectorEntryReport = sectorEntryReport;

            Ship.SaveShip(newShip);

            Inventory gravInv = Inventory.CreateInventory("itemGravityScanner", galaxyID, newShip.shipID, 0, 0, playerID, "", false);
            gravInv.count = 1;
            Inventory.SaveInventory(gravInv);
            newShip.inventory.Add(gravInv);

            return newShip;
        }

        /// <summary>
        /// Creates a new starting ship for the player after death in standard mode.
        /// </summary>
        private Ship CreateStartingShip(Galaxy galaxy, GalaxyCache gc, Ship oldShip, int oldSectorNumber, String sectorEntryReport)
        {
            Ship newShip = new Ship();

            newShip.galaxyID = galaxyID;
            newShip.owningPlayerID = playerID;
            newShip.owningPlayerName = playerName;
            newShip.owningCorporationID = corporationID;
            newShip.owningCorporationName = corporationName;

            String startingShipClass = galaxy.GetStringProperty("playerStartingShipClass");
            newShip.shipClassKey = startingShipClass;
            newShip.shipClass = gc.shipClasses.ContainsKey(startingShipClass) ? gc.shipClasses[startingShipClass] : gc.shipClasses["galacticmarauder"];

            newShip.shipMake = 0;
            newShip.shipName = NameUtil.GetShipName();
            newShip.credits = galaxy.GetIntProperty("playerStartingCredits");
            newShip.password = "";
            newShip.totalHolds = galaxy.GetIntProperty("playerStartingHolds");
            newShip.fighters = galaxy.GetIntProperty("playerStartingFighters");
            newShip.currentSectorNumber = 1;
            newShip.lastSectorNumber = oldSectorNumber;
            newShip.sectorEntryReport = sectorEntryReport;
            newShip.originalOwnerName = playerName;

            Ship.SaveShip(newShip);

            Inventory inv = Inventory.CreateInventory("itemEscapePod", galaxyID, newShip.shipID, 0, 0, playerID, "", false);
            inv.count = 1;
            Inventory.SaveInventory(inv);
            newShip.inventory.Add(inv);

            return newShip;
        }

        /// <summary>
        /// Updates player state after receiving a new ship (escape pod or starting ship).
        /// </summary>
        private void UpdatePlayerStateAfterNewShip(Ship newShip, int oldSectorNumber, bool markAsDead)
        {
            ships[newShip.shipID] = newShip;
            currentSectorNumber = newShip.currentSectorNumber;
            lastSectorNumber = markAsDead ? oldSectorNumber : currentSectorNumber;
            currentShipID = newShip.shipID;
            deathCount++;

            if (markAsDead)
            {
                dead = true;
            }

            ChangeMapLightAndNote(galaxyID, oldSectorNumber, "red", "BLOWN UP");
        }

        /// <summary>
        /// Handles corporation leadership transfer or dissolution when a player is permanently killed.
        /// </summary>
        private void HandleCorporationOnPermaDeath(GalaxyManager gm, long oldCorporationID)
        {
            if (oldCorporationID <= 0)
            {
                return;
            }

            List<Player> members = gm.corpOps.GetCorporationPlayerListFromDatabase(galaxyID, oldCorporationID);
            members.RemoveAll((p) => p.playerID == playerID);

            SectorumUser user = new SectorumUser();
            user.userID = userID;

            if (members.Count > 0)
            {
                gm.corpOps.ElectNewCeo(galaxyID, oldCorporationID, members[0].playerID, user);
            }
            else
            {
                gm.corpOps.DissolveCorporation(galaxyID, oldCorporationID, user);
            }
        }

        /// <summary>
        /// Transfers a disabled hull immediately to the player credited with the
        /// disabling blow. This also severs the former owner's live association so
        /// NPC exturns cannot move or restore the captured hull later.
        /// </summary>
        private void CaptureDisabledShip(GalaxyManager gm, Ship ship, long killingPlayerID)
        {
            if (ship == null || !ship.disabled || killingPlayerID <= 0 || ship.owningPlayerID == killingPlayerID)
            {
                return;
            }

            Player capturingPlayer = gm.playerOps.GetPlayerFromPlayerID(galaxyID, killingPlayerID);
            if (capturingPlayer == null)
            {
                return;
            }

            Player formerOwner = ship.owningPlayerID == playerID
                ? this
                : gm.playerOps.GetPlayerFromPlayerID(galaxyID, ship.owningPlayerID);

            if (formerOwner != null)
            {
                formerOwner.ships.TryRemove(ship.shipID, out _);
                if (formerOwner.currentShipID == ship.shipID)
                {
                    formerOwner.currentShipID = 0;
                    Player.SavePlayer(formerOwner);
                }
            }

            ship.AssignDisabledCaptureTo(capturingPlayer);
            Ship.SaveShip(ship);

            foreach (Ship cachedShip in gm.shipOps.GetAllShipsInCache(galaxyID))
            {
                if (cachedShip.shipID == ship.shipID && !ReferenceEquals(cachedShip, ship))
                {
                    cachedShip.AssignDisabledCaptureTo(capturingPlayer);
                    cachedShip.disabled = true;
                }
            }

            capturingPlayer.ships[ship.shipID] = ship;

            Message msg = new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_SECTOR, "shipchanged");
            msg.shipID = ship.shipID;
            msg.sectorNumber = ship.currentSectorNumber ?? 0;
            gm.messenger.SendSectorMessage(galaxyID, ship.currentSectorNumber ?? 0, msg);
        }

        public void DoShipDestroyedOrDisabled(Galaxy galaxy, Ship ship, bool disabled, bool restartPlayer, String sectorEntryReport, long killingPlayerID, String damageSource, bool allowEscapePodExit = true, int forcedPodSectorNumber = 0, bool forcePermadeath = false)
        {
            SectorumApp app = SectorumApp.Instance;
            GalaxyManager gm = app.galaxyManager;
            GalaxyCache gc = gm.GetGalaxyCache(galaxy.galaxyID);

            int sectorNumber = ship.currentSectorNumber ?? 0;

            bool hasEscapePod = ship.HasEscapePod;

            Sector currentSector = gm.sectorOps.GetSector(galaxy.galaxyID, sectorNumber);
            // This must happen before DeleteShip/PrepareShipForDeactivation so
            // both sides of a tow are released even when the pilot escapes in
            // a pod and the original hull is removed.
            ClearTowingRelationships(gm, ship);

            bool isTrainingDrone = ship.shipName.Contains("Training Drone") || ship.originalOwnerName.Contains("Malfunctioning Drone");
            if (!isTrainingDrone)
            {
                currentSector.navHaz += 3;
                if (currentSector.navHaz > 100)
                {
                    currentSector.navHaz = 100;
                }

                if (currentSector.lastScanShipCount > 0)
                {
                    currentSector.lastScanShipCount--;
                }

                Sector.SaveSector(currentSector);

                Message msg = new Message(galaxy.galaxyID, 0, 0, Constants.MESSAGE_TYPE_SECTOR, "navhazupdate", "", currentSector.navHaz.ToString());
                msg.sectorNumber = sectorNumber;
                gm.messenger.SendSectorMessage(galaxy.galaxyID, sectorNumber, msg);
            }
            else
            {
                if (currentSector.lastScanShipCount > 0)
                {
                    currentSector.lastScanShipCount--;
                }
                if (killingPlayerID > 0)
                {
                    Player killer = gm.playerOps.GetPlayerFromPlayerID(galaxy.galaxyID, killingPlayerID);
                    if (killer != null)
                    {
                        SectorumUser killerUser = app.securityManager.GetUserByID(killer.userID);
                        if (killerUser != null)
                        {
                            gm.questManager.UpdateQuestOnAction(galaxy.galaxyID, "destroydrone", killer, null, null, currentSector, null, killerUser, gm);
                        }
                    }
                }
            }

            if (currentShipID == ship.shipID && !isAlien && !npc)
            {
                if (((hasEscapePod && allowEscapePodExit) || galaxy.eliminationMode == Constants.ELIMINATION_MODE_EASY) && !forcePermadeath)
                {
                    // Easy mode / escape pod exit: player escapes in pod to LastSectorNumber (sector entered from), not a random hop
                    if (!disabled)
                    {
                        PreserveRecoverableInventory(ship, damageSource);
                        if (!hasEscapePod)
                        {
                            // Easy-mode recovery still grants a pod, but it does not
                            // protect credits when the destroyed hull had no pod.
                            ship.credits = 0;
                        }
                    }
                    ships.TryRemove(ship.shipID, out _);
                    ship.inCitadelOnCurrentPlanet = false;
                    ship.piloted = false;

                    if (disabled)
                    {
                        RemoveEscapePodAndHalveCredits(ship);
                        Ship.SaveShip(ship);
                        ship.disabled = disabled;
                    }
                    else
                    {
                        Ship.DeleteShip(galaxy.galaxyID, ship.shipID);
                    }

                    int podSectorNumber;
                    if (forcedPodSectorNumber > 0)
                    {
                        podSectorNumber = forcedPodSectorNumber;
                    }
                    else
                    {
                        podSectorNumber = ship.lastSectorNumber ?? 0;
                        if (podSectorNumber <= 0 || podSectorNumber == sectorNumber)
                        {
                            podSectorNumber = 1;
                        }
                    }

                    Sector destinationSector = gm.sectorOps.GetSector(galaxy.galaxyID, podSectorNumber);

                    Ship newShip = CreateEscapePodShip(gc, ship, destinationSector, sectorEntryReport, disabled);
                    gm.playerOps.DoSectorVisitedDataUpdate(galaxy, this, destinationSector);

                    UpdatePlayerStateAfterNewShip(newShip, sectorNumber, false);
                    lastSectorNumber = currentSectorNumber;

                    String pam = "YOUR SHIP WAS " + (disabled ? "DISABLED" : "DESTROYED") + " (" + damageSource.ToUpper() + ")! YOU ESCAPED IN AN ESCAPE POD, AND WERE PLACED IN SECTOR #" + currentSectorNumber + "!";
                    app.galaxyManager.AddGalaxyLogEntry(galaxyID, playerID, true, pam, showAtLogin: true);

                    String poddedMsg = playerName + " fled in an escape pod.";
                    SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, poddedMsg);

                    Player.SavePlayer(this);

                    gm.portOps.DoBountyCompletionCheck(galaxy.galaxyID, killingPlayerID, 0, playerID, 0, 0, 0, 0, 0, 0);
                }
                else if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD && !forcePermadeath)
                {
                    if (!disabled)
                    {
                        PreserveRecoverableInventory(ship, damageSource);
                    }
                    // Standard mode: player gets a new starting ship at sector 1
                    // Destruction without an escape pod forfeits carried ship credits.
                    if (!disabled)
                    {
                        ship.credits = 0;
                    }
                    PrepareShipForDeactivation(ship, disabled);
                    Ship newShip = CreateStartingShip(galaxy, gc, ship, sectorNumber, sectorEntryReport);
                    UpdatePlayerStateAfterNewShip(newShip, sectorNumber, true);

                    String pam = "YOU WERE KILLED (" + damageSource.ToUpper() + ")! YOU HAVE BEEN GIVEN A NEW SHIP, AND HAVE BEEN PLACED IN SECTOR #1!";
                    app.galaxyManager.AddGalaxyLogEntry(galaxyID, playerID, true, pam, showAtLogin: true);

                    Player.SavePlayer(this);
                    String destroyedMsg = this.playerName + " was destroyed without an escape pod!";
                    SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, destroyedMsg);

                    gm.portOps.DoBountyCompletionCheck(galaxy.galaxyID, killingPlayerID, 0, playerID, 0, 0, 0, 0, 0, 0);
                }
                else
                {
                    // HARDCORE MODE
                    // Player is permanently eliminated from the game.
                    // We don't delete the ship because every player must be in a ship,
                    // and we aren't deleting killed players so their owned stuff still works in queries.
                    // Instead, we move the player and ship to sector -1.

                    if (!disabled)
                    {
                        PreserveRecoverableInventory(ship, damageSource);
                        // No escape pod: carried credits are explicitly lost on destruction.
                        ship.credits = 0;
                    }
                    PrepareShipForDeactivation(ship, disabled);
                    Player removedPlayer;
                    long removedPlayerID;
                    gc.playersByUserID.TryRemove(userID, out removedPlayer);
                    gc.userIDPlayerIDMap.TryRemove(userID, out removedPlayerID);
                    gc.playerIDUserIDMap[playerID] = 1;

                    SectorumUser puser = app.securityManager.GetUserByID(userID);
                    if (puser != null)
                    {
                        puser.userLogonMessage = "YOU WERE KILLED (" + damageSource.ToUpper() + ") IN GALAXY (" + galaxy.galaxyName.ToUpper() + ") AND HAVE BEEN KNOCKED OUT OF THE GAME! YOU CAN RESTART WITH A NEW PLAYER!";
                        SectorumUser.SaveUser(puser);
                    }

                    long oldCorporationID = corporationID;

                    active = false;
                    userID = 1;
                    currentSectorNumber = -1;
                    lastSectorNumber = -1;
                    corporationID = 0;
                    corporationName = "";

                    String pam = "YOU WERE KILLED (" + damageSource.ToUpper() + ") AND HAVE BEEN KNOCKED OUT OF THE GAME! YOU CAN RESTART WITH A NEW PLAYER!";
                    app.galaxyManager.AddGalaxyLogEntry(galaxyID, playerID, true, pam, showAtLogin: true);

                    String destroyedMsg = ship.owningPlayerName + " was knocked out of the game!";
                    SectorumApp.Instance.galaxyManager.AddGalaxyLogEntry(galaxyID, 0, false, destroyedMsg);

                    Player.SavePlayer(this);

                    HandleCorporationOnPermaDeath(gm, oldCorporationID);

                    gm.portOps.DoBountyCompletionCheck(galaxy.galaxyID, killingPlayerID, playerID, playerID, 0, 0, 0, 0, 0, 0);
                }
            }
            else
            {
                if (disabled)
                {   
                    ship.disabled = true;
                    ship.piloted = false;                    
                    Ship.SaveShip(ship);
                }
                else
                {
                    ships.TryRemove(ship.shipID, out _);
                    Ship.DeleteShip(galaxyID, ship.shipID);
                }
            }

            if (disabled)
            {
                CaptureDisabledShip(gm, ship, killingPlayerID);
            }
        }

        public object Clone()
        {
            Player p = (Player)MemberwiseClone();
            p.corporation = null;

            if (corporation != null)
            {
                p.corporation = (Corporation)corporation.Clone();
            }

            p.ships = new ConcurrentDictionary<long, Ship>();

            foreach (KeyValuePair<long, Ship> shipEntry in ships)
            {
                Ship s = (Ship)shipEntry.Value.Clone();

                p.ships[shipEntry.Key] = s;
            }

            return p;
        }

        private void SetMapNoteColorFromString(MapNote mapNote, String colorToSet)
        {
            mapNote.warningSector = colorToSet == "yellow";
            mapNote.badSector = colorToSet == "red";
            mapNote.goodSector = colorToSet == "green";
        }

        public void ChangeMapLightAndNote(long galaxyID, int sectorNumber, String colorToSet, String noteToSet)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetMapNotes", new Dictionary<string, dynamic> {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID }
            });

            List<MapNote> mapNotes = new List<MapNote>();

            foreach (DataRow row in dt.Rows)
            {
                mapNotes.Add(MapNote.LoadMapNote(row));
            }

            // check all the map notes to see if one exists for the sectorNumber, if not, make one
            bool found = false;
            foreach (MapNote mn in mapNotes)
            {
                if (mn.sectorNumber == sectorNumber)
                {
                    found = true;
                    SetMapNoteColorFromString(mn, colorToSet);
                    // Check if the existing notes already contain the noteToSet
                    if (!mn.notes.Contains(noteToSet))
                    {
                        mn.notes += " + " + noteToSet;
                    }
                    MapNote.SaveMapNote(mn);
                    break;
                }
            }

            if (!found)
            {
                MapNote mapNote = new MapNote();
                mapNote.galaxyID = galaxyID;
                mapNote.sectorNumber = sectorNumber;
                mapNote.playerID = playerID;
                SetMapNoteColorFromString(mapNote, colorToSet);
                mapNote.notes = noteToSet;
                MapNote.SaveMapNote(mapNote);
            }
        }

        public void GiveAlignmentAndExperience(int alignmentGained, int xpGained)
        {
            GiveAlignment(alignmentGained);
            GiveExperience(xpGained);
        }

        public void GiveAlignment(int amt)
        {
            alignment += amt;
        }

        public void GiveExperience(int amt)
        {
            experience += amt;
        }

        public int GetMaxLoanForPlayer(Ship currentShip)
        {
            if (currentShip == null || currentShip.shipClass == null)
            {
                return 0;
            }

            long cashAssets = checked(currentShip.credits + bankCredits - outstandingLoanBalance);
            long shipAssets = currentShip.shipClass.shipBaseCost / 2;
            long totalAssets = checked(cashAssets + shipAssets);
            long maximumLoan = Convert.ToInt64(Math.Floor(totalAssets * 0.3)) - outstandingLoanBalance;
            return Convert.ToInt32(Math.Min(Int32.MaxValue, Math.Max(0, maximumLoan)));
        }

        public void CleanHiddenData()
        {
            currentSectorNumber = 0;
            lastSectorNumber = 0;
            bankCredits = 0;
            turnsLeft = 0;
            tradeAllies = "";
            homeworldsReached = "";
            enemyAliens = "";
            currentShipID = 0;
            turnsLeft = 0;
            eventsSeen = "";
            freeNameChangeUsed = false;
            playerArrivalMessage = "";
            activeCasinoGame = "";
            casinoGameStarted = new DateTime(2000, 1, 1);
            casinoGameData = "";
            outstandingLoanBalance = 0;
            loanDaysOutstanding = 0;
            lifetimeLoansTaken = 0;
            wantedByMafia = false;
        }

        public void PrepareForSerialization()
        {
            playerName = StringUtil.StrongEscape(playerName, false);
            playerArrivalMessage = StringUtil.StrongEscape(playerArrivalMessage, false);
            corporationName = StringUtil.StrongEscape(corporationName, false);
            emailMsg = StringUtil.StrongEscape(emailMsg, false);

            try
            {
                alienDebts = SectorumApp.Instance.galaxyManager.alienRelationshipService.GetAllDebts(this);
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk("Error getting alien debts for serialization: " + ex.Message);
            }

            if (ships != null)
            {
                foreach (Ship ship in ships.Values)
                {
                    ship.PrepareForSerialization();
                }
            }

            if (corporation != null)
            {
                corporation.PrepareForSerialization();
            }

            // Filter casino game data to remove hidden server state.
            // This runs on the CLONED player DTO — the live entity's casinoGameData is untouched.
            if (!String.IsNullOrEmpty(activeCasinoGame))
            {
                Casino.CasinoGame casinoGame = Casino.CasinoGameFactory.GetCasinoGame(activeCasinoGame);
                if (casinoGame != null)
                {
                    casinoGameData = casinoGame.GetClientVisibleState(casinoGameData);
                }
            }
        }

        // Static level progression data - parsed once at class initialization
        private static readonly Dictionary<int, PlayerLevel> GoodPlayerLevels;
        private static readonly Dictionary<int, PlayerLevel> BadPlayerLevels;

        // Static constructor to initialize level progression data once
        static Player()
        {
            const string goodLevelsString =
                "1,Recruit,0|2,Private,4|3,Corporal,8|4,Sergeant,16|5,Lieutenant,32|6,Captain,64|7,Major,128|8,Colonel,256|9,Brigadier,512|10,General,1024|11,Marshal,2048|12,Commander,4096|13,Admiral,8192|14,Vice Admiral,16384|15,Rear Admiral,32768|16,Fleet Admiral,65536|17,Galactic Admiral,131072|18,Galactic Commander,262144|19,Galactic President,524288|20,Galactic Leader,1048576|21,Galactic Hero,2097152|22,Galactic Legend,4194304|23,Good Trans-Dimensional Being,999999999";

            const string badLevelsString =
                "1,Troublemaker 3rd Class,0|2,Troublemaker 2nd Class,4|3,Troublemaker 1st Class,8|4,Threat 3rd Class,16|5,Threat 2nd Class,32|6,Threat 1st Class,64|7,Outlaw 3rd Class,128|8,Outlaw 2nd Class,256|9,Outlaw 1st Class,512|10,Outlaw Mastermind,1024|11,Bandit,2048|12,Criminal,4096|13,Raider,8192|14,Famous Raider,16384|15,Infamous Raider,32768|16,Dread Raider,65536|17,Galactic Menace,131072|18,Foe of the State,262144|19,Foe of the People,524288|20,Foe of Humankind,1048576|21,Wicked Tyrant,2097152|22,Ultimate Evil,4194304|23,Evil Cosmic Horror,999999999";

            GoodPlayerLevels = ParseLevelProgressionString(goodLevelsString);
            BadPlayerLevels = ParseLevelProgressionString(badLevelsString);
        }

        /// <summary>
        /// Parses a level progression string into a dictionary of PlayerLevel objects.
        /// Format: "level,title,xp|level,title,xp|..."
        /// </summary>
        private static Dictionary<int, PlayerLevel> ParseLevelProgressionString(string levelString)
        {
            Dictionary<int, PlayerLevel> levelMap = new Dictionary<int, PlayerLevel>();
            List<string> levelEntries = levelString.Split('|').ToList();

            foreach (string entry in levelEntries)
            {
                List<string> parts = entry.Split(',').ToList();
                if (parts.Count >= 3)
                {
                    int level = Convert.ToInt32(parts[0]);
                    string title = parts[1];
                    long xp = Convert.ToInt64(parts[2]);
                    levelMap[level] = new PlayerLevel(level, title, xp);
                }
            }

            return levelMap;
        }

        /// <summary>
        /// Looks up a player level from the given map, either by level number or by experience.
        /// </summary>
        private static PlayerLevel LookupPlayerLevel(Dictionary<int, PlayerLevel> levelMap, int levelNumber, long experience)
        {
            if (levelNumber > 0)
            {
                // Direct lookup by level number
                if (levelMap.ContainsKey(levelNumber))
                {
                    return levelMap[levelNumber];
                }
            }
            else
            {
                // Find level based on experience (search from highest to lowest)
                for (int lvl = 23; lvl >= 1; lvl--)
                {
                    if (levelMap.ContainsKey(lvl))
                    {
                        PlayerLevel pl = levelMap[lvl];
                        if (experience >= pl.experience)
                        {
                            return pl;
                        }
                    }
                }
            }

            return new PlayerLevel(0, "", 0);
        }

        PlayerLevel GetNextPlayerLevel()
        {
            return GetPlayerLevel(PlayerLevel.level + 1);
        }

        public PlayerLevel GetPlayerLevel(int levelNumber = 0)
        {
            Dictionary<int, PlayerLevel> levelMap = (IsGood || IsNeutral) ? GoodPlayerLevels : BadPlayerLevels;
            return LookupPlayerLevel(levelMap, levelNumber, experience);
        }

        /// <summary>
        /// Returns bonus turns based on login streak.
        /// </summary>
        public static int GetLoginStreakBonus(int streak)
        {
            if (streak >= 30) return 50;
            if (streak >= 7) return 20;
            if (streak >= 3) return 10;
            if (streak >= 2) return 5;
            return 0;
        }

        /// <summary>
        /// Awards bonus turns if the bonus hasn't been claimed today.
        /// Call this from gameplay handlers (trading, exploring, etc).
        /// </summary>
        public bool ClaimTurnBonus(string bonusKey, int amount, Galaxy galaxy)
        {
            if (turnBonusesClaimed.Contains(bonusKey))
            {
                return false; // Already claimed today
            }

            int maxTurnBank = galaxy.GetIntProperty("maxTurnBank");
            turnsLeft += amount;
            if (turnsLeft > maxTurnBank)
            {
                turnsLeft = maxTurnBank;
            }

            turnBonusesClaimed += bonusKey + ",";
            return true;
        }

        /// <summary>
        /// Updates the login streak when player logs in.
        /// Should be called when launching the game.
        /// </summary>
        public void UpdateLoginStreak()
        {
            DateTime today = DateTime.UtcNow.Date;
            DateTime lastLogin = lastTurnRegenDate.Date;

            if (lastLogin == today.AddDays(-1))
            {
                // Logged in yesterday - continue streak
                loginStreak++;
            }
            else if (lastLogin != today)
            {
                // Missed a day or first login - reset streak
                loginStreak = 1;
            }
            // If lastLogin == today, don't change streak (already logged in today)

            lastTurnRegenDate = DateTime.UtcNow;
        }
    }

    public class PlayerLevel
    {
        public int level { get; set; } = 1;
        public String title { get; set; } = "";
        public long experience { get; set; }

        public PlayerLevel(int level, String title, long experience)
        {
            this.level = level;
            this.title = title;
            this.experience = experience;
        }
    }

}
