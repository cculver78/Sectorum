using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class MutationInventoryTests
    {
        [Test]
        public void AllStateChangingCommandsMustHaveRegistryPolicy()
        {
            string[] knownMutations = new string[]
            {
                "transferinventorybetweenships", "transferinventorybetweenshipandplanet", "jettisoncargo", "alientradegoodpurchased",
                "buyinventoryitem", "sellinventoryitem", "deployfighters", "deploymines", "recoverfighters", "recovermines",
                "buyrepoitem", "purchaseitemrecovery", "sellartifact", "buyship", "sellship", "repairship", "upgradeport",
                "buyport", "sellport", "buildport", "transactwithbank", "transfercredits", "takeloan", "repayloan",
                "withdrawportownerprofit", "playerwinsorlosesmoney", "postbounty", "claimbounty", "withdrawbounty",
                "voidmarketcreatelisting", "voidmarketpurchaselisting", "voidmarketcollectpayouts", "pvecontractaccept",
                "pvecontractclaim", "pvecontractcancel", "redeemunionvoucher", "rewardquest", "rushcitadel",
                
                // Admin
                "creategalaxy", "runbigbang", "resetgalaxy", "updategalaxy", "runexturn", "cleargalaxycache",
                "activategalaxy", "updategalaxystatus", "deletefeedback", "runsql", "rzp", "injectkaren", "injecttom", "injectblorp",
                
                // Server/User
                "resetservercache", "eadmc", "logroadmapvote", "postfeedback", "updateserverstatus",
                "resetpassword", "changeloginid", "resetforgottenpassword", "requestpasswordresetemail", "startcheckout", "billingportal", "deleteaccountlogo",
                
                // Galaxy/Sector/Player
                "joingalaxy", "playerlaunchedgalaxy", "playerleftgalaxy", "searchgalaxylog", "createprivategalaxy", "updateprivategalaxypassword", "deletegalaxy",
                "savemapnote", "deletemapnote", "setplayername", "addeventtoplayer", "reregistername", "clearplayerarrivalmessage",
                "startcasinogame", "savecasinogamedata", "playerendscasinogame", "deductturnsfromplayer", "goonadventure", "settippreference",
                "resetplayeringalaxy",
                
                // Corp/Messaging
                "formcorporation", "sendshareholderinvite", "answershareholderinvite", "clearshareholderinvite", "leavecorporation",
                "electnewceo", "dissolvecorporation", "applylogotocorporation", "removelogofromcorporation", "pvecorpobjectiveclaim", "clearplayermessages",
                "decideshipownershipapproval", "cancelshipownershipapproval",
                
                // Ship
                "clearshippassword", "setshipname", "moveship", "continueshipmove", "clearsectorentryreport", "dockship", "disembarkship",
                "landship", "launchship", "clearlandingreport", "firebloommissile", "launchsubspaceprobe", "deploymarkerbeacon", "destroysectoritem",
                "rungravityscanner", "runspectrographicscanner", "removetrackingmine", "activatecloakingdevice", "deactivatecloakingdevice",
                "fireminedisruptors", "launchphotonmissiles", "reregistership", "scanship", "attackship", "attackfighters", "raidship", "attackport",
                "setshippassword", "boardship", "towship", "releasetow", "breaktow", "placeship", "updatesectoritemdata", "savetraderoute", "deletetraderoute",
                "buyshipinventoryitem", "sellshipinventoryitem", "setstealthmode", "navsentinelscan",
                
                // Port/Planet
                "grantcommission", "makebuyfromportoffer", "makeselltoportoffer", "robportcredits", "stealportholds", "upgradeportsecurity",
                "upgradeportdefense", "posttavernwallmessage", "deletetavernwallmessage", "casinocommand", "renameport", "voidmarketleavetip",
                "attackcolonists", "movecolonistsonplanet", "movegoodsonplanet", "upgradecitadel", "setcombatcomputerpct", "setfighterproductionenabled", "setmedicalpopulationcontrol",
                "setioncannonmode", "saveplanetclaim", "deployredmatterdevice", "deactivateredmatterdevice", "setcitadelpassword", "renameplanet",
                "settradeagreementdetails", "entercitadel", "moveplanetandshipsonplanet", "toggletractorbeam",
                
                // Communication/Alien/Quest
                "sendemail", "deleteemail", "setemailopenstatus", "sendchatmessage", "sendhail", "alienshipswarpedaway",
                "assignnewquest", "deletequestbyid", "evaluatequests", "updatequestonaction", "acceptquest", "updatequestdata"
            };

            List<string> missing = new List<string>();

            foreach (string cmd in knownMutations)
            {
                var policy = MutationRegistry.GetPolicy(cmd);
                if (policy == null)
                {
                    missing.Add(cmd);
                }
            }

            Assert.IsEmpty(missing, "The following state-changing commands lack a MutationRegistry policy: " + string.Join(", ", missing));
        }

        [Test]
        public void ControllerMutationBranchesMustHaveRegistryPolicy()
        {
            string controllerPath = FindRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs");
            string controllerSource = File.ReadAllText(controllerPath);
            Regex mutationVerb = new Regex(
                "^(create|run|reset|delete|update|activate|inject|log|post|change|start|join|playerlaunched|playerleft|save|set|add|reregister|clear|form|send|answer|leave|elect|dissolve|apply|remove|move|continue|dock|disembark|land|launch|fire|deploy|destroy|attack|raid|board|tow|release|break|place|transfer|jettison|buy|sell|make|transact|withdraw|rob|steal|upgrade|claim|grant|redeem|reward|accept|evaluate|deduct|goon|toggle|enter|alien)",
                RegexOptions.Compiled | RegexOptions.CultureInvariant);

            string[] candidates = Regex.Matches(controllerSource, "type\\s*==\\s*\"([^\"]+)\"")
                .Cast<Match>()
                .Select(match => match.Groups[1].Value)
                .Where(command => mutationVerb.IsMatch(command))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            string[] missing = candidates
                .Where(command => MutationRegistry.GetPolicy(command) == null)
                .OrderBy(command => command)
                .ToArray();

            Assert.That(missing, Is.Empty,
                "Controller mutation-like branches without a declared policy: " + string.Join(", ", missing));
        }

        private static string FindRepositoryFile(params string[] relativeParts)
        {
            DirectoryInfo current = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (current != null)
            {
                string candidate = relativeParts.Aggregate(current.FullName, Path.Combine);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
                current = current.Parent;
            }

            Assert.Fail("Could not locate ServerController.cs from the test output directory.");
            return null;
        }

        [Test]
        public void EveryPolicyDeclaresRequiredInventoryFields()
        {
            foreach (string command in MutationRegistry.GetAllRegisteredCommands())
            {
                MutationPolicy policy = MutationRegistry.GetPolicy(command);
                Assert.That(policy.HttpMethod, Is.EqualTo("POST"), command);
                Assert.That(policy.OwningService, Is.Not.Null, command);
                Assert.That(policy.GalaxyIdentitySource, Is.Not.Empty, command);
                Assert.That(policy.PlayerIdentitySource, Is.Not.Empty, command);
            }
        }

        [Test]
        public void EconomicPoliciesAreNotOverwrittenByBroadCommandGroups()
        {
            Assert.That(MutationRegistry.GetPolicy("buyinventoryitem").RequestIdRequired, Is.EqualTo(IdRequirement.IdempotentRequestId));
            Assert.That(MutationRegistry.GetPolicy("transfercredits").IsRegisteredEconomicMutation, Is.True);
            Assert.That(MutationRegistry.GetPolicy("makebuyfromportoffer").RequestIdRequired, Is.EqualTo(IdRequirement.IdempotentRequestId));
        }

        [Test]
        public void HostedGalaxyDeletionRequiresAUserSession()
        {
            Assert.That(MutationRegistry.GetPolicy("deletegalaxy").AuthRequired, Is.EqualTo(AuthRequirement.UserSession));
        }

        [Test]
        public void CharacterResetRequiresAnAuthenticatedGalaxyScopedMutationPolicy()
        {
            MutationPolicy policy = MutationRegistry.GetPolicy("resetplayeringalaxy");

            Assert.That(policy, Is.Not.Null);
            Assert.That(policy.AuthRequired, Is.EqualTo(AuthRequirement.UserSession));
            Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.Player), Is.True);
            Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.Ship), Is.True);
            Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.Planet), Is.True);
            Assert.That(policy.EntitiesMutated.HasFlag(MutatedEntities.SectorItem), Is.True);
        }

        [Test]
        public void PlayerMutationLockIsStablePerAccountAndGalaxy()
        {
            object first = MutationRegistry.GetPlayerMutationLock(7, 12);
            object same = MutationRegistry.GetPlayerMutationLock(7, 12);

            Assert.That(same, Is.SameAs(first));
            Assert.That(MutationRegistry.GetPlayerMutationLock(8, 12), Is.Not.SameAs(first));
            Assert.That(MutationRegistry.GetPlayerMutationLock(7, 13), Is.Not.SameAs(first));
        }

        [Test]
        public void CharacterResetProcedureIsTransactionalAndCoversGalaxyScopedOwnershipReferences()
        {
            string schemaPath = FindRepositoryFile("General", "dbcreate.txt");
            string schemaSource = File.ReadAllText(schemaPath);
            int start = schemaSource.IndexOf("CREATE PROCEDURE dbo.ResetPlayerInGalaxy", StringComparison.OrdinalIgnoreCase);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "ResetPlayerInGalaxy must be installed by dbcreate.txt.");
            int end = schemaSource.IndexOf("\nGO\n", start, StringComparison.OrdinalIgnoreCase);
            Assert.That(end, Is.GreaterThan(start));
            string procedure = schemaSource.Substring(start, end - start);

            StringAssert.Contains("BEGIN TRANSACTION", procedure);
            StringAssert.Contains("SET XACT_ABORT ON", procedure);
            StringAssert.Contains("ROLLBACK TRANSACTION", procedure);
            StringAssert.Contains("GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND UserID = @UserID", procedure);
            StringAssert.Contains("PlayerAlienDebt", procedure);
            StringAssert.Contains("VisitedSectorData", procedure);
            StringAssert.Contains("MapNotes", procedure);
            StringAssert.Contains("ShipOwnershipApproval", procedure);
            StringAssert.Contains("ItemRecovery", procedure);
            StringAssert.Contains("PveContractObjective", procedure);
            StringAssert.Contains("VoidMarketListing", procedure);
            StringAssert.DoesNotContain("DELETE FROM dbo.EconomicRequestAuditLog", procedure, "Historical economic audit must remain retained.");
            StringAssert.DoesNotContain("DELETE FROM dbo.SectorumUser", procedure);
            StringAssert.DoesNotContain("DELETE FROM dbo.UserEntitlement", procedure);

            int joinStart = schemaSource.IndexOf("CREATE PROCEDURE [dbo].[JoinGalaxy]", StringComparison.OrdinalIgnoreCase);
            int joinEnd = schemaSource.IndexOf("\nGO\n", joinStart, StringComparison.OrdinalIgnoreCase);
            string joinProcedure = schemaSource.Substring(joinStart, joinEnd - joinStart);
            StringAssert.Contains("OwningCorporationID", joinProcedure);
            StringAssert.Contains("SELECT @PlayerID = PlayerID FROM Player WHERE GalaxyID = @GalaxyID AND UserID = @UserID", joinProcedure);
            Assert.That(Regex.IsMatch(joinProcedure, @"@PlayerID,\s+0,\s+'galacticmarauder'"), Is.True,
                "JoinGalaxy must create the starter hull as a personal ship.");
        }

        [Test]
        public void CharacterResetClearsPlayerCacheAndSerializesAgainstExturnWrites()
        {
            string playerOpsPath = FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "PlayerOps.cs");
            string playerOps = File.ReadAllText(playerOpsPath);
            int resetStart = playerOps.IndexOf("public String ResetCharacterInGalaxy", StringComparison.Ordinal);
            int resetEnd = playerOps.IndexOf("\n        public ", resetStart + 1, StringComparison.Ordinal);
            string resetMethod = playerOps.Substring(resetStart, resetEnd - resetStart);

            StringAssert.Contains("playersByUserID.TryRemove", resetMethod);
            StringAssert.Contains("playerIDUserIDMap.TryRemove", resetMethod);
            StringAssert.Contains("lastPlayerAccess.TryRemove", resetMethod);
            StringAssert.Contains("playersInBattle?.Remove", resetMethod);
            StringAssert.Contains("lock (cache.redMatterLock)", resetMethod);
            StringAssert.Contains("CleanPlayerMessageQueue", resetMethod);

            string controller = File.ReadAllText(FindRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs"));
            StringAssert.Contains("MutationRegistry.GetPlayerMutationLock(ca.long0, user.userID)", controller);
            Assert.That(Regex.IsMatch(controller, @"try\s*\{\s*if \(playerMutationLock != null\)\s*\{\s*if \(!Monitor\.TryEnter\(playerMutationLock,\s*10000\)\)"), Is.True,
                "The account lock must be acquired inside the try/finally that releases it.");
            StringAssert.Contains("if (playerMutationLockEntered)", controller);
            string galaxyOps = File.ReadAllText(FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "GalaxyOps.cs"));
            StringAssert.Contains("new PlayerMutationScope(galaxy.galaxyID, player.userID, player.playerID, timeoutMs: 0, acquireInProcessLock: true, db: db)", galaxyOps);
            StringAssert.Contains("if (!scope.IsAcquired)", galaxyOps);
            StringAssert.Contains("bool creatingNewCharacter = currentGalaxyCharacter == null || overrideUserRestriction", galaxyOps);
            StringAssert.Contains("if (!creatingNewCharacter)", galaxyOps);
            StringAssert.Contains("SELECT PlayerID FROM dbo.Player WITH (UPDLOCK, HOLDLOCK)", galaxyOps);
            StringAssert.Contains("if (currentPlayer.Rows.Count == 0)", galaxyOps);
        }

        [Test]
        public void CorporateRedMatterTimerDoesNotRequireTheDeletedCaptainsPlayerRow()
        {
            string planetOps = File.ReadAllText(FindRepositoryFile("SectorumApp", "Sectorum", "AppCode", "Services", "PlanetOps.cs"));
            int explodeStart = planetOps.IndexOf("public void RedMatterDeviceExplodes", StringComparison.Ordinal);
            int explodeEnd = planetOps.IndexOf("\n        public ", explodeStart + 1, StringComparison.Ordinal);
            string explodeMethod = planetOps.Substring(explodeStart, explodeEnd - explodeStart);

            StringAssert.Contains("orphanedCorporateDevice", explodeMethod);
            StringAssert.Contains("deployingPlayer != null", explodeMethod);
            StringAssert.Contains("deployingPlayer != null ? deployingPlayer.playerID : 0", explodeMethod);
        }

        [Test]
        public void EconomicControllerBranchesPassTheValidatedRequestIdentity()
        {
            string controllerPath = FindRepositoryFile("SectorumApp", "Sectorum", "Controllers", "ServerController.cs");
            string controllerSource = File.ReadAllText(controllerPath);
            List<string> missing = new List<string>();

            foreach (string command in MutationRegistry.GetAllRegisteredCommands())
            {
                MutationPolicy policy = MutationRegistry.GetPolicy(command);
                if (!policy.IsRegisteredEconomicMutation || policy.RequestIdRequired != IdRequirement.IdempotentRequestId)
                {
                    continue;
                }

                string marker = "type == \"" + command + "\"";
                int branchStart = controllerSource.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                int branchEnd = branchStart < 0
                    ? -1
                    : controllerSource.IndexOf("else if (type ==", branchStart + marker.Length, StringComparison.OrdinalIgnoreCase);
                string branch = branchStart < 0
                    ? ""
                    : controllerSource.Substring(branchStart, (branchEnd < 0 ? controllerSource.Length : branchEnd) - branchStart);
                if (!branch.Contains("args.Identity"))
                {
                    missing.Add(command);
                }
            }

            Assert.That(missing, Is.Empty,
                "Economic controller branches that drop the validated request identity: " + string.Join(", ", missing));
        }
    }
}
