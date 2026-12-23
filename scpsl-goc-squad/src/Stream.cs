using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using Mirror.LiteNetLib4Mirror;
using UnityEngine;

// Server only. Each viewer still receives stock Mirror objects. Group poses
// by actual world cells (including height) instead of scanning players per rig.
internal sealed partial class Shell {
    public int Lane {get;set;}
    // Allocate only at equip time. Existing actors retain their phase even if
    // another player disconnects or returns with a different game ID.
    internal static int ChooseLane(List<Shell> active){
        int lane=0,least=active.Count+1;
        for(int j=0;j<4;j++){
            int used=0;
            for(int i=0;i<active.Count;i++)if(active[i].Lane==j)used++;
            if(used<least){least=used;lane=j;}
            if(used==0)break;
        }
        return lane;
    }
    int near,mid,far,pressured,commits,band=-1,cycles;
    public string Stats=>$"{near},{mid},{far},{pressured},{commits},{cycles}";
    bool busy,wasMoving;
    float highUntil=-1;
    struct Entry {
        internal Player who;
        internal Vector3 p;
        internal int next;
        internal bool viewer;
    }
    static readonly Dictionary<Vector3Int,int> heads=new Dictionary<Vector3Int,int>(64);
    static readonly List<Entry> entries=new List<Entry>(64);
    static Vector3Int Cell(Vector3 p)=>new Vector3Int(Mathf.FloorToInt(p.x*.125f),Mathf.FloorToInt(p.y*.125f),Mathf.FloorToInt(p.z*.125f));
    static void Insert(Player player,Vector3 p,bool viewer){
        var cell=Cell(p);
        if(!heads.TryGetValue(cell,out var next))next=-1;
        heads[cell]=entries.Count;
        entries.Add(new Entry{who=player,p=p,next=next,viewer=viewer});
    }
    // Far checks are needed only when the fine grid found no local viewer.
    bool asleep;
    static float nextGrid,pollAt,transportBusyUntil;
    internal static bool TransportHot(float now)=>now<transportBusyUntil;
    static long lastBytes;
    static int pulse;
    // A single four-person squad can share one Mirror batch. Above four
    // shells keep the distributed lanes to bound the per-observer burst.
    static bool squadBatch;
    internal static void ResetGrid(){
        heads.Clear();entries.Clear();squadBatch=false;
        nextGrid=pollAt=transportBusyUntil=0;lastBytes=0;
    }
    internal static void Begin(List<Shell> active,float t){
        pulse=Mathf.FloorToInt(Time.unscaledTime*60f);
        squadBatch=active.Count>=2&&active.Count<=4;
        if(active.Count==0){if(entries.Count>0)ResetGrid();return;}
        if(t<nextGrid)return;
        heads.Clear();entries.Clear();
        if(t-pollAt>=.21f){
            var host=LiteNetLib4MirrorCore.Host;
            if(host!=null&&host.EnableStatistics){
                long sent=host.Statistics.BytesSent;
                if(pollAt>0&&sent-lastBytes>76000*(t-pollAt))transportBusyUntil=t+.48f;
                lastBytes=sent;
            }
            pollAt=t;
        }
        foreach(var v in Player.List){
            if(v.IsReady&&!v.IsNpc&&!v.IsHost&&!v.IsDestroyed){
                var target=v.CurrentlySpectating;
                var eye=target??v;
                if(!eye.IsDestroyed&&eye.IsAlive)Insert(eye,eye.Position,true);
            }
        }
        foreach(var rig in active)if(rig.Valid)Insert(rig.player,rig.player.Position,false);
        bool hot=false;
        foreach(var rig in active)if(rig.Valid){
            rig.Classify(t);
            hot|=rig.busy||rig.previousStride||rig.FlightActive;
        }
        nextGrid=t+(hot?.075f:.16f);
    }
    Vector3Int lastCell;
    void Classify(float t){
        var p=player.Position;
        var cell=Cell(p);
        if(band<0||cell!=lastCell){lastCell=cell;cycles++;}
        float nearest=100f;
        int density=0;
        for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){
            if(!heads.TryGetValue(new Vector3Int(cell.x+x,cell.y+y,cell.z+z),out int i))continue;
            for(;i>=0;){
                var e=entries[i];i=e.next;
                if(e.who==player)continue;
                float d=(e.p-p).sqrMagnitude;
                if(e.viewer){if(d<nearest)nearest=d;}
                else if(d<=25f)density++;
            }
        }
        // Hysteresis at both edges prevents flicker when two players straddle cells.
        band=nearest<(band==0?20.25f:16f)?0:nearest<(band==1?56.25f:44.89f)?1:2;
        bool distant=band==2;
        if(distant){
            float radius=p.y>800?72f:38f;
            if(!asleep)radius+=3f;
            for(int i=0;i<entries.Count;i++){
                var e=entries[i];
                if(e.viewer&&e.who!=player&&(e.p-p).sqrMagnitude<radius*radius){distant=false;break;}
            }
        }
        if(asleep!=distant){asleep=distant;awake=true;}
        if(density>=2||Time.unscaledDeltaTime>.032f)highUntil=t+.38f;
        busy=t<highUntil||(density>=1&&t<transportBusyUntil);
    }
    bool force,detailsDue,wasCompact,wasDense;
    bool DenseGait=>(busy||band==2)&&!crouched;
    int limbTick=-1,bodyTick=-1,stepSlot=-1;
    bool bodyDue,limbsDue,previousStride,previousFlight;
    int lastBand=-1;
    float smallGate,limbGate,armGate;
    bool Due(float t,bool moving,bool stride){
        force=commits==0||stride!=previousStride||previousFlight!=FlightActive||wasDense!=DenseGait;
        wasDense=DenseGait;
        // Share a clock only for compact locomotion. Keep event, aim,
        // crouch, detailed IK and high-fanout rigs on their existing path.
        bool grouped=squadBatch && DenseGait && !Actions.PrecisionAction;
        int slot=grouped?0:Lane&3;
        int clock=pulse+slot;
        int rt=clock/(moving||FlightActive?(band==2?6:4):(band==0?14:24));
        int div=FlightActive?(band==2?8:busy?6:4):stride?(band==2?10:busy||band==1?6:4):24;
        bool step=StepEdge(stride);
        // Compare intervals, not a single frame number. At 30 or 20 Hz
        // a lane may never hit its exact modulo-four frame.
        bool laneDue=clock/4!=stepSlot;
        stepSlot=clock/4;
        int lt=clock/div;
        // Filter the secondary joints independently. Keep a single snapshot
        // across the rig's root, wrists and held item.
        detailsDue=!(busy||band==2) || ((rt+slot)&1)==0 || force || awake || Actions.PrecisionAction;
        bodyDue=awake||force||rt!=bodyTick||lastBand!=band||wasMoving!=moving;
        // The step's hips, shoulders and grip can share one server flush.
        // Awake/force edges bypass the regular clock, even between slots.
        limbsDue=awake||force||lastBand!=band||(sparseStep?step&&laneDue:lt!=limbTick);
        if(EconomyFlight)limbsDue=awake||force||lastBand!=band||!wasCompact;
        wasCompact=EconomyFlight;
        if(asleep&&!force&&!awake)limbsDue=false;
        if(limbsDue)appliedKey=strideKey;
        if(!bodyDue&&!limbsDue)return false;
        if(bodyDue)bodyTick=rt;
        if(limbsDue)limbTick=lt;
        wasMoving=moving;previousStride=stride;previousFlight=FlightActive;lastBand=band;
        if(band==0)near++;else if(band==1)mid++;else far++;
        if(busy)pressured++;
        commits++;
        // Dot thresholds are cos(angle/2). Project subtle arm sway onto the
        // last transmitted pose; wrists and the equipment use the same result.
        smallGate=band==2?.970296f:busy?.984808f:.99863f;
        limbGate=band==2?.990268f:busy?.996917f:.99976f;
        armGate=Actions.PrecisionAction?.99996f:band==2?.995396f:busy?.998135f:.99985f;
        return true;
    }
    internal int HipWrites {get;private set;}
    internal int KneeWrites {get;private set;}
    internal int BootWrites {get;private set;}
    readonly Quaternion[] sentAngles=new Quaternion[13];
    readonly AdminToy[] pivots=new AdminToy[13];
    Vector3 sentPosition,localOffset;
    void Local(int key,Quaternion value,bool minor=false){
        if(asleep&&!awake&&!force&&key!=1&&key!=Right&&key!=Right+1)return;
        bool secondary=key==HeadPivot||key==Left+1||key==Right+1||key==Left+4||key==Right+4;
        if(secondary&&!detailsDue&&Mathf.Abs(Quaternion.Dot(sentAngles[key],value))>.98769f)return;
        float threshold=minor?smallGate:
            key==Left+2||key==Left+3||key==Right+2||key==Right+3?limbGate:armGate;
        if(force&&!FlightActive&&!previousStride && threshold<.99991f)threshold=.99991f;
        if(!Actions.PrecisionAction&&(busy||band==2)&&FlightActive&&secondary)
            threshold=Mathf.Min(threshold,.992546f);
        if(commits==1||Mathf.Abs(Quaternion.Dot(sentAngles[key],value))<threshold){
            pivots[key].Rotation=value;sentAngles[key]=value;Writes++;
            if(key==Left+2||key==Right+2)HipWrites++;
            if(key==Left+3||key==Right+3)KneeWrites++;
            if(key==Left+4||key==Right+4)BootWrites++;
        }
    }
    void RootAt(Vector3 value){
        float minChange=force||awake?.003f:band==2?.035f:busy?.018f:.009f;
        if(commits==1||(localOffset-value).sqrMagnitude>minChange*minChange){
            pivots[0].Position=value;localOffset=value;Writes++;
        }
    }
}
