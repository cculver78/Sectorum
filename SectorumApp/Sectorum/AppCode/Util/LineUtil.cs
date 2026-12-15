using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Web;

namespace Sectorum.Util
{
    public class LineUtil
    {
        public static bool IsLeft(Point a, Point b, Point c)
        {
            double side = GetLineSideForPoint(a, b, c);

            return side < 0;
        }

        public static bool IsRight(Point a, Point b, Point c)
        {
            double side = GetLineSideForPoint(a, b, c);

            return side > 0;
        }

        public static bool IsOnLine(Point a, Point b, Point c)
        {
            double side = GetLineSideForPoint(a, b, c);

            return side == 0;

        }

        public static double GetLineSideForPoint(Point a, Point b, Point c)
        {
            double side = ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));

            return side;
        }

        public static bool DoLinesIntersect(Point p0, Point p1, Point p2, Point p3)
        {
            double l1Key = ((p0.Y * 1000000) + p0.X) + ((p1.Y * 1000000) + p1.X);
            double l2Key = ((p2.Y * 1000000) + p2.X) + ((p3.Y * 1000000) + p3.X);

            if (l1Key == l2Key)
            {
                return true;
            }

            Vector2 line1point1 = new Vector2((float)p0.X, (float)p0.Y);
            Vector2 line1point2 = new Vector2((float)p1.X, (float)p1.Y);

            Vector2 line2point1 = new Vector2((float)p2.X, (float)p2.Y);
            Vector2 line2point2 = new Vector2((float)p3.X, (float)p3.Y);

            Vector2 a = line1point2 - line1point1;
            Vector2 b = line2point1 - line2point2;
            Vector2 c = line1point1 - line2point1;

            float alphaNumerator = b.Y * c.X - b.X * c.Y;
            float betaNumerator = a.X * c.Y - a.Y * c.X;
            float denominator = a.Y * b.X - a.X * b.Y;

            if (denominator == 0)
            {
                return false;
            }
            else if (denominator > 0)
            {
                if (alphaNumerator < 0 || alphaNumerator > denominator || betaNumerator < 0 || betaNumerator > denominator)
                {
                    return false;
                }
            }
            else if (alphaNumerator > 0 || alphaNumerator < denominator || betaNumerator > 0 || betaNumerator < denominator)
            {
                return false;
            }

            return true;
        }
    }
}