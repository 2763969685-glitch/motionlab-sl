using System.ComponentModel;

namespace EchoEntry;

public sealed class Config
{
    [Description("九尾狐整波和小波增援时播放第一人称 3D 入场。")]
    public bool AutoPlay { get; set; } = true;
    [Description("允许所有玩家自行重复进入摄影棚。会临时移动并保护玩家，建议只在测试服打开。")]
    public bool AllowPublicPreview { get; set; }
    [Description("启用合成配乐与拟音。")]
    public bool SoundEnabled { get; set; } = true;
    [Description("允许转场短亮闪。关闭时使用暗切。")]
    public bool LightPulse { get; set; } = true;
    [Description("三维刚体每秒采样次数，限制在 15 到 30。")]
    public int SceneFps { get; set; } = 24;
    [Description("每次服务器 Update 最多装配的物件数，范围 6 到 32。")]
    public int BuildPerFrame { get; set; } = 18;
}
