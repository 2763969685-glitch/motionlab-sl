using System;
using System.Text;
using CommandSystem;
using LabApi.Features.Wrappers;
using UnityEngine;

public sealed partial class GocSkills
{
    internal string CampaignStatusSummary()
    {
        var c = campaign;
        var sb = new StringBuilder();
        sb.Append($"Negotiation={c.Negotiation} (mode={(Config.Negotiation.DeathOnlyTrigger ? "DeathOnly" : "Intercom")}, reason={c.Reason}) | Raid={c.Raid} (id={c.RaidId}) | Rescue={c.Rescue}");
        if (ExpertValid())
            sb.Append($" | Expert={c.Expert.Nickname}({c.Expert.PlayerId},{c.Expert.Role},{c.Expert.Zone},card={c.ExpertCardSerial})");
        if (!Config.Negotiation.DeathOnlyTrigger && (c.Negotiation == NegotiationPhase.Assigned || c.Negotiation == NegotiationPhase.Channeling))
            sb.Append($" | TalkLeft={Mathf.CeilToInt(Mathf.Max(0f, c.TalkDeadline - Now))}s");
        if (c.TalkRoom != null)
            sb.Append($" | Room={c.TalkRoom.Name}");
        sb.Append($" | ArrivalProvider={(arrivalProvider != null ? "registered" : "none")}");
        return sb.ToString();
    }

    internal string SeatsStatusSummary()
    {
        var c = campaign;
        var sb = new StringBuilder();
        sb.AppendLine($"Raid #{c.RaidId} phase={c.Raid} gen={c.Generation}:");
        for (int i = 0; i < c.Seats.Length; i++)
        {
            var s = c.Seats[i];
            if (s == null) sb.AppendLine($"  slot {i + 1}: empty");
            else sb.AppendLine($"  slot {s.Number}: {(s.Player != null ? s.Player.Nickname + "(" + s.Player.PlayerId + ")" : "null")} reserved={s.Reserved} committed={s.Committed} released={s.Released}");
        }
        return sb.ToString().TrimEnd();
    }

    public static string NegotiatorStatus(Player p)
    {
        if (live == null) return "插件未启用";
        if (live.IsNegotiator(p))
        {
            var c = live.campaign;
            if (c.Negotiation == NegotiationPhase.Channeling)
                return $"GOC 谈判专家 · 正在谈判联络（剩 {Mathf.CeilToInt(Mathf.Max(0f, live.Config.Negotiation.ChannelSeconds - (Now - c.ChannelSince)))} 秒）";
            if (c.Negotiation == NegotiationPhase.Assigned)
                return live.Config.Negotiation.DeathOnlyTrigger
                    ? "GOC 谈判专家 · 已持有特制全 1 级通行证 · 阵亡将立即召唤 GOC 急袭小组"
                    : $"GOC 谈判专家 · 请前往 {FormatRoomLabel(c.TalkRoom)} 输入 .goc talk（剩余 {Mathf.CeilToInt(Mathf.Max(0f, c.TalkDeadline - Now))} 秒）";
            if (c.Negotiation == NegotiationPhase.Agreed)
                return "GOC 谈判专家 · 协议已达成";
            if (c.Negotiation == NegotiationPhase.Broken)
                return "GOC 谈判专家 · 谈判已破裂 · " + RescueStatus(p);
        }
        return null;
    }

    public static string HelpFor(Player p)
    {
        if (live != null && live.IsNegotiator(p))
            return live.Config.Negotiation.DeathOnlyTrigger
                ? ".goc status (查看谈判专家状态) | .goc help"
                : ".goc talk (发起谈判) | .goc break (宣告破裂) | .goc cancel (中止读条) | .goc rescue | .goc status";
        if (Current(p) != null)
            return ".goc (施放职业技能) | .goc status | .goc mission (白昼与营救进度) | .goc rescue | .goc cancel";
        return ".goc status | .goc mission | .goc rescue | .goc help";
    }
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class GocNegotiationCommand : ICommand
{
    public string Command => "gocneg";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "gocneg status | start | assign <id> | break | abort | deploy | seats";

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        response = Description;
        if (GocSkills.LiveInstance == null) { response = "GocSkills inactive."; return false; }
        if (!(sender is CommandSender op) || (!op.FullPermissions &&
            (op.Permissions & (ulong)PlayerPermissions.PlayersManagement) == 0))
        { response = "PlayersManagement required."; return false; }
        if (args.Count < 1) return false;
        string sub = args.Array[args.Offset].ToLowerInvariant();
        var g = GocSkills.LiveInstance;
        switch (sub)
        {
            case "status":
                response = g.CampaignStatusSummary();
                return true;
            case "seats":
                response = g.SeatsStatusSummary();
                return true;
            case "start":
                g.StartCampaignManual(out response);
                return true;
            case "assign":
                if (args.Count != 2 || !int.TryParse(args.Array[args.Offset + 1], out int id)) return false;
                return g.TryBeginNegotiation(Player.Get(id), out response);
            case "break":
                if (!g.TryBreakAdmin(out response)) return false;
                return true;
            case "abort":
                return g.CancelCampaign("admin-abort", out response);
            case "deploy":
                return g.ForceDeployNow(out response);
            default:
                return false;
        }
    }
}
