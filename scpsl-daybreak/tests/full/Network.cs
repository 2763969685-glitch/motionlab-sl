// 模拟公开的 Unity 几何类型、坐标编码和生成/销毁生命周期。测试项目不会作为插件依赖。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using LabApi.Features.Wrappers;
using N = System.Numerics;

namespace AdminToys
{
    [Flags] internal enum PrimitiveFlags { None=0, Visible=1, Collidable=2 }
}

namespace UnityEngine
{
    internal enum LightType { Point, Spot }
    internal enum LightShadows { None, Hard }
    internal enum PrimitiveType { Cube, Cylinder, Sphere }
    internal readonly record struct Color(byte R,byte G,byte B,byte A)
    {
        internal uint Packed => (uint)(R<<16 | G<<8 | B);
    }
    internal readonly record struct Color32(byte R,byte G,byte B,byte A)
    {
        public static implicit operator Color(Color32 c)=> new(c.R,c.G,c.B,c.A);
    }
    internal record struct Vector3(float x,float y,float z)
    {
        internal static Vector3 zero => default;
        internal static Vector3 one => new(1,1,1);
        internal static Vector3 up => new(0,1,0);
        internal N.Vector3 Num => new(x,y,z);
        internal float sqrMagnitude => x*x+y*y+z*z;
        public static Vector3 operator +(Vector3 a,Vector3 b)=> new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=> new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float k)=> new(a.x*k,a.y*k,a.z*k);
    }
    internal readonly record struct Quaternion(float x,float y,float z,float w)
    {
        internal static Quaternion identity => new(0,0,0,1);
        internal N.Quaternion Num => new(x,y,z,w);
    }
    internal sealed class Transform(AdminToy owner)
    {
        internal AdminToy Owner { get; }=owner;
    }
}

namespace RelativePositioning
{
    internal readonly struct RelativePosition
    {
        internal readonly int WaypointId;
        internal readonly bool OutOfRange;
        internal readonly Vector3 Position;
        internal RelativePosition(Vector3 p)
        {
            bool linked=World.AllowWaypoint && World.All.OfType<WaypointToy>().Any(x=>x.Spawned &&
                !x.IsDestroyed && (x.Position-p).sqrMagnitude<=x.BoundsSize.y*x.BoundsSize.y/4);
            WaypointId=World.MapSupports||linked?1:0;
            OutOfRange=World.OutOfRange;
            Position=World.BadRoundTrip?p+new Vector3(.1f,0,0):p;
        }
    }
}

namespace LabApi.Features.Wrappers
{
    internal static class World
    {
        internal static readonly List<AdminToy> All=new();
        internal static readonly List<int> Deaths=new();
        internal static int FailAt, NullAt, ThrowOnDestroy;
        internal static bool MapSupports, AllowWaypoint, BadRoundTrip, OutOfRange;
        internal static void Reset(bool available=true)
        {
            if(All.Any(x=>!x.IsDestroyed))throw new Exception("test leaked toys");
            All.Clear();
            Deaths.Clear();
            FailAt=NullAt=ThrowOnDestroy=-1;
            MapSupports=available;
            AllowWaypoint=true;
            BadRoundTrip=OutOfRange=false;
        }
    }
    internal sealed class NativeToy
    {
        internal uint netId;
        internal object netIdentity=new();
    }
    internal abstract class AdminToy
    {
        internal readonly NativeToy Base=new();
        internal AdminToy GameObject => this;
        internal int Id {get;private set;}
        internal Transform Transform {get;}
        internal Transform? Parent {get;private set;}
        internal bool IsDestroyed {get;private set;}
        internal bool Spawned {get;private set;}
        internal bool IsStatic {get;set;}
        internal float SyncInterval {get;set;}
        internal byte MovementSmoothing {get;set;}
        private Vector3 at;
        private Quaternion facing;
        internal int Writes {get;private set;}
        internal Vector3 Position {get=>at;set {at=value; Writes++;}}
        internal Quaternion Rotation {get=>facing;set {facing=value; Writes++;}}
        internal Vector3 Scale {get;private set;}
        internal N.Vector3 WorldPosition => Parent==null?Position.Num:
            Parent.Owner.Position.Num+N.Vector3.Transform(Position.Num,Parent.Owner.Rotation.Num);

        protected AdminToy() => Transform=new Transform(this);
        protected static T? New<T>(Vector3 p,Quaternion q,Vector3 s,Transform? parent,bool spawn) where T:AdminToy,new()
        {
            if(World.All.Count==World.NullAt)return null;
            var obj=new T {Id=World.All.Count,Parent=parent,at=p,facing=q,Scale=s};
            World.All.Add(obj);
            if(spawn)obj.Spawn();
            return obj;
        }
        internal void Spawn()
        {
            if(Spawned||IsDestroyed||Parent!=null&&!Parent.Owner.Spawned)throw new Exception("invalid spawn order");
            if(Id==World.FailAt)throw new InvalidOperationException("simulated spawn failure");
            if(Id==SilentFail)return;
            Base.netId=(uint)Id+1;
            Mirror.NetworkServer.spawned.Add(Base.netId,Base.netIdentity);
            Spawned=true;
            if(this is SpeakerToy speaker) SpeakerToy.List.Add(speaker);
        }
        internal static int SilentFail=-1;
        internal void Destroy()
        {
            if(IsDestroyed)throw new Exception("double destroy");
            if(Id==World.ThrowOnDestroy)
            {
                World.ThrowOnDestroy=-1;
                throw new InvalidOperationException("one transient failure");
            }
            if (Mirror.NetworkServer.spawned.TryGetValue(Base.netId,out var found) && ReferenceEquals(found,Base.netIdentity))
                Mirror.NetworkServer.spawned.Remove(Base.netId);
            IsDestroyed=true;
            if(this is SpeakerToy speaker) SpeakerToy.List.Remove(speaker);
            World.Deaths.Add(Id);
        }
    }
    internal sealed class WaypointToy:AdminToy
    {
        internal Vector3 BoundsSize {get;set;}
        internal float PriorityBias {get;set;}
        internal bool VisualizeBounds {get;set;}=true;
        internal static WaypointToy? Create(Vector3 p,Quaternion q,Vector3 s,Transform? parent,bool spawn)=>
            New<WaypointToy>(p,q,s,parent,spawn);
    }
    internal sealed class PrimitiveObjectToy:AdminToy
    {
        internal PrimitiveType Type {get;set;}
        internal AdminToys.PrimitiveFlags Flags {get;set;}=AdminToys.PrimitiveFlags.Collidable;
        internal Color Color {get;set;}
        internal static PrimitiveObjectToy? Create(Vector3 p,Quaternion q,Vector3 s,Transform? parent,bool spawn)=>
            New<PrimitiveObjectToy>(p,q,s,parent,spawn);
    }
    internal sealed class LightSourceToy:AdminToy
    {
        internal LightType Type {get;set;}=LightType.Spot;
        internal LightShadows ShadowType {get;set;}=LightShadows.Hard;
        internal Color Color {get;set;}
        internal float Range {get;set;}
        internal float Intensity {get;set;}
        internal static LightSourceToy? Create(Vector3 p,Quaternion q,Vector3 s,Transform? parent,bool spawn)=>
            New<LightSourceToy>(p,q,s,parent,spawn);
    }
}

namespace Mirror
{
    internal static class NetworkServer
    {
        internal static readonly Dictionary<uint,object> spawned=new();
    }
}
namespace UnityEngine
{
    internal static class Object
    {
        internal static void Destroy(AdminToy toy) => toy.Destroy();
    }
}
