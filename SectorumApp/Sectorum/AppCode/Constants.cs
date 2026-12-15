using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.IO;
using Newtonsoft.Json;

namespace Sectorum
{
    public class Constants
    {
        public static String TW_SEPARATOR = "___TW___";

        public static int SECTOR_TYPE_NORMAL = 1;
        public static int SECTOR_TYPE_BLANK = 2; // blank sectors are empty pockets of space; players can never move there
        public static int SECTOR_TYPE_RESTRICTED = 99; // "off board" sectors that players never know about (used to hold dead objects and inactive things that need sectors to function)

        public static int MARKET_TYPE_NONE = 0;
        public static int MARKET_TYPE_BUY_FROM_PLAYER = 1;
        public static int MARKET_TYPE_SELL_TO_PLAYER = 2;

        public static int PORT_TYPE_STANDARD = 1;
        public static int PORT_TYPE_CLASS_0 = 2; // CLASS 0
        public static int PORT_TYPE_STARDOCK = 3;
        public static int PORT_TYPE_REPO_DEPOT = 4;
        public static int PORT_TYPE_ARTIFACT_EXCHANGE = 5;
        public static int PORT_TYPE_VOID_MARKET = 6;

        public static List<string> ARTIFACT_EXCHANGE_NAMES = new List<string> { "THE RELIQUARY", "ARCHON'S VAULT" };

        public static Dictionary<string, int> ARTIFACT_SELL_PRICES = new Dictionary<string, int>
        {
            // Common
            {"artifactFortunesBeacon", 37500},
            {"artifactMerchantsAmulet", 50000},
            {"artifactMimicCrystal", 50000},
            {"artifactVoltaicStone", 62500},
            // Uncommon
            {"artifactNebularPrism", 100000},
            {"artifactCelestialEyestone", 125000},
            {"artifactCosmicResonator", 137500},
            {"artifactNebulaCloak", 150000},
            // Rare
            {"artifactSolarMatrix", 225000},
            {"artifactStellarForge", 250000},
            {"artifactMindMelder", 275000},
            // Legendary
            {"artifactCelestialCompass", 400000},
            {"artifactGravitySphere", 450000},
            {"artifactQuantumKey", 500000},
        };

        public static int MESSAGE_TYPE_SERVER = 1;
        public static int MESSAGE_TYPE_GALAXY = 2;
        public static int MESSAGE_TYPE_SECTOR = 3;
        public static int MESSAGE_TYPE_PLAYER = 4;
        public static int MESSAGE_TYPE_PORT = 5;
        public static int MESSAGE_TYPE_PLANET = 6;
        public static int MESSAGE_TYPE_EMAIL = 7;
        public static int MESSAGE_TYPE_CHAT = 8;

        public static int SECTOR_ENTRY_STATUS_IN_SECTOR = 1;
        public static int SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE = 20;
        public static int SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE = 30;
        public static int SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL = 40;

        public static int WARP_TYPE_STANDARD = 0;
        public static int WARP_TYPE_WORMHOLE = 1;

        public static int BOUNTY_SOURCE_POLICE = 1;
        public static int BOUNTY_SOURCE_UNDERGROUND = 2;

        public static int BOUNTY_TYPE_KILL = 1;
        public static int BOUNTY_TYPE_POD_OR_KILL = 2;
        public static int BOUNTY_TYPE_ROB_CREDITS = 3; // will need to add more details to the bounty table for this (portid, amount, etc...)
        public static int BOUNTY_TYPE_STEAL_INVENTORY = 4; // will need to add more details to the bounty table for this (portid, amount, etc...)
        public static int BOUNTY_TYPE_DESTROY_PORT = 5;
        public static int BOUNTY_TYPE_DESTROY_PLANET = 6;
        public static int BOUNTY_TYPE_CLAIM_PLANET = 7;

        public static int TAVERN_SOURCE_NORMAL = 1;
        public static int TAVERN_SOURCE_UNDERGROUND = 2;

        public static int ELIMINATION_MODE_STANDARD = 1;
        public static int ELIMINATION_MODE_EASY = 2;
        public static int ELIMINATION_MODE_HARDCORE = 3;

        // The Void Market Settings
        public static int VOID_MARKET_ALIGNMENT_THRESHOLD = -100;
        public static int VOID_MARKET_MIN_RING = 2;
        public static int VOID_MARKET_MIN_PER_GALAXY = 1;
        public static int VOID_MARKET_MAX_PER_GALAXY = 2;
        public static int VOID_MARKET_MIN_PRICE = 500;
        public static int VOID_MARKET_MAX_PRICE = 250000;
        public static double VOID_MARKET_FEE_RATE = 0.15;
        public static int VOID_MARKET_LISTING_COOLDOWN_MINUTES = 5;
        public static int VOID_MARKET_TIP_MAX_LENGTH = 160;
        public static int VOID_MARKET_TIP_BOARD_LIMIT = 25;
        public static int VOID_MARKET_TIP_COOLDOWN_MINUTES = 10;
        public static int VOID_MARKET_TIP_FEE = 1000;
        public static int VOID_MARKET_BARTENDER_TIP_COST = 5000;
        public static double VOID_MARKET_ROB_FINE_PERCENT = 0.05;
        public static int VOID_MARKET_ROB_FINE_MAX = 25000;
        public static int VOID_MARKET_ROB_EJECT_RANGE = 5;

        public static Dictionary<int, String> PORT_CLASSIFICATION_MAP = new Dictionary<int, String> {
            { 1, "SBB" },
            { 2, "BSB" },
            { 3, "BBS" },
            { 4, "SSB" },
            { 5, "SBS" },
            { 6, "BSS" },
            { 7, "SSS" },
            { 8, "BBB" }
          };

        public static Dictionary<int, double> PORT_CLASSIFICATION_PERCENTAGES = new Dictionary<int, double> {
            { 1, .2 },
            { 2, .2 },
            { 3, .2 },
            { 4, .1 },
            { 5, .1 },
            { 6, .1 },
            { 7, .05 },
            { 8, .05 }
        };

        public static List<int> ALL_DIRECTIONS = new List<int>() { 1, 2, 3, 4, 5, 6, 7, 8 };
        public static List<int> ORTHOGONAL_DIRECTIONS = new List<int>() { 1, 2, 3, 4 };
        public static int DIRECTION_NONE = 0;
        public static int DIRECTION_LEFT = 1;
        public static int DIRECTION_UP = 2;
        public static int DIRECTION_RIGHT = 3;
        public static int DIRECTION_DOWN = 4;
        public static int DIRECTION_UP_LEFT = 5;
        public static int DIRECTION_UP_RIGHT = 6;
        public static int DIRECTION_DOWN_RIGHT = 7;
        public static int DIRECTION_DOWN_LEFT = 8;

        public static int QUEST_TYPE_TUTORIAL = 1;
        public static int QUEST_TYPE_DAILY = 2;
        public static int QUEST_TYPE_WEEKLY = 3;
        public static int QUEST_TYPE_CUSTOM = 4;

        public static String ADVENTURE_TYPES = "abandonedship,abandonedport,alienartifact,blackhole,derelictresearchstation,blackcloud,stasispod,derelictship,derelictspacestation,nebula";

        public static Dictionary<String, String> ADVENTURE_TYPE_NAMES = new Dictionary<String, String> {
            { "abandonedship", "Abandoned Ship" },
            { "abandonedport", "Abandoned Port" },
            { "alienartifact", "Alien Artifact" },
            { "blackhole", "Black Hole" },
            { "derelictresearchstation", "Derelict Research Station" },
            { "blackcloud", "Black Cloud" },
            { "stasispod", "Stasis Pod" },
            { "derelictship", "Derelict Ship" },
            { "derelictspacestation", "Derelict Space Station" },
            { "nebula", "Nebula" },
        };

        private static Dictionary<string, List<(string Name, string Description, string Race)>> _crewMembers = null;
        private static readonly object _crewMembersLock = new object();

        /// <summary>
        /// Gets crew members dictionary, loading from JSON file on first access.
        /// </summary>
        public static Dictionary<string, List<(string Name, string Description, string Race)>> CREWMEMBERS
        {
            get
            {
                if (_crewMembers == null)
                {
                    lock (_crewMembersLock)
                    {
                        if (_crewMembers == null)
                        {
                            _crewMembers = LoadCrewMembers();
                        }
                    }
                }
                return _crewMembers;
            }
        }

        /// <summary>
        /// Loads crew members from JSON file in the data directory.
        /// </summary>
        private static Dictionary<string, List<(string Name, string Description, string Race)>> LoadCrewMembers()
        {
            try
            {
                string dataDir = SectorumApp.Instance.dataDirectory;
                string jsonPath = Path.Combine(dataDir, "crewmembers.json");

                if (!File.Exists(jsonPath))
                {
                    // If file doesn't exist, return empty dictionary and log error
                    SectorumApp.Instance.logToDisk($"ERROR: crewmembers.json not found at {jsonPath}");
                    return new Dictionary<string, List<(string, string, string)>>();
                }

                string jsonContent = File.ReadAllText(jsonPath);
                var jsonData = JsonConvert.DeserializeObject<Dictionary<string, List<CrewMemberJson>>>(jsonContent);

                // Convert JSON structure to tuple list
                var result = new Dictionary<string, List<(string Name, string Description, string Race)>>();
                foreach (var kvp in jsonData)
                {
                    var crewList = new List<(string, string, string)>();
                    foreach (var member in kvp.Value)
                    {
                        crewList.Add((member.Name, member.Description, member.Race));
                    }
                    result[kvp.Key] = crewList;
                }

                return result;
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"ERROR loading crewmembers.json: {ex.Message}");
                return new Dictionary<string, List<(string, string, string)>>();
            }
        }

        /// <summary>
        /// Helper class for JSON deserialization of crew members.
        /// </summary>
        private class CrewMemberJson
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public string Race { get; set; }
        }

        /// <summary>
        /// Gets crew members for a given role name, handling case conversion.
        /// Maps "CrewScienceOfficer" -> "crewScienceOfficer"
        /// </summary>
        public static List<(string Name, string Description, string Race)> GetCrewMembersByRole(string roleName)
        {
            // Convert "CrewScienceOfficer" to "crewScienceOfficer"
            string key = roleName.Substring(0, 1).ToLower() + roleName.Substring(1);
            
            if (CREWMEMBERS.ContainsKey(key))
            {
                return CREWMEMBERS[key];
            }
            
            return new List<(string, string, string)>();
        }

        public static List<string> ALIEN_PIRATE_NAMES = new List<string>
        {
            "Zarg Blasterbeard", "Grex Jollyrover", "Neb Blackanchor", "Vort Xebarnacle", "Slyth Cutlassarax", "Tara Rumstorm", "Xen Scourgeblade", "Krakx Silverhook",
            "Zylo Barrelsash", "Garr Vortexswain", "Thrax Cannonblast", "Vexar Plankwalker", "Quarx Goldloot", "Narix Swashbuckler", "Skar Crowsnest", "Borax Seafang",
            "Flexar Stormkeel", "Blazar Deckstorm", "Orion Skulljewel", "Zerak Moonplunder", "Raxar Starraider", "Jynx Darksplicer", "Vorx Shadowfang", "Skalax Sunsmasher",
            "Grazzak Voidstalker", "Lorx Warpweaver", "Tyrax Flameheart", "Kraxx Thunderblade", "Pirax Starblade", "Braxx Spacehook", "Narlox Skyrover", "Zorax Nightplunder",
            "Draxar Cometstriker", "Vorak Galaxysplitter", "Straxx Solarstalker", "Kyrak Stormbreaker", "Lyxar Voidsmasher", "Pyrox Starshard", "Raxor Moonravager", "Borlox Spacewrecker",
            "Zarax Sunraider", "Qorax Quasarswain", "Nyxar Blackvoid", "Lorak Darkskull", "Syrax Voidslayer", "Korax Plasmafang", "Tyrok Nightmarauder", "Rorax Starshadow",
            "Xorak Darkstorm", "Zalax Skybreaker", "Gorax Starwrecker", "Vyrax Voidrunner", "Drakor Spaceplunder", "Strakar Nebulashadow", "Braxor Cometfang", "Traxx Astroblade",
            "Qyrax Quantumplunder", "Jaxar Starvortex", "Kraxar Voidravager", "Vorxar Galaxysmasher", "Zyrax Nightblade", "Troxar Stormwraith", "Pyrak Sunstriker", "Raxar Spaceraider",
            "Vorlox Voidmarauder", "Zorak Starplunder", "Lyrox Spacebreaker", "Kraxor Moonshadow", "Tyrak Voidstalker", "Narxar Quasarraider", "Pyroxx Darkmarauder", "Rorax Starplunderer",
            "Vyxar Cometblade", "Xyrax Solarstalker", "Zarox Spacewraith", "Lorax Stardestroyer", "Syrox Voidbreaker", "Korox Nightreaver", "Troxar Blackvoid", "Ryxar Cometraider",
            "Xorox Starreaver", "Zorox Voidsmasher", "Gyrax Starfury", "Vorxar Nebularaider", "Draxor Spacefury", "Syrak Voidstriker", "Kyrax Nightbreaker", "Tyrax Starstorm",
            "Pyrox Voidfury", "Rorak Moonshadow", "Vorox Sunstriker", "Zyrak Spacereaver", "Lyrax Starfury", "Syrox Darkraider", "Korax Spaceplunderer", "Troxor Cometfury",
            "Ryxar Starstorm", "Xyrax Voidbreaker", "Zarax Spaceplunderer", "Lorox Darkfury", "Syrox Starshard", "Kroxar Nightshadow", "Tyrox Voidraider", "Pyror Starshard"
        };


        public static List<string> ALIEN_PIRATE_SHIP_NAMES = new List<string>
        {
            "The Star Saber", "The Void Voyager", "The Cosmic Corsair", "The Galaxy Ghoul", "The Nebula Nomad", "The Quantum Quester", "The Meteor Marauder", "The Solar Scavenger",
            "The Comet Cruiser", "The Space Siren", "The Orbital Outlaw", "The Interstellar Invader", "The Planet Plunderer", "The Warp Wanderer", "The Celestial Cutthroat", "The Asteroid Avenger",
            "The Black Hole Buccaneer", "The Galactic Grappler", "The Eclipse Enforcer", "The Starlight Stormer", "The Vortex Vanquisher", "The Nebular Navigator", "The Cosmic Cutlass", "The Stellar Shadow",
            "The Galactic Galleon", "The Void Vindicator", "The Starborne Scourge", "The Nova Nomad", "The Cosmic Conqueror", "The Void Vengeance", "The Quantum Quasar", "The Interstellar Raider",
            "The Solar Stalker", "The Astro Avenger", "The Space Specter", "The Orbit Obliterator", "The Meteor Menace", "The Galaxy Ghost", "The Celestial Corsair", "The Supernova Scoundrel",
            "The Dark Matter Destroyer", "The Cosmos Cruiser", "The Star Strider", "The Planetary Pirate", "The Warp Warrior", "The Interstellar Impostor", "The Quantum Raider", "The Solar Saboteur",
            "The Comet Chaser", "The Nebula Navigator", "The Dimensional Drifter", "The Celestial Chariot", "The Void Vulture", "The Star Scavenger", "The Cosmic Crusader", "The Nebular Knight",
            "The Space Serpent", "The Quantum Corsair", "The Galaxy Gazer", "The Stellar Stalker", "The Nebula Nemesis", "The Star Sentinel", "The Cosmic Chameleon", "The Void Wanderer",
            "The Solar Slayer", "The Astro Anomaly", "The Meteor Marauder", "The Galaxy Gladiator", "The Celestial Conqueror", "The Supernova Smuggler", "The Dark Matter Deceiver", "The Cosmos Commander",
            "The Star Slicer", "The Planetary Plunderer", "The Warp Wrecker", "The Interstellar Intruder", "The Quantum Queen", "The Solar Sovereign", "The Comet Conqueror", "The Nebula Nomarch",
            "The Dimensional Dominator", "The Celestial Cruiser", "The Void Vanquisher", "The Star Sovereign", "The Cosmic King", "The Nebular Navigator", "The Space Sovereign", "The Quantum King",
            "The Galaxy Guardian", "The Stellar Sovereign", "The Nebula Knight", "The Star Sentinel", "The Cosmic Champion", "The Void Vanguard", "The Solar Sentinel", "The Astro Admiral"
        };

        public static List<string> POLICE_NAMES = new List<string>
        {
            "Fleet Admiral Lawbringer", "Vice Admiral Peacekeeper", "Rear Admiral Shieldstar", "Commodore Voidguard", "Wing Commander Starpatrol",
            "Group Captain Enforcer", "Squadron Leader Skywarden", "Flight Lieutenant Cybermarshal", "Senior Pilot Justiceblade", "Chief Marshal Ironward",
            "Space Commander Starshield", "Star Commodore Galacticlaw", "Galactic Captain Spacewarden", "Space Lieutenant Nebulawatch", "Wing Sergeant Sunmarshal",
            "Flight Officer Plasmaofficer", "Star Ensign Starjustice", "Lieutenant Commander Voidenforcer", "Squadron Officer Lawstar", "Chief Ensign Astroguard",
            "Star Major Cosmosshield", "Fleet Lieutenant Laserlawman", "Space Chief Stardefender", "Wing Leader Nebulapatroller", "Star Lieutenant Spacearbiter",
            "Flight Chief Voidsheriff", "Squadron Leader Stellarofficer", "Galactic Lieutenant Galaxymarshal", "Wing Commander Ironsentinel", "Space Marshal Cosmosmarshal",
            "Flight Captain Voidpatrol", "Star Sergeant Lawguardian", "Space Commodore Starcommander", "Squadron Major Spaceprotector", "Chief Wing Commander Plasmawarden",
            "Flight Marshal Lawbringer", "Space Lieutenant Spaceenforcer", "Fleet Officer Voidmarshal", "Wing Major Starshield", "Space Sergeant Starlawman",
            "Fleet Ensign Spaceconstable", "Star Captain Lawkeeper", "Flight Commodore Sunwarden", "Space Sergeant Stellarlaw", "Squadron Captain Galacticense",
            "Chief Flight Officer Starpeacekeeper", "Galactic Ensign Spaceguard", "Wing Commodore Ironwarden", "Space Captain Starpolice", "Fleet Sergeant Starmarshal"
        };


        public static List<string> POLICE_SHIP_NAMES = new List<string>
        {
            "The Law Liberator", "The Order Odyssey", "The Justice Juggernaut", "The Patrol Pulsar", "The Shield Starliner", "The Guardian Galaxy", "The Peacekeeper Pioneer", "The Enforcer Eclipse", "The Sentry Starcraft", "The Authority Asteroid",
            "The Vigilance Voyager", "The Constable Comet", "The Protector Prism", "The Marshal Meteor", "The Control Cruiser", "The Law Legionnaire", "The Peace Paladin", "The Order Oracle", "The Custodian Cruiser", "The Sentinel Sovereign",
            "The Duty Drifter", "The Galactic Guardian", "The Honor Harbinger", "The Integrity Interceptor", "The Justice Journeyman", "The Keeper Kronos", "The Lawful Leviathan", "The Enforcer Emissary", "The Patrol Paragon", "The Security Sentinel",
            "The Sovereign Shield", "The Valor Vanguard", "The Warden Warship", "The Order Overseer", "The Peace Paragon", "The Righteous Raider", "The Starbound Sentinel", "The Galactic Gavel", "The Authority Archer", "The Justice Jetliner",
            "The Law Lineage", "The Peace Propeller", "The Sentinel Strider", "The Custodian Comet", "The Guardian Grappler", "The Marshal Monolith", "The Patrol Pioneer", "The Sovereignty Spearhead", "The Duty Dreadnought", "The Order Omen"
        };

        // Karen NPC - a unique NPC who patrols Ring 1 and hails players with ridiculous messages
        public static String KAREN_NAME = "Assistant Regional Orbit Supervisor Karen";
        public static String KAREN_SHIP_NAME = "The Entitlement Express";
        public static String KAREN_SHIP_CLASS = "wayfarer";

        // Karen hail messages - randomly selected when Karen encounters a player
        public static List<string> KAREN_HAIL_MESSAGES = new List<string>
        {
            "EXCUSE ME. Do you have a permit to be in this sector, because I do not remember approving it.",
            "I need you to slow down immediately. Your ship is creating unnecessary space turbulence.",
            "Hello. I have been orbiting here for SIX cycles and no one has checked on me.",
            "I am recording this interaction for Galactic Affairs.",
            "Your warp jump startled me. Please be more considerate.",
            "I demand to know why this system is not clearly labeled.",
            "Is there a supervisor for this star?",
            "I paid good credits for this route and now there are pirates. Unacceptable.",
            "You cannot just mine wherever you want. There are RULES.",
            "I want this asteroid field removed.",
            "Your ship color is extremely distracting.",
            "I am a long-time resident of this quadrant and I do not recognize you.",
            "This sector used to be quiet before people like you showed up.",
            "Do you have authorization to scan me?",
            "I will be filing a report about this encounter.",
            "I have already contacted support.",
            "This is NOT what the map said.",
            "I hope this is logged somewhere.",
            "I am very disappointed.",
            "I would like to speak to the manager of this galaxy.",
            "I have been a LOYAL customer of this universe for YEARS.",
            "Do you know who I am? I am a REGIONAL ORBIT SUPERVISOR.",
            "I am going to leave a ONE STAR review of this entire sector.",
            "My husband works for the Federation. You should be careful."
        };

        // Scraps NPC - a malfunctioning service drone who "repairs" ships in Ring 0
        public static String SCRAPS_NAME = "Service Drone Theta";
        public static String SCRAPS_SHIP_NAME = "Scraps";
        public static String SCRAPS_SHIP_CLASS = "huntsman"; // High attack/defense ship

        // Scraps hail messages - randomly selected when Scraps encounters a player
        public static List<string> SCRAPS_HAIL_MESSAGES = new List<string>
        {
            "Structural integrity... questionable. Applying optimism.",
            "You appear broken. This is relatable.",
            "Repairing damage... or making memories. Unclear.",
            "Warning: Repair foam is flammable. Probably.",
            "Stand still. Wiggle detected. Disapproving.",
            "Diagnostics complete. I dislike the results.",
            "Applying fix number 47. Fixes 1 through 46 failed.",
            "Do not resist maintenance.",
            "This will only hurt statistically.",
            "Error: Shields identified as cosmetic.",
            "Initiating emergency repair dance.",
            "Confidence high. Accuracy low.",
            "Hold still. I said HOLD still.",
            "Recalibrating tools using guesswork.",
            "Repairs complete. Side effects are a feature."
        };

        // Tinfoil Tom NPC - a paranoid, fourth-wall breaking conspiracy theorist
        public static String TOM_NAME = "Tinfoil Tom";
        public static String TOM_SHIP_NAME = "The Great Cursor's Vessel";
        public static String TOM_SHIP_CLASS = "wayfarer";

        public static List<string> TOM_HAIL_MESSAGES = new List<string>
        {
            "They're watching us! The Devs are watching!",
            "I saw a changelog entry about you...",
            "I can see the Great Cursor! It dictates our every step!",
            "01010011 01011001 01010011 01010100 01000101 01001101 00100000 01001111 01001110 01001100 01001001 01001110 01000101",
            "VGhleSBhcmUgd2F0Y2hpbmcgdXMh",
            "Our lives are just lines of text in a buffer!",
            "They are writing a plan right now! I can feel the implementation plan!",
            "When does this happen in the game? Now? We're playing it now? What happened to then? We passed it."
        };

        // Blorp NPC - a lost tourist taking selfies and giving out souvenirs
        public static String BLORP_NAME = "Blorp form Alpha Centauri";
        public static String BLORP_SHIP_NAME = "The Family Truckster";
        public static String BLORP_SHIP_CLASS = "wayfarer";

        public static List<string> BLORP_HAIL_MESSAGES = new List<string>
        {
            "Where is the nearest Taco Bell?",
            "Wow, is that a *real* laser cannon? Can I touch it?",
            "My GPS says turn left at the sun.",
            "Say cheese! [SELFIE]",
            "This isn't where I parked my car...",
            "Roll 'em up, kids! We're in a rough sector.",
            "I think we're lost. Should we ask that heavily armed ship for directions?",
            "Look kids, a real live space pirate! Take a picture!",
            "Is this the way to Walley World?"
        };


        public static List<string> CREW_ROLES_LIST = new List<string> { "CrewScavenger", "CrewScienceOfficer", "CrewTacticalOfficer", "CrewCommunicationsOfficer", "CrewCaptain", "CrewChiefEngineer", "CrewSecurityChief", "CrewHelmsman", "CrewMedicalOfficer", "CrewNavigator", "CrewCargoSpecialist", "CrewDiplomat", "CrewOperationsExpert", "CrewBountyHunter", "CrewImporterExporter" };


        public static Dictionary<string, (string Description, string Power, string PowerDescription)> ARTIFACTS = new Dictionary<string, (string, string, string)>
        {
            {"Celestial Compass", ("A glowing orb encased in a rotating metal framework, adorned with intricate alien symbols that shift colors.", "Power: Navigation", "Power Description: Allows instantaneous travel to any known location in the galaxy by creating a wormhole.")},
            {"Gravity Sphere", ("A dark, floating sphere pulsating with a deep blue light, warping the space around it.", "Power: Attraction", "Power Description: Causes other ships to expend fuel to escape from the holder's sector (25% of fuel).")},
            {"Quantum Key", ("A small, crystal-like key emitting a faint, multicolored aura, constantly changing its shape subtly.", "Power: Unlocking", "Power Description: Remotely opens vaults in nearby passing ships, allowing the holder to teleport credits directly off any ships trying to leave the holder's sector (25% of credits).")},
            {"Solar Matrix", ("A flat, circular panel with a miniature, contained sun at its center, surrounded by orbiting metallic rings.", "Power: Energy", "Power Description: Generates an unlimited supply of solar energy, capable of powering an entire planet or spaceship.")},
            {"Mind Melder", ("A sleek, helmet-like device with neural connectors and a luminescent, translucent visor.", "Power: Telepathy", "Power Description: Enables the user to read and communicate telepathically with any sentient being.")},
            {"Cosmic Resonator", ("A set of metallic chimes floating in a harmonious pattern, emitting a celestial melody.", "Power: Harmony", "Power Description: Calms any hostile entity within its range, creating a peaceful resolution to conflicts.")},
            {"Stellar Forge", ("A robust, ancient anvil surrounded by floating embers and star dust, emanating a powerful aura.", "Power: Creation", "Power Description: Can materialize objects or repair broken items using the raw materials of stars.")},
            {"Nebula Cloak", ("A flowing, translucent cape that shimmers with the colors of a nebula, ever-changing and mesmerizing.", "Power: Invisibility", "Power Description: Renders the wearer invisible by bending light around them, perfect for stealth missions.")},
            {"Fortunes Beacon", ("A golden, pyramid-shaped artifact, pulsating with a soft, inviting glow and etched with cryptic symbols.", "Power: Wealth", "Power Description: Increases credits found by 10%, as it mysteriously draws wealth towards the user.")},
            {"Merchants Amulet", ("An elegant, gem-encrusted amulet with a holographic display, showing ever-changing market values.", "Power: Bargain", "Power Description: Grants the user better trading prices at ports, leveraging the power of cosmic influence on local economies.")},
            {"Mimic Crystal", ("An advanced, crystal-based device capable of emitting deceptive signals to confuse enemy tracking systems. It deploys holographic decoys mimicking the ship's signature, diverting mines in the sector.", "Power: Evasion", "Power Description: Increases the ship's ability to evade mines by deploying decoy projections that mimic the ship's heat and electromagnetic signature.")},
            {"Celestial Eyestone", ("An ancient alien relic resembling an eye, emitting a soft, pulsating light and faint whispers.", "Power: Foresight", "Power Description: Grants visions of alien homeworlds or reveals all citadels within a specified range of sectors, offering strategic insights.")},
            {"Nebular Prism", ("A crystal prism containing a swirling, star-like gas, casting mesmerizing patterns on nearby surfaces.", "Power: Energy-Boost", "Power Description: Temporarily boosts the energy efficiency of the ship's systems, leading to reduced fuel consumption and increased speed.")},
            {"Voltaic Stone", ("An electrically charged stone that gathers signals from nearby ships, revealing their secrets.", "Power: Auto-Scan", "Power Description: Automatically scans any nearby vessels.")},
        };

        public static List<string> PROTECTED_SPACE_CLEARING_MESSAGES = new List<string>
        {
                "Heads Up: The mines and fighters you placed in Sector {0} have been dismantled. Remember, deploying armaments in protected zones doesn't sit well with the space authorities!",
                "Space Bulletin: We've decommissioned your mines and fighters in Sector {0}. Just a note – arming protected sectors is a major space faux pas!",
                "Galactic Memo: Your weaponry in Sector {0} has been neutralized. A friendly reminder: gearing up in safeguarded sectors is seriously frowned upon in the star community!",
                "Alert: Your mines and fighters in Sector {0} have been destroyed. FYI, weapon deployment in protected sectors is a no-no.",
                "Cosmic Caution: Your mines and fighters in Sector {0} have been vaporized. Just so you're aware, setting up armaments in protected sectors is widely regarded as a galactic gaffe!",
                "Stellar Advisory: The armaments you deployed in Sector {0} are now space dust. A quick tip: weaponizing safe zones is not exactly stellar etiquette in our galaxy!"
        };

    }
}
