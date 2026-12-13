// Logic-test doubles only. The plugin project compiles against LabAPI and Unity.
using CommandSystem;
using LabApi.Events.Arguments.ServerEvents;
using UnityEngine;

public enum PlayerPermissions { PlayersManagement }

namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static void DontDestroyOnLoad(Object value) { }
        public static void Destroy(Object value) => value.Destroyed = true;
    }
    public sealed class GameObject : Object
    {
        public GameObject(string name) { }
        public T AddComponent<T>() where T : new() => new();
    }
    public class MonoBehaviour : Object { }
    public sealed class Transform
    {
        public Vector3 position, forward = Vector3.forward;
    }
    public static class Time { public static float realtimeSinceStartup; }
    public record struct Vector3(float x, float y, float z)
    {
        public static Vector3 up => new(0,1,0);
        public static Vector3 one => new(1,1,1);
        public static Vector3 forward => new(0,0,1);
        public readonly float sqrMagnitude => x*x+y*y+z*z;
        public readonly Vector3 normalized => this * (1f/MathF.Sqrt(sqrMagnitude));
        public static Vector3 operator *(Vector3 a, float s) => new(a.x*s, a.y*s, a.z*s);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
    }
    public record struct Quaternion(float x,float y,float z,float w)
    {
        public static Quaternion LookRotation(Vector3 forward, Vector3 up)
        {
            if (forward.y != 0 || up != Vector3.up) throw new InvalidOperationException();
            float half = MathF.Atan2(forward.x,forward.z)/2;
            return new(0,MathF.Sin(half),0,MathF.Cos(half));
        }
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var native = new System.Numerics.Quaternion(q.x,q.y,q.z,q.w);
            var rotated = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(v.x,v.y,v.z),native);
            return new(rotated.X,rotated.Y,rotated.Z);
        }
    }
    public record struct Color32(byte r, byte g, byte b, byte a);
}

namespace CommandSystem
{
    public interface ICommandSender { }
    public interface ICommand
    {
        string Command { get; }
        string[] Aliases { get; }
        string Description { get; }
        bool Execute(ArraySegment<string> args, ICommandSender sender, out string response);
    }
    public class RemoteAdminCommandHandler
    {
        public ICommand? Current;
        public bool TryGetCommand(string text, out ICommand? command)
        {
            command = Current;
            return command?.Command == text;
        }
    }
}

namespace LabApi.Features.Wrappers
{
    public sealed class Player : ICommandSender
    {
        public bool IsDestroyed, IsReady = true, IsAlive = true, IsPlayer = true, Manager = true;
        public enum TestRole { Human }
        public TestRole Role => TestRole.Human;
        public Transform Camera { get; } = new();
        public bool HasPermission(PlayerPermissions p) => Manager && p == PlayerPermissions.PlayersManagement;
        public static Player? Get(ICommandSender sender) => sender as Player;
    }
    public enum Shape { Cube, Cylinder, Sphere }
    public enum ToyState { None, Visible, Collidable }
    public sealed class PrimitiveObjectToy
    {
        public static readonly List<PrimitiveObjectToy> Created = new();
        public static readonly List<PrimitiveObjectToy> Destroyed = new();
        public static int FailOn;
        public readonly GameObject GameObject = new("test");
        public readonly Transform Transform = new();
        public Transform? Parent;
        public bool IsStatic, IsNetworkSpawned;
        public bool IsDestroyed => GameObject.Destroyed;
        public Shape Type { get; set; }
        public ToyState Flags { get; set; } = ToyState.Collidable;
        public float SyncInterval;
        public byte MovementSmoothing;
        public Vector3 Scale;
        public Quaternion Rotation;
        public Color32 Color;
        public int Writes;
        public Vector3 Position
        {
            get => Transform.position;
            set { Transform.position = value; Writes++; }
        }
        public static PrimitiveObjectToy Create(Vector3 pos, Quaternion rot, Vector3 size, Transform? owner, bool spawn)
        {
            if (spawn) throw new InvalidOperationException("Premature spawn");
            var toy = new PrimitiveObjectToy { Parent = owner };
            Created.Add(toy);
            return toy;
        }
        public void Spawn() => IsNetworkSpawned = Created.Count != FailOn;
        public void Destroy()
        {
            IsNetworkSpawned = false;
            UnityEngine.Object.Destroy(GameObject);
            Destroyed.Add(this);
        }
    }
}

namespace LabApi.Events.Arguments.ServerEvents { public sealed class RoundEndedEventArgs { } }
namespace LabApi.Events.Handlers
{
    public static class ServerEvents
    {
        public static Action<RoundEndedEventArgs>? RoundEnded;
        public static Action? RoundRestarted, WaitingForPlayers, Shutdown;
    }
}
namespace LabApi.Loader.Features.Plugins
{
    public abstract class Plugin
    {
        public abstract string Name { get; }
        public abstract string Author { get; }
        public abstract string Description { get; }
        public abstract Version Version { get; }
        public abstract Version RequiredApiVersion { get; }
        public abstract void Enable();
        public abstract void Disable();
    }
}
namespace LabApi.Loader
{
    public static class CommandLoader
    {
        public static readonly RemoteAdminCommandHandler Handler = new();
        public static Dictionary<Type,List<RemoteAdminCommandHandler>> CommandHandlers = new()
        {
            { typeof(RemoteAdminCommandHandler), [Handler] }
        };
        public static bool TryRegisterCommand(ICommand cmd, RemoteAdminCommandHandler handler, string name)
        {
            handler.Current = cmd;
            return true;
        }
        public static void UnregisterCommand(ICommand cmd)
        {
            if (Handler.Current == cmd) Handler.Current = null;
        }
    }
}
namespace LabApi.Features.Console
{
    public static class Logger
    {
        public static List<string> Errors = new();
        public static void Info(string message) { }
        public static void Error(string message) => Errors.Add(message);
    }
}
