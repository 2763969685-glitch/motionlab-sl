using System;
using CommandSystem;
using RemoteAdmin;
using System.Linq;
using System.Collections.Generic;
using LabApi.Loader.Features.Plugins;
using LabApi.Features.Wrappers;
using LabApi.Events.Handlers;
using LabApi.Events.Arguments.PlayerEvents;
using MEC;
using UnityEngine;
using RoomRound=LabApi.Features.Wrappers.Round;
using Log=LabApi.Features.Console.Logger;
using Human=LabApi.Features.Wrappers.Player;
using PlayerRoles;

public sealed partial class FleetPreview : Plugin
{
    public override string Name {get{return "FleetPreview";}}
    public override string Author {get{return "SkyFleet";}}
    public override string Description=>"Transit 07 / SkyFleet multiplayer";
    public override Version Version=>new Version(3,8,1);
#if SL15
    public override Version RequiredApiVersion=>new Version(2,0,0);
#else
    public override Version RequiredApiVersion {get{return new Version(1,1,7);}}
#endif
    private bool enabled, ready;
    private readonly HashSet<Human> placed=new HashSet<Human>();
    private Vector3 origin;
    public override void Enable(){
        if(!RainControl.RainPlugin.IsArena)return;
        enabled=true;Live=this;
        if(!exhibit)InstallControls();
        ServerEvents.WaitingForPlayers+=Waiting;
        ServerEvents.RoundStarted+=StartViewing;
        PlayerEvents.Joined+=Joined;
        PlayerEvents.Left+=Left;
        PlayerEvents.Spawned+=Spawned;
        PlayerEvents.MovementStateChanged+=Movement;
        PlayerEvents.Jumped+=Jump;
        PlayerEvents.ValidatedVisibility+=PilotVisibility;
        PlayerEvents.Death+=Death;
        PlayerEvents.ChangingRole+=Changing;
        ServerEvents.RoundRestarted+=WaitingReset;
    }
    public override void Disable(){
        if(!enabled)return;
        ResetSky();enabled=ready=false; Live=null; index.Clear();
        ServerEvents.WaitingForPlayers-=Waiting;
        ServerEvents.RoundStarted-=StartViewing;
        PlayerEvents.Joined-=Joined;
        PlayerEvents.Left-=Left;
        PlayerEvents.Spawned-=Spawned;
        PlayerEvents.MovementStateChanged-=Movement;
        PlayerEvents.Jumped-=Jump;
        PlayerEvents.ValidatedVisibility-=PilotVisibility;
        PlayerEvents.Death-=Death;
        PlayerEvents.ChangingRole-=Changing;
        ServerEvents.RoundRestarted-=WaitingReset;
        RemoveControls();
        placed.Clear();
    }
    private void WaitingReset(){
        ResetSky();ready=false;placed.Clear();index.Clear();
    }
    private void Waiting(){
        WaitingReset();
        if(!RainControl.RainPlugin.IsArena)return;
        int ticket=generation;
        Timing.CallDelayed(1.75f,()=>{if(ticket==generation)Verify(0);});
    }
    internal static FleetPreview Live;
    private readonly Dictionary<Human,int> index=new Dictionary<Human,int>();
    static readonly string[] labels={"S01  斩星","S02  幽灵","S03  圣盾","S04  天使","G01  游隼","G02  银翼","G03  天穹","G04  晨曦"};
    sealed class Expected {
        public readonly string name;
        public readonly int pieces,lights,solid,hidden;
        public Expected(string n,int p,int l,int s,int h=0){name=n;pieces=p;lights=l;solid=s;hidden=h;}
    }
    static Vector3 Location(int i){
        return new Vector3(-27f+18*(i%4),3f,i<4?-12f:12f);
    }
    static void Measure(){
        foreach(var kind in new[]{PrimitiveType.Cube,PrimitiveType.Sphere,PrimitiveType.Cylinder}){
            var temp=GameObject.CreatePrimitive(kind);
            try {
                var mesh=temp.GetComponent<MeshFilter>().sharedMesh;
                long count=0;
                for(int i=0;i<mesh.subMeshCount;i++)count+=mesh.GetIndexCount(i);
                Log.Info("[Fleet] Builtin "+kind+" triangles="+(count/3));
            } finally { UnityEngine.Object.Destroy(temp); }
        }
    }
    private void Verify(int attempt){
        if(!enabled || !RainControl.RainPlugin.IsArena)return;
        int ok=0;
        origin=new Vector3(0,650,0);
        if(!exhibit){
#if SL15
            if(attempt==0 && GameObject.Find("CustomSchematic-Transit07")==null) BuildTransit();
#endif
            if(CheckTransit()){BootSky();return;}
            if(attempt>=4){Log.Error("[Fleet] Transit07 is missing or incomplete.");return;}
            int ticket=generation;
            Timing.CallDelayed(1f,()=>{if(ticket==generation)Verify(attempt+1);});
            return;
        }
        for(int i=0;i<inventory.Length;i++){
            Expected e=inventory[i];
            var stage=GameObject.Find("CustomSchematic-"+e.name);
            if(stage==null){ Log.Warn("[Fleet] Missing "+e.name);continue; }
            var shapes=stage.GetComponentsInChildren<AdminToys.PrimitiveObjectToy>().Where(x=>x.gameObject!=stage).ToArray();
            var lamps=stage.GetComponentsInChildren<AdminToys.LightSourceToy>();
            int visible=shapes.Count(x=>(x.NetworkPrimitiveFlags&AdminToys.PrimitiveFlags.Visible)!=0);
            int solid=shapes.Count(x=>(x.NetworkPrimitiveFlags&AdminToys.PrimitiveFlags.Collidable)!=0);
            int synced=shapes.Count(x=>x.netId!=0)+lamps.Count(x=>x.netId!=0);
            Vector3 target=origin+(i<8?Location(i):Vector3.zero);
            bool valid=visible==e.pieces-e.hidden && shapes.Length==e.pieces && solid==e.solid && lamps.Length==e.lights
                && synced==e.pieces+e.lights && Vector3.Distance(stage.transform.position,target)<.03f
                && Quaternion.Angle(stage.transform.rotation,Quaternion.Euler(0,i<8?34:0,0))<.1f;
            if(valid)ok++;
            Log.Info($"[Fleet] {e.name} ok={valid} centre={stage.transform.position} visible={visible} solid={solid} lamps={lamps.Length} network={synced}");
        }
        ready=ok==inventory.Length;
        if(!ready){
            if(attempt<4)Timing.CallDelayed(2f,()=>Verify(attempt+1));
            else Log.Error("[Fleet] Invalid gallery inventory");
            return;
        }
        try{Measure();}catch(Exception x){Log.Warn("[Fleet] Builtin mesh unavailable "+x.Message);}
        ready=false;
        BootSky();
    }
    private bool Present(Human p){
        return enabled && ready && !p.IsDestroyed && p.Connection!=null && Human.List.Contains(p) && !p.IsHost && !p.IsNpc && p.IsReady;
    }
    private void Joined(PlayerJoinedEventArgs ev){
        var p=ev.Player;
        int serial=generation; Timing.CallDelayed(1.5f,()=>{if(serial==generation)TryStart(p,0);});
    }
    private void Left(PlayerLeftEventArgs ev)=>Depart(ev.Player,false);
    // Avoid applying the item invisibility effect and its tinted client overlay.
    private void PilotVisibility(PlayerValidatedVisibilityEventArgs ev){
        if(!exhibit&&ev.IsVisible&&ev.Player!=null&&ev.Target!=null&&ev.Player!=ev.Target&&
           crew.ContainsKey(ev.Player)&&crew.ContainsKey(ev.Target))ev.IsVisible=false;
    }
    private void TryStart(Human p,int attempt){
        if(!Present(p) || placed.Contains(p))return;
        RoomRound.KeepRoundOnOne=true;
        RoomRound.IsLocked=true;
        if(!RoomRound.IsRoundStarted){
            if(attempt==0 || attempt==5) RoomRound.Start();
            int serial=generation;
            if(attempt<15)Timing.CallDelayed(1f,()=>{if(serial==generation)TryStart(p,attempt+1);});
            return;
        }
        Enter(p);
    }
    private void StartViewing(){
        if(!enabled || !ready)return;
        RoomRound.IsLocked=true;
        RoomRound.KeepRoundOnOne=true;
        int serial=generation; Timing.CallDelayed(.8f,()=>{if(serial!=generation)return;foreach(var p in Human.List.ToArray())Enter(p);});
    }
    private void Spawned(PlayerSpawnedEventArgs ev){
        var p=ev.Player;
        if(enabled && ready && RoomRound.IsRoundStarted && !placed.Contains(p))
            {int serial=generation;Timing.CallDelayed(.85f,()=>{if(serial==generation)Enter(p);});}
    }
    private void Enter(Human p){
        if(!Present(p) || !RoomRound.IsRoundStarted || placed.Contains(p))return;
        if(p.Role!=RoleTypeId.ClassD)p.SetRole(RoleTypeId.ClassD,RoleChangeReason.RoundStart,RoleSpawnFlags.None);
        if(!placed.Add(p))return;
        if(!exhibit){Enrol(p);return;}
        index[p]=4;
        Place(p);
        int serial=generation; Timing.CallDelayed(.45f,()=>{if(serial==generation&&Present(p))Place(p);});
    }
    private void Place(Human p){
        if(!index.TryGetValue(p,out int i)||air?.Flying(p)==true)return;
        p.Position=origin+Location(i)+new Vector3(0,5.12f,-10.9f);
        p.Rotation=Quaternion.Euler(27,0,0);
        p.SendHint("<size=26><color="+(i<4?"#F2F6FF":"#91DAFF")+">"+(i<4?"基金会   ":"GOC   ")+labels[i]+"</color></size>\n<size=18>"+(night?"雨夜":"晴昼")+"     .fleet day / night     .fleet 1–8  选机     .fleet fly  试飞\n幽灵和银翼可在雨夜按潜行键侦察</size>",8);
    }
    internal bool View(Human p,string arg,out string info){
        info="等展厅加载好再试。";
        if(!Present(p)||!index.TryGetValue(p,out int prev)||!p.IsAlive)return false;
        arg=arg.Trim().ToLowerInvariant();
        if(!exhibit)return Menu(p,arg,out info);
        if(arg=="day"||arg=="night"||arg=="晴昼"||arg=="雨夜"||arg.StartsWith("fly")||
           arg=="pulse"||arg=="scan"||arg=="leave"||arg=="next"||arg=="boost"||arg=="turn"||arg=="status"||arg=="help")
           return SkyCommand(p,arg,prev,out info);
        if(air?.Flying(p)==true){info="先用 .fleet leave 退出试飞。";return false;}
        int i=(prev+1)%8;
        if(!string.IsNullOrEmpty(arg)){
            if(int.TryParse(arg,out int num))i=num-1;
            else i=Array.FindIndex(inventory,e=>e.name.Substring(3).Equals(arg,StringComparison.OrdinalIgnoreCase));
        }
        if(i<0||i>7){info=".fleet 1–8   或   .fleet G01";return false;}
        index[p]=i;Place(p);info=labels[i];return true;
    }
}
[CommandHandler(typeof(ClientCommandHandler))]
public sealed class FleetCommand:ICommand {
    public string Command=>"fleet";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>".fleet 1–8 | team | day | night | light 1–3 | ready | size auto | skill | next | turn | boost | board | leave | status";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response){
        response=Description;
        if(args.Count>2 || FleetPreview.Live==null || !Human.TryGet(sender,out Human p) || p==null)return false;
        try {return FleetPreview.Live.View(p,args.Count==0?"":string.Join(" ",args.Array,args.Offset,args.Count),out response);}
        catch(Exception ex){Log.Error("[Fleet] Command "+ex);response="请求未完成，请检查本机展厅日志。";return false;}
    }
}
