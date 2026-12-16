using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using Logger = LabApi.Features.Console.Logger;
using LabApi.Loader.Features.Plugins;
using MEC;
using UnityEngine;

namespace RainControl;

public sealed class RainPlugin : Plugin<Config>
{
    public override string Name => "RainControl";
    public override string Description => "迟雨 · 地表风雨、分层雨声与定时控制。";
    public override string Author => "RainControl";
    public override Version Version => new(1, 0, 1, 2);
#if SL15
    public override Version RequiredApiVersion => new(2, 0, 0);
#else
    public override Version RequiredApiVersion => new(1, 1, 7);
#endif

    internal static RainPlugin? Instance { get; private set; }
    private readonly RainField field = new();
    private CoroutineHandle loop;
    private bool enabled;
    private Intensity intensity;
    private float? deadline;
    // This build belongs to the local sky arena. The original surface mode still
    // works on its own. Never use a whole map zone to identify a floating arena.
    public static bool IsArena =>
#if SL15
        LabApi.Features.Wrappers.Server.Port==29851 ||
#else
        LabApi.Features.Wrappers.Server.Port==28784 ||
#endif
        Array.IndexOf(Environment.GetCommandLineArgs(),"-skyfleet")>=0;
    public static int SkyGroups => Instance?.field.Count ?? 0;
    public static void MoveSeatRain(Mirror.NetworkConnectionToClient peer,float now)
        => Instance?.field.MoveFor(peer,now);
    public static bool SkyActive => Instance is RainPlugin plugin && plugin.intensity!=Intensity.Off;
    public static void Sky(bool wet, Func<LabApi.Features.Wrappers.Player,bool>? participant, Vector3? testArea=null,bool privateSeats=false)
    {
        if (!IsArena)
            throw new InvalidOperationException("Sky weather is scoped to the local arena.");
        var plugin=Instance ?? throw new InvalidOperationException("RainControl has not started.");
        plugin.Stop();
        if (!wet) return;
        plugin.field.Participant=participant ?? throw new ArgumentNullException(nameof(participant));
        plugin.field.TestArea=testArea;
        plugin.field.PrivateSeats=privateSeats && testArea==null;
        plugin.StartRain(Intensity.Medium,0);
    }

    internal Intensity DefaultIntensity => RainCommand.ParseIntensity(Config.DefaultIntensity) switch
    {
        Intensity.Off => Intensity.Medium,
        var level => level
    };

    public override void Enable()
    {
        if (enabled) return;
        if (Instance != null)
        {
            Logger.Warn("[RainControl] 已有运行中的实例，跳过重复加载。");
            return;
        }
        enabled = true;
        Instance = this;
        try
        {
            if (RainCommand.ParseIntensity(Config.DefaultIntensity) == Intensity.Off)
                Logger.Warn("[RainControl] default_intensity 无效，将使用中雨。");
            ServerEvents.RoundStarted += OnRoundStarted;
            ServerEvents.RoundEnded += OnRoundEnded;
            ServerEvents.RoundRestarted += Stop;
            ServerEvents.WaitingForPlayers += Stop;
            ServerEvents.Shutdown += Stop;
            loop = Timing.RunCoroutine(Tick(), Segment.Update);
            Logger.Info($"[RainControl] 已启用 v{Version}，输入 rain help 查看命令。");
        }
        catch { Disable(); throw; }
    }

    public override void Disable()
    {
        if (!enabled) return;
        enabled = false;
        Instance = null;
        ServerEvents.RoundStarted -= OnRoundStarted;
        ServerEvents.RoundEnded -= OnRoundEnded;
        ServerEvents.RoundRestarted -= Stop;
        ServerEvents.WaitingForPlayers -= Stop;
        ServerEvents.Shutdown -= Stop;
        try { Timing.KillCoroutines(loop); } catch { }
        Stop();
    }

    private void OnRoundStarted()
    {
        // 等待阶段手动发出的命令优先于自动开局配置。
        if (Config.AutoStart && intensity == Intensity.Off)
            StartRain(DefaultIntensity, Math.Max(0, Math.Min(Config.AutoDurationSeconds, RainCommand.MaxSeconds)));
    }

    private void OnRoundEnded(RoundEndedEventArgs _) => Stop();

    internal void StartRain(Intensity level, int seconds)
    {
        intensity = level;
        deadline = seconds > 0 ? Time.realtimeSinceStartup + seconds : null;
    }

    internal void Stop()
    {
        intensity = Intensity.Off;
        deadline = null;
        field.Clear();
        field.Participant=null;
        field.TestArea=null;
        field.PrivateSeats=false;
    }

    internal string Status()
    {
        string options = $"音量上限 {Config.SoundVolume:P0} · 短句{(Config.ShowCaption ? "开" : "关")}";
        if (intensity == Intensity.Off) return $"地表降雨已关闭。{options}";
        string name = intensity switch
        {
            Intensity.Light => "小雨",
            Intensity.Medium => "中雨",
            _ => "大雨"
        };
        string duration = deadline.HasValue
            ? $"剩余 {Math.Max(0, (int)Math.Ceiling(deadline.Value - Time.realtimeSinceStartup))} 秒"
            : "持续到手动停雨或本回合结束";
        string activity = field.Count == 0 ? "有存活玩家在地表时显示" : $"已生成 {field.Count} 组雨丝";
        return $"地表降雨已开启 · {name} · {duration} · {activity}\n{options}";
    }

    private IEnumerator<float> Tick()
    {
        while (true)
        {
            yield return Timing.WaitForOneFrame;
            if (intensity == Intensity.Off) continue;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (deadline.HasValue && now >= deadline.Value)
                    Stop();
                else
                    field.Update(now, intensity, Config, deadline.GetValueOrDefault(float.PositiveInfinity) - now);
            }
            catch (Exception error)
            {
                Stop();
                Logger.Error("[RainControl] 雨效更新失败，已停雨。\n" + error);
            }
        }
    }
}
