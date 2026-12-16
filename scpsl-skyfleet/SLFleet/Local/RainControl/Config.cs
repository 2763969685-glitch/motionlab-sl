using System.ComponentModel;

namespace RainControl;

public sealed class Config
{
    [Description("每回合开始时自动下雨。关闭后仍可使用 rain 命令。")]
    public bool AutoStart { get; set; } = false;

    [Description("自动降雨和 rain on 的默认雨量，可填 light、medium 或 heavy。")]
    public string DefaultIntensity { get; set; } = "medium";

    [Description("开局自动降雨的秒数，0 表示持续到手动停止或本回合结束。")]
    public int AutoDurationSeconds { get; set; } = 0;

    [Description("全服最多同时使用的雨丝组数，范围 4 到 48。每组含 12 条雨丝和 1 个隐藏父物件。")]
    public int MaxGroups { get; set; } = 24;

    [Description("每次雨丝重新落下前向上检测常见屋顶，遮挡处隐藏雨丝。")]
    public bool CheckRoofs { get; set; } = true;

    [Description("雨声音量上限，范围 0 到 1。设为 0 完全关闭音频。")]
    public float SoundVolume { get; set; } = 0.22f;

    [Description("每场雨首次来到地表时显示一句短句。优先使用 MotionLabSL，未安装时使用原生提示。")]
    public bool ShowCaption { get; set; } = false;
}
