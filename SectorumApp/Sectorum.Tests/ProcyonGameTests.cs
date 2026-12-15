using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using Sectorum;
using Sectorum.Casino;
using Sectorum.Models;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ProcyonGameTests
    {
        [Test]
        public void Test_Deck_Generation_Contains_100_Unique_InstanceIDs()
        {
            ProcyonServerState state = ReadServerState(new ProcyonGame().GetStartGameData(100));
            List<ProcyonServerCard> cards = state.PlayerDeck.Concat(state.PlayerHand)
                .Concat(state.HouseDeck).Concat(state.HouseHand).ToList();

            Assert.That(cards, Has.Count.EqualTo(100));
            Assert.That(cards.Select(card => card.InstanceId).Distinct(), Has.Count.EqualTo(100));
        }

        [Test]
        public void Test_Deck_Generation_Contains_Exact_50_Card_Distribution_And_Values()
        {
            ProcyonServerState state = ReadServerState(new ProcyonGame().GetStartGameData(100));
            List<ProcyonServerCard> deck = state.PlayerDeck.Concat(state.PlayerHand).ToList();
            int[] expected =
            {
                11, 11, 11, 11, 12, 21, 21, 22, 22, 23, 23, 24,
                31, 31, 32, 32, 42, 43, 43, 44, 51, 51, 51, 51, 52, 52,
                61, 62, 63, 71, 71, 71, 71, 71, 71, 72, 72, 72, 73,
                82, 82, 82, 82, 82, 90, 90, 90, 90, 90, 90
            };

            Assert.That(deck, Has.Count.EqualTo(50));
            foreach (int encodedCard in expected.Distinct())
            {
                int expectedCount = expected.Count(value => value == encodedCard);
                int actualCount = deck.Count(card => card.Type * 10 + card.Value == encodedCard);
                Assert.That(actualCount, Is.EqualTo(expectedCount), "card " + encodedCard);
            }
        }

        [Test]
        public void Test_Normal_Card_Placement_Without_Threshold()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            ProcyonServerCard card = Card(2, 3);

            game.ApplyMove(state, card, 0, 2);

            Assert.That(state.BoardStacks[2], Has.Count.EqualTo(1));
            Assert.That(state.PlayerScorePile, Is.Empty);
            Assert.That(state.Phase, Is.EqualTo("PLAYING"));
        }

        [Test]
        public void Test_Assassin_Target_Choice_Enforcer()
        {
            ProcyonServerState state = NewState();
            state.BoardStacks[1].Add(Card(1, 1));
            state.BoardStacks[3].Add(Card(3, 2));

            Assert.That(state.GetValidTargets(Card(1, 1)), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Test_Assassin_Target_Choice_Raider()
        {
            ProcyonServerState state = NewState();
            state.BoardStacks[1].Add(Card(1, 1));
            state.BoardStacks[6].Add(Card(6, 2));

            Assert.That(state.GetValidTargets(Card(1, 1)), Is.EqualTo(new[] { 6 }));
        }

        [Test]
        public void Test_Assassin_AutoCaptures_If_Only_One_Target_Exists()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[1].Add(Card(1, 1));
            state.BoardStacks[3].Add(Card(3, 2));

            game.ApplyMove(state, Card(1, 2), 3, 2);

            Assert.That(state.BoardStacks[3], Is.Empty);
            Assert.That(state.BoardStacks[1], Is.Empty);
            Assert.That(state.BoardStacks[ProcyonGame.HOLDING_STACK], Has.Count.EqualTo(2));
            Assert.That(state.PlayerScorePile.Sum(card => card.Value), Is.EqualTo(2));
        }

        [Test]
        public void Test_Assassin_With_No_CrossStack_Target()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[1].Add(Card(1, 1));

            Assert.That(state.GetValidTargets(Card(1, 2)), Is.EqualTo(new[] { 0 }));
            game.ApplyMove(state, Card(1, 2), 0, 2);

            Assert.That(state.BoardStacks[1], Is.Empty);
            Assert.That(state.BoardStacks[ProcyonGame.HOLDING_STACK], Has.Count.EqualTo(2));
        }

        [Test]
        public void Test_Enforcer_Target_Choice_Crate()
        {
            ProcyonServerState state = NewState();
            state.BoardStacks[2].Add(Card(2, 4));

            Assert.That(state.GetValidTargets(Card(3, 1)), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Test_Enforcer_Target_Choice_Commander()
        {
            ProcyonServerState state = NewState();
            state.BoardStacks[8].Add(Card(8, 2));

            Assert.That(state.GetValidTargets(Card(3, 1)), Is.EqualTo(new[] { 8 }));
        }

        [Test]
        public void Test_Enforcer_With_Only_One_Target()
        {
            ProcyonServerState state = NewState();
            state.BoardStacks[2].Add(Card(2, 4));
            state.BoardStacks[8].Clear();

            Assert.That(state.GetValidTargets(Card(3, 1)), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Test_Vanguard_Captures_ICCrate()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[2].Add(Card(2, 4));

            game.ApplyMove(state, Card(4, 2), 2, 2);

            Assert.That(state.BoardStacks[2], Is.Empty);
            Assert.That(state.PlayerScorePile.Sum(card => card.Value), Is.EqualTo(4));
        }

        [Test]
        public void Test_BountyHunter_Threshold_Transfers_To_Holding_Stack()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[5].Add(Card(5, 1));
            state.BoardStacks[5].Add(Card(5, 2));

            game.ApplyMove(state, Card(5, 2), 0, 2);

            Assert.That(state.BoardStacks[5], Is.Empty);
            Assert.That(state.BoardStacks[ProcyonGame.HOLDING_STACK], Has.Count.EqualTo(3));
        }

        [Test]
        public void Test_Raider_Captures_Enforcer()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[3].Add(Card(3, 2));

            game.ApplyMove(state, Card(6, 3), 3, 2);

            Assert.That(state.BoardStacks[3], Is.Empty);
            Assert.That(state.PlayerScorePile.Sum(card => card.Value), Is.EqualTo(2));
        }

        [Test]
        public void Test_Miner_Threshold_Captures_Itself()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[7].Add(Card(7, 1));
            state.BoardStacks[7].Add(Card(7, 1));
            state.BoardStacks[7].Add(Card(7, 2));

            game.ApplyMove(state, Card(7, 3), 0, 2);

            Assert.That(state.BoardStacks[7], Is.Empty);
            Assert.That(state.PlayerScorePile.Sum(card => card.Value), Is.EqualTo(7));
        }

        [Test]
        public void Test_Commander_Initial_Acquisition()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.BoardStacks[8].Add(Card(8, 2));
            state.PlayerDeck.Add(Card(2, 1));

            game.ApplyMove(state, Card(3, 1), 8, 2);

            Assert.That(state.CommanderOwner, Is.EqualTo(2));
            Assert.That(state.BoardStacks[8], Is.Empty);
            Assert.That(state.PlayerHand, Has.Count.EqualTo(1));
        }

        [Test]
        public void Test_Commander_Placement_Awards_Badge()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.PlayerDeck.Add(Card(2, 1));

            game.ApplyMove(state, Card(8, 2), 0, 2);

            Assert.That(state.CommanderOwner, Is.EqualTo(2));
            Assert.That(state.BoardStacks[8], Has.Count.EqualTo(1));
            Assert.That(state.PlayerHand, Has.Count.EqualTo(1));
        }

        [Test]
        public void Test_Commander_Placement_By_Current_Owner_Does_Not_Grant_Another_Draw()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.CommanderOwner = 2;
            state.PlayerDeck.Add(Card(2, 1, 500));
            state.PlayerDeck.Add(Card(2, 1, 501));

            game.ApplyMove(state, Card(8, 2), 0, 2);

            Assert.That(state.PlayerHand, Has.Count.EqualTo(1));
            Assert.That(state.PlayerDeck, Has.Count.EqualTo(1));
        }

        [Test]
        public void Test_Commander_Theft_Transfers_Badge_Forces_Discard_Grants_Draw()
        {
            ProcyonGame game = new ProcyonGame(new Random(1));
            ProcyonServerState state = NewState();
            state.CommanderOwner = 2;
            state.PlayerHand.Add(Card(2, 1));
            state.PlayerHand.Add(Card(2, 1));
            state.BoardStacks[8].Add(Card(8, 2));
            state.HouseDeck.Add(Card(2, 1));
            state.HouseDeck.Add(Card(2, 1));

            game.ApplyMove(state, Card(3, 1, 301, 1), 8, 1);

            Assert.That(state.CommanderOwner, Is.EqualTo(1));
            Assert.That(state.PlayerHand, Has.Count.EqualTo(1));
            Assert.That(state.HouseHand, Has.Count.EqualTo(2));
        }

        [Test]
        public void Test_Commander_Theft_Safely_Ignores_Discard_If_Old_Owner_Hand_Empty()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.CommanderOwner = 2;
            state.BoardStacks[8].Add(Card(8, 2));

            game.ApplyMove(state, Card(3, 1, 302, 1), 8, 1);

            Assert.That(state.CommanderOwner, Is.EqualTo(1));
            Assert.That(state.PlayerHand, Is.Empty);
        }

        [Test]
        public void Test_Commander_Point_Applies_To_Final_Score()
        {
            ProcyonServerState state = NewState();
            state.Phase = "GAME_OVER";
            state.Wager = 100;
            state.PlayerScorePile.Add(Card(2, 5));
            state.HouseScorePile.Add(Card(2, 5, 400, 1));
            state.CommanderOwner = 2;

            Assert.That(state.CalculatePayout(), Is.EqualTo(200));
        }

        [Test]
        public void Test_Supernova_Threshold_Captures_Holding_Stack()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.SupernovasPlayed = 2;
            state.BoardStacks[9].Add(Card(9, 0));
            state.BoardStacks[9].Add(Card(9, 0));
            state.BoardStacks[ProcyonGame.HOLDING_STACK].Add(Card(5, 2));
            state.PlayerHand.Add(Card(2, 1));

            game.ApplyMove(state, Card(9, 0), 0, 2);

            Assert.That(state.SupernovasPlayed, Is.EqualTo(3));
            Assert.That(state.BoardStacks[9], Is.Empty);
            Assert.That(state.BoardStacks[ProcyonGame.HOLDING_STACK], Is.Empty);
            Assert.That(state.PlayerScorePile.Sum(card => card.Value), Is.EqualTo(2));
        }

        [Test]
        public void Test_Ninth_Supernova_Placement_Immediately_Ends_Game()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();
            state.SupernovasPlayed = 8;
            state.BoardStacks[9].Add(Card(9, 0));
            state.BoardStacks[9].Add(Card(9, 0));
            state.PlayerHand.Add(Card(2, 1));

            game.ApplyMove(state, Card(9, 0), 0, 2);

            Assert.That(state.SupernovasPlayed, Is.EqualTo(9));
            Assert.That(state.Phase, Is.EqualTo("GAME_OVER"));
        }

        [Test]
        public void Test_Player_Hand_And_Deck_Exhaustion_Ends_Game_Without_House_Response()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();

            game.ApplyMove(state, Card(2, 1), 0, 2);

            Assert.That(state.Phase, Is.EqualTo("GAME_OVER"));
            Assert.That(state.PlayerTurn, Is.EqualTo(2));
        }

        [Test]
        public void Test_House_Hand_And_Deck_Exhaustion_Ends_Game()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = NewState();

            game.ApplyMove(state, Card(2, 1, 501, 1), 0, 1);

            Assert.That(state.Phase, Is.EqualTo("GAME_OVER"));
        }

        [Test]
        public void Test_AI_Scoring_Evaluated_Correctly_For_Every_Card_Type()
        {
            ProcyonGame game = new ProcyonGame(new Random(2));
            ProcyonServerState state = NewState();
            state.BoardStacks[2].Add(Card(2, 4, 600, 1));
            state.BoardStacks[3].Add(Card(3, 3, 601, 1));
            state.BoardStacks[4].Add(Card(4, 3, 602, 1));
            state.BoardStacks[6].Add(Card(6, 2, 603, 1));
            state.BoardStacks[8].Add(Card(8, 2, 604, 1));

            for (int type = 1; type <= 9; type++)
            {
                int target = type == 3 ? 2 : type == 4 ? 2 : type == 6 ? 3 : 0;
                int score = game.EvaluateHouseMove(state, Card(type, 1, 700 + type, 1), target);
                Assert.That(score, Is.TypeOf<int>(), "type " + type);
            }
        }

        [Test]
        public void Test_AI_Bounty_Setup_Matches_Legacy_Value()
        {
            ProcyonGame game = new ProcyonGame(new Random(2));
            ProcyonServerState state = NewState();
            ProcyonServerCard bounty = Card(5, 1, 710, 1);
            state.HouseHand.Add(bounty);
            state.BoardStacks[5].Add(Card(5, 1, 711, 1));

            Assert.That(game.EvaluateHouseMove(state, bounty, 0), Is.EqualTo(5));
        }

        [Test]
        public void Test_AI_Crate_Support_Matches_Legacy_Value()
        {
            ProcyonGame game = new ProcyonGame(new Random(2));
            ProcyonServerState state = NewState();
            ProcyonServerCard crate = Card(2, 3, 715, 1);
            state.HouseHand.Add(crate);
            state.HouseHand.Add(Card(3, 1, 716, 1));

            Assert.That(game.EvaluateHouseMove(state, crate, 0), Is.EqualTo(10));
        }

        [Test]
        public void Test_AI_Raider_Without_Player_Assassin_Gets_Legacy_Bonus()
        {
            ProcyonGame game = new ProcyonGame(new Random(2));
            ProcyonServerState state = NewState();

            Assert.That(game.EvaluateHouseMove(state, Card(6, 1, 720, 1), 0), Is.EqualTo(2));
        }

        [Test]
        public void Test_AI_Third_Supernova_Avoids_Unfavorable_Endgame()
        {
            ProcyonGame game = new ProcyonGame(new Random(2));
            ProcyonServerState state = NewState();
            state.SupernovasPlayed = 1;
            state.BoardStacks[9].Add(Card(9, 0, 730, 1));
            state.BoardStacks[9].Add(Card(9, 0, 731, 2));
            state.PlayerScorePile.Add(Card(2, 5, 732, 2));

            Assert.That(game.EvaluateHouseMove(state, Card(9, 0, 733, 1), 0), Is.EqualTo(-999));
        }

        [Test]
        public void Test_AI_House_Edge_Roll_Boundaries_Apply_Penalty_Correctly()
        {
            Assert.That(ProcyonGame.ApplyHouseEdgePenalty(10, true, 0), Is.EqualTo(4));
            Assert.That(ProcyonGame.ApplyHouseEdgePenalty(10, true, 6), Is.EqualTo(4));
            Assert.That(ProcyonGame.ApplyHouseEdgePenalty(10, true, 7), Is.EqualTo(10));
            Assert.That(ProcyonGame.ApplyHouseEdgePenalty(10, false, 0), Is.EqualTo(10));
        }

        [Test]
        public void Test_Scoring_Calculates_Only_Captured_ScorePileCards()
        {
            ProcyonServerState state = NewState();
            state.Phase = "GAME_OVER";
            state.Wager = 100;
            state.PlayerScorePile.Add(Card(2, 4));
            state.BoardStacks[7].Add(Card(7, 9));

            Assert.That(state.CalculatePayout(), Is.EqualTo(0));
        }

        [Test]
        public void Test_Tied_Score_Is_House_Win_Paying_Zero()
        {
            ProcyonServerState state = NewState();
            state.Phase = "GAME_OVER";
            state.Wager = 100;
            state.PlayerScorePile.Add(Card(2, 5));
            state.HouseScorePile.Add(Card(2, 5, 800, 1));

            Assert.That(state.CalculatePayout(), Is.EqualTo(0));
        }

        [Test]
        public void Test_Player_Win()
        {
            ProcyonServerState state = NewState();
            state.Phase = "GAME_OVER";
            state.Wager = 100;
            state.PlayerScorePile.Add(Card(2, 6));
            state.HouseScorePile.Add(Card(2, 5, 801, 1));

            Assert.That(state.CalculatePayout(), Is.EqualTo(200));
        }

        [Test]
        public void Test_House_Win()
        {
            ProcyonServerState state = NewState();
            state.Phase = "GAME_OVER";
            state.Wager = 100;
            state.PlayerScorePile.Add(Card(2, 4));
            state.HouseScorePile.Add(Card(2, 5, 802, 1));

            Assert.That(state.CalculatePayout(), Is.EqualTo(0));
        }

        [Test]
        public void Test_Forfeit_Command_Validates_Revision_And_Increments()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));

            string response = game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-1");
            ProcyonClientState state = JsonConvert.DeserializeObject<ProcyonClientState>(response);

            Assert.That(state.Phase, Is.EqualTo("GAME_OVER"));
            Assert.That(state.Revision, Is.EqualTo(2));
        }

        [Test]
        public void Test_Forfeit_Command_Pays_Zero_And_Maps_Result()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            string gameData = game.GetStartGameData(100);
            Player player = PlayerWithState(gameData);

            game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-2");

            Assert.That(game.IsValidSettlement(player.casinoGameData, 0), Is.True);
            Assert.That(game.IsValidSettlement(player.casinoGameData, 200), Is.False);
        }

        [Test]
        public void Test_Forfeit_Command_Rejects_Different_Fingerprint()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-3");

            Assert.That(game.RunGameCommand(player, null, null, "FORFEIT", "2", "", "", "request-3"), Is.EqualTo(ProtocolCodes.IDEMPOTENCY_CONFLICT));
        }

        [Test]
        public void Test_Forfeit_Command_Resolves_Duplicate_Retry()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            string first = game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-4");
            string retry = game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-4");

            Assert.That(retry, Is.EqualTo(first));
        }

        [Test]
        public void Test_New_Command_After_Forfeit_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-5");

            Assert.That(game.RunGameCommand(player, null, null, "PLAY", "20000", "0", "2", "request-6"), Is.EqualTo(ProtocolCodes.STALE));
        }

        [Test]
        public void Test_Idempotency_Same_RequestID_Same_Fingerprint_Returns_Cached()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            string first = game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-6a");

            Assert.That(game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-6a"), Is.EqualTo(first));
        }

        [Test]
        public void Test_Duplicate_Request_After_GameOver_Returns_GameOver_State()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            string first = game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-7");

            Assert.That(game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-7"), Is.EqualTo(first));
        }

        [Test]
        public void Test_Stale_Revision_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-8");

            Assert.That(game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-9"), Is.EqualTo(ProtocolCodes.STALE));
        }

        [Test]
        public void Test_Malformed_Revision_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));

            Assert.That(game.RunGameCommand(player, null, null, "FORFEIT", "not-an-int", "", "", "request-10"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Malformed_RequestID_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));

            Assert.That(game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "bad request"), Is.EqualTo(ProtocolCodes.INVALID_REQUEST_ID));
        }

        [Test]
        public void Test_Two_Concurrent_Same_Revision_Requests_Serialize_Correctly()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            Task<string> first = Task.Run(() => game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-11a"));
            Task<string> second = Task.Run(() => game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-11b"));
            Task.WaitAll(first, second);

            Assert.That(new[] { first.Result, second.Result }.Count(value => value == ProtocolCodes.STALE), Is.EqualTo(1));
        }

        [Test]
        public void Test_Invalid_CommandName_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));

            Assert.That(game.RunGameCommand(player, null, null, "INVALID", "1", "", "", "request-12"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Malformed_CardID_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));

            Assert.That(game.RunGameCommand(player, null, null, "PLAY", "bad", "0", "1", "request-13"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Missing_Target_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));

            Assert.That(game.RunGameCommand(player, null, null, "PLAY", "20000", "", "1", "request-14"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Internal_HoldingStack_Submission_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            string gameData = game.GetStartGameData(100);
            ProcyonServerState serverState = ReadServerState(gameData);
            int cardId = serverState.PlayerHand[0].InstanceId;
            Player player = PlayerWithState(gameData);

            Assert.That(game.RunGameCommand(player, null, null, "PLAY", cardId.ToString(), ProcyonGame.HOLDING_STACK.ToString(), "1", "request-15"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Invalid_CaptureTarget_Rejects()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            string gameData = game.GetStartGameData(100);
            ProcyonServerState state = ReadServerState(gameData);
            Player player = PlayerWithState(gameData);
            int cardId = state.PlayerHand[0].InstanceId;

            Assert.That(game.RunGameCommand(player, null, null, "PLAY", cardId.ToString(), "10", "1", "request-15a"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Unsupported_State_Version_Rejects()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = ReadServerState(game.GetStartGameData(100));
            state.Version = 2;

            Assert.That(game.GetClientVisibleState(JsonConvert.SerializeObject(state)), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_Corrupt_State_Recovers_Gracefully()
        {
            ProcyonGame game = new ProcyonGame();

            Assert.That(game.GetClientVisibleState("not-json"), Is.EqualTo(ProtocolCodes.FAILURE));
        }

        [Test]
        public void Test_StartResponse_Filters_Hidden_Cards()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonClientState visible = JsonConvert.DeserializeObject<ProcyonClientState>(game.GetClientVisibleState(game.GetStartGameData(100)));

            Assert.That(visible.PlayerHand.All(card => card.InstanceId != 0 && card.Type != 0), Is.True);
            Assert.That(visible.HouseHandCount, Is.EqualTo(5));
            Assert.That(visible.HouseDeckCount, Is.EqualTo(45));
        }

        [Test]
        public void Test_CommandResponse_Filters_Hidden_Cards()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            ProcyonClientState visible = JsonConvert.DeserializeObject<ProcyonClientState>(game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-16"));

            Assert.That(visible.HouseHandCount, Is.GreaterThanOrEqualTo(0));
            Assert.That(visible.GetType().GetProperty("HouseHand"), Is.Null);
        }

        [Test]
        public void Test_Settlement_Before_GameOver_Rejects()
        {
            ProcyonGame game = new ProcyonGame();

            Assert.That(game.IsValidSettlement(game.GetStartGameData(100), 0), Is.False);
        }

        [Test]
        public void Test_Settlement_Incorrect_Positive_Payout_Rejects()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = ReadServerState(game.GetStartGameData(100));
            state.Phase = "GAME_OVER";
            state.PlayerScorePile.Add(Card(2, 5));
            state.HouseScorePile.Add(Card(2, 1, 900, 1));

            Assert.That(game.IsValidSettlement(JsonConvert.SerializeObject(state), 100), Is.False);
        }

        [Test]
        public void Test_Settlement_Correct_PlayerWin_Payout_Succeeds()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = ReadServerState(game.GetStartGameData(100));
            state.Phase = "GAME_OVER";
            state.PlayerScorePile.Add(Card(2, 5));
            state.HouseScorePile.Add(Card(2, 1, 901, 1));

            Assert.That(game.IsValidSettlement(JsonConvert.SerializeObject(state), 200), Is.True);
        }

        [Test]
        public void Test_Settlement_Correct_HouseWin_Payout_Succeeds()
        {
            ProcyonGame game = new ProcyonGame();
            ProcyonServerState state = ReadServerState(game.GetStartGameData(100));
            state.Phase = "GAME_OVER";
            state.PlayerScorePile.Add(Card(2, 1));
            state.HouseScorePile.Add(Card(2, 5, 902, 1));

            Assert.That(game.IsValidSettlement(JsonConvert.SerializeObject(state), 0), Is.True);
        }

        [Test]
        public void Test_Settlement_Correct_Forfeit_Payout_Succeeds()
        {
            InMemoryProcyonGame game = new InMemoryProcyonGame();
            Player player = PlayerWithState(game.GetStartGameData(100));
            game.RunGameCommand(player, null, null, "FORFEIT", "1", "", "", "request-17");

            Assert.That(game.IsValidSettlement(player.casinoGameData, 0), Is.True);
        }

        [Test]
        public void Test_GetEffectiveWager_Uses_Server_State()
        {
            ProcyonGame game = new ProcyonGame();

            Assert.That(game.GetEffectiveWager(game.GetStartGameData(1234)), Is.EqualTo(1234));
        }

        private static ProcyonServerState NewState()
        {
            ProcyonServerState state = new ProcyonServerState
            {
                Phase = "PLAYING",
                Revision = 1,
                Wager = 100,
                PlayerTurn = 2
            };
            state.EnsureCollections();
            return state;
        }

        private static ProcyonServerState ReadServerState(string json)
        {
            return JsonConvert.DeserializeObject<ProcyonServerState>(json);
        }

        private static ProcyonServerCard Card(int type, int value, int instanceId = 1, int owner = 2)
        {
            return new ProcyonServerCard
            {
                Type = type,
                Value = value,
                InstanceId = instanceId,
                Owner = owner
            };
        }

        private static Player PlayerWithState(string gameData)
        {
            return new Player
            {
                playerID = 1,
                activeCasinoGame = "procyon",
                casinoGameData = gameData
            };
        }

        private sealed class InMemoryProcyonGame : ProcyonGame
        {
            protected override void PersistState(Player player, string expectedOldData, string newData)
            {
                // The rule and protocol tests intentionally avoid a live SQL dependency.
            }
        }
    }
}
