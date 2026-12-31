using System;
using System.IO;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using UnityEngine;
using Toy = LabApi.Features.Wrappers.PrimitiveObjectToy;
using Flags = AdminToys.PrimitiveFlags;

public sealed partial class BlackSunLive
{
    const int Rigs=25, SharedLights=57, RingLights=18;
    int LightCount=>SharedLights+(useRings?RingLights:0);
    int AnchorCount=>Rigs+LightCount+3;
    const int Preload=14, Duration=120, NetworkRate=10;
    const float Hit=119;
    const int SpawnRate=20, SpawnGroup=6, PoseRate=2*NetworkRate;
    // The initial root and light payloads are larger than ordinary bars.
    // Reserve enough four-object slots to cover even the ring variant.
    const int InitialGroup=4, InitialSlots=(Rigs+SharedLights+RingLights+3+InitialGroup-1)/InitialGroup;
    static int SpawnTarget(int slots)=>Math.Min(slots,InitialSlots)*InitialGroup+
        Math.Max(0,slots-InitialSlots)*SpawnGroup;
    readonly List<(int group,int ink,float width,Vector3 a,Vector3 b)> streams = new(), rings = new();
    bool useRings;
    List<(int group,int ink,float width,Vector3 a,Vector3 b)> strokes => useRings ? rings : streams;
    readonly Toy[] canopyRigs = new Toy[Rigs];
    readonly LightSourceToy[] canopyLights = new LightSourceToy[SharedLights+RingLights];
    void ReadCanopy()
    {
        ReadGeometry("canopy",streams);
        ReadGeometry("orbits",rings);
        if(streams.Count!=rings.Count) throw new InvalidDataException("Unequal preload budgets.");
    }
    void ReadGeometry(string name,List<(int group,int ink,float width,Vector3 a,Vector3 b)> destination)
    {
        using var reader=new BinaryReader(GetType().Assembly.GetManifestResourceStream(name));
        Vector3 V()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        destination.Clear();
        while(reader.BaseStream.Position<reader.BaseStream.Length)
            destination.Add(((int)reader.ReadSingle(),(int)reader.ReadSingle(),reader.ReadSingle(),V(),V()));
        // Bound the nominal load to the time before music starts.
        if(destination.Count+Rigs+SharedLights+RingLights+3>SpawnTarget((Preload-1)*SpawnRate))
            throw new InvalidDataException("Canopy does not fit the preload window.");
    }
    const float SkyHeight=96f, Radius=31.5f, BodyFit=.92f, FinalScale=.18f*BodyFit;
    bool onBridge;
    static Vector3 Radial(float r,float a,float y)=>new(r*Mathf.Sin(a),y,r*Mathf.Cos(a));
    Vector3 InWorld(Vector3 p)=>origin+basis*p;
    // Each isolated seal carries one static lamp in its own local frame.
    // The lamps follow the group transform without independent position packets.
    static (int group,int count,int start,float radius) Flight(int i) => i switch {
        <15 => (0,7,8,34), <29 => (1,14,15,92), <43 => (10,14,29,80), _ => (13,14,43,68)
    };
    void PlaceLight(int i)
    {
        if(i>=SharedLights) {
            // Fill the unlit side of the three hoops without per-frame light updates.
            int orbit=(i-SharedLights)/6, slot=(i-SharedLights)%6+1;
            int rig=orbit==0?2:17+orbit;
            var fill=LightSourceToy.Create(Vector3.zero,canopyRigs[rig].Transform,false);
            fill.Position=Radial(43+6*orbit,slot*2*Mathf.PI/7,-5.5f);
            fill.IsStatic=true;
            fill.Type=LightType.Point;
            fill.ShadowType=LightShadows.None;
            fill.Range=32;
#if GOLD
            fill.Color=orbit==0?new Color(1,.94f,.69f):new Color(1,.828f,.44f);
#else
            fill.Color=orbit==0?new Color(1,.18f,.16f):new Color(1,.052f,.095f);
#endif
            fill.Intensity=0;
            canopyLights[i]=fill;
            Add(fill,Rigs+i);
            return;
        }
        var f=Flight(i);
        bool glyph=i>=8, seam=i==0, flare=i>=1&&i<=3;
        float a=2*Mathf.PI*(i-f.start)/f.count;
        float d=f.group==0?2.8f:6.7f;
        var point=i switch {
            0=>Radial(36,.14f,-10.5f),
            // Follow the three hot tips instead of reflecting fixed orange spots on the ball.
            1=>Radial(42,.04f, -2.7f),
            2=>Radial(42,2.134395f,-6.55f),
            3=>Radial(42,4.22879f,-3.35f),
            4=>new Vector3(-6,44,3),
            5=>new Vector3(0,8,0),
            6=>new Vector3(-.8f,2.2f,-3.4f),
            7=>new Vector3(1,12,-6),
            _=>Radial(f.radius-d,a,(f.group==0?0:1.8f*Mathf.Sin(3*a))-d*.72f)
        };
        if(glyph&&f.group!=0&&(i-f.start)%2==1) f.group=f.group==1?22:f.group==10?23:24;
        int carrier=useRings&&flare&&i>1?16+i:2;
        if(useRings&&flare)point=Radial(37+6*(i-1),i==2?-.052f:.052f,-4.8f);
        var parent=glyph?canopyRigs[f.group].Transform:seam?canopyRigs[16].Transform:flare?canopyRigs[carrier].Transform:null;
        var l=LightSourceToy.Create(parent==null?InWorld(point):Vector3.zero,parent,false);
        if(parent!=null)l.Position=point;
        l.IsStatic=true;
        l.ShadowType=LightShadows.None;
        l.Intensity=0;
        l.Color=i switch{
#if GOLD
            0=>new Color(1,.94f,.72f),<4=>new Color(1,.891f,.535f),
            4=>new Color(1,.834f,.495f),5=>new Color(1,.92f,.765f),6=>new Color(1,.87f,.532f),
            7=>new Color(1,.796f,.33f),<15=>new Color(1,.809f,.377f),_=>new Color(1,.892f,.604f)
#else
            0=>new Color(1,.055f,.095f),<4=>new Color(1,.23f,.21f),
            4=>new Color(1,.18f,.22f),5=>new Color(1,.51f,.52f),6=>new Color(1,.18f,.19f),
            7=>new Color(1,.69f,.39f),_=>new Color(1,.90f,.66f)
#endif
        };
        l.Range=i switch {0=>13,<4=>useRings?32:16,6=>10,7=>32,<8=>48,<15=>30,_=>22};
        l.Type=i==5?LightType.Directional:i==4?LightType.Spot:LightType.Point;
#if GOLD
        // Rake across the obsidian surface instead of lighting it from the camera.
        if(i==5)l.Rotation=basis*Quaternion.Euler(-18,73,0);
#else
        if(i==5)l.Rotation=basis*Quaternion.Euler(-53,130,0);
#endif
        if(i==4){
            l.Rotation=basis*Quaternion.Euler(-90,0,0);
            l.SpotAngle=153;
            l.InnerSpotAngle=133;
        }
        canopyLights[i]=l;
        Add(l,Rigs+i);
    }
#if GOLD
    static readonly Color[] spectrum = {
        // Satin gold, bronze, polished gold, shaded brass, honey, ivory glint.
        new(.957f,.653f,.186f), new(.81f,.508f,.124f), new(1,.861f,.472f),
        new(.64f,.363f,.096f), new(1,.735f,.251f), new(1,.971f,.79f)
#else
    // The corona and veins share a red palette. The ivory cuts pick up
    // the colour of the seal's own light as it crosses into its orbit.
    static readonly Color[] scarletInk = {
        new(1,.036f,.088f),new(.92f,.005f,.044f),new(1,.78f,.65f),
        new(.74f,.012f,.067f),new(1,.225f,.19f),new(1,.78f,.68f)
#endif
    };
    // LabAPI exposes smoothing as 256 - the non-zero coefficient that the
    // game actually multiplies by 0.3 * deltaTime. Zero bypasses the lerp.
    static byte ClientGain(int coefficient) => coefficient==0?(byte)0:checked((byte)(256-coefficient));
    void SpawnCanopy(int n)
    {
        if(n>=Rigs&&n<Rigs+LightCount){PlaceLight(n-Rigs);return;}
        bool root=n<Rigs;
        var seg=strokes[n<AnchorCount?0:n-AnchorCount];
        int g=n<AnchorCount?5:seg.group;
        // All three veins share one rotating carrier.
        // Bake their original local coordinates under the seam light's rig.
        if(!root && (g==15||g==17))g=16;
        var o=Toy.Create(Vector3.zero,Quaternion.identity,Vector3.one,root?null:canopyRigs[g].Transform,false);
        o.Flags=root&&n!=7?(Flags)0:Flags.Visible;
        o.IsStatic=!root;
        o.Type=n==7?PrimitiveType.Sphere:!root&&n<AnchorCount?PrimitiveType.Cylinder:PrimitiveType.Cube;
        o.SyncInterval=IsCorona(n)||n==5||n==7||n==9||n==16||n==19?.029f:.069f;
        // The native client interpolates the local pose at every render frame.
        // Low gains keep slow rotors moving through gaps between snapshots.
        o.MovementSmoothing=ClientGain(!root?0:IsCorona(n)?7:n==7?16:n==16||n==19||n==8?6:n==4?13:n==5||n==6||n==9||n==14||n==20||n==21?39:8);
        if(root){
            canopyRigs[n]=o;
            o.Position=origin+Vector3.up*42;
            o.Scale=Vector3.one*.0001f;
            o.Color=Color.black;
        }
        else if(n<AnchorCount) {
            int k=n-Rigs-LightCount;
            float d=k==0?.6f:k==1?1.15f:2.32f;
            o.Position=Vector3.zero;
            o.Scale=new Vector3(d,.5f,d);
#if GOLD
            o.Color=k==0?new Color(1,.944f,.725f):new Color(1,.707f,.214f,k==1?.40f:.084f);
#else
            o.Color=k==0?new Color(1,.11f,.14f):new Color(1,.012f,.046f,k==1?.48f:.1f);
#endif
        }
        else {
            var v=seg.b-seg.a;
            var mid=(seg.a+seg.b)*.5f;
            o.Position=mid+(g==3?Vector3.up*.08f:g==6?Vector3.up*.004f:Vector3.zero);
            float plane=(g==4||g==8||g>=15&&g<=21)?.001f:g==1||g==22?27:g==10||g==23?47:g==0?14:g==12?3:g==13||g==24?75:g==14?11:g==9?1:0;
            var norm=plane==0?Vector3.up:(mid+Vector3.up*plane).normalized;
            if(Vector3.Cross(v.normalized,norm).sqrMagnitude<.003f) norm=Vector3.right;
            o.Rotation=Quaternion.LookRotation(v,norm);
            float stroke=seg.width*(g==4?1.42f:g==8?1.22f:1);
            o.Scale=new Vector3(stroke,stroke*(IsCorona(g)?.91f:.62f),v.magnitude+stroke*(IsCorona(g)?.19f:.45f));
#if GOLD
            var c=spectrum[seg.ink];
            if(useRings && g==19 && seg.ink==1)c=new Color(1,.695f,.232f);
            if(g==4 && seg.ink==0)c=new Color(1,.769f,.276f);
            if(g==16 && seg.ink==2)c=new Color(1,.814f,.325f);
#else
            var c=scarletInk[seg.ink];
            if(useRings && g==19 && seg.ink==1)c=new Color(1,.018f,.089f);
            if((g==16||g==8)&&seg.ink==2)c=new Color(1,.37f,.32f);
            if((g==0||g==1||g==10||g==13||g>=22)&&seg.ink==2)c=new Color(1,.53f,.44f);
#endif
            float exposure=g==4?1.45f:g>=15||g==13||g==0||g==1||g==10?1.24f:1;
            o.Color=new Color(c.r*exposure,c.g*exposure,c.b*exposure,1);
        }
        Add(o,n);
    }
    static float Safe(float n)=>Mathf.Max(.0001f,n);
    void Orbit(int i,float y,float z,float angle,float size,float pitch=0,float roll=0)
    {
        var o=canopyRigs[i];
        if(lastFrame>=0 && size<.0001f && o.Scale.x<.0002f) return;
        o.Position=InWorld(new Vector3(0,y,z));
        o.Rotation=basis*Quaternion.Euler(pitch,0,roll)*Quaternion.Euler(0,angle,0);
        o.Scale=Vector3.one*Safe(size);
    }
    bool IsCorona(int group)=>group==2 || (useRings&&(group==18||group==19));
    static float CoronaAngle(float t) =>
        -16*t-8*Mathf.Max(0,t-13)-112*Ease(t,96,112)-80*Ease(t,112,119);
    void CoronaPose(float t,float height,float size,float open=1)
    {
        if(useRings){
            float spin=CoronaAngle(t);
            // Rotate around a distinct local normal on each orbit. A common
            // precession keeps the three normal vectors separated while viewed from below.
            float turn=5.2f*t+18*Ease(t,96,112);
            void Hoop(int group,float node,float inclination,float phase){
                var rig=canopyRigs[group];
                if(size<=0 && rig.Scale.x<.0002f)return;
                rig.Position=InWorld(Vector3.up*height);
                rig.Rotation=basis*Quaternion.Euler(0,turn+node,0)
                    *Quaternion.Euler(inclination*open,0,0)*Quaternion.Euler(0,phase,0);
                rig.Scale=Vector3.one*Safe(size);
            }
            Hoop(2,0,12,spin);
            Hoop(18,120,36,98-1.17f*spin);
            Hoop(19,240,47,220+.84f*spin);
            return;
        }
        // A shallow changing inclination keeps the arcs away from the iris.
        Orbit(2,height,0,CoronaAngle(t),size,4*Mathf.Sin(t*.17f),9+4*Mathf.Sin(t*.13f));
    }
    // Stagger by the authoritative clock, never by render frame numbers.
    // A hitch samples the latest pose once, even if several slots were missed.
    int lastStep;
    bool DueAt(int step,int stride,int offset)=>step>=offset &&
        (lastStep<offset || (step-offset)/stride!=(lastStep-offset)/stride);

    void Flights(float t,int step)
    {
        float W(float v)=>Mathf.Sin(t*v);
        float S(float a,float b)=>Ease(t,a,b);
        float charge=S(96,112);
        // Seven waves of seven marks. Each flight begins *inside* the sphere.
        // The tangent accelerates as it emerges. Paired waves interleave on
        // the same latitude without closing up during a full revolution.
        float release=S(95,114);
        void Eject(int id,float start,float flight,float y,float angle,float size,float bank) {
            if(t<start)return;
            float settled=start+flight+1.6f;
            int settledStep=Mathf.CeilToInt(settled*PoseRate);
            if(id==12 && lastStep>=settledStep)return;
            bool slow=step>=settledStep, arriving=slow && lastStep<settledStep;
            int stride=id==12?4:slow?5:2;
            // Interleave the paired latitudes and the seven outer seals.
            int phase=id switch {0=>0,1=>1,10=>2,13=>3,22=>4,23=>0,24=>1,11=>2,_=>3};
            if(arriving)
                canopyRigs[id].MovementSmoothing=ClientGain(5);
            if(!arriving && !DueAt(step,stride,phase%stride))return;
            float p=S(start,start+flight);
            float vertical=S(start+1.8f,start+flight+1.6f);
            float lift=7*Mathf.Sin(Mathf.PI*p);
            Orbit(id,Mathf.Lerp(SkyHeight,y,vertical)+lift,0,
                angle-32*(1-p),size*p,bank*p);
        }
        float near=-9.6f*t-35*charge, mid=7.1f*t+38*charge, high=-7.8f*t-47*charge;
        Eject(0,7,16,32+1.6f*W(.27f),4.6f*t+19*charge,4.05f+.36f*release,1.2f*W(.35f));
        Eject(1,11.8f,16,13+1.1f*W(.65f),near,1.31f+.13f*release,1.1f*W(.5f));
        Eject(10,16.6f,15,40+1.4f*W(.51f),mid,1.34f+.14f*release,1.6f*W(.48f));
        Eject(13,21.4f,14,62+W(.35f),high,1.36f+.15f*release,1.8f*W(.24f));
        Eject(22,26.2f,16,17-1.1f*W(.65f),near,1.31f+.13f*release,-1.1f*W(.5f));
        Eject(23,31,15,44-1.4f*W(.51f),mid,1.34f+.14f*release,-1.6f*W(.48f));
        Eject(24,35.8f,14,66-W(.35f),high,1.36f+.15f*release,-1.8f*W(.24f));
        Eject(12,19,21,1.1f,-1.82f*Mathf.Min(t,41.6f),3.81f,0);
        Eject(11,12.4f,16,29+6*W(.31f),-13*t-85*charge,3.45f*(1-.48f*S(110,115)),0);
    }
    static float DropFraction(float t) {
        // A small look-ahead offsets interpolation delay at the fast end.
        float lead=.068f*Ease(t,114,117);
        return Mathf.Clamp01((t-114+lead)/5);
    }
    static float DropHeight(float u)=>SkyHeight-(SkyHeight-Radius*FinalScale)*u*u;
    void CanopyFrame(float t,int step)
    {
        float S(float a,float b)=>Ease(t,a,b);
        float W(float v)=>Mathf.Sin(t*v);
        float dusk=S(45,68), full=S(64,70), charge=S(96,112);
        // First compress in place, then let the sphere itself drop. The bottom of
        // the compressed sphere and the tip both touch the deck at exactly 119s.
        float pressure=S(100,112.5f);
        float travel=DropFraction(t);
        float condensed=.18f;
        float radius=Radius*FinalScale;
        float height=DropHeight(travel);
        float body=BodyFit*(.12f+.88f*S(0,10))*(1-(1-condensed)*pressure);
        // One short burst. Never run a reverse collapse or a separate aftermath.
        float after=Mathf.Max(0,t-Hit);
        float flash=t<Hit?0:1-S(Hit+.13f,Hit+.55f);
        var core=canopyRigs[7];
        core.Position=InWorld(Vector3.up*height);
        core.Scale=Vector3.one*Safe(2*(t<Hit?Radius*body:after<.2f?radius+after*13:0));
        if(t>=Hit && lastFrame<Hit*NetworkRate) {
            // Terminate interpolation exactly at deck contact, even at low frame rates.
            core.MovementSmoothing=canopyRigs[5].MovementSmoothing=canopyRigs[9].MovementSmoothing=0;
            core.Color=new Color(1,.85f,.44f);
        }
        if(t>=Hit)body=0;
        // Deep fissures open from the southern pole, followed by the floating chips.
        float Rift(float at)=>.90f+.115f*S(at,at+1.2f)-.015f*S(at+1.2f,at+1.95f);
        float skin=3.1f*t+19*charge;
        float burn=body;
        bool detail=t<14 || t>=100 || step%4==0;
        if(detail)Orbit(16,height,0,skin,burn*Rift(10.8f));
        if(!useRings && detail){
            Orbit(18,height,0,-5.5f*t,body*S(14,17)*(1-S(105,113)),5*W(.27f));
            Orbit(19,height,0,skin,body*S(13,16)*(.98f+.045f*W(1.4f)+.037f*charge));
        }
        // Continuous rotation. Accelerate after the last seam reaches the equator.
        if(t>=112.5f && lastFrame<1125) {
            for(int i=0;i<Rigs;i++)
                if(IsCorona(i)||i==7||i==16||i==19||i==5||i==9)canopyRigs[i].MovementSmoothing=ClientGain(29);
        }
        if(t<Hit)CoronaPose(t,height,body);
        float shell=body*(1-.16f*S(62,68))*(1-S(68,69));
        if(lastFrame<690 && (step%4==2 || t>61))Orbit(8,SkyHeight,0,3.6f*t,shell,14*W(.21f)+151*dusk,17*W(.16f));
        float iris=S(68,71.2f)*(1-S(109,112));
        float blink=S(81,81.8f)-S(82.2f,83.35f)+S(93,93.6f)-S(94,94.9f);
        if(iris>.0001f) {
            var eye=canopyRigs[4];
            eye.Position=InWorld(Vector3.up*SkyHeight);
            eye.Rotation=basis*Quaternion.Euler(4*W(.31f),0,6*W(.2f));
            eye.Scale=body*iris*new Vector3(1,1,.023f+.977f*S(70,74.3f)*(1-.96f*blink));
        } else if(t>=112 && lastFrame<1120)canopyRigs[4].Scale=Vector3.one*.0001f;
        // The marker, tip and wave all share the target x/z, even if the
        // observer turns, moves or takes flight. Start the wave at contact.
        var mark=canopyRigs[3];
        mark.Position=origin;
        mark.Rotation=basis*Quaternion.Euler(0,7*(Mathf.Min(t,4)+Mathf.Max(t-96,0)),0);
        mark.Scale=Vector3.one*Safe((1+.045f*W(2.8f)*(1-S(2,4)+S(96,100))+.55f*charge)*S(0,1.4f));
        float h=height-Radius*body;
        float head=t<Hit?h:0;
        Orbit(9,head,0,22*t,.79f*S(108,113)*(1-S(119,119.2f)));
        // A narrow guide retracts before release. The streak trails above the falling core.
        var axis=canopyRigs[5];
        float guide=S(98,102)*(1-S(111,113.8f));
        float top=t<114?h:SkyHeight;
        float length=t<114?h*guide:(SkyHeight-height)*(1-S(119,119.24f));
        float width=Safe(t<114?.17f*guide:(.7f+1.2f*travel)*(1-S(119,119.24f)));
        if(t>=98) {
            axis.Position=origin+Vector3.up*(top-length*.5f);
            axis.Scale=new Vector3(width,Safe(length),width);
        }
        var wave=canopyRigs[6];
        wave.Position=origin;
        if(t>=Hit)wave.Rotation=basis*Quaternion.Euler(0,4*t,0);
        wave.Scale=Vector3.one*Safe(after*246);
        if(t<Hit){
            float front=S(100,117.8f);
            Orbit(14,63-61*front,0,6*t,2.08f*S(98,103)*(1-.84f*front)*(1-S(118,119)));
        } else {
            float burst=after*2.8f;
            Orbit(20,2-4.905f*burst*burst,0,17,burst);
            Orbit(21,1-4.905f*burst*burst,0,0,burst*1.52f);
            Orbit(14,1+32*after,0,13*t,after*6);
            CoronaPose(t,5+17*after,FinalScale+1.82f*after,1-.86f*S(119,119.4f));
        }
        float power=S(0,6)*(1-.28f*full+.5f*charge);
        canopyLights[0].Intensity=390*S(12,13.4f)*power*(1-S(110,114));
        float fire=1950*S(6,12)*(1-S(103,112)) + 860*flash;
        for(int i=1;i<4;i++) {
            if(canopyLights[i].Intensity!=fire)canopyLights[i].Intensity=fire;
        }
        canopyLights[4].Intensity=(2400+3300*iris)*power;
#if GOLD
        canopyLights[5].Intensity=6.35f*power+5.7f*flash;
#else
        canopyLights[5].Intensity=10.8f*power+4.8f*flash;
#endif
        canopyLights[6].Intensity=(36+84*charge)*S(0,1.2f);
        canopyLights[7].Intensity=240*S(100,109)+21000*flash;
        if((t>=8 && lastFrame<110) || (t>=104 && lastFrame<1070))
        for(int i=SharedLights;i<LightCount;i++) {
            float fill=t>8+(i-SharedLights)*.14f && t<104+(i-SharedLights)*.13f?2870:0;
            if(canopyLights[i].Intensity!=fill)canopyLights[i].Intensity=fill;
        }
        // Once released every seal stays lit. Do not query 49 transforms on
        // every tick for the remaining minute of the show.
        if(t>=7 && lastFrame<520)
        for(int i=8;i<SharedLights;i++){
            var f=Flight(i);
            int carrier=f.group!=0&&(i-f.start)%2==1?(f.group==1?22:f.group==10?23:24):f.group;
            float trackRadius=f.radius*canopyRigs[carrier].Scale.x;
            // Illuminate each flight in sequence and hold it until the impact cut.
            bool on=trackRadius>25+(i-f.start)*.75f;
#if GOLD
            float light=on?(f.group==0?6570:2890):0;
#else
            // One colour change per seal. No colour animation packets per stroke.
            if(on && trackRadius>52+(i-f.start)*1.1f && canopyLights[i].Color.g>.5f)
                canopyLights[i].Color=f.group==0?new Color(1,.035f,.064f):new Color(1,.092f,.115f);
            float light=on?(f.group==0?9600:5200):0;
#endif
            if(canopyLights[i].Intensity!=light)canopyLights[i].Intensity=light;
        }
        if(t>=Hit+.6f){
            foreach(var rig in canopyRigs){rig.MovementSmoothing=0;rig.Scale=Vector3.one*.0001f;}
            for(int i=0;i<LightCount;i++)if(canopyLights[i].Intensity>0)canopyLights[i].Intensity=0;
        }
        int sec=Mathf.FloorToInt(t);
        if(sec!=cue && sec<Hit) {
            cue=sec;
            ShowCanopyHud(sec);
        }
    }
    // The seven chapters correspond to the hand-drawn marks from BlackSun/runes.js.
    static readonly (int at,string label,string text,string tint)[] chapters={
#if GOLD
        (0,"降兆","黑星悬顶，王冠初现。","E8C57A"),
        (9,"破印","第一重封印从黑星中飞出。","FAD78C"),
        (17,"鎏金","流火绕行，七印逐一点亮。","FFE2A4"),
        (43,"加冕","四十九枚符文封锁天穹。","F6C669"),
        (68,"凝视","猩红之子睁开了眼。","FFE7AB"),
        (100,"凝缩","黑星向内坍缩。","FFDB89"),
        (114,"降临","猩红之子降临。","FFEDBA")
#else
        (0,"降兆","黑星悬顶，王冠初现。","FFB6A5"),
        (9,"破印","第一重封印从黑星中飞出。","FF9D8E"),
        (17,"染血","流火绕行，七印逐一染红。","FF877D"),
        (43,"加冕","四十九枚符文封锁天穹。","FF706D"),
        (68,"凝视","猩红之子睁开了眼。","FF616A"),
        (100,"凝缩","黑星向内坍缩。","FF545D"),
        (114,"降临","猩红之子降临。","FF494F")
#endif
    };
    static string Seconds(int n) {
        const string digit="零一二三四五六七八九";
        if(n>=100)return "一百"+(n==100?"":n<110?"零"+Seconds(n-100):"一"+Seconds(n-100));
        if(n<10)return digit[n].ToString();
        return (n>=20?digit[n/10].ToString():"")+"十"+(n%10==0?"":digit[n%10].ToString());
    }
    void ShowCanopyHud(int s)
    {
        int ch=0;
        while(ch+1<chapters.Length && chapters[ch+1].at<=s)ch++;
        var data=chapters[ch];
#if GOLD
        if(ch==2&&useRings)data.text="三环交转，七印逐一点亮。";
#else
        if(ch==2&&useRings)data.text="三环交转，七印逐一染红。";
#endif
        string tag=$"距命中   {Seconds((int)Hit-s)}秒";
        string target=onBridge?"A 桥  ·  桥面正中心":FormattableString.Invariant($"X {origin.x:0.#}     Y {origin.y:0.#}     Z {origin.z:0.#}");
        if(s>=114)tag=$"坠 落    ·    {Seconds((int)Hit-s)}秒";
        string caption=s<5?"奇 术 打 击    ·    猩 红 之 子":tag;
        string progress=$"<#{data.tint}>{new string('━',ch*2)}◆</color><#AA8274>{new string('━',12-ch*2)}</color>";
        string hint=$"<align=center><size=32>{new string('\n',12)}</size><size=24><mark=#190508C0><#{data.tint}>猩 红 之 子   ·   {data.label}</color>   {data.text}</mark></size>\n<size=22><#{data.tint}>落 点    {target}</color></size>\n<size=31><mark=#19050BCD>   <#FFF5DD>{caption}</color>   </mark></size>\n<size=21>{progress}</size></align>";
#if GOLD
        hint=hint.Replace("#190508C0","#090B10D6").Replace("#19050BCD","#090B10DC")
            .Replace("#AA8274","#987A46").Replace("#FFF5DD","#FFF2CD");
#endif
        foreach(var player in Player.ReadyList)
        {
            if(!player.IsPlayer)continue;
            if(Config.ShowHud)player.SendHint(hint,Mathf.Min(1.2f,Hit-s));
            // Free-flight spectators and players crossing the outdoor room seam
            // can temporarily have Zone.None even above the Gate A deck.
            if(Config.ClearSurfaceFog && player.IsAlive &&
               (player.Position.y>=275f || player.Zone==MapGeneration.FacilityZone.Surface))
                RefreshFog(player,s);
        }
    }
    // Refresh only our own short visibility leases. On cancel or leaving the
    // surface the effect expires without clearing any other plugin's effects.
    readonly HashSet<Player> visible=new();
    void RefreshFog(Player player,int s)
    {
        var fog=player.GetEffect<CustomPlayerEffects.FogControl>();
        if(fog.Intensity==0 || (visible.Contains(player)&&fog.Intensity==1&&fog.TimeLeft>0&&fog.TimeLeft<=1.65f)) {
            player.EnableEffect<CustomPlayerEffects.FogControl>(1,Mathf.Min(3.4f,Duration-s));
            visible.Add(player);
        }
    }
    void PlayCanopy(double t)
    {
        int count=AnchorCount+strokes.Count;
        // Track the one-way preload cursor independently of live.Count.
        // Despawning objects must never re-enter the spawn branch.
        if(batch<count) {
            // Leave room in the transport batch for other game messages.
            int target=Math.Min(count,SpawnTarget(1+(int)(t*SpawnRate)));
            int cap=batch<InitialSlots*InitialGroup?InitialGroup:SpawnGroup;
            int stop=Math.Min(batch+cap,target);
            while(batch<stop){SpawnCanopy(batch);batch++;}
            // Repay a missed slot over subsequent frames without enlarging
            // the batch or spending the whole remaining preload in arrears.
            due=batch<target?t+.025:(Math.Floor(t*SpawnRate)+1)/SpawnRate;
            return;
        }
        int step=(int)Math.Floor((t-Preload)*PoseRate);
        if(step<0||step==lastStep||lastStep>=(int)((Hit+.6f)*PoseRate))return;
        due=Preload+(step+1)/(double)PoseRate;
        float sample=Mathf.Min((float)step/PoseRate,Hit+.6f);
        if(sample<Hit)Flights(sample,step);
        int frame=step/2;
        if(frame!=lastFrame){
            CanopyFrame(sample,step);
            lastFrame=frame;
        } else if(sample>=10 && sample<18 || sample>=96 && sample<100) {
            CoronaPose(sample,SkyHeight,BodyFit);
        } else if(sample>=114 && sample<Hit) {
            float u=DropFraction(sample), height=DropHeight(u);
            canopyRigs[7].Position=InWorld(Vector3.up*height);
            CoronaPose(sample,height,FinalScale);
            float skin=3.1f*sample+19;
            Orbit(16,height,0,skin,FinalScale);
            if(!useRings)Orbit(19,height,0,skin,FinalScale*(1.017f+.045f*Mathf.Sin(1.4f*sample)));
            Orbit(9,height-Radius*FinalScale,0,22*sample,.79f);
            var trail=canopyRigs[5];
            trail.Position=InWorld(Vector3.up*((SkyHeight+height)*.5f));
            float width=.7f+1.2f*u;
            trail.Scale=new Vector3(width,Safe(SkyHeight-height),width);
        }
        lastStep=step;
    }
}
