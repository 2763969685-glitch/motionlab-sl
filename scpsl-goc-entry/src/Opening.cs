using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    const float Lead=28f;
    const int silver=0xedf7ff;
    static Vector3 table => deck+P(0,29,0);
    static Vector3 seal => ship+P(0,0,-1);
    Block pulse, head;
    static float Settle(float t,float a,float b) {
        float v=Mathf.Clamp01((t-a)/(b-a));
        return v*v*v*(10+v*(-15+6*v));
    }
    void Brief() {
        void Tile(float x,float z,float w,float h,float d,int c,float bottom=0) =>
            Make(table+P(x,bottom+h/2,z),P(w,h,d),c);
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
        float k=Ease(t,0,1.58f);
        pulse.Position=table+P(0,.78f,-18+9*k);
        pulse.Scale=P(.14f,.07f,.12f+18*k);
        head.Position=table+P(0,.85f,-18+18*k);
        Sweep(table,t,true);
    }
    // Layered XY strokes. An ink stroke grows from one anchor, or from its centre.
    // Only the growing tips change. Completed marks never send new transforms.
    LightSourceToy key;
    static readonly Quaternion XY=Quaternion.Euler(90,0,0);
    struct Ink {
        public Block part;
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
        Make(seal+P(0,0,3.6f),P(95,65,.35f),0x020814);
        void Stroke(Vector3 from,Vector3 to,float w,int color,float start,float length,bool round=false,bool center=false,int layers=1,float twist=0,float pitch=0){
            Vector3 d=to-from;
            Vector3 p=seal+(center?(from+to)*.5f:from);
            var q=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            strokes.Add(new Ink{orientation=round?q*XY:q,pigment=color,anchor=p,delta=center?Vector3.zero:d*.5f,
                size=round?P(d.magnitude,center?.0015f:.003f,w):P(d.magnitude,w,.006f),
                start=start,length=length,ellipse=round,layers=layers,twist=twist,pitch=pitch});
        }
        void Disk(float r,int color,float z,float start,float duration){
            Vector3 d=P(r,0,0),p=P(0,0,z);
            Stroke(p-d,p+d,2*r,color,start,duration,true,true,4,4.5f,-.004f);
        }
        // Four interleaved cylinder caps per colour reduce silhouette faceting.
        Disk(3.28f,0xecf9ff,.13f,0,.82f);
        Disk(3.165f,0x0b3059,.11f,0,.82f);
        Disk(3.005f,0x65c2ef,.09f,.082f,.78f);
        Disk(2.958f,0x0b437d,.07f,.082f,.78f);
        // Polar graticule, simplified continents and interlaced bands.
        // Adapted from Aelanna, GOC-Logo-v4, SCP Wiki (CC BY-SA 3.0).
        // https://scp-wiki.wikidot.com/goc-hub-page
        const int sea=0x093967,edge=0x87c5e8;
        for(int j=0;j<4;j++){
            float z=.049f-.024f*j, r=1.711f-.341f*j;
            for(int layer=0;layer<2;layer++){
                var d=P(r-layer*(j==0?.057f:.033f),0,0);
                var p=P(0,0,z-layer*.012f);
                Stroke(p-d,p+d,d.magnitude*2,layer==0?edge:sea,.51f+j*.063f,.72f,true,true,
                       j==0?4:3,j==0?4.5f:6f,-.0022f);
            }
        }
        for(int i=0;i<4;i++){
            Vector3 v=Quaternion.Euler(0,0,45*i)*P(1.665f,0,0);
            var origin=P(0,0,-.047f);
            Stroke(origin-v,origin+v,.036f,edge,.68f+.064f*i,.57f,false,true);
        }
        int shapeIndex=0;
        void Land(float x,float y,float w,float h,float rot){
            Vector3 c=P(x,y,-.052f-shapeIndex*.00052f);
            var d=Quaternion.Euler(0,0,rot)*P(w*.5f,0,0);
            Stroke(c-d,c+d,h,0x538fc3,.76f+.008f*shapeIndex,.58f,true,true);
            shapeIndex++;
        }
        // North polar projection, Natural Earth 1:110m, generated by polar.py.
            Land(0.4697f,0.0000f,2.0909f,0.5758f,-120);
            Land(0.4697f,-0.9697f,0.5758f,0.6364f,-165);
            Land(-1.0152f,-0.6061f,0.5455f,0.6061f,-150);
            Land(-0.5152f,0.1061f,0.6667f,0.4546f,-165);
            Land(0.8030f,1.0606f,0.4546f,0.2424f,-45);
            Land(0.5758f,-0.5303f,0.8485f,0.2121f,-90);
            Land(0.1667f,0.2121f,0.7273f,0.1818f,-15);
            Land(-1.4091f,-0.5000f,0.3636f,0.2121f,-15);
            Land(1.1364f,0.6818f,0.4243f,0.1515f,-60);
            Land(-0.1667f,0.0152f,0.5152f,0.1212f,-75);
            Land(-0.1818f,-0.8182f,0.1818f,0.1515f,-75);
            Land(0.1364f,-0.9243f,0.4243f,0.1212f,-15);
            Land(0.7879f,-0.1818f,0.2424f,0.1212f,0);
            Land(-0.3788f,-0.1667f,0.2121f,0.1515f,-135);
            Land(-0.7273f,-0.8485f,0.2424f,0.1212f,-15);
            Land(-1.0303f,-0.2273f,0.1818f,0.1515f,0);
            Land(-0.8940f,-0.2727f,0.1818f,0.0909f,-60);
            Land(0.8940f,-0.8485f,0.1818f,0.0909f,-90);
            Land(-0.8333f,-0.9091f,0.1515f,0.0909f,-15);
            Land(0.6667f,0.8637f,0.2121f,0.0606f,-45);
            Land(0.9849f,0.2121f,0.2121f,0.0606f,-135);
            Land(-0.1061f,-0.9243f,0.2121f,0.0909f,-15);
            Land(0.6970f,-0.2576f,0.3333f,0.0606f,-150);
            Land(-0.2424f,-0.0909f,0.3333f,0.0909f,-75);
            Land(0.2879f,0.3485f,0.2121f,0.0606f,-120);
            Land(-0.8637f,-0.0758f,0.2121f,0.0606f,-120);
            Land(-0.1364f,0.1970f,0.3030f,0.0606f,-150);
            Land(0.2576f,1.5000f,0.1515f,0.0303f,0);
            Land(-0.5000f,-0.1515f,0.3030f,0.0606f,-15);
            Land(0.7121f,0.9243f,0.3030f,0.0303f,-105);
            Land(0.1212f,1.4546f,0.1212f,0.0606f,-165);
            Land(0.4243f,-0.6212f,0.3030f,0.0606f,-90);
            Land(-1.3182f,-0.6364f,0.3030f,0.0606f,-30);
            Land(-0.1364f,-0.6970f,0.3030f,0.0606f,-135);
            Land(-0.7727f,-0.2121f,0.1515f,0.0303f,-75);
            Land(0.1364f,0.3636f,0.1212f,0.0303f,-135);
        // Each pair of leaves opens at a fresh node of the two stems.
        for(int s=-1;s<=1;s+=2){
            Vector3 ArcPoint(float degrees){
                float a=degrees*Mathf.Deg2Rad;
                return P(s*2.514f*Mathf.Cos(a),2.514f*Mathf.Sin(a),-.064f);
            }
            for(int n=0;n<9;n++){
                float a=-75+14.96f*n,start=1.36f+.122f*n;
                if(n==0){
                    Stroke(P(-.37f*s,-2.72f,-.064f),P(.071f*s,-2.50f,-.064f),.048f,silver,1.19f,.33f);
                    Stroke(P(.071f*s,-2.50f,-.064f),ArcPoint(a-14.62f),.047f,silver,1.33f,.15f);
                }
                Vector3 point=ArcPoint(a);
                Stroke(ArcPoint(a-14.62f),point,.051f,silver,start,.2f);
                for(int j=-1;j<=1;j+=2){
                    float b=(a+90+j*31)*Mathf.Deg2Rad;
                    float len=n==8?.411f:.559f;
                    Vector3 leaf=point+P(0,0,-.012f);
                    Stroke(leaf,leaf+P(s*len*Mathf.Cos(b),len*Mathf.Sin(b),0),.162f,silver,start+.065f,.371f,true);
                }
            }
        }
        // Edges weave over at 1/phi² and under at 1/phi. Each crossing is
        // bounded by two narrow navy gutters, leaving the map visible in the centre.
        Vector3 Tip(int n){
            float a=144*n*Mathf.Deg2Rad;
            return P(1.996f*Mathf.Sin(a),1.996f*Mathf.Cos(a),0);
        }
        for(int i=0;i<5;i++){
            Vector3 a=Tip(i),b=Tip(i+1),e=(b-a).normalized;
            float t=2.574f+.244f*i;
            const int ink=0x05274b;
            var z=P(0,0,-.102f);
            Stroke(a+z,b+z,.296f,ink,t,.37f);
            z=P(0,0,-.114f);
            Stroke(a+z,b+z,.188f,silver,t,.37f);
            var corner=a+P(0,0,-.12f);
            Stroke(corner-P(.094f,0,0),corner+P(.094f,0,0),.188f,silver,t,.162f,true,true);
            Vector3 c=Vector3.Lerp(a,b,.381966f)+P(0,0,-.134f);
            Stroke(c-e*.239f,c+e*.239f,.302f,ink,t+.105f,.119f);
            c+=P(0,0,-.013f);
            Stroke(c-e*.245f,c+e*.245f,.189f,silver,t+.105f,.119f);
        }
        for(int i=0;i<20;i++){
            var q=Quaternion.Euler(0,0,i*18);
            Stroke(q*P(0,3.445f,.03f),q*P(0,i%5==0?3.618f:3.517f,.03f),i%5==0?.036f:.022f,
                i%5==0?0xe2f5ff:0x5a9bc4,1.20f+i*.166f,.225f);
        }
        // A fixed orthographic-looking projection keeps the percentage dial and
        // each row aligned with the game client's bilingual type throughout the shot.
        for(int s=-1;s<=1;s+=2)for(int j=-1;j<=1;j+=2){
            var p=P(s*7.46f,j*3.03f,.02f);
            Stroke(p,p+P(-s*.65f,0,0),.038f,0x67c7f7,.08f,.65f);
            Stroke(p,p+P(0,-j*.53f,0),.038f,0x67c7f7,.08f,.65f);
        }
        for(int j=0;j<5;j++){
            var p=P(-6.52f,1.15f-.732f*j,0);
            float[] begins={0,.64f,1.47f,2.58f,3.86f};
            Stroke(p,p+P(2.68f,0,0),.035f,0x6de2ff,begins[j],.78f);
        }
        var hub=P(5.17f,-.11f,0);
        for(int n=0;n<2;n++){
            var d=P(1.10f-.045f*n,0,0);
            var a=hub+P(0,0,-.012f*n);
            Stroke(a-d,a+d,d.magnitude*2,n==0?0x83dfff:0x04162c,0,.63f,true,true,3,6f,-.0025f);
        }
        for(int j=0;j<40;j++){
            var q=Quaternion.Euler(0,0,-9*j);
            Stroke(hub+q*P(0,1.19f,0),hub+q*P(0,j%5==0?1.41f:1.298f,0),
                j%5==0?.043f:.028f,j%5==0?0xffc579:0xceefff,.05f+j*.109f,.23f);
        }
        key=Lamp(seal+P(.1f,.45f,-6.65f),0xe3f3ff,165,21);
    }
    void Assemble(float u){
        u*=1.33f;
        int step=(int)(u*22.55f);
        if(step==lastSample || (strokes.Count==0 && lastSample>=110))return;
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
                item.part=Make(pos,dim,item.pigment,item.orientation,moving:true,disk:item.ellipse);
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
        if(u>=3.88f)key.Intensity=165+52*(Settle(u,3.88f,4.18f)-Settle(u,4.18f,4.83f));
    }
    static Vector3 SealEye(float u)=>seal+P(0,-.36f,-8.80f);
    static int SealPhase(float u)=>u<.48f?0:u<1.11f?1:u<1.94f?2:u<2.90f?3:u<3.40f?4:u<4.94f?5:u<7.65f?6:u<9.91f?7:8;
    static readonly string[] SealLabels={
        "外环   /   RIM","经纬网   /   GRID","双枝   /   WREATH","五角星   /   STAR",
        "交织   /   WEAVE","识别完成   /   IDENTIFIED"
    };
}
