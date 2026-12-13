using System.ComponentModel;

namespace Daybreak;

public sealed class Config
{
    [Description("九尾狐整波和小波增援自动入场。开启前请停用其他入场插件的自动触发。")]
    public bool AutoPlay { get; set; } = false;

    [Description("对观众播放配乐和拟音。")]
    public bool SoundEnabled { get; set; } = true;

    [Description("配乐和拟音音量，范围 0.05 到 1.0。")]
    public float Volume { get; set; } = 0.45f;

    [Description("显示个人跳过命令及三条短提示。若使用其他原生 Hint，可关闭。")]
    public bool HintsEnabled { get; set; } = true;

    [Description("轻量舞台模式。保留主结构、数字门、轨道站主轮廓与灯光，精简约三成装饰与雨丝以降低带宽。")]
    public bool LiteMode { get; set; } = false;

    [Description("镜头每秒更新次数，范围 15 到 30。")]
    public int SceneFps { get; set; } = 30;

    [Description("每次服务器 Update 最多装配的物件数，范围 6 到 32。")]
    public int BuildPerFrame { get; set; } = 18;

    [Description("正常结束时每次 Update 分帧销毁的物件上限，范围 8 到 64。降低退场单帧卡顿尖峰。")]
    public int TeardownPerFrame { get; set; } = 28;
}
