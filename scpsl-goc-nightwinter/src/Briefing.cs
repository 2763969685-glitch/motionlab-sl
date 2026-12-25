using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using UnityEngine;
// Only the reference project's survey, animated seal and ingress are retained.
// No second Plugin, round handler, position writer or copy of the old soundtrack.
internal sealed partial class Briefing {
    // Editorial cut in reference time. The rest of the authored curves stay intact.
    const float Cut=10f,Omit=6f,WarmCut=Cut;
    internal const float Duration=21.50f;
    // Keep the reveal on the 145 bpm downbeat, 28 beats earlier than before.
    internal const float Pursuit=Duration-28*60f/145f;
    internal const float Resume=Duration+9.987f;
    internal const float PlotAt=Pursuit+9.987f;
    internal void CloseSeal(){
        if(items.Count!=0){outgoing.AddRange(items);items.Clear();}
        if(outgoing.Count>0)DrainSeal(4);
    }
    const float WalkIn=17.50f;
    internal static Vector3 Runway=>ship;
    readonly List<PrimitiveObjectToy> skin;
    readonly Action<float,float> thrust;
    static Vector3 HatchEye=>ship+P(0,-.21f,-8.42f);
    static Vector3 map=>deck+P(0,22,0);
    static float Ease(float t,float a,float b){
        float x=Mathf.Clamp01((t-a)/(b-a));return x*x*(3-2*x);
    }
    readonly Action<string> Note;
    readonly Action<AdminToy> spawnToy;
    readonly Func<bool> isEmergencyBriefing;
    readonly int viewers;
    readonly Queue<AdminToy> introQueue=new Queue<AdminToy>(320);
    bool warming;
    int stage=-1,lastFx=-1,lastDispatch=-2,lastLabel=-1,deferred;
    float previous=-1,nextHint=-1,lastSent=-2,pressure;
    string lastMsg;
    internal static Vector3 FirstEye=>AccessEye(0,out _);
    internal int Remaining=>introQueue.Count;
    internal int Live=>LiveCount;
    internal Briefing(int count,Action<string> note,List<PrimitiveObjectToy> skin,Action<float,float> thrust,Action<AdminToy> spawnToy=null,Func<bool> isEmergencyBriefing=null){
        this.skin=skin;this.thrust=thrust;this.spawnToy=spawnToy;this.isEmergencyBriefing=isEmergencyBriefing;viewers=count;Note=note;
    }
    internal void Prepare(){
        buildingCabin=true;
        try{Cabin();}finally{buildingCabin=false;}
        Note("Interior staged count="+interior.Count);
        warming=true;
        try{Timeline(0);}finally{warming=false;}
    }
    internal void Flush(int count=4){
        for(int i=0;i<count&&introQueue.Count>0;i++)Register(introQueue.Dequeue());
    }
    internal int Service(float t){
        // Coalesce spawns with the existing camera delivery. Count the
        // work actually emitted and lend the balance to the aircraft queue.
        int before=loaded, cabin=onboard, spent=0;
        int rootsBefore=introQueue.Count;
        if(t<SealStart)Prefetch(t,pressure,t>=nextHint,ref deferred);
        if(stage==4 && (introQueue.Count!=rootsBefore||introQueue.Count>0))spent=4;
        if(stage==5 && t>=8.35f && standby.Count==0)WarmProjection();
        if(stage==5 && introQueue.Count>0){
            // Deliver rings first, then lock optics, star halves, vertex sparks & title evenly ahead of cues.
            int n=standby.Count>0?(t<9.42f?2:4):t<SealStart+1.30f?3:4;
            while(n-->0 && introQueue.Count>0){Register(introQueue.Dequeue());spent++;}
        }
        StageCabin(t,0);
        spent+=loaded-before+onboard-cabin;
        return Math.Max(0,6-spent);
    }
    internal Vector3 Step(float raw,out Quaternion q,out string msg){
        // V7 [16,20) has no samples here. The surviving tail shot starts
        // at its own cut. Camera-only cabin coordinates never cross the doors.
        if(raw>=Cut)StageCabin(raw,9.987f);
        if(raw>=WalkIn)return Inside(raw-WalkIn,out q,out msg);
        float t=Mathf.Max(0,raw)+(raw>=Cut?Omit:0)+(raw>=16?4:0);
        var eye=FullEye(t,out q);
        msg=null;
        if(raw<0)return eye;
        bool seal=t>=SealStart&&t<FlyStart;
        int label=seal?SealPhase(t-SealStart):t<SealStart?-2:-3;
        int key=DispatchKey(t);
        if(label!=lastLabel||t>=nextHint||key!=lastDispatch){
            var text=Readout(t);
            if(text!=lastMsg||t-lastSent>3.4f){msg=lastMsg=text;lastSent=t;}
            nextHint=t+(seal?1.68f:t<SealStart?.68f:2.06f);
            lastDispatch=key;lastLabel=label;
        }
        // Use wall time, not the six-second edit, to detect a slow frame.
        float stress=previous<0?0:Mathf.InverseLerp(.042f,.073f,raw-previous);
        previous=raw;pressure=Mathf.Lerp(pressure,stress,stress>pressure?.53f:.084f);
        Timeline(t);
        if((raw>=Cut+.18f||seal)&&outgoing.Count>0)DrainSeal(4);
        return eye;
    }
    internal bool RetireOffscreen(){
        // Keep parents until all their children have been despawned.
        for(int n=0;n<5;n++){
            if(items.Count>0){
                int i=items.Count-1;var x=items[i];items.RemoveAt(i);
                if(x!=null&&!x.IsDestroyed)x.Destroy();
            }else if(reliefBase.Count>0){
                int i=reliefBase.Count-1;var x=reliefBase[i];reliefBase.RemoveAt(i);
                if(x!=null&&!x.IsDestroyed)x.Destroy();
            }else if(interior.Count>0){
                RetireCabinPart();
            }else return true;
        }
        return false;
    }
    internal void Dispose(){
        items.AddRange(accessParts);accessParts.Clear();
        items.AddRange(standby);standby.Clear();
        while(interior.Count>0)RetireCabinPart();
        DrainSeal(outgoing.Count);ClearSet();DiscardPlan();DropParked();introQueue.Clear();
        Note($"INTRO complete created={created} peak={peak} live={LiveCount} deferred={deferred}");
    }
}
