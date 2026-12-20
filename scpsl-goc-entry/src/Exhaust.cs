using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Light=LabApi.Features.Wrappers.LightSourceToy;

public sealed partial class GocLive {
    readonly Block[] hotCell=new Block[2], blueTail=new Block[2], hotThread=new Block[2];
    readonly Light[] jetLight=new Light[2];
    int flameSample;

    // Distances along the jet are measured aft of the two slotted nozzles.
    static Vector3 Nozzle(int i)=>ship+P(i==0?-2.73f:2.73f,.27f,-4.454f);
    void Ignite(){
        flameSample=-1;
        for(int i=0;i<2;i++){
            var p=Nozzle(i);
            Make(p+P(0,0,-.053f),P(1.365f,.163f,.146f),0xe1ffff);
            Make(p+P(0,0,-.727f),P(1.115f,.151f,2.014f),0x289bdc,default,true);
            Make(p+P(0,0,-.603f),P(.876f,.214f,1.774f),0xe1ffff,default,true);
            for(int s=-1;s<=1;s+=2){
                // Shear layers converge behind the thin amber injector streaks.
                var inward=Quaternion.Euler(0,18*s,0);
                Make(p+P(.431f*s,0,-.643f),P(.27f,.139f,1.578f),0x40ceff,inward,true);
                Make(p+P(.553f*s,.057f,-.242f),P(.077f,.073f,.585f),amber,inward,true);
                // The compression and expansion lines meet on the centreline
                // at 1.16 m and 2.74 m, with a 0.68 m wide waist between.
                Make(p+P(.17f*s,0,-1.555f),P(.078f,.134f,.889f),ice,Quaternion.Euler(0,-23.29f*s,0));
                Make(p+P(.17f*s,0,-2.345f),P(.068f,.102f,.887f),0x40ceff,Quaternion.Euler(0,23.29f*s,0));
            }
            Make(p+P(0,0,-1.974f),P(.39f,.116f,2.078f),0x328fcf,default,true);
            hotCell[i]=Moving(p+P(0,0,-1.95f),P(.231f,.168f,.896f),0xe1ffff,default,true);
            blueTail[i]=Moving(p+P(0,0,-3.28f),P(.163f,.081f,1.78f),0x40ceff,default,true);
            hotThread[i]=Moving(p+P(0,0,-2.84f),P(.069f,.102f,1.16f),ice,default,true);
            jetLight[i]=Lamp(p+P(0,.14f,-.817f),0x6bc6ff,1.35f,2.42f);
        }
    }

    // Only three shapes and one local light per engine need new values.
    // Sample in shot time so slow playback preserves the same pulses.
    void Exhaust(float t,float power){
        int sample=Mathf.FloorToInt(18*t);
        if(sample==flameSample)return;
        flameSample=sample;
        float throttle=Mathf.Clamp01(power);
        for(int i=0;i<2;i++){
            var p=Nozzle(i);
            float phase=sample*(17.3f/18f)+1.34f*i;
            float crest=Mathf.Max(0,Mathf.Sin(phase));
            float beat=crest*crest*crest+.16f*Mathf.Sin(phase*.53f);
            float flow=throttle+.106f*beat;
            hotCell[i].Scale=P(.184f+.092f*flow,.149f+.048f*flow,.707f+.29f*flow+.123f*beat);
            float length=.99f+4.11f*flow;
            blueTail[i].Position=p+P(0,0,-2.394f-.5f*length);
            blueTail[i].Scale=P(.141f+.117f*flow,.057f+.037f*flow,length);
            float thread=.714f+.529f*length+.106f*Mathf.Sin(phase-.82f);
            hotThread[i].Position=p+P(0,0,-2.235f-.5f*thread);
            hotThread[i].Scale=P(.055f+.038f*flow,.079f+.036f*flow,thread);
            jetLight[i].Intensity=.77f+1.22f*flow+.232f*beat;
        }
    }
}
