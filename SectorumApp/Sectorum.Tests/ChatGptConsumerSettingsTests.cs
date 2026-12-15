using System.Collections.Generic;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ChatGptConsumerSettingsTests
    {
        [Test]
        public void DefaultsKeepNpcAndDirectorModelsAndReasoningIndependent()
        {
            var npc = ChatGptRequestSettings.ForNpcChat(_ => null);
            var director = ChatGptRequestSettings.ForGalaxyDirector(_ => null);

            Assert.AreEqual("gpt-5.6-luna", npc.Model);
            Assert.AreEqual("none", npc.ReasoningEffort);
            Assert.AreEqual("gpt-5.6-luna", director.Model);
            Assert.AreEqual("medium", director.ReasoningEffort);
        }

        [Test]
        public void DirectorSettingsDoNotReadOrChangeNpcSettings()
        {
            var settings = new Dictionary<string, string>
            {
                { "ChatGptNpcModel", "gpt-5.6-luna" },
                { "ChatGptNpcFallbackModel", "npc-fallback" },
                { "ChatGptNpcReasoningEffort", "none" },
                { "ChatGptDirectorModel", "director-model" },
                { "ChatGptDirectorFallbackModel", "director-fallback" },
                { "ChatGptDirectorReasoningEffort", "medium" }
            };

            var npcBefore = ChatGptRequestSettings.ForNpcChat(key => settings.ContainsKey(key) ? settings[key] : null);
            var director = ChatGptRequestSettings.ForGalaxyDirector(key => settings.ContainsKey(key) ? settings[key] : null);
            settings["ChatGptDirectorReasoningEffort"] = "low";
            var npcAfter = ChatGptRequestSettings.ForNpcChat(key => settings.ContainsKey(key) ? settings[key] : null);

            Assert.AreEqual("director-model", director.Model);
            Assert.AreEqual("director-fallback", director.FallbackModel);
            Assert.AreEqual("medium", director.ReasoningEffort);
            var directorFallbackRequest = director.WithResolvedModel(director.FallbackModel);
            Assert.AreEqual("director-fallback", directorFallbackRequest.Model);
            Assert.AreEqual("medium", directorFallbackRequest.ReasoningEffort);
            Assert.AreEqual("gpt-5.6-luna", npcBefore.Model);
            Assert.AreEqual("none", npcBefore.ReasoningEffort);
            Assert.AreEqual(npcBefore.Model, npcAfter.Model);
            Assert.AreEqual(npcBefore.FallbackModel, npcAfter.FallbackModel);
            Assert.AreEqual("none", npcAfter.ReasoningEffort);
        }

        [Test]
        public void NpcSettingsDoNotReadOrChangeDirectorSettingsAndFallbackKeepsConsumerEffort()
        {
            var settings = new Dictionary<string, string>
            {
                { "ChatGptNpcModel", "gpt-5.6-luna" },
                { "ChatGptNpcFallbackModel", "npc-fallback" },
                { "ChatGptNpcReasoningEffort", "none" },
                { "ChatGptDirectorModel", "gpt-5.6-luna" },
                { "ChatGptDirectorFallbackModel", "director-fallback" },
                { "ChatGptDirectorReasoningEffort", "medium" }
            };

            var directorBefore = ChatGptRequestSettings.ForGalaxyDirector(key => settings.ContainsKey(key) ? settings[key] : null);
            var npc = ChatGptRequestSettings.ForNpcChat(key => settings.ContainsKey(key) ? settings[key] : null);
            settings["ChatGptNpcReasoningEffort"] = "low";
            var directorAfter = ChatGptRequestSettings.ForGalaxyDirector(key => settings.ContainsKey(key) ? settings[key] : null);

            Assert.AreEqual("npc-fallback", npc.FallbackModel);
            Assert.AreEqual("none", npc.ReasoningEffort);
            var npcFallbackRequest = npc.WithResolvedModel(npc.FallbackModel);
            Assert.AreEqual("npc-fallback", npcFallbackRequest.Model);
            Assert.AreEqual("none", npcFallbackRequest.ReasoningEffort);
            Assert.AreEqual("medium", directorBefore.ReasoningEffort);
            Assert.AreEqual(directorBefore.Model, directorAfter.Model);
            Assert.AreEqual(directorBefore.FallbackModel, directorAfter.FallbackModel);
            Assert.AreEqual("medium", directorAfter.ReasoningEffort);
        }
    }
}
