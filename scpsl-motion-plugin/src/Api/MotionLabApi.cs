using System;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;
using MotionLabSL.Modules;

namespace MotionLabSL.Api
{
    /// <summary>
    /// MotionLabSL 静态公开门面 API（推荐其他插件直接调用）。
    /// 所有方法内置空安全保护：即使 MotionLabSL 被禁用或卸载也不会抛出异常。
    /// </summary>
    public static class MotionLabApi
    {
        /// <summary>当前 MotionLabSL 服务实例是否已就绪。</summary>
        public static bool IsAvailable => MotionLabPlugin.Instance is not null && MotionLabPlugin.Instance.Config.IsEnabled;

        /// <summary>获取底层 IMotionService 接口实例。</summary>
        public static IMotionService? Service => MotionLabPlugin.Instance;

        /// <summary>当前生效的 Hint 渲染后端名称。</summary>
        public static string ActiveBackendName => Service?.ActiveBackendName ?? "Unavailable";

        /// <summary>向指定玩家顶部灵动岛推送动态事件。</summary>
        public static void PushIsland(Player player, IslandState style, string title, string subtitle = "", float durationSeconds = 3.2f)
            => Service?.PushIsland(player, style, title, subtitle, durationSeconds);

        /// <summary>向全服玩家顶部灵动岛广播动态事件。</summary>
        public static void BroadcastIsland(IslandState style, string title, string subtitle = "", float durationSeconds = 3.2f)
            => Service?.BroadcastIsland(style, title, subtitle, durationSeconds);

        /// <summary>触发准星下方扫描成功进度条或失败阻尼抖动。</summary>
        public static void ShowScanFeedback(Player player, bool success, string label)
            => Service?.ShowScanFeedback(player, success, label);

        /// <summary>触发角色乱码解码 + 错峰目标入场 + 打字机简报。</summary>
        public static void ShowRoleBriefing(Player player, string title, string accentHex, string[] objectives, string briefing = "")
            => Service?.ShowRoleBriefing(player, title, accentHex, objectives, briefing);

        /// <summary>向指定玩家弹出堆叠弹性消息通知。</summary>
        public static void ShowToast(Player player, string message, string accentHex = "#38BDF8", float durationSeconds = 2.6f)
            => Service?.ShowToast(player, message, accentHex, durationSeconds);

        /// <summary>向全服玩家弹出堆叠弹性消息通知。</summary>
        public static void BroadcastToast(string message, string accentHex = "#38BDF8", float durationSeconds = 2.6f)
            => Service?.BroadcastToast(message, accentHex, durationSeconds);

        /// <summary>显示或更新通用亚像素读条（例如技能吟唱、交互进度）。</summary>
        public static void ShowProgress(Player player, string id, string label, float progress01, string fillHex = "#38BDF8", float autoHideSeconds = 1.0f)
            => Service?.ShowProgress(player, id, label, progress01, fillHex, autoHideSeconds);

        /// <summary>清除玩家当前的通用读条。</summary>
        public static void ClearProgress(Player player, string? id = null)
            => Service?.ClearProgress(player, id);

        /// <summary>手动触发玩家血条受击抖动反馈。</summary>
        public static void TriggerVitalsShake(Player player)
            => Service?.TriggerVitalsShake(player);

        /// <summary>读取玩家动效档位。</summary>
        public static MotionQuality GetPlayerQuality(Player player)
            => Service?.GetPlayerQuality(player) ?? MotionQuality.Off;

        /// <summary>修改玩家动效档位。</summary>
        public static void SetPlayerQuality(Player player, MotionQuality quality)
            => Service?.SetPlayerQuality(player, quality);

        /// <summary>挂载外部插件自定义的 IMotionWidget。</summary>
        public static bool RegisterCustomWidget(Player player, IMotionWidget widget)
            => Service?.RegisterCustomWidget(player, widget) ?? false;

        /// <summary>卸载外部插件自定义的 IMotionWidget。</summary>
        public static bool UnregisterCustomWidget(Player player, string slotId)
            => Service?.UnregisterCustomWidget(player, slotId) ?? false;

        /// <summary>启动「MTF Tau-5 轮回」全流程剧场 UI（自动连播全部步骤）。</summary>
        public static void StartSamsaraCinematic(Player player, SamsaraStage startStage = SamsaraStage.Assembly, string codename = "IRANTU", int iteration = 43)
            => Service?.StartSamsaraCinematic(player, startStage, codename, iteration);

        /// <summary>供 ArmorEntranceRig / LEAK-02 逐帧精准同步剧场 UI（stageSeconds 传当前段秒数）。</summary>
        public static void SyncSamsaraFrame(Player player, SamsaraStage stage, float stageSeconds, float customMetric01 = -1f, string? codename = null, int iteration = 0)
            => Service?.SyncSamsaraFrame(player, stage, stageSeconds, customMetric01, codename, iteration);

        /// <summary>停止「轮回」剧场 UI 并恢复常规对局 HUD。</summary>
        public static void StopSamsaraCinematic(Player player)
            => Service?.StopSamsaraCinematic(player);

        // ==================== 通用 TMP 动效格式化辅助方法 ====================

        /// <summary>生成 8 阶亚像素进度条 TMP 字符串（支持残影条）。</summary>
        public static string FormatSubPixelBar(float progress01, int cells = 12, string fillHex = "#38BDF8", string trailHex = "#F8FAFC", string emptyHex = "#1E293B", float? trailProgress01 = null)
            => TmpMotionBuilder.BuildSubPixelBar(progress01, cells, fillHex, trailHex, emptyHex, trailProgress01);

        /// <summary>生成文字乱码解码重组 TMP 字符串。</summary>
        public static string FormatScramble(string target, float progress01, int seed = 0)
            => TmpMotionBuilder.ScrambleText(target, progress01, seed);

        /// <summary>生成打字机逐字输出 TMP 字符串。</summary>
        public static string FormatTypewriter(string text, float progress01, bool showCursor = true)
            => TmpMotionBuilder.Typewriter(text, progress01, showCursor);
    }
}
