using System;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace ClassifiedEntry;

// 第一人称观察席：玩家角色本身充当摄影机，同波多名观众共享同一套三维舞台与网络对象。
internal sealed class Seat
{
    private const float EffectSeconds = 16f;
    private const float ExitRadiusSquared = 2.25f;
    private readonly Player player;
    internal readonly CharacterController Controller;
    private readonly int life;
    private readonly Vector3 origin, gravity;
    private readonly Vector2 gaze;
    private readonly bool protectedBefore, spectatableBefore;
    private readonly Item? selected;
    private Vector3 eye, anchor;
    private bool started, closed, stowed, moved, changedGravity, changedGod, changedSpectator;
    private bool addedInvisible, addedFreeze, registering, left;

    internal static string? Reason(Player p)
    {
        if (p == null || p.IsDestroyed || p.Connection == null || p.IsHost || p.IsDummy || !p.IsPlayer || !p.IsReady ||
            !p.IsAlive || !p.IsHuman || p.RoleBase is not IFpcRole || p.Camera == null)
            return "需要在线、存活的第一人称人类角色。";
        if (p.IsNoclipEnabled || p.IsDisarmed)
            return "请先关闭飞行或等待行动限制解除。";
        if (!p.TryGetEffect<Ensnared>(out var freeze) || !p.TryGetEffect<Invisible>(out var cloak))
            return "该角色缺少入场需要的状态效果。";
        if (freeze.Intensity > 0 || cloak.Intensity > 0)
            return "请先等待现有的定身或隐身结束。";
        return null;
    }

    internal Seat(Player p)
    {
        if (Reason(p) is string reason) throw new InvalidOperationException(reason);
        player = p;
        var fpc = (IFpcRole)p.RoleBase;
        Controller = fpc.FpcModule.CharController;
        if (Controller == null) throw new InvalidOperationException("角色控制器尚未就绪。");
        life = p.LifeId;
        origin = p.Position;
        gravity = p.Gravity;
        gaze = p.LookRotation;
        protectedBefore = p.IsGodModeEnabled;
        spectatableBefore = p.IsSpectatable;
        selected = p.CurrentItem;
    }

    private bool SameLife => !player.IsDestroyed && player.Connection != null &&
        player.LifeId == life && player.RoleBase is IFpcRole;

    private void Validate()
    {
        if (closed || player.IsDestroyed || player.Connection == null || !SameLife || !player.IsAlive)
            throw new InvalidOperationException("玩家已离开或更换角色。");
    }

    private float CameraHeight()
    {
        float h = player.Camera.position.y - player.Position.y;
        return h > 0.1f && h < 1.5f ? h : 0.65f;
    }

    private void Register(Action write)
    {
        registering = true;
        try { write(); }
        finally
        {
            registering = false;
            if (closed) RestoreFields();
        }
        Validate();
    }

    internal void Enter(Vector3 eye)
    {
        if (closed || started) throw new InvalidOperationException("该座位已使用。");
        Validate();
        if (Reason(player) is string reason) throw new InvalidOperationException(reason);
        this.eye = eye;
        anchor = eye - Vector3.up * CameraHeight();
        started = true;
        try
        {
            if (selected != null)
            {
                stowed = true;
                Register(() => player.CurrentItem = null);
                if (player.CurrentItem != null) throw new InvalidOperationException("当前物品暂时不能收起。");
            }

            addedInvisible = true;
            Register(() => player.EnableEffect<Invisible>(1, EffectSeconds, false));
            addedFreeze = true;
            Register(() => player.EnableEffect<Ensnared>(1, EffectSeconds, false));
            if (!Active<Invisible>() || !Active<Ensnared>())
                throw new InvalidOperationException("游戏未允许隐藏或固定观众，已取消入场。");
            if (spectatableBefore)
            {
                changedSpectator = true;
                player.IsSpectatable = false;
                Validate();
            }
            if (!protectedBefore)
            {
                changedGod = true;
                player.IsGodModeEnabled = true;
                Validate();
            }
            changedGravity = true;
            player.Gravity = Vector3.zero;
            Validate();
            moved = true;
            player.Position = anchor;
            Validate();
            if ((player.Position - anchor).sqrMagnitude > ExitRadiusSquared)
                throw new InvalidOperationException("玩家已被传送，退出放映。");
            player.LookRotation = new Vector2(0, 0);
            Validate();
        }
        catch
        {
            Close(false);
            throw;
        }
    }

    private bool Active<T>() where T : StatusEffectBase =>
        player.TryGetEffect<T>(out var effect) && effect.Intensity == 1 &&
        Math.Abs(effect.Duration - EffectSeconds) < 0.05f;

    internal bool Hold()
    {
        if (!started || closed || player.IsDestroyed || player.Connection == null || !player.IsReady ||
            !SameLife || !player.IsAlive || !player.IsHuman || player.Camera == null ||
            player.IsNoclipEnabled || player.IsDisarmed || player.CurrentItem != null ||
            player.Gravity.sqrMagnitude > 0.0001f || !player.IsGodModeEnabled || !Active<Invisible>() || !Active<Ensnared>())
            return false;

        if ((player.Position - anchor).sqrMagnitude > ExitRadiusSquared) return false;
        Vector3 target = eye - Vector3.up * CameraHeight();
        if ((player.Position - target).sqrMagnitude > 0.0016f)
        {
            anchor = target;
            player.Position = target;
            Validate();
        }
        Vector2 look = player.LookRotation;
        if (Math.Abs(look.x) > 0.55f || Math.Abs((look.y + 540f) % 360f - 180f) > 0.55f)
            player.LookRotation = new Vector2(0, 0);
        return !closed;
    }

    private static void Restore(string field, Action action)
    {
        try { action(); }
        catch
        {
            try { action(); }
            catch (Exception ex) { Log.Warn("[ClassifiedEntry] 恢复" + field + "失败。" + ex.Message); }
        }
    }

    private void Undo<T>() where T : StatusEffectBase
    {
        if (SameLife && Active<T>())
            player.DisableEffect<T>();
    }

    internal void Close(bool disconnected)
    {
        if (closed) return;
        closed = true;
        left = disconnected;
        if (!registering) RestoreFields();
    }

    private void RestoreFields()
    {
        if (!started || left || player.IsDestroyed || player.Connection == null) return;

        bool returnView = false;
        if (moved)
        {
            Restore("出生位置", () =>
            {
                if (!SameLife || !player.IsAlive) return;
                Vector3 here = player.Position;
                if ((here - anchor).sqrMagnitude <= ExitRadiusSquared)
                {
                    returnView = true;
                    player.Position = origin;
                }
                else if ((here - origin).sqrMagnitude < 0.01f) returnView = true;
            });
            if (returnView) Restore("视角", () =>
            {
                if (SameLife && (player.Position - origin).sqrMagnitude < 0.01f) player.LookRotation = gaze;
            });
        }
        if (changedGravity) Restore("重力", () =>
        {
            if (SameLife && player.Gravity.sqrMagnitude < 0.0001f) player.Gravity = gravity;
        });
        if (addedFreeze) Restore("移动", () => Undo<Ensnared>());
        if (addedInvisible) Restore("外观", () => Undo<Invisible>());
        if (stowed) Restore("物品选择", () =>
        {
            if (SameLife && player.IsAlive && !player.IsDisarmed && player.CurrentItem == null &&
                selected != null && !selected.IsDestroyed && selected.CurrentOwner == player)
                player.CurrentItem = selected;
        });
        if (changedSpectator) Restore("旁观", () =>
        {
            if (!player.IsDestroyed && player.Connection != null && !player.IsSpectatable)
                player.IsSpectatable = spectatableBefore;
        });
        if (changedGod) Restore("保护", () =>
        {
            if (!player.IsDestroyed && player.Connection != null && player.IsGodModeEnabled)
                player.IsGodModeEnabled = protectedBefore;
        });
    }
}
