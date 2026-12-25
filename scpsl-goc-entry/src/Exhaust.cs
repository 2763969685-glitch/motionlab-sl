using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Light=LabApi.Features.Wrappers.LightSourceToy;
public sealed partial class GocLive {
    readonly Block[] plume=new Block[2], core=new Block[2];
    readonly Light[] jetLight=new Light[2];
    static Vector3 Nozzle(int i)=>ship+P(i==0?-2.73f:2.73f,.27f,-4.454f);
    void Ignite(){
        for(int i=0;i<2;i++){
            var lip=Nozzle(i);
            Make(lip+P(0,0,-.04f),P(1.52f,.248f,.11f),0xe1ffff);
            // One coaxial volume per engine. Concentric, overlapping layers
            // share an origin at the nozzle. Nothing is emitted off axis.
            var h=plume[i]=Make(lip,Vector3.one,navy,moving:true,pivot:true);
            var c=core[i]=Make(Vector3.zero,Vector3.one,navy,moving:true,parent:h.Transform,pivot:true);
            void Skin(Block carrier,float near,float end,float w,float height,int ink) =>
                Make(P(0,0,-.5f*(near+end)),P(w,height,end-near),ink,ball:true,parent:carrier.Transform);
            // Solid axial taper keeps the plume continuous when transparent
            // effects meet the game's opaque sky/fog pass. Only the halo fades.
            Skin(h,-.23f,20.16f,.43f,.32f,0x1975e5);
            Skin(h,-.19f,16.48f,.805f,.48f,0x209de8);
            Skin(h,-.14f,12.23f,1.151f,.653f,0x49b7fd);
            Skin(h,-.26f,9.1f,2.26f,1.16f,0x257ff7);
            Skin(h,-.13f,15.48f,1.64f,.888f,0x209fff);
            Skin(h,-.12f,20.69f,.91f,.561f,0x35bfff);
            Skin(c,-.09f,10.92f,.926f,.526f,0x7fe5ff);
            Skin(c,-.12f,6.78f,1.327f,.608f,0xc6faff);
            Skin(c,-.18f,8.55f,1.285f,.754f,0x87e3fc);
            Skin(c,-.32f,5.97f,1.59f,.837f,0xf6fdff);
            h.MovementSmoothing=63;c.MovementSmoothing=71;
            // Preserve full-rate plume silhouettes. Interpolate the pulse
            // inside each flame and stagger the two reflected lights.
            c.SyncInterval=.054f;
            if(stage==1){
                // Nozzle light is almost occluded while the bay fills the lens.
                // The near flyby retains its original high-frequency pulse.
                h.SyncInterval=.045f;h.MovementSmoothing=62;
                c.SyncInterval=.084f;c.MovementSmoothing=98;
            }
            jetLight[i]=Lamp(lip+P(0,.09f,-1.18f),0x73caff,3.6f,5.4f);
            jetLight[i].SyncInterval=.083f;
        }
    }
    void Exhaust(float t,float power){
        float thrust=Mathf.Clamp01(power);
        float boost=stage==6?Settle(t,3.56f,4.86f)-Settle(t,4.86f,6.64f):0;
        // Synchronous throttle with a small phase offset for the travelling
        // thermal pulse. Sample absolute time so a late tick cannot restart it.
        for(int i=0;i<2;i++){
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
            if(((int)(t*30)+i)%3==0)jetLight[i].Intensity=1.84f+(3.77f+.64f*wave)*thrust;
        }
    }
}
