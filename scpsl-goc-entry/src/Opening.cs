using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    // Seconds after the opening. Preserve the original drop, VO and bridge cues.
    const float SealStart=4.5f,FlyStart=SealStart+6f,CabinStart=FlyStart+17f,Lead=CabinStart+3f;
    const float GateStart=Lead+3.82f;
    const int silver=0xedf7ff;
    static Vector3 table => deck+P(0,29,0);
    // The incoming hull must never be in the outgoing lens, even when the
    // client consumes the spawn batch before its next camera correction.
    static Vector3 seal => ship+P(124,0,-1);
    Block pulse, head, sideRails;
    static float Settle(float t,float a,float b) {
        float v=Mathf.Clamp01((t-a)/(b-a));
        return v*v*v*(10+v*(-15+6*v));
    }
    Block blackout;
    void Curtain(float elapsed){
        if(blackout==null||blackout.IsDestroyed)return;
        float k=Settle(elapsed,-.17f,.023f);
        blackout.Color=new Color(0,0,0,1-k);
        if(elapsed>=0)blackout.Flags=(AdminToys.PrimitiveFlags)0;
    }
    void Brief() {
        Vector3 initial=FullEye(0,out var direction);
        blackout=Make(initial+direction*P(0,0,1.15f),P(11,7,.035f),0x000000,direction);
        chartRoot=Make(table,Vector3.one,navy,moving:true,pivot:true);
        mapCount=0;
        void Tile(float x,float z,float w,float h,float d,int c,float bottom=0) =>
            Make(P(x,bottom+h/2,z),P(w,h,d),c,parent:chartRoot.Transform);
        Tile(0,0,160,.30f,120,0x081b30,-.33f);
        for(int i=-3;i<=3;i++){
            Tile(6*i,0,.055f,.028f,70,0x34597a);
            Tile(0,6*i,100,.028f,.055f,0x34597a);
        }
        Tile(0,-3,2,.26f,23,0x396887);
        Tile(4,-9,30,.22f,1.4f,0x477791);
        Tile(-1,6,33,.24f,1.7f,0x67a5bc);
        Tile(-14,-1,1.5f,.24f,13,0x458799);
        Tile(16,0,1.2f,.24f,18,0x458799);
        Tile(-3,9,10,2.7f,4,0x32799a);
        Tile(11,7,5,1.8f,5,0x56a7bd);
        Tile(-11,5,5,1.25f,7,0x385d8a);
        Tile(-15,-8,5,2.1f,6,0x406583);
        Tile(12,-11,9,1.7f,5,0x284e79);
        Tile(4,-9,4,2.9f,5,0x447990);
        Tile(21,3,5,1.6f,8,0x315c7e);
        Tile(0,0,1.95f,.21f,6.8f,ice,.29f);
        for(int i=-1;i<=1;i+=2){
            Tile(3.4f*i,0,.105f,.08f,6.8f,amber,.55f);
            Tile(0,3.4f*i,6.8f,.08f,.105f,amber,.55f);
        }
        BriefDetails();
        pulse=Moving(table,P(.16f,.08f,1),amber);
        head=Moving(table,P(.42f,.42f,.42f),silver,default,true);
        MapScope(table);
        Lamp(table+P(-6,12,-4),0x92e2ff,465,46);
        Lamp(table+P(11,10,9),0x6194ff,525,38);
        Lamp(table+P(0,5,-1),0xffc484,56,12);
    }
    void Route(float t){
        float k=Ease(t,.91f,3.61f);
        pulse.Position=table+P(0,.78f,-18+9*k);
        pulse.Scale=P(.14f,.07f,.12f+18*k);
        head.Position=table+P(0,.85f,-18+18*k);
        Sweep(table,Mathf.Min(1.85f,t*.57f),true);
    }
    // Layered XY strokes. An ink stroke grows from one anchor, or from its centre.
    // Only the growing tips change. Completed marks never send new transforms.
    LightSourceToy key;
    static readonly Quaternion XY=Quaternion.Euler(90,0,0);
    struct Ink {
        public Block part,driver;
        public Quaternion orientation;
        public int pigment;
        public float previous;
        public Vector3 anchor,delta,size;
        public float start,length;
        public bool ellipse;
        public int layers;
        public float twist,pitch;
    }
    readonly System.Collections.Generic.List<Ink> strokes=new System.Collections.Generic.List<Ink>(256);
    int lastSample;
    static float Grow(float u){
        if(u<=0)return 0;
        if(u>=1)return 1;
        float k=Settle(u,0,.72f);
        return k+.031f*(Settle(u,.45f,.72f)-Settle(u,.72f,1));
    }
    void Insignia(){
        lastSample=-1;
        strokes.Clear();
        // Cover the outgoing view until position and look replication catch up.
        // The shutter sits behind the old relief and far outside the new lens.
        var previous=FullEye(SealStart-.001f,out var oldView);
        Make(previous+oldView*P(0,0,5),P(33,24,.04f),0x020814,oldView);
        Make(seal+P(0,-6,-8.8f),P(42,.03f,42),0x020814);
        SealRig();
        Block group;
        Make(seal+P(0,0,3.6f),P(95,65,.35f),0x020814);
        void Stroke(Vector3 from,Vector3 to,float w,int color,float start,float length,bool round=false,bool center=false,int layers=1,float twist=0,float pitch=0){
            Vector3 d=to-from;
            Vector3 p=(group==null?seal:Vector3.zero)+(center?(from+to)*.5f:from);
            var q=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            strokes.Add(new Ink{driver=group,orientation=round?q*XY:q,pigment=color,anchor=p,delta=center?Vector3.zero:d*.5f,
                size=round?P(d.magnitude,center?.0015f:.003f,w):P(d.magnitude,w,.006f),
                start=start,length=length,ellipse=round,layers=layers,twist=twist,pitch=pitch});
        }
        // One carrier withdraws the instrument graphics before the iris opens.
        sideRails=Make(seal+P(0,.0135f,.33f),P(1.0375f,1.0375f,1),navy,moving:true,pivot:true);
        group=sideRails;
        // A fixed orthographic-looking projection keeps the percentage dial and
        // each row aligned with the game client's bilingual type throughout the shot.
        for(int s=-1;s<=1;s+=2)for(int j=-1;j<=1;j+=2){
            var p=P(s*7.46f,j*3.03f,.02f);
            Stroke(p,p+P(-s*.65f,0,0),.038f,0x67c7f7,.08f,.65f);
            Stroke(p,p+P(0,-j*.53f,0),.038f,0x67c7f7,.08f,.65f);
        }
        for(int j=0;j<5;j++){
            var p=P(-6.52f,1.15f-.732f*j,0);
            float[] begins={0,mapStart,wordStart,bladeStart,TraceEnd};
            Stroke(p,p+P(2.68f,0,0),.035f,0x6de2ff,begins[j],.34f);
        }
        var hub=P(5.17f,-.11f,0);
        for(int n=0;n<2;n++){
            var d=P(1.10f-.045f*n,0,0);
            var a=hub+P(0,0,-.012f*n);
            Stroke(a-d,a+d,d.magnitude*2,n==0?0x83dfff:0x04162c,0,.63f,true,true,3,6f,-.0025f);
        }
        for(int j=0;j<28;j++){
            var q=Quaternion.Euler(0,0,-360f/28*j);
            Stroke(hub+q*P(0,1.19f,0),hub+q*P(0,j%4==0?1.41f:1.298f,0),
                j%4==0?.043f:.028f,j%4==0?0xffc579:0xceefff,.05f+j*(SealLock-.19f)/27,.17f);
        }
        key=Lamp(seal+P(.1f,.45f,-6.65f),0xe3f3ff,165,21);
    }
    void Assemble(float u){
        int step=(int)((u+2f)*30);
        ClockSeal(u);
        if(step==lastSample)return;
        if(u>SealClear){
            float leave=Settle(u,SealClear,5.6f);
            sideRails.Scale=P(1.0375f+4*leave,1.0375f+3*leave,1);
        }

        lastSample=step;
        for(int i=strokes.Count-1;i>=0;i--){
            var item=strokes[i];
            if(u<item.start)continue;
            float x=(u-item.start)/item.length;
            if(item.part!=null && item.previous==1f && x>=1){
                // The last transform must finish interpolating before we stop synchronization.
                if(u>item.start+item.length+.25f){
                    item.part.IsStatic=true;strokes.RemoveAt(i);
                }
                continue;
            }
            float k=Mathf.Max(.002f,Grow(x));
            var d=item.size;
            if(item.part!=null && x<1 && Mathf.Abs(k-item.previous)*d.x<.011f)continue;
            bool sweep=item.delta.sqrMagnitude>0;
            var dim=item.ellipse?P(d.x*k,d.y,d.z*(sweep?Mathf.Sqrt(k):k)):P(d.x*k,d.y*Mathf.Min(1,6*k),d.z);
            var pos=item.anchor+k*item.delta;
            if(item.part==null){
                item.part=Make(pos,dim,item.pigment,item.orientation,moving:true,disk:item.ellipse,parent:item.driver?.Transform);
                // The cylinder's thin Y axis is perpendicular to the screen. Only its
                // X and Z dimensions animate. Siblings keep their exact local offsets.
                for(int layer=1;layer<item.layers;layer++){
                    Make(P(0,layer*item.pitch/d.y,0),Vector3.one,item.pigment,
                        Quaternion.Euler(0,layer*item.twist,0),disk:true,parent:item.part.Transform);
                }
            }else{
                if(sweep)item.part.Position=pos;
                item.part.Scale=dim;
            }
            item.previous=k;strokes[i]=item;
        }
    }
    static Vector3 SealEye(float u)=>seal+P(0,-.36f,-8.80f);
    static int SealPhase(float u)=>u<mapStart?0:u<wordStart?1:u<bladeStart?2:u<TraceEnd?3:u<SealLock?4:u<SealClear?5:6;
    static readonly string[] SealLabels={
        "经纬网   /   GRID","极地图   /   MAP","五项使命   /   MANDATES","星轨绘制   /   TRACE",
        "徽记锁定   /   LOCK","识别完成   /   IDENTIFIED"
    };
}
