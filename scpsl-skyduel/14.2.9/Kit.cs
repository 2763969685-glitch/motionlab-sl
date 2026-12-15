using System;
using System.Collections.Generic;
using System.Globalization;

using LabApi.Features.Wrappers;
using RelativePositioning;
using UnityEngine;
using PrimitiveFlags = AdminToys.PrimitiveFlags;
using Log = LabApi.Features.Console.Logger;

namespace SkyDuel;

// Each rigid assembly has a single moving network transform. The static visible
// children use parent space, including when the rig is rolled to match a shot.
internal sealed class Kit : IDisposable
{
    private readonly List<AdminToy> parts = new();
    private readonly PrimitiveObjectToy root;
    private readonly List<string?> paint = new();
    private readonly List<(LightSourceToy lamp, float daylight)> lights = new();
    private bool visible;
    public int Count => parts.Count;

    internal Kit(Vector3 eye, bool initiallyVisible = true, byte smoothing = 80)
    {
        visible = initiallyVisible;
        root = PrimitiveObjectToy.Create(eye, Quaternion.identity, Vector3.one, null, false)
            ?? throw new InvalidOperationException("Cannot construct flight rig");
        try
        {
            parts.Add(root);
            root.Flags = PrimitiveFlags.None;
            root.Type = PrimitiveType.Cube;
            root.IsStatic = false;
            root.SyncInterval = 0;
            root.MovementSmoothing = smoothing;
            root.Spawn();
        }
        catch { Dispose(); throw; }
    }

    private T Own<T>(T? toy, string? color = null) where T : AdminToy
    {
        if (toy == null) throw new InvalidOperationException($"Cannot create {typeof(T).Name}");
        parts.Add(toy);
        paint.Add(color);
        // Create already set the local pose. The initial spawn replicates the
        // parent ID and pose. Static only suppresses per-frame transform work.
        toy.IsStatic = true;
        toy.SyncInterval = .033f;
        toy.MovementSmoothing = 0;
        return toy;
    }

    internal void Set(Vector3 p, Quaternion r)
    {
        root.Position = p;
        root.Rotation = r;
    }
    internal void Scale(Vector3 size) => root.Scale = size;

    private static bool Fits(Vector3 point)
    {
        var encoded = new RelativePosition(point);
        return encoded.WaypointId != 0 && !encoded.OutOfRange &&
               (encoded.Position-point).sqrMagnitude < .0001f;
    }
    internal void EnsureSeatOrigin(Vector3 eye)
    {
        // FpcPositionOverrideMessage writes offsets in signed 1/256 metre
        // units. A valid server transform can still clamp on the wire.
        Vector3 lower = eye - Vector3.up*1.5f;
        if (Fits(eye) && Fits(lower)) return;
        var origin = Own(WaypointToy.Create(eye,Quaternion.identity,Vector3.one,null,false));
        origin.BoundsSize = Vector3.one*5f;
        origin.PriorityBias = 2f;
        origin.VisualizeBounds = false;
        // This LabAPI build tests BoundsSize only for non-static waypoints.
        origin.IsStatic = false;
        origin.Spawn();
        if (!Fits(eye) || !Fits(lower))
            throw new InvalidOperationException("Cannot represent flight seat in SL relative coordinates.");
    }

    // Keep a fixed pool. Primitive flags and material colors are independent
    // SyncVars on static meshes. An idle group emits no repeated changes.
    internal void Visible(bool on)
    {
        if (visible == on) return;
        visible = on;
        for (int i=1; i<parts.Count; i++)
            if (parts[i] is PrimitiveObjectToy t)
                t.Flags = on ? PrimitiveFlags.Visible : PrimitiveFlags.None;
    }
    internal int Mark => paint.Count;
    internal void Tint(string rgb, int start = 0, int length = -1)
    {
        int end = length < 0 ? paint.Count : start + length;
        for (int i=start; i<end; i++)
        {
            if (paint[i] == rgb || !(parts[i+1] is PrimitiveObjectToy t)) continue;
            t.Color = Ink(rgb);
            paint[i] = rgb;
        }
    }

    private static Color Ink(string code)
    {
        uint rgba = uint.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (code.Length == 6) rgba = (rgba << 8) | 255u;
        return new Color32((byte)(rgba>>24), (byte)(rgba>>16), (byte)(rgba>>8), (byte)rgba);
    }
    private PrimitiveObjectToy Shape(PrimitiveType shape, Vector3 p, Vector3 size,
        string rgb, Quaternion q)
    {
        var toy = Own(PrimitiveObjectToy.Create(p, q, size, root.Transform, false), rgb);
        toy.Type = shape;
        toy.Flags = visible ? PrimitiveFlags.Visible : PrimitiveFlags.None;
        toy.Color = Ink(rgb);
        toy.Spawn();
        return toy;
    }
    internal void Box(Vector3 p, Vector3 size, string rgb, Vector3 euler = default)
        => Shape(PrimitiveType.Cube, p, size, rgb, Quaternion.Euler(euler));
    internal void Ball(Vector3 p, Vector3 size, string rgb, Vector3 euler = default)
        => Shape(PrimitiveType.Sphere, p, size, rgb, Quaternion.Euler(euler));
    internal void Rod(Vector3 a, Vector3 b, float diameter, string rgb)
    {
        Vector3 d = b - a;
        Shape(PrimitiveType.Cylinder, (a+b)*.5f, new Vector3(diameter, d.magnitude*.5f, diameter),
              rgb, Quaternion.FromToRotation(Vector3.up, d));
    }
    internal void Beam(Vector3 a, Vector3 b, float width, float height, string rgb)
    {
        Vector3 d = b - a;
        Vector3 up = Mathf.Abs(d.normalized.y) > .995f ? Vector3.forward : Vector3.up;
        Shape(PrimitiveType.Cube, (a+b)*.5f, new Vector3(width,height,d.magnitude), rgb,
              Quaternion.LookRotation(d, up));
    }
    internal void Lamp(Vector3 p, string rgb, float range, float intensity)
    {
        var lamp = Own(LightSourceToy.Create(p, Quaternion.identity, Vector3.one, root.Transform, false));
        lamp.Range = range;
        lamp.Intensity = intensity;
        lamp.Color = Ink(rgb);
        lamp.Type = LightType.Point;
        lamp.ShadowType = LightShadows.None;
        lamp.Spawn();
        lights.Add((lamp, intensity));
    }
    internal void SetLight(float gain)
    {
        foreach (var pair in lights)
            pair.lamp.Intensity = pair.daylight * gain;
    }
    internal void DisposeParts()
    {
        for (int i=parts.Count-1; i>=0; i--)
        {
            try { if (!parts[i].IsDestroyed) parts[i].Destroy(); }
            catch (Exception ex) { Log.Error("[SkyDuel] Toy cleanup " + ex.Message); }
        }
        parts.Clear();
        paint.Clear();
        lights.Clear();
    }
    public void Dispose() => DisposeParts();
}
