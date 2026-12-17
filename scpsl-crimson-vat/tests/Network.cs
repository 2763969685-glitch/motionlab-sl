using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using LabApi.Features.Wrappers;

namespace AdminToys
{
    [Flags] internal enum PrimitiveFlags { None = 0, Collidable = 1, Visible = 2 }
}

namespace UnityEngine
{
    internal enum LightType { Point, Spot }
    internal enum LightShadows { None, Hard }
    internal enum PrimitiveType { Sphere = 0, Capsule = 1, Cylinder = 2, Cube = 3 }

    internal readonly record struct Color(byte R, byte G, byte B, byte A)
    {
        internal uint Packed => (uint)((R << 24) | (G << 16) | (B << 8) | A);
    }

    internal readonly record struct Color32(byte R, byte G, byte B, byte A)
    {
        public static implicit operator Color(Color32 c) => new(c.R, c.G, c.B, c.A);
    }

    internal record struct Vector2(float x, float y);

    internal record struct Vector3(float x, float y, float z)
    {
        internal static Vector3 zero => default;
        internal static Vector3 one => new(1, 1, 1);
        internal static Vector3 up => new(0, 1, 0);
        internal float sqrMagnitude => x * x + y * y + z * z;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float k) => new(a.x * k, a.y * k, a.z * k);
    }

    internal readonly record struct Quaternion(float x, float y, float z, float w)
    {
        internal static Quaternion identity => new(0, 0, 0, 1);
    }

    internal sealed class Transform
    {
        internal AdminToy? Owner { get; }
        internal Vector3 position;
        internal Transform(AdminToy? owner = null) => Owner = owner;
    }

    internal static class Time
    {
        internal static float realtimeSinceStartup;
    }

    internal sealed class CharacterController { }

    internal static class Physics
    {
        internal static readonly HashSet<(CharacterController, CharacterController)> Ignored = new();
        internal static void IgnoreCollision(CharacterController a, CharacterController b, bool ignore)
        {
            if (ignore) Ignored.Add((a, b));
            else Ignored.Remove((a, b));
        }
    }

    internal static class Object
    {
        internal static void Destroy(AdminToy toy) => toy.Destroy();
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
            bool linked = World.AllowWaypoint && World.All.OfType<WaypointToy>().Any(x => x.Spawned &&
                !x.IsDestroyed && (x.Position - p).sqrMagnitude <= x.BoundsSize.y * x.BoundsSize.y / 4f);
            WaypointId = World.MapSupports || linked ? 1 : 0;
            OutOfRange = World.OutOfRange;
            Position = World.BadRoundTrip ? p + new Vector3(0.1f, 0, 0) : p;
        }
    }
}

namespace Mirror
{
    internal static class NetworkServer
    {
        internal static readonly Dictionary<uint, object> spawned = new();
    }
}

namespace LabApi.Features.Wrappers
{
    internal static class World
    {
        internal static readonly List<AdminToy> All = new();
        internal static readonly List<int> Deaths = new();
        internal static int FailAt = -1, NullAt = -1, SilentFail = -1;
        internal static bool MapSupports = true, AllowWaypoint = true, BadRoundTrip = false, OutOfRange = false;

        internal static void Reset(bool mapSupports = true)
        {
            if (All.Any(x => !x.IsDestroyed))
                throw new Exception($"Leaked {All.Count(x => !x.IsDestroyed)} toys from previous test!");
            All.Clear();
            Deaths.Clear();
            Mirror.NetworkServer.spawned.Clear();
            SpeakerToy.List.Clear();
            SpeakerToy.ResetTransmitters();
            FailAt = NullAt = SilentFail = -1;
            MapSupports = mapSupports;
            AllowWaypoint = true;
            BadRoundTrip = OutOfRange = false;
        }
    }

    internal sealed class NativeToy
    {
        internal uint netId;
        internal object netIdentity = new();
    }

    internal abstract class AdminToy
    {
        internal readonly NativeToy Base = new();
        internal AdminToy GameObject => this;
        internal int Id { get; private set; }
        internal Transform Transform { get; }
        internal Transform? Parent { get; private set; }
        internal bool IsDestroyed { get; private set; }
        internal bool Spawned { get; private set; }
        internal bool IsStatic { get; set; }
        internal float SyncInterval { get; set; }
        internal byte MovementSmoothing { get; set; }
        internal int PosWrites { get; private set; }
        internal int RotWrites { get; private set; }

        private Vector3 at;
        private Quaternion facing;
        internal Vector3 Position { get => at; set { at = value; PosWrites++; } }
        internal Quaternion Rotation { get => facing; set { facing = value; RotWrites++; } }
        internal Vector3 Scale { get; private set; }

        protected AdminToy() => Transform = new Transform(this);

        protected static T? New<T>(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) where T : AdminToy, new()
        {
            if (World.All.Count == World.NullAt) return null;
            var obj = new T { Id = World.All.Count, Parent = parent, at = p, facing = q, Scale = s };
            World.All.Add(obj);
            if (spawn) obj.Spawn();
            return obj;
        }

        internal void Spawn()
        {
            if (Spawned || IsDestroyed || (Parent?.Owner != null && !Parent.Owner.Spawned))
                throw new Exception("Invalid AdminToy spawn order.");
            if (Id == World.FailAt) throw new InvalidOperationException("Simulated spawn failure.");
            if (Id == World.SilentFail) return;
            Base.netId = (uint)Id + 1;
            Mirror.NetworkServer.spawned.Add(Base.netId, Base.netIdentity);
            Spawned = true;
            if (this is SpeakerToy speaker) SpeakerToy.List.Add(speaker);
        }

        internal void Destroy()
        {
            if (IsDestroyed) throw new Exception("Double destroy.");
            if (Mirror.NetworkServer.spawned.TryGetValue(Base.netId, out var found) && ReferenceEquals(found, Base.netIdentity))
                Mirror.NetworkServer.spawned.Remove(Base.netId);
            IsDestroyed = true;
            if (this is SpeakerToy speaker) SpeakerToy.List.Remove(speaker);
            World.Deaths.Add(Id);
        }
    }

    internal sealed class WaypointToy : AdminToy
    {
        internal Vector3 BoundsSize { get; set; }
        internal float PriorityBias { get; set; }
        internal bool VisualizeBounds { get; set; } = true;
        internal static WaypointToy? Create(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) =>
            New<WaypointToy>(p, q, s, parent, spawn);
    }

    internal sealed class PrimitiveObjectToy : AdminToy
    {
        internal PrimitiveType Type { get; set; }
        internal AdminToys.PrimitiveFlags Flags { get; set; } = AdminToys.PrimitiveFlags.Collidable;
        internal Color Color { get; set; }
        internal static PrimitiveObjectToy? Create(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) =>
            New<PrimitiveObjectToy>(p, q, s, parent, spawn);
    }

    internal sealed class LightSourceToy : AdminToy
    {
        internal LightType Type { get; set; } = LightType.Spot;
        internal LightShadows ShadowType { get; set; } = LightShadows.Hard;
        internal Color Color { get; set; }
        internal float Range { get; set; }
        internal int IntensityWrites { get; private set; }
        private float intensity;
        internal float Intensity { get => intensity; set { intensity = value; IntensityWrites++; } }
        internal static LightSourceToy? Create(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) =>
            New<LightSourceToy>(p, q, s, parent, spawn);
    }

    internal sealed class SpeakerToy : AdminToy
    {
        internal static readonly List<SpeakerToy> List = new();
        private static readonly Dictionary<byte, Audio.AudioTransmitter> Transmitters = new();
        internal byte ControllerId { get; set; }
        internal bool IsSpatial { get; set; }
        internal float Volume { get; set; }
        internal static SpeakerToy? Create(Vector3 p, Transform? parent, bool spawn) =>
            New<SpeakerToy>(p, Quaternion.identity, Vector3.one, parent, spawn);
        internal static Audio.AudioTransmitter GetTransmitter(byte id)
        {
            if (!Transmitters.TryGetValue(id, out var tx)) Transmitters[id] = tx = new();
            return tx;
        }
        internal static void ResetTransmitters() => Transmitters.Clear();
    }
}
