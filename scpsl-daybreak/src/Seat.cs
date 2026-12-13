using System;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace Daybreak;

// 角色本身就是摄影机。每位观众有单独的恢复记录，同波观众只共享三维布景。
internal sealed class Seat
{
    private const float EffectSeconds = 26f;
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
        return h > .1f && h < 1.5f ? h : .65f;
    }

    // ChangingItem 与 UpdatingEffect 都可能在底层写入之前触发退出。
    // 延至同步调用返回再还原，避免后续写入把已经退出的玩家重新定身。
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
                // 仅收起当前物品。原库存和物品序号留在角色身上。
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
        Math.Abs(effect.Duration - EffectSeconds) < .05f;

    internal bool Hold()
    {
        if (!started || closed || player.IsDestroyed || player.Connection == null || !player.IsReady ||
            !SameLife || !player.IsAlive || !player.IsHuman || player.Camera == null ||
            player.IsNoclipEnabled || player.IsDisarmed || player.CurrentItem != null ||
            player.Gravity.sqrMagnitude > .0001f || !player.IsGodModeEnabled || !Active<Invisible>() || !Active<Ensnared>()) return false;

        // 尊重其他系统的传送。仅校正浮点误差以外的小幅滑动、眼高变化和鼠标偏移。
        if ((player.Position - anchor).sqrMagnitude > ExitRadiusSquared) return false;
        Vector3 target = eye - Vector3.up * CameraHeight();
        if ((player.Position - target).sqrMagnitude > .0016f)
        {
            anchor = target;
            player.Position = target;
            Validate();
        }
        Vector2 look = player.LookRotation;
        if (Math.Abs(look.x) > .55f || Math.Abs((look.y + 540f) % 360f - 180f) > .55f)
            player.LookRotation = new Vector2(0, 0);
        return !closed;
    }

    private static void Restore(string field, Action action)
    {
        try { action(); }
        catch
        {
            try { action(); }
            catch (Exception ex) { Log.Warn("[Daybreak] 恢复" + field + "失败。" + ex.Message); }
        }
    }

    private void Undo<T>() where T : StatusEffectBase
    {
        // 不撤销已被其他插件替换为不同强度或时长的效果。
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

        // 每项单独恢复，角色已切换或其他插件已传送时，不能把新角色拽回旧出生点。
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
                else if ((here - origin).sqrMagnitude < .01f) returnView = true;
            });
            if (returnView) Restore("视角", () =>
            {
                if (SameLife && (player.Position - origin).sqrMagnitude < .01f) player.LookRotation = gaze;
            });
        }
        if (changedGravity) Restore("重力", () =>
        {
            if (SameLife && player.Gravity.sqrMagnitude < .0001f) player.Gravity = gravity;
        });
        if (addedFreeze) Restore("移动", () => Undo<Ensnared>());
        if (addedInvisible) Restore("外观", () => Undo<Invisible>());
        if (stowed) Restore("物品选择", () =>
        {
            if (SameLife && player.IsAlive && !player.IsDisarmed && player.CurrentItem == null &&
                selected != null && !selected.IsDestroyed && selected.CurrentOwner == player)
                player.CurrentItem = selected;
        });
        // 旁观和保护属于连接，即使已经换角也要撤回本席打开的标志。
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
