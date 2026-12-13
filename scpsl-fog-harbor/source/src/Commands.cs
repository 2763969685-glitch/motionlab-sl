using System;
using System.Globalization;
using CommandSystem;
using LabApi.Features.Wrappers;

namespace TandemEntry;

[CommandHandler(typeof(ClientCommandHandler))]
public sealed class PlayerCommand : ICommand
{
    public string Command => "fogin";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "九尾狐增援自动入场。用 .fogin stop 个人跳过，.fogin 预览字幕，.fogin minimal / full 切换字幕。";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        var app = FogPlugin.Active;
        if (app == null || !Player.TryGet(sender, out var player) || player == null)
        {
            response = "请在启用了 TandemEntry 的游戏中使用。";
            return false;
        }
        if (args.Count == 0) return app.Preview(player, out response);
        if (args.Count == 1 && args.Array![args.Offset].ToLowerInvariant() is "minimal" or "full")
            return app.SetQuality(player, args.Array![args.Offset].ToLowerInvariant() == "minimal", out response);
        if (args.Count == 1 && string.Equals(args.Array![args.Offset], "stop", StringComparison.OrdinalIgnoreCase))
        {
            var stopped = app.Cancel(player);
            response = stopped ? "已跳过《雾港》。" : "当前没有入场动画。";
            return stopped;
        }
        response = Description;
        return false;
    }
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
[CommandHandler(typeof(GameConsoleCommandHandler))]
public sealed class AdminCommand : ICommand
{
    public string Command => "fogin";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "fogin play|stop <数字ID|team 数字ID|all>   或   fogin stage（个人试映，临时锁局）   或   fogin stage stop（结束所有实景）   或   fogin status";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        if (!sender.CheckPermission(PlayerPermissions.PlayersManagement))
        {
            response = "需要玩家管理权限（PlayersManagement）。";
            return false;
        }
        if (FogPlugin.Active is not { } app)
        {
            response = "TandemEntry 未启用。";
            return false;
        }
        string Arg(int n) => n < args.Count ? args.Array![args.Offset + n].ToLowerInvariant() : "";
        var verb = Arg(0);
        response = Description;
        if (verb == "stage" && (args.Count == 1 || args.Count == 2))
            return app.StageCommand(sender, Arg(1), out response);
        if (args.Count == 1 && verb == "status")
        {
            response = app.Status;
            return true;
        }
        if (verb != "play" && verb != "stop") return false;

        bool team = Arg(1) == "team", all = Arg(1) == "all";
        if (args.Count != (team ? 3 : 2)) return false;
        Player? target = null;
        if (!all && (!int.TryParse(Arg(team ? 2 : 1), NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            || !Player.TryGet(id, out target) || target == null || !FogPlugin.Ready(target)))
        {
            response = "找不到此 ID 对应的在线玩家。";
            return false;
        }
        return app.Admin(verb == "play", team, target, out response);
    }
}
