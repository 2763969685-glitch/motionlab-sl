using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
internal sealed partial class Briefing {
    // Seconds after the opening. Preserve the original drop, VO and bridge cues.
    const float SealStart=4.5f,FlyStart=SealStart+6f,CabinStart=FlyStart+17f,Lead=CabinStart+3f;
    const float GateStart=Lead+3.82f;
    const int silver=0xedf7ff;
    static Vector3 table => deck+P(0,29,0);
    // The incoming hull must never be in the outgoing lens, even when the
    // client consumes the spawn batch before its next camera correction.
    static Vector3 seal => deck+P(128,56,18);
    static float Settle(float t,float a,float b) {
        float v=Mathf.Clamp01((t-a)/(b-a));
        return v*v*v*(10+v*(-15+6*v));
    }
    Block blackout;
    void Reveal(){
        if(blackout!=null&&!blackout.IsDestroyed)
            blackout.Flags=(AdminToys.PrimitiveFlags)0;
    }
    void Brief() {
        Vector3 initial=AccessEye(0,out var direction);
        blackout=Make(initial+direction*P(0,0,1.15f),P(11,7,.035f),0x000000,direction);
        chartRoot=Make(table,Vector3.one,navy,moving:true,pivot:true);
        BuildMap();
        MapScope();
        BuildAccess();
    }
    LightSourceToy key;
    static readonly Quaternion XY=Quaternion.Euler(90,0,0);
    void Insignia(){
        // Cover the outgoing view until position and look replication catch up.
        // The shutter sits behind the old relief and far outside the new lens.
        var previous=FullEye(SealStart-.001f,out var oldView);
        Make(previous+oldView*P(0,0,5),P(33,24,.04f),0x020814,oldView);
        Make(seal+P(0,-6,-8.8f),P(42,.03f,42),0x020814);
        SealRig();
        Make(seal+P(0,0,3.6f),P(95,65,.35f),0x020814);
        key=Lamp(seal+P(.1f,.45f,-6.65f),0xe3f3ff,165,21);
        // Pre-stage the remaining rings, precision lock optics, bevelled star halves,
        // vertex sparks and title elements in exact chronological order via introQueue.
        warming=true;
        try{
            for(int i=1;i<6;i++)PolarLayer(i);
            BuildLockOptics();
            for(int i=0;i<10;i++)ThreadHalf(i/2,i%2);
            BuildVertexSparks();
            PrepareTitle();
        }finally{warming=false;}
    }
    void Assemble(float u){
        ClockSeal(u);
        TypeTitle(u);
    }
    static Vector3 SealEye(float u)=>seal+P(0,-.36f,-8.80f);
    static int SealPhase(float u)=>u<mapStart?0:u<wordStart?1:u<bladeStart?2:u<TraceEnd?3:u<SealLock?4:u<SealClear?5:6;
    static readonly string[] SealLabels={
        "经纬网   /   GRID","极地图   /   MAP","五项使命   /   MANDATES","星轨绘制   /   TRACE",
        "徽记锁定   /   LOCK","识别完成   /   IDENTIFIED"
    };
}
