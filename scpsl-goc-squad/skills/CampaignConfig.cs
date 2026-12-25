using System;
using System.Collections.Generic;
using MapGeneration;
using PlayerRoles;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public sealed class NegotiationSettings
{
    public bool Enabled { get; set; } = true;
    public int MinimumPlayers { get; set; } = 1;
    public float InitialDelaySeconds { get; set; } = 5f;
    public float SelectionGraceSeconds { get; set; } = 30f;
    public bool ScientistOnly { get; set; } = true;
    public bool DeathOnlyTrigger { get; set; } = true;
    public bool GrantSpecialKeycard { get; set; } = true;
    public bool ReplaceScientistKeycard { get; set; } = true;
    public string KeycardName { get; set; } = "GOC 谈判专家通行证";
    public string KeycardLabel { get; set; } = "GOC NEGOTIATOR";
    public string KeycardSerial { get; set; } = "GOC-NEG-01";
    public bool ExcludeDeadNegotiatorFromRaid { get; set; } = true;
    public string[] EligibleRoles { get; set; } = { "Scientist" };
    public string[] Rooms { get; set; } = { "EzIntercom" };
    public float DeadlineSeconds { get; set; } = 180f;
    public float ChannelSeconds { get; set; } = 12f;
    public float DisruptionRadius { get; set; } = 4f;
    public float DamageRetrySeconds { get; set; } = 2f;
    public float DetentionSeconds { get; set; } = 3f;
    public bool AllowManualBreak { get; set; } = false;
    public bool RaidOnScpKill { get; set; } = true;
    public bool RaidOnHumanKill { get; set; } = true;
    public bool RaidOnEnvironmentalDeath { get; set; } = true;
    public bool RaidOnDisconnect { get; set; } = false;

    internal readonly HashSet<RoleTypeId> ParsedRoles = new HashSet<RoleTypeId>();
    internal readonly HashSet<RoomName> ParsedRooms = new HashSet<RoomName>();

    internal static bool IsHumanPlayableRole(RoleTypeId role)
    {
        if (!Enum.IsDefined(typeof(RoleTypeId), role)) return false;
        switch (role)
        {
            case RoleTypeId.ClassD:
            case RoleTypeId.Scientist:
            case RoleTypeId.FacilityGuard:
            case RoleTypeId.NtfPrivate:
            case RoleTypeId.NtfSergeant:
            case RoleTypeId.NtfSpecialist:
            case RoleTypeId.NtfCaptain:
            case RoleTypeId.ChaosConscript:
            case RoleTypeId.ChaosRifleman:
            case RoleTypeId.ChaosMarauder:
            case RoleTypeId.ChaosRepressor:
                return true;
            default:
                return false;
        }
    }

    internal void Normalize()
    {
        MinimumPlayers = Mathf.Clamp(MinimumPlayers, 1, 100);
        InitialDelaySeconds = Bound(InitialDelaySeconds, 0f, 180f, 5f);
        SelectionGraceSeconds = Bound(SelectionGraceSeconds, 2f, 180f, 30f);
        DeadlineSeconds = Bound(DeadlineSeconds, 20f, 900f, 180f);
        ChannelSeconds = Bound(ChannelSeconds, 2f, Math.Min(60f, DeadlineSeconds * 0.5f), 12f);
        DisruptionRadius = Bound(DisruptionRadius, 1f, 20f, 4f);
        DamageRetrySeconds = Bound(DamageRetrySeconds, 0f, 15f, 2f);
        DetentionSeconds = Bound(DetentionSeconds, 0.5f, 30f, 3f);

        if (string.IsNullOrWhiteSpace(KeycardName)) KeycardName = "GOC 谈判专家通行证";
        if (string.IsNullOrWhiteSpace(KeycardLabel)) KeycardLabel = "GOC NEGOTIATOR";
        if (string.IsNullOrWhiteSpace(KeycardSerial)) KeycardSerial = "GOC-NEG-01";

        ParsedRoles.Clear();
        if (ScientistOnly)
        {
            ParsedRoles.Add(RoleTypeId.Scientist);
        }
        else if (EligibleRoles != null)
        {
            for (int i = 0; i < EligibleRoles.Length; i++)
            {
                if (Enum.TryParse(EligibleRoles[i], true, out RoleTypeId role) && IsHumanPlayableRole(role))
                    ParsedRoles.Add(role);
                else if (!string.IsNullOrWhiteSpace(EligibleRoles[i]))
                    Log.Warn($"[GocSkills] Invalid negotiation eligible_role ignored: {EligibleRoles[i]}");
            }
        }
        if (ParsedRoles.Count == 0) ParsedRoles.Add(RoleTypeId.Scientist);

        ParsedRooms.Clear();
        if (Rooms != null)
        {
            for (int i = 0; i < Rooms.Length; i++)
            {
                if (Enum.TryParse(Rooms[i], true, out RoomName rn) && Enum.IsDefined(typeof(RoomName), rn) && rn != RoomName.Unnamed)
                    ParsedRooms.Add(rn);
                else if (!string.IsNullOrWhiteSpace(Rooms[i]))
                    Log.Warn($"[GocSkills] Invalid negotiation room ignored: {Rooms[i]}");
            }
        }
        if (ParsedRooms.Count == 0) ParsedRooms.Add(RoomName.EzIntercom);
    }

    static float Bound(float v, float min, float max, float fallback)
    {
        float x = float.IsNaN(v) || float.IsInfinity(v) ? fallback : v;
        return Mathf.Clamp(x, min, max);
    }
}

public sealed class RaidSettings
{
    public bool Enabled { get; set; } = true;
    public int MinimumSize { get; set; } = 1;
    public int MaximumSize { get; set; } = 4;
    public float RecruitmentSeconds { get; set; } = 20f;
    public int[] SlotOrder { get; set; } = { 1, 2, 3, 4 };
    public string CombatRole { get; set; } = "NtfSpecialist";
    public bool AllowCinematic { get; set; } = true;
    public float CinematicTimeoutSeconds { get; set; } = 75f;
    public bool PreferManualAssignment { get; set; } = true;
    public bool UseGateALanding { get; set; } = true;

    internal int[] NormalizedSlotOrder = { 1, 2, 3, 4 };
    internal RoleTypeId ParsedCombatRole = RoleTypeId.NtfSpecialist;

    internal void Normalize()
    {
        MaximumSize = Mathf.Clamp(MaximumSize, 1, 4);
        MinimumSize = Mathf.Clamp(MinimumSize, 1, MaximumSize);
        RecruitmentSeconds = Bound(RecruitmentSeconds, 0f, 90f, 20f);
        CinematicTimeoutSeconds = Bound(CinematicTimeoutSeconds, 10f, 180f, 75f);

        var seen = new HashSet<int>();
        var list = new List<int>(4);
        if (SlotOrder != null)
        {
            for (int i = 0; i < SlotOrder.Length; i++)
            {
                int s = SlotOrder[i];
                if (s >= 1 && s <= 4 && seen.Add(s)) list.Add(s);
            }
        }
        for (int s = 1; s <= 4; s++) if (seen.Add(s)) list.Add(s);
        list.Remove(1);
        list.Insert(0, 1);
        NormalizedSlotOrder = list.ToArray();

        if (!Enum.TryParse(CombatRole, true, out ParsedCombatRole) || !NegotiationSettings.IsHumanPlayableRole(ParsedCombatRole))
        {
            if (!string.IsNullOrWhiteSpace(CombatRole))
                Log.Warn($"[GocSkills] Invalid raid combat_role '{CombatRole}', defaulting to NtfSpecialist.");
            ParsedCombatRole = RoleTypeId.NtfSpecialist;
        }
    }

    static float Bound(float v, float min, float max, float fallback)
    {
        float x = float.IsNaN(v) || float.IsInfinity(v) ? fallback : v;
        return Mathf.Clamp(x, min, max);
    }
}

public sealed class RescueSettings
{
    public bool Enabled { get; set; } = true;
    public float RendezvousRange { get; set; } = 4f;
    public float RendezvousSeconds { get; set; } = 3f;
    public float EscortRange { get; set; } = 8f;
    public float EscortGraceSeconds { get; set; } = 5f;
    public bool RequireEscortOnEscape { get; set; } = true;
    public bool AllowCuffedEscape { get; set; } = false;

    internal void Normalize()
    {
        RendezvousRange = Bound(RendezvousRange, 1.5f, 15f, 4f);
        RendezvousSeconds = Bound(RendezvousSeconds, 0.5f, 20f, 3f);
        EscortRange = Bound(EscortRange, RendezvousRange, 25f, Math.Max(RendezvousRange, 8f));
        EscortGraceSeconds = Bound(EscortGraceSeconds, 0.5f, 30f, 5f);
    }

    static float Bound(float v, float min, float max, float fallback)
    {
        float x = float.IsNaN(v) || float.IsInfinity(v) ? fallback : v;
        return Mathf.Clamp(x, min, max);
    }
}
