using System;
using LabApi.Loader.Features.Plugins;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using LabApi.Events.Handlers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using CommandSystem;

using Mirror;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("UiuFit")]
internal sealed partial class Shell {
    public readonly Player player;
    readonly int life;
    readonly RoleTypeId role;

    readonly Transform[] legBones=new Transform[6];
    float verifyAt;
    public Shell(Player owner,int number=2){
        Kit=number;
        player=owner;life=player.LifeId;role=player.Role;
        var model=((IFpcRole)owner.RoleBase).FpcModule.CharacterModelInstance;
        var animator=model==null?null:model.GetComponentInChildren<Animator>(true);
        if(animator!=null&&animator.isHuman && animator.isInitialized){
            var ids=new[]{HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,
                          HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot};
            for(int j=0;j<6;j++)legBones[j]=animator.GetBoneTransform(ids[j]);
        }
        tracked=Array.TrueForAll(legBones,x=>x!=null);
        Assemble();
    }
    public bool Valid=>player!=null&&!player.IsDestroyed&&player.IsReady&&player.LifeId==life&&player.Role==role&&player.IsAlive;
    // The native FPC transform carries translation and yaw, including interpolation.
    // Keep the player in replication. Only the stock character mesh is faded.
    CustomPlayerEffects.Fade mask;
    byte previousFade;
    float fadeEnd;
    internal bool Masked=>mask!=null&&mask.IsEnabled&&mask.Intensity==255&&mask.Duration==0;
    void MaintainMask(){
        if(Masked)return;
        if(!player.TryGetEffect<CustomPlayerEffects.Fade>(out var effect)||effect==null)
            throw new InvalidOperationException("Player model fade is unavailable.");
        if(mask==null && effect.IsEnabled && effect.Intensity==255)throw new InvalidOperationException("Conflicting cosmetic effect");
        mask=effect;
        previousFade=mask.Intensity;
        fadeEnd=mask.Duration>0?Time.time+mask.TimeLeft:float.PositiveInfinity;
        mask.ServerSetState(255,0f,false);
        if(!Masked)throw new InvalidOperationException("Cannot hide the native mesh.");
    }
    void ReleaseMask(){
        if(!Valid||!Masked)return;
        if(previousFade==0||fadeEnd<=Time.time)mask.ServerDisable();
        else mask.ServerSetState(previousFade,float.IsInfinity(fadeEnd)?0f:fadeEnd-Time.time,false);
        mask=null;
    }
    public bool Bound{
        get{
            if(Pending!=0||pivots[0]==null||pivots[0].IsDestroyed||!linked)return false;
            for(int k=1;k<pivots.Length;k++){
                int parent=k==1?0:k==2?1:(k-3)%5==0?1:(k-3)%5==2?0:k-1;
                if(pivots[k]==null||pivots[k].IsDestroyed||pivots[k].Parent!=pivots[parent].Transform)return false;
            }
            return Masked&&pivots[0].Parent==player.ReferenceHub.transform
                &&(ZeroRecipientSleep || (RootSent-player.Position).sqrMagnitude<.5f);
        }
    }
    public bool linked{get;private set;}
    public Vector3 RootSent=>pivots[0]!=null&&!pivots[0].IsDestroyed?pivots[0].Transform.position:player.Position;
    bool tracked;
    public bool HasLegs=>tracked;
    public int Hidden{get;private set;}
    void HideFromSelf(AdminToy x){
        if(player.IsNpc || x.IsDestroyed || !(player.Connection is NetworkConnectionToClient c))return;
        var id=x.Base.netIdentity;
        if(id.observers.Remove(c.connectionId)){
            c.observing.Remove(id);
            c.Send(new ObjectHideMessage{netId=id.netId});
            Hidden++;
        }
    }
    public int SelfVisible(){
        int seen=0;
        if(!player.IsNpc && player.Connection is NetworkConnectionToClient c)
            foreach(var part in parts)if(!part.IsDestroyed&&part.Base.netIdentity.observers.ContainsKey(c.connectionId))seen++;
        return seen;
    }
    float lastPitch,settleUntil,lastCrouch,lookUntil;
    Vector3 lastPosition;
    float lastYaw, lastLegDrop;
    public void Update(float t,int allowance){
        if(Pending>0){
            if(allowance>0)PublishNext(allowance);
            if(Pending>0)return;
        }
        if(t>=verifyAt){
            MaintainMask();
            if(linked && pivots[0].MovementSmoothing==0)pivots[0].MovementSmoothing=PelvisSmoothing;
            verifyAt=t+.5f;
            if(!player.IsNpc&&player.Connection is NetworkConnectionToClient owner&&pivots[0].Base.netIdentity.observers.ContainsKey(owner.connectionId))
                foreach(var part in parts)HideFromSelf(part);
            ReconcileObservers();
        }
        Vector3 center=player.Position;
        var look=player.LookRotation;
        float yaw=look.y,pitch=look.x;
        var delta=linked?center-lastPosition:Vector3.zero;
        bool npc=player.IsNpc;
        var velocity=npc?Vector3.up*testVy:player.Velocity;
        bool grounded=npc?!testAir:((IFpcRole)player.RoleBase).FpcModule.IsGrounded;
        UpdateFlight(t,grounded,velocity.y);
        float horizDeltaSq=delta.x*delta.x+delta.z*delta.z;
        float horizVelSq=velocity.x*velocity.x+velocity.z*velocity.z;
        if(horizDeltaSq>.000036f||(!npc&&horizVelSq>.04f))settleUntil=t+.24f;
        bool stride=t<settleUntil;
        if(stride||previousStride)Advance(delta,Time.unscaledDeltaTime,yaw);
        lastPosition=center;
        if(Mathf.Abs(pitch-lastPitch)>1.5f||Mathf.Abs(Mathf.DeltaAngle(lastYaw,yaw))>1.5f)lookUntil=t+.14f;
        var anchor=player.ReferenceHub.transform;
        float drop=Mathf.Clamp(.628f-anchor.InverseTransformPoint(player.Camera.position).y,0,.39f);
        bool run=stride&&(npc ? moveSpeed>5.6f : (horizVelSq>16f||moveSpeed>4f)&&((IFpcRole)player.RoleBase).FpcModule.CurrentMovementState==PlayerMovementState.Sprinting);
        if(run!=sprint || crouched!=(drop>.035f))awake=true;
        crouched=drop>.035f;sprint=run;
        bool poseOn=Animate(t,pitch,drop,stride,velocity);
        bool poseMoving=poseOn && (t<wakeUntil || stride || t<lookUntil || Mathf.Abs(drop-lastCrouch)>.012f);
        // A crouch changes the hip height even without locomotion.
        if(Mathf.Abs(drop-lastLegDrop)>.032f)awake=true;
        bool snap=awake;
        if(!Due(t,stride||t<lookUntil||poseMoving,stride))return;
        bool useSkeleton=stride&&tracked&&!npc&&!sparseStep&&legWeight<1f;
        float bob=useSkeleton?Mathf.Clamp((legBones[0].position.y+legBones[3].position.y)*.5f-center.y+.08f+drop,-.07f,0):0;
        // Leave the standing height stable while running. Crouch and contact
        // compression remain real local displacements.
        if(busy||band==2)bob=0;
        if(EconomyFlight){
            bob=flying||band==2?0f:-.087f;
        }else if(FlightActive){
            bob*=1f-legWeight;
            bob-=LandCompression*(.148f-.24f*drop);
        }
        var rootOffset=Vector3.up*(.03f+bob-.86f*drop);
        if(bodyDue){
            RootAt(rootOffset);
            sentAngles[Pelvis]=R(0,yaw);
            sentPosition=anchor.TransformPoint(localOffset);
            UpperBody(t,poseOn,pitch,drop);
            lastPitch=pitch;lastYaw=yaw;
        }
        awake=false;
        if(!limbsDue||(!stride&&!FlightActive&&!force&&!snap&&Mathf.Abs(drop-lastCrouch)<.018f))return;
        lastLegDrop=lastCrouch=drop;
        for(int i=0;i<=1;i++){
            int side=i==0?-1:1,arm=i==0?Left:Right;
            if(sparseStep){GroundPose(side,arm,poseOn);continue;}
            if(EconomyFlight){AirPose(side,arm,poseOn);continue;}
            int j=i*3;
            var socket=M(90*side,0,0);
            Vector3 knee=M(110*side,-450,60),foot=M(125*side,-851,side*60);
            if(useSkeleton){
                var actual=anchor.InverseTransformPoint(legBones[j+2].position);
                if(actual.y<-.24f&&actual.y>-1.25f){
                    foot=actual;knee=anchor.InverseTransformPoint(legBones[j+1].position);
                }
            }
            if(!stride){
                knee=M(110*side,-450,60);
                foot=M(126*side,-851,side*47);
            }
            float rise=stride?Mathf.Clamp(foot.y+.858f,0,.29f):0;
            foot.x=side*Mathf.Clamp(side*foot.x,.071f,.28f);
            foot.z=Mathf.Clamp(foot.z,-.46f,.46f);
            foot.y=-.838f+rise;
            float toe=Mathf.Clamp(-foot.z*75,-9,24)*Mathf.Min(1,rise*9);
            if(FlightActive)JumpFoot(side,ref foot,ref toe);
            var diff=foot-rootOffset-socket;
            diff=Vector3.ClampMagnitude(diff,.8845f);
            var bend=Vector3.ProjectOnPlane(new Vector3(.125f*side,0,1),diff.normalized).normalized;
            float h=Mathf.Sqrt(Mathf.Max(.0001f,.443f*.443f-.25f*diff.sqrMagnitude));
            var upper=diff*.5f+bend*h;
            var lower=diff-upper;

            var qa=Down(upper);var qb=Down(lower);
            Local(arm+2,qa);
            Local(arm+3,Quaternion.Inverse(qa)*qb);
            var boot=Quaternion.Inverse(qb)*R(toe,side*7);
            Local(arm+4,boot,!FlightActive||busy||band==2);
            if(poseOn)continue;
            float swing=stride?Mathf.Clamp((foot.z+knee.z*.4f)*57,-30,30):0;
            Local(arm,R(10+swing,-side*8,side*(9+drop*9)),true);
            // Maintain the compact guard across a stop/start instead of
            // lowering both elbows for one movement-state transition.
            if(force||snap)Local(arm+1,R(stride||DenseGait?-51:-29,0,-side*14));
        }
        linked=true;
    }
}


public sealed partial class UiuWear : Plugin {
    public override string Name => "UiuWear";
    public override string Author => "MotionLab";
    public override string Description => "UIU / MOOT · standalone cosmetic rig";
    public override Version Version => new Version(1,0,0);
#if SL15
    public override Version RequiredApiVersion => new Version(2,0,0);
#else
    public override Version RequiredApiVersion => new Version(1,1,7);
#endif
    internal static UiuWear Live;
    readonly List<Shell> active=new List<Shell>();
    UiuDriver tick;
    bool enabled;
    public override void Enable(){
        if(enabled)return;
        Shell.StreamConfig.Normalize();
        if(!Shell.CanCullObservers)throw new InvalidOperationException("Missing Mirror observer API. UiuWear disabled.");
        StartActions();
        FacilityVisibility.Enable();
        Live=this;enabled=true;
        ServerEvents.WaitingForPlayers+=Clear;
        ServerEvents.RoundRestarted+=Clear;
        var runner=new GameObject("UIU.MOOT.Cosmetics");
        UnityEngine.Object.DontDestroyOnLoad(runner);
        tick=runner.AddComponent<UiuDriver>();
        tick.Owner=this;
    }
    public override void Disable(){
        if(!enabled)return;
        StopActions();
        FacilityVisibility.Disable();
        Live=null;enabled=false;
        if(tick!=null){tick.Owner=null;UnityEngine.Object.Destroy(tick.gameObject);}
        ServerEvents.WaitingForPlayers-=Clear;
        ServerEvents.RoundRestarted-=Clear;
        Clear();
    }
    public static bool EquipKit(Player p,int number){
        if(Live==null||!Live.enabled||p==null||number<0||number>4)return false;
        if(number==0){Live.Off(p);return true;}
        try{return Live.On(p,number)!=null;}catch(ArgumentException){return false;}
    }
    public static int GetKitNumber(Player player) => Live?.GetKit(player)?.Kit ?? 0;
    public static bool IsBound(Player player) => Live?.GetKit(player)?.Bound == true;
    internal Shell GetKit(Player p)=>active.Find(a=>a.player==p&&a.Valid);
    internal Shell On(Player p,int number=2){
        if(p==null||p.IsDestroyed||!p.IsReady||p.IsHost||!p.IsAlive||!(p.RoleBase is IFpcRole)||p.IsSCP)
            throw new ArgumentException("Choose a living human.");
        // Never take over an already hidden model from another wearable.
        if(GetKit(p)==null && p.TryGetEffect<CustomPlayerEffects.Fade>(out var existing) &&
           existing!=null && existing.IsEnabled && existing.Intensity==255)
            throw new ArgumentException("Another cosmetic effect is active.");
        for(int i=active.Count-1;i>=0;i--){
            if(active[i].player!=p)continue;
            if(active[i].Valid && active[i].Kit==number)return active[i];
            Remove(i);
        }
        var suit=new Shell(p,number){Lane=Shell.ChooseLane(active)};
        active.Add(suit);
        FacilityVisibility.MarkDirty();
        if(!p.IsNpc)p.SendHint($"<size=64%><color=#FFCF59>UIU   /   0{number}</color>   ·   正在穿戴迷彩</size>",1.45f);
        return suit;
    }
    internal void Off(Player p){
        for(int i=active.Count-1;i>=0;i--)if(active[i].player==p){
            Remove(i);
            if(p!=null&&!p.IsDestroyed&&p.IsReady&&!p.IsNpc)p.SendHint("<size=64%><color=#FFCF59>UIU</color>   ·   迷彩已卸下</size>",1.25f);
        }
    }
    void Remove(int i){
        var x=active[i]; active.RemoveAt(i);
        try{x.Dispose();}catch(Exception ex){Log.Error(ex.ToString());}
        if(active.Count==0)Shell.ResetGrid();
    }
    internal void Clear(){
        while(active.Count!=0)Remove(active.Count-1);
        buildCredit=0f;lastBuild=0f;
        Shell.ResetGrid();
        FacilityVisibility.Reset();
    }
    internal string LodStatus(){
        var sb=new System.Text.StringBuilder();
        sb.AppendLine($"UIU Wear LOD: suits={active.Count} cull={Shell.CanCullObservers} graphNodes={FacilityVisibility.NodeCount}");
        for(int i=0;i<active.Count;i++){active[i].InspectSummary(sb);sb.AppendLine();}
        return sb.ToString().TrimEnd();
    }
    internal string InspectViewer(Player viewer){
        var sb=new System.Text.StringBuilder();
        sb.AppendLine($"Viewer {viewer.Nickname} (id={viewer.PlayerId}, role={viewer.Role}, zone={viewer.Zone}):");
        for(int i=0;i<active.Count;i++){
            var s=active[i];
            int obs=s.ObserverPartCount(viewer);
            sb.AppendLine($"  kit0{s.Kit}({s.player.Nickname}): observedParts={obs}/{s.Count}");
        }
        return sb.ToString().TrimEnd();
    }
    internal int RepairViewer(Player viewer){
        int n=0;
        for(int i=0;i<active.Count;i++)if(active[i].RepairViewer(viewer))n++;
        return n;
    }
    // One FIFO across the squad. Complete one wearable before the next, so
    // the first player does not wait for all queued objects. Preserve the native
    // model until that player's local rig is ready for an atomic handover.
    float buildCredit,lastBuild;
    int Capacity(float now){
        // Never replay a long frame as a spawn burst. For four simultaneous
        // viewers 104 objects/second leaves room for ordinary game traffic.
        float elapsed=Mathf.Clamp(now-lastBuild,0f,.03334f);
        lastBuild=now;
        buildCredit=Mathf.Min(4f,buildCredit+elapsed*(Shell.TransportHot(now)?68f:104f));
        int request=Mathf.Min(Mathf.FloorToInt(buildCredit),3);
        buildCredit-=request;
        return request;
    }
    internal void Tick(){
            if(!enabled||active.Count==0)return;
            float now=Time.realtimeSinceStartup;
            try{Shell.Begin(active,now);}
            catch(Exception e){Log.Error("[UiuWear.Begin] "+e);}
            Shell publishing=null;
            for(int k=0;k<active.Count;k++){
                if(active[k].Pending==0)continue;
                publishing=active[k];break;
            }
            int allowance=publishing==null?0:Capacity(now);
            for(int i=active.Count-1;i>=0;i--){
                var a=active[i];
                if(!a.Valid){Remove(i);continue;}
                try{a.Update(now,a==publishing?allowance:0);}
                catch(Exception e){Log.Error(e.ToString());Remove(i);}
            }
            try{ObserverScheduler.PumpAll(active,Shell.StreamConfig);}
            catch(Exception e){Log.Error("[UiuWear.Pump] "+e);}
    }
}

public sealed class UiuDriver : MonoBehaviour {
    internal UiuWear Owner;
    void Update()=>Owner?.Tick();
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class UiuWearCommand:ICommand {
    public string Command=>"uiuwear";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>"uiuwear on [player id] [1-4] | off [player id] | status";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response){
        response=Description;
        if(UiuWear.Live==null)return false;
        if(!(sender is CommandSender op)||(!op.FullPermissions&&(op.Permissions&(ulong)PlayerPermissions.PlayersManagement)==0)){
            response="PlayersManagement required.";return false;
        }
        if(args.Count<1||args.Count>3)return false;
        string action=args.Array[args.Offset].ToLowerInvariant();
        if(action=="status" && args.Count==1){response=UiuWear.Live.LodStatus();return true;}
        if(action!="on" && action!="off")return false;
        int kit=action=="on"?1:0;
        if(args.Count==3 && (action=="off" || !int.TryParse(args.Array[args.Offset+2],out kit) || kit<1 || kit>4))return false;
        Player p;
        if(args.Count>=2){
            if(!int.TryParse(args.Array[args.Offset+1],out int id))return false;
            p=Player.Get(id);
        }else p=Player.Get(sender);
        if(p==null||p.IsDestroyed||p.IsHost||p.IsNpc){response="Player not found.";return false;}
        if(!UiuWear.EquipKit(p,kit)){response="Select a living human without conflicting cosmetic effects.";return false;}
        response=kit==0?"UIU removed.":$"UIU 0{kit} queued for {p.PlayerId}.";
        return true;
    }
}
