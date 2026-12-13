using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AdminToys;
using CommandSystem;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using MapGeneration;
using MEC;
using RainControl;
using UnityEngine;
using Toy = LabApi.Features.Wrappers.PrimitiveObjectToy;

internal sealed class Sender(bool allowed) : ICommandSender
{
    public bool CheckPermission(PlayerPermissions permission) =>
        allowed && permission == PlayerPermissions.FacilityManagement;
}

internal static class Checks
{
    private static readonly RainCommand Command = new();
    private static int checks;

    private static void Check(bool ok, string test)
    {
        if (!ok) throw new InvalidOperationException($"未通过：{test}");
        checks++;
    }

    private static string Run(string args, bool expected = true, bool admin = true)
    {
        // 用有前缀的数组覆盖 CommandSystem 的非零 Offset 情况。
        string[] tokens = ("rain " + args).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool ok = Command.Execute(new ArraySegment<string>(tokens, 1, tokens.Length - 1),
            new Sender(admin), out string reply);
        Check(ok == expected && !string.IsNullOrEmpty(reply), $"rain {args} → {reply}");
        return reply;
    }

    private static bool Silent => SpeakerToy.List.Count == 0 &&
        SpeakerToy.Channels.Values.All(t => !t.IsPlaying && !t.Looping && t.ValidPlayers == null);

    private static void Cleared(string action) =>
        Check(Toy.Live.Count == 0 && Toy.Allocated == 0 && Silent && Run("status").Contains("关闭"), action);

    private static SpeakerToy AwaitSound()
    {
        // 合成在线程池中执行。推进模拟帧让主线程处理结果，等待有实际时间上限。
        Check(SpinWait.SpinUntil(() =>
        {
            Timing.Advance(.05f);
            return SpeakerToy.List.Any(s => s.Transmitter.IsPlaying);
        }, 5000), "异步合成完成后开始播放");
        return SpeakerToy.List.Single(s => s.Transmitter.IsPlaying);
    }

    private static void CheckSound(Player player)
    {
        var speaker = AwaitSound();
        var audio = speaker.Transmitter;
        Check(!speaker.IsSpatial && speaker.IsStatic && audio.Looping, "非空间化背景雨声循环");
        Check(audio.Samples.All(x => x is >= -1 and <= 1) && audio.Samples.Any(x => Math.Abs(x) > .001f),
            "合成音频有声，数值有限且在 PCM 范围内");
        Check(audio.ValidPlayers != null && Player.List.Where(audio.ValidPlayers).SequenceEqual([player]),
            "仅存活的认证地表玩家可听到雨声");
        Check(Player.List.All(p => p.Hints.Count == 0), "默认不占用玩家提示栏");
    }

    private static void CheckAreaBoundary(Player neighbor)
    {
        int shared = Toy.Live.Count;
        neighbor.Position = new(6.1f, 1000, 0);
        Timing.Advance(1);
        int split = Toy.Live.Count, spawns = Toy.Spawns;
        Check(split > shared, "距离超过六米后各自覆盖");
        neighbor.Position = new(5.9f, 1000, 0);
        Timing.Advance(.45f);
        Check(Toy.Live.Count == split, "短暂靠近时保留已有雨丝");
        neighbor.Position = new(6.1f, 1000, 0);
        Timing.Advance(.45f);
        Check(Toy.Spawns == spawns && Toy.Live.Count == split, "短时往返不重复生成");
        neighbor.Position = new(5.9f, 1000, 0);
        Timing.Advance(1.5f);
        Check(Toy.Live.Count == shared, "持续靠近后回收重复雨区");
    }

    private static void CheckCaptionAndFade(RainPlugin plugin, Player player)
    {
        Run("off");
        player.Zone = FacilityZone.Surface;
        Run("caption on");
        Check(plugin.Config.ShowCaption, "管理员可启用短句");
        var other = SpeakerToy.Create(Vector3.zero);
        other.ControllerId = 254;
        var paused = SpeakerToy.GetTransmitter(253);
        paused.IsPaused = true;
        Run("heavy 5");
        Timing.Advance(.35f);
        var speaker = SpeakerToy.List.Single(s => s != other);
        Check(speaker.ControllerId is not (253 or 254), "避开其他插件占用和暂停的音频频道");
        float intro = speaker.Volume;
        var neighbor = new Player();
        Player.List.Add(neighbor);
        player.Zone = FacilityZone.Entrance;
        Timing.Advance(.6f);
        Check(speaker.Transmitter.ValidPlayers is { } hears && hears(neighbor) && !hears(player),
            "收听条件随地表人员变化");
        player.Zone = FacilityZone.Surface;
        Timing.Advance(1.8f);
        Check(neighbor.Hints.Count == 1, "后抵达地表的玩家也收到一次短句");
        Player.List.Remove(neighbor);
        float full = speaker.Volume;
        int fullRain = Toy.Live.Count;
        Check(intro > 0f && intro < full && full <= plugin.Config.SoundVolume, "开场雨声渐强且不超过设定音量");
        Timing.Advance(1.8f);
        Check(speaker.Volume > 0f && speaker.Volume < full * .5f, "定时停雨前雨声渐弱");
        Check(Toy.Live.Count > 0 && Toy.Live.Count < fullRain, "定时停雨前雨丝渐疏");
        Check(player.Hints.Count == 1 && player.Hints[0].Seconds > 0 && player.Hints[0].Text.Length > 0 &&
            Player.List.Where(p => p != player).All(p => p.Hints.Count == 0), "一场雨只向地表玩家显示一次短句");
        Timing.Advance(.5f);
        Check(speaker.IsDestroyed && !other.IsDestroyed && paused.IsPaused, "定时结束不清理其他插件的播放器");
        other.Destroy();
        paused.IsPaused = false;
        Cleared("定时回收雨声及收听条件");
        Run("短句 关");
        Check(!plugin.Config.ShowCaption, "管理员可关闭短句");
        Run("sound 0");
        Run("音量 25", false, admin: false);
        Run("sound 101", false);
        Run("sound -1", false);
        Run("sound 12.5", false);
        Run("caption yes", false);
        Run("heavy");
        Timing.Advance(2);
        Check(Silent && Toy.Live.Count > 0, "静音配置保留雨丝");
        Run("音量 22");
        Timing.Advance(1);
        Check(plugin.Config.SoundVolume == .22f && !Silent && Toy.Live.Count > 0, "雨中重新打开雨声");
        player.Zone = FacilityZone.Entrance;
    }

    public static void Main()
    {
        var plugin = new RainPlugin();
        var handlers = typeof(RainCommand).GetCustomAttributes(typeof(CommandHandlerAttribute), false)
            .Cast<CommandHandlerAttribute>().Select(a => a.Handler).ToHashSet();
        Check(handlers.SetEquals([typeof(RemoteAdminCommandHandler), typeof(GameConsoleCommandHandler)]),
            "仅注册管理台与服务端命令");
        Run("on", false);
        plugin.Enable();
        ServerEvents.Start();
        Cleared("默认不开启");
        Run("heavy", false, admin: false);
        Cleared("拒绝无权限修改");
        Check(Run("on").Contains("中雨") && Run("").Contains("中雨"), "默认强度与空命令");
        foreach (string invalid in new[] { "未知", "off 2", "light 0", "light -2", "light 1.5",
                     "heavy 2 3", "大雨 86401", "heavy 999999999999" })
            Run(invalid, false);
        Check(Run("状态").Contains("中雨"), "无效命令保留原状态");
        Check(Run("HEAVY 86400").Contains("大雨"), "时长上界与大小写");
        Run("小雨 1");
        Timing.Advance(.6f);
        Run("medium 2");
        Timing.Advance(1);
        Check(Run("状态").Contains("中雨"), "新命令覆盖旧定时");
        Timing.Advance(1.1f);
        Cleared("无人在场仍按时停雨");

        var player = new Player { Zone = FacilityZone.Entrance };
        Player.List.AddRange([player, new() { Zone = FacilityZone.Entrance }, new() { Connection = new object() }, new() { IsAlive = false },
            new() { IsHost = true }, new() { IsDestroyed = true }, new() { IsReady = false },
            new() { Connection = null }]);
        Run("light");
        Timing.Advance(1);
        Check(Toy.Live.Count == 0 && Silent && Logger.Errors.Count == 0,
            "忽略地下、假人、死亡、主机、未认证及断线玩家");
        player.Zone = FacilityZone.Surface;
        Timing.Advance(1);
        CheckSound(player);
        int lightCount = Toy.Live.Count;
        Check(lightCount > 0 && Toy.Live.Any(t => t.Flags == PrimitiveFlags.Visible), "进入地表显示降雨");
        Check(Toy.Live.All(t => !t.Flags.HasFlag(PrimitiveFlags.Collidable)), "雨丝与父物件均无碰撞");
        Check(Toy.Live.All(t => t.Parent == null ? !t.IsStatic && t.Flags == PrimitiveFlags.None : t.IsStatic),
            "仅隐藏的父物件移动");
        var root = Toy.Live.First(t => t.Parent == null);
        float y = root.Position.y;
        Timing.Advance(.15f);
        Check(root.Position.y != y, "雨丝移动");
        Run("中雨");
        Timing.Advance(1);
        int mediumCount = Toy.Live.Count;
        Run("大雨");
        Timing.Advance(1);
        Check(lightCount < mediumCount && mediumCount < Toy.Live.Count, "三档雨量逐级增加");
        int spawns = Toy.Spawns;
        Timing.Advance(3);
        Check(Toy.Spawns == spawns, "连续落雨复用物件");
        Physics.Roof = true;
        Timing.Advance(1.5f);
        Check(Toy.Live.Count > 0 && Toy.Live.All(t => t.Flags == PrimitiveFlags.None), "屋顶遮挡雨丝");
        plugin.Config.CheckRoofs = false;
        Timing.Advance(1.5f);
        Check(Toy.Live.Any(t => t.Flags == PrimitiveFlags.Visible), "可关闭屋顶检测");
        Physics.Roof = false;
        plugin.Config.CheckRoofs = true;
        var neighbor = new Player { Position = new(3, 1000, 0) };
        Player.List.Add(neighbor);
        Timing.Advance(1);
        Check(Toy.Spawns == spawns, "相邻玩家共用雨区");
        CheckAreaBoundary(neighbor);
        Player.List.Remove(neighbor);
        player.Zone = FacilityZone.Entrance;
        Timing.Advance(2);
        Check(Toy.Live.Count == 0 && Silent, "离开地表释放物件及雨声");
        CheckCaptionAndFade(plugin, player);

        plugin.Config.MaxGroups = 5;
        for (int i = 0; i < 10; i++)
            Player.List.Add(new() { Position = new(i * 20, 1000, 0) });
        var served = new HashSet<int>();
        for (int i = 0; i < 30; i++)
        {
            Timing.Advance(.1f);
            foreach (var group in Toy.Live.Where(t => t.Parent == null))
                served.Add((int)Math.Round(group.Position.x / 20));
        }
        Check(Toy.Live.Count == 5 * 13, "多人分散时遵守全服预算");
        Check(served.SetEquals(Enumerable.Range(0, 10)), "超出预算时轮流覆盖所有远处分区");
        plugin.Config.MaxGroups = int.MaxValue;
        Timing.Advance(2);
        Check(Toy.Live.Count == 48 * 13, "异常配置仍有全服上限");
        plugin.Config.MaxGroups = 5;
        Run("停雨");
        Cleared("手动停雨立即清空");
        plugin.Config.AutoStart = true;
        plugin.Config.AutoDurationSeconds = 2;
        plugin.Config.DefaultIntensity = "heavy";
        ServerEvents.Start();
        Timing.Advance(1);
        Check(Run("status").Contains("大雨") && Toy.Live.Count > 0, "自动开局");
        Timing.Advance(1.1f);
        Cleared("自动定时结束");
        Run("小雨");
        ServerEvents.Start();
        Check(Run("status").Contains("小雨"), "保留开局前的手动强度");

        foreach (Action reset in new Action[] { ServerEvents.End, ServerEvents.Restart, ServerEvents.Wait, ServerEvents.Stop })
        {
            Run("on");
            Timing.Advance(1);
            Check(Toy.Live.Count > 0, "重置前有雨丝");
            reset();
            Cleared(reset.Method.Name);
        }
        Check(Logger.Errors.Count == 0, "正常流程无报错");
        Toy.FailOnSpawn = Toy.Spawns + 17;
        Run("on");
        Timing.Advance(1);
        Check(Logger.Errors.Count == 1, "模拟部分创建后异常");
        Cleared("完整组和未完成组均回收");
        Run("on");
        Timing.Advance(1);
        Check(Toy.Live.Count > 0, "错误后可以重新开启");
        Run("off");
        Cleared("R3 前置清空");
        Toy.SilentFailOnSpawn = Toy.Spawns + 5;
        Run("on");
        Timing.Advance(1);
        Check(Logger.Errors.Count == 2, "R3 静默入网失败被识别");
        Cleared("R3 静默失败后全量清理");
        Toy.SilentFailOnSpawn = 0;

        // R2: 下调非零音量上限时立即限制输出，不得短时超过新上限
        Run("sound 100");
        Run("heavy");
        Timing.Advance(4);
        Run("sound 1");
        Timing.Advance(0.2f);
        Check(SpeakerToy.List.Count == 1 && SpeakerToy.List.Single().Volume <= 0.011f, "R2 下调音量后立即受新上限约束");
        Run("off");
        Cleared("R2 测试清理");

        // R1: 重复 Enable 再 Disable 不残留协程和事件
        plugin.Enable();
        plugin.Enable();
        plugin.Disable();
        Check(Toy.Live.Count == 0 && Silent && Timing.Count == 0 && ServerEvents.Detached, "R1 重复启用后卸载释放全部资源");
        Run("on", false);
        Console.WriteLine($"RainControl 模拟测试通过，共 {checks} 项检查。");
    }
}
