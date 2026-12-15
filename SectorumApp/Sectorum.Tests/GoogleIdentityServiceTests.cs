using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class GoogleIdentityServiceTests
    {
        [TestCase("New.Captain+game@gmail.com", "newcaptaingame")]
        [TestCase("---@example.com", "captain")]
        [TestCase("Mixed_CASE@example.com", "mixedcase")]
        public void CreateLoginIdBaseProducesSafeLoginIds(string email, string expected)
        {
            Assert.AreEqual(expected, GoogleIdentityService.CreateLoginIdBase(email));
        }

        [Test]
        public void CreateLoginIdBaseLeavesRoomForCollisionSuffix()
        {
            string result = GoogleIdentityService.CreateLoginIdBase(
                "abcdefghijklmnopqrstuvwxyz1234567890abcdefghij@example.com");

            Assert.AreEqual(40, result.Length);
        }

        [Test]
        public void GetAllowedClientIdsIncludesOnlyConfiguredDistinctClientIds()
        {
            var result = GoogleIdentityService.GetAllowedClientIds(
                " web-client.apps.googleusercontent.com ",
                "desktop-client.apps.googleusercontent.com");

            CollectionAssert.AreEqual(
                new[] { "web-client.apps.googleusercontent.com", "desktop-client.apps.googleusercontent.com" },
                result);
        }

        [Test]
        public void GetAllowedClientIdsOmitsBlankValuesAndDuplicates()
        {
            var result = GoogleIdentityService.GetAllowedClientIds(
                "web-client.apps.googleusercontent.com",
                " web-client.apps.googleusercontent.com ");

            CollectionAssert.AreEqual(new[] { "web-client.apps.googleusercontent.com" }, result);
            Assert.AreEqual(0, GoogleIdentityService.GetAllowedClientIds(" ", null).Count);
        }
    }
}
