using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
internal sealed partial class Briefing {
    Block scanner,reticle;
    LabApi.Features.Wrappers.LightSourceToy cursor,siteBeacon;
    void MapScope(){
        scanner=Make(table,Vector3.one,navy,moving:true,pivot:true);
        reticle=Make(table+P(0,.81f,0),Vector3.one*.001f,navy,moving:true,pivot:true);
        var root=scanner.Transform;
        // Keep the leading edge clear of the raised bridge and plant roofs.
        Make(P(0,1.47f,0),P(.065f,.084f,20),0xffdb72,parent:root);
        Make(P(-.38f,1.438f,0),P(.76f,.025f,20),0xff8d38,parent:root);
        for(int i=0;i<4;i++)
            Make(P(0,.95f+i*.54f,0),P(.026f,.54f,20),0xff7120+i,parent:root);
        for(int s=-1;s<=1;s+=2){
            Make(P(0,1.42f,s*10),P(.052f,2.85f,.042f),0xffb556,parent:root);
            // Tint the yards, keeping their rooflines and beacon poles readable.
            var a=table+P(6.3f*s,.64f,2.66f*s);
            Make(a,P(3.37f,.008f,3.37f),s>0?0xff8d38:0x209fff,disk:true);
            Make(a+P(0,.605f,0),P(.051f,1.4f,.051f),s>0?amber:ice);
            Make(a+P(0,1.31f,0),Vector3.one*.186f,0xf6fdff,ball:true);
        }
        for(int i=0;i<16;i++){
            var a=Quaternion.Euler(0,i*22.5f,0);
            bool mark=i%4==0;
            Make(a*P(0,0,1),P(mark?.25f:.36f,.029f,mark?.071f:.027f),mark?0xf6fdff:amber,a,parent:reticle.Transform);
            if(mark)Make(a*P(0,0,1.12f),P(.03f,.027f,.15f),amber,a,parent:reticle.Transform);
        }
        cursor=Lamp(table,0xff773d,0,10);
        cursor.SyncInterval=.048f;
        Lamp(table+P(-6,12,-4),0xb1dfff,558,46);
        Lamp(table+P(10,10,8),0x93ccff,510,38);
        siteBeacon=Lamp(table+P(6,4,2),0xff6935,0,11);
    }
    static float Sweep(float t){
        float u=Mathf.Clamp01(t/3.42f);
        return .67f*u+.33f*Ease(u,0,1);
    }
    void Route(float t){
        float x=-16.3f+33.4f*Sweep(t);
        if(t<3.66f){
            scanner.Position=table+P(x,0,0);
            scanner.Scale=Vector3.one*Mathf.Max(.001f,1-Settle(t,3.16f,3.45f));
        }
        float reveal=Settle(t,1.53f,1.98f),lockOn=Settle(t,2.42f,3.77f);
        reticle.Scale=Vector3.one*(.001f+reveal*(3.94f-2.08f*lockOn));
        reticle.Rotation=Quaternion.Euler(0,84*lockOn-84,0);
        cursor.Position=table+P(x*(1-Ease(t,2.66f,3.51f)),3.36f,0);
        cursor.Intensity=68*Ease(t,0,.19f)-30*Ease(t,3.22f,3.99f);
    }
}
