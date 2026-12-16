using System;
using System.Collections.Generic;
using System.IO;
using LabApi.Features.Wrappers;
using Mirror;
using RelativePositioning;
using UnityEngine;
using Flags = AdminToys.PrimitiveFlags;
using Log = LabApi.Features.Console.Logger;

namespace ClassifiedEntry;

// Bandwidth-optimized SCP:SL 14.2.9 / LabAPI 1.1.7 3D stage engine:
// 1) Mesh/Primitive LOD filtering (Standard / Lite / UltraLite) with zero-collider static children.
// 2) 3-Segment spatial-temporal streaming (Seg0 prewarm -> Seg1 behind doors -> Seg2 pre-Beat3) + Seg0 early retirement.
// 3) Adaptive dispatch Hz + deadband epsilon filtering + quantized light steps + staggered ticks + byte token bucket.
internal sealed class Stage : IDisposable
{
    internal static readonly Vector3 Eye = new(204, 384, -174);
    private static readonly Vector3 Park = Eye + new Vector3(0, 232, -198);

    private const uint Magic = 0x32304C43; // "CL02"
    private const ushort ExpectedVersion = 2;
    private const int ExpectedRoots = 5;
    private const int ExpectedSegments = 3;
    private const int LightChannels = 7;
    private const byte FlagRetireSeg0 = 1;

    private const float PosDeadbandSq = 2.25e-6f; // 1.5 mm
    private const float RotDotDeadband = 0.999996f; // ~0.16 deg

    private static readonly Lazy<SceneAsset> Asset = new(LoadAsset);

    internal static float Duration => Asset.Value.Duration;
    internal static int SourceFps => Asset.Value.Fps;
    internal static int TotalFrames => Asset.Value.Frames;

    internal readonly struct SegmentSpec
    {
        internal readonly float StartStreamSec;
        internal readonly float MustCompleteSec;
        internal readonly float RetireSec;
        internal readonly uint Flags;
        internal SegmentSpec(BinaryReader r)
        {
            StartStreamSec = r.ReadSingle();
            MustCompleteSec = r.ReadSingle();
            RetireSec = r.ReadSingle();
            Flags = r.ReadUInt32();
        }
    }

    internal readonly struct PartSpec
    {
        internal readonly byte RootId;
        internal readonly byte SegmentId;
        internal readonly byte Kind;
        internal readonly byte LodMask;
        internal readonly byte LightChannel;
        internal readonly byte Flags;
        internal readonly Color Color;
        internal readonly Vector3 Position;
        internal readonly Vector3 Size;
        internal readonly Quaternion Rotation;

        internal PartSpec(BinaryReader r)
        {
            RootId = r.ReadByte();
            SegmentId = r.ReadByte();
            Kind = r.ReadByte();
            LodMask = r.ReadByte();
            LightChannel = r.ReadByte();
            Flags = r.ReadByte();
            r.ReadUInt16(); // pad
            uint rgba = r.ReadUInt32();
            Color = new Color32((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)(rgba & 0xFF));
            Position = Read3(r);
            Size = Read3(r);
            Rotation = Read4(r);
            if (RootId >= ExpectedRoots || SegmentId >= ExpectedSegments || Kind > 3)
                throw new InvalidDataException("Invalid part metadata.");
            if (Kind != 3 && !(Size.x > 0 && Size.y > 0 && Size.z > 0))
                throw new InvalidDataException("Invalid primitive dimensions.");
        }
    }

    internal readonly struct Sample
    {
        internal readonly bool Visible;
        internal readonly Vector3 Location;
        internal readonly Quaternion Rotation;
        internal Sample(BinaryReader r)
        {
            Visible = r.ReadBoolean();
            Location = Read3(r);
            Rotation = Read4(r);
        }
    }

    internal sealed class RootTrack
    {
        internal readonly byte NormalHz;
        internal readonly byte RushHz;
        internal readonly byte BaseSmoothing;
        internal readonly byte StaggerSlot;
        internal readonly Sample[] Samples;

        internal RootTrack(BinaryReader r, int frames)
        {
            NormalHz = r.ReadByte();
            RushHz = r.ReadByte();
            BaseSmoothing = r.ReadByte();
            StaggerSlot = r.ReadByte();
            Samples = new Sample[frames];
            for (int i = 0; i < frames; i++) Samples[i] = new Sample(r);
        }
    }

    internal sealed class SceneAsset
    {
        internal readonly int Frames;
        internal readonly int Fps;
        internal readonly float Duration;
        internal readonly SegmentSpec[] Segments;
        internal readonly PartSpec[] Parts;
        internal readonly RootTrack[] Tracks;
        internal readonly float[][] LightCurves;

        internal SceneAsset(BinaryReader r)
        {
            uint magic = r.ReadUInt32();
            ushort ver = r.ReadUInt16();
            ushort roots = r.ReadUInt16();
            ushort partCount = r.ReadUInt16();
            ushort lightCount = r.ReadUInt16();
            ushort frames = r.ReadUInt16();
            ushort fps = r.ReadUInt16();
            ushort segs = r.ReadUInt16();
            r.ReadUInt16(); // reserved
            float duration = r.ReadSingle();

            if (magic != Magic || ver != ExpectedVersion || roots != ExpectedRoots || segs != ExpectedSegments)
                throw new InvalidDataException("Incompatible CL02 scene binary.");
            if (partCount < 10 || partCount > 600 || frames < 30 || frames > 900 || fps < 10 || fps > 60 || lightCount > 16)
                throw new InvalidDataException("Scene binary budget out of bounds.");

            Frames = frames;
            Fps = fps;
            Duration = duration;

            Segments = new SegmentSpec[segs];
            for (int s = 0; s < segs; s++) Segments[s] = new SegmentSpec(r);

            Parts = new PartSpec[partCount];
            for (int i = 0; i < partCount; i++) Parts[i] = new PartSpec(r);

            Tracks = new RootTrack[roots];
            for (int i = 0; i < roots; i++) Tracks[i] = new RootTrack(r, frames);

            LightCurves = new float[LightChannels][];
            for (int c = 0; c < LightChannels; c++)
            {
                LightCurves[c] = new float[frames];
                for (int f = 0; f < frames; f++) LightCurves[c][f] = r.ReadSingle();
            }
        }
    }

    private sealed class DynamicLight
    {
        internal readonly LightSourceToy Toy;
        internal readonly byte Channel;
        internal readonly float BaseIntensity;
        internal readonly bool RetiresWithSeg0;
        internal float LastIntensity;
        internal bool Retired;

        internal DynamicLight(LightSourceToy toy, byte channel, float baseIntensity, bool retiresWithSeg0)
        {
            Toy = toy;
            Channel = channel;
            BaseIntensity = baseIntensity;
            RetiresWithSeg0 = retiresWithSeg0;
            LastIntensity = baseIntensity;
        }
    }

    private static Vector3 Read3(BinaryReader r)
    {
        Vector3 v = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        if (!(v.sqrMagnitude < 512f * 512f)) throw new InvalidDataException("Invalid vector in scene binary.");
        return v;
    }

    private static Quaternion Read4(BinaryReader r)
    {
        float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), w = r.ReadSingle();
        if (!(Math.Abs(x * x + y * y + z * z + w * w - 1f) < 0.0004f))
            throw new InvalidDataException("Invalid quaternion in scene binary.");
        return new Quaternion(x, y, z, w);
    }

    private static SceneAsset LoadAsset()
    {
        using var stream = typeof(Stage).Assembly.GetManifestResourceStream("ClassifiedEntry.scene")
            ?? throw new InvalidDataException("Missing embedded ClassifiedEntry.scene binary.");
        using var reader = new BinaryReader(stream);
        var asset = new SceneAsset(reader);
        if (stream.Position != stream.Length)
            throw new InvalidDataException("Trailing bytes in scene binary.");
        return asset;
    }

    private readonly StageOptions options;
    private readonly BandwidthPacer pacer;
    private readonly List<PartSpec>[] segmentQueues = { new(64), new(140), new(80) };
    private readonly int[] segmentCursor = new int[ExpectedSegments];
    private readonly bool[] rootUsed = new bool[ExpectedRoots];
    private readonly PrimitiveObjectToy?[] roots = new PrimitiveObjectToy?[ExpectedRoots];
    private readonly bool[] rootSpawned = new bool[ExpectedRoots];
    private readonly bool[] rootRetired = new bool[ExpectedRoots];
    private readonly bool[] lastVisible = new bool[ExpectedRoots];
    private readonly Vector3[] lastLocation = new Vector3[ExpectedRoots];
    private readonly Quaternion[] lastRotation = new Quaternion[ExpectedRoots];
    private readonly float[] lastRootSendTime = new float[ExpectedRoots];

    private readonly List<AdminToy> owned = new(256);
    private readonly List<AdminToy> seg0RetireQueue = new(40);
    private readonly List<DynamicLight> dynamicLights = new(8);

    private WaypointToy? waypoint;
    private bool prepared, seg0Ready, seg0DoorsHidden, hidden, disposed;
    private int checkCursor, tickIndex, lastFrame = -1;
    private float lastClockSec;

    internal SyncTelemetry Telemetry { get; } = new();
    internal LodPreset Lod => options.Lod;
    internal bool Ready => !disposed && !hidden && seg0Ready && (options.SegmentedStreaming || AllSegmentsComplete);
    internal bool AllSegmentsComplete =>
        segmentCursor[0] >= segmentQueues[0].Count &&
        segmentCursor[1] >= segmentQueues[1].Count &&
        segmentCursor[2] >= segmentQueues[2].Count;
    internal int ActiveToyCount => owned.Count;
    internal int PlannedPartCount { get; }
    internal bool Disposing => hidden && !disposed;

    internal Stage(StageOptions options)
    {
        this.options = options;
        pacer = new BandwidthPacer(options.MaxKBpsPerClient, options.MaxBytesPerTick, options.MaxSpawnsPerTick);
        byte bit = options.LodBit;
        var parts = Asset.Value.Parts;
        int planned = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            if ((p.LodMask & bit) == 0) continue;
            segmentQueues[p.SegmentId].Add(p);
            rootUsed[p.RootId] = true;
            planned++;
        }
        PlannedPartCount = planned;
        for (int r = 0; r < ExpectedRoots; r++) lastRootSendTime[r] = -10f;
    }

    private static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;

    private static bool Fits(Vector3 p)
    {
        var rp = new RelativePosition(p);
        return rp.WaypointId != 0 && !rp.OutOfRange && (rp.Position - p).sqrMagnitude < 0.0001f;
    }

    private static bool CanPlace() => Fits(Eye) && Fits(Eye - Vector3.up * 1.5f);

    private T Own<T>(T? toy) where T : AdminToy
    {
        if (toy == null) throw new InvalidOperationException("无法创建放映物件。");
        owned.Add(toy);
        return toy;
    }

    internal static bool Live(AdminToy toy)
    {
        if (toy.IsDestroyed) return false;
        var obj = toy.Base;
        uint id = obj.netId;
        return id != 0 && NetworkServer.spawned.TryGetValue(id, out var identity) &&
               ReferenceEquals(identity, obj.netIdentity);
    }

    internal static void Spawn(AdminToy toy)
    {
        toy.Spawn();
        if (!Live(toy)) throw new InvalidOperationException("物件未登记到网络。");
    }

    internal static void Release(AdminToy toy)
    {
        if (toy.IsDestroyed) return;
        if (Live(toy)) toy.Destroy();
        else UnityEngine.Object.Destroy(toy.GameObject);
    }

    private bool EnsureRootSpawned(int rootId, int frame, bool forceDeadline)
    {
        if (rootSpawned[rootId]) return true;
        if (!rootUsed[rootId]) return false;
        if (!pacer.TryTakeSpawn(WireCost.SpawnPrimitiveBytes, forceDeadline)) return false;

        var track = Asset.Value.Tracks[rootId];
        var initial = track.Samples[Math.Min(Asset.Value.Frames - 1, Math.Max(0, frame))];
        var root = roots[rootId] = Own(PrimitiveObjectToy.Create(
            initial.Visible ? Eye + initial.Location : Park,
            initial.Rotation, Vector3.one, null, false));
        root.Type = PrimitiveType.Cube;
        root.Flags = Flags.None;
        root.IsStatic = false;
        root.SyncInterval = 0f;
        root.MovementSmoothing = 0;
        Spawn(root);

        rootSpawned[rootId] = true;
        lastVisible[rootId] = initial.Visible;
        lastLocation[rootId] = initial.Location;
        lastRotation[rootId] = initial.Rotation;
        lastRootSendTime[rootId] = frame / (float)Asset.Value.Fps;
        Telemetry.RecordSpawn(rootId <= 2 ? 0 : 2, isLight: false, isRoot: true, isWaypoint: false);
        return true;
    }

    private bool MountPart(PartSpec p, int frame, bool forceDeadline)
    {
        int cost = p.Kind == 3 ? WireCost.SpawnLightBytes : WireCost.SpawnPrimitiveBytes;
        if (!EnsureRootSpawned(p.RootId, frame, forceDeadline)) return false;
        if (!pacer.TryTakeSpawn(cost, forceDeadline)) return false;

        var parentRoot = roots[p.RootId]!;
        AdminToy next;
        if (p.Kind == 3)
        {
            var lamp = Own(LightSourceToy.Create(p.Position, p.Rotation, Vector3.one, parentRoot.Transform, false));
            lamp.Color = p.Color;
            lamp.Range = p.Size.x;
            float initMul = p.LightChannel < LightChannels
                ? Asset.Value.LightCurves[p.LightChannel][Math.Min(Asset.Value.Frames - 1, Math.Max(0, frame))]
                : 1f;
            float initInt = p.Size.y * initMul;
            lamp.Intensity = initInt;
            lamp.Type = LightType.Point;
            lamp.ShadowType = LightShadows.None;
            next = lamp;
            if (p.LightChannel > 0)
            {
                var dl = new DynamicLight(lamp, p.LightChannel, p.Size.y, (p.Flags & FlagRetireSeg0) != 0)
                {
                    LastIntensity = initInt
                };
                dynamicLights.Add(dl);
            }
        }
        else
        {
            var size = p.Size;
            if (p.Kind == 2) size.y *= 0.5f; // Unity Cylinder mesh height is 2.0
            var mesh = Own(PrimitiveObjectToy.Create(p.Position, p.Rotation, size, parentRoot.Transform, false));
            mesh.Type = p.Kind switch
            {
                1 => PrimitiveType.Sphere,
                2 => PrimitiveType.Cylinder,
                _ => PrimitiveType.Cube,
            };
            mesh.Flags = Flags.Visible; // Zero collider overhead!
            mesh.Color = p.Color;
            next = mesh;
        }

        // Static children inherit parent root motion on the client with ZERO per-frame Mirror traffic!
        next.IsStatic = true;
        next.MovementSmoothing = 0;
        Spawn(next);

        if ((p.Flags & FlagRetireSeg0) != 0) seg0RetireQueue.Add(next);
        Telemetry.RecordSpawn(p.SegmentId, isLight: p.Kind == 3, isRoot: false, isWaypoint: false);
        return true;
    }

    // Pre-show builder: in SegmentedStreaming mode only prewarms Seg 0 (~32-45 parts),
    // letting playback start in <0.25s without an initial packet storm.
    internal void Build(float clockSec = 0f)
    {
        if (disposed || hidden) throw new ObjectDisposedException(nameof(Stage));
        float dt = prepared ? Math.Max(0.016f, clockSec - lastClockSec) : 0.033f;
        lastClockSec = clockSec;
        Telemetry.BeginTick();
        pacer.BeginTick(dt);

        if (!prepared)
        {
            if (!CanPlace())
            {
                waypoint = Own(WaypointToy.Create(Eye, Quaternion.identity, Vector3.one, null, false));
                waypoint.BoundsSize = new Vector3(9, 9, 9);
                waypoint.PriorityBias = 2;
                waypoint.IsStatic = false;
                waypoint.VisualizeBounds = false;
                Spawn(waypoint);
                Telemetry.RecordSpawn(0, isLight: false, isRoot: false, isWaypoint: true);
            }
            prepared = true;
            Telemetry.EndTick(clockSec);
            return;
        }

        if (!CanPlace() || (waypoint != null && !Live(waypoint)))
            throw new InvalidOperationException("地图未能建立有效坐标。");

        int maxSeg = options.SegmentedStreaming ? 0 : ExpectedSegments - 1;
        for (int s = 0; s <= maxSeg; s++)
        {
            var q = segmentQueues[s];
            while (segmentCursor[s] < q.Count)
            {
                if (!MountPart(q[segmentCursor[s]], 0, forceDeadline: false))
                {
                    Telemetry.EndTick(clockSec);
                    return;
                }
                segmentCursor[s]++;
            }
        }

        if (segmentCursor[0] >= segmentQueues[0].Count)
        {
            seg0Ready = true;
            foreach (var node in owned)
                if (!Live(node)) throw new InvalidOperationException("预热装配期间丢失物件。");
        }
        Telemetry.EndTick(clockSec);
    }

    internal void Animate(float t)
    {
        if (!Ready || (waypoint != null && !Live(waypoint)))
            throw new InvalidOperationException("摄影棚已失效。");

        int frame = Math.Min(Asset.Value.Frames - 1, Math.Max(0, (int)(t * Asset.Value.Fps + 0.0001f)));
        if (lastFrame == frame) return;
        float dt = lastFrame < 0 ? 1f / Asset.Value.Fps : Math.Max(1f / Asset.Value.Fps, t - lastClockSec);
        lastFrame = frame;
        tickIndex++;
        lastClockSec = t;

        Telemetry.BeginTick();
        pacer.BeginTick(dt);

        // Incremental integrity sampling across owned toys
        if (owned.Count > 0)
        {
            int checks = Math.Min(16, owned.Count);
            for (int n = 0; n < checks; n++)
            {
                if (checkCursor >= owned.Count) checkCursor = 0;
                if (!Live(owned[checkCursor])) throw new InvalidOperationException("布景物件已被外部回收。");
                checkCursor++;
            }
        }

        // 1. Mandatory root animation updates FIRST (always prioritized in the tick byte budget!)
        bool inRush = t >= 4.45f && t <= 7.25f;
        UpdateRoots(t, frame, inRush);

        // 2. Quantized dynamic lights (0 packets when steady!)
        UpdateLights(frame, inRush);

        // 3. Background segmented streaming (Seg 1 during Beat 1, Seg 2 during Beat 1-2) using remaining headroom
        if (options.SegmentedStreaming)
        {
            TickStreaming(t, frame);
            TickEarlyRetirement(t);
        }

        Telemetry.EndTick(t);
    }

    private void UpdateRoots(float t, int frame, bool inRush)
    {
        var tracks = Asset.Value.Tracks;
        for (int i = 0; i < ExpectedRoots; i++)
        {
            if (!rootSpawned[i] || rootRetired[i]) continue;
            var root = roots[i]!;
            if (!Live(root)) throw new InvalidOperationException("场景根节点已被回收。");

            var track = tracks[i];
            var now = track.Samples[frame];
            bool wasVisible = lastVisible[i];

            // Handle visibility transition immediately (never delayed by rate/stagger)
            if (!now.Visible)
            {
                if (wasVisible)
                {
                    root.MovementSmoothing = 0;
                    root.Position = Park;
                    lastVisible[i] = false;
                    lastRootSendTime[i] = t;
                    pacer.ConsumeMandatory(WireCost.SyncPosBytes + WireCost.SyncSmoothingDeltaBytes);
                    Telemetry.RecordRootSync(posChanged: true, rotChanged: false, smoothChanged: true);
                }
                continue;
            }

            float targetHz = options.AdaptiveSendRate
                ? Math.Min(options.TargetFps, inRush ? track.RushHz : track.NormalHz)
                : options.TargetFps;
            float minInterval = 1f / Math.Max(6f, targetHz);
            float elapsedSinceSend = t - lastRootSendTime[i];

            // Adaptive frequency throttling + staggered tick slot for secondary roots
            if (wasVisible && elapsedSinceSend + 0.001f < minInterval)
            {
                Telemetry.RecordRootSkippedRate();
                continue;
            }
            if (options.StaggeredSync && wasVisible && i > 0 && !inRush && elapsedSinceSend < minInterval * 1.45f)
            {
                if ((tickIndex & 3) != (track.StaggerSlot & 3))
                {
                    Telemetry.RecordRootSkippedRate();
                    continue;
                }
            }

            float posDeltaSq = (lastLocation[i] - now.Location).sqrMagnitude;
            bool posChanged = !wasVisible || posDeltaSq > PosDeadbandSq;
            bool rotChanged = !wasVisible || Math.Abs(Dot(lastRotation[i], now.Rotation)) < RotDotDeadband;

            if (!posChanged && !rotChanged)
            {
                Telemetry.RecordRootSkippedDeadband();
                continue;
            }

            // Match client-side MovementSmoothing to active dispatch Hz (0 on teleport / appear)
            byte desiredSmooth = !wasVisible || posDeltaSq > 4f
                ? (byte)0
                : (inRush && i == 0 ? (byte)34 : (byte)Math.Max(16, Math.Min(42, (int)Math.Round(targetHz * 1.55f))));
            bool smoothChanged = root.MovementSmoothing != desiredSmooth;
            if (smoothChanged) root.MovementSmoothing = desiredSmooth;

            if (posChanged)
            {
                root.Position = Eye + now.Location;
                lastLocation[i] = now.Location;
            }
            if (rotChanged)
            {
                root.Rotation = now.Rotation;
                lastRotation[i] = now.Rotation;
            }
            lastVisible[i] = true;
            lastRootSendTime[i] = t;

            int bytes = (posChanged && rotChanged) ? WireCost.SyncPosRotBytes
                : posChanged ? WireCost.SyncPosBytes : WireCost.SyncRotBytes;
            if (smoothChanged) bytes += WireCost.SyncSmoothingDeltaBytes;
            pacer.ConsumeMandatory(bytes);
            Telemetry.RecordRootSync(posChanged, rotChanged, smoothChanged);
        }
    }

    private void UpdateLights(int frame, bool inRush)
    {
        var curves = Asset.Value.LightCurves;
        float stepFrac = options.LightStepThreshold;
        for (int i = 0; i < dynamicLights.Count; i++)
        {
            var dl = dynamicLights[i];
            if (dl.Retired || dl.Toy.IsDestroyed || !Live(dl.Toy)) continue;

            // Optional light stagger outside Beat-3 rush
            if (options.StaggeredSync && !inRush && ((tickIndex + i) & 1) != 0)
            {
                Telemetry.RecordLightSkipped();
                continue;
            }

            float target = dl.BaseIntensity * curves[dl.Channel][frame];
            float threshold = Math.Max(0.04f, dl.BaseIntensity * stepFrac);
            bool zeroEdge = (target <= 0.01f && dl.LastIntensity > 0.01f) || (target > 0.01f && dl.LastIntensity <= 0.01f);

            if (!zeroEdge && Math.Abs(target - dl.LastIntensity) < threshold)
            {
                Telemetry.RecordLightSkipped();
                continue;
            }

            dl.Toy.Intensity = target;
            dl.LastIntensity = target;
            pacer.ConsumeMandatory(WireCost.SyncLightIntensityBytes);
            Telemetry.RecordLightSync();
        }
    }

    private void TickStreaming(float t, int frame)
    {
        var segs = Asset.Value.Segments;
        for (int s = 1; s < ExpectedSegments; s++)
        {
            var q = segmentQueues[s];
            if (segmentCursor[s] >= q.Count) continue;
            var spec = segs[s];
            if (t < spec.StartStreamSec) continue;

            // Force-finish safety net right before visibility deadline so zero pop-in ever occurs
            bool urgent = t >= spec.MustCompleteSec - 0.15f;
            while (segmentCursor[s] < q.Count)
            {
                if (!MountPart(q[segmentCursor[s]], frame, forceDeadline: urgent))
                    break;
                segmentCursor[s]++;
            }
        }
    }

    private void TickEarlyRetirement(float t)
    {
        float retireAt = Asset.Value.Segments[0].RetireSec;
        if (retireAt < 0f || t < retireAt) return;

        // Immediately hide & stop syncing Airlock_Door_Left (1) and Airlock_Door_Right (2)
        if (!seg0DoorsHidden)
        {
            seg0DoorsHidden = true;
            for (int r = 1; r <= 2; r++)
            {
                rootRetired[r] = true;
                var root = roots[r];
                if (root != null && Live(root) && lastVisible[r])
                {
                    root.MovementSmoothing = 0;
                    root.Position = Park;
                    lastVisible[r] = false;
                    pacer.ConsumeMandatory(WireCost.SyncPosBytes + WireCost.SyncSmoothingDeltaBytes);
                    Telemetry.RecordRootSync(posChanged: true, rotChanged: false, smoothChanged: true);
                }
            }
            for (int i = 0; i < dynamicLights.Count; i++)
                if (dynamicLights[i].RetiresWithSeg0) dynamicLights[i].Retired = true;
        }

        // Incrementally destroy exterior vestibule + door children using remaining tick byte budget
        int budget = 5;
        while (seg0RetireQueue.Count > 0 && budget-- > 0 && pacer.TryTakeRetire(WireCost.DestroyToyBytes))
        {
            int last = seg0RetireQueue.Count - 1;
            var toy = seg0RetireQueue[last];
            seg0RetireQueue.RemoveAt(last);
            owned.Remove(toy);
            SafeRelease(toy);
            Telemetry.RecordDestroy(earlyRetire: true);
        }

        // Once all door children are destroyed, safely destroy door roots 1 & 2 too!
        if (seg0RetireQueue.Count == 0)
        {
            for (int r = 1; r <= 2; r++)
            {
                var root = roots[r];
                if (root == null) continue;
                if (!pacer.TryTakeRetire(WireCost.DestroyToyBytes)) break;
                roots[r] = null;
                owned.Remove(root);
                SafeRelease(root);
                Telemetry.RecordDestroy(earlyRetire: true);
            }
        }
    }

    internal void HideAll()
    {
        if (disposed || hidden) return;
        hidden = true;
        for (int i = 0; i < ExpectedRoots; i++)
        {
            var root = roots[i];
            if (root == null || !Live(root)) continue;
            try
            {
                root.MovementSmoothing = 0;
                root.Position = Park;
                lastVisible[i] = false;
            }
            catch { }
        }
    }

    private static void SafeRelease(AdminToy toy)
    {
        try { Release(toy); }
        catch
        {
            try { Release(toy); }
            catch (Exception ex) { Log.Warn("[ClassifiedEntry] 回收物件时异常。" + ex.Message); }
        }
    }

    internal bool DisposeStep(int allowance, float clockSec = -1f)
    {
        if (disposed) return true;
        HideAll();
        float ts = clockSec >= 0f ? clockSec : lastClockSec + 0.033f;
        lastClockSec = ts;
        Telemetry.BeginTick();
        int budget = Math.Max(1, allowance);
        while (owned.Count > 0 && budget-- > 0)
        {
            int last = owned.Count - 1;
            var toy = owned[last];
            owned.RemoveAt(last);
            SafeRelease(toy);
            Telemetry.RecordDestroy(earlyRetire: false);
        }
        Telemetry.EndTick(ts);
        if (owned.Count == 0)
        {
            seg0RetireQueue.Clear();
            dynamicLights.Clear();
            disposed = true;
        }
        return disposed;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        hidden = true;
        for (int i = owned.Count - 1; i >= 0; i--)
        {
            SafeRelease(owned[i]);
            Telemetry.RecordDestroy(earlyRetire: false);
        }
        owned.Clear();
        seg0RetireQueue.Clear();
        dynamicLights.Clear();
    }
}
