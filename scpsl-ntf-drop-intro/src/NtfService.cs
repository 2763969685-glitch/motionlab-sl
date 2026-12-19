using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace NtfDropIntro;

/// <summary>
/// Multi-player MTF Epsilon-11 wave coordinator.
/// Collects a spawning NTF wave within 0.36 s, shares one 3D Stage and one EntrySound transmitter,
/// gives every player a personalized DisplayKit canvas with real nicknames and "▲ 你",
/// and restores each saved spawn under the final white cover.
/// </summary>
internal sealed class NtfService
{
    private static class Native
    {
        private static readonly PropertyInfo RoleProp = typeof(Player).GetProperty("Role")!;
        private static readonly Type? PermissionType = RoleProp.PropertyType.Assembly.GetType("PlayerPermissions");

        internal static bool CanPreview(Player p)
        {
            if (PermissionType == null) return false;
            var check = typeof(Player).GetMethod("HasPermission", new[] { PermissionType });
            return check?.Invoke(p, new[] { Enum.Parse(PermissionType, "PlayersManagement") }) is true;
        }

        internal static string ReadName(Player p)
        {
            string? d = p.DisplayName;
            if (!string.IsNullOrWhiteSpace(d)) return d!;
            return p.Nickname ?? "E11-UNIT";
        }

        internal static (string RankEn, string RankCn, int Priority)? ReadNtfRank(Player p)
        {
            return RoleProp.GetValue(p)?.ToString() switch
            {
                "NtfCaptain" => ("CAPTAIN", "指挥官", 40),
                "NtfSergeant" => ("SERGEANT", "中士", 30),
                "NtfSpecialist" => ("SPECIALIST", "专家", 20),
                "NtfPrivate" => ("PRIVATE", "列兵", 10),
                _ => null
            };
        }

        // This server's GOC loadouts reuse NtfCaptain and NtfSpecialist. Only
        // automatic admission is filtered; an explicit API call stays authoritative.
        internal static bool IsGoc(Player p) =>
            p.CustomInfo is "GOC · 奇术打击二组" or "GOC · 奇术打击二组队长";
        internal static (string RankEn, string RankCn, int Priority)? ReadWaveRank(Player p) =>
            IsGoc(p) ? null : ReadNtfRank(p);
    }

    private enum Admission { Wave, ServerApi, Preview }

    private sealed class Viewer
    {
        internal readonly int Life;
        internal readonly object Connection;
        internal readonly string RankEn;
        internal readonly string RankCn;
        internal readonly int Priority;
        internal readonly Admission Source;
        internal Seat? Seat;
        internal HudTimeline? Timeline;
        internal DisplayView? View;
        internal SquadRoster? PreparedRoster;

        internal bool Matches(Player p) => !p.IsDestroyed && ReferenceEquals(p.Connection, Connection) && Life == p.LifeId;

        internal Viewer(Player p, string rankEn, string rankCn, int priority, Admission source)
        {
            Life = p.LifeId;
            Connection = p.Connection!;
            RankEn = rankEn;
            RankCn = rankCn;
            Priority = priority;
            Source = source;
        }
    }

    private readonly Dictionary<Player, Viewer> _viewers = new();
    private readonly Dictionary<Player, (int Life, object Connection, double At)> _pending = new();
    private readonly Dictionary<Player, int> _seenLife = new();
    private readonly HashSet<Player> _disabled = new();
    private readonly List<Player> _order = new();
    private readonly EntrySound _sound = new();

    private Stage? _stage;
    private SquadRoster? _roster;
    private bool _available, _playing, _retiring, _manualShow, _masksShown, _resetting;
    private bool _defaultCompact, _defaultWide, _wide;
    private bool _compact;
    private const double CollectWindow = 0.36;
    private double _queued, _started, _readyAt;
    private int _shown = -1;

    internal bool Available => _available;
    internal bool DefaultCompact => _defaultCompact;

    internal void Enable()
    {
        Stage.Preflight();
        _sound.Enable();
        _available = true;
        PlayerEvents.ChangingRole += BeforeChange;
        PlayerEvents.Dying += OnDying;
        PlayerEvents.Death += OnDeath;
        PlayerEvents.ChangingItem += BlockItem;
        PlayerEvents.DroppingItem += BlockDrop;
        PlayerEvents.DroppingAmmo += BlockAmmo;
        PlayerEvents.ThrowingItem += BlockThrow;
        PlayerEvents.UsingItem += BlockUse;
        PlayerEvents.TogglingNoclip += BlockFly;
        ServerEvents.WaveRespawned += OnWave;
        ServerEvents.RoundEnded += OnRoundEnd;
        ServerEvents.WaitingForPlayers += OnReset;
    }

    internal void Disable()
    {
        _available = false;
        PlayerEvents.ChangingRole -= BeforeChange;
        PlayerEvents.Dying -= OnDying;
        PlayerEvents.Death -= OnDeath;
        PlayerEvents.ChangingItem -= BlockItem;
        PlayerEvents.DroppingItem -= BlockDrop;
        PlayerEvents.DroppingAmmo -= BlockAmmo;
        PlayerEvents.ThrowingItem -= BlockThrow;
        PlayerEvents.UsingItem -= BlockUse;
        PlayerEvents.TogglingNoclip -= BlockFly;
        ServerEvents.WaveRespawned -= OnWave;
        ServerEvents.RoundEnded -= OnRoundEnd;
        ServerEvents.WaitingForPlayers -= OnReset;
        Reset();
        _disabled.Clear();
        _seenLife.Clear();
        _sound.Disable();
    }

    private void OnRoundEnd(RoundEndedEventArgs _) => Reset();
    private void OnReset()
    {
        Reset();
        _seenLife.Clear();
    }
    private void BeforeChange(PlayerChangingRoleEventArgs e) { if (e.IsAllowed) Stop(e.Player); }
    private void OnDying(PlayerDyingEventArgs e) { if (e.IsAllowed) Stop(e.Player); }
    private void OnDeath(PlayerDeathEventArgs e) => Stop(e.Player, restore: false);

    private bool Seated(Player p) => _viewers.TryGetValue(p, out var v) && v.Seat != null && v.Matches(p);
    private void BlockItem(PlayerChangingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void BlockDrop(PlayerDroppingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void BlockAmmo(PlayerDroppingAmmoEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void BlockThrow(PlayerThrowingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void BlockUse(PlayerUsingItemEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }
    private void BlockFly(PlayerTogglingNoclipEventArgs e) { if (Seated(e.Player)) e.IsAllowed = false; }

    internal void Left(Player p)
    {
        Stop(p, restore: false);
        _disabled.Remove(p);
        _seenLife.Remove(p);
    }

    internal void Changed(PlayerChangedRoleEventArgs e, bool respawn)
    {
        // An explicit API call or the wave callback can arrive first. A repeated
        // notification for the exact same life must not evict that viewer.
        if (_viewers.TryGetValue(e.Player, out var v) && v.Matches(e.Player)) return;
        if (respawn && _pending.TryGetValue(e.Player, out var seen) && !e.Player.IsDestroyed &&
            ReferenceEquals(e.Player.Connection, seen.Connection) && e.Player.LifeId == seen.Life) return;
        Stop(e.Player, restore: false);
        if (_available && respawn) Observe(e.Player);
    }

    private void OnWave(WaveRespawnedEventArgs e)
    {
        bool mtf = e.Wave is MtfWave or MiniMtfWave;
        foreach (var p in e.Players)
        {
            try
            {
                if (p == null || p.IsDestroyed || p.Connection == null) continue;
                if (mtf) { Observe(p); continue; }
                // ChangedRole(Respawn) also fires for Chaos and custom waves.
                // Cancel their fallback, even if a plugin assigns an NTF base role.
                _pending.Remove(p);
                _seenLife[p] = p.LifeId;
                if (_viewers.TryGetValue(p, out var v) && v.Source == Admission.Wave && v.Matches(p)) Stop(p);
            }
            catch (Exception ex) { Log.Warn("[NtfDrop] 已跳过失效的增援事件成员。" + ex.Message); }
        }
    }

    private bool Open(Player p) => _available && !_resetting && _stage == null && !_playing && !_retiring && p != null &&
        !_disabled.Contains(p) && !_viewers.ContainsKey(p) &&
        (_viewers.Count == 0 || (!_manualShow && Time.realtimeSinceStartupAsDouble - _queued < CollectWindow));

    private void Observe(Player p)
    {
        if (!Open(p) || _pending.ContainsKey(p) || p.IsDestroyed || p.Connection == null) return;
        if (_seenLife.TryGetValue(p, out int seen) && seen == p.LifeId) return;
        _pending.Add(p, (p.LifeId, p.Connection, Time.realtimeSinceStartupAsDouble));
    }

    private void ResolveRoster(double now)
    {
        _order.Clear();
        _order.AddRange(_pending.Keys);
        foreach (var p in _order)
        {
            if (!_pending.TryGetValue(p, out var seen)) continue;
            try
            {
                if (p.IsDestroyed || !ReferenceEquals(p.Connection, seen.Connection) || p.LifeId != seen.Life ||
                    _disabled.Contains(p) || _viewers.ContainsKey(p) || now - seen.At > 4.0)
                {
                    _pending.Remove(p);
                    continue;
                }
                if (p.IsReady && p.IsPlayer && p.IsAlive && Seat.IsReinforcement(p) && Native.ReadWaveRank(p) is { } rank)
                    Enqueue(p, rank.RankEn, rank.RankCn, rank.Priority, Admission.Wave, seen.At, _defaultCompact);
                else if (now - seen.At >= CollectWindow)
                    _pending.Remove(p);
            }
            catch (Exception ex)
            {
                _pending.Remove(p);
                Log.Warn("[NtfDrop] 已跳过失效的九尾狐增援成员。" + ex.Message);
            }
        }
    }

    internal bool TryBeginNtf(Player p, bool compact = false)
    {
        if (!Open(p)) return false;
        try
        {
            if (p.IsDestroyed || p.Connection == null || !p.IsReady || !p.IsPlayer ||
                !p.IsAlive || Seat.Reason(p) != null) return false;
            var rank = Native.ReadNtfRank(p) ?? ("OPERATIVE", "机动队员", 25);
            Enqueue(p, rank.RankEn, rank.RankCn, rank.Priority, Admission.ServerApi, Time.realtimeSinceStartupAsDouble, compact);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn("[NtfDrop] 成员未就绪。" + ex.Message);
            return false;
        }
    }

    private void Enqueue(Player p, string rankEn, string rankCn, int priority, Admission source, double at, bool compact)
    {
        _pending.Remove(p);
        _seenLife[p] = p.LifeId;
        if (_viewers.Count == 0)
        {
            _queued = at;
            _manualShow = source == Admission.Preview;
            _compact = compact;
            _wide = _defaultWide;
            _roster = null;
        }
        _viewers.Add(p, new Viewer(p, rankEn, rankCn, priority, source));
    }

    internal bool Command(Player p, string[] args, out string response)
    {
        string cmd = args.Length == 0 ? "full" : args[0].ToLowerInvariant();
        if (cmd is "stop" or "skip")
        {
            if (!_pending.ContainsKey(p) && !_viewers.ContainsKey(p))
            {
                response = "当前没有待播或正在播放的九尾狐入场动画。";
                return true;
            }
            Stop(p);
            response = "已跳过本次九尾狐入场动画。";
            return true;
        }
        if (cmd == "off")
        {
            _disabled.Add(p);
            Stop(p);
            response = "本次连接已关闭九尾狐自动增援入场动画。";
            return true;
        }
        if (cmd == "on")
        {
            _disabled.Remove(p);
            response = "已恢复九尾狐自动增援入场动画。";
            return true;
        }
        if (cmd == "lens")
        {
            if (!Native.CanPreview(p)) { response = "切换机位需要玩家管理权限。"; return false; }
            if (args.Length == 1)
            {
                response = $"当前机位 {(_defaultWide ? "wide" : "standard")}，输入 .ntf lens standard 或 .ntf lens wide 切换。";
                return true;
            }
            if (args.Length != 2 || args[1].ToLowerInvariant() is not ("standard" or "wide"))
            {
                response = "请输入 .ntf lens standard 或 .ntf lens wide。";
                return false;
            }
            _defaultWide = args[1].ToLowerInvariant() == "wide";
            response = _defaultWide ? "下次入场使用宽视场机位。玩家视场保持不变。" : "下次入场使用标准机位。";
            return true;
        }
        if (cmd == "mode")
        {
            if (!Native.CanPreview(p)) { response = "修改默认模式需要玩家管理权限。"; return false; }
            if (args.Length < 2 || (args[1].ToLowerInvariant() is not ("full" or "compact")))
            {
                response = $"当前默认模式：{(_defaultCompact ? "compact (16.72s)" : "full (22.05s)")}。用法：.ntf mode [full|compact]";
                return true;
            }
            _defaultCompact = args[1].ToLowerInvariant() == "compact";
            response = $"九尾狐自动增援已切换为：{(_defaultCompact ? "实战精简版 (16.72s)" : "电影完整版 (22.05s)")}。";
            return true;
        }
        if (cmd is not ("full" or "compact" or "preview"))
        {
            response = "用法：" + NtfIntroCommand.Usage;
            return false;
        }
        if (!_available) { response = "九尾狐入场舞台未就绪，请检查 SL 15.0 服务端日志。"; return false; }
        if (!Native.CanPreview(p)) { response = "手动预览三维入场需要玩家管理权限。"; return false; }
        if (_resetting || _viewers.Count != 0 || _pending.Count != 0 || _stage != null)
        { response = "入场舞台正在使用中，请稍后再试。"; return false; }
        if (Seat.Reason(p) is string reason) { response = reason; return false; }

        bool compact = cmd == "compact";
        var rank = Native.ReadNtfRank(p) ?? ("CAPTAIN", "指挥官", 40);
        Enqueue(p, rank.RankEn, rank.RankCn, 40, Admission.Preview, Time.realtimeSinceStartupAsDouble, compact);
        float len = Stage.Duration - (compact ? NtfHud.CompactOffset : 0f);
        response = $"正在装配九尾狐入场舞台（{(compact ? "精简版" : "完整版")} {len:0.0} 秒）。输入 .ntf stop 跳过。";
        return true;
    }

    internal void Stop(Player p, bool restore = true)
    {
        if (p == null) return;
        if (_pending.TryGetValue(p, out var seen))
        {
            _pending.Remove(p);
            _seenLife[p] = seen.Life;
        }
        if (!_viewers.TryGetValue(p, out var v)) return;
        _viewers.Remove(p);
        if (!_masksShown) _roster = null;
        try { v.Seat?.Restore(restore); }
        catch (Exception e) { Log.Error("[NtfDrop] " + e); }
        try { v.View?.Dispose(); }
        catch (Exception e) { Log.Error("[NtfDrop] " + e); }
        try { _sound.Stop(p); }
        catch (Exception e) { Log.Error("[NtfDrop] " + e); }
        if (_viewers.Count == 0 && _stage != null) _retiring = true;
    }

    private bool Current(Player p, Viewer v, Stage current) =>
        !_retiring && _stage == current && _viewers.TryGetValue(p, out var kept) && kept == v;

    private bool Eligible(Player p, Viewer v) =>
        v.Matches(p) && Seat.Reason(p) == null &&
        (v.Source != Admission.Wave || (Seat.IsReinforcement(p) && Native.ReadWaveRank(p) != null));

    private SquadRoster EnsureRoster()
    {
        if (_roster != null) return _roster;
        var list = new List<SquadMember>(_viewers.Count);
        foreach (var p in new List<Player>(_viewers.Keys))
        {
            if (!_viewers.TryGetValue(p, out var v)) continue;
            try
            {
                if (!Eligible(p, v)) { Stop(p); continue; }
                list.Add(new SquadMember(Native.ReadName(p), v.RankEn, v.RankCn, v.Priority, p));
            }
            catch (Exception ex)
            {
                Stop(p);
                Log.Warn("[NtfDrop] 跳过无法读取的队员。" + ex.Message);
            }
        }
        _roster = new SquadRoster(list);
        return _roster;
    }

    private bool PrepareViews(Stage current)
    {
        var roster = EnsureRoster();
        int budget = 3;
        _order.Clear();
        _order.AddRange(_viewers.Keys);
        for (int i = 0; i < _order.Count; i++)
        {
            var p = _order[i];
            if (!_viewers.TryGetValue(p, out var v) || v.PreparedRoster == roster) continue;
            if (budget-- == 0) return false;
            try
            {
                v.View?.Dispose();
                v.View = null;
                if (!Eligible(p, v)) { Stop(p); continue; }
                int viewerSlot = roster.IndexOf(p);
                var timeline = NtfHud.Build(roster, viewerSlot, _compact, showSkipHint: true);
                timeline.Seek(0f);
                var view = new DisplayView(p, timeline, deferSpawn: true);
                if (!Current(p, v, current)) { view.Dispose(); continue; }
                v.Timeline = timeline;
                v.View = view;
                v.PreparedRoster = roster;
            }
            catch (Exception ex)
            {
                Stop(p);
                Log.Warn("[NtfDrop] 个人战术界面未能载入。" + ex.Message);
            }
        }
        return roster == _roster;
    }

    private void Admit(Player p, Viewer v, Stage current)
    {
        if (!Eligible(p, v) || v.View == null) { Stop(p); return; }
        var seat = new Seat(p, current, () => Current(p, v, current));
        if (!Current(p, v, current))
        {
            seat.Restore(true);
            return;
        }
        v.Seat = seat;
    }

    private void ShowMasks(Stage current)
    {
        _order.Clear();
        _order.AddRange(_viewers.Keys);
        // A custom role can finish assigning itself while the stage is loading.
        // Invalidate all prepared rosters before showing any of them.
        for (int i = 0; i < _order.Count; i++)
        {
            var p = _order[i];
            if (!_viewers.TryGetValue(p, out var v)) continue;
            try
            {
                if (!Eligible(p, v) || v.View == null || v.Timeline == null) Stop(p);
            }
            catch (Exception ex)
            {
                Stop(p);
                Log.Warn("[NtfDrop] 入场前队员状态已改变。" + ex.Message);
            }
        }
        if (_roster == null || current != _stage || _retiring) return;

        // Freeze the launch roster here. Individual skips from this point on
        // must not recreate the other players' canvases or reorder their slots.
        _masksShown = true;
        for (int i = 0; i < _order.Count; i++)
        {
            var p = _order[i];
            if (!_viewers.TryGetValue(p, out var v)) continue;
            try
            {
                v.Timeline!.Seek(0f);
                v.View!.Refresh();
                v.View.Show();
            }
            catch (Exception ex)
            {
                if (Current(p, v, current)) Stop(p);
                Log.Warn("[NtfDrop] 入场遮罩未能显示。" + ex.Message);
            }
        }
    }

    internal void Tick(double now)
    {
        if (_resetting || (_pending.Count == 0 && _viewers.Count == 0 && _stage == null)) return;
        try
        {
            if (_pending.Count > 0) ResolveRoster(now);
            if (_viewers.Count == 0 && _stage == null) return;
            if (_retiring)
            {
                if (_stage == null || _stage.Teardown(36))
                {
                    _stage = null;
                    _roster = null;
                    _playing = _retiring = _masksShown = false;
                    _readyAt = 0;
                    _shown = -1;
                    _order.Clear();
                    _sound.Clear();
                }
                return;
            }

            if (!_playing)
            {
                if (!_manualShow && now - _queued < CollectWindow) return;
                if (now - _queued > 4.5) { Reset(); return; }
                _pending.Clear();
                var current = _stage ??= new Stage(_compact, _wide);
                bool assembled = current.Ready || current.Build(34);
                if (current != _stage || _retiring) return;
                if (!_masksShown)
                {
                    if (!PrepareViews(current) || current != _stage || _retiring || !assembled) return;
                    if (_readyAt == 0)
                    {
                        current.Seek(0f);
                        try { _sound.Prepare(); }
                        catch (Exception ex) { Log.Warn("[NtfDrop] 本场静音。" + ex.Message); }
                        _readyAt = now + 0.16;
                    }
                    if (now < _readyAt - 0.05) return;
                    ShowMasks(current);
                    _readyAt = now + 0.05;
                    return;
                }
                if (now < _readyAt) return;

                current.CheckBeforeAdmission();
                _order.Clear();
                _order.AddRange(_viewers.Keys);
                for (int i = 0; i < _order.Count; i++)
                {
                    var p = _order[i];
                    if (!_viewers.TryGetValue(p, out var v)) continue;
                    try { Admit(p, v, current); }
                    catch (Exception ex) { Stop(p); Log.Warn("[NtfDrop] 跳过本次入场。" + ex.Message); }
                }
                if (current != _stage) return;
                if (_viewers.Count == 0) { _retiring = true; return; }

                _playing = true;
                _started = Time.realtimeSinceStartupAsDouble;
                _shown = 0;
                try { _sound.Play(_viewers.Keys, _started, _compact); }
                catch (Exception ex) { Log.Warn("[NtfDrop] 本场静音。" + ex.Message); }
                return;
            }

            double elapsed = Math.Max(0.0, now - _started);
            float timelineSec = NtfHud.SourceTime((float)elapsed, _compact);
            int frame = Math.Min(Stage.Frames - 2, Stage.PlaybackKey(timelineSec));
            bool redraw = frame != _shown && timelineSec < Stage.Duration;
            bool triggerLiveReturn = timelineSec >= NtfHud.WhiteFlashPeak;

            if (redraw)
            {
                if (!triggerLiveReturn) _stage!.Seek(frame / (float)Stage.Fps);
                _shown = frame;
            }

            _order.Clear();
            _order.AddRange(_viewers.Keys);
            for (int i = 0; i < _order.Count; i++)
            {
                var p = _order[i];
                if (!_viewers.TryGetValue(p, out var v)) continue;
                try
                {
                    if (timelineSec >= Stage.Duration || v.Seat?.Valid != true ||
                        (redraw && v.Source == Admission.Wave && Native.IsGoc(p)))
                    {
                        Stop(p);
                        continue;
                    }
                    if (redraw && v.Timeline != null && v.View != null)
                    {
                        v.Timeline.Seek(frame / (float)Stage.Fps);
                        v.View.Refresh();
                    }
                    if (triggerLiveReturn && !v.Seat.ReturnedToLive)
                        v.Seat.ReturnToLiveSpawn();
                }
                catch (Exception ex)
                {
                    Stop(p);
                    Log.Error("[NtfDrop] " + ex);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("[NtfDrop] " + ex);
            Reset();
        }
    }

    internal void Reset()
    {
        if (_resetting) return;
        _resetting = true;
        try
        {
            _pending.Clear();
            foreach (var p in new List<Player>(_viewers.Keys)) Stop(p);
            try { _sound.Clear(); }
            finally { _stage?.Dispose(); }
        }
        finally
        {
            _stage = null;
            _roster = null;
            _order.Clear();
            _readyAt = 0;
            _shown = -1;
            _playing = _retiring = _masksShown = _resetting = false;
        }
    }
}
