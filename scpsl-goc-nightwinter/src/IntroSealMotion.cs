using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
internal sealed partial class Briefing {
    // The five point locations, crossings and polar projection follow the supplied GOC art.
    // Pixel positions use a common perspective plane, even for the raised ink.
    const float px=.01627f;
    const int porcelain=0xfff9f5, deep=0x013b92, ocean=0x4089f9;
    Block crest,atlas,starBand,legend,lockWave,innerDial,lockPulse,scanBeam,relief;
    readonly Block[] bands=new Block[10],words=new Block[5],rings=new Block[6],sparks=new Block[5];
    Block Driver(Vector3 origin,Transform parent=null){
        var pivot=Make(origin,P(.001f,.001f,1),navy,moving:true,parent:parent,pivot:true);
        // Only current motion carriers need a fast channel. Freeze the
        // completed ones and leave their drawing children entirely static.
        // LabAPI writes (256 - MovementSmoothing) as the client rate: 96 -> rate 160
        // (snappy on 145 BPM hits while smoother at 120 Hz).
        pivot.SyncInterval=.033f;pivot.MovementSmoothing=96;
        return pivot;
    }
    static Quaternion Spin(float a)=>Quaternion.Euler(0,0,a);
    static void PlaceLayer(Block node,float scale,float degrees){
        scale=Mathf.Max(.001f,scale);
        node.Scale=P(scale,scale,1);node.Rotation=Spin(degrees);
    }
    static void Hold(Block node,bool rest){if(node.IsStatic!=rest)node.IsStatic=rest;}
    void Mark(Block h,float x,float y,float z,float width,float height,float a,int ink,bool round=false){
        float m=px*(1+z/8.8f);
        var size=round?P(width*m,.0013f,height*m):P(width*m,height*m,.002f);
        var p=P(x*m,y*m+.36f*z/8.8f,z);
        var q=round?Spin(a)*XY:Spin(a);
        if(planning && target==5){
            int id=h==relief?0:1+System.Array.IndexOf(words,h);
            if(id==0 && h!=relief)throw new System.InvalidOperationException("Unknown emblem layer");
            cells[id].Add(plan.Count);
            Scenery(p,size,ink,q,disk:round);
        }else Make(p,size,ink,q,disk:round,parent:h.Transform);
    }
    void Plate(Block h,float r,float z,int ink,int n){
        // Interleave cylinder caps to keep the thin white and blue rings razor-round (80 facets at n=4).
        for(int k=0;k<n;k++){
            float depth=z-.002f*k,diameter=2*r*px*(1+depth/8.8f);
            Make(P(0,.36f*depth/8.8f,depth),P(diameter,.0013f,diameter),ink,
                XY*Quaternion.Euler(0,18f*k/n,0),disk:true,parent:h.Transform);
        }
    }
    void SealParents(){
        System.Array.Clear(bands,0,bands.Length);System.Array.Clear(words,0,5);
        System.Array.Clear(rings,0,6);System.Array.Clear(sparks,0,5);
        crest=Driver(seal);
        atlas=Driver(Vector3.zero,crest.Transform);
        legend=Driver(Vector3.zero,crest.Transform);
        relief=null;pen=shine=null;
        lockWave=innerDial=lockPulse=scanBeam=null;
        sealLogged=pulseCleared=false;
        System.Array.Clear(sparkActive,0,5);
    }
    void PlanSeal(){
        // The map and five arcs stay folded under the same carriers that will
        // animate them. Their static children are sent only once, off camera.
        SealParents();
        PolarLand();
        roots[0]=relief;
        for(int i=0;i<5;i++){
            Inscribe(i);
            roots[i+1]=words[i];
        }
    }
    void SealRig(){
        if(skipShapes==0)SealParents();
        else skipShapes=0;
        starBand=Driver(Vector3.zero,crest.Transform);
        // Immediate optical sweep ready at u=0.22s as the concentric polar rings unfurl.
        BuildScanBeam();
        PolarLayer(0);
    }
    void BuildScanBeam(){
        scanBeam=Driver(Vector3.zero,atlas.Transform);
        scanBeam.MovementSmoothing=180; // rate 76 -> silky continuous 360-deg sweep
        Mark(scanBeam,0,79,-.028f,3.2f,158f,0,0xe1ffff);
        var p6=Spin(6)*P(0,78,0);
        Mark(scanBeam,p6.x,p6.y,-.024f,13f,156f,6,0x7fe5ff);
        var p15=Spin(15)*P(0,77,0);
        Mark(scanBeam,p15.x,p15.y,-.020f,26f,154f,15,0x209fff);
        Mark(scanBeam,0,0,-.032f,11f,11f,45,0xe1ffff);
    }
    void BuildLockOptics(){
        // Layer 1: Precision 45-element outer compass telemetry dial (1 moving pivot, 45 static children).
        lockWave=Driver(seal+P(0,.009f,.22f));
        lockWave.MovementSmoothing=180; // rate 76 -> silky continuous rotation
        for(int i=0;i<5;i++){
            var a0=Spin(72*i);
            // Cardinal primary ice-cyan spike + warm gold inner vernier pip
            Make(a0*P(0,1f-.058f*.5f,0),P(.014f,.058f,.002f),0x87e3fc,a0,parent:lockWave.Transform);
            Make(a0*P(0,.935f,0),P(.009f,.024f,.002f),0xffdb72,a0,parent:lockWave.Transform);
            // Subtle perimeter blueprint chord linking adjacent cardinal sectors
            var chordA=Spin(72*i+36f);
            Make(chordA*P(0,1.008f,0),P(.56f,.0045f,.002f),0x209de8,chordA,parent:lockWave.Transform);
            // 6 fine 3-tier graduated vernier ticks per sector
            for(int j=-3;j<=3;j++){
                if(j==0)continue;
                var a=Spin(72*i+3.95f*j);
                int aj=Mathf.Abs(j);
                float h=aj==1?.032f:aj==2?.023f:.016f;
                int ink=aj==1?0x49b7fd:aj==2?0x397aa2:0x257ff7;
                Make(a*P(0,1f-h*.5f,0),P(aj==1?.0085f:.0065f,h,.002f),ink,a,parent:lockWave.Transform);
            }
        }
        // Layer 2: Counter-rotating 5-point targeting pincers that converge & clamp onto star tips at SealLock.
        innerDial=Driver(Vector3.zero,crest.Transform);
        innerDial.MovementSmoothing=180;
        for(int i=0;i<5;i++){
            float ang=Direction(Point(i))-90f;
            var q=Spin(ang);
            var cap=q*P(0,217f,0);
            Mark(innerDial,cap.x,cap.y,.168f,24f,3.6f,ang,0x72e9ff);
            var left=q*P(-11f,210f,0);
            Mark(innerDial,left.x,left.y,.168f,3.2f,13.5f,ang-14f,0x49b7fd);
            var right=q*P(11f,210f,0);
            Mark(innerDial,right.x,right.y,.168f,3.2f,13.5f,ang+14f,0x49b7fd);
            var pip=q*P(0,204f,0);
            Mark(innerDial,pip.x,pip.y,.164f,7.5f,7.5f,ang+45f,0xffdb72);
        }
        // Layer 3: Hollow holographic shockwave ring + 5 radial lock needles firing on the SealLock downbeat.
        lockPulse=Driver(Vector3.zero,crest.Transform);
        lockPulse.MovementSmoothing=164;
        for(int i=0;i<20;i++){
            float ang=18f*i;
            var pos=Spin(ang)*P(0,186f,0);
            Mark(lockPulse,pos.x,pos.y,.185f,60f,3.6f,ang,(i&1)==0?0xc6faff:0x7fe5ff);
        }
        for(int i=0;i<5;i++){
            float ang=Direction(Point(i))-90f;
            var pos=Spin(ang)*P(0,214f,0);
            Mark(lockPulse,pos.x,pos.y,.182f,3.2f,36f,ang,0xe1ffff);
        }
    }
    void BuildVertexSparks(){
        const float z=-.165f;
        float m=px*(1+z/8.8f);
        for(int i=0;i<5;i++){
            var tip=Point(i);
            var sp=sparks[i]=Driver(P(tip.x*m,tip.y*m+.36f*z/8.8f,z),starBand.Transform);
            sp.MovementSmoothing=112;
            Make(Vector3.zero,P(12.5f*m,12.5f*m,.002f),0xffdb72,Spin(45),parent:sp.Transform);
            Make(P(0,0,-.003f),P(34f*m,2.6f*m,.002f),0xe1ffff,Quaternion.identity,parent:sp.Transform);
            Make(P(0,0,-.005f),P(2.6f*m,34f*m,.002f),0xe1ffff,Quaternion.identity,parent:sp.Transform);
        }
    }
    static readonly float[] parallels={168.6f,165,131.35f,101.6f,72.55f,38.55f};
    void PolarLayer(int i){
        var node=rings[i]=Driver(Vector3.zero,atlas.Transform);
        float z=.139f-.021f*i;
        var r=parallels[i];
        if(i==0){
            // Backlit ice-cobalt edge rim behind the outer porcelain plate for crisp separation.
            Plate(node,r+5.0f,.154f,0x49b7fd,4);
            Plate(node,r,z,porcelain,4);
            return;
        }
        Plate(node,r,z,ocean,i<3?4:2);
        Plate(node,r-(i==1?8.85f:5.3f),z-.009f,porcelain,i<3?4:2);
    }
    void PolarLand(){
        relief=Driver(Vector3.zero,atlas.Transform);
        for(int j=0;j<4;j++)Mark(relief,0,0,.008f,318,4.91f,45*j,ocean);
        // Ocean under the polar islands cuts the meridians at the innermost parallel.
        Mark(relief,0,0,.004f,67.5f,67.5f,0,porcelain,true);
        for(int k=0;k<coast.Length;k+=5)
            Mark(relief,coast[k],coast[k+1],-.001f-.00015f*k,coast[k+2],coast[k+3],coast[k+4],ocean,true);
    }
    // All letters in a mandate rotate on a single axis with their white backing.
    static readonly float[] startAngle={-24.6f,-27,-21.9f,-17.5f,-30.1f};
    static readonly float[] endAngle={24.5f,27.4f,21.75f,22.5f,28.7f};
    void Inscribe(int i){
        var h=words[i]=Driver(Vector3.zero,legend.Transform);
        float step=(endAngle[i]-startAngle[i])/6;
        for(int n=0;n<6;n++){
            float a=startAngle[i]-72*i+step*(n+.5f);
            var p=Spin(a)*P(0,-171,0);
            Mark(h,p.x,p.y,.016f,362*Mathf.Tan(.5f*step*Mathf.Deg2Rad)+.25f,20.4f,a,porcelain);
        }
        var strokes=mandates[i];
        for(int j=0;j<strokes.Length;j+=5)
            Mark(h,strokes[j],strokes[j+1],-.01f,strokes[j+2],strokes[j+3],strokes[j+4],deep);
    }
    // One uninterrupted stroke. These are the outside vertices in the
    // original 460 px artwork, ordered along the thread, not the perimeter.
    static readonly Vector3[] tipsXY={
        P(-189.4f,55.5f,0),P(120.1f,-164.6f,0),P(1.4f,195.8f,0),
        P(-115.6f,-168.2f,0),P(194.3f,62.1f,0)
    };
    // Overlap the ends of adjacent motions, never warp the time of the capture.
    const float mapStart=.59f,wordStart=.92f,wordPitch=.224f;
    const float bladePitch=30f/145f;
    // Complete five half-beat strokes and settle on the first kick.
    const float bladeStart=Drop-AccessDuration-SealStart-6*bladePitch;
    bool sealLogged,pulseCleared;
    readonly bool[] sparkActive=new bool[5];
    const float TraceEnd=bladeStart+5*bladePitch;
    const float SealLock=TraceEnd+bladePitch,SealClear=SealLock+bladePitch*1.5f;
    const float ribbon=18.35f,outline=4.35f,inkScale=px*(1-.085f/8.8f);
    Block pen,shine;
    static Vector3 Point(int i)=>tipsXY[(i+5)%5];
    static float Direction(Vector3 d)=>Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;
    static float Miter(int i){
        var a=(Point(i-1)-Point(i)).normalized;
        var b=(Point(i+1)-Point(i)).normalized;
        return (a+b).magnitude/(a-b).magnitude;
    }
    // Split the bands between crossings. Each point is mitred against the
    // next one. The leading half bridges over one strand, then dives under
    // the next. The tiny overlap at the centre avoids a hairline at 720p.
    void ThreadHalf(int i,int half){
        Vector3 a=Point(i),v=Point(i+1)-a;
        float length=v.magnitude*.5f,sign=half==0?1:-1;
        var h=bands[2*i+half]=Driver(inkScale*(a+half*.5f*v),starBand.Transform);
        h.Rotation=Spin(Direction(v));
        h.MovementSmoothing=96;
        float slope=Miter(i+half);
        for(int layer=0;layer<2;layer++){
            float pad=layer==0?outline:0;
            float w=ribbon+2*pad;
            float z=layer==0?-.048f:-.066f;
            int color=layer==0?porcelain:0x002978;
            float start=half*length-sign*pad*2.61f;
            // The white underlay must meet the opposite bevel at x=0.
            // A slightly shorter run seals the seam, including rotated steps.
            float reach=layer==0?w*2.43f:ribbon*slope*.987f;
            // Project a square through a fixed anisotropic parent. Its two
            // forward sides form an exact triangle. The return is buried in
            // the full-width section. There are no stacks of stepped strips.
            var across=P(sign*reach,w,0);
            var axis=P(sign*across.magnitude,0,0);
            var along=(axis+across)*.5f;
            float span=(axis-across).magnitude*.5f;
            var root=Make((P(start,-pad,0)+along)*inkScale+P(0,0,z),
                 P(along.magnitude*inkScale,span*inkScale,1),navy,Spin(Direction(along)),
                 parent:h.Transform,pivot:true);
            Make(Vector3.zero,P(1.414214f,1.414214f,.0016f),color,Spin(45),parent:root.Transform);
            float x=start+sign*(reach-.89f);
            // Keep the elevated crossing underlay strictly inside the
            // blue rectangle. Its leading end would cut the nearer bevel.
            if(half==0&&layer==0)x=ribbon*slope+1.35f;
            float mid=half==0?length+(layer==0?.39f:1.76f):-.58f;
            float front=half==0?-.096f:-.052f;
            Make(P((x+mid)*.5f*inkScale,ribbon*.5f*inkScale,front-.019f*layer),
                 P(Mathf.Abs(mid-x)*inkScale,w*inkScale,.0016f),color,parent:h.Transform);
        }
    }
    void DrawThread(float u,float latch){
        float beat=(u-bladeStart)/bladePitch;
        if(beat<-.67f)return;
        if(pen==null){
            pen=Driver(Vector3.zero,starBand.Transform);
            pen.MovementSmoothing=96;
            Mark(pen,0,0,-.149f,19,19,0,0x0f73a9,true);
            Mark(pen,0,0,-.153f,14,14,0,0x40ceff,true);
            Mark(pen,0,0,-.179f,10.2f,10.2f,45,0xe1ffff);
            // Spinning 4-point HDR white optical cross-flare on the laser stylus.
            Mark(pen,0,0,-.184f,34,2.8f,0,0xf6fdff);
            Mark(pen,0,0,-.185f,2.8f,34,0,0xf6fdff);
            shine=Driver(Vector3.zero,starBand.Transform);
            shine.MovementSmoothing=96;
            // A short specular trail grows along the stroke and contracts
            // before every corner. Hot white-gold filament inside the cyan comet.
            Mark(shine,-29,0,-.132f,58,7.2f,0,0x117ed5,true);
            Mark(shine,-18,0,-.142f,36,5.1f,0,0x40ceff,true);
            Mark(shine,-10,0,-.148f,20,3.4f,0,0xe1ffff,true);
            Mark(shine,-13,0,-.153f,26,1.9f,0,0xffdb72,true);
        }
        int edge=Mathf.Clamp(Mathf.FloorToInt(beat),0,4);
        float x=Mathf.Clamp01(beat-edge);
        // Round the velocity at each corner without making the long, straight
        // section race ahead of the tip. Nearly constant speed over the middle.
        const float shoulder=.148f;
        float d0=Mathf.Min(x,1-x);
        float dist=d0<shoulder?d0*d0/(2*shoulder):d0-shoulder*.5f;
        float progress=x<=.5f?dist/(1-shoulder):1-dist/(1-shoulder);
        for(int i=0;i<10;i++){
            float local=beat-i*.5f;
            if(local<-.47f)continue;
            if(bands[i]==null)ThreadHalf(i/2,i%2);
            var h=bands[i];
            if(h.IsStatic)continue;
            float k=Mathf.Clamp01(2*(edge+progress)-i);
            h.Scale=P(Mathf.Max(.001f,k),Mathf.Max(.001f,Ease(k,0,.164f)),1);
            if(local>.93f)Hold(h,true);
        }
        if(!pen.IsStatic){
            var p=Point(edge);var d=Point(edge+1)-p;
            var n=P(-d.y,d.x,0).normalized;
            float inset=ribbon*.5f*Ease(progress,0,.102f)*(1-Ease(progress,.85f,1));
            var pt=p+progress*d+n*inset;
            pen.Position=pt*(px*(1-.16f/8.8f))+P(0,-.007f,0);
            shine.Position=pt*(px*(1-.14f/8.8f))+P(0,-.006f,0);
            float trail=Ease(progress,.025f,.20f)*(1-Ease(progress,.82f,.96f));
            shine.Rotation=Spin(Direction(d));
            shine.Scale=P(.001f+trail,.001f+Ease(trail,0,.35f),1);
            float peak=1-Ease(Mathf.Min(x,1-x),0,.23f);
            float k=Ease(beat,-.32f,0)*(1-Ease(beat,5.03f,5.46f));
            PlaceLayer(pen,(.96f+.28f*peak)*k,beat*110f);
            if(beat>5.72f){Hold(pen,true);Hold(shine,true);}
        }
        // Star-vertex ignition bursts on each 145 BPM tip hit + synchronized 5-point crown glint on SealLock.
        // Skip transform writes while folded (sc==0) to save ~100% idle bandwidth across 40 viewers.
        for(int k=0;k<5;k++){
            var sp=sparks[k];
            if(sp==null||sp.IsStatic)continue;
            if(u>SealLock+.34f){
                if(sparkActive[k]){PlaceLayer(sp,.001f,0);sparkActive[k]=false;}
                Hold(sp,true);
                continue;
            }
            float hit=Ease(beat,k-.14f,k)*(1-Ease(beat,k+.04f,k+.55f));
            if(k==0)hit=Mathf.Max(hit,Ease(beat,4.86f,5f)*(1-Ease(beat,5.04f,5.55f)));
            float crown=latch*1.18f;
            float sc=Mathf.Max(hit*1.28f,crown);
            if(sc>.005f){
                PlaceLayer(sp,sc,45f*beat+32f*latch+72f*k);
                sparkActive[k]=true;
            }else if(sparkActive[k]){
                PlaceLayer(sp,.001f,0);
                sparkActive[k]=false;
            }
        }
    }
    static float Snap(float t,float duration){
        float x=Mathf.Clamp01(t/duration);
        // Fast, tangent-continuous travel with a small mechanical rebound.
        return Ease(x,0,.79f)+.041f*(Ease(x,.31f,.76f)-Ease(x,.76f,1));
    }
    void ClockSeal(float u){
        float Hit(float c)=>Settle(u,c-.115f,c)-Settle(u,c,c+.196f);
        if(!sealLogged && u>=SealLock){
            Note($"SEAL lock at={u+SealStart+AccessDuration:F4}");
            sealLogged=true;
        }
        float dock=Settle(u,SealLock+.017f,SealLock+.403f);
        // One turn into register. The map and text counter-rotate gently,
        // and the star lands in the original orientation with one small settle.
        float align=Ease(u,TraceEnd-.025f,SealLock-.036f);
        float spring=Settle(u,SealLock-.24f,SealLock-.04f)-Settle(u,SealLock-.04f,SealLock+.14f);
        float draw=Ease(u,bladeStart-.18f,TraceEnd);
        float press=Settle(u,TraceEnd-.13f,TraceEnd+.08f)-Settle(u,TraceEnd+.08f,SealLock);
        float latch=Hit(SealLock);
        float beat=Mathf.Clamp(Mathf.Round((u-bladeStart)/bladePitch),1,5);
        float accent=Hit(bladeStart+beat*bladePitch);
        float scale=.79f+.184f*Snap(u,.40f)+.037f*Ease(u,.67f,2.08f)
            -.045f*draw-.042f*press+.059f*align+.075f*latch+.047f*accent
            -.251f*dock;
        if(dock>0){
            crest.Position=seal+P(-3.16f*dock,-.18f*dock,0);
            key.Position=seal+P(.1f-3.16f*dock,.45f,-6.65f);
        }
        PlaceLayer(crest,scale,13*(1-Settle(u,0,.58f)));
        PlaceLayer(atlas,1,-78*(1-Snap(u-.51f,.54f))-13*press);
        for(int i=0;i<6;i++){
            float t=u-.081f*i;
            if(t<0)continue;
            if(rings[i]==null)PolarLayer(i);
            var node=rings[i];
            if(!node.IsStatic){
                float rk=Snap(t,i==0?.307f:.245f);
                float twist=(i%2==0?14f:-14f)*(1-Mathf.Clamp01(rk));
                PlaceLayer(node,rk,twist);
                if(t>.45f){PlaceLayer(node,1,0);Hold(node,true);}
            }
        }
        if(scanBeam!=null && !scanBeam.IsStatic && u>=.22f){
            float sw=Ease(u,.22f,.42f)*(1-Ease(u,1.24f,1.44f));
            PlaceLayer(scanBeam,sw,90f-420f*Ease(u,.22f,1.44f));
            if(u>1.48f){PlaceLayer(scanBeam,.001f,0);Hold(scanBeam,true);}
        }
        if(u>.46f){
            if(relief==null)PolarLand();
            if(!relief.IsStatic){
                float k=Snap(u-mapStart,.384f);
                PlaceLayer(relief,k,-19*(1-k));
                if(u>1.17f)Hold(relief,true);
            }
        }
        PlaceLayer(legend,1+.042f*press,
            -14*(1-Settle(u,wordStart,2.13f))-7*press);
        PlaceLayer(starBand,1+.012f*latch,-72+72*align+2.5f*spring);
        DrawThread(u,latch);
        for(int i=0;i<5;i++){
            float t=u-wordStart-wordPitch*i;
            if(t>=-.106f){
                if(words[i]==null)Inscribe(i);
                var w=words[i];
                if(!w.IsStatic){
                    float k=Snap(t,.325f),angle=22*(1-k);
                    // Grow the glyphs from the rim rather than flying in from outside the lens.
                    var anchor=Spin(-72f*i+angle)*P(0,-171*px,0);
                    w.Position=anchor*(1-k);
                    PlaceLayer(w,k,angle);
                    if(t>.58f)Hold(w,true);
                }
            }
        }
        if(lockWave!=null && !lockWave.IsStatic && u>=.69f){
            float ring=Settle(u,.69f,1.36f)*(1-Settle(u,SealLock-.1f,SealLock+.08f));
            float orbit=Settle(u,1.01f,3.87f);
            PlaceLayer(lockWave,(3.67f+.055f*latch)*ring,47-107*orbit-12*align);
            if(u>SealLock+.3f)Hold(lockWave,true);
        }
        if(innerDial!=null && !innerDial.IsStatic && u>=.80f){
            float fade=Settle(u,.80f,1.30f)*(1-Settle(u,SealLock+.16f,SealLock+.36f));
            float clamp=1.24f-.24f*Ease(u,bladeStart,SealLock)+.038f*latch;
            float ang=-42f*(1-align)+14f*(1-Settle(u,.80f,bladeStart));
            PlaceLayer(innerDial,clamp*fade,ang);
            if(u>SealLock+.40f){PlaceLayer(innerDial,.001f,0);Hold(innerDial,true);}
        }
        if(lockPulse!=null && !lockPulse.IsStatic){
            float p=(u-(SealLock-.03f))/.34f;
            if(p>=0){
                if(pulseCleared){
                    Hold(lockPulse,true);
                }else if(p>=1f){
                    // Explicitly lock the luminous outer tactical halo at its crisp final pose before freezing static on next frame.
                    PlaceLayer(lockPulse,1.40f,18f);
                    pulseCleared=true;
                }else{
                    float e=1-(1-p)*(1-p)*(1-p);
                    PlaceLayer(lockPulse,.86f+.54f*e,18f*e);
                }
            }
        }
        key.Intensity=(216+22*Hit(.92f)+25*Hit(bladeStart)+26*Hit(TraceEnd)+88*latch+47*accent);
    }
}
