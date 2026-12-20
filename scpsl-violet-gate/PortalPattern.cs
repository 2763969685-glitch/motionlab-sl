using System;
using System.Text;

namespace VioletGate
{
    // No Unity dependencies. The preview and the plugin use the same pattern.
    public static class PortalPattern
    {
        public const int Width = 72, Height = 88, Steps = 24;
        public const float FrameSeconds = 0.1f;

        // A wide bright ribbon, a fine secondary ripple and a dark violet trough.
        public static readonly string[] Palette = {
            "FFFFFF", "FFF9FF", "FFE5FC", "FFB4F8", "FF75F7", "FF39F1",
            "FF11EC", "F009FF", "D100FF", "B814FF", "ED4FFF", "FFBCFF",
            "FF69FF", "D02BFF", "A614FF", "8F0CFF", "9F2AFF", "D698FF",
            "C34FFF", "F628FF", "FF4AE4", "FF96EA", "FFD6F5", "FFF8FC"
        };

        public static int Phase(int column, int row)
        {
            double x = (2 * column + 1 - Width) / (double)Width;
            double y = (Height - 2 * row - 1) / (double)Width;
            double radius = Math.Sqrt(x*x + y*y);
            double angle = Math.Atan2(y, x);
            double ripple = 0.048 * Math.Sin(8*x + 3*y + Math.Sin(11*y))
                          + 0.034 * Math.Sin(12*y - 5*x)
                          + 0.017 * Math.Cos(26*x - 19*y) * Math.Sin(23*y);
            double phase = angle / (2 * Math.PI) + 1.24 * radius
                         + Math.Min(1, radius * 2.5) * ripple;
            return (int)Math.Floor((phase - Math.Floor(phase)) * Steps);
        }

        public static string ColorTag(int slot, int frame)
        {
            return "<#" + Palette[(slot + frame) % Steps] + ">\u2588";
        }

        public static string Format(bool reverse)
        {
            var text = new StringBuilder("<align=center><size=0.01>", Width * Height * 4);
            // LabAPI 1.1.7 uses Misc.FormatAvailable, which replaces the matches
            // in encounter order. Keep the lookup keys subpixel before the grid.
            for (int k = 0; k < Steps; k++)
                text.Append('{').Append(k).Append('}');
            text.Append("</size><size=1><line-height=0.92em><mspace=0.5em>");
            for (int y = 0; y < Height; y++)
            {
                if (y > 0) text.Append('\n');
                int previous = -1;
                for (int x = 0; x < Width; x++)
                {
                    int slot = Phase(reverse ? Width - x - 1 : x, y);
                    if (slot != previous) text.Append('{').Append(slot).Append('}');
                    else text.Append('\u2588');
                    previous = slot;
                }
            }
            return text.Append("</mspace></line-height></size></align>").ToString();
        }
    }
}
