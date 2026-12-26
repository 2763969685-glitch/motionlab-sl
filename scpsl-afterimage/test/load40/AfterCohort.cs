using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CommandSystem;
using Hints;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using LiteNetLib;
using MEC;
using Mirror;
using Mirror.LiteNetLib4Mirror;
using PlayerRoles;
using VoiceChat.Networking;
using Time = UnityEngine.Time;

// Offline fixture. No Harmony hooks or changes to either release's send path.
public sealed class AfterCohort : Plugin
{
    public override string Name => "AfterCohort";
    public override string Author => "Offline Lab";
    public override string Description => "Loopback 40-player Afterimage profiling";
    public override Version Version => new Version(1,0,0);
    public override Version RequiredApiVersion => new Version(1,1,7);
    const int Players = 40, Seconds = 8;
    static readonly long Hz = Stopwatch.Frequency;
    static readonly string[] Order = { "blue_old","blue_new","gold_old","gold_new","green_new","green_old" };
    static readonly string[] Files = { "windows","frames","hints","audio","starts" };
    const string WindowHeader = "label,phase,role,start,stop,hz,startUtc,stopUtc,elapsedMs,frames,startReady,stopReady,startRoleCount,stopRoleCount,startOldActive,startNewActive,stopOldActive,stopNewActive,startPackets,stopPackets,sentPackets,startBytes,stopBytes,sentBytes,startLoss,stopLoss,lossDelta,events,recipients,hintBytes,audioEvents,audioRecipients,audioBytes,peakPackets1s,peakBytes1s,peakPackets100ms,peakBytes100ms";
    const string FrameHeader = "label,phase,time,hz,frame,ready,roleCount,oldActive,newActive,packets,bytes,received,rx,loss,events,recipients,hintBytes,audioEvents,audioRecipients,audioBytes,peers";
    const string MessageHeader = "label,phase,seq,time,hz,elapsedMs,frame,type,bytes,count,totalBytes";
    const string StartHeader = "label,role,player,connection,netId,frame,startAt,accepted";
    static readonly string[] Headers = { WindowHeader, FrameHeader, MessageHeader, MessageHeader, StartHeader };
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    delegate bool Begin(Player p, float startAt);
    sealed class Target
    {
        readonly object plugin;
        readonly Type type;
        internal readonly Func<int> Count;
        internal readonly Begin Normal,Gold;
        internal Target(string name)
        {
            type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name + ".Entrance",false))
                .Single(t => t != null);
            plugin = type.GetField("Current",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static).GetValue(null);
            if(plugin == null)throw new InvalidOperationException("Inactive " + name);
            var getter = type.GetProperty("Count",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).GetGetMethod(true);
            Count = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>),plugin,getter);
            Normal = Method("Begin");
            Gold = Method("BeginGold");
        }
        Begin Method(string name) => (Begin)Delegate.CreateDelegate(typeof(Begin),plugin,
            type.GetMethod(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
                new[]{typeof(Player),typeof(float)},null));
    }
    struct Frame
    {
        internal long Time,Packets,Bytes,Received,Rx,Loss;
        internal int Number,Ready,RoleCount,Old,New,Peers;
        internal int Events,Recipients,HintBytes,AudioEvents,AudioRecipients,AudioBytes;
    }
    struct Message
    {
        internal int Frame,Bytes,Count;
        internal long Time;
        internal string Kind;
    }
    struct Start
    {
        internal int Player,Connection,Frame;
        internal uint NetId;
        internal float At;
        internal bool Accepted;
    }
    sealed class Window
    {
        internal readonly string Phase;
        internal DateTime StartUtc,StopUtc;
        internal readonly List<Frame> Frames = new List<Frame>(1200);
        internal readonly List<Message> Hints = new List<Message>(6000);
        internal readonly List<Message> Sounds = new List<Message>(6000);
        internal int Recipients,HintBytes,AudioRecipients,AudioBytes;
        internal Window(string phase){Phase=phase;}
    }
    static Player[] people;
    static int[] connections;
    static NetManager host;
    static Target before,after;
    static string directory,label,error;
    static RoleTypeId role;
    static int completed;
    static readonly Start[] starts = new Start[Players];
    static Window idle,play,observed;
    static bool pending,running;
    static long due;
    CoroutineHandle worker;
    public override void Enable()
    {
        if(Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")=="1")
            worker=Timing.RunCoroutine(Poll());
    }
    public override void Disable()
    {
        Halt();
        if(Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")=="1")
            Timing.KillCoroutines(worker);
        people=null; connections=null; before=after=null; host=null;
    }
    static void Halt()
    {
        observed=null;
        NetworkDiagnostics.OutMessageEvent-=Receive;
        pending=running=false;
    }
    static void Require(bool ok,string why)
    {
        if(!ok)throw new InvalidOperationException(why);
    }
    static string FileName(string stem) => Path.Combine(directory,stem+".csv");
    static void Initialize(string output)
    {
        Require(people==null,"Already initialized");
        host=LiteNetLib4MirrorCore.Host;
        Require(host!=null && host.EnableStatistics,"Missing LiteNetLib counters");
        people=Player.ReadyList.Where(p=>!p.IsDummy && !p.IsHost).OrderBy(p=>p.PlayerId).ToArray();
        Require(people.Length==Players && people.All(p=>p.ConnectionToClient!=null),"Expected exactly 40 non-dummy peers");
        connections=people.Select(p=>p.ConnectionToClient.connectionId).ToArray();
        Require(connections.Distinct().Count()==Players && people.Select(p=>p.ReferenceHub.netId).Distinct().Count()==Players,
            "Duplicate network identity");
        before=new Target("AfterOld");
        after=new Target("Afterimage");
        role=RoleTypeId.NtfSergeant;
        Read(null);
        directory=output;
        Directory.CreateDirectory(directory);
        for(int i=0;i<Files.Length;i++)
            using(var file=new StreamWriter(File.Open(FileName(Files[i]),FileMode.CreateNew,FileAccess.Write,FileShare.Read),Utf8))
                file.WriteLine(Headers[i]);
        completed=0;
        error=null;
    }
    static void StartPair(string requested)
    {
        Require(people!=null && !running && completed<Order.Length && Order[completed]==requested,"Unexpected trial");
        label=requested;
        bool chaos=label.StartsWith("green_",StringComparison.Ordinal);
        Require(role==(chaos?RoleTypeId.ChaosRifleman:RoleTypeId.NtfSergeant),"Role mismatch");
        Require(before.Count()==0 && after.Count()==0,"Unexpected active viewers");
        Read(null);
        idle=new Window("idle");
        play=new Window("play");
        // Exclude fixture commands, observer snapshots and preparation from both windows.
        due=Stopwatch.GetTimestamp()+Hz;
        running=pending=true;
    }
    static Frame Read(Window w)
    {
        int ready=0,match=0;
        for(int i=0;i<people.Length;i++)
        {
            var p=people[i];
            if(p==null || p.IsDestroyed || p.IsHost || p.IsDummy || !p.IsReady || !p.IsAlive || !p.IsHuman)continue;
            var c=p.ConnectionToClient;
            if(c==null || !c.isReady || c.connectionId!=connections[i])continue;
            ready++;
            if(p.Role==role)match++;
        }
        Require(host==LiteNetLib4MirrorCore.Host && host.EnableStatistics,"Statistics lost");
        int peers=host.ConnectedPeersCount;
        Require(ready==Players && match==Players && peers==Players,
            "Cohort changed, ready="+ready+" role="+match+" peers="+peers);
        var stats=host.Statistics;
        return new Frame {
            Ready=ready,RoleCount=match,Peers=peers,Old=before.Count(),New=after.Count(),
            Number=Time.frameCount,Time=Stopwatch.GetTimestamp(),
            Packets=stats.PacketsSent,Bytes=stats.BytesSent,Received=stats.PacketsReceived,Rx=stats.BytesReceived,Loss=stats.PacketLoss,
            Events=w?.Hints.Count??0,Recipients=w?.Recipients??0,HintBytes=w?.HintBytes??0,
            AudioEvents=w?.Sounds.Count??0,AudioRecipients=w?.AudioRecipients??0,AudioBytes=w?.AudioBytes??0
        };
    }
    static void Dispatch()
    {
        bool old=label.EndsWith("_old",StringComparison.Ordinal);
        Target target=old?before:after;
        Begin action=label.StartsWith("gold_",StringComparison.Ordinal)?target.Gold:target.Normal;
        float at=Time.realtimeSinceStartup+.32f;
        for(int i=0;i<people.Length;i++)
        {
            var p=people[i];
            starts[i]=new Start{Player=p.PlayerId,Connection=connections[i],NetId=p.ReferenceHub.netId,
                Frame=Time.frameCount,At=at,Accepted=action(p,at)};
            Require(starts[i].Accepted && starts[i].Frame==starts[0].Frame,"Dispatch failed");
        }
        Require(before.Count()==(old?Players:0) && after.Count()==(old?0:Players),"Viewer count mismatch");
    }
    static void Receive(NetworkDiagnostics.MessageInfo info)
    {
        var w=observed;
        if(w==null)return;
        bool sound=info.message is AudioMessage;
        string kind;
        if(info.message is HintMessage h)
            kind=h.Content is TextHint?"TextHint":h.Content is TranslationHint?"TranslationHint":"Other";
        else if(sound)kind="AudioMessage";
        else return;
        var item=new Message {Time=Stopwatch.GetTimestamp(),Frame=Time.frameCount,Kind=kind,
            Count=info.count,Bytes=info.bytes};
        if(sound)
        {
            w.Sounds.Add(item);
            w.AudioBytes+=info.bytes*info.count;
            w.AudioRecipients+=info.count;
        }
        else
        {
            w.Hints.Add(item);
            w.HintBytes+=info.bytes*info.count;
            w.Recipients+=info.count;
        }
    }
    static IEnumerator<float> Poll()
    {
        while(true)
        {
            yield return Timing.WaitForOneFrame;
            if(!running)continue;
            try{Sample();}
            catch(Exception e){Halt();error=e.GetType().Name+" "+e.Message;}
        }
    }
    static void Sample()
    {
        if(pending)
        {
            if(Stopwatch.GetTimestamp()<due)return;
            pending=false;
            idle.StartUtc=DateTime.UtcNow;
            observed=idle;
            NetworkDiagnostics.OutMessageEvent+=Receive;
        }
        var w=observed;
        var f=Read(w);
        if(w==idle)Require(f.New+f.Old==0,"Film active while idle");
        else
        {
            int target=label.EndsWith("_old",StringComparison.Ordinal)?f.Old:f.New;
            Require(f.Old+f.New==target && (target==0 || target==Players),"Mixed active viewers");
        }
        w.Frames.Add(f);
        if(f.Time-w.Frames[0].Time < Seconds*Hz)return;
        w.StopUtc=DateTime.UtcNow;
        Require(f.Old+f.New==0,"Viewer still active after window");
        if(w==idle)
        {
            // Reuse the identical transport boundary. Keep viewer count after dispatch,
            // and network counters immediately before dispatch, including any first send.
            observed=play;
            play.StartUtc=idle.StopUtc;
            f.Events=f.HintBytes=f.Recipients=f.AudioEvents=f.AudioBytes=f.AudioRecipients=0;
            Dispatch();
            f.Old=before.Count();f.New=after.Count();
            play.Frames.Add(f);
            return;
        }
        Halt();
        Require(play.Hints.Count>0 && play.Recipients>=Players,"No hint stream");
        WriteWindow(idle);
        WriteWindow(play);
        using(var file=new StreamWriter(FileName("starts"),true,Utf8))
            foreach(var s in starts)
                file.WriteLine(string.Join(",",label,role,s.Player,s.Connection,s.NetId,s.Frame,s.At.ToString("R",Inv),s.Accepted?1:0));
        completed++;
    }
    static string Ms(long ticks) => (ticks*1000d/Hz).ToString("F6",Inv);
    static void Peak(List<Frame> series,long width,out long packets,out long bytes)
    {
        packets=bytes=0;
        int i=0;
        foreach(var end in series)
        {
            while(end.Time-series[i].Time>width)i++;
            packets=Math.Max(packets,end.Packets-series[i].Packets);
            bytes=Math.Max(bytes,end.Bytes-series[i].Bytes);
        }
    }
    static void WriteMessages(string fileName,Window w,List<Message> messages)
    {
        using(var file=new StreamWriter(FileName(fileName),true,Utf8))
        {
            int seq=0;
            foreach(var m in messages)
                file.WriteLine(string.Join(",",label,w.Phase,++seq,m.Time,Hz,Ms(m.Time-w.Frames[0].Time),
                    m.Frame,m.Kind,m.Bytes,m.Count,(long)m.Bytes*m.Count));
        }
    }
    static void WriteWindow(Window w)
    {
        var a=w.Frames[0];
        var b=w.Frames[w.Frames.Count-1];
        Peak(w.Frames,Hz,out var pk,out var by);
        Peak(w.Frames,Hz/10,out var pk100,out var by100);
        WriteMessages("hints",w,w.Hints);
        WriteMessages("audio",w,w.Sounds);
        using(var file=new StreamWriter(FileName("frames"),true,Utf8))
            foreach(var f in w.Frames)
                file.WriteLine(string.Join(",",label,w.Phase,f.Time,Hz,f.Number,f.Ready,f.RoleCount,f.Old,f.New,
                    f.Packets,f.Bytes,f.Received,f.Rx,f.Loss,f.Events,f.Recipients,f.HintBytes,
                    f.AudioEvents,f.AudioRecipients,f.AudioBytes,f.Peers));
        using(var file=new StreamWriter(FileName("windows"),true,Utf8))
            file.WriteLine(string.Join(",",label,w.Phase,role,a.Time,b.Time,Hz,w.StartUtc.ToString("O",Inv),
                w.StopUtc.ToString("O",Inv),Ms(b.Time-a.Time),w.Frames.Count,
                a.Ready,b.Ready,a.RoleCount,b.RoleCount,a.Old,a.New,b.Old,b.New,
                a.Packets,b.Packets,b.Packets-a.Packets,a.Bytes,b.Bytes,b.Bytes-a.Bytes,
                a.Loss,b.Loss,b.Loss-a.Loss,b.Events,b.Recipients,b.HintBytes,b.AudioEvents,b.AudioRecipients,
                b.AudioBytes,pk,by,pk100,by100));
    }
    internal static string Control(string action,string path)
    {
        if(error!=null)throw new InvalidOperationException(error);
        switch(action)
        {
            case "init":Initialize(path);break;
            case "chaos":
                Require(!running && completed==4 && role==RoleTypeId.NtfSergeant,"Unexpected role switch");
                role=RoleTypeId.ChaosRifleman;
                foreach(var p in people)p.SetRole(role,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.None);
                break;
            case "status":break;
            default:StartPair(action);break;
        }
        return "AICOHORT ok completed="+completed+" running="+(running?1:0)+" role="+role
            +" hintId="+NetworkMessages.GetId<HintMessage>();
    }
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class CohortCommand : ICommand
{
    public string Command => "aicohort";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Offline-only 40-player cohort runner";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string reply)
    {
        reply="AICOHORT refused";
        string path=Environment.GetEnvironmentVariable("OFFLINE_LAB_BANDWIDTH");
        if(args.Count!=1 || Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")!="1"
            || string.IsNullOrWhiteSpace(path) || !Misc.CheckPermission(sender,PlayerPermissions.ServerConfigs))return false;
        try
        {
            reply=AfterCohort.Control(args.Array[args.Offset],Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),"cohort"));
            return true;
        }
        catch(Exception e){reply="AICOHORT failed "+e;return false;}
    }
}
