using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Light=LabApi.Features.Wrappers.LightSourceToy;
public sealed partial class NightWinter {
    readonly Block[] plume=new Block[2], core=new Block[2];
    readonly Light[] jetLight=new Light[2];
    static Vector3 Nozzle(int i)=>ship+P(i==0?-2.73f:2.73f,.27f,-4.454f);
    // Both jets use the same white throat and blue expansion layers. The
    // scout's shorter, round nozzles fit inside the forward camera's path.
    // These layers and their spill light are rigid children of the existing
    // scout pivot, with no additional per-frame position or colour messages.
    void ScoutBurner(Vector3 lip){
        var mount=scout.Transform;
        void Cone(float near,float far,float dia,int ink){
            Make(lip-P(0,0,(near+far)*.5f),P(dia,dia,far-near),ink,ball:true,parent:mount);
        }
        Cone(-.16f,.28f,.823f,0xe1ffff);
        Cone(-.13f,6.79f,.354f,0x209de8);
        Cone(-.15f,5.24f,.51f,0x49b7fd);
        Cone(-.08f,3.67f,.666f,0x87e3fc);
        Cone(-.19f,2.42f,.744f,0xf6fdff);
        Cone(-.15f,4.2f,1.093f,0x257ff7);
        Cone(-.09f,6.84f,.746f,0x209fff);
        var light=Lamp(lip+P(0,.37f,-1.62f),0x75caff,8.6f,5.6f);
        light.Parent=mount;
        light.IsStatic=true;
    }
    void Ignite(){
        for(int i=0;i<2;i++){
            var lip=Nozzle(i)-ship;
            Make(lip+P(0,0,-.04f),P(1.52f,.248f,.11f),0xe1ffff,parent:hullRoot.Transform);
            // One coaxial volume per engine. Concentric, overlapping layers
            // share an origin at the nozzle. Nothing is emitted off axis.
            var h=plume[i]=Make(lip,Vector3.one,navy,moving:true,pivot:true,parent:hullRoot.Transform);
            var c=core[i]=Make(Vector3.zero,Vector3.one,navy,moving:true,parent:h.Transform,pivot:true);
            void Skin(Block carrier,float near,float end,float w,float height,int ink) =>
                Make(P(0,0,-.5f*(near+end)),P(w,height,end-near),ink,ball:true,parent:carrier.Transform);
            // Solid axial taper keeps the plume continuous when transparent
            // effects meet the game's opaque sky/fog pass. Only the halo fades.
            Skin(h,-.19f,16.48f,.805f,.48f,0x209de8);
            Skin(h,-.14f,12.23f,1.151f,.653f,0x49b7fd);
            Skin(h,-.26f,9.1f,2.26f,1.16f,0x257ff7);
            Skin(h,-.13f,15.48f,1.64f,.888f,0x209fff);
            Skin(c,-.12f,6.78f,1.327f,.608f,0xc6faff);
            Skin(c,-.18f,8.55f,1.285f,.754f,0x87e3fc);
            Skin(c,-.32f,5.97f,1.59f,.837f,0xf6fdff);
            h.MovementSmoothing=63;c.MovementSmoothing=71;
            // Preserve full-rate plume silhouettes. Interpolate the pulse
            // inside each flame and stagger the two reflected lights.
            h.SyncInterval=.069f;c.SyncInterval=.166f;
            // The nozzle centre is rigid in hull space. Let the native
            // transform inherit the aircraft motion, and only sync power.
            jetLight[i]=Lamp(lip+P(0,.09f,-1.18f),0x73caff,3.6f,5.4f);
            jetLight[i].Parent=hullRoot.Transform;
            jetLight[i].IsStatic=true;
            jetLight[i].SyncInterval=.12f;
        }
        ConfigureExhaustForShot(stage);
    }
    void ConfigureExhaustForShot(int currentStage){
        for(int i=0;i<2;i++){
            if(plume[i]==null||core[i]==null)continue;
            if(currentStage==1){
                // Bay close-up: keep subtle nozzle pulse without wasting Chase cadence.
                plume[i].SyncInterval=.069f;plume[i].MovementSmoothing=63;
                core[i].SyncInterval=.110f;core[i].MovementSmoothing=98;
            }else{
                plume[i].SyncInterval=.069f;plume[i].MovementSmoothing=63;
                core[i].SyncInterval=.166f;core[i].MovementSmoothing=71;
            }
        }
    }
    void Exhaust(float t,float power){
        float thrust=Mathf.Clamp01(power);
        float boost=stage==6?Settle(t,1.65f,2.84f)-Settle(t,2.84f,4.44f):0;
        // Synchronous throttle with a small phase offset for the travelling
        // thermal pulse. Sample absolute time so a late tick cannot restart it.
        for(int i=0;i<2;i++){
            if(stage==1 && t<6.92f && (tick30+i)%2!=0)continue;
            float phase=10.31f*t+.32f*i;
            float wave=.73f*Mathf.Sin(phase)+.27f*Mathf.Sin(16.24f*t+.52f*i);
            float roll=Mathf.Sin(4.27f*t+.2f*i);
            float length=(.101f+.89f*thrust+.13f*boost)*(1+.084f*wave+.042f*roll);
            // Keep the end of the jets ahead of the chase lens as it closes in.
            if(stage==6)length*=1-.21f*Settle(t,10.39f,12.2f)-.47f*Settle(t,13.32f,15.93f);
            else length*=.73f+.27f*Settle(t,5.42f,6.65f);
            float diameter=.69f+.37f*thrust+.049f*wave+.032f*boost;
            plume[i].Scale=P(diameter,diameter*(1+.052f*roll),length);
            if((((int)(t*30)+i)&1)==0)core[i].Scale=P(.965f+.055f*roll,.99f+.075f*wave,.89f+.185f*Mathf.Sin(phase-.93f)+.11f*thrust);
            if(((int)(t*30)+i)%3==0)jetLight[i].Intensity=2.12f+(5.13f+.64f*wave)*thrust;
        }
    }
}
