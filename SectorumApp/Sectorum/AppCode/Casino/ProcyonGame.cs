using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Data.SqlClient;
using Newtonsoft.Json;
using Sectorum.Database;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Casino
{
    public class ProcyonClientCard
    {
        public int InstanceId { get; set; }
        public int Type { get; set; }
        public int Value { get; set; }
        public int Owner { get; set; }
        public List<int> ValidTargets { get; set; } = new List<int>();
    }

    public class ProcyonClientState
    {
        public string Phase { get; set; }
        public int Revision { get; set; }
        public long Wager { get; set; }
        public long Payout { get; set; }
        public int PlayerTurn { get; set; }
        public int CommanderOwner { get; set; }
        public int SupernovasPlayed { get; set; }
        public List<ProcyonClientCard> PlayerHand { get; set; } = new List<ProcyonClientCard>();
        public List<ProcyonClientCard> PlayerScorePile { get; set; } = new List<ProcyonClientCard>();
        public int PlayerDeckCount { get; set; }
        public List<ProcyonClientCard> HouseScorePile { get; set; } = new List<ProcyonClientCard>();
        public int HouseHandCount { get; set; }
        public int HouseDeckCount { get; set; }
        public Dictionary<int, List<ProcyonClientCard>> BoardStacks { get; set; } = new Dictionary<int, List<ProcyonClientCard>>();
    }

    public class ProcyonServerCard
    {
        public int InstanceId { get; set; }
        public int Type { get; set; }
        public int Value { get; set; }
        public int Owner { get; set; }

        public ProcyonClientCard ToClientCard(bool hide)
        {
            if (hide)
            {
                return new ProcyonClientCard { Owner = Owner };
            }

            return new ProcyonClientCard
            {
                InstanceId = InstanceId,
                Type = Type,
                Value = Value,
                Owner = Owner
            };
        }
    }

    public class ProcyonServerState
    {
        public string Phase { get; set; }
        public int Revision { get; set; }
        public long Wager { get; set; }
        public int PlayerTurn { get; set; }
        public int CommanderOwner { get; set; }
        public int SupernovasPlayed { get; set; }
        public List<ProcyonServerCard> PlayerHand { get; set; } = new List<ProcyonServerCard>();
        public List<ProcyonServerCard> PlayerDeck { get; set; } = new List<ProcyonServerCard>();
        public List<ProcyonServerCard> PlayerScorePile { get; set; } = new List<ProcyonServerCard>();
        public List<ProcyonServerCard> HouseHand { get; set; } = new List<ProcyonServerCard>();
        public List<ProcyonServerCard> HouseDeck { get; set; } = new List<ProcyonServerCard>();
        public List<ProcyonServerCard> HouseScorePile { get; set; } = new List<ProcyonServerCard>();
        public Dictionary<int, List<ProcyonServerCard>> BoardStacks { get; set; } = new Dictionary<int, List<ProcyonServerCard>>();

        // These fields remain server-only. They are deliberately absent from ProcyonClientState.
        public string LastProcessedRequestId { get; set; }
        public string LastRequestFingerprint { get; set; }
        public ProcyonClientState LastProcessedClientState { get; set; }
        public int Version { get; set; } = 1;

        public ProcyonClientState ToClientState()
        {
            EnsureCollections();

            ProcyonClientState clientState = new ProcyonClientState
            {
                Phase = Phase,
                Revision = Revision,
                Wager = Wager,
                PlayerTurn = PlayerTurn,
                CommanderOwner = CommanderOwner,
                SupernovasPlayed = SupernovasPlayed,
                PlayerDeckCount = PlayerDeck.Count,
                HouseDeckCount = HouseDeck.Count,
                HouseHandCount = HouseHand.Count,
                Payout = CalculatePayout(),
                PlayerScorePile = PlayerScorePile.Select(card => card.ToClientCard(false)).ToList(),
                HouseScorePile = HouseScorePile.Select(card => card.ToClientCard(false)).ToList(),
                BoardStacks = BoardStacks.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.Select(card => card.ToClientCard(false)).ToList())
            };

            foreach (ProcyonServerCard card in PlayerHand)
            {
                ProcyonClientCard clientCard = card.ToClientCard(false);
                if (Phase == "PLAYING" && PlayerTurn == 2)
                {
                    clientCard.ValidTargets = GetValidTargets(card);
                }
                clientState.PlayerHand.Add(clientCard);
            }

            return clientState;
        }

        public long CalculatePayout()
        {
            if (Phase != "GAME_OVER")
            {
                return 0;
            }

            int playerScore = Score(PlayerScorePile);
            int houseScore = Score(HouseScorePile);

            if (CommanderOwner == 2)
            {
                playerScore++;
            }
            if (CommanderOwner == 1)
            {
                houseScore++;
            }

            return playerScore > houseScore ? Wager * 2 : 0;
        }

        public List<int> GetValidTargets(ProcyonServerCard card)
        {
            List<int> targets = new List<int>();
            if (card == null)
            {
                return targets;
            }

            int ownStackCount = GetStackCount(card.Type);
            switch (card.Type)
            {
                case 1: // The second Assassin captures Enforcer or Raider.
                    if (ownStackCount == 1)
                    {
                        AddTargetIfPresent(targets, 3);
                        AddTargetIfPresent(targets, 6);
                    }
                    break;
                case 3: // Enforcer captures IC Crate or Commander.
                    AddTargetIfPresent(targets, 2);
                    AddTargetIfPresent(targets, 8);
                    break;
                case 4: // Vanguard captures IC Crate.
                    AddTargetIfPresent(targets, 2);
                    break;
                case 5: // The third Bounty Hunter captures Vanguard.
                    if (ownStackCount == 2)
                    {
                        AddTargetIfPresent(targets, 4);
                    }
                    break;
                case 6: // Raider captures Enforcer.
                    AddTargetIfPresent(targets, 3);
                    break;
            }

            if (targets.Count == 0)
            {
                targets.Add(0);
            }

            return targets;
        }

        public int GetStackCount(int stackId)
        {
            List<ProcyonServerCard> stack;
            return BoardStacks != null && BoardStacks.TryGetValue(stackId, out stack) && stack != null
                ? stack.Count
                : 0;
        }

        public int GetStackPoints(int stackId)
        {
            List<ProcyonServerCard> stack;
            return BoardStacks != null && BoardStacks.TryGetValue(stackId, out stack)
                ? Score(stack)
                : 0;
        }

        public void EnsureCollections()
        {
            PlayerHand = PlayerHand ?? new List<ProcyonServerCard>();
            PlayerDeck = PlayerDeck ?? new List<ProcyonServerCard>();
            PlayerScorePile = PlayerScorePile ?? new List<ProcyonServerCard>();
            HouseHand = HouseHand ?? new List<ProcyonServerCard>();
            HouseDeck = HouseDeck ?? new List<ProcyonServerCard>();
            HouseScorePile = HouseScorePile ?? new List<ProcyonServerCard>();
            BoardStacks = BoardStacks ?? new Dictionary<int, List<ProcyonServerCard>>();

            for (int stackId = 1; stackId <= 9; stackId++)
            {
                if (!BoardStacks.ContainsKey(stackId) || BoardStacks[stackId] == null)
                {
                    BoardStacks[stackId] = new List<ProcyonServerCard>();
                }
            }

            if (!BoardStacks.ContainsKey(ProcyonGame.HOLDING_STACK) || BoardStacks[ProcyonGame.HOLDING_STACK] == null)
            {
                BoardStacks[ProcyonGame.HOLDING_STACK] = new List<ProcyonServerCard>();
            }
        }

        private void AddTargetIfPresent(List<int> targets, int stackId)
        {
            if (GetStackCount(stackId) > 0)
            {
                targets.Add(stackId);
            }
        }

        private static int Score(IEnumerable<ProcyonServerCard> cards)
        {
            return cards == null ? 0 : cards.Sum(card => card == null ? 0 : card.Value);
        }
    }

    public class ProcyonGame : CasinoGame
    {
        public const long TABLE_MAXIMUM_WAGER = 50000;
        public const int HOLDING_STACK = -99;
        public const int HOUSE_EDGE_ROLL_THRESHOLD = 7;
        public const int HOUSE_EDGE_SCORE_PENALTY = -6;
        private const int STATE_VERSION = 1;
        private static readonly int[] CARD_DISTRIBUTION =
        {
            11, 11, 11, 11, 12,
            21, 21, 22, 22, 23, 23, 24,
            31, 31, 32, 32,
            42, 43, 43, 44,
            51, 51, 51, 51, 52, 52,
            61, 62, 63,
            71, 71, 71, 71, 71, 71, 72, 72, 72, 73,
            82, 82, 82, 82, 82,
            90, 90, 90, 90, 90, 90
        };

        private readonly Random rnd;

        public ProcyonGame()
            : this(new Random())
        {
        }

        public ProcyonGame(Random random)
        {
            rnd = random ?? new Random();
        }

        public override String GameKey { get { return "procyon"; } }
        public override String GameName { get { return "Procyon"; } }
        public override long MaximumWager { get { return TABLE_MAXIMUM_WAGER; } }
        public override bool AllowsNewGameStart { get { return false; } }
        public override bool DeductInitialWager { get { return true; } }
        public override bool AllowsClientGameDataSave { get { return false; } }

        public override String GetStartGameData(long wager)
        {
            ProcyonServerState state = new ProcyonServerState
            {
                Phase = "PLAYING",
                Wager = wager,
                Revision = 1,
                PlayerTurn = 2
            };
            state.EnsureCollections();

            GenerateDeck(state.HouseDeck, 1);
            GenerateDeck(state.PlayerDeck, 2);
            for (int cardIndex = 0; cardIndex < 5; cardIndex++)
            {
                DrawCard(state.HouseDeck, state.HouseHand);
                DrawCard(state.PlayerDeck, state.PlayerHand);
            }

            return JsonConvert.SerializeObject(state);
        }

        public override String GetClientVisibleState(String gameData)
        {
            ProcyonServerState state;
            return TryDeserializeState(gameData, out state)
                ? JsonConvert.SerializeObject(state.ToClientState())
                : ProtocolCodes.FAILURE;
        }

        public override bool IsValidSettlement(String gameData, long creditsWon)
        {
            ProcyonServerState state;
            return creditsWon >= 0
                && TryDeserializeState(gameData, out state)
                && state.Phase == "GAME_OVER"
                && creditsWon == state.CalculatePayout();
        }

        public override long GetEffectiveWager(String gameData)
        {
            ProcyonServerState state;
            return TryDeserializeState(gameData, out state) ? state.Wager : 0;
        }

        public override String RunGameCommand(
            Player player,
            SectorumUser user,
            Dictionary<String, String> unusedCasinoData,
            String arg1,
            String arg2,
            String arg3,
            String arg4,
            String arg5)
        {
            lock (player)
            {
                if (player.activeCasinoGame != GameKey || string.IsNullOrEmpty(player.casinoGameData))
                {
                    return ProtocolCodes.FAILURE;
                }

                ProcyonServerState state;
                if (!TryDeserializeState(player.casinoGameData, out state))
                {
                    return ProtocolCodes.FAILURE;
                }
                state.EnsureCollections();

                string requestId;
                if (!TryNormalizeRequestId(arg5, out requestId))
                {
                    return ProtocolCodes.INVALID_REQUEST_ID;
                }

                string command = (arg1 ?? string.Empty).Trim().ToUpperInvariant();
                int revision;
                string fingerprint;
                int cardId = 0;
                int targetId = 0;

                if (command == "PLAY")
                {
                    if (!TryParseCommandInteger(arg2, out cardId)
                        || !TryParseCommandInteger(arg3, out targetId)
                        || !TryParseCommandInteger(arg4, out revision))
                    {
                        return ProtocolCodes.FAILURE;
                    }
                    fingerprint = string.Format(
                        CultureInfo.InvariantCulture,
                        "PLAY|{0}|{1}|{2}",
                        cardId,
                        targetId,
                        revision);
                }
                else if (command == "FORFEIT")
                {
                    if (!TryParseCommandInteger(arg2, out revision))
                    {
                        return ProtocolCodes.FAILURE;
                    }
                    fingerprint = string.Format(CultureInfo.InvariantCulture, "FORFEIT|{0}", revision);
                }
                else
                {
                    return ProtocolCodes.FAILURE;
                }

                if (String.Equals(state.LastProcessedRequestId, requestId, StringComparison.Ordinal))
                {
                    if (!String.Equals(state.LastRequestFingerprint, fingerprint, StringComparison.Ordinal))
                    {
                        return ProtocolCodes.IDEMPOTENCY_CONFLICT;
                    }

                    return JsonConvert.SerializeObject(state.LastProcessedClientState ?? state.ToClientState());
                }

                if (state.Phase == "GAME_OVER")
                {
                    return ProtocolCodes.STALE;
                }
                if (revision != state.Revision)
                {
                    return ProtocolCodes.STALE;
                }

                if (command == "FORFEIT")
                {
                    state.Phase = "GAME_OVER";
                    state.Revision++;
                }
                else
                {
                    if (state.PlayerTurn != 2 || targetId == 10 || targetId == HOLDING_STACK)
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    ProcyonServerCard card = state.PlayerHand.FirstOrDefault(item => item.InstanceId == cardId);
                    if (card == null
                        || card.Type < 1
                        || card.Type > 9
                        || !state.GetValidTargets(card).Contains(targetId))
                    {
                        return ProtocolCodes.FAILURE;
                    }

                    state.PlayerHand.Remove(card);
                    ApplyMove(state, card, targetId, 2);

                    // A player who is out of cards ends the game before the House gets a response turn.
                    if (state.Phase == "PLAYING")
                    {
                        state.PlayerTurn = 1;
                        DoHouseTurn(state);
                    }
                    state.Revision++;
                }

                state.LastProcessedRequestId = requestId;
                state.LastRequestFingerprint = fingerprint;
                state.LastProcessedClientState = state.ToClientState();
                string newJson = JsonConvert.SerializeObject(state);
                try
                {
                    PersistState(player, player.casinoGameData, newJson);
                }
                catch
                {
                    player.ReloadCasinoFieldsFromDatabase();
                    throw;
                }

                player.casinoGameData = newJson;
                return JsonConvert.SerializeObject(state.LastProcessedClientState);
            }
        }

        protected virtual void PersistState(Player player, string expectedOldData, string newData)
        {
            DatabaseHelper database = new DatabaseHelper();
            using (SqlConnection connection = database.GetDatabaseConnection())
            {
                connection.Open();
                int rowsAffected = database.ExecuteNonQuery(
                    connection,
                    null,
                    "UPDATE Player SET CasinoGameData = @NewData WHERE PlayerID = @PlayerID AND ActiveCasinoGame = 'procyon' AND CasinoGameData = @ExpectedOldData",
                    new Dictionary<string, object>
                    {
                        { "@NewData", newData },
                        { "@PlayerID", player.playerID },
                        { "@ExpectedOldData", expectedOldData }
                    });

                if (rowsAffected != 1)
                {
                    throw new InvalidOperationException("Ambiguous optimistic save");
                }
            }
        }

        // The caller must remove the card from the acting hand before calling this rule-engine method.
        public void ApplyMove(ProcyonServerState state, ProcyonServerCard card, int targetId, int ownerId)
        {
            state.EnsureCollections();
            List<ProcyonServerCard> scorePile = ownerId == 1 ? state.HouseScorePile : state.PlayerScorePile;
            List<ProcyonServerCard> ownStack = state.BoardStacks[card.Type];
            ownStack.Insert(0, card);

            if (targetId != 0)
            {
                CaptureStack(state, targetId, scorePile);
            }

            // Playing a Commander or claiming the Commander stack transfers the badge.
            if (card.Type == 8 || targetId == 8)
            {
                TransferCommander(state, ownerId);
            }

            if (card.Type == 1 && ownStack.Count >= 2)
            {
                CaptureStackToHolding(state, 1);
            }
            else if (card.Type == 5 && ownStack.Count >= 3)
            {
                CaptureStackToHolding(state, 5);
            }
            else if (card.Type == 7 && ownStack.Count >= 4)
            {
                CaptureStack(state, 7, scorePile);
            }
            else if (card.Type == 9)
            {
                state.SupernovasPlayed++;
                if (state.SupernovasPlayed % 3 == 0)
                {
                    CaptureStack(state, HOLDING_STACK, scorePile);
                    CaptureStack(state, 9, scorePile);
                }

                if (state.SupernovasPlayed >= 9)
                {
                    state.Phase = "GAME_OVER";
                    return;
                }
            }

            List<ProcyonServerCard> hand = ownerId == 1 ? state.HouseHand : state.PlayerHand;
            List<ProcyonServerCard> deck = ownerId == 1 ? state.HouseDeck : state.PlayerDeck;
            DrawCard(deck, hand);
            if (hand.Count == 0)
            {
                state.Phase = "GAME_OVER";
            }
        }

        public static int ApplyHouseEdgePenalty(int score, bool playerHasCounter, int roll)
        {
            return playerHasCounter && roll >= 0 && roll < HOUSE_EDGE_ROLL_THRESHOLD
                ? score + HOUSE_EDGE_SCORE_PENALTY
                : score;
        }

        public static int ScoreSecondSupernova(
            int holdingStackPoints,
            int collectedSupernovas,
            bool houseIsWinning,
            bool houseWouldWinWithHoldingStack,
            bool playerHasSupernova)
        {
            if (playerHasSupernova)
            {
                return -2000;
            }

            int setupValue = (holdingStackPoints / 2) + 5;
            if (collectedSupernovas == 0)
            {
                return setupValue;
            }

            bool favorableEndgame = houseIsWinning
                || houseWouldWinWithHoldingStack
                || (holdingStackPoints > 5 && collectedSupernovas < 2);
            return setupValue + (favorableEndgame ? 999 : -999);
        }

        public int EvaluateHouseMove(ProcyonServerState state, ProcyonServerCard card, int targetId)
        {
            int score = 0;
            bool houseWinning = Score(state.HouseScorePile) >= Score(state.PlayerScorePile);

            switch (card.Type)
            {
                case 1:
                    score = targetId == 3 || targetId == 6
                        ? state.GetStackPoints(targetId)
                        : 1 + CounterAwareBonus(state, 0, 1, 5);
                    break;
                case 2:
                    if (HasCardType(state.HouseHand, 3) || HasCardType(state.HouseHand, 4))
                    {
                        score = card.Value + 2;
                        if (HasCardType(state.PlayerHand, 3) || HasCardType(state.PlayerHand, 4))
                        {
                            score = ApplyHouseEdgePenalty(score, true, rnd.Next(10));
                        }
                        else
                        {
                            score += 5;
                        }
                    }
                    break;
                case 3:
                    if (targetId == 2)
                    {
                        score = state.GetStackPoints(2) + CounterAwareBonus(state, 0, 6, 5);
                    }
                    else if (targetId == 8)
                    {
                        score = state.GetStackPoints(8) + (state.CommanderOwner == 2 ? 5 : 2);
                        score += CounterAwareBonus(state, 0, 6, 5);
                    }
                    else
                    {
                        score = CounterAwareBonus(state, 0, 6, 0);
                    }
                    break;
                case 4:
                    score = targetId == 2 ? state.GetStackPoints(2) * 2 : 0;
                    break;
                case 5:
                    if (targetId == 4)
                    {
                        score = (int)(state.GetStackPoints(4) * 1.5);
                    }
                    else if (state.GetStackCount(5) == 1)
                    {
                        score = HasCardType(state.PlayerHand, 5)
                            ? ApplyHouseEdgePenalty(0, true, rnd.Next(10))
                            : HasCardType(state.HouseHand, 5) ? 5 : 2;
                    }
                    else
                    {
                        score = 1;
                    }
                    break;
                case 6:
                    score = targetId == 3 ? state.GetStackPoints(3) : 0;
                    score += HasCardType(state.PlayerHand, 1)
                        ? ApplyHouseEdgePenalty(0, true, rnd.Next(10)) / 2
                        : 2;
                    break;
                case 7:
                    if (state.GetStackCount(7) == 3)
                    {
                        score = state.GetStackPoints(7) + card.Value;
                    }
                    else if (state.GetStackCount(7) == 2)
                    {
                        score = HasCardType(state.HouseHand, 7) ? state.GetStackPoints(7) + card.Value : 0;
                        score += CounterAwareBonus(state, 0, 7, 5);
                    }
                    else
                    {
                        score = 1;
                    }
                    break;
                case 8:
                    score = HasCardType(state.HouseHand, 3) ? state.GetStackPoints(8) + 2 : 1;
                    score += CounterAwareBonus(state, 0, 3, 5);
                    break;
                case 9:
                    int holdingPoints = state.GetStackPoints(HOLDING_STACK);
                    bool houseWouldWinWithHolding = Score(state.HouseScorePile) + holdingPoints >= Score(state.PlayerScorePile);
                    if (state.GetStackCount(9) == 2)
                    {
                        score = holdingPoints + (state.SupernovasPlayed > 0
                            ? (houseWinning || houseWouldWinWithHolding ? 999 : -999)
                            : 0);
                    }
                    else if (state.GetStackCount(9) == 1)
                    {
                        score = ScoreSecondSupernova(
                            holdingPoints,
                            state.SupernovasPlayed,
                            houseWinning,
                            houseWouldWinWithHolding,
                            HasCardType(state.PlayerHand, 9));
                    }
                    else
                    {
                        score = (holdingPoints * 2) + (state.SupernovasPlayed > 0 ? (houseWinning ? state.SupernovasPlayed * 2 : state.SupernovasPlayed * -2) : 0);
                    }
                    break;
            }

            return score;
        }

        private void DoHouseTurn(ProcyonServerState state)
        {
            if (state.Phase == "GAME_OVER")
            {
                return;
            }

            List<HouseMove> moves = new List<HouseMove>();
            foreach (ProcyonServerCard card in state.HouseHand)
            {
                foreach (int targetId in state.GetValidTargets(card))
                {
                    moves.Add(new HouseMove(card, targetId, EvaluateHouseMove(state, card, targetId)));
                }
            }

            if (moves.Count == 0)
            {
                state.Phase = "GAME_OVER";
                return;
            }

            int highestScore = moves.Max(move => move.Score);
            List<HouseMove> bestMoves = moves.Where(move => move.Score == highestScore).ToList();
            HouseMove selectedMove = bestMoves[rnd.Next(bestMoves.Count)];
            state.HouseHand.Remove(selectedMove.Card);
            ApplyMove(state, selectedMove.Card, selectedMove.TargetId, 1);

            if (state.Phase == "PLAYING")
            {
                state.PlayerTurn = 2;
            }
        }

        private int CounterAwareBonus(ProcyonServerState state, int baseScore, int counterType, int houseBonus)
        {
            if (HasCardType(state.PlayerHand, counterType))
            {
                return ApplyHouseEdgePenalty(baseScore, true, rnd.Next(10));
            }

            return HasCardType(state.HouseHand, counterType) ? baseScore + houseBonus : baseScore;
        }

        private void TransferCommander(ProcyonServerState state, int newOwner)
        {
            int oldOwner = state.CommanderOwner;
            state.CommanderOwner = newOwner;
            bool ownerChanged = oldOwner != newOwner;
            if (oldOwner != 0 && ownerChanged)
            {
                List<ProcyonServerCard> oldHand = oldOwner == 1 ? state.HouseHand : state.PlayerHand;
                if (oldHand.Count > 0)
                {
                    oldHand.RemoveAt(rnd.Next(oldHand.Count));
                }
            }

            if (ownerChanged)
            {
                DrawCard(newOwner == 1 ? state.HouseDeck : state.PlayerDeck, newOwner == 1 ? state.HouseHand : state.PlayerHand);
            }
        }

        private static void CaptureStack(ProcyonServerState state, int stackId, List<ProcyonServerCard> destination)
        {
            List<ProcyonServerCard> source;
            if (!state.BoardStacks.TryGetValue(stackId, out source) || source.Count == 0)
            {
                return;
            }

            destination.AddRange(source);
            source.Clear();
        }

        private static void CaptureStackToHolding(ProcyonServerState state, int stackId)
        {
            CaptureStack(state, stackId, state.BoardStacks[HOLDING_STACK]);
        }

        private static void DrawCard(List<ProcyonServerCard> deck, List<ProcyonServerCard> hand)
        {
            if (deck.Count == 0)
            {
                return;
            }

            hand.Add(deck[0]);
            deck.RemoveAt(0);
        }

        private void GenerateDeck(List<ProcyonServerCard> deck, int owner)
        {
            int[] shuffledCards = (int[])CARD_DISTRIBUTION.Clone();
            for (int index = shuffledCards.Length - 1; index > 0; index--)
            {
                int swapIndex = rnd.Next(index + 1);
                int value = shuffledCards[index];
                shuffledCards[index] = shuffledCards[swapIndex];
                shuffledCards[swapIndex] = value;
            }

            int idBase = owner == 1 ? 10000 : 20000;
            for (int index = 0; index < shuffledCards.Length; index++)
            {
                int encodedCard = shuffledCards[index];
                deck.Add(new ProcyonServerCard
                {
                    InstanceId = idBase + index,
                    Type = encodedCard / 10,
                    Value = encodedCard % 10,
                    Owner = owner
                });
            }
        }

        private static bool HasCardType(IEnumerable<ProcyonServerCard> cards, int type)
        {
            return cards != null && cards.Any(card => card.Type == type);
        }

        private static int Score(IEnumerable<ProcyonServerCard> cards)
        {
            return cards == null ? 0 : cards.Sum(card => card == null ? 0 : card.Value);
        }

        private static bool TryDeserializeState(string gameData, out ProcyonServerState state)
        {
            state = null;
            if (String.IsNullOrWhiteSpace(gameData))
            {
                return false;
            }

            try
            {
                state = JsonConvert.DeserializeObject<ProcyonServerState>(gameData);
                if (state == null || state.Version != STATE_VERSION)
                {
                    state = null;
                    return false;
                }

                state.EnsureCollections();
                return true;
            }
            catch
            {
                state = null;
                return false;
            }
        }

        private static bool TryParseCommandInteger(string value, out int result)
        {
            result = 0;
            return !String.IsNullOrEmpty(value)
                && Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result);
        }

        private static bool TryNormalizeRequestId(string value, out string normalized)
        {
            normalized = null;
            if (String.IsNullOrWhiteSpace(value) || value.Length > 100)
            {
                return false;
            }

            string trimmed = value.Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            foreach (char character in trimmed)
            {
                if (!Char.IsLetterOrDigit(character) && character != '-' && character != '_' && character != '.' && character != ':')
                {
                    return false;
                }
            }

            normalized = trimmed.ToLowerInvariant();
            return true;
        }

        private sealed class HouseMove
        {
            public ProcyonServerCard Card { get; private set; }
            public int TargetId { get; private set; }
            public int Score { get; private set; }

            public HouseMove(ProcyonServerCard card, int targetId, int score)
            {
                Card = card;
                TargetId = targetId;
                Score = score;
            }
        }
    }
}
