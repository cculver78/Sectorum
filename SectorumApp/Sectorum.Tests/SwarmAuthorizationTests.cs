using System;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;

namespace Sectorum.Tests
{
    [TestFixture]
    public class SwarmAuthorizationTests
    {
        [TestCase("TW v1.0.0 P(SWARM)", "SWARM")]
        [TestCase("TW v1.10.6 P(REACT)", "REACT")]
        [TestCase("TW v2.1.7 P(STEAM)", "STEAM")]
        [TestCase("TW v1.0.0 P(FLUTTER)", "FLUTTER")]
        [TestCase("Invalid Header", "")]
        [TestCase("", "")]
        public void ParseClientSourceExtractsCorrectIdentifier(string appSource, string expected)
        {
            Assert.AreEqual(expected, InputValidator.ParseClientSource(appSource));
        }

        [Test]
        public void SwarmPilotAllowlistIsClosedToTheInitialTwoAccounts()
        {
            Assert.That(SwarmAuthorizationPolicy.IsPilotAccount(new SectorumUser { loginID = "chuck" }), Is.True);
            Assert.That(SwarmAuthorizationPolicy.IsPilotAccount(new SectorumUser { loginID = "MIKE" }), Is.True);
            Assert.That(SwarmAuthorizationPolicy.IsPilotAccount(new SectorumUser { loginID = "other-user" }), Is.False);
            Assert.That(SwarmAuthorizationPolicy.IsPilotAccount(null), Is.False);
        }

        [Test]
        public void SwarmSourceCannotCreateAnAccount()
        {
            Assert.That(SwarmAuthorizationPolicy.CanCreateAccount("TW v2.0.10 P(SWARM)"), Is.False);
            Assert.That(SwarmAuthorizationPolicy.CanCreateAccount("TW v2.0.10 P(REACT)"), Is.True);
            Assert.That(SwarmAuthorizationPolicy.CanCreateAccount("TW v2.1.7 P(STEAM)"), Is.True);
            Assert.That(SwarmAuthorizationPolicy.CanCreateAccount("TW v1.0.0 P(FLUTTER)"), Is.True);
        }
    }
}
