// 只模拟对外 API，不模拟网络传输、Unity 字体、混音和编码。
using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using LabApi.Features.Audio;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using PlayerRoles;
using CommandSystem;
using UnityEngine;

public enum PlayerPermissions { PlayersManagement, RoundEvents }
public sealed partial class ReferenceHub;
namespace CommandSystem
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class CommandHandlerAttribute(Type type) : Attribute { public Type Handler => type; }
    public sealed class ClientCommandHandler;
    public sealed class RemoteAdminCommandHandler;
    public sealed class GameConsoleCommandHandler;
    public interface ICommandSender { bool CheckPermission(PlayerPermissions p); }
    public interface ICommand
    {
        string Command { get; }
        string[] Aliases { get; }
        string Description { get; }
        bool Execute(ArraySegment<string> args, ICommandSender sender, out string response);
    }
    internal sealed class Sender(Player? player = null, bool admin = false, bool canLock = true) : ICommandSender
    {
        internal Player? Player => player;
        public bool CheckPermission(PlayerPermissions p) => admin && (p == PlayerPermissions.PlayersManagement || p == PlayerPermissions.RoundEvents && canLock);
    }
}
namespace LabApi.Loader.Features.Plugins
{
    public abstract class Plugin<T> where T : new()
    {
        public T Config { get; } = new();
        public abstract string Name { get; }
        public abstract string Description { get; }
        public abstract string Author { get; }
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
        internal static void Info(string m) {}
        internal static readonly List<string> Warnings = new();
        internal static void Warn(string m) => Warnings.Add(m);
    }
}
namespace PlayerRoles
{
    internal enum RoleTypeId { NtfCaptain, NtfSpecialist, Scientist, NtfPrivate, ChaosConscript, ChaosMarauder, NtfSergeant, ClassD, Spectator }
    internal enum RoleChangeReason { Respawn, RespawnMiniwave, RemoteAdmin, RoundStart }
    internal record Role(RoleTypeId RoleTypeId);
}
namespace LabApi.Features.Wrappers
{
    internal sealed partial class Player(int id, string name, int team)
    {
        internal static readonly List<Player> List = new();
        internal bool IsPlayer { get; set; } = true;
        internal bool IsHost { get; set; }
        internal bool IsAlive { get; set; } = true;
        internal bool IsDestroyed { get; set; }
        internal bool IsReady { get; set; } = true;
        internal object? Connection { get; set; } = new();
        internal RoleTypeId Role { get; set; } = RoleTypeId.Scientist;
        internal readonly ReferenceHub ReferenceHub = new();
        internal readonly List<string> Hints = new();
        internal int PlayerId => id;
        internal int Team => team;
        internal string Nickname => name;
        internal bool Throw;
        internal void SendHint(string text, float hold)
        {
            if (Throw) throw new InvalidOperationException("模拟发送失败");
            Hints.Add(text);
        }
        internal static bool TryGet(int id, out Player? p) => (p = List.Find(v => v.PlayerId == id)) != null;
        internal static bool TryGet(ICommandSender s, out Player? p) => (p = (s as Sender)?.Player) != null;
    }

    internal sealed class SpeakerToy
    {
        internal static readonly HashSet<SpeakerToy> List = new();
        internal static readonly Dictionary<byte, AudioTransmitter> Channels = new();
        internal static AudioTransmitter GetTransmitter(byte id)
        {
            if (!Channels.TryGetValue(id, out var channel)) Channels.Add(id, channel = new());
            return channel;
        }
        internal byte ControllerId { get; set; }
        internal bool IsSpatial { get; set; } = true;
        internal bool IsStatic { get; set; }
        internal bool IsDestroyed { get; private set; }
        internal float Volume { get; set; }
        internal AudioTransmitter Transmitter => GetTransmitter(ControllerId);
        internal static SpeakerToy Create(Vector3 position, object? parent, bool spawn)
        {
            var toy = new SpeakerToy();
            if (spawn) toy.Spawn();
            return toy;
        }
        internal void Spawn() => List.Add(this);
        internal void Destroy() { List.Remove(this); IsDestroyed = true; }
    }
}
namespace LabApi.Features.Audio
{
    internal sealed class AudioTransmitter
    {
        internal const int SampleRate = 48000, FrameSize = 480;
        internal Func<Player, bool>? ValidPlayers { get; set; }
        internal bool IsPlaying { get; private set; }
        internal bool IsPaused { get; set; }
        internal int CurrentPosition { get; set; }
        internal float[] Samples { get; private set; } = [];
        internal void Play(float[] samples, bool queue, bool loop)
        {
            if (samples.Length == 0 || queue || loop) throw new InvalidOperationException();
            Samples = samples;
            IsPlaying = true;
        }
        internal void Stop() => IsPaused = IsPlaying = false;
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    internal sealed class PlayerValidatedVisibilityEventArgs(Player player, Player target, bool visible)
    {
        internal Player Player { get; } = player;
        internal Player Target { get; } = target;
        internal bool IsVisible { get; set; } = visible;
    }
    internal sealed class PlayerChangingItemEventArgs(Player player, Item? item)
    {
        internal Player Player { get; } = player;
        internal Item? NewItem { get; } = item;
        internal bool IsAllowed { get; set; } = true;
    }
    internal record PlayerChangedRoleEventArgs(Player Player, Role NewRole, RoleChangeReason ChangeReason);
    internal record PlayerDeathEventArgs(Player Player);
    internal record PlayerLeftEventArgs(Player Player);
}
namespace LabApi.Events.Arguments.ServerEvents {
    internal record RoundEndedEventArgs;
    internal record WaveRespawnedEventArgs(IReadOnlyList<Player> Players);
}
namespace LabApi.Events.Handlers
{
    internal static class PlayerEvents
    {
        internal static event Action<PlayerValidatedVisibilityEventArgs>? ValidatedVisibility;
        internal static event Action<PlayerChangingItemEventArgs>? ChangingItem;
        internal static bool Visible(Player observer, Player target, bool visible = true)
        {
            var ev = new PlayerValidatedVisibilityEventArgs(observer, target, visible);
            ValidatedVisibility?.Invoke(ev);
            return ev.IsVisible;
        }
        internal static bool Equip(Player player, Item? item)
        {
            var ev = new PlayerChangingItemEventArgs(player, item);
            ChangingItem?.Invoke(ev);
            if (ev.IsAllowed) player.CurrentItem = item;
            return ev.IsAllowed;
        }
        internal static event Action<PlayerChangingRoleEventArgs>? ChangingRole;
        internal static event Action<PlayerChangedRoleEventArgs>? ChangedRole;
        internal static event Action<PlayerDeathEventArgs>? Death;
        internal static event Action<PlayerLeftEventArgs>? Left;
        internal static void Change(Player p, RoleTypeId role, RoleChangeReason reason = RoleChangeReason.Respawn)
        {
            ChangingRole?.Invoke(new(p));
            p.LifeId++;
            p.Role = role;
            ChangedRole?.Invoke(new(p, new(role), reason));
        }
        internal static void Die(Player p) => Death?.Invoke(new(p));
        internal static void Leave(Player p) => Left?.Invoke(new(p));
        internal static bool Detached => ValidatedVisibility == null && ChangingItem == null && ChangingRole == null && ChangedRole == null && Death == null && Left == null;
    }

    internal static class ServerEvents
    {
        internal static event Action<WaveRespawnedEventArgs>? WaveRespawned;
        internal static void Wave(params Player[] players) => WaveRespawned?.Invoke(new(players));
        internal static event Action<RoundEndedEventArgs>? RoundEnded;
        internal static event Action<RoundStartingEventArgs>? RoundStarting;
        internal static event Action<RoundEndingConditionsCheckEventArgs>? RoundEndingConditionsCheck;
        internal static void Begin() => RoundStarting?.Invoke(new());
        internal static void Evaluate() => RoundEndingConditionsCheck?.Invoke(new());
        internal static event Action? WaitingForPlayers, RoundRestarted, Shutdown;
        internal static void End() => RoundEnded?.Invoke(new());
        internal static void Wait() => WaitingForPlayers?.Invoke();
        internal static void Restart() => RoundRestarted?.Invoke();
        internal static void Stop() => Shutdown?.Invoke();
        internal static bool Detached => WaveRespawned == null && WaitingForPlayers == null && RoundRestarted == null &&
            Shutdown == null && RoundEnded == null && RoundStarting == null && RoundEndingConditionsCheck == null;
    }
}
namespace UnityEngine
{
    internal static class Time { internal static float realtimeSinceStartup; }

}
namespace MEC
{
    internal enum Segment { Update }
    internal record struct CoroutineHandle;
    internal static class Timing
    {
        internal const float WaitForOneFrame = 0;
        internal static IEnumerator<float>? Loop;
        internal static CoroutineHandle RunCoroutine(IEnumerator<float> loop, Segment _)
        {
            Loop = loop;
            Loop.MoveNext();
            return new();
        }
        internal static void KillCoroutines(CoroutineHandle _) => Loop = null;
        internal static void Advance(float seconds, int fps = 60)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                Time.realtimeSinceStartup = Math.Min(Time.realtimeSinceStartup + 1f / fps, end);
                Loop?.MoveNext();
            }
        }
    }
}
namespace HintServiceMeow.Core.Models.Hints
{
    public enum Align { Top, Center, Fastest, Left, Right }
    public class AbstractHint
    {
        public string Id { get; set; } = "";
        public Align SyncSpeed { get; set; }
        public int FontSize { get; set; }
        public string Text { get; set; } = "";
        public bool Hide { get; set; }
    }
    public sealed class Hint : AbstractHint
    {
        public Align Alignment { get; set; }
        public Align YCoordinateAlign { get; set; }
        public float XCoordinate { get; set; }
        public float YCoordinate { get; set; }
    }
}
namespace HintServiceMeow.Core.Utilities
{
    using HintServiceMeow.Core.Models.Hints;
    public sealed class PlayerDisplay
    {
        public static PlayerDisplay? Instance;
        public static PlayerDisplay? Get(ReferenceHub _) => Instance;
        public readonly HashSet<AbstractHint> Hints = new();
        public bool Fail;
        public void AddHint(AbstractHint h)
        {
            Hints.Add(h);
            if (Fail) throw new InvalidOperationException("模拟槽位异常");
        }
        public void RemoveHint(AbstractHint h) => Hints.Remove(h);
    }
}
