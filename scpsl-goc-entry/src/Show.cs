using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using Mirror;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Human = LabApi.Features.Wrappers.Player;
using Match = LabApi.Features.Wrappers.Round;

public sealed partial class GocLive
{
    sealed class Seat
    {
        public Human player;
        public NetworkConnectionToClient connection;
        public uint hubNetId;
        public int sessionGen;
        public int seat, slotNumber, writes, hints;
        public RoleTypeId originalRole;
        public RoleTypeId stagedRole;
        public int stagedLifeId;
        public Vector3 originalPosition;
        public Vector2 originalLook;
        public Vector3 gravity;
        public float offset;
        public bool god, armed, roleStaged, pendingRoleCheck, released, left;
    }

    readonly List<Seat> seats = new List<Seat>();
    readonly HashSet<Human> audience = new HashSet<Human>();
    bool ready, busy, startingSession, stagingRoleChange;
    int mapGeneration, sessionGeneration;
    CoroutineHandle runHandle;
    int lastViewers, lastCreated, lastPrivateSpawns, lastObserverAdds, lastDetaches;

    bool activeIsRaid;
    long activeRaidId;
    int activeRaidGen;
    Vector3[] activeLandingPoints;
    Action<int, long, int, Human[], string> activeRaidCallback;

    bool Present(Human p) => active && p != null && !p.IsDestroyed && Human.List.Contains(p) && !p.IsHost && !p.IsNpc && !p.IsDummy && p.IsReady && p.ConnectionToClient != null && p.ConnectionToClient.isReady;

    bool CanTakeoverForManual(Human p) =>
        Present(p) && (evidence.IsLab
            ? (p.Role == RoleTypeId.Spectator || (p.IsAlive && p.RoleBase is IFpcRole && p.Role != RoleTypeId.Overwatch && p.Role != RoleTypeId.Filmmaker))
            : (p.Role == RoleTypeId.Spectator || p.Role == RoleTypeId.Tutorial));

    sealed class PendingRestore
    {
        public Human player;
        public RoleTypeId originalRole, stagedRole;
        public int stagedLifeId;
        public Vector3 position, gravity;
        public Vector2 look;
        public bool god, armed, roleStaged;
        public float expires;
    }
    readonly List<PendingRestore> pendingRestores = new List<PendingRestore>();

    void EnqueueRestore(Seat s, Human p)
    {
        if (p == null || p.IsDestroyed || (!s.armed && !s.roleStaged)) return;
        pendingRestores.Add(new PendingRestore
        {
            player = p, originalRole = s.originalRole, stagedRole = s.stagedRole, stagedLifeId = s.stagedLifeId,
            position = s.originalPosition, look = s.originalLook, gravity = s.gravity, god = s.god,
            armed = s.armed, roleStaged = s.roleStaged, expires = Time.realtimeSinceStartup + 30f
        });
        Note($"Seat {s.seat} queued for restore (not ready)");
    }

    internal void DrainPendingRestores()
    {
        for (int i = pendingRestores.Count - 1; i >= 0; i--)
        {
            var r = pendingRestores[i];
            var p = r.player;
            if (p == null || p.IsDestroyed || !Human.List.Contains(p)) { pendingRestores.RemoveAt(i); continue; }
            if (p.Role != r.stagedRole || p.LifeId != r.stagedLifeId) { pendingRestores.RemoveAt(i); continue; }
            if (Time.realtimeSinceStartup > r.expires)
            {
                Note($"WARN Pending restore expired after 30s TTL (role={p.Role}, life={p.LifeId})");
                pendingRestores.RemoveAt(i);
                continue;
            }
            var conn = p.ConnectionToClient;
            if (!p.IsReady || conn == null || !conn.isReady) continue;
            bool ok = false;
            try
            {
                if (r.roleStaged)
                {
                    stagingRoleChange = true;
                    try { p.SetRole(r.originalRole, RoleChangeReason.None, RoleSpawnFlags.None); }
                    finally { stagingRoleChange = false; }
                    ok = p.Role != r.stagedRole || p.LifeId != r.stagedLifeId;
                }
                else if (r.armed)
                {
                    p.Position = r.position;
                    p.LookRotation = r.look;
                    ok = true;
                }
                else ok = true;
                if (ok && r.armed) { p.Gravity = r.gravity; p.IsGodModeEnabled = r.god; p.SendHint("", .01f); }
            }
            catch (Exception ex) { Note("Pending restore retry issue: " + ex.Message); }
            if (ok)
            {
                pendingRestores.RemoveAt(i);
                Note("Pending restore applied");
            }
        }
    }

    partial void Hook()
    {
        PlayerEvents.Left += Left;
        PlayerEvents.ChangingRole += OnChangingRole;
        PlayerEvents.ChangedRole += OnChangedRole;
        PlayerEvents.Dying += OnDying;
        PlayerEvents.Death += OnDeath;
        PlayerEvents.ValidatedVisibility += Visibility;
        PlayerEvents.DroppingItem += BlockActionDuringCinema;
        PlayerEvents.PickingUpItem += BlockActionDuringCinema;
        PlayerEvents.ThrowingItem += BlockActionDuringCinema;
        PlayerEvents.InteractingDoor += BlockDoorDuringCinema;
        PlayerEvents.InteractingElevator += BlockElevatorDuringCinema;
        PlayerEvents.ChangingItem += BlockActionDuringCinema;
        PlayerEvents.ShootingWeapon += BlockActionDuringCinema;
        PlayerEvents.UsingItem += BlockActionDuringCinema;
        PlayerEvents.Hurting += BlockHurtDuringCinema;
        ServerEvents.RoundStarted += RoundStart;
        ServerEvents.RoundEnded += OnRoundEnded;
        ServerEvents.RoundRestarted += OnRoundRestarted;
    }

    partial void Unhook()
    {
        PlayerEvents.Left -= Left;
        PlayerEvents.ChangingRole -= OnChangingRole;
        PlayerEvents.ChangedRole -= OnChangedRole;
        PlayerEvents.Dying -= OnDying;
        PlayerEvents.Death -= OnDeath;
        PlayerEvents.ValidatedVisibility -= Visibility;
        PlayerEvents.DroppingItem -= BlockActionDuringCinema;
        PlayerEvents.PickingUpItem -= BlockActionDuringCinema;
        PlayerEvents.ThrowingItem -= BlockActionDuringCinema;
        PlayerEvents.InteractingDoor -= BlockDoorDuringCinema;
        PlayerEvents.InteractingElevator -= BlockElevatorDuringCinema;
        PlayerEvents.ChangingItem -= BlockActionDuringCinema;
        PlayerEvents.ShootingWeapon -= BlockActionDuringCinema;
        PlayerEvents.UsingItem -= BlockActionDuringCinema;
        PlayerEvents.Hurting -= BlockHurtDuringCinema;
        ServerEvents.RoundStarted -= RoundStart;
        ServerEvents.RoundEnded -= OnRoundEnded;
        ServerEvents.RoundRestarted -= OnRoundRestarted;
        mapGeneration++;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        ready = false;
        Finish(aborted: true, abortReason: "disable");
        ReleaseAllOwnLeases();
    }

    void Visibility(PlayerValidatedVisibilityEventArgs e)
    {
        if (!busy || e.Player == e.Target) return;
        if (audience.Contains(e.Player) || audience.Contains(e.Target)) e.IsVisible = false;
    }

    void BlockActionDuringCinema(PlayerDroppingItemEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockActionDuringCinema(PlayerPickingUpItemEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockActionDuringCinema(PlayerThrowingItemEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockDoorDuringCinema(PlayerInteractingDoorEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockElevatorDuringCinema(PlayerInteractingElevatorEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockActionDuringCinema(PlayerChangingItemEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockActionDuringCinema(PlayerShootingWeaponEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockActionDuringCinema(PlayerUsingItemEventArgs ev) { if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false; }
    void BlockHurtDuringCinema(PlayerHurtingEventArgs ev)
    {
        if (!busy) return;
        if ((ev.Player != null && audience.Contains(ev.Player)) || (ev.Attacker != null && audience.Contains(ev.Attacker))) ev.IsAllowed = false;
    }

    partial void OnMap()
    {
        mapGeneration++;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        ready = false;
        Finish(aborted: true, abortReason: "map-reset");
        var hits = Physics.RaycastAll(deck + P(0, 145, 0), Vector3.down, 155, -1, QueryTriggerInteraction.Ignore);
        if (!hits.Any(h => (h.point - deck).sqrMagnitude < .01f)) throw new Exception("Missing Gate A bridge");
        ready = true;
        if (evidence.IsLab) Timing.RunCoroutine(Control(mapGeneration));
        Note("READY at local port " + Server.Port);
    }

    IEnumerator<float> Control(int mapId)
    {
        while (active && mapGeneration == mapId && evidence.IsLab)
        {
            if (pendingRestores.Count > 0) DrainPendingRestores();
            if (evidence.TryConsumeReplay(out string request))
            {
                if (busy) Note("Already playing");
                else if (request == "half" || request == "once") BeginLab(request == "half");
            }
            yield return Timing.WaitForSeconds(.11f);
        }
    }

    void ReleaseSeat(Seat s, bool restoreTransform, bool restoreStagedRole, bool detachPrivate, string why)
    {
        if (s == null || s.released) return;
        s.released = true;
        s.left = true;
        var p = s.player;
        audience.Remove(p);
        ReleasePlayerLease(s.hubNetId);
        if (detachPrivate) DetachViewerFromOwnedToys(s.connection ?? p?.ConnectionToClient);

        if (p == null || p.IsDestroyed) return;
        var liveConn = p.ConnectionToClient;
        if (!p.IsReady || liveConn == null || !liveConn.isReady)
        {
            if (restoreStagedRole || restoreTransform) EnqueueRestore(s, p);
            return;
        }
        bool sameLife = p.Role == s.stagedRole && p.LifeId == s.stagedLifeId;
        try
        {
            if (restoreStagedRole && s.roleStaged && sameLife)
            {
                stagingRoleChange = true;
                try { p.SetRole(s.originalRole, RoleChangeReason.None, RoleSpawnFlags.None); }
                finally { stagingRoleChange = false; }
                if (p.Role == s.stagedRole && p.LifeId == s.stagedLifeId) EnqueueRestore(s, p);
            }
            else if (restoreTransform && s.armed && sameLife)
            {
                p.Position = s.originalPosition;
                p.LookRotation = s.originalLook;
            }
            if (s.armed) p.SendHint("", .01f);
        }
        catch (Exception ex)
        {
            Note("Seat restore issue: " + ex.Message);
            if ((restoreStagedRole || restoreTransform) && p.Role == s.stagedRole && p.LifeId == s.stagedLifeId)
                EnqueueRestore(s, p);
        }
        finally
        {
            if (s.armed) { try { if (p.IsReady) { p.Gravity = s.gravity; p.IsGodModeEnabled = s.god; } } catch { } }
        }
        if (!string.IsNullOrEmpty(why)) Note($"Seat {s.seat} released ({why})");
    }

    void Left(PlayerLeftEventArgs ev)
    {
        if (ev.Player == null || !audience.Remove(ev.Player)) return;
        EndPacing("left");
        foreach (var s in seats) if (s.player == ev.Player) { ReleasePlayerLease(s.hubNetId); s.left = true; s.released = true; Note("Viewer left " + s.seat); }
    }

    void OnChangingRole(PlayerChangingRoleEventArgs ev)
    {
        if (stagingRoleChange || !busy || ev.Player == null || !audience.Contains(ev.Player)) return;
        foreach (var s in seats) if (s.player == ev.Player && !s.released) s.pendingRoleCheck = true;
    }

    void OnChangedRole(PlayerChangedRoleEventArgs ev)
    {
        if (stagingRoleChange || !busy || ev.Player == null || !audience.Contains(ev.Player)) return;
        var p = ev.Player;
        EndPacing("role-change");
        foreach (var s in seats)
            if (s.player == p && !s.released && (p.Role != s.stagedRole || p.LifeId != s.stagedLifeId))
                ReleaseSeat(s, restoreTransform: false, restoreStagedRole: false, detachPrivate: true, why: "role-change");
    }

    void OnDying(PlayerDyingEventArgs ev) { if (busy && ev.Player != null && audience.Contains(ev.Player)) ev.IsAllowed = false; }

    void OnDeath(PlayerDeathEventArgs ev)
    {
        if (!busy || ev.Player == null || !audience.Contains(ev.Player)) return;
        EndPacing("death");
        foreach (var s in seats)
            if (s.player == ev.Player && !s.released)
                ReleaseSeat(s, restoreTransform: false, restoreStagedRole: false, detachPrivate: true, why: "death");
    }

    void RoundStart()
    {
        if (!ready) return;
        if (evidence.IsLab && (Config == null || Config.LockRoundInLabMode))
        {
            Match.IsLocked = true;
            Match.KeepRoundOnOne = true;
        }
    }

    void OnRoundEnded(RoundEndedEventArgs _)
    {
        if (!evidence.IsLab && busy) { sessionGeneration++; Timing.KillCoroutines(runHandle); Finish(aborted: true, abortReason: "round-ended"); }
    }

    void OnRoundRestarted()
    {
        mapGeneration++; sessionGeneration++; Timing.KillCoroutines(runHandle); ready = false; Finish(aborted: true, abortReason: "round-restarted");
    }

    internal string StatusSummary()
    {
        return $"GocLive 2.0 | mode={(evidence.IsLab ? "Lab" : "Production")} | ready={ready} | busy={busy} | viewers={audience.Count} | " +
               $"private={(UsePrivatePublishing && observerHooksReady)} | gocBridge={IsBridgeRegistered()} | " +
               $"last=(viewers={lastViewers}, created={lastCreated}, privSpawns={lastPrivateSpawns}, obsAdds={lastObserverAdds}, detaches={lastDetaches})";
    }

    internal bool StopShow(string reason)
    {
        if (!busy) return false;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        Finish(aborted: true, abortReason: reason);
        return true;
    }

    internal bool TryStartManualShow(IReadOnlyList<Human> targets, out string response)
    {
        if (!active || !ready) { response = "场景尚未就绪（需等待地图加载并验证 Gate A 桥面）。"; return false; }
        if (busy || startingSession) { response = "当前已有演出正在进行，请先使用 gocentryb stop。"; return false; }
        if (!CanStartPrivateSession(out string fail)) { response = fail; return false; }
        int maxV = Config != null ? Config.MaxViewers : 40;
        var chosen = new List<Human>();
        for (int i = 0; i < targets.Count && chosen.Count < maxV; i++)
            if (CanTakeoverForManual(targets[i]) && !chosen.Contains(targets[i])) chosen.Add(targets[i]);
        if (chosen.Count == 0) { response = "没有可接管的就绪 FPC / 观战玩家。"; return false; }
        if (!StartSession(chosen, null, null, half: false, isRaid: false, raidGen: 0, raidId: 0, landingPts: null, raidCallback: null))
        {
            response = "部分或全部目标玩家已被另一套演出接管，未能启动。";
            return false;
        }
        response = $"已为 {seats.Count} 名观众启动 GocLive 2.0 私有入场演出。";
        return true;
    }

    bool OnGocRaidBegin(
        int raidGen, long raidId, int reasonCode, int briefingCode, bool expertAlive,
        int[] slotNumbers, int[] reservedLives, Human[] players, Vector3[] landingPoints, Func<bool> expertAliveQuery,
        Action<int, long, int, Human[], string> completed)
    {
        if (!active || !ready || busy || startingSession || players == null || players.Length == 0 || slotNumbers == null || slotNumbers.Length != players.Length) return false;
        if (reservedLives == null || reservedLives.Length != players.Length) return false;
        for (int i = 0; i < players.Length; i++)
            if (players[i] == null || players[i].LifeId != reservedLives[i]) { Note("Raid cinematic rejected: reserved life mismatch"); return false; }
        if (!CanStartPrivateSession(out _)) return false;
        int maxV = Config != null ? Config.MaxViewers : 40;
        if (players.Length > maxV) return false;

        var chosen = new List<Human>(players.Length);
        var chosenSlots = new List<int>(players.Length);
        for (int i = 0; i < players.Length; i++)
        {
            var p = players[i];
            if (!Present(p) || chosen.Contains(p)) return false;
            chosen.Add(p);
            chosenSlots.Add(slotNumbers[i]);
        }
        return StartSession(chosen, chosenSlots, reservedLives, half: false, isRaid: true, raidGen: raidGen, raidId: raidId, landingPts: landingPoints, raidCallback: completed);
    }

    void OnGocRaidRemoveSeat(long raidId, int slotNumber)
    {
        if (!busy || !activeIsRaid || activeRaidId != raidId) return;
        foreach (var s in seats)
            if (s.slotNumber == slotNumber && !s.released) { ReleaseSeat(s, false, true, true, "raid-seat-removed"); break; }
    }

    void OnGocRaidCancel(long raidId)
    {
        if (!activeIsRaid || activeRaidId != raidId) return;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        Finish(aborted: true, abortReason: "raid-cancelled");
    }

    void BeginLab(bool half)
    {
        if (busy || !ready || !Match.IsRoundStarted) return;
        if (!CanStartPrivateSession(out string fail)) { Note("Lab start blocked: " + fail); return; }
        int maxV = Config != null ? Config.MaxViewers : 40;
        var chosen = new List<Human>(maxV);
        foreach (var p in Human.ReadyList.Where(Present).ToArray())
        {
            if (chosen.Count == maxV) break;
            if (p.Role != RoleTypeId.Tutorial) continue;
            chosen.Add(p);
        }
        if (chosen.Count == 0) { Note("No local Tutorial participants"); return; }
        StartSession(chosen, null, null, half: half, isRaid: false, raidGen: 0, raidId: 0, landingPts: null, raidCallback: null);
    }

    bool StartSession(
        List<Human> viewers, List<int> slotNumbers, int[] reservedLives, bool half, bool isRaid, int raidGen, long raidId,
        Vector3[] landingPts, Action<int, long, int, Human[], string> raidCallback)
    {
        if (busy || startingSession) return false;
        startingSession = true;
        var acquired = new List<uint>(viewers.Count);
        Seat inFlightSeat = null;
        bool committed = false;
        try
        {
            for (int i = 0; i < viewers.Count; i++)
            {
                uint netId = viewers[i].ReferenceHub != null ? viewers[i].ReferenceHub.netId : 0;
                if (netId == 0 || !TryAcquirePlayerLease(netId))
                    return false;
                acquired.Add(netId);
            }

            ClearOwnedToysRegistry();
            seats.Clear();
            audience.Clear();
            privateSpawnCount = privateObserverAddCount = privateDetachCount = 0;

            activeIsRaid = isRaid;
            activeRaidGen = raidGen;
            activeRaidId = raidId;
            activeLandingPoints = landingPts;
            activeRaidCallback = raidCallback;

            int id = ++sessionGeneration;
            for (int i = 0; i < viewers.Count; i++)
            {
                var p = viewers[i];
                if (isRaid)
                {
                    bool lifeOk = reservedLives != null && i < reservedLives.Length && p != null && p.LifeId == reservedLives[i];
                    if (!Present(p) || p.Role != RoleTypeId.Spectator || !lifeOk)
                        return false;
                }
                else if (!CanTakeoverForManual(p))
                {
                    ReleasePlayerLease(acquired[i]);
                    continue;
                }

                if (!audience.Add(p)) { ReleasePlayerLease(acquired[i]); continue; }
                var s = new Seat
                {
                    player = p,
                    connection = p.ConnectionToClient,
                    hubNetId = acquired[i],
                    sessionGen = id,
                    seat = seats.Count + 1,
                    slotNumber = slotNumbers != null ? slotNumbers[i] : seats.Count + 1,
                    originalRole = p.Role,
                    stagedRole = p.Role,
                    stagedLifeId = p.LifeId,
                    originalPosition = p.Position,
                    originalLook = p.LookRotation
                };
                if (!p.IsAlive)
                {
                    inFlightSeat = s;
                    s.roleStaged = true;
                    stagingRoleChange = true;
                    try
                    {
                        p.SetRole(RoleTypeId.Tutorial, RoleChangeReason.None, RoleSpawnFlags.None);
                        if (p.Role != RoleTypeId.Tutorial)
                        {
                            inFlightSeat = null;
                            s.roleStaged = false;
                            audience.Remove(p);
                            ReleasePlayerLease(acquired[i]);
                            if (isRaid) return false;
                            continue;
                        }
                        s.stagedRole = p.Role;
                        s.stagedLifeId = p.LifeId;
                        inFlightSeat = null;
                    }
                    finally { stagingRoleChange = false; }
                }
                seats.Add(s);
            }
            if (seats.Count == 0) return false;

            busy = true;
            runHandle = Timing.RunCoroutine(Run(id, half));
            committed = true;
            return true;
        }
        finally
        {
            if (!committed)
            {
                if (inFlightSeat != null && !seats.Contains(inFlightSeat))
                {
                    var ip = inFlightSeat.player;
                    if (ip != null && !ip.IsDestroyed && ip.Role == RoleTypeId.Tutorial)
                    {
                        inFlightSeat.roleStaged = true;
                        inFlightSeat.stagedRole = ip.Role;
                        inFlightSeat.stagedLifeId = ip.LifeId;
                        ReleaseSeat(inFlightSeat, false, true, false, isRaid ? "raid-inflight-rollback" : "inflight-rollback");
                    }
                }
                for (int k = 0; k < seats.Count; k++)
                    ReleaseSeat(seats[k], false, true, false, isRaid ? "raid-stage-rollback" : "stage-rollback");
                for (int k = 0; k < acquired.Count; k++)
                    ReleasePlayerLease(acquired[k]);
                seats.Clear();
                audience.Clear();
                activeIsRaid = false;
                activeRaidId = 0;
                activeRaidGen = 0;
                activeLandingPoints = null;
                activeRaidCallback = null;
                busy = false;
            }
            startingSession = false;
        }
    }

    void Finish(bool aborted = false, string abortReason = null)
    {
        if (!busy && seats.Count == 0 && items.Count == 0 && outgoing.Count == 0) return;
        EndPacing(aborted ? "abort" : "finish");
        DrainOutgoing(outgoing.Count);
        ClearSet();
        DiscardPlan();
        DropParked();

        bool raidFallbackEligible = activeIsRaid && aborted && (abortReason == "timeout" || abortReason == "scene" || abortReason == "seat-setup");
        bool raidCompleted = activeIsRaid && !aborted;

        var survivors = new List<Human>(seats.Count);
        int activeCount = seats.Count;
        for (int i = 0; i < seats.Count; i++)
        {
            var s = seats[i];
            var p = s.player;
            ReleasePlayerLease(s.hubNetId);
            var liveConn = p != null && !p.IsDestroyed ? p.ConnectionToClient : null;
            bool seatReady = p != null && !p.IsDestroyed && p.IsReady && liveConn != null && liveConn.isReady;
            if (s.left || s.released || !seatReady)
            {
                if (!s.left && !s.released && p != null && !p.IsDestroyed && !seatReady) { s.released = true; EnqueueRestore(s, p); }
                continue;
            }
            s.released = true;
            bool sameLife = p.Role == s.stagedRole && p.LifeId == s.stagedLifeId;
            if (!sameLife)
            {
                if (s.armed) { try { p.Gravity = s.gravity; p.IsGodModeEnabled = s.god; p.SendHint("", .01f); } catch { } }
                continue;
            }
            try
            {
                if (aborted)
                {
                    if (raidFallbackEligible) survivors.Add(p);
                    else if (s.roleStaged)
                    {
                        stagingRoleChange = true;
                        try { p.SetRole(s.originalRole, RoleChangeReason.None, RoleSpawnFlags.None); }
                        finally { stagingRoleChange = false; }
                        if (p.Role == s.stagedRole && p.LifeId == s.stagedLifeId) EnqueueRestore(s, p);
                    }
                    else if (s.armed)
                    {
                        p.Position = s.originalPosition;
                        p.LookRotation = s.originalLook;
                    }
                }
                else
                {
                    if (raidCompleted)
                    {
                        survivors.Add(p);
                        if (activeLandingPoints != null && i < activeLandingPoints.Length)
                        {
                            try
                            {
                                p.Position = activeLandingPoints[i];
                                p.LookRotation = new Vector2(-2, 0);
                            }
                            catch (Exception lex) { Note("Landing placement skipped: " + lex.Message); }
                        }
                    }
                    else if (s.roleStaged)
                    {
                        stagingRoleChange = true;
                        try { p.SetRole(s.originalRole, RoleChangeReason.None, RoleSpawnFlags.None); }
                        finally { stagingRoleChange = false; }
                        if (p.Role == s.stagedRole && p.LifeId == s.stagedLifeId) EnqueueRestore(s, p);
                    }
                    else
                    {
                        int width = Math.Min(5, activeCount), row = (s.seat - 1) / width;
                        int cols = Math.Min(width, activeCount - row * width);
                        float x = ((s.seat - 1) % width - (cols - 1) * .5f) * .84f;
                        float z = ((activeCount - 1) / width * .5f - row) * .90f;
                        p.Position = deck + P(x, 1.07f, z);
                        p.LookRotation = new Vector2(-2, 0);
                        survivors.Add(p);
                    }
                }
                if (s.armed) p.SendHint("", .01f);
            }
            catch (Exception ex)
            {
                Note("Exit placement issue: " + ex.Message);
                if (!raidFallbackEligible && !raidCompleted && p.Role == s.stagedRole && p.LifeId == s.stagedLifeId)
                    EnqueueRestore(s, p);
            }
            finally { if (s.armed) { try { p.Gravity = s.gravity; p.IsGodModeEnabled = s.god; } catch { } } }
        }

        var cb = activeRaidCallback;
        int cbGen = activeRaidGen;
        long cbRaid = activeRaidId;
        bool wasRaid = activeIsRaid;
        activeRaidCallback = null;
        activeIsRaid = false;
        activeRaidId = 0;
        activeRaidGen = 0;
        activeLandingPoints = null;

        lastViewers = seats.Count;
        lastCreated = created;
        lastPrivateSpawns = privateSpawnCount;
        lastObserverAdds = privateObserverAddCount;
        lastDetaches = privateDetachCount;

        seats.Clear();
        audience.Clear();
        busy = false;
        ClearOwnedToysRegistry();

        if (wasRaid && cb != null)
        {
            int outcomeCode = raidCompleted ? 0 : (abortReason == "timeout" ? 3 : (raidFallbackEligible ? 2 : 1));
            try { cb(cbGen, cbRaid, outcomeCode, survivors.ToArray(), abortReason ?? "handoff"); } catch { }
        }
    }

    IEnumerator<float> Run(int id, bool half)
    {
        string tag = half ? "" : "-real";
        Note(half ? "Sampling at 0.5x" : "Sampling at 1x");
        bool finished = false;
        bool done = false;
        string abortWhy = null;
        float watchdogStart = Time.realtimeSinceStartup;
        float watchdogLimit = half ? 140f : (Config != null ? Config.WatchdogTimeoutSeconds : 75f);

        try
        {
            yield return Timing.WaitForSeconds(.62f);
            if (id != sessionGeneration || !active) yield break;

            meshLog.Clear(); meshLog.AppendLine("ms,stage,cell,offset,count,capacity,late");
            stage = -1; peak = created = listed = stagedPrefixCount = 0;
            counts.Clear(); counts.AppendLine("change,live");
            record.Clear(); record.AppendLine("sequence,stage,index,shape,netId");
            outgoing.Clear();
            ResetOpticsState();

            try
            {
                foreach (var s in seats)
                {
                    var p = s.player;
                    if (s.left || s.released || !Present(p) || !p.IsAlive || p.Role != s.stagedRole || p.LifeId != s.stagedLifeId)
                    {
                        ReleaseSeat(s, false, true, true, "arm-invalid");
                        continue;
                    }
                    s.gravity = p.Gravity; s.god = p.IsGodModeEnabled; s.armed = true;
                    p.IsGodModeEnabled = true; p.Gravity = Vector3.zero;
                    try { p.CurrentItem = null; } catch { }
                    float y = p.Camera.position.y - p.Position.y;
                    s.offset = y > .25f && y < 1.5f ? y : .65f;
                }
            }
            catch (Exception e) { Note("Seat setup fault " + e); abortWhy = "seat-setup"; yield break; }

            if (audience.Count == 0) { abortWhy = "no-viewers"; yield break; }

            int frames = 0, second = -1;
            int lastDispatch = -2, busyTicks = 0, skippedBatches = 0;
            long hudBytes = 0;
            float prevStep = -1, load = 0, work = 0;
            var samples = new System.Text.StringBuilder(8192);
            samples.AppendLine("ms,cue,bytes,pressure,queued");

            const float opening = 1.5f, spawnLead = .119f;
            float start = Time.realtimeSinceStartup + opening + spawnLead, nextHint = -opening;
            bool started = false;
            int lastLabel = -1, lastView = -1, lastFx = -1, lastLens = -1, lastRelease = -1, lastEdge = -1;
            string lastMsg = null;
            float lastSent = -4f;
            int viewWrites = 0, hints = 0, sceneUpdates = 0;
            long cpuTicks = 0;
            Vector3 sealCamera = Vector3.zero;
            Note("Viewers ready=" + audience.Count + " private=" + (UsePrivatePublishing && observerHooksReady));

            while (active && id == sessionGeneration && audience.Count > 0)
            {
                if (Time.realtimeSinceStartup - watchdogStart > watchdogLimit)
                {
                    abortWhy = "timeout";
                    Note("WATCHDOG limit reached");
                    break;
                }
                CheckPacing(half);
                float elapsed = Time.realtimeSinceStartup - start;
                float t = elapsed > 0 && half ? elapsed * .5f : elapsed;
                if ((!started && t < 0 && lastView == 0) || (started && t >= 0 && (int)(t * 60) == lastView && t < Lead + 18))
                {
                    if (!started && t >= -.19f) Curtain(t);
                    yield return Timing.WaitForOneFrame;
                    if (id != sessionGeneration || !active) yield break;
                    continue;
                }
                try
                {
                    if (!started && t >= 0)
                    {
                        Curtain(0); started = true;
                        StartPacing();
                        Note("SHOW begin");
                        evidence.WriteTicks("cue" + tag);
                    }
                    float time = Mathf.Clamp(t, 0, Lead + 18);
                    long begin = System.Diagnostics.Stopwatch.GetTimestamp();
                    lastView = (int)(time * 60);
                    var eye = FullEye(time, out var q);
                    bool flat = time >= SealStart && time < FlyStart;
                    int label = flat ? SealPhase(time - SealStart) : time < SealStart ? -2 : time < CabinStart ? -3 : time < GateStart ? -4 : time < Lead + 9.15f ? -5 : time < Lead + 12.4f ? -6 : time < Lead + 16.88f ? -7 : -8;
                    bool transition = label != lastLabel, hold = flat || time >= Lead + 17.65f;
                    bool move = !hold || transition || (sealCamera - eye).sqrMagnitude > .000006f;
                    if (hold) sealCamera = eye;

                    bool steady = flat || time >= Lead + 17.65f;
                    float v = time - FlyStart, u = time - Lead;
                    bool slow = time < SealStart - .1f || v >= 6.91f && v < 10.15f ||
                        v >= 16.36f && v < 16.94f || u >= -2.97f && u < -2.16f ||
                        u >= -.14f && u < .84f || u >= 3.34f && u < 3.79f || u >= 4.6f && u < 4.98f ||
                        u >= 9.35f && u < 12.28f || u >= 17.17f;
                    bool arc = (v >= 2.46f && v < 4.05f) || (v >= 5.68f && v < 14.15f) ||
                        (u >= -3 && u < 3.68f) || (u >= 3.82f && u < 8.62f) || (u >= 12.52f && u < 15.33f);
                    int lensRate = steady ? 6 : slow || arc && (audience.Count >= 12 || load > .48f) ? 30 : 60;
                    int lensTick = (int)(time * lensRate) + lensRate * 3000;
                    bool lens = transition || lensTick != lastLens;
                    lastLens = lensTick;
                    var a = lens ? q.eulerAngles : Vector3.zero;
                    var look = new Vector2(-Mathf.DeltaAngle(0, a.x), a.y);
                    string msg = null;

                    int releases = 0;
                    if (label == -5) foreach (float at in launch) if (time - Lead >= at) releases++;
                    int edge = flat && label == 3 ? Mathf.Clamp((int)((time - SealStart - bladeStart) / bladePitch), 0, 4) :
                        flat && label == 2 ? 5 + Mathf.Clamp((int)((time - SealStart - wordStart) / wordPitch), 0, 4) :
                        label == -4 ? 10 + BayCheck(time - Lead) + (DeckVent(time - Lead) > .995f ? 1 : 0) : -1;
                    float dt = prevStep < 0 ? 0 : time - prevStep; prevStep = time;
                    float stress = Mathf.Max(Mathf.InverseLerp(.020f, .039f, dt), Mathf.InverseLerp(.00084f, .0034f, work));
                    load = Mathf.Lerp(load, stress, stress > load ? .53f : .084f);
                    if (load > .35f) busyTicks++;
                    int dispatch = DispatchKey(time);
                    if (label == -5 && lastLabel == label && releases == lastRelease &&
                        dispatch == lastDispatch && time < Lead + 7.20f && t >= nextHint && elapsed - lastSent < .69f)
                        nextHint = t + .066f;
                    bool due = t >= nextHint && (dispatch < 0 || DispatchKey(time + .105f) == dispatch);
                    if (t >= 0 && (transition || due || dispatch != lastDispatch || releases != lastRelease || edge != lastEdge))
                    {
                        lastDispatch = dispatch;
                        lastEdge = edge;
                        lastRelease = releases;
                        string newMsg = Readout(time, eye);
                        if (newMsg != lastMsg || elapsed - lastSent > .71f)
                        {
                            msg = lastMsg = newMsg; lastSent = elapsed;
                            int bytes = System.Text.Encoding.UTF8.GetByteCount(msg);
                            hudBytes += bytes;
                            samples.Append(Mathf.RoundToInt(time * 1000)).Append(',').Append(dispatch).Append(',').Append(bytes)
                                .Append(',').Append(Mathf.RoundToInt(load * 1000)).Append(',').Append(target < 0 ? 0 : limit - loaded).AppendLine();
                        }
                        float delay = flat ? (edge >= 0 ? .37f : time < SealStart + SealLock ? .248f : .52f) :
                            time >= FlyStart && time < CabinStart ? .375f : label == -4 ? .397f : time >= GateStart && time < Lead + 9.15f ? .31f :
                            time >= Lead + 9.15f && time < Lead + 12.4f ? .393f : .34f;
                        nextHint = t + (dispatch >= 0 ? (label == -5 ? .49f : .68f) : delay); lastLabel = label;
                    }
                    bool wroteNet = msg != null;
                    if (lens || msg != null) foreach (var s in seats)
                    {
                        if (s.left || s.released) continue;
                        var p = s.player;
                        var conn = s.connection ?? p?.ConnectionToClient;
                        if (p == null || p.IsDestroyed || !p.IsReady || conn == null || !conn.isReady || !p.IsAlive || p.Role != s.stagedRole || p.LifeId != s.stagedLifeId)
                        {
                            bool notReady = p != null && !p.IsDestroyed && (!p.IsReady || conn == null || !conn.isReady) && p.Role == s.stagedRole && p.LifeId == s.stagedLifeId;
                            ReleaseSeat(s, restoreTransform: notReady, restoreStagedRole: notReady, detachPrivate: true, why: notReady ? "not-ready" : "invalid");
                            continue;
                        }
                        if (s.pendingRoleCheck) { s.pendingRoleCheck = false; continue; }
                        var pos = eye - P(0, s.offset, 0);
                        if (lens && (transition || (p.Position - pos).sqrMagnitude > (move ? .000009f : .005f)))
                        {
                            p.Position = pos; s.writes++; viewWrites++; wroteNet = true;
                        }
                        if (lens && (transition || (!hold && Quaternion.Angle(p.Camera.rotation, q) > .025f) ||
                            flat && p.Camera.forward.z < .99999f)) { p.LookRotation = look; wroteNet = true; }
                        if (msg != null) { p.SendHint(msg, 1.2f); s.hints++; hints++; }
                    }

                    int scene = time < SealStart ? 4 : time < FlyStart ? 5 : time < CabinStart ? 6 : time < GateStart ? 0 : time < Lead + 9.15f ? 1 : time < Lead + 12.4f ? 2 : 3;
                    bool shutterNow = (time >= Lead + 8.59f && time < Lead + 9.8f) || (time >= Lead + 11.85f && time < Lead + 13.05f);
                    int hz = flat ? 60 : shutterNow ? 30 : (scene == 4 || scene == 2) ? 20 : 30;
                    int fx = (int)(time * hz) + hz * 3000;
                    bool asleep = scene == 3 && time >= Lead + 13.1f;
                    bool stepped = false;
                    if (stage != scene || (!asleep && lastFx != fx))
                    {
                        hudOnCurrentTick = msg != null;
                        Timeline(time);
                        sceneUpdates++; lastFx = fx; stepped = true;
                    }
                    bool prefetched = Prefetch(time, load, msg != null, ref skippedBatches);
                    if (outgoing.Count > 0)
                    {
                        int drainCap = msg != null || load > .35f ? 6 : 12;
                        DrainOutgoing(drainCap);
                    }

                    long used = System.Diagnostics.Stopwatch.GetTimestamp() - begin;
                    work = (float)used / System.Diagnostics.Stopwatch.Frequency; cpuTicks += used;
                    if (started)
                    {
                        frames++;
                        if (pacedHost != null && (wroteNet || stepped || prefetched)) flushDue = true;
                    }
                    if (started && (int)t != second)
                    {
                        second = (int)t;
                        Note("t=" + time.ToString("F3") + " eye=" + V(eye) + " objects=" + LiveCount + " ticks=" + frames + " viewers=" + audience.Count);
                    }
                    if (t >= Lead + 18) { done = true; break; }
                }
                catch (Exception ex) { Note("Scene fault " + ex); abortWhy = "scene"; break; }
                yield return Timing.WaitForOneFrame;
                if (id != sessionGeneration || !active) yield break;
            }

            if (id != sessionGeneration) yield break;
            int n = audience.Count;
            foreach (var s in seats) Note("Seat " + s.seat + " present=" + (!s.left) + " writes=" + s.writes + " hints=" + s.hints);
            Finish(aborted: !done, abortReason: abortWhy);
            finished = true;
            if (done) Note("Sync viewWrites=" + viewWrites + " hintWrites=" + hints + " sceneSteps=" + sceneUpdates +
                " showWorkMs=" + (cpuTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            if (done)
            {
                Note($"PRIVATE spawns={lastPrivateSpawns} observerAdds={lastObserverAdds} detaches={lastDetaches}");
                Note("Grid adaptive high=" + busyTicks + " deferred=" + skippedBatches + " hudBytesPerSeat=" + hudBytes);
                evidence.WriteText("dispatch" + tag + ".csv", samples.ToString());
            }
            if (done) evidence.WriteText("mesh" + tag + ".csv", meshLog.ToString());
            if (done) evidence.WriteText("lifetime" + tag + ".csv", counts.ToString());
            if (done) evidence.WriteText("objects" + tag + ".csv", record.ToString());
            Note((done ? "SHOW complete" : "SHOW aborted") + " frames=" + frames + " peak=" + peak + " created=" + created + " live=" + LiveCount + " viewers=" + n);
            if (done) evidence.WriteTicks("ended" + tag);
        }
        finally
        {
            if (id == sessionGeneration && !finished)
            {
                Finish(aborted: true, abortReason: abortWhy ?? "interrupted");
            }
        }
    }
}
