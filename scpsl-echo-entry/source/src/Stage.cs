using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using RelativePositioning;
using UnityEngine;
using Flags=AdminToys.PrimitiveFlags;
using Logger=LabApi.Features.Console.Logger;
using N=System.Numerics;

namespace EchoEntry;

// A wave shares one set of network objects. Geometry is static in the local axes
// of a few moving, invisible parents. Nothing in the set has a collider.
internal sealed class Stage : IDisposable
{
    internal static readonly Vector3 Eye = new(-243,318,251);
    private static readonly Vector3 Park = Eye + new Vector3(0,155,0);
    private readonly Sequence sequence = new();
    private readonly List<AdminToy> inventory = new();
    private readonly List<Parent> mounted = new();
    private WaypointToy? waypoint;
    private int groupIndex, pieceIndex = -1, checkCursor;
    private bool prepared, disposed;
    internal bool Ready => groupIndex == sequence.World.Groups.Count;
    internal int Count => inventory.Count;

    private static Vector3 ToUnity(N.Vector3 p) => new(p.X,p.Y,p.Z);
    private static Quaternion ToUnity(N.Quaternion q) => new(q.X,q.Y,q.Z,q.W);
    private static Color Ink(uint c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);

    private sealed class Parent
    {
        internal readonly Rig Node;
        internal readonly PrimitiveObjectToy Toy;
        private N.Vector3 prior;
        private N.Quaternion rotation;
        private bool shown;
        internal Parent(Rig node, PrimitiveObjectToy toy) { Node=node; Toy=toy; }
        internal void Sync()
        {
            if(Toy.IsDestroyed) throw new InvalidOperationException("场景根节点已移除。");
            if(!Node.Visible)
            {
                if(!shown)return;
                Toy.MovementSmoothing=0;
                Toy.Position=Park;
                shown=false;
                return;
            }
            bool step=!shown || N.Vector3.DistanceSquared(Node.P,prior)>9 || Math.Abs(N.Quaternion.Dot(Node.Q,rotation))<.97f;
            byte smoothing=step || Node.Name=="light-leak" || Node.Name=="blink" ? (byte)0 : (byte)46;
            if(Toy.MovementSmoothing!=smoothing)Toy.MovementSmoothing=smoothing;
            if(!shown || prior!=Node.P)Toy.Position=Eye+ToUnity(Node.P);
            if(!shown || rotation!=Node.Q)Toy.Rotation=ToUnity(Node.Q);
            prior=Node.P; rotation=Node.Q; shown=true;
        }
    }

    private T Own<T>(T? part) where T:AdminToy
    {
        if(part==null)throw new InvalidOperationException("服务器无法创建舞台物件。");
        inventory.Add(part);
        return part;
    }
    private static bool Fits(Vector3 p)
    {
        var rp=new RelativePosition(p);
        return rp.WaypointId!=0 && !rp.OutOfRange && (rp.Position-p).sqrMagnitude<.0001f;
    }
    private static bool CanPlace() => Fits(Eye) && Fits(Eye-Vector3.up*1.5f);
    private void Prepare()
    {
        if(!CanPlace())
        {
            waypoint=Own(WaypointToy.Create(Eye,Quaternion.identity,Vector3.one,null,false));
            waypoint.BoundsSize=new Vector3(9,9,9);
            waypoint.PriorityBias=2;
            waypoint.IsStatic=false;
            waypoint.VisualizeBounds=false;
            waypoint.Spawn();
        }
        sequence.At(0);
        prepared=true;
    }
    private void ParentFor(Rig node)
    {
        var root=Own(PrimitiveObjectToy.Create(Park,Quaternion.identity,Vector3.one,null,false));
        root.Type=PrimitiveType.Cube;
        root.Flags=Flags.None;
        root.IsStatic=false;
        root.SyncInterval=0;
        root.MovementSmoothing=0;
        root.Spawn();
        var entry = new Parent(node,root);
        mounted.Add(entry);
        entry.Sync();
    }

    private void Add(Part part, Transform parent)
    {
        var p=ToUnity(part.P);
        var q=ToUnity(part.Q);
        AdminToy toy;
        if(part.Shape=="light")
        {
            var source=Own(LightSourceToy.Create(p,q,Vector3.one,parent,false));
            source.Type=LightType.Point;
            source.ShadowType=LightShadows.None;
            source.Intensity=part.Intensity;
            source.Color=Ink(part.Color);
            source.Range=part.Range;
            toy=source;
        }
        else
        {
            var s=ToUnity(part.S);
            if(part.Shape=="tube")s.y*=.5f;
            var mesh=Own(PrimitiveObjectToy.Create(p,q,s,parent,false));
            mesh.Flags=Flags.Visible;
            mesh.Type=part.Shape switch { "ball"=>PrimitiveType.Sphere, "tube"=>PrimitiveType.Cylinder, _=>PrimitiveType.Cube };
            mesh.Color=Ink(part.Color);
            toy=mesh;
        }
        toy.IsStatic=true;
        toy.SyncInterval=.033f;
        toy.MovementSmoothing=0;
        toy.Spawn();
    }

    internal void Build(int allowance)
    {
        if(disposed)throw new ObjectDisposedException(nameof(Stage));
        if(!prepared){ Prepare(); return; }
        if(!CanPlace())throw new InvalidOperationException("本地图无法编码摄影棚坐标，已取消传送。");
        while(!Ready && allowance-->0)
        {
            Rig g=sequence.World.Groups[groupIndex];
            if(pieceIndex<0)ParentFor(g);
            else Add(g.Parts[pieceIndex],mounted[groupIndex].Toy.Transform);
            if(++pieceIndex==g.Parts.Count){ pieceIndex=-1; groupIndex++; }
        }
    }
    internal void Animate(float t, bool pulse)
    {
        if(!Ready || disposed || (waypoint!=null && waypoint.IsDestroyed))
            throw new InvalidOperationException("舞台已不可用。");
        int checks = Math.Min(20, inventory.Count);
        for(int n=0; n<checks; n++)
        {
            if(inventory[checkCursor].IsDestroyed)
                throw new InvalidOperationException("静态舞台物件已被外部回收。");
            checkCursor = (checkCursor + 1) % inventory.Count;
        }
        sequence.At(t,pulse);
        foreach(var parent in mounted)parent.Sync();
    }

    internal void DisposeStage()
    {
        if(disposed)return;
        disposed=true;
        for(int i=inventory.Count-1;i>=0;i--)
        {
            try { if(!inventory[i].IsDestroyed)inventory[i].Destroy(); }
            catch(Exception e)
            {
                try { if(!inventory[i].IsDestroyed)inventory[i].Destroy(); }
                catch { Logger.Warn("[EchoEntry] 舞台物件回收失败。" + e.Message); }
            }
        }
        inventory.Clear(); mounted.Clear();
    }
    public void Dispose() => DisposeStage();
}
