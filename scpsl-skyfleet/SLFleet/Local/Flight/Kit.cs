#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

using LabApi.Features.Wrappers;
using RelativePositioning;
using RainControl;
using UnityEngine;
using PrimitiveFlags = AdminToys.PrimitiveFlags;
#if SL15
using PrimitiveType = AdminToys.PrimitiveToyType;
#endif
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
    private readonly SeatStream? stream;
    private bool visible,simple,positioned;
    private readonly bool grouped;

    // Only rescale scenery meshes. The original light positions and radii stay intact.
    internal float GeometryScale=1;
    private Vector3 lastPosition,lastScale=Vector3.one;
    private Quaternion lastRotation;
    private string? lastTint;
    private void Publish(AdminToy obj){
        if(stream==null)obj.Spawn();else stream.Spawn(obj);
    }
    public int Count => parts.Count;
    internal bool Synced => parts.TrueForAll(t=>!t.IsDestroyed && t.Base.netId!=0);

    internal Kit(Vector3 eye, bool initiallyVisible = true, byte smoothing = 80, SeatStream? stream=null, bool stationary=false, bool simple=false, Kit? parent=null, bool grouped=false)
    {
        // A private FX group toggles a single transform. Meshes stay static
        // and visible in local space. Never do this to lights or public rigs.
        this.grouped=grouped && !simple && stream!=null;
        visible = initiallyVisible;
        if(parent!=null && parent.stream!=stream)throw new InvalidOperationException("Cross-seat mount");
        this.stream=stream;
        this.simple=simple;
        root = PrimitiveObjectToy.Create(eye, Quaternion.identity, Vector3.one, parent?.root.Transform, false)
            ?? throw new InvalidOperationException("Cannot construct flight rig");
        try
        {
            parts.Add(root);
            if(parent!=null){
                root.Transform.SetLocalPositionAndRotation(eye,Quaternion.identity);
                root.Transform.localScale=Vector3.one;
            }
            if(this.grouped && !visible)root.Transform.localScale=Vector3.zero;
            root.Flags = simple&&visible?PrimitiveFlags.Visible:PrimitiveFlags.None;
            root.Type = PrimitiveType.Cube;
            root.IsStatic = stationary;
            root.SyncInterval = 0;
            root.MovementSmoothing = smoothing;
            Publish(root);
        }
        catch { Dispose(); throw; }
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

    internal void Set(Vector3 p, Quaternion r,float tolerance=.004f,float rotationDot=.9999996f)
    {
        if(!positioned || (p-lastPosition).sqrMagnitude>tolerance*tolerance){
            root.Transform.localPosition=p;lastPosition=p;
        }
        if(!positioned || Mathf.Abs(Quaternion.Dot(r,lastRotation))<rotationDot){
            root.Transform.localRotation=r;lastRotation=r;
        }
        positioned=true;
    }
    internal void Scale(Vector3 size){
        if((size-lastScale).sqrMagnitude<.000001f)return;
        if(!grouped||visible)root.Transform.localScale=size;
        lastScale=size;
    }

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
        // Player position messages use this id even outside the private view.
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
        if(grouped){root.Transform.localScale=on?lastScale:Vector3.zero;return;}
        if(simple){root.Flags=on?PrimitiveFlags.Visible:PrimitiveFlags.None;return;}
        for (int i=1; i<parts.Count; i++)
            if (parts[i] is PrimitiveObjectToy t)
                t.Flags = on ? PrimitiveFlags.Visible : PrimitiveFlags.None;
    }
    internal int Mark => paint.Count;
    internal void Tint(string rgb, int start = 0, int length = -1)
    {
        if(simple){
            if(start==0 && rgb!=lastTint){root.Color=Ink(rgb);lastTint=rgb;}
            return;
        }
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
        var toy = Own(PrimitiveObjectToy.Create(p*GeometryScale, q, size*GeometryScale, root.Transform, false), rgb);
        // Some LabAPI versions apply world space in Create. These parts
        // can also be built while their parent is hidden at zero scale.
        toy.Transform.SetLocalPositionAndRotation(p*GeometryScale,q);
        toy.Transform.localScale=size*GeometryScale;
        toy.Type = shape;
        toy.Flags = (grouped || visible) ? PrimitiveFlags.Visible : PrimitiveFlags.None;
        toy.Color = Ink(rgb);
        Publish(toy);
        return toy;
    }
    internal void Cylinder(Vector3 p, Vector3 size, string rgb, Vector3 euler)
        => Shape(PrimitiveType.Cylinder,p,size,rgb,Quaternion.Euler(euler));
    internal void Box(Vector3 p, Vector3 size, string rgb, Vector3 euler = default)
        => Shape(PrimitiveType.Cube, p, size, rgb, Quaternion.Euler(euler));
    internal void Plate(Vector3 p, Vector3 size, string rgb, Quaternion rotation)
        => Shape(PrimitiveType.Cube, p, size, rgb, rotation);
    internal void Oval(Vector3 p, Vector3 size, string rgb, Quaternion rotation)
        => Shape(PrimitiveType.Cylinder,p,size,rgb,rotation);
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
#if SL15
        lamp.Transform.SetLocalPositionAndRotation(p,Quaternion.identity);
#endif
        lamp.Range = range;
        lamp.Intensity = intensity;
        lamp.Color = Ink(rgb);
        lamp.Type = LightType.Point;
        lamp.ShadowType = LightShadows.None;
        Publish(lamp);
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
