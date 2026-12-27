using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using CommandSystem;
using LabApi.Features.Wrappers;
using MapGeneration;
using Mirror;
using PlayerRoles;
using UnityEngine;

// Per-observer two-tier LOD & room-graph visibility culling for UIU Wear.
// All AdminToys and decorative held pickups spawn with Visibility.ForceHidden so stock
// CustomInterestManagement never broadcasts to far/cross-zone players or the wearer.
// Remote additions and removals are executed solely by ObserverScheduler under unified budgets,
// with Pass-0 immediate hide for 1st-person spectating / SCP-268 / cinema isolation and
// periodic Mirror observer reconciliation to prevent desync with native Fade=255.
internal sealed partial class Shell
{
    internal static ArmorStreamSettings StreamConfig = new ArmorStreamSettings();

    internal sealed class ViewerLink
    {
        internal NetworkConnectionToClient Conn;
        internal Player Viewer;
        internal int Session;
        internal int Cursor;
        internal VisualTier Desired;
        internal VisualTier Applied;
        internal float DowngradeAt;
        internal float HideAt;
        internal float LastValidEyeAt;
        internal uint TargetNetId;
        internal bool Priority;
        internal bool UrgentHide;
        internal bool PropObserved;
        internal int PropGeneration;
    }

    internal struct ViewerSnap
    {
        internal Player Player;
        internal NetworkConnectionToClient Conn;
        internal int Cid;
        internal bool AlwaysFull;
        internal bool AlwaysCore;
        internal bool Priority;
        internal bool HasEye;
        internal bool IsSpectator;
        internal Player EyePlayer;
        internal Vector3 EyePos;
        internal FacilityZone EyeZone;
        internal int EyeRoomId;
        internal uint TargetNetId;
    }

    internal readonly Dictionary<int, ViewerLink> viewers = new Dictionary<int, ViewerLink>(48);
    internal readonly List<int> viewerKeys = new List<int>(48);
    static readonly HashSet<int> viewerScratch = new HashSet<int>(64);
    static int nextViewerSession;

    internal bool HasCloseViewer { get; private set; }
    internal bool HasAnyRecipient { get; private set; }

    internal int ActiveViewers
    {
        get
        {
            int n = 0;
            foreach (var v in viewers.Values) if (v.Desired != VisualTier.Hidden && v.Cursor > 0) n++;
            return n;
        }
    }

    internal int FullViewers
    {
        get
        {
            int n = 0;
            foreach (var v in viewers.Values) if (v.Desired == VisualTier.Full && v.Cursor >= Budget) n++;
            return n;
        }
    }

    internal int CoreViewers
    {
        get
        {
            int n = 0;
            foreach (var v in viewers.Values) if (v.Desired == VisualTier.Core && v.Cursor >= CoreCount) n++;
            return n;
        }
    }

    internal int ObserverPartCount(Player viewer)
    {
        if (viewer == null || viewer.IsDestroyed || !(viewer.Connection is NetworkConnectionToClient c)) return 0;
        int n = 0;
        for (int i = 0; i < parts.Count; i++)
            if (!parts[i].IsDestroyed && parts[i].Base.netIdentity.observers.ContainsKey(c.connectionId)) n++;
        return n;
    }

    internal static int GoalCount(VisualTier tier, int availableParts)
    {
        int target = tier == VisualTier.Full ? Budget : tier == VisualTier.Core ? CoreCount : 0;
        return Math.Min(target, availableParts);
    }

    static readonly Action<NetworkIdentity, NetworkConnectionToClient> AddObserverFn = BindAddObserver();
    internal static bool CanCullObservers => AddObserverFn != null;

    static Action<NetworkIdentity, NetworkConnectionToClient> BindAddObserver()
    {
        var m = typeof(NetworkIdentity).GetMethod("AddObserver",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(NetworkConnectionToClient) }, null);
        if (m == null) return null;
        return (Action<NetworkIdentity, NetworkConnectionToClient>)Delegate.CreateDelegate(
            typeof(Action<NetworkIdentity, NetworkConnectionToClient>), m);
    }

    internal static bool AddSingle(NetworkIdentity id, NetworkConnectionToClient c)
    {
        if (AddObserverFn == null || id == null || id.netId == 0 || c == null || !c.isReady) return false;
        AddObserverFn(id, c);
        return id.observers.ContainsKey(c.connectionId);
    }

    internal static void RemoveSingle(NetworkIdentity id, NetworkConnectionToClient c)
    {
        if (id == null || c == null) return;
        bool removedObs = id.observers.Remove(c.connectionId);
        bool removedConn = c.observing != null && c.observing.Remove(id);
        if ((removedObs || removedConn) && c.isReady && id.netId != 0)
            c.Send(new ObjectHideMessage { netId = id.netId });
    }

    void ExposeNewPart(AdminToy x, int index)
    {
        if (!CanCullObservers) { HideFromSelf(x); return; }
        var id = x.Base.netIdentity;
        var local = NetworkServer.localConnection;
        if (local != null && local.isReady) AddObserverFn(id, local);
    }

    static bool IsBidirectionallyObserved(NetworkIdentity id, NetworkConnectionToClient conn) =>
        id != null && id.netId != 0 && conn != null &&
        id.observers.ContainsKey(conn.connectionId) &&
        conn.observing != null && conn.observing.Contains(id);

    // Full bidirectional reconciliation across all 13 joints, tier boundaries, and held prop
    // (guards against SetClientNotReady / AOI rebuild / one-sided Mirror observer drift).
    static readonly int[] BoundaryProbes = { JointCount, FirstCount - 1, CoreCount - 1, Budget - 1 };
    internal void ReconcileObservers()
    {
        if (!CanCullObservers || parts.Count == 0) return;

        foreach (var link in viewers.Values)
        {
            if (link.Conn == null || !link.Conn.isReady || link.Desired == VisualTier.Hidden || link.Cursor == 0) continue;
            var conn = link.Conn;
            int earliestMissing = -1;

            // 1. Verify ALL 13 skeletal joints (0..JointCount-1) bidirectionally (detect only; never mutate out-of-order inline).
            int jointLimit = Math.Min(link.Cursor, Math.Min(JointCount, parts.Count));
            for (int j = 0; j < jointLimit; j++)
            {
                var pt = parts[j];
                if (pt == null || pt.IsDestroyed) continue;
                var id = pt.Base.netIdentity;
                if (!IsBidirectionallyObserved(id, conn))
                {
                    earliestMissing = j;
                    break;
                }
            }

            // 2. Verify key tier boundary parts (First-32 silhouette start/end, Core end, Full end).
            if (earliestMissing < 0)
            {
                var probes = BoundaryProbes;
                for (int pi = 0; pi < probes.Length; pi++)
                {
                    int idx = probes[pi];
                    if (idx >= link.Cursor || idx >= parts.Count) continue;
                    var pt = parts[idx];
                    if (pt == null || pt.IsDestroyed) continue;
                    var id = pt.Base.netIdentity;
                    if (!IsBidirectionallyObserved(id, conn))
                    {
                        earliestMissing = idx;
                        break;
                    }
                }
            }

            if (earliestMissing >= 0)
            {
                // Detach held prop FIRST if rewinding below the atomic First-32 silhouette so no floating weapon remains.
                if (earliestMissing < FirstCount && link.PropObserved)
                {
                    DetachPropViewer(conn);
                    link.PropObserved = false;
                }
                // Scrub from tail down to earliestMissing strictly in child-before-parent order (independent bidirectional removal).
                int end = Math.Min(link.Cursor, parts.Count);
                for (int k = end - 1; k >= earliestMissing; k--)
                {
                    if (parts[k] != null && !parts[k].IsDestroyed)
                        RemoveSingle(parts[k].Base.netIdentity, conn);
                }
                link.Cursor = earliestMissing;
                link.Applied = VisualTier.Hidden;
                link.Priority = true;
                awake = true;
            }

            // 3. Reconcile active held weapon prop bidirectionally.
            if (link.PropObserved && props != null && props.Visible && !props.IsObservedBy(conn))
            {
                DetachPropViewer(conn);
                link.PropObserved = false;
                link.Priority = true;
                awake = true;
            }
        }
    }

    internal void RefreshViewers(float now, List<ViewerSnap> snaps)
    {
        if (!CanCullObservers)
        {
            HasAnyRecipient = snaps.Count > 0;
            HasCloseViewer = snaps.Count > 0;
            return;
        }

        var cfg = StreamConfig;
        Vector3 suitPos = player.Position;
        FacilityVisibility.TryResolveRoom(player.Room, suitPos, out int suitRoomId, out FacilityZone suitZone);
        var wearerConn = player.Connection as NetworkConnectionToClient;
        bool wearerInCinema = FacilityVisibility.IsPlayerInCinema(player);

        viewerScratch.Clear();
        bool anyClose = false;
        bool anyRecip = false;
        // Align close-motion protection with Stream.cs band=1 threshold (6.7m enter / 7.5m exit hysteresis),
        // so medium-range 8-18m viewers retain full visual fidelity without forcing premature band=1 writes.
        float closeProtectSq = HasCloseViewer ? 56.25f : 44.89f;

        for (int i = 0; i < snaps.Count; i++)
        {
            var s = snaps[i];
            if (s.Player == player) continue;
            int cid = s.Cid;
            viewerScratch.Add(cid);

            bool existed = viewers.TryGetValue(cid, out var link);
            if (existed && (!ReferenceEquals(link.Conn, s.Conn) || link.Viewer != s.Player))
            {
                PurgeLinkImmediate(link);
                viewers.Remove(cid);
                existed = false;
                link = null;
            }

            // Spectating the UIU wearer directly puts spectator/Overwatch in 1st-person view:
            // bypass ALL grace timers and trigger Pass-0 immediate hide so helmet never blocks screen.
            bool spectatingWearer = s.IsSpectator && s.EyePlayer == player;
            bool viewerInCinema = wearerInCinema || FacilityVisibility.IsPlayerInCinema(s.Player);
            bool hasEye = s.HasEye && !spectatingWearer && !viewerInCinema;

            bool nativeVis = false;
            bool hasNative = wearerConn != null && FacilityVisibility.TryGetNativeVisibility(s.Player, s.Conn, player, wearerConn, now, out nativeVis);
            if (viewerInCinema) { hasNative = true; nativeVis = false; }

            // Explicit native invisibility (SCP-268 / cinema isolation) ALWAYS takes precedence over spectator-switch grace.
            bool explicitNativeHide = hasNative && !nativeVis;

            // Spectator target switch grace (0.35s) ONLY applies when target is transiently null AND not hidden natively.
            if (!spectatingWearer && !viewerInCinema && !explicitNativeHide && !s.AlwaysFull && !s.AlwaysCore &&
                s.IsSpectator && !hasEye && existed &&
                link.Desired != VisualTier.Hidden && now - link.LastValidEyeAt <= 0.35f)
            {
                anyRecip = true;
                continue;
            }

            VisualTier current = existed ? link.Desired : VisualTier.Hidden;

            VisualTier eval = spectatingWearer
                ? VisualTier.Hidden
                : FacilityVisibility.EvaluateTier(
                    cfg, suitPos, suitZone, suitRoomId,
                    s.AlwaysFull, s.AlwaysCore,
                    hasEye, s.EyePos, s.EyeZone, s.EyeRoomId,
                    hasNative, nativeVis,
                    current, now);

            if (eval != VisualTier.Hidden)
            {
                anyRecip = true;
                if (hasEye && (s.EyePos - suitPos).sqrMagnitude <= closeProtectSq) anyClose = true;
            }

            if (!existed)
            {
                if (eval == VisualTier.Hidden) continue;
                viewers[cid] = new ViewerLink
                {
                    Conn = s.Conn,
                    Viewer = s.Player,
                    Session = ++nextViewerSession,
                    Cursor = 0,
                    Desired = eval,
                    Applied = VisualTier.Hidden,
                    Priority = s.Priority,
                    UrgentHide = false,
                    LastValidEyeAt = hasEye ? now : 0f,
                    TargetNetId = s.TargetNetId
                };
                continue;
            }

            link.Priority = s.Priority;
            if (hasEye) link.LastValidEyeAt = now;
            if (link.TargetNetId != s.TargetNetId)
            {
                link.TargetNetId = s.TargetNetId;
                link.Priority = true;
            }

            if (eval > link.Desired)
            {
                bool wasHidden = link.Desired == VisualTier.Hidden;
                link.Desired = eval;
                link.UrgentHide = false;
                link.DowngradeAt = 0f;
                link.HideAt = 0f;
                if (wasHidden) awake = true;
            }
            else if (eval == link.Desired)
            {
                if (eval != VisualTier.Hidden) link.UrgentHide = false;
                link.DowngradeAt = 0f;
                link.HideAt = 0f;
            }
            else if (eval == VisualTier.Core && link.Desired == VisualTier.Full)
            {
                link.HideAt = 0f;
                link.UrgentHide = false;
                if (link.DowngradeAt <= 0f) link.DowngradeAt = now + cfg.DowngradeSeconds;
                else if (now >= link.DowngradeAt)
                {
                    link.Desired = VisualTier.Core;
                    link.DowngradeAt = 0f;
                }
            }
            else if (eval == VisualTier.Hidden && link.Desired != VisualTier.Hidden)
            {
                bool immediateHide = spectatingWearer || viewerInCinema || (hasNative && !nativeVis);
                if (immediateHide)
                {
                    link.Desired = VisualTier.Hidden;
                    link.UrgentHide = true;
                    link.HideAt = 0f;
                    link.DowngradeAt = 0f;
                }
                else
                {
                    if (link.HideAt <= 0f) link.HideAt = now + cfg.HideSeconds;
                    else if (now >= link.HideAt)
                    {
                        link.Desired = VisualTier.Hidden;
                        link.UrgentHide = false;
                        link.HideAt = 0f;
                        link.DowngradeAt = 0f;
                    }
                    else
                    {
                        anyRecip = true;
                    }
                }
            }
        }

        // Remove disconnected or vanished viewers immediately.
        viewerKeys.Clear();
        foreach (var k in viewers.Keys) if (!viewerScratch.Contains(k)) viewerKeys.Add(k);
        for (int i = 0; i < viewerKeys.Count; i++)
        {
            int cid = viewerKeys[i];
            if (viewers.TryGetValue(cid, out var link))
            {
                PurgeLinkImmediate(link);
                viewers.Remove(cid);
            }
        }

        HasCloseViewer = anyClose;
        HasAnyRecipient = anyRecip || ActiveViewers > 0;
    }

    internal void PurgeLinkImmediate(ViewerLink link)
    {
        if (link == null || link.Conn == null) return;
        if (link.PropObserved)
        {
            props?.RemoveViewer(link.Conn);
            link.PropObserved = false;
        }
        int end = Math.Min(link.Cursor, parts.Count);
        for (int j = end - 1; j >= 0; j--)
        {
            if (!parts[j].IsDestroyed) RemoveSingle(parts[j].Base.netIdentity, link.Conn);
        }
        link.Cursor = 0;
        link.Applied = VisualTier.Hidden;
        link.UrgentHide = false;
    }

    internal bool RepairViewer(Player viewer)
    {
        if (viewer == null || viewer.IsDestroyed || !(viewer.Connection is NetworkConnectionToClient c)) return false;
        if (viewers.TryGetValue(c.connectionId, out var link))
        {
            PurgeLinkImmediate(link);
            viewers.Remove(c.connectionId);
            FacilityVisibility.MarkDirty();
            awake = true;
            return true;
        }
        FacilityVisibility.MarkDirty();
        return false;
    }

    internal void SyncPropViewers(Pickup pickup)
    {
        if (!CanCullObservers || pickup == null || pickup.IsDestroyed) return;
        var id = pickup.NetworkIdentity;
        var local = NetworkServer.localConnection;
        if (local != null && local.isReady) AddObserverFn(id, local);
        int gen = props?.Generation ?? 0;
        foreach (var link in viewers.Values)
        {
            link.PropObserved = false;
            link.PropGeneration = gen;
        }
    }

    internal void DetachPropForAll()
    {
        foreach (var link in viewers.Values) link.PropObserved = false;
    }

    internal void InspectSummary(StringBuilder sb)
    {
        int full = 0, core = 0, hidden = 0, pending = 0;
        foreach (var v in viewers.Values)
        {
            if (v.Desired == VisualTier.Full) full++;
            else if (v.Desired == VisualTier.Core) core++;
            else hidden++;
            int goal = GoalCount(v.Desired, parts.Count);
            if (v.Cursor != goal) pending++;
        }
        sb.Append($"kit0{Kit}({player.Nickname}): parts={parts.Count}/{Budget} full={full} core={core} hiding={hidden} pending={pending} close={HasCloseViewer} recip={HasAnyRecipient}");
    }
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class UiuLodCommand : ICommand
{
    public string Command => "uiulod";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "uiulod status | inspect <id> | repair <id>";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        response = Description;
        if (UiuWear.Live == null) { response = "UiuWear inactive."; return false; }
        if (!(sender is CommandSender op) || (!op.FullPermissions && (op.Permissions & (ulong)PlayerPermissions.PlayersManagement) == 0))
        {
            response = "PlayersManagement required.";
            return false;
        }
        if (args.Count < 1) return false;
        string sub = args.Array[args.Offset].ToLowerInvariant();
        if (sub == "status")
        {
            response = UiuWear.Live.LodStatus();
            return true;
        }
        if (args.Count < 2 || !int.TryParse(args.Array[args.Offset + 1], out int id)) return false;
        var target = Player.Get(id);
        if (target == null || target.IsDestroyed) { response = "Player not found."; return false; }
        if (sub == "inspect")
        {
            response = UiuWear.Live.InspectViewer(target);
            return true;
        }
        if (sub == "repair")
        {
            int n = UiuWear.Live.RepairViewer(target);
            response = $"Queued viewer repair across {n} suit(s).";
            return true;
        }
        return false;
    }
}
