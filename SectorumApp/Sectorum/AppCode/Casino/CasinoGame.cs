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
    public abstract class CasinoGame
    {
        public virtual String GameKey
        {
            get
            {
                return "";
            }
        }

        public virtual String GameName
        {
            get
            {
                return "";
            }
        }

        public virtual String RunGameCommand(Player player, SectorumUser user, Dictionary<String, String> casinoData, String arg1, String arg2, String arg3, String arg4, String arg5)
        {
            return ProtocolCodes.FAILURE;
        }

        public virtual long MinimumWager
        {
            get { return 100; }
        }

        public virtual long MaximumWager
        {
            get { return Int64.MaxValue; }
        }

        public virtual bool AllowsClientGameDataSave
        {
            get { return true; }
        }

        /// <summary>
        /// If false, the server rejects attempts to begin a new instance of this game.
        /// Existing games may still be restored, played, forfeited, and settled.
        /// </summary>
        public virtual bool AllowsNewGameStart
        {
            get { return true; }
        }

        /// <summary>
        /// If false, StartCasinoGame does NOT deduct the wager from credits.
        /// Used by games like Zetrona that manage per-bet deductions via commands.
        /// </summary>
        public virtual bool DeductInitialWager
        {
            get { return true; }
        }

        public virtual String GetStartGameData(long wager)
        {
            return "INIT";
        }

        public virtual bool IsValidSettlement(String gameData, long creditsWon)
        {
            return true;
        }

        /// <summary>
        /// Returns the effective amount wagered for settlement/logging.
        /// For normal games this is the initial wager parsed from gameData.
        /// For Zetrona this is the sum of locked segment bets.
        /// Galaxy log net win/loss calculations must use this, not the startcasinogame wager parameter.
        /// </summary>
        public virtual long GetEffectiveWager(String gameData)
        {
            return 0;
        }

        /// <summary>
        /// Extracts the client-safe portion of CasinoGameData for recovery/reload.
        /// Called on a CLONED Player during PrepareForSerialization — never on the live entity.
        /// </summary>
        public virtual String GetClientVisibleState(String gameData)
        {
            return gameData;
        }
    }
}
