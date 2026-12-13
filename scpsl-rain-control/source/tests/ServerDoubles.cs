// 只模拟插件用到的入口，测试程序不加载专服或 Unity 的程序集。
using System;
using System.Collections.Generic;
using System.Linq;
using MapGeneration;
using UnityEngine;

public enum PlayerPermissions { FacilityManagement }
namespace CommandSystem
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class CommandHandlerAttribute(Type type) : Attribute { public Type Handler => type; }
    public sealed class RemoteAdminCommandHandler;
    public sealed class GameConsoleCommandHandler;
    public interface ICommandSender { bool CheckPermission(PlayerPermissions permission); }
    public interface ICommand
    {
        string Command { get; }
        string[] Aliases { get; }
        string Description { get; }
        bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response);
    }
}
namespace LabApi.Loader.Features.Plugins
{
    public abstract class Plugin<T> where T : new()
    {
        public T Config { get; set; } = new();
        public abstract string Name { get; }
        public abstract string Author { get; }
        public abstract string Description { get; }
        public abstract Version Version { get; }
        public abstract Version RequiredApiVersion { get; }
        public abstract void Enable();
        public abstract void Disable();
    }
}
namespace LabApi.Features.Console
{
    internal static class Logger
    {
        internal static readonly List<string> Errors = new();
        internal static void Info(string message) { }
        internal static void Warn(string message) { }
        internal static void Error(string message) => Errors.Add(message);
    }
}
namespace LabApi.Events.Arguments.ServerEvents { public sealed class RoundEndedEventArgs; }
namespace LabApi.Events.Handlers
{
    internal static class ServerEvents
    {
        internal static event Action? WaitingForPlayers, RoundStarted, RoundRestarted, Shutdown;
        internal static event Action<Arguments.ServerEvents.RoundEndedEventArgs>? RoundEnded;
        internal static void Wait() => WaitingForPlayers?.Invoke();
        internal static void Start() => RoundStarted?.Invoke();
        internal static void End() => RoundEnded?.Invoke(new());
        internal static void Restart() => RoundRestarted?.Invoke();
        internal static void Stop() => Shutdown?.Invoke();
        internal static bool Detached => WaitingForPlayers == null && RoundStarted == null &&
            RoundRestarted == null && RoundEnded == null && Shutdown == null;
    }
}
namespace Mirror
{
    internal static class NetworkServer
    {
        internal static readonly Dictionary<uint, object> spawned = new();
    }
}
namespace UnityEngine
{
    internal static class Object
    {
        internal static void Destroy(object? obj)
        {
            if (obj is LabApi.Features.Wrappers.PrimitiveObjectToy toy) toy.DestroyLocal();
        }
    }
}
namespace MapGeneration { internal enum FacilityZone { Surface, Entrance } }
namespace AdminToys { internal enum PrimitiveFlags { None, Visible, Collidable } }
namespace LabApi.Features.Wrappers
{
    internal sealed class Player
    {
        private sealed class Client;
        internal static readonly List<Player> List = new();
        internal object? Connection = new Client();
        // 复现 LabAPI 1.1.7 的读取顺序，以便发现连接已释放时的空引用。
        internal bool IsPlayer => Connection!.GetType() == typeof(Client);
        internal bool IsAlive = true, IsReady = true, IsHost, IsDestroyed;
        internal FacilityZone Zone = FacilityZone.Surface;
        internal Vector3 Position = new(0, 1000, 0);
        internal readonly List<(string Text, float Seconds)> Hints = new();
        internal void SendHint(string message, float duration) => Hints.Add((message, duration));
    }
    internal sealed class PrimitiveObjectToy
    {
        internal sealed class Raw
        {
            internal uint netId;
            internal object? netIdentity;
        }
        private static uint nextId = 1;
        internal static readonly HashSet<PrimitiveObjectToy> Live = new();
        internal static int FailOnSpawn, SilentFailOnSpawn, Spawns, Allocated;
        internal Raw Base { get; } = new();
        internal object GameObject => this;
        internal Transform Transform { get; } = new();
        internal Transform? Parent { get; private init; }
        internal bool IsDestroyed { get; private set; }
        internal bool IsStatic { get; set; }
        internal float SyncInterval { get; set; }
        internal byte MovementSmoothing { get; set; }
        internal PrimitiveType Type { get; set; }
        internal AdminToys.PrimitiveFlags Flags { get; set; } = AdminToys.PrimitiveFlags.Collidable;
        internal Color Color { get; set; }
        internal Vector3 Position { get; set; }
        internal Quaternion Rotation { get; set; }
        internal static PrimitiveObjectToy Create(Vector3 position, Quaternion rotation, Vector3 scale,
            Transform? parent = null, bool networkSpawn = true)
        {
            var toy = new PrimitiveObjectToy { Position = position, Rotation = rotation, Parent = parent };
            Allocated++;
            if (networkSpawn) toy.Spawn();
            return toy;
        }
        internal void Spawn()
        {
            if (++Spawns == FailOnSpawn) throw new InvalidOperationException("模拟生成失败");
            if (Spawns == SilentFailOnSpawn) return;
            Base.netId = nextId++;
            Base.netIdentity = new object();
            Mirror.NetworkServer.spawned[Base.netId] = Base.netIdentity;
            Live.Add(this);
        }
        internal void DestroyLocal()
        {
            if (IsDestroyed) return;
            Allocated--;
            IsDestroyed = true;
        }
        internal void Destroy()
        {
            if (IsDestroyed) return;
            foreach (var child in Live.Where(x => x.Parent == Transform).ToArray()) child.Destroy();
            if (Base.netId != 0) Mirror.NetworkServer.spawned.Remove(Base.netId);
            Allocated--;
            Live.Remove(this);
            IsDestroyed = true;
        }
    }
}
namespace MEC
{
    public enum Segment { Update }
    public readonly record struct CoroutineHandle(int Id);
    internal static class Timing
    {
        private static int nextId;
        private static readonly Dictionary<CoroutineHandle, IEnumerator<float>> Routines = new();
        internal static int Count => Routines.Count;
        internal const float WaitForOneFrame = 0;
        internal static CoroutineHandle RunCoroutine(IEnumerator<float> loop, Segment segment = Segment.Update)
        {
            var handle = new CoroutineHandle(++nextId);
            Routines.Add(handle, loop);
            if (!loop.MoveNext()) Routines.Remove(handle);
            return handle;
        }
        internal static void KillCoroutines(CoroutineHandle handle) => Routines.Remove(handle);
        internal static void Advance(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                Time.realtimeSinceStartup = Math.Min(Time.realtimeSinceStartup + .01f, until);
                foreach (var (handle, loop) in Routines.ToArray())
                    if (!loop.MoveNext()) Routines.Remove(handle);
            }
        }
    }
}
