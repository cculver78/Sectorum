using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Sectorum.Util;

namespace Sectorum
{
    public class CommandArgs
    {
        public String args = "";
        public string[] arr;

        public String string0 = null;
        public String string1 = null;
        public String string2 = null;
        public String string3 = null;
        public String string4 = null;
        public String string5 = null;
        public String string6 = null;
        public String string7 = null;
        public String string8 = null;
        public String string9 = null;

        public int int0 = 0;
        public int int1 = 0;
        public int int2 = 0;
        public int int3 = 0;
        public int int4 = 0;
        public int int5 = 0;
        public int int6 = 0;
        public int int7 = 0;
        public int int8 = 0;
        public int int9 = 0;

        public long long0 = 0;
        public long long1 = 0;
        public long long2 = 0;
        public long long3 = 0;
        public long long4 = 0;
        public long long5 = 0;
        public long long6 = 0;
        public long long7 = 0;
        public long long8 = 0;
        public long long9 = 0;

        public Services.RequestIdentity Identity { get; set; }

        public CommandArgs(String a, Services.RequestIdentity identity = null)
        {
            this.Identity = identity;
            this.args = a;

            if (args != null)
            {
                arr = new string[] { };

                if (args != null)
                {
                    if (args.Contains('¦'))
                    {
                        arr = args.Split('¦');
                    }
                    else
                    {
                        arr = args.Split('|');
                    }

                    if (arr.Length >= 1)
                    {
                        string0 = arr[0];
                        int.TryParse(arr[0], out int0);
                        long.TryParse(arr[0], out long0);
                    }

                    if (arr.Length >= 2)
                    {
                        string1 = arr[1];
                        int.TryParse(arr[1], out int1);
                        long.TryParse(arr[1], out long1);
                    }

                    if (arr.Length >= 3)
                    {
                        string2 = arr[2];
                        int.TryParse(arr[2], out int2);
                        long.TryParse(arr[2], out long2);
                    }

                    if (arr.Length >= 4)
                    {
                        string3 = arr[3];
                        int.TryParse(arr[3], out int3);
                        long.TryParse(arr[3], out long3);
                    }

                    if (arr.Length >= 5)
                    {
                        string4 = arr[4];
                        int.TryParse(arr[4], out int4);
                        long.TryParse(arr[4], out long4);
                    }

                    if (arr.Length >= 6)
                    {
                        string5 = arr[5];
                        int.TryParse(arr[5], out int5);
                        long.TryParse(arr[5], out long5);
                    }

                    if (arr.Length >= 7)
                    {
                        string6 = arr[6];
                        int.TryParse(arr[6], out int6);
                        long.TryParse(arr[6], out long6);
                    }

                    if (arr.Length >= 8)
                    {
                        string7 = arr[7];
                        int.TryParse(arr[7], out int7);
                        long.TryParse(arr[7], out long7);
                    }

                    if (arr.Length >= 9)
                    {
                        string8 = arr[8];
                        int.TryParse(arr[8], out int8);
                        long.TryParse(arr[8], out long8);
                    }

                    if (arr.Length >= 10)
                    {
                        string9 = arr[9];
                        int.TryParse(arr[9], out int9);
                        long.TryParse(arr[9], out long9);
                    }
                }
            }
        }

        /// <summary>
        /// Validates a user ID at the specified index.
        /// </summary>
        public bool ValidateUserId(int index, out string errorMessage)
        {
            int value = 0;
            switch (index)
            {
                case 0: value = int0; break;
                case 1: value = int1; break;
                case 2: value = int2; break;
                case 3: value = int3; break;
                case 4: value = int4; break;
                case 5: value = int5; break;
                case 6: value = int6; break;
                case 7: value = int7; break;
                case 8: value = int8; break;
                case 9: value = int9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidateUserId(value, out errorMessage);
        }

        /// <summary>
        /// Validates a sector number at the specified index.
        /// </summary>
        public bool ValidateSectorNumber(int index, out string errorMessage)
        {
            int value = 0;
            switch (index)
            {
                case 0: value = int0; break;
                case 1: value = int1; break;
                case 2: value = int2; break;
                case 3: value = int3; break;
                case 4: value = int4; break;
                case 5: value = int5; break;
                case 6: value = int6; break;
                case 7: value = int7; break;
                case 8: value = int8; break;
                case 9: value = int9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidateSectorNumber(value, out errorMessage);
        }

        /// <summary>
        /// Validates a ship ID at the specified index.
        /// </summary>
        public bool ValidateShipId(int index, out string errorMessage)
        {
            int value = 0;
            switch (index)
            {
                case 0: value = int0; break;
                case 1: value = int1; break;
                case 2: value = int2; break;
                case 3: value = int3; break;
                case 4: value = int4; break;
                case 5: value = int5; break;
                case 6: value = int6; break;
                case 7: value = int7; break;
                case 8: value = int8; break;
                case 9: value = int9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidateShipId(value, out errorMessage);
        }

        /// <summary>
        /// Validates a galaxy ID at the specified index (long version).
        /// </summary>
        public bool ValidateGalaxyId(int index, out string errorMessage)
        {
            long value = 0;
            switch (index)
            {
                case 0: value = long0; break;
                case 1: value = long1; break;
                case 2: value = long2; break;
                case 3: value = long3; break;
                case 4: value = long4; break;
                case 5: value = long5; break;
                case 6: value = long6; break;
                case 7: value = long7; break;
                case 8: value = long8; break;
                case 9: value = long9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidateGalaxyId((int)value, out errorMessage);
        }

        /// <summary>
        /// Validates a player ID at the specified index (long version).
        /// </summary>
        public bool ValidatePlayerId(int index, out string errorMessage)
        {
            long value = 0;
            switch (index)
            {
                case 0: value = long0; break;
                case 1: value = long1; break;
                case 2: value = long2; break;
                case 3: value = long3; break;
                case 4: value = long4; break;
                case 5: value = long5; break;
                case 6: value = long6; break;
                case 7: value = long7; break;
                case 8: value = long8; break;
                case 9: value = long9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidatePlayerId((int)value, out errorMessage);
        }

        /// <summary>
        /// Validates a planet ID at the specified index (long version).
        /// </summary>
        public bool ValidatePlanetId(int index, out string errorMessage)
        {
            long value = 0;
            switch (index)
            {
                case 0: value = long0; break;
                case 1: value = long1; break;
                case 2: value = long2; break;
                case 3: value = long3; break;
                case 4: value = long4; break;
                case 5: value = long5; break;
                case 6: value = long6; break;
                case 7: value = long7; break;
                case 8: value = long8; break;
                case 9: value = long9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidatePlanetId((int)value, out errorMessage);
        }

        /// <summary>
        /// Validates a port ID at the specified index (long version).
        /// </summary>
        public bool ValidatePortId(int index, out string errorMessage)
        {
            long value = 0;
            switch (index)
            {
                case 0: value = long0; break;
                case 1: value = long1; break;
                case 2: value = long2; break;
                case 3: value = long3; break;
                case 4: value = long4; break;
                case 5: value = long5; break;
                case 6: value = long6; break;
                case 7: value = long7; break;
                case 8: value = long8; break;
                case 9: value = long9; break;
                default:
                    errorMessage = "Invalid index";
                    return false;
            }
            return InputValidator.ValidatePortId((int)value, out errorMessage);
        }
    }
}