using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web;

using Sectorum;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;

namespace Sectorum.Casino
{
    /// <summary>
    /// Drift Racer — server-authoritative race betting game.
    /// 6 racers chosen from a pool of 12, each with odds and weights.
    /// Finish order is pre-determined by weighted random.
    /// Player selects racer + bet type (WIN/PLACE/SHOW) before viewing finish order.
    /// Payout uses integer division for odds/2 and odds/3 (matches Flutter's ~/ operator).
    /// </summary>
    public class DriftRacerGame : CasinoGame
    {
        private static readonly Random _rng = new Random();

        // Racer names (12 entries, 6 randomly selected per race)
        private static readonly String[] RacerNames = new String[]
        {
            "Krix Voidburner", "Nebula Phantom", "Solar Stalker", "Void Serpent",
            "Cosmic Corsair", "The Star Saber", "Meteor Menace", "Quantum Quester",
            "Eclipse Enforcer", "Nova Nomad", "Dark Matter", "Galactic Grappler"
        };

        // Racer colors (hex, matching Flutter)
        private static readonly String[] RacerColors = new String[]
        {
            "F44336", "9C27B0", "FF9800", "4CAF50",
            "2196F3", "FFC107", "DC143C", "00BCD4",
            "1A237E", "E91E63", "9E9E9E", "009688"
        };

        // Odds table: odds value and corresponding weight for weighted random finish
        private static readonly int[] OddsValues = new int[] { 2, 3, 4, 6, 8, 12 };
        private static readonly int[] OddsWeights = new int[] { 30, 25, 18, 13, 9, 5 };

        public override String GameKey { get { return "driftracer"; } }
        public override String GameName { get { return "Drift Racer"; } }
        public override long MaximumWager { get { return 500000; } }

        public override bool AllowsClientGameDataSave { get { return false; } }

        /// <summary>
        /// Selects 6 racers, assigns odds, pre-determines finish order.
        /// Finish order is stored server-side but NOT sent to client.
        /// Format: V1|DRIFT|AWAITING_BET|wager|racerData|finishOrder
        /// racerData = name:color:odds,name:color:odds,...
        /// finishOrder = comma-separated racer indices (0-5)
        /// </summary>
        public override String GetStartGameData(long wager)
        {
            // Pick 6 random racers from pool of 12
            List<int> poolIndices = Enumerable.Range(0, RacerNames.Length).ToList();
            ShuffleList(poolIndices);
            List<int> selected = poolIndices.GetRange(0, 6);

            // Shuffle odds assignments
            List<int> oddsIndices = Enumerable.Range(0, 6).ToList();
            ShuffleList(oddsIndices);

            // Build racer data and assign odds/weights
            String[] racerEntries = new String[6];
            int[] weights = new int[6];
            for (int i = 0; i < 6; i++)
            {
                int racerIdx = selected[i];
                int oddsIdx = oddsIndices[i];
                racerEntries[i] = RacerNames[racerIdx] + ":" + RacerColors[racerIdx] + ":" +
                    OddsValues[oddsIdx].ToString();
                weights[i] = OddsWeights[oddsIdx];
            }

            // Sort by odds for display consistency (favorites first), like Flutter does
            // Create index array, sort by odds value
            int[] sortOrder = Enumerable.Range(0, 6).OrderBy(i =>
            {
                String[] rParts = racerEntries[i].Split(':');
                return Int32.Parse(rParts[2]);
            }).ToArray();

            String[] sortedEntries = new String[6];
            int[] sortedWeights = new int[6];
            for (int i = 0; i < 6; i++)
            {
                sortedEntries[i] = racerEntries[sortOrder[i]];
                sortedWeights[i] = weights[sortOrder[i]];
            }

            // Pre-determine finish order using weighted random
            List<int> remaining = Enumerable.Range(0, 6).ToList();
            List<int> finishOrder = new List<int>();

            while (remaining.Count > 1)
            {
                int totalWeight = 0;
                foreach (int idx in remaining) totalWeight += sortedWeights[idx];

                int pick = _rng.Next(totalWeight);
                int cumulative = 0;
                for (int i = 0; i < remaining.Count; i++)
                {
                    cumulative += sortedWeights[remaining[i]];
                    if (pick < cumulative)
                    {
                        finishOrder.Add(remaining[i]);
                        remaining.RemoveAt(i);
                        break;
                    }
                }
            }
            finishOrder.Add(remaining[0]);

            String racerDataStr = String.Join(",", sortedEntries);
            String finishOrderStr = String.Join(",", finishOrder);

            return "V1|DRIFT|AWAITING_BET|" +
                wager.ToString(CultureInfo.InvariantCulture) + "|" +
                racerDataStr + "|" + finishOrderStr;
        }

        /// <summary>
        /// Accepts SELECT:{racerIndex}:{WIN|PLACE|SHOW} or STARTRACE.
        /// </summary>
        public override String RunGameCommand(Player player, SectorumUser user,
            Dictionary<String, String> casinoData,
            String arg1, String arg2, String arg3, String arg4, String arg5)
        {
            String gameData = player.casinoGameData;
            if (String.IsNullOrEmpty(gameData)) return ProtocolCodes.FAILURE;

            String[] parts = gameData.Split('|');
            // V1|DRIFT|phase|wager|racerData|finishOrder[|selectedRacer|betType]
            if (parts.Length < 6 || parts[0] != "V1" || parts[1] != "DRIFT") return ProtocolCodes.FAILURE;

            String phase = parts[2];
            long wager;
            if (!Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
                return ProtocolCodes.FAILURE;

            String command = (arg1 ?? "").Trim().ToUpperInvariant();

            if (command.StartsWith("SELECT:") && phase == "AWAITING_BET")
            {
                // Parse SELECT:{racerIndex}:{betType}
                String[] selectParts = command.Split(':');
                if (selectParts.Length != 3) return ProtocolCodes.FAILURE;

                int racerIndex;
                if (!Int32.TryParse(selectParts[1], NumberStyles.None, CultureInfo.InvariantCulture, out racerIndex))
                    return ProtocolCodes.FAILURE;
                if (racerIndex < 0 || racerIndex > 5) return ProtocolCodes.FAILURE;

                String betType = selectParts[2];
                if (betType != "WIN" && betType != "PLACE" && betType != "SHOW")
                    return ProtocolCodes.FAILURE;

                // Transition to BET_LOCKED
                player.casinoGameData = "V1|DRIFT|BET_LOCKED|" +
                    wager.ToString(CultureInfo.InvariantCulture) + "|" +
                    parts[4] + "|" + parts[5] + "|" +
                    racerIndex.ToString() + "|" + betType;
                Player.SavePlayer(player);
                return "BET_LOCKED|" + racerIndex.ToString() + "|" + betType;
            }

            if (command == "STARTRACE" && phase == "BET_LOCKED")
            {
                if (parts.Length < 8) return ProtocolCodes.FAILURE;

                int selectedRacer;
                if (!Int32.TryParse(parts[6], NumberStyles.None, CultureInfo.InvariantCulture, out selectedRacer))
                    return ProtocolCodes.FAILURE;
                String betType = parts[7];

                // Parse finish order
                String[] finishParts = parts[5].Split(',');
                int[] finishOrder = new int[finishParts.Length];
                for (int i = 0; i < finishParts.Length; i++)
                {
                    if (!Int32.TryParse(finishParts[i], NumberStyles.None, CultureInfo.InvariantCulture, out finishOrder[i]))
                        return ProtocolCodes.FAILURE;
                }

                // Parse racer odds
                String[] racerEntries = parts[4].Split(',');
                int selectedOdds = 0;
                if (selectedRacer >= 0 && selectedRacer < racerEntries.Length)
                {
                    String[] racerParts = racerEntries[selectedRacer].Split(':');
                    if (racerParts.Length >= 3)
                    {
                        Int32.TryParse(racerParts[2], NumberStyles.None, CultureInfo.InvariantCulture, out selectedOdds);
                    }
                }

                // Find player's finish position
                int playerFinishPos = Array.IndexOf(finishOrder, selectedRacer);

                // Calculate payout — uses integer division to match Flutter's ~/ operator
                long payout = 0;
                if (betType == "WIN" && playerFinishPos == 0)
                {
                    payout = wager * selectedOdds + wager;
                }
                else if (betType == "PLACE" && playerFinishPos <= 1)
                {
                    int placeMultiplier = Math.Max(1, selectedOdds / 2); // integer division matches Flutter ~/
                    payout = wager * placeMultiplier + wager;
                }
                else if (betType == "SHOW" && playerFinishPos <= 2)
                {
                    int showMultiplier = Math.Max(1, selectedOdds / 3); // integer division matches Flutter ~/
                    payout = wager * showMultiplier + wager;
                }

                // Transition to GAME_OVER
                player.casinoGameData = "V1|DRIFT|GAME_OVER|" +
                    wager.ToString(CultureInfo.InvariantCulture) + "|" +
                    parts[4] + "|" + parts[5] + "|" +
                    selectedRacer.ToString() + "|" + betType + "|" +
                    payout.ToString(CultureInfo.InvariantCulture);
                Player.SavePlayer(player);

                return "RACE_RESULT|" + String.Join(",", finishOrder) + "|" +
                    payout.ToString(CultureInfo.InvariantCulture);
            }

            return ProtocolCodes.FAILURE;
        }

        public override bool IsValidSettlement(String gameData, long creditsWon)
        {
            if (creditsWon < 0) return false;
            if (String.IsNullOrEmpty(gameData)) return false;

            String[] parts = gameData.Split('|');
            // V1|DRIFT|GAME_OVER|wager|racers|finish|racer|betType|payout
            if (parts.Length < 9 || parts[0] != "V1" || parts[1] != "DRIFT" || parts[2] != "GAME_OVER")
                return false;

            long storedPayout;
            if (!Int64.TryParse(parts[8], NumberStyles.None, CultureInfo.InvariantCulture, out storedPayout))
                return false;

            return creditsWon == storedPayout;
        }

        public override long GetEffectiveWager(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return 0;
            String[] parts = gameData.Split('|');
            if (parts.Length < 4 || parts[0] != "V1" || parts[1] != "DRIFT") return 0;

            long wager;
            if (Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
                return wager;
            return 0;
        }

        /// <summary>
        /// Strips finish order in AWAITING_BET and BET_LOCKED phases.
        /// Shows everything in GAME_OVER.
        /// </summary>
        public override String GetClientVisibleState(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return gameData;
            String[] parts = gameData.Split('|');
            if (parts.Length < 6 || parts[0] != "V1" || parts[1] != "DRIFT") return gameData;

            String phase = parts[2];

            if (phase == "GAME_OVER")
            {
                // After game over, all info can be shown
                return gameData;
            }

            // In AWAITING_BET and BET_LOCKED: strip finish order (parts[5])
            if (phase == "AWAITING_BET")
            {
                return "V1|DRIFT|AWAITING_BET|" + parts[3] + "|" + parts[4];
            }
            if (phase == "BET_LOCKED" && parts.Length >= 8)
            {
                return "V1|DRIFT|BET_LOCKED|" + parts[3] + "|" + parts[4] + "|" +
                    parts[6] + "|" + parts[7];
            }

            return gameData;
        }

        private static void ShuffleList<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
