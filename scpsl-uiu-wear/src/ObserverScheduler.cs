using System;
using System.Collections.Generic;
using Mirror;

// Unified cross-suit observer pump for UIU Wear.
// Enforces BOTH global per-frame cap (MaxOperationsPerFrame) AND cross-suit per-connection caps.
// Priority phases:
//   0. Emergency Hide (1st-person spectating wearer / SCP-268 stealth / cinema isolation):
//      detaches HeldProp + all armor parts child-before-parent in a single tick (0 occlusion lag).
//   1. Reserved Normal Hide (cursor -> 0) with guaranteed >=25% global quota (cannot be starved by upgrades/downgrades).
//   2. True Atomic First-32 Silhouette (only starts from cursor 0 once >=32 parts exist AND >=32 budget remains).
//   3. Core completion (32 -> core) + HeldProp attachment (strictly after silhouette >= 32).
//   4. Close-range Full detail completion (core -> full).
//   5. Reverse downgrade (full -> core) keeping all 13 joints and held prop intact.
internal static class ObserverScheduler
{
    static readonly Dictionary<int, int> connShowOps = new Dictionary<int, int>(64);
    static readonly Dictionary<int, int> connHideOps = new Dictionary<int, int>(64);
    static int suitRotation;
    static int viewerRotation;

    internal static void Reset()
    {
        connShowOps.Clear();
        connHideOps.Clear();
        suitRotation = 0;
        viewerRotation = 0;
    }

    internal static void PumpAll(List<Shell> active, ArmorStreamSettings cfg)
    {
        if (!Shell.CanCullObservers || active.Count == 0) return;

        connShowOps.Clear();
        connHideOps.Clear();

        int globalLimit = cfg.MaxOperationsPerFrame;
        int globalOps = 0;
        int suitCount = active.Count;
        int suitStart = suitRotation % suitCount;
        suitRotation = (suitRotation + 1) % suitCount;
        int vRot = viewerRotation++;

        // Pass 0: Emergency Hide (1st-person spectating wearer, SCP-268 stealth, cinema isolation).
        // Never starved or deferred across multiple ticks.
        for (int si = 0; si < suitCount; si++)
        {
            var rig = active[(suitStart + si) % suitCount];
            if (!rig.Valid || rig.viewers.Count == 0) continue;
            rig.viewerKeys.Clear();
            foreach (var k in rig.viewers.Keys) rig.viewerKeys.Add(k);
            for (int vi = 0; vi < rig.viewerKeys.Count; vi++)
            {
                int cid = rig.viewerKeys[vi];
                if (!rig.viewers.TryGetValue(cid, out var link)) continue;
                if (link.Desired != VisualTier.Hidden || !link.UrgentHide) continue;
                rig.PurgeLinkImmediate(link);
                rig.viewers.Remove(cid);
            }
        }

        // Pass 1: Reserved Normal Hide (guarantees >=25% of globalLimit even when globalLimit == 64).
        int hideReserve = Math.Max(16, globalLimit / 4);
        int normalHideOps = 0;
        for (int si = 0; si < suitCount && normalHideOps < hideReserve && globalOps < globalLimit; si++)
        {
            var rig = active[(suitStart + si) % suitCount];
            if (!rig.Valid || rig.viewers.Count == 0) continue;
            rig.viewerKeys.Clear();
            foreach (var k in rig.viewers.Keys) rig.viewerKeys.Add(k);
            int vn = rig.viewerKeys.Count;
            if (vn == 0) continue;
            int vStart = vRot % vn;

            for (int vi = 0; vi < vn && normalHideOps < hideReserve && globalOps < globalLimit; vi++)
            {
                int cid = rig.viewerKeys[(vStart + vi) % vn];
                if (!rig.viewers.TryGetValue(cid, out var link)) continue;
                if (link.Desired != VisualTier.Hidden) continue;
                var conn = link.Conn;
                if (conn == null || !conn.isReady) { rig.viewers.Remove(cid); continue; }

                connHideOps.TryGetValue(cid, out int usedHide);
                int rem = Math.Min(cfg.MaxHidePerConnection - usedHide, Math.Min(hideReserve - normalHideOps, globalLimit - globalOps));
                if (rem <= 0) continue;

                if (link.PropObserved)
                {
                    rig.DetachPropViewer(conn);
                    link.PropObserved = false;
                    globalOps++;
                    normalHideOps++;
                    usedHide++;
                    rem--;
                }
                if (rem > 0 && link.Cursor > 0)
                {
                    int target = Math.Max(0, link.Cursor - rem);
                    while (link.Cursor > target)
                    {
                        link.Cursor--;
                        rig.HidePartAt(link.Cursor, conn);
                        globalOps++;
                        normalHideOps++;
                        usedHide++;
                    }
                }
                connHideOps[cid] = usedHide;
                if (link.Cursor == 0 && !link.PropObserved)
                    rig.viewers.Remove(cid);
            }
        }

        // Passes 2-4: Show & Upgrade (Pass 2 = Atomic First-32, Pass 3 = Core + HeldProp, Pass 4 = Full).
        for (int pass = 1; pass <= 3; pass++)
        {
            if (globalOps >= globalLimit) break;
            for (int si = 0; si < suitCount && globalOps < globalLimit; si++)
            {
                var rig = active[(suitStart + si) % suitCount];
                if (!rig.Valid || rig.Count == 0 || rig.viewers.Count == 0) continue;
                int avail = rig.Count;
                // True atomic First-32: wait until at least FirstCount (32) parts are built before sending any part to remote viewers.
                if (avail < Shell.FirstCount) continue;

                rig.viewerKeys.Clear();
                foreach (var k in rig.viewers.Keys) rig.viewerKeys.Add(k);
                int vn = rig.viewerKeys.Count;
                if (vn == 0) continue;
                int vStart = vRot % vn;

                for (int vi = 0; vi < vn && globalOps < globalLimit; vi++)
                {
                    int cid = rig.viewerKeys[(vStart + vi) % vn];
                    if (!rig.viewers.TryGetValue(cid, out var link)) continue;
                    var conn = link.Conn;
                    if (conn == null || !conn.isReady) { rig.viewers.Remove(cid); continue; }
                    if (link.Desired == VisualTier.Hidden) continue;

                    int goal = Shell.GoalCount(link.Desired, avail);
                    int firstGoal = Math.Min(Shell.FirstCount, goal);
                    int phaseTarget;
                    if (pass == 1)
                    {
                        if (link.Cursor >= firstGoal) continue;
                        phaseTarget = firstGoal;
                    }
                    else if (pass == 2)
                    {
                        // Never bypass atomic First-32 in Pass 2.
                        if (link.Cursor < firstGoal) continue;
                        int coreGoal = Math.Min(Shell.CoreCount, goal);
                        if (link.Cursor >= coreGoal)
                        {
                            TryAttachProp(rig, link, conn, ref globalOps, globalLimit, cfg);
                            continue;
                        }
                        phaseTarget = coreGoal;
                    }
                    else
                    {
                        // Never bypass atomic First-32 in Pass 3.
                        if (link.Cursor < firstGoal || link.Cursor >= goal) continue;
                        phaseTarget = goal;
                    }

                    int connCap = link.Priority ? cfg.MaxPriorityShowPerConnection : cfg.MaxShowPerConnection;
                    connShowOps.TryGetValue(cid, out int usedConn);
                    int connRem = connCap - usedConn;
                    int globRem = globalLimit - globalOps;
                    int rem = Math.Min(connRem, globRem);
                    if (rem <= 0) continue;

                    int need = phaseTarget - link.Cursor;
                    // Strict atomic First-32 start: only begin from 0 when the full 32-part silhouette fits this tick.
                    if (pass == 1 && link.Cursor == 0 && rem < need) continue;

                    int slice = pass == 1 ? Math.Min(need, rem) : Math.Min(need, Math.Min(rem, Math.Max(16, connCap / 2)));
                    int end = link.Cursor + slice;
                    while (link.Cursor < end)
                    {
                        if (!rig.ShowPartAt(link.Cursor, conn)) break;
                        link.Cursor++;
                        globalOps++;
                        usedConn++;
                    }
                    connShowOps[cid] = usedConn;
                    UpdateAppliedTier(link, avail);
                    // Attach HeldProp only after atomic silhouette (FirstCount = 32) is complete.
                    if (link.Cursor >= Shell.FirstCount)
                        TryAttachProp(rig, link, conn, ref globalOps, globalLimit, cfg);
                }
            }
        }

        // Pass 5: Reverse downgrade (Full -> Core), retaining all 13 joints and held prop.
        for (int si = 0; si < suitCount && globalOps < globalLimit; si++)
        {
            var rig = active[(suitStart + si) % suitCount];
            if (!rig.Valid || rig.viewers.Count == 0) continue;
            int avail = rig.Count;
            rig.viewerKeys.Clear();
            foreach (var k in rig.viewers.Keys) rig.viewerKeys.Add(k);
            for (int vi = 0; vi < rig.viewerKeys.Count && globalOps < globalLimit; vi++)
            {
                int cid = rig.viewerKeys[vi];
                if (!rig.viewers.TryGetValue(cid, out var link)) continue;
                if (link.Desired != VisualTier.Core) continue;
                int goal = Shell.GoalCount(VisualTier.Core, avail);
                if (link.Cursor <= goal) continue;
                var conn = link.Conn;
                if (conn == null || !conn.isReady) { rig.viewers.Remove(cid); continue; }

                connHideOps.TryGetValue(cid, out int usedHide);
                int rem = Math.Min(cfg.MaxHidePerConnection - usedHide, globalLimit - globalOps);
                if (rem <= 0) continue;
                int target = Math.Max(goal, link.Cursor - rem);
                while (link.Cursor > target)
                {
                    link.Cursor--;
                    rig.HidePartAt(link.Cursor, conn);
                    globalOps++;
                    usedHide++;
                }
                connHideOps[cid] = usedHide;
                UpdateAppliedTier(link, avail);
            }
        }

        // Pass 6: Use any leftover budget on remaining normal hides so departures clear briskly.
        for (int si = 0; si < suitCount && globalOps < globalLimit; si++)
        {
            var rig = active[(suitStart + si) % suitCount];
            if (!rig.Valid || rig.viewers.Count == 0) continue;
            rig.viewerKeys.Clear();
            foreach (var k in rig.viewers.Keys) rig.viewerKeys.Add(k);
            for (int vi = 0; vi < rig.viewerKeys.Count && globalOps < globalLimit; vi++)
            {
                int cid = rig.viewerKeys[vi];
                if (!rig.viewers.TryGetValue(cid, out var link)) continue;
                if (link.Desired != VisualTier.Hidden) continue;
                var conn = link.Conn;
                if (conn == null || !conn.isReady) { rig.viewers.Remove(cid); continue; }

                connHideOps.TryGetValue(cid, out int usedHide);
                int rem = Math.Min(cfg.MaxHidePerConnection - usedHide, globalLimit - globalOps);
                if (rem <= 0) continue;
                if (link.PropObserved)
                {
                    rig.DetachPropViewer(conn);
                    link.PropObserved = false;
                    globalOps++; usedHide++; rem--;
                }
                if (rem > 0 && link.Cursor > 0)
                {
                    int target = Math.Max(0, link.Cursor - rem);
                    while (link.Cursor > target)
                    {
                        link.Cursor--;
                        rig.HidePartAt(link.Cursor, conn);
                        globalOps++; usedHide++;
                    }
                }
                connHideOps[cid] = usedHide;
                if (link.Cursor == 0 && !link.PropObserved)
                    rig.viewers.Remove(cid);
            }
        }
    }

    static void TryAttachProp(Shell rig, Shell.ViewerLink link, NetworkConnectionToClient conn,
        ref int globalOps, int globalLimit, ArmorStreamSettings cfg)
    {
        if (link.Cursor < Shell.FirstCount || link.Desired == VisualTier.Hidden) return;
        int gen = rig.PropGeneration;
        if (!rig.PropVisible) { link.PropObserved = false; return; }
        if (link.PropObserved && link.PropGeneration == gen) return;
        if (globalOps >= globalLimit) return;
        int cid = conn.connectionId;
        int connCap = link.Priority ? cfg.MaxPriorityShowPerConnection : cfg.MaxShowPerConnection;
        connShowOps.TryGetValue(cid, out int usedConn);
        if (usedConn >= connCap) return;
        if (rig.AttachPropViewer(conn))
        {
            link.PropObserved = true;
            link.PropGeneration = gen;
            globalOps++;
            connShowOps[cid] = usedConn + 1;
        }
    }

    static void UpdateAppliedTier(Shell.ViewerLink link, int avail)
    {
        if (link.Cursor >= Math.Min(Shell.Budget, avail) && avail == Shell.Budget)
            link.Applied = VisualTier.Full;
        else if (link.Cursor >= Math.Min(Shell.CoreCount, avail) && avail >= Shell.CoreCount)
            link.Applied = VisualTier.Core;
        else if (link.Cursor == 0)
            link.Applied = VisualTier.Hidden;
    }
}
