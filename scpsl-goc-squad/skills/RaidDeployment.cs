using System;
using System.Collections.Generic;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using MapGeneration;
using Mirror;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using PlayerRoles.Spectating;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public sealed partial class GocSkills
{
    internal enum AssignmentSource { Manual, Automatic, Succession }

    internal Player ReservedSeatPlayer(int slotNumber)
    {
        var seats = campaign.Seats;
        for (int i = 0; i < seats.Length; i++)
            if (seats[i] != null && seats[i].Reserved && !seats[i].Released && seats[i].Number == slotNumber)
                return seats[i].Player;
        return null;
    }

    bool IsReservedSeat(Player p)
    {
        if (p == null) return false;
        var seats = campaign.Seats;
        for (int i = 0; i < seats.Length; i++)
            if (seats[i] != null && seats[i].Reserved && !seats[i].Released && !seats[i].Committed && seats[i].Player == p)
                return true;
        return false;
    }

    bool IsReservedSlotNumber(int slotNumber)
    {
        if (campaign.Raid != RaidPhase.Reserved && campaign.Raid != RaidPhase.Cinematic && campaign.Raid != RaidPhase.Deploying)
            return false;
        var seats = campaign.Seats;
        for (int i = 0; i < seats.Length; i++)
            if (seats[i] != null && seats[i].Reserved && !seats[i].Released && !seats[i].Committed && seats[i].Number == slotNumber)
                return true;
        return false;
    }

    bool HasAnyManualMember()
    {
        for (int i = 1; i <= 4; i++)
            if (slots[i] != null && slots[i].Valid) return true;
        return false;
    }

    const string SharedPendingSeatRestoresKey = "GocSkills.PendingSeatRestores";
    readonly Dictionary<long, Dictionary<Player, int>> stagedLivesByRaid = new Dictionary<long, Dictionary<Player, int>>(8);

    static List<object[]> GetSharedPendingSeatRestores()
    {
        if (AppDomain.CurrentDomain.GetData(SharedPendingSeatRestoresKey) is List<object[]> existing)
            return existing;
        var created = new List<object[]>(8);
        AppDomain.CurrentDomain.SetData(SharedPendingSeatRestoresKey, created);
        return created;
    }

    static void ClearSharedPendingSeatRestores()
    {
        var list = GetSharedPendingSeatRestores();
        lock (list) list.Clear();
    }

    void RecordStagedLifeForRaid(long raidId, Player p, int lifeId)
    {
        if (raidId <= 0 || p == null || lifeId == 0) return;
        if (!stagedLivesByRaid.TryGetValue(raidId, out var map))
        {
            if (stagedLivesByRaid.Count >= 16) stagedLivesByRaid.Clear();
            map = new Dictionary<Player, int>(4);
            stagedLivesByRaid[raidId] = map;
        }
        map[p] = lifeId;
    }

    void TryRestoreStagedSeatOrQueue(Player p, int stagedLife, string reason)
    {
        if (p == null || p.IsDestroyed) return;
        if (p.Role != RoleTypeId.Tutorial) return;
        if (stagedLife == 0 || p.LifeId != stagedLife) return;

        bool ready = p.IsReady && p.Connection is NetworkConnectionToClient conn && conn.isReady;
        if (ready)
        {
            try { p.SetRole(RoleTypeId.Spectator, RoleChangeReason.None, RoleSpawnFlags.None); }
            catch (Exception ex) { Log.Warn($"[GocSkills] Seat rollback to Spectator threw ({reason}): {ex.Message}"); }
            if (p.Role != RoleTypeId.Tutorial || p.LifeId != stagedLife)
                return;
        }

        // Persist in AppDomain so hot-reloading GocSkills seamlessly inherits and drains pending Tutorial restores.
        var list = GetSharedPendingSeatRestores();
        lock (list)
        {
            for (int i = 0; i < list.Count; i++)
                if (ReferenceEquals(list[i][0], p) && (int)list[i][1] == stagedLife)
                    return;
            list.Add(new object[] { p, stagedLife, Now + 30f, reason });
        }
        Log.Warn($"[GocSkills] Queued staged Tutorial seat for Spectator rollback ({reason}, life={stagedLife}).");
    }

    internal void RestoreStagedSeatsToSpectator(string reason)
    {
        var c = campaign;
        var seen = new HashSet<Player>();
        for (int i = 0; i < c.Seats.Length; i++)
        {
            var s = c.Seats[i];
            if (s == null || s.Committed || s.Player == null) continue;
            if (s.StagedLife != 0 && s.Player.Role == RoleTypeId.Tutorial && s.Player.LifeId == s.StagedLife)
            {
                if (seen.Add(s.Player))
                    TryRestoreStagedSeatOrQueue(s.Player, s.StagedLife, reason);
            }
        }
        lock (arrivalQueueLock)
        {
            foreach (var res in pendingArrivalResults)
            {
                if (res?.SurvivingPlayers == null) continue;
                stagedLivesByRaid.TryGetValue(res.RaidId, out var raidMap);
                for (int i = 0; i < res.SurvivingPlayers.Length; i++)
                {
                    var p = res.SurvivingPlayers[i];
                    if (p == null || !seen.Add(p)) continue;
                    int stagedLife = 0;
                    for (int k = 0; k < c.Seats.Length; k++)
                        if (c.Seats[k]?.Player == p && c.Seats[k].StagedLife != 0) { stagedLife = c.Seats[k].StagedLife; break; }
                    if (stagedLife == 0 && raidMap != null) raidMap.TryGetValue(p, out stagedLife);
                    if (stagedLife != 0 && p.Role == RoleTypeId.Tutorial && p.LifeId == stagedLife)
                        TryRestoreStagedSeatOrQueue(p, stagedLife, reason + "-queued");
                }
            }
        }
    }

    void DrainPendingSeatRestores(float now)
    {
        var list = GetSharedPendingSeatRestores();
        List<object[]> snapshot;
        lock (list)
        {
            if (list.Count == 0) return;
            snapshot = new List<object[]>(list);
        }
        var toRemove = new List<object[]>();
        for (int i = 0; i < snapshot.Count; i++)
        {
            var entry = snapshot[i];
            var p = entry[0] as Player;
            int stagedLife = (int)entry[1];
            float expiresAt = (float)entry[2];
            string reason = entry[3] as string ?? "";

            if (p == null || p.IsDestroyed || p.Role != RoleTypeId.Tutorial || p.LifeId != stagedLife)
            {
                toRemove.Add(entry);
                continue;
            }
            if (now > expiresAt)
            {
                Log.Warn($"[GocSkills] PendingSeatRestore expired after 30s TTL ({reason}, player={p.Nickname}, role={p.Role}, life={p.LifeId}).");
                toRemove.Add(entry);
                continue;
            }
            if (!p.IsReady || !(p.Connection is NetworkConnectionToClient conn) || !conn.isReady)
                continue;
            try { p.SetRole(RoleTypeId.Spectator, RoleChangeReason.None, RoleSpawnFlags.None); }
            catch (Exception ex) { Log.Warn($"[GocSkills] PendingSeatRestore retry failed ({reason}): {ex.Message}"); }
            if (p.Role != RoleTypeId.Tutorial || p.LifeId != stagedLife)
                toRemove.Add(entry);
        }
        if (toRemove.Count > 0)
        {
            lock (list)
            {
                for (int i = 0; i < toRemove.Count; i++) list.Remove(toRemove[i]);
            }
        }
    }

    void AbortRaidAndPendingRescue(string detail)
    {
        var c = campaign;
        RestoreStagedSeatsToSpectator("raid-aborted");
        for (int i = 0; i < c.Seats.Length; i++)
        {
            if (c.Seats[i] != null) { c.Seats[i].Reserved = false; c.Seats[i].Released = true; }
        }
        c.Raid = RaidPhase.Aborted;
        c.LandingPoints = null;
        if (!c.RescueCommitted && (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted))
            CommitRescue(RescuePhase.Abandoned, detail, c.Expert);
    }

    void BeginRaidRecruitment(bool skipCinematic = false)
    {
        var c = campaign;
        if (c.Ending || c.DeploymentCommitted) return;
        if (Config.Raid.PreferManualAssignment && HasAnyManualMember())
        {
            c.ManualOverride = true;
            c.Raid = RaidPhase.Aborted;
            Log.Info("[GocSkills] Automatic raid skipped because manual GOC members are already active.");
            return;
        }
        c.RaidId = ++nextRaidId;
        c.Raid = RaidPhase.Recruiting;
        c.RecruitDeadline = Now + Config.Raid.RecruitmentSeconds;
        EmitRaid(RaidRequested);
        TryReserveAndLaunch(Now, deadlineReached: skipCinematic, skipCinematic: skipCinematic);
    }

    List<Player> GatherRaidCandidates()
    {
        var list = new List<(Player player, float wait, int tie)>(16);
        foreach (var p in Player.List)
        {
            if (p == null || p.IsDestroyed || !p.IsReady || p.IsHost || p.IsNpc || p.IsDummy) continue;
            if (!(p.Connection is NetworkConnectionToClient conn) || !conn.isReady) continue;
            if (p.Role != RoleTypeId.Spectator || p.IsOverwatchEnabled) continue;
            if (!(p.RoleBase is SpectatorRole sr) || !sr.ReadyToRespawn) continue;
            if (Find(p) != null || IsReservedSeat(p) || p == campaign.Expert ||
                (Config.Negotiation.ExcludeDeadNegotiatorFromRaid && p == campaign.ExcludedRaidPlayer)) continue;
            list.Add((p, sr.ActiveTime, randomSource(100000)));
        }
        list.Sort((a, b) =>
        {
            int cmp = b.wait.CompareTo(a.wait);
            return cmp != 0 ? cmp : a.tie.CompareTo(b.tie);
        });
        var result = new List<Player>(list.Count);
        for (int i = 0; i < list.Count; i++) result.Add(list[i].player);
        return result;
    }

    void TryReserveAndLaunch(float now, bool deadlineReached, bool skipCinematic)
    {
        var c = campaign;
        if (c.Ending || c.Raid != RaidPhase.Recruiting) return;
        if (Config.Raid.PreferManualAssignment && HasAnyManualMember())
        {
            c.ManualOverride = true;
            c.Raid = RaidPhase.Aborted;
            return;
        }

        var candidates = GatherRaidCandidates();
        int maxWanted = Config.Raid.MaximumSize;
        int minWanted = Config.Raid.MinimumSize;
        if (candidates.Count < maxWanted && !deadlineReached) return;
        if (candidates.Count < minWanted)
        {
            Log.Info($"[GocSkills] Raid {c.RaidId} aborted: {candidates.Count} candidates < minimum {minWanted}.");
            AbortRaidAndPendingRescue("候选人数不足，急袭取消");
            return;
        }

        int count = Math.Min(maxWanted, candidates.Count);
        Array.Clear(c.Seats, 0, c.Seats.Length);
        var order = Config.Raid.NormalizedSlotOrder;
        for (int i = 0; i < count; i++)
        {
            var p = candidates[i];
            c.Seats[i] = new RaidSeat
            {
                Number = order[i],
                Player = p,
                Generation = c.Generation,
                ReservedLife = p.LifeId,
                Reserved = true
            };
        }
        // Compute ONE immutable landing table (with per-seat validity flags) shared between cinematic and CommitDeployment.
        c.LandingPoints = Config.Raid.UseGateALanding ? ResolveLandingPoints(count) : Array.Empty<LandingSlot>();
        c.Raid = RaidPhase.Reserved;

        if (!skipCinematic && Config.Raid.AllowCinematic && arrivalProvider != null)
        {
            if (TryLaunchArrivalCinematic(now)) return;
        }
        CommitDeployment();
    }

    bool TryLaunchArrivalCinematic(float now)
    {
        var c = campaign;
        var activeSeats = new List<ArrivalSeatSnapshot>(4);
        for (int i = 0; i < c.Seats.Length; i++)
        {
            var s = c.Seats[i];
            if (s != null && s.Reserved && !s.Released && s.Player != null && !s.Player.IsDestroyed)
            {
                activeSeats.Add(new ArrivalSeatSnapshot
                {
                    SlotNumber = s.Number,
                    Player = s.Player,
                    ReservedLife = s.ReservedLife
                });
            }
        }
        if (activeSeats.Count == 0) return false;

        Vector3[] validatedCoords = Array.Empty<Vector3>();
        if (c.LandingPoints != null && c.LandingPoints.Length > 0)
        {
            bool allValid = true;
            for (int i = 0; i < c.LandingPoints.Length; i++) if (!c.LandingPoints[i].Valid) { allValid = false; break; }
            if (allValid)
            {
                validatedCoords = new Vector3[c.LandingPoints.Length];
                for (int i = 0; i < c.LandingPoints.Length; i++) validatedCoords[i] = c.LandingPoints[i].Position;
            }
        }

        var req = new ArrivalRequest
        {
            Generation = c.Generation,
            RaidId = c.RaidId,
            Reason = c.Reason,
            Briefing = c.Briefing,
            ExpertAlive = ExpertValid(),
            Seats = activeSeats.ToArray(),
            ControlDeadline = now + Config.Raid.CinematicTimeoutSeconds,
            ValidatedLandingPoints = validatedCoords,
            IsExpertAliveQuery = ExpertValid
        };

        c.Raid = RaidPhase.Cinematic;
        c.ArrivalDeadline = req.ControlDeadline;

        c.StagingCinematic = true;
        try
        {
            bool accepted = arrivalProvider.TryBegin(req, EnqueueArrivalResult);
            if (!accepted)
            {
                c.Raid = RaidPhase.Reserved;
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn("[GocSkills] Arrival provider failed on TryBegin, falling back to direct deploy: " + ex.Message);
            CancelCinematicForFallback(arrivalProvider, c.RaidId);
            c.Raid = RaidPhase.Reserved;
            return false;
        }
        finally
        {
            c.StagingCinematic = false;
        }
    }

    internal void CancelCinematicForFallback(IGocArrival provider, long raidId)
    {
        var c = campaign;
        c.ExpectingFallbackRestore = true;
        try
        {
            if (provider != null && raidId > 0)
            {
                try { provider.Cancel(raidId); } catch { }
            }
        }
        finally
        {
            c.ExpectingFallbackRestore = false;
        }
        // Drop any synchronous Cancelled callback produced by our own fallback cancel so CommitDeployment proceeds cleanly.
        lock (arrivalQueueLock)
        {
            if (pendingArrivalResults.Count > 0)
            {
                var keep = new Queue<ArrivalResult>(pendingArrivalResults.Count);
                while (pendingArrivalResults.Count > 0)
                {
                    var item = pendingArrivalResults.Dequeue();
                    if (item.RaidId != raidId || item.Outcome != ArrivalOutcome.Cancelled) keep.Enqueue(item);
                }
                while (keep.Count > 0) pendingArrivalResults.Enqueue(keep.Dequeue());
            }
        }
    }

    void RestoreStaleCallbackSurvivors(ArrivalResult res)
    {
        if (res?.SurvivingPlayers == null) return;
        if (!stagedLivesByRaid.TryGetValue(res.RaidId, out var raidMap)) return;
        for (int i = 0; i < res.SurvivingPlayers.Length; i++)
        {
            var sp = res.SurvivingPlayers[i];
            if (sp == null || sp.IsDestroyed) continue;
            // ONLY restore the exact Tutorial LifeId originally staged by this cancelled/stale RaidId;
            // never touch a brand-new unrelated Tutorial life!
            if (raidMap.TryGetValue(sp, out int expectedStagedLife) && expectedStagedLife != 0 &&
                sp.Role == RoleTypeId.Tutorial && sp.LifeId == expectedStagedLife &&
                Find(sp) == null && !IsReservedSeat(sp))
            {
                TryRestoreStagedSeatOrQueue(sp, expectedStagedLife, "stale-arrival-callback");
            }
        }
    }

    void FinishCinematic(ArrivalResult res)
    {
        var c = campaign;
        if (res == null) return;
        if (c.Ending || roundFinished || res.Generation != c.Generation || res.RaidId != c.RaidId)
        {
            RestoreStaleCallbackSurvivors(res);
            return;
        }
        if (c.Raid != RaidPhase.Cinematic || c.DeploymentCommitted) return;

        // Explicit cancellation MUST abort rather than silently deploying released players.
        if (res.Outcome == ArrivalOutcome.Cancelled)
        {
            Log.Info($"[GocSkills] Raid {c.RaidId} cinematic cancelled ({res.Reason}); aborting deployment.");
            AbortRaidAndPendingRescue("入场演出已取消");
            return;
        }

        // Distinguish null (fallback to all still-valid reserved seats) from empty array (0 survivors).
        if (res.SurvivingPlayers != null)
        {
            if (res.SurvivingPlayers.Length == 0)
            {
                Log.Info($"[GocSkills] Raid {c.RaidId} finished with 0 surviving viewers; aborting deployment.");
                AbortRaidAndPendingRescue("无存续急袭观众");
                return;
            }
            var set = new HashSet<Player>(res.SurvivingPlayers);
            for (int i = 0; i < c.Seats.Length; i++)
            {
                var s = c.Seats[i];
                if (s != null && s.Reserved && !s.Released && !set.Contains(s.Player))
                {
                    if (s.Player != null && !s.Player.IsDestroyed && s.StagedLife != 0 &&
                        s.Player.Role == RoleTypeId.Tutorial && s.Player.LifeId == s.StagedLife)
                        TryRestoreStagedSeatOrQueue(s.Player, s.StagedLife, "cinematic-excluded-seat");
                    s.Released = true;
                    s.Reserved = false;
                }
            }
        }
        else if (res.Outcome == ArrivalOutcome.Completed)
        {
            Log.Warn($"[GocSkills] Raid {c.RaidId} Completed without SurvivingPlayers list; aborting safely.");
            AbortRaidAndPendingRescue("入场交接名单缺失");
            return;
        }

        CommitDeployment();
    }

    internal bool ForceDeployNow(out string response)
    {
        var c = campaign;
        if (c.Ending || roundFinished) { response = "当前回合已结束"; return false; }
        if (c.DeploymentCommitted) { response = "本回合急袭小队已完成部署"; return false; }
        if (c.Raid == RaidPhase.Cinematic && arrivalProvider != null)
        {
            CancelCinematicForFallback(arrivalProvider, c.RaidId);
            CommitDeployment();
            response = c.Raid == RaidPhase.Active ? "已跳过入场动画并立即部署急袭小队" : "入场取消后无有效候选，急袭已中止";
            return c.Raid == RaidPhase.Active;
        }
        if (c.Raid == RaidPhase.Recruiting)
        {
            TryReserveAndLaunch(Now, deadlineReached: true, skipCinematic: true);
            response = c.Raid == RaidPhase.Active ? "已立即部署急袭小队" : $"当前急袭阶段：{c.Raid}";
            return c.Raid == RaidPhase.Active;
        }
        if (c.Raid == RaidPhase.None)
        {
            if (!c.BreachCommitted) TryBreak(BreachReason.Administrative, c.Generation, deferRecruitment: false, skipCinematic: true);
            else BeginRaidRecruitment(skipCinematic: true);
            if (c.Raid == RaidPhase.Recruiting) TryReserveAndLaunch(Now, deadlineReached: true, skipCinematic: true);
            response = c.Raid == RaidPhase.Active ? "已强制触发并立即部署急袭小队" : $"当前急袭阶段：{c.Raid}";
            return c.Raid == RaidPhase.Active;
        }
        response = $"当前急袭阶段：{c.Raid}";
        return false;
    }

    void CommitDeployment()
    {
        var c = campaign;
        if (c.Ending || roundFinished || c.DeploymentCommitted) return;
        int commitGen = c.Generation;
        long commitRaidId = c.RaidId;
        c.DeploymentCommitted = true;
        c.Raid = RaidPhase.Deploying;

        int deployedCount = 0;
        try
        {
            // Phase 1: Pre-validate all eligible seats & ensure Commander slot 01 exists among survivors.
            var eligible = new List<(RaidSeat seat, int seatIndex)>(4);
            for (int i = 0; i < c.Seats.Length; i++)
            {
                var seat = c.Seats[i];
                if (seat == null || !seat.Reserved || seat.Released) continue;
                var p = seat.Player;
                if (p == null || p.IsDestroyed)
                { seat.Released = true; seat.Reserved = false; continue; }
                bool connReady = p.IsReady && p.Connection is NetworkConnectionToClient conn && conn.isReady;
                if (!connReady)
                {
                    if (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife)
                        TryRestoreStagedSeatOrQueue(p, seat.StagedLife, "deploy-not-ready");
                    seat.Released = true; seat.Reserved = false; continue;
                }
                // Strictly validate life ownership: must match either StagedLife (Tutorial) or ReservedLife (Spectator).
                bool validLife = (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife) ||
                                 (p.Role == RoleTypeId.Spectator && p.LifeId == seat.ReservedLife);
                if (!validLife)
                { seat.Released = true; seat.Reserved = false; continue; }
                if (IsNegotiator(p) || Find(p) != null)
                {
                    if (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife)
                        TryRestoreStagedSeatOrQueue(p, seat.StagedLife, "deploy-conflict");
                    seat.Released = true; seat.Reserved = false; continue;
                }
                // Skip if slot is already held by a valid manual GOC member.
                if (slots[seat.Number] != null && slots[seat.Number].Valid)
                {
                    if (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife)
                        TryRestoreStagedSeatOrQueue(p, seat.StagedLife, "deploy-slot-taken");
                    seat.Released = true; seat.Reserved = false; continue;
                }
                eligible.Add((seat, i));
            }

            if (eligible.Count == 0) return;

            // Guarantee slot 01 (Commander) leadership if original 01 dropped out during cinematic.
            bool hasCommander = false;
            for (int i = 0; i < eligible.Count; i++)
                if (eligible[i].seat.Number == 1) { hasCommander = true; break; }
            if (!hasCommander && (slots[1] == null || !slots[1].Valid))
            {
                eligible.Sort((a, b) => a.seat.Number.CompareTo(b.seat.Number));
                eligible[0].seat.Number = 1;
            }

            var landing = c.LandingPoints ?? Array.Empty<LandingSlot>();
            var targetRole = Config.Raid.ParsedCombatRole;

            // Phase 2: Per-seat transactional re-validation + SetRole + GOC assignment with verified rollback.
            for (int k = 0; k < eligible.Count; k++)
            {
                if (c.Ending || roundFinished || c.Generation != commitGen) break;
                var seat = eligible[k].seat;
                int seatIdx = eligible[k].seatIndex;
                var p = seat.Player;
                try
                {
                    if (!seat.Reserved || seat.Released || p == null || p.IsDestroyed)
                    {
                        seat.Released = true; seat.Reserved = false;
                        continue;
                    }
                    bool connReady = p.IsReady && p.Connection is NetworkConnectionToClient pConn && pConn.isReady;
                    if (!connReady)
                    {
                        if (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife)
                            TryRestoreStagedSeatOrQueue(p, seat.StagedLife, "deploy-phase2-not-ready");
                        seat.Released = true; seat.Reserved = false;
                        continue;
                    }
                    // Re-validate life & role ownership right before SetRole (guards against synchronous mutations from earlier seats!).
                    bool stillValidLife = (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife) ||
                                          (p.Role == RoleTypeId.Spectator && p.LifeId == seat.ReservedLife);
                    if (!stillValidLife || IsNegotiator(p) || Find(p) != null || (slots[seat.Number] != null && slots[seat.Number].Valid))
                    {
                        if (p.Role == RoleTypeId.Tutorial && seat.StagedLife != 0 && p.LifeId == seat.StagedLife)
                            TryRestoreStagedSeatOrQueue(p, seat.StagedLife, "deploy-phase2-stale");
                        seat.Released = true; seat.Reserved = false;
                        continue;
                    }

                    int preLife = p.LifeId;
                    RoleTypeId prevRole = p.Role;

                    try
                    {
                        p.SetRole(targetRole, RoleChangeReason.Respawn, RoleSpawnFlags.All);
                    }
                    catch (Exception ex)
                    {
                        Log.Warn($"[GocSkills] Raid seat {seat.Number} SetRole threw for {p.Nickname}: {ex.Message}");
                    }
                    if (c.Ending || roundFinished || c.Generation != commitGen)
                    {
                        if (!p.IsDestroyed && p.Role == RoleTypeId.Tutorial)
                            TryRestoreStagedSeatOrQueue(p, seat.StagedLife, "deploy-interrupted");
                        break;
                    }

                    if (!Alive(p) || !p.IsHuman || p.Role != targetRole || p.LifeId == preLife)
                    {
                        Log.Warn($"[GocSkills] Raid seat {seat.Number} role spawn rejected/redirected ({p.Role}) for {p.Nickname}; rolling back to Spectator.");
                        if (!p.IsDestroyed && (p.Role == RoleTypeId.Tutorial || p.Role != prevRole))
                        {
                            if (p.Role == RoleTypeId.Tutorial)
                                TryRestoreStagedSeatOrQueue(p, seat.StagedLife != 0 ? seat.StagedLife : p.LifeId, "deploy-role-rejected");
                            else if (p.IsReady)
                                try { p.SetRole(RoleTypeId.Spectator, RoleChangeReason.None, RoleSpawnFlags.None); } catch { }
                        }
                        seat.Released = true; seat.Reserved = false;
                        continue;
                    }

                    if (Config.Raid.UseGateALanding && seatIdx < landing.Length && landing[seatIdx].Valid)
                    {
                        try { p.Position = landing[seatIdx].Position; } catch { }
                    }

                    bool assigned = false;
                    string msg = "";
                    try { assigned = TryAssignInternal(p, seat.Number, AssignmentSource.Automatic, c.RaidId, out msg); }
                    catch (Exception ex) { msg = ex.Message; }

                    if (assigned)
                    {
                        seat.Committed = true;
                        seat.Reserved = false;
                        deployedCount++;
                    }
                    else
                    {
                        Log.Warn($"[GocSkills] Raid seat {seat.Number} assign failed for {p.Nickname}: {msg}; rolling back role.");
                        if (!p.IsDestroyed && p.IsReady)
                        {
                            try { p.SetRole(RoleTypeId.Spectator, RoleChangeReason.None, RoleSpawnFlags.None); } catch { }
                            if (p.Role == RoleTypeId.Tutorial)
                                TryRestoreStagedSeatOrQueue(p, p.LifeId, "deploy-assign-failed");
                        }
                        seat.Released = true; seat.Reserved = false;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn($"[GocSkills] Unexpected seat {seat.Number} deployment fault: {ex.Message}");
                    if (p != null && !p.IsDestroyed && p.Role == RoleTypeId.Tutorial)
                        TryRestoreStagedSeatOrQueue(p, seat.StagedLife != 0 ? seat.StagedLife : p.LifeId, "deploy-exception");
                    seat.Released = true; seat.Reserved = false;
                }
            }

            // Final check: if slot 01's SetRole failed while another seat succeeded, promote first survivor to 01
            // (ONLY if this commit transaction is still the active round/generation!).
            if (!c.Ending && !roundFinished && c.Generation == commitGen && c.RaidId == commitRaidId &&
                deployedCount > 0 && (slots[1] == null || !slots[1].Valid))
            {
                for (int i = 2; i <= 4; i++)
                {
                    var heir = slots[i];
                    if (heir == null || !heir.Valid) continue;
                    slots[i] = null;
                    slots[1] = heir;
                    heir.Number = 1;
                    Register(heir);
                    heir.Suited = Wear(heir.Owner, 1) || heir.Suited;
                    break;
                }
            }
        }
        finally
        {
            bool invalidated = c.Ending || roundFinished || c.Generation != commitGen || c.RaidId != commitRaidId;
            if (invalidated)
            {
                // Round ended, restarted, or campaign reset mid-deployment: never overwrite new/ended state or emit RaidDeployed!
                RestoreStagedSeatsToSpectator("deploy-invalidated-mid-commit");
            }
            else if (deployedCount == 0)
            {
                AbortRaidAndPendingRescue("急袭部署失败，无有效成员落地");
            }
            else
            {
                c.Raid = RaidPhase.Active;
                EmitRaid(RaidDeployed);
                if (c.Rescue == RescuePhase.Pending && ExpertValid())
                {
                    for (int k = 1; k <= 4; k++)
                        if (slots[k] != null && slots[k].Valid)
                            Hint(slots[k].Owner, $"谈判专家存活（{c.Expert.Zone}）· 汇合并护送撤离 · .goc rescue 查看", 5f);
                }
            }
        }
    }

    void TickRaid(float now)
    {
        var c = campaign;
        if (c.Raid == RaidPhase.Recruiting)
        {
            TryReserveAndLaunch(now, deadlineReached: now >= c.RecruitDeadline, skipCinematic: false);
        }
        else if (c.Raid == RaidPhase.Cinematic && now >= c.ArrivalDeadline)
        {
            Log.Warn($"[GocSkills] Raid {c.RaidId} arrival cinematic timed out; falling back to direct deploy.");
            CancelCinematicForFallback(arrivalProvider, c.RaidId);
            CommitDeployment();
        }
    }

    void HandleSeatDisconnected(Player p)
    {
        var c = campaign;
        bool anyLeft = false;
        bool touched = false;
        for (int i = 0; i < c.Seats.Length; i++)
        {
            var s = c.Seats[i];
            if (s == null || !s.Reserved || s.Released) continue;
            if (s.Player == p)
            {
                s.Released = true;
                s.Reserved = false;
                touched = true;
                if (c.Raid == RaidPhase.Cinematic && arrivalProvider != null)
                {
                    try { arrivalProvider.RemoveSeat(c.RaidId, s.Number); } catch { }
                }
            }
            else anyLeft = true;
        }
        if (touched && !anyLeft && c.Raid == RaidPhase.Cinematic)
        {
            if (arrivalProvider != null)
            {
                try { arrivalProvider.Cancel(c.RaidId); } catch { }
            }
            AbortRaidAndPendingRescue("所有急袭候选人已断线");
        }
    }

    void HandleSeatRoleChanged(Player p, RoleChangeReason reason)
    {
        var c = campaign;
        if (c.Raid != RaidPhase.Reserved && c.Raid != RaidPhase.Cinematic) return;
        for (int i = 0; i < c.Seats.Length; i++)
        {
            var s = c.Seats[i];
            if (s == null || !s.Reserved || s.Released || s.Player != p) continue;

            // Planned cinematic staging rollback or fallback restore (Tutorial -> Spectator):
            // adopt the fresh Spectator LifeId so CommitDeployment immediately deploys this seat cleanly.
            if ((c.ExpectingFallbackRestore || c.StagingCinematic) && p.Role == RoleTypeId.Spectator)
            {
                s.ReservedLife = p.LifeId;
                s.StagedLife = 0;
                continue;
            }

            // Record the first valid Tutorial staging transition for this reserved seat.
            if (p.Role == RoleTypeId.Tutorial)
            {
                if (s.StagedLife == 0)
                {
                    s.StagedLife = p.LifeId;
                    RecordStagedLifeForRaid(c.RaidId, p, p.LifeId);
                    continue;
                }
                if (p.LifeId == s.StagedLife) continue;
            }
            else if (p.Role == RoleTypeId.Spectator && p.LifeId == s.ReservedLife && s.StagedLife == 0)
            {
                continue;
            }

            // Any unexpected role or life transition releases the seat immediately.
            s.Released = true;
            s.Reserved = false;
            if (c.Raid == RaidPhase.Cinematic && arrivalProvider != null)
            {
                try { arrivalProvider.RemoveSeat(c.RaidId, s.Number); } catch { }
            }
        }
    }

    static LandingSlot[] ResolveLandingPoints(int count)
    {
        // Verified SCP:SL 14.2.9 Surface Gate A bridge deck coordinate (0, 300, -42) + ground & capsule clearance check.
        const int mapMask = 1; // Default layer for map static geometry (avoids hitting players/pickups).
        Vector3 deck = new Vector3(0f, 300f, -42f);
        bool deckOk = Physics.Raycast(deck + Vector3.up * 8f, Vector3.down, out var hit, 20f, mapMask, QueryTriggerInteraction.Ignore)
                      && hit.normal.y > 0.92f;
        if (deckOk) deck = hit.point;

        int n = Math.Max(1, count);
        var pts = new LandingSlot[n];
        int width = Math.Min(5, n);
        for (int i = 0; i < n; i++)
        {
            if (!deckOk) { pts[i] = new LandingSlot { Position = Vector3.zero, Valid = false }; continue; }
            int row = i / width;
            int cols = Math.Min(width, n - row * width);
            float x = (i % width - (cols - 1) * 0.5f) * 0.84f;
            float z = ((n - 1) / width * 0.5f - row) * 0.90f;
            Vector3 foot = deck + new Vector3(x, 0f, z);
            if (Physics.Raycast(foot + Vector3.up * 2.5f, Vector3.down, out var sh, 6f, mapMask, QueryTriggerInteraction.Ignore)
                && sh.normal.y > 0.92f
                && !Physics.CheckCapsule(sh.point + Vector3.up * 0.45f, sh.point + Vector3.up * 1.65f, 0.30f, mapMask, QueryTriggerInteraction.Ignore))
            {
                pts[i] = new LandingSlot { Position = sh.point + Vector3.up * 1.07f, Valid = true };
            }
            else
            {
                pts[i] = new LandingSlot { Position = Vector3.zero, Valid = false };
            }
        }
        return pts;
    }

    void EmitRaid(Action<RaidSnapshot> ev)
    {
        var c = campaign;
        int seats = 0, dep = 0;
        for (int i = 0; i < c.Seats.Length; i++)
        {
            if (c.Seats[i] != null && (c.Seats[i].Reserved || c.Seats[i].Committed) && !c.Seats[i].Released) seats++;
            if (c.Seats[i] != null && c.Seats[i].Committed) dep++;
        }
        SafeRaise(ev, new RaidSnapshot
        {
            Generation = c.Generation,
            RaidId = c.RaidId,
            Phase = c.Raid,
            Reason = c.Reason,
            Briefing = c.Briefing,
            ExpertAlive = ExpertValid(),
            SeatCount = seats,
            DeployedCount = dep
        });
    }
}
