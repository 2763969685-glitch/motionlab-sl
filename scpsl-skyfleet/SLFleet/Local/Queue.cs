using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;
using CustomPlayerEffects;
using SkyDuel;
using UserSettings.ServerSpecific;
using Log=LabApi.Features.Console.Logger;

public sealed partial class FleetPreview {
    readonly bool exhibit=Environment.GetCommandLineArgs().Contains("-fleet-exhibit");
    enum State { Lobby, Preparing, Countdown, Playing, Results }
    State phase;
    sealed class PilotCard {
        public Player Player;
        public int Type,Pad,Life,Slot=-1,Planned=-1,Size,Page;
        public bool Ready,Night,Board,InAir,PulseDown,HoverChanged;
        public byte OwnLight,OwnFog;
        public int Brightness=2,UsedKeys;
        public float HudAfter;
        public readonly StrafeSelect Selector=new();
        public GateStand Portrait;
        public float BuildAt,NeutralAt,NextSnap;
        public float AllowInput,AllowReady,Until;
        public string Notice="",Result="";
        public string LastHint="";
        public float HintRefresh;
        public int FlightType=>Planned<0?Type:WingGame.ActualModel(Type,Planned);
        public int Side=>Planned>=0?Planned%2:Recon.Team(Type);
        public string Name=>WingGame.CleanName(Player.Nickname,Pad);
    }
    readonly Dictionary<Player,PilotCard> crew=new();
    readonly Queue<PilotCard> pending=new();
    readonly List<PilotCard> frozen=new();
    readonly Vector3[] marks=new Vector3[3];
    readonly Quaternion[] facing=new Quaternion[3];
    float waitUntil,deadline,nextHud,nextCreate,nextCheck;
    int lastSecond,matchId,reported;
    bool ten,stormCue;
    Radio radio;
    readonly HashSet<Player> welcomes=new();
    float welcomeAt;
    void Welcome(float now){
        if(welcomes.Count==0||now<welcomeAt||now<priorityUntil||phase!=State.Lobby)return;
        Voice("lobby",welcomes.Where(p=>crew.ContainsKey(p)&&!crew[p].Ready));
        welcomes.Clear();
    }
    bool CheckTransit(){
        var room=GameObject.Find("CustomSchematic-Transit07");
        if(room==null||Vector3.Distance(room.transform.position,origin)>.02f)return false;
        var all=room.GetComponentsInChildren<AdminToys.PrimitiveObjectToy>();
        var lamps=room.GetComponentsInChildren<AdminToys.LightSourceToy>();
        int visible=all.Count(x=>(x.NetworkPrimitiveFlags & AdminToys.PrimitiveFlags.Visible)!=0);
        int solid=all.Count(x=>(x.NetworkPrimitiveFlags & AdminToys.PrimitiveFlags.Collidable)!=0);
        if(visible!=383||solid!=14||lamps.Length!=8||lamps.Any(x=>x.netId==0)||all.Any(x=>x.netId==0))return false;
        string[] names={"Mark_Lead","Mark_Left","Mark_Right"};
        for(int i=0;i<names.Length;i++){
            var m=room.transform.Find(names[i]);if(m==null)return false;
            marks[i]=m.position;facing[i]=m.rotation;
        }
        LightTransit(lamps);
        Log.Info($"[Fleet] Transit07 visible={visible} solid={solid} lights={lamps.Length} markers=3 key={lamps.Max(x=>x.NetworkLightIntensity)}");
        return true;
    }
    // Private previews leave the public cast marks available to the group sequence.
    public static bool TryGetCastSlot(Player pilot,out string model,out int formation,out int mark,out Vector3 position,out Quaternion rotation){
        model="";formation=mark=-1;position=Vector3.zero;rotation=Quaternion.identity;
        if(Live==null||Live.exhibit||pilot==null||!Live.crew.TryGetValue(pilot,out var c))return false;
        model=codes[c.FlightType];
        int order=c.Planned>=0?c.Planned/2:Live.crew.Values.Count(x=>x.Side==c.Side && x.Pad<c.Pad);
        formation=order/3;mark=order%3;position=Live.marks[mark];rotation=Live.facing[mark];return true;
    }
    void ClearQueue(){
        foreach(var sound in gateAudio)sound.channel.Dispose();
        gateAudio.Clear();gatePending.Clear();nextGateCue=0;
        foreach(var c in crew.Values)RestoreLobby(c);
        crew.Clear();welcomes.Clear();pending.Clear();frozen.Clear();
        radio?.Dispose();radio=null;
        phase=State.Lobby;priorityUntil=allAt=waitUntil=deadline=nextCheck=nextHud=0;
    }
    void Death(PlayerDeathEventArgs e){if(!exhibit)DropLife(e.Player);}
    void Changing(PlayerChangingRoleEventArgs e){if(!exhibit&&placed.Contains(e.Player))DropLife(e.Player);}
    void DropLife(Player p){
        if(!placed.Contains(p))return;
        int token=generation;Depart(p,true);
        Timing.CallDelayed(1.3f,()=>{if(token==generation && Present(p) && !placed.Contains(p))TryStart(p,0);});
    }
    void RestoreLobby(PilotCard c){
        LightView(c,false,true);
        c.Portrait?.Dispose();c.Portrait=null;
    }
    void Depart(Player p,bool respawn){
        placed.Remove(p);welcomes.Remove(p);
        bool cancel=false;
        if(crew.TryGetValue(p,out var c)){
            cancel=frozen.Contains(c) && (phase==State.Preparing || phase==State.Countdown);
            RestoreLobby(c);
            c.Ready=false;crew.Remove(p);
        }
        air?.Leave(p,respawn);
        if(!respawn)index.Remove(p);
        if(cancel)CancelStart("有成员离开，正在重新分组。",true);
        nextHud=0;
    }
    void Enrol(Player p){
        int pad=0;while(crew.Values.Any(v=>v.Pad==pad))pad++;
        int goc=crew.Values.Count(v=>v.Side==0);
        int type=index.TryGetValue(p,out int saved)?saved:goc<=crew.Count-goc?4:0;
        index[p]=type;
        var c=new PilotCard{Player=p,Pad=pad,Type=type,Life=p.LifeId,HudAfter=Time.realtimeSinceStartup+6f};
        c.BuildAt=c.HudAfter-.32f;
        crew[p]=c;
        LightView(c,false);
        PlaceBehind(c,true);
        if(!p.IsDummy)ServerSpecificSettingsSync.SendToPlayer(p.ReferenceHub);
        Timing.CallDelayed(.5f,()=>{
            if(!crew.TryGetValue(p,out var still)||still!=c||air?.Flying(p)==true)return;
            PlaceBehind(c,true);
            if(phase==State.Lobby&&!c.Ready){
                if(welcomes.Count==0)welcomeAt=Time.realtimeSinceStartup+.22f;
                welcomes.Add(p);
            }
        });
        nextHud=0;
    }
    // Four-by-four camera banks sit behind the unoccupied stage marks.
    static Vector3 CameraBank(int bank){
        int lane=bank%6;
        float x=(lane%2==1?-1:1)*((lane+1)/2)*3.12f;
        float z=bank/6==0?-4.57f:bank/6==1?-7.17f:-1.97f;
        return new Vector3(x+.39f,1.78f,z+1.2f);
    }
    static readonly float[] columns={-.39f,.39f,-1.17f,1.17f};
    Vector3 PadPosition(PilotCard c)=>origin+CameraBank(c.Pad/16)+new Vector3(columns[c.Pad%4],-.66f,.975f-.65f*((c.Pad/4+1)%4));
    void PlaceBehind(PilotCard c,bool force){
        if(c.InAir)LightView(c,false);
        var p=c.Player;
        if(p.IsDestroyed||!p.IsAlive||p.Camera==null)return;
        var at=PadPosition(c);
        var delta=p.Position-at;
        if(force || delta.x*delta.x+delta.z*delta.z>.36f || Math.Abs(delta.y)>2)p.Position=at;
        if(force){
            var aim=marks[0]-at;
            p.Rotation=Quaternion.Euler(4f,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,0);
            c.NeutralAt=Time.realtimeSinceStartup+.18f;
        }
    }
    void Notify(PilotCard c,string txt,float seconds){
        if(string.IsNullOrWhiteSpace(txt))return;
        c.Notice=txt;c.Until=Time.realtimeSinceStartup+seconds;nextHud=0;
    }
    float priorityUntil, welcomeEnd;
    void Voice(string cue,IEnumerable<Player> people){
        try{
            if((cue=="score"||cue=="scan"||cue=="tick"||cue=="lobby")&&Time.realtimeSinceStartup<priorityUntil)return;
            var listeners=people.Where(p=>!p.IsDestroyed&&p.IsReady&&!p.IsDummy).ToArray();
            if(listeners.Length>0){
                (radio??=new Radio()).Play(cue,listeners);
                if(cue=="lobby")welcomeEnd=Time.realtimeSinceStartup+2.95f;
                priorityUntil=Time.realtimeSinceStartup+(cue switch{"tick"=>.07f,"score"=>.33f,"scan"=>.28f,"ready"=>.98f,"storm"=>3.45f,"last"=>1.26f,"start"=>2f,"lobby"=>3.1f,_=>1.5f});
            }
        }catch(Exception e){Log.Warn("[Fleet] Radio "+e.Message);}
    }
    IEnumerable<Player> Competitors()=>frozen.Where(c=>crew.TryGetValue(c.Player,out var on)&&on==c&&c.Slot>=0).Select(c=>c.Player);
    void Announce(string text,string cue,int seconds=3){
        var people=Competitors().ToArray();
        foreach(var p in people)try{if(!p.IsDestroyed&&p.IsReady&&!p.IsDummy)p.SendBroadcast("<size=26><color=#8DE2FF>07   /   </color>"+text+"</size>",(ushort)seconds,default,true);}catch(Exception e){Log.Warn("[Fleet] Broadcast "+e.Message);}
        if(cue!=null)Voice(cue,people);
    }
}
