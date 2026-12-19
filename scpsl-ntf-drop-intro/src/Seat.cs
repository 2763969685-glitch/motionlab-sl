using System;
using System.Linq;
using System.Reflection;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace NtfDropIntro;

/// <summary>
/// Safely isolates each watching player at Stage.Eye (Invisible + Ensnared + GodMode + Zero Gravity),
/// then restores their saved spawn under the second white cover
/// before unlocking full gameplay controls at 22.05 s.
/// </summary>
internal sealed class Seat
{
    private const float EffectSeconds = Stage.Duration + 6f;
    private const float RadiusSquared = 1.5f * 1.5f;

    private static readonly PropertyInfo Role = typeof(Player).GetProperty("RoleBase")
        ?? throw new MissingMemberException("Player.RoleBase");
    private static readonly Assembly Host = Role.PropertyType.Assembly;
    private static readonly Func<Player, object> ReadRole = (Func<Player, object>)Role.GetMethod!
        .CreateDelegate(typeof(Func<Player, object>));
    private static readonly PropertyInfo? SpawnReason = Role.PropertyType.GetProperty("ServerSpawnReason");
    private static readonly Type Fpc = Host.GetType("PlayerRoles.FirstPersonControl.IFpcRole", true)!;
    private static readonly PropertyInfo Movement = Fpc.GetProperty("FpcModule")
        ?? throw new MissingMemberException("IFpcRole.FpcModule");
    private static readonly MemberInfo ControllerMember = (MemberInfo?)Movement.PropertyType.GetField("CharController")
        ?? Movement.PropertyType.GetProperty("CharController")
        ?? throw new MissingMemberException("FpcModule.CharController");
    private static readonly Effect Cloak = new("Invisible"), Hold = new("Ensnared");

    private sealed class Effect
    {
        private readonly MethodInfo _find, _enable, _disable, _intensity, _duration;

        internal Effect(string name)
        {
            var native = Host.GetType("CustomPlayerEffects." + name, true)!;
            MethodInfo Generic(string method, int count) => typeof(Player).GetMethods().Single(m =>
                m.Name == method && m.IsGenericMethodDefinition && m.GetParameters().Length == count)
                .MakeGenericMethod(native);
            _find = Generic("TryGetEffect", 1);
            _enable = Generic("EnableEffect", 3);
            _disable = Generic("DisableEffect", 0);
            _intensity = native.GetProperty("Intensity")?.GetMethod ?? throw new MissingMemberException(name, "Intensity");
            _duration = native.GetProperty("Duration")?.GetMethod ?? throw new MissingMemberException(name, "Duration");
        }

        private object? Find(Player p)
        {
            var args = new object?[] { null };
            return _find.Invoke(p, args) is true ? args[0] : null;
        }

        internal bool Free(Player p) => Find(p) is object target && _intensity.Invoke(target, null) is byte b && b == 0;

        internal Func<bool, bool> Acquire(Player p)
        {
            object target = Find(p) ?? throw new InvalidOperationException("当前角色没有需要的状态。");
            var value = (Func<byte>)_intensity.CreateDelegate(typeof(Func<byte>), target);
            var length = (Func<float>)_duration.CreateDelegate(typeof(Func<float>), target);
            if (value() != 0) throw new InvalidOperationException("当前角色已有行动限制。");
            return releasing => value() == 1 && Math.Abs(length() - EffectSeconds) < 0.01f &&
                (!releasing || ReferenceEquals(target, Find(p)));
        }

        internal void Apply(Player p) => _enable.Invoke(p, new object[] { (byte)1, EffectSeconds, false });
        internal void Remove(Player p) => _disable.Invoke(p, null);
    }

    internal static void Preflight()
    {
        if (Host.GetName().Name != "Northwood.SCPSL" || Cloak == null || Hold == null)
            throw new NotSupportedException("NtfDropIntro requires the SCP:SL 15.0 player controller.");
    }

    // WaveRespawned can include a selected player whose role change was cancelled.
    // Check the reason on the actual role when the server exposes it.
    internal static bool IsReinforcement(Player p) =>
        SpawnReason == null || SpawnReason.GetValue(ReadRole(p))?.ToString() is "Respawn" or "RespawnMiniwave";

    internal static string? Reason(Player p)
    {
        if (p == null || p.IsDestroyed || p.Connection == null || !p.IsReady || !p.IsPlayer || p.IsHost ||
            p.IsDummy || !p.IsAlive || !p.IsHuman || !Fpc.IsInstanceOfType(ReadRole(p)) || p.Camera == null)
            return "需要在线、存活的第一人称人类角色。";
        if (p.IsNoclipEnabled || p.IsDisarmed || !Cloak.Free(p) || !Hold.Free(p))
            return "请先关闭飞行，等待隐身和行动限制结束。";
        return null;
    }

    internal readonly Player Player;
    internal readonly CharacterController Controller;
    private readonly Stage _stage;
    private readonly int _life;
    private readonly object _role, _connection;
    private readonly Vector3 _position, _gravity;
    private readonly Vector2 _look;
    private readonly Item? _held;
    private Func<bool, bool>? _cloak, _freeze;
    private Vector3 _target;
    private bool _stowed, _moved, _changedGravity, _changedGod, _changedSpectator;
    private bool _returnedToLive;
    private bool _entering, _closed, _restoreLife;

    internal bool ReturnedToLive => _returnedToLive;

    internal Seat(Player p, Stage stage, Func<bool>? stillQueued = null)
    {
        if (Reason(p) is string reason) throw new InvalidOperationException(reason);
        Player = p;
        _stage = stage;
        _connection = p.Connection!;
        _life = p.LifeId;
        _role = ReadRole(p);
        object? movement = Movement.GetValue(_role);
        Controller = (ControllerMember is FieldInfo f ? f.GetValue(movement)
            : ((PropertyInfo)ControllerMember).GetValue(movement)) as CharacterController
            ?? throw new InvalidOperationException("角色尚未就绪。");
        if (Controller == null) throw new InvalidOperationException("角色控制器已失效。");
        _position = p.Position;
        _look = p.LookRotation;
        _gravity = p.Gravity;
        _held = p.CurrentItem;
        _target = Anchor();

        void Check()
        {
            if (_closed || !_stage.Ready || stillQueued?.Invoke() == false || !SameLife || !p.IsAlive || !p.IsReady ||
                p.IsNoclipEnabled || p.IsDisarmed || Controller == null)
                throw new InvalidOperationException("玩家或舞台状态已经改变。");
            if (_moved ? !AtSeat : !((p.Position - _position).sqrMagnitude <= RadiusSquared))
                throw new InvalidOperationException("玩家已被传送，取消入场。");
        }

        _entering = true;
        try
        {
            Check();
            _stage.Join(this);
            Check();
            if (_held != null)
            {
                _stowed = true;
                p.CurrentItem = null;
                Check();
                if (p.CurrentItem != null) throw new InvalidOperationException("无法收起当前物品。");
            }
            _cloak = Cloak.Acquire(p);
            Cloak.Apply(p);
            Check();
            _freeze = Hold.Acquire(p);
            Hold.Apply(p);
            Check();
            if (!_cloak(false) || !_freeze(false)) throw new InvalidOperationException("游戏未允许入场状态。");
            if (p.IsSpectatable)
            {
                _changedSpectator = true;
                p.IsSpectatable = false;
                Check();
            }
            if (!p.IsGodModeEnabled)
            {
                _changedGod = true;
                p.IsGodModeEnabled = true;
                Check();
            }
            if (_gravity.sqrMagnitude > 0f)
            {
                _changedGravity = true;
                p.Gravity = Vector3.zero;
                Check();
            }
            if (!Protected) throw new InvalidOperationException("无法保护观众。");
            _moved = true;
            p.Position = _target;
            Check();
            p.LookRotation = Vector2.zero;
            Check();
            if (!FacingStage(p.LookRotation) || !Protected || p.CurrentItem != null)
                throw new InvalidOperationException("游戏未接受入场视角或保护状态。");
        }
        catch
        {
            Restore(true);
            throw;
        }
        finally
        {
            _entering = false;
            if (_closed) Release();
        }
    }

    private bool Connected => !Player.IsDestroyed && ReferenceEquals(Player.Connection, _connection);
    private bool SameLife => Connected && ReferenceEquals(ReadRole(Player), _role) && Player.LifeId == _life;
    private bool AtSeat => (Player.Position - _target).sqrMagnitude <= RadiusSquared;
    private bool AtLiveSpawn => (Player.Position - _position).sqrMagnitude <= RadiusSquared;
    private bool Protected => Player.IsGodModeEnabled && !Player.IsSpectatable &&
        (_returnedToLive || Player.Gravity.sqrMagnitude < 0.0001f) &&
        (_returnedToLive || _cloak?.Invoke(false) == true) && _freeze?.Invoke(false) == true;

    private static bool FacingStage(Vector2 gaze) =>
        Math.Abs(gaze.x) <= 0.55f && Math.Abs((gaze.y + 540f) % 360f - 180f) <= 0.55f;

    private Vector3 Anchor()
    {
        float height = Player.Camera.position.y - Player.Position.y;
        return Stage.Eye - Vector3.up * (height > 0.1f && height < 1.5f ? height : 0.65f);
    }

    /// <summary>
    /// Called during the final covered return (t = 21.70 s).
    /// Silently teleports the viewer back to their real Site-02 Surface spawn point and facing
    /// so when the white flash fades, they are already standing in the live game world!
    /// </summary>
    internal void ReturnToLiveSpawn()
    {
        if (_closed || _returnedToLive || !SameLife || !Player.IsAlive || !AtSeat) return;
        Player.Position = _position;
        // Position overrides can invoke other plugins synchronously. Never write the
        // saved facing, gravity or effects onto a replacement role or teleport.
        if (_closed || !SameLife || !Player.IsAlive) return;
        if (!AtLiveSpawn) throw new InvalidOperationException("服务器未接受过渡归位。");
        _returnedToLive = true;
        Recover("过渡视角", () =>
        {
            if (!_closed && SameLife && Player.IsAlive && AtLiveSpawn) Player.LookRotation = _look;
        });
        if (_changedGravity) Recover("过渡重力", () =>
        {
            if (!_closed && SameLife) RestoreGravity();
        });
        Recover("过渡外观", () =>
        {
            if (!_closed && SameLife && _cloak?.Invoke(true) == true) Cloak.Remove(Player);
        });
    }

    private void RestoreGravity()
    {
        if (Player.Gravity.sqrMagnitude < 0.0001f)
        {
            Player.Gravity = _gravity;
            if (SameLife && Player.Gravity.sqrMagnitude < 0.0001f && _gravity.sqrMagnitude >= 0.0001f)
                throw new InvalidOperationException("服务器未接受重力恢复。");
        }
        _changedGravity = false;
    }

    internal bool Valid
    {
        get
        {
            if (_closed || _entering || !_stage.Ready || !SameLife || !Player.IsReady || !Player.IsAlive ||
                !Player.IsHuman || Player.Camera == null || Controller == null || Player.IsNoclipEnabled ||
                Player.IsDisarmed || Player.CurrentItem != null || !Protected) return false;

            if (_returnedToLive)
                return AtLiveSpawn;

            if (!AtSeat) return false;
            var anchor = Anchor();
            if ((Player.Position - anchor).sqrMagnitude > 0.0016f)
            {
                _target = anchor;
                Player.Position = _target;
                if (_closed || !SameLife || (Player.Position - _target).sqrMagnitude > 0.0016f) return false;
            }
            if (FacingStage(Player.LookRotation)) return true;
            Player.LookRotation = Vector2.zero;
            return !_closed && SameLife && FacingStage(Player.LookRotation);
        }
    }

    internal static void Recover(string field, Action action)
    {
        try { action(); }
        catch
        {
            try { action(); }
            catch (Exception e) { Log.Warn("[NtfDrop] 恢复" + field + "失败。" + e.GetBaseException().Message); }
        }
    }

    internal void Restore(bool sameRole)
    {
        if (_closed) return;
        _closed = true;
        _restoreLife = sameRole;
        if (!_entering) Release();
    }

    private void Release()
    {
        bool OwnLife() => _restoreLife && SameLife;
        try
        {
            if (_moved && !_returnedToLive)
            {
                Recover("位置", () =>
                {
                    if (!OwnLife() || !Player.IsAlive || !AtSeat) return;
                    Player.Position = _position;
                    if ((Player.Position - _position).sqrMagnitude > 0.01f && AtSeat)
                        throw new InvalidOperationException("服务器未接受返回位置。");
                });
                Recover("视角", () =>
                {
                    if (OwnLife() && Player.IsAlive && (Player.Position - _position).sqrMagnitude < 0.01f)
                        Player.LookRotation = _look;
                });
            }
            if (_changedGravity) Recover("重力", () =>
            {
                // Death/leave callbacks may still expose the outgoing life. Restore
                // its temporary controls even when position and inventory are unsafe.
                if (SameLife) RestoreGravity();
            });
            Recover("移动", () => { if (SameLife && _freeze?.Invoke(true) == true) Hold.Remove(Player); });
            Recover("外观", () => { if (SameLife && _cloak?.Invoke(true) == true) Cloak.Remove(Player); });
            if (_stowed) Recover("物品选择", () =>
            {
                if (OwnLife() && Player.IsAlive && !Player.IsDisarmed && Player.CurrentItem == null &&
                    _held != null && !_held.IsDestroyed && _held.CurrentOwner == Player) Player.CurrentItem = _held;
            });
            if (_changedSpectator) Recover("旁观", () =>
            {
                if (Connected && !Player.IsSpectatable) Player.IsSpectatable = true;
            });
            if (_changedGod) Recover("保护", () =>
            {
                if (Connected && Player.IsGodModeEnabled) Player.IsGodModeEnabled = false;
            });
        }
        finally { _stage.Leave(this); }
    }
}
