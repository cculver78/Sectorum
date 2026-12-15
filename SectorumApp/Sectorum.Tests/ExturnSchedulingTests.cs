using System;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ExturnSchedulingTests
    {
        [TestCase(1, 1429, false)]
        [TestCase(1, 1430, true)]
        [TestCase(2, 699, false)]
        [TestCase(2, 700, true)]
        [TestCase(4, 349, false)]
        [TestCase(4, 350, true)]
        [TestCase(3, 1440, false)]
        public void ScheduledExturnRequiresConfiguredInterval(int dailyIntervals, int elapsedMinutes, bool expected)
        {
            DateTime now = new DateTime(2026, 7, 18, 12, 0, 0);

            bool result = GalaxyOps.IsScheduledExturnDue(now.AddMinutes(-elapsedMinutes), dailyIntervals, now);

            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
