using NUnit.Framework;
using Sectorum.Models;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PityShipEligibilityTests
    {
        [Test]
        public void EscapePodQualifiesWhenNoOtherOperationalHullExists()
        {
            Player player = new Player();
            Ship pod = new Ship { shipID = 10, shipClassKey = "escapepod", currentSectorNumber = 1 };
            player.ships[pod.shipID] = pod;

            Assert.That(player.QualifiesForPityShip(pod), Is.True);
        }

        [Test]
        public void DisabledAndEliminatedHullsDoNotBlockTheFreePulseExplorer()
        {
            Player player = new Player();
            Ship pod = new Ship { shipID = 10, shipClassKey = "escapepod", currentSectorNumber = 1 };
            player.ships[pod.shipID] = pod;
            player.ships[11] = new Ship { shipID = 11, shipClassKey = "pulseexplorer", currentSectorNumber = 4, disabled = true };
            player.ships[12] = new Ship { shipID = 12, shipClassKey = "galacticmarauder", currentSectorNumber = -1 };

            Assert.That(player.QualifiesForPityShip(pod), Is.True);
        }

        [Test]
        public void AnotherOperationalHullOrNotPilotingAnEscapePodBlocksEligibility()
        {
            Player player = new Player();
            Ship pod = new Ship { shipID = 10, shipClassKey = "escapepod", currentSectorNumber = 1 };
            player.ships[pod.shipID] = pod;
            player.ships[11] = new Ship { shipID = 11, shipClassKey = "pulseexplorer", currentSectorNumber = 4 };

            Assert.That(player.QualifiesForPityShip(pod), Is.False);
            Assert.That(player.QualifiesForPityShip(player.ships[11]), Is.False);
            Assert.That(player.QualifiesForPityShip(null), Is.False);
        }
    }
}
