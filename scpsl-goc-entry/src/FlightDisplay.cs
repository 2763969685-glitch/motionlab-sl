using UnityEngine;
using System.Text;

public sealed partial class GocLive
{
    static readonly string[] Tenets =
    {
        "生存    /    SURVIVAL", "隐藏    /    CONCEALMENT", "保护    /    PROTECTION",
        "消灭    /    DESTRUCTION", "教化    /    EDUCATION"
    };
    static readonly string[] Checklist = { "01   经纬网   GRID", "02   极地图   MAP", "03   使命   CODE", "04   星轨   STAR", "05   锁定   LOCK" };

    // Stateful TMP tag coalescer: keeps TMP color/size stack depth <= 2 while eliminating
    // redundant </size></color><#...><size=...> pairs across consecutive same-style rows.
    // Because SetStyle emits <size=S%> BEFORE <voffset>, all voffset em values are explicitly
    // compensated by (y * 100f / size) so TMP's m_currentFontSize * em equals 1.9 B's exact baseline!
    struct HudWriter
    {
        public readonly StringBuilder Sb;
        string col;
        int size;
        public HudWriter(int capacity) { Sb = new StringBuilder(capacity); col = null; size = -1; }

        public void SetStyle(string nextCol, int nextSize)
        {
            if (col != nextCol)
            {
                if (col != null) Sb.Append("</color>");
                Sb.Append('<').Append(nextCol).Append('>');
                col = nextCol;
            }
            if (size != nextSize)
            {
                if (size >= 0) Sb.Append("</size>");
                Sb.Append("<size=").Append(nextSize).Append("%>");
                size = nextSize;
            }
        }

        public void CloseStyle()
        {
            if (size >= 0) { Sb.Append("</size>"); size = -1; }
            if (col != null) { Sb.Append("</color>"); col = null; }
        }
    }

    static string Readout(float t, Vector3 eye)
    {
        const string clear = "#ECFAFF", cold = "#94DBFF", warm = "#FFC477", dim = "#5485A6", good = "#78FADD", zero = "#0000";
        var w = new HudWriter(1800);
        var hud = w.Sb;
        bool cabin = t >= CabinStart && t < GateStart;
        string U(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        void Pair(float y, string a, string b, string col, int size, float gap)
        {
            w.SetStyle(col, size);
            hud.Append("<voffset=").Append(U(y * 100f / size)).Append("em>").Append(a)
               .Append("<space=").Append(U(gap * 100f / size)).Append("em>").Append(b).Append('\n');
        }
        void Row(float y, string a, string b, string col, int size = 66, float gap = 22.6f)
        {
            if (cabin && y < 18 && y > 16) Pair(y - .081f, a, b, "#020912", size, gap);
            Pair(y, a, b, col, size, gap);
        }
        void Single(float y, string a, bool right, string col, int size, float gap)
        {
            string ghost = "<#0000>" + a + "</color>";
            Row(y, right ? ghost : a, right ? a : ghost, col, size, gap);
        }
        void Mid(float y, string a, string col, int size)
        {
            w.SetStyle(col, size);
            hud.Append("<voffset=").Append(U(y * 100f / size)).Append("em>").Append(a).Append('\n');
        }
        string Bar(int n, int max) => new string('|', n) + "<" + dim + ">" + new string('|', max - n) + "</color>";
        void Rails(float a, float b, bool landing)
        {
            w.SetStyle(cold, 55);
            for (int i = -4; i <= 4; i++)
            {
                if (i == 0) continue;
                float y = 8.04f + i * 1.092f;
                bool l = (i + Mathf.FloorToInt(a)) % 4 == 0, r = (i + Mathf.FloorToInt(b)) % 4 == 0;
                if (i % 4 == 0) hud.Append('<').Append(clear).Append('>');
                // Already compensated for 55% size: do not double-divide.
                hud.Append("<voffset=").Append(U(y / .55f)).Append("em>")
                   .Append(l ? "––|" : "–|").Append("<space=47.09em>")
                   .Append(r ? "|––" : "|–").Append('\n');
                if (i % 4 == 0) hud.Append("</color>");
            }
            Row(13.72f, landing ? "相对高度" : "真空速", landing ? "垂直速度" : "气压高度", cold, 69, 23.7f);
            Row(12.85f, landing ? "ALT M" : "KM / H", landing ? "V/S M/S" : "ALT M", clear, 56, 24.3f);
        }

        float u = t - Lead;
        bool seal = t >= SealStart && t < FlyStart;
        string center, sub, topL, topR, compass;
        if (t < SealStart)
        {
            int pct = Mathf.RoundToInt(100 * Ease(t, 0, 3.82f));
            topL = "GOC  /  RECON"; topR = "SITE–02  /  A";
            compass = "地表区域     +     SURFACE ZONE";
            Row(11.2f, "地形回波", "航线识别", cold);
            Row(9.7f, "LIDAR", "ROUTE", clear, 59);
            Row(8.04f, pct.ToString("000") + " %", pct < 95 ? "SEARCH" : "LOCK", warm, 85);
            Row(6.45f, Bar(Mathf.FloorToInt(.14f * pct), 14), pct < 95 ? "–  +  –" : "[   A   ]", good, 65);
            center = t < 1.26f ? "地形扫描    /    TERRAIN SCAN" : pct < 100 ? "航线扫描    /    PATH SCAN" : "航线锁定    /    ROUTE LOCKED";
            sub = "SITE–02     +     A 桥    /    BRIDGE A";
        }
        else if (seal && t >= SealStart + SealClear)
        {
            topL = "GOC  /  02"; topR = "SITE–02  /  A";
            compass = "航路接通    /    LINK ACTIVE      +      BRIDGE A";
            center = ""; sub = "";
        }
        else if (seal)
        {
            float v = t - SealStart; int n = SealPhase(v);
            topL = "GOC  /  02"; topR = "SITE–02  /  A";
            compass = "全球超自然联盟    /    GLOBAL OCCULT COALITION";
            Single(14.13f, "装配序列   /   ASSEMBLY", false, cold, 66, 20.85f);
            for (int j = 0; j < 5; j++)
            {
                string tag = n > j ? "  +" : n == j ? "  >" : "  –";
                Single(12.35f - j * 1.85f, Checklist[j] + tag, false, n > j ? good : n == j ? warm : dim, 64, 21.53f);
            }
            int k = Mathf.Clamp(Mathf.FloorToInt(v * 100 / SealLock), 0, 100);
            Single(8.65f, k.ToString("000"), true, clear, 123, 23.75f);
            Single(7.33f, "%", true, cold, 72, 25.36f);
            Single(3.55f, k < 100 ? "同步中" : "识别完成", true, k < 100 ? warm : good, 68, 23.68f);
            Single(2.58f, k < 100 ? "SYNC" : "VERIFIED", true, cold, 56, 23.81f);
            center = n < 5 ? SealLabels[n] : "GOC   急袭小组    /    STRIKE TEAM";
            Single(12.31f, "核心  CORE", true, cold, 60, 22.45f);
            if (n == 2)
            {
                int j = Mathf.Clamp((int)((v - wordStart) / wordPitch), 0, 4);
                sub = "0" + (j + 1) + "    /    " + Tenets[(j + 2) % 5];
            }
            else if (n == 3)
            {
                int j = Mathf.Clamp((int)((v - bladeStart) / bladePitch), 0, 4);
                sub = "0" + (j + 1) + "    /    05       " + Bar(j + 1, 5);
            }
            else if (n == 4)
            {
                sub = "星轨闭合    /    ALIGN";
            }
            else sub = n < 2 ? "联合国    /    UNITED NATIONS" : "A 桥    /    BRIDGE A";
        }
        else if (t >= FlyStart + 6.32f && t < FlyStart + 11.18f)
        {
            float v = t - FlyStart;
            int sync = Mathf.RoundToInt(100 * Ease(v, 6.4f, 9.83f));
            topL = "GOC  /  HOLO"; topR = "A  /  SITE–02";
            compass = "全息航迹     /     FLIGHT TRACK";
            Row(13.9f, "编队识别", "地面信标", cold, 69, 24);
            Row(12.74f, "AIRCRAFT", "BEACON", clear, 57, 24);
            Row(8.03f, "GOC–02", "A  /  01", warm, 74, 24);
            Row(3.72f, "航向  HDG", "数据同步", cold, 59, 24);
            Row(2.26f, Mathf.RoundToInt(319 + 33 * Ease(v, 1, 12.7f)) + "°", sync.ToString("000") + " %", clear, 74, 24);
            center = sync < 100 ? "航迹匹配    /    CORRELATE" : "视角接入    /    LINKED";
            sub = "A 桥    /    BRIDGE A     +     GOC";
        }
        else if (t < CabinStart)
        {
            float v = t - FlyStart;
            float mach = JetMach(v);
            int hdg = Mathf.RoundToInt(319 + 33 * Ease(v, 1, 12.7f));
            int speed = Mathf.RoundToInt(mach * 1188);
            int alt = Mathf.RoundToInt(3920 - 620 * Ease(v, .2f, 6) - 2690 * Ease(v, 5.28f, 16));
            topL = "GOC  /  VECTOR"; topR = "GATE A  /  01";
            compass = (hdg - 20) + "    " + (hdg - 10) + "    [ " + hdg + " ]    " + ((hdg + 10) % 360).ToString("000") + "    " + ((hdg + 20) % 360).ToString("000");
            Rails(speed / 45f, alt / 80f, false);
            Row(8.04f, "| " + speed + " >", "< " + alt.ToString("0000") + " |", clear, 81, 22.70f);
            Row(2.14f, "M " + mach.ToString("0.00"), "T–" + (Lead + launch[0] - t).ToString("00.0"), warm, 64, 23.4f);
            center = v < 4.15f ? "高速突入    /    INGRESS" : v < 5.58f ? "激波    /    SHOCK FRONT" : v < 11.68f ? "转向    /    BANK" : "抵近空降点    /    FINAL APPROACH";
            sub = "航向    /    HDG   " + hdg + "      +      SITE–02";
            if (v >= 14.23f) { center = "尾舱锁定    /    HATCH LOCK"; sub = "GOC–02     /     REAR ACCESS"; }
        }
        else if (u < 3.82f)
        {
            float vent = DeckVent(u);
            int speed = Mathf.RoundToInt(737 - 255 * Ease(u, -3, 3.82f));
            int alt = Mathf.RoundToInt(610 - 169 * Ease(u, -3, 3.82f));
            int course = Mathf.RoundToInt(352 + 7 * Ease(u, -2.66f, 2.08f));
            int power = Mathf.RoundToInt(DeckPower(u));
            int check = BayCheck(u);
            bool clearBay = vent > .995f;
            topL = "GOC–02  /  PILOT"; topR = "GOC  /  STRIKE";
            compass = "A 桥    /    BRIDGE A     +     " + (1.524f - 1.155f * Mathf.Clamp01((u + 3) / 6.82f)).ToString("0.00") + " KM";
            const float gap = 22.17f;
            Row(16.78f, "|  飞行导航  NAV", "气密监控  AIR  |", cold, 67, gap);
            Row(15.57f, "航向  " + course + "°", "舱压  " + (101.3f - 5.1f * vent).ToString("00.0"), clear, 60, gap);
            Row(14.49f, "空速 " + speed + " KM/H", "压差 " + (5.1f * (1 - vent)).ToString("0.0") + " kPa", clear, 59, gap);
            Row(13.41f, "高度  " + alt + " M", "尾舱  " + (clearBay ? "READY" : vent > 0 ? "VENT" : "SEALED"), clear, 59, gap);
            Row(12.32f, "INS  /  A", Bar((int)(vent * 12), 12), vent > 0 ? good : cold, 61, gap);
            Row(-1.04f, "|  双发推力  ENG", "投放联检  BAY  |", cold, 66, gap);
            Row(-2.17f, "L " + power + "%   R " + (power - 1) + "%", "01   02   03   04", clear, 60, gap);
            Row(-3.29f, Bar(power / 8, 12), Bar(check, 4) + "  0" + check + " / 04", good, 61, gap);
            Row(-4.42f, "自动驾驶  AP", "舱门  " + (clearBay ? "可开" : "闭锁"), clearBay ? good : warm, 60, gap);
            Mid(-.93f, "T–" + (launch[0] - u).ToString("0.0") + "     /     DROP", clearBay ? good : warm, 67);
            center = clearBay ? "投放许可    /    CLEARED" : u < -.72f ? "进近引导    /    APPROACH" : u < 1.14f ? "航向锁定    /    NAV LOCK" : "气闸平衡    /    EQUALIZE";
            sub = u < 0 ? "GOC   急袭小组    /    STRIKE TEAM" : u < 1.94f ? "驾驶舱    /    PILOT     +     121.50" : "机内通话    /    TEAM LEAD";
        }
        else if (u < 9.15f)
        {
            topL = "GOC  /  DROP"; topR = "LINK  /  04";
            compass = "投放走廊  /  DROP CORRIDOR";
            int count = 0; foreach (float x in launch) if (u >= x) count++;
            Row(13.1f, "投放  /  RELEASE", "信标  /  BEACON", cold, 64, 21.95f);
            for (int i = 0; i < 2; i++)
            {
                string State(int slot) => "0" + slot + (count >= slot ? "   OUT" : "   ARM");
                string right = State(i + 3);
                bool split = count > i && count <= i + 2;
                Row(4.71f - i * 1.56f, State(i + 1), split ? "<" + warm + ">" + right + "</color>" : right,
                    count > i ? good : warm, 69, 23.32f);
            }
            center = u < 4.36f ? "解除闭锁    /    UNLOCK" : u < 5.41f ? "舱门开启    /    BAY OPEN" : u < 8.19f ? "急袭小组    /    AIR DROP" : "接入导航    /    UPLINK";
            sub = "GOC–02     +     " + count + "  /  4";
        }
        else
        {
            bool map = u < 12.4f, land = u >= 16.88f;
            float h = Mathf.Max(0, eye.y - 301.65f);
            float speed = land ? 0 : map ? 4.2f : 5.02f + 2.776f * (16.88f - u);
            topL = map ? "GOC  /  LOCK" : "GOC  /  DESCENT"; topR = "GATE A  /  01";
            compass = "330    340    350    [ 000 ]    010    020    030";
            Rails(h / 2, speed * 1.5f, true);
            Row(8.04f, "| " + Mathf.RoundToInt(h).ToString("0000") + " >", "< " + (land ? "00.0" : "–" + speed.ToString("00.0")) + " |", clear, 82, 22.36f);
            Row(2.14f, map ? "TERRAIN" : land ? "GROUND" : "FLARE", map ? "LZ  01" : land ? "SECURE" : "BRIDGE A", land ? good : warm, 64, 22.6f);
            center = map ? "锁定 A 桥    /    TARGET LOCK" : land ? "抵达 A 桥    /    ON DECK" : "末段下降    /    DESCENT";
            sub = u < 16.7f ? "全站广播    /    SITE ANNOUNCEMENT" : "GOC    /    04   ON SITE";
        }
        w.CloseStyle();
        string panels = hud.ToString();

        var outW = new HudWriter(panels.Length + 640);
        var outSb = outW.Sb;
        outSb.Append("<line-height=0%><b>");
        float top = cabin ? 22.05f : 19.28f;
        outW.SetStyle(cold, 61);
        outSb.Append("<voffset=").Append(U(top * 100f / 61)).Append("em>").Append(topL)
             .Append("<space=").Append(U(22.96f * 100f / 61)).Append("em>").Append(topR).Append('\n');
        outW.SetStyle(clear, 61);
        outSb.Append("<voffset=").Append(U(top * 100f / 61)).Append("em>").Append(compass).Append('\n');
        if (!seal && !cabin && (t < GateStart || u >= 9.15f))
        {
            outW.SetStyle(cold, 53);
            outSb.Append("<voffset=").Append(U(18.38f * 100f / 53)).Append("em>|  ·  |  ·  |  ·  |  ·  |  ·  |  ·  |\n");
        }
        outW.CloseStyle();
        outSb.Append(panels);

        void EmitMid(float y, string a, string col, int size)
        {
            outW.SetStyle(col, size);
            outSb.Append("<voffset=").Append(U(y * 100f / size)).Append("em>").Append(a).Append('\n');
        }
        if (Dispatch(t, out string body, out string translation, out bool urgent))
        {
            bool strike = t >= GateStart;
            int weight = strike ? 99 : cabin ? 82 : 90;
            if (!cabin) EmitMid(-.72f, center, cold, 55);
            bool bright = cabin || (t >= FlyStart + 6.25f && t < FlyStart + 11.18f);
            if (bright) EmitMid(-2.45f, body, "#031225", weight);
            EmitMid(-2.36f, body, urgent ? warm : clear, weight);
            int scale = cabin ? 52 : 55;
            if (bright) EmitMid(-4.11f, translation, "#010712", scale);
            EmitMid(-4.03f, translation, bright ? "#CAEDFF" : cold, scale);
        }
        else
        {
            EmitMid(-2.36f, center, t >= Lead + 12.4f && t < Lead + 16.8f ? warm : clear, seal && t >= SealStart + SealLock ? 94 : 76);
            EmitMid(-4, sub, cold, 61);
        }
        EmitMid(cabin ? -14.95f : -12.18f, ".", zero, 60);
        outW.CloseStyle();
        return outSb.Append("</voffset></b></line-height>").ToString();
    }
}
