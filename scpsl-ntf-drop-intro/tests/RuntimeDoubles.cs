// Minimal offline host for RuntimeChecks.ps1. Never compile this into the plugin.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using UnityEngine;
using Q = System.Numerics.Quaternion;
using V = System.Numerics.Vector3;

[assembly: AssemblyVersion("2.0.0.0")]

public enum PlayerPermissions { PlayersManagement }

namespace UnityEngine
{
    public static class Time { public static double realtimeSinceStartupAsDouble; }
    public static class Object { public static void Destroy(object obj) { } }
    public enum LightType { Point }
    public enum LightShadows { None }
    public struct Vector2
    {
        public float x, y;
        public static Vector2 zero => default;
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => default;
        public static Vector3 one => new(1, 1, 1);
        public static Vector3 up => new(0, 1, 0);
        public float sqrMagnitude => x*x + y*y + z*z;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x, a.y+b.y, a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x, a.y-b.y, a.z-b.z);
        public static Vector3 operator *(Vector3 a, float f) => new(a.x*f, a.y*f, a.z*f);
    }
    public struct Quaternion
    {
        private Q _q;
        public float x => _q.X;
        public float y => _q.Y;
        public float z => _q.Z;
        public float w => _q.W;
        public Quaternion(float x, float y, float z, float w) { _q = new Q(x,y,z,w); }
        public static Quaternion identity => new(0,0,0,1);
        public static Quaternion Inverse(Quaternion q) => new() { _q = Q.Inverse(q._q) };
        public static float Dot(Quaternion a, Quaternion b) => Q.Dot(a._q, b._q);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new() { _q = a._q * b._q };
        public static Vector3 operator *(Quaternion a, Vector3 b)
        {
            var v = V.Transform(new V(b.x,b.y,b.z), a._q);
            return new Vector3(v.X,v.Y,v.Z);
        }
    }
    public struct Color
    {
        public float r, g, b;
        public Color(float r, float g, float b, float alpha) { this.r = r; this.g = g; this.b = b; }
    }
    public class Transform { public Vector3 position; }
    public class CharacterController { }
    public static class Physics
    {
        public static readonly HashSet<(CharacterController,CharacterController)> Pairs = new();
        public static bool GetIgnoreCollision(CharacterController a, CharacterController b) =>
            Pairs.Contains((a,b)) || Pairs.Contains((b,a));
        public static void IgnoreCollision(CharacterController a, CharacterController b, bool ignore)
        {
            if (ignore) Pairs.Add((a,b));
            else Pairs.Remove((a,b));
        }
    }
}

namespace RelativePositioning
{
    public struct RelativePosition
    {
        public static bool ForceOutOfRange;
        public bool OutOfRange;
        public byte WaypointId;
        public Vector3 Position { get; }
        public RelativePosition(Vector3 value)
        {
            Position = value;
            OutOfRange = ForceOutOfRange;
            WaypointId = (byte)(AdminToy.Live.OfType<WaypointToy>().Any() ? 1 : 0);
        }
    }
}

namespace PlayerRoles.FirstPersonControl
{
    public interface IFpcRole { Movement FpcModule { get; } }
    public class Movement { public CharacterController CharController { get; } = new(); }
    public class Role : IFpcRole
    {
        public Movement FpcModule { get; } = new();
        public string ServerSpawnReason { get; set; } = "Respawn";
    }
}

namespace CustomPlayerEffects
{
    public class Status { public byte Intensity { get; set; } public float Duration { get; set; } }
    public class Invisible : Status { }
    public class Ensnared : Status { }
}

namespace LabApi.Features.Wrappers
{
    using CustomPlayerEffects;
    public class RespawnWave { }
    public class MiniMtfWave : RespawnWave { }
    public class MtfWave : RespawnWave { }
    public class Item { public Player? CurrentOwner; public bool IsDestroyed; }
    public enum RoleId { NtfCaptain, NtfSergeant, NtfSpecialist, NtfPrivate, ChaosConscript, CustomRole }
    public class Player
    {
        public object? Connection = new();
        public int LifeId = 1;
        public bool IsDestroyed, IsHost, IsDummy, IsDisarmed, IsGodModeEnabled, IsNoclipEnabled, Admin;
        public bool IsReady = true, IsPlayer = true, IsHuman = true, IsAlive = true, IsSpectatable = true;
        public string Nickname = "TEST", DisplayName = "", CustomInfo = "";
        public RoleId Role { get; set; } = RoleId.NtfPrivate;
        public PlayerRoles.FirstPersonControl.Role RoleBase { get; set; } = new();
        public Item? CurrentItem;
        public Transform Camera = new();
        public Vector2 LookRotation = new() { x = 12, y = 89 };
        public Vector3 Gravity = new(0,-24,0);
        private Vector3 _position;
        public int RefuseMoves;
        public Action? Moved;
        public Vector3 Position
        {
            get => _position;
            set
            {
                if (RefuseMoves > 0) { RefuseMoves--; return; }
                _position = value;
                Camera.position = value + Vector3.up * 0.65f;
                Moved?.Invoke();
            }
        }
        public Player() { Position = new Vector3(2,5,9); CurrentItem = new Item { CurrentOwner = this }; }
        public bool HasPermission(PlayerPermissions p) => Admin;
        private readonly Dictionary<Type,Status> _effects = new();
        public bool TryGetEffect<T>(out T effect) where T : Status, new()
        {
            if (!_effects.ContainsKey(typeof(T))) _effects.Add(typeof(T), new T());
            effect = (T)_effects[typeof(T)];
            return true;
        }
        public void EnableEffect<T>(byte intensity, float duration, bool append) where T : Status, new()
        { TryGetEffect<T>(out var e); e.Intensity = intensity; e.Duration = duration; }
        public void DisableEffect<T>() where T : Status, new() => EnableEffect<T>(0,0,false);
        public bool Has<T>() where T : Status, new() => TryGetEffect<T>(out var e) && e.Intensity > 0;
    }
    public class AdminToy
    {
        public static readonly List<AdminToy> Live = new();
        public bool IsDestroyed, IsNetworkSpawned, IsStatic;
        public object GameObject = new();
        public float SyncInterval;
        public byte MovementSmoothing;
        // Count local API setter calls. These are not network byte or packet counts.
        private Vector3 _position, _scale;
        private Quaternion _rotation;
        public int PoseWrites;
        public Vector3 Position { get => _position; set { _position = value; ++PoseWrites; } }
        public Vector3 Scale { get => _scale; set { _scale = value; ++PoseWrites; } }
        public Quaternion Rotation { get => _rotation; set { _rotation = value; ++PoseWrites; } }
        public Transform Transform = new();
        public Transform? Parent;
        public void Spawn() { IsNetworkSpawned = true; Live.Add(this); }
        public void Destroy() { IsDestroyed = true; Live.Remove(this); }
    }
    public class WaypointToy : AdminToy
    {
        public Vector3 BoundsSize;
        public float PriorityBias;
        public bool VisualizeBounds;
        public static WaypointToy Create(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) => new();
    }
    public enum Shape { Cube, Cylinder, Sphere }
    public enum Options { Visible, None }
    public class PrimitiveObjectToy : AdminToy
    {
        public Shape Type { get; set; }
        public Options Flags { get; set; }
        public Color Color;
        public static PrimitiveObjectToy Create(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) =>
            new() { Position = p, Rotation = q, Scale = s, Parent = parent };
    }
    public class LightSourceToy : AdminToy
    {
        public LightType Type;
        public LightShadows ShadowType;
        public float Range, Intensity;
        public Color Color;
        public static LightSourceToy Create(Vector3 p, Quaternion q, Vector3 s, Transform? parent, bool spawn) =>
            new() { Position = p };
    }
    public class SpeakerToy : AdminToy
    {
        public static IEnumerable<SpeakerToy> List => Live.OfType<SpeakerToy>();
        private static readonly Dictionary<byte,AudioTransmitter> Channels = new();
        public static AudioTransmitter GetTransmitter(byte id)
        {
            if (!Channels.ContainsKey(id)) Channels[id] = new AudioTransmitter { ControllerId = id };
            return Channels[id];
        }
        public byte ControllerId;
        public bool IsSpatial;
        public float Volume;
        public static SpeakerToy Create(Vector3 p, Transform? parent, bool spawn) => new();
    }
}

namespace LabApi.Features.Audio
{
    public class AudioTransmitter
    {
        public const int SampleRate = 48000;
        public Queue<float[]> AudioClipSamples { get; } = new();
        public int CurrentPosition, FirstSample;
        public byte ControllerId;
        public bool IsPlaying, IsPaused;
        public Func<Player,bool>? ValidPlayers;
        public void Play(float[] samples, bool queue, bool loop)
        {
            FirstSample = queue ? CurrentPosition : 0;
            IsPlaying = true;
            AudioClipSamples.Enqueue(samples);
        }
        public void Stop() { IsPlaying = false; CurrentPosition = 0; AudioClipSamples.Clear(); }
    }
}

namespace LabApi.Events.Arguments.PlayerEvents
{
    public class PlayerArgs { public Player Player = null!; public bool IsAllowed = true; }
    public class PlayerValidatedVisibilityEventArgs : PlayerArgs { public bool IsVisible = true; public Player Target = null!; }
    public class PlayerChangingRoleEventArgs : PlayerArgs { }
    public class PlayerChangedRoleEventArgs : PlayerArgs { }
    public class PlayerDyingEventArgs : PlayerArgs { }
    public class PlayerDeathEventArgs : PlayerArgs { }
    public class PlayerChangingItemEventArgs : PlayerArgs { }
    public class PlayerDroppingItemEventArgs : PlayerArgs { }
    public class PlayerDroppingAmmoEventArgs : PlayerArgs { }
    public class PlayerThrowingItemEventArgs : PlayerArgs { }
    public class PlayerUsingItemEventArgs : PlayerArgs { }
    public class PlayerTogglingNoclipEventArgs : PlayerArgs { }
}
namespace LabApi.Events.Arguments.ServerEvents
{
    public class RoundEndedEventArgs { }
    public class WaveRespawnedEventArgs { public RespawnWave Wave = null!; public Player[] Players = null!; }
}
namespace LabApi.Events.Handlers
{
    public static class PlayerEvents
    {
        public static Action<PlayerChangingRoleEventArgs>? ChangingRole;
        public static Action<PlayerDyingEventArgs>? Dying;
        public static Action<PlayerDeathEventArgs>? Death;
        public static Action<PlayerChangingItemEventArgs>? ChangingItem;
        public static Action<PlayerDroppingItemEventArgs>? DroppingItem;
        public static Action<PlayerDroppingAmmoEventArgs>? DroppingAmmo;
        public static Action<PlayerThrowingItemEventArgs>? ThrowingItem;
        public static Action<PlayerUsingItemEventArgs>? UsingItem;
        public static Action<PlayerTogglingNoclipEventArgs>? TogglingNoclip;
        public static Action<PlayerValidatedVisibilityEventArgs>? ValidatedVisibility;
    }
    public static class ServerEvents
    {
        public static Action<WaveRespawnedEventArgs>? WaveRespawned;
        public static Action<RoundEndedEventArgs>? RoundEnded;
        public static Action? WaitingForPlayers;
    }
}
namespace LabApi.Features.Console
{
    public static class Logger
    {
        public static readonly List<string> Messages = new();
        public static void Warn(string message) => Messages.Add(message);
        public static void Error(string message) => Messages.Add(message);
    }
}
namespace NtfDropIntro
{
    internal static class NtfIntroCommand { public const string Usage = ".ntf"; }
    internal sealed class DisplayView : IDisposable
    {
        private readonly Player _owner;
        internal static readonly HashSet<Player> Shown = new();
        internal DisplayView(Player owner, HudTimeline timeline, bool deferSpawn = false)
        { _owner = owner; if (!deferSpawn) Show(); }
        internal void Show() => Shown.Add(_owner);
        internal void Refresh() { }
        public void Dispose() => Shown.Remove(_owner);
    }
}
