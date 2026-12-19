using System;
using System.Collections.Generic;
using System.IO;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace NtfDropIntro;

/// <summary>
/// Shared 20 Hz camera-relative 3D stage (.stage v2) supporting both rigid primitive groups
/// and per-frame dynamic LightSourceToy tracks (for the Act 5B Red -> Emerald Green light flip).
/// </summary>
internal sealed class Stage : IDisposable
{
    internal const int Fps = 20;
    internal const int Frames = NtfHud.StageKeys;
    internal const float Duration = (Frames - 1f) / Fps;
    internal static int FrameAt(float seconds)
    {
        if (float.IsNaN(seconds) || float.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        return (int)(Math.Min(Duration, Math.Max(0f, seconds)) * Fps + 0.0001f);
    }

    // Two lens holds last four 60 Hz frames each. Only move the presentation
    // deadlines. FrameAt still indexes the uniformly sampled stage file.
    internal static int PlaybackKey(float seconds)
    {
        int key = FrameAt(seconds);
        if (key == 58 && seconds + 0.000005f < 175f / 60f) return 57;
        if (key == 59 && seconds + 0.000005f >= 179f / 60f) return 60;
        return key;
    }

    private static readonly int LiveFrame = FrameAt(NtfHud.WhiteFlashPeak);
    // The GOC intro uses z = -206. Keep the two camera-relative stages apart
    // even when the same reinforcement wave starts both plugins.
    internal static readonly Vector3 Eye = new(188f, 384f, 146f);
    private static readonly Vector3 Park = Eye + new Vector3(0f, 225f, -225f);
    // Ignore sub-millimetre drift and turns under 0.014 degrees. Compare to
    // the last sent pose so tiny intentional steps still accumulate over time.
    private const float PositionEpsilon2 = 6.4e-7f;
    private const float LightPosEpsilon2 = 1e-4f;

    private static bool SameRotation(Quaternion a, Quaternion b)
    {
        float sign = Quaternion.Dot(a, b) < 0f ? -1f : 1f;
        float x = a.x - sign * b.x, y = a.y - sign * b.y, z = a.z - sign * b.z, w = a.w - sign * b.w;
        return x * x + y * y + z * z + w * w <= 1.45e-8f;
    }

    private static readonly Lazy<Clip> Shared = new(() =>
    {
        using var stream = typeof(Stage).Assembly.GetManifestResourceStream("NtfDrop.stage")
            ?? throw new InvalidDataException("Missing embedded resource NtfDrop.stage");
        return new Clip(stream);
    });

    internal static void Preflight()
    {
        _ = Shared.Value;
        Kit.Preflight();
        Seat.Preflight();
    }

    private static Vector3 ReadVector(BinaryReader r)
    {
        var v = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        if (!(v.sqrMagnitude < 1024f * 1024f)) throw new InvalidDataException("Invalid stage vector");
        return v;
    }

    private static Quaternion ReadRotation(BinaryReader r)
    {
        float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), w = r.ReadSingle();
        if (!(Math.Abs(x * x + y * y + z * z + w * w - 1f) < 0.002f))
            throw new InvalidDataException("Invalid stage quaternion");
        return new Quaternion(x, y, z, w);
    }

    internal readonly struct Part
    {
        internal readonly int Group;
        internal readonly byte Kind;
        internal readonly Vector3 Position, Size;
        internal readonly Quaternion Rotation;
        internal readonly Color Color;

        internal Part(BinaryReader reader, int groups)
        {
            Group = reader.ReadInt32();
            Kind = reader.ReadByte();
            Position = ReadVector(reader);
            Rotation = ReadRotation(reader);
            Size = ReadVector(reader);
            byte r = reader.ReadByte(), g = reader.ReadByte(), b = reader.ReadByte();
            float glow = reader.ReadSingle();
            if (Group < 0 || Group >= groups || Kind > 2 || Size.x <= 0 || Size.y <= 0 || Size.z <= 0 ||
                !(glow >= 0f && glow <= 6f)) throw new InvalidDataException("Invalid stage mesh");
            float gain = (1f + glow * 0.5f) / 255f;
            Color = new Color(r * gain, g * gain, b * gain, 1f);
        }
    }

    internal readonly struct Pose
    {
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal readonly float Scale;

        internal Pose(BinaryReader reader)
        {
            Position = ReadVector(reader);
            Rotation = ReadRotation(reader);
            Scale = reader.ReadSingle();
            if (!(Scale >= 0f && Scale <= 256f)) throw new InvalidDataException("Invalid stage scale");
        }

        internal Pose(Vector3 position, Quaternion rotation, float scale)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }
    }

    internal readonly struct LampSample
    {
        internal readonly Vector3 Position;
        internal readonly Color Color;
        internal readonly float Range;
        internal readonly float Intensity;

        internal LampSample(BinaryReader reader)
        {
            Position = ReadVector(reader);
            float r = reader.ReadSingle(), g = reader.ReadSingle(), b = reader.ReadSingle();
            Range = reader.ReadSingle();
            Intensity = reader.ReadSingle();
            if (!(r >= 0f && g >= 0f && b >= 0f && r + g + b < float.PositiveInfinity &&
                Range >= 0f && Range < float.PositiveInfinity && Intensity >= 0f && Intensity < float.PositiveInfinity))
                throw new InvalidDataException("Invalid stage light");
            Color = new Color(r, g, b, 1f);
        }

        internal LampSample(Vector3 position, Color color, float range, float intensity)
        {
            Position = position;
            Color = color;
            Range = range;
            Intensity = intensity;
        }
    }

    internal sealed class Clip
    {
        internal readonly Part[] Parts;
        internal readonly Pose[,] Poses;
        internal readonly LampSample[,] Lights;
        internal readonly int Groups;
        internal readonly int LightCount;
        internal readonly Pose[]?[] Relative;
        internal readonly int[] Parent;
        internal readonly bool[] Cut = new bool[Frames];

        internal Pose At(int frame, int group) => Relative[group] is Pose[] local ? local[frame] : Poses[frame, group];

        internal bool[] ActiveGroups(bool compact)
        {
            var active = new bool[Groups];
            // Parents are always earlier in the clip. Walk backwards so an active
            // child retains its whole parent chain even if the rig is extended.
            for (int g = Groups - 1; g >= 0; g--)
            {
                for (int f = 0; f < LiveFrame && !active[g]; f++)
                {
                    if (compact && f == FrameAt(NtfHud.CompactIntro) + 1) f = FrameAt(NtfHud.CompactResume);
                    active[g] = Poses[f, g].Scale > 0f;
                }
                if (active[g] && Parent[g] >= 0) active[Parent[g]] = true;
            }
            return active;
        }

        internal Pose Initial(int group, int frame)
        {
            // Inactive children are already hidden by their parked parent. Seed their
            // first visible local transforms to avoid sending redundant reveal updates.
            if (Relative[group] is not Pose[] local) return Poses[frame, group];
            for (int i = frame; i < LiveFrame; i++)
                if (local[i].Scale > 0f) return local[i];
            return local[frame];
        }

        internal Clip(Stream stream)
        {
            using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, true);
            int version = reader.ReadInt32();
            int fps = reader.ReadInt32();
            int frames = reader.ReadInt32();
            Groups = reader.ReadInt32();
            int count = reader.ReadInt32();
            LightCount = reader.ReadInt32();
            int numCuts = reader.ReadInt32();

            if (version != 2 || fps != Fps || frames != Frames)
                throw new InvalidDataException($"Incompatible NtfDrop.stage header (v={version}, fps={fps}, frames={frames})");
            if (Groups < 1 || Groups > 80 || LightCount < 1 || LightCount > 8 ||
                count < 1 || count > Kit.MaxStageToys - Groups - LightCount - 1)
                throw new InvalidDataException("Stage exceeds AdminToy budget");

            if (numCuts < 0 || numCuts > Frames) throw new InvalidDataException("Invalid stage cut count");
            for (int i = 0; i < numCuts; i++)
            {
                int cf = reader.ReadInt32();
                if (cf < 0 || cf >= Frames || Cut[cf]) throw new InvalidDataException("Invalid stage cut");
                Cut[cf] = true;
            }

            long expected = 28L + 4L * numCuts + 52L * count + 32L * Frames * Groups + 32L * Frames * LightCount;
            if (stream.Length != expected)
                throw new InvalidDataException($"NtfDrop.stage length {stream.Length}, expected {expected}");

            Parts = new Part[count];
            for (int i = 0; i < count; i++) Parts[i] = new Part(reader, Groups);

            Poses = new Pose[Frames, Groups];
            for (int f = 0; f < Frames; f++)
                for (int g = 0; g < Groups; g++)
                    Poses[f, g] = new Pose(reader);

            Lights = new LampSample[Frames, LightCount];
            for (int f = 0; f < Frames; f++)
                for (int l = 0; l < LightCount; l++)
                    Lights[f, l] = new LampSample(reader);

            Relative = new Pose[]?[Groups];
            Parent = new int[Groups];
            PrepareRig();
        }

        private void PrepareRig()
        {
            for (int i = 0; i < Groups; i++)
            {
                Parent[i] = -1;
                for (int parent = 0; parent < i; parent++)
                {
                    if (Parent[parent] != -1 || !Compatible(i, parent)) continue;
                    var local = LocalTrack(i, parent);
                    if (local == null) continue;
                    Relative[i] = local;
                    Parent[i] = parent;
                    break;
                }
            }
        }

        private bool Compatible(int child, int parent)
        {
            for (int f = 0; f < Frames; f++)
                if (Poses[f, parent].Scale != (Poses[f, child].Scale == 0f ? 0f : 1f)) return false;
            return true;
        }

        private static int Changes(Pose a, Pose b) =>
            ((a.Position - b.Position).sqrMagnitude > PositionEpsilon2 ? 1 : 0) +
            (SameRotation(a.Rotation, b.Rotation) ? 0 : 1);

        private Pose[]? LocalTrack(int child, int parent)
        {
            var local = new Pose[Frames];
            int active = 0, savings = 0;
            for (int f = 0; f < Frames; f++)
            {
                var b = Poses[f, child];
                if (b.Scale == 0f)
                {
                    local[f] = new Pose(Vector3.zero, Quaternion.identity, 0f);
                    continue;
                }
                var anchor = Poses[f, parent];
                Vector3 offset = b.Position - anchor.Position;
                if (offset.sqrMagnitude > 64f * 64f) return null;
                var inverse = Quaternion.Inverse(anchor.Rotation);
                local[f] = new Pose(inverse * offset, inverse * b.Rotation, b.Scale);
                ++active;
                if (f > 0 && local[f - 1].Scale > 0f)
                    savings += Changes(Poses[f - 1, child], b) - Changes(local[f - 1], local[f]);
            }
            return savings > active / 4 ? local : null;
        }
    }

    private readonly Clip _clip;
    private readonly Kit _kit = new();
    private readonly PrimitiveObjectToy?[] _roots;
    private readonly bool[] _active;
    private readonly LightSourceToy[] _lamps;
    private readonly Pose[] _last;
    private readonly LampSample[] _lastLamps;
    private readonly byte[] _smoothing;
    private readonly bool _compact;
    // tan(75°/2) / tan(60°/2). The shared rig changes, never the player's FOV.
    internal const float WideGain = 1.3290493f;
    private readonly int _wideBody = -1;
    private static readonly Vector3 Nose = new(0f, -0.22f, -8f);

    private bool WideRoot(int group, int key)
    {
        if (_wideBody < 0 || key >= FrameAt(NtfHud.CabinCut) || _clip.Parent[group] >= 0) return false;
        // At two seconds only the transport and the sky are active.
        // The backdrop is centred at the eye. Child transforms inherit scale.
        Pose reference = _clip.Poses[40, group];
        return reference.Scale > 0f && reference.Position.z > 1f;
    }

    private Pose Framing(int group, int key, Pose p)
    {
        if (p.Scale == 0f || !WideRoot(group,key)) return p;
        Pose body = _clip.Poses[key, _wideBody];
        Vector3 tip = body.Position + body.Rotation * Nose;
        Vector3 local = Quaternion.Inverse(p.Rotation) * (tip - p.Position);
        // Enlarge the projected cross-section about the tip. Keep the axial
        // clearance unchanged, especially on the 14.5 cm covered last key.
        Vector3 offset = new Vector3(local.x, local.y, 0f) * (WideGain - 1f);
        return new Pose(p.Position - p.Rotation * offset, p.Rotation, p.Scale);
    }

    private Vector3 RootSize(int group, int key, float scale) =>
        WideRoot(group,key) ? new Vector3(WideGain * scale, WideGain * scale, scale) : Vector3.one * scale;
    private int _rootIndex, _partIndex, _lampIndex, _frame = -1;
    private bool _prepared, _retiring, _removing, _flush;

    internal bool Ready { get; private set; }

    internal Stage(bool compact = false, bool wide = false) : this(Shared.Value, compact, wide) { }
    internal Stage(Clip clip, bool compact = false, bool wide = false)
    {
        _clip = clip;
        _compact = compact;
        if (wide)
        {
            foreach (Part part in clip.Parts)
            {
                if (part.Kind != 2 || Math.Abs(part.Size.x - 1.32f) > .001f ||
                    Math.Abs(part.Position.z + 7.186f) > .001f) continue;
                _wideBody = part.Group;
                break;
            }
            if (_wideBody < 0 || !WideRoot(_wideBody,0))
                throw new InvalidDataException("No calibrated transport root in this stage");
        }
        _active = clip.ActiveGroups(compact);
        _roots = new PrimitiveObjectToy?[clip.Groups];
        _lamps = new LightSourceToy[clip.LightCount];
        _last = new Pose[clip.Groups];
        _lastLamps = new LampSample[clip.LightCount];
        _smoothing = new byte[clip.Groups + clip.LightCount];
    }

    internal bool Build(int budget)
    {
        if (_retiring) throw new ObjectDisposedException(nameof(Stage));
        if (Ready || budget <= 0) return Ready;
        if (!_prepared)
        {
            _prepared = true;
            if (!Kit.Fits(Eye))
            {
                _kit.PlaceOrigin(Eye);
                return false;
            }
        }
        if (!_kit.OriginLive || !Kit.Fits(Eye))
            throw new InvalidOperationException("当前地图无法同步九尾狐入场舞台位置。");

        while (!_retiring && budget > 0)
        {
            if (_rootIndex < _roots.Length)
            {
                int i = _rootIndex;
                if (!_active[i]) { ++_rootIndex; continue; }
                Pose p = _last[i] = Framing(i, 0, _clip.Initial(i, 0));
                bool local = _clip.Relative[i] != null;
                Vector3 start = local ? p.Position : p.Scale > 0f ? Eye + p.Position : Park;
                _roots[i] = _kit.Root(start, p.Rotation, RootSize(i,0,p.Scale > 0f ? p.Scale : 1f),
                    local ? _roots[_clip.Parent[i]]!.Transform : null);
                ++_rootIndex;
            }
            else if (_partIndex < _clip.Parts.Length)
            {
                var part = _clip.Parts[_partIndex];
                if (!_active[part.Group]) { ++_partIndex; continue; }
                _kit.Mount(_roots[part.Group]!, part);
                ++_partIndex;
            }
            else if (_lampIndex < _lamps.Length)
            {
                var s0 = _lastLamps[_lampIndex] = _clip.Lights[0, _lampIndex];
                _lamps[_lampIndex] = _kit.DynamicLight(Eye + s0.Position, s0.Color, s0.Range, s0.Intensity);
                ++_lampIndex;
            }

            --budget;
            if (!_retiring && _lampIndex == _lamps.Length)
            {
                _kit.Check();
                _frame = 0;
                Ready = true;
                break;
            }
        }
        return Ready;
    }

    internal void Seek(float seconds)
    {
        if (!Ready || !_kit.OriginLive) throw new InvalidOperationException("舞台尚未就绪。");
        int next = FrameAt(seconds);
        if (next >= LiveFrame || _frame == next || (_compact && next > FrameAt(NtfHud.CompactIntro) && next < FrameAt(NtfHud.CompactResume))) return;
        _kit.Check(24);
        bool snap = next != _frame + 1 || _clip.Cut[next];

        for (int i = 0; i < _roots.Length; i++)
        {
            if (!_active[i]) continue;
            var root = _roots[i]!;
            if (!Kit.Live(root)) throw new InvalidOperationException($"舞台节点 {i} 在第 {next} 帧丢失。");
            Pose a = _last[i], b = Framing(i, next, _clip.At(next, i));
            if (b.Scale == 0f)
            {
                if (a.Scale > 0f && _clip.Relative[i] == null)
                {
                    SetSmoothing(i, 0);
                    root.Position = Park;
                    _last[i] = b;
                }
                continue;
            }
            bool reveal = a.Scale == 0f;
            float delta = (a.Position - b.Position).sqrMagnitude;
            bool move = reveal || delta > PositionEpsilon2;
            bool turn = reveal || !SameRotation(a.Rotation, b.Rotation);
            bool resize = reveal || Math.Abs(a.Scale - b.Scale) > 1e-5f || WideRoot(i, _frame) != WideRoot(i, next);
            if (!move && !turn && !resize) continue;
            bool hard = snap || reveal || (_frame >= 0 && _clip.Poses[_frame, i].Scale == 0f) ||
                delta > 4f || Math.Abs(Quaternion.Dot(a.Rotation, b.Rotation)) < 0.98f;
            SetSmoothing(i, hard ? (byte)0 : (byte)42);
            if (resize) root.Scale = RootSize(i,next,b.Scale);
            if (turn) root.Rotation = b.Rotation;
            if (move) root.Position = _clip.Relative[i] != null ? b.Position : Eye + b.Position;
            _last[i] = new Pose(move ? b.Position : a.Position, turn ? b.Rotation : a.Rotation, resize ? b.Scale : a.Scale);
        }

        // Compare each channel to the value actually sent. Continuous movement must
        // not swallow a slow intensity ramp whose individual steps are below threshold.
        for (int i = 0; i < _lamps.Length; i++)
        {
            var lamp = _lamps[i];
            if (!Kit.Live(lamp)) throw new InvalidOperationException($"舞台灯 {i} 在第 {next} 帧丢失。");
            var a = _lastLamps[i];
            var b = _clip.Lights[next, i];
            bool power = snap || (a.Intensity == 0f) != (b.Intensity == 0f) || Math.Abs(a.Intensity - b.Intensity) > 0.02f;
            if (!power && b.Intensity == 0f) continue;
            bool tint = snap || Math.Abs(a.Color.r - b.Color.r) + Math.Abs(a.Color.g - b.Color.g) + Math.Abs(a.Color.b - b.Color.b) > 0.015f;
            bool range = snap || Math.Abs(a.Range - b.Range) > 0.05f;
            bool move = snap || (a.Position - b.Position).sqrMagnitude > LightPosEpsilon2;
            if (!power && !tint && !range && !move) continue;
            if (move)
            {
                SetSmoothing(_roots.Length + i, snap || a.Intensity == 0f ? (byte)0 : (byte)28);
                lamp.Position = Eye + b.Position;
            }
            if (tint) lamp.Color = b.Color;
            if (range) lamp.Range = Math.Max(0.1f, b.Range);
            if (power) lamp.Intensity = b.Intensity;
            _lastLamps[i] = new LampSample(move ? b.Position : a.Position, tint ? b.Color : a.Color,
                range ? b.Range : a.Range, power ? b.Intensity : a.Intensity);
        }

        _frame = next;
    }

    internal void CheckBeforeAdmission()
    {
        if (!Ready || !_kit.OriginLive || !Kit.Fits(Eye))
            throw new InvalidOperationException("入场前舞台定位点已失效。");
        _kit.Check();
    }

    private void SetSmoothing(int i, byte value)
    {
        if (_smoothing[i] == value) return;
        AdminToy toy = i < _roots.Length ? _roots[i]! : _lamps[i - _roots.Length];
        toy.MovementSmoothing = value;
        _smoothing[i] = value;
    }

    private readonly Dictionary<Player, Seat> _seated = new();
    private readonly List<(Seat A, Seat B)> _ignored = new();

    private void HideOthers(PlayerValidatedVisibilityEventArgs ev)
    {
        if (ev.IsVisible && ev.Player != null && ev.Target != null && ev.Player != ev.Target &&
            _seated.TryGetValue(ev.Player, out var observer) && _seated.TryGetValue(ev.Target, out var target) &&
            (!observer.ReturnedToLive || !target.ReturnedToLive))
            ev.IsVisible = false;
    }

    internal void Join(Seat seat)
    {
        if (!Ready || _seated.ContainsKey(seat.Player)) throw new InvalidOperationException("当前无法入座。");
        _seated.Add(seat.Player, seat);
        if (_seated.Count == 1) PlayerEvents.ValidatedVisibility += HideOthers;
        foreach (var other in _seated.Values)
        {
            if (other == seat) continue;
            var a = seat.Controller;
            var b = other.Controller;
            if (a == b || b == null || Physics.GetIgnoreCollision(a, b)) continue;
            _ignored.Add((seat, other));
            Physics.IgnoreCollision(a, b, true);
        }
    }

    internal void Leave(Seat seat)
    {
        if (!_seated.TryGetValue(seat.Player, out var current) || current != seat) return;
        _seated.Remove(seat.Player);
        if (_seated.Count == 0) PlayerEvents.ValidatedVisibility -= HideOthers;
        for (int i = _ignored.Count - 1; i >= 0; i--)
        {
            var pair = _ignored[i];
            if (pair.A != seat && pair.B != seat) continue;
            _ignored.RemoveAt(i);
            var a = pair.A.Controller;
            var b = pair.B.Controller;
            Seat.Recover("碰撞", () => { if (a != null && b != null) Physics.IgnoreCollision(a, b, false); });
        }
    }

    internal bool Teardown(int budget)
    {
        if (budget == int.MaxValue) _flush = true;
        if (_removing) return false;
        _removing = true;
        try
        {
            if (!_retiring)
            {
                _retiring = true;
                Ready = false;
                foreach (var seat in new List<Seat>(_seated.Values))
                {
                    try { seat.Restore(true); }
                    catch (Exception e) { Log.Warn("[NtfDrop] 座位清理异常。" + e.GetBaseException().Message); }
                }
                for (int i = 0; i < _rootIndex; i++)
                {
                    try
                    {
                        if (_roots[i] is not { } root || _clip.Relative[i] != null || _last[i].Scale == 0f || !Kit.Live(root)) continue;
                        SetSmoothing(i, 0);
                        root.Position = Park;
                    }
                    catch (Exception ex) { Log.Warn($"[NtfDrop] 收起舞台节点 {i} 失败。{ex.Message}"); }
                }
            }
            return _kit.Remove(budget) || (_flush && _kit.Remove(int.MaxValue));
        }
        finally { _removing = false; }
    }

    public void Dispose() => Teardown(int.MaxValue);
}
