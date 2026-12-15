using System;
using System.Text.RegularExpressions;

namespace Sectorum.Util
{
    /// <summary>
    /// Provides comprehensive input validation for all server endpoints.
    /// Validates input length, format, and ranges to prevent security issues and data corruption.
    /// </summary>
    public static class InputValidator
    {
        // String length constraints
        private const int MAX_LOGIN_ID_LENGTH = 50;
        private const int MAX_PASSWORD_LENGTH = 100;
        private const int MAX_EMAIL_LENGTH = 255;
        private const int MAX_SECURITY_QUESTION_LENGTH = 500;
        private const int MAX_SECURITY_ANSWER_LENGTH = 500;
        private const int MAX_SEED_LENGTH = 100;
        private const int MAX_GUID_LENGTH = 100;
        private const int MAX_COMMAND_TYPE_LENGTH = 100;
        private const int MAX_COMMAND_ARGS_LENGTH = 50000;
        private const int MAX_SHIP_NAME_LENGTH = 100;
        private const int MAX_PLAYER_NAME_LENGTH = 100;
        private const int MAX_MESSAGE_LENGTH = 10000;
        private const int MAX_APP_SOURCE_LENGTH = 100;

        // Numeric range constraints
        private const int MIN_USER_ID = 1;
        private const int MAX_USER_ID = 2000000000;
        private const int MIN_SECTOR_NUMBER = 0;
        private const int MAX_SECTOR_NUMBER = 2000000000;
        private const int MIN_SHIP_ID = 0;
        private const int MAX_SHIP_ID = 2000000000;
        private const int MIN_GALAXY_ID = 0;
        private const int MAX_GALAXY_ID = 2000000000;
        private const int MIN_PLAYER_ID = 0;
        private const int MAX_PLAYER_ID = 2000000000;
        private const int MIN_PLANET_ID = 0;
        private const int MAX_PLANET_ID = 2000000000;
        private const int MIN_PORT_ID = 0;
        private const int MAX_PORT_ID = 2000000000;

        // Regex patterns
        private static readonly Regex EmailRegex = new Regex(
            @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$",
            RegexOptions.Compiled
        );

        private static readonly Regex GuidRegex = new Regex(
            @"^[a-fA-F0-9]{32}$",
            RegexOptions.Compiled
        );

        private static readonly Regex AlphanumericRegex = new Regex(
            @"^[a-zA-Z0-9_-]+$",
            RegexOptions.Compiled
        );

        private static readonly Regex StarNameCharactersRegex = new Regex(
            @"^[\p{L}\p{N}][\p{L}\p{N} .:'’\-]*[\p{L}\p{N}]$",
            RegexOptions.Compiled
        );

        private static readonly Regex ReservedStarNameRegex = new Regex(
            @"^(?:Sector\s+\d+|(?:Warp|Jump|Route|Go\s+to)\s+\d+|\[(?:Admin|System|Notice|Alert)\]|Warning\s*:|(?:Stardock|Terra)$)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

        /// <summary>
        /// Validates a login ID.
        /// </summary>
        public static bool ValidateLoginId(string loginId, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(loginId))
            {
                errorMessage = "Login ID cannot be empty";
                return false;
            }

            if (loginId.Length > MAX_LOGIN_ID_LENGTH)
            {
                errorMessage = $"Login ID cannot exceed {MAX_LOGIN_ID_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a password.
        /// </summary>
        public static bool ValidatePassword(string password, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                errorMessage = "Password cannot be empty";
                return false;
            }

            if (password.Length > MAX_PASSWORD_LENGTH)
            {
                errorMessage = $"Password cannot exceed {MAX_PASSWORD_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates an email address.
        /// </summary>
        public static bool ValidateEmail(string email, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                errorMessage = null; // Email is optional in many contexts
                return true;
            }

            if (email.Length > MAX_EMAIL_LENGTH)
            {
                errorMessage = $"Email cannot exceed {MAX_EMAIL_LENGTH} characters";
                return false;
            }

            if (!EmailRegex.IsMatch(email))
            {
                errorMessage = "Invalid email format";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a session GUID.
        /// </summary>
        public static bool ValidateGuid(string guid, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(guid))
            {
                errorMessage = "GUID cannot be empty";
                return false;
            }

            if (guid.Length > MAX_GUID_LENGTH)
            {
                errorMessage = $"GUID cannot exceed {MAX_GUID_LENGTH} characters";
                return false;
            }

            if (!GuidRegex.IsMatch(guid))
            {
                errorMessage = "Invalid GUID format";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a user ID.
        /// </summary>
        public static bool ValidateUserId(int userId, out string errorMessage)
        {
            if (userId < MIN_USER_ID || userId > MAX_USER_ID)
            {
                errorMessage = $"User ID must be between {MIN_USER_ID} and {MAX_USER_ID}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a sector number.
        /// </summary>
        public static bool ValidateSectorNumber(int sectorNumber, out string errorMessage)
        {
            if (sectorNumber < MIN_SECTOR_NUMBER || sectorNumber > MAX_SECTOR_NUMBER)
            {
                errorMessage = $"Sector number must be between {MIN_SECTOR_NUMBER} and {MAX_SECTOR_NUMBER}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a ship ID.
        /// </summary>
        public static bool ValidateShipId(int shipId, out string errorMessage)
        {
            if (shipId < MIN_SHIP_ID || shipId > MAX_SHIP_ID)
            {
                errorMessage = $"Ship ID must be between {MIN_SHIP_ID} and {MAX_SHIP_ID}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a galaxy ID.
        /// </summary>
        public static bool ValidateGalaxyId(int galaxyId, out string errorMessage)
        {
            if (galaxyId < MIN_GALAXY_ID || galaxyId > MAX_GALAXY_ID)
            {
                errorMessage = $"Galaxy ID must be between {MIN_GALAXY_ID} and {MAX_GALAXY_ID}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a player ID.
        /// </summary>
        public static bool ValidatePlayerId(int playerId, out string errorMessage)
        {
            if (playerId < MIN_PLAYER_ID || playerId > MAX_PLAYER_ID)
            {
                errorMessage = $"Player ID must be between {MIN_PLAYER_ID} and {MAX_PLAYER_ID}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a planet ID.
        /// </summary>
        public static bool ValidatePlanetId(int planetId, out string errorMessage)
        {
            if (planetId < MIN_PLANET_ID || planetId > MAX_PLANET_ID)
            {
                errorMessage = $"Planet ID must be between {MIN_PLANET_ID} and {MAX_PLANET_ID}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a port ID.
        /// </summary>
        public static bool ValidatePortId(int portId, out string errorMessage)
        {
            if (portId < MIN_PORT_ID || portId > MAX_PORT_ID)
            {
                errorMessage = $"Port ID must be between {MIN_PORT_ID} and {MAX_PORT_ID}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a ship name.
        /// </summary>
        public static bool ValidateShipName(string shipName, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(shipName))
            {
                errorMessage = "Ship name cannot be empty";
                return false;
            }

            if (shipName.Length > MAX_SHIP_NAME_LENGTH)
            {
                errorMessage = $"Ship name cannot exceed {MAX_SHIP_NAME_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a player name.
        /// </summary>
        public static bool ValidatePlayerName(string playerName, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(playerName))
            {
                errorMessage = "Player name cannot be empty";
                return false;
            }

            if (playerName.Length > MAX_PLAYER_NAME_LENGTH)
            {
                errorMessage = $"Player name cannot exceed {MAX_PLAYER_NAME_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a command type string.
        /// </summary>
        public static bool ValidateCommandType(string commandType, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(commandType))
            {
                errorMessage = "Command type cannot be empty";
                return false;
            }

            if (commandType.Length > MAX_COMMAND_TYPE_LENGTH)
            {
                errorMessage = $"Command type cannot exceed {MAX_COMMAND_TYPE_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates command arguments string.
        /// </summary>
        public static bool ValidateCommandArgs(string args, out string errorMessage)
        {
            if (args != null && args.Length > MAX_COMMAND_ARGS_LENGTH)
            {
                errorMessage = $"Command arguments cannot exceed {MAX_COMMAND_ARGS_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a message string.
        /// </summary>
        public static bool ValidateMessage(string message, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                errorMessage = "Message cannot be empty";
                return false;
            }

            if (message.Length > MAX_MESSAGE_LENGTH)
            {
                errorMessage = $"Message cannot exceed {MAX_MESSAGE_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates the App-Source header.
        /// </summary>
        public static bool ValidateAppSource(string appSource, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(appSource))
            {
                errorMessage = "App-Source header is required";
                return false;
            }

            if (appSource.Length > MAX_APP_SOURCE_LENGTH)
            {
                errorMessage = $"App-Source header cannot exceed {MAX_APP_SOURCE_LENGTH} characters";
                return false;
            }

            if (!appSource.Contains("TW v"))
            {
                errorMessage = "Invalid App-Source header format";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Parses the client source identifier from the App-Source header.
        /// Example: Extracts "SWARM" from "TW v1.0.0 P(SWARM)"
        /// </summary>
        public static string ParseClientSource(string appSource)
        {
            if (string.IsNullOrWhiteSpace(appSource)) return "";
            
            int pIndex = appSource.IndexOf("P(");
            if (pIndex >= 0)
            {
                int endPIndex = appSource.IndexOf(")", pIndex);
                if (endPIndex > pIndex)
                {
                    return appSource.Substring(pIndex + 2, endPIndex - pIndex - 2);
                }
            }
            return "";
        }

        /// <summary>
        /// Validates a security question.
        /// </summary>
        public static bool ValidateSecurityQuestion(string question, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                errorMessage = "Security question cannot be empty";
                return false;
            }

            if (question.Length > MAX_SECURITY_QUESTION_LENGTH)
            {
                errorMessage = $"Security question cannot exceed {MAX_SECURITY_QUESTION_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a security answer.
        /// </summary>
        public static bool ValidateSecurityAnswer(string answer, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(answer))
            {
                errorMessage = "Security answer cannot be empty";
                return false;
            }

            if (answer.Length > MAX_SECURITY_ANSWER_LENGTH)
            {
                errorMessage = $"Security answer cannot exceed {MAX_SECURITY_ANSWER_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a seed value.
        /// </summary>
        public static bool ValidateSeed(string seed, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(seed))
            {
                errorMessage = "Seed cannot be empty";
                return false;
            }

            if (seed.Length > MAX_SEED_LENGTH)
            {
                errorMessage = $"Seed cannot exceed {MAX_SEED_LENGTH} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a generic string with a maximum length.
        /// </summary>
        public static bool ValidateString(string value, int maxLength, string fieldName, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                errorMessage = $"{fieldName} cannot be empty";
                return false;
            }

            if (value.Length > maxLength)
            {
                errorMessage = $"{fieldName} cannot exceed {maxLength} characters";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates player-proposed decorative star names. Names are plain text,
        /// short enough for the persisted display field, and cannot impersonate
        /// navigation or system notices.
        /// </summary>
        public static bool ValidateStarName(string name, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                errorMessage = "Star name cannot be empty.";
                return false;
            }

            if (name.Length < 3 || name.Length > 32)
            {
                errorMessage = "Star name must be between 3 and 32 characters.";
                return false;
            }

            if (!String.Equals(name, name.Trim(), StringComparison.Ordinal)
                || name.Contains("  ")
                || !StarNameCharactersRegex.IsMatch(name))
            {
                errorMessage = "Star name contains unsupported characters or spacing.";
                return false;
            }

            if (ReservedStarNameRegex.IsMatch(name))
            {
                errorMessage = "Star name cannot look like a system notice or navigation instruction.";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates an integer is within a specified range.
        /// </summary>
        public static bool ValidateRange(int value, int min, int max, string fieldName, out string errorMessage)
        {
            if (value < min || value > max)
            {
                errorMessage = $"{fieldName} must be between {min} and {max}";
                return false;
            }

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// Validates a long is within a specified range.
        /// </summary>
        public static bool ValidateRange(long value, long min, long max, string fieldName, out string errorMessage)
        {
            if (value < min || value > max)
            {
                errorMessage = $"{fieldName} must be between {min} and {max}";
                return false;
            }

            errorMessage = null;
            return true;
        }
    }
}
