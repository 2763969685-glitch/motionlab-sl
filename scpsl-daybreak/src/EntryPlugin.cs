using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using PlayerRoles;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace Daybreak;

public sealed class EntryPlugin : Plugin<Config>
{
    public override string Name => "Daybreak";
    public override string Description => "破晓航线 · 第一人称轨道入场";
    public override string Author => "Daybreak";
    public override Version Version => new(1, 1, 0);
    public override Version RequiredApiVersion => new(1, 1, 7);
    internal static EntryPlugin? Instance { get; private set; }

    private sealed class Viewer(Player player)
    {
        internal readonly Player Player = player;
        internal readonly int Life = player.LifeId;
        internal readonly RoleTypeId Role = player.Role;
        internal Seat? Seat;
        internal bool Active = true;
        internal bool Valid => Connected(Player) && Player.LifeId == Life && Player.Role == Role;
    }

    private readonly Dictionary<Player, Viewer> viewers = new();
    private readonly Dictionary<Player, int> seen = new();
    private readonly HashSet<Player> optedOut = new();
    private readonly List<(Seat A, Seat B)> ignored = new();
    private readonly EntrySound sound = new();
    private Viewer[] roster = Array.Empty<Viewer>();
    private CoroutineHandle loop;
    private Stage? stage, retiring;
    private bool enabled, audio, ending, playing, checkedRoster;
    private float requested, buildAt, readyAt, lastCheck, start;
    private int previousFrame, previousCue, missed;
    private const float BuildTimeout = 10f;

    public override void Enable()
    {
        if (enabled) return;
        if (Instance != null)
        {
            Log.Warn("[Daybreak] 已有运行中的实例，跳过重复加载。");
            return;
        }
        enabled = true;
        Instance = this;
        try
        {
            PlayerEvents.ChangingRole += BeforeChange;
            PlayerEvents.ChangedRole += AfterChange;
            PlayerEvents.Dying += BeforeDeath;
            PlayerEvents.Death += AfterDeath;
            PlayerEvents.Left += Leave;
            PlayerEvents.ChangingItem += Hands;
            PlayerEvents.DroppingItem += Drop;
            PlayerEvents.DroppingAmmo += DropAmmo;
            PlayerEvents.ThrowingItem += Throw;
            PlayerEvents.UsingItem += Use;
            PlayerEvents.TogglingNoclip += Fly;
            PlayerEvents.ValidatedVisibility += Visibility;
            ServerEvents.WaveRespawned += Wave;
            ServerEvents.RoundStarting += BeforeRound;
            ServerEvents.RoundEnded += AfterRound;
            ServerEvents.RoundRestarted += Reset;
            ServerEvents.WaitingForPlayers += Reset;
            ServerEvents.Shutdown += Reset;
            WarheadEvents.Detonating += Evacuate;
            if (Config.SoundEnabled)
            {
                try { sound.Enable(); audio = true; }
                catch (Exception e) { Log.Warn("[Daybreak] 配乐初始化失败，继续静音播放。" + e.Message); }
            }
            loop = Timing.RunCoroutine(Watch(), Segment.Update);
            Log.Info("[Daybreak] 破晓航线已启用。管理员输入 .daybreak 试映，个人跳过用 .daybreak stop。");
        }
        catch { Disable(); throw; }
    }

    public override void Disable()
    {
        if (!enabled) return;
        enabled = false;
        Instance = null;
        PlayerEvents.ChangingRole -= BeforeChange;
        PlayerEvents.ChangedRole -= AfterChange;
        PlayerEvents.Dying -= BeforeDeath;
        PlayerEvents.Death -= AfterDeath;
        PlayerEvents.Left -= Leave;
        PlayerEvents.ChangingItem -= Hands;
        PlayerEvents.DroppingItem -= Drop;
        PlayerEvents.DroppingAmmo -= DropAmmo;
        PlayerEvents.ThrowingItem -= Throw;
        PlayerEvents.UsingItem -= Use;
        PlayerEvents.TogglingNoclip -= Fly;
        PlayerEvents.ValidatedVisibility -= Visibility;
        ServerEvents.WaveRespawned -= Wave;
        ServerEvents.RoundStarting -= BeforeRound;
        ServerEvents.RoundEnded -= AfterRound;
        ServerEvents.RoundRestarted -= Reset;
        ServerEvents.WaitingForPlayers -= Reset;
        ServerEvents.Shutdown -= Reset;
        WarheadEvents.Detonating -= Evacuate;
        Safe(() => Timing.KillCoroutines(loop));
        Reset();
        optedOut.Clear();
        Safe(sound.Disable);
        audio = false;
    }

    private void BeforeRound(RoundStartingEventArgs _) => Reset();
    private void AfterRound(RoundEndedEventArgs _) => Reset();
    private void Evacuate(WarheadDetonatingEventArgs _) => Finish(true);
    private void BeforeChange(PlayerChangingRoleEventArgs e) => Stop(e.Player);
    private void BeforeDeath(PlayerDyingEventArgs e) => Stop(e.Player);
    private void AfterDeath(PlayerDeathEventArgs e) => Stop(e.Player);
    private void Leave(PlayerLeftEventArgs e)
    {
        optedOut.Remove(e.Player);
        seen.Remove(e.Player);
        Stop(e.Player, true);
    }

    private static bool Connected(Player p) => p != null && !p.IsDestroyed && p.Connection != null &&
        !p.IsHost && !p.IsDummy && p.IsPlayer && p.IsReady;

    private void AfterChange(PlayerChangedRoleEventArgs e)
    {
        var p = e.Player;
        if (viewers.TryGetValue(p, out var viewer) && !viewer.Valid) Stop(p);
        if (e.ChangeReason is RoleChangeReason.Respawn or RoleChangeReason.RespawnMiniwave)
            Collect(p);
    }

    private void Wave(WaveRespawnedEventArgs e)
    {
        if (!Config.AutoPlay) return;
        foreach (var p in e.Players) Collect(p);
    }

    private void Collect(Player p)
    {
        if (!Config.AutoPlay || !Connected(p) || !Round.IsRoundInProgress ||
            p.Role is not (RoleTypeId.NtfCaptain or RoleTypeId.NtfPrivate or RoleTypeId.NtfSergeant or RoleTypeId.NtfSpecialist))
            return;
        // 两个入口都可先到。跳过和错过本场的观众也记生命号，避免另一通知延迟拉人。
        if (seen.TryGetValue(p, out int life) && life == p.LifeId) return;
        seen[p] = p.LifeId;
        if (playing && !viewers.ContainsKey(p)) { missed++; return; }
        Queue(p, true, out _);
    }

    private bool Seated(Player p) => playing && viewers.TryGetValue(p, out var v) && v.Seat != null;
    private void Hands(PlayerChangingItemEventArgs e) { if (e.NewItem != null && Seated(e.Player)) e.IsAllowed = false; }
    private void Drop(PlayerDroppingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void DropAmmo(PlayerDroppingAmmoEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void Throw(PlayerThrowingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void Use(PlayerUsingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void Fly(PlayerTogglingNoclipEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void Visibility(PlayerValidatedVisibilityEventArgs e)
    {
        if (e.IsVisible && e.Player != e.Target && Seated(e.Player) && Seated(e.Target)) e.IsVisible = false;
    }

    internal bool Preference(Player p, bool optIn, out string response)
    {
        if (optIn) optedOut.Remove(p);
        else { optedOut.Add(p); Stop(p); }
        response = optIn ? "本次连接已允许《破晓航线》入场。" : "已退出并关闭本次连接的《破晓航线》。";
        return true;
    }

    internal bool Skip(Player p, out string response)
    {
        bool stopped = Stop(p);
        response = stopped ? "已跳过《破晓航线》。" : "当前没有待播或正在观看的入场。";
        return stopped;
    }

    internal bool StopAll(out string response)
    {
        int count = viewers.Count;
        Finish(true);
        response = $"已结束 {count} 人的入场。";
        return count > 0;
    }

    internal bool Play(Player p, out string response) => Queue(p, false, out response);
    internal string Status =>
        $"破晓航线 1.1 · {(stage == null ? retiring != null ? "回收中" : "空闲" : playing ? "播放中" : "装配中")}，{viewers.Count} 人，" +
        $"{(stage?.Count ?? retiring?.Count ?? 0)} 个舞台物件（{(Config.LiteMode ? "轻量" : "标准")}），自动入场{(Config.AutoPlay ? "开" : "关")}，本局因场次重叠跳过 {missed} 人次。";

    private bool Queue(Player p, bool automatic, out string message)
    {
        if (!enabled || ending || !Round.IsRoundInProgress) { message = "请在回合开始后使用。"; return false; }
        if (!Connected(p)) { message = "需要已连接的真人玩家。"; return false; }
        if (optedOut.Contains(p)) { message = "玩家已关闭入场，可自行输入 .daybreak on 恢复。"; return false; }
        if (viewers.ContainsKey(p)) { message = "已加入本次放映。"; return false; }
        if (playing) { message = "放映已开始，请等本场结束。"; return false; }
        if (!automatic && Seat.Reason(p) is string reason) { message = reason; return false; }
        if (stage == null)
        {
            DrainRetiring();
            try { stage = new Stage(Config.LiteMode); }
            catch (Exception e)
            {
                Log.Warn("[Daybreak] 舞台初始化失败。" + e.Message);
                message = "舞台暂时不可用，请检查服务端日志。";
                return false;
            }
            requested = lastCheck = Time.realtimeSinceStartup;
            // 等待增援角色初始化，提前识别已被其他舞台占用的队员。
            buildAt = requested + (automatic ? .60f : 0);
            checkedRoster = false;
            readyAt = -1;
        }
        viewers.Add(p, new Viewer(p));
        message = "《破晓航线》正在装配。关闭控制台后观看，输入 .daybreak stop 可跳过。";
        return true;
    }

    private static void Safe(Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Warn("[Daybreak] 清理异常。" + e.Message); }
    }

    private void IgnorePairs(Seat seat)
    {
        foreach (var other in roster)
        {
            if (!other.Active || other.Seat == null || other.Seat == seat) continue;
            var a = seat.Controller;
            var b = other.Seat.Controller;
            if (a == null || b == null || a == b || Physics.GetIgnoreCollision(a, b)) continue;
            ignored.Add((seat, other.Seat));
            Physics.IgnoreCollision(a, b, true);
        }
    }

    private void RestorePairs(Seat seat)
    {
        for (int i = ignored.Count - 1; i >= 0; --i)
        {
            var pair = ignored[i];
            if (pair.A != seat && pair.B != seat) continue;
            ignored.RemoveAt(i);
            var a = pair.A.Controller;
            var b = pair.B.Controller;
            void Restore() { if (a != null && b != null) Physics.IgnoreCollision(a, b, false); }
            try { Restore(); } catch { Safe(Restore); }
        }
    }

    private bool Stop(Player p, bool disconnected = false)
    {
        if (!viewers.TryGetValue(p, out var viewer)) return false;
        // 写回选中物品可能立刻触发事件。先注销观众，传回后再恢复本场改变的碰撞对。
        viewers.Remove(p);
        viewer.Active = false;
        if (audio) Safe(() => sound.Stop(p));
        if (viewer.Seat != null)
        {
            Safe(() => viewer.Seat.Close(disconnected));
            RestorePairs(viewer.Seat);
        }
        if (viewers.Count == 0 && !ending) Finish(!playing);
        return true;
    }

    private void DrainRetiring()
    {
        var old = retiring;
        retiring = null;
        if (old != null) Safe(old.Dispose);
    }

    private void Reset()
    {
        Finish(true);
        seen.Clear();
        missed = 0;
    }

    private void Finish(bool immediate = false)
    {
        if (ending) return;
        ending = true;
        try
        {
            foreach (var p in new List<Player>(viewers.Keys)) Stop(p);
            roster = Array.Empty<Viewer>();
            var old = stage;
            stage = null;
            playing = false;
            if (immediate)
            {
                DrainRetiring();
                if (old != null) Safe(old.Dispose);
            }
            else if (old != null)
            {
                DrainRetiring();
                Safe(old.HideAll);
                retiring = old;
            }
            if (audio) Safe(sound.Clear);
        }
        finally { ending = false; }
    }

    private void Hint(Player p, string text)
    {
        if (!Config.HintsEnabled) return;
        // 短提示自行到期。离场不发送空字符串，以免清掉其他插件随后发出的内容。
        try { p.SendHint(text, 1.65f); }
        catch (Exception e) { Log.Warn("[Daybreak] 已跳过一条提示。" + e.Message); }
    }

    private void StartShow(float now)
    {
        playing = true;
        roster = new List<Viewer>(viewers.Values).ToArray();
        start = now + .37f;
        previousFrame = previousCue = -1;
        foreach (var v in roster)
        {
            if (!v.Active) continue;
            try
            {
                if (!v.Valid) { Stop(v.Player); continue; }
                v.Seat = new Seat(v.Player);
                IgnorePairs(v.Seat);
                if (!v.Active) continue;
                v.Seat.Enter(Stage.Eye);
                if (v.Active) Hint(v.Player, "破晓航线    /    输入 .daybreak stop 可跳过");
            }
            catch (Exception e)
            {
                if (!v.Active) continue;
                Log.Warn("[Daybreak] 一个席位未能入场。" + e.Message);
                Stop(v.Player);
            }
        }
    }

    private void Step(float now)
    {
        var set = stage;
        if (set == null) return;
        if (!Round.IsRoundInProgress || !(now >= lastCheck && now - lastCheck <= 2f)) { Finish(true); return; }
        lastCheck = now;
        if (!playing)
        {
            if (now < buildAt) return;
            if (now - requested > BuildTimeout)
            {
                Log.Warn("[Daybreak] 装配超时，取消入场。");
                Finish(true);
                return;
            }
            if (!checkedRoster)
            {
                checkedRoster = true;
                foreach (var v in new List<Viewer>(viewers.Values))
                    if (v.Active && (!v.Valid || Seat.Reason(v.Player) != null)) Stop(v.Player);
                if (stage != set) return;
            }
            if (!set.Ready)
            {
                set.Build(Math.Max(6, Math.Min(32, Config.BuildPerFrame)));
                return;
            }
            if (readyAt < 0) readyAt = now + .35f;
            if (now >= readyAt) StartShow(now);
            return;
        }

        float t = now - start;
        if (t >= Stage.Duration) { Finish(false); return; }
        int frame = t < 0 ? -1 : (int)(t * Math.Max(15, Math.Min(30, Config.SceneFps)));
        if (frame >= 0 && frame == previousFrame) return;
        bool first = frame >= 0 && previousFrame < 0;
        previousFrame = frame;
        int cue = t >= 14.40f ? 2 : t >= 4.95f ? 1 : t >= 1.60f ? 0 : -1;
        bool newCue = cue > previousCue;
        previousCue = cue;
        foreach (var v in roster)
        {
            if (!v.Active) continue;
            var p = v.Player;
            try
            {
                if (!v.Valid || v.Seat == null || !v.Seat.Hold()) { if (v.Active) Stop(p); continue; }
                if (first && audio && Config.SoundEnabled)
                {
                    try { sound.Play(p, start, Config.Volume); }
                    catch (Exception ex) { Log.Warn("[Daybreak] 此席静音播放。" + ex.Message); }
                }
                if (v.Active && newCue)
                    Hint(p, cue switch { 0 => "01    /    轨道站解锁", 1 => "02    /    破晓航线", _ => "03    /    地表着陆" });
            }
            catch (Exception e)
            {
                Log.Warn("[Daybreak] 座位中止。" + e.Message);
                if (v.Active) Stop(p);
            }
        }
        if (t >= 0 && stage == set) set.Animate(t);
    }

    private IEnumerator<float> Watch()
    {
        while (enabled)
        {
            yield return Timing.WaitForOneFrame;
            if (retiring != null)
            {
                try
                {
                    int budget = Math.Max(8, Math.Min(64, Config.TeardownPerFrame));
                    if (retiring.DisposeStep(budget)) retiring = null;
                }
                catch (Exception e)
                {
                    Log.Warn("[Daybreak] 分帧回收异常，改为立即清理。" + e.Message);
                    DrainRetiring();
                }
            }
            if (stage == null) continue;
            try { Step(Time.realtimeSinceStartup); }
            catch (Exception e) { Log.Warn("[Daybreak] 舞台异常，结束放映。" + e); Finish(true); }
        }
    }
}
