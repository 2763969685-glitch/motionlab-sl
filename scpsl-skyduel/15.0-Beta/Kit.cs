using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace SkyDuel;

// Each rigid assembly has a single moving network transform. The static visible
// children use parent space, including when the rig is rolled to match a shot.
internal sealed class Kit : IDisposable
{
    // The host supplies both enum types. Bind only the actual 15.x contracts
    // exposed by this copy of LabAPI. A renamed member must abort setup rather
    // than silently substitute a different shape or turn on collisions.
    private static class Native
    {
        private static PropertyInfo ToyProperty(string name)
            => typeof(PrimitiveObjectToy).GetProperty(name)
               ?? throw new MissingMemberException(typeof(PrimitiveObjectToy).FullName, name);
        private static readonly PropertyInfo Flags = ToyProperty("Flags");
        private static readonly PropertyInfo Kind = ToyProperty("Type");
        private static readonly object Hidden = Enum.Parse(Flags.PropertyType, "None");
        private static readonly object Shown = Enum.Parse(Flags.PropertyType, "Visible");
        internal static readonly object Cube = Enum.Parse(Kind.PropertyType, "Cube");
        internal static readonly object Sphere = Enum.Parse(Kind.PropertyType, "Sphere");
        internal static object Cylinder => Enum.Parse(Kind.PropertyType, "Cylinder");

        internal static void SetVisible(PrimitiveObjectToy toy, bool on)
            => Flags.SetValue(toy, on ? Shown : Hidden);
        internal static void SetShape(PrimitiveObjectToy toy, object shape)
            => Kind.SetValue(toy, shape);

        // LabAPI 2.0 beta's signatures refer to these members of the loaded
        // Northwood.SCPSL assembly. Validate the same round trip the pilot uses.
        private static readonly Type Coordinate = Flags.PropertyType.Assembly.GetType(
            "RelativePositioning.RelativePosition", true)!;
        private static readonly ConstructorInfo Encode = Coordinate.GetConstructor(new[] { typeof(Vector3) })
            ?? throw new MissingMethodException(Coordinate.FullName, ".ctor(Vector3)");
        private static readonly PropertyInfo Decode = Coordinate.GetProperty("Position")
            ?? throw new MissingMemberException(Coordinate.FullName, "Position");
        private static readonly FieldInfo Id = Coordinate.GetField("WaypointId")
            ?? throw new MissingFieldException(Coordinate.FullName, "WaypointId");
        private static readonly FieldInfo? Clipped = Coordinate.GetField("OutOfRange");
        internal static bool Fits(Vector3 point)
        {
            object encoded = Encode.Invoke(new object[]{point});
            return Id.GetValue(encoded) is byte id && id != 0 &&
                   !(Clipped?.GetValue(encoded) is true) &&
                   Decode.GetValue(encoded) is Vector3 decoded &&
                   (decoded-point).sqrMagnitude < .0001f;
        }
    }

    private readonly List<AdminToy> parts = new();
    private readonly PrimitiveObjectToy root;
    private readonly List<string?> paint = new();
    private readonly List<(LightSourceToy lamp, float daylight)> lights = new();
    private bool visible;
    public int Count => parts.Count;

    internal Kit(Vector3 eye, bool initiallyVisible = true, byte smoothing = 80)
    {
        visible = initiallyVisible;
        // Resolve the gameplay types before allocating any Unity objects.
        object cube = Native.Cube;
        root = PrimitiveObjectToy.Create(eye, Quaternion.identity, Vector3.one, null, false)
            ?? throw new InvalidOperationException("Cannot construct flight rig");
        try
        {
            parts.Add(root);
            Native.SetVisible(root, false);
            Native.SetShape(root, cube);
            root.IsStatic = false;
            root.SyncInterval = 0;
            root.MovementSmoothing = smoothing;
            Spawn(root);
        }
        catch { Dispose(); throw; }
    }

    private static void Spawn(AdminToy toy)
    {
        toy.Spawn();
        if (!toy.IsNetworkSpawned)
            throw new InvalidOperationException($"SL did not spawn {toy.GetType().Name}.");
    }

    private T Own<T>(T? toy, string? color = null) where T : AdminToy
    {
        if (toy == null) throw new InvalidOperationException($"Cannot create {typeof(T).Name}");
        parts.Add(toy);
        paint.Add(color);
        // The initial spawn replicates the parent ID and local pose.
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

    internal void EnsureSeatOrigin(Vector3 eye)
    {
        // A valid server transform can still clamp on the wire.
        Vector3 lower = eye - Vector3.up*1.5f;
        if (Native.Fits(eye) && Native.Fits(lower)) return;
        var origin = Own(WaypointToy.Create(eye,Quaternion.identity,Vector3.one,null,false));
        origin.BoundsSize = Vector3.one*5f;
        origin.PriorityBias = 2f;
        origin.VisualizeBounds = false;
        // Keep the coordinate origin local to this seat.
        origin.IsStatic = false;
        Spawn(origin);
        if (!Native.Fits(eye) || !Native.Fits(lower))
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
                Native.SetVisible(t, on);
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
    private PrimitiveObjectToy Shape(object shape, Vector3 p, Vector3 size,
        string rgb, Quaternion q)
    {
        var toy = Own(PrimitiveObjectToy.Create(p, q, size, root.Transform, false), rgb);
        // In LabAPI 2 Create applies a world pose even when a parent is
        // supplied. The wrapper setters write local position and rotation.
        toy.Position = p;
        toy.Rotation = q;
        Native.SetShape(toy, shape);
        Native.SetVisible(toy, visible);
        toy.Color = Ink(rgb);
        Spawn(toy);
        return toy;
    }
    internal void Box(Vector3 p, Vector3 size, string rgb, Vector3 euler = default)
        => Shape(Native.Cube, p, size, rgb, Quaternion.Euler(euler));
    internal void Ball(Vector3 p, Vector3 size, string rgb, Vector3 euler = default)
        => Shape(Native.Sphere, p, size, rgb, Quaternion.Euler(euler));
    internal void Rod(Vector3 a, Vector3 b, float diameter, string rgb)
    {
        Vector3 d = b - a;
        Shape(Native.Cylinder, (a+b)*.5f, new Vector3(diameter, d.magnitude*.5f, diameter),
              rgb, Quaternion.FromToRotation(Vector3.up, d));
    }
    internal void Beam(Vector3 a, Vector3 b, float width, float height, string rgb)
    {
        Vector3 d = b - a;
        Vector3 up = Mathf.Abs(d.normalized.y) > .995f ? Vector3.forward : Vector3.up;
        Shape(Native.Cube, (a+b)*.5f, new Vector3(width,height,d.magnitude), rgb,
              Quaternion.LookRotation(d, up));
    }
    internal void Lamp(Vector3 p, string rgb, float range, float intensity)
    {
        var lamp = Own(LightSourceToy.Create(p, Quaternion.identity, Vector3.one, root.Transform, false));
        lamp.Position = p;
        lamp.Rotation = Quaternion.identity;
        lamp.Range = range;
        lamp.Intensity = intensity;
        lamp.Color = Ink(rgb);
        lamp.Type = LightType.Point;
        lamp.ShadowType = LightShadows.None;
        Spawn(lamp);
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
            try
            {
                var part = parts[i];
                if (part.IsDestroyed) continue;
                if (part.IsNetworkSpawned) part.Destroy();
                else UnityEngine.Object.Destroy(part.GameObject);
            }
            catch (Exception ex) { Log.Error("[SkyDuel] Toy cleanup " + ex.Message); }
        }
        parts.Clear();
        paint.Clear();
        lights.Clear();
    }
    public void Dispose() => DisposeParts();
}
