using System;
using LabApi.Features.Wrappers;
using Logger = LabApi.Features.Console.Logger;

namespace RainControl;

internal static class RainCaption
{
    // MotionLabSL 为可选联动。只查询已加载的程序集，避免把它变成安装依赖。
    internal static bool Show(Player player, Intensity level)
    {
        string line = level switch
        {
            Intensity.Light => "路灯亮了，才看见雨。",
            Intensity.Medium => "雨落在空椅上，天一点点暗下来。",
            _ => "远处的灯，在雨里慢慢洇开。"
        };

        try
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name != "MotionLabSL") continue;
                var api = assembly.GetType("MotionLabSL.Api.MotionLabApi");
                var toast = api?.GetMethod("ShowToast", new[] { typeof(Player), typeof(string), typeof(string), typeof(float) });
                if (toast == null || api?.GetProperty("IsAvailable")?.GetValue(null) is not true) break;
                toast.Invoke(null, new object[] { player, line, "#94ABB9", 3.6f });
                return true;
            }

            player.SendHint($"<voffset=-11em><size=18><color=#B9C9D3D8>{line}</color></size></voffset>", 3.6f);
            return true;
        }
        catch (Exception e)
        {
            Logger.Warn("[RainControl] 跳过本次雨天短句。" + e.Message);
            return false;
        }
    }
}
