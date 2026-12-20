using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    // The leading edge, three trailing bands and a travelling highlight stop at the bridge.
    readonly Block[] sweepLine=new Block[5], targetCorners=new Block[8];
    LabApi.Features.Wrappers.LightSourceToy cursor;
    void MapScope(Vector3 origin){
        int[] ink={0xe1ffff,0x40ceff,0x319ad1,0x236491,0x17496c};
        for(int i=0;i<5;i++)sweepLine[i]=Moving(origin,P(.004f,.004f,.004f),ink[i]);
        for(int i=0;i<8;i++)targetCorners[i]=Moving(origin,P(.002f,.002f,.002f),i%2==0?amber:0xffdda5);
        cursor=Lamp(origin+P(0,3,0),0x51dfff,0,9);
    }
    void Sweep(Vector3 o,float u,bool near){
        float v=Ease(u,0,near?1.32f:1.85f);
        float lockOn=Settle(u,near?.96f:1.56f,near?1.68f:2.54f);
        float f=Ease(u,0,.21f)*(1-Settle(u,near?1.18f:1.69f,near?1.63f:2.26f));
        float z=(near?-13:-22)*(1-v),w=(near?17:31)*(1-.68f*lockOn);
        for(int i=0;i<5;i++){
            float delay=i==0?0:.054f+.118f*(i-1);
            sweepLine[i].Position=o+P(0,1.34f-i*.008f,z-delay);
            sweepLine[i].Scale=P(.006f+w*f,.008f+.044f*f,.005f+(i==0?.077f:.103f)*f);
        }
        cursor.Position=o+P(0,3.7f,z);
        cursor.Intensity=42*f+lockOn*(13+7*Mathf.Sin(6*u));
        float factor=1-.16f*lockOn;
        for(int j=0;j<4;j++){
            float x=(j%2==0?1:-1),sign=j<2?1:-1;
            float r=(near?3.36f:4.02f)*factor+.11f*Mathf.Sin(6*u)*lockOn;
            var p=o+P(x*r,1.285f,sign*r);
            float len=.02f+1.04f*lockOn;
            targetCorners[j*2].Position=p-P(x*len*.5f,0,0);
            targetCorners[j*2+1].Position=p-P(0,0,sign*len*.5f);
            targetCorners[j*2].Scale=P(len,.076f,.13f);
            targetCorners[j*2+1].Scale=P(.13f,.076f,len);
        }
    }

    // Shutter geometry lives in the viewer's coordinate frame only around each cut.
    // The solid centre hides the instant when the miniature is replaced by the real deck.
    readonly Block[] shutter=new Block[6];
    int shutterStage=-1;
    void Aperture(float t){
        float edge=t<10.7f?9.15f:12.4f;
        float d=t-edge;
        if(d<-.54f || d>.64f)return;
        var cam=Eye(t,out var q);
        bool create=shutterStage!=stage || shutter[0]==null || shutter[0].IsDestroyed;
        shutterStage=stage;
        float closed=Settle(d,-.49f,-.068f)-Settle(d,.085f,.61f);
        bool lateral=edge>10;
        float gap=(lateral?5.05f:3.27f)*(1-closed)-.11f;
        for(int i=0;i<6;i++){
            int k=i%3,s=i<3?-1:1;
            float length=k==0?7:k==1?.104f:.019f;
            float y=s*(gap+.5f*length+(k==0?0:k==1?.027f:0));
            var pos=cam+q*P(lateral?y:0,lateral?0:y,3.2f-.03f*k);
            var dim=d>.575f?P(.001f,.001f,.001f):lateral?P(length,10,.013f):P(16,length,.013f);
            if(create){
                shutter[i]=Moving(pos,dim,k==0?0x020b15:k==1?0x176087:0x81e5ff,q);
                shutter[i].MovementSmoothing=0;
            }else{
                shutter[i].Position=pos;
                shutter[i].Rotation=q;
                shutter[i].Scale=dim;
            }
        }
    }
}
