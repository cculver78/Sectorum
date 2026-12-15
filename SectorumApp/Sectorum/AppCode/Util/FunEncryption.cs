using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Web;

namespace Sectorum.Util
{
    public class FunEncryption
    {
        public static int GetFunEncryptKey(String seed)
        {
            int key = 0;

            // note: we were going to get fancier  here with different odd/even values, but for now, we just want to leave it simple
            for (int i = 0; i < seed.Length; i++)
            {
                if (i % 2 == 0)
                {
                    key += 1;
                }
                else
                {
                    key += i;
                }
            }
            return key;
        }

        public static String DoFunEncrypt(String data, String seed, String specialsOverride = "")
        {
            String encStr = "";

            int key = GetFunEncryptKey(seed);

            Random rnd = new Random();

            String specials = specialsOverride != "" ? specialsOverride : "%";
            // '._%*!@^#|';

            encStr += StringUtil.ReverseString(key.ToString());

            // rnd char
            encStr += specials[rnd.Next(specials.Length)];

            //CHAR1CHAR2CHARVALUE

            for (int i = 0; i < data.Length; i++)
            {
                int c = Convert.ToUInt16(data[i]);

                c += key;

                String cStr = c.ToString();

                if (i % 2 == 0)
                {
                    // char count is c2 - c1
                    int c2 = rnd.Next(5) + 5;
                    int c1 = c2 - cStr.Length;

                    encStr += c1.ToString() + c2.ToString() + cStr;
                }
                else
                {
                    // char count is c1 - c2
                    int c1 = rnd.Next(5) + 5;
                    int c2 = c1 - cStr.Length;

                    encStr += c1.ToString() + c2.ToString() + cStr;
                }

                // rnd char
                int rndc = rnd.Next(100);
                if (rndc < 40)
                {
                    encStr += specials[rnd.Next(specials.Length)];
                }
            }

            return encStr;
        }

        public static String DoFunDecrypt(String data)
        {
            try
            {
            String decStr = "";

            if (String.IsNullOrEmpty(data))
            {
                return decStr;
            }

            String specials = "._%*!@^#|";

            int lowestKeyIdx = 999999;

            for (int i = 0; i < specials.Length; i++)
            {
                String s = specials.Substring(i, 1);

                int sidx = data.IndexOf(s);

                if (sidx != -1 && sidx < lowestKeyIdx)
                {
                    lowestKeyIdx = sidx;
                }
            }

            if (lowestKeyIdx == 999999 || lowestKeyIdx >= data.Length)
            {
                return decStr;
            }

            String reversedKey = data.Substring(0, lowestKeyIdx);
            String keyStr = StringUtil.ReverseString(reversedKey);

            int key = int.Parse(keyStr);

            data = data.Substring(lowestKeyIdx + 1);

            for (int i = 0; i < specials.Length; i++)
            {
                String s = specials.Substring(i, 1);

                data = data.Replace(s, "");
            }

            // now we have data string with sequences c1c2ch

            int currPos = 0;
            bool c2bigger = true;

            do
            {
                int c1 = int.Parse(data.Substring(currPos, 1));
                int c2 = int.Parse(data.Substring(currPos + 1, 1));

                int len = c2bigger ? c2 - c1 : c1 - c2;

                String charCodeStr = data.Substring(currPos + 2, len);

                int rawCode = int.Parse(charCodeStr);
                int letterCode = rawCode - key;

                decStr += char.ConvertFromUtf32(letterCode);

                currPos = currPos + 2 + len;

                if (currPos >= data.Length)
                {
                    break;
                }

                c2bigger = !c2bigger;
            } while (currPos >= 0);

            return decStr;
            }
            catch
            {
                return "";
            }
        }
    }
}