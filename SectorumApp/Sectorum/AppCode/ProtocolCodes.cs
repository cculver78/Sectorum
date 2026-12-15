namespace Sectorum
{
    /// <summary>
    /// Protocol codes for client-server communication.
    /// IMPORTANT: These values must match protocol_codes.dart exactly.
    /// </summary>
    public static class ProtocolCodes
    {
        #region Core Response Codes
        /// <summary>Generic success response</summary>
        public const string SUCCESS = "1";

        /// <summary>Generic failure/error response</summary>
        public const string FAILURE = "0";

        /// <summary>Invalid or missing App-Source header</summary>
        public const string INVALID_APP_SOURCE = "88888";

        /// <summary>Session expired or user not authenticated</summary>
        public const string SESSION_EXPIRED = "-12345";

        /// <summary>NPC/alien AI hail service is disabled or not configured</summary>
        public const string AI_HAIL_UNAVAILABLE = "AI_HAIL_UNAVAILABLE";

        /// <summary>Player must wait before queuing another AI hail</summary>
        public const string AI_HAIL_RATE_LIMITED = "AI_HAIL_RATE_LIMITED";

        /// <summary>AI hail work queue is at capacity or rejected new work</summary>
        public const string AI_HAIL_BUSY = "AI_HAIL_BUSY";
        #endregion

        #region Authentication & Account
        public const string ACCOUNT_BANNED = "ACCOUNT_BANNED";
        public const string EMAIL_NOT_VERIFIED = "EMAIL_NOT_VERIFIED";
        public const string VERIFICATION_EMAIL_SENT = "VERIFICATION_EMAIL_SENT";
        public const string EMAIL_ALREADY_IN_USE = "EMAIL ALREADY IN USE. FORGOT PASSWORD?";
        public const string LOGIN_ALREADY_EXISTS = "LOGIN ALREADY EXISTS";
        public const string INVALID_PASSWORD = "INVALIDPASSWORD";
        public const string PASSWORD_LOCKED_OUT = "PASSWORDLOCKEDOUT";
        public const string INVALID_GOOGLE_TOKEN = "INVALID_GOOGLE_TOKEN";
        public const string GOOGLE_SIGN_IN_NOT_CONFIGURED = "GOOGLE_SIGN_IN_NOT_CONFIGURED";
        public const string GOOGLE_ACCOUNT_SETUP_FAILED = "GOOGLE_ACCOUNT_SETUP_FAILED";
        public const string ADVANCED_INTERFACE_UNAUTHORIZED = "ADVANCED_INTERFACE_UNAUTHORIZED";
        #endregion

        #region Resource Validation Errors
        public const string NOT_ENOUGH_TURNS = "NOTENOUGHTURNS";
        public const string NOT_ENOUGH_FUEL = "NOTENOUGHFUEL";
        public const string NOT_ENOUGH_CREDITS = "NOTENOUGHCREDITS";
        public const string NOT_ENOUGH_MINES = "NOTENOUGHMINES";
        public const string NOT_ENOUGH_FIGHTERS = "NOTENOUGHFIGHTERS";
        public const string NOT_ENOUGH_TORPEDOES = "NOTENOUGHTORPEDOES";
        public const string NOT_ENOUGH_BEACONS = "NOTENOUGHBEACONS";
        public const string BEACON_ALREADY_DEPLOYED = "BEACONALREADYDEPLOYED";
        public const string NOT_ENOUGH_COLONISTS = "NOTENOUGHCOLONISTS";
        public const string NOT_ENOUGH_ORGANICS = "NOTENOUGHORGANICS";
        public const string NOT_ENOUGH_EQUIPMENT = "NOTENOUGHEQUIPMENT";
        #endregion

        #region Port/Transaction Errors
        /// <summary>Insufficient quantity on port</summary>
        public const string INSUFFICIENT_QUANTITY = "-999Q";

        /// <summary>Insufficient credits for purchase</summary>
        public const string INSUFFICIENT_CREDITS = "-999C";

        /// <summary>Insufficient room on ship</summary>
        public const string INSUFFICIENT_ROOM = "-999R";

        /// <summary>Invalid port for operation</summary>
        public const string INVALID_PORT = "-999P";

        /// <summary>Invalid mine operation</summary>
        public const string INVALID_MINE = "-999M";

        /// <summary>Insufficient room on port</summary>
        public const string INSUFFICIENT_PORT_ROOM = "-999PR";

        /// <summary>Invalid market type</summary>
        public const string INVALID_MARKET_TYPE = "-999MT";

        public const string FULL_QUOTE = "FULL_QUOTE";
        public const string REDUCED_QUOTE = "REDUCED_QUOTE";
        public const string PRICE_CHANGED = "PRICE_CHANGED";
        public const string INVALID_MARKET_DIRECTION = "INVALID_MARKET_DIRECTION";
        public const string IDEMPOTENCY_CONFLICT = "IDEMPOTENCY_CONFLICT";
        public const string REQUEST_IN_PROGRESS = "REQUEST_IN_PROGRESS";
        public const string INVALID_REQUEST_ID = "INVALID_REQUEST_ID";
        public const string STALE = "STALE";

        public const string INVALID_ITEM = "INVALIDITEM";
        public const string INVALID_ITEM_FOR_CLASS = "INVALIDITEMFORCLASS";
        public const string INVALID_QUANTITY = "INVALIDQUANTITY";
        public const string INVALID_PORT_TYPE = "INVALIDPORTTYPE";
        public const string INCORRECT_PRICE = "INCORRECTPRICE";
        public const string ITEM_OUT_OF_STOCK = "ITEMOUTOFSTOCK";
        public const string PORT_OCCUPIED = "PORTOCCUPIED";
        public const string FAIL = "FAIL";

        /// <summary>grantcommission: authenticated player state not found</summary>
        public const string GRANTCOMMISSION_NO_PLAYER = "GCNOPLAYER";

        /// <summary>grantcommission: current ship missing from player fleet</summary>
        public const string GRANTCOMMISSION_NO_SHIP = "GCNOSHIP";

        /// <summary>grantcommission: sector for player location could not be loaded</summary>
        public const string GRANTCOMMISSION_NO_SECTOR = "GCNOSECTOR";

        /// <summary>grantcommission: ship not docked at this sector's port (port/sector mismatch)</summary>
        public const string GRANTCOMMISSION_NOT_DOCKED = "GCNOTDOCKED";

        /// <summary>grantcommission: docked port is not a Stardock (Imperial commission only there)</summary>
        public const string GRANTCOMMISSION_NOT_STARDOCK = "GCNOTSTARDOCK";

        /// <summary>grantcommission: alignment below 500 on server</summary>
        public const string GRANTCOMMISSION_LOW_ALIGNMENT = "GCLOWALIGN";
        #endregion

        #region Planet Operations
        /// <summary>Cannot claim: planet owner's ship is landed on the surface</summary>
        public const string PLANET_OWNER_ON_PLANET = "PLANETOWNERONPLANET";

        /// <summary>Cannot claim: another hostile ship is landed on the surface</summary>
        public const string HOSTILE_SHIPS_ON_PLANET = "HOSTILESHIPSONPLANET";
        #endregion

        #region Ship/Combat Operations
        public const string IN_BATTLE = "INBATTLE";
        public const string INVALID_TARGET = "INVALIDTARGET";
        public const string NO_TARGET = "NOTARGET";
        public const string SHIP_WARPED_AWAY = "SHIPWARPEDAWAY";
        public const string PROTECTED_SPACE = "PROTECTEDSPACE";
        public const string MAX_ITEMS_REACHED = "MAXITEMSREACHED";
        public const string SHIP_OWNERSHIP_APPROVAL_REQUIRED = "SHIP_OWNERSHIP_APPROVAL_REQUIRED";
        public const string SHIP_OWNERSHIP_APPROVAL_EXPIRED = "SHIP_OWNERSHIP_APPROVAL_EXPIRED";
        public const string SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED = "SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED";
        public const string SHIP_OWNERSHIP_APPROVAL_CANCELLED = "SHIP_OWNERSHIP_APPROVAL_CANCELLED";
        /// <summary>PvE contract action must be performed at the issuing port</summary>
        public const string RETURN_TO_ISSUING_PORT = "RETURN_TO_ISSUING_PORT";
        #endregion

        #region Transfer/Movement Operations
        public const string INVALID_TRANSFER = "INVALIDTRANSFER";
        public const string DISEMBARK_SUCCESSFUL = "DISEMBARKSUCCESSFUL";
        public const string LAUNCH_SUCCESSFUL = "LAUNCHSUCCESSFUL";
        /// <summary>Autopilot stopped before entering a newly marked Danger sector</summary>
        public const string AUTOPILOT_RED_SECTOR = "AUTOPILOT_RED_SECTOR";
        /// <summary>Autopilot path does not terminate at its requested destination</summary>
        public const string AUTOPILOT_DESTINATION_MISMATCH = "AUTOPILOT_DESTINATION_MISMATCH";
        #endregion

        #region Corporation/Player Management
        public const string PLAYER_ALREADY_IN_CORPORATION = "PLAYERALREADYINCORPORATION";
        public const string PLAYER_IN_CORPORATION = "PLAYER_IN_CORPORATION";
        public const string PLAYER_NOT_FOUND = "PLAYERNOTFOUND";
        public const string NAME_ALREADY_EXISTS = "NAMEALREADYEXISTS";
        public const string NAME_ALREADY_USED = "NAMEALREADYUSED";
        public const string NAME_IN_USE = "NAMEINUSE";
        #endregion

        #region Game State
        public const string ALREADY_UPGRADING = "ALREADYUPGRADING";
        public const string ALREADY_VOTED = "ALREADY_VOTED";
        public const string MAX_LEVEL_REACHED = "MAXLEVELREACHED";
        public const string SECTOR_MAX_REACHED = "SECTORMAXREACHED";
        #endregion

        #region Database/System Errors
        public const string DB_ERROR = "DBERROR";
        public const string NO_ENTRY_REPORT = "NOENTRYREPORT";
        public const string NO_STRIPE_CUSTOMER = "NOSTRIPECUSTOMER";

        /// <summary>Galaxy is locked because the hosting subscription has lapsed</summary>
        public const string GALAXY_LOCKED_FOR_BILLING = "GALAXY_LOCKED_FOR_BILLING";

        /// <summary>User already has an active subscription in the same billing family</summary>
        public const string ACTIVE_SUBSCRIPTION_EXISTS = "ACTIVE_SUBSCRIPTION_EXISTS";

        /// <summary>Another checkout is currently being started for this billing family</summary>
        public const string CHECKOUT_IN_PROGRESS = "CHECKOUT_IN_PROGRESS";

        public const string INSUFFICIENT_STAR_NAMING_CREDITS = "INSUFFICIENT_STAR_NAMING_CREDITS";
        public const string STAR_ALREADY_CLAIMED = "STAR_ALREADY_CLAIMED";
        public const string STAR_NAME_ALREADY_EXISTS = "STAR_NAME_ALREADY_EXISTS";
        public const string STAR_NOT_FOUND = "STAR_NOT_FOUND";
        public const string INVALID_STAR_NAME = "INVALID_STAR_NAME";
        public const string INVALID_STAR_NAMING_REQUEST = "INVALID_STAR_NAMING_REQUEST";
        public const string STAR_NAMING_GALAXY_CLOSED = "STAR_NAMING_GALAXY_CLOSED";
        public const string SYSTEM_BUSY = "SYSTEM_BUSY";
        #endregion

        #region Confirmation Codes
        public const string YES = "Y";
        public const string NO = "N";
        #endregion
    }
}
