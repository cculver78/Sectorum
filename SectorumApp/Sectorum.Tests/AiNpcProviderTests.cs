using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class AiNpcProviderTests
    {
        private sealed class MockAiNpcChatProvider : IAiNpcChatProvider
        {
            public string ProviderName => "MockProvider";
            public bool IsConfigured { get; set; } = true;
            public Func<AiNpcChatContext, string> ReplyGenerator { get; set; }

            public Task<string> GenerateReplyAsync(AiNpcChatContext context, CancellationToken cancellationToken)
            {
                if (ReplyGenerator != null)
                {
                    return Task.FromResult(ReplyGenerator(context));
                }
                return Task.FromResult("Mock reply.");
            }
        }

        [Test]
        public void BuildInstructionsIncludesCharacterDossierAndRules()
        {
            var context = new AiNpcChatContext
            {
                NpcName = "Tinfoil Tom",
                NpcShipName = "The Great Cursor's Vessel",
                NpcFaction = Ship.FACTION_TOM,
                AlienClass = "",
                PlayerName = "Starbuck",
                PlayerShipName = "Galactica",
                PlayerText = "Who are you?"
            };

            string instructions = ChatGptResponsesProvider.BuildInstructions(context);

            Assert.IsTrue(instructions.Contains("You are roleplaying a ship captain"), "Must include roleplay prompt");
            Assert.IsTrue(instructions.Contains("under 300 characters"), "Must enforce length boundary");
            Assert.IsTrue(instructions.Contains("Tinfoil Tom"), "Must include character name");
            Assert.IsTrue(instructions.Contains("Visible caller: Captain Starbuck"), "Must include player caller identity");
        }

        [Test]
        public void BuildTurnsFormatsUserAndAssistantRolesFromHistory()
        {
            var context = new AiNpcChatContext
            {
                PlayerName = "Starbuck",
                PlayerText = "Identify yourself.",
                History = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("Captain Starbuck", "Hailing."),
                    new KeyValuePair<string, string>("Scraps", "Need repairs? Cheap!")
                }
            };

            var turns = ChatGptResponsesProvider.BuildTurns(context);

            Assert.AreEqual(3, turns.Count);
            Assert.AreEqual("user", turns[0].Key);
            Assert.AreEqual("Hailing.", turns[0].Value);
            Assert.AreEqual("assistant", turns[1].Key);
            Assert.AreEqual("Need repairs? Cheap!", turns[1].Value);
            Assert.AreEqual("user", turns[2].Key);
            Assert.AreEqual("Identify yourself.", turns[2].Value);
        }

        [Test]
        public void AiNpcChatServiceUsesConfiguredProvider()
        {
            var mockProvider = new MockAiNpcChatProvider
            {
                ReplyGenerator = ctx => "Provider generated response for " + ctx.PlayerName
            };

            var service = new AiNpcChatService(
                null,
                workItem => Task.Run(() => workItem(CancellationToken.None)),
                () => DateTime.UtcNow,
                mockProvider);

            Assert.IsTrue(service.Enabled, "Service must be enabled when provider is configured");
        }
    }
}
