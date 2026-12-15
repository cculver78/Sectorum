using NUnit.Framework;
using Sectorum;
using Sectorum.Models;
using Sectorum.Services;
using System.Collections.Generic;

namespace Sectorum.Tests
{
    [TestFixture]
    public class QuestManagerTests
    {
        [TestCase("tutorialpart5")]
        [TestCase("TutorialPart5")]
        [TestCase("TUTORIALPART5")]
        public void Part5EligibilityMatchesLegacyCapitalization(string questKey)
        {
            Quest quest = EligiblePart5Quest();
            quest.questKey = questKey;

            Assert.IsTrue(QuestManager.IsEligibleFirstFlightPart5Quest(quest));
        }

        [Test]
        public void Part5EligibilityRequiresAcceptedIncompleteUnclaimedQuest()
        {
            Quest unaccepted = EligiblePart5Quest();
            unaccepted.accepted = false;

            Quest completed = EligiblePart5Quest();
            completed.completed = true;

            Quest claimed = EligiblePart5Quest();
            claimed.questData = "CLAIMED";

            Assert.Multiple(() =>
            {
                Assert.IsFalse(QuestManager.IsEligibleFirstFlightPart5Quest(unaccepted));
                Assert.IsFalse(QuestManager.IsEligibleFirstFlightPart5Quest(completed));
                Assert.IsFalse(QuestManager.IsEligibleFirstFlightPart5Quest(claimed));
                Assert.IsFalse(QuestManager.IsEligibleFirstFlightPart5Quest(new Quest { questKey = "caprica", accepted = true }));
                Assert.IsFalse(QuestManager.IsEligibleFirstFlightPart5Quest(null));
            });
        }

        [TestCase("complete")]
        [TestCase("completed")]
        public void Part5EligibilityRepairsLegacyDataWhenCompletedFlagIsFalse(string questData)
        {
            Quest quest = EligiblePart5Quest();
            quest.questData = questData;

            Assert.IsTrue(QuestManager.IsEligibleFirstFlightPart5Quest(quest));
        }

        [Test]
        public void CompletingPart5SetsClaimableStateAndSavesOnce()
        {
            Quest quest = EligiblePart5Quest();
            int saveCount = 0;

            bool completed = QuestManager.CompleteFirstFlightPart5(
                new List<Quest> { quest },
                savedQuest =>
                {
                    Assert.AreSame(quest, savedQuest);
                    saveCount++;
                });

            Assert.Multiple(() =>
            {
                Assert.IsTrue(completed);
                Assert.AreEqual("completed", quest.questData);
                Assert.IsTrue(quest.completed);
                Assert.IsFalse(quest.active);
                Assert.AreEqual(1, saveCount);
            });
        }

        [Test]
        public void CompletingPart5IsIdempotent()
        {
            Quest quest = EligiblePart5Quest();
            int saveCount = 0;
            var quests = new List<Quest> { quest };

            Assert.IsTrue(QuestManager.CompleteFirstFlightPart5(quests, _ => saveCount++));
            Assert.IsFalse(QuestManager.CompleteFirstFlightPart5(quests, _ => saveCount++));
            Assert.AreEqual(1, saveCount);
        }

        [Test]
        public void UpgradePurchaseMustBeSuccessfulHookAtStardock()
        {
            Port stardock = new Port { portType = Constants.PORT_TYPE_STARDOCK };
            Port ordinaryPort = new Port { portType = Constants.PORT_TYPE_CLASS_0 };

            Assert.Multiple(() =>
            {
                Assert.IsTrue(QuestManager.IsQualifyingFirstFlightUpgradePurchase("buyupgrade", stardock));
                Assert.IsTrue(QuestManager.IsQualifyingFirstFlightUpgradePurchase("BUYUPGRADE", stardock));
                Assert.IsFalse(QuestManager.IsQualifyingFirstFlightUpgradePurchase("porttrade", stardock));
                Assert.IsFalse(QuestManager.IsQualifyingFirstFlightUpgradePurchase("buyupgrade", ordinaryPort));
                Assert.IsFalse(QuestManager.IsQualifyingFirstFlightUpgradePurchase("buyupgrade", null));
            });
        }

        [Test]
        public void DiagnosticsOnlyApplyToUnresolvedPart5Quest()
        {
            Quest unresolved = EligiblePart5Quest();
            unresolved.accepted = false;
            Quest claimed = EligiblePart5Quest();
            claimed.questData = "claimed";

            Assert.IsTrue(QuestManager.HasUnresolvedFirstFlightPart5Quest(new[] { unresolved }));
            Assert.IsFalse(QuestManager.HasUnresolvedFirstFlightPart5Quest(new[] { claimed }));
            Assert.IsFalse(QuestManager.HasUnresolvedFirstFlightPart5Quest(new[] { new Quest { questKey = "caprica" } }));
            Assert.IsFalse(QuestManager.HasUnresolvedFirstFlightPart5Quest(null));
        }

        private static Quest EligiblePart5Quest()
        {
            return new Quest
            {
                questKey = "tutorialpart5",
                accepted = true,
                completed = false,
                active = true,
                questData = "forceaccept"
            };
        }
    }
}
