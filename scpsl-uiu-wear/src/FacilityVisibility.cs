using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MapGeneration;
using Mirror;
using UnityEngine;

// Conservative room-graph topology & read-only native visibility cache for UIU Wear.
// Never mutates PlayerEvents.ValidatedVisibility; uses Room.ConnectedRooms (true doorways,
// excluding Room.AdjacentRooms elevator-cross-floor shortcuts) plus elevator warm-up
// and shared AppDomain cinema-lease isolation checks.
internal static class FacilityVisibility
{
    struct RoomNode
    {
        internal RoomIdentifier Room;
        internal FacilityZone Zone;
        internal bool Checkpoint;
        internal bool LongSight;
        internal bool Surface;
        internal bool LiftLanding;
    }

    struct NativeVisEntry
    {
        internal NetworkConnectionToClient ViewerConn;
        internal NetworkConnectionToClient WearerConn;
        internal uint ViewerHubNetId;
        internal uint WearerHubNetId;
        internal int WearerLifeId;
        internal bool Visible;
        internal float Time;
    }

    static readonly Dictionary<RoomIdentifier, int> roomIds = new Dictionary<RoomIdentifier, int>(128);
    static RoomNode[] nodes = Array.Empty<RoomNode>();
    static byte[] walkDist = Array.Empty<byte>();
    static int nodeCount;
    static int graphGeneration;
    static bool graphBuilt;
    static bool hasSurfaceRoom;
    static float surfaceRoomY;

    static readonly Dictionary<long, NativeVisEntry> nativeVis = new Dictionary<long, NativeVisEntry>(256);
    static readonly HashSet<int> wearerCids = new HashSet<int>(8);
    static readonly Dictionary<int, float> liftWarmUntil = new Dictionary<int, float>(32);

    internal static bool Dirty { get; private set; }
    internal static int GraphGeneration => graphGeneration;
    internal static int NodeCount => nodeCount;

    static bool subscribed;

    internal static void Enable()
    {
        if (subscribed) return;
        subscribed = true;
        ServerEvents.MapGenerated += OnMapGenerated;
        ServerEvents.ElevatorSequenceChanged += OnElevatorSequenceChanged;
        PlayerEvents.ValidatedVisibility += OnValidatedVisibility;
        PlayerEvents.ChangedSpectator += OnChangedSpectator;
        PlayerEvents.Left += OnPlayerLeft;
        PlayerEvents.ChangedRole += OnPlayerChangedRole;
        Scp079Events.ChangedCamera += OnScp079ChangedCamera;
        TryBuildGraph();
    }

    internal static void Disable()
    {
        if (!subscribed) return;
        subscribed = false;
        ServerEvents.MapGenerated -= OnMapGenerated;
        ServerEvents.ElevatorSequenceChanged -= OnElevatorSequenceChanged;
        PlayerEvents.ValidatedVisibility -= OnValidatedVisibility;
        PlayerEvents.ChangedSpectator -= OnChangedSpectator;
        PlayerEvents.Left -= OnPlayerLeft;
        PlayerEvents.ChangedRole -= OnPlayerChangedRole;
        Scp079Events.ChangedCamera -= OnScp079ChangedCamera;
        Reset();
    }

    internal static void Reset()
    {
        graphBuilt = false;
        hasSurfaceRoom = false;
        surfaceRoomY = 0f;
        graphGeneration++;
        nodeCount = 0;
        nodes = Array.Empty<RoomNode>();
        walkDist = Array.Empty<byte>();
        roomIds.Clear();
        nativeVis.Clear();
        wearerCids.Clear();
        liftWarmUntil.Clear();
        Dirty = true;
    }

    internal static void ConsumeDirty() { Dirty = false; }
    internal static void MarkDirty() { Dirty = true; }

    internal static void SyncWearers(List<Shell> active)
    {
        wearerCids.Clear();
        for (int i = 0; i < active.Count; i++)
        {
            var s = active[i];
            if (s != null && s.Valid && s.player.Connection is NetworkConnectionToClient c)
                wearerCids.Add(c.connectionId);
        }
    }

    // Zero-dependency check against entrance-cinema player leases stored in AppDomain.
    internal static bool IsPlayerInCinema(Player p)
    {
        if (p == null || p.IsDestroyed || p.ReferenceHub == null) return false;
        uint netId = p.ReferenceHub.netId;
        if (netId == 0) return false;
        try
        {
            if (AppDomain.CurrentDomain.GetData("GocCinema.LeaseRegistry") is Dictionary<uint, string> reg)
            {
                lock (reg) return reg.ContainsKey(netId);
            }
        }
        catch { }
        return false;
    }

    static void OnMapGenerated(MapGeneratedEventArgs _)
    {
        graphBuilt = false;
        TryBuildGraph();
        Dirty = true;
    }

    static void OnElevatorSequenceChanged(ElevatorSequenceChangedEventArgs e)
    {
        float until = Time.realtimeSinceStartup + 5.5f;
        try
        {
            if (e.Elevator != null)
            {
                foreach (var r in e.Elevator.Rooms)
                {
                    if (r != null && r.Base != null && roomIds.TryGetValue(r.Base, out int id))
                        liftWarmUntil[id] = until;
                }
            }
        }
        catch { }
        Dirty = true;
    }

    static void OnChangedSpectator(PlayerChangedSpectatorEventArgs _) { Dirty = true; }
    static void OnScp079ChangedCamera(Scp079ChangedCameraEventArgs _) { Dirty = true; }
    static void OnPlayerLeft(PlayerLeftEventArgs _) { Dirty = true; }
    static void OnPlayerChangedRole(PlayerChangedRoleEventArgs _) { Dirty = true; }

    static long PairKey(int viewerCid, int wearerCid) => ((long)viewerCid << 32) | (uint)wearerCid;

    static void OnValidatedVisibility(PlayerValidatedVisibilityEventArgs e)
    {
        if (wearerCids.Count == 0 || e.Target == null || e.Player == null) return;
        if (!(e.Target.Connection is NetworkConnectionToClient tc) || !wearerCids.Contains(tc.connectionId)) return;
        if (!(e.Player.Connection is NetworkConnectionToClient vc)) return;
        uint vNet = e.Player.ReferenceHub != null ? e.Player.ReferenceHub.netId : 0;
        uint tNet = e.Target.ReferenceHub != null ? e.Target.ReferenceHub.netId : 0;
        // Strictly read-only: never mutate e.IsVisible.
        nativeVis[PairKey(vc.connectionId, tc.connectionId)] = new NativeVisEntry
        {
            ViewerConn = vc,
            WearerConn = tc,
            ViewerHubNetId = vNet,
            WearerHubNetId = tNet,
            WearerLifeId = e.Target.LifeId,
            Visible = e.IsVisible,
            Time = Time.realtimeSinceStartup
        };
    }

    internal static bool TryGetNativeVisibility(
        Player viewer, NetworkConnectionToClient vc,
        Player wearer, NetworkConnectionToClient tc,
        float now, out bool visible)
    {
        if (vc != null && tc != null &&
            nativeVis.TryGetValue(PairKey(vc.connectionId, tc.connectionId), out var entry) &&
            now - entry.Time <= 0.65f &&
            ReferenceEquals(entry.ViewerConn, vc) &&
            ReferenceEquals(entry.WearerConn, tc) &&
            entry.WearerLifeId == wearer.LifeId)
        {
            uint vNet = viewer?.ReferenceHub != null ? viewer.ReferenceHub.netId : 0;
            uint tNet = wearer?.ReferenceHub != null ? wearer.ReferenceHub.netId : 0;
            if (entry.ViewerHubNetId == vNet && entry.WearerHubNetId == tNet)
            {
                visible = entry.Visible;
                return true;
            }
        }
        visible = false;
        return false;
    }

    internal static void EnsureGraph()
    {
        if (!graphBuilt) TryBuildGraph();
    }

    internal static void TryBuildGraph()
    {
        var all = Room.List;
        if (all == null || all.Count == 0) return;

        roomIds.Clear();
        hasSurfaceRoom = false;
        surfaceRoomY = 0f;
        var list = new List<Room>(all.Count);
        foreach (var r in all)
        {
            if (r == null || r.IsDestroyed || r.Base == null) continue;
            if (roomIds.ContainsKey(r.Base)) continue;
            roomIds[r.Base] = list.Count;
            list.Add(r);
            if (r.Zone == FacilityZone.Surface && !hasSurfaceRoom)
            {
                hasSurfaceRoom = true;
                surfaceRoomY = r.Position.y;
            }
        }
        int n = list.Count;
        if (n == 0) return;

        var liftRooms = new HashSet<RoomIdentifier>();
        try
        {
            foreach (var el in Elevator.List)
            {
                if (el == null) continue;
                foreach (var er in el.Rooms)
                    if (er != null && er.Base != null) liftRooms.Add(er.Base);
            }
        }
        catch { }

        nodes = new RoomNode[n];
        var adj = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            var r = list[i];
            var rn = r.Name;
            bool cp = rn == RoomName.HczCheckpointToEntranceZone ||
                      rn == RoomName.HczCheckpointA || rn == RoomName.HczCheckpointB ||
                      rn == RoomName.LczCheckpointA || rn == RoomName.LczCheckpointB;
            bool longSight = cp || r.Zone == FacilityZone.Surface ||
                             rn == RoomName.EzGateA || rn == RoomName.EzGateB ||
                             rn == RoomName.EzIntercom || rn == RoomName.HczWarhead ||
                             rn == RoomName.HczTestroom || rn == RoomName.HczMicroHID ||
                             r.Shape == RoomShape.Straight;
            nodes[i] = new RoomNode
            {
                Room = r.Base,
                Zone = r.Zone,
                Checkpoint = cp,
                LongSight = longSight,
                Surface = r.Zone == FacilityZone.Surface,
                LiftLanding = liftRooms.Contains(r.Base)
            };
            adj[i] = new List<int>(6);
        }

        for (int i = 0; i < n; i++)
        {
            var connected = list[i].ConnectedRooms;
            if (connected == null) continue;
            foreach (var nb in connected)
            {
#if SL15
                if (nb?.Base == null || !roomIds.TryGetValue(nb.Base, out int j) || j == i) continue;
#else
                if (nb == null || !roomIds.TryGetValue(nb, out int j) || j == i) continue;
#endif
                if (nodes[i].Zone != nodes[j].Zone && !nodes[i].Checkpoint && !nodes[j].Checkpoint) continue;
                if (!adj[i].Contains(j)) adj[i].Add(j);
                if (!adj[j].Contains(i)) adj[j].Add(i);
            }
        }

        walkDist = new byte[n * n];
        for (int i = 0; i < walkDist.Length; i++) walkDist[i] = 255;
        var queue = new int[n];
        for (int src = 0; src < n; src++)
        {
            int row = src * n;
            walkDist[row + src] = 0;
            int head = 0, tail = 0;
            queue[tail++] = src;
            while (head < tail)
            {
                int u = queue[head++];
                byte du = walkDist[row + u];
                if (du >= 12) continue;
                var edges = adj[u];
                for (int k = 0; k < edges.Count; k++)
                {
                    int v = edges[k];
                    if (walkDist[row + v] == 255)
                    {
                        walkDist[row + v] = (byte)(du + 1);
                        queue[tail++] = v;
                    }
                }
            }
        }

        nodeCount = n;
        graphGeneration++;
        graphBuilt = true;
    }

    internal static bool IsSurface(FacilityZone zone, Vector3 pos)
    {
        if (zone == FacilityZone.Surface) return true;
        if (zone != FacilityZone.None) return false;
        // When Room lookup momentarily returns None on Surface (e.g. Gate A bridge y≈300 in 14.2.9),
        // compare against the actual parsed Surface room Y when available, otherwise keep >800f so
        // offline indoor test floors (y=335 with no Surface room) remain classified as indoor.
        if (hasSurfaceRoom && Mathf.Abs(pos.y - surfaceRoomY) <= 45f) return true;
        return pos.y > 800f;
    }

    internal static bool TryResolveRoom(Room room, Vector3 pos, out int roomIndex, out FacilityZone zone)
    {
        if (room != null && !room.IsDestroyed && room.Base != null)
        {
            zone = room.Zone;
            if (graphBuilt && roomIds.TryGetValue(room.Base, out roomIndex)) return true;
        }
        if (Room.TryGetRoomAtPosition(pos, out var found) && found != null && !found.IsDestroyed && found.Base != null)
        {
            zone = found.Zone;
            if (graphBuilt && roomIds.TryGetValue(found.Base, out roomIndex)) return true;
        }
        roomIndex = -1;
        zone = room != null && !room.IsDestroyed ? room.Zone : FacilityZone.None;
        return false;
    }

    internal static bool IsLiftWarm(int roomIndex, float now) =>
        roomIndex >= 0 && liftWarmUntil.TryGetValue(roomIndex, out float until) && now < until;

    // Layered evaluation priority:
    //  1. Explicit native invisibility (SCP-268 / cinema isolation) overrides ALL tiers including 079/Overwatch.
    //  2. Special global tiers (Overwatch Full / SCP-079 Core).
    //  3. Valid eye & hard vertical/outer-distance cutoff.
    //  4. Elevator transition warm-up before cross-floor zone rejection.
    //  5. Conservative room-graph hops (with close-range protection & native visibility safeguard within outer cap).
    internal static VisualTier EvaluateTier(
        ArmorStreamSettings cfg,
        Vector3 suitPos,
        FacilityZone suitZone,
        int suitRoomId,
        bool isAlwaysFull,
        bool isAlwaysCore,
        bool hasEye,
        Vector3 eyePos,
        FacilityZone eyeZone,
        int eyeRoomId,
        bool hasNativeVis,
        bool nativeVisible,
        VisualTier currentApplied,
        float now)
    {
        // 1. Explicit native invisible ALWAYS hides armor (protects SCP-268 stealth & cinema isolation).
        if (hasNativeVis && !nativeVisible) return VisualTier.Hidden;

        // 2. Special roles when not natively hidden.
        if (isAlwaysFull) return VisualTier.Full;
        if (isAlwaysCore) return cfg.EnableLod && cfg.Scp079CoreOnly ? VisualTier.Core : VisualTier.Full;
        if (!hasEye) return VisualTier.Hidden;

        bool currentlyShown = currentApplied != VisualTier.Hidden;
        bool onSurface = IsSurface(suitZone, suitPos);
        float maxDy = currentlyShown
            ? (onSurface ? cfg.SurfaceHideDy : cfg.IndoorHideDy)
            : (onSurface ? cfg.SurfaceShowDy : cfg.IndoorShowDy);
        if (Mathf.Abs(eyePos.y - suitPos.y) > maxDy) return VisualTier.Hidden;

        float distSq = (eyePos - suitPos).sqrMagnitude;
        float outer = currentlyShown
            ? (onSurface ? cfg.SurfaceHideMetres : cfg.IndoorHideMetres)
            : (onSurface ? cfg.SurfaceShowMetres : cfg.IndoorShowMetres);
        // 3. Hard outer distance cap applies uniformly across both relaxed and ordinary rooms.
        if (distSq > outer * outer) return VisualTier.Hidden;

        float fullRadius = currentApplied == VisualTier.Full ? cfg.FullExitMetres : cfg.FullEnterMetres;
        bool warmLift = IsLiftWarm(suitRoomId, now) || IsLiftWarm(eyeRoomId, now);

        // 4. Cross-floor zone culling (bypassed during active elevator sequence warm-up).
        bool crossFloorZones = suitZone != FacilityZone.None && eyeZone != FacilityZone.None &&
                               suitZone != eyeZone &&
                               !((suitZone == FacilityZone.HeavyContainment && eyeZone == FacilityZone.Entrance) ||
                                 (suitZone == FacilityZone.Entrance && eyeZone == FacilityZone.HeavyContainment));
        if (crossFloorZones && !warmLift) return VisualTier.Hidden;

        // 5. Conservative indoor room-graph check (only when both rooms resolved, not on surface, and enabled).
        if (cfg.EnableRoomGraph && !onSurface && graphBuilt && suitRoomId >= 0 && eyeRoomId >= 0 &&
            suitRoomId < nodeCount && eyeRoomId < nodeCount)
        {
            byte hops = walkDist[suitRoomId * nodeCount + eyeRoomId];
            bool relaxed = nodes[suitRoomId].LongSight || nodes[eyeRoomId].LongSight ||
                           nodes[suitRoomId].Checkpoint || nodes[eyeRoomId].Checkpoint || warmLift;

            if (distSq <= fullRadius * fullRadius && (hops <= 2 || (hasNativeVis && nativeVisible) || relaxed))
                return VisualTier.Full;

            if (!relaxed && hops > cfg.OrdinaryRoomHops)
            {
                if (hasNativeVis && nativeVisible)
                    return cfg.EnableLod ? VisualTier.Core : VisualTier.Full;
                return VisualTier.Hidden;
            }

            if (!relaxed && hops == cfg.OrdinaryRoomHops)
            {
                float r3 = currentlyShown ? cfg.OrdinaryRoomHideMetres : cfg.OrdinaryRoomShowMetres;
                if (distSq > r3 * r3)
                {
                    if (hasNativeVis && nativeVisible)
                        return cfg.EnableLod ? VisualTier.Core : VisualTier.Full;
                    return VisualTier.Hidden;
                }
                return cfg.EnableLod ? VisualTier.Core : VisualTier.Full;
            }

            if (!cfg.EnableLod) return VisualTier.Full;
            return distSq <= fullRadius * fullRadius ? VisualTier.Full : VisualTier.Core;
        }

        if (!cfg.EnableLod) return VisualTier.Full;
        return distSq <= fullRadius * fullRadius ? VisualTier.Full : VisualTier.Core;
    }
}
