using System;
using System.Collections.Generic;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Mirror;
using Q = System.Numerics.Quaternion;
using V = System.Numerics.Vector3;

namespace UnityEngine
{
    internal sealed class CharacterController;
    internal static class Physics
    {
        private static readonly HashSet<(CharacterController,CharacterController)> ignored = new();
        internal static bool GetIgnoreCollision(CharacterController a, CharacterController b) =>
            ignored.Contains((a,b)) || ignored.Contains((b,a));
        internal static void IgnoreCollision(CharacterController a, CharacterController b, bool ignore)
        {
            if (ignore) ignored.Add((a,b));
            else { ignored.Remove((a,b)); ignored.Remove((b,a)); }
        }
    }
    internal struct Vector2(float a, float b) { internal float x = a, y = b; }
    internal struct Vector3(float a, float b, float c)
    {
        internal float x = a, y = b, z = c;
        internal static Vector3 zero => default;
        internal static Vector3 one => new(1,1,1);
        internal static Vector3 up => new(0,1,0);
        internal static Vector3 forward => new(0,0,1);
        internal float sqrMagnitude => x*x + y*y + z*z;
        internal float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public static Vector3 operator -(Vector3 a,Vector3 b) => new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator +(Vector3 a,Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator *(Vector3 a,float f) => new(a.x*f,a.y*f,a.z*f);
        internal static Vector3 Scale(Vector3 a,Vector3 b) => new(a.x*b.x,a.y*b.y,a.z*b.z);
    }
    internal struct Quaternion(Q value)
    {
        private readonly Q raw = value;
        internal float x=>raw.X; internal float y=>raw.Y; internal float z=>raw.Z; internal float w=>raw.W;
        internal static Quaternion identity => new(Q.Identity);
        internal static Quaternion Euler(float x,float y,float z) =>
            new(Q.CreateFromYawPitchRoll(y*MathF.PI/180,x*MathF.PI/180,z*MathF.PI/180));
        internal static Quaternion Euler(Vector3 a) => Euler(a.x,a.y,a.z);
        public static Quaternion operator *(Quaternion a,Quaternion b) => new(a.raw*b.raw);
        public static Vector3 operator *(Quaternion a,Vector3 b)
        {
            var c=V.Transform(new V(b.x,b.y,b.z),a.raw);
            return new(c.X,c.Y,c.Z);
        }
    }
    internal sealed class Transform
    {
        internal Transform? parent;
        internal Vector3 localPosition;
        internal Quaternion localRotation = Quaternion.identity;
        internal Vector3 localScale = Vector3.one;
        internal Vector3 lossyScale => parent == null ? localScale : Vector3.Scale(parent.lossyScale,localScale);
        internal Vector3 position => parent == null ? localPosition :
            parent.position + parent.rotation * Vector3.Scale(parent.lossyScale,localPosition);
        internal Quaternion rotation => parent == null ? localRotation : parent.rotation * localRotation;
        internal Vector3 forward => rotation * Vector3.forward;
    }
    internal record struct Color(float r,float g,float b,float a);
    internal record struct Color32(byte r,byte g,byte b,byte a)
    {
        public static implicit operator Color(Color32 v)=>new(v.r/255f,v.g/255f,v.b/255f,v.a/255f);
    }
    internal enum PrimitiveType { Cube, Cylinder, Sphere }
    internal enum LightType { Point }
    internal enum LightShadows { None }
}
namespace AdminToys { internal enum PrimitiveFlags { None, Visible } }
namespace CustomPlayerEffects { internal sealed class Ensnared { internal int Intensity; internal float Duration; } }
namespace PlayerRoles
{
    internal enum RoleSpawnFlags { None, AssignInventory, UseSpawnpoint }
}
namespace PlayerRoles.FirstPersonControl
{
    internal enum PlayerMovementState { Walking }
    internal class IFpcRole { internal readonly Movement FpcModule = new(); }
    internal class Movement { internal readonly CharacterController CharController = new(); internal PlayerMovementState CurrentMovementState; internal readonly FpcMotor Motor=new(); }
    internal class FpcMotor { internal bool MovementDetected; }
}
namespace LabApi.Events.Arguments.PlayerEvents { internal record PlayerChangingRoleEventArgs(Player Player); }
namespace LabApi.Events.Arguments.ServerEvents
{
    internal record RoundStartingEventArgs;
    internal record RoundEndingConditionsCheckEventArgs;
}
namespace LabApi.Features.Wrappers
{
    internal static class Round
    {
        private static bool locked;
        internal static bool FailUnlockOnce;
        internal static bool IsLocked
        {
            get => locked;
            set
            {
                if (!value && FailUnlockOnce)
                {
                    FailUnlockOnce = false;
                    throw new Exception("模拟临时锁失效");
                }
                locked = value;
            }
        }
        internal static bool IsRoundInProgress { get; set; } = true;
    }

    internal sealed class Item { internal bool IsDestroyed { get; set; } }
    internal sealed partial class Player
    {
        internal int LifeId { get; set; } = 12;
        internal bool IsDummy { get; set; }
        internal bool IsHuman { get; set; } = true;
        internal bool IsSpectatable { get; set; } = true;
        internal bool IsGodModeEnabled { get; set; }
        internal bool IsNoclipEnabled { get; set; }
        internal bool IsDisarmed { get; set; }
        internal Item? CurrentItem { get; set; }
        internal readonly List<Item> Items = new();
        internal object RoleBase { get; set; } = new IFpcRole();
        private Vector3 location = new(4,3,7);
        internal bool FailRestoreOnce;
        internal Vector3 Position
        {
            get => location;
            set
            {
                if (FailRestoreOnce)
                {
                    FailRestoreOnce = false;
                    throw new Exception("模拟观众恢复失败");
                }
                location = value;
            }
        }
        internal Vector3 Gravity { get; set; } = new(0,-18,0);
        internal Vector2 LookRotation { get; set; } = new(-8,27);
        internal readonly Transform Camera = new(){localPosition=new(4,3.65f,7)};
        internal readonly Ensnared Hold = new();
        internal RoleSpawnFlags Flags = RoleSpawnFlags.AssignInventory;
        internal bool Cleared;
        internal static bool FailEnter { get; set; }
        internal static bool FailRole { get; set; }
        internal static Player? Get(ReferenceHub hub) => List.Find(p=>p.ReferenceHub == hub);
        internal void SetRole(RoleTypeId role,RoleChangeReason reason,RoleSpawnFlags flags)
        {
            if (FailRole) throw new Exception("角色分配失败");
            Flags=flags;
            LabApi.Events.Handlers.PlayerEvents.Change(this,role,reason);
        }
        internal void ClearInventory(bool clearAmmo,bool clearItems) => Cleared = clearAmmo && clearItems;
        internal bool TryGetEffect(out Ensnared e){e=Hold;return true;}
        internal void EnableEffect<T>(byte value,float duration,bool add)
        {
            Hold.Intensity=value;
            Hold.Duration=duration;
            if (FailEnter) throw new Exception("设置临时状态失败");
        }
        internal void DisableEffect<T>() { Hold.Intensity=0; Hold.Duration=0; }
    }

    internal abstract class AdminToy
    {
        internal static readonly List<AdminToy> List = new();
        internal static int FailAfter { get; set; } = -1;
        internal static bool FailRemovalOnce { get; set; }
        internal static int Peak { get; set; }
        internal Transform Transform { get; } = new();
        internal Vector3 Position { get=>Transform.localPosition; set=>Transform.localPosition=value; }
        internal Quaternion Rotation { get=>Transform.localRotation; set=>Transform.localRotation=value; }
        internal Vector3 Scale { get=>Transform.localScale; set=>Transform.localScale=value; }
        internal bool IsStatic { get; set; }
        internal float SyncInterval { get; set; }
        internal byte MovementSmoothing { get; set; }
        internal bool IsDestroyed { get; private set; }
        protected static T Make<T>(T toy,Vector3 p,Quaternion q,Vector3 scale,Transform? parent,bool spawn) where T:AdminToy
        {
            toy.Transform.parent=parent;
            toy.Position=p; toy.Rotation=q; toy.Scale=scale;
            if (spawn) toy.Spawn();
            return toy;
        }
        internal void Spawn()
        {
            if (FailAfter>=0 && List.Count>=FailAfter) throw new Exception("模拟生成中断");
            List.Add(this);
            Peak=Math.Max(Peak,List.Count);
        }
        internal void Destroy()
        {
            if (FailRemovalOnce) { FailRemovalOnce=false; throw new Exception("模拟移除中断"); }
            List.Remove(this); IsDestroyed=true;
        }
    }
    internal sealed class PrimitiveObjectToy:AdminToy
    {
        internal PrimitiveType Type { get; set; }
        internal AdminToys.PrimitiveFlags Flags { get; set; }
        internal Color Color { get; set; }
        internal static PrimitiveObjectToy Create(Vector3 p,Quaternion r,Vector3 s,Transform? parent,bool spawn) =>
            Make(new PrimitiveObjectToy(),p,r,s,parent,spawn);
    }
    internal sealed class LightSourceToy:AdminToy
    {
        internal LightType Type { get; set; }
        internal LightShadows ShadowType { get; set; }
        internal Color Color { get; set; }
        internal float Intensity { get; set; }
        internal float Range { get; set; }
        internal static LightSourceToy Create(Vector3 p,Transform? parent,bool spawn) =>
            Make(new LightSourceToy(),p,Quaternion.identity,Vector3.one,parent,spawn);
    }
    internal sealed class WaypointToy:AdminToy
    {
        internal Vector3 BoundsSize { get; set; }
        internal float PriorityBias { get; set; }
        internal bool VisualizeBounds { get; set; }
        internal static WaypointToy Create(Vector3 p,Quaternion r,Vector3 s,Transform? parent,bool spawn) =>
            Make(new WaypointToy(),p,r,s,parent,spawn);
    }
}

namespace RelativePositioning
{
    internal readonly struct RelativePosition(Vector3 pos)
    {
        internal static bool OutOfBounds { get; set; }
        internal bool OutOfRange => OutOfBounds;
        internal byte WaypointId
        {
            get
            {
                byte id = 0;
                foreach (var anchor in AdminToy.List.OfType<WaypointToy>())
                {
                    ++id;
                    var d = Position - anchor.Position;
                    var limits = anchor.BoundsSize * .5f;
                    if (Math.Abs(d.x) <= limits.x && Math.Abs(d.y) <= limits.y && Math.Abs(d.z) <= limits.z)
                        return id;
                }
                return 0;
            }
        }
        internal readonly Vector3 Position=pos;
    }
}

public sealed partial class ReferenceHub
{
    internal bool IsDummy { get; set; }
    internal ReferenceHub gameObject => this;
    internal readonly NetworkIdentity networkIdentity = new();
}
namespace Mirror
{
    internal class NetworkConnection(int id) { internal readonly int connectionId=id; }
    internal class NetworkIdentity { internal NetworkConnection? connectionToClient; }
    internal static class NetworkServer
    {
        internal static bool FailOnce { get; set; }
        internal static readonly Dictionary<int,NetworkConnection> connections=new();
        internal static void RemoveConnection(int id) => connections.Remove(id);
        internal static void Destroy(ReferenceHub hub)
        {
            if (FailOnce) { FailOnce=false; throw new Exception("模拟移除假人失败"); }
            var p=Player.Get(hub);
            if (p==null) return;
            if (!hub.IsDummy) throw new Exception("误删真人");
            p.IsDestroyed=true;
            Player.List.Remove(p);
            LabApi.Events.Handlers.PlayerEvents.Leave(p);
        }
    }
}
namespace NetworkManagerUtils.Dummies
{
    internal sealed class DummyNetworkConnection(int id):NetworkConnection(id);
    internal static class DummyUtils
    {
        private static int next=499;
        internal static int Budget { get; set; } = -1;
        internal static ReferenceHub SpawnDummy(string nickname)
        {
            if (Budget==0) throw new Exception("模拟演员上限");
            if (Budget>0) Budget--;
            var p=new Player(++next,nickname,1){ IsDummy = true, IsPlayer = false };
            p.ReferenceHub.IsDummy=true;
            var conn=new DummyNetworkConnection(next);
            p.ReferenceHub.networkIdentity.connectionToClient=conn;
            NetworkServer.connections[next]=conn;
            Player.List.Add(p);
            return p.ReferenceHub;
        }
    }
}
