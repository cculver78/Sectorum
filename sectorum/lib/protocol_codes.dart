/// Protocol codes for client-server communication.
/// IMPORTANT: These values must match ProtocolCodes.cs exactly.
class ProtocolCodes {
  // Core Response Codes

  /// Generic success response
  static const String SUCCESS = "1";

  /// Generic failure/error response
  static const String FAILURE = "0";

  /// Invalid or missing App-Source header
  static const String INVALID_APP_SOURCE = "88888";

  /// Session expired or user not authenticated
  static const String SESSION_EXPIRED = "-12345";

  static const String AI_HAIL_UNAVAILABLE = "AI_HAIL_UNAVAILABLE";
  static const String AI_HAIL_RATE_LIMITED = "AI_HAIL_RATE_LIMITED";
  static const String AI_HAIL_BUSY = "AI_HAIL_BUSY";

  // Authentication & Account
  static const String ACCOUNT_BANNED = "ACCOUNT_BANNED";
  static const String EMAIL_NOT_VERIFIED = "EMAIL_NOT_VERIFIED";
  static const String VERIFICATION_EMAIL_SENT = "VERIFICATION_EMAIL_SENT";
  static const String EMAIL_ALREADY_IN_USE = "EMAIL ALREADY IN USE. FORGOT PASSWORD?";
  static const String LOGIN_ALREADY_EXISTS = "LOGIN ALREADY EXISTS";
  static const String INVALID_PASSWORD = "INVALIDPASSWORD";
  static const String PASSWORD_LOCKED_OUT = "PASSWORDLOCKEDOUT";
  static const String INVALID_GOOGLE_TOKEN = "INVALID_GOOGLE_TOKEN";
  static const String GOOGLE_SIGN_IN_NOT_CONFIGURED = "GOOGLE_SIGN_IN_NOT_CONFIGURED";
  static const String GOOGLE_ACCOUNT_SETUP_FAILED = "GOOGLE_ACCOUNT_SETUP_FAILED";

  // Resource Validation Errors
  static const String NOT_ENOUGH_TURNS = "NOTENOUGHTURNS";
  static const String NOT_ENOUGH_FUEL = "NOTENOUGHFUEL";
  static const String NOT_ENOUGH_CREDITS = "NOTENOUGHCREDITS";
  static const String NOT_ENOUGH_MINES = "NOTENOUGHMINES";
  static const String NOT_ENOUGH_FIGHTERS = "NOTENOUGHFIGHTERS";
  static const String NOT_ENOUGH_TORPEDOES = "NOTENOUGHTORPEDOES";
  static const String NOT_ENOUGH_BEACONS = "NOTENOUGHBEACONS";
  static const String BEACON_ALREADY_DEPLOYED = "BEACONALREADYDEPLOYED";
  static const String NOT_ENOUGH_COLONISTS = "NOTENOUGHCOLONISTS";
  static const String NOT_ENOUGH_ORGANICS = "NOTENOUGHORGANICS";
  static const String NOT_ENOUGH_EQUIPMENT = "NOTENOUGHEQUIPMENT";

  // Port/Transaction Errors

  /// Insufficient quantity on port
  static const String INSUFFICIENT_QUANTITY = "-999Q";

  /// Insufficient credits for purchase
  static const String INSUFFICIENT_CREDITS = "-999C";

  /// Insufficient room on ship
  static const String INSUFFICIENT_ROOM = "-999R";

  /// Invalid port for operation
  static const String INVALID_PORT = "-999P";

  /// Insufficient room on port
  static const String INSUFFICIENT_PORT_ROOM = "-999PR";

  /// Invalid mine operation
  static const String INVALID_MINE = "-999M";

  /// Invalid market type
  static const String INVALID_MARKET_TYPE = "-999MT";
  static const String FULL_QUOTE = "FULL_QUOTE";
  static const String REDUCED_QUOTE = "REDUCED_QUOTE";
  static const String PRICE_CHANGED = "PRICE_CHANGED";
  static const String INVALID_MARKET_DIRECTION = "INVALID_MARKET_DIRECTION";
  static const String IDEMPOTENCY_CONFLICT = "IDEMPOTENCY_CONFLICT";
  static const String REQUEST_IN_PROGRESS = "REQUEST_IN_PROGRESS";
  static const String INVALID_REQUEST_ID = "INVALID_REQUEST_ID";

  static const String INVALID_ITEM = "INVALIDITEM";
  static const String INVALID_ITEM_FOR_CLASS = "INVALIDITEMFORCLASS";
  static const String INVALID_QUANTITY = "INVALIDQUANTITY";
  static const String INVALID_PORT_TYPE = "INVALIDPORTTYPE";
  static const String INCORRECT_PRICE = "INCORRECTPRICE";
  static const String ITEM_OUT_OF_STOCK = "ITEMOUTOFSTOCK";
  static const String PORT_OCCUPIED = "PORTOCCUPIED";
  static const String FAIL = "FAIL";

  /// grantcommission: authenticated player state not found
  static const String GRANTCOMMISSION_NO_PLAYER = "GCNOPLAYER";

  /// grantcommission: current ship missing from player fleet
  static const String GRANTCOMMISSION_NO_SHIP = "GCNOSHIP";

  /// grantcommission: sector for player location could not be loaded
  static const String GRANTCOMMISSION_NO_SECTOR = "GCNOSECTOR";

  /// grantcommission: ship not docked at this sector's port (port/sector mismatch)
  static const String GRANTCOMMISSION_NOT_DOCKED = "GCNOTDOCKED";

  /// grantcommission: docked port is not a Stardock (Imperial commission only there)
  static const String GRANTCOMMISSION_NOT_STARDOCK = "GCNOTSTARDOCK";

  /// grantcommission: alignment below 500 on server
  static const String GRANTCOMMISSION_LOW_ALIGNMENT = "GCLOWALIGN";

  // Planet Operations
  static const String PLANET_OWNER_ON_PLANET = "PLANETOWNERONPLANET";
  static const String HOSTILE_SHIPS_ON_PLANET = "HOSTILESHIPSONPLANET";

  // Ship/Combat Operations
  static const String IN_BATTLE = "INBATTLE";
  static const String INVALID_TARGET = "INVALIDTARGET";
  static const String NO_TARGET = "NOTARGET";
  static const String SHIP_WARPED_AWAY = "SHIPWARPEDAWAY";
  static const String PROTECTED_SPACE = "PROTECTEDSPACE";
  static const String MAX_ITEMS_REACHED = "MAXITEMSREACHED";
  /// PvE contract action must be performed at the issuing port
  static const String RETURN_TO_ISSUING_PORT = "RETURN_TO_ISSUING_PORT";

  // Transfer/Movement Operations
  static const String INVALID_TRANSFER = "INVALIDTRANSFER";
  static const String DISEMBARK_SUCCESSFUL = "DISEMBARKSUCCESSFUL";
  static const String LAUNCH_SUCCESSFUL = "LAUNCHSUCCESSFUL";
  static const String AUTOPILOT_RED_SECTOR = "AUTOPILOT_RED_SECTOR";
  static const String AUTOPILOT_DESTINATION_MISMATCH = "AUTOPILOT_DESTINATION_MISMATCH";

  // Corporation/Player Management
  static const String PLAYER_ALREADY_IN_CORPORATION = "PLAYERALREADYINCORPORATION";
  static const String PLAYER_NOT_FOUND = "PLAYERNOTFOUND";
  static const String NAME_ALREADY_EXISTS = "NAMEALREADYEXISTS";
  static const String NAME_ALREADY_USED = "NAMEALREADYUSED";
  static const String NAME_IN_USE = "NAMEINUSE";

  // Game State
  static const String ALREADY_UPGRADING = "ALREADYUPGRADING";
  static const String ALREADY_VOTED = "ALREADY_VOTED";
  static const String MAX_LEVEL_REACHED = "MAXLEVELREACHED";
  static const String SECTOR_MAX_REACHED = "SECTORMAXREACHED";

  // Database/System Errors
  static const String DB_ERROR = "DBERROR";
  static const String NO_ENTRY_REPORT = "NOENTRYREPORT";
  static const String NO_STRIPE_CUSTOMER = "NOSTRIPECUSTOMER";

  // Confirmation Codes
  static const String YES = "Y";
  static const String NO = "N";

  // Client-Only Codes
  static const String INTERNET_CONNECTION_UNAVAILABLE = "INTERNET CONNECTION PROBABLY UNAVAILABLE";
}
