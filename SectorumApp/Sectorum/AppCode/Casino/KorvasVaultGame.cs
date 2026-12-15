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
    /// Korva's Vault — server-authoritative higher/lower card game.
    /// Cards are 1–13. Player guesses if the next card is higher or lower.
    /// Equal card = loss (not a tie). Streak multiplier table: 1.5x through 10x.
    /// Hidden card sequence is pre-generated and stored server-side.
    /// </summary>
    public class KorvasVaultGame : CasinoGame
    {
        private static readonly Random _rng = new Random();

        // Streak multipliers matching Flutter behavior
        private static readonly double[] Multipliers = new double[]
        {
            1.0,  // streak 0 (no payout — should not happen)
            1.5,  // streak 1
            2.0,  // streak 2
            3.0,  // streak 3
            4.0,  // streak 4
            6.0,  // streak 5
            8.0,  // streak 6
            10.0  // streak 7+
        };

        private const int CARD_COUNT = 20; // number of cards in the sequence

        public override String GameKey { get { return "korvasvault"; } }
        public override String GameName { get { return "Korva's Vault"; } }

        public override long MaximumWager { get { return 250000; } }

        public override bool AllowsClientGameDataSave { get { return false; } }

        /// <summary>
        /// Generates a hidden sequence of 20 cards (1–13) and stores the full state.
        /// Returns only the first card to the client.
        /// Format: V1|KORVA|AWAITING_ACTION|wager|hiddenCards|currentIndex|streakCount|firstCard
        /// Client sees: KORVA_START|firstCard|wager
        /// </summary>
        public override String GetStartGameData(long wager)
        {
            // Generate 20 cards
            int[] cards = new int[CARD_COUNT];
            for (int i = 0; i < CARD_COUNT; i++)
            {
                cards[i] = _rng.Next(1, 14); // 1–13
            }

            String hiddenCards = String.Join(",", cards);

            // Full server state: version|game|phase|wager|hiddenCards|currentIndex|streakCount
            return "V1|KORVA|AWAITING_ACTION|" + wager.ToString(CultureInfo.InvariantCulture) +
                   "|" + hiddenCards + "|0|0";
        }

        /// <summary>
        /// Accepts HIGHER, LOWER, CASHOUT, or FORFEIT.
        /// </summary>
        public override String RunGameCommand(Player player, SectorumUser user,
            Dictionary<String, String> casinoData,
            String arg1, String arg2, String arg3, String arg4, String arg5)
        {
            String gameData = player.casinoGameData;
            if (String.IsNullOrEmpty(gameData))
            {
                return ProtocolCodes.FAILURE;
            }

            String[] parts = gameData.Split('|');
            if (parts.Length < 7 || parts[0] != "V1" || parts[1] != "KORVA")
            {
                return ProtocolCodes.FAILURE;
            }

            String phase = parts[2];
            if (phase != "AWAITING_ACTION")
            {
                return ProtocolCodes.FAILURE;
            }

            long wager;
            if (!Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
            {
                return ProtocolCodes.FAILURE;
            }

            String[] cardStrings = parts[4].Split(',');
            int[] cards = new int[cardStrings.Length];
            for (int i = 0; i < cardStrings.Length; i++)
            {
                if (!Int32.TryParse(cardStrings[i], out cards[i]))
                {
                    return ProtocolCodes.FAILURE;
                }
            }

            int currentIndex;
            int streakCount;
            if (!Int32.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out currentIndex) ||
                !Int32.TryParse(parts[6], NumberStyles.None, CultureInfo.InvariantCulture, out streakCount))
            {
                return ProtocolCodes.FAILURE;
            }

            String command = (arg1 ?? "").Trim().ToUpperInvariant();

            if (command == "FORFEIT")
            {
                // Transition to GAME_OVER with payout 0
                player.casinoGameData = "V1|KORVA|GAME_OVER|" +
                    wager.ToString(CultureInfo.InvariantCulture) + "|" +
                    parts[4] + "|" + currentIndex.ToString() + "|" +
                    streakCount.ToString() + "|0";
                Player.SavePlayer(player);
                return "FORFEIT|0";
            }

            if (command == "CASHOUT")
            {
                if (streakCount <= 0)
                {
                    return ProtocolCodes.FAILURE; // nothing to cash out
                }

                long payout = CalculatePayout(wager, streakCount);

                player.casinoGameData = "V1|KORVA|GAME_OVER|" +
                    wager.ToString(CultureInfo.InvariantCulture) + "|" +
                    parts[4] + "|" + currentIndex.ToString() + "|" +
                    streakCount.ToString() + "|" + payout.ToString(CultureInfo.InvariantCulture);
                Player.SavePlayer(player);
                return "CASHOUT|" + payout.ToString(CultureInfo.InvariantCulture);
            }

            if (command == "HIGHER" || command == "LOWER")
            {
                if (currentIndex + 1 >= cards.Length)
                {
                    // Out of cards — auto cash out
                    long payout = CalculatePayout(wager, streakCount);
                    player.casinoGameData = "V1|KORVA|GAME_OVER|" +
                        wager.ToString(CultureInfo.InvariantCulture) + "|" +
                        parts[4] + "|" + currentIndex.ToString() + "|" +
                        streakCount.ToString() + "|" + payout.ToString(CultureInfo.InvariantCulture);
                    Player.SavePlayer(player);
                    return "CASHOUT|" + payout.ToString(CultureInfo.InvariantCulture);
                }

                int currentCard = cards[currentIndex];
                int nextCard = cards[currentIndex + 1];

                bool correct;
                if (nextCard == currentCard)
                {
                    // Equal card = loss (matches Flutter)
                    correct = false;
                }
                else if (command == "HIGHER")
                {
                    correct = nextCard > currentCard;
                }
                else // LOWER
                {
                    correct = nextCard < currentCard;
                }

                int newIndex = currentIndex + 1;

                if (correct)
                {
                    int newStreak = streakCount + 1;
                    long newPot = CalculatePayout(wager, newStreak);

                    player.casinoGameData = "V1|KORVA|AWAITING_ACTION|" +
                        wager.ToString(CultureInfo.InvariantCulture) + "|" +
                        parts[4] + "|" + newIndex.ToString() + "|" +
                        newStreak.ToString();
                    Player.SavePlayer(player);
                    return "CORRECT|" + nextCard.ToString() + "|" +
                        newStreak.ToString() + "|" + newPot.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    // Loss — payout 0
                    player.casinoGameData = "V1|KORVA|GAME_OVER|" +
                        wager.ToString(CultureInfo.InvariantCulture) + "|" +
                        parts[4] + "|" + newIndex.ToString() + "|" +
                        streakCount.ToString() + "|0";
                    Player.SavePlayer(player);

                    String outcome = (nextCard == cards[currentIndex]) ? "TIE" : "WRONG";
                    return outcome + "|" + nextCard.ToString() + "|0";
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public override bool IsValidSettlement(String gameData, long creditsWon)
        {
            if (creditsWon < 0) return false;
            if (String.IsNullOrEmpty(gameData)) return false;

            String[] parts = gameData.Split('|');
            if (parts.Length < 8 || parts[0] != "V1" || parts[1] != "KORVA" || parts[2] != "GAME_OVER")
            {
                return false;
            }

            long storedPayout;
            if (!Int64.TryParse(parts[7], NumberStyles.None, CultureInfo.InvariantCulture, out storedPayout))
            {
                return false;
            }

            return creditsWon == storedPayout;
        }

        public override long GetEffectiveWager(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return 0;
            String[] parts = gameData.Split('|');
            if (parts.Length < 4 || parts[0] != "V1" || parts[1] != "KORVA") return 0;

            long wager;
            if (Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
            {
                return wager;
            }
            return 0;
        }

        /// <summary>
        /// Returns only the client-visible state: phase, wager, current card, streak, pot.
        /// Never exposes the hidden card sequence.
        /// </summary>
        public override String GetClientVisibleState(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return gameData;
            String[] parts = gameData.Split('|');
            if (parts.Length < 7 || parts[0] != "V1" || parts[1] != "KORVA") return gameData;

            String phase = parts[2];
            String wager = parts[3];
            // parts[4] = hidden cards — strip this
            String currentIndex = parts[5];
            String streakCount = parts[6];

            // Parse current card from the hidden sequence for display
            String[] cardStrings = parts[4].Split(',');
            int idx;
            String currentCard = "0";
            if (Int32.TryParse(currentIndex, out idx) && idx >= 0 && idx < cardStrings.Length)
            {
                currentCard = cardStrings[idx];
            }

            if (phase == "GAME_OVER" && parts.Length >= 8)
            {
                String finalPayout = parts[7];
                return "V1|KORVA|" + phase + "|" + wager + "|" + currentCard + "|" +
                    streakCount + "|" + finalPayout;
            }

            long wagerVal;
            Int64.TryParse(wager, NumberStyles.None, CultureInfo.InvariantCulture, out wagerVal);
            int streakVal;
            Int32.TryParse(streakCount, NumberStyles.None, CultureInfo.InvariantCulture, out streakVal);
            long pot = CalculatePayout(wagerVal, streakVal);

            return "V1|KORVA|" + phase + "|" + wager + "|" + currentCard + "|" +
                streakCount + "|" + pot.ToString(CultureInfo.InvariantCulture);
        }

        private static long CalculatePayout(long wager, int streak)
        {
            if (streak <= 0) return 0;
            int idx = Math.Min(streak, Multipliers.Length - 1);
            return (long)Math.Round(wager * Multipliers[idx]);
        }
    }
}
