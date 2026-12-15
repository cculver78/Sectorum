using NUnit.Framework;
using Sectorum.Models;

namespace Sectorum.Tests
{
    [TestFixture]
    public class BloomMissileTests
    {
        [TestCase(12.0, 5.0, 7.0)]
        [TestCase(5.0, 5.0, 0.0)]
        [TestCase(3.5, 3.5, 0.0)]
        [TestCase(0.0, 0.0, 0.0)]
        public void ConsumeNavigationHazardRemovesUpToMaximum(
            double startingNavHaz,
            double expectedConsumed,
            double expectedRemaining)
        {
            Sector sector = new Sector { navHaz = startingNavHaz };

            double consumed = sector.ConsumeNavigationHazard(5.0);

            Assert.AreEqual(expectedConsumed, consumed);
            Assert.AreEqual(expectedRemaining, sector.navHaz);
        }

        [Test]
        public void ConsumeNavigationHazardIgnoresNonPositiveMaximum()
        {
            Sector sector = new Sector { navHaz = 12.0 };

            Assert.AreEqual(0.0, sector.ConsumeNavigationHazard(0.0));
            Assert.AreEqual(12.0, sector.navHaz);
        }
    }
}
