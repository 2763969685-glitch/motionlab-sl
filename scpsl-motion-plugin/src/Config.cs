using System.ComponentModel;

namespace MotionLabSL
{
    public sealed class Config
    {
        [Description("是否启用 MotionLabSL 物理微动效插件")]
        public bool IsEnabled { get; set; } = true;

        [Description("是否输出调试日志")]
        public bool Debug { get; set; } = false;

        [Description("动画最高刷新帧率（推荐 10~12 Hz；过高易触发客户端 Hint 节流）")]
        public int MaxFps { get; set; } = 12;

        [Description("在线人数超过该阈值时自动降频至 8 Hz")]
        public int MediumLoadPlayers { get; set; } = 25;

        [Description("在线人数超过该阈值时自动降频至 6 Hz")]
        public int HighLoadPlayers { get; set; } = 45;

        [Description("启用顶部灵动岛战术栏（增援/核弹/079/击杀/存活计时）")]
        public bool EnableDynamicIsland { get; set; } = true;

        [Description("启用刷门禁卡权限扫描与拒绝阻尼抖动反馈")]
        public bool EnableKeycardScan { get; set; } = true;

        [Description("启用开局/重生角色乱码解码 + 错峰任务入场")]
        public bool EnableRoleReveal { get; set; } = true;

        [Description("启用左下角延迟残影血条与受击抖动 HUD")]
        public bool EnableTacticalVitals { get; set; } = true;

        [Description("新玩家默认动效档位（Full / Minimal / Off）")]
        public MotionQuality DefaultQuality { get; set; } = MotionQuality.Full;

        [Description("切换为混沌分裂者时自动播放专属入场 HUD")]
        public bool EnableChaosEntry { get; set; } = true;

        [Description("使用各角色的专属入场样式，需要开启 EnableRoleReveal")]
        public bool EnableFactionEntrances { get; set; } = true;

        [Description("使用道具、换弹和操作手持设备时显示 HUD")]
        public bool EnableItemActionHud { get; set; } = true;

        [Description("在 SCP 玩家使用能力或切换状态时显示个人反馈")]
        public bool EnableScpAbilityHud { get; set; } = true;
    }

    public enum MotionQuality
    {
        Off = 0,
        Minimal = 1,
        Full = 2
    }
}
