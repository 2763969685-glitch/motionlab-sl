using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ClassifiedEntry;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;

internal static class Program
{
    private static int passed;

    private static void Check(bool cond, string msg)
    {
        if (!cond) throw new Exception("ASSERT FAILED: " + msg);
        passed++;
    }

    private sealed record BenchmarkRow(
        string Name,
        string Lod,
        bool Segmented,
        bool Adaptive,
        bool Staggered,
        int MaxBytesPerTick,
        int TotalToysSpawned,
        int PrewarmToys,
        int PrewarmTicks,
        int EarlyRetiredToys,
        int RootSyncPackets,
        int RootSkippedDeadband,
        int RootSkippedRate,
        int LightSyncPackets,
        int LightSkippedQuantized,
        long SpawnBytes,
        long SyncBytes,
        long LightBytes,
        long DestroyBytes,
        long TotalBytes,
        double TotalKbPerClient,
        double AvgKBpsPerClient,
        double PeakWindowKBpsPerClient,
        int PeakTickBytes,
        double PeakServerMbps24Players,
        double AvgServerMbps24Players,
        List<double> PerSecondKBps
    );

    private static BenchmarkRow RunStageBenchmark(string name, StageOptions opts, out List<double> tickSeriesKBps)
    {
        World.Reset(mapSupports: false); // Force WaypointToy creation too for realistic worst-case count!
        var stage = new Stage(opts);
        int prewarmTicks = 0;
        float tClock = -1.0f;
        var bucketBytes = new long[12]; // -1s prewarm bucket (0), 0..9s buckets (1..10), teardown bucket (11)
        tickSeriesKBps = new List<double>();
        long prevTotal = 0;

        // 1. Prewarm phase
        while (!stage.Ready)
        {
            tClock += 1f / 30f;
            stage.Build(tClock);
            prewarmTicks++;
            long delta = stage.Telemetry.TotalBytes - prevTotal;
            prevTotal = stage.Telemetry.TotalBytes;
            bucketBytes[0] += delta;
            if (prewarmTicks > 200) throw new Exception($"Prewarm stuck for {name}");
        }
        int prewarmToys = stage.ActiveToyCount;

        // 2. 9.0-second playback at 30Hz simulation clock
        int frames = Stage.TotalFrames;
        for (int f = 0; f < frames; f++)
        {
            float t = f / 30f;
            stage.Animate(t);
            long delta = stage.Telemetry.TotalBytes - prevTotal;
            prevTotal = stage.Telemetry.TotalBytes;
            int secIdx = Math.Min(9, (int)t) + 1;
            bucketBytes[secIdx] += delta;
            tickSeriesKBps.Add(Math.Round((delta * 30.0) / 1024.0, 2));

            // Verify zero pop-in deadlines when segmented streaming is active!
            if (opts.SegmentedStreaming && t >= 4.0f)
                Check(stage.AllSegmentsComplete, $"{name}: All segments must finish streaming before Beat 3 (t={t:F2}s)");
        }
        Check(stage.AllSegmentsComplete, $"{name}: All segments complete by end of show");

        // 3. Graceful multi-frame teardown
        float tTear = 9.0f;
        int tearTicks = 0;
        while (!stage.DisposeStep(opts.TeardownPerFrame, tTear))
        {
            long delta = stage.Telemetry.TotalBytes - prevTotal;
            prevTotal = stage.Telemetry.TotalBytes;
            bucketBytes[11] += delta;
            tTear += 1f / 30f;
            if (++tearTicks > 200) throw new Exception("Teardown stuck");
        }
        bucketBytes[11] += stage.Telemetry.TotalBytes - prevTotal;

        var tel = stage.Telemetry;
        Check(World.All.All(x => x.IsDestroyed), $"{name}: Zero leaked toys after teardown");

        double totalKb = tel.TotalBytes / 1024.0;
        double avgKBps = totalKb / Stage.Duration;
        double peakKBps = tel.PeakWindowKBps;
        double peakMbps24 = (peakKBps * 24.0 * 8.0) / 1024.0;
        double avgMbps24 = (avgKBps * 24.0 * 8.0) / 1024.0;
        var perSec = bucketBytes.Select(b => Math.Round(b / 1024.0, 2)).ToList();

        return new BenchmarkRow(
            Name: name,
            Lod: opts.Lod.ToString(),
            Segmented: opts.SegmentedStreaming,
            Adaptive: opts.AdaptiveSendRate,
            Staggered: opts.StaggeredSync,
            MaxBytesPerTick: opts.MaxBytesPerTick,
            TotalToysSpawned: World.All.Count,
            PrewarmToys: prewarmToys,
            PrewarmTicks: prewarmTicks,
            EarlyRetiredToys: tel.EarlyRetiredToys,
            RootSyncPackets: tel.RootSyncPackets,
            RootSkippedDeadband: tel.RootSyncSkippedDeadband,
            RootSkippedRate: tel.RootSyncSkippedAdaptiveRate,
            LightSyncPackets: tel.LightSyncPackets,
            LightSkippedQuantized: tel.LightSyncSkippedQuantized,
            SpawnBytes: tel.TotalSpawnBytes,
            SyncBytes: tel.TotalSyncBytes,
            LightBytes: tel.TotalLightBytes,
            DestroyBytes: tel.TotalDestroyBytes,
            TotalBytes: tel.TotalBytes,
            TotalKbPerClient: Math.Round(totalKb, 2),
            AvgKBpsPerClient: Math.Round(avgKBps, 2),
            PeakWindowKBpsPerClient: Math.Round(peakKBps, 2),
            PeakTickBytes: tel.PeakTickBytes,
            PeakServerMbps24Players: Math.Round(peakMbps24, 3),
            AvgServerMbps24Players: Math.Round(avgMbps24, 3),
            PerSecondKBps: perSec
        );
    }

    private static BenchmarkRow ComputeNaive426Baseline()
    {
        // Analytical baseline for spawning all 426 raw Three.js meshes + 10 lights without parent-root batching,
        // without segmented streaming (all spawned in a 1-second startup burst), and updating all 426 meshes
        // + 10 lights at 30Hz (270 frames) as the room moves inversely around the player eye!
        const int rawMeshes = 426;
        const int rawLights = 10;
        const int totalToys = rawMeshes + rawLights + 1; // +1 waypoint
        const int frames = 270;

        long spawnBytes = rawMeshes * WireCost.SpawnPrimitiveBytes + rawLights * WireCost.SpawnLightBytes + WireCost.SpawnWaypointBytes;
        long syncBytes = (long)rawMeshes * frames * WireCost.SyncPosRotBytes;
        long lightBytes = (long)rawLights * frames * WireCost.SyncLightIntensityBytes;
        long destroyBytes = totalToys * WireCost.DestroyToyBytes;
        long totalBytes = spawnBytes + syncBytes + lightBytes + destroyBytes;

        double totalKb = totalBytes / 1024.0;
        double avgKBps = totalKb / 9.0;
        int tickSyncBytes = rawMeshes * WireCost.SyncPosRotBytes + rawLights * WireCost.SyncLightIntensityBytes;
        // Peak 1s window = startup spawn burst + first second of 30Hz updates (or sustained 30Hz tick rate)
        double sustainedKBps = (tickSyncBytes * 30.0) / 1024.0;
        double peakKBps = Math.Max(sustainedKBps, (spawnBytes + tickSyncBytes * 15L) / 1024.0);
        int peakTickBytes = (int)Math.Max(spawnBytes, tickSyncBytes);

        var perSec = new List<double> { Math.Round(spawnBytes / 1024.0, 2) };
        for (int s = 0; s < 9; s++) perSec.Add(Math.Round(sustainedKBps, 2));
        perSec.Add(Math.Round(destroyBytes / 1024.0, 2));
        perSec.Add(0);

        return new BenchmarkRow(
            Name: "Baseline_Naive426_PerMesh30Hz",
            Lod: "Raw426",
            Segmented: false,
            Adaptive: false,
            Staggered: false,
            MaxBytesPerTick: 0,
            TotalToysSpawned: totalToys,
            PrewarmToys: totalToys,
            PrewarmTicks: 1,
            EarlyRetiredToys: 0,
            RootSyncPackets: rawMeshes * frames,
            RootSkippedDeadband: 0,
            RootSkippedRate: 0,
            LightSyncPackets: rawLights * frames,
            LightSkippedQuantized: 0,
            SpawnBytes: spawnBytes,
            SyncBytes: syncBytes,
            LightBytes: lightBytes,
            DestroyBytes: destroyBytes,
            TotalBytes: totalBytes,
            TotalKbPerClient: Math.Round(totalKb, 2),
            AvgKBpsPerClient: Math.Round(avgKBps, 2),
            PeakWindowKBpsPerClient: Math.Round(peakKBps, 2),
            PeakTickBytes: peakTickBytes,
            PeakServerMbps24Players: Math.Round((peakKBps * 24.0 * 8.0) / 1024.0, 3),
            AvgServerMbps24Players: Math.Round((avgKBps * 24.0 * 8.0) / 1024.0, 3),
            PerSecondKBps: perSec
        );
    }

    private static void RunPluginIntegrationTests()
    {
        World.Reset(mapSupports: false);
        Player.ById.Clear();
        Time.realtimeSinceStartup = 100f;
        Round.IsRoundInProgress = true;
        Warhead.IsDetonated = false;

        var plugin = new EntryPlugin
        {
            Config = new Config
            {
                AutoPlay = true,
                LodPreset = "Lite",
                SegmentedStreaming = true,
                AdaptiveSendRate = true,
                StaggeredSync = true,
                SoundEnabled = true,
                HintsEnabled = true,
            }
        };
        plugin.Enable();
        Check(EntryPlugin.Instance == plugin, "Plugin enabled and singleton bound");

        // 24-player NTF wave sharing ONE stage!
        var squad = Enumerable.Range(1, 24).Select(i => new Player(i)).ToList();
        var item0 = new Item { CurrentOwner = squad[0] };
        squad[0].CurrentItem = item0;
        var origPos0 = squad[0].Position;

        ServerEvents.RaiseWave(squad);
        // Step through prewarm + show start + mid-show skip + disconnect + full finish + teardown
        bool sawPlaying = false;
        bool skippedPlayer2 = false;
        bool leftPlayer3 = false;
        for (int step = 0; step < 420; step++)
        {
            Time.realtimeSinceStartup += 1f / 30f;
            Timing.Step();

            if (!sawPlaying && squad[0].Hints.Count > 0)
            {
                sawPlaying = true;
                // Verify player 0 item stowed, invisible, frozen, godmode, moved to Stage.Eye!
                Check(squad[0].CurrentItem == null, "Active item stowed on show entry");
                Check(squad[0].IsGodModeEnabled, "GodMode protected during show");
                Check(!squad[0].IsSpectatable, "Spectator hidden during show");
                // Verify teammates mutually hidden
                var visEv = new PlayerValidatedVisibilityEventArgs(squad[0], squad[1]);
                PlayerEvents.RaiseVisibility(visEv);
                Check(!visEv.IsVisible, "Co-viewers hidden from each other");
                // Verify item switching blocked during show
                var chEv = new PlayerChangingItemEventArgs(squad[0]);
                PlayerEvents.RaiseChangingItem(chEv);
                Check(!chEv.IsAllowed, "Item switching blocked during show");
                // Verify single shared stage count <= 190 even for 24 simultaneous viewers!
                Check(World.All.Count < 200, $"24 viewers share ONE stage (actual={World.All.Count})");
            }
            if (sawPlaying && !skippedPlayer2 && step == 120)
            {
                skippedPlayer2 = true;
                Check(plugin.Skip(squad[1], out _), "Player 2 personal skip succeeds");
                Check(!squad[1].IsGodModeEnabled && squad[1].IsSpectatable, "Player 2 restored after skip");
            }
            if (sawPlaying && !leftPlayer3 && step == 150)
            {
                leftPlayer3 = true;
                PlayerEvents.RaiseLeft(squad[2]);
            }
        }

        Check(sawPlaying, "24-player wave show ran cleanly");
        Check(squad[0].Position == origPos0, "Player 0 returned to exact spawn position");
        Check(squad[0].CurrentItem == item0, "Player 0 active item restored");
        Check(!squad[0].IsGodModeEnabled && squad[0].IsSpectatable, "Player 0 flags restored");
        Check(squad[0].Hints.Count >= 4, $"Player 0 received 4-beat cues (got {squad[0].Hints.Count})");
        Check(World.All.All(x => x.IsDestroyed), "All AdminToys destroyed after 24-player show");

        // Test commands (LOD hot-switch + stats)
        var adminCmd = new EntryAdminCommand();
        Check(adminCmd.Execute(new ArraySegment<string>(new[] { "lod", "ultralite" }), squad[0], out var resp1), "Admin lod command works");
        Check(resp1.Contains("UltraLite"), "Admin lod reports UltraLite");
        Check(adminCmd.Execute(new ArraySegment<string>(new[] { "stats" }), squad[0], out var resp2), "Admin stats command works");
        Check(resp2.Contains("KB/人"), "Admin stats reports real bandwidth telemetry");

        // Test mid-spawn failure rollback leaves ZERO leaked toys!
        World.Reset(mapSupports: true);
        World.FailAt = 12;
        bool caught = false;
        var failStage = new Stage(plugin.Config.ToStageOptions(LodPreset.Lite));
        try
        {
            for (int i = 0; i < 10 && !failStage.Ready; i++) failStage.Build(i * 0.033f);
        }
        catch (InvalidOperationException)
        {
            caught = true;
            failStage.Dispose();
        }
        Check(caught, "Spawn failure throws cleanly");
        Check(World.All.All(x => x.IsDestroyed), "Zero leaked toys after mid-spawn rollback");

        plugin.Disable();
        Check(EntryPlugin.Instance == null, "Plugin disabled cleanly");
    }

    public static void Main(string[] args)
    {
        Console.WriteLine("=== ClassifiedEntry Verification & Mirror Bandwidth Benchmark ===");

        // 1. Run full plugin & seat & failure rollback integration suite
        RunPluginIntegrationTests();
        Console.WriteLine($"[PASS] Plugin integration & rollback suite ({passed} assertions)");

        // 2. Run real C# Stage bandwidth benchmarks across all configurations
        var baselineNaive = ComputeNaive426Baseline();

        var monoStdOpts = new StageOptions
        {
            Lod = LodPreset.Standard,
            SegmentedStreaming = false,
            AdaptiveSendRate = false,
            StaggeredSync = false,
            TargetFps = 30,
            MaxKBpsPerClient = 120f,
            MaxBytesPerTick = 8000,
            MaxSpawnsPerTick = 32,
            TeardownPerFrame = 64,
            LightStepThreshold = 0.001f,
        };
        var monoStd = RunStageBenchmark("Monolithic_Standard_30Hz", monoStdOpts, out _);

        var optStd = RunStageBenchmark("Optimized_Standard", new StageOptions
        {
            Lod = LodPreset.Standard,
            SegmentedStreaming = true,
            AdaptiveSendRate = true,
            StaggeredSync = true,
            TargetFps = 30,
            MaxKBpsPerClient = 9.6f,
            MaxBytesPerTick = 780,
            MaxSpawnsPerTick = 8,
            TeardownPerFrame = 12,
            LightStepThreshold = 0.06f,
        }, out var seriesStd);

        var optLite = RunStageBenchmark("Optimized_Lite_Default", new StageOptions
        {
            Lod = LodPreset.Lite,
            SegmentedStreaming = true,
            AdaptiveSendRate = true,
            StaggeredSync = true,
            TargetFps = 30,
            MaxKBpsPerClient = 7.6f,
            MaxBytesPerTick = 620,
            MaxSpawnsPerTick = 8,
            TeardownPerFrame = 12,
            LightStepThreshold = 0.06f,
        }, out var seriesLite);

        var optUltra = RunStageBenchmark("Optimized_UltraLite", new StageOptions
        {
            Lod = LodPreset.UltraLite,
            SegmentedStreaming = true,
            AdaptiveSendRate = true,
            StaggeredSync = true,
            TargetFps = 30,
            MaxKBpsPerClient = 5.2f,
            MaxBytesPerTick = 480,
            MaxSpawnsPerTick = 6,
            TeardownPerFrame = 10,
            LightStepThreshold = 0.08f,
        }, out var seriesUltra);

        var rows = new[] { baselineNaive, monoStd, optStd, optLite, optUltra };

        Console.WriteLine();
        Console.WriteLine($"{"Profile",-30} | {"Toys",4} | {"Pre",3} | {"RootPkt",7} | {"LgtPkt",6} | {"TotKB",7} | {"AvgKB/s",7} | {"PeakKB/s",8} | {"PeakTick",8} | {"24P Peak",8}");
        Console.WriteLine(new string('-', 118));
        foreach (var r in rows)
        {
            Console.WriteLine($"{r.Name,-30} | {r.TotalToysSpawned,4} | {r.PrewarmToys,3} | {r.RootSyncPackets,7} | {r.LightSyncPackets,6} | {r.TotalKbPerClient,7:F2} | {r.AvgKBpsPerClient,7:F2} | {r.PeakWindowKBpsPerClient,8:F2} | {r.PeakTickBytes,6} B | {r.PeakServerMbps24Players,5:F2}Mb");
        }

        // Verify strict monotonic optimization invariants!
        Check(optStd.PeakWindowKBpsPerClient < monoStd.PeakWindowKBpsPerClient * 0.45,
            $"Segmented+Pacer must slash peak window KB/s by >55% ({optStd.PeakWindowKBpsPerClient} vs {monoStd.PeakWindowKBpsPerClient})");
        Check(optStd.RootSyncPackets < monoStd.RootSyncPackets * 0.55,
            $"Adaptive+Stagger+Deadband must cut root packets by >45% ({optStd.RootSyncPackets} vs {monoStd.RootSyncPackets})");
        Check(optStd.LightSyncPackets < monoStd.LightSyncPackets * 0.38,
            $"Quantized lights must cut light packets by >62% ({optStd.LightSyncPackets} vs {monoStd.LightSyncPackets})");
        Check(optLite.TotalBytes < optStd.TotalBytes && optUltra.TotalBytes < optLite.TotalBytes,
            "LOD tiers strictly reduce total wire bytes");
        Check(optLite.PeakTickBytes <= 900, $"Lite peak tick bytes bounded under UDP MTU (got {optLite.PeakTickBytes})");

        // Write verified benchmark JSON to studio/bandwidth_benchmark.json
        string outPath = args.Length > 0
            ? args[0]
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "studio", "bandwidth_benchmark.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        var report = new
        {
            generatedAtUtc = DateTime.UtcNow.ToString("O"),
            durationSec = Stage.Duration,
            assertionsPassed = passed,
            profiles = rows,
            tickSeriesKBps = new
            {
                Standard = seriesStd,
                Lite = seriesLite,
                UltraLite = seriesUltra,
            }
        };
        File.WriteAllText(outPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"\n[ALL {passed} ASSERTIONS PASSED] Saved real C# benchmark to: {outPath}");
    }
}
