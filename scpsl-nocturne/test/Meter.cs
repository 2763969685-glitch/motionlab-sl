using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using CommandSystem;
using CustomPlayerEffects;
using Hints;
using LabApi.Loader.Features.Plugins;
using LabApi.Features.Wrappers;
using MEC;
using Mirror;
using Mirror.LiteNetLib4Mirror;
using UserSettings.ServerSpecific;
using VoiceChat.Networking;

// Test-only observer, independent of both candidate binaries. No client patching.
public sealed class NocturneMeter : Plugin
{
    public override string Name => "NocturneMeter";
    public override string Author => "Offline lab";
    public override string Description => "Isolated measurements";
    public override Version Version => new Version(1,0,0);
    public override Version RequiredApiVersion => new Version(1,1,7);
    struct Row {
        public long qpc, tx, rx, nTx, nRx, loss, allocation, heap;
        public int hints, hSize, audio, aSize, pressed, boost, collections;
    }
    static readonly Row[] rows = new Row[24000];
    static readonly long[] keys = new long[128];
    static readonly int[] sizes = new int[24000];
    static readonly long[] sentAt = new long[24000];
    struct ModelEvent { public long time; public uint id; public int kind,bytes; }
    static readonly ModelEvent[] model = new ModelEvent[8192];
    static int nm;
    static int n, nh, sh, na, sa, presses;
    static bool active;
    static NightVision effect;
    CoroutineHandle handle;
    public override void Enable() {handle=Timing.RunCoroutine(Frames());}
    public override void Disable() {Stop(); Timing.KillCoroutines(handle);}
    static void OnSend(NetworkDiagnostics.MessageInfo ev) {
        if(ev.message is HintMessage) {
            if (nh<sizes.Length){sentAt[nh]=Stopwatch.GetTimestamp(); sizes[nh]=ev.bytes*ev.count;}
            nh+=ev.count;sh+=ev.bytes*ev.count;
        }
        else if(ev.message is AudioMessage){na+=ev.count;sa+=ev.bytes*ev.count;}
        else {
            int kind;uint id;
            if(ev.message is SpawnMessage spawn){id=spawn.netId;kind=0;}
            else if(ev.message is EntityStateMessage pose){id=pose.netId;kind=1;}
            else if(ev.message is ObjectDestroyMessage destroy){id=destroy.netId;kind=2;}
            else return;
            if(NetworkServer.spawned.TryGetValue(id,out var obj) &&
                obj.visible==Visibility.ForceHidden && obj.TryGetComponent<AdminToys.AdminToyBase>(out _) && nm<model.Length)
                model[nm++]=new ModelEvent{time=Stopwatch.GetTimestamp(),id=id,kind=kind,bytes=ev.bytes*ev.count};
        }
    }
    static void OnKey(ReferenceHub hub,ServerSpecificSettingBase s){
        if(s is SSKeybindSetting key && key.SettingId==742071 && key.SyncIsPressed && presses<keys.Length)
            keys[presses++]=Stopwatch.GetTimestamp();
    }
    static void Stop(){
        active=false;
        NetworkDiagnostics.OutMessageEvent-=OnSend;
        ServerSpecificSettingsSync.ServerOnSettingValueReceived-=OnKey;
    }
    static IEnumerator<float> Frames(){
        while(true){
            yield return Timing.WaitForOneFrame;
            if(!active||n>=rows.Length)continue;
            var net=LiteNetLib4MirrorCore.Host.Statistics;
            rows[n++]=new Row{ qpc=Stopwatch.GetTimestamp(),tx=net.BytesSent,rx=net.BytesReceived,
              nTx=net.PacketsSent,nRx=net.PacketsReceived,loss=net.PacketLoss,
              hints=nh,hSize=sh,audio=na,aSize=sa,pressed=presses,boost=effect.Intensity,
              allocation=GC.GetAllocatedBytesForCurrentThread(),heap=GC.GetTotalMemory(false),
              collections=GC.CollectionCount(0)};
        }
    }
    internal static string Capture(string operation,string path) {
        var dir=Path.GetDirectoryName(path);
        Stop();
        if(operation=="start"){
            foreach(var p in Player.ReadyList) if(!p.IsDummy && !p.IsHost)effect=p.GetEffect<NightVision>();
            if(effect==null) throw new Exception("No actor");
            n=nh=sh=na=sa=presses=nm=0;
            NetworkDiagnostics.OutMessageEvent+=OnSend;
            ServerSpecificSettingsSync.ServerOnSettingValueReceived+=OnKey;
            active=true;
            return "NVLOG pid="+Process.GetCurrentProcess().Id;
        }
        if(operation!="save" || n<=0 || n==rows.Length || nh>=sizes.Length)throw new Exception("Invalid measurement");
        using(var f=new StreamWriter(Path.Combine(dir,"samples.csv"))){
            f.WriteLine("time,hz,tx,rx,packets,received,loss,hints,hbytes,audio,abytes,keys,boost,allocated,heap,gc");
            for(int i=0;i<n;i++){var r=rows[i];f.WriteLine(string.Join(",",r.qpc,Stopwatch.Frequency,r.tx,r.rx,r.nTx,r.nRx,r.loss,r.hints,r.hSize,r.audio,r.aSize,r.pressed,r.boost,r.allocation,r.heap,r.collections));}
        }
        using(var f=new StreamWriter(Path.Combine(dir,"keys.csv"))){
            f.WriteLine("time");
            for(int i=0;i<presses;i++)f.WriteLine(keys[i]);
        }
        using(var f=new StreamWriter(Path.Combine(dir,"hints.csv"))){
            f.WriteLine("time,bytes");
            for(int i=0;i<nh;i++) f.WriteLine(sentAt[i]+","+sizes[i]);
        }
        if(nm>=model.Length)throw new Exception("Model event overflow");
        using(var f=new StreamWriter(Path.Combine(dir,"rig.csv"))){
            f.WriteLine("time,id,kind,bytes");
            for(int i=0;i<nm;i++){var e=model[i];f.WriteLine(e.time+","+e.id+","+e.kind+","+e.bytes);}
        }
        return "NVLOG frames="+n+" presses="+presses+" hints="+nh+" audio="+na+" model="+nm;
    }
}
[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class MeterCommand : ICommand {
    public string Command=>"nvmeter";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>"Offline lab counters only";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response){
        string path=Environment.GetEnvironmentVariable("OFFLINE_LAB_BANDWIDTH");
        response="Unavailable";
        if(!Misc.CheckPermission(sender,PlayerPermissions.ServerConfigs) || args.Count!=1 ||
            Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")!="1"||string.IsNullOrEmpty(path))return false;
        response=NocturneMeter.Capture(args.Array[args.Offset],path);
        return true;
    }
}
