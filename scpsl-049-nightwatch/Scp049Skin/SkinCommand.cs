using System;
using CommandSystem;
using LabApi.Features.Wrappers;
using PlayerRoles;

namespace Scp049Skin
{
    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class SkinCommand : ICommand
    {
        public string Command { get { return "049skin"; } }
        public string[] Aliases { get { return new[] { "scp049skin" }; } }
        public string Description { get { return "049skin preview | hat | round | hood"; } }

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            Scp049SkinPlugin plugin = Scp049SkinPlugin.Instance;
            Player player = Player.Get(sender);
            if (plugin == null || player == null)
            {
                response = "套皮还没加载。";
                return false;
            }
            string verb = arguments.Count == 0 ? "preview" : arguments.At(0).ToLowerInvariant();
            if (verb == "preview" || verb == "try")
            {
                response = plugin.TogglePreview(player);
                return true;
            }
            if (verb == "hat")
            {
                response = plugin.SetHat(player, true);
                return true;
            }
            if (verb == "hood")
            {
                response = plugin.SetHat(player, false);
                return true;
            }
            if (verb == "round" || verb == "white")
            {
                response = plugin.SetHat(player, HatStyle.Round);
                return true;
            }
            response = Description;
            return false;
        }
    }

    [CommandHandler(typeof(RemoteAdminCommandHandler))]
    public sealed class SkinAdminCommand : ICommand
    {
        public string Command { get { return "049skin"; } }
        public string[] Aliases { get { return new string[0]; } }
        public string Description { get { return "给自己试穿 049 套皮"; } }

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            if (!sender.CheckPermission(PlayerPermissions.FacilityManagement, out response)) return false;
            Scp049SkinPlugin plugin = Scp049SkinPlugin.Instance;
            Player player = Player.Get(sender);
            if (plugin == null || player == null)
            {
                response = "需要在游戏内使用。";
                return false;
            }
            string verb = arguments.Count == 0 ? "preview" : arguments.At(0).ToLowerInvariant();
            if (verb == "hat") response = plugin.SetHat(player, true);
            else if (verb == "hood") response = plugin.SetHat(player, false);
            else if (verb == "round" || verb == "white") response = plugin.SetHat(player, HatStyle.Round);
            else response = plugin.TogglePreview(player);
            return true;
        }
    }
}
