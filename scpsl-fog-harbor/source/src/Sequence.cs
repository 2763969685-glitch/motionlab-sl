using System;
using System.Globalization;
using static System.Math;

namespace TandemEntry;

// 《雾港》边缘字幕。所有位置都由镜头的绝对时间求出，掉帧后可直接跳到当前拍。
// 标识与校准线在上，侧栏给出当前镜头数据。下方给口令与点名留出独立区域。
internal static class Sequence
{
    internal const double Duration = 21.5;
    internal static readonly string[] CodeNames = { "北辰", "潮汐", "拾陆", "远山" };
    private const string Snow = "EFF7FF", Blue = "81C7FF", Ice = "BDDFFF";
    private const string Red = "FF7250", Green = "7EF9C4";
    private const string Callsign = "EPSILON  /  11";
    private const int Mid = 960, Left = 112, Right = 1808;
    private static double Unit(double t) => Max(0, Min(1, t));
    private static double Ease(double t, double a, double b)
    {
        double u = Unit((t - a) / (b - a));
        return u * u * (3 - 2 * u);
    }

    private static double Push(double t, double a, double b)
    {
        double u = Unit((t - a) / (b - a));
        return u * u * u * (u * (u * 6 - 15) + 10);
    }

    private static double Reveal(double t, double start)
    {
        double p = Unit((t - start) / .42);
        return 1 - (1 - p) * (1 - p) * (1 - p);
    }

    internal static void Draw(Canvas c, double t, string[] names, bool pulse, bool minimal = false)
    {
        c.Begin();
        if (!(t >= 0 && t < Duration)) return;
        if (t < 3) Approach(c, t, minimal);
        else if (t < 7.9) Ramp(c, t, minimal, pulse);
        else if (t < 14.37) Muster(c, t, minimal, pulse);
        else if (t < 18.36) Roster(c, t, names, minimal, pulse);
        else Harbor(c, t, minimal);
    }

    // 两个半尺随焦距一起收拢。停顿期间标线不漂移。
    private static void Reticle(Canvas c, string title, double half, double a, string tint, bool minimal)
    {
        c.Text(Mid, 112, 27, title, Snow, a);
        if (minimal) return;
        for (int s = -1; s <= 1; s += 2)
        {
            c.Text(Mid + s * half, 110, 33, s < 0 ? "[" : "]", tint, a);
            double span = 58 + (half - 136) * .32;
            c.Band(Mid + s * (half + 24 + span * .5), 112, span, 4, tint, .8 * a);
        }
    }

    private static void Side(Canvas c, bool right, string label, string value, string tint, double a, bool minimal)
    {
        int x = right ? Right : Left;
        string align = right ? "right" : "left";
        double slide = minimal ? 0 : (1 - a) * 12;
        if (!minimal) c.Text(x, 183 + slide, 23, label, tint, a, align);
        c.Text(x, 226 + slide, 34, value, Snow, a, align);
    }

    private static void Caption(Canvas c, string text, string tint, double a, bool minimal, double lockIn = 1)
    {
        double y = 906 + (minimal ? 0 : 14 * (1 - a));
        c.Text(Mid, y, 39, text, Snow, a);
        if (minimal) return;
        double gap = 164 + 48 * (1 - lockIn);
        c.Text(Mid - gap, y - 3, 45, "[", tint, a);
        c.Text(Mid + gap, y - 3, 45, "]", tint, a);
    }

    // 仅短暂解码频道名，保持口令和玩家自己的昵称一眼可读。
    private static string Decode(double t)
    {
        if (t >= .48) return Callsign;
        const string alphabet = "AX39K2N6V4P8U7S5";
        char[] text = Callsign.ToCharArray();
        int frame = (int)(t * 12);
        for (int i = (int)(t / .48 * text.Length); i < text.Length; i++)
            if (char.IsLetterOrDigit(text[i]))
                text[i] = alphabet[(i * 7 + frame * 5) % alphabet.Length];
        return new string(text);
    }

    private static void Approach(Canvas c, double t, bool minimal)
    {
        double first = Push(t, .93, 1.32), second = Push(t, 1.82, 2.34);
        double close = Ease(t, 2.68, 2.97), a = 1 - close;
        double entry = Ease(t, 0, .48);
        double range = 111 * Exp(-.325 * entry - 1.023 * first - 1.299 * second - 2.97 * close);
        double half = 272 - 40 * entry - 47 * first - 37 * second - 8 * close;
        Reticle(c, minimal ? Callsign : Decode(t), half, (.22 + .78 * entry) * a, Blue, minimal);
        Side(c, false, "SITE-02  /  04:17", "海岸线以北", Blue, Reveal(t, .09) * a, minimal);
        if (!minimal)
            Side(c, true, "RANGE   /   M", Round(range).ToString("000", CultureInfo.InvariantCulture),
                Blue, Reveal(t, .17) * a, false);
        Caption(c, "九  尾  狐", Blue, Reveal(t, .26) * a, minimal, Ease(t, .26, .88));
    }

    private static void Ramp(Canvas c, double t, bool minimal, bool pulse)
    {
        double door = Ease(t, 4.66, 7.37);
        double a = Reveal(t, 3.10) * (1 - Ease(t, 7.65, 7.9));
        double lamp = pulse && !minimal ? .83 + .17 * Cos((t - 3.2) * 5) : 1;
        string accent = t < 4.66 ? Red : Blue;
        Reticle(c, Callsign, 148 + 70 * door, a, Blue, minimal);
        Side(c, false, "FLIGHT  /  04", "运输机后舱", Blue, a * Reveal(t, 3.25), minimal);
        if (!minimal)
            Side(c, true, "RAMP   /   OPEN", Round(door * 100).ToString("0", CultureInfo.InvariantCulture) + " %",
                accent, a * Reveal(t, 3.41), false);
        double change = Ease(Abs(t - 4.66), 0, .20);
        Caption(c, t < 4.66 ? "等  待  信  号" : "舱  门  开  启", accent,
            a * change * Reveal(t, 3.39), minimal, Ease(t, 3.39, 3.92));
        if (!minimal)
        {
            double progress = 244 * door;
            c.Band(Mid, 955, 244, 5, Ice, .30 * a);
            c.Band(Mid - 122 + progress * .5, 955, Max(6, progress), 5, accent, a * lamp);
        }
    }

    private static void Muster(Canvas c, double t, bool minimal, bool pulse)
    {
        double a = Reveal(t, 7.90) * (1 - Ease(t, 14.09, 14.37));
        bool go = t >= 12.68;
        string signal = go ? Green : Red;
        double lamp = pulse && !minimal && !go ? .81 + .19 * Cos((t - 7.9) * 5.4) : 1;
        int count = t < 8.87 ? 1 : t < 10.78 ? 2 : t < 11.82 ? 3 : 4;
        Reticle(c, Callsign, 148 + 48 * (1 - Ease(t, 7.9, 8.40)), a, go ? Green : Blue, minimal);
        Side(c, false, "NTF  /  CAPTAIN", "九尾狐指挥官", Blue, a * Reveal(t, 8.03), minimal);
        if (!minimal)
        {
            double b = a * Reveal(t, 8.16);
            Side(c, true, "COMMS  /  LINK", $"0{count}   /   04", go ? Green : Blue, b, false);
            for (int i = 0; i < 4; i++)
                c.Band(Right - 14 - (3 - i) * 35, 264, 28, 6, go ? Green : Blue, b * (i < count ? 1 : .28));
        }
        // 跟到肩部时让出胸章和手势。两侧保留链路，绿灯亮起时才重新给口令。
        double voice = a * (go ? Reveal(t, 12.68) : Reveal(t, 8.12) * (1 - Ease(t, 9.42, 9.86)));
        Caption(c, go ? "全  员  就  位" : "小  队  集  结", signal, voice, minimal,
            go ? Ease(t, 12.68, 13.06) : Ease(t, 8.12, 8.57));
        if (!minimal)
            c.Text(Mid, 961, 22, go ? "G R E E N    L I G H T" : "S T A N D   B Y", signal, lamp * voice);
    }

    private static void Roster(Canvas c, double t, string[] names, bool minimal, bool pulse)
    {
        double pull = Push(t, 17.55, 18.36);
        double a = Reveal(t, 14.37) * (1 - Ease(t, 17.72, 18.36));
        if (pulse && !minimal && t > 17.75)
        {
            double flash = .85 * Sin(PI * Unit((t - 17.75) / .61));
            for (int s = -1; s <= 1; s += 2)
                c.Band(Mid + s * (120 + 560 * pull), 945, 65 + 140 * pull, 5, Ice, flash);
        }
        Reticle(c, "E-11   /   九尾狐", 154 + 138 * pull, a, Green, minimal);
        for (int i = 0; i < 4; i++)
        {
            string name = names[i];
            double p = Reveal(t, 14.46 + i * .21);
            double show = p * (1 - Ease(t, 17.55, 17.96));
            double x = Mid + (i - 1.5) * 332 * (minimal ? 1 : 1 - .17 * pull);
            double y = 905 + (minimal ? 0 : 17 * (1 - p));
            double em = 0;
            foreach (char ch in name) em += ch < 128 && ch != 'W' && ch != 'M' ? .77 : 1;
            double size = Min(44, Floor(252 / Max(1, em)));
            c.Text(x, y, size, name, Snow, show);
            if (minimal) continue;
            c.Text(x, y - 54, 23, $"0{i + 1}  /  CAPT.", Ice, show);
            double span = 108 * p;
            c.Band(x, y + 40, span, 5, Green, show);
        }
    }

    private static void Harbor(Canvas c, double t, bool minimal)
    {
        // 标题由影片书法层绘制，HUD 只保留低位的航路注记。
        double a = Ease(t, 18.55, 19.18) * (1 - Ease(t, 20.89, Duration));
        c.Text(Left, 918, 32, "雾   港", Snow, a, "left");
        if (minimal) return;
        c.Text(Left, 873, 21, "DESTINATION", Ice, a, "left");
        c.Text(Right, 873, 21, Callsign, Ice, a, "right");
        c.Text(Right, 918, 32, "全员抵达", Snow, a, "right");
    }
}
