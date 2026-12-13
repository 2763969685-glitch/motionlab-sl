using System.Collections.Generic;

namespace TandemEntry;

public sealed class Config
{
    public bool EnableCaptainStage { get; set; } = true;
    public bool AutoPlay { get; set; } = true;
    public List<string> AutoRoles { get; set; } = new()
    {
        "NtfCaptain", "NtfSergeant", "NtfSpecialist", "NtfPrivate"
    };
    public bool UseHintServiceMeow { get; set; } = true;
    public int FramesPerSecond { get; set; } = 12;
    public int PreviewCooldownSeconds { get; set; } = 25;
    public int VolumePercent { get; set; } = 35;
    public bool LightPulse { get; set; } = true;
    public bool ShowNicknames { get; set; } = true;
    public int MaxConcurrentStages { get; set; } = 2;
    public bool ClearNativeHintOnExit { get; set; } = false;
}
