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

public sealed partial class NightWinter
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
    readonly List<Human> activeAudioListeners = new List<Human>();
    readonly HashSet<Human> codaHandoverAllowed = new HashSet<Human>();
    Briefing intro;
    bool ready, busy, startingSession, codaMode, stagingRoleChange;
    int mapGeneration, sessionGeneration;
    CoroutineHandle runHandle;
    int lastViewers, lastCreated, lastPrivateSpawns, lastObserverAdds, lastDetaches;

    bool activeIsRaid;
    long activeRaidId;
    int activeRaidGen;
    bool activeEmergencyBriefing;
    Func<bool> activeExpertAliveQuery;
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
        Finish(keepPlaying: false, aborted: true, abortReason: "disable");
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
        Finish(keepPlaying: false, aborted: true, abortReason: "map-reset");
        var hits = Physics.RaycastAll(deck + P(0, 145, 0), Vector3.down, 155, -1, QueryTriggerInteraction.Ignore);
        if (!hits.Any(h => (h.point - deck).sqrMagnitude < .01f)) throw new Exception("Missing Gate A bridge");
#if SL15
        for (int row = 0; row < 8; row++) for (int col = 0; col < 5; col++)
        {
            var foot = deck + P((col - 2) * .84f, 0, (3.5f - row) * .90f);
            if (!Physics.Raycast(foot + Vector3.up * 2.1f, Vector3.down, out var hit, 2.18f, -1, QueryTriggerInteraction.Ignore) ||
                Mathf.Abs(hit.point.y - foot.y) > .04f || hit.normal.y < .98f ||
                Physics.CheckCapsule(foot + Vector3.up * .39f, foot + Vector3.up * 1.66f, .32f, -1, QueryTriggerInteraction.Ignore))
                throw new Exception("Blocked Gate A exit at " + V(foot));
        }
        Note("Gate A deck " + V(deck) + " ready, 40 clear exits");
#endif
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
                if (busy || speaker != null) Note("Already playing");
                else if (request == "once") BeginLab();
            }
            yield return Timing.WaitForSeconds(.11f);
        }
    }

    void ReleaseSeat(Seat s, bool restoreTransform, bool restoreStagedRole, bool detachPrivate, bool removeAudio, string why)
    {
        if (s == null || s.released) return;
        s.released = true;
        s.left = true;
        var p = s.player;
        audience.Remove(p);
        ReleasePlayerLease(s.hubNetId);
        if (removeAudio) DetachAudioListener(p, s.connection);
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
            if (s.armed)
            {
                try { if (p.IsReady) { p.Gravity = s.gravity; p.IsGodModeEnabled = s.god; } } catch { }
            }
        }
        if (!string.IsNullOrEmpty(why)) Note($"Seat {s.seat} released ({why})");
    }

    void DetachAudioListener(Human p, NetworkConnectionToClient conn = null)
    {
        if (p == null) return;
        codaHandoverAllowed.Remove(p);
        if (!activeAudioListeners.Remove(p)) return;
        var c = conn ?? p.ConnectionToClient;
        if (speaker != null && !speaker.IsDestroyed && speaker.Base != null && c != null && observerHooksReady && UsePrivatePublishing)
        {
            var id = speaker.Base.netIdentity;
            if (id != null && id.netId != 0 && id.observers.ContainsKey(c.connectionId))
            {
                try
                {
                    if (c.isReady) removeFromObservingDel(c, id, false);
                    else c.observing?.Remove(id);
                    removeObserverDel(id, c);
                }
                catch { }
            }
        }
        if (activeAudioListeners.Count == 0 && !busy && speaker != null)
            StopScore();
    }

    void Left(PlayerLeftEventArgs ev)
    {
        var p = ev.Player;
        if (p == null) return;
        DetachAudioListener(p, p.ConnectionToClient);
        if (!audience.Remove(p)) return;
        EndPacing("left");
        foreach (var s in seats)
        {
            if (s.player == p)
            {
                ReleasePlayerLease(s.hubNetId);
                s.left = true;
                s.released = true;
                Note("Viewer left " + s.seat);
            }
        }
    }

    // Do NOT release prematurely on ChangingRole (another plugin may cancel it).
    // Pause camera writes for 1 frame and commit release only on ChangedRole.
    void OnChangingRole(PlayerChangingRoleEventArgs ev)
    {
        if (stagingRoleChange || ev.Player == null) return;
        if (busy && audience.Contains(ev.Player))
        {
            foreach (var s in seats)
                if (s.player == ev.Player && !s.released) s.pendingRoleCheck = true;
        }
    }

    void OnChangedRole(PlayerChangedRoleEventArgs ev)
    {
        if (stagingRoleChange || ev.Player == null) return;
        var p = ev.Player;
        if (busy && audience.Contains(p))
        {
            EndPacing("role-change");
            foreach (var s in seats)
            {
                if (s.player == p && !s.released && (p.Role != s.stagedRole || p.LifeId != s.stagedLifeId))
                {
                    ReleaseSeat(s, restoreTransform: false, restoreStagedRole: false, detachPrivate: true, removeAudio: true, why: "role-change");
                }
            }
            return;
        }
        if (codaMode && activeAudioListeners.Contains(p))
        {
            // Allow at most ONE planned handover transition (Tutorial -> deployed GOC combat role) during coda.
            if (codaHandoverAllowed.Remove(p) && p.IsAlive && p.Role != RoleTypeId.Spectator && p.Role != RoleTypeId.Overwatch)
                return;
            DetachAudioListener(p, p.ConnectionToClient);
        }
    }

    void OnDying(PlayerDyingEventArgs ev)
    {
        if (ev.Player == null) return;
        if (busy && audience.Contains(ev.Player)) ev.IsAllowed = false;
        // Never remove coda audio on Dying (another plugin may cancel Dying); remove on committed Death instead.
    }

    void OnDeath(PlayerDeathEventArgs ev)
    {
        if (ev.Player == null) return;
        if (busy && audience.Contains(ev.Player))
        {
            EndPacing("death");
            foreach (var s in seats)
                if (s.player == ev.Player && !s.released)
                    ReleaseSeat(s, restoreTransform: false, restoreStagedRole: false, detachPrivate: true, removeAudio: true, why: "death");
        }
        else if (codaMode)
        {
            DetachAudioListener(ev.Player, ev.Player.ConnectionToClient);
        }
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
        if (!evidence.IsLab && (busy || speaker != null))
        {
            sessionGeneration++;
            Timing.KillCoroutines(runHandle);
            Finish(keepPlaying: false, aborted: true, abortReason: "round-ended");
        }
    }

    void OnRoundRestarted()
    {
        mapGeneration++;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        ready = false;
        Finish(keepPlaying: false, aborted: true, abortReason: "round-restarted");
    }

    internal string StatusSummary()
    {
        return $"NightWinter V18 | mode={(evidence.IsLab ? "Lab" : "Production")} | ready={ready} | busy={busy} | coda={codaMode} | " +
               $"viewers={audience.Count} | audioListeners={activeAudioListeners.Count} | private={(UsePrivatePublishing && observerHooksReady)} | " +
               $"gocBridge={IsBridgeRegistered()} | last=(viewers={lastViewers}, created={lastCreated}, privSpawns={lastPrivateSpawns}, obsAdds={lastObserverAdds}, detaches={lastDetaches})";
    }

    internal bool StopShow(string reason)
    {
        if (!busy && speaker == null && leaving.Count == 0) return false;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        Finish(keepPlaying: false, aborted: true, abortReason: reason);
        return true;
    }

    internal bool TryStartManualShow(IReadOnlyList<Human> targets, bool emergencyBriefing, out string response)
    {
        if (!active || !ready) { response = "场景尚未就绪（需等待地图加载并验证 Gate A 桥面）。"; return false; }
        if (busy || startingSession) { response = "当前已有演出正在进行，请先使用 gocentry stop。"; return false; }
        if (!CanStartPrivateSession(out string fail)) { response = fail; return false; }

        int maxV = Config != null ? Config.MaxViewers : 40;
        var chosen = new List<Human>();
        for (int i = 0; i < targets.Count && chosen.Count < maxV; i++)
        {
            var p = targets[i];
            if (CanTakeoverForManual(p) && !chosen.Contains(p)) chosen.Add(p);
        }
        if (chosen.Count == 0) { response = "没有可接管的就绪 FPC / 观战玩家（已跳过 SCP-079 / 监管模式）。"; return false; }

        if (!StartSession(chosen, null, null, isRaid: false, raidGen: 0, raidId: 0, emergencyBriefing: emergencyBriefing, expertAliveQuery: null, landingPts: null, raidCallback: null))
        {
            response = "部分或全部目标玩家已被另一套演出接管，未能启动。";
            return false;
        }
        response = $"已为 {seats.Count} 名观众启动 Night Winter V18 私有入场演出（Private={UsePrivatePublishing && observerHooksReady}）。";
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
        if (!CanStartPrivateSession(out string fail)) { Note("Raid cinematic rejected: " + fail); return false; }
        int maxV = Config != null ? Config.MaxViewers : 40;
        if (players.Length > maxV) return false;

        var chosen = new List<Human>(players.Length);
        var chosenSlots = new List<int>(players.Length);
        for (int i = 0; i < players.Length; i++)
        {
            var p = players[i];
            // Must accept full reserved cohort atomically; otherwise reject so GocSkills falls back cleanly.
            if (!Present(p) || chosen.Contains(p)) return false;
            chosen.Add(p);
            chosenSlots.Add(slotNumbers[i]);
        }

        bool emergency = briefingCode != 0 || !expertAlive;
        return StartSession(chosen, chosenSlots, reservedLives, isRaid: true, raidGen: raidGen, raidId: raidId,
            emergencyBriefing: emergency, expertAliveQuery: expertAliveQuery, landingPts: landingPoints, raidCallback: completed);
    }

    void OnGocRaidRemoveSeat(long raidId, int slotNumber)
    {
        if (!busy || !activeIsRaid || activeRaidId != raidId) return;
        foreach (var s in seats)
        {
            if (s.slotNumber == slotNumber && !s.released)
            {
                ReleaseSeat(s, restoreTransform: false, restoreStagedRole: true, detachPrivate: true, removeAudio: true, why: "raid-seat-removed");
                break;
            }
        }
    }

    void OnGocRaidCancel(long raidId)
    {
        if (!activeIsRaid || activeRaidId != raidId) return;
        sessionGeneration++;
        Timing.KillCoroutines(runHandle);
        Finish(keepPlaying: false, aborted: true, abortReason: "raid-cancelled");
    }

    void BeginLab()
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
        StartSession(chosen, null, null, isRaid: false, raidGen: 0, raidId: 0, emergencyBriefing: false, expertAliveQuery: null, landingPts: null, raidCallback: null);
    }

    bool StartSession(
        List<Human> viewers, List<int> slotNumbers, int[] reservedLives, bool isRaid, int raidGen, long raidId,
        bool emergencyBriefing, Func<bool> expertAliveQuery, Vector3[] landingPts,
        Action<int, long, int, Human[], string> raidCallback)
    {
        if (busy || startingSession) return false;
        startingSession = true;
        var acquired = new List<uint>(viewers.Count);
        Seat inFlightSeat = null;
        bool committed = false;
        try
        {
            // Pre-acquire cross-plugin player leases atomically before mutating any state.
            for (int i = 0; i < viewers.Count; i++)
            {
                uint netId = viewers[i].ReferenceHub != null ? viewers[i].ReferenceHub.netId : 0;
                if (netId == 0 || !TryAcquirePlayerLease(netId))
                    return false;
                acquired.Add(netId);
            }

            StopScore();
            Reclaim(leaving.Count);
            ClearOwnedToysRegistry();
            seats.Clear();
            audience.Clear();
            activeAudioListeners.Clear();
            codaHandoverAllowed.Clear();
            codaMode = false;
            privateSpawnCount = privateObserverAddCount = privateDetachCount = frameBudgetOverruns = 0;
            frameSpawnsUsed = prepMaxFrameSpawns = showMaxFrameSpawns = 0;
            lastSpawnFrame = -1;
            showLoopActive = false;

            activeIsRaid = isRaid;
            activeRaidGen = raidGen;
            activeRaidId = raidId;
            activeEmergencyBriefing = emergencyBriefing;
            activeExpertAliveQuery = expertAliveQuery;
            activeLandingPoints = landingPts;
            activeRaidCallback = raidCallback;

            int id = ++sessionGeneration;
            for (int i = 0; i < viewers.Count; i++)
            {
                var p = viewers[i];
                // Re-validate eligibility right before staging each seat (guards against synchronous mutations from earlier seats).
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
                activeAudioListeners.Add(p);
            }
            if (seats.Count == 0) return false;

            busy = true;
            runHandle = Timing.RunCoroutine(Run(id));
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
                        ReleaseSeat(inFlightSeat, false, true, false, false, isRaid ? "raid-inflight-rollback" : "inflight-rollback");
                    }
                }
                for (int k = 0; k < seats.Count; k++)
                    ReleaseSeat(seats[k], false, true, false, false, isRaid ? "raid-stage-rollback" : "stage-rollback");
                for (int k = 0; k < acquired.Count; k++)
                    ReleasePlayerLease(acquired[k]);
                seats.Clear();
                audience.Clear();
                activeAudioListeners.Clear();
                activeIsRaid = false;
                activeRaidId = 0;
                activeRaidGen = 0;
                activeLandingPoints = null;
                activeExpertAliveQuery = null;
                activeRaidCallback = null;
                busy = false;
            }
            startingSession = false;
        }
    }

    void Finish(bool keepPlaying = false, bool aborted = false, string abortReason = null)
    {
        if (!busy && seats.Count == 0 && items.Count == 0 && intro == null && speaker == null && leaving.Count == 0) return;
        EndPacing(keepPlaying ? "handoff" : "finish");
        if (!keepPlaying)
        {
            codaMode = false;
            codaHandoverAllowed.Clear();
            StopScore();
            Reclaim(leaving.Count);
            activeAudioListeners.Clear();
        }
        else
        {
            codaMode = true;
            if (speaker != null) speaker.Position = deck + P(0, 1, 0);
        }

        intro?.Dispose();
        intro = null;
        ClearSet();

        bool raidFallbackEligible = activeIsRaid && aborted && (abortReason == "timeout" || abortReason == "scene" || abortReason == "prep" || abortReason == "sky" || abortReason == "build" || abortReason == "skin" || abortReason == "pod" || abortReason == "lz" || abortReason == "intro" || abortReason == "briefing" || abortReason == "preload" || abortReason == "seat-setup");
        bool raidCompleted = activeIsRaid && keepPlaying && !aborted;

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
                DetachAudioListener(p, s.connection);
                continue;
            }
            s.released = true;
            bool sameLife = p.Role == s.stagedRole && p.LifeId == s.stagedLifeId;

            if (!sameLife)
            {
                if (s.armed) { try { p.Gravity = s.gravity; p.IsGodModeEnabled = s.god; p.SendHint("", .01f); } catch { } }
                DetachAudioListener(p, s.connection);
                continue;
            }

            try
            {
                if (aborted)
                {
                    if (raidFallbackEligible)
                    {
                        // Keep player in staged Tutorial briefly so GocSkills CommitDeployment immediately promotes them.
                        survivors.Add(p);
                    }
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
                        codaHandoverAllowed.Add(p);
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
                        // Manual standalone show on Spectator: restore to original role on completion.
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
            finally
            {
                if (s.armed) { try { p.Gravity = s.gravity; p.IsGodModeEnabled = s.god; } catch { } }
            }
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
        activeExpertAliveQuery = null;

        lastViewers = seats.Count;
        lastCreated = created;
        lastPrivateSpawns = privateSpawnCount;
        lastObserverAdds = privateObserverAddCount;
        lastDetaches = privateDetachCount;

        seats.Clear();
        audience.Clear();
        busy = false;
        if (!keepPlaying) ClearOwnedToysRegistry();

        if (wasRaid && cb != null)
        {
            // 0=Completed, 1=Cancelled, 2=SceneFailed, 3=TimedOut
            int outcomeCode = raidCompleted ? 0 : (abortReason == "timeout" ? 3 : (raidFallbackEligible ? 2 : 1));
            try { cb(cbGen, cbRaid, outcomeCode, survivors.ToArray(), abortReason ?? (raidCompleted ? "handoff" : "aborted")); }
            catch (Exception ex) { Note("Raid callback notice: " + ex.Message); }
        }
    }

    IEnumerator<float> Run(int id)
    {
        bool complete = false;
        bool finished = false;
        string abortWhy = null;
        float watchdogStart = Time.realtimeSinceStartup;
        float watchdogLimit = Config != null ? Config.WatchdogTimeoutSeconds : 85f;
        created = peak = 0; skyOff = false; InitGrid();

        try
        {
            try
            {
                Plane();
                hullRoot = Make(ship, Vector3.one, navy, moving: true, pivot: true);
                hullRoot.MovementSmoothing = 0;
            }
            catch (Exception ex) { Note("Prep fault " + ex); abortWhy = "prep"; yield break; }

            hullRoot.Position = Briefing.Runway;
            var skin = new List<PrimitiveObjectToy>(384);
            int openingCount = 0, airframeCount = 0;
            try { BuildScout(); BuildSky(); openingCount = staticQueue.Count; }
            catch (Exception ex) { Note("Sky fault " + ex); abortWhy = "sky"; yield break; }

            Action[] prep = { Ignite, BuildNose, BuildCanopy, BuildCollar, TailGate };
            for (int i = 0; i < prep.Length; i++)
            {
                if (id != sessionGeneration || !active) yield break;
                try
                {
                    int firstPart = items.Count;
                    prep[i]();
                    if (i > 0) for (int j = firstPart; j < items.Count; j++)
                    {
                        if (!(items[j] is PrimitiveObjectToy face) || (int)face.Flags == 0) continue;
                        if (i == 3 && face.Transform.localPosition.z > -4.1f) continue;
                        skin.Add(face);
                    }
                }
                catch (Exception ex) { Note("Build fault " + ex); abortWhy = "build"; yield break; }
                yield return Timing.WaitForOneFrame;
                if (id != sessionGeneration || !active) yield break;
            }

            for (int i = 0; i < panels.Count;)
            {
                if (id != sessionGeneration || !active) yield break;
                try
                {
                    for (int n = 0; n < 18 && i < panels.Count; n++, i++)
                    {
                        var x = panels[i];
                        var tile = Make(x.p, x.d, x.c, x.q, x.ball, disk: x.disk, parent: hullRoot.Transform);
                        if (x.c != 0xee525a && x.c != 0x41e6bd && x.c != 0xe1ffff &&
                            x.c != 0x157caa && x.c != 0x40ceff && x.c != ice) skin.Add(tile);
                    }
                }
                catch (Exception ex) { Note("Skin fault " + ex); abortWhy = "skin"; yield break; }
                yield return Timing.WaitForOneFrame;
                if (id != sessionGeneration || !active) yield break;
            }

            airframeCount = staticQueue.Count;
            landingBegin = retireAt = items.Count;
            int podEnd;
            try { BuildPod(); podEnd = staticQueue.Count; } catch (Exception ex) { Note("Pod fault " + ex); abortWhy = "pod"; yield break; }
            yield return Timing.WaitForOneFrame;
            if (id != sessionGeneration || !active) yield break;
            try { BuildLZ(); } catch (Exception ex) { Note("LZ fault " + ex); abortWhy = "lz"; yield break; }

            initialLoad = shipped + openingCount + Mathf.FloorToInt(.446f * (airframeCount - openingCount));
            flightLoad = shipped + airframeCount;
            podLoad = shipped + podEnd;

            try
            {
                intro = new Briefing(audience.Count, Note, skin, Exhaust, SpawnForAudience,
                    () => activeEmergencyBriefing || (activeExpertAliveQuery != null && !activeExpertAliveQuery()));
                intro.Prepare();
                PrepareScore();
            }
            catch (Exception ex) { Note("Intro setup fault " + ex); abortWhy = "intro"; yield break; }

            while (id == sessionGeneration && active && intro != null && intro.Remaining > 0)
            {
                try { intro.Flush(2); FlushStatic(1); } catch (Exception ex) { Note("Briefing fault " + ex); abortWhy = "briefing"; yield break; }
                yield return Timing.WaitForOneFrame;
                if (id != sessionGeneration || !active) yield break;
            }
            if (id != sessionGeneration || !active) yield break;

            Note($"Projection airframe net={hullRoot.Base.netId}");
            yield return Timing.WaitForSeconds(.35f);
            if (id != sessionGeneration || !active) yield break;

            try
            {
                foreach (var s in seats)
                {
                    var p = s.player;
                    if (s.left || s.released || !Present(p) || !p.IsAlive || p.Role != s.stagedRole || p.LifeId != s.stagedLifeId)
                    {
                        ReleaseSeat(s, false, true, true, true, "arm-invalid");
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

            if (audience.Count == 0) { Note("No viewers remaining at arming"); abortWhy = "no-viewers"; yield break; }

            Note("Viewers ready=" + audience.Count + " pieces=" + items.Count + " private=" + (UsePrivatePublishing && observerHooksReady));
            int frames = 0, prev = -1, lastCue = -1;
            string lastHud = null; float shown = -10;
            const float blackSeconds = 2f;
            float start = Time.realtimeSinceStartup + blackSeconds, nextHint = -1;
            evidence.WriteTicks("black-real");
            Note("BLACK begin seconds=2");
            bool started = false;
            int sampleCount = 0, livePeak = 0, baseLoad = shipped;
            bool airReady = false, chart = false, tail = false;
            float first = start; start += Briefing.AccessDuration + Briefing.Duration;
            Timing.RunCoroutine(StreamScore(first + 1f / 30f, musicGeneration));
            bool chase = false, firstPod = true;

            while (active && id == sessionGeneration && audience.Count > 0)
            {
                if (Time.realtimeSinceStartup - watchdogStart > watchdogLimit)
                {
                    abortWhy = "timeout";
                    Note("WATCHDOG limit reached");
                    break;
                }
                CheckPacing();
                showLoopActive = true;
                float now = Time.realtimeSinceStartup;
                float showTime = now - first, elapsed = showTime - Briefing.AccessDuration;
                bool insert = elapsed >= Briefing.PlotAt && elapsed < Briefing.Resume;
                float raw = insert ? Pass : elapsed < Briefing.PlotAt ? elapsed - Briefing.Pursuit : now - start;
                float t = Mathf.Clamp(raw, 0, End);
                int tick = (int)(Mathf.Max(0, showTime) * 30);
                bool duplicate = raw < End && (showTime < 0 || started) && tick == prev;
                if (elapsed >= 0 && raw < 0 && !duplicate)
                {
                    try
                    {
                        intro.Service(elapsed);
                        int curFrameSpawns = Time.frameCount == lastSpawnFrame ? frameSpawnsUsed : 0;
                        int sharedRem = Math.Max(0, 6 - curFrameSpawns);
                        float blend = .30f * Mathf.Clamp01(elapsed / 4.05f) + .50f * Mathf.Clamp01((elapsed - 4.94f) / 4.55f)
                                    + .20f * Mathf.Clamp01((elapsed - 8.17f) / 1.40f);
                        int wanted = baseLoad + Mathf.CeilToInt((initialLoad - baseLoad) * blend);
                        int due = wanted - shipped;
                        if (due > 0)
                        {
                            bool urgent = elapsed > 9.44f || due > 12;
                            int cap = urgent ? Math.Max(sharedRem, 6) : sharedRem;
                            int emit = Math.Min(due, cap);
                            if (emit > 0) FlushStatic(emit);
                        }
                    }
                    catch (Exception ex) { Note("Preload fault " + ex); abortWhy = "preload"; break; }
                }
                if (duplicate)
                {
                    yield return Timing.WaitForOneFrame;
                    if (id != sessionGeneration || !active) yield break;
                    continue;
                }
                prev = tick;
                try
                {
                    if (showTime >= 0 && !started)
                    {
                        StartPacing();
                        evidence.WriteTicks("cue-real");
                        started = true; Note("SHOW begin");
                    }
                    string prompt = null;
                    Vector3 eye; Quaternion q;
                    if (raw < 0)
                    {
                        if (elapsed < 0) eye = intro.Access(showTime, out q, out prompt);
                        else
                        {
                            intro.ReleaseAccess(showTime);
                            eye = intro.Step(elapsed, out q, out prompt);
                        }
                        livePeak = Math.Max(livePeak, intro.Live + shipped);
                    }
                    else
                    {
                        if (!chase)
                        {
                            if (shipped < initialLoad) throw new Exception("Missed handoff");
                            if (intro != null && intro.Remaining > 0)
                            {
                                int residual = intro.Remaining;
                                while (intro.Remaining > 0) intro.Flush(4);
                                Note($"Intro queue drained before chase ({residual})");
                            }
                            Note($"Shared airframe net={hullRoot.Base.netId}"); chase = true; Note($"CHASE at={elapsed:F3} staged={shipped} combinedPeak={livePeak}");
                            evidence.WriteTicks("chase-real");
                        }
                        if (insert)
                        {
                            if (!chart)
                            {
                                chart = true;
                                hullRoot.Position = Briefing.Runway; hullRoot.Rotation = Quaternion.identity;
                                foreach (var r in ribbons) r.Position = LZHidden;
                                foreach (var m in iceMist) m.Position = LZHidden;
                                Note($"VECTOR at={elapsed:F3} net={hullRoot.Base.netId}");
                            }
                            float passTime = elapsed - Briefing.PlotAt;
                            eye = intro.Step(Mathf.Max(10, passTime + 10), out q, out prompt);
                            ProjectionRun(passTime);
                        }
                        else
                        {
                            if (t < Pass)
                            {
                                if (t > .26f) intro.CloseSeal();
                                intro.StageCabin(9.92f, t);
                            }
                            else
                            {
                                if (!tail)
                                {
                                    tail = true;
                                    hullRoot.Position = ship; hullRoot.Rotation = Quaternion.identity;
                                    pod.Position = PodAt(Pass); pod.Rotation = Attitude(Pass);
                                    stage = 1;
                                    ConfigureExhaustForShot(1);
                                    Note($"TAIL at={elapsed:F3} net={hullRoot.Base.netId} pod={pod.Base.netId}");
                                }
                                if (intro != null && intro.RetireOffscreen()) { intro.Dispose(); intro = null; }
                            }
                            eye = View(t, out q);
                            int cue = Shot(t) * 100 + Line(t) * 10 + (t >= 8.16f && t < Crossing ? 1000 : 0);
                            if (cue != lastCue || t >= nextHint)
                            {
                                string hud = Display(t);
                                if (hud != lastHud || t - shown >= 3.3f) { prompt = lastHud = hud; shown = t; }
                                nextHint = t + (Shot(t) == 7 ? .72f : Shot(t) == 6 ? .86f : 3.4f);
                                if (cue != lastCue) Note($"at {t:F3} shot={Shot(t)} subtitle={Line(t)} live={shipped - (landingBegin - retireAt)}");
                                lastCue = cue;
                            }
                        }
                    }

                    if (speaker != null && (speaker.Position - eye).sqrMagnitude > 196f * 196f) speaker.Position = eye;
                    var e = q.eulerAngles;
                    var look = new Vector2(-Mathf.DeltaAngle(0, e.x), e.y);
                    foreach (var s in seats)
                    {
                        if (s.left || s.released) continue;
                        var p = s.player;
                        var conn = s.connection ?? p?.ConnectionToClient;
                        if (p == null || p.IsDestroyed || !p.IsReady || conn == null || !conn.isReady || !p.IsAlive || p.Role != s.stagedRole || p.LifeId != s.stagedLifeId)
                        {
                            bool notReady = p != null && !p.IsDestroyed && (!p.IsReady || conn == null || !conn.isReady) && p.Role == s.stagedRole && p.LifeId == s.stagedLifeId;
                            ReleaseSeat(s, restoreTransform: notReady, restoreStagedRole: notReady, detachPrivate: true, removeAudio: true, why: notReady ? "not-ready" : "invalid");
                            continue;
                        }
                        if (s.pendingRoleCheck) { s.pendingRoleCheck = false; continue; }
                        var pos = eye - P(0, s.offset, 0);
                        if ((pos - p.Position).sqrMagnitude > .000008f) { p.Position = pos; s.writes++; }
                        if (Quaternion.Angle(p.Camera.rotation, q) > .05f) p.LookRotation = look;
                        if (prompt != null) { p.SendHint(prompt, 4.1f); s.hints++; }
                    }

                    if (chase)
                    {
                        GridFrame(tick - (int)(30 * Briefing.AccessDuration), elapsed - Briefing.Pursuit, eye, q);
                        if (!airReady && shipped >= flightLoad) { airReady = true; Note($"HULL ready={elapsed:F3} shipped={shipped}"); }
                        if (!insert)
                        {
                            if (t < Fall) SkyMotion(raw);
                            if (t > Fall - .5f) Descent(t, eye, q);
                            if (t >= Pass) PodMotion(t);
                            if (t >= Release && firstPod) { firstPod = false; Note($"EJECT at={elapsed:F3} pod={pod.Base.netId}"); }
                            if (started && sampleCount < samples.Length) samples[sampleCount++] = new Sample
                            {
                                t = t, shot = Shot(t), line = Line(t), live = shipped - (landingBegin - retireAt), eye = eye,
                                shell = pod.Position, jet = JetAt(t), forward = q * Vector3.forward, sent = shipped, near = nearWrites,
                                far = backgroundWrites, held = skips, hot = pressure ? 1 : 0, requested = frontMask, sentMask = liveMask,
                                heldMask = skippedMask, farMask = backgroundMask, gap = frameGap,
                                angles = (t >= Fall ? pod.Rotation : t >= Contact ? hullRoot.Rotation : scout.Rotation).eulerAngles
                            };
                        }
                        RecordCells(elapsed, insert);
                    }
                    if (started) { frames++; flushDue = pacedHost != null; }
                    if (raw >= End) { complete = true; break; }
                }
                catch (Exception ex) { Note("Scene fault " + ex); abortWhy = "scene"; break; }
                yield return Timing.WaitForOneFrame;
                if (id != sessionGeneration || !active) yield break;
            }

            if (id != sessionGeneration) yield break;
            int nView = audience.Count;
            var roster = seats.ToArray();
            if (complete) HideCapsule();
            Finish(keepPlaying: complete, aborted: !complete, abortReason: abortWhy);
            finished = true;
            evidence.WriteTicks("ended-real");
            yield return Timing.WaitForOneFrame;
            if (id != sessionGeneration) yield break;
            GridReport();
            yield return Timing.WaitForOneFrame;
            if (id != sessionGeneration) yield break;
            SaveSamples(sampleCount);
            var lines = new System.Text.StringBuilder(roster.Length * 64);
            foreach (var s in roster) lines.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(" Seat ").Append(s.seat)
                .Append(" present=").Append(!s.left).Append(" writes=").Append(s.writes).Append(" hints=").Append(s.hints).Append('\n');
            evidence.AppendStatus(lines.ToString());
            int retireCount = leaving.Count;
            while (id == sessionGeneration && leaving.Count > 0)
            {
                yield return Timing.WaitForOneFrame;
                if (id != sessionGeneration) yield break;
                Reclaim(6);
            }
            Note($"PRIVATE spawns={lastPrivateSpawns} observerAdds={lastObserverAdds} detaches={lastDetaches} budgetOverruns={frameBudgetOverruns} prepMaxFrameSpawns={prepMaxFrameSpawns} showMaxFrameSpawns={showMaxFrameSpawns} totalOwned={ownedToys.Count}");
            Note("AFTER handoff objects=" + retireCount + " remaining=" + leaving.Count);
            Note((complete ? "SHOW complete" : "SHOW aborted") + " frames=" + frames + " peak=" + peak + " created=" + created + " live=" + items.Count + " viewers=" + nView);
        }
        finally
        {
            if (id == sessionGeneration && !finished)
            {
                Finish(keepPlaying: false, aborted: true, abortReason: abortWhy ?? "interrupted");
            }
        }
    }
}
