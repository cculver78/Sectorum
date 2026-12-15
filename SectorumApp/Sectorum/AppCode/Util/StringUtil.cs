using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Sectorum.Util
{
    public class StringUtil
    {
        public static string StrongEscape(string str, bool escapeSpaces = true) {
            if (!string.IsNullOrWhiteSpace(str))
            {
                String strNew = "";

                for (int i = 0; i < str.Length; i++)
                {
                    int c = ((char)str[i]);

                    if ((c >= 48 && c <= 57) || (c >= 65 && c <= 90) || (c >= 97 && c <= 122) || (c == 32 && !escapeSpaces))
                    {
                        strNew += str.Substring(i, 1);
                    }
                    else
                    {
                        // stands for strong-escape-start and strong-escape-end
                        strNew += "S__" + c + "__E";
                    }
                }

                return strNew;
            }

            return str;
        }

        public static string UndoStrongEscape(string str) {
            if (!string.IsNullOrWhiteSpace(str))
            {
                return System.Text.RegularExpressions.Regex.Replace(str, @"S__(\d+)__E", m =>
                {
                    if (int.TryParse(m.Groups[1].Value, out int code))
                    {
                        return ((char)code).ToString();
                    }
                    return m.Value;
                });
            }

            return str;
        }

        public static String FormatVariableNameForDisplay(String varName)
        {
            if (string.IsNullOrEmpty(varName))
            {
                return varName;
            }

            var sb = new System.Text.StringBuilder(varName.Length + 4);

            for (int i = 0; i < varName.Length; i++)
            {
                char c = varName[i];

                if (i == 0 || char.IsUpper(c))
                {
                    if (i > 0)
                    {
                        sb.Append(' ');
                    }
                    sb.Append(char.ToUpper(c));
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        public static string ReverseString(String input)
        {
            var inputArray = input.ToCharArray();
            Array.Reverse(inputArray);
            return new string(inputArray);
        }
    }
}