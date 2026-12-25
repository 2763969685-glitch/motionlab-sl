using System;
using System.Collections.Generic;
using CustomPlayerEffects;
using Interactables.Interobjects.DoorUtils;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using MapGeneration;
using Mirror;
using PlayerRoles;
using PlayerStatsSystem;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public sealed partial class GocSkills
{
    internal struct LandingSlot
    {
        internal Vector3 Position;
        internal bool Valid;
    }

    sealed class RaidSeat
    {
        internal int Number;
        internal Player Player;
        internal int Generation;
        internal int ReservedLife;
        internal int StagedLife;
        internal bool Reserved;
        internal bool Committed;
        internal bool Released;
    }

    sealed class CampaignState
    {
        internal int Generation;
        internal long RaidId;
        internal NegotiationPhase Negotiation;
        internal RaidPhase Raid;
        internal RescuePhase Rescue;

        internal Player Expert;
        internal int ExpertLife;
        internal RoleTypeId ExpertRole;
        internal bool ExpertAssignedThisRound;
        internal ushort ExpertCardSerial;
        internal Player ExcludedRaidPlayer;

        internal bool ExpertEscapedPending;
        internal bool ExpertEscapeRoleConfirmed;
        internal float ExpertEscapePendingUntil;
        internal bool ExpertEscapeEligible;
        internal bool ExpertEscapeCuffed;
        internal int ExpertEscapeLife;
        internal RoleTypeId ExpertEscapeOldRole;
        internal RoleTypeId ExpertEscapeExpectedRole;

        internal bool ExpertDeathPending;
        internal float ExpertDeathPendingUntil;
        internal int ExpertDeathPendingLife;
        internal RoleTypeId ExpertDeathPendingRole;

        internal Room TalkRoom;
        internal float SelectAt;
        internal float SelectDeadline;
        internal float TalkDeadline;
        internal float ChannelSince;
        internal float LastChannelTick;
        internal int ChannelHint;
        internal float DamagePauseUntil;
        internal float DetainedSince;
        internal float RecruitDeadline;
        internal float ArrivalDeadline;

        internal float RendezvousSince;
        internal float EscortLostSince;
        internal int RescueHint;

        internal bool ManualMinPlayersOverride;
        internal bool PendingRecruitment;
        internal bool AssigningExpert;
        internal bool StagingCinematic;
        internal bool ExpectingFallbackRestore;
        internal bool BreachCommitted;
        internal bool DeploymentCommitted;
        internal bool RescueCommitted;
        internal bool ManualOverride;
        internal bool Ending;

        internal BreachReason Reason;
        internal BriefingVariant Briefing;
        internal LandingSlot[] LandingPoints;
        internal readonly RaidSeat[] Seats = new RaidSeat[4];
    }

    readonly CampaignState campaign = new CampaignState();
    static long nextRaidId;
    static Func<int, int> randomSource = max => UnityEngine.Random.Range(0, max);

    internal static void SetRandomSource(Func<int, int> source) =>
        randomSource = source ?? (max => UnityEngine.Random.Range(0, max));

    public static NegotiationPhase CurrentNegotiation => live?.campaign.Negotiation ?? NegotiationPhase.Disabled;
    public static RaidPhase CurrentRaid => live?.campaign.Raid ?? RaidPhase.None;
    public static RescuePhase CurrentRescue => live?.campaign.Rescue ?? RescuePhase.None;
    public static BreachReason CurrentBreachReason => live?.campaign.Reason ?? BreachReason.None;
    public static Player CurrentNegotiator => live != null && live.ExpertValid() ? live.campaign.Expert : null;
    public static ushort CurrentNegotiatorCardSerial => live != null ? live.campaign.ExpertCardSerial : (ushort)0;

    bool ExpertValid()
    {
        var c = campaign;
        return c.Expert != null && Alive(c.Expert) && c.Expert.LifeId == c.ExpertLife && c.Expert.Role == c.ExpertRole;
    }

    bool IsNegotiator(Player p) => p != null && campaign.Expert == p && ExpertValid();

    const string RoundNegotiatorLockKey = "GocSkills.NegotiatorRoundLock";

    static string CurrentRoundLockToken()
    {
        try { return $"{RoundRestarting.RoundRestart.UptimeRounds}:{SeedSynchronizer.Seed}"; }
        catch { return "0:0"; }
    }

    static bool IsCurrentRoundNegotiatorLocked()
    {
        try
        {
            if (!Round.IsRoundInProgress) return false;
            return string.Equals(AppDomain.CurrentDomain.GetData(RoundNegotiatorLockKey) as string, CurrentRoundLockToken(), StringComparison.Ordinal);
        }
        catch { return false; }
    }

    static void MarkCurrentRoundNegotiatorLocked()
    {
        try { AppDomain.CurrentDomain.SetData(RoundNegotiatorLockKey, CurrentRoundLockToken()); }
        catch { }
    }

    static void ClearRoundNegotiatorLock()
    {
        try { AppDomain.CurrentDomain.SetData(RoundNegotiatorLockKey, null); }
        catch { }
    }

    internal void SyncRoundNegotiatorLockFromAppDomain()
    {
        if (IsCurrentRoundNegotiatorLocked())
            campaign.ExpertAssignedThisRound = true;
    }

    internal void ResetCampaignForTest()
    {
        ClearRoundNegotiatorLock();
        ResetCampaign(preserveRoundLock: false);
    }

    void ResetCampaign(bool preserveRoundLock = false)
    {
        var c = campaign;
        c.Ending = true;
        c.Generation++;
        if (c.Raid == RaidPhase.Cinematic && arrivalProvider != null && c.RaidId > 0)
        {
            try { arrivalProvider.Cancel(c.RaidId); } catch { }
        }
        RestoreStagedSeatsToSpectator(preserveRoundLock ? "plugin-unload" : "campaign-reset");
        lock (arrivalQueueLock) pendingArrivalResults.Clear();
        if (!preserveRoundLock)
        {
            ClearRoundNegotiatorLock();
            ClearSharedPendingSeatRestores();
            stagedLivesByRaid.Clear();
        }

        c.RaidId = 0;
        c.Negotiation = NegotiationPhase.Disabled;
        c.Raid = RaidPhase.None;
        c.Rescue = RescuePhase.None;
        c.Expert = null;
        c.ExpertLife = 0;
        c.ExpertRole = RoleTypeId.None;
        c.ExpertAssignedThisRound = preserveRoundLock && IsCurrentRoundNegotiatorLocked();
        c.ExpertCardSerial = 0;
        c.ExcludedRaidPlayer = null;
        c.ExpertEscapedPending = c.ExpertEscapeRoleConfirmed = false;
        c.ExpertEscapePendingUntil = 0f;
        c.ExpertEscapeEligible = c.ExpertEscapeCuffed = false;
        c.ExpertEscapeLife = 0;
        c.ExpertEscapeOldRole = RoleTypeId.None;
        c.ExpertEscapeExpectedRole = RoleTypeId.None;
        c.ExpertDeathPending = false;
        c.ExpertDeathPendingUntil = 0f;
        c.ExpertDeathPendingLife = 0;
        c.ExpertDeathPendingRole = RoleTypeId.None;
        c.TalkRoom = null;
        c.SelectAt = c.SelectDeadline = c.TalkDeadline = 0f;
        c.ChannelSince = c.LastChannelTick = c.DamagePauseUntil = c.DetainedSince = 0f;
        c.ChannelHint = c.RescueHint = 0;
        c.RecruitDeadline = c.ArrivalDeadline = 0f;
        c.RendezvousSince = c.EscortLostSince = 0f;
        c.ManualMinPlayersOverride = c.PendingRecruitment = c.AssigningExpert = c.StagingCinematic = c.ExpectingFallbackRestore = false;
        c.BreachCommitted = c.DeploymentCommitted = c.RescueCommitted = c.ManualOverride = c.Ending = false;
        c.Reason = BreachReason.None;
        c.Briefing = BriefingVariant.RescueNegotiator;
        c.LandingPoints = null;
        Array.Clear(c.Seats, 0, c.Seats.Length);
    }

    void StartCampaign()
    {
        ClearRoundNegotiatorLock();
        ResetCampaign(preserveRoundLock: false);
        if (!Config.Negotiation.Enabled)
        {
            campaign.Negotiation = NegotiationPhase.Disabled;
            return;
        }
        campaign.Negotiation = NegotiationPhase.Waiting;
        campaign.SelectAt = Now + Config.Negotiation.InitialDelaySeconds;
        campaign.SelectDeadline = campaign.SelectAt + Config.Negotiation.SelectionGraceSeconds;
        EmitNegotiation();
    }

    void EndCampaignOnRoundEnd()
    {
        var c = campaign;
        if (c.Ending) return;
        c.Ending = true;
        c.Generation++;
        c.PendingRecruitment = false;
        if (c.Raid == RaidPhase.Cinematic && arrivalProvider != null && c.RaidId > 0)
        {
            try { arrivalProvider.Cancel(c.RaidId); } catch { }
        }
        RestoreStagedSeatsToSpectator("round-ended");
        lock (arrivalQueueLock) pendingArrivalResults.Clear();
        if (c.Raid == RaidPhase.Recruiting || c.Raid == RaidPhase.Reserved ||
            c.Raid == RaidPhase.Cinematic || c.Raid == RaidPhase.Deploying)
        {
            c.Raid = RaidPhase.Aborted;
            Array.Clear(c.Seats, 0, c.Seats.Length);
        }
        else if (c.Raid == RaidPhase.Active)
        {
            c.Raid = RaidPhase.Finished;
        }
        if (c.Negotiation == NegotiationPhase.Waiting || c.Negotiation == NegotiationPhase.Assigned ||
            c.Negotiation == NegotiationPhase.Channeling)
        {
            c.Negotiation = NegotiationPhase.Cancelled;
            EmitNegotiation();
        }
        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
        {
            CommitRescue(RescuePhase.Abandoned, "回合结束");
        }
    }

    int CountRealPlayers()
    {
        int n = 0;
        foreach (var p in Player.List)
            if (p != null && !p.IsDestroyed && p.IsReady && !p.IsHost && !p.IsNpc && !p.IsDummy) n++;
        return n;
    }

    Room ResolveTalkRoom()
    {
        foreach (var r in Room.List)
        {
            if (r == null || r.IsDestroyed) continue;
            if (Config.Negotiation.ParsedRooms.Contains(r.Name)) return r;
        }
        return null;
    }

    bool IsEligibleNegotiatorCandidate(Player p) =>
        p != null && Alive(p) && p.IsHuman && !p.IsNpc && !p.IsDummy && !p.IsHost &&
        p.Connection is NetworkConnectionToClient conn && conn.isReady &&
        (Config.Negotiation.ScientistOnly ? p.Role == RoleTypeId.Scientist : Config.Negotiation.ParsedRoles.Contains(p.Role)) &&
        Find(p) == null && !IsReservedSeat(p);

    internal bool TryAutoSelectExpert(float now)
    {
        var c = campaign;
        if (c.AssigningExpert || c.ExpertAssignedThisRound || IsCurrentRoundNegotiatorLocked() || ExpertValid()) return false;
        int minRequired = c.ManualMinPlayersOverride ? 1 : Config.Negotiation.MinimumPlayers;
        int realCount = CountRealPlayers();
        if (realCount < minRequired)
        {
            c.ManualMinPlayersOverride = false;
            c.Negotiation = NegotiationPhase.Disabled;
            EmitNegotiation();
            return false;
        }
        if (!Config.Negotiation.DeathOnlyTrigger)
        {
            var room = ResolveTalkRoom();
            if (room == null)
            {
                if (now >= c.SelectDeadline)
                {
                    Log.Warn("[GocSkills] Negotiation disabled: no configured talk room exists in current map.");
                    c.ManualMinPlayersOverride = false;
                    c.Negotiation = NegotiationPhase.Disabled;
                    EmitNegotiation();
                }
                return false;
            }
        }

        var pool = new List<Player>(8);
        foreach (var p in Player.List)
            if (IsEligibleNegotiatorCandidate(p)) pool.Add(p);

        if (pool.Count > 0)
        {
            int start = Math.Abs(randomSource(pool.Count)) % pool.Count;
            for (int i = 0; i < pool.Count; i++)
            {
                if (TryBeginNegotiation(pool[(start + i) % pool.Count], out _))
                {
                    c.ManualMinPlayersOverride = false;
                    return true;
                }
            }
        }

        if (now >= c.SelectDeadline)
        {
            c.ManualMinPlayersOverride = false;
            c.Negotiation = NegotiationPhase.Disabled;
            EmitNegotiation();
        }
        return false;
    }

    void RollbackNegotiatorKeycard(Player expert, int expectedLife, RoleTypeId expectedRole, HashSet<ushort> beforeSerials, KeycardItem createdCard, bool removedDefault)
    {
        // Strictly refuse to mutate inventory if the player already changed life or role (e.g. became NtfSpecialist).
        if (expert == null || expert.IsDestroyed || expert.LifeId != expectedLife || expert.Role != expectedRole) return;
        // 1. Remove ONLY our created metal card (or any newly inserted KeycardCustomMetalCase not in beforeSerials).
        if (createdCard != null)
        {
            try { expert.RemoveItem(createdCard); } catch { }
        }
        try
        {
            var extras = new List<Item>();
            foreach (var it in expert.Items)
                if (it != null && it.Type == ItemType.KeycardCustomMetalCase && !beforeSerials.Contains(it.Serial))
                    extras.Add(it);
            for (int i = 0; i < extras.Count; i++)
                try { expert.RemoveItem(extras[i]); } catch { }
        }
        catch { }

        // 2. Restore original Scientist keycard ONLY in the exact original Scientist life/role and verify restoration.
        if (removedDefault && expert.LifeId == expectedLife && expert.Role == expectedRole)
        {
            Item restored = null;
            try { restored = expert.AddItem(ItemType.KeycardScientist); } catch { }
            if (restored == null)
                Log.Warn($"[GocSkills] Failed to restore original KeycardScientist for {expert.Nickname} during keycard rollback.");
        }
    }

    bool TryGrantNegotiatorKeycard(Player expert, int expectedLife, RoleTypeId expectedRole, out ushort serial, out KeycardItem grantedCard, out HashSet<ushort> beforeSerials, out bool removedDefault, out string error)
    {
        serial = 0;
        grantedCard = null;
        beforeSerials = new HashSet<ushort>();
        removedDefault = false;
        error = null;
        if (!Config.Negotiation.GrantSpecialKeycard) return true;
        if (expert == null || !Alive(expert) || expert.LifeId != expectedLife || expert.Role != expectedRole)
        { error = "目标玩家已失效"; return false; }

        try
        {
            foreach (var it in expert.Items)
                if (it != null) beforeSerials.Add(it.Serial);

            if (Config.Negotiation.ReplaceScientistKeycard)
            {
                Item defaultCard = null;
                foreach (var it in expert.Items)
                {
                    if (it != null && it.Type == ItemType.KeycardScientist) { defaultCard = it; break; }
                }
                if (defaultCard != null)
                {
                    expert.RemoveItem(defaultCard);
                    removedDefault = true;
                }
            }
            if (expert.LifeId != expectedLife || expert.Role != expectedRole)
            {
                error = "发卡期间玩家生命或角色已变更";
                return false;
            }
            if (expert.IsInventoryFull)
            {
                RollbackNegotiatorKeycard(expert, expectedLife, expectedRole, beforeSerials, null, removedDefault);
                error = "科学家背包已满，无法发放特制全 1 级金属通行证";
                return false;
            }
            var levels = new KeycardLevels(1, 1, 1, true);
            var cardColor = new Color(0.11f, 0.34f, 0.68f, 1f);
            var permColor = new Color(0.54f, 0.86f, 1f, 1f);
            var labelColor = new Color(0.95f, 0.98f, 1f, 1f);
            string holder = string.IsNullOrWhiteSpace(expert.Nickname) ? "GOC Negotiator" : expert.Nickname;

            KeycardItem card = KeycardItem.CreateCustomKeycardMetal(
                expert,
                Config.Negotiation.KeycardName,
                holder,
                Config.Negotiation.KeycardLabel,
                levels,
                cardColor,
                permColor,
                labelColor,
                0,
                Config.Negotiation.KeycardSerial);
            grantedCard = card;

            bool validMetal = expert.LifeId == expectedLife && expert.Role == expectedRole &&
                              card != null &&
                              card.Type == ItemType.KeycardCustomMetalCase &&
                              card.Levels.Containment == 1 &&
                              card.Levels.Armory == 1 &&
                              card.Levels.Admin == 1;
            if (!validMetal)
            {
                RollbackNegotiatorKeycard(expert, expectedLife, expectedRole, beforeSerials, card, removedDefault);
                grantedCard = null;
                error = "特制全 1 级金属通行证发放或权限校验失败，已回滚原科学家卡";
                Log.Warn("[GocSkills] " + error);
                return false;
            }

            serial = card.Serial;
            Log.Info($"[GocSkills] Granted GOC Negotiator Metal keycard (serial={card.Serial}, type={card.Type}, L={card.Levels.Containment}/{card.Levels.Armory}/{card.Levels.Admin}) to {expert.Nickname}.");
            return true;
        }
        catch (Exception ex)
        {
            RollbackNegotiatorKeycard(expert, expectedLife, expectedRole, beforeSerials, grantedCard, removedDefault);
            grantedCard = null;
            error = "特制全 1 级金属通行证发放异常：" + ex.Message;
            Log.Warn("[GocSkills] " + error);
            return false;
        }
    }

    internal bool TryBeginNegotiation(Player expert, out string error)
    {
        error = "谈判专家分配失败";
        var c = campaign;
        if (c.Ending || roundFinished) { error = "本回合已结束"; return false; }
        if (c.AssigningExpert) { error = "正在处理本回合谈判专家分配，禁止重入"; return false; }
        if (c.BreachCommitted || c.Negotiation == NegotiationPhase.Agreed)
        { error = "本回合谈判已定局"; return false; }
        if (c.ExpertAssignedThisRound || IsCurrentRoundNegotiatorLocked() || ExpertValid())
        { error = "本回合已分配过唯一的 GOC 谈判专家，每回合严格仅允许 1 名"; return false; }
        if (expert == null || !Alive(expert) || !expert.IsHuman || expert.IsHost)
        { error = "目标必须是存活的人类玩家"; return false; }
        if (Config.Negotiation.ScientistOnly && expert.Role != RoleTypeId.Scientist)
        { error = "GOC 谈判专家只能从科学家中选择"; return false; }
        if (Find(expert) != null || IsReservedSeat(expert))
        { error = "目标已是 GOC 急袭成员或预留席位"; return false; }

        var room = Config.Negotiation.DeathOnlyTrigger ? null : ResolveTalkRoom();
        if (!Config.Negotiation.DeathOnlyTrigger && room == null)
        { error = "当前地图未找到配置的谈判房间"; return false; }

        int preGen = c.Generation;
        int preLife = expert.LifeId;
        RoleTypeId preRole = expert.Role;

        // Reentrancy-safe transactional keycard issuance: must succeed, verify Metal All-Level-1,
        // and re-verify round/life/role state before committing negotiator identity.
        c.AssigningExpert = true;
        ushort cardSerial = 0;
        KeycardItem grantedCard = null;
        HashSet<ushort> beforeSerials = null;
        bool removedDefault = false;
        try
        {
            if (!TryGrantNegotiatorKeycard(expert, preLife, preRole, out cardSerial, out grantedCard, out beforeSerials, out removedDefault, out string cardErr))
            {
                error = cardErr ?? "特制全 1 级通行证发放失败";
                return false;
            }

            bool stillValid = !c.Ending && !roundFinished && c.Generation == preGen &&
                              !c.BreachCommitted && !c.ExpertAssignedThisRound && !IsCurrentRoundNegotiatorLocked() &&
                              Alive(expert) && expert.LifeId == preLife && expert.Role == preRole &&
                              Find(expert) == null && !IsReservedSeat(expert);
            if (!stillValid)
            {
                RollbackNegotiatorKeycard(expert, preLife, preRole, beforeSerials ?? new HashSet<ushort>(), grantedCard, removedDefault);
                error = "发卡期间玩家或回合状态已变更，已回滚特制卡并取消分配";
                return false;
            }

            c.Expert = expert;
            c.ExpertLife = expert.LifeId;
            c.ExpertRole = expert.Role;
            c.ExpertAssignedThisRound = true;
            MarkCurrentRoundNegotiatorLocked();
        }
        finally
        {
            c.AssigningExpert = false;
        }
        c.TalkRoom = room;
        c.TalkDeadline = Config.Negotiation.DeathOnlyTrigger ? float.PositiveInfinity : Now + Config.Negotiation.DeadlineSeconds;
        c.ChannelSince = 0f;
        c.LastChannelTick = 0f;
        c.ChannelHint = 0;
        c.DamagePauseUntil = 0f;
        c.DetainedSince = 0f;
        c.ExpertDeathPending = c.ExpertEscapedPending = c.ExpertEscapeRoleConfirmed = false;
        c.Negotiation = NegotiationPhase.Assigned;
        c.Rescue = RescuePhase.None;
        c.Reason = BreachReason.None;
        c.ExpertCardSerial = cardSerial;

        if (Config.Negotiation.DeathOnlyTrigger)
        {
            string cardText = c.ExpertCardSerial != 0 ? " · 已发放特制全 1 级通行证" : "";
            Hint(expert, $"你已被选为 <color=#8BDAFF>GOC 谈判专家</color>{cardText} · 阵亡将立即召唤 GOC 急袭小组", 6.5f);
            error = $"已指定科学家 {expert.Nickname} 为本回合唯一 GOC 谈判专家（特制全1级金属卡 serial={c.ExpertCardSerial}）";
        }
        else
        {
            Hint(expert, $"你已被指派为 <color=#8BDAFF>GOC 谈判专家</color> · 前往 {FormatRoomLabel(room)} 输入 .goc talk 谈判（限 {Mathf.RoundToInt(Config.Negotiation.DeadlineSeconds)}s）", 6f);
            error = $"已指定 {expert.Nickname} 为 GOC 谈判专家，目标房间 {room.Name}";
        }
        EmitNegotiation();
        return true;
    }

    internal bool TryStartChannel(Player p, out string message)
    {
        var c = campaign;
        if (!IsNegotiator(p)) { message = "你不是本回合的 GOC 谈判专家"; return false; }
        if (Config.Negotiation.DeathOnlyTrigger)
        {
            message = "本服为死亡触发模式：你持有全 1 级特制通行证，一旦阵亡将立即召唤 GOC 急袭小组";
            return false;
        }
        if (c.Ending || c.BreachCommitted) { message = "谈判已破裂，急袭流程已接管"; return false; }
        if (c.Negotiation == NegotiationPhase.Agreed) { message = "协议已经达成"; return false; }
        if (c.Negotiation == NegotiationPhase.Channeling) { message = "正在进行谈判联络，请留在房间内"; return true; }
        if (c.Negotiation != NegotiationPhase.Assigned) { message = "当前状态无法发起谈判"; return false; }
        if (Disabled(p)) { message = "被拘束、定身或穿墙状态下无法谈判"; return false; }
        float now = Now;
        if (now >= c.TalkDeadline) { message = "谈判窗口已超时"; return false; }
        if (now < c.DamagePauseUntil)
        {
            message = $"受袭后需等待 {Mathf.CeilToInt(c.DamagePauseUntil - now)} 秒才能重新谈判";
            return false;
        }
        if (c.TalkRoom == null || c.TalkRoom.IsDestroyed || p.Room != c.TalkRoom)
        {
            message = $"请前往 {FormatRoomLabel(c.TalkRoom)} 后再输入 .goc talk";
            return false;
        }
        if (HasHostileDisruptor(p, c.TalkRoom))
        {
            message = "房间内附近存在敌对威胁，无法发起谈判";
            return false;
        }

        c.Negotiation = NegotiationPhase.Channeling;
        c.ChannelSince = now;
        c.LastChannelTick = now;
        c.ChannelHint = Mathf.CeilToInt(Config.Negotiation.ChannelSeconds);
        Hint(p, $"谈判联络已开启 · 连续停留 {c.ChannelHint} 秒达成协议", 2.5f);
        EmitNegotiation();
        message = $"谈判联络已开启，请留在 {FormatRoomLabel(c.TalkRoom)} 内 {Config.Negotiation.ChannelSeconds:0.#} 秒";
        return true;
    }

    internal bool TryManualBreak(Player p, out string message)
    {
        var c = campaign;
        if (!IsNegotiator(p)) { message = "仅 GOC 谈判专家可宣告谈判破裂"; return false; }
        if (!Config.Negotiation.AllowManualBreak) { message = "本服未开放手动宣告谈判破裂"; return false; }
        if (c.Ending || c.BreachCommitted || c.Negotiation == NegotiationPhase.Agreed)
        { message = "本回合谈判已结束"; return false; }
        if (!TryBreak(BreachReason.ManualBreak, c.Generation))
        { message = "当前无法触发破裂"; return false; }
        message = "已向 GOC 司令部发送「谈判破裂」加密信号，请求急袭小组介入";
        return true;
    }

    internal bool TryCancelChannel(Player p, out string message)
    {
        var c = campaign;
        if (!IsNegotiator(p) || c.Negotiation != NegotiationPhase.Channeling)
        { message = "没有正在进行的谈判读条"; return false; }
        c.Negotiation = NegotiationPhase.Assigned;
        c.ChannelSince = 0f;
        c.ChannelHint = 0;
        EmitNegotiation();
        message = "已主动中止谈判读条";
        Hint(p, message);
        return true;
    }

    bool HasHostileDisruptor(Player expert, Room room)
    {
        float rSq = Config.Negotiation.DisruptionRadius * Config.Negotiation.DisruptionRadius;
        Vector3 ep = expert.Position;
        foreach (var other in Player.List)
        {
            if (other == null || other == expert || !Alive(other)) continue;
            if (other.IsHost || other.IsNpc || other.IsDummy || other.IsNoclipEnabled) continue;
            if (other.Role == RoleTypeId.Overwatch || other.Role == RoleTypeId.Filmmaker) continue;
            if (IsReservedSeat(other)) continue;
            if (other.Room != room) continue;
            if ((other.Position - ep).sqrMagnitude > rSq) continue;
            if (HitboxIdentity.IsEnemy(expert.ReferenceHub, other.ReferenceHub)) return true;
        }
        return false;
    }

    void InterruptChannel(string reason, float pauseSeconds = 0f)
    {
        var c = campaign;
        if (c.Negotiation != NegotiationPhase.Channeling) return;
        c.Negotiation = NegotiationPhase.Assigned;
        c.ChannelSince = 0f;
        c.LastChannelTick = 0f;
        c.ChannelHint = 0;
        if (pauseSeconds > 0f) c.DamagePauseUntil = Mathf.Max(c.DamagePauseUntil, Now + pauseSeconds);
        if (ExpertValid()) Hint(c.Expert, "谈判中断 · " + reason, 2.5f);
        EmitNegotiation();
    }

    internal bool TryBreak(BreachReason reason, int generation, bool deferRecruitment = false, bool skipCinematic = false)
    {
        var c = campaign;
        if (c.Ending || roundFinished || generation != c.Generation) return false;
        if (c.BreachCommitted) return false;
        if (c.Negotiation == NegotiationPhase.Agreed || c.Negotiation == NegotiationPhase.Cancelled) return false;

        c.BreachCommitted = true;
        c.Reason = reason;
        c.Negotiation = NegotiationPhase.Broken;
        c.ChannelSince = 0f;
        c.DetainedSince = 0f;

        bool alive = ExpertValid();
        c.Briefing = alive ? BriefingVariant.RescueNegotiator : BriefingVariant.EmergencyIntervention;
        if (Config.Rescue.Enabled)
        {
            if (alive) c.Rescue = RescuePhase.Pending;
            else
            {
                bool killed = reason == BreachReason.ScpKilled || reason == BreachReason.HumanKilled || reason == BreachReason.EnvironmentalDeath;
                CommitRescue(killed ? RescuePhase.Killed : RescuePhase.Lost, killed ? "谈判破裂前已阵亡" : "谈判破裂前已失联", null);
            }
        }

        EmitNegotiation();

        // Guard against re-entrant subscriber cancellation inside EmitNegotiation().
        if (c.Ending || roundFinished || generation != c.Generation || !c.BreachCommitted) return false;

        string banner = alive
            ? "谈判已经破裂 · 急袭小组准备介入 · 拯救我们的谈判专员"
            : "GOC 谈判专家已阵亡 · 谈判破裂 · GOC 急袭小组正在介入 Site-02";
        AnnounceCampaign(banner);

        if (Config.Raid.Enabled)
        {
            if (deferRecruitment) c.PendingRecruitment = true;
            else BeginRaidRecruitment(skipCinematic);
        }
        return true;
    }

    void OnCampaignHurt(PlayerHurtEventArgs e)
    {
        if (e.Player == null || !IsNegotiator(e.Player)) return;
        if (e.DamageHandler is StandardDamageHandler sdh && sdh.TotalDamageDealt > 0f)
        {
            if (campaign.Negotiation == NegotiationPhase.Channeling)
                InterruptChannel("遭到攻击", Config.Negotiation.DamageRetrySeconds);
            else
                campaign.DamagePauseUntil = Mathf.Max(campaign.DamagePauseUntil, Now + Config.Negotiation.DamageRetrySeconds);
        }
    }

    void OnCampaignCuffed(PlayerCuffedEventArgs e)
    {
        if (Config.Negotiation.DeathOnlyTrigger) return;
        if (e.Target == null || !IsNegotiator(e.Target)) return;
        if (campaign.Negotiation == NegotiationPhase.Channeling)
            InterruptChannel("被拘束扣押");
        if (campaign.DetainedSince <= 0f) campaign.DetainedSince = Now;
    }

    void OnCampaignUncuffed(PlayerUncuffedEventArgs e)
    {
        if (Config.Negotiation.DeathOnlyTrigger) return;
        if (e.Target == null || !IsNegotiator(e.Target)) return;
        var c = campaign;
        // Check whether detention threshold was already reached before resetting.
        if (!c.BreachCommitted && c.DetainedSince > 0f && Now - c.DetainedSince >= Config.Negotiation.DetentionSeconds &&
            (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling))
        {
            c.DetainedSince = 0f;
            TryBreak(BreachReason.Detained, c.Generation);
            return;
        }
        c.DetainedSince = 0f;
    }

    void OnCampaignRoleChanged(PlayerChangedRoleEventArgs e)
    {
        var p = e.Player;
        if (p == null) return;
        HandleSeatRoleChanged(p, e.ChangeReason);

        var c = campaign;
        if (c.Expert != p) return;

        if (e.ChangeReason == RoleChangeReason.Died)
        {
            if (!c.ExpertDeathPending && e.OldRole == c.ExpertRole)
            {
                c.ExpertDeathPending = true;
                c.ExpertDeathPendingUntil = Now + 0.5f;
                c.ExpertDeathPendingLife = c.ExpertLife;
                c.ExpertDeathPendingRole = c.ExpertRole;
            }
            return;
        }

        if (e.ChangeReason == RoleChangeReason.Escaped)
        {
            if (c.ExpertEscapedPending && e.OldRole == c.ExpertEscapeOldRole && p.LifeId != c.ExpertEscapeLife &&
                (c.ExpertEscapeExpectedRole == RoleTypeId.None || p.Role == c.ExpertEscapeExpectedRole))
                c.ExpertEscapeRoleConfirmed = true;
            return;
        }

        Player snapExpert = c.Expert;
        c.Expert = null;
        c.ExpertLife = 0;
        c.ExpertRole = RoleTypeId.None;
        c.ExpertDeathPending = c.ExpertEscapedPending = c.ExpertEscapeRoleConfirmed = false;

        if (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling)
        {
            c.Negotiation = NegotiationPhase.Lost;
            c.ChannelSince = 0f;
            EmitNegotiation();
        }
        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
        {
            CommitRescue(RescuePhase.Lost, "身份变更", snapExpert);
        }
    }

    void OnCampaignDeath(PlayerDeathEventArgs e)
    {
        var p = e.Player;
        if (p == null) return;
        var c = campaign;
        bool pendingMatch = c.ExpertDeathPending && c.Expert == p && e.OldRole == c.ExpertDeathPendingRole && c.ExpertDeathPendingLife == c.ExpertLife;
        bool directMatch = c.Expert == p && e.OldRole == c.ExpertRole && c.ExpertLife != 0 &&
                           (p.LifeId == c.ExpertLife || p.Role == RoleTypeId.Spectator);
        if (!pendingMatch && !directMatch) return;

        Player snapExpert = c.Expert;
        c.ExpertDeathPending = false;
        c.ExpertDeathPendingUntil = 0f;
        c.Expert = null;
        c.ExpertLife = 0;
        c.ExpertRole = RoleTypeId.None;
        // Prevent recruiting the just-killed expert into the raid they just triggered.
        c.ExcludedRaidPlayer = p;

        BreachReason why = ClassifyExpertDeath(e);
        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
        {
            CommitRescue(RescuePhase.Killed, why == BreachReason.ScpKilled ? "遭 SCP 击杀" : why == BreachReason.HumanKilled ? "遭敌对人类击杀" : "意外阵亡", snapExpert);
        }

        if (!c.BreachCommitted && (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling))
        {
            bool trigger = why == BreachReason.ScpKilled ? Config.Negotiation.RaidOnScpKill
                : why == BreachReason.HumanKilled ? Config.Negotiation.RaidOnHumanKill
                : Config.Negotiation.RaidOnEnvironmentalDeath;
            if (trigger)
            {
                // Defer recruitment to next tick so the Death event chain completes cleanly first.
                TryBreak(why, c.Generation, deferRecruitment: true);
            }
            else
            {
                c.Negotiation = NegotiationPhase.Lost;
                c.Reason = why;
                EmitNegotiation();
            }
        }
    }

    static BreachReason ClassifyExpertDeath(PlayerDeathEventArgs e)
    {
        if (e.DamageHandler is AttackerDamageHandler adh)
        {
            if (adh.IsSuicide) return BreachReason.EnvironmentalDeath;
            if (adh.Attacker.IsSet)
            {
                var role = adh.Attacker.Role;
                if (role.GetTeam() == Team.SCPs) return BreachReason.ScpKilled;
                return BreachReason.HumanKilled;
            }
        }
        if (e.Attacker != null && e.Attacker != e.Player)
            return e.Attacker.IsSCP ? BreachReason.ScpKilled : BreachReason.HumanKilled;
        return BreachReason.EnvironmentalDeath;
    }

    void OnCampaignLeft(PlayerLeftEventArgs e)
    {
        var p = e.Player;
        if (p == null) return;
        HandleSeatDisconnected(p);

        var c = campaign;
        if (c.Expert != p) return;
        Player snapExpert = c.Expert;
        c.Expert = null;
        c.ExpertLife = 0;
        c.ExpertRole = RoleTypeId.None;
        c.ExpertDeathPending = c.ExpertEscapedPending = c.ExpertEscapeRoleConfirmed = false;

        if (!c.BreachCommitted && (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling))
        {
            if (Config.Negotiation.RaidOnDisconnect)
                TryBreak(BreachReason.Administrative, c.Generation, deferRecruitment: true);
            else
            {
                c.Negotiation = NegotiationPhase.Lost;
                EmitNegotiation();
            }
        }
        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
        {
            CommitRescue(RescuePhase.Lost, "谈判专家离线", snapExpert);
        }
    }

    void TickCampaign(float now)
    {
        DrainArrivalResults();
        // Always drain pending Tutorial->Spectator restores even after round end or campaign abort.
        DrainPendingSeatRestores(now);
        var c = campaign;
        if (c.Ending || !Round.IsRoundInProgress) return;

        // Expire stale pending death / escape flags (guards against synthetic ChangedRole without Death/Escaped).
        if (c.ExpertDeathPending && now >= c.ExpertDeathPendingUntil)
        {
            c.ExpertDeathPending = false;
            c.ExpertDeathPendingUntil = 0f;
            if (!ExpertValid())
            {
                Player snap = c.Expert;
                c.Expert = null; c.ExpertLife = 0; c.ExpertRole = RoleTypeId.None;
                if (!c.BreachCommitted && (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling))
                {
                    c.Negotiation = NegotiationPhase.Lost;
                    EmitNegotiation();
                }
                if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
                    CommitRescue(RescuePhase.Lost, "专家死亡事件未完成", snap);
            }
        }
        if (c.ExpertEscapedPending && now >= c.ExpertEscapePendingUntil)
        {
            c.ExpertEscapedPending = false;
            c.ExpertEscapeRoleConfirmed = false;
            c.ExpertEscapePendingUntil = 0f;
        }

        if (c.PendingRecruitment)
        {
            c.PendingRecruitment = false;
            if (!c.Ending && c.BreachCommitted && !c.DeploymentCommitted && c.Raid == RaidPhase.None && Config.Raid.Enabled)
                BeginRaidRecruitment();
        }

        if (c.Negotiation == NegotiationPhase.Waiting && now >= c.SelectAt)
        {
            TryAutoSelectExpert(now);
        }
        else if (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling)
        {
            if (!ExpertValid())
            {
                if (!c.ExpertDeathPending && !c.ExpertEscapedPending)
                {
                    c.Negotiation = NegotiationPhase.Lost;
                    EmitNegotiation();
                }
            }
            else if (!Config.Negotiation.DeathOnlyTrigger)
            {
                var exp = c.Expert;
                if (exp.IsDisarmed)
                {
                    if (c.Negotiation == NegotiationPhase.Channeling) InterruptChannel("被拘束扣押");
                    if (c.DetainedSince <= 0f) c.DetainedSince = now;
                    else if (now - c.DetainedSince >= Config.Negotiation.DetentionSeconds)
                    {
                        TryBreak(BreachReason.Detained, c.Generation);
                        return;
                    }
                }
                else
                {
                    c.DetainedSince = 0f;
                }

                if (c.Negotiation == NegotiationPhase.Channeling)
                {
                    if (now - c.LastChannelTick > 0.5f)
                    {
                        InterruptChannel("服务端调度延迟超限，请重新联络");
                    }
                    else if (c.TalkRoom == null || c.TalkRoom.IsDestroyed || exp.Room != c.TalkRoom)
                    {
                        InterruptChannel("已离开谈判房间");
                    }
                    else if (Disabled(exp))
                    {
                        InterruptChannel("无法行动");
                    }
                    else if (HasHostileDisruptor(exp, c.TalkRoom))
                    {
                        InterruptChannel("附近出现敌对威胁");
                    }
                    else
                    {
                        c.LastChannelTick = now;
                        float finishAt = c.ChannelSince + Config.Negotiation.ChannelSeconds;
                        // Compare absolute completion time against absolute TalkDeadline to eliminate tick-order race.
                        if (now >= finishAt && finishAt <= c.TalkDeadline)
                        {
                            c.Negotiation = NegotiationPhase.Agreed;
                            c.ChannelSince = 0f;
                            Hint(exp, "谈判协议已达成 · 本回合 GOC 暂不派遣急袭小组", 5f);
                            AnnounceCampaign("GOC 谈判协议已达成 · 急袭行动待命解除");
                            EmitNegotiation();
                            return;
                        }
                        int remain = Mathf.CeilToInt(Mathf.Max(0f, finishAt - now));
                        if (remain != c.ChannelHint)
                        {
                            c.ChannelHint = remain;
                            Hint(exp, $"谈判联络中 · 剩余 {remain} 秒", 1.15f);
                        }
                    }
                }

                if (now >= c.TalkDeadline)
                {
                    TryBreak(BreachReason.Timeout, c.Generation);
                    return;
                }
            }
        }

        TickRaid(now);
        TickRescue(now);
    }

    internal bool CancelCampaign(string reason, out string message)
    {
        var c = campaign;
        if (c.Raid == RaidPhase.Active || c.DeploymentCommitted)
        {
            message = "急袭小队已实际部署，禁止半重置事务；请使用 gockit 单独管理成员";
            return false;
        }
        c.Generation++;
        c.PendingRecruitment = false;
        c.ManualMinPlayersOverride = false;
        if (c.Raid == RaidPhase.Cinematic && arrivalProvider != null && c.RaidId > 0)
        {
            try { arrivalProvider.Cancel(c.RaidId); } catch { }
        }
        // Restore any staged Tutorial seats (including survivors waiting in queued ArrivalResults!).
        RestoreStagedSeatsToSpectator("campaign-cancelled");
        lock (arrivalQueueLock) pendingArrivalResults.Clear();
        Array.Clear(c.Seats, 0, c.Seats.Length);
        c.LandingPoints = null;
        if (c.Negotiation == NegotiationPhase.Waiting || c.Negotiation == NegotiationPhase.Assigned ||
            c.Negotiation == NegotiationPhase.Channeling)
            c.Negotiation = NegotiationPhase.Cancelled;
        if (c.Raid == RaidPhase.Recruiting || c.Raid == RaidPhase.Reserved ||
            c.Raid == RaidPhase.Cinematic || c.Raid == RaidPhase.Deploying)
            c.Raid = RaidPhase.Aborted;
        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
            CommitRescue(RescuePhase.Abandoned, "管理员取消事务", c.Expert);
        c.Expert = null;
        c.ExpertLife = 0;
        c.ExpertRole = RoleTypeId.None;
        // Preserve c.ExpertAssignedThisRound = true for the rest of the round (strict single negotiator per round).
        c.ExpertCardSerial = 0;
        c.ExpertDeathPending = c.ExpertEscapedPending = c.ExpertEscapeRoleConfirmed = false;
        c.BreachCommitted = false;
        c.ChannelSince = 0f;
        c.DetainedSince = 0f;
        EmitNegotiation();
        Log.Info("[GocSkills] Campaign cancelled: " + reason);
        message = "已取消本回合未完成的谈判、预留与营救事务";
        return true;
    }

    void EmitNegotiation()
    {
        var c = campaign;
        float rem = !Config.Negotiation.DeathOnlyTrigger &&
                    (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling) &&
                    !float.IsInfinity(c.TalkDeadline)
            ? Mathf.Max(0f, c.TalkDeadline - Now) : 0f;
        float prog = c.Negotiation == NegotiationPhase.Channeling
            ? Mathf.Clamp01((Now - c.ChannelSince) / Mathf.Max(0.1f, Config.Negotiation.ChannelSeconds)) : 0f;
        SafeRaise(NegotiationChanged, new NegotiationSnapshot
        {
            Generation = c.Generation,
            Phase = c.Negotiation,
            Reason = c.Reason,
            Expert = ExpertValid() ? c.Expert : null,
            RoomName = c.TalkRoom != null ? c.TalkRoom.Name.ToString() : "",
            RemainingSeconds = rem,
            ChannelProgress = prog
        });
    }

    static string FormatRoomLabel(Room r)
    {
        if (r == null) return "指定谈判室";
        if (r.Name == RoomName.EzIntercom) return "办公区广播室 (EzIntercom)";
        return r.Name.ToString();
    }

    static void AnnounceCampaign(string text)
    {
        if (global::Broadcast.Singleton != null)
            Server.SendBroadcast("<size=70%><color=#8BDAFF>GOC   /   急袭前线</color>   ·   " + text + "</size>", 5);
    }
}
