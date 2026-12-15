using System;
using System.Collections.Generic;
using System.Collections.Concurrent;

namespace Sectorum.Services
{
    public enum AuthRequirement
    {
        None,
        UserSession,
        AdminSession,
        SchedulerCredential
    }

    public enum IdRequirement
    {
        None,
        IdempotentRequestId
    }

    [Flags]
    public enum MutatedEntities
    {
        None = 0,
        Player = 1 << 0,
        Ship = 1 << 1,
        Port = 1 << 2,
        Planet = 1 << 3,
        Inventory = 1 << 4,
        Ledger = 1 << 5,
        Bounty = 1 << 6,
        MarketListing = 1 << 7,
        Contract = 1 << 8,
        Casino = 1 << 9,
        Corporation = 1 << 10,
        Recovery = 1 << 11,
        SectorItem = 1 << 12,
        GalaxyDirector = 1 << 13,
        Research = 1 << 14,
        OuterRim = 1 << 15
    }

    public class MutationPolicy
    {
        public string CommandName { get; set; }
        public AuthRequirement AuthRequired { get; set; }
        public IdRequirement RequestIdRequired { get; set; }
        public MutatedEntities EntitiesMutated { get; set; }
        public Type OwningService { get; set; }
        public bool PostCommitMessagingAllowed { get; set; }
        public bool IsRegisteredEconomicMutation { get; set; }
        public string HttpMethod { get; private set; }
        public string GalaxyIdentitySource { get; private set; }
        public string PlayerIdentitySource { get; private set; }

        public MutationPolicy(
            string commandName,
            AuthRequirement authRequired,
            IdRequirement requestIdRequired,
            MutatedEntities entitiesMutated,
            Type owningService,
            bool postCommitMessagingAllowed,
            bool isRegisteredEconomicMutation = false)
        {
            CommandName = commandName.ToLowerInvariant();
            AuthRequired = authRequired;
            RequestIdRequired = requestIdRequired;
            EntitiesMutated = entitiesMutated;
            OwningService = owningService;
            PostCommitMessagingAllowed = postCommitMessagingAllowed;
            IsRegisteredEconomicMutation = isRegisteredEconomicMutation;
            HttpMethod = "POST";
            GalaxyIdentitySource = entitiesMutated == MutatedEntities.None
                ? "Not applicable"
                : "Command argument 0, validated against authoritative state";
            PlayerIdentitySource = authRequired == AuthRequirement.UserSession
                ? "Authenticated session, resolved within the declared galaxy"
                : "Not applicable";
        }
    }

    public static class MutationRegistry
    {
        private static readonly Dictionary<string, MutationPolicy> _policies = new Dictionary<string, MutationPolicy>();
        private static readonly ConcurrentDictionary<string, object> _playerMutationLocks = new ConcurrentDictionary<string, object>();

        static MutationRegistry()
        {
            // Batch A: Direct duplication and inventory paths
            Register(new MutationPolicy("transferinventorybetweenships", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Player, typeof(Sectorum.Services.ShipOps), true, true));
            Register(new MutationPolicy("transferinventorybetweenshipandplanet", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Planet | MutatedEntities.Player, typeof(Sectorum.Services.PlanetOps), true, true));
            Register(new MutationPolicy("jettisoncargo", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.SectorItem, typeof(Sectorum.Services.ShipOps), false, true));
            Register(new MutationPolicy("alientradegoodpurchased", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Player, typeof(Sectorum.Services.AlienOps), true, true));
            Register(new MutationPolicy("buyinventoryitem", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("sellinventoryitem", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("deployfighters", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.SectorItem, typeof(Sectorum.Services.ShipOps), false, true));
            Register(new MutationPolicy("deploymines", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.SectorItem, typeof(Sectorum.Services.ShipOps), false, true));
            Register(new MutationPolicy("recoverfighters", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.SectorItem, typeof(Sectorum.Services.ShipOps), false, true));
            Register(new MutationPolicy("recovermines", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.SectorItem, typeof(Sectorum.Services.ShipOps), false, true));
            Register(new MutationPolicy("buyshipinventoryitem", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Ship, typeof(Sectorum.Services.ShipOps), true, true));
            Register(new MutationPolicy("sellshipinventoryitem", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Ship, typeof(Sectorum.Services.ShipOps), true, true));
            Register(new MutationPolicy("makebuyfromportoffer", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Ship | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("makeselltoportoffer", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Inventory | MutatedEntities.Ship | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("movecolonistsonplanet", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.Planet, typeof(Sectorum.Services.PlanetOps), true, true));
            Register(new MutationPolicy("movegoodsonplanet", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.Planet, typeof(Sectorum.Services.PlanetOps), true, true));

            // Batch B: Purchases, recoveries, and ship trades
            Register(new MutationPolicy("buyrepoitem", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Inventory | MutatedEntities.Recovery, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("purchaseitemrecovery", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Inventory | MutatedEntities.Recovery, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("sellartifact", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("buyship", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ship | MutatedEntities.Inventory | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("sellship", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ship | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("repairship", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ship, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("upgradeport", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("buyport", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("sellport", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("buildport", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("boardship", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Inventory, typeof(Sectorum.Services.ShipOps), true, true));
            Register(new MutationPolicy("towship", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship, typeof(Sectorum.Services.ShipOps), true, true));
            Register(new MutationPolicy("releasetow", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship, typeof(Sectorum.Services.ShipOps), true, true));
            Register(new MutationPolicy("breaktow", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship, typeof(Sectorum.Services.ShipOps), true, true));

            // Batch C: Banking, loans, and payouts
            Register(new MutationPolicy("transactwithbank", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("transfercredits", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ledger, typeof(Sectorum.Services.PlanetOps), true, true));
            Register(new MutationPolicy("takeloan", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("repayloan", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("withdrawportownerprofit", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Port | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("playerwinsorlosesmoney", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), false, true));

            // Batch D: Bounties, markets, and contracts
            Register(new MutationPolicy("postbounty", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Bounty | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("claimbounty", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Bounty | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("withdrawbounty", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Bounty | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("voidmarketcreatelisting", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.MarketListing | MutatedEntities.Inventory | MutatedEntities.Ship, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("voidmarketpurchaselisting", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.MarketListing | MutatedEntities.Inventory | MutatedEntities.Ship | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("voidmarketcollectpayouts", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.MarketListing | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("voidmarketleavetip", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ship | MutatedEntities.MarketListing, typeof(Sectorum.Services.VoidMarketOps), false, true));
            Register(new MutationPolicy("pvecontractaccept", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Contract, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("pvecontractclaim", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Contract | MutatedEntities.Ledger, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("pvecontractcancel", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Contract, typeof(Sectorum.Services.PortOps), true, true));
            Register(new MutationPolicy("redeemunionvoucher", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ledger, typeof(Sectorum.Services.PlayerOps), true, true));
            Register(new MutationPolicy("rewardquest", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Ledger | MutatedEntities.Inventory | MutatedEntities.Ship, typeof(Sectorum.Services.QuestManager), true, true));

            // Other Planet Mutations
            Register(new MutationPolicy("rushcitadel", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Planet | MutatedEntities.Ledger, typeof(Sectorum.Services.PlanetOps), true, true));
            Register(new MutationPolicy("moveplanetandshipsonplanet", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Player | MutatedEntities.Planet | MutatedEntities.Ship, typeof(Sectorum.Services.PlanetOps), true, true));
            Register(new MutationPolicy("settradeagreementdetails", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Planet | MutatedEntities.Port, typeof(Sectorum.Services.PlanetOps), true, true));

            // Admin
            foreach (var cmd in new[] { "creategalaxy", "runbigbang", "resetgalaxy", "updategalaxy", "runexturn", "cleargalaxycache", "activategalaxy", "updategalaxystatus", "deletefeedback", "runsql", "rzp", "injectkaren", "injecttom", "injectblorp" })
                Register(new MutationPolicy(cmd, AuthRequirement.AdminSession, IdRequirement.None, MutatedEntities.None, typeof(Sectorum.Services.ServerOps), false, false));

            // Hosted galaxy owners may delete their own galaxy. The controller
            // performs the authoritative owner/private-hosted check.
            Register(new MutationPolicy("deletegalaxy", AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.None, typeof(Sectorum.Services.GalaxyOps), false, false));

            foreach (var cmd in new[] { "runexturns", "runexturnswarning", "runturntick" })
                Register(new MutationPolicy(cmd, AuthRequirement.SchedulerCredential, IdRequirement.None, MutatedEntities.None, typeof(Sectorum.Services.GalaxyOps), false, false));
            Register(new MutationPolicy("rungalaxydirector", AuthRequirement.SchedulerCredential, IdRequirement.None, MutatedEntities.GalaxyDirector, typeof(Sectorum.Services.GalaxyDirectorService), true, false));
            Register(new MutationPolicy("getdirectorevents", AuthRequirement.SchedulerCredential, IdRequirement.None, MutatedEntities.None, typeof(Sectorum.Services.GalaxyDirectorService), false, false));
            Register(new MutationPolicy("canceldirectorevent", AuthRequirement.AdminSession, IdRequirement.None, MutatedEntities.GalaxyDirector, typeof(Sectorum.Services.GalaxyDirectorService), true, false));

            // Server/User
            foreach (var cmd in new[] { "resetservercache", "eadmc", "logroadmapvote", "postfeedback", "updateserverstatus", "resetpassword", "changeloginid", "startcheckout", "billingportal", "deleteaccountlogo" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.None, typeof(Sectorum.Services.ServerOps), false, false));
            Register(new MutationPolicy("nameastar", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Ledger, typeof(Sectorum.Services.StarNamingService), true, true));
            Register(new MutationPolicy("resetforgottenpassword", AuthRequirement.None, IdRequirement.None, MutatedEntities.Recovery, typeof(Sectorum.Services.SecurityManager), false, false));
            Register(new MutationPolicy("requestpasswordresetemail", AuthRequirement.None, IdRequirement.None, MutatedEntities.Recovery, typeof(Sectorum.Services.SecurityManager), false, false));

            // Galaxy/Sector/Player
            foreach (var cmd in new[] { "joingalaxy", "playerlaunchedgalaxy", "playerleftgalaxy", "searchgalaxylog", "createprivategalaxy", "updateprivategalaxypassword", "savemapnote", "deletemapnote", "setplayername", "addeventtoplayer", "reregistername", "clearplayerarrivalmessage", "startcasinogame", "savecasinogamedata", "playerendscasinogame", "deductturnsfromplayer", "goonadventure", "settippreference" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player, typeof(Sectorum.Services.PlayerOps), false, false));
            Register(new MutationPolicy("resetplayeringalaxy", AuthRequirement.UserSession, IdRequirement.None,
                MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Planet | MutatedEntities.Port
                | MutatedEntities.Inventory | MutatedEntities.Ledger | MutatedEntities.Bounty
                | MutatedEntities.MarketListing | MutatedEntities.Contract | MutatedEntities.Corporation
                | MutatedEntities.Recovery | MutatedEntities.SectorItem,
                typeof(Sectorum.Services.PlayerOps), false, false));

            // Corp/Messaging
            Register(new MutationPolicy("decideshipownershipapproval", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Corporation | MutatedEntities.Ship, typeof(Sectorum.Services.ShipOwnershipApprovalService), true, true));
            Register(new MutationPolicy("cancelshipownershipapproval", AuthRequirement.UserSession, IdRequirement.IdempotentRequestId, MutatedEntities.Corporation | MutatedEntities.Ship, typeof(Sectorum.Services.ShipOwnershipApprovalService), true, true));
            foreach (var cmd in new[] { "formcorporation", "sendshareholderinvite", "answershareholderinvite", "clearshareholderinvite", "leavecorporation", "electnewceo", "dissolvecorporation", "applylogotocorporation", "removelogofromcorporation", "pvecorpobjectiveclaim", "clearplayermessages" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Corporation, typeof(Sectorum.Services.CorporationOps), false, false));

            // Ship
            foreach (var cmd in new[] { "clearshippassword", "setshipname", "moveship", "continueshipmove", "clearsectorentryreport", "dockship", "disembarkship", "landship", "launchship", "clearlandingreport", "firebloommissile", "launchsubspaceprobe", "deploymarkerbeacon", "destroysectoritem", "rungravityscanner", "runspectrographicscanner", "removetrackingmine", "activatecloakingdevice", "deactivatecloakingdevice", "fireminedisruptors", "launchphotonmissiles", "reregistership", "scanship", "attackfighters", "setshippassword", "boardship", "towship", "releasetow", "breaktow", "placeship", "updatesectoritemdata", "savetraderoute", "deletetraderoute", "savecolonyroute", "deletecolonyroute", "setstealthmode", "navsentinelscan" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Ship, typeof(Sectorum.Services.ShipOps), false, false));

            Register(new MutationPolicy("attackship", AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship, typeof(Sectorum.Services.ShipCombatService), false, false));
            Register(new MutationPolicy("raidship", AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Inventory, typeof(Sectorum.Services.ShipCombatService), false, false));
            Register(new MutationPolicy("attackport", AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Port, typeof(Sectorum.Services.ShipCombatService), false, false));

            foreach (var cmd in new[] { "deploymines", "deployfighters", "recovermines", "recoverfighters" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.SectorItem, typeof(Sectorum.Services.ShipOps), false, false));
            Register(new MutationPolicy("traversegateway", AuthRequirement.UserSession, IdRequirement.None,
                MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.OuterRim | MutatedEntities.Research, typeof(Sectorum.Services.OuterRimService), false, false));
            Register(new MutationPolicy("moveouterrimship", AuthRequirement.UserSession, IdRequirement.None,
                MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.OuterRim, typeof(Sectorum.Services.OuterRimService), false, false));
            Register(new MutationPolicy("surveyouterrimsector", AuthRequirement.UserSession, IdRequirement.None,
                MutatedEntities.Player | MutatedEntities.OuterRim | MutatedEntities.Research, typeof(Sectorum.Services.OuterRimService), false, false));
            Register(new MutationPolicy("startresearchproject", AuthRequirement.UserSession, IdRequirement.None,
                MutatedEntities.Player | MutatedEntities.Research, typeof(Sectorum.Services.ResearchService), false, false));
            Register(new MutationPolicy("jettisoncargo", AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Inventory, typeof(Sectorum.Services.ShipOps), false, false));
            foreach (var cmd in new[] { "buyshipinventoryitem", "sellshipinventoryitem" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Inventory, typeof(Sectorum.Services.ShipInventoryService), false, false));

            // Port/Planet
            foreach (var cmd in new[] { "grantcommission", "makebuyfromportoffer", "makeselltoportoffer", "robportcredits", "stealportholds", "upgradeportsecurity", "upgradeportdefense", "posttavernwallmessage", "deletetavernwallmessage", "casinocommand", "renameport", "voidmarketleavetip", "attackcolonists", "movecolonistsonplanet", "movegoodsonplanet", "upgradecitadel", "setcombatcomputerpct", "setfighterproductionenabled", "setmedicalpopulationcontrol", "setioncannonmode", "saveplanetclaim", "deployredmatterdevice", "deactivateredmatterdevice", "setcitadelpassword", "renameplanet", "settradeagreementdetails", "entercitadel", "moveplanetandshipsonplanet", "toggletractorbeam" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Planet | MutatedEntities.Port, typeof(Sectorum.Services.PlanetOps), false, false));
            Register(new MutationPolicy("transferinventorybetweenshipandplanet", AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.Player | MutatedEntities.Ship | MutatedEntities.Planet | MutatedEntities.Inventory, typeof(Sectorum.Services.PlanetOps), false, false));

            // Comm/Alien/Quest
            foreach (var cmd in new[] { "sendemail", "deleteemail", "setemailopenstatus", "sendchatmessage", "sendhail", "alienshipswarpedaway", "assignnewquest", "deletequestbyid", "evaluatequests", "updatequestonaction", "acceptquest", "updatequestdata" })
                Register(new MutationPolicy(cmd, AuthRequirement.UserSession, IdRequirement.None, MutatedEntities.None, typeof(Sectorum.Services.QuestManager), false, false));
        }

        public static void Register(MutationPolicy policy)
        {
            MutationPolicy existing;
            if (_policies.TryGetValue(policy.CommandName, out existing)
                && existing.IsRegisteredEconomicMutation
                && !policy.IsRegisteredEconomicMutation)
            {
                return;
            }

            _policies[policy.CommandName] = policy;
        }

        public static MutationPolicy GetPolicy(string commandName)
        {
            if (String.IsNullOrWhiteSpace(commandName))
            {
                return null;
            }

            string lowerCmd = commandName.ToLowerInvariant();
            if (_policies.TryGetValue(lowerCmd, out MutationPolicy policy))
            {
                return policy;
            }
            return null;
        }

        public static IEnumerable<string> GetAllRegisteredCommands()
        {
            return _policies.Keys;
        }

        /// <summary>
        /// Determines whether a command is declared as mutating and should enter the
        /// command mutation scope. Pure read commands return false and remain lock-free.
        /// </summary>
        public static bool IsMutatingCommand(string commandName)
        {
            MutationPolicy policy = GetPolicy(commandName);
            return policy != null && policy.EntitiesMutated != MutatedEntities.None;
        }

        /// <summary>
        /// Serializes one account's galaxy commands with its exturn settlement and
        /// character reset so cached character state cannot be saved after deletion.
        /// </summary>
        public static object GetPlayerMutationLock(long galaxyID, long userID)
        {
            return _playerMutationLocks.GetOrAdd(galaxyID + ":" + userID, _ => new object());
        }
    }
}
