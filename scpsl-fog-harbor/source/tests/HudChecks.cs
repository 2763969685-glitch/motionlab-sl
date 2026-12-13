using System;
using System.Linq;
using System.Text;
using HintServiceMeow.Core.Models.Hints;
using HintServiceMeow.Core.Utilities;
using LabApi.Features.Wrappers;
using TandemEntry;
using UnityEngine;

internal static class HudChecks
{
    internal static int Run()
    {
        int checks = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("HUD " + message);
            checks++;
        }

        var canvas = new Canvas();
        string Frame(double t, bool pulse = true, bool minimal = false)
        {
            Sequence.Draw(canvas, t, Sequence.CodeNames, pulse, minimal);
            return canvas.Native();
        }

        int peak = 0, layers = 0;
        var longNames = new[] { "海岸巡逻队长甲", "WWWWWWWWWWWW", "NORTH-STAR", "雾港编队四号员" };
        foreach (bool minimal in new[] { false, true })
        for (int i = 0; i < Sequence.Duration * 60; i++)
        {
            double t = i / 60.0;
            Sequence.Draw(canvas, t, longNames, true, minimal);
            string hint = canvas.Native();
            if (hint.Contains("NaN") || hint.Contains("Infinity") || hint.Contains("<mark"))
                throw new Exception("Invalid TMP at " + t);
            foreach (var row in canvas.Rows)
            {
                if (row.Align is not ("center" or "left" or "right") ||
                    row.X < 80 || row.X > 1840 || row.Y < 75 || row.Y > 1005 || row.H <= 0 ||
                    row.Step < 0 || (row.Step == 0 && row.H < 18) ||
                    row.X - row.Glyphs.Length * row.Step / 2 < 80 ||
                    row.X + row.Glyphs.Length * row.Step / 2 > 1840)
                    throw new Exception($"HUD bounds at {t} s, {row.Glyphs}");
                if (row.Y > 300 && row.Y < 790 || (t >= 18.36 && row.Align == "center"))
                    throw new Exception("HUD overlaps central action or end title at " + t);
                if (minimal && row.Step != 0)
                    throw new Exception("Unexpected graphic in minimal mode at " + t);
            }
            peak = Math.Max(peak, Encoding.UTF8.GetByteCount(hint));
            layers = Math.Max(layers, canvas.Rows.Count);
        }
        Check(peak <= 8192, $"Native hint size {peak}");
        Check(layers <= 36, $"Layer count {layers}");
        Console.WriteLine($"HUD 1290 full + 1290 minimal samples, peak {peak} UTF-8 bytes, {layers} layers.");
        Check(Frame(-.1) == "" && Frame(Sequence.Duration) == "" && Frame(double.NaN) == "", "duration");
        Check(Frame(0).Length != 0 && Frame(.55).Contains("海岸线以北"), "opening");
        string approach = Frame(1.9);
        Check(approach.Contains("<align=left>") && approach.Contains("<align=right>") &&
            approach.Contains("<align=center>"), "three native alignments");
        int Span(double at)
        {
            Frame(at);
            return canvas.Rows.Single(r => r.Glyphs == "]" && r.Y < 160).X;
        }
        Check(Span(.48) == Span(.93) && Span(.93) > Span(1.32), "first hold and push");
        Check(Span(1.32) == Span(1.82) && Span(1.82) > Span(2.34), "second hold and push");
        Check(Span(2.34) == Span(2.68) && Frame(3) == "", "hard cut");
        Check(Frame(3.7).Contains("等  待  信  号"), "hold");
        Check(Frame(5.14) != Frame(6.19) && Frame(6.9).Contains("舱  门  开  启"), "door opens");
        Check(Frame(8.48).Contains("小  队  集  结") && Frame(11).Contains("九尾狐指挥官"), "captain lineup");
        Check(!Frame(10.36).Contains("小  队  集  结") && !Frame(11.94).Contains("S T A N D")
            && Frame(13.15).Contains("全  员  就  位"), "portrait and green clearance");
        Check(!Frame(12.67).Contains("7EF9C4") && Frame(12.68).Contains("7EF9C4"), "green signal");
        Check(Frame(14.81).Contains(Sequence.CodeNames[0]) && !Frame(14.81).Contains(Sequence.CodeNames[3]), "stagger");
        string roster = Frame(16.07);
        Check(Sequence.CodeNames.All(roster.Contains), "four names");
        string reduced = Frame(16.07, minimal: true);
        Check(Sequence.CodeNames.All(reduced.Contains) && reduced.Length < roster.Length, "minimal names");
        Check(!Frame(18.2).Contains(Sequence.CodeNames[0]), "names depart");
        Check(Frame(18.15) != Frame(18.15, false), "pulse option");
        Check(Frame(18.15, true, true) == Frame(18.15, false, true), "minimal suppresses pulse");
        Check(Frame(20.1).Contains("雾   港"), "harbor");
        Check(Frame(1.9) == approach, "deterministic seek");

        var viewer = new Player(99, "观众", 1);
        var native = new Overlay(viewer, false);
        float savedTime = Time.realtimeSinceStartup;
        var savedDisplay = PlayerDisplay.Instance;
        try
        {
            native.Present(canvas);
            Time.realtimeSinceStartup += .09f;
            native.Present(canvas);
            Check(viewer.Hints.Count == 1, "stationary frame coalesced");
            Time.realtimeSinceStartup += .33f;
            native.Present(canvas);
            Check(viewer.Hints.Count == 2, "stationary frame refreshed");
            native.Dispose(true);
            Check(viewer.Hints.Count == 2 && viewer.Hints.Last() != "", "default exit preserves native hint channel");
            var clearable = new Overlay(viewer, false, clearNative: true);
            clearable.Present(canvas);
            clearable.Dispose(true);
            Check(viewer.Hints.Last() == "", "opt-in clear native hint");

            var display = PlayerDisplay.Instance = new PlayerDisplay();
            var overlay = new Overlay(viewer, true);
            overlay.Present(canvas);
            var visible = display.Hints.OfType<Hint>().Where(h => !h.Hide);
            Check(visible.Any(h => h.Alignment == Align.Left && h.Text.Contains("海岸线")) &&
                visible.Any(h => h.Alignment == Align.Right && h.Text.Contains("RANGE")), "HSM side anchors");
            Frame(16.07, minimal: true);
            overlay.Present(canvas);
            Check(visible.Count() == canvas.Rows.Count && visible.All(h => h.Alignment == Align.Center),
                "HSM reuses and realigns slots");
            overlay.Dispose(true);
            Check(display.Hints.Count == 0, "HSM slots removed");
        }
        finally
        {
            Time.realtimeSinceStartup = savedTime;
            PlayerDisplay.Instance = savedDisplay;
        }
        return checks;
    }
}
