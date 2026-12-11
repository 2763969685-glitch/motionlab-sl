using System;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;
using MotionLabSL.Modules;

namespace MotionLabSL.Api
{
    /// <summary>
    /// MotionLabSL 对外插件服务接口，供其他 LabAPI 插件以强类型或依赖注入方式调用微动效引擎。
    /// </summary>
    public interface IMotionService
    {
        /// <summary>当前生效的 Hint 渲染后端名称（HintServiceMeow 或 NativeLabApi）。</summary>
        string ActiveBackendName { get; }

        /// <summary>玩家切换个人动效档位时触发。</summary>
        event Action<Player, MotionQuality>? PlayerQualityChanged;

        /// <summary>向单个玩家顶部灵动岛推送动态通知。</summary>
        void PushIsland(Player player, IslandState style, string title, string subtitle = "", float durationSeconds = 3.2f);

        /// <summary>向全服玩家顶部灵动岛广播动态通知。</summary>
        void BroadcastIsland(IslandState style, string title, string subtitle = "", float durationSeconds = 3.2f);

        /// <summary>向玩家准星下方触发权限/交互扫描反馈（成功为绿色进度条，失败为红框阻尼抖动）。</summary>
        void ShowScanFeedback(Player player, bool success, string label);

        /// <summary>向玩家底部触发角色乱码解码 + 错峰目标 + 打字机简报。</summary>
        void ShowRoleBriefing(Player player, string title, string accentHex, string[] objectives, string briefing = "");

        /// <summary>向玩家右侧弹出堆叠式弹性消息通知（最多堆叠 3 条，不打断顶部灵动岛）。</summary>
        void ShowToast(Player player, string message, string accentHex = "#38BDF8", float durationSeconds = 2.6f);

        /// <summary>向全服玩家弹出堆叠式弹性消息通知。</summary>
        void BroadcastToast(string message, string accentHex = "#38BDF8", float durationSeconds = 2.6f);

        /// <summary>显示或更新通用亚像素读条/技能进度条（progress01 范围 0~1）。</summary>
        void ShowProgress(Player player, string id, string label, float progress01, string fillHex = "#38BDF8", float autoHideSeconds = 1.0f);

        /// <summary>主动隐藏玩家的通用读条。</summary>
        void ClearProgress(Player player, string? id = null);

        /// <summary>手动触发玩家左下角状态条受击抖动并立即同步血量/AHP。</summary>
        void TriggerVitalsShake(Player player);

        /// <summary>获取玩家当前的个人动效档位。</summary>
        MotionQuality GetPlayerQuality(Player player);

        /// <summary>设置玩家当前的个人动效档位。</summary>
        void SetPlayerQuality(Player player, MotionQuality quality);

        /// <summary>将外部插件自定义的 IMotionWidget 挂载到该玩家的微动效调度宿主中。</summary>
        bool RegisterCustomWidget(Player player, IMotionWidget widget);

        /// <summary>按 SlotId 卸载已挂载的自定义微动效组件。</summary>
        bool UnregisterCustomWidget(Player player, string slotId);

        /// <summary>启动「MTF Tau-5 轮回」全流程剧场 UI（自动推进各阶段，期间自动隐藏日常 HUD 防重叠）。</summary>
        void StartSamsaraCinematic(Player player, SamsaraStage startStage = SamsaraStage.Assembly, string codename = "IRANTU", int iteration = 43);

        /// <summary>供 ArmorEntranceRig / LEAK-02 逐帧精准同步剧场 UI 时间轴（零漂移）。</summary>
        void SyncSamsaraFrame(Player player, SamsaraStage stage, float stageSeconds, float customMetric01 = -1f, string? codename = null, int iteration = 0);

        /// <summary>停止「轮回」剧场 UI 并恢复常规对局 HUD。</summary>
        void StopSamsaraCinematic(Player player);
    }
}
