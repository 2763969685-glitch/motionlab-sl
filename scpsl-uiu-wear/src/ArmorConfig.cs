using System;
using UnityEngine;

public sealed class ArmorStreamSettings
{
    public bool EnableLod { get; set; } = true;
    public bool EnableRoomGraph { get; set; } = true;
    public float FullEnterMetres { get; set; } = 18f;
    public float FullExitMetres { get; set; } = 22f;
    public float DowngradeSeconds { get; set; } = 1.25f;
    public float HideSeconds { get; set; } = 2.0f;
    public float IndoorShowMetres { get; set; } = 72f;
    public float IndoorHideMetres { get; set; } = 90f;
    public float SurfaceShowMetres { get; set; } = 125f;
    public float SurfaceHideMetres { get; set; } = 145f;
    public float IndoorShowDy { get; set; } = 50f;
    public float IndoorHideDy { get; set; } = 65f;
    public float SurfaceShowDy { get; set; } = 65f;
    public float SurfaceHideDy { get; set; } = 80f;
    public int OrdinaryRoomHops { get; set; } = 3;
    public float OrdinaryRoomShowMetres { get; set; } = 40f;
    public float OrdinaryRoomHideMetres { get; set; } = 48f;
    public int MaxOperationsPerFrame { get; set; } = 256;
    public int MaxShowPerConnection { get; set; } = 64;
    public int MaxPriorityShowPerConnection { get; set; } = 128;
    public int MaxHidePerConnection { get; set; } = 136;
    public bool Scp079CoreOnly { get; set; } = true;
    public bool OverwatchFull { get; set; } = true;
    public bool ProtectCloseMotion { get; set; } = true;
    public bool SleepWithoutRecipients { get; set; } = true;

    internal void Normalize()
    {
        IndoorShowMetres = Bound(IndoorShowMetres, 24f, 140f, 72f);
        IndoorHideMetres = Bound(IndoorHideMetres, IndoorShowMetres + 6f, 180f, Math.Max(IndoorShowMetres + 18f, 90f));
        SurfaceShowMetres = Bound(SurfaceShowMetres, Math.Max(48f, IndoorShowMetres), 220f, 125f);
        SurfaceHideMetres = Bound(SurfaceHideMetres, SurfaceShowMetres + 8f, 260f, Math.Max(SurfaceShowMetres + 20f, 145f));

        // Cross-field ordering: FullEnter < FullExit <= IndoorShowMetres.
        float maxEnter = Math.Max(8f, Math.Min(45f, IndoorShowMetres - 4f));
        FullEnterMetres = Bound(FullEnterMetres, 8f, maxEnter, Math.Min(18f, maxEnter));
        float minExit = FullEnterMetres + 2f;
        float maxExit = Math.Max(minExit, Math.Min(60f, IndoorShowMetres));
        FullExitMetres = Bound(FullExitMetres, minExit, maxExit, Math.Min(Math.Max(FullEnterMetres + 4f, 22f), maxExit));

        DowngradeSeconds = Bound(DowngradeSeconds, 0.25f, 10f, 1.25f);
        HideSeconds = Bound(HideSeconds, 0.5f, 10f, 2.0f);
        IndoorShowDy = Bound(IndoorShowDy, 16f, 120f, 50f);
        IndoorHideDy = Bound(IndoorHideDy, IndoorShowDy + 5f, 140f, Math.Max(IndoorShowDy + 15f, 65f));
        SurfaceShowDy = Bound(SurfaceShowDy, 20f, 140f, 65f);
        SurfaceHideDy = Bound(SurfaceHideDy, SurfaceShowDy + 5f, 160f, Math.Max(SurfaceShowDy + 15f, 80f));

        OrdinaryRoomHops = Mathf.Clamp(OrdinaryRoomHops, 1, 8);
        OrdinaryRoomShowMetres = Bound(OrdinaryRoomShowMetres, 20f, IndoorShowMetres, Math.Min(40f, IndoorShowMetres));
        OrdinaryRoomHideMetres = Bound(OrdinaryRoomHideMetres, OrdinaryRoomShowMetres + 4f, IndoorHideMetres, Math.Min(Math.Max(OrdinaryRoomShowMetres + 8f, 48f), IndoorHideMetres));

        MaxOperationsPerFrame = Mathf.Clamp(MaxOperationsPerFrame, 64, 1024);
        MaxShowPerConnection = Mathf.Clamp(MaxShowPerConnection, 32, MaxOperationsPerFrame);
        MaxPriorityShowPerConnection = Mathf.Clamp(MaxPriorityShowPerConnection, MaxShowPerConnection, MaxOperationsPerFrame);
        MaxHidePerConnection = Mathf.Clamp(MaxHidePerConnection, 32, MaxOperationsPerFrame);
    }

    static float Bound(float value, float min, float max, float fallback)
    {
        float v = float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        return Mathf.Clamp(v, min, max);
    }
}
