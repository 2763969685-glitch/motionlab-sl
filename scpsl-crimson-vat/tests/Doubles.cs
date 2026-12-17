using System;
using System.Collections.Generic;
using UnityEngine;

namespace CommandSystem
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    internal sealed class CommandHandlerAttribute : Attribute { public CommandHandlerAttribute(Type _) { } }
    internal sealed class ClientCommandHandler { }
    internal sealed class RemoteAdminCommandHandler { }
    internal sealed class GameConsoleCommandHandler { }
    public interface ICommandSender { bool CheckPermission(PlayerPermissions perm); }
    public interface ICommand
    {
        string Command { get; }
        string[] Aliases { get; }
        string Description { get; }
        bool Execute(ArraySegment<string> args, ICommandSender sender, out string response);
    }
}

public enum PlayerPermissions : ulong { PlayersManagement = 1 }

namespace PlayerRoles
{
    internal enum RoleTypeId { None, NtfPrivate, Scientist, ClassD }
    internal enum Faction { FoundationStaff, FoundationEnemy, SCP }
}

namespace PlayerRoles.FirstPersonControl
{
    internal sealed class FpcMotor { internal CharacterController CharController { get; } = new(); }
    internal interface IFpcRole { FpcMotor FpcModule { get; } }
    internal sealed class DummyFpcRole : IFpcRole { public FpcMotor FpcModule { get; } = new(); }
}

namespace CustomPlayerEffects
{
    internal abstract class StatusEffectBase
    {
        internal byte Intensity { get; set; }
        internal float Duration { get; set; }
    }
    internal sealed class Ensnared : StatusEffectBase { }
    internal sealed class Invisible : StatusEffectBase { }
}

namespace MEC
{
    internal enum Segment { Update }
    internal readonly struct CoroutineHandle { }
    internal static class Timing
    {
        internal const float WaitForOneFrame = 0f;
        internal static IEnumerator<float>? Active;
        internal static CoroutineHandle RunCoroutine(IEnumerator<float> routine, Segment _)
        {
            Active = routine;
            return default;
        }
        internal static void KillCoroutines(CoroutineHandle _) => Active = null;
        internal static void Step() => Active?.MoveNext();
    }
}

namespace LabApi.Features.Console
{
    internal static class Logger
    {
        internal static readonly List<string> Logs = new();
        internal static void Info(string msg) => Logs.Add("INFO: " + msg);
        internal static void Warn(string msg) => Logs.Add("WARN: " + msg);
    }
}

namespace LabApi.Features.Audio
{
    internal sealed class AudioTransmitter
    {
        internal const int SampleRate = 48000;
        internal const int FrameSize = 480;
        internal bool IsPlaying { get; private set; }
        internal bool IsPaused { get; private set; }
        internal int CurrentPosition { get; set; }
        internal Func<Wrappers.Player, bool>? ValidPlayers { get; set; }
        internal float[]? LastSamples { get; private set; }
        internal void Play(float[] samples, bool queue, bool loop) { LastSamples = samples; IsPlaying = true; }
        internal void Stop() { IsPlaying = false; IsPaused = false; }
    }
}

namespace LabApi.Loader.Features.Plugins
{
    public abstract class Plugin<TConfig> where TConfig : new()
    {
        public TConfig Config { get; set; } = new();
        public abstract string Name { get; }
        public abstract string Description { get; }
        public abstract string Author { get; }
        public abstract Version Version { get; }
        public abstract Version RequiredApiVersion { get; }
        public abstract void Enable();
        public abstract void Disable();
    }
}

namespace LabApi.Features.Wrappers
{
    internal sealed class Item
    {
        internal bool IsDestroyed { get; set; }
        internal Player? CurrentOwner { get; set; }
    }

    internal static class Round { internal static bool IsRoundInProgress = true; }
    internal static class Warhead { internal static bool IsDetonated = false; }

    internal sealed class Player : CommandSystem.ICommandSender
    {
        internal static readonly Dictionary<int, Player> ById = new();
        internal int PlayerId { get; }
        internal bool IsDestroyed { get; set; }
        internal object? Connection { get; set; } = new();
        internal bool IsHost { get; set; }
        internal bool IsDummy { get; set; }
        internal bool IsPlayer { get; set; } = true;
        internal bool IsReady { get; set; } = true;
        internal bool IsAlive { get; set; } = true;
        internal bool IsHuman { get; set; } = true;
        internal bool IsNoclipEnabled { get; set; }
        internal bool IsDisarmed { get; set; }
        internal bool IsGodModeEnabled { get; set; }
        internal bool IsSpectatable { get; set; } = true;
        internal bool HasPerm { get; set; } = true;
        internal int LifeId { get; set; } = 1;
        internal PlayerRoles.RoleTypeId Role { get; set; } = PlayerRoles.RoleTypeId.NtfPrivate;
        internal object RoleBase { get; set; } = new PlayerRoles.FirstPersonControl.DummyFpcRole();
        internal Transform Camera { get; } = new();
        private Vector3 pos;
        internal Vector3 Position
        {
            get => pos;
            set { pos = value; Camera.position = value + new Vector3(0, 0.65f, 0); }
        }
        internal Vector3 Gravity { get; set; } = new(0, -19.6f, 0);
        internal Vector2 LookRotation { get; set; }
        internal Item? CurrentItem { get; set; }
        internal readonly List<string> Hints = new();
        private readonly CustomPlayerEffects.Ensnared ensnared = new();
        private readonly CustomPlayerEffects.Invisible invisible = new();

        internal Player(int id)
        {
            PlayerId = id;
            Position = new Vector3(10 + id, 1, 5);
            ById[id] = this;
        }

        public bool CheckPermission(PlayerPermissions _) => HasPerm;

        internal bool TryGetEffect<T>(out T effect) where T : CustomPlayerEffects.StatusEffectBase
        {
            if (typeof(T) == typeof(CustomPlayerEffects.Ensnared)) { effect = (T)(object)ensnared; return true; }
            if (typeof(T) == typeof(CustomPlayerEffects.Invisible)) { effect = (T)(object)invisible; return true; }
            effect = default!;
            return false;
        }

        internal void EnableEffect<T>(byte intensity, float duration, bool _) where T : CustomPlayerEffects.StatusEffectBase
        {
            if (TryGetEffect<T>(out var e)) { e.Intensity = intensity; e.Duration = duration; }
        }

        internal void DisableEffect<T>() where T : CustomPlayerEffects.StatusEffectBase
        {
            if (TryGetEffect<T>(out var e)) { e.Intensity = 0; e.Duration = 0; }
        }

        internal void SendHint(string text, float _) => Hints.Add(text);

        internal static bool TryGet(CommandSystem.ICommandSender s, out Player? p)
        {
            p = s as Player;
            return p != null;
        }

        internal static bool TryGet(int id, out Player? p) => ById.TryGetValue(id, out p);
    }
}

namespace LabApi.Events.Arguments.PlayerEvents
{
    using Wrappers = LabApi.Features.Wrappers;
    internal sealed class PlayerChangingRoleEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; }
    internal sealed class PlayerChangedRoleEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; }
    internal sealed class PlayerDyingEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; }
    internal sealed class PlayerDeathEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; }
    internal sealed class PlayerLeftEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; }
    internal sealed class PlayerChangingItemEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; internal bool IsAllowed { get; set; } = true; }
    internal sealed class PlayerDroppingItemEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; internal bool IsAllowed { get; set; } = true; }
    internal sealed class PlayerDroppingAmmoEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; internal bool IsAllowed { get; set; } = true; }
    internal sealed class PlayerThrowingItemEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; internal bool IsAllowed { get; set; } = true; }
    internal sealed class PlayerUsingItemEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; internal bool IsAllowed { get; set; } = true; }
    internal sealed class PlayerTogglingNoclipEventArgs(Wrappers.Player p) { internal Wrappers.Player Player { get; } = p; internal bool IsAllowed { get; set; } = true; }
    internal sealed class PlayerValidatedVisibilityEventArgs(Wrappers.Player a, Wrappers.Player b)
    {
        internal Wrappers.Player Player { get; } = a;
        internal Wrappers.Player Target { get; } = b;
        internal bool IsVisible { get; set; } = true;
    }
}

namespace LabApi.Events.Arguments.ServerEvents
{
    using Wrappers = LabApi.Features.Wrappers;
    internal sealed class WaveInfo { internal PlayerRoles.Faction Faction { get; set; } = PlayerRoles.Faction.FoundationStaff; }
    internal sealed class WaveRespawnedEventArgs(List<Wrappers.Player> players)
    {
        internal WaveInfo Wave { get; } = new();
        internal List<Wrappers.Player> Players { get; } = players;
    }
    internal sealed class RoundStartingEventArgs { }
    internal sealed class RoundEndedEventArgs { }
}

namespace LabApi.Events.Arguments.WarheadEvents
{
    internal sealed class WarheadDetonatingEventArgs { }
}

namespace LabApi.Events.Handlers
{
    using Arguments.PlayerEvents;
    using Arguments.ServerEvents;
    using Arguments.WarheadEvents;
    using Wrappers = LabApi.Features.Wrappers;

    internal static class PlayerEvents
    {
        internal static event Action<PlayerChangingRoleEventArgs>? ChangingRole;
        internal static event Action<PlayerChangedRoleEventArgs>? ChangedRole;
        internal static event Action<PlayerDyingEventArgs>? Dying;
        internal static event Action<PlayerDeathEventArgs>? Death;
        internal static event Action<PlayerLeftEventArgs>? Left;
        internal static event Action<PlayerChangingItemEventArgs>? ChangingItem;
        internal static event Action<PlayerDroppingItemEventArgs>? DroppingItem;
        internal static event Action<PlayerDroppingAmmoEventArgs>? DroppingAmmo;
        internal static event Action<PlayerThrowingItemEventArgs>? ThrowingItem;
        internal static event Action<PlayerUsingItemEventArgs>? UsingItem;
        internal static event Action<PlayerTogglingNoclipEventArgs>? TogglingNoclip;
        internal static event Action<PlayerValidatedVisibilityEventArgs>? ValidatedVisibility;
        internal static void RaiseLeft(Wrappers.Player p) => Left?.Invoke(new(p));
        internal static void RaiseChangingItem(PlayerChangingItemEventArgs e) => ChangingItem?.Invoke(e);
        internal static void RaiseVisibility(PlayerValidatedVisibilityEventArgs e) => ValidatedVisibility?.Invoke(e);
        internal static void SuppressUnused() { ChangingRole?.Invoke(null!); ChangedRole?.Invoke(null!); Dying?.Invoke(null!); Death?.Invoke(null!); DroppingItem?.Invoke(null!); DroppingAmmo?.Invoke(null!); ThrowingItem?.Invoke(null!); UsingItem?.Invoke(null!); TogglingNoclip?.Invoke(null!); }
    }

    internal static class ServerEvents
    {
        internal static event Action<WaveRespawnedEventArgs>? WaveRespawned;
        internal static event Action<RoundStartingEventArgs>? RoundStarting;
        internal static event Action<RoundEndedEventArgs>? RoundEnded;
        internal static event Action? RoundRestarted;
        internal static event Action? WaitingForPlayers;
        internal static event Action? Shutdown;
        internal static void RaiseWave(List<Wrappers.Player> players) => WaveRespawned?.Invoke(new(players));
        internal static void RaiseRestart() => RoundRestarted?.Invoke();
        internal static void SuppressUnused() { RoundStarting?.Invoke(null!); RoundEnded?.Invoke(null!); WaitingForPlayers?.Invoke(); Shutdown?.Invoke(); }
    }

    internal static class WarheadEvents
    {
        internal static event Action<WarheadDetonatingEventArgs>? Detonating;
        internal static void SuppressUnused() { Detonating?.Invoke(null!); }
    }
}
