using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using PlayerRoles;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace TandemEntry;

public sealed partial class FogPlugin : Plugin<Config>
{
    public override string Name => "TandemEntry";
    public override string Description => "雾港 / FOGHARBOR · 四人编队入场";
    public override string Author => "FogHarbor";
    public override Version Version => new(1, 2, 1);
    public override Version RequiredApiVersion => new(1, 1, 7);
    internal static FogPlugin? Active { get; private set; }
    internal string Status => $"《雾港》播放或待播 {PlayingCount} 人，收集增援 {wave.Count} 人，音轨 {audio.Count} 路。自动增援 {(!Config.AutoPlay ? "关闭" : Config.EnableCaptainStage ? "完整实景" : "仅 HUD")}。{StageStatus}";
    private int PlayingCount => groups.Sum(g => g.Members.Count) + stages.Sum(s => s.Count);

    private sealed class Audience(Player player, bool meow, bool clearNative)
    {
        internal readonly Player Player = player;
        internal readonly RoleTypeId Role = player.Role;
        internal readonly bool Alive = player.IsAlive;
        internal readonly Overlay Screen = new(player, meow, clearNative);
        internal bool Valid => Ready(Player) && Player.Role == Role && (!Alive || Player.IsAlive);
    }

    private sealed class Group(float at, string[] tags)
    {
        internal readonly float Start = at;
        internal readonly string[] Tags = tags;
        internal readonly List<Audience> Members = new(4);
        internal int Last = -1;
    }

    private readonly List<Group> groups = new();
    private readonly Dictionary<Player, (RoleTypeId Role, int Life)> wave = new();
    // 已接收的生命在个人跳过后也保留，避免两个事件重新播放同一波。
    private readonly Dictionary<Player, int> seenLife = new();
    private readonly Dictionary<Player, float> cooldown = new();
    private readonly HashSet<Player> minimal = new();
    private readonly AudioBus audio = new();
    private readonly Canvas reduced = new();

    internal bool SetQuality(Player p, bool light, out string response)
    {
        if (!Ready(p)) { response = "该玩家尚未就绪。"; return false; }
        if (light) minimal.Add(p); else minimal.Remove(p);
        response = light ? "已切换精简字幕。" : "已切换完整 HUD。";
        return true;
    }
    private readonly Canvas surface = new();
    private CoroutineHandle job;
    private float readyAt;
    private bool enabled;

    public override void Enable()
    {
        if (enabled) return;
        if (Active != null) { Log.Warn("[TandemEntry] 已有运行中的实例，跳过重复加载。"); return; }
        enabled = true;
        Active = this;
        ServerEvents.WaveRespawned += Respawned;
        ServerEvents.RoundEnded += EndRound;
        ServerEvents.RoundStarting += RoundStarts;
        ServerEvents.RoundEndingConditionsCheck += BeforeEndCheck;
        ServerEvents.RoundRestarted += Reset;
        ServerEvents.WaitingForPlayers += Reset;
        ServerEvents.Shutdown += Reset;
        PlayerEvents.ValidatedVisibility += Visibility;
        PlayerEvents.ChangingItem += ChangingItem;
        PlayerEvents.ChangingRole += BeforeChange;
        PlayerEvents.ChangedRole += Change;
        PlayerEvents.Death += Die;
        PlayerEvents.Left += Leave;
        if (Config.VolumePercent > 0) audio.Prepare();
        job = Timing.RunCoroutine(Animate(), Segment.Update);
        Log.Info("[TandemEntry] 雾港已启用。" +
            (Config.AutoPlay && Config.EnableCaptainStage ? "九尾狐增援将自动进入完整三维演出。" : "九尾狐自动实景已关闭。") +
            "个人跳过用 .fogin stop，管理员试映用 fogin stage。");
    }

    public override void Disable()
    {
        if (!enabled) return;
        enabled = false;
        Active = null;
        ServerEvents.WaveRespawned -= Respawned;
        ServerEvents.RoundEnded -= EndRound;
        ServerEvents.RoundStarting -= RoundStarts;
        ServerEvents.RoundEndingConditionsCheck -= BeforeEndCheck;
        ServerEvents.RoundRestarted -= Reset;
        ServerEvents.WaitingForPlayers -= Reset;
        ServerEvents.Shutdown -= Reset;
        PlayerEvents.ValidatedVisibility -= Visibility;
        PlayerEvents.ChangingItem -= ChangingItem;
        PlayerEvents.ChangingRole -= BeforeChange;
        PlayerEvents.ChangedRole -= Change;
        PlayerEvents.Death -= Die;
        PlayerEvents.Left -= Leave;
        Timing.KillCoroutines(job);
        Reset();
        audio.Unload();
        minimal.Clear();
    }

    internal static bool Ready(Player p) =>
        !p.IsDestroyed && !p.IsHost && !p.IsDummy && p.Connection != null && p.IsPlayer && p.IsReady;
    private void EndRound(RoundEndedEventArgs _) => Reset();
    private void Leave(PlayerLeftEventArgs e) { Cancel(e.Player, false); cooldown.Remove(e.Player); minimal.Remove(e.Player); seenLife.Remove(e.Player); }
    private void Die(PlayerDeathEventArgs e) => Cancel(e.Player);

    private static bool IsNtf(RoleTypeId role) => role is RoleTypeId.NtfCaptain or
        RoleTypeId.NtfSergeant or RoleTypeId.NtfSpecialist or RoleTypeId.NtfPrivate;

    private void Change(PlayerChangedRoleEventArgs e)
    {
        var p = e.Player;
        if (p.IsDummy || p.IsHost) return;
        bool respawn = e.ChangeReason is RoleChangeReason.Respawn or RoleChangeReason.RespawnMiniwave;
        if (respawn && seenLife.TryGetValue(p, out int life) && life == p.LifeId) return;
        Cancel(p);
        if (respawn) Collect(p, e.NewRole.RoleTypeId);
    }

    private void Respawned(WaveRespawnedEventArgs e)
    {
        // LabAPI 的列表与其他插件共享，不保留列表引用，也不直接排序。
        if (!Config.AutoPlay) return;
        foreach (var p in e.Players)
            if (p != null && Ready(p)) Collect(p, p.Role);
    }

    private void Collect(Player p, RoleTypeId role)
    {
        if (!Config.AutoPlay || !Ready(p) || Config.AutoRoles == null ||
            !Config.AutoRoles.Any(s => string.Equals(s?.Trim(), role.ToString(), StringComparison.OrdinalIgnoreCase)) ||
            (seenLife.TryGetValue(p, out int life) && life == p.LifeId)) return;
        if (Busy(p)) Cancel(p);
        seenLife[p] = p.LifeId;
        if (wave.Count == 0) readyAt = Time.realtimeSinceStartup + .45f;
        wave[p] = (role, p.LifeId);
    }

    // 最多 7 个全角字或 12 个窄字符。只保留文字、数字和常用标点，
    // 过滤换行、TMP 标签、转义符与双向控制字符，避免拼进其他图层。
    internal static string SafeName(string? name, int id)
    {
        var sb = new StringBuilder();
        int units = 0;
        foreach (char c in name ?? "")
        {
            if (!char.IsLetterOrDigit(c) && " -_·.丨".IndexOf(c) < 0) continue;
            if (c == ' ' && (sb.Length == 0 || sb[sb.Length - 1] == ' ')) continue;
            if ((units += c < 128 ? 7 : 12) > 84) break;
            sb.Append(c);
        }
        string tag = sb.ToString().Trim();
        return tag.Length == 0 ? "FH-" + id.ToString("000", CultureInfo.InvariantCulture) : tag;
    }

    private bool Busy(Player p) => Watching(p) != null || wave.ContainsKey(p) || groups.Any(g => g.Members.Exists(a => a.Player == p));

    internal bool Preview(Player p, out string response)
    {
        if (!Ready(p)) { response = "当前玩家尚未就绪。"; return false; }
        if (Busy(p)) { response = "《雾港》已经开始。输入 .fogin stop 跳过。"; return false; }
        float now = Time.realtimeSinceStartup;
        if (cooldown.TryGetValue(p, out float until) && now < until)
        {
            response = $"请在 {Math.Ceiling(until - now)} 秒后再次预览。";
            return false;
        }
        cooldown[p] = now + Math.Max(5, Math.Min(300, Config.PreviewCooldownSeconds));
        // 仅向发出命令的玩家播放。单人预览保留自己的昵称，其他位置使用片中代号。
        Start(new[] { p }, now + .65f);
        response = "即将预览《雾港》。关闭控制台观看，.fogin stop 可跳过。";
        return true;
    }

    internal bool Admin(bool play, bool team, Player? target, out string response)
    {
        var list = new List<Player>();
        foreach (var p in Player.List)
            if (Ready(p) && (target == null || p == target || (team && p.Team == target.Team))) list.Add(p);

        int count = 0;
        if (play)
        {
            list.RemoveAll(Busy);
            count = Start(list, Time.realtimeSinceStartup + .65f);
        }
        else
        {
            foreach (var p in list) if (Cancel(p)) count++;
        }
        response = play ? $"已为 {count} 人安排《雾港》，跳过已有动画的玩家。" : $"已停止 {count} 人的动画。";
        return count > 0;
    }

    private int Start(IEnumerable<Player> list, float at)
    {
        int count = 0;
        // 多个小队共享时钟和音轨，按阵营拆分后按数字 ID 排序，昵称只在本组出现。
        foreach (var team in list.GroupBy(p => p.Team))
        {
            Group? crew = null;
            foreach (var p in team.OrderBy(person => person.PlayerId))
            {
                if (crew == null || crew.Members.Count >= 4)
                {
                    crew = new Group(at, (string[])Sequence.CodeNames.Clone());
                    groups.Add(crew);
                }
                if (Config.ShowNicknames) crew.Tags[crew.Members.Count] = SafeName(p.Nickname, p.PlayerId);
                crew.Members.Add(new Audience(p, Config.UseHintServiceMeow, Config.ClearNativeHintOnExit));
                count++;
            }
        }
        return count;
    }

    private void Remove(Group crew, int index, bool clear = true)
    {
        Audience a = crew.Members[index];
        crew.Members.RemoveAt(index);
        try { a.Screen.Dispose(clear && Ready(a.Player)); }
        catch (Exception ex) { Log.Warn("[TandemEntry] 提示清理失败。" + ex.Message); }
        audio.Drop(a.Player);
    }

    internal bool Cancel(Player p, bool clear = true)
    {
        bool cancelled = wave.Remove(p);
        if (LeaveStage(p, clear)) cancelled = true;
        for (int i = groups.Count - 1; i >= 0; i--)
        {
            var crew = groups[i];
            int index = crew.Members.FindIndex(a => a.Player == p);
            if (index < 0) continue;
            Remove(crew, index, clear);
            if (crew.Members.Count == 0) groups.RemoveAt(i);
            cancelled = true;
        }
        return cancelled;
    }

    private void Reset()
    {
        FinishStage();
        wave.Clear();
        seenLife.Clear();
        cooldown.Clear();
        foreach (var crew in groups)
            while (crew.Members.Count != 0) Remove(crew, crew.Members.Count - 1);
        groups.Clear();
        audio.Clear();
    }

    private IEnumerator<float> Animate()
    {
        while (true)
        {
            yield return Timing.WaitForOneFrame;
            float now = Time.realtimeSinceStartup;
            UpdateStage(now);
            if (wave.Count > 0 && now >= readyAt)
            {
                var roster = wave.Where(x => Ready(x.Key) && x.Key.IsAlive && x.Key.Role == x.Value.Role &&
                    x.Key.LifeId == x.Value.Life).Select(x => x.Key).ToArray();
                wave.Clear();
                if (Config.AutoPlay) StartReinforcements(roster, now);
            }
            int fps = Math.Max(8, Math.Min(15, Config.FramesPerSecond));
            for (int i = groups.Count - 1; i >= 0; i--)
            {
                Group crew = groups[i];
                double t = now - crew.Start;
                int frame = (int)(t * fps);
                if (t < 0 || (t < Sequence.Duration && crew.Last == frame)) continue;
                bool first = crew.Last < 0;
                crew.Last = frame;
                bool done = t >= Sequence.Duration;
                bool haveFull = false, haveMinimal = false;
                for (int j = crew.Members.Count - 1; j >= 0; j--)
                {
                    var a = crew.Members[j];
                    try
                    {
                        if (done || !a.Valid) { Remove(crew, j); continue; }
                        bool light = minimal.Contains(a.Player);
                        Canvas frameCanvas = light ? reduced : surface;
                        if (light ? !haveMinimal : !haveFull)
                        {
                            Sequence.Draw(frameCanvas, t, crew.Tags, Config.LightPulse, light);
                            if (light) haveMinimal = true; else haveFull = true;
                        }
                        a.Screen.Present(frameCanvas);
                        if (first && Config.VolumePercent > 0)
                            audio.Join(a.Player, crew.Start, Math.Min(100, Config.VolumePercent) / 100f);
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("[TandemEntry] 这名玩家的画面异常，停止其播放。" + ex.Message);
                        Remove(crew, j);
                    }
                }
                if (crew.Members.Count == 0) groups.RemoveAt(i);
            }
            if (audio.Count != 0) audio.Update(now);
        }
    }
}
