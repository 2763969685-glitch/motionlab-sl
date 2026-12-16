using System;
using System.ComponentModel;

namespace ClassifiedEntry;

public enum LodPreset : byte
{
    Standard = 0,
    Lite = 1,
    UltraLite = 2,
}

public sealed class Config
{
    [Description("九尾狐整波与小波增援自动播放入场。同服部署多套入场插件时请仅开启其中一个。")]
    public bool AutoPlay { get; set; } = false;

    [Description("网格与几何体优化档位：Standard (233件) / Lite (186件，推荐) / UltraLite (120件，高人数服)。")]
    public string LodPreset { get; set; } = "Lite";

    [Description("启用三段渐进式分段同步与气密门后置提前回收，削平开场与退场发包尖峰。")]
    public bool SegmentedStreaming { get; set; } = true;

    [Description("启用自适应发包降频与客户端 MovementSmoothing 匹配，平稳段 12-15Hz，第三拍推镜 24Hz。")]
    public bool AdaptiveSendRate { get; set; } = true;

    [Description("启用错峰发包调度，避免多个动态根节点和流式生成落在同一服务器帧。")]
    public bool StaggeredSync { get; set; } = true;

    [Description("动画调度上限帧率，范围 12 到 30。")]
    public int TargetFps { get; set; } = 30;

    [Description("单客户端持续带宽整形上限（KB/s，<=0 时按 LOD 自动匹配：Std=9.6 / Lite=7.6 / Ultra=5.2）。")]
    public float MaxKBpsPerClient { get; set; } = 0f;

    [Description("单帧 Mirror 突发字节预算上限（字节，<=0 自动匹配 600-850B 以控制在单 UDP MTU 内免分片）。")]
    public int MaxBytesPerTick { get; set; } = 0;

    [Description("单帧最多生成的新 AdminToy 数量上限，范围 2 到 32。")]
    public int MaxSpawnsPerTick { get; set; } = 8;

    [Description("正常结束时每帧分批销毁的物件上限，范围 4 到 64。")]
    public int TeardownPerFrame { get; set; } = 12;

    [Description("动态灯光强度变化量化死区比例（0.02 到 0.25），低于阈值不触发 SyncVar 脏标记。")]
    public float LightStepThreshold { get; set; } = 0.06f;

    [Description("对观众播放内嵌 48 kHz 配乐与警报拟音。")]
    public bool SoundEnabled { get; set; } = true;

    [Description("配乐音量，范围 0.05 到 1.0。")]
    public float Volume { get; set; } = 0.45f;

    [Description("显示四拍章节提示与个人跳过命令。")]
    public bool HintsEnabled { get; set; } = true;

    internal ClassifiedEntry.LodPreset ParseLod()
    {
        if (string.Equals(LodPreset, "Standard", StringComparison.OrdinalIgnoreCase))
            return ClassifiedEntry.LodPreset.Standard;
        if (string.Equals(LodPreset, "UltraLite", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(LodPreset, "Ultra", StringComparison.OrdinalIgnoreCase))
            return ClassifiedEntry.LodPreset.UltraLite;
        return ClassifiedEntry.LodPreset.Lite;
    }

    internal StageOptions ToStageOptions(ClassifiedEntry.LodPreset? overrideLod = null)
    {
        var lod = overrideLod ?? ParseLod();
        float autoKbps = lod switch
        {
            ClassifiedEntry.LodPreset.Standard => 9.6f,
            ClassifiedEntry.LodPreset.UltraLite => 5.2f,
            _ => 7.6f,
        };
        int autoBurst = lod switch
        {
            ClassifiedEntry.LodPreset.Standard => 780,
            ClassifiedEntry.LodPreset.UltraLite => 480,
            _ => 620,
        };
        return new StageOptions
        {
            Lod = lod,
            SegmentedStreaming = SegmentedStreaming,
            AdaptiveSendRate = AdaptiveSendRate,
            StaggeredSync = StaggeredSync,
            TargetFps = Math.Max(12, Math.Min(30, TargetFps)),
            MaxKBpsPerClient = MaxKBpsPerClient > 0f ? Math.Max(3.0f, Math.Min(120f, MaxKBpsPerClient)) : autoKbps,
            MaxBytesPerTick = MaxBytesPerTick > 0 ? Math.Max(260, Math.Min(8000, MaxBytesPerTick)) : autoBurst,
            MaxSpawnsPerTick = Math.Max(2, Math.Min(32, MaxSpawnsPerTick)),
            TeardownPerFrame = Math.Max(4, Math.Min(64, TeardownPerFrame)),
            LightStepThreshold = Math.Max(0.02f, Math.Min(0.25f, LightStepThreshold)),
        };
    }
}

internal readonly struct StageOptions
{
    internal LodPreset Lod { get; init; }
    internal bool SegmentedStreaming { get; init; }
    internal bool AdaptiveSendRate { get; init; }
    internal bool StaggeredSync { get; init; }
    internal int TargetFps { get; init; }
    internal float MaxKBpsPerClient { get; init; }
    internal int MaxBytesPerTick { get; init; }
    internal int MaxSpawnsPerTick { get; init; }
    internal int TeardownPerFrame { get; init; }
    internal float LightStepThreshold { get; init; }

    internal byte LodBit => Lod switch
    {
        LodPreset.Standard => 1,
        LodPreset.UltraLite => 4,
        _ => 2,
    };
}
