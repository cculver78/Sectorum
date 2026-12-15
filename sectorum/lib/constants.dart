import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

class Constants {
  static const String APP_VERSION = '2.4.1';
  // Aspect ratio of guioverlay1.png / guioverlay2.png (3094 × 1884).
  // Content stage is letterboxed to this ratio on wider displays so the
  // chrome bitmaps never stretch non-uniformly.
  static const double maxLandscapeStageAspectRatio = 3094.0 / 1884.0;
  static String ACCENT_FONT = 'Righteous';
  static String GAME_FONT = 'Verdana';
  static String TW_SEPARATOR = "___TW___";

  static String DEVELOPMENT_SERVER_URL = 'https://localhost:44379/';
  static String PRODUCTION_SERVER_URL = 'https://game.sectorum.net/api/';
  static String FORCED_SERVER_URL = 'https://localhost:44379/'; // this is only used when you force the app to use it via settings.dart

  static String DEVELOPMENT_CLIENT_URL = 'https://localhost:44379/';
  static String PRODUCTION_CLIENT_URL = 'https://game.sectorum.net/';
  static String FORCED_CLIENT_URL = 'https://localhost:44379/'; // this is only used when you force the app to use it via settings.dart

  static String DEVELOPMENT_WEBSITE_URL = 'https://localhost:44379/';
  static String PRODUCTION_WEBSITE_URL = 'https://sectorum.net/';
  static String FORCED_WEBSITE_URL = 'https://localhost:44379/';

  static String DEVELOPMENT_GAMEMANUAL_URL = 'https://localhost:44379/';
  static String PRODUCTION_GAMEMANUAL_URL = 'https://sectorum.net/manual/';
  static String FORCED_GAMEMANUAL_URL = 'https://localhost:44379/';

  static String LOG_OUT_MESSAGE = 'log.out.message';
  static String RETURN_TO_HOME_SCREEN_MESSAGE = 'return.to.home.screen';
  static String SHOW_FLUSHBAR_MESSAGE = 'show.flushbar.message';

  static const int PLATFORM_WINDOWS = 1;
  static const int PLATFORM_MAC = 2;
  static const int PLATFORM_IOS = 3;
  static const int PLATFORM_ANDROID = 4;
  static const int PLATFORM_LINUX = 5;
  static const int PLATFORM_WEB = 10;

  static int SECTOR_TYPE_NORMAL = 1;
  static int SECTOR_TYPE_BLANK = 2;
  static int SECTOR_TYPE_RESTRICTED = 99;

  static int SHIP_CLASS_BATTLESHIP = 1;
  static int SHIP_CLASS_CARGO_TRANSPORT = 2;
  static int SHIP_CLASS_COLONIAL_TRANSPORT = 3;
  static int SHIP_CLASS_CONSTELLATION = 4;
  static int SHIP_CLASS_CORPORATE_FLAGSHIP = 5;
  static int SHIP_CLASS_HAVOC_GUNSTAR = 6;
  static int SHIP_CLASS_IMPERIAL_STARSHIP = 7;
  static int SHIP_CLASS_INTERDICTOR_CRUISER = 8;
  static int SHIP_CLASS_MERCHANT_CRUISER = 9;
  static int SHIP_CLASS_MERCHANT_FREIGHTER = 10;
  static int SHIP_CLASS_MISSILE_FRIGATE = 11;
  static int SHIP_CLASS_SCOUT_MARAUDER = 12;
  static int SHIP_CLASS_STAR_MASTER = 13;
  static int SHIP_CLASS_TAUREAN_MULE = 14;
  static int SHIP_CLASS_THOLIAN_SENTINEL = 15;
  static int SHIP_CLASS_TKHASI_ORION = 16;

  static int PORT_TYPE_STANDARD = 1;
  static int PORT_TYPE_CLASS_0 = 2;
  static int PORT_TYPE_STARDOCK = 3;
  static int PORT_TYPE_REPO_DEPOT = 4;
  static int PORT_TYPE_ARTIFACT_EXCHANGE = 5;
  static int PORT_TYPE_VOID_MARKET = 6;

  static int MARKET_TYPE_NONE = 0;
  static int MARKET_TYPE_BUY_FROM_PLAYER = 1;
  static int MARKET_TYPE_SELL_TO_PLAYER = 2;

  static int MESSAGE_TYPE_SERVER = 1;
  static int MESSAGE_TYPE_GALAXY = 2;
  static int MESSAGE_TYPE_SECTOR = 3;
  static int MESSAGE_TYPE_PLAYER = 4;
  static int MESSAGE_TYPE_PORT = 5;
  static int MESSAGE_TYPE_PLANET = 6;
  static int MESSAGE_TYPE_EMAIL = 7;
  static int MESSAGE_TYPE_CHAT = 8;

  static int SECTOR_ENTRY_STATUS_IN_SECTOR = 1;
  static int SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE = 20;
  static int SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE = 30;
  static int SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL = 40;

  static int LANDING_STATUS_COMPLETE = 1;

  static int WARP_TYPE_STANDARD = 0;
  static int WARP_TYPE_WORMHOLE = 1;

  static int BOUNTY_SOURCE_POLICE = 1;
  static int BOUNTY_SOURCE_UNDERGROUND = 2;

  static int BOUNTY_TYPE_KILL = 1;
  static int BOUNTY_TYPE_POD_OR_KILL = 2;
  static int BOUNTY_TYPE_ROB_CREDITS = 3; // will need to add more details to the bounty table for this (portid, amount, etc...)
  static int BOUNTY_TYPE_STEAL_INVENTORY = 4; // will need to add more details to the bounty table for this (portid, amount, etc...)
  static int BOUNTY_TYPE_DESTROY_PORT = 5;
  static int BOUNTY_TYPE_DESTROY_PLANET = 6;
  static int BOUNTY_TYPE_CLAIM_PLANET = 7;

  static int TAVERN_SOURCE_NORMAL = 1;
  static int TAVERN_SOURCE_UNDERGROUND = 2;

  static int ELIMINATION_MODE_STANDARD = 1;
  static int ELIMINATION_MODE_EASY = 2;
  static int ELIMINATION_MODE_HARDCORE = 3;

  // The Void Market Settings
  static int VOID_MARKET_ALIGNMENT_THRESHOLD = -100;
  static int VOID_MARKET_MIN_RING = 2;
  static int VOID_MARKET_MIN_PER_GALAXY = 1;
  static int VOID_MARKET_MAX_PER_GALAXY = 2;
  static int VOID_MARKET_MIN_PRICE = 500;
  static int VOID_MARKET_MAX_PRICE = 250000;
  static double VOID_MARKET_FEE_RATE = 0.15;
  static int VOID_MARKET_LISTING_COOLDOWN_MINUTES = 5;
  static int VOID_MARKET_TIP_MAX_LENGTH = 160;
  static int VOID_MARKET_TIP_BOARD_LIMIT = 25;
  static int VOID_MARKET_TIP_COOLDOWN_MINUTES = 10;
  static int VOID_MARKET_TIP_FEE = 1000;
  static int VOID_MARKET_BARTENDER_TIP_COST = 5000;
  static double VOID_MARKET_ROB_FINE_PERCENT = 0.05;
  static int VOID_MARKET_ROB_FINE_MAX = 25000;
  static int VOID_MARKET_ROB_EJECT_RANGE = 5;

  static Map<int, String> PORT_CLASSIFICATION_MAP = {
    1: 'SBB',
    2: 'BSB',
    3: 'BBS',
    4: 'SSB',
    5: 'SBS',
    6: 'BSS',
    7: 'SSS',
    8: 'BBB',
  };

  static Color BUTTON_COLOR = Colors.green;
  static Color BUTTON_COLOR_LIGHT = Colors.green[300]!;
  static Color BUTTON_COLOR_DARK = const Color.fromARGB(255, 51, 82, 52);
  static Color BUTTON_COLOR_DISABLED = Color.fromARGB(255, 116, 128, 116);

  static Map<int, String> CITADEL_LEVEL_NAME_MAP = {
    0: 'None',
    1: 'Citadel',
    2: 'Combat Computer',
    3: 'Ion Cannon',
    4: 'Planetary Worm Drive',
    5: 'Planetary Shielding System',
    6: 'Tractor Beam',
  };

  static Map<String, String> PLANET_CLASS_IMAGE_MAP = {
    'M': 'classm.png',
    'K': 'classk.png',
    'O': 'classo.png',
    'L': 'classl.png',
    'C': 'classc.png',
    'H': 'classh.png',
    'U': 'classu.png',
  };

  static Map<String, String> PLANET_CLASS_SPRITE_MAP = {
    'M': 'classm',
    'K': 'classk',
    'O': 'classo',
    'L': 'classl',
    'C': 'classc',
    'H': 'classh',
    'U': 'classu',
  };

  static List<Color> RANDOM_COLORS = [
    Colors.blue,
    Colors.green,
    Colors.red,
    Colors.white,
    Colors.purple,
    Colors.orange,
    Colors.brown,
    Colors.cyan,
    Colors.pink,
    Colors.limeAccent,
    Colors.teal,
    Colors.amber,
    Colors.blueGrey,
    Colors.blueAccent,
    Colors.indigoAccent,
    Colors.deepOrange,
    Colors.lightBlue,
    Colors.lightGreen,
    Colors.yellow,
  ];

  static const List<int> ALL_DIRECTIONS = [1, 2, 3, 4, 5, 6, 7, 8];
  static const List<int> ORTHOGONAL_DIRECTIONS = [1, 2, 3, 4];
  static const int DIRECTION_NONE = 0;
  static const int DIRECTION_LEFT = 1;
  static const int DIRECTION_UP = 2;
  static const int DIRECTION_RIGHT = 3;
  static const int DIRECTION_DOWN = 4;
  static const int DIRECTION_UP_LEFT = 5;
  static const int DIRECTION_UP_RIGHT = 6;
  static const int DIRECTION_DOWN_RIGHT = 7;
  static const int DIRECTION_DOWN_LEFT = 8;

  static int QUEST_TYPE_TUTORIAL = 1;
  static int QUEST_TYPE_DAILY = 2;
  static int QUEST_TYPE_WEEKLY = 3;
  static int QUEST_TYPE_CUSTOM = 4;

  static Map<String, String> SHIP_DESCRIPTIONS = {
    'Dreadnought':
        'The Dreadnought is a dangerous craft indeed! This ship packs the most punch of any ship in the Imperial Forces. Dreadnoughts can carry four times the fighters of a standard trading vessel and deliver them with a much higher degree of effectiveness due to their superior combat computers. The shield generators on Dreadnoughts are capable of shielding the ship\'s fighters as well. This craft is one of the more prestigious and powerful ships available today.',
    'TitanCargo':
        'The Titan is a large ship indeed. Though not as fast as some of its related trading cousins, this ship can move vast amounts of goods. It is typically a pacifist\'s ship as it does not carry much in the way of offensive capabilities but it\'s very large array of holds makes up for all of that. The large shield capacity of this craft makes it safe to wander hostile territory as well. This ship is considered by many to be one of the top money-makers in the Universe.',
    'Pioneer Carrier':
        'The Pioneer Carrier is a massive structure that can only barely be called a ship. This huge craft is ideal for moving large amounts of products or colonists from place to place. Though it has a standard drive, this ship is rather slow due to the mass involved. Also, the combat computers are rather limited on this craft due to the excessive needs of the navigation computers. The Carrier is not outfitted for carrying or deploying mines. Conflict brings the Pioneer\'s major weakness to light. Due to the size of the craft, it is very hard to defend against fighters.',
    'Executive Leviathan':
        'Few words can actually describe the sheer awe associated with an Executive Leviathan. Only available to Corp CEOs, this huge craft is the ultimate in power and capability. Not only can it carry up to 24,000 fighters at one time, this ship carries a powerful combination of options that will make any foe turn tail and run. The most impressive capability of the Leviathan is the Worm Drive. This device enables the ship to warp to any other sector in the universe provided one of your fighters is already there emitting a locator beam. Without this, a ship can disappear into a worm hole and never be seen again.',
    'Starstrider':
        'The Starstrider is a recently developed ship that owes its existence to new developments in micro-miniaturization. This mid-sized ship is the only one of its size to be able to house a Worm Drive. Though it doesn\'t carry a large amount of holds to fuel the Worm Drive, it still has a decent warp range and can arrive at its destination packing a moderate fighting force in the bargain. Watch for this ship to become the favorite of the Mercenary legions in the Universe.',
    'Imperial Sovereign':
        'The commercial version of an Imperial StarShip is not available to just anyone. This craft is only available to those who are commissioned by the Imperial Police to aid in their cause. Sovereigns are the most closely guarded technology in existence. They can carry massive assault power and through the use of the Worm Drive, they can deliver this power almost anywhere. The Imperial Sovereign is truly the most powerful ship that a private individual can command. More information about qualifying for a Imperial commission is available at a Police station near you.',
    'Imperial Cruiser':
        'The Imperial Cruiser is a staple of the Imperial Navy. It balances firepower with durability, serving as a frontline combatant in many engagements. While not as massive as the Sovereign, it is more maneuverable and cost-effective, making it a popular choice for aspiring commanders.',
    'Gravitron':
        'A recently designed vessel, the Gravitron is fast becoming the great Equalizer of the Universe. It is as powerful as it is large and packs a tremendous punch in modern combat. Unfortunately it cannot use a Worm Drive due to its size and its speed is not a great asset. The major attraction of this vessel is the Gravitron that creates such a large gravity well that no other ship in its sector can warp out! When a Gravitron arrives on the scene you had better give up all thoughts of running away.',
    // Galactic Marauder is the default ship instead of the merchant cruiser
    'Galactic Marauder':
        'The Galactic Marauder is the standard fare for earning a living in the universe. These craft are moderately fast, well armored and have hard points for many different accessories. Many cartels use the Martian Voyager as their only ship type. The Voyager is the craft by which combat specs are rated for a standard.',
    'Wayfarer':
        'The Wayfarer is the ideal ship for those traders that do not want to concern themselves with political matters. It is not a very powerful ship in combat, but its strengths are many. This ship can carry a large number of shields and manages to outdistance most ships. After all, "Those who fight and run away, live to fight another day" still holds very true in the universe as we know it today.',
    'Rocket Cruiser':
        'Rocket Cruiser are really nothing more than a retro-fitted Martian Voyager. They maintain the same speed and range of the Voyager but can carry twice the firepower. Commanding a Rocket means that you cannot take advantage of much of the additional starship equipment available, but their combat advantages make up for that. The Rocket Cruiser is the only ship outfitted to carry the awesome Photon Missile. These weapons of destructions can turn StarPorts into space junk in short order. The Photon Missile was also used effectively in the T\'ra Tula conflict to totally destroy the enemy\'s home planet.',
    'Pulse Explorer':
        'The Pulse Explorer is currently the fastest, conventional drive ship known to mankind. This small speedster can easily outdistance even the powerful Dreadnoughts. It is not equipped for controlling many fighters or shields, but it fights at 2 to 1 odds due to its quickness and small size. This craft cannot carry mines or Bloom Torpedoes. It may be small, but this ship\'s speed and range make up for much. Also to note, due to its small stature, it is the only ship that is not able to come with an escape pod, pay extra care to those hostiles.',
    'Nova Vanguard':
        'The Nova Vanguard represents the latest in technological advances for star travel, meeting the needs of those who desire a ship with great speed and medium cargo capacity. Developed to counter the growing threat of space piracy, the Nova Vanguard possesses a formidable fire control and weapons system, and a high shield capacity. The price for this state-of-art craft is not cheap, but discerning traders will find that the investment will pay for itself in the long run.',
    'Galactic Freighter':
        '"Big, slow and ugly" seem to be the words most often overheard when someone is describing the Galactic Freighter. Designed in direct competition with the TitanCargo, the Galactic Freighter is somewhat faster and possesses a higher cargo capacity, but it is even more vulnerable to piracy and attack than its competitor. However, this is still a good ship for traders who have staked out "safe" trade lanes and do not have to worry about enemy attacks.',
    'Terran Sentry':
        'Young corporations in need of planetary defense should consider the Sentry. With its new planetary combat guidance system, this ship\'s normal combat odds of 1:1 shoot up to 4:1 when defending a corporate planet. When an enemy ship enters a sector containing a Sectry set in defense of a corporate planet, the hostile vessel must first destroy the Sentry and all of its fighters before it may land and attempt any action toward the planet. Remember: The Sentry was designed primarily for planetary defense, if used for offensive purposes its combat odds are 1:1.',
    'Nebula Sprinter':
        'The Nebula is the direct offspring of the Dreadnought. While not quite as powerful as its distinguished parent, the Nebula makes its own mark with greater speed and range. Traders have dubbed it the "Baby Dreadnought" but this infant is one of the most powerful and maneuverable ships available in the universe today.',
    'Huntsman': 'The Huntsman is the perfect ship for traders who want the speed and cargo capacity of the Martian Wayfarer but need a bit more firepower. Offering substantially higher combat odds and fighter capacity, the Huntsman is an excellent intermediate ship.',
    'Escape Pod':
        'The Escape Pod, often affectionately referred to as the “Oh No! Button”, is your last resort when things go south in the vast expanse of space. It\'s not fast, it\'s not pretty, and it certainly doesn\'t have room for your souvenir collection. But when your ship is seconds away from becoming stardust, this little pod is your ticket to safety.',
  };

  static String ADVENTURE_TYPES = 'abandonedship,abandonedport,alienartifact,blackhole,derelictresearchstation,blackcloud,stasispod,derelictship,derelictspacestation,nebula';
  static Map<String, String> ADVENTURE_TYPE_NAMES = {
    'abandonedship': 'Abandoned Ship',
    'abandonedport': 'Abandoned Port',
    'alienartifact': 'Alien Artifact',
    'blackhole': 'Black Hole',
    'derelictresearchstation': 'Derelict Station',
    'blackcloud': 'Black Cloud',
    'stasispod': 'Stasis Pod',
    'derelictship': 'Derelict Ship',
    'derelictspacestation': 'Derelict Station',
    'nebula': 'Nebula',
  };

  static Map<String, String> CREW_ROLE_DESCRIPTIONS = {
    'crewScienceOfficer': 'Creating a planet with a Science Officer on board lets a planet start with 50% more raw materials.',
    'crewTacticalOfficer': 'Increases Combat Odds by .5.',
    'crewCommunicationsOfficer': 'Improves alien communications and relations, and picks up nearby distress signals, adventures, and enemy ship signatures within 2 jumps.',
    'crewCaptain': 'Aliens attack 50% less. 50% off cloaking devices. Allows trade routes to run even if blocked (when  on trade ship)',
    'crewChiefEngineer': 'Turns per move is 1 less. Shields grow 10% per day. Fighters grow 5% per day.',
    'crewSecurityChief': 'Reduces raid success odds by 50% against your ship. Also prevents pirates from ambushing you on adventures.',
    'crewHelmsman': 'Avoids navhaz on sector entry.',
    'crewMedicalOfficer': 'Reduces death rate on your planets (must land on planet to trigger).',
    'crewNavigator': 'Can safely use Wormdrive WITHOUT fighters and reduces Wormdrive fuel cost by 50%.',
    'crewCargoSpecialist': '10% discount on new hold purchases.',
    'crewDiplomat': 'Aliens like you better, and won\'t attack you.',
    'crewOperationsExpert': 'Planets produce 5% more goods (must land on planet to trigger).',
    'crewBountyHunter': '50% bonus on all bounties collected.',
    'crewImporterExporter': 'Trade routes produce 30% more profit when on trade ship.',
    'crewScavenger': 'Increases chances of successfully searching navhaz by 2X, makes target success number 25% at minimum, and reduces chance of finding "nothing" in adventures.',
  };

  static List<String> GAME_TIPS = [
    'When you first create a new planet, it has no defenses. Populate it with colonists and start working on a Citadel as soon as possible!',
    'Warps leading to sectors you have visited will be marked in green; if they are red, it means you have never been there before!',
    'Wormhole warps are colored blue. Wormholes can lead to ANYWHERE in the Sectorum. Be careful!',
    'You need a Quantum Tunneler to enter a wormhole, which is different than a Worm Drive. You can buy one at Stardock.',
    'Some ships have an autopilot, allowing you to travel many sectors at once.',
    'When using the autopilot, you can skip sectors marked with yellow/red markers.',
    'If you see an alien that doesn\'t like you, you have 2.5 seconds to warp away before they attack.',
    'Some ships have stealth capability, which uses fuel on movement but prevents other players from seeing you for 2.5 seconds after sector entry.',
    'There are many kinds of jobs you can do in the Sectorum! You can be a Trader, Alien Diplomat, Artifact Dealer, Taxi Driver. You can even be an Archaeologist!',
    'You can attempt to board enemy ships and steal from them. But make sure you have stealth capability or you will likely be attacked.',
    'You can mark dangerous sectors on the starmap by clicking on the circle in the top right of the sector.',
    'If you do not have an Escape Pod when your ship is destroyed, you will be killed, and cannot come back into the game until after the next Exturn (12AM EST).',
    'Pulse Explorers are the fastest ship in the game. And they come with Stealth capability. But they do not have an Escape Pod!',
    'When another ship in your sector has the Gravity Sphere artifact, movement will cost an extra 25% of your fuel!',
    'When another ship in your sector has the Quantum Key artifact, it will steal 25% of your credits!',
    'Stealing from ports is looked down upon by the Imperial Police. But it can be a good way to get money, for an evil trader.',
    'Each alien species produces a unique Trade Good which is desired by other alien species. Trading between aliens is one of the most lucrative ways to earn money in the Sectorum.',
    'Some aliens will attack you on sight. But if you have an alien crew member or passenger on board belonging to their species, they will leave you alone.',
    'Some aliens will attack you on sight. But if you have Trade Good they want, they will leave you alone.',
    'Once you trade with an alien, their species will consider you friendly. Unless you attack them in any way. In which case, they will always hate you.',
    'If you attack an alien, they will always hate you.',
    'ABC: Always Be Cloaking. If you have a cloaking device, use it. It will prevent other players from seeing and attacking you.',
    'Gravity scan is a good way to prevent being blown up.  If a sector is higher than 100, it *might* be dangerous.',
    'Always explore the galaxy! You never know what you might find. Adventures await and rare prizes can be found.',
    'A few ships are Worm Drive capable, which allows you to travel to any previously explored sector at the cost of fuel rather than turns.',
    'Each crew position has a unique ability. Some are more useful than others, depending on your style of gameplay.',
    'If you are going the traditional trader route, buy low, sell high, and trade with aliens to maximize your profits.',
    'The police can grant you a commission if you are a good player. This will allow you to purchase one of the most powerful ships in the game.',
    'Spectro scanning, unlike gravity scanning, is a precise way to find out exactly what is in a sector before you enter it.',
    'Trade routes are a great way to make money while you are offline. You can set up a trade route by clicking on the "Trade Route" button on the starmap.',
    'Casino gambling is a great way to make money. But it is also a great way to lose money. Be careful, you don\'t want to end up owing money to Lenny.',
    'If you\'re desperate for money, you can always take out a loan at the casino. But be careful, you will have to pay it back with interest!',
    'If you find disabled ships in space, you can tow them to Stardock and sell them for a profit, or fix them up and keep them for yourself.',
    'Aliens speaking gibberish? Certain artifacts and crew members can help you understand them.',
    'Password your ship! If you don\'t, other players can steal it from you.',
    'Gravity scanning costs much less turns than spectro scanning.',
    'Marker beacons are a great way to leave messages for other players in a particular sector. Think of them like intergalactic billboards.',
    'If you are in an escape pod, you should immediately return to Stardock and purchase a new ship or swap it for the pity ship.',
    'Shields, Fighters, and Holds can be purchased at the port in Sector 1. But you can also find them in adventures, or steal them from other players using stealth.',
    'If you\'re going to use the Worm Drive, make sure you have a fighter in the destination sector as a beacon. While not necessary, it will make trip life safer.',
    'You will pay tax on money in the bank over a certain amount. If you don\'t want to pay tax, store it in your planet citadel and make some interest too!',
    'If you owe money to the casino for too long, they\'ll send Lenny to collect. While he may seem like a nice guy, he always gets his money one way or another.',
    'When you buy a new ship, all cargo that can be transferred to the new ship will be transferred, including credits. Some installed items, like gravity scanners and quantum tunnelers, are not transferrable.',
    'Crew members are vital to your success due to their myriad of abilities. Hire them at Stardock in The Rebel Android tavern. You can also find them on adventures, as quest rewards, via a Union Voucher, or by recovering preserved officers at an Artifact Exchange after ship destruction.',
    'When you attack another ship, fighters determine attack strength and shields absorb incoming damage. Some crew members and artifacts can change combat odds as well.',
    'All ships have a maximum number of bloom missiles, sentry and tracking mines, and marker beacons. Scanners, drives, and tunnelers have a max of 1 (extras don\'t do anything for your ship).',
    'You can see all your active quests on the "Operations" screen!',
    'You can see all your planets, ships, ports, mines, trade routes, and trackers on the "Operations" screen!',
    'Artifacts have special powers that can give you an advantage over your competitors. They are scattered throughout the galaxy!',
  ];
}

class TextStyles {
  static TextStyle TEXT_TITLE = TextStyle();
  static TextStyle TEXT_XL = TextStyle();
  static TextStyle TEXT_LARGE = TextStyle();
  static TextStyle TEXT_LARGE_ACCENT = TextStyle();
  static TextStyle TEXT_SMALL = TextStyle();
  static TextStyle TEXT_SMALL_UNDERLINED = TextStyle();
  static TextStyle TEXT_MEDIUM_UNDERLINED = TextStyle();
  static TextStyle TEXT_MEDIUM = TextStyle();
  static TextStyle TEXT_MEDIUM_ACCENT = TextStyle();
  static TextStyle STAGE_HEADER = TextStyle();
  static TextStyle TEXT_MEDIUM_GREY = TextStyle();
  static TextStyle MFD_TEXT_LARGE = TextStyle();
  static TextStyle MFD_TEXT_MEDIUM = TextStyle();
  static TextStyle MFD_TEXT_SMALL = TextStyle();
  static TextStyle MFD_TEXT_XSMALL = TextStyle();
  static TextStyle DISPLAY_TITLE = TextStyle();
  static TextStyle DISPLAY_TEXT_LARGE = TextStyle();
  static TextStyle DISPLAY_TEXT_MEDIUM = TextStyle();
  static TextStyle DISPLAY_TEXT_MEDIUM_SMALL = TextStyle();
  static TextStyle DISPLAY_TEXT_SMALL = TextStyle();
  static TextStyle DISPLAY_TEXT_XSMALL = TextStyle();
  static TextStyle DISPLAY_TEXT_XXSMALL = TextStyle();
  static TextStyle DISPLAY_TEXT_XXXSMALL = TextStyle();

  static double XL_FONT_SIZE = 30;
  static double XXL_FONT_SIZE = 48;
  static double XXXL_FONT_SIZE = 64;
  static double LARGE_FONT_SIZE = 24;
  static double MEDIUM_FONT_SIZE = 18;
  static double MEDIUM_SMALL_FONT_SIZE = 15;
  static double SMALL_FONT_SIZE = 12;
  static double XS_FONT_SIZE = 10;
  static double XXS_FONT_SIZE = 8;
  static double XXXS_FONT_SIZE = 6;

  static void update(double screenWidth, double screenHeight) {
    // 1920 is "big" / "full screen"
    // 1000 is "half screen"

    // we will set 1500 as the 1.0

    double fontSizeRatio = screenWidth / 1500;

    if (screenHeight > screenWidth) {
      // portrait mode
      fontSizeRatio *= 1.75;
    }

    XXL_FONT_SIZE = 64 * fontSizeRatio;
    XXXL_FONT_SIZE = 48 * fontSizeRatio;
    XL_FONT_SIZE = 30 * fontSizeRatio;
    LARGE_FONT_SIZE = 24 * fontSizeRatio;
    MEDIUM_FONT_SIZE = 18 * fontSizeRatio;
    MEDIUM_SMALL_FONT_SIZE = 15 * fontSizeRatio;
    SMALL_FONT_SIZE = 12 * fontSizeRatio;
    XS_FONT_SIZE = 10 * fontSizeRatio;
    XXS_FONT_SIZE = 8 * fontSizeRatio;

    TEXT_TITLE = TextStyle(
      color: Colors.white,
      fontSize: 48 * fontSizeRatio,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_XL = TextStyle(
      color: Colors.white,
      fontSize: 32 * fontSizeRatio,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_LARGE = TextStyle(
      color: Colors.white,
      fontSize: LARGE_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_LARGE_ACCENT = TextStyle(
      color: Colors.white,
      fontSize: LARGE_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
      fontFamily: 'Righteous',
    );

    TEXT_MEDIUM_ACCENT = TextStyle(
      color: Colors.white,
      fontSize: MEDIUM_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
      fontFamily: 'Righteous',
    );

    TEXT_SMALL = TextStyle(
      color: Colors.white,
      fontSize: SMALL_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_SMALL_UNDERLINED = TextStyle(
      color: Colors.white,
      fontSize: SMALL_FONT_SIZE,
      decoration: TextDecoration.underline,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_MEDIUM_UNDERLINED = TextStyle(
      color: Colors.white,
      fontSize: MEDIUM_FONT_SIZE,
      decoration: TextDecoration.underline,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_MEDIUM = TextStyle(
      color: Colors.white,
      fontSize: MEDIUM_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    STAGE_HEADER = TextStyle(
      color: Colors.white,
      fontSize: LARGE_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    TEXT_MEDIUM_GREY = TextStyle(
      color: Color.fromARGB(255, 229, 228, 228),
      fontSize: MEDIUM_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    MFD_TEXT_LARGE = TextStyle(
      color: Colors.green,
      fontSize: LARGE_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    MFD_TEXT_MEDIUM = TextStyle(
      color: Colors.green,
      fontSize: MEDIUM_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    MFD_TEXT_SMALL = TextStyle(
      color: Colors.green,
      fontSize: SMALL_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    MFD_TEXT_XSMALL = TextStyle(
      color: Colors.green,
      fontSize: XS_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TITLE = TextStyle(
      color: Colors.white,
      fontSize: LARGE_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_LARGE = TextStyle(
      color: Colors.white,
      fontSize: LARGE_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_MEDIUM = TextStyle(
      color: Colors.white,
      fontSize: MEDIUM_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_MEDIUM_SMALL = TextStyle(
      color: Colors.white,
      fontSize: MEDIUM_SMALL_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_SMALL = TextStyle(
      color: Colors.white,
      fontSize: SMALL_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_XSMALL = TextStyle(
      color: Colors.white,
      fontSize: XS_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_XXSMALL = TextStyle(
      color: Colors.white,
      fontSize: XXS_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );

    DISPLAY_TEXT_XXXSMALL = TextStyle(
      color: Colors.white,
      fontSize: XXXS_FONT_SIZE,
      shadows: Decorations.TEXT_SHADOW_TIGHT,
    );
  }

  static NumberFormat MONEY_FORMATTER = NumberFormat('\$#,##0', 'en_US');
  static NumberFormat NUMBER_FORMATTER = NumberFormat('#,###');
}

class Decorations {
  static const List<Shadow> TEXT_SHADOW = <Shadow>[
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 3.0,
      color: Color.fromARGB(255, 0, 0, 0),
    ),
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 8.0,
      color: Color.fromARGB(125, 0, 0, 255),
    ),
  ];

  static const List<Shadow> TEXT_SHADOW_TIGHT = <Shadow>[
    Shadow(
      offset: Offset(1.0, 1.0),
      blurRadius: 1.0,
      color: Color.fromARGB(255, 0, 0, 0),
    ),
    Shadow(
      offset: Offset(1.0, 1.0),
      blurRadius: 1.0,
      color: Color.fromARGB(125, 0, 0, 255),
    ),
  ];

  static const List<Shadow> TEXT_SHADOW_TIGHT_BLACK = <Shadow>[
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 1.0,
      color: Color.fromARGB(255, 0, 0, 0),
    ),
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 1.0,
      color: Color.fromARGB(255, 0, 0, 0),
    ),
  ];

  static const List<Shadow> TEXT_SHADOW_TIGHT_BLUE = <Shadow>[
    Shadow(
      offset: Offset(1.0, 1.0),
      blurRadius: 1.0,
      color: Colors.blue,
    ),
    Shadow(
      offset: Offset(1.0, 1.0),
      blurRadius: 1.0,
      color: Colors.blue,
    ),
  ];

  static const List<Shadow> TEXT_SHADOW_TIGHT_RED = <Shadow>[
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 1.0,
      color: Color.fromARGB(255, 196, 1, 144),
    ),
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 1.0,
      color: Color.fromARGB(255, 196, 1, 144),
    ),
  ];

  static const List<Shadow> TEXT_WHITE_SHADOW = <Shadow>[
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 3.0,
      color: Colors.white,
    ),
    Shadow(
      offset: Offset(2.0, 2.0),
      blurRadius: 8.0,
      color: Colors.white,
    ),
  ];

  static const List<Shadow> TEXT_WHITE_SHADOW_TIGHT = <Shadow>[
    Shadow(
      offset: Offset(1.0, 1.0),
      blurRadius: 1.0,
      color: Colors.white,
    ),
    Shadow(
      offset: Offset(1.0, 1.0),
      blurRadius: 1.0,
      color: Colors.white,
    ),
  ];

  static BoxDecoration WHITE_BOX_HIGHLIGHT = BoxDecoration(
    border: Border.all(color: Colors.white, width: 1.5),
    borderRadius: BorderRadius.circular(10),
    boxShadow: const [
      BoxShadow(
        offset: Offset(0, 0),
        blurRadius: 5.0,
        spreadRadius: 2.5,
        color: Colors.white,
        blurStyle: BlurStyle.normal,
      ),
    ],
  );

  static BoxDecoration BLUE_BOX_HIGHLIGHT = BoxDecoration(
    border: Border.all(color: Colors.blue, width: 3),
    borderRadius: BorderRadius.circular(10),
    boxShadow: const [
      BoxShadow(
        offset: Offset(0, 0),
        blurRadius: 20.0,
        spreadRadius: 5,
        color: Colors.blue,
        blurStyle: BlurStyle.normal,
      ),
    ],
  );

  static BoxDecoration YELLOW_BOX_HIGHLIGHT = BoxDecoration(
    border: Border.all(color: Colors.yellow, width: 3),
    borderRadius: BorderRadius.circular(10),
    boxShadow: const [
      BoxShadow(
        offset: Offset(0, 0),
        blurRadius: 20.0,
        spreadRadius: 5,
        color: Colors.yellow,
        blurStyle: BlurStyle.normal,
      ),
    ],
  );

  static BoxDecoration getColorBoxHighlight(Color color, {double borderRadius = 10, double border = 3}) {
    return BoxDecoration(
      border: Border.all(color: color, width: border),
      borderRadius: BorderRadius.circular(borderRadius),
      boxShadow: [
        BoxShadow(
          offset: const Offset(0, 0),
          blurRadius: 20.0,
          spreadRadius: 5,
          color: color,
          blurStyle: BlurStyle.normal,
        ),
      ],
    );
  }

  static BoxDecoration RED_BOX_HIGHLIGHT = BoxDecoration(
    border: Border.all(color: Colors.red, width: 1.5),
    borderRadius: BorderRadius.circular(10),
    boxShadow: const [
      BoxShadow(
        offset: Offset(0, 0),
        blurRadius: 5.0,
        spreadRadius: 2.5,
        color: Colors.red,
        blurStyle: BlurStyle.normal,
      ),
    ],
  );
}

class StoryEvents {
  String createIntroPart1(String shipName) {
    return 'Alarm blares. You\'re jolted awake.\n\nYour ship, $shipName, looted. Cargo, gone. Credits, gone.\n'
        'And worst of all, your prized Falcon GT was stolen.\n\nIt\'s a clear message: you\'re a target in this lawless galaxy.\n\n'
        'The galaxy\'s a treacherous playground, and it\'s time to play.';
  }

  String createIntroPart2(String playerName) {
    return 'How dare they mess with $playerName?? Now, it\'s personal!\n\n'
        'Track down those who wronged you and reclaim your stolen goods. But who is behind this heinous act? Pirates lurking in the shadows, or the Krell, notorious for their viciousness and brutality?\n\n'
        'After you find your stuff, return to the Stardock. We\'ll find you with more instructions.';
  }
}
