using System;
using System.Collections.Generic;

namespace ClassifiedEntry;

// Exact wire-size model calibrated to SCP:SL 14.2.9 Mirror + AdminToys SyncVar layouts:
// - Mirror SpawnMessage header (~52 B) + AdminToyBase SyncVars (Position 12 + Rotation 16 + Scale 12 + Smoothing 1 + Static 1 + ParentId 4 = 46 B)
// - PrimitiveObjectToy adds PrimitiveType(4) + MaterialColor(16) + Flags(1) = 21 B  -> ~120 B/spawn
// - LightSourceToy adds Intensity(4) + Range(4) + Color(16) + ShadowType(4) + ShadowStrength(4) + LightType(4) + Shape(4) + SpotAngles(8) = 48 B -> ~148 B/spawn
// - EntityStateMessage header (~12 B) + dirty mask (2-4 B) + dirty SyncVar payload
internal static class WireCost
{
    internal const int SpawnPrimitiveBytes = 120;
    internal const int SpawnLightBytes = 148;
    internal const int SpawnWaypointBytes = 96;
    internal const int SyncPosBytes = 28;
    internal const int SyncRotBytes = 32;
    internal const int SyncPosRotBytes = 44;
    internal const int SyncSmoothingDeltaBytes = 2;
    internal const int SyncSmoothingStandaloneBytes = 16;
    internal const int SyncLightIntensityBytes = 20;
    internal const int DestroyToyBytes = 16;
}

internal sealed class SyncTelemetry
{
    internal readonly int[] SpawnsBySegment = new int[3];
    internal int RootsSpawned { get; private set; }
    internal int EarlyRetiredToys { get; private set; }
    internal int FinalDestroyedToys { get; private set; }

    internal long TotalSpawnBytes { get; private set; }
    internal long TotalSyncBytes { get; private set; }
    internal long TotalLightBytes { get; private set; }
    internal long TotalDestroyBytes { get; private set; }

    internal int RootSyncPackets { get; private set; }
    internal int RootSyncSkippedDeadband { get; private set; }
    internal int RootSyncSkippedAdaptiveRate { get; private set; }
    internal int LightSyncPackets { get; private set; }
    internal int LightSyncSkippedQuantized { get; private set; }

    internal int PeakTickBytes { get; private set; }
    internal double PeakWindowKBps { get; private set; }
    internal int ActiveTicks { get; private set; }

    // 1-second sliding window of (timestampSec, tickBytes) for true peak KB/s measurement
    private readonly Queue<(float Time, int Bytes)> window = new(64);
    private long windowBytes;
    private int currentTickBytes;

    internal long TotalBytes => TotalSpawnBytes + TotalSyncBytes + TotalLightBytes + TotalDestroyBytes;

    internal void BeginTick()
    {
        currentTickBytes = 0;
    }

    internal void EndTick(float timeSec)
    {
        if (currentTickBytes <= 0) return;
        ActiveTicks++;
        if (currentTickBytes > PeakTickBytes) PeakTickBytes = currentTickBytes;
        window.Enqueue((timeSec, currentTickBytes));
        windowBytes += currentTickBytes;
        while (window.Count > 0 && timeSec - window.Peek().Time > 1.0f)
            windowBytes -= window.Dequeue().Bytes;
        double kbps = windowBytes / 1024.0;
        if (kbps > PeakWindowKBps) PeakWindowKBps = kbps;
    }

    internal void RecordSpawn(int segmentId, bool isLight, bool isRoot, bool isWaypoint)
    {
        int bytes = isWaypoint ? WireCost.SpawnWaypointBytes
            : isLight ? WireCost.SpawnLightBytes
            : WireCost.SpawnPrimitiveBytes;
        TotalSpawnBytes += bytes;
        currentTickBytes += bytes;
        if (isRoot) RootsSpawned++;
        else if (!isWaypoint && segmentId >= 0 && segmentId < SpawnsBySegment.Length)
            SpawnsBySegment[segmentId]++;
    }

    internal void RecordRootSync(bool posChanged, bool rotChanged, bool smoothChanged)
    {
        int bytes = 0;
        if (posChanged && rotChanged) bytes = WireCost.SyncPosRotBytes + (smoothChanged ? WireCost.SyncSmoothingDeltaBytes : 0);
        else if (posChanged) bytes = WireCost.SyncPosBytes + (smoothChanged ? WireCost.SyncSmoothingDeltaBytes : 0);
        else if (rotChanged) bytes = WireCost.SyncRotBytes + (smoothChanged ? WireCost.SyncSmoothingDeltaBytes : 0);
        else if (smoothChanged) bytes = WireCost.SyncSmoothingStandaloneBytes;
        if (bytes <= 0) return;
        TotalSyncBytes += bytes;
        currentTickBytes += bytes;
        RootSyncPackets++;
    }

    internal void RecordRootSkippedDeadband() => RootSyncSkippedDeadband++;
    internal void RecordRootSkippedRate() => RootSyncSkippedAdaptiveRate++;

    internal void RecordLightSync()
    {
        TotalLightBytes += WireCost.SyncLightIntensityBytes;
        currentTickBytes += WireCost.SyncLightIntensityBytes;
        LightSyncPackets++;
    }

    internal void RecordLightSkipped() => LightSyncSkippedQuantized++;

    internal void RecordDestroy(bool earlyRetire)
    {
        TotalDestroyBytes += WireCost.DestroyToyBytes;
        currentTickBytes += WireCost.DestroyToyBytes;
        if (earlyRetire) EarlyRetiredToys++;
        else FinalDestroyedToys++;
    }

    internal string FormatSummary(LodPreset lod, float durationSec = 9.0f)
    {
        double totalKb = TotalBytes / 1024.0;
        double avgKBps = durationSec > 0 ? totalKb / durationSec : 0;
        return $"LOD={lod} | 总流量={totalKb:F2} KB/人 (均速 {avgKBps:F2} KB/s, 1s峰值 {PeakWindowKBps:F2} KB/s, 单帧峰值 {PeakTickBytes} B) | " +
               $"分段生成 Seg0/1/2={SpawnsBySegment[0]}/{SpawnsBySegment[1]}/{SpawnsBySegment[2]}+Roots({RootsSpawned}) | " +
               $"提前回收={EarlyRetiredToys} | 变换发包={RootSyncPackets} (死区跳过 {RootSyncSkippedDeadband}, 降频跳过 {RootSyncSkippedAdaptiveRate}) | " +
               $"灯光发包={LightSyncPackets} (量化跳过 {LightSyncSkippedQuantized})";
    }
}

// Dual-bucket Mirror traffic shaper:
// - Sustained token bucket refills at MaxKBpsPerClient * 1024 B/s (flattens 1-second peak KB/s!).
// - Per-tick burst cap keeps every single server tick under UDP MTU (~1200 B) to prevent fragmentation.
// - Mandatory animation SyncVars always draw first; background spawns & retirements share remaining tokens.
internal sealed class BandwidthPacer
{
    private readonly double sustainedBytesPerSec;
    private readonly double bucketCapacityBytes;
    private readonly int maxTickBurstBytes;
    private readonly int maxSpawnsPerTick;
    private double sustainedTokens;
    private int tickRemainingBytes;
    private int tickRemainingSpawns;

    internal BandwidthPacer(float maxKBpsPerClient, int maxBytesPerTick, int maxSpawnsPerTick)
    {
        sustainedBytesPerSec = Math.Max(3.0, maxKBpsPerClient) * 1024.0;
        maxTickBurstBytes = Math.Max(260, maxBytesPerTick);
        bucketCapacityBytes = Math.Max(maxTickBurstBytes, sustainedBytesPerSec * 0.14);
        sustainedTokens = maxTickBurstBytes * 0.5;
        this.maxSpawnsPerTick = Math.Max(2, maxSpawnsPerTick);
    }

    internal void BeginTick(float dtSec)
    {
        float clampedDt = Math.Max(0.005f, Math.Min(0.10f, dtSec));
        sustainedTokens = Math.Min(bucketCapacityBytes, sustainedTokens + sustainedBytesPerSec * clampedDt);
        tickRemainingBytes = maxTickBurstBytes;
        tickRemainingSpawns = maxSpawnsPerTick;
    }

    internal void ConsumeMandatory(int bytes)
    {
        sustainedTokens = Math.Max(-maxTickBurstBytes * 0.25, sustainedTokens - bytes);
        tickRemainingBytes = Math.Max(0, tickRemainingBytes - bytes);
    }

    internal bool TryTakeSpawn(int bytes, bool forceDeadline)
    {
        if (tickRemainingSpawns <= 0) return false;
        if (!forceDeadline && (tickRemainingBytes < bytes || sustainedTokens < bytes)) return false;
        sustainedTokens = Math.Max(-maxTickBurstBytes * 0.25, sustainedTokens - bytes);
        tickRemainingBytes = Math.Max(0, tickRemainingBytes - bytes);
        tickRemainingSpawns--;
        return true;
    }

    internal bool TryTakeRetire(int bytes)
    {
        if (tickRemainingBytes < bytes || sustainedTokens < bytes) return false;
        sustainedTokens -= bytes;
        tickRemainingBytes -= bytes;
        return true;
    }
}
