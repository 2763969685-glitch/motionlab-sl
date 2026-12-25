using System;
using System.Collections.Generic;
using CommandSystem;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using PlayerRoles.Visibility;
using PlayerStatsSystem;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;
using Player = LabApi.Features.Wrappers.Player;

public sealed class GocSettings
{
    public string[] AdditionalRooms { get; set; } = Array.Empty<string>();
    public bool AllowCommander { get; set; } = true;
    public bool EquipAppearance { get; set; } = true;
    public float PanelRange { get; set; } = 3f;
    public int AuthorizationSeconds { get; set; } = 6;
    public float LockRange { get; set; } = 20f;
    public int ArmorPercent { get; set; } = 20;
    public int GuardPercent { get; set; } = 50;
    public int GuardSeconds { get; set; } = 6;
    public ArmorStreamSettings ArmorStream { get; set; } = new ArmorStreamSettings();
    public NegotiationSettings Negotiation { get; set; } = new NegotiationSettings();
    public RaidSettings Raid { get; set; } = new RaidSettings();
    public RescueSettings Rescue { get; set; } = new RescueSettings();

    internal void Normalize()
    {
        PanelRange = Bound(PanelRange, 1f, 4f, 3f);
        AuthorizationSeconds = Mathf.Clamp(AuthorizationSeconds, 2, 30);
        LockRange = Bound(LockRange, 2f, 40f, 20f);
        ArmorPercent = Mathf.Clamp(ArmorPercent, 0, 50);
        GuardPercent = Mathf.Clamp(GuardPercent, ArmorPercent, 80);
        GuardSeconds = Mathf.Clamp(GuardSeconds, 1, 15);
        if (ArmorStream == null) ArmorStream = new ArmorStreamSettings();
        if (Negotiation == null) Negotiation = new NegotiationSettings();
        if (Raid == null) Raid = new RaidSettings();
        if (Rescue == null) Rescue = new RescueSettings();
        ArmorStream.Normalize();
        Negotiation.Normalize();
        Raid.Normalize();
        Rescue.Normalize();
    }

    static float Bound(float value, float min, float max, float fallback) =>
        float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
}

public sealed partial class GocSkills : Plugin<GocSettings>
{
    public override string Name => "GocSkills";
    public override string Description => "GOC squad, wearable armor and Daylight for LabAPI";
    public override string Author => "Site-02";
    public override Version Version => new Version(5, 0, 0);
    public override Version RequiredApiVersion => new Version(1, 1, 7);

    internal static GocSkills LiveInstance => live;

    const int SkillCooldown = 120;
    const float RushSeconds = 20f;
    const byte RushBoost = 25;
    const float LockSeconds = 5f;
    static readonly string[] Labels = {"", "01 指挥", "02 奇术师", "03 守夜人", "04 裁决者"};
    static GocSkills live;
    static float Now => Time.time;

    // Only unwind grants that still belong to this life. Timed external effects keep
    // their original expiry instead of being granted their full duration again.
    sealed class Grant
    {
        readonly StatusEffectBase effect;
        readonly byte baseline, value;
        readonly float expiry;
        public Grant(StatusEffectBase fx, byte intensity, float now)
        {
            effect = fx;
            value = intensity;
            baseline = fx.Intensity;
            expiry = fx.Duration > 0 ? now + fx.TimeLeft : float.PositiveInfinity;
        }

        public void Ensure()
        {
            // 1853 represents a single dose. The server scales its intensity (4..20) with danger.
            if (!effect.IsEnabled || (!(effect is Scp1853) && effect.Intensity != value) || effect.Duration != 0)
                effect.ServerSetState(value, 0f, false);
        }

        public void Restore(float now)
        {
            if (effect == null || !effect.IsEnabled || (!(effect is Scp1853) && effect.Intensity != value) || effect.Duration != 0) return;
            if (baseline == 0 || expiry <= now) effect.ServerDisable();
            else if (!(effect is Scp1853) || !float.IsInfinity(expiry)) effect.ServerSetState(baseline, float.IsInfinity(expiry) ? 0f : expiry - now, false);
        }
    }

    sealed class Member
    {
        public Player Owner;
        public int Life, Number;
        public RoleTypeId Role;
        public Room InRoom;
        public float Since;
        public int Notice;
        public bool Suited, ApplyingKit;
        public Grant Coke, Serum, Boost;
        public float CheckAt, FuryUntil, SpeedUntil;
        public float ShieldUntil, SavedNotice;
        public float Ready, NextTry, GuardUntil, AuthorizeAt, SpecialUntil;
        public int LastHint;
        public Player Target;
        public int TargetLife;
        public Ensnared Snare;
        public float LockUntil;
        public bool Valid => Alive(Owner) && Owner.LifeId == Life && Owner.Role == Role;
        public bool OwnsLock => Target != null && !Target.IsDestroyed && Target.LifeId == TargetLife &&
            Snare != null && Snare.IsEnabled && Snare.Intensity == 1 &&
            Mathf.Approximately(Snare.Duration, LockSeconds) && Snare.TimeLeft <= LockUntil - Now + .25f;
    }

    // A slot holds one specialist. Cooldowns are retained on administrative re-equips in the same life.
    readonly Member[] slots = new Member[5];
    readonly Dictionary<Player,float[]> cooldowns = new Dictionary<Player,float[]>();
    CoroutineHandle timer;
    readonly GocWear armor = new GocWear();
    int coverMask;

    public override void Enable()
    {
        if (live == this) return;
        Config.Normalize();
        Shell.StreamConfig = Config.ArmorStream;
        LoadTrack();
        coverMask = LayerMask.GetMask("Default", "Glass", "Door", "CCTV");
        live = this;
        try
        {
            armor.Enable();
            Subscribe();
            SyncRoundNegotiatorLockFromAppDomain();
        }
        catch
        {
            Disable();
            throw;
        }
    }

    void Subscribe()
    {
        ServerEvents.RoundStarted += StartMission;
        ServerEvents.RoundEnded += EndMission;
        PlayerEvents.RoomChanged += RoomChanged;
        PlayerEvents.Dying += PreventDeath;
        PlayerEvents.Death += Died;
        PlayerEvents.Left += Left;
        PlayerEvents.ChangedRole += Changed;
        PlayerEvents.Hurting += Hurting;
        PlayerEvents.Hurt += OnCampaignHurt;
        PlayerEvents.Cuffed += OnCampaignCuffed;
        PlayerEvents.Uncuffed += OnCampaignUncuffed;
        PlayerEvents.Escaping += OnCampaignEscaping;
        PlayerEvents.Escaped += OnCampaignEscaped;
        PlayerEvents.UpdatingEffect += FilterCombination;
        PlayerEvents.UpdatedEffect += EffectChanged;
        WarheadEvents.Detonated += ConfirmDetonation;
        WarheadEvents.Started += NativeStarted;
        ServerEvents.WaitingForPlayers += Clear;
        ServerEvents.RoundRestarted += Clear;
        timer = Timing.RunCoroutine(Tick());
    }

    public override void Disable()
    {
        if (live != this) return;
        live = null;
        try { Unsubscribe(); }
        finally
        {
            armor.Disable();
            DaylightVictory = null;
            DaylightDefeat = null;
            NegotiationChanged = null;
            RaidRequested = null;
            RaidDeployed = null;
            RescueResolved = null;
            arrivalProvider = null;
            arrivalOwner = null;
            opus = null;
        }
    }

    void Unsubscribe()
    {
        Timing.KillCoroutines(timer);
        ServerEvents.RoundStarted -= StartMission;
        ServerEvents.RoundEnded -= EndMission;
        PlayerEvents.RoomChanged -= RoomChanged;
        PlayerEvents.Dying -= PreventDeath;
        PlayerEvents.Death -= Died;
        PlayerEvents.Left -= Left;
        PlayerEvents.ChangedRole -= Changed;
        PlayerEvents.Hurting -= Hurting;
        PlayerEvents.Hurt -= OnCampaignHurt;
        PlayerEvents.Cuffed -= OnCampaignCuffed;
        PlayerEvents.Uncuffed -= OnCampaignUncuffed;
        PlayerEvents.Escaping -= OnCampaignEscaping;
        PlayerEvents.Escaped -= OnCampaignEscaped;
        PlayerEvents.UpdatingEffect -= FilterCombination;
        PlayerEvents.UpdatedEffect -= EffectChanged;
        WarheadEvents.Detonated -= ConfirmDetonation;
        WarheadEvents.Started -= NativeStarted;
        ServerEvents.WaitingForPlayers -= Clear;
        ServerEvents.RoundRestarted -= Clear;
        ClearOnUnload();
    }

    void ClearOnUnload()
    {
        ResetCampaign(preserveRoundLock: true);
        for (int i = 1; i <= 4; i++)
            if (slots[i] != null) Remove(slots[i], false);
        cooldowns.Clear();
        StopSound();
        ResetMission();
    }

    bool Wear(Player p, int number)
    {
        if ((number != 0 && !Config.EquipAppearance) || p == null || p.IsDestroyed) return false;
        try { return GocWear.EquipKit(p, number); }
        catch (Exception e) { Log.Warn("GocWear: " + e.Message); return false; }
    }

    static bool Alive(Player p) => p != null && !p.IsDestroyed && p.IsReady && !p.IsHost &&
        p.IsAlive && p.RoleBase is IFpcRole;

    static void Hint(Player p, string text, float duration = 2.4f)
    {
        if (Alive(p) && !p.IsDummy && p.Connection != null && !p.IsNpc)
            p.SendHint("<size=68%><color=#9ADCFB>GOC   /   </color>" + text + "</size>", duration);
    }

    Member Find(Player p)
    {
        if (p != null)
            for (int i = 1; i <= 4; i++)
                if (slots[i]?.Owner == p) return slots[i];
        return null;
    }

    static Member Current(Player p)
    {
        var s = live?.Find(p);
        return s != null && s.Valid ? s : null;
    }

    public static int Number(Player p) => Current(p)?.Number ?? 0;
    public static bool IsArming(Player p) => Current(p)?.AuthorizeAt > 0;
    public static bool SpecialActive => live?.slots[1]?.SpecialUntil > 0;
    public static float Remaining => SpecialActive ? Mathf.Max(0, live.slots[1].SpecialUntil - Now) : 0;
    public static float CooldownRemaining(Player p) => Mathf.Clamp((Current(p)?.Ready ?? 0f) - Now, 0f, SkillCooldown);
    public static bool IsProtected(Player p) => Current(p)?.ShieldUntil > Now;
    public static bool IsGuarding(Player p) => Current(p)?.GuardUntil > Now;
    public static bool IsLocked(Player p)
    {
        var s = live?.slots[2];
        return s != null && p != null && s.Target == p && s.Valid && s.OwnsLock;
    }

    public static string Status(Player p)
    {
        var neg = NegotiatorStatus(p);
        if (neg != null) return neg;
        var s = Current(p);
        if (s == null) return IsLocked(p) ? "受到奇术师定身" : "未分配 GOC 职位";
        if (DaylightFailed && s.Number == 1) return "白昼任务失败 · " + FailureReason;
        string state = s.AuthorizeAt > 0 ? "授权中 " + Seconds(s.AuthorizeAt) :
            s.SpecialUntil > 0 ? "奇术增幅协议「白昼」 " + Seconds(s.SpecialUntil) :
            s.FuryUntil > Now ? "强袭 · 输出 ×3 / 受击 ×2 " + Seconds(s.FuryUntil) :
            s.GuardUntil > Now ? "坚守 " + Seconds(s.GuardUntil) :
            s.OwnsLock ? "定身中 " + Seconds(s.LockUntil) :
            s.Ready > Now ? "冷却 " + Mathf.CeilToInt(CooldownRemaining(p)) + " 秒" : "技能就绪";
        return Labels[s.Number] + " · " + state +
            " · 207 ×3 / 1853 ×1" +
            (s.SpeedUntil > Now ? " · 移速 +25% " + Seconds(s.SpeedUntil) : "") +
            (s.ShieldUntil > Now ? " · 免死 " + Seconds(s.ShieldUntil) : "");
    }

    static string Seconds(float until) => Mathf.CeilToInt(Mathf.Max(0, until - Now)) + " 秒";

    public static bool Assign(Player p, int number, out string message) =>
        live != null ? live.TryAssignInternal(p, number, AssignmentSource.Manual, 0, out message)
                     : AssignInactive(out message);

    static bool AssignInactive(out string message) { message = "插件未启用"; return false; }

    internal bool TryAssignInternal(Player p, int number, AssignmentSource source, long raidId, out string message)
    {
        message = "请指定有效玩家，编号 1–4 分配，0 撤销";
        if (live == null || p == null || number < 0 || number > 4) return false;
        if (source == AssignmentSource.Manual && campaign.Raid == RaidPhase.Cinematic && IsReservedSeat(p))
        {
            message = "该玩家正处于自动急袭入场中，请先执行 gocneg abort 取消事务";
            return false;
        }
        if (number != 0 && IsNegotiator(p))
        {
            message = "该玩家是本回合 GOC 谈判专家，不能兼任急袭队员";
            return false;
        }
        if (source == AssignmentSource.Manual && number != 0 && IsReservedSlotNumber(number))
        {
            message = $"职位 0{number} 已被自动急袭事务预留，请先执行 gocneg abort";
            return false;
        }
        var prior = live.Find(p);
        if (number == 0)
        {
            if (prior != null) live.Remove(prior);
            live.deployed.Remove(p);
            message = "已撤销 GOC 职位";
            return true;
        }
        if (!Alive(p) || !p.IsHuman) { message = "只能分配给存活的人类角色"; return false; }
        if (prior != null && prior.Valid && prior.Number == number)
        {
            // Reattach after a manual cosmetic removal. Keep timers and grants.
            if (live.Config.EquipAppearance) prior.Suited = live.Wear(p, number);
            message = Status(p);
            return true;
        }
        var other = live.slots[number];
        if (other != null && other.Valid) { message = Labels[number] + " 已有人担任"; return false; }
        if (!p.TryGetEffect<Scp207>(out var coke) || !p.TryGetEffect<Scp1853>(out var serum))
        { message = "角色未准备好常驻效果"; return false; }
        if (other != null) live.Remove(other);
        if (prior != null && prior != other)
        {
            // Preserve the same rig during an administrative role swap.
            if (prior.Valid && live.Config.EquipAppearance && live.armor.GetKit(p) != null)
                prior.Suited = false;
            live.Remove(prior);
        }
        if (live.slots[2]?.Target == p) Release(live.slots[2]);
        if (!live.cooldowns.TryGetValue(p, out var times)) live.cooldowns[p] = times = new float[5];
        var s = new Member { Owner = p, Number = number, Role = p.Role, Life = p.LifeId, Ready = times[number] };
        live.slots[number] = s;
        live.Register(s);
        if (source == AssignmentSource.Manual && !campaign.DeploymentCommitted) campaign.ManualOverride = true;
        if (Round.IsRoundInProgress) live.ScanMap();
        s.Coke = new Grant(coke, 3, Now);
        s.Serum = new Grant(serum, 1, Now);
        Maintain(s, Now);
        s.Suited = live.Wear(p, number);
        message = Status(p) + (s.Suited ? " · 已绑定白甲" : " · 技能模式");
        Hint(p, Labels[number] + "   ·   .goc 施放   /   .goc mission 任务", 4f);
        return true;
    }

    internal void StartCampaignManual(out string response)
    {
        if (!Round.IsRoundInProgress) { response = "仅能在回合进行中手动启动谈判"; return; }
        if (campaign.BreachCommitted || campaign.Negotiation == NegotiationPhase.Agreed)
        { response = $"本回合谈判已定局（{campaign.Negotiation}）"; return; }
        if (campaign.AssigningExpert || campaign.ExpertAssignedThisRound || IsCurrentRoundNegotiatorLocked() || ExpertValid())
        { response = "本回合已分配过唯一的 GOC 谈判专家，每回合严格仅允许 1 名"; return; }
        campaign.ManualMinPlayersOverride = true;
        campaign.Negotiation = NegotiationPhase.Waiting;
        campaign.SelectAt = Now;
        campaign.SelectDeadline = Now + Config.Negotiation.SelectionGraceSeconds;
        bool ok = TryAutoSelectExpert(Now);
        response = ok ? CampaignStatusSummary() : "暂无合格科学家谈判专家，已进入等待选择状态（已临时放宽人数门槛）";
    }

    internal bool TryBreakAdmin(out string response)
    {
        if (!Round.IsRoundInProgress) { response = "仅能在回合进行中触发破裂"; return false; }
        if (campaign.BreachCommitted) { response = "本回合已触发过谈判破裂"; return false; }
        bool ok = TryBreak(BreachReason.Administrative, campaign.Generation);
        response = ok ? CampaignStatusSummary() : "当前状态无法触发破裂";
        return ok;
    }

    void Remove(Member s, bool notify = true)
    {
        if (s.Number == 3 && s.FuryUntil > 0) EndRush(s);
        slots[s.Number] = null;
        if (s.Valid)
        {
            StopSpeed(s);
            s.Coke.Restore(Now);
            s.Serum.Restore(Now);
        }
        if (s.Number == 1 && (s.AuthorizeAt > 0 || s.SpecialUntil > 0))
        {
            if (notify && Round.IsRoundInProgress) StopCommand(s, "指挥离场");
            else StopSound();
        }
        Release(s);
        if (s.Suited) Wear(s.Owner, 0);
    }

    static void Release(Member s)
    {
        if (s.Target == null) return;
        bool owned = s.OwnsLock;
        var effect = s.Snare;
        s.Target = null;
        s.Snare = null;
        s.LockUntil = 0;
        if (owned) effect.ServerDisable();
    }

    void Forget(Player p)
    {
        if (p == null) return;
        if (slots[2]?.Target == p) Release(slots[2]);
        var s = Find(p);
        if (s != null) Remove(s);
        cooldowns.Remove(p);
    }

    void Died(PlayerDeathEventArgs e)
    {
        ConfirmKill(e);
        // Process existing GOC member death record BEFORE campaign death so deferred raid recruitment can never collide.
        bool wasMember = deployed.TryGetValue(e.Player, out var rec) &&
                         (e.OldRole == rec.Role || Find(e.Player)?.Life == rec.LifeId);
        deployed.Remove(e.Player);
        Forget(e.Player);
        if (wasMember) Killed(e.Player, rec.Number);
        OnCampaignDeath(e);
    }
    void Left(PlayerLeftEventArgs e) { OnCampaignLeft(e); deployed.Remove(e.Player); Forget(e.Player); }
    void Changed(PlayerChangedRoleEventArgs e)
    {
        // Clear non-death role changes from deployed immediately so a later death in a new life never triggers Killed().
        if (e.ChangeReason != RoleChangeReason.Died) deployed.Remove(e.Player);
        OnCampaignRoleChanged(e);
        Forget(e.Player);
    }
    static void Maintain(Member s, float now)
    {
        s.CheckAt = now + .5f;
        s.ApplyingKit = true;
        try
        {
            s.Coke.Ensure();
            s.Serum.Ensure();
        }
        finally { s.ApplyingKit = false; }
    }

    // The native combination calls Poisoned.ForceIntensity synchronously. Do not
    // clear pre-existing poison or block a separate source later in the same life.
    void FilterCombination(PlayerEffectUpdatingEventArgs e)
    {
        if (e.Effect is Poisoned && e.Intensity > 0 && Find(e.Player)?.ApplyingKit == true)
            e.IsAllowed = false;
    }

    void EffectChanged(PlayerEffectUpdatedEventArgs e)
    {
        var s = slots[2];
        if (s != null && e.Effect is Ensnared && s.Target == e.Player && e.Intensity == 0)
        {
            s.Snare = null;
            s.Target = null;
        }
    }

    void Clear()
    {
        ResetCampaign(preserveRoundLock: false);
        for (int i = 1; i <= 4; i++)
            if (slots[i] != null) Remove(slots[i], false);
        cooldowns.Clear();
        StopSound();
        ResetMission();
    }

    static bool Disabled(Player p) => p.IsDisarmed || p.HasEffect<Ensnared>() || p.IsNoclipEnabled;

    public static bool Use(Player p, out string message)
    {
        if (live != null && live.IsNegotiator(p)) return live.TryStartChannel(p, out message);
        var s = Current(p);
        if (s == null) { message = "未分配有效的 GOC 职位"; return false; }
        float now = Now;
        if (s.Number == 1 && (s.AuthorizeAt > 0 || s.SpecialUntil > 0))
        { message = Status(p); return false; }
        if (now < s.Ready) { message = Status(p); return false; }
        if (now < s.NextTry) { message = "操作过快"; return false; }
        if (s.Number != 1) s.NextTry = now + .25f;
        if (Disabled(p)) { message = "被拘束、定身或穿墙状态下无法使用技能"; return false; }
        int cd;
        switch (s.Number)
        {
            case 1:
                if (live.failed || live.roundFinished) { message = "白昼任务已结束 · " + FailureReason; return false; }
                if (live.awaitingDetonation || live.won) { message = "白昼已完成守核"; return false; }
                if (!DaylightUnlocked) { message = Mission(p); Hint(p, "白昼未解锁 · .goc mission 查看进度"); return false; }
                message = live.PanelError(p, true);
                if (message != null) return false;
                live.PrepareSound();
                s.AuthorizeAt = now + live.Config.AuthorizationSeconds;
                s.LastHint = live.Config.AuthorizationSeconds;
                cd = 0;
                message = "奇术增幅协议「白昼」 · 留在地下核弹井开关旁授权 " + s.LastHint + " 秒";
                break;
            case 2:
                if (!live.Lock(s, out message)) return false;
                cd = SkillCooldown;
                break;
            case 3:
                live.Rush(s, now);
                cd = SkillCooldown;
                message = "强袭 20 秒 · 输出 ×3 / 受击 ×2 · 全队移速 +25%";
                break;
            default:
                s.GuardUntil = now + live.Config.GuardSeconds;
                live.ProtectSquad(now, s);
                cd = SkillCooldown;
                message = $"坚守 {live.Config.GuardSeconds} 秒 · 减伤 {live.Config.GuardPercent}% · 全队免死 10 秒";
                break;
        }
        s.Ready = now + cd;
        if (live.cooldowns.TryGetValue(p, out var times)) times[s.Number] = s.Ready;
        Hint(p, message);
        return true;
    }

    public static bool Cancel(Player p, out string message)
    {
        if (live != null && live.IsNegotiator(p) && live.campaign.Negotiation == NegotiationPhase.Channeling)
            return live.TryCancelChannel(p, out message);
        var s = Current(p);
        message = "没有可中止的技能";
        if (s == null || !(s.AuthorizeAt > 0 || s.SpecialUntil > 0 || s.GuardUntil > Now || s.FuryUntil > Now || (s.Number == 4 && s.ShieldUntil > Now) || s.OwnsLock)) return false;
        if (s.Number == 1) StopCommand(s, "主动中止");
        if (s.Number == 3) live.EndRush(s);
        if (s.Number == 4 && s.ShieldUntil > Now)
            for (int i = 1; i <= 4; i++)
                if (live.slots[i] != null) live.slots[i].ShieldUntil = 0;
        s.GuardUntil = 0;
        Release(s);
        message = s.Number == 1 ? "授权已中止，可立即重试" : "技能已中止，保留冷却";
        Hint(p, message);
        return true;
    }

    // Check actual game status without preparing, unlocking or changing the vanilla timer.
    string PanelError(Player p, bool requireProximity)
    {
        if (!Config.AllowCommander) return "本服已关闭指挥授权";
        if (!Round.IsRoundInProgress) return "仅能在回合中授权";
        var panel = Warhead.BaseNukesitePanel;
        if (!Warhead.Exists || panel == null || panel.lever == null) return "地下核弹井开关不可用";
        if (Warhead.IsLocked || Warhead.IsDetonated || Warhead.IsDetonationInProgress ||
            Warhead.CooldownTime > 0) return "白昼弹头暂不可用";
        if (!Warhead.LeverStatus) return "请先打开地下核弹井开关";
        if (!requireProximity) return null;
        // The lever is a map instance, independent of the surface reader and seed.
        var eye = p.Camera.position;
        Vector3 delta = panel.lever.position - eye;
        if (delta.sqrMagnitude > Config.PanelRange * Config.PanelRange || Mathf.Abs(delta.y) > 1.8f)
            return "请到地下核弹井开关旁";
        float distance = delta.magnitude;
        if (distance > .15f && Physics.Raycast(eye, delta / distance, out RaycastHit hit,
            distance - .15f, coverMask, QueryTriggerInteraction.Ignore) &&
            !hit.transform.IsChildOf(panel.lever)) return "地下核弹井开关前有遮挡";
        return null;
    }

    static void Announce(string text)
    {
        if (global::Broadcast.Singleton != null)
            Server.SendBroadcast("<size=70%><color=#FFC178>GOC   /   奇术增幅协议「白昼」</color>   ·   " + text + "</size>",
                3, global::Broadcast.BroadcastFlags.Normal, false);
    }

    static void StopCommand(Member s, string reason)
    {
        live?.StopSound();
        bool siteWide = s.SpecialUntil > 0;
        if (live != null) live.ResetSilo();
        s.AuthorizeAt = s.SpecialUntil = 0;
        if (siteWide) Announce("已中止 · " + reason);
        else Hint(s.Owner, "授权中止 · " + reason);
    }

    void NativeStarted(WarheadStartedEventArgs e)
    {
        var s = slots[1];
        if (s != null && (s.AuthorizeAt > 0 || s.SpecialUntil > 0))
            StopCommand(s, "常规核弹已启动");
    }

    void Progress(Member s)
    {
        var p = s.Owner;
        var reason = Disabled(p) ? "指挥无法行动" : PanelError(p, s.AuthorizeAt > 0);
        if (reason != null)
        {
            StopCommand(s, reason);
            return;
        }
        if (s.AuthorizeAt > 0)
        {
            int auth = Mathf.CeilToInt(s.AuthorizeAt - Now);
            if (auth > 0)
            {
                if (auth != s.LastHint)
                {
                    s.LastHint = auth;
                    Hint(p, $"地下核弹井 · 正在授权   {auth}", 1.1f);
                }
                return;
            }
            s.AuthorizeAt = 0;
            ResetSilo();
            s.SpecialUntil = Now + HoldSeconds;
            frame = 0;
            playback = Timing.RunCoroutine(StreamMusic(s));
            s.LastHint = 0;
            Announce($"白昼弹头授权成功 · 守核 {HoldSeconds} 秒");
        }
        if (!CheckSilo(s)) return;
        int left = Mathf.CeilToInt(s.SpecialUntil - Now);
        if (left <= 0)
        {
            // Close the independent state before the synchronous native Started callback.
            s.SpecialUntil = 0;
            ResetSilo();
            CompleteHold();
        }
        else if (left != s.LastHint)
        {
            s.LastHint = left;
            string label = $"<size=64%><color=#A2DCFA>白 昼   /   DAYLIGHT</color>    <color=#FFC178>{left / 60:0}:{left % 60:00}</color>    守卫核弹井</size>";
            if (emptySince >= 0) label += $"\n<size=59%><color=#FF926F>核弹井空置   /   {Mathf.CeilToInt(SiloGraceRemaining)} 秒内返回</color></size>";
            foreach (var viewer in Player.List)
                if (!viewer.IsDestroyed && viewer.IsReady && !viewer.IsHost && !viewer.IsDummy &&
                    viewer.Connection != null && !viewer.IsNpc) viewer.SendHint(label, 1.1f);
        }
    }

    // Intersect the camera ray with a vertical body capsule on the server. The nearest
    // body blocks the ray even when friendly. The wear plugin can hide the stock model.
    Player Aim(Player p, float range)
    {
        Vector3 origin = p.Camera.position, dir = p.Camera.forward;
        float closest = range;
        if (Physics.Raycast(origin, dir, out RaycastHit hit, range, coverMask, QueryTriggerInteraction.Ignore))
            closest = hit.distance;
        Player target = null;
        foreach (var q in Player.List)
        {
            if (p == q || !Alive(q) || q.Camera == null) continue;
            Vector3 offset = q.Position - origin;
            if (offset.sqrMagnitude > (range + 1f) * (range + 1f)) continue;
            float horizontal = dir.x * dir.x + dir.z * dir.z;
            float rayY = horizontal > .0001f ?
                dir.y * (dir.x * offset.x + dir.z * offset.z) / horizontal : 0;
            offset.y = Mathf.Clamp(rayY, offset.y - .48f, Mathf.Max(offset.y, q.Camera.position.y - origin.y));
            float depth = Vector3.Dot(offset, dir);
            if (depth <= 0 || depth > closest || (offset - dir * depth).sqrMagnitude > .31f * .31f) continue;
            if (q.RoleBase is ICustomVisibilityRole role &&
                role.VisibilityController != null &&
                role.VisibilityController.GetActiveFlags(p.ReferenceHub) != InvisibilityFlags.None) continue;
            closest = depth;
            target = q;
        }
        if (target == null || Find(target) != null || target.IsGodModeEnabled || target.IsNoclipEnabled ||
            target.HasEffect<SpawnProtected>() || target.HasEffect<Invisible>() ||
            !HitboxIdentity.IsEnemy(p.ReferenceHub, target.ReferenceHub)) return null;
        return target;
    }

    bool Lock(Member s, out string message)
    {
        var q = Aim(s.Owner, Config.LockRange);
        message = $"请瞄准 {Config.LockRange:0.#} 米内可见的敌人";
        if (q == null) return false;
        if (!q.TryGetEffect<Ensnared>(out var effect) || effect.IsEnabled || !effect.AllowEnabling)
        { message = "目标已被定身或免疫"; return false; }
        q.EnableEffect(effect, 1, LockSeconds, false);
        if (!effect.IsEnabled) { message = "目标抵抗了定身"; return false; }
        s.Target = q;
        s.TargetLife = q.LifeId;
        s.Snare = effect;
        s.LockUntil = Now + LockSeconds;
        message = "术式锁定 · 单体定身 5 秒";
        Hint(q, "受奇术师定身 5 秒 · 仍可转向", 3f);
        return true;
    }

    void Rush(Member caster, float now)
    {
        caster.FuryUntil = now + RushSeconds;
        for (int i = 1; i <= 4; i++)
        {
            var ally = slots[i];
            if (ally == null || !ally.Valid || !ally.Owner.TryGetEffect<MovementBoost>(out var boost)) continue;
            ally.SpeedUntil = caster.FuryUntil;
            // MovementBoost represents percentage points. Keep a stronger outside boost.
            if (boost.Intensity < RushBoost || (boost.Intensity == RushBoost && boost.Duration > 0))
            {
                ally.Boost = new Grant(boost, RushBoost, now);
                ally.Boost.Ensure();
            }
            if (ally != caster) Hint(ally.Owner, "守夜人 · 全队移速 +25%   /   20 秒");
        }
    }

    static void StopSpeed(Member ally)
    {
        if (ally.Valid) ally.Boost?.Restore(Now);
        ally.Boost = null;
        ally.SpeedUntil = 0;
    }

    void EndRush(Member caster)
    {
        caster.FuryUntil = 0;
        for (int i = 1; i <= 4; i++)
            if (slots[i] != null && slots[i].SpeedUntil > 0) StopSpeed(slots[i]);
    }

    // A per-life deadline avoids God mode, polling and undoing other plugins' effects.
    void ProtectSquad(float now, Member caster)
    {
        for (int i = 1; i <= 4; i++)
        {
            Member ally = slots[i];
            if (ally == null || !ally.Valid) continue;
            ally.ShieldUntil = now + 10f;
            ally.SavedNotice = 0;
            if (ally != caster) Hint(ally.Owner, "裁决者 · 全队免死 10 秒", 2.5f);
        }
    }

    void PreventDeath(PlayerDyingEventArgs e)
    {
        if (!e.IsAllowed) return;
        var ally = Find(e.Player);
        float t = Now;
        if (ally == null || ally.ShieldUntil <= t || !ally.Valid) return;
        e.IsAllowed = false;
        e.Player.Health = 1f;
        if (t >= ally.SavedNotice)
        {
            Hint(e.Player, "裁决者 · 已抵挡致命伤  /  免死 " + Seconds(ally.ShieldUntil), 1.35f);
            ally.SavedNotice = t + .9f;
        }
    }

    void Hurting(PlayerHurtingEventArgs e)
    {
        if (!e.IsAllowed) return;
        if (e.DamageHandler is UniversalDamageHandler ambient &&
            ambient.TranslationId == DeathTranslations.Scp207.Id && Current(e.Player) != null)
        {
            e.IsAllowed = false;
            return;
        }
        if (e.Attacker == null || e.Player == e.Attacker ||
            !(e.DamageHandler is AttackerDamageHandler d) || !(d.Damage > 0) || float.IsInfinity(d.Damage)) return;
        Member actor = Current(e.Attacker), victim = Current(e.Player);
        float now = Now;
        if (actor?.FuryUntil > now && victim == null &&
            HitboxIdentity.IsEnemy(e.Attacker.ReferenceHub, e.Player.ReferenceHub)) d.Damage *= 3f;
        if (victim?.FuryUntil > now) d.Damage *= 2f;
        if (victim?.Number == 4)
            d.Damage *= 1 - (victim.GuardUntil > now ? Config.GuardPercent : Config.ArmorPercent) * .01f;
    }

    IEnumerator<float> Tick()
    {
        while (live == this)
        {
            ResolveTimeout();
            CheckOutcome();
            try { TickCampaign(Now); } catch (Exception ex) { Log.Error("[GocSkills] Campaign tick: " + ex); }
            for (int i = 1; i <= 4; i++)
            {
                var s = slots[i];
                if (s == null) continue;
                try
                {
                    if (!s.Valid) { Forget(s.Owner); continue; }
                    float now = Now;
                    Investigate(s, now);
                    if (s.FuryUntil > 0 && s.FuryUntil <= now) EndRush(s);
                    if (now >= s.CheckAt) Maintain(s, now);
                    if (s.AuthorizeAt > 0 || s.SpecialUntil > 0) Progress(s);
                    if (s.Target != null && (!s.OwnsLock || !Alive(s.Target) || Now >= s.LockUntil))
                        Release(s);
                }
                catch (Exception ex) { Log.Error(ex.ToString()); Remove(s); }
            }
            yield return Timing.WaitForSeconds(.1f);
        }
    }
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class GocKitCommand : ICommand
{
    public string Command => "gockit";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "gockit <player id> <1-4 | 0 | status | cancel>";
    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        response = Description;
        if (!(sender is CommandSender op) || (!op.FullPermissions &&
            (op.Permissions & (ulong)PlayerPermissions.PlayersManagement) == 0))
        { response = "PlayersManagement required."; return false; }
        if (args.Count != 2 || !int.TryParse(args.Array[args.Offset], out int id)) return false;
        var p = Player.Get(id);
        if (p == null || p.IsHost) { response = "未找到目标玩家"; return false; }
        var arg = args.Array[args.Offset + 1];
        if (arg.Equals("status", StringComparison.OrdinalIgnoreCase)) { response = GocSkills.Status(p); return true; }
        if (arg.Equals("cancel", StringComparison.OrdinalIgnoreCase)) return GocSkills.Cancel(p, out response);
        if (!int.TryParse(arg, out int number)) return false;
        return GocSkills.Assign(p, number, out response);
    }
}

[CommandHandler(typeof(ClientCommandHandler))]
public sealed class GocCommand : ICommand
{
    public string Command => "goc";
    public string[] Aliases => Array.Empty<string>();
    public string Description => ".goc [status | mission | talk | break | rescue | cancel | help]";
    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        response = Description;
        var p = Player.Get(sender);
        if (p == null || p.IsHost) return false;
        if (args.Count == 0) return GocSkills.Use(p, out response);
        if (args.Count != 1) return false;
        switch (args.Array[args.Offset].ToLowerInvariant())
        {
            case "status": response = GocSkills.Status(p); return true;
            case "mission": response = GocSkills.Mission(p); return true;
            case "talk":
            case "negotiate":
                return GocSkills.LiveInstance != null && GocSkills.LiveInstance.TryStartChannel(p, out response);
            case "break":
            case "distress":
                return GocSkills.LiveInstance != null && GocSkills.LiveInstance.TryManualBreak(p, out response);
            case "rescue": response = GocSkills.RescueStatus(p); return true;
            case "cancel": return GocSkills.Cancel(p, out response);
            case "help": response = GocSkills.HelpFor(p); return true;
            default: return false;
        }
    }
}
