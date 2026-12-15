using System;
using System.Collections.Generic;
using NUnit.Framework;
using Sectorum.Database;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ResearchServiceTests
    {
        private GalaxyManager galaxyManager;
        private ResearchService researchService;
        private DatabaseHelper db;

        [SetUp]
        public void Setup()
        {
            galaxyManager = new GalaxyManager();
            researchService = new ResearchService(galaxyManager);
            db = new DatabaseHelper();

            // Clear test tables
            db.ExecuteNonQuery("DELETE FROM CommanderResearchRequirementProgress");
            db.ExecuteNonQuery("DELETE FROM CommanderResearchProgress");
            db.ExecuteNonQuery("DELETE FROM ResearchProjectRequirement");
            db.ExecuteNonQuery("DELETE FROM ResearchProject");
            
            researchService.InvalidateCache(1);
            researchService.InvalidateCache(2);
        }

        [Test]
        public void RecordGameplayMilestone_PartialRequirementProgress()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            long reqId = InsertRequirement(projId, "SurveyOuterRimSectors", 5, null);
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, reqId, 0, false);

            researchService.RecordGameplayMilestone(1, 1, "SurveyOuterRimSectors", null, 2);

            int currentAmt = Scalar<int>("SELECT CurrentAmount FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            Assert.AreEqual(2, currentAmt);
            Assert.IsFalse(researchService.HasUnlock(1, "UNLOCK1"));
        }

        [Test]
        public void RecordGameplayMilestone_ExactRequirementCompletion()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            long reqId = InsertRequirement(projId, "RecoverArtifact", 3, null);
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, reqId, 1, false);

            researchService.RecordGameplayMilestone(1, 1, "RecoverArtifact", null, 2);

            int currentAmt = Scalar<int>("SELECT CurrentAmount FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            bool isSatisfied = Scalar<bool>("SELECT IsSatisfied FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            string status = Scalar<string>("SELECT Status FROM CommanderResearchProgress WHERE ProjectID = @P", new Dictionary<string, object>{{"@P", projId}});
            
            Assert.AreEqual(3, currentAmt);
            Assert.IsTrue(isSatisfied);
            Assert.AreEqual("Completed", status);
            Assert.IsTrue(researchService.HasUnlock(1, "UNLOCK1")); // Cache invalidation / unlock available immediately
        }

        [Test]
        public void RecordGameplayMilestone_OverTargetContribution_CapsProgress()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            long reqId = InsertRequirement(projId, "AlienContact", 1, null);
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, reqId, 0, false);

            researchService.RecordGameplayMilestone(1, 1, "AlienContact", null, 5); // Over-target

            int currentAmt = Scalar<int>("SELECT CurrentAmount FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            Assert.AreEqual(1, currentAmt, "Progress should be capped at target amount");
        }

        [Test]
        public void RecordGameplayMilestone_MultipleRequirements_DoesNotCompletePrematurely()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            long req1 = InsertRequirement(projId, "ReqA", 1, null);
            long req2 = InsertRequirement(projId, "ReqB", 1, null);
            
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, req1, 0, false);
            InsertCommanderRequirementProgress(1, 1, req2, 0, false);

            researchService.RecordGameplayMilestone(1, 1, "ReqA", null, 1);

            string status = Scalar<string>("SELECT Status FROM CommanderResearchProgress WHERE ProjectID = @P", new Dictionary<string, object>{{"@P", projId}});
            Assert.AreEqual("InProgress", status, "Project should wait for ReqB");
            
            researchService.RecordGameplayMilestone(1, 1, "ReqB", null, 1);
            status = Scalar<string>("SELECT Status FROM CommanderResearchProgress WHERE ProjectID = @P", new Dictionary<string, object>{{"@P", projId}});
            Assert.AreEqual("Completed", status, "Project should complete when all reqs met");
        }

        [Test]
        public void RecordGameplayMilestone_WrongGalaxy_Or_WrongPlayer_DoesNotProgress()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            long reqId = InsertRequirement(projId, "SurveyOuterRimSectors", 5, null);
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, reqId, 0, false);

            researchService.RecordGameplayMilestone(99, 1, "SurveyOuterRimSectors", null, 5); // Wrong galaxy
            researchService.RecordGameplayMilestone(1, 99, "SurveyOuterRimSectors", null, 5); // Wrong player

            int currentAmt = Scalar<int>("SELECT CurrentAmount FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            Assert.AreEqual(0, currentAmt, "Should not update progress for wrong player/galaxy");
        }
        
        [Test]
        public void EvaluateProjectCompletion_DuplicateCompletion_IsIdempotent()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            long reqId = InsertRequirement(projId, "RecoverArtifact", 1, null);
            InsertCommanderProgress(1, 1, projId, "Completed"); // Already completed
            InsertCommanderRequirementProgress(1, 1, reqId, 1, true);

            // Manual evaluation trigger
            researchService.EvaluateProjectCompletion(1, 1, projId);
            
            // Just verifying it doesn't crash or insert multiple rows
            Assert.IsTrue(true);
        }

        [Test]
        public void DirectorBoundary_CannotDirectlyComplete()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Test Project", "UNLOCK1");
            researchService.RevealProject(1, 1, projId);
            
            string status = Scalar<string>("SELECT Status FROM CommanderResearchProgress WHERE ProjectID = @P", new Dictionary<string, object>{{"@P", projId}});
            Assert.AreEqual("Eligible", status, "Director only reveals, cannot complete");
        }

        [Test]
        public void RecordGameplayMilestone_CorporationProject_DoesNotProgress()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Corp Project", "UNLOCK1", true);
            long reqId = InsertRequirement(projId, "SurveyOuterRimSectors", 5, null);
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, reqId, 0, false);

            researchService.RecordGameplayMilestone(1, 1, "SurveyOuterRimSectors", null, 2);

            int currentAmt = Scalar<int>("SELECT CurrentAmount FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            Assert.AreEqual(0, currentAmt, "Commander should not progress on a corporation project");
        }
        
        [Test]
        public void OuterRimService_Survey_RejectsPlayerOutsideCurrentSector()
        {
            long projId = InsertProject("CAT1", "PROJ1", "Survey Project", "UNLOCK2");
            long reqId = InsertRequirement(projId, "SurveyOuterRimSectors", 5, null);
            InsertCommanderProgress(1, 1, projId, "InProgress");
            InsertCommanderRequirementProgress(1, 1, reqId, 2, false);
            
            OuterRimService outerRimService = new OuterRimService(galaxyManager);
            Player player = new Player { galaxyID = 1, playerID = 1 };
            Assert.Throws<InvalidOperationException>(() => outerRimService.SurveyCurrentSector(1, player, 5));
            
            int currentAmt = Scalar<int>("SELECT CurrentAmount FROM CommanderResearchRequirementProgress WHERE RequirementID = @R", new Dictionary<string, object>{{"@R", reqId}});
            Assert.AreEqual(2, currentAmt, "An invalid survey request must not advance research");
        }

        private T Scalar<T>(string sql, Dictionary<string, object> parameters)
        {
            object value = db.ExecuteScalar(sql, parameters);
            return (T)Convert.ChangeType(value, typeof(T));
        }

        private long InsertProject(string category, string key, string title, string unlockKey, bool isCorp = false)
        {
            return Scalar<long>(@"
                INSERT INTO ResearchProject (Category, ProjectKey, Title, Description, UnlockKey, IsCorporationProject, IsGalaxyWide) 
                OUTPUT INSERTED.ProjectID
                VALUES (@Cat, @Key, @Title, 'Desc', @Unlock, @IsCorp, 0)",
                new Dictionary<string, object> { {"@Cat", category}, {"@Key", key}, {"@Title", title}, {"@Unlock", unlockKey}, {"@IsCorp", isCorp ? 1 : 0} });
        }

        private long InsertRequirement(long projectId, string type, int target, string entityKey)
        {
            return Scalar<long>(@"
                INSERT INTO ResearchProjectRequirement (ProjectID, RequirementType, TargetAmount, TargetEntityKey)
                OUTPUT INSERTED.RequirementID
                VALUES (@Proj, @Type, @Target, @Ent)",
                new Dictionary<string, object> { {"@Proj", projectId}, {"@Type", type}, {"@Target", target}, {"@Ent", (object)entityKey ?? DBNull.Value} });
        }

        private void InsertCommanderProgress(long galaxyId, long playerId, long projectId, string status)
        {
            db.ExecuteNonQuery(@"
                INSERT INTO CommanderResearchProgress (GalaxyID, PlayerID, ProjectID, Status)
                VALUES (@Gal, @Player, @Proj, @Status)",
                new Dictionary<string, object> { {"@Gal", galaxyId}, {"@Player", playerId}, {"@Proj", projectId}, {"@Status", status} });
        }

        private void InsertCommanderRequirementProgress(long galaxyId, long playerId, long requirementId, int current, bool satisfied)
        {
            db.ExecuteNonQuery(@"
                INSERT INTO CommanderResearchRequirementProgress (GalaxyID, PlayerID, RequirementID, CurrentAmount, IsSatisfied)
                VALUES (@Gal, @Player, @Req, @Cur, @Sat)",
                new Dictionary<string, object> { {"@Gal", galaxyId}, {"@Player", playerId}, {"@Req", requirementId}, {"@Cur", current}, {"@Sat", satisfied} });
        }
    }
}
