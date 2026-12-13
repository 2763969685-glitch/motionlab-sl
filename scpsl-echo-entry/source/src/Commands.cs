using System;
using System.Globalization;
using CommandSystem;
using LabApi.Features.Wrappers;

namespace EchoEntry;

// 游戏已有同名的 echo 命令，此处不覆盖或拦截它。
[CommandHandler(typeof(ClientCommandHandler))]
public sealed class PreviewCommand : ICommand
{
    public string Command => "echoentry";
    public string[] Aliases { get; } = new[] { "echo07" };
    public string Description => ".echoentry 预览三维入场，stop 跳过，on 开启，off 关闭。";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        var plugin = EntryPlugin.Instance;
        if (plugin == null || !Player.TryGet(sender, out var player) || player == null)
        {
            response = "请在启用了 EchoEntry 的游戏内使用。";
            return false;
        }
        if (args.Count == 0)
        {
            if (!plugin.Config.AllowPublicPreview && !sender.CheckPermission(PlayerPermissions.PlayersManagement))
            {
                response = "手动进棚需要玩家管理权限。增援时会自动入场，.echoentry stop 可跳过。";
                return false;
            }
            return plugin.Play(player, out response);
        }
        if (args.Count == 1)
        {
            switch (args.Array![args.Offset].ToLowerInvariant())
            {
                case "stop": return plugin.Skip(player, out response);
                case "on":
                case "full": return plugin.Preference(player,true,out response);
                case "off": return plugin.Preference(player,false,out response);
            }
        }
        response = Description;
        return false;
    }
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
[CommandHandler(typeof(GameConsoleCommandHandler))]
public sealed class EntryAdminCommand : ICommand
{
    public string Command => "echoentry";
    public string[] Aliases { get; } = new[] { "echo07" };
    public string Description => "echoentry play <玩家数字ID> 播放《回响》，echoentry stop <玩家数字ID> 停止。";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        if (!sender.CheckPermission(PlayerPermissions.PlayersManagement))
        {
            response = "需要玩家管理权限（PlayersManagement）。";
            return false;
        }
        var plugin = EntryPlugin.Instance;
        if (plugin == null)
        {
            response = "EchoEntry 尚未启用。";
            return false;
        }
        string op = args.Count > 0 ? args.Array![args.Offset].ToLowerInvariant() : "";
        if (args.Count == 1 && op == "status") { response = plugin.Status; return true; }
        if (args.Count != 2 || op is not ("play" or "stop") ||
            !int.TryParse(args.Array![args.Offset + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int id))
        {
            response = Description;
            return false;
        }
        if (!Player.TryGet(id, out var player) || player == null)
        {
            response = "找不到该玩家，请检查玩家数字 ID。";
            return false;
        }
        bool ok = op == "play" ? plugin.Play(player, out response) : plugin.Skip(player, out response);
        response = $"[{id}] {response}";
        return ok;
    }
}
