using System;
using System.Collections.Generic;
using System.Web;

namespace Sectorum.Util
{
    public class ListUtil
    {
        /// <summary>
        /// Uniform random permutation (Fisher–Yates). Prefer this over OrderBy(rnd.Next()), which ties often
        /// and can leave chunks of the original order intact—bad for galaxy/port placement scatter.
        /// </summary>
        public static List<T> Shuffle<T>(List<T> list, Random rnd)
        {
            if (rnd == null)
            {
                rnd = new Random();
            }

            List<T> arr = new List<T>(list);
            for (int i = arr.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                T tmp = arr[i];
                arr[i] = arr[j];
                arr[j] = tmp;
            }

            return arr;
        }
    }
}