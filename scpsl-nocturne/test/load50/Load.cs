using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CommandSystem;
using CustomPlayerEffects;
using Hints;
using LabApi.Loader.Features.Plugins;
using LabApi.Features.Wrappers;
using MEC;
using Mirror;
using Mirror.LiteNetLib4Mirror;
using PlayerRoles;
using VoiceChat.Networking;
using UserSettings.ServerSpecific;

// Test fixture only. Drive the release plugin once per player on the exact same server frame.
public sealed class NocturneLoad : Plugin {
    public override string Name => "NocturneLoad";
    public override string Author => "Lab";
    public override string Description => "Offline simultaneous application load";
    public override Version Version => new Version(1,0,0);
    public override Version RequiredApiVersion => new Version(1,1,7);
    delegate bool Use(Player p,out string reply);
    static Use toggle;
    static Player[] cohort;
    static NightVision[] lights;
    static int[] yaw;
    static int ready,lit,moved,hints,hbytes,audio,abytes,spawns,sbytes,poses,pbytes,triggers;
    static bool active,follow;
    static bool paired,dual;
    static Use vesper;
    static readonly List<string> events=new List<string>();
    static readonly List<(int Trial,string Scenario,string Key,int Ms)> schedule=new List<(int,string,string,int)>();
    static void Plan(){
        events.Clear();schedule.Clear();
        int t=0;
        // Each group first exercises a fresh rig and then uses it from cache.
        // Load the other rig on demand during a handoff, then reverse with both cached.
        foreach(char first in "HJJH"){
            string a=first.ToString(),b=a=="H"?"J":"H";
            void Trial(string scene,string keys,params int[] ms){
                t++;
                schedule.Add((t,scene,t%4==1?"RESET":"GAP",t%4==1?2600:1250));
                for(int k=0;k<keys.Length;k++)schedule.Add((t,scene,keys[k].ToString(),ms[k]));
                schedule.Add((t,scene,"END",0));
            }
            Trial(a+"_cold",a+a,9100,2400);
            Trial(a+"_warm",a+a,5000,2400);
            Trial(a+b+"_cold",a+b+b,4000,10100,2400);
            Trial(b+a+"_warm",b+a+a,4000,5500,2400);
        }
    }
    static void AdvanceTrial(long now){
        if(stage>=schedule.Count || now<boundary)return;
        if(++stage>=schedule.Count)return;
        var action=schedule[stage];
        boundary=now+action.Ms*Stopwatch.Frequency/1000;
        if(action.Key=="RESET"){clearA();clearB();return;}
        if(action.Key=="GAP")return;
        events.Add(string.Join(",",action.Trial,action.Scenario,now,action.Key));
        if(action.Key=="END"){
            if(lit!=0)throw new Exception("Vision still on at trial end "+action.Trial);
            return;
        }
        Use use=action.Key=="H"?toggle:vesper;
        foreach(var p in cohort){
            if(!use(p,out var reply))throw new Exception("Trial "+action.Trial+" rejected: "+reply);
            triggers++;
        }
    }
    static bool cold;
    static Action clearA,clearB;
    static Use control;
    static int originalRate;
    const string Sequence="ABBA" + "BAAB"; // balanced early and late positions
    static readonly int[] pairMs={1200,2000,3000,2400};
    static string failure="";
    struct Frame {
        internal long time,utc,tx,rx,packets,received,loss,allocated,heap;
        internal int gc,ready,lit,moved,hints,hbytes,audio,abytes,spawns,sbytes,poses,pbytes,triggers;
    }
    static readonly Frame[] trace=new Frame[20000];
    static int n,stage=-1;
    static long boundary;
    static readonly long[] marks=new long[18];
    static readonly long[] dispatch=new long[8];
    static readonly int[] durations={8000,2000,10000,2400};
    CoroutineHandle handle;
    public override void Enable(){handle=Timing.RunCoroutine(Record());}
    public override void Disable(){Stop();Timing.KillCoroutines(handle);}
    static void Stop(){
        if(paired){UnityEngine.Application.targetFrameRate=originalRate;paired=false;cold=false;}
        active=false;dual=false;
        NetworkDiagnostics.OutMessageEvent-=Observe;
        ServerSpecificSettingsSync.ServerOnSettingValueReceived-=FollowKey;
    }
    // A graphical test uses the actual key for the camera player. Only the
    // other 49 users need fan-out, with the same release entry point as H.
    static void FollowKey(ReferenceHub hub,ServerSpecificSettingBase input){
        if(!active || !(input is SSKeybindSetting k) || (k.SettingId!=742071 && (k.SettingId!=742072 || vesper==null)) || !k.SyncIsPressed)return;
        var owner=Player.Get(hub);
        if(!cohort.Contains(owner))return;
        try{
            foreach(var p in cohort){
                if(p!=owner && !(k.SettingId==742071?toggle:vesper)(p,out var reply))throw new Exception("Peer rejected: "+reply);
                triggers++;
            }
        }catch(Exception e){failure=e.ToString();Stop();}
    }
    static void Observe(NetworkDiagnostics.MessageInfo ev) {
        if(ev.message is HintMessage){hints+=ev.count;hbytes+=ev.bytes*ev.count;return;}
        if(ev.message is AudioMessage){audio+=ev.count;abytes+=ev.bytes*ev.count;return;}
        uint id;
        bool spawn=ev.message is SpawnMessage;
        if(ev.message is SpawnMessage s) id=s.netId;
        else if(ev.message is EntityStateMessage u) id=u.netId;
        else return;
        if(NetworkServer.spawned.TryGetValue(id,out var obj) && obj.visible==Visibility.ForceHidden &&
           obj.TryGetComponent<AdminToys.AdminToyBase>(out _)) {
            if(spawn){spawns+=ev.count;sbytes+=ev.bytes*ev.count;}
            else {poses+=ev.count;pbytes+=ev.bytes*ev.count;}
        }
    }
    static IEnumerator<float> Record(){
        while(true){
            yield return Timing.WaitForOneFrame;
            if(!active)continue;
            try{Sample();}catch(Exception ex){failure=ex.ToString();Stop();}
        }
    }
    static void Sample(){
        ready=lit=0;
        for(int i=0;i<cohort.Length;i++){
            var p=cohort[i];
            if(p.IsReady && p.IsAlive && p.IsHuman && p.ConnectionToClient!=null)ready++;
            if(lights[i].Intensity==25)lit++;
            if(n%6==0){
                int y=UnityEngine.Mathf.RoundToInt(p.Camera.eulerAngles.y);
                if(y!=yaw[i])moved++;
                yaw[i]=y;
            }
        }
        var net=LiteNetLib4MirrorCore.Host.Statistics;
        var now=Stopwatch.GetTimestamp();
        trace[n++]=new Frame {time=now,utc=DateTime.UtcNow.Ticks,tx=net.BytesSent,rx=net.BytesReceived,packets=net.PacketsSent,
            received=net.PacketsReceived,loss=net.PacketLoss,allocated=GC.GetAllocatedBytesForCurrentThread(),
            heap=GC.GetTotalMemory(false),gc=GC.CollectionCount(0),ready=ready,lit=lit,moved=moved,hints=hints,
            hbytes=hbytes,audio=audio,abytes=abytes,spawns=spawns,sbytes=sbytes,poses=poses,pbytes=pbytes,triggers=triggers};
        if(ready!=50)throw new Exception("Lost human connections: "+ready);
        if(dual){AdvanceTrial(now);return;}
        if(paired){
            int done=4*Sequence.Length;
            if(stage==done || now<boundary)return;
            int next=++stage;
            if(next==done)return;
            int position=next%4;
            int ms=pairMs[position];
            // Test a complete cold and cached activation for each version
            // before clearing state. Four pairs in A-B-B-A order.
            bool fresh=cold && next%8<4;
            if(fresh && position==0){
                // Simulate a clean per-role cache before every trigger, with
                // time to drain all destruction messages outside the sample.
                clearA();clearB();
                ms=2300;
            }
            if(fresh && position==2)ms=7100;
            boundary=now+ms*Stopwatch.Frequency/1000;
            if(position==1 || position==3){
                Use action=Sequence[next/(cold?8:4)]=='A'?control:toggle;
                foreach(var p in cohort){
                    if(!action(p,out var reason))throw new Exception("Pair rejected: "+reason);
                    triggers++;
                }
            }
            return;
        }
        if(follow)return;
        if((stage==12&&!turnPending)||stage==17||now<boundary)return;
        int mark=++stage;
        marks[mark]=now;
        if(mark==12||mark==17)return;
        int step=mark<12 ? mark%4 : mark-13;
        boundary=now+durations[step]*Stopwatch.Frequency/1000;
        if(step!=1 && step!=3)return;
        int index=triggers/50;
        long t=Stopwatch.GetTimestamp();
        foreach(var player in cohort){
            if(!toggle(player,out var response))throw new Exception("Rejected: "+response);
            triggers++;
        }
        dispatch[index]=Stopwatch.GetTimestamp()-t;
    }
    static Use Bind(string name){
        var type=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name==name).GetType((name=="Vesper"?"Nocturne":name)+".NightPlugin",true);
        var plugin=type.GetField("Instance",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        return (Use)Delegate.CreateDelegate(typeof(Use),plugin,type.GetMethod("TryUse",BindingFlags.Instance|BindingFlags.NonPublic));
    }
    static Action Clear(Use use) => (Action)Delegate.CreateDelegate(typeof(Action),use.Target,
        use.Target.GetType().GetMethod("Reset",BindingFlags.Instance|BindingFlags.NonPublic));
    static void Begin(bool followKey){
        toggle=Bind("Nocturne");
        cohort=Player.ReadyList.Where(x=>!x.IsDummy&&!x.IsHost).ToArray();
        if(cohort.Length!=50 || cohort.Select(p=>p.ConnectionToClient.connectionId).Distinct().Count()!=50 ||
           cohort.Any(p=>!p.IsAlive||!p.IsHuman))throw new Exception("Need 50 distinct active humans, got "+cohort.Length);
        lights=cohort.Select(p=>p.GetEffect<NightVision>()).ToArray();
        if(lights.Any(e=>e.Intensity!=0))throw new Exception("Nonzero initial effect");
        yaw=new int[50];
        n=moved=triggers=hints=hbytes=audio=abytes=spawns=sbytes=poses=pbytes=0;
        failure="";
        follow=followKey;
        if(follow)ServerSpecificSettingsSync.ServerOnSettingValueReceived+=FollowKey;
        NetworkDiagnostics.OutMessageEvent+=Observe;
        stage=-1;turnPending=false;boundary=Stopwatch.GetTimestamp()+2*Stopwatch.Frequency;active=true;
    }
    static void Dump(string dir){
        Stop();
        using(var f=new StreamWriter(Path.Combine(dir,"raw.csv"))){
            f.WriteLine("time,hz,tx,rx,packets,received,loss,allocated,heap,gc,ready,lit,moved,hints,hbytes,audio,abytes,spawns,sbytes,poses,pbytes,triggers,utc");
            for(int i=0;i<n;i++){
                var r=trace[i];
                f.WriteLine(string.Join(",",r.time,Stopwatch.Frequency,r.tx,r.rx,r.packets,r.received,r.loss,r.allocated,r.heap,
                    r.gc,r.ready,r.lit,r.moved,r.hints,r.hbytes,r.audio,r.abytes,r.spawns,r.sbytes,r.poses,r.pbytes,r.triggers,r.utc));
            }
        }
        if(follow)return;
        using(var f=new StreamWriter(Path.Combine(dir,"phases.csv"))){
            f.WriteLine("phase,run,start,end,dispatchTicks");
            var names=new[]{"baseline","warm","steady","off"};
            for(int i=0;i<16;i++){
                int k=i<12?i:i+1;
                string phase=i==1?"cold":i==12?"control_turn":i==14?"turn":names[i%4];
                f.WriteLine(string.Join(",",phase,1+i/4,marks[k],marks[k+1],i%2==1?dispatch[i/2]:0));
            }
        }
    }
    internal static string Run(string cmd,string directory){
        if(cmd=="pid")return "NVLOAD pid="+Process.GetCurrentProcess().Id;
        if(cmd=="dualclean"&&!active){
            vesper=Bind("Vesper");
            clearA=Clear(Bind("Nocturne"));clearB=Clear(vesper);
            clearA();clearB();
            return "NVLOAD stage=-1 mtu="+LiteNetLib4MirrorCore.Host.FirstPeer.Mtu+" error=";
        }
        if(cmd=="dual"&&!active){
            Plan();Begin(false);
            originalRate=UnityEngine.Application.targetFrameRate;
            paired=dual=follow=true;
            UnityEngine.Application.targetFrameRate=30;
        }
        if(cmd=="dualsave"){
            var folder=Path.Combine(directory,"trials");
            Dump(folder);
            File.WriteAllLines(Path.Combine(folder,"events.csv"),
                new[]{"trial,scenario,time,key"}.Concat(events));
        }
        if(cmd=="clean"&&!active){
            // Keep the control from populating a second rig for the camera test.
            var reference=Bind("NocturneRef");
            var options=reference.Target.GetType().GetProperty("Options",BindingFlags.Instance|BindingFlags.NonPublic)
                .GetValue(reference.Target,null);
            options.GetType().GetProperty("PreloadModel").SetValue(options,false,null);
            Clear(reference)();
            Clear(Bind("Nocturne"))();
            var peer=LiteNetLib4MirrorCore.Host.FirstPeer;
            return "NVLOAD stage=-1 mtu="+peer.Mtu+" error=";
        }
        if((cmd=="scientists" || cmd=="guards") && active && follow && !paired){
            var role=cmd=="guards"?RoleTypeId.FacilityGuard:RoleTypeId.Scientist;
            foreach(var p in cohort)p.SetRole(role,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.None);
            int count=cohort.Count(x=>x.Role==role);
            if(count!=50)throw new Exception("Could not switch all players to "+role);
            return "NVLOAD stage=-1 switched="+count+" role="+role+" error=";
        }
        if((cmd=="pair" || cmd=="cold")&&!active){
            control=Bind("NocturneRef");
            Begin(false);
            if(cmd=="cold"){
                clearA=Clear(control);clearB=Clear(toggle);cold=true;
            }
            originalRate=UnityEngine.Application.targetFrameRate;
            paired=true;
            UnityEngine.Application.targetFrameRate=30;
            follow=true;
        }
        if((cmd=="begin"||cmd=="follow")&&!active)Begin(cmd=="follow");
        if(cmd=="turn"&&stage==12){boundary=Stopwatch.GetTimestamp()+Stopwatch.Frequency;turnPending=true;}
        if(cmd=="save")Dump(directory);
        if(cmd=="coldsave")Dump(Path.Combine(directory,"cold"));
        if(cmd=="reusesave")Dump(Path.Combine(directory,"reuse"));
        return "NVLOAD stage="+stage+" frames="+n+" ready="+ready+" lit="+lit+" toggles="+triggers+" error="+failure;
    }
    static bool turnPending;
}
[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class LoadCommand:ICommand {
    public string Command=>"nvload";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>"Offline lab load only";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string reply){
        reply="Denied";
        string file=Environment.GetEnvironmentVariable("OFFLINE_LAB_BANDWIDTH");
        if(!Misc.CheckPermission(sender,PlayerPermissions.ServerConfigs)||args.Count!=1||
            Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")!="1"||string.IsNullOrEmpty(file))return false;
        try{reply=NocturneLoad.Run(args.Array[args.Offset],Path.GetDirectoryName(file));return true;}
        catch(Exception ex){reply="NVLOAD failed "+ex;return false;}
    }
}
