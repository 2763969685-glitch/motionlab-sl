using System;
using System.Collections.Generic;

namespace NtfDropIntro;

internal sealed class HudNode
{
    internal int Parent;
    internal float X, Y, W, H, Alpha, Angle, Radius, Font;
    internal string Color = "", Content = "", Align = "left";
    internal bool Bold;
}

internal sealed class HudTimeline
{
    internal readonly List<HudNode> Nodes = new();
    private readonly List<Action<float>> _tracks = new();
    internal readonly float Duration;

    internal HudTimeline(float duration) => Duration = duration;

    internal void Track(Action<float> updater) => _tracks.Add(updater);

    internal void Seek(float seconds)
    {
        float t = Math.Min(Duration, Math.Max(0f, seconds));
        for (int i = 0; i < _tracks.Count; i++)
            _tracks[i](t);
    }

    internal static float Clamp(float x) => x < 0f ? 0f : (x > 1f ? 1f : x);

    internal static float Ease(float t, float start, float duration)
    {
        if (duration <= 0f) return t >= start ? 1f : 0f;
        float f = Clamp((t - start) / duration);
        return f * f * (3f - 2f * f);
    }

    internal static float Out(float t, float start, float duration)
    {
        if (duration <= 0f) return t >= start ? 1f : 0f;
        float s = 1f - Clamp((t - start) / duration);
        return 1f - s * s * s;
    }

    internal static float Window(float t, float enter, float leave, float ramp) =>
        Ease(t, enter, ramp) * (1f - Ease(t, leave - ramp, ramp));

    internal static float Pulse(float t, float phase = 0f) =>
        0.5f + 0.5f * (float)Math.Sin(t * 6.2831853f + phase);

    internal HudNode Rect(int parent, float x, float y, float w, float h, string color,
                          float alpha = 1f, float radius = 0f, float angle = 0f)
    {
        var n = new HudNode
        {
            Parent = parent, X = x, Y = y, W = w, H = h,
            Color = color, Alpha = alpha, Radius = radius, Angle = angle
        };
        Nodes.Add(n);
        return n;
    }

    internal HudNode Text(int parent, float x, float y, float w, float h, string content, int size,
                          string color, bool bold = false, string align = "left", float alpha = 1f)
    {
        var n = Rect(parent, x, y, w, h, color, alpha);
        n.Content = content;
        n.Font = size;
        n.Bold = bold;
        n.Align = align;
        return n;
    }

    internal int Group(int parent, float x, float y, float enter, float leave, float ramp)
    {
        int id = Nodes.Count;
        var root = Rect(parent, x, y, parent < 0 ? 1920f : 2f, parent < 0 ? 1080f : 2f, "", 0f);
        Track(t => root.Alpha = Window(t, enter, leave, ramp));
        return id;
    }

    internal void Corners(int parent, float x, float y, float w, float h, float len, float weight,
                          string color, float alpha = 1f)
    {
        for (int i = 0; i < 4; i++)
        {
            bool right = (i & 1) == 1;
            bool bottom = i >= 2;
            Rect(parent, right ? x + w - len : x, bottom ? y + h - weight : y, len, weight, color, alpha);
            Rect(parent, right ? x + w - weight : x, bottom ? y + h - len : y, weight, len, color, alpha);
        }
    }
}
