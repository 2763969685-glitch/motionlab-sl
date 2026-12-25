using System;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using UnityEngine;

public sealed partial class GocSkills
{
    void TickRescue(float now)
    {
        var c = campaign;
        if (!Config.Rescue.Enabled || c.RescueCommitted) return;
        if (c.Rescue != RescuePhase.Pending && c.Rescue != RescuePhase.Located && c.Rescue != RescuePhase.Escorted)
            return;

        if (!ExpertValid())
        {
            if (!c.ExpertDeathPending && !c.ExpertEscapedPending)
                CommitRescue(RescuePhase.Lost, "谈判专家失联", c.Expert);
            return;
        }

        // If raid was aborted or a deployed squad (even partial 1-3 members) has zero survivors, abandon rescue cleanly.
        if (Survivors() == 0)
        {
            if (c.Raid == RaidPhase.Aborted || (c.DeploymentCommitted && c.Raid == RaidPhase.Active) || (hadFullSquad && failed))
            {
                CommitRescue(RescuePhase.Abandoned, c.Raid == RaidPhase.Aborted ? "急袭行动中止" : "急袭小队全员阵亡", c.Expert);
            }
            return;
        }

        var exp = c.Expert;
        Vector3 ep = exp.Position;
        var expRoom = exp.Room;

        float bestDistSq = float.PositiveInfinity;
        bool sameRoomClose = false;
        float rdvSq = Config.Rescue.RendezvousRange * Config.Rescue.RendezvousRange;
        float escSq = Config.Rescue.EscortRange * Config.Rescue.EscortRange;

        for (int i = 1; i <= 4; i++)
        {
            var m = slots[i];
            // Never allow the expert to escort themselves.
            if (m == null || !m.Valid || m.Owner == exp) continue;
            float dSq = (m.Owner.Position - ep).sqrMagnitude;
            if (dSq < bestDistSq) bestDistSq = dSq;
            if (dSq <= rdvSq && (expRoom == null || m.Owner.Room == expRoom))
                sameRoomClose = true;
        }

        if (c.Rescue == RescuePhase.Pending)
        {
            if (bestDistSq <= escSq * 4f)
            {
                c.Rescue = RescuePhase.Located;
                Hint(exp, "已定位 GOC 急袭小队 · 靠近队员完成汇合", 3f);
            }
        }

        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located)
        {
            if (exp.IsDisarmed)
            {
                c.RendezvousSince = 0f;
                return;
            }
            if (sameRoomClose)
            {
                if (c.RendezvousSince <= 0f) c.RendezvousSince = now;
                else if (now - c.RendezvousSince >= Config.Rescue.RendezvousSeconds)
                {
                    c.Rescue = RescuePhase.Escorted;
                    c.EscortLostSince = 0f;
                    Hint(exp, "已与 GOC 急袭小队汇合 · 随队前往地表撤离", 4f);
                    for (int i = 1; i <= 4; i++)
                        if (slots[i] != null && slots[i].Valid)
                            Hint(slots[i].Owner, "已与谈判专家汇合 · 护送至地表逃生点", 4f);
                }
            }
            else
            {
                c.RendezvousSince = 0f;
            }
        }
        else if (c.Rescue == RescuePhase.Escorted)
        {
            if (exp.IsDisarmed)
            {
                c.EscortLostSince = 0f;
                return;
            }
            if (bestDistSq <= escSq)
            {
                c.EscortLostSince = 0f;
            }
            else
            {
                if (c.EscortLostSince <= 0f) c.EscortLostSince = now;
                else if (now - c.EscortLostSince >= Config.Rescue.EscortGraceSeconds)
                {
                    c.Rescue = RescuePhase.Located;
                    c.RendezvousSince = 0f;
                    c.EscortLostSince = 0f;
                    Hint(exp, "已脱离急袭小队护送范围 · 请重新靠近队员汇合", 3f);
                }
            }
        }
    }

    void OnCampaignEscaping(PlayerEscapingEventArgs e)
    {
        var p = e.Player;
        if (p == null || !IsNegotiator(p)) return;
        var c = campaign;
        c.ExpertEscapedPending = false;
        c.ExpertEscapeRoleConfirmed = false;
        if (!e.IsAllowed) return;

        bool cuffed = p.IsDisarmed;
        bool eligible = (!cuffed || Config.Rescue.AllowCuffedEscape) &&
                        (!Config.Rescue.RequireEscortOnEscape || (c.Rescue == RescuePhase.Escorted && Survivors() > 0));
        c.ExpertEscapedPending = true;
        c.ExpertEscapePendingUntil = Now + 0.5f;
        c.ExpertEscapeEligible = eligible;
        c.ExpertEscapeCuffed = cuffed;
        c.ExpertEscapeLife = c.ExpertLife;
        c.ExpertEscapeOldRole = c.ExpertRole;
        c.ExpertEscapeExpectedRole = e.NewRole;
    }

    void OnCampaignEscaped(PlayerEscapedEventArgs e)
    {
        var p = e.Player;
        var c = campaign;
        if (p == null || c.Expert != p || !c.ExpertEscapedPending) return;
        bool roleCommitted = c.ExpertEscapeRoleConfirmed;
        c.ExpertEscapedPending = false;
        c.ExpertEscapeRoleConfirmed = false;
        c.ExpertEscapePendingUntil = 0f;

        // Guard against another plugin cancelling ChangingRole(Escaped) inside Escape.ServerHandlePlayer.
        if (!roleCommitted) return;

        Player snapExpert = c.Expert;
        bool eligible = c.ExpertEscapeEligible && (!Config.Rescue.RequireEscortOnEscape || Survivors() > 0);
        bool cuffed = c.ExpertEscapeCuffed;

        c.Expert = null;
        c.ExpertLife = 0;
        c.ExpertRole = PlayerRoles.RoleTypeId.None;

        if (cuffed && !Config.Rescue.AllowCuffedEscape)
        {
            CommitRescue(RescuePhase.Lost, "被拘束押送撤离", snapExpert);
            return;
        }
        if (!c.BreachCommitted && (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling))
        {
            c.Negotiation = NegotiationPhase.Lost;
            EmitNegotiation();
            return;
        }
        if (c.Rescue == RescuePhase.Pending || c.Rescue == RescuePhase.Located || c.Rescue == RescuePhase.Escorted)
        {
            if (eligible)
                CommitRescue(RescuePhase.Rescued, "谈判专家已成功撤离", snapExpert);
            else
                CommitRescue(RescuePhase.Lost, "未在急袭小队护送下独立撤离", snapExpert);
        }
    }

    void CommitRescue(RescuePhase phase, string detail, Player expertSnapshot = null)
    {
        var c = campaign;
        if (c.RescueCommitted) return;
        c.RescueCommitted = true;
        c.Rescue = phase;
        if (phase == RescuePhase.Rescued)
            AnnounceCampaign("谈判专家已成功撤离 · 营救支线完成");
        SafeRaise(RescueResolved, new RescueSnapshot
        {
            Generation = c.Generation,
            Phase = phase,
            Expert = expertSnapshot ?? (ExpertValid() ? c.Expert : null),
            Detail = detail
        });
    }

    public static string RescueStatus(Player viewer)
    {
        if (live == null) return "插件未启用";
        var c = live.campaign;
        if (c.Rescue == RescuePhase.None) return "本回合暂无营救支线";
        string phase = c.Rescue switch
        {
            RescuePhase.Pending => "待汇合",
            RescuePhase.Located => "已定位，待近距汇合",
            RescuePhase.Escorted => "护送中，前往地表逃生点",
            RescuePhase.Rescued => "营救成功",
            RescuePhase.Killed => "谈判专家已阵亡",
            RescuePhase.Lost => "谈判专家失联",
            RescuePhase.Abandoned => "营救终止",
            _ => c.Rescue.ToString()
        };
        // Only reveal expert zone to the expert, active GOC squad members, or RA administrators.
        bool canSeeZone = viewer != null && (live.IsNegotiator(viewer) || Current(viewer) != null || viewer.RemoteAdminAccess);
        string zone = canSeeZone && live.ExpertValid() ? $" · 区域：{c.Expert.Zone}" : "";
        return $"谈判专家营救：{phase}{zone}";
    }
}
