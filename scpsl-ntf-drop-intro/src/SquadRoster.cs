using System;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using System.Linq;

namespace NtfDropIntro;

internal sealed class SquadMember
{
    internal readonly string Callsign;
    internal readonly string RankEn;
    internal readonly string RankCn;
    internal readonly int Priority;
    internal readonly object? Tag;

    internal SquadMember(string callsign, string rankEn, string rankCn, int priority, object? tag = null)
    {
        Callsign = Sanitize(callsign);
        RankEn = rankEn;
        RankCn = rankCn;
        Priority = priority;
        Tag = tag;
    }

    internal static string Sanitize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "E11-UNIT";
        var sb = new StringBuilder(32);
        bool inTag = false;
        var it = StringInfo.GetTextElementEnumerator(raw!.Trim());
        while (it.MoveNext() && sb.Length < 64)
        {
            var elem = it.GetTextElement();
            char ch = elem[0];
            if (ch == '<') { inTag = true; continue; }
            if (ch == '>') { inTag = false; continue; }
            var category = CharUnicodeInfo.GetUnicodeCategory(elem, 0);
            if (inTag || category is UnicodeCategory.Surrogate or UnicodeCategory.Format or
                UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ||
                elem.Length > 10) continue;
            if (char.IsWhiteSpace(ch)) {
                if (sb.Length != 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            else sb.Append(elem);
        }
        string clean = sb.ToString().Trim();
        return clean.Length == 0 ? "E11-UNIT" : Fit(clean, 224, 26);
    }

    // Budget in design pixels. Never split a surrogate pair or an accented character.
    internal static string Fit(string text, int width, int font)
    {
        var it = StringInfo.GetTextElementEnumerator(text);
        int used = 0, safe = 0;
        while (it.MoveNext())
        {
            string e = it.GetTextElement();
            char c = e[0];
            float em = c > 126 || "MW@#%&mw".IndexOf(c) >= 0 ? 1.05f :
                " 1.:ilI|-/".IndexOf(c) >= 0 ? .46f : .82f;
            used += (int)Math.Ceiling(font * em);
            if (used > width) return text.Substring(0, safe).TrimEnd() + "…";
            if (used + font <= width) safe = it.ElementIndex + e.Length;
        }
        return text;
    }
}

/// <summary>
/// Maps an arbitrary-sized NTF wave (1..20+ players) onto the 4 foreground 3D operator slots
/// plus an overflow bottom squad roster bar for waves of 5+ players.
/// Visual slot order left-to-right on screen:
///   [0] = op1 (Far-Left Rear)
///   [1] = op4 (Center-Left HERO Captain)
///   [2] = op3 (Mid-Right Sergeant)
///   [3] = op2 (Far-Right Rear)
/// </summary>
internal sealed class SquadRoster
{
    internal readonly SquadMember[] Slots = new SquadMember[4];
    internal readonly List<SquadMember> Extras = new();
    internal readonly int TotalCount;

    internal SquadRoster(IReadOnlyList<SquadMember> ordered)
    {
        TotalCount = ordered.Count;
        // Preserve arrival order for ties, including large all-private waves.
        var sorted = ordered.OrderByDescending(m => m.Priority).ToList();

        // Highest priority (Captain) anchors visual slot [1] (Center-Left Hero op4),
        // #2 priority (Sergeant) takes visual slot [2] (Mid-Right op3),
        // #3 priority takes visual slot [0] (Far-Left op1),
        // #4 priority takes visual slot [3] (Far-Right op2).
        int[] visualOrder = { 1, 2, 0, 3 };
        string[] defaultNames = { "E11-ALPHA", "E11-COMMAND", "E11-VANGUARD", "E11-RECON" };
        string[] defaultEn = { "SUPPORT", "SUPPORT", "SUPPORT", "SUPPORT" };
        string[] defaultCn = { "支援", "支援", "支援", "支援" };

        for (int i = 0; i < 4; i++)
        {
            int slotIdx = visualOrder[i];
            Slots[slotIdx] = i < sorted.Count
                ? sorted[i]
                : new SquadMember(defaultNames[slotIdx], defaultEn[slotIdx], defaultCn[slotIdx], 0);
        }

        for (int i = 4; i < sorted.Count; i++)
            Extras.Add(sorted[i]);
    }

    internal int IndexOf(object? tag)
    {
        if (tag == null) return -1;
        for (int i = 0; i < 4; i++)
            if (ReferenceEquals(Slots[i].Tag, tag)) return i;
        for (int i = 0; i < Extras.Count; i++)
            if (ReferenceEquals(Extras[i].Tag, tag)) return 4 + i;
        return -1;
    }

    internal static SquadRoster CreatePreviewSample()
    {
        var list = new List<SquadMember>
        {
            new("VOLCANO", "CAPTAIN", "指挥官", 40, "me"),
            new("KIRA-07", "SERGEANT", "中士", 30),
            new("MR-K", "PRIVATE", "列兵", 10),
            new("MIRANDA", "SPECIALIST", "专家", 20),
        };
        return new SquadRoster(list);
    }
}
