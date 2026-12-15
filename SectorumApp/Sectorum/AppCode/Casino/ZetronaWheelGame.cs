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
    /// Zetrona Wheel — server-authoritative wheel spin with multi-segment betting.
    /// 7 segments: 1, 2, 5, 10, 20, 40a, 40b. Weights: 50, 25, 20, 10, 5, 2, 2.
    /// 
    /// This game uses DeductInitialWager = false. No credits deducted at startcasinogame.
    /// BET commands deduct from credits as placed. SPIN determines result and persists
    /// finalPayout but does NOT credit winnings. Settlement credits payout once.
    /// 
    /// Bet amounts from Flutter: 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000
    /// </summary>
    public class ZetronaWheelGame : CasinoGame
    {
        private static readonly Random _rng = new Random();

        // Segment definitions matching Flutter: [1, 2, 5, 10, 20, 401, 402]
        // 401 and 402 both pay 40x (two different 40 segments on the wheel)
        private static readonly int[] Segments = new int[] { 1, 2, 5, 10, 20, 401, 402 };
        private static readonly int[] Weights = new int[] { 50, 25, 20, 10, 5, 2, 2 };
        private static readonly int[] ValidBetAmounts = new int[] { 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000 };

        private const int SEGMENT_COUNT = 7;
        public const long MAXIMUM_TOTAL_BETS = 500000;

        public override String GameKey { get { return "zetronawheel"; } }
        public override String GameName { get { return "Zetrona Wheel"; } }
        public override bool AllowsClientGameDataSave { get { return false; } }

        /// <summary>
        /// Zetrona does not deduct credits at game start.
        /// Individual BET commands are the only deductions.
        /// </summary>
        public override bool DeductInitialWager { get { return false; } }

        /// <summary>
        /// Wager is 0 at game start — real bets are placed per-segment via BET commands.
        /// </summary>
        public override long MinimumWager { get { return 0; } }

        /// <summary>
        /// Generates weighted random wheel outcome. Stores hidden outcome.
        /// wager parameter is 0 for Zetrona.
        /// Format: V1|ZETRONA|AWAITING_BETS|hiddenOutcome|bets
        /// bets = 7 comma-separated amounts (one per segment), initially all 0
        /// </summary>
        public override String GetStartGameData(long wager)
        {
            int outcome = GenerateOutcome();
            String bets = "0,0,0,0,0,0,0";
            return "V1|ZETRONA|AWAITING_BETS|" + outcome.ToString() + "|" + bets;
        }

        /// <summary>
        /// Accepts BET:{segmentIndex}:{amount}, REMOVEBET:{segmentIndex}, or SPIN.
        /// </summary>
        public override String RunGameCommand(Player player, SectorumUser user,
            Dictionary<String, String> casinoData,
            String arg1, String arg2, String arg3, String arg4, String arg5)
        {
            String gameData = player.casinoGameData;
            if (String.IsNullOrEmpty(gameData)) return ProtocolCodes.FAILURE;

            String[] parts = gameData.Split('|');
            // V1|ZETRONA|phase|hiddenOutcome|bets[|finalPayout]
            if (parts.Length < 5 || parts[0] != "V1" || parts[1] != "ZETRONA") return ProtocolCodes.FAILURE;

            String phase = parts[2];
            int hiddenOutcome;
            if (!Int32.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out hiddenOutcome))
                return ProtocolCodes.FAILURE;

            // Parse bets array
            String[] betStrings = parts[4].Split(',');
            if (betStrings.Length != SEGMENT_COUNT) return ProtocolCodes.FAILURE;
            long[] bets = new long[SEGMENT_COUNT];
            for (int i = 0; i < SEGMENT_COUNT; i++)
            {
                if (!Int64.TryParse(betStrings[i], NumberStyles.None, CultureInfo.InvariantCulture, out bets[i]))
                    return ProtocolCodes.FAILURE;
            }

            String command = (arg1 ?? "").Trim().ToUpperInvariant();
            Ship ship = player.CurrentShip;
            if (ship == null) return ProtocolCodes.FAILURE;

            if (command.StartsWith("BET:") && phase == "AWAITING_BETS")
            {
                // Parse BET:{segmentIndex}:{amount}
                String[] betParts = command.Split(':');
                if (betParts.Length != 3) return ProtocolCodes.FAILURE;

                int segIndex;
                long amount;
                if (!Int32.TryParse(betParts[1], NumberStyles.None, CultureInfo.InvariantCulture, out segIndex) ||
                    !Int64.TryParse(betParts[2], NumberStyles.None, CultureInfo.InvariantCulture, out amount))
                    return ProtocolCodes.FAILURE;

                if (segIndex < 0 || segIndex >= SEGMENT_COUNT) return ProtocolCodes.FAILURE;
                if (amount <= 0) return ProtocolCodes.FAILURE;

                // Validate bet amount is in the allowed list
                bool validAmount = false;
                foreach (int valid in ValidBetAmounts)
                {
                    if (amount == valid) { validAmount = true; break; }
                }
                if (!validAmount) return ProtocolCodes.FAILURE;

                // Enforce aggregate table limit BEFORE any credit/state mutation
                long currentTotal = 0;
                for (int i = 0; i < SEGMENT_COUNT; i++) currentTotal += bets[i];
                long proposedTotal = currentTotal - bets[segIndex] + amount;
                if (proposedTotal > MAXIMUM_TOTAL_BETS)
                    return ProtocolCodes.FAILURE + "_TABLE_LIMIT";

                // Refund previous bet on this segment if any
                long previousBet = bets[segIndex];
                if (previousBet > 0)
                {
                    ship.credits += previousBet;
                }

                // Check player can afford the new bet
                if (ship.credits < amount)
                {
                    // Restore previous bet if we refunded it
                    if (previousBet > 0)
                    {
                        ship.credits -= previousBet;
                    }
                    return ProtocolCodes.FAILURE;
                }

                // Deduct new bet
                ship.credits -= amount;
                Ship.SaveShip(ship);

                bets[segIndex] = amount;
                long totalBet = 0;
                for (int i = 0; i < SEGMENT_COUNT; i++) totalBet += bets[i];

                String newBets = String.Join(",", bets.Select(b => b.ToString(CultureInfo.InvariantCulture)));
                player.casinoGameData = "V1|ZETRONA|AWAITING_BETS|" +
                    hiddenOutcome.ToString() + "|" + newBets;
                Player.SavePlayer(player);

                return "BET_PLACED|" + segIndex.ToString() + "|" +
                    amount.ToString(CultureInfo.InvariantCulture) + "|" +
                    totalBet.ToString(CultureInfo.InvariantCulture);
            }

            if (command.StartsWith("REMOVEBET:") && phase == "AWAITING_BETS")
            {
                String indexStr = command.Substring(10);
                int segIndex;
                if (!Int32.TryParse(indexStr, NumberStyles.None, CultureInfo.InvariantCulture, out segIndex))
                    return ProtocolCodes.FAILURE;

                if (segIndex < 0 || segIndex >= SEGMENT_COUNT) return ProtocolCodes.FAILURE;
                if (bets[segIndex] <= 0) return ProtocolCodes.FAILURE; // nothing to remove

                // Refund
                ship.credits += bets[segIndex];
                Ship.SaveShip(ship);

                bets[segIndex] = 0;
                long totalBet = 0;
                for (int i = 0; i < SEGMENT_COUNT; i++) totalBet += bets[i];

                String newBets = String.Join(",", bets.Select(b => b.ToString(CultureInfo.InvariantCulture)));
                player.casinoGameData = "V1|ZETRONA|AWAITING_BETS|" +
                    hiddenOutcome.ToString() + "|" + newBets;
                Player.SavePlayer(player);

                return "BET_REMOVED|" + segIndex.ToString() + "|" +
                    totalBet.ToString(CultureInfo.InvariantCulture);
            }

            if (command == "SPIN" && phase == "AWAITING_BETS")
            {
                // Must have at least one bet
                long totalBet = 0;
                for (int i = 0; i < SEGMENT_COUNT; i++) totalBet += bets[i];
                if (totalBet <= 0) return ProtocolCodes.FAILURE;

                // Determine payout — does NOT credit winnings, only persists
                int winningSegmentIdx = GetSegmentIndex(hiddenOutcome);
                long winningBet = (winningSegmentIdx >= 0 && winningSegmentIdx < SEGMENT_COUNT)
                    ? bets[winningSegmentIdx] : 0;

                long totalPayout = 0;
                if (winningBet > 0)
                {
                    int multiplier = GetMultiplier(hiddenOutcome);
                    totalPayout = winningBet * multiplier + winningBet;
                }

                // Build per-segment results string
                String[] segResults = new String[SEGMENT_COUNT];
                for (int i = 0; i < SEGMENT_COUNT; i++)
                {
                    if (bets[i] <= 0)
                    {
                        segResults[i] = "NOBET";
                    }
                    else if (i == winningSegmentIdx)
                    {
                        int mult = GetMultiplier(hiddenOutcome);
                        long segWin = bets[i] * mult + bets[i];
                        segResults[i] = "WIN:" + segWin.ToString(CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        segResults[i] = "LOSE";
                    }
                }

                String segResultStr = String.Join(",", segResults);

                // Transition to GAME_OVER — do NOT credit winnings here
                String newBets = String.Join(",", bets.Select(b => b.ToString(CultureInfo.InvariantCulture)));
                player.casinoGameData = "V1|ZETRONA|GAME_OVER|" +
                    hiddenOutcome.ToString() + "|" + newBets + "|" +
                    totalPayout.ToString(CultureInfo.InvariantCulture);
                Player.SavePlayer(player);

                return "SPIN_RESULT|" + hiddenOutcome.ToString() + "|" +
                    segResultStr + "|" + totalPayout.ToString(CultureInfo.InvariantCulture);
            }

            return ProtocolCodes.FAILURE;
        }

        public override bool IsValidSettlement(String gameData, long creditsWon)
        {
            if (creditsWon < 0) return false;
            if (String.IsNullOrEmpty(gameData)) return false;

            String[] parts = gameData.Split('|');
            // A player may leave before spinning. The segment bets have
            // already been deducted and are intentionally forfeited, so a
            // zero-payout settlement is valid while bets are still open.
            if (parts.Length >= 4 && parts[0] == "V1" && parts[1] == "ZETRONA" &&
                parts[2] == "AWAITING_BETS")
            {
                return creditsWon == 0;
            }

            // V1|ZETRONA|GAME_OVER|outcome|bets|finalPayout
            if (parts.Length < 6 || parts[0] != "V1" || parts[1] != "ZETRONA" || parts[2] != "GAME_OVER")
                return false;

            long storedPayout;
            if (!Int64.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out storedPayout))
                return false;

            return creditsWon == storedPayout;
        }

        /// <summary>
        /// Returns the sum of all segment bets as the effective wager.
        /// This is used for galaxy log reporting — NOT the initial wager (which is 0).
        /// </summary>
        public override long GetEffectiveWager(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return 0;
            String[] parts = gameData.Split('|');
            if (parts.Length < 5 || parts[0] != "V1" || parts[1] != "ZETRONA") return 0;

            String[] betStrings = parts[4].Split(',');
            long total = 0;
            foreach (String betStr in betStrings)
            {
                long bet;
                if (Int64.TryParse(betStr, NumberStyles.None, CultureInfo.InvariantCulture, out bet))
                    total += bet;
            }
            return total;
        }

        /// <summary>
        /// Strips hidden outcome until GAME_OVER.
        /// </summary>
        public override String GetClientVisibleState(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return gameData;
            String[] parts = gameData.Split('|');
            if (parts.Length < 5 || parts[0] != "V1" || parts[1] != "ZETRONA") return gameData;

            String phase = parts[2];

            if (phase == "GAME_OVER")
            {
                return gameData; // all visible after game over
            }

            // In AWAITING_BETS: strip outcome (parts[3])
            return "V1|ZETRONA|AWAITING_BETS|" + parts[4];
        }

        private static int GenerateOutcome()
        {
            int totalWeight = 0;
            foreach (int w in Weights) totalWeight += w;

            int pick = _rng.Next(totalWeight);
            int cumulative = 0;
            for (int i = 0; i < Segments.Length; i++)
            {
                cumulative += Weights[i];
                if (pick < cumulative) return Segments[i];
            }
            return Segments[Segments.Length - 1];
        }

        private static int GetSegmentIndex(int outcome)
        {
            for (int i = 0; i < Segments.Length; i++)
            {
                if (Segments[i] == outcome) return i;
            }
            return -1;
        }

        /// <summary>
        /// Returns the payout multiplier for a segment. Both 40s (401, 402) pay 40x.
        /// </summary>
        private static int GetMultiplier(int segment)
        {
            if (segment == 401 || segment == 402) return 40;
            return segment;
        }
    }
}
