using System;
using System.Collections.Generic;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace TandemEntry;

internal sealed partial class CaptainStage
{
    // 每名增援者有独立的还原快照。布景、计时和假人属于整场，不能跟随首名观众离场。
    private sealed class Seat
    {
        internal readonly Player Player;
        internal readonly Overlay Display;
        internal readonly Vector3 Position;
        internal readonly CharacterController? Controller;
        internal string[] Tags = Sequence.CodeNames;
        private const float EffectSeconds = 28f;
        private readonly int life;
        private readonly Vector3 home, gravity;
        private readonly Vector2 gaze;
        private readonly bool god, spectatable, alreadyHeld;
        private readonly Item? hand;
        private bool entered, heldHere, moved, changedGravity, changedGod, changedSpectator, stowed;
        private bool registering, closed, exitedConnected;

        internal Seat(Player p, Vector3 eye, bool hsm, bool wave, bool clearNative = false)
        {
            if (!FogPlugin.Ready(p) || !p.IsAlive || !p.IsHuman || p.RoleBase is not IFpcRole fpc || p.Camera == null)
                throw new InvalidOperationException("请使用存活的第一人称人类角色。");
            alreadyHeld = p.TryGetEffect(out Ensnared? hold) && hold.Intensity > 0;
            if (p.IsNoclipEnabled || p.IsDisarmed || alreadyHeld || (!wave && p.CurrentItem != null))
                throw new InvalidOperationException("请收起手持物、关闭飞行，等待行动限制解除。");
            Player = p;
            Controller = fpc.FpcModule.CharController;
            life = p.LifeId;
            home = p.Position;
            gaze = p.LookRotation;
            gravity = p.Gravity;
            god = p.IsGodModeEnabled;
            spectatable = p.IsSpectatable;
            hand = p.CurrentItem;
            float eyeHeight = p.Camera.position.y - home.y;
            Position = eye - Vector3.up * (eyeHeight > .1f && eyeHeight < 1.5f ? eyeHeight : .65f);
            Display = new Overlay(p, hsm, clearNative);
        }

        private bool SameLife => !Player.IsDestroyed && Player.Connection != null &&
            Player.LifeId == life && Player.RoleBase is IFpcRole;

        private bool HoldsOurEnsnare => Player.TryGetEffect(out Ensnared? e) && e.Intensity == 1 &&
            Math.Abs(e.Duration - EffectSeconds) < .05f;

        private void Register(Action write)
        {
            registering = true;
            try { write(); }
            finally
            {
                registering = false;
                if (closed) RestoreFields();
            }
            if (closed || !SameLife || !Player.IsAlive)
                throw new InvalidOperationException("玩家在入席期间已离开或更换角色。");
        }

        internal void Enter()
        {
            if (closed || entered) throw new InvalidOperationException("席位已使用。");
            if (!Fits(Position)) throw new InvalidOperationException("席位坐标越界。");
            entered = true;
            if (hand != null)
            {
                stowed = true;
                Register(() => Player.CurrentItem = null);
                if (Player.CurrentItem != null) throw new InvalidOperationException("无法收起手持物。");
            }
            if (!god)
            {
                changedGod = true;
                Player.IsGodModeEnabled = true;
            }
            if (spectatable)
            {
                changedSpectator = true;
                Player.IsSpectatable = false;
            }
            changedGravity = true;
            Player.Gravity = Vector3.zero;
            heldHere = true;
            Register(() => Player.EnableEffect<Ensnared>(1, EffectSeconds, false));
            if (!HoldsOurEnsnare) throw new InvalidOperationException("无法锁定观察席位。");
            moved = true;
            Player.Position = Position;
            if ((Player.Position - Position).sqrMagnitude > 6.25f)
                throw new InvalidOperationException("玩家已被其他系统传送。");
            Player.LookRotation = new Vector2(0, 0);
        }

        internal bool Stay()
        {
            if (closed || !FogPlugin.Ready(Player) || !SameLife || !Player.IsAlive ||
                !Player.IsHuman || Player.Camera == null ||
                Player.IsNoclipEnabled || Player.IsDisarmed || Player.CurrentItem != null ||
                Player.Gravity.sqrMagnitude > .0001f || !Player.IsGodModeEnabled || !HoldsOurEnsnare) return false;
            float distance = (Player.Position - Position).sqrMagnitude;
            if (distance > 6.25f) return false;
            if (distance > .04f) Player.Position = Position;
            return true;
        }

        internal void Exit(bool connected)
        {
            if (closed) return;
            closed = true;
            exitedConnected = connected;
            Safe(() => Display.Dispose(connected && FogPlugin.Ready(Player)));
            if (!registering) RestoreFields();
        }

        private void RestoreFields()
        {
            if (!entered || !exitedConnected || Player.IsDestroyed || Player.Connection == null) return;
            entered = false;
            if (SameLife)
            {
                bool returnView = false;
                if (moved)
                {
                    Restore(() =>
                    {
                        if (!SameLife || !Player.IsAlive) return;
                        Vector3 here = Player.Position;
                        if ((here - Position).sqrMagnitude <= 6.25f)
                        {
                            returnView = true;
                            Player.Position = home;
                        }
                        else if ((here - home).sqrMagnitude < .01f) returnView = true;
                    });
                    if (returnView) Restore(() =>
                    {
                        if (SameLife && (Player.Position - home).sqrMagnitude < .01f) Player.LookRotation = gaze;
                    });
                }
                if (changedGravity) Restore(() =>
                {
                    if (SameLife && Player.Gravity.sqrMagnitude < .0001f) Player.Gravity = gravity;
                });
                if (heldHere) Restore(() =>
                {
                    if (SameLife && HoldsOurEnsnare) Player.DisableEffect<Ensnared>();
                });
                // 不发放新物品，不把中途失去的物品补回来。
                if (stowed) Safe(() =>
                {
                    if (hand != null && !hand.IsDestroyed && SameLife && Player.IsAlive && !Player.IsDisarmed &&
                        Player.CurrentItem == null && Player.Items.Contains(hand)) Player.CurrentItem = hand;
                });
            }
            if (changedSpectator) Restore(() =>
            {
                if (!Player.IsDestroyed && Player.Connection != null && !Player.IsSpectatable)
                    Player.IsSpectatable = spectatable;
            });
            if (changedGod) Restore(() =>
            {
                if (!Player.IsDestroyed && Player.Connection != null && Player.IsGodModeEnabled)
                    Player.IsGodModeEnabled = god;
            });
        }
    }

    private readonly List<Seat> seats = new();
    private readonly Dictionary<Player, Seat> byPlayer = new();
    private readonly List<(Seat A, Seat B)> ignored = new();
    private readonly Canvas canvas = new();
    private readonly Canvas compact = new();
    internal int Count => seats.Count;
    internal bool Contains(Player player) => byPlayer.ContainsKey(player);

    private void Add(Seat seat)
    {
        byPlayer.Add(seat.Player, seat);
        seats.Add(seat);
        try
        {
            var a = seat.Controller;
            if (a != null)
            {
                foreach (var other in seats)
                {
                    var b = other.Controller;
                    if (b == null || a == b || Physics.GetIgnoreCollision(a, b)) continue;
                    Physics.IgnoreCollision(a, b, true);
                    ignored.Add((seat, other));
                }
            }
            seat.Enter();
        }
        catch
        {
            Leave(seat.Player, true);
            throw;
        }
    }

    internal bool Leave(Player p, bool connected)
    {
        if (!byPlayer.TryGetValue(p, out var seat)) return false;
        byPlayer.Remove(p);
        seats.Remove(seat);
        Safe(() => sound?.Drop(p));
        Safe(() => seat.Exit(connected));
        // 传回出生点后再恢复属于本场的碰撞关系，保留其他插件原有设置。
        for (int i = ignored.Count - 1; i >= 0; --i)
        {
            var pair = ignored[i];
            if (pair.A != seat && pair.B != seat) continue;
            ignored.RemoveAt(i);
            Restore(() => {
                var a = pair.A.Controller;
                var b = pair.B.Controller;
                if (a != null && b != null) Physics.IgnoreCollision(a, b, false);
            });
        }
        return true;
    }

    internal void Admit(IEnumerable<Player> roster, Config settings)
    {
        waveIntro = true;
        // 角色更换和整波事件合并后再捕获出生点。捕获失败只影响本人。
        foreach (var player in roster.OrderBy(p => p.PlayerId))
        {
            try { Add(new Seat(player, Eye, settings.UseHintServiceMeow, true, settings.ClearNativeHintOnExit)); }
            catch (Exception ex) { Log.Warn($"[TandemEntry] 玩家 {player.PlayerId} 未能入席。{ex.Message}"); }
        }
        if (!settings.ShowNicknames) return;
        for (int i = 0; i < seats.Count; i += 4)
        {
            var tags = (string[])Sequence.CodeNames.Clone();
            for (int j = i; j < seats.Count && j < i + 4; ++j)
            {
                var s = seats[j];
                tags[j - i] = FogPlugin.SafeName(s.Player.Nickname, s.Player.PlayerId);
                s.Tags = tags;
            }
        }
    }

    private void Present(float t, Config settings, HashSet<Player> minimal)
    {
        string[]? fullTags = null, smallTags = null;
        for (int i = seats.Count - 1; i >= 0; --i)
        {
            var seat = seats[i];
            try
            {
                var tags = t >= 14.37 && t < 18.36 ? seat.Tags : Sequence.CodeNames;
                bool small = minimal.Contains(seat.Player);
                var frame = small ? compact : canvas;
                if ((small ? smallTags : fullTags) != tags)
                {
                    Sequence.Draw(frame, t, tags, settings.LightPulse, small);
                    if (small) smallTags = tags; else fullTags = tags;
                }
                seat.Display.Present(frame);
            }
            catch (Exception ex)
            {
                Log.Warn("[TandemEntry] 单人字幕异常，恢复该玩家。" + ex.Message);
                Leave(seat.Player, true);
            }
        }
    }
}
