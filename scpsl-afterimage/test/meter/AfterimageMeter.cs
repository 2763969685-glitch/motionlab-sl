using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CommandSystem;
using Hints;
using LabApi.Features;
using LabApi.Loader.Features.Plugins;
using LiteNetLib;
using Mirror;
using Mirror.LiteNetLib4Mirror;

namespace AfterimageMeter;

public sealed class MeterPlugin : Plugin
{
    public override string Name => "AfterimageMeter";
    public override string Author => "Offline Lab";
    public override string Description => "Offline-only outgoing HintMessage measurements";
    public override Version RequiredApiVersion => new Version(LabApiProperties.CompiledVersion);
    public override void Enable() => MeterCommand.Enabled = Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER") == "1";
    public override void Disable() => MeterCommand.Disable();
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class MeterCommand : ICommand
{
    public string Command => "aimeter";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "aimeter start <blue_old|green_old|blue_new|green_new> | aimeter stop";
    internal static bool Enabled;
    private static Window active;

    internal static void Disable()
    {
        Enabled = false;
        NetworkDiagnostics.OutMessageEvent -= Observe;
        active = null;
    }

    public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
    {
        response = "AIMETER ERROR offline observer and server-config permission required";
        if (!Enabled || !Misc.CheckPermission(sender, PlayerPermissions.ServerConfigs)) return false;
        response = "AIMETER ERROR " + Description;
        try
        {
            if (args.Count == 1 && args.Array[args.Offset] == "stop")
                return Stop(out response);
            if (args.Count != 2 || args.Array[args.Offset] != "start") return false;
            string label = args.Array[args.Offset + 1];
            if (label != "blue_old" && label != "blue_new" && label != "green_old" && label != "green_new")
                return false;
            return Start(label, out response);
        }
        catch (Exception ex)
        {
            response = "AIMETER ERROR " + ex.GetType().Name;
            return false;
        }
    }

    // The server runs commands and sends from HintDisplay on its main thread.
    private static bool Start(string label, out string response)
    {
        response = "AIMETER ERROR already running";
        if (active != null) return false;
        string bandwidth = Environment.GetEnvironmentVariable("OFFLINE_LAB_BANDWIDTH");
        NetManager host = LiteNetLib4MirrorCore.Host;
        response = "AIMETER ERROR requires --bandwidth and active OfflineLab.Observer statistics";
        if (string.IsNullOrWhiteSpace(bandwidth) || host == null || !host.EnableStatistics) return false;
        string prefix = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(bandwidth)), "aimeter_" + label);
        response = "AIMETER ERROR output exists for " + label;
        if (File.Exists(prefix + "_hints.tsv") || File.Exists(prefix + "_summary.tsv")) return false;
        active = new Window(label, prefix, host);
        NetworkDiagnostics.OutMessageEvent += Observe;
        response = "AIMETER START label=" + label;
        return true;
    }

    private static void Observe(NetworkDiagnostics.MessageInfo info)
    {
        Window window = active;
        if (window == null || !(info.message is HintMessage hint)) return;
        string kind = hint.Content is TextHint ? "TextHint" :
            hint.Content is TranslationHint ? "TranslationHint" : "Other";
        window.Events.Add(new Sample(window.Clock.ElapsedTicks, kind, info.bytes, info.count));
    }

    private static bool Stop(out string response)
    {
        Window window = active;
        response = "AIMETER ERROR no active window";
        if (window == null) return false;
        window.Clock.Stop();
        long packets = window.Host.Statistics.PacketsSent;
        long bytes = window.Host.Statistics.BytesSent;
        DateTime ended = DateTime.UtcNow;
        active = null;
        NetworkDiagnostics.OutMessageEvent -= Observe;
        response = "AIMETER ERROR transport changed or counters reset";
        if (window.Host != LiteNetLib4MirrorCore.Host || !window.Host.EnableStatistics ||
            packets < window.Packets || bytes < window.Bytes) return false;

        long recipients = 0, hintBytes = 0;
        using (var writer = Create(window.Prefix + "_hints.tsv"))
        {
            writer.WriteLine("label\tseq\telapsedMs\ttype\tbytes\tcount\ttotalBytes");
            int seq = 0;
            foreach (Sample e in window.Events)
            {
                long total = (long)e.Bytes * e.Count;
                hintBytes += total;
                recipients += e.Count;
                double ms = e.Ticks * 1000d / Stopwatch.Frequency;
                writer.WriteLine(FormattableString.Invariant($"{window.Label}\t{++seq}\t{ms:F6}\t{e.Kind}\t{e.Bytes}\t{e.Count}\t{total}"));
            }
        }
        long sentPackets = packets - window.Packets, sentBytes = bytes - window.Bytes;
        double elapsed = window.Clock.ElapsedTicks * 1000d / Stopwatch.Frequency;
        using (var writer = Create(window.Prefix + "_summary.tsv"))
        {
            writer.WriteLine("label\tstartUtc\tstopUtc\telapsedMs\tevents\trecipients\thintBytes\tstartPackets\tstopPackets\tsentPackets\tstartBytes\tstopBytes\tsentBytes");
            writer.WriteLine(FormattableString.Invariant($"{window.Label}\t{window.Started:O}\t{ended:O}\t{elapsed:F6}\t{window.Events.Count}\t{recipients}\t{hintBytes}\t{window.Packets}\t{packets}\t{sentPackets}\t{window.Bytes}\t{bytes}\t{sentBytes}"));
        }
        response = FormattableString.Invariant($"AIMETER STOP label={window.Label} events={window.Events.Count} recipients={recipients} hintBytes={hintBytes} sentPackets={sentPackets} sentBytes={sentBytes} elapsedMs={elapsed:F6}");
        return true;
    }

    private static StreamWriter Create(string path) =>
        new StreamWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));

    private sealed class Window
    {
        internal readonly string Label, Prefix;
        internal readonly NetManager Host;
        internal readonly long Packets, Bytes;
        internal readonly DateTime Started;
        internal readonly Stopwatch Clock;
        internal readonly List<Sample> Events = new List<Sample>(256);
        internal Window(string label, string prefix, NetManager host)
        {
            Label = label;
            Prefix = prefix;
            Host = host;
            Packets = host.Statistics.PacketsSent;
            Bytes = host.Statistics.BytesSent;
            Started = DateTime.UtcNow;
            Clock = Stopwatch.StartNew();
        }
    }

    private readonly struct Sample
    {
        internal readonly long Ticks;
        internal readonly string Kind;
        internal readonly int Bytes, Count;
        internal Sample(long ticks, string kind, int bytes, int count)
        {
            Ticks = ticks;
            Kind = kind;
            Bytes = bytes;
            Count = count;
        }
    }
}
