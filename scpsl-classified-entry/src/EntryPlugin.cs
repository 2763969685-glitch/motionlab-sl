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

namespace ClassifiedEntry;

public sealed class EntryPlugin : Plugin<Config>
{
    public override string Name => "ClassifiedEntry";
    public override string Description => "绝对保密 SITE-02 · 低带宽分段同步三维收容室入场";
    public override string Author => "ClassifiedEntry";
    public override Version Version => new(1, 0, 0);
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
    private LodPreset? runtimeLodOverride;
    private string lastStatsReport = "尚无放映记录。管理员可使用 .classified 试映后查看实测带宽报告。";
    private bool enabled, audio, ending, playing, checkedRoster;
    private float requested, buildAt, readyAt, lastCheck, start;
    private int previousFrame, previousCue;
    private const float BuildTimeout = 10f;

    public override void Enable()
    {
        if (enabled) return;
        if (Instance != null)
        {
            Log.Warn("[ClassifiedEntry] 已有运行中的实例，跳过重复加载。");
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
                catch (Exception e) { Log.Warn("[ClassifiedEntry] 配乐初始化失败，继续静音播放。" + e.Message); }
            }
            loop = Timing.RunCoroutine(Watch(), Segment.Update);
            Log.Info($"[ClassifiedEntry] 绝对保密 SITE-02 入场已启用（LOD={ActiveLod}, 分段同步={Config.SegmentedStreaming}, 自适应降频={Config.AdaptiveSendRate}）。输入 .classified 试映。");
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

    internal LodPreset ActiveLod => runtimeLodOverride ?? Config.ParseLod();

    internal string Status
    {
        get
        {
            if (stage == null)
                return $"空闲 | LOD={ActiveLod} | 分段同步={Config.SegmentedStreaming} | 自适应发包={Config.AdaptiveSendRate} | 上次实测: {lastStatsReport}";
            string phase = playing ? $"放映中 t={Math.Max(0f, Time.realtimeSinceStartup - start):F1}s/{Stage.Duration:F1}s" : "预热 Seg0 中";
            return $"{phase} | 观众={viewers.Count} | 在网物件={stage.ActiveToyCount} | {stage.Telemetry.FormatSummary(stage.Lod, Math.Max(0.1f, Time.realtimeSinceStartup - start))}";
        }
    }

    internal string LastStats => stage != null
        ? stage.Telemetry.FormatSummary(stage.Lod, Math.Max(0.1f, Time.realtimeSinceStartup - start))
        : lastStatsReport;

    internal bool SetLod(string presetName, out string response)
    {
        if (string.Equals(presetName, "standard", StringComparison.OrdinalIgnoreCase)) runtimeLodOverride = LodPreset.Standard;
        else if (string.Equals(presetName, "lite", StringComparison.OrdinalIgnoreCase)) runtimeLodOverride = LodPreset.Lite;
        else if (string.Equals(presetName, "ultralite", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(presetName, "ultra", StringComparison.OrdinalIgnoreCase)) runtimeLodOverride = LodPreset.UltraLite;
        else
        {
            response = "无效档位，请使用 standard / lite / ultralite。";
            return false;
        }
        response = $"已切换下次放映 LOD 档位为 {runtimeLodOverride}。";
        return true;
    }

    internal bool Preference(Player p, bool enable, out string response)
    {
        if (enable)
        {
            optedOut.Remove(p);
            response = "已重新开启自动入场放映。";
        }
        else
        {
            optedOut.Add(p);
            response = "已为你关闭自动入场放映，输入 .classified on 可恢复。";
        }
        return true;
    }

    internal bool Play(Player player, out string response)
    {
        if (!enabled) { response = "插件未启用。"; return false; }
        if (!Round.IsRoundInProgress) { response = "请在对局进行中试映。"; return false; }
        if (Warhead.IsDetonated) { response = "核弹已引爆，禁止进棚。"; return false; }
        if (viewers.ContainsKey(player)) { response = "你已在放映队列中。"; return false; }
        if (playing) { response = "当前正在放映中，请等待本轮结束（约 9 秒）。"; return false; }
        if (Seat.Reason(player) is string reason) { response = reason; return false; }

        Enroll(player, manual: true);
        response = $"已加入绝对保密入场放映（LOD={ActiveLod}，分段预热中），输入 .classified stop 可随时跳过。";
        return true;
    }

    internal bool Skip(Player player, out string response)
    {
        if (!viewers.ContainsKey(player)) { response = "你当前不在入场放映中。"; return false; }
        Stop(player);
        response = "已跳过入场并恢复原位。";
        return true;
    }

    internal bool StopAll(out string response)
    {
        if (stage == null && viewers.Count == 0) { response = "当前没有进行中的放映。"; return false; }
        Finish(immediate: true);
        response = "已中止全部观众的入场放映并回收场景。";
        return true;
    }

    private void Enroll(Player p, bool manual)
    {
        if (viewers.ContainsKey(p)) return;
        if (!manual && optedOut.Contains(p)) return;
        float now = Time.realtimeSinceStartup;
        if (stage == null)
        {
            DrainRetiring();
            stage = new Stage(Config.ToStageOptions(runtimeLodOverride));
            requested = lastCheck = now;
            buildAt = now + (manual ? 0f : 0.20f);
            readyAt = -1f;
            playing = checkedRoster = false;
        }
        viewers[p] = new Viewer(p);
        seen[p] = p.LifeId;
    }

    private void Wave(WaveRespawnedEventArgs ev)
    {
        if (!enabled || !Config.AutoPlay || !Round.IsRoundInProgress || Warhead.IsDetonated || playing) return;
        if (ev.Wave.Faction != Faction.FoundationStaff) return;
        foreach (var p in ev.Players)
            if (Connected(p) && !optedOut.Contains(p) && (!seen.TryGetValue(p, out int id) || id != p.LifeId) && Seat.Reason(p) == null)
                Enroll(p, manual: false);
    }

    private void BeforeRound(RoundStartingEventArgs _) => Reset();
    private void AfterRound(RoundEndedEventArgs _) => Reset();
    private void Evacuate(WarheadDetonatingEventArgs _) => Finish(immediate: true);
    private void Reset() { Finish(immediate: true); seen.Clear(); }

    private void BeforeChange(PlayerChangingRoleEventArgs ev) { if (viewers.ContainsKey(ev.Player)) Stop(ev.Player); }
    private void AfterChange(PlayerChangedRoleEventArgs ev) { if (viewers.ContainsKey(ev.Player)) Stop(ev.Player); }
    private void BeforeDeath(PlayerDyingEventArgs ev) { if (viewers.ContainsKey(ev.Player)) Stop(ev.Player); }
    private void AfterDeath(PlayerDeathEventArgs ev) { if (viewers.ContainsKey(ev.Player)) Stop(ev.Player); }
    private void Leave(PlayerLeftEventArgs ev)
    {
        optedOut.Remove(ev.Player);
        seen.Remove(ev.Player);
        if (viewers.ContainsKey(ev.Player)) Stop(ev.Player, disconnected: true);
    }

    private void Hands(PlayerChangingItemEventArgs ev) { if (viewers.TryGetValue(ev.Player, out var v) && v.Seat != null) ev.IsAllowed = false; }
    private void Drop(PlayerDroppingItemEventArgs ev) { if (viewers.TryGetValue(ev.Player, out var v) && v.Seat != null) ev.IsAllowed = false; }
    private void DropAmmo(PlayerDroppingAmmoEventArgs ev) { if (viewers.TryGetValue(ev.Player, out var v) && v.Seat != null) ev.IsAllowed = false; }
    private void Throw(PlayerThrowingItemEventArgs ev) { if (viewers.TryGetValue(ev.Player, out var v) && v.Seat != null) ev.IsAllowed = false; }
    private void Use(PlayerUsingItemEventArgs ev) { if (viewers.TryGetValue(ev.Player, out var v) && v.Seat != null) ev.IsAllowed = false; }
    private void Fly(PlayerTogglingNoclipEventArgs ev) { if (viewers.TryGetValue(ev.Player, out var v) && v.Seat != null) ev.IsAllowed = false; }

    private void Visibility(PlayerValidatedVisibilityEventArgs ev)
    {
        if (viewers.TryGetValue(ev.Player, out var a) && a.Seat != null &&
            viewers.TryGetValue(ev.Target, out var b) && b.Seat != null)
            ev.IsVisible = false;
    }

    private void IgnorePairs(Seat incoming)
    {
        foreach (var v in viewers.Values)
        {
            if (v.Seat == null || ReferenceEquals(v.Seat, incoming)) continue;
            try
            {
                Physics.IgnoreCollision(incoming.Controller, v.Seat.Controller, true);
                ignored.Add((incoming, v.Seat));
            }
            catch { }
        }
    }

    private void RestoreCollisions()
    {
        for (int i = ignored.Count - 1; i >= 0; i--)
        {
            var (a, b) = ignored[i];
            try
            {
                if (a.Controller != null && b.Controller != null)
                    Physics.IgnoreCollision(a.Controller, b.Controller, false);
            }
            catch { }
        }
        ignored.Clear();
    }

    private void Stop(Player p, bool disconnected = false)
    {
        if (!viewers.TryGetValue(p, out var v)) return;
        v.Active = false;
        viewers.Remove(p);
        if (audio) Safe(() => sound.Stop(p));
        if (v.Seat != null) Safe(() => v.Seat.Close(disconnected));
        if (viewers.Count == 0 && !ending) Finish(immediate: false);
    }

    private void DrainRetiring()
    {
        var old = retiring;
        retiring = null;
        if (old != null) Safe(old.Dispose);
    }

    private void Finish(bool immediate)
    {
        if (ending) return;
        ending = true;
        try
        {
            var old = stage;
            stage = null;
            playing = checkedRoster = false;
            var snapshot = new List<Viewer>(viewers.Values);
            viewers.Clear();
            roster = Array.Empty<Viewer>();

            foreach (var v in snapshot)
            {
                v.Active = false;
                if (v.Seat != null) Safe(() => v.Seat.Close(false));
            }
            RestoreCollisions();
            if (audio) Safe(sound.Clear);

            if (old != null)
            {
                lastStatsReport = old.Telemetry.FormatSummary(old.Lod, Stage.Duration);
                if (immediate)
                {
                    DrainRetiring();
                    Safe(old.Dispose);
                }
                else
                {
                    DrainRetiring();
                    Safe(old.HideAll);
                    retiring = old;
                }
            }
        }
        finally { ending = false; }
    }

    private void Hint(Player p, string text)
    {
        if (!Config.HintsEnabled) return;
        try { p.SendHint(text, 1.55f); }
        catch (Exception e) { Log.Warn("[ClassifiedEntry] 提示发送跳过。" + e.Message); }
    }

    private void StartShow(float now)
    {
        playing = true;
        roster = new List<Viewer>(viewers.Values).ToArray();
        start = now + 0.28f;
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
                if (v.Active) Hint(v.Player, "SITE-02 // 绝对保密    |    输入 .classified stop 可跳过");
            }
            catch (Exception e)
            {
                if (!v.Active) continue;
                Log.Warn("[ClassifiedEntry] 观众席位入场失败。" + e.Message);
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
                Log.Warn("[ClassifiedEntry] 场景预热超时，已取消入场。");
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
                set.Build(now - requested);
                return;
            }
            if (readyAt < 0f) readyAt = now + 0.22f;
            if (now >= readyAt) StartShow(now);
            return;
        }

        float t = now - start;
        if (t >= Stage.Duration) { Finish(false); return; }

        int fps = Math.Max(12, Math.Min(30, Config.TargetFps));
        int frame = t < 0f ? -1 : (int)(t * fps);
        if (frame >= 0 && frame == previousFrame) return;
        bool first = frame >= 0 && previousFrame < 0;
        previousFrame = frame;

        int cue = t >= 7.50f ? 3 : t >= 4.55f ? 2 : t >= 2.05f ? 1 : t >= 0.35f ? 0 : -1;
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
                    catch (Exception ex) { Log.Warn("[ClassifiedEntry] 此席静音播放。" + ex.Message); }
                }
                if (v.Active && newCue)
                {
                    Hint(p, cue switch
                    {
                        0 => "01  //  气密闸门泄压开启",
                        1 => "02  //  SITE-02 无菌收容区",
                        2 => "03  //  收容红光告警启动",
                        _ => "04  //  绝对保密 · 异常体收容锁定",
                    });
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ClassifiedEntry] 席位中止。" + e.Message);
                if (v.Active) Stop(p);
            }
        }

        if (t >= 0f && stage == set) set.Animate(t);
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
                    int budget = Math.Max(6, Math.Min(64, Config.TeardownPerFrame));
                    if (retiring.DisposeStep(budget))
                    {
                        lastStatsReport = retiring.Telemetry.FormatSummary(retiring.Lod, Stage.Duration);
                        retiring = null;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[ClassifiedEntry] 分帧回收异常，转为立即清理。" + e.Message);
                    DrainRetiring();
                }
            }
            if (stage == null) continue;
            try { Step(Time.realtimeSinceStartup); }
            catch (Exception e) { Log.Warn("[ClassifiedEntry] 舞台异常，结束放映。" + e); Finish(true); }
        }
    }

    private static bool Connected(Player p) => p != null && !p.IsDestroyed && p.Connection != null && p.IsReady;

    private static void Safe(Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Warn("[ClassifiedEntry] 清理异常：" + e.Message); }
    }
}
