using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using MapGeneration;
using Mirror;
using Mirror.LiteNetLib4Mirror;
using PlayerRoles;
using UnityEngine;

// Server only. Unified viewer snapshot shared by Observer culling and motion-grid scheduling.
internal sealed partial class Shell
{
    public int Lane { get; set; }

    internal static int ChooseLane(List<Shell> active)
    {
        int lane = 0, least = active.Count + 1;
        for (int j = 0; j < 4; j++)
        {
            int used = 0;
            for (int i = 0; i < active.Count; i++) if (active[i].Lane == j) used++;
            if (used < least) { least = used; lane = j; }
            if (used == 0) break;
        }
        return lane;
    }

    int near, mid, far, pressured, commits, band = -1, cycles;
    public string Stats => $"{near},{mid},{far},{pressured},{commits},{cycles}";
    bool busy, wasMoving;
    float highUntil = -1;

    struct Entry
    {
        internal Player who;
        internal Vector3 p;
        internal int next;
        internal bool viewer;
    }

    static readonly Dictionary<Vector3Int, int> heads = new Dictionary<Vector3Int, int>(64);
    static readonly List<Entry> entries = new List<Entry>(64);
    static readonly List<ViewerSnap> viewerSnaps = new List<ViewerSnap>(64);
    static Vector3Int Cell(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x * .125f), Mathf.FloorToInt(p.y * .125f), Mathf.FloorToInt(p.z * .125f));

    static void Insert(Player player, Vector3 p, bool viewer)
    {
        var cell = Cell(p);
        if (!heads.TryGetValue(cell, out var next)) next = -1;
        heads[cell] = entries.Count;
        entries.Add(new Entry { who = player, p = p, next = next, viewer = viewer });
    }

    bool asleep;
    static float nextGrid, pollAt, transportBusyUntil;
    internal static bool TransportHot(float now) => now < transportBusyUntil;
    static long lastBytes;
    static int pulse;
    static bool squadBatch;

    internal static void ResetGrid()
    {
        heads.Clear();
        entries.Clear();
        viewerSnaps.Clear();
        squadBatch = false;
        nextGrid = pollAt = transportBusyUntil = 0;
        lastBytes = 0;
        ObserverScheduler.Reset();
    }

    internal static void Begin(List<Shell> active, float t)
    {
        pulse = Mathf.FloorToInt(Time.unscaledTime * 60f);
        squadBatch = active.Count >= 2 && active.Count <= 4;
        if (active.Count == 0) { if (entries.Count > 0 || viewerSnaps.Count > 0) ResetGrid(); return; }

        bool forceRefresh = FacilityVisibility.Dirty;
        if (!forceRefresh)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var r = active[i];
                if (r.Valid && r.CheckTeleportOrRoomJump()) { forceRefresh = true; break; }
            }
        }
        if (!forceRefresh && t < nextGrid) return;
        FacilityVisibility.ConsumeDirty();
        FacilityVisibility.EnsureGraph();
        FacilityVisibility.SyncWearers(active);

        heads.Clear();
        entries.Clear();
        viewerSnaps.Clear();
        var cfg = StreamConfig;
        int readyClients = 0;

        foreach (var v in Player.List)
        {
            if (v == null || v.IsDestroyed || !v.IsReady || v.IsNpc || v.IsHost) continue;
            readyClients++;
            var conn = v.Connection as NetworkConnectionToClient;
            var role = v.Role;
            bool isOverwatch = v.IsOverwatchEnabled || role == RoleTypeId.Overwatch || role == RoleTypeId.Filmmaker;
            bool is079 = role == RoleTypeId.Scp079;
            bool alwaysFull = isOverwatch && cfg.OverwatchFull;
            bool alwaysCore = is079 || (isOverwatch && !cfg.OverwatchFull);
            bool isSpec = !v.IsAlive;

            bool hasEye = false;
            Player eyePlayer = null;
            Vector3 eyePos = default;
            FacilityZone eyeZone = FacilityZone.None;
            int eyeRoomId = -1;
            uint targetNetId = 0;

            var target = v.CurrentlySpectating;
            if (target != null && !target.IsDestroyed && target.IsAlive)
            {
                if (target.Role == RoleTypeId.Scp079)
                {
                    alwaysCore = true;
                }
                else
                {
                    hasEye = true;
                    eyePlayer = target;
                    eyePos = target.Position;
                    targetNetId = target.NetworkId;
                    FacilityVisibility.TryResolveRoom(target.Room, eyePos, out eyeRoomId, out eyeZone);
                    Insert(target, eyePos, true);
                }
            }
            else if (v.IsAlive && !is079)
            {
                hasEye = true;
                eyePlayer = v;
                eyePos = v.Position;
                FacilityVisibility.TryResolveRoom(v.Room, eyePos, out eyeRoomId, out eyeZone);
                Insert(v, eyePos, true);
            }

            if (conn != null && conn.isReady)
            {
                viewerSnaps.Add(new ViewerSnap
                {
                    Player = v,
                    Conn = conn,
                    Cid = conn.connectionId,
                    AlwaysFull = alwaysFull,
                    AlwaysCore = alwaysCore,
                    Priority = alwaysFull || alwaysCore || isSpec,
                    HasEye = hasEye,
                    IsSpectator = isSpec,
                    EyePlayer = eyePlayer,
                    EyePos = eyePos,
                    EyeZone = eyeZone,
                    EyeRoomId = eyeRoomId,
                    TargetNetId = targetNetId
                });
            }
        }

        if (t - pollAt >= .21f)
        {
            var host = LiteNetLib4MirrorCore.Host;
            if (host != null && host.EnableStatistics)
            {
                long sent = host.Statistics.BytesSent;
                float budgetPerSec = Mathf.Max(4, readyClients) * 19000f;
                if (pollAt > 0 && sent - lastBytes > budgetPerSec * (t - pollAt)) transportBusyUntil = t + .48f;
                lastBytes = sent;
            }
            pollAt = t;
        }

        foreach (var rig in active) if (rig.Valid) Insert(rig.player, rig.player.Position, false);

        bool hot = false;
        foreach (var rig in active)
        {
            if (!rig.Valid) continue;
            rig.RefreshViewers(t, viewerSnaps);
            rig.Classify(t);
            hot |= rig.busy || rig.previousStride || rig.FlightActive;
        }
        nextGrid = t + (hot ? .075f : .15f);
    }

    Vector3 lastSnapPos;
    Room lastSnapRoom;
    bool hasSnapPos;

    bool CheckTeleportOrRoomJump()
    {
        var p = player.Position;
        var r = player.Room;
        if (!hasSnapPos) { lastSnapPos = p; lastSnapRoom = r; hasSnapPos = true; return true; }
        bool jumped = (p - lastSnapPos).sqrMagnitude > 64f || r != lastSnapRoom;
        if (jumped) { lastSnapPos = p; lastSnapRoom = r; }
        return jumped;
    }

    Vector3Int lastCell;

    void Classify(float t)
    {
        var p = player.Position;
        var cell = Cell(p);
        if (band < 0 || cell != lastCell) { lastCell = cell; cycles++; }
        float nearest = 100f;
        int density = 0;
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
        {
            if (!heads.TryGetValue(new Vector3Int(cell.x + x, cell.y + y, cell.z + z), out int i)) continue;
            for (; i >= 0;)
            {
                var e = entries[i]; i = e.next;
                if (e.who == player) continue;
                float d = (e.p - p).sqrMagnitude;
                if (e.viewer) { if (d < nearest) nearest = d; }
                else if (d <= 25f) density++;
            }
        }
        // Hysteresis at both edges prevents flicker when two players straddle cells.
        band = nearest < (band == 0 ? 20.25f : 16f) ? 0 : nearest < (band == 1 ? 56.25f : 44.89f) ? 1 : 2;

        // Sleep when zero remote recipients exist (when culling & SleepWithoutRecipients enabled).
        // If any remote recipient IS actively observing (including 60m indoor / 100m surface Core viewers or 079/Overwatch),
        // NEVER freeze legs while visible!
        bool distant = band == 2;
        if (CanCullObservers && StreamConfig.SleepWithoutRecipients)
        {
            distant = !HasAnyRecipient;
        }
        else if (distant)
        {
            bool onSurface = FacilityVisibility.IsSurface(player.Zone, p);
            float radius = onSurface ? 72f : 38f;
            if (!asleep) radius += 3f;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.viewer && e.who != player && (e.p - p).sqrMagnitude < radius * radius) { distant = false; break; }
            }
        }
        if (asleep != distant) { asleep = distant; awake = true; }
        if (density >= 2 || Time.unscaledDeltaTime > .032f) highUntil = t + .38f;
        busy = t < highUntil || (density >= 1 && t < transportBusyUntil);
        // Protect close-range motion fidelity when ProtectCloseMotion is enabled and a remote viewer is inside FullEnterMetres.
        if (StreamConfig.ProtectCloseMotion && HasCloseViewer && band > 1) band = 1;
    }

    bool force, detailsDue, wasCompact, wasDense;
    bool DenseGait => (busy || band == 2) && !crouched;
    int limbTick = -1, bodyTick = -1, stepSlot = -1;
    bool bodyDue, limbsDue, previousStride, previousFlight;
    int lastBand = -1;
    float smallGate, limbGate, armGate;

    bool Due(float t, bool moving, bool stride)
    {
        force = commits == 0 || stride != previousStride || previousFlight != FlightActive || wasDense != DenseGait;
        wasDense = DenseGait;
        // Share a 10 Hz body clock and 6 Hz step coalescing clock for compact
        // squad locomotion (2x Nyquist of the 3 Hz dense stride cap). Keep
        // event, aim, crouch, detailed IK and 5+ rigs on their 15 Hz path.
        bool grouped = squadBatch && DenseGait && !Actions.PrecisionAction;
        int slot = grouped ? 0 : Lane & 3;
        int clock = pulse + slot;
        int stepDiv = grouped ? 10 : 4;
        int rt = clock / (moving || FlightActive ? (band == 2 || grouped ? 6 : 4) : (band == 0 ? 14 : 24));
        int div = FlightActive ? (band == 2 ? 8 : busy ? 6 : 4) : stride ? (band == 2 ? 10 : busy || band == 1 ? 6 : 4) : 24;
        bool step = StepEdge(stride);
        bool laneDue = clock / stepDiv != stepSlot;
        stepSlot = clock / stepDiv;
        int lt = clock / div;
        detailsDue = !(busy || band == 2) || ((rt + slot) & 1) == 0 || force || awake || Actions.PrecisionAction;
        bodyDue = awake || force || rt != bodyTick || lastBand != band || wasMoving != moving;
        limbsDue = awake || force || lastBand != band || (sparseStep ? step && laneDue : lt != limbTick);
        if (EconomyFlight) limbsDue = awake || force || lastBand != band || !wasCompact;
        wasCompact = EconomyFlight;
        if (asleep && !force && !awake) limbsDue = false;
        if (limbsDue) appliedKey = strideKey;
        if (!bodyDue && !limbsDue) return false;
        if (bodyDue) bodyTick = rt;
        if (limbsDue) limbTick = lt;
        wasMoving = moving; previousStride = stride; previousFlight = FlightActive; lastBand = band;
        if (band == 0) near++; else if (band == 1) mid++; else far++;
        if (busy) pressured++;
        commits++;
        smallGate = band == 2 ? .970296f : busy ? .984808f : .99863f;
        limbGate = band == 2 ? .990268f : busy ? .996917f : .99976f;
        armGate = Actions.PrecisionAction ? .99996f : band == 2 ? .995396f : busy ? .998135f : .99985f;
        return true;
    }

    internal int HipWrites { get; private set; }
    internal int KneeWrites { get; private set; }
    internal int BootWrites { get; private set; }
    readonly Quaternion[] sentAngles = new Quaternion[13];
    readonly AdminToy[] pivots = new AdminToy[13];
    Vector3 sentPosition, localOffset;

    internal bool ZeroRecipientSleep => CanCullObservers && StreamConfig.SleepWithoutRecipients && !HasAnyRecipient && ActiveViewers == 0;

    void Local(int key, Quaternion value, bool minor = false)
    {
        if (ZeroRecipientSleep) return;
        if (asleep && !awake && !force && key != 1 && key != Right && key != Right + 1) return;
        bool secondary = key == HeadPivot || key == Left + 1 || key == Right + 1 || key == Left + 4 || key == Right + 4;
        if (secondary && !detailsDue && Mathf.Abs(Quaternion.Dot(sentAngles[key], value)) > .98769f) return;
        float threshold = minor ? smallGate :
            key == Left + 2 || key == Left + 3 || key == Right + 2 || key == Right + 3 ? limbGate : armGate;
        if (force && !FlightActive && !previousStride && threshold < .99991f) threshold = .99991f;
        if (!Actions.PrecisionAction && (busy || band == 2) && FlightActive && secondary)
            threshold = Mathf.Min(threshold, .992546f);
        if (commits == 1 || Mathf.Abs(Quaternion.Dot(sentAngles[key], value)) < threshold)
        {
            pivots[key].Rotation = value; sentAngles[key] = value; Writes++;
            if (key == Left + 2 || key == Right + 2) HipWrites++;
            if (key == Left + 3 || key == Right + 3) KneeWrites++;
            if (key == Left + 4 || key == Right + 4) BootWrites++;
        }
    }

    void RootAt(Vector3 value)
    {
        if (ZeroRecipientSleep) return;
        float minChange = force || awake ? .003f : band == 2 ? .035f : busy ? .018f : .009f;
        if (commits == 1 || (localOffset - value).sqrMagnitude > minChange * minChange)
        {
            pivots[0].Position = value; localOffset = value; Writes++;
        }
    }

    internal bool ShowPartAt(int index, NetworkConnectionToClient conn)
    {
        if (index >= 0 && index < parts.Count && !parts[index].IsDestroyed)
            return AddSingle(parts[index].Base.netIdentity, conn);
        return false;
    }

    internal void HidePartAt(int index, NetworkConnectionToClient conn)
    {
        if (index >= 0 && index < parts.Count && !parts[index].IsDestroyed)
            RemoveSingle(parts[index].Base.netIdentity, conn);
    }

    internal int PropGeneration => props?.Generation ?? 0;

    internal bool AttachPropViewer(NetworkConnectionToClient conn)
    {
        if (props == null || !props.Visible) return false;
        bool ok = props.AddViewer(conn);
        if (ok) awake = true;
        return ok;
    }

    internal void DetachPropViewer(NetworkConnectionToClient conn)
    {
        props?.RemoveViewer(conn);
    }
}
