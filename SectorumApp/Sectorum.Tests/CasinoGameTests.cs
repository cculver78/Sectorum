using NUnit.Framework;
using Sectorum.Casino;

namespace Sectorum.Tests
{
    [TestFixture]
    public class CasinoGameTests
    {
        [Test]
        public void Test_StartCasinoGame_Zetrona_Wheel_Zero_Wager()
        {
            CasinoGame game = CasinoGameFactory.GetCasinoGame("zetronawheel");

            Assert.That(game, Is.Not.Null);
            Assert.That(game.DeductInitialWager, Is.False);
            Assert.That(game.MinimumWager, Is.EqualTo(0));
        }

        [Test]
        public void Test_Zetrona_Can_Abandon_Before_Spin()
        {
            CasinoGame game = CasinoGameFactory.GetCasinoGame("zetronawheel");
            string startData = game.GetStartGameData(0);

            Assert.That(game.IsValidSettlement(startData, 0), Is.True);
            Assert.That(game.IsValidSettlement(startData, 1), Is.False);
        }

        [Test]
        public void Test_StartCasinoGame_Zygons_Gambit_Start_Validation()
        {
            AssertStartPayload("zygonsgambit", 100);
        }

        [Test]
        public void Test_StartCasinoGame_Drift_Racer()
        {
            AssertStartPayload("driftracer", 100);
        }

        [Test]
        public void Test_StartCasinoGame_Blork_Flork_Scimitars()
        {
            AssertStartPayload("blorkflorkscimitars", 100);
        }

        [Test]
        public void Test_StartCasinoGame_Korvas_Vault()
        {
            AssertStartPayload("korvasvault", 100);
        }

        [Test]
        public void Test_StartCasinoGame_Procyon_Uses_Server_State_And_Wager_Cap()
        {
            CasinoGame game = CasinoGameFactory.GetCasinoGame("procyon");

            Assert.That(game, Is.TypeOf<ProcyonGame>());
            Assert.That(game.AllowsNewGameStart, Is.False);
            Assert.That(game.MinimumWager, Is.EqualTo(100));
            Assert.That(game.MaximumWager, Is.EqualTo(ProcyonGame.TABLE_MAXIMUM_WAGER));
            Assert.That(game.GetStartGameData(100), Is.Not.EqualTo("INIT"));
        }

        private static void AssertStartPayload(string gameKey, long wager)
        {
            CasinoGame game = CasinoGameFactory.GetCasinoGame(gameKey);

            Assert.That(game, Is.Not.Null, gameKey);
            Assert.That(game.DeductInitialWager, Is.True, gameKey);
            Assert.That(game.GetStartGameData(wager), Is.Not.EqualTo("INIT"), gameKey);
        }
    }
}
