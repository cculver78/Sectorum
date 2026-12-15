using NUnit.Framework;
using Sectorum.Services;
using System;
using System.Net.Mail;

namespace Sectorum.Tests
{
    [TestFixture]
    public class EmailServiceTests
    {
        private static readonly DateTime FeedbackTime = new DateTime(2026, 7, 29, 20, 52, 8);

        [Test]
        public void VerifiedFeedbackEmailIsDisplayedAndUsedAsReplyTo()
        {
            string body = BuildBody("player@example.com", true);

            StringAssert.Contains("<strong>Email:</strong>", body);
            StringAssert.Contains("href='mailto:player@example.com'", body);
            StringAssert.Contains("player@example.com", body);
            StringAssert.Contains("(Verified)", body);

            using (var message = new MailMessage())
            {
                EmailService.AddVerifiedFeedbackReplyTo(message, "player@example.com", true);

                Assert.AreEqual(1, message.ReplyToList.Count);
                Assert.AreEqual("player@example.com", message.ReplyToList[0].Address);
            }
        }

        [Test]
        public void UnverifiedFeedbackEmailIsDisplayedButNotUsedAsReplyTo()
        {
            string body = BuildBody("player@example.com", false);

            StringAssert.Contains("player@example.com", body);
            StringAssert.Contains("(Unverified)", body);
            StringAssert.DoesNotContain("mailto:", body);

            using (var message = new MailMessage())
            {
                EmailService.AddVerifiedFeedbackReplyTo(message, "player@example.com", false);

                Assert.AreEqual(0, message.ReplyToList.Count);
            }
        }

        [Test]
        public void MissingFeedbackEmailIsShownAsNotProvidedAndHasNoReplyTo()
        {
            string body = BuildBody("", false);

            StringAssert.Contains("<strong>Email:</strong>", body);
            StringAssert.Contains("Not provided", body);

            using (var message = new MailMessage())
            {
                EmailService.AddVerifiedFeedbackReplyTo(message, "", false);

                Assert.AreEqual(0, message.ReplyToList.Count);
            }
        }

        [Test]
        public void FeedbackEmailAddressIsHtmlEncoded()
        {
            string body = BuildBody("player'&<test>@example.com", false);

            StringAssert.Contains("player&#39;&amp;&lt;test&gt;@example.com", body);
            StringAssert.DoesNotContain("player'&<test>@example.com", body);
        }

        [Test]
        public void FeedbackNotificationKeepsExistingContext()
        {
            string body = BuildBody("player@example.com", true);

            StringAssert.Contains("<strong>User:</strong> fogle", body);
            StringAssert.Contains("<strong>Player Name:</strong> Sir Frank", body);
            StringAssert.Contains("<strong>Galaxy Name:</strong> Astrafire (ID: 9)", body);
            StringAssert.Contains("<strong>Sector:</strong> 737", body);
            StringAssert.Contains("<strong>Ship:</strong> USS Enterprise E (ID: 4701)", body);
            StringAssert.Contains($"<strong>Time:</strong> {FeedbackTime}", body);
            StringAssert.Contains("First line<br>Second line", body);
        }

        private static string BuildBody(string playerEmail, bool emailVerified)
        {
            return EmailService.BuildFeedbackEmailBody(
                "First line\nSecond line",
                "fogle",
                playerEmail,
                emailVerified,
                9,
                "Astrafire",
                "Sir Frank",
                737,
                4701,
                "USS Enterprise E",
                FeedbackTime);
        }
    }
}
