using System;
using CommandSystem;
using LabApi.Features.Wrappers;
using MotionLabSL.Api;
using MotionLabSL.Modules;

namespace MotionLabSL.Commands
{
    /// <summary>
    /// 玩家客户端控制台命令（按 ~ 打开控制台输入 .motion ...）：
    /// - .motion full / minimal / off  切换个人 HUD 动效档位
    /// - .motion test [island|nuke|079|ok|deny|role|dmg|toast|prog]  预览各项微动效
    /// </summary>
    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class MotionCommand : ICommand
    {
        public string Command => "motion";
        public string[] Aliases => new[] { "ml", "hud" };
        public string Description => "切换 MotionLabSL 个人微动效档位或触发演示（.motion full|minimal|off|test|samsara）";

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            if (!Player.TryGet(sender, out Player? player) || player is null)
            {
                response = "该命令仅支持游戏内玩家使用。";
                return false;
            }

            if (!MotionLabApi.IsAvailable)
            {
                response = "MotionLabSL 尚未启用。";
                return false;
            }

            if (arguments.Count == 0)
            {
                response = $"当前动效档位：{MotionLabApi.GetPlayerQuality(player)} | 后端：{MotionLabApi.ActiveBackendName}\n用法：.motion full | minimal | off | test [island|nuke|079|ok|deny|role|dmg|toast|prog]";
                return true;
            }

            string sub = arguments.At(0).ToLowerInvariant();
            switch (sub)
            {
                case "full":
                    MotionLabApi.SetPlayerQuality(player, MotionQuality.Full);
                    response = "已切换为【完整动效（最高 12Hz）】。";
                    return true;

                case "minimal":
                case "min":
                    MotionLabApi.SetPlayerQuality(player, MotionQuality.Minimal);
                    response = "已切换为【精简动效（半频省流模式）】。";
                    return true;

                case "off":
                    MotionLabApi.SetPlayerQuality(player, MotionQuality.Off);
                    response = "已关闭个人 HUD 微动效。随时可输入 .motion full 重新开启。";
                    return true;

                case "test":
                    string kind = arguments.Count > 1 ? arguments.At(1).ToLowerInvariant() : "island";
                    return RunDemo(player, kind, out response);

                case "samsara":
                case "tau5":
                    string phase = arguments.Count > 1 ? arguments.At(1).ToLowerInvariant() : "all";
                    return RunSamsaraDemo(player, phase, out response);

                default:
                    response = "未知参数。用法：.motion full | minimal | off | test [...] | samsara [all|visor|pod|orbital|drop|impact|stop]";
                    return false;
            }
        }

        private static bool RunDemo(Player player, string kind, out string response)
        {
            switch (kind)
            {
                case "nuke":
                    MotionLabApi.PushIsland(player, IslandState.WarheadAlert, "[!] ALPHA 核弹演示警报", "距离引爆还有 45 秒", 3.5f);
                    response = "已触发核弹灵动岛演示。";
                    return true;
                case "079":
                    MotionLabApi.PushIsland(player, IslandState.Scp079Breach, "079 ACCESS OVERRIDE", "重收容区电力已切断", 3.5f);
                    response = "已触发 SCP-079 乱码入侵演示。";
                    return true;
                case "ok":
                    MotionLabApi.ShowScanFeedback(player, true, "GATE-A");
                    response = "已触发刷卡通过扫描演示。";
                    return true;
                case "deny":
                    MotionLabApi.ShowScanFeedback(player, false, "O5 ARMORY · 需要最高权限");
                    response = "已触发刷卡拒绝阻尼抖动演示。";
                    return true;
                case "role":
                    MotionLabApi.ShowRoleBriefing(
                        player,
                        "九尾狐 · 指挥官 [NTF-E11]", "#38BDF8",
                        new[] { "护送所有科学家撤离地表", "收容或清除设施内异常实体" },
                        "CASSIE // 加密战术链路已建立。");
                    response = "已触发开局角色解码入场演示。";
                    return true;
                case "dmg":
                    MotionLabApi.TriggerVitalsShake(player);
                    response = "已触发左下角状态条受击抖动演示。";
                    return true;
                case "toast":
                    MotionLabApi.ShowToast(player, "[+] 外部插件调用 Toast 堆叠通知成功", "#10B981", 2.8f);
                    response = "已触发右侧堆叠消息通知演示。";
                    return true;
                case "prog":
                    MotionLabApi.ShowProgress(player, "demo_skill", "技能充能中", 0.72f, "#38BDF8", 2.5f);
                    response = "已触发亚像素通用读条演示。";
                    return true;
                default:
                    MotionLabApi.PushIsland(player, IslandState.Reinforcement, "九尾狐特遣队已抵达", "增援人数：8 名", 3.5f);
                    response = "已触发顶部灵动岛展开演示。";
                    return true;
            }
        }

        private static bool RunSamsaraDemo(Player player, string phase, out string response)
        {
            switch (phase)
            {
                case "stop":
                case "off":
                    MotionLabApi.StopSamsaraCinematic(player);
                    response = "已停止 Tau-5「轮回」剧场 UI，恢复常规 HUD。";
                    return true;
                case "visor":
                case "seal":
                    MotionLabPlugin.Instance?.GetHost(player)?.Samsara.StartAuto(SamsaraStage.Assembly, "IRANTU", 43, 21.8f);
                    response = "已从【面罩扣合与气密测试 (21.8s)】实时连播后续全流程！";
                    return true;
                case "pod":
                case "transfer":
                    MotionLabApi.StartSamsaraCinematic(player, SamsaraStage.PodTransfer);
                    response = "已从【POD-01 转运对接】起播全流程 UI。";
                    return true;
                case "orbital":
                case "sat":
                    MotionLabApi.StartSamsaraCinematic(player, SamsaraStage.OrbitalStation);
                    response = "已从【ORBITAL-07 巨型地球空间站】起播全流程 UI。";
                    return true;
                case "drop":
                case "fall":
                    MotionLabApi.StartSamsaraCinematic(player, SamsaraStage.OrbitalDrop);
                    response = "已从【10 秒高速再入 & P.E.C. 过载】起播全流程 UI。";
                    return true;
                case "impact":
                    MotionLabApi.StartSamsaraCinematic(player, SamsaraStage.ImpactWhiteout);
                    response = "已触发【触地 P.E.C. 白光部署】UI。";
                    return true;
                default:
                    MotionLabApi.StartSamsaraCinematic(player, SamsaraStage.Assembly);
                    response = "已启动【MTF Tau-5 轮回】49.3 秒完整入场 UI（穿甲→气密→转运→空间站→10s再入→着陆）。输入 .motion samsara stop 可随时结束。";
                    return true;
            }
        }
    }
}
