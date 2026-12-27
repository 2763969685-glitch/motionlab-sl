using UiuMotion;
using LabApi.Features.Wrappers;
using UnityEngine;

internal sealed partial class Shell {
    internal readonly ActionStateMachine Actions=new ActionStateMachine();
    HeldPropRig props;
    internal bool PropVisible=>props?.Visible==true;
    internal int PropWrites=>props?.Writes??0;
    internal bool GripClock=>props?.GripClock==true;
    internal bool LocalGrip=>props?.LocalGrip==true;
    internal int EventCount {get; private set;}
    internal BonePoseFrame Pose {get; private set;}
    float wakeUntil,prevEval,actionUntil;
    bool awake,usingPose;
    internal bool DisplayHidden=>props==null||props.Hidden;
    ItemType previousItem=ItemType.None;
    internal void Wake(){
        EventCount++;
        wakeUntil=Time.realtimeSinceStartup+.50f;
        awake=true;
    }

    bool Animate(float t,float pitch,float drop,bool stride,Vector3 v){
        var item=player.CurrentItem;
        bool live=Actions.DummyPreset==DummyActionPreset.None;
        if(live){
            var type=item?.Type??ItemType.None;
            if(type!=previousItem || Actions.Disarmed!=player.IsDisarmed){
                previousItem=type;wakeUntil=t+.5f;awake=true;
            }
            Actions.SetEquippedItem(type,item?.Category??ItemCategory.None);
            Actions.SetLiveDisarmed(player.IsDisarmed);
            SyncLiveSpecialItemState(item);
        }
        // Do not switch an empty hand between gait and the equipment
        // solver on every airborne sample. Interaction events still win.
        if(live && previousItem==ItemType.None && !Actions.Disarmed && !Actions.PrecisionAction && (busy||band==2)){
            if(props!=null){props.Dispose();props=null;}
            if(usingPose){awake=true;usingPose=false;}
            prevEval=0;
            return false;
        }
        bool transient=Actions.HasTransient || FlightActive;
        if(transient)wakeUntil=t+.39f;
        bool use=!live || previousItem!=ItemType.None || Actions.Disarmed || t<wakeUntil;
        if(use!=usingPose){awake=true;usingPose=use;}
        if(!use){
            if(props!=null){props.Dispose();props=null;}
            prevEval=0;return false;
        }
        // Idle, held poses can sleep until the next body flush. Keep action timers on real time.
        if(!awake && t-prevEval<(Actions.PrecisionAction?.022f:t<wakeUntil || stride || t<lookUntil ? .043f : .09f))return true;
        float dt=prevEval>0?Mathf.Clamp(t-prevEval,.001f,awake?.024f:.11f):.022f;
        prevEval=t;
        float speed=player.IsNpc?(stride?moveSpeed:0):Mathf.Sqrt(v.x*v.x+v.z*v.z);
        Pose=Actions.Evaluate(dt,speed,v.y,!flying,Mathf.Clamp01(drop/.39f),-pitch,DenseGait,sprint);
        return true;
    }

    void UpperBody(float t, bool poseOn, float pitch, float drop){
        if(!poseOn){
            float trunk=1.4f-Mathf.Clamp(pitch*.22f,-16,10)+drop*19;
            Local(Chest,R(trunk,ShoulderTurn()));
            Local(HeadPivot,R(Mathf.Clamp(-pitch*.86f-1-trunk,-36f,31f)));
            return;
        }
        var q=Pose;
        var turn=q.PelvisEuler+q.TorsoEuler;
        var head=q.HeadEuler;
        // Keep the weapon solver's torso and both grips together. Empty hands
        // counterbalance the leading knee, then open back out for touchdown.
        if(flying && q.ActiveProp==HeldPropKind.None && !Actions.Disarmed){
            float drive=FlightBlend*tuck;
            turn.x+=drive*7f;
            head.x-=drive*5f;
            q.LeftUpperArmEuler.x-=leadSide*drive*22f;
            q.RightUpperArmEuler.x+=leadSide*drive*22f;
        }
        Local(Chest,Quaternion.Euler(turn));
        head.x=Mathf.Clamp(Mathf.DeltaAngle(0,head.x),-36,31);
        head.y=Mathf.Clamp(Mathf.DeltaAngle(0,head.y),-55,55);
        Local(HeadPivot,Quaternion.Euler(head));
        Local(Left,Quaternion.Euler(q.LeftUpperArmEuler));
        Local(Left+1,Quaternion.Euler(q.LeftForearmEuler));
        Local(Right,Quaternion.Euler(q.RightUpperArmEuler));
        Local(Right+1,Quaternion.Euler(q.RightForearmEuler));

        if(props==null && q.ActiveProp==HeldPropKind.None)return;
        props??=new HeldPropRig(player,pivots[Right+1] as WaypointToy,SyncPropViewers);
        // Use the transmitted joint angles, not the smoothed spectator transforms.
        var yaw=sentAngles[Pelvis];
        var thorax=yaw*sentAngles[Chest];
        var shoulder=sentPosition+Vector3.up*.32f+thorax*M(223,179,0);
        var upper=thorax*sentAngles[Right];
        var wrist=upper*sentAngles[Right+1];
        var palm=q.HandPropLocalPos;
        if(palm.y<-.29f)palm.y+=.032f;
        var hand=shoulder+upper*M(0,-287,0)+wrist*palm;
        props.Place(hand,wrist*Quaternion.Euler(q.HandPropLocalEuler),yaw,q,t-actionUntil,wrist,palm,Actions.PrecisionAction);
        actionUntil=t;
    }
    private void SyncLiveSpecialItemState(Item current)
    {
        if (current is RadioItem radio)
        {
            Actions.SetLiveRadioTransmitting(radio.IsTransmitting);
            Actions.SetLiveMicroHidState(MicroHidLiveState.Standby, 0f);
            return;
        }

        Actions.SetLiveRadioTransmitting(false);

        if (current is MicroHIDItem micro)
        {
            MicroHidLiveState state = micro.Phase switch
            {
                InventorySystem.Items.MicroHID.Modules.MicroHidPhase.Firing => MicroHidLiveState.Firing,
                InventorySystem.Items.MicroHID.Modules.MicroHidPhase.WindingUp or
                InventorySystem.Items.MicroHID.Modules.MicroHidPhase.WoundUpSustain => MicroHidLiveState.Charging,
                InventorySystem.Items.MicroHID.Modules.MicroHidPhase.WindingDown => MicroHidLiveState.WindingDown,
                _ => MicroHidLiveState.Standby,
            };
            Actions.SetLiveMicroHidState(state, micro.WindUpProgress);
            return;
        }

        Actions.SetLiveMicroHidState(MicroHidLiveState.Standby, 0f);
    }
}
