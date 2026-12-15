using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;
using DirectorProposal = Sectorum.Models.DirectorDecisionProposal;

namespace Sectorum.Tests
{
    [TestFixture]
    public class GalaxyDirectorServiceTests
    {
        private GalaxyDirectorService CreateService() => new GalaxyDirectorService(new GalaxyManager());

        private static string FindRepositoryFile(params string[] relativeParts)
        {
            DirectoryInfo current = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (current != null)
            {
                string candidate = relativeParts.Aggregate(current.FullName, Path.Combine);
                if (File.Exists(candidate)) return candidate;
                current = current.Parent;
            }

            Assert.Fail("Could not locate repository file: " + Path.Combine(relativeParts));
            return null;
        }

        private Galaxy CreateGalaxy() => new Galaxy
        {
            galaxyID = 1,
            galaxyName = "Procyon Prime",
            cols = 20,
            rows = 20,
            bigBangComplete = true,
            readyForJoin = true
        };

        private DirectorWorldSnapshot CreateSnapshot()
        {
            return new DirectorWorldSnapshot
            {
                Galaxy = new GalaxySummaryDto { GalaxyId = 1, GalaxyName = "Procyon Prime", SectorCount = 400 },
                ExplorationCandidates = new List<ExplorationCandidateDto>
                {
                    new ExplorationCandidateDto { SectorNumber = 150, Ring = 2 },
                    new ExplorationCandidateDto { SectorNumber = 250, Ring = 3 }
                },
                EligiblePorts = new List<EligibleDirectorPortDto>
                {
                    new EligibleDirectorPortDto { PortId = 10, PortName = "Farpoint", SectorNumber = 30,
                        CanIssueContracts = true, TradableCommodities = new List<string> { "fuel", "organics", "equipment" } }
                },
                NotableNpcs = new List<NotableNpcDto> { new NotableNpcDto { Name = "Tinfoil Tom", SectorNumber = 20 } },
                Budgets = new DirectorBudgetDto
                {
                    MajorStorylineSlotsAvailable = 2,
                    MinorEventSlotsAvailable = 5,
                    ContractSlotsAvailable = 2,
                    DiscoverySlotsAvailable = 2,
                    MarketEventSlotsAvailable = 2
                },
                RecentHistory = new RecentHistoryDto()
            };
        }

        private DirectorProposal CreateProposal(string action, DirectorActionParameters parameters = null)
        {
            return new DirectorProposal
            {
                Decision = "CREATE_EVENT",
                ActionType = action,
                Title = "A new development",
                Category = "Storyline",
                Narrative = "A report reaches the galaxy.",
                Reasoning = "Relevant to current events.",
                Parameters = parameters ?? new DirectorActionParameters { DurationHours = 8 }
            };
        }

        [Test]
        public void ParseProposal_AcceptsStrictJsonObject()
        {
            DirectorProposal proposal = CreateService().ParseProposal(
                "{\"decision\":\"CREATE_EVENT\",\"actionType\":\"POST_NEWS\",\"title\":\"Headline\",\"category\":\"Storyline\",\"narrative\":\"Report\",\"reasoning\":\"Context\",\"parameters\":{\"durationHours\":8}}");
            Assert.AreEqual("POST_NEWS", proposal.ActionType);
            Assert.AreEqual(8, proposal.Parameters.DurationHours);
        }

        [TestCase("```json\n{\"decision\":\"NO_ACTION\",\"actionType\":\"NO_ACTION\"}\n```")]
        [TestCase("Here is the proposal: {\"decision\":\"NO_ACTION\",\"actionType\":\"NO_ACTION\"}")]
        [TestCase("{\"decision\":\"NO_ACTION\",\"decision\":\"CREATE_EVENT\",\"actionType\":\"NO_ACTION\"}")]
        [TestCase("{\"Decision\":\"NO_ACTION\",\"actionType\":\"NO_ACTION\"}")]
        [TestCase("{\"decision\":\"NO_ACTION\",\"actionType\":\"NO_ACTION\",\"executeSql\":\"DELETE\"}")]
        [TestCase("{\"decision\":\"CREATE_EVENT\",\"actionType\":\"CREATE_MARKET_EVENT\",\"parameters\":{\"marketModifierPct\":29.5}}")]
        [TestCase("{\"decision\":\"CREATE_EVENT\",\"actionType\":\"CREATE_MARKET_EVENT\",\"parameters\":{\"marketModifierPct\":\"30\"}}")]
        public void ParseProposal_RejectsFencesPreambleDuplicateAndUnsupportedFields(string json)
        {
            Assert.Throws<InvalidOperationException>(() => CreateService().ParseProposal(json));
        }

        [Test]
        public void ValidateProposal_NoActionIsValid()
        {
            DirectorProposal proposal = new DirectorProposal { Decision = "NO_ACTION", ActionType = "NO_ACTION" };
            Assert.IsNull(CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>()));
        }

        [Test]
        public void ValidateProposal_NoActionRejectsUnusedEventReferences()
        {
            DirectorProposal proposal = new DirectorProposal { Decision = "NO_ACTION", ActionType = "NO_ACTION", ParentEventId = 999 };
            Assert.That(CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>()),
                Does.Contain("cannot include event references"));
        }

        [Test]
        public void ValidateProposal_IllegalMarketModifierIsRejectedWithoutClamping()
        {
            DirectorProposal proposal = CreateProposal("CREATE_MARKET_EVENT", new DirectorActionParameters
            {
                PortId = 10, Commodity = "equipment", MarketModifierPct = 70, DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>());
            Assert.That(error, Does.Contain("between -30 and +30"));
            Assert.AreEqual(70, proposal.Parameters.MarketModifierPct);
        }

        [Test]
        public void ValidateProposal_InvalidMarketPortIsRejected()
        {
            DirectorProposal proposal = CreateProposal("CREATE_MARKET_EVENT", new DirectorActionParameters
            {
                PortId = 999, Commodity = "equipment", MarketModifierPct = 20, DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>());
            Assert.That(error, Does.Contain("Referenced port or commodity"));
        }

        [Test]
        public void ValidateProposal_ExplicitRingZeroDiscoveryIsRejectedWithoutRedirection()
        {
            DirectorProposal proposal = CreateProposal("CREATE_DISCOVERY", new DirectorActionParameters
            {
                SectorNumber = 1, DiscoveryType = "derelictship", DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>());
            Assert.That(error, Does.Contain("no substitute sector"));
            Assert.AreEqual(1, proposal.Parameters.SectorNumber);
        }

        [Test]
        public void ValidateProposal_UnknownNpcIsRejected()
        {
            DirectorProposal proposal = CreateProposal("SEND_NPC_MESSAGE", new DirectorActionParameters
            {
                NpcName = "Unknown Captain", DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>());
            Assert.That(error, Does.Contain("Referenced NPC does not exist"));
        }

        [Test]
        public void ValidateProposal_NpcCooldownRejectsInsteadOfWarning()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            snapshot.RecentHistory.NpcsOnCooldown.Add("Tinfoil Tom");
            DirectorProposal proposal = CreateProposal("SEND_NPC_MESSAGE", new DirectorActionParameters
            {
                NpcName = "Tinfoil Tom", DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("broadcast cooldown"));
        }

        [Test]
        public void ValidateProposal_InvalidDiscoveryTypeRejected()
        {
            DirectorProposal proposal = CreateProposal("CREATE_DISCOVERY", new DirectorActionParameters
            {
                SectorNumber = 150, DiscoveryType = "madeup", DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>());
            Assert.That(error, Does.Contain("Invalid or missing discovery type"));
            Assert.AreEqual(150, proposal.Parameters.SectorNumber);
        }

        [Test]
        public void ValidateProposal_ContractRequiresEligiblePortAndExactObjectiveAmount()
        {
            DirectorProposal proposal = CreateProposal("CREATE_CONTRACT", new DirectorActionParameters
            {
                PortId = 10, ContractObjectiveType = "PirateKill", ContractRequiredAmount = 9, DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, CreateSnapshot(), new List<string>());
            Assert.That(error, Does.Contain("between 1 and 5"));
            Assert.AreEqual(9, proposal.Parameters.ContractRequiredAmount);
        }

        [Test]
        public void ValidateProposal_ContractPortInNonPveGalaxyIsIneligible()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            snapshot.EligiblePorts[0].CanIssueContracts = false;
            DirectorProposal proposal = CreateProposal("CREATE_CONTRACT", new DirectorActionParameters
            {
                PortId = 10, ContractObjectiveType = "PirateKill", ContractRequiredAmount = 2, DurationHours = 8
            });
            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("not eligible for contracts"));
        }

        [Test]
        public void ValidateProposal_ContinuationRequiresExistingParentAndRejectsOtherActionsWithParent()
        {
            DirectorProposal continuation = CreateProposal("CONTINUE_EVENT");
            continuation.Decision = "CONTINUE_EVENT";
            Assert.That(CreateService().ValidateProposal(CreateGalaxy(), continuation, CreateSnapshot(), new List<string>()),
                Does.Contain("requires an explicit parentEventId"));

            DirectorProposal newsWithParent = CreateProposal("POST_NEWS");
            newsWithParent.ParentEventId = 999;
            Assert.That(CreateService().ValidateProposal(CreateGalaxy(), newsWithParent, CreateSnapshot(), new List<string>()),
                Does.Contain("parentEventId is supported only"));
        }

        [Test]
        public void StorylineValidationRequiresTrackedContractOutcomeBeforeContinuation()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            snapshot.ActiveStorylinesAndEvents.Add(new ActiveDirectorEventDto
            {
                EventId = 42, StorylineId = "arc-1", Status = "Active", ActionType = "CREATE_CONTRACT",
                AssociatedContractId = 55, UnderlyingState = "Accepted", RemainingHours = 4
            });
            DirectorProposal continuation = CreateProposal("CONTINUE_EVENT");
            continuation.Decision = "CONTINUE_EVENT";
            continuation.ParentEventId = 42;
            continuation.StorylineId = "arc-1";

            Assert.That(CreateService().ValidateProposal(CreateGalaxy(), continuation, snapshot, new List<string>()),
                Does.Contain("tracked outcome"));

            snapshot.ActiveStorylinesAndEvents[0].UnderlyingState = "Completed";
            Assert.IsNull(CreateService().ValidateProposal(CreateGalaxy(), continuation, snapshot, new List<string>()));
        }

        [Test]
        public void TargetSlotTimeUsesProvidedOperationalWallClockWithoutUtcConversion()
        {
            DateTime slot = GalaxyDirectorService.GetTargetSlotTime(new DateTime(2026, 10, 4, 3, 45, 0, DateTimeKind.Unspecified));
            Assert.AreEqual(4, slot.Hour);
            Assert.AreEqual(DateTimeKind.Unspecified, slot.Kind);
            Assert.AreEqual(0, GalaxyDirectorService.GetTargetSlotTime(new DateTime(2026, 10, 4, 0, 15, 0)).Hour);
            Assert.AreEqual(8, GalaxyDirectorService.GetTargetSlotTime(new DateTime(2026, 10, 4, 7, 59, 0)).Hour);
            Assert.AreEqual(12, GalaxyDirectorService.GetTargetSlotTime(new DateTime(2026, 10, 4, 11, 59, 0)).Hour);
            Assert.AreEqual(16, GalaxyDirectorService.GetTargetSlotTime(new DateTime(2026, 10, 4, 17, 59, 0)).Hour);
            Assert.AreEqual(20, GalaxyDirectorService.GetTargetSlotTime(new DateTime(2026, 10, 4, 21, 59, 0)).Hour);
        }

        [Test]
        public void ForcedLiveRunsRequireAdminAndDevelopmentGateButDryRunsRemainRepeatable()
        {
            Assert.IsFalse(GalaxyDirectorService.IsForcedLiveRunAllowed(true, false, false, true));
            Assert.IsFalse(GalaxyDirectorService.IsForcedLiveRunAllowed(true, false, true, false));
            Assert.IsTrue(GalaxyDirectorService.IsForcedLiveRunAllowed(true, false, true, true));
            Assert.IsTrue(GalaxyDirectorService.IsForcedLiveRunAllowed(true, true, false, false));
        }

        [Test]
        public void BuildSystemPromptExplainsRejectionAndPublicBroadcastSemantics()
        {
            string prompt = CreateService().BuildSystemPrompt();
            Assert.That(prompt, Does.Contain("Do not substitute targets, clamp values"));
            Assert.That(prompt, Does.Contain("not a direct ship-to-ship hail"));
            Assert.That(prompt, Does.Contain("InteractionSummary"));
            Assert.That(prompt, Does.Contain("NO_ACTION"));
            Assert.That(prompt, Does.Contain("FAIL-CLOSED PRIVACY RULE"));
        }

        [Test]
        public void ParseProposal_AcceptsV2Fields()
        {
            string json = @"
            {
                ""decision"": ""CREATE_EVENT"",
                ""actionType"": ""POST_NEWS"",
                ""title"": ""Corridor Open"",
                ""category"": ""Economic"",
                ""phase"": ""Active"",
                ""visibility"": ""Public"",
                ""publicClue"": ""Strange trade waves detected."",
                ""isMajorEvent"": false,
                ""npcNarrativeFact"": ""Tinfoil Tom was spotted near Farpoint."",
                ""narrative"": ""Trade flows continue along the inner rings."",
                ""reasoning"": ""Snapshot economic conditions"",
                ""parameters"": {
                    ""durationHours"": 12,
                    ""cooperativeObjectiveType"": ""CommodityDelivery"",
                    ""cooperativeTargetAmount"": 100,
                    ""corporationId"": 5
                }
            }";

            DirectorProposal proposal = CreateService().ParseProposal(json);
            Assert.AreEqual("Active", proposal.Phase);
            Assert.AreEqual("Public", proposal.Visibility);
            Assert.AreEqual("Strange trade waves detected.", proposal.PublicClue);
            Assert.IsFalse(proposal.IsMajorEvent.Value);
            Assert.AreEqual("CommodityDelivery", proposal.Parameters.CooperativeObjectiveType);
            Assert.AreEqual(100, proposal.Parameters.CooperativeTargetAmount);
            Assert.AreEqual(5, proposal.Parameters.CorporationId);
        }

        [Test]
        public void ValidateProposal_RejectsMajorEventWhenNoSlotsAvailable()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            snapshot.Budgets.MajorStorylineSlotsAvailable = 0;

            DirectorProposal proposal = CreateProposal("POST_NEWS");
            proposal.IsMajorEvent = true;
            proposal.Parameters.DurationHours = 24;

            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("No major event budget slots available"));
        }

        [Test]
        public void ValidateProposal_MajorEventRequires12To48Hours()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            snapshot.Budgets.MajorStorylineSlotsAvailable = 1;

            DirectorProposal proposal = CreateProposal("POST_NEWS");
            proposal.IsMajorEvent = true;
            proposal.Parameters.DurationHours = 8; // too short for major event

            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("Major event duration must be explicitly between 12 and 48 hours"));

            proposal.Parameters.DurationHours = 24;
            Assert.IsNull(CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>()));
        }

        [Test]
        public void ValidateProposal_RejectsHiddenSectorNumberLeakage()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            DirectorProposal proposal = CreateProposal("CREATE_DISCOVERY", new DirectorActionParameters
            {
                SectorNumber = 150,
                DiscoveryType = "derelictship",
                DurationHours = 8
            });
            proposal.Visibility = "Hidden";
            proposal.Narrative = "Captains should immediately navigate to sector 150 to locate the beacon.";

            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("leaks hidden sector coordinates"));
        }

        [Test]
        public void ValidateProposal_ValidatesCorporationExistence()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            snapshot.EligibleCorporations.Add(new EligibleDirectorCorporationDto { CorporationId = 42, CorporationName = "Weyland" });

            DirectorProposal proposal = CreateProposal("POST_NEWS", new DirectorActionParameters
            {
                DurationHours = 8,
                CorporationId = 999 // Not eligible
            });

            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("Referenced corporation does not exist"));

            proposal.Parameters.CorporationId = 42;
            Assert.IsNull(CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>()));
        }

        [Test]
        public void ValidateProposal_GroundedNpcMemoryRequiresSnapshotNpc()
        {
            DirectorWorldSnapshot snapshot = CreateSnapshot();
            DirectorProposal proposal = CreateProposal("SEND_NPC_MESSAGE", new DirectorActionParameters
            {
                NpcName = "Unknown Captain",
                DurationHours = 8
            });
            proposal.NpcNarrativeFact = "Captain Unknown was seen leaving the docks.";

            string error = CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>());
            Assert.That(error, Does.Contain("grounded to a notable NPC"));

            proposal.Parameters.NpcName = "Tinfoil Tom";
            proposal.NpcNarrativeFact = "Tinfoil Tom was muttering about subspace pulses.";
            Assert.IsNull(CreateService().ValidateProposal(CreateGalaxy(), proposal, snapshot, new List<string>()));
        }

        [Test]
        public void AuditRetentionDays_DefaultsTo30()
        {
            int days = GalaxyDirectorService.GetAuditRetentionDays();
            Assert.AreEqual(30, days);
        }

        [Test]
        public void ReclaimedRejectedCycle_RetriesRejectedDecisionsAndKeepsCommittedDecisions()
        {
            string service = File.ReadAllText(FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "GalaxyDirectorService.cs"));

            StringAssert.Contains("OUTPUT INSERTED.CycleID INTO @ReclaimedCycles", service);
            StringAssert.Contains("DELETE decision", service);
            StringAssert.Contains("INNER JOIN @ReclaimedCycles AS reclaimed ON reclaimed.CycleID = decision.CycleID", service);
            StringAssert.Contains("WHERE decision.ValidationStatus = 'Rejected'", service);
            StringAssert.Contains("recorded.CreatedEventID.HasValue", service);
            StringAssert.Contains("Decision {recorded.DecisionIndex} rejected: {recorded.RejectionReason}", service);
        }

        [Test]
        public void ScheduledDirector_UsesBoundedParallelCyclesAndLongerRequestTimeout()
        {
            string service = File.ReadAllText(FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "GalaxyDirectorService.cs"));
            string script = File.ReadAllText(FindRepositoryFile("General", "run_galaxy_director.ps1"));
            string webConfig = File.ReadAllText(FindRepositoryFile("SectorumApp", "Sectorum", "Web.config"));
            string deployScript = File.ReadAllText(FindRepositoryFile("Rebuild-Backend.ps1"));

            StringAssert.Contains("MaxConcurrentScheduledCycles = 4", service);
            StringAssert.Contains("MaxDegreeOfParallelism = MaxConcurrentScheduledCycles", service);
            StringAssert.Contains("results.OrderBy(result => result.GalaxyId)", service);
            StringAssert.Contains("$requestTimeoutSeconds = 300", script);
            StringAssert.Contains("-TimeoutSec $requestTimeoutSeconds", script);
            StringAssert.Contains("PARTIAL - $($successfulResults.Count) galaxy cycle(s) completed", script);
            StringAssert.Contains("executionTimeout=\"360\"", webConfig);
            StringAssert.Contains("$compilationConfig.SetAttribute(\"debug\", \"false\")", deployScript);
        }
    }
}
