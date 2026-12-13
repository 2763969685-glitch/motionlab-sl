using System;
using System.Collections.Generic;
using System.Numerics;

namespace EchoEntry;

// Right / up / forward. Each rigid assembly has one animated network parent.
// A cylinder's nominal height in this model is its full height, not Unity's half-scale.
internal readonly struct Part
{
    internal readonly string Shape;
    internal readonly Vector3 P, S;
    internal readonly Quaternion Q;
    internal readonly uint Color;
    internal readonly float Range, Intensity;
    internal Part(string shape, Vector3 p, Vector3 size, uint rgb, Vector3 angle,
        float range = 0, float intensity = 0)
    {
        Shape = shape; P = p; S = size; Color = rgb; Q = Motion.Turn(angle);
        Range = range; Intensity = intensity;
    }
}

internal sealed class Rig
{
    internal readonly string Name;
    internal readonly List<Part> Parts = new();
    internal Vector3 P { get; private set; }
    internal Quaternion Q { get; private set; } = Quaternion.Identity;
    internal bool Visible { get; private set; }
    internal Rig(string name) => Name = name;
    internal void Box(Vector3 position, Vector3 fullSize, uint rgb, Vector3 euler = default)
        => Parts.Add(new Part("box", position, fullSize, rgb, euler));
    internal void Ball(Vector3 position, Vector3 fullSize, uint rgb, Vector3 euler = default)
        => Parts.Add(new Part("ball", position, fullSize, rgb, euler));
    internal void Tube(Vector3 position, Vector3 fullSize, uint rgb, Vector3 euler = default)
        => Parts.Add(new Part("tube", position, fullSize, rgb, euler));
    internal void Light(Vector3 position, uint rgb, float range, float intensity)
        => Parts.Add(new Part("light", position, Vector3.One, rgb, default, range, intensity));
    internal void Pose(Vector3 p, Vector3 euler = default) => Pose(p, Motion.Turn(euler));
    internal void Pose(Vector3 p, Quaternion r) { P = p; Q = Quaternion.Normalize(r); Visible = true; }
    internal void Hide() => Visible = false;
}

internal sealed class Set
{
    internal readonly List<Rig> Groups = new();
    internal Rig Group(string name) { var r = new Rig(name); Groups.Add(r); return r; }
}

internal static class Motion
{
    internal const float Rad = (float)Math.PI / 180;
    internal static Quaternion Turn(Vector3 v) => Quaternion.CreateFromYawPitchRoll(v.Y*Rad, v.X*Rad, v.Z*Rad);
    internal static Vector3 V(float x, float y, float z) => new(x,y,z);
    internal static float Sin(float a) => (float)Math.Sin(a);
    internal static float Cos(float a) => (float)Math.Cos(a);
    internal static float U(float t, float begin, float end) => Math.Max(0, Math.Min(1,(t-begin)/(end-begin)));
    internal static float Smooth(float t, float begin, float end)
    {
        float p = U(t,begin,end);
        return p*p*(3-2*p);
    }
    internal static Vector3 Rot(Quaternion q, Vector3 p) => Vector3.Transform(p, q);
}
