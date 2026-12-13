using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TandemEntry;

// 1920 × 1080 参考画布。X 是左、中或右锚点，Y 是行中线。
// 原生 Hint 与 HSM 共享内容和两侧安全边距。条形图层以中心定位。
internal readonly struct Row
{
    internal readonly int X, Y, H, Step;
    internal readonly string Rgb, Glyphs, Tmp, Align;
    internal readonly byte Alpha;
    internal Row(int x, int y, int h, int step, string rgb, byte alpha, string glyphs, string align)
    {
        X = x; Y = y; H = h; Step = step;
        Rgb = rgb; Alpha = alpha; Glyphs = glyphs; Align = align;
        string content = step == 0 ? glyphs : $"<mspace={step}px>{glyphs}</mspace>";
        string colored = $"<color=#{rgb}{alpha:X2}>{content}</color>";
        // 尾端的透明锚点防止 TMP 丢弃右边距。HSM 的左右槽均使用零 X 偏移。
        Tmp = align switch
        {
            "left" => $"<space={x}px>{colored}",
            "right" => colored + PadRight(1920 - x),
            _ => colored
        };
    }

    internal static string PadRight(int pixels) => $"<space={pixels}px><color=#00000000>.</color>";
}

internal sealed class Canvas
{
    internal readonly List<Row> Rows = new(20);
    private readonly StringBuilder builder = new(2600);
    private string? native;
    internal void Begin() { Rows.Clear(); native = null; }

    private void Add(double x, double y, double size, int step, string tint, double alpha, string glyphs, string align)
    {
        if (size < 1 || alpha < .004 || glyphs.Length == 0) return;
        native = null;
        Rows.Add(new Row((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(size), step,
            tint, (byte)Math.Round(255 * Math.Min(1, alpha)), glyphs, align));
    }

    internal void Text(double x, double y, double size, string text, string rgb, double a, string align = "center") =>
        Add(x, y, size, 0, rgb, a, text, align);

    internal void Band(double x, double y, double w, double h, string rgb, double a)
    {
        if (w < 1 || h < 1 || a < .004) return;
        // 整数像素间距，避免短横线在伸展过程中因取整反向跳动。
        int pitch = Math.Max(1, (int)Math.Floor(h * .66));
        int count = Math.Max(1, (int)Math.Round(w / pitch));
        Add(x, y, h, pitch, rgb, a, new string('█', count), "center");
    }

    internal string Native()
    {
        if (native != null) return native;
        if (Rows.Count == 0) return native = "";
        builder.Clear();
        builder.Append("<line-height=0>");
        foreach (var row in Rows)
        {
            var offset = (501.0 - row.Y - row.H * .34) / 30;
            builder.Append("<align=").Append(row.Align).Append("><voffset=")
                .Append(offset.ToString("0.00", CultureInfo.InvariantCulture))
                .Append("em><size=").Append(row.H).Append('>');
            // 居中行的留白有一半被 TMP 的居中运算抵消。
            int dx = row.Align == "center" ? (row.X - 960) * 2 : 0;
            if (dx > 0) builder.Append("<space=").Append(dx).Append("px>");
            builder.Append(row.Tmp);
            if (dx < 0) builder.Append(Row.PadRight(-dx));
            builder.Append("</size></voffset></align>\n");
        }
        return native = builder.Append("</line-height>").ToString();
    }
}
