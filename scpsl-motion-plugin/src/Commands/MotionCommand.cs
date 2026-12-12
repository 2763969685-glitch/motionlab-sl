using System;
using CommandSystem;
using LabApi.Features.Wrappers;
using MotionLabSL.Api;
using MotionLabSL.Modules;
using PlayerRoles;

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
        public string Description => "切换 MotionLabSL 动效档位或预览 HUD（.motion full|minimal|off|test|samsara|board|chaos|entry|item|scp）";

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
                response = $"当前动效档位：{MotionLabApi.GetPlayerQuality(player)} | 后端：{MotionLabApi.ActiveBackendName}\n用法：.motion full | minimal | off | test [...] | samsara [...] | board [...] | chaos [...] | entry [...] | item [...] | scp [...]";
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

                case "board":
                case "chaos":
                case "entry":
                    return RunOverlay(player, sub, arguments, out response);

                case "item":
                    return RunItemDemo(player, arguments, out response);

                case "scp":
                    return RunScpDemo(player, arguments, out response);

                default:
                    response = "未知参数。输入 .motion 查看用法。";
                    return false;
            }
        }

        private static bool RunScpDemo(Player player, ArraySegment<string> arguments, out string response)
        {
            var host = MotionLabPlugin.Instance?.EnsureHost(player);
            if (host is null || host.Quality == MotionQuality.Off || host.Samsara.IsActive)
            {
                response = "请在个人 HUD 已开启且轮回剧场结束后预览。";
                return false;
            }

            const string usage = "用法：.motion scp [all|049|049-2|079|096|106|173|939|3114|stop]";
            if (arguments.Count > 2)
            {
                response = usage;
                return false;
            }

            string option = arguments.Count == 1 ? "all" : arguments.At(1).ToLowerInvariant();
            if (option == "stop")
            {
                host.ScpAbilities.Stop();
                response = "已结束本次 SCP 能力提示。";
                return true;
            }

            if (!host.ScpAbilities.Preview(option == "0492" ? "049-2" : option))
            {
                response = usage;
                return false;
            }
            response = option == "all" ? "正在轮播八种 SCP 能力提示，输入 .motion scp stop 可结束。" : "正在预览 SCP 能力提示。";
            return true;
        }

        private static bool RunItemDemo(Player player, ArraySegment<string> arguments, out string response)
        {
            var host = MotionLabPlugin.Instance?.EnsureHost(player);
            if (host is null || host.Quality == MotionQuality.Off)
            {
                response = "HUD 尚未就绪或个人动效已关闭。";
                return false;
            }

            string option = arguments.Count > 1 ? arguments.At(1).ToLowerInvariant() : "reload";
            if (option == "stop")
            {
                host.ResetItemHud();
                response = "已关闭道具 HUD。";
                return true;
            }

            if (host.Samsara.IsActive)
            {
                response = "轮回剧场正在播放，结束后可预览道具 HUD。";
                return false;
            }

            ItemType anomaly = option switch
            {
                "500" => ItemType.SCP500,
                "207" => ItemType.SCP207,
                "anti207" => ItemType.AntiSCP207,
                "268" => ItemType.SCP268,
                "1853" => ItemType.SCP1853,
                "1344" => ItemType.SCP1344,
                "1576" => ItemType.SCP1576,
                _ => ItemType.None
            };
            ItemHudKind? kind = option switch
            {
                "reload" => ItemHudKind.Reload,
                "medkit" or "cancel" => ItemHudKind.Medkit,
                "pills" => ItemHudKind.Painkillers,
                "adrenaline" => ItemHudKind.Adrenaline,
                "candy" => ItemHudKind.Candy,
                "scp" => ItemHudKind.Anomaly,
                "throw" => ItemHudKind.Projectile,
                "light" => ItemHudKind.Flashlight,
                "radio" => ItemHudKind.Radio,
                "coin" => ItemHudKind.Coin,
                "card" => ItemHudKind.Keycard,
                _ when anomaly != ItemType.None => ItemHudKind.Anomaly,
                _ => null
            };
            if (!kind.HasValue || arguments.Count > 2)
            {
                response = "用法：.motion item [reload|medkit|pills|adrenaline|candy|scp|throw|light|radio|coin|card|cancel|stop]\n异常道具：.motion item [500|207|anti207|268|1853|1344|1576]";
                return false;
            }

            var hud = ItemActionHud.IsNotice(kind.Value) ? host.ItemNotices : host.ItemActions;
            bool started = anomaly == ItemType.None ? hud.Demo(kind.Value, option == "cancel") : hud.DemoAnomaly(anomaly);
            if (!started)
            {
                response = "当前道具正在使用，结束后可以播放演示。";
                return false;
            }
            response = "道具 HUD 演示已开始。关闭控制台查看。";
            return true;
        }

        private static bool RunOverlay(Player player, string command, ArraySegment<string> arguments, out string response)
        {
            var host = MotionLabPlugin.Instance?.EnsureHost(player);
            if (host is null)
            {
                response = "HUD 尚未就绪。";
                return false;
            }

            string option = arguments.Count > 1 ? arguments.At(1).ToLowerInvariant() : command switch
            {
                "chaos" => "rifleman",
                "entry" => "scientist",
                _ => "all"
            };
            if (option == "stop")
            {
                switch (command)
                {
                    case "chaos": host.ChaosEntry.Stop(); break;
                    case "entry": host.FactionEntry.Stop(); break;
                    default: host.Dashboard.Stop(); break;
                }
                response = "已关闭当前类型的预览。";
                return true;
            }

            if (host.Quality == MotionQuality.Off)
            {
                response = "个人动效已关闭。输入 .motion full 或 .motion minimal 后重试。";
                return false;
            }

            if (host.Samsara.IsActive)
            {
                response = "轮回剧场正在播放。等待结束，或输入 .motion samsara stop。";
                return false;
            }

            if (command == "entry")
            {
                RoleTypeId role = option switch
                {
                    "scientist" => RoleTypeId.Scientist,
                    "classd" => RoleTypeId.ClassD,
                    "guard" => RoleTypeId.FacilityGuard,
                    "ntf" => RoleTypeId.NtfCaptain,
                    "scp" => RoleTypeId.Scp173,
                    "079" => RoleTypeId.Scp079,
                    _ => RoleTypeId.None
                };
                if (role == RoleTypeId.None || arguments.Count > 2)
                {
                    response = "用法：.motion entry [scientist|classd|guard|ntf|scp|079|stop]";
                    return false;
                }

                host.Dashboard.Stop();
                host.ChaosEntry.Stop();
                host.FactionEntry.StartForRole(role);
                response = "已开始播放阵营入场。关闭控制台查看 HUD。";
                return true;
            }

            if (command == "chaos")
            {
                RoleTypeId role = option switch
                {
                    "rifleman" => RoleTypeId.ChaosRifleman,
                    "conscript" => RoleTypeId.ChaosConscript,
                    "marauder" => RoleTypeId.ChaosMarauder,
                    "repressor" => RoleTypeId.ChaosRepressor,
                    _ => RoleTypeId.None
                };
                if (role == RoleTypeId.None || arguments.Count > 2)
                {
                    response = "用法：.motion chaos [rifleman|conscript|marauder|repressor|stop]";
                    return false;
                }

                host.Dashboard.Stop();
                host.FactionEntry.Stop();
                host.ChaosEntry.Start(role, preview: true);
                response = "混沌分裂者简报已开始播放。关闭控制台查看 HUD。";
                return true;
            }

            DashboardPage? page = option switch
            {
                "all" => DashboardPage.Cycle,
                "assets" => DashboardPage.Assets,
                "tasks" => DashboardPage.Tasks,
                "flow" => DashboardPage.Flow,
                "halo" => DashboardPage.Halo,
                _ => null
            };
            string detail = arguments.Count > 2 ? arguments.At(2).ToLowerInvariant() : string.Empty;
            int selected = page switch
            {
                DashboardPage.Assets => detail switch { "1w" => 0, "" or "1m" => 1, "3m" => 2, "1y" => 3, _ => -1 },
                DashboardPage.Tasks => detail is "" or "1" ? 0 : detail switch { "2" => 1, "3" => 2, "4" => 3, _ => -1 },
                DashboardPage.Flow => detail switch { "" or "3" => 2, "1" => 0, "2" => 1, "4" => 3, "5" => 4, _ => -1 },
                DashboardPage.Halo => detail switch { "" or "teal" => 0, "ember" => 1, _ => -1 },
                DashboardPage.Cycle when detail.Length == 0 => 0,
                _ => -1
            };
            if (!page.HasValue || selected < 0 || arguments.Count > 3)
            {
                response = "用法：.motion board all | assets [1w|1m|3m|1y] | tasks [1-4] | flow [1-5] | halo [teal|ember] | stop";
                return false;
            }

            host.ChaosEntry.Stop();
            host.FactionEntry.Stop();
            host.Dashboard.Start(page.Value, selected);
            response = "动态面板已开启。关闭控制台查看 HUD。";
            return true;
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
