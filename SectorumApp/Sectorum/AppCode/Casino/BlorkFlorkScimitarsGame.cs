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
    /// Blork Flork Scimitars — server-authoritative rock-paper-scissors variant.
    /// Blork beats Scimitars, Scimitars beats Flork, Flork beats Blork.
    /// Dealer choice is pre-determined at game start but hidden until player picks.
    /// 
    /// Payout (with pre-deducted wager):
    ///   Win:  round(wager * 2.5) gross payout (matches Flutter's 1.5x profit on un-deducted wager)
    ///   Loss: 0
    ///   Tie:  wager (refund)
    /// 
    /// Regression example:
    ///   Starting credits 10,000. Wager 1,000.
    ///   After start: 9,000. Win: creditsWon=2,500, final=11,500, net=+1,500.
    ///   Loss: creditsWon=0, final=9,000, net=-1,000. Tie: creditsWon=1,000, final=10,000.
    /// </summary>
    public class BlorkFlorkScimitarsGame : CasinoGame
    {
        private static readonly Random _rng = new Random();
        private static readonly String[] Choices = new String[] { "BLORK", "FLORK", "SCIMITARS" };

        public override String GameKey { get { return "blorkflorkscimitars"; } }
        public override String GameName { get { return "Blork Flork Scimitars"; } }
        public override long MaximumWager { get { return 100000; } }

        public override bool AllowsClientGameDataSave { get { return false; } }

        /// <summary>
        /// Generates dealer choice. Stores in game data but does NOT send to client.
        /// Format: V1|BFS|AWAITING_PICK|wager|dealerChoice
        /// </summary>
        public override String GetStartGameData(long wager)
        {
            String dealerChoice = Choices[_rng.Next(Choices.Length)];
            return "V1|BFS|AWAITING_PICK|" + wager.ToString(CultureInfo.InvariantCulture) + "|" + dealerChoice;
        }

        /// <summary>
        /// Accepts PICK:BLORK, PICK:FLORK, or PICK:SCIMITARS.
        /// </summary>
        public override String RunGameCommand(Player player, SectorumUser user,
            Dictionary<String, String> casinoData,
            String arg1, String arg2, String arg3, String arg4, String arg5)
        {
            String gameData = player.casinoGameData;
            if (String.IsNullOrEmpty(gameData)) return ProtocolCodes.FAILURE;

            String[] parts = gameData.Split('|');
            // V1|BFS|AWAITING_PICK|wager|dealerChoice
            if (parts.Length < 5 || parts[0] != "V1" || parts[1] != "BFS") return ProtocolCodes.FAILURE;

            String phase = parts[2];
            if (phase != "AWAITING_PICK") return ProtocolCodes.FAILURE;

            long wager;
            if (!Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
                return ProtocolCodes.FAILURE;

            String dealerChoice = parts[4];

            String command = (arg1 ?? "").Trim().ToUpperInvariant();

            if (!command.StartsWith("PICK:")) return ProtocolCodes.FAILURE;

            String playerChoice = command.Substring(5);
            if (playerChoice != "BLORK" && playerChoice != "FLORK" && playerChoice != "SCIMITARS")
                return ProtocolCodes.FAILURE;

            // Determine outcome
            String outcome;
            long payout;

            if (playerChoice == dealerChoice)
            {
                outcome = "TIE";
                payout = wager; // refund
            }
            else if (IsWin(playerChoice, dealerChoice))
            {
                outcome = "WIN";
                payout = (long)Math.Round(wager * 2.5);
            }
            else
            {
                outcome = "LOSS";
                payout = 0;
            }

            // Transition to GAME_OVER
            player.casinoGameData = "V1|BFS|GAME_OVER|" +
                wager.ToString(CultureInfo.InvariantCulture) + "|" +
                dealerChoice + "|" + playerChoice + "|" +
                payout.ToString(CultureInfo.InvariantCulture);
            Player.SavePlayer(player);

            return "RESULT|" + playerChoice + "|" + dealerChoice + "|" + outcome + "|" +
                payout.ToString(CultureInfo.InvariantCulture);
        }

        public override bool IsValidSettlement(String gameData, long creditsWon)
        {
            if (creditsWon < 0) return false;
            if (String.IsNullOrEmpty(gameData)) return false;

            String[] parts = gameData.Split('|');
            // V1|BFS|GAME_OVER|wager|dealerChoice|playerChoice|payout
            if (parts.Length < 7 || parts[0] != "V1" || parts[1] != "BFS" || parts[2] != "GAME_OVER")
                return false;

            long storedPayout;
            if (!Int64.TryParse(parts[6], NumberStyles.None, CultureInfo.InvariantCulture, out storedPayout))
                return false;

            return creditsWon == storedPayout;
        }

        public override long GetEffectiveWager(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return 0;
            String[] parts = gameData.Split('|');
            if (parts.Length < 4 || parts[0] != "V1" || parts[1] != "BFS") return 0;

            long wager;
            if (Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
                return wager;
            return 0;
        }

        /// <summary>
        /// In AWAITING_PICK, strips the dealer choice. In GAME_OVER, shows everything.
        /// </summary>
        public override String GetClientVisibleState(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return gameData;
            String[] parts = gameData.Split('|');
            if (parts.Length < 5 || parts[0] != "V1" || parts[1] != "BFS") return gameData;

            String phase = parts[2];

            if (phase == "AWAITING_PICK")
            {
                // Strip dealer choice
                return "V1|BFS|AWAITING_PICK|" + parts[3];
            }

            // GAME_OVER — everything visible
            return gameData;
        }

        /// <summary>
        /// Blork beats Scimitars, Scimitars beats Flork, Flork beats Blork.
        /// </summary>
        private static bool IsWin(String player, String dealer)
        {
            return (player == "BLORK" && dealer == "SCIMITARS") ||
                   (player == "SCIMITARS" && dealer == "FLORK") ||
                   (player == "FLORK" && dealer == "BLORK");
        }
    }
}
