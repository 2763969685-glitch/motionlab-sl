using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using CommandSystem;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using LabApi.Events.Handlers;
using LabApi.Events.Arguments.ServerEvents;
using Log = LabApi.Features.Console.Logger;
using Mirror;
using UnityEngine;
using Toy = LabApi.Features.Wrappers.PrimitiveObjectToy;
using Flags = AdminToys.PrimitiveFlags;
using Watch = System.Diagnostics.Stopwatch;

// Standalone visual strike. Does not teleport, steer or damage any player.
public sealed class ClockSettings
{
    public bool ShowHud { get; set; } = false;
    public bool ClearSurfaceFog { get; set; } = true;
    public float Volume { get; set; } = 1f;
    public string AudioPack { get; set; } = "";
}

public sealed partial class Meridian : Plugin<ClockSettings>
{
    public override string Name => "Meridian";
    public override string Author => "Meridian";
    public override string Description => "天衡 | The Last Verdict";
    public override Version Version => new(11,0,0);
    public override Version RequiredApiVersion => new(1,1,7);
    internal static Meridian Current;
    string status="MDREADY";
    BatchWindow pacing;
    void ReleasePacing(){
        pacing?.Dispose();pacing=null;
    }
    internal string Status => status+$" window={BatchWindow.CurrentMs}ms"+(clock.IsRunning?FormattableString.Invariant($" elapsed={clock.Elapsed.TotalSeconds:F1} live={alive.Count} {sound.Status}"):"");
    internal const int Length=16;
    const int Roots=23, Lights=5, Load=5, Rate=30;
    const int CrowdLoad=8;
    bool crowd;
    const int EndFrame=Length*Rate-1;
    readonly List<(int group,int type,int ink,Vector3 p,Vector3 dim,Vector3 dir)> art = new();
    readonly List<AdminToy> alive=new();
    readonly Toy[] rigs=new Toy[Roots];
    readonly LightSourceToy[] lamps=new LightSourceToy[Lights];
    readonly List<string> wire=new(), path=new();
    readonly Dictionary<uint,string> parts=new();
    readonly Watch clock=new();
    readonly Chime sound=new();
    string logDir;
    Vector3 target;
    Player viewer;
    bool releasing,onBridge;
    readonly HashSet<uint> destroyed=new();
    readonly List<Player> cleared=new();
    void SetVisibility(bool enabled){
        if(enabled&&!Config.ClearSurfaceFog)return;
        if(enabled){
            foreach(var p in Player.List){
                if(!p.IsAlive||(p!=viewer&&(p.Position-target).sqrMagnitude>240*240))continue;
                if(p.GetEffect<CustomPlayerEffects.FogControl>().Intensity!=0)continue;
                p.EnableEffect<CustomPlayerEffects.FogControl>(1,Length+.25f);
                cleared.Add(p);
            }
        }else{
            foreach(var p in cleared)
                if(p!=null&&p.IsAlive&&p.GetEffect<CustomPlayerEffects.FogControl>().Intensity==1)
                    p.DisableEffect<CustomPlayerEffects.FogControl>();
            cleared.Clear();
        }
    }
    int last, nextBatch, sec;
    long started;
    double nextRelease,showStart;
    // Keep authored IDs stable. The last blue pair uses the first pair's toys.
    static bool Reused(int i)=>i==18||i==19;
    const int UniqueRoots=Roots-2;
    int Total => UniqueRoots+Lights+art.Count;
    public override void Enable(){
        var location=Environment.GetEnvironmentVariable("OFFLINE_LAB_BANDWIDTH");
        if(!string.IsNullOrEmpty(location))logDir=Path.GetDirectoryName(location);
        using var br=new BinaryReader(GetType().Assembly.GetManifestResourceStream("clock"));
        Vector3 V()=>new(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
        art.Clear();
        while(br.BaseStream.Position<br.BaseStream.Length)
        {
            var piece=((int)br.ReadSingle(),(int)br.ReadSingle(),(int)br.ReadSingle(),V(),V(),V());
            if(!Reused(piece.Item1))art.Add(piece);
        }
        if(Total>BatchEnd(Load*15-2,false)||Total>BatchEnd(CrowdLoad*10-10,true))
            throw new InvalidDataException("Preload window exceeded.");
        if(Config==null)throw new InvalidDataException("Invalid settings");
        sound.Prepare(Config.AudioPack);
        ServerEvents.RoundEnded+=RoundEnded;
        ServerEvents.WaitingForPlayers+=Reset;
        ServerEvents.RoundRestarted+=Reset;
        Current=this;
        if(logDir!=null)NetworkDiagnostics.OutMessageEvent+=Trace;
        StaticUnityMethods.OnUpdate+=Tick;
    }
    public override void Disable(){
        ServerEvents.RoundEnded-=RoundEnded;
        ServerEvents.WaitingForPlayers-=Reset;
        ServerEvents.RoundRestarted-=Reset;
        StaticUnityMethods.OnUpdate-=Tick;
        NetworkDiagnostics.OutMessageEvent-=Trace;
        Abort();Current=null;
    }
    void RoundEnded(RoundEndedEventArgs _) => Reset();
    void Reset(){Abort();status="MDREADY";}
    void Trace(NetworkDiagnostics.MessageInfo evt){
        if(!clock.IsRunning)return;
        uint id;string kind;
        switch(evt.message){
            case SpawnMessage a:id=a.netId;kind="spawn";break;
            case ObjectDestroyMessage b:id=b.netId;kind="destroy";break;
            default:return;
        }
        // One lifecycle record per network ID, not one allocation per recipient.
        if(kind=="spawn" ? parts.ContainsKey(id) : !parts.ContainsKey(id)||!destroyed.Add(id))return;
        if(!parts.TryGetValue(id,out var name)){
            if(!NetworkServer.spawned.TryGetValue(id,out var obj)||!obj||!obj.name.StartsWith("MD."))return;
            parts[id]=name=obj.name.Substring(3);
        }
        wire.Add($"{DateTime.UtcNow:o},{clock.ElapsedMilliseconds},{Time.frameCount},{id},{name},{kind},{evt.bytes},{evt.count}");
    }
    internal bool Begin(Player who,Vector3 point,bool bridge,int interval){
        if(clock.IsRunning)return false;
        target=point;viewer=who;onBridge=bridge;destroyed.Clear();
        crowd=NetworkServer.connections.Count>=16;
        last=sec=-1;locked=volleyDone=false;arcSlot=metalSlot=bladeSlot=-1;nextBatch=0;nextRelease=0;showStart=crowd?CrowdLoad:Load;releasing=false;
        Stage();
        parts.Clear();wire.Clear();path.Clear();
        wire.Add("utc,ms,frame,id,part,kind,bytes,copies");
        path.Add("seconds,tx,ty,tz,tip_x,tip_y,tip_z,angle,scale,observer_x,observer_y,observer_z");
        status=FormattableString.Invariant($"MDSTART target={target.x:F3},{target.y:F3},{target.z:F3} count={Total} load={showStart:0}s bridge={bridge}");
        if(interval!=0){
            pacing=BatchWindow.Acquire(interval);
            status+=" "+pacing.Detail;
        }
        started=Watch.GetTimestamp();
        clock.Restart();return true;
    }
    void Forget(){
        viewer=null;Array.Clear(rigs,0,Roots);Array.Clear(lamps,0,Lights);
    }
    internal void Abort(){
        ReleasePacing();clock.Stop();sound.Stop();SetVisibility(false);Clear(alive.Count);Forget();
        status="MDSTOP";
    }
    void Hide(){
        ReleasePacing();
        // Hidden mounts inherit their parent scale. Do not enqueue extra
        // local scale and smoothing resets immediately before destruction.
        for(int i=0;i<Roots;i++){
            var root=rigs[i];
            if(Mounted(i)||root==null||root.IsDestroyed||root.Scale.x<=.0002f)continue;
            root.MovementSmoothing=0;root.Scale=Vector3.one*.0001f;
        }
        foreach(var lamp in lamps)if(lamp!=null&&!lamp.IsDestroyed)lamp.Intensity=0;
        releasing=true;sound.Stop();SetVisibility(false);nextRelease=clock.Elapsed.TotalSeconds+.10;
    }
    internal void Cancel(){
        if(!clock.IsRunning)return;
        if(!releasing){Hide();status="MDSTOP cleaning";}
    }
    void Clear(int count){
        while(count-->0&&alive.Count>0){
            int index=alive.Count-1;
            var o=alive[index];alive.RemoveAt(index);
            try { if(o!=null&&!o.IsDestroyed)o.Destroy(); }
            catch(Exception e){Log.Warn("[Meridian] Cleanup failed: "+e.Message);}
        }
    }
    void Spawn(AdminToy a,int id){
        a.Transform.gameObject.name="MD."+id;alive.Add(a);a.Spawn();
    }
    void Add(int n){
        if(n>=18)n+=Roots-UniqueRoots;
        if(n>=Roots && n<Roots+Lights){Light(n-Roots);return;}
        bool parent=n<Roots;
        var d=art[parent?0:n-Roots-Lights];
        int ancestor=parent?Parent(n):d.group;
        var o=Toy.Create(Vector3.zero,Quaternion.identity,Vector3.one,
                         ancestor<0?null:rigs[ancestor].Transform,false);
        o.Type=d.type==2?PrimitiveType.Cylinder:d.type==1?PrimitiveType.Sphere:PrimitiveType.Cube;
        o.Flags=parent?(Flags)0:Flags.Visible;
        o.SyncInterval=parent?.024f:.05f;
        o.MovementSmoothing=parent?Gain(n==10?30:n==21?0:n>=14&&n<=19?50:n==0||n==7||n==8||n==9?13:20):(byte)0;
        o.IsStatic=!parent;
        if(parent){
            rigs[n]=o;
            o.Position=initial[n].position;
            o.Rotation=initial[n].rotation;
            o.Scale=Vector3.one*.0001f;
            o.Color=Color.black;
        }else{
            o.Position=d.p;
            o.Rotation=Quaternion.FromToRotation(Vector3.up,d.dir.normalized);
            o.Scale=d.dim;o.Color=ink[d.ink];
        }
        Spawn(o,n);
    }
    // LabAPI expresses a nonzero interpolation coefficient as its byte complement.
    static byte Gain(int gain)=>gain==0?(byte)0:checked((byte)(256-gain));
    static int BatchEnd(int n,bool packed)=>packed?n*9/2:n*6;
    void Tick(){
        if(!clock.IsRunning)return;
        try {
            double now=clock.Elapsed.TotalSeconds;
            if(!releasing && alive.Count<Total){
                if(now*(crowd?10:15)<nextBatch)return;
                int until=Math.Min(Total,BatchEnd(++nextBatch,crowd));
                while(alive.Count<until) Add(alive.Count);
                if(alive.Count==Total){
                    sound.Start(target,Mathf.Clamp01(Config.Volume));
                    // Slow servers can take longer to preload. Start both clocks
                    // together rather than dropping the beginning of the show.
                    showStart=Math.Max(showStart,clock.Elapsed.TotalSeconds+(crowd?1.0:0));
                }
                return;
            }
            float t=(float)(now-showStart);
            if(!releasing&&t<0)return;
            if(!releasing){
                sound.Tick(t);
                int f=Math.Min(EndFrame,(int)(t*Rate));
                if(last!=f){
                    // Never skip the final contact during a long tick.
                    if(last<14*Rate && f>14*Rate)f=14*Rate;
                    if(last<0)SetVisibility(true);
                    last=f;Frame(f/(float)Rate);
                    if(f==EndFrame)nextRelease=Math.Max(showStart+Length,now+.135);
                    return;
                }
                if(f<EndFrame||now<nextRelease)return;
                Hide();
            }
            if(now<nextRelease)return;
            if(alive.Count>0){
                Clear(10);nextRelease=now+.090;return;
            }
            clock.Stop();
            if(status.StartsWith("MDSTOP")){status="MDSTOP live=0 audio="+sound.Status;Forget();return;}
            status=$"MDDONE parts={parts.Count} count={Total} live={alive.Count} audio={sound.Status}";
            if(logDir!=null){
                string token=DateTime.UtcNow.ToString("HHmmssfff");
                File.WriteAllLines(Path.Combine(logDir,"meridian-"+token+".csv"),wire);
                File.WriteAllLines(Path.Combine(logDir,"track-"+token+".csv"),path);
                File.WriteAllText(Path.Combine(logDir,"done-"+token+".txt"),Status);
                File.WriteAllText(Path.Combine(logDir,"clock-"+token+".txt"),$"{started} {Watch.Frequency}");
            }
            Forget();
        }
        catch(Exception e){Abort();status="MDERROR "+e.Message;Log.Error("[Meridian] "+e);}
    }
}
[CommandHandler(typeof(GameConsoleCommandHandler))]
[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class MeridianCommand:ICommand
{
    public string Command=>"meridian";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>"meridian [batch 12-24] bridge | point x y z | <id> bridge | <id> aim | <id> x y z | status | stop";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response){
        response="Requires player management permission.";
        if(!sender.CheckPermission(PlayerPermissions.PlayersManagement))return false;
        var app=Meridian.Current;
        if(app==null){response="Plugin not active.";return false;}
        if(args.Count==0||args.Count==1&&args.At(0)=="status"){response=app.Status;return true;}
        if(args.Count==1&&args.At(0)=="stop"){app.Cancel();response=app.Status;return true;}
        response=Description;
        if(!Round.IsRoundInProgress){response="Start the round first.";return false;}
        int interval=0;
        if(args.At(0)=="batch"){
            if(!sender.CheckPermission(PlayerPermissions.ServerConfigs)){
                response="Batch mode also requires ServerConfigs permission.";return false;
            }
            if(args.Count<3||!int.TryParse(args.At(1),NumberStyles.None,CultureInfo.InvariantCulture,out interval)
                    ||interval<BatchWindow.MinMs||interval>BatchWindow.MaxMs){
                response="Usage: meridian batch <12..24 ms> <bridge | point x y z | player aim>. Affects all connections for this show.";return false;
            }
            args=new ArraySegment<string>(args.Array,args.Offset+2,args.Count-2);
        }
        bool bridge=args.Count==1&&args.At(0)=="bridge"||args.Count==2&&args.At(1)=="bridge";
        Player user=null;
        bool point=args.Count==4&&args.At(0)=="point";
        if(!point&&(!bridge||args.Count==2)){
            if(args.Count<2||!int.TryParse(args.At(0),out int id))return false;
            user=Player.Get(id);
            if(user==null||!user.IsAlive){response="Select a living observer.";return false;}
        }
        Vector3 at;
        if(bridge){
            if(!Meridian.LocateBridge(out at)){response="Gate A bridge could not be verified. Use aim or coordinates.";return false;}
        }else if(args.Count==4){
            bool Number(int index,out float v)=>float.TryParse(args.At(index),NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!float.IsNaN(v)&&Math.Abs(v)<=1024;
            if(!Number(1,out float x)||!Number(2,out float y)||!Number(3,out float z))return false;
            at=new Vector3(x,y,z);
        }else if(args.Count==2&&args.At(1)=="aim"){
            var cam=user.Camera;
            // The first collider may belong to the caster. Keep the nearest
            // external hit, including walls, so aiming cannot pass through them.
            float nearest=float.PositiveInfinity;
            RaycastHit surface=default;
            foreach(var h in Physics.RaycastAll(cam.position,cam.forward,240,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                if(h.distance>=nearest||h.transform.IsChildOf(cam.root))continue;
                nearest=h.distance;surface=h;
            }
            if(float.IsInfinity(nearest)||surface.normal.y<.55f){
                response=$"Aim at a visible floor. Nearest external hit {nearest:F2}m, normal {surface.normal}, aim {cam.forward}.";return false;
            }
            at=surface.point;
        }else return false;
        try {
            if(!app.Begin(user,at,bridge,interval)){response="A strike is already in progress.";return false;}
        }catch(Exception e){app.Abort();response="Meridian could not start: "+e.Message;return false;}
        response=app.Status;return true;
    }
}
