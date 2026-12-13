// 测试替身只记录事件、帧和声音调用，不依赖正在运行的游戏。
using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using PlayerRoles;
using CommandSystem;
using UnityEngine;

public enum PlayerPermissions { PlayersManagement }
public sealed class ReferenceHub;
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
    internal sealed class Sender(Player player, bool admin) : ICommandSender
    {
        internal Player Player => player;
        public bool CheckPermission(PlayerPermissions p) => admin && p == PlayerPermissions.PlayersManagement;
    }
}
namespace LabApi.Loader.Features.Plugins
{
    public abstract class Plugin<T> where T : new()
    {
        public T Config { get; set; } = new();
        public abstract string Name { get; }
        public abstract string Description { get; }
        public abstract string Author { get; }
        public abstract Version Version { get; }
        public abstract Version RequiredApiVersion { get; }
        public abstract void Enable();
        public abstract void Disable();
    }
}
namespace PlayerRoles
{
    internal enum RoleTypeId { NtfCaptain, NtfSpecialist, Scientist, NtfPrivate, NtfSergeant, ClassD, Spectator }
    internal enum RoleChangeReason { Respawn, RespawnMiniwave, RemoteAdmin, RoundStart }
    internal record Role(RoleTypeId RoleTypeId);
}
namespace LabApi.Features.Wrappers
{
    internal static class Round { internal static bool IsRoundInProgress { get; set; }=true; }
    internal sealed partial class Player
    {
        internal static readonly List<Player> Group = new();
        internal RoleTypeId Role { get; set; }=RoleTypeId.NtfCaptain;
        internal int PlayerId => Group.IndexOf(this)+1;
        internal static bool TryGet(int id, out Player? p) => (p = Group.Find(v => v.PlayerId == id)) != null;
        internal static bool TryGet(ICommandSender s, out Player? p) => (p = (s as Sender)?.Player) != null;
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    internal sealed record PlayerValidatedVisibilityEventArgs(Player Player,Player Target)
    {
        internal bool IsVisible { get;set; }=true;
    }
    internal record PlayerChangedRoleEventArgs(Player Player, Role NewRole, RoleChangeReason ChangeReason);
    internal record PlayerDeathEventArgs(Player Player);
    internal record PlayerChangingRoleEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerDyingEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerChangingItemEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerDroppingItemEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerDroppingAmmoEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerThrowingItemEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerUsingItemEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerTogglingNoclipEventArgs(Player Player) {internal bool IsAllowed {get;set;}=true; internal Item? NewItem {get;set;}}
    internal record PlayerLeftEventArgs(Player Player);
}
namespace LabApi.Events.Arguments.ServerEvents { internal record WaveRespawnedEventArgs(IReadOnlyList<Player> Players); internal record RoundEndedEventArgs; internal record RoundStartingEventArgs; }
namespace LabApi.Events.Arguments.WarheadEvents { internal record WarheadDetonatingEventArgs; }
namespace LabApi.Events.Handlers
{
    internal static class PlayerEvents
    {
        internal static event Action<PlayerValidatedVisibilityEventArgs>? ValidatedVisibility;
        internal static bool Visible(Player p,Player q)
        {
            var e=new PlayerValidatedVisibilityEventArgs(p,q);
            ValidatedVisibility?.Invoke(e);
            return e.IsVisible;
        }
        internal static event Action<PlayerChangingRoleEventArgs>? ChangingRole;
        internal static bool DoChangingRole(Player p)
        {
            var e=new PlayerChangingRoleEventArgs(p){NewItem=new Item(p)};
            ChangingRole?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerDyingEventArgs>? Dying;
        internal static bool DoDying(Player p)
        {
            var e=new PlayerDyingEventArgs(p){NewItem=new Item(p)};
            Dying?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerChangingItemEventArgs>? ChangingItem;
        internal static bool DoChangingItem(Player p)
        {
            var e=new PlayerChangingItemEventArgs(p){NewItem=new Item(p)};
            ChangingItem?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerDroppingItemEventArgs>? DroppingItem;
        internal static bool DoDroppingItem(Player p)
        {
            var e=new PlayerDroppingItemEventArgs(p){NewItem=new Item(p)};
            DroppingItem?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerDroppingAmmoEventArgs>? DroppingAmmo;
        internal static bool DoDroppingAmmo(Player p)
        {
            var e=new PlayerDroppingAmmoEventArgs(p){NewItem=new Item(p)};
            DroppingAmmo?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerThrowingItemEventArgs>? ThrowingItem;
        internal static bool DoThrowingItem(Player p)
        {
            var e=new PlayerThrowingItemEventArgs(p){NewItem=new Item(p)};
            ThrowingItem?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerUsingItemEventArgs>? UsingItem;
        internal static bool DoUsingItem(Player p)
        {
            var e=new PlayerUsingItemEventArgs(p){NewItem=new Item(p)};
            UsingItem?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerTogglingNoclipEventArgs>? TogglingNoclip;
        internal static bool DoTogglingNoclip(Player p)
        {
            var e=new PlayerTogglingNoclipEventArgs(p){NewItem=new Item(p)};
            TogglingNoclip?.Invoke(e);
            return e.IsAllowed;
        }
        internal static event Action<PlayerChangedRoleEventArgs>? ChangedRole;
        internal static event Action<PlayerDeathEventArgs>? Death;
        internal static event Action<PlayerLeftEventArgs>? Left;
        internal static void Change(Player p, RoleTypeId role, RoleChangeReason reason)
        {
            p.Role = role;
            ChangedRole?.Invoke(new(p, new(role), reason));
        }
        internal static void Die(Player p) => Death?.Invoke(new(p));
        internal static void Leave(Player p) => Left?.Invoke(new(p));
        internal static bool Detached => ChangedRole == null && Death == null && Left == null &&
            ChangingRole == null && Dying==null && ValidatedVisibility==null && ChangingItem==null &&
            DroppingItem==null && DroppingAmmo==null && ThrowingItem==null && UsingItem==null && TogglingNoclip==null;
    }
    internal static class WarheadEvents
    {
       internal static event Action<LabApi.Events.Arguments.WarheadEvents.WarheadDetonatingEventArgs>? Detonating;
       internal static void Trigger() => Detonating?.Invoke(new());
       internal static bool Detached => Detonating==null;
    }
    internal static class ServerEvents
    {
        internal static event Action<WaveRespawnedEventArgs>? WaveRespawned;
        internal static void Wave(params Player[] roster) => WaveRespawned?.Invoke(new(roster));
        internal static event Action<RoundStartingEventArgs>? RoundStarting;
        internal static void Start() => RoundStarting?.Invoke(new());
        internal static event Action<RoundEndedEventArgs>? RoundEnded;
        internal static event Action? WaitingForPlayers, RoundRestarted, Shutdown;
        internal static void End() => RoundEnded?.Invoke(new());
        internal static void Wait() => WaitingForPlayers?.Invoke();
        internal static void Restart() => RoundRestarted?.Invoke();
        internal static void Stop() => Shutdown?.Invoke();
        internal static bool Detached => WaitingForPlayers == null && RoundRestarted == null &&
            Shutdown == null && RoundEnded == null && RoundStarting==null && WaveRespawned==null;
    }
}
namespace UnityEngine { internal static class Time { internal static float realtimeSinceStartup; } }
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
            if (Loop!=null) throw new Exception("second coroutine");
            Loop = loop;
            Loop.MoveNext();
            return new();
        }
        internal static void KillCoroutines(CoroutineHandle _) => Loop = null;
        internal static void Advance(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                Time.realtimeSinceStartup = Math.Min(Time.realtimeSinceStartup + 1f / 60f, end);
                Loop?.MoveNext();
            }
        }
    }
}
