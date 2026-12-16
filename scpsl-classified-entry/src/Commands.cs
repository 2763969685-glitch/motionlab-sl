using System;
using System.Globalization;
using CommandSystem;
using LabApi.Features.Wrappers;

namespace ClassifiedEntry;

[CommandHandler(typeof(ClientCommandHandler))]
public sealed class PreviewCommand : ICommand
{
    public string Command => "classified";
    public string[] Aliases { get; } = new[] { "site02" };
    public string Description => ".classified 试映绝对保密三维入场，stop 跳过，on 开启，off 关闭。";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        var plugin = EntryPlugin.Instance;
        if (plugin == null || !Player.TryGet(sender, out var player) || player == null)
        {
            response = "请在启用了 ClassifiedEntry 的游戏内使用。";
            return false;
        }
        if (args.Count == 0)
        {
            if (!sender.CheckPermission(PlayerPermissions.PlayersManagement))
            {
                response = "手动试映需要玩家管理权限。观看期间输入 .classified stop 可跳过。";
                return false;
            }
            return plugin.Play(player, out response);
        }
        if (args.Count == 1)
        {
            switch (args.Array![args.Offset].ToLowerInvariant())
            {
                case "stop": return plugin.Skip(player, out response);
                case "on": return plugin.Preference(player, true, out response);
                case "off": return plugin.Preference(player, false, out response);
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
    public string Command => "classified";
    public string[] Aliases { get; } = new[] { "site02" };
    public string Description => "classified status | stats | lod <standard|lite|ultralite> | play <玩家ID> | stop <玩家ID|all>";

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
            response = "ClassifiedEntry 尚未启用。";
            return false;
        }
        string op = args.Count > 0 ? args.Array![args.Offset].ToLowerInvariant() : "";
        if (args.Count == 1 && op == "status") { response = plugin.Status; return true; }
        if (args.Count == 1 && op == "stats") { response = plugin.LastStats; return true; }
        if (args.Count == 2 && op == "lod") return plugin.SetLod(args.Array![args.Offset + 1], out response);
        if (args.Count == 2 && op == "stop" &&
            string.Equals(args.Array![args.Offset + 1], "all", StringComparison.OrdinalIgnoreCase))
            return plugin.StopAll(out response);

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
