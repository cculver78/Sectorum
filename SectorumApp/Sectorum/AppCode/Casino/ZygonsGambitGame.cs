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
    /// Zygon's Gambit — server-authoritative minefield/multiplier grid.
    /// 5x5 grid: 5 mines + 20 safe tiles with multipliers from a fixed pool.
    /// Running pot starts at wager, each safe tile multiplies it.
    /// Mine = loss. Cash out at any time for running pot.
    /// Auto-cashout at 20 safe reveals.
    /// </summary>
    public class ZygonsGambitGame : CasinoGame
    {
        private static readonly Random _rng = new Random();

        // Multiplier pool: 20 values, avg ~1.23, ~1.6% house edge
        private static readonly double[] MultiplierPool = new double[]
        {
            1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, // 12x 1.05
            1.15, 1.15, 1.15, 1.15, // 4x 1.15
            1.3, 1.3,               // 2x 1.3
            1.8,                     // 1x 1.8
            3.0                      // 1x 3.0
        };

        private const int GRID_SIZE = 25;
        private const int MINE_COUNT = 5;
        private const int SAFE_COUNT = 20;

        public override String GameKey { get { return "zygonsgambit"; } }
        public override String GameName { get { return "Zygon's Gambit"; } }
        public override long MaximumWager { get { return 250000; } }

        public override bool AllowsClientGameDataSave { get { return false; } }

        /// <summary>
        /// Generates the 5x5 grid with 5 mines and 20 safe tiles.
        /// Format: V1|ZYGON|AWAITING_ACTION|wager|gridData|revealedMask|runningPot|revealedCount
        /// gridData = 25 entries of "M" (mine) or multiplier value, comma-separated
        /// revealedMask = 25 chars, 0=unrevealed, 1=revealed
        /// </summary>
        public override String GetStartGameData(long wager)
        {
            // Build grid: 5 mines + 20 safe tiles with shuffled multipliers
            String[] grid = new String[GRID_SIZE];

            // Shuffle multiplier pool
            double[] mults = (double[])MultiplierPool.Clone();
            for (int i = mults.Length - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                double tmp = mults[i];
                mults[i] = mults[j];
                mults[j] = tmp;
            }

            // Place mines first, then safe tiles
            List<int> positions = new List<int>();
            for (int i = 0; i < GRID_SIZE; i++) positions.Add(i);
            // Fisher-Yates shuffle positions
            for (int i = positions.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                int tmp = positions[i];
                positions[i] = positions[j];
                positions[j] = tmp;
            }

            // First 5 shuffled positions are mines
            for (int i = 0; i < GRID_SIZE; i++) grid[i] = "";
            for (int i = 0; i < MINE_COUNT; i++)
            {
                grid[positions[i]] = "M";
            }
            int multIdx = 0;
            for (int i = MINE_COUNT; i < GRID_SIZE; i++)
            {
                grid[positions[i]] = mults[multIdx].ToString("F2", CultureInfo.InvariantCulture);
                multIdx++;
            }

            String gridData = String.Join(",", grid);
            String revealedMask = new String('0', GRID_SIZE);
            double initialPot = (double)wager;

            return "V1|ZYGON|AWAITING_ACTION|" +
                wager.ToString(CultureInfo.InvariantCulture) + "|" +
                gridData + "|" +
                revealedMask + "|" +
                initialPot.ToString("F2", CultureInfo.InvariantCulture) + "|0";
        }

        /// <summary>
        /// Accepts REVEAL:{index} or CASHOUT.
        /// </summary>
        public override String RunGameCommand(Player player, SectorumUser user,
            Dictionary<String, String> casinoData,
            String arg1, String arg2, String arg3, String arg4, String arg5)
        {
            String gameData = player.casinoGameData;
            if (String.IsNullOrEmpty(gameData)) return ProtocolCodes.FAILURE;

            String[] parts = gameData.Split('|');
            // V1|ZYGON|phase|wager|gridData|revealedMask|runningPot|revealedCount
            if (parts.Length < 8 || parts[0] != "V1" || parts[1] != "ZYGON") return ProtocolCodes.FAILURE;

            String phase = parts[2];
            if (phase != "AWAITING_ACTION") return ProtocolCodes.FAILURE;

            long wager;
            if (!Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
                return ProtocolCodes.FAILURE;

            String[] gridEntries = parts[4].Split(',');
            if (gridEntries.Length != GRID_SIZE) return ProtocolCodes.FAILURE;

            char[] revealedMask = parts[5].ToCharArray();
            if (revealedMask.Length != GRID_SIZE) return ProtocolCodes.FAILURE;

            double runningPot;
            if (!Double.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out runningPot))
                return ProtocolCodes.FAILURE;

            int revealedCount;
            if (!Int32.TryParse(parts[7], NumberStyles.None, CultureInfo.InvariantCulture, out revealedCount))
                return ProtocolCodes.FAILURE;

            String command = (arg1 ?? "").Trim().ToUpperInvariant();

            if (command == "CASHOUT")
            {
                if (revealedCount <= 0) return ProtocolCodes.FAILURE;

                long payout = (long)Math.Round(runningPot);
                player.casinoGameData = "V1|ZYGON|GAME_OVER|" +
                    wager.ToString(CultureInfo.InvariantCulture) + "|" +
                    parts[4] + "|" + new String(revealedMask) + "|" +
                    runningPot.ToString("F2", CultureInfo.InvariantCulture) + "|" +
                    revealedCount.ToString() + "|" +
                    payout.ToString(CultureInfo.InvariantCulture);
                Player.SavePlayer(player);
                return "CASHOUT|" + payout.ToString(CultureInfo.InvariantCulture);
            }

            if (command.StartsWith("REVEAL:"))
            {
                int tileIndex;
                String indexStr = command.Substring(7);
                if (!Int32.TryParse(indexStr, NumberStyles.None, CultureInfo.InvariantCulture, out tileIndex))
                    return ProtocolCodes.FAILURE;

                if (tileIndex < 0 || tileIndex >= GRID_SIZE) return ProtocolCodes.FAILURE;
                if (revealedMask[tileIndex] == '1') return ProtocolCodes.FAILURE; // already revealed

                revealedMask[tileIndex] = '1';
                String tileContent = gridEntries[tileIndex];

                if (tileContent == "M")
                {
                    // Mine hit — transition to GAME_OVER BEFORE constructing response
                    player.casinoGameData = "V1|ZYGON|GAME_OVER|" +
                        wager.ToString(CultureInfo.InvariantCulture) + "|" +
                        parts[4] + "|" + new String(revealedMask) + "|" +
                        runningPot.ToString("F2", CultureInfo.InvariantCulture) + "|" +
                        revealedCount.ToString() + "|0";
                    Player.SavePlayer(player);

                    // Collect all mine positions for reveal
                    List<int> minePositions = new List<int>();
                    for (int i = 0; i < GRID_SIZE; i++)
                    {
                        if (gridEntries[i] == "M") minePositions.Add(i);
                    }

                    return "MINE|" + tileIndex.ToString() + "|" +
                        String.Join(",", minePositions);
                }
                else
                {
                    // Safe tile
                    double multiplier;
                    if (!Double.TryParse(tileContent, NumberStyles.Float, CultureInfo.InvariantCulture, out multiplier))
                        return ProtocolCodes.FAILURE;

                    runningPot *= multiplier;
                    revealedCount++;

                    // Auto-cashout at 20 safe tiles
                    if (revealedCount >= SAFE_COUNT)
                    {
                        long payout = (long)Math.Round(runningPot);
                        player.casinoGameData = "V1|ZYGON|GAME_OVER|" +
                            wager.ToString(CultureInfo.InvariantCulture) + "|" +
                            parts[4] + "|" + new String(revealedMask) + "|" +
                            runningPot.ToString("F2", CultureInfo.InvariantCulture) + "|" +
                            revealedCount.ToString() + "|" +
                            payout.ToString(CultureInfo.InvariantCulture);
                        Player.SavePlayer(player);
                        return "AUTOCASHOUT|" + tileIndex.ToString() + "|" +
                            multiplier.ToString("F2", CultureInfo.InvariantCulture) + "|" +
                            payout.ToString(CultureInfo.InvariantCulture);
                    }

                    player.casinoGameData = "V1|ZYGON|AWAITING_ACTION|" +
                        wager.ToString(CultureInfo.InvariantCulture) + "|" +
                        parts[4] + "|" + new String(revealedMask) + "|" +
                        runningPot.ToString("F2", CultureInfo.InvariantCulture) + "|" +
                        revealedCount.ToString();
                    Player.SavePlayer(player);

                    long potDisplay = (long)Math.Round(runningPot);
                    return "SAFE|" + tileIndex.ToString() + "|" +
                        multiplier.ToString("F2", CultureInfo.InvariantCulture) + "|" +
                        potDisplay.ToString(CultureInfo.InvariantCulture);
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public override bool IsValidSettlement(String gameData, long creditsWon)
        {
            if (creditsWon < 0) return false;
            if (String.IsNullOrEmpty(gameData)) return false;

            String[] parts = gameData.Split('|');
            // GAME_OVER state has 9 parts: V1|ZYGON|GAME_OVER|wager|grid|mask|pot|count|payout
            if (parts.Length < 9 || parts[0] != "V1" || parts[1] != "ZYGON" || parts[2] != "GAME_OVER")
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
            if (parts.Length < 4 || parts[0] != "V1" || parts[1] != "ZYGON") return 0;

            long wager;
            if (Int64.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out wager))
                return wager;
            return 0;
        }

        /// <summary>
        /// Returns only revealed tiles and running pot. Never exposes unrevealed tile contents.
        /// </summary>
        public override String GetClientVisibleState(String gameData)
        {
            if (String.IsNullOrEmpty(gameData)) return gameData;
            String[] parts = gameData.Split('|');
            if (parts.Length < 8 || parts[0] != "V1" || parts[1] != "ZYGON") return gameData;

            String phase = parts[2];
            String wager = parts[3];
            String[] gridEntries = parts[4].Split(',');
            char[] revealedMask = parts[5].ToCharArray();
            String runningPot = parts[6];
            String revealedCount = parts[7];

            // Build client-safe grid: show content of revealed tiles, "?" for unrevealed
            String[] clientGrid = new String[GRID_SIZE];
            for (int i = 0; i < GRID_SIZE; i++)
            {
                clientGrid[i] = revealedMask[i] == '1' ? gridEntries[i] : "?";
            }

            String clientGridStr = String.Join(",", clientGrid);

            if (phase == "GAME_OVER" && parts.Length >= 9)
            {
                // In GAME_OVER, all info can be shown (game is over)
                return "V1|ZYGON|GAME_OVER|" + wager + "|" + parts[4] + "|" +
                    new String(revealedMask) + "|" + runningPot + "|" +
                    revealedCount + "|" + parts[8];
            }

            return "V1|ZYGON|" + phase + "|" + wager + "|" + clientGridStr + "|" +
                new String(revealedMask) + "|" + runningPot + "|" + revealedCount;
        }
    }
}
