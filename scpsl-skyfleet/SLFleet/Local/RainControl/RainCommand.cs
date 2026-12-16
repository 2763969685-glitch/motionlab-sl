using System;
using System.Globalization;
using CommandSystem;

namespace RainControl;

internal enum Intensity { Off, Light, Medium, Heavy }

[CommandHandler(typeof(RemoteAdminCommandHandler))]
[CommandHandler(typeof(GameConsoleCommandHandler))]
public sealed class RainCommand : ICommand
{
    private const string Usage = "rain on|light|medium|heavy [秒数]  ·  rain off  ·  rain status\n" +
        "rain sound <0-100>  ·  rain caption on|off\n" +
        "支持中文，如 rain 大雨 60、rain 停雨、rain 状态。";
    internal const int MaxSeconds = 86400;

    public string Command => "rain";
    public string[] Aliases { get; } = new[] { "raincontrol" };
    public string Description => "控制地表降雨。 " + Usage;

    internal static Intensity ParseIntensity(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "light" or "小雨" => Intensity.Light,
        "medium" or "中雨" => Intensity.Medium,
        "heavy" or "大雨" => Intensity.Heavy,
        _ => Intensity.Off
    };

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!sender.CheckPermission(PlayerPermissions.FacilityManagement))
        {
            response = "需要设施管理权限（FacilityManagement）。";
            return false;
        }

        RainPlugin? plugin = RainPlugin.Instance;
        if (plugin == null)
        {
            response = "RainControl 尚未启用。";
            return false;
        }

        // CommandSystem 传入的片段有时包括非零起始偏移。
        string verb = arguments.Count == 0 ? "status" : arguments.Array![arguments.Offset].ToLowerInvariant();
        if (arguments.Count == 2 && verb is "sound" or "音量")
        {
            if (!int.TryParse(arguments.Array![arguments.Offset + 1], NumberStyles.None,
                    CultureInfo.InvariantCulture, out int percent) || percent < 0 || percent > 100)
            {
                response = "请输入 0 到 100 的整数音量。rain sound 0 可静音。";
                return false;
            }
            plugin.Config.SoundVolume = percent / 100f;
            response = $"雨声音量上限已设为 {percent}%。";
            return true;
        }
        if (arguments.Count == 2 && verb is "caption" or "短句")
        {
            switch (arguments.Array![arguments.Offset + 1].ToLowerInvariant())
            {
                case "on": case "开":
                    plugin.Config.ShowCaption = true;
                    response = "已开启雨天短句，每场雨每人最多显示一次。";
                    return true;
                case "off": case "关":
                    plugin.Config.ShowCaption = false;
                    response = "已关闭雨天短句。";
                    return true;
            }
        }
        if (arguments.Count <= 1)
        {
            switch (verb)
            {
                case "help": case "帮助": case "?":
                    response = Usage;
                    return true;
                case "status": case "状态":
                    response = plugin.Status() + (arguments.Count == 0 ? "\n" + Usage : "");
                    return true;
                case "off": case "stop": case "停雨": case "关闭":
                    plugin.Stop();
                    response = "已停止降雨并收回雨丝。";
                    return true;
            }
        }

        Intensity intensity = verb is "on" or "开始" or "开启"
            ? plugin.DefaultIntensity : ParseIntensity(verb);
        if (intensity == Intensity.Off || arguments.Count > 2)
        {
            response = Usage;
            return false;
        }

        int seconds = 0;
        if (arguments.Count == 2 &&
            (!int.TryParse(arguments.Array![arguments.Offset + 1], NumberStyles.None,
                CultureInfo.InvariantCulture, out seconds) || seconds < 1 || seconds > MaxSeconds))
        {
            response = $"时长需为 1 到 {MaxSeconds} 的整数秒。省略时长可持续到本回合结束。";
            return false;
        }

        plugin.StartRain(intensity, seconds);
        response = plugin.Status();
        return true;
    }
}
