using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace NtfDropIntro;

/// <summary>
/// Compiles and validates every frame of the real C# DisplayKit HUD (0..441 @ 20 Hz)
/// for both Full (4-man & 8-man) and Compact modes, and exports obj/hud_preview.json
/// so preview_render.py can draw the same layout and content with local fonts.
/// </summary>
internal static class ExportHud
{
    private const int Hz = 20;

    private static object[] State(HudNode n) => new object[]
    {
        Math.Round(n.X, 2), Math.Round(n.Y, 2), Math.Round(n.W, 2), Math.Round(n.H, 2),
        Math.Round(n.Alpha, 3), Math.Round(n.Angle, 2), n.Content, n.Font
    };

    private static void CheckRosters()
    {
        string[] names = { "<color=red>远航员</color>\n", "雪山上的最后一个信号发射器", "舰队🛰️e\u0301",
            "   \r\n ", "\u202E<b></b>", "WWWWWWWWWWWWWWWWW", "X\udc00Y", "超长名称🚁🚁🚁🚁🚁🚁" };
        if (SquadMember.Sanitize(names[0]) != "远航员" ||
            SquadMember.Sanitize(names[3]) != "E11-UNIT" ||
            SquadMember.Sanitize(names[4]) != "E11-UNIT" ||
            !SquadMember.Sanitize(names[1]).EndsWith("…"))
            throw new Exception("Rich text, empty name or width guard failed");
        var unicode = new UTF8Encoding(false, true);
        var players = new List<SquadMember>();
        int total = 0;
        for (int n = 1; n <= 32; ++n)
        {
            players.Add(new SquadMember(names[(n - 1) % names.Length], "PRIVATE", "列兵", 10, new object()));
            var roster = new SquadRoster(players);
            if (roster.TotalCount != n || roster.Extras.Count != Math.Max(0, n-4))
                throw new Exception("Unexpected squad size");
            int[] order = { 1, 2, 0, 3 };
            for (int i=0; i<n; ++i)
            {
                int slot = roster.IndexOf(players[i].Tag);
                if (slot != (i < 4 ? order[i] : i)) throw new Exception("Unstable equal-rank ordering");
                var hud = NtfHud.Build(roster, slot);
                hud.Seek(16.35f);
                var mine = hud.Nodes.Where(x => x.Content == "▲  你" ||
                    x.Content.StartsWith("你  /  ", StringComparison.Ordinal)).ToList();
                if (mine.Count != 1 || mine[0].Parent < 0 || hud.Nodes[mine[0].Parent].Alpha < .99f ||
                    (slot >= 4 && !mine[0].Content.EndsWith(SquadMember.Fit(players[i].Callsign, n > 8 ? 538 : 159, 21))))
                    throw new Exception($"Viewer missing or duplicated: {i} of {n}");
                if (i < 4)
                    for (int f=288; f <= 304; ++f)
                    {
                        hud.Seek(f / (float)Hz);
                        foreach (var node in hud.Nodes)
                        {
                            if (node.Font == 0) continue;
                            unicode.GetByteCount(node.Content);
                            if (node.Content.Contains("<") || node.Content.Contains(">") || node.Content.Contains("\u202e"))
                                throw new Exception("Markup or direction override in HUD");
                        }
                    }
                total++;
            }
        }
        Console.WriteLine($"Roster OK: {total} viewer positions across waves of 1..32");
    }

    private static void ValidateAndExport(string outPath)
    {
        CheckRosters();
        // Validate 4-man full, 8-man overflow full, and compact modes
        var sample4 = SquadRoster.CreatePreviewSample();
        var list8 = new List<SquadMember>
        {
            new("VOLCANO", "CAPTAIN", "指挥官", 40, "c"),
            new("KIRA-07", "SERGEANT", "中士", 30, "s"),
            new("MIRANDA", "SPECIALIST", "专家", 20, "sp"),
            new("MR-K", "PRIVATE", "列兵", 10, "p1"),
            new("GHOST-05", "PRIVATE", "列兵", 10, "p5"),
            new("ECHO-06", "PRIVATE", "列兵", 10, "p6"),
            new("VIPER-07", "PRIVATE", "列兵", 10, "p7"),
            new("FROST-08", "PRIVATE", "列兵", 10, "me8"),
        };
        var sample8 = new SquadRoster(list8);

        var checks = new (string Name, HudTimeline Hud, bool Save)[]
        {
            ("full_4man_me", NtfHud.Build(sample4, sample4.IndexOf("me"), false, showSkipHint: true), true),
            ("full_8man_overflow", NtfHud.Build(sample8, sample8.IndexOf("me8"), false, showSkipHint: true), true),
            ("cinema", NtfHud.Build(sample4, sample4.IndexOf("me"), false, showSkipHint: false), true),
            ("compact_4man", NtfHud.Build(sample4, sample4.IndexOf("me"), true, showSkipHint: true), true),
        };

        var clips = new List<object>();
        foreach (var item in checks)
        {
            var hud = item.Hud;
            var nodes = hud.Nodes;
            bool compact = item.Name.StartsWith("compact", StringComparison.Ordinal);
            foreach (float probe in new[] { 0f, 3.15f, compact ? NtfHud.CompactResume : NtfHud.CabinCut, 18.2f, NtfHud.WhiteFlashPeak })
            {
                hud.Seek(probe);
                if (!nodes.Any(n => n.Parent == -1 && n.Color.Length != 0 && n.X == 0 && n.Y == 0 &&
                    n.W == 1920 && n.H == 1080 && n.Alpha >= .9999f))
                    throw new Exception($"Exposed transfer at {probe} in {item.Name}");
            }
            hud.Seek(0f);
            var initial = nodes.SelectMany(State).ToArray();
            var baseState = nodes.Select(n => State(n).Take(7).Concat(new object[]
            {
                n.Parent, n.Color, n.Radius, n.Font, n.Align, n.Bold
            }).ToArray()).ToArray();

            var changes = new List<List<object>>();
            var last = nodes.Select(State).ToArray();
            int end = (int)Math.Round(hud.Duration * Hz);
            int peakWrites = 0;

            for (int frame = 0; frame <= end; frame++)
            {
                hud.Seek(frame / (float)Hz);
                var patch = new List<object>();
                for (int i = 0; i < nodes.Count; i++)
                {
                    var n = nodes[i];
                    var s = State(n);
                    if (n.Parent >= i || n.Parent < -1 || n.W <= 0 || n.H <= 0 ||
                        n.Alpha < 0f || n.Alpha > 1f ||
                        float.IsNaN(n.X + n.Y + n.W + n.H + n.Alpha + n.Angle) ||
                        float.IsInfinity(n.X + n.Y + n.W + n.H + n.Alpha + n.Angle) ||
                        (n.Parent == -1 && frame == end && n.Alpha > 0.001f) ||
                        (n.Font > 0 && string.IsNullOrWhiteSpace(n.Content)))
                    {
                        throw new Exception($"HUD validation failed in {item.Name} frame {frame}, node {i}: X={n.X} Y={n.Y} W={n.W} H={n.H} A={n.Alpha} Content='{n.Content}'");
                    }

                    for (int f = 0; f < s.Length; f++)
                    {
                        if (s[f].Equals(last[i][f])) continue;
                        patch.Add(i * 8 + f);
                        patch.Add(s[f]);
                    }
                    last[i] = s;
                }
                if (frame > 0)
                {
                    if (patch.Count / 2 > peakWrites) peakWrites = patch.Count / 2;
                    changes.Add(patch);
                }
            }

            hud.Seek(0f);
            if (!nodes.SelectMany(State).SequenceEqual(initial))
                throw new Exception($"Non-repeatable HUD timeline: {item.Name}");

            Console.WriteLine($"HUD OK [{item.Name}]: {nodes.Count} nodes, {end} frames, {peakWrites} peak field writes/frame");
            if (item.Save)
                clips.Add(new { code = item.Name, nodes = baseState, changes });
        }

        var dir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        File.WriteAllText(outPath, json.Serialize(new { hz = Hz, stride = 8, compactOffset = NtfHud.CompactOffset, compactResume = NtfHud.CompactResume, clips }), new UTF8Encoding(false));
    }

    public static int Main(string[] args)
    {
        try
        {
            string outPath = args.Length > 0 ? args[0] : "obj/hud_preview.json";
            ValidateAndExport(outPath);
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR: " + ex.GetType().FullName + " | " + ex.Message);
            return 1;
        }
    }
}
