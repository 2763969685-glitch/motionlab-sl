using System;
using System.Collections.Generic;
using System.Text;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using MapGeneration;
using PlayerRoles;
using UnityEngine;
using Player = LabApi.Features.Wrappers.Player;

public sealed partial class GocSkills
{
    const float SurveyDuration = 10f;
    // Key each generated room separately. A room with a missing SCP or empty
    // locker still counts. Random loose item spawns are not containment rooms.
    static readonly Dictionary<RoomName,string> Containment = new Dictionary<RoomName,string> {
        [RoomName.Lcz173] = "173", [RoomName.Lcz330] = "330", [RoomName.Lcz914] = "914",
        [RoomName.Hcz049] = "049", [RoomName.Hcz079] = "079", [RoomName.Hcz096] = "096",
        [RoomName.Hcz106] = "106", [RoomName.Hcz939] = "939", [RoomName.Hcz127] = "127"
    };
    readonly Dictionary<Room,string> objectives = new Dictionary<Room,string>();
    readonly HashSet<Room> investigated = new HashSet<Room>();
    bool scanned;
    int kills;
    string firstRoute = "";
    public static int ScpKills => live?.kills ?? 0;
    public static int RoomsTotal => live?.objectives.Count ?? 0;
    public static int RoomsDone => live?.investigated.Count ?? 0;
    public static string UnlockRoute => live?.firstRoute ?? "";
    public static bool DaylightUnlocked => ScpKills > 0 || (RoomsTotal > 0 && RoomsDone == RoomsTotal);
    public static bool Surveyed(Room r) => r != null && live != null && live.investigated.Contains(r);
    public static bool IsObjective(Room r) => r != null && live != null && live.objectives.ContainsKey(r);

    void ResetMission()
    {
        won = awaitingDetonation = false;
        ResetOutcome();
        frame = 0;
        kills = 0;
        firstRoute = "";
        scanned = false;
        objectives.Clear();
        investigated.Clear();
        foreach (var s in slots) if (s != null) ResetVisit(s);
    }

    void StartMission()
    {
        ResetMission();
        foreach (var member in slots) if (member != null && member.Valid) Register(member);
        ScanMap();
        StartCampaign();
    }

    void ScanMap()
    {
        if (scanned) return;
        foreach (var r in Room.List)
        {
            if (r == null || r.IsDestroyed) continue;
            if (Containment.TryGetValue(r.Name, out var id)) objectives[r] = id;
            else if (Config.AdditionalRooms != null &&
                Array.Exists(Config.AdditionalRooms, k => string.Equals(k, r.Name.ToString(), StringComparison.OrdinalIgnoreCase)))
                objectives[r] = r.Name.ToString();
        }
        scanned = objectives.Count > 0;
    }

    static void ResetVisit(Member s)
    {
        s.InRoom = null;
        s.Since = 0;
        s.Notice = 0;
    }

    void RoomChanged(PlayerRoomChangedEventArgs e)
    {
        var s = Find(e.Player);
        if (s != null && s.InRoom != null && s.InRoom != e.NewRoom) ResetVisit(s);
        if (s != null && SpecialActive && e.NewRoom?.Name == RoomName.HczWarhead &&
            s.Valid && !s.Owner.IsNoclipEnabled && !EmptyExpired()) ResetSilo();
    }

    void NotifySquad(string line)
    {
        for (int i = 1; i <= 4; i++)
            if (slots[i]?.Valid == true) Hint(slots[i].Owner, line, 3f);
    }

    void Unseal(string route)
    {
        if (firstRoute.Length != 0 || !DaylightUnlocked) return;
        firstRoute = route;
        for (int i = 1; i <= 4; i++)
            if (slots[i] != null) ResetVisit(slots[i]);
        NotifySquad("奇术增幅协议「白昼」已解锁 · 指挥前往地下核弹井");
    }

    void ConfirmKill(PlayerDeathEventArgs e)
    {
        if (Terminal || !Round.IsRoundInProgress || e.Attacker == null || e.Attacker == e.Player ||
            Current(e.Attacker) == null) return;
        // At Death the victim can already be a spectator. Use the recorded previous role.
        if (!PlayerRoleLoader.AllRoles.TryGetValue(e.OldRole, out var old) || old.Team != Team.SCPs) return;
        kills++;
        Unseal("kill");
    }

    void Investigate(Member s, float now)
    {
        if (Terminal || DaylightUnlocked || !Round.IsRoundInProgress) return;
        if (!scanned) ScanMap();
        var r = s.Owner.Room;
        if (r == null || !objectives.TryGetValue(r, out var code) ||
            investigated.Contains(r) || s.Owner.IsNoclipEnabled)
        {
            if (s.InRoom != null) ResetVisit(s);
            return;
        }
        if (s.InRoom != r)
        {
            s.InRoom = r;
            s.Since = now;
            s.Notice = 0;
        }
        float elapsed = now - s.Since;
        if (elapsed < SurveyDuration)
        {
            int sec = Mathf.CeilToInt(SurveyDuration - elapsed);
            if (s.Notice != sec)
            {
                s.Notice = sec;
                Hint(s.Owner, $"白昼 · 调查 {code}   /   留在室内 {sec} 秒   ·   {RoomsDone}/{RoomsTotal}", 1.12f);
            }
            return;
        }
        ResetVisit(s);
        if (!investigated.Add(r)) return;
        if (DaylightUnlocked) Unseal("survey");
        else NotifySquad($"白昼 · 已调查 {code}   /   {RoomsDone} / {RoomsTotal}");
    }

    public static string Mission(Player player)
    {
        if (DaylightFailed) return "白昼任务失败 · " + FailureReason;
        if (DaylightWon) return "白昼任务胜利";
        if (Current(player) == null) return "未分配 GOC 职位";
        var state = new StringBuilder("奇术增幅协议「白昼」 · ");
        if (DaylightUnlocked) state.Append(UnlockRoute == "kill" ? "击杀解锁" : "调查解锁").Append(" · 指挥前往地下核弹井");
        else state.Append("未解锁 · 击杀一名 SCP 或完成全部调查");
        state.Append(" · SCP 击杀 ").Append(ScpKills).Append(" · 调查 ").Append(RoomsDone).Append('/').Append(RoomsTotal);
        if (!DaylightUnlocked)
        {
            state.Append(" · 每间连续 10 秒 · 待查");
            foreach (var entry in live.objectives)
                if (!live.investigated.Contains(entry.Key)) state.Append("  ").Append(entry.Value);
        }
        if (live != null && live.campaign.Rescue != RescuePhase.None)
            state.Append(" | ").Append(RescueStatus(player));
        return state.ToString();
    }
}
