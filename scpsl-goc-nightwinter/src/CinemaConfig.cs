using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommandSystem;
using LabApi.Features.Wrappers;
using PlayerRoles;
using Human = LabApi.Features.Wrappers.Player;

public enum CinemaRunMode
{
    Auto,
    Lab,
    Production
}

public sealed class CinemaConfig
{
    public CinemaRunMode Mode { get; set; } = CinemaRunMode.Auto;
    public bool ProductionEnabled { get; set; } = true;
    public bool RegisterWithGocSkills { get; set; } = true;
    public int MaxViewers { get; set; } = 40;
    public bool PrivateObjects { get; set; } = true;
    public bool StrictIsolationFailClosed { get; set; } = true;
    public bool AllowGlobalTransportPacing { get; set; } = false;
    public bool LockRoundInLabMode { get; set; } = true;
    public float WatchdogTimeoutSeconds { get; set; } = 85f;

    public void Normalize()
    {
        if (MaxViewers < 1) MaxViewers = 1;
        if (MaxViewers > 60) MaxViewers = 60;
        if (float.IsNaN(WatchdogTimeoutSeconds) || float.IsInfinity(WatchdogTimeoutSeconds) || WatchdogTimeoutSeconds < 65f)
            WatchdogTimeoutSeconds = 85f;
        if (WatchdogTimeoutSeconds > 240f) WatchdogTimeoutSeconds = 240f;
    }
}

internal interface ILabEvidenceSink
{
    bool IsLab { get; }
    bool HasPressureFlag();
    bool TryConsumeReplay(out string request);
    void AppendStatus(string line);
    void WriteText(string relativeFile, string content);
    void WriteTicks(string relativeFile);
}

internal sealed class NullEvidenceSink : ILabEvidenceSink
{
    public static readonly NullEvidenceSink Instance = new NullEvidenceSink();
    public bool IsLab => false;
    public bool HasPressureFlag() => false;
    public bool TryConsumeReplay(out string request) { request = null; return false; }
    public void AppendStatus(string line) { }
    public void WriteText(string relativeFile, string content) { }
    public void WriteTicks(string relativeFile) { }
}

internal sealed class FileEvidenceSink : ILabEvidenceSink
{
    readonly string root;
    public bool IsLab => true;
    public FileEvidenceSink(string rootDir)
    {
        root = rootDir;
        Directory.CreateDirectory(root);
    }

    public bool HasPressureFlag() => File.Exists(Path.Combine(root, "pressure-test"));

    public bool TryConsumeReplay(out string request)
    {
        string path = Path.Combine(root, "replay");
        if (!File.Exists(path)) { request = null; return false; }
        request = File.ReadAllText(path).Trim();
        File.Delete(path);
        return true;
    }

    public void AppendStatus(string line) => File.AppendAllText(Path.Combine(root, "status.txt"), line);
    public void WriteText(string relativeFile, string content) => File.WriteAllText(Path.Combine(root, relativeFile), content);
    public void WriteTicks(string relativeFile) => File.WriteAllText(Path.Combine(root, relativeFile), DateTime.UtcNow.Ticks.ToString());
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class GocEntryCommand : ICommand
{
    public string Command => "gocentry";
    public string[] Aliases => new[] { "nwentry", "nightwinter" };
    public string Description => "控制 GOC Night Winter 入场演出：gocentry status | play [all|self|id...] | stop";

    static bool HasWritePerm(ICommandSender sender) =>
        sender is CommandSender op && (op.FullPermissions || (op.Permissions & (ulong)PlayerPermissions.PlayersManagement) != 0);

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        var plugin = NightWinter.Instance;
        if (plugin == null) { response = "NightWinter 插件未启用。"; return false; }
        if (arguments.Count == 0) { response = plugin.StatusSummary(); return true; }
        string sub = arguments.At(0).ToLowerInvariant();
        if (sub == "status") { response = plugin.StatusSummary(); return true; }
        if (!HasWritePerm(sender))
        {
            response = "需要 PlayersManagement 权限才能启动或停止入场演出。";
            return false;
        }
        if (sub == "stop")
        {
            bool stopped = plugin.StopShow("ra-stop");
            response = stopped ? "已中止当前 Night Winter 演出并恢复玩家状态。" : "当前没有正在进行的演出。";
            return stopped;
        }
        if (sub == "play")
        {
            var targets = new List<Human>();
            if (arguments.Count == 1 || string.Equals(arguments.At(1), "self", StringComparison.OrdinalIgnoreCase))
            {
                var p = Human.Get(sender);
                if (p == null) { response = "请指定玩家 ID 或使用 gocentry play all。"; return false; }
                targets.Add(p);
            }
            else if (string.Equals(arguments.At(1), "all", StringComparison.OrdinalIgnoreCase))
            {
                targets.AddRange(Human.ReadyList.Where(p => p != null && !p.IsHost && !p.IsNpc && !p.IsDummy && p.IsReady));
            }
            else
            {
                for (int i = 1; i < arguments.Count; i++)
                    if (int.TryParse(arguments.At(i), out int pid))
                    {
                        var p = Human.Get(pid);
                        if (p != null && !targets.Contains(p)) targets.Add(p);
                    }
            }
            if (targets.Count == 0) { response = "未找到有效的目标玩家。"; return false; }
            bool emergency = arguments.Any(a => string.Equals(a, "emergency", StringComparison.OrdinalIgnoreCase));
            return plugin.TryStartManualShow(targets, emergency, out response);
        }
        response = "用法：gocentry status | play [self|all|id...] [emergency] | stop";
        return false;
    }
}
