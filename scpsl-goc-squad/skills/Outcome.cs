using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Features.Wrappers;
using MapGeneration;
using MEC;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public sealed partial class GocSkills
{
    const float EmptyLimit = 10f;
    // Keep a separate deployment record through the engine's role change during Death.
    struct DeployedRecord
    {
        internal int Number;
        internal int LifeId;
        internal PlayerRoles.RoleTypeId Role;
    }
    readonly Dictionary<Player, DeployedRecord> deployed = new Dictionary<Player, DeployedRecord>();
    readonly HashSet<Player> casualties = new HashSet<Player>();
    readonly List<Player> obsolete = new List<Player>(4);
    bool failed, deployedThisRound, roundFinished, hadFullSquad;
    float emptySince = -1;
    int outcomeGeneration;
    string failure = "";
    bool Terminal => won || failed || awaitingDetonation || roundFinished;
    public static event Action DaylightDefeat;
    public static bool DaylightFailed => live?.failed == true;
    public static string FailureReason => live?.failure ?? "";
    public static float SiloGraceRemaining => live == null || live.emptySince < 0 ? 0 :
        Mathf.Max(0,live.emptySince + EmptyLimit - Now);

    void ResetOutcome()
    {
        outcomeGeneration++;
        failed = deployedThisRound = roundFinished = hadFullSquad = false;
        failure = "";
        deployed.Clear();
        casualties.Clear();
        obsolete.Clear();
        ResetSilo();
    }

    int Survivors()
    {
        int n = 0;
        foreach (var member in slots) if (member != null && member.Valid) n++;
        return n;
    }

    void Register(Member member)
    {
        if (Terminal) return;
        deployed[member.Owner] = new DeployedRecord { Number = member.Number, LifeId = member.Life, Role = member.Role };
        casualties.Remove(member.Owner);
        if (Round.IsRoundInProgress) deployedThisRound = true;
        if (Survivors()==4) { hadFullSquad=true; casualties.Clear(); }
    }

    void Killed(Player who,int number)
    {
        if (!deployedThisRound || Terminal) return;
        casualties.Add(who);
        if (hadFullSquad && casualties.Count>=4 && Survivors()==0)
        {
            Defeat("急袭小队全员阵亡");
            return;
        }
        if (number != 1) return;
        if (slots[1]?.Valid == true) return;
        // Use the existing life, investigation clock, kit and team-wide grants.
        // A snare/disarm can block authorization but never disqualifies a survivor.
        for (int i=2; i<=4; ++i)
        {
            Member heir = slots[i];
            if (heir == null || !heir.Valid) continue;
            slots[i] = null;
            slots[1] = heir;
            heir.Number = 1;
            deployed[heir.Owner] = new DeployedRecord { Number = 1, LifeId = heir.Life, Role = heir.Role };
            heir.Ready = heir.NextTry = heir.GuardUntil = 0;
            heir.AuthorizeAt = heir.SpecialUntil = 0;
            heir.LastHint = -1;
            ResetSilo();
            Release(heir);
            if (heir.FuryUntil > 0) EndRush(heir);
            heir.Suited = Wear(heir.Owner, 1) || heir.Suited;
            NotifySquad("指挥阵亡 · " + Labels[i] + " 已接任指挥");
            Hint(heir.Owner, "已自动接任 01 指挥 · " +
                (DaylightUnlocked ? "请回地下核弹井重新授权" : "继续完成白昼解锁任务"), 4f);
            return;
        }
        Defeat("指挥阵亡 · 无人可接任");
    }

    void CheckOutcome()
    {
        if (Terminal) return;
        // Forget administrative role changes and disconnections, never count them as casualties.
        foreach (var item in deployed) if (Find(item.Key)==null) obsolete.Add(item.Key);
        foreach (var old in obsolete) deployed.Remove(old);
        obsolete.Clear();
    }

    void ResetSilo() { emptySince=-1; }
    bool EmptyExpired() => emptySince>=0 && Now>=emptySince+EmptyLimit;
    bool CheckSilo(Member commander)
    {
        // Compare deadlines rather than tick order: a full hold before the vacancy
        // timeout wins even if both are observed by the same server tick.
        if (EmptyExpired() && emptySince+EmptyLimit<=commander.SpecialUntil)
        {
            StopCommand(commander,"核弹井连续 10 秒无人驻守 · 可重新授权");
            return false;
        }
        foreach (var member in slots)
        {
            if (member!=null && member.Valid && !member.Owner.IsNoclipEnabled &&
                member.Owner.Room?.Name==RoomName.HczWarhead)
            {
                if (emptySince>=0) { ResetSilo(); commander.LastHint=-1; }
                return true;
            }
        }
        if (emptySince<0) { emptySince=Now; commander.LastHint=-1; }
        return true;
    }

    void EndMission(RoundEndedEventArgs _)
    {
        roundFinished=true;
        EndCampaignOnRoundEnd();
        // The native detonation event may be dispatched after RoundEnded.
        if (!awaitingDetonation && !won && !failed && deployedThisRound)
            Defeat("回合结束 · 白昼未完成");
    }

    void Defeat(string reason)
    {
        if (won || failed || awaitingDetonation || !deployedThisRound) return;
        failed=true;
        failure=reason;
        ResetSilo();
        var commander=slots[1];
        if (commander!=null) commander.AuthorizeAt=commander.SpecialUntil=0;
        StopSound();
        var listeners=DaylightDefeat;
        if (listeners==null) PlayDefeatTitle();
        else foreach (Action listener in listeners.GetInvocationList())
        {
            try { listener(); } catch(Exception ex) { Log.Error(ex.ToString()); }
        }
    }

    public static void PlayDefeatTitle()
    {
        if (live!=null && live.failed) Timing.RunCoroutine(live.ShowDefeat(live.outcomeGeneration));
    }

    IEnumerator<float> ShowDefeat(int generation)
    {
        string[] bands={"━━━━   ━━━━","━━━  ╳  ━━━","━━  ╳  ━━","━  ╳  ━"};
        string[] lines={"白  昼","白  昼    /    DAYLIGHT","行 动 失 败","行 动 失 败"};
        for (int i=0;i<lines.Length && live==this && generation==outcomeGeneration && failed;i++)
        {
            string note=i==3?failure:"";
            string status=i<2?"DAYLIGHT   /   GOC":"DAYLIGHT   /   MISSION FAILED";
            string caption=$"<size=57%><color=#B3D8EC>GOC   ·   01—04</color>    <color=#FF9177>{bands[i]}</color>    <color=#B3D8EC>SITE-02</color></size>\n"+
                $"<size=110%><b><color=#F6F9FF>{lines[i]}</color></b></size>\n"+
                $"<size=60%><color=#FF9177>{status}</color></size>\n<size=74%><color=#DAE6F2>{note}</color></size>";
            foreach (var viewer in Player.List)
                if (!viewer.IsDestroyed && viewer.IsReady && !viewer.IsHost && !viewer.IsDummy &&
                    !viewer.IsNpc && viewer.Connection!=null) viewer.SendHint(caption,i==3?4.5f:.60f);
            yield return Timing.WaitForSeconds(.31f);
        }
    }
}
