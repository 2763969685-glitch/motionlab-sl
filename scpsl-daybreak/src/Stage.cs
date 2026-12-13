using System;
using System.Collections.Generic;
using System.IO;
using LabApi.Features.Wrappers;
using Mirror;
using RelativePositioning;
using UnityEngine;
using Flags = AdminToys.PrimitiveFlags;
using Log = LabApi.Features.Console.Logger;

namespace Daybreak;

// flight.bin contains model-space parts followed by absolute, eye-relative samples.
// One copy is shared by every performance. Only the 16 roots have changing poses.
internal sealed class Stage : IDisposable
{
    internal static readonly Vector3 Eye = new(204, 384, -174);
    private static readonly Vector3 Park = Eye + new Vector3(0, 232, -198);
    private const int Rate = 30, Frames = 540;
    internal const float Duration = (float)Frames / Rate;
    private static readonly Lazy<Track[]> Film = new(Load);

    private readonly struct Sample
    {
        internal readonly bool Visible;
        internal readonly Vector3 Location;
        internal readonly Quaternion Rotation;
        internal Sample(BinaryReader input)
        {
            Visible = input.ReadBoolean();
            Location = Read3(input);
            Rotation = Read4(input);
        }
    }
    private readonly struct Part
    {
        internal readonly byte Kind;
        internal readonly Color Color;
        internal readonly Vector3 Position, Size;
        internal readonly Quaternion Rotation;
        internal Part(BinaryReader input)
        {
            Kind = input.ReadByte();
            uint rgb = input.ReadUInt32();
            Color = new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb, 255);
            Position = Read3(input);
            Size = Read3(input);
            Rotation = Read4(input);
            if (Kind > 3 || !(Size.x > 0 && Size.y > 0 && Size.z > 0)) throw new InvalidDataException("Invalid part");
        }
    }
    private sealed class Track
    {
        internal readonly Part[] Pieces;
        internal readonly Sample[] Samples = new Sample[Frames];
        internal Track(BinaryReader input)
        {
            int count = input.ReadInt32();
            if (count < 1 || count > 160) throw new InvalidDataException("Invalid group");
            Pieces = new Part[count];
            for (int i=0; i<count; ++i) Pieces[i] = new Part(input);
            for (int frame=0; frame<Frames; ++frame) Samples[frame] = new Sample(input);
        }
    }
    private static Vector3 Read3(BinaryReader r)
    {
        Vector3 v = new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        if (!(v.sqrMagnitude < 512f * 512f)) throw new InvalidDataException("Invalid vector");
        return v;
    }
    private static Quaternion Read4(BinaryReader r)
    {
        float x=r.ReadSingle(), y=r.ReadSingle(), z=r.ReadSingle(), w=r.ReadSingle();
        if (!(Math.Abs(x*x+y*y+z*z+w*w-1) < .0002f)) throw new InvalidDataException("Invalid quaternion");
        return new Quaternion(x,y,z,w);
    }
    private static Track[] Load()
    {
        using var stream = typeof(Stage).Assembly.GetManifestResourceStream("Daybreak.flight")
            ?? throw new InvalidDataException("Missing flight.bin");
        using var input = new BinaryReader(stream);
        if (input.ReadUInt32()!=0x37304244 || input.ReadInt32()!=16 ||
            input.ReadInt32()!=Frames || input.ReadInt32()!=Rate) throw new InvalidDataException("Incompatible flight");
        var tracks = new Track[16];
        int total = tracks.Length;
        for (int i=0; i<tracks.Length; ++i)
        {
            tracks[i] = new Track(input);
            total += tracks[i].Pieces.Length;
        }
        if (stream.Position != stream.Length || total > 560) throw new InvalidDataException("Check flight budget");
        return tracks;
    }

    private readonly List<AdminToy> owned = new(530);
    private readonly PrimitiveObjectToy[] roots = new PrimitiveObjectToy[16];
    private readonly bool[] lastVisible = new bool[16];
    private readonly Vector3[] lastLocation = new Vector3[16];
    private readonly Quaternion[] lastRotation = new Quaternion[16];
    private readonly bool lite;
    private int group, piece = -1, cursor, currentFrame = -1;
    private WaypointToy? waypoint;
    private bool prepared, hidden, disposed;
    internal Stage(bool lite = false) { this.lite = lite; }
    internal bool Ready => !disposed && !hidden && group == roots.Length;
    internal int Count => owned.Count;
    internal bool Lite => lite;
    internal bool Disposing => hidden && !disposed;
    private static bool Include(int g, int index, Part p)
    {
        if (p.Kind == 3) return true;
        return g switch
        {
            0 => index % 6 is 0 or 2 or 4 || (index / 6) % 2 == 0,
            1 => index % 2 == 0,
            4 => !(p.Size.x < .03f && index % 2 == 1) && !(p.Size.x < .05f && p.Size.y < .6f && index % 2 == 1),
            5 => Math.Max(p.Size.x, Math.Max(p.Size.y, p.Size.z)) >= .85f || index % 2 == 0,
            7 => index < 5 || index % 2 == 0,
            8 => index == 0 || Math.Max(p.Size.x, Math.Max(p.Size.y, p.Size.z)) >= 5f || index % 2 == 0,
            12 or 13 => index % 2 == 0,
            _ => true
        };
    }
    private static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
    private static bool Fits(Vector3 p)
    {
        var rp = new RelativePosition(p);
        return rp.WaypointId!=0 && !rp.OutOfRange && (rp.Position-p).sqrMagnitude < .0001f;
    }
    private static bool CanPlace() => Fits(Eye) && Fits(Eye - Vector3.up * 1.5f);

    private T Own<T>(T? toy) where T:AdminToy
    {
        if (toy == null) throw new InvalidOperationException("无法创建放映物件。");
        owned.Add(toy);
        return toy;
    }
    internal static bool Live(AdminToy toy)
    {
        if (toy.IsDestroyed) return false;
        var obj = toy.Base;
        uint id = obj.netId;
        return id!=0 && NetworkServer.spawned.TryGetValue(id, out var identity) &&
               ReferenceEquals(identity,obj.netIdentity);
    }
    internal static void Spawn(AdminToy toy)
    {
        toy.Spawn();
        if (!Live(toy)) throw new InvalidOperationException("物件未登记到网络。");
    }
    internal static void Release(AdminToy toy)
    {
        if (toy.IsDestroyed) return;
        if (Live(toy)) toy.Destroy();
        else UnityEngine.Object.Destroy(toy.GameObject);
    }
    private void Mount(Part p, Transform parent)
    {
        AdminToy next;
        if (p.Kind == 3)
        {
            var lamp = Own(LightSourceToy.Create(p.Position, p.Rotation, Vector3.one, parent, false));
            lamp.Color=p.Color;
            lamp.Range=p.Size.x;
            lamp.Intensity=p.Size.y;
            lamp.Type=LightType.Point;
            lamp.ShadowType=LightShadows.None;
            next=lamp;
        }
        else
        {
            var size=p.Size;
            if (p.Kind==2) size.y*=.5f;
            var mesh=Own(PrimitiveObjectToy.Create(p.Position,p.Rotation,size,parent,false));
            mesh.Type=p.Kind switch { 1=>PrimitiveType.Sphere, 2=>PrimitiveType.Cylinder, _=>PrimitiveType.Cube };
            mesh.Flags=Flags.Visible;
            mesh.Color=p.Color;
            next=mesh;
        }
        next.IsStatic=true;
        next.MovementSmoothing=0;
        Spawn(next);
    }
    internal void Build(int allowance)
    {
        if (disposed || hidden) throw new ObjectDisposedException(nameof(Stage));
        if (!prepared)
        {
            if (!CanPlace())
            {
                waypoint=Own(WaypointToy.Create(Eye,Quaternion.identity,Vector3.one,null,false));
                waypoint.BoundsSize=new Vector3(9,9,9);
                waypoint.PriorityBias=2;
                waypoint.IsStatic=false;
                waypoint.VisualizeBounds=false;
                Spawn(waypoint);
            }
            prepared=true;
            return;
        }
        if (!CanPlace() || (waypoint != null && !Live(waypoint)))
            throw new InvalidOperationException("地图未能建立有效坐标。");
        while (!Ready && allowance > 0)
        {
            var track=Film.Value[group];
            if (piece<0)
            {
                var initial=track.Samples[0];
                var root=roots[group]=Own(PrimitiveObjectToy.Create(initial.Visible ? Eye+initial.Location : Park,
                    initial.Rotation,Vector3.one,null,false));
                root.Type=PrimitiveType.Cube;
                root.Flags=Flags.None;
                root.IsStatic=false;
                root.SyncInterval=0;
                root.MovementSmoothing=0;
                Spawn(root);
                lastVisible[group]=initial.Visible;
                lastLocation[group]=initial.Location;
                lastRotation[group]=initial.Rotation;
                --allowance;
            }
            else
            {
                var part = track.Pieces[piece];
                if (!lite || Include(group, piece, part))
                {
                    Mount(part, roots[group].Transform);
                    --allowance;
                }
            }
            if (++piece==track.Pieces.Length) { ++group; piece=-1; }
        }
        if (Ready)
            foreach (var node in owned)
                if (!Live(node)) throw new InvalidOperationException("装配期间丢失物件。");
    }
    internal void Animate(float t)
    {
        if (!Ready || (waypoint!=null && !Live(waypoint))) throw new InvalidOperationException("摄影棚已失效。");
        int frame=Math.Min(Frames-1, Math.Max(0, (int)(t*Rate+.0001f)));
        if (currentFrame==frame) return;
        currentFrame=frame;
        // Sample the larger population incrementally. Always check the moving parents.
        int checks = Math.Min(20, owned.Count);
        for (int n=0; n<checks; n++)
        {
            if (!Live(owned[cursor])) throw new InvalidOperationException("布景已被回收。");
            cursor=(cursor+1)%owned.Count;
        }
        for (int i=0; i<roots.Length; ++i)
        {
            var root=roots[i];
            if (!Live(root)) throw new InvalidOperationException("场景根节点已被回收。");
            bool wasVisible = lastVisible[i];
            var now=Film.Value[i].Samples[frame];
            if (now.Visible)
            {
                var delta=(lastLocation[i]-now.Location).sqrMagnitude;
                byte smooth=!wasVisible || delta>4 || i>=12 ? (byte)0 : (byte)34;
                if (root.MovementSmoothing!=smooth) root.MovementSmoothing=smooth;
                if (!wasVisible || delta>1e-6f)
                {
                    root.Position=Eye+now.Location;
                    lastLocation[i]=now.Location;
                }
                if (!wasVisible || Math.Abs(Dot(lastRotation[i], now.Rotation)) < .9999995f)
                {
                    root.Rotation=now.Rotation;
                    lastRotation[i]=now.Rotation;
                }
                lastVisible[i]=true;
            }
            else if (wasVisible)
            {
                root.MovementSmoothing=0;
                root.Position=Park;
                lastVisible[i]=false;
            }
        }
    }
    internal void HideAll()
    {
        if (disposed || hidden) return;
        hidden = true;
        for (int i = 0; i < roots.Length; ++i)
        {
            var root = roots[i];
            if (root == null || !Live(root)) continue;
            try
            {
                root.MovementSmoothing = 0;
                root.Position = Park;
                lastVisible[i] = false;
            }
            catch { }
        }
    }
    private static void SafeRelease(AdminToy toy)
    {
        try { Release(toy); }
        catch
        {
            try { Release(toy); }
            catch (Exception ex) { Log.Warn("[Daybreak] 回收物件时异常。" + ex.Message); }
        }
    }
    internal bool DisposeStep(int allowance)
    {
        if (disposed) return true;
        HideAll();
        int budget = Math.Max(1, allowance);
        while (owned.Count > 0 && budget-- > 0)
        {
            int last = owned.Count - 1;
            var toy = owned[last];
            owned.RemoveAt(last);
            SafeRelease(toy);
        }
        if (owned.Count == 0) disposed = true;
        return disposed;
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed=true;
        hidden=true;
        for (int i=owned.Count-1; i>=0; --i)
            SafeRelease(owned[i]);
        owned.Clear();
    }
}