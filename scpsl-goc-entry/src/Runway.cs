using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    readonly Block[] streak=new Block[8], wake=new Block[2];
    readonly Block[] slip=new Block[3];
    LightSourceToy rim,blue;
    readonly Block[] stream=new Block[4];
    // Integrate the same cubic ease that drives the instruments. Count distance,
    // not frames, so a late server update never restarts the wake or the camera.
    static float JetMach(float t)=>1.92f+1.58f*Ease(t,0,4.87f)-.36f*Ease(t,5,10.2f)
        -2.52f*Ease(t,10.45f,16.38f);
    static float FlowDistance(float t){
        float Integral(float a,float b){
            float f=Mathf.Clamp01((t-a)/(b-a));
            return (b-a)*f*f*f*(1-.5f*f)+Mathf.Max(0,t-b);
        }
        return 1.92f*t+1.58f*Integral(0,4.87f)-.36f*Integral(5,10.2f)-2.52f*Integral(10.45f,16.38f);
    }
    // A banking flyby, followed by an unbroken pursuit arc. The angular
    // velocity tapers at the tail. Radius and elevation have their own easing.
    static float Azimuth(float t)=>32-11.45f*t-28*Ease(t,.3f,8.8f)-8*Ease(t,8.5f,13.5f)
        +7.2f*Ease(t,13.2f,16.8f);
    static float Bank(float t)=>4-15*Ease(t,0,2.75f)+28*Ease(t,2.75f,7.24f)
            -31*Ease(t,7.24f,11.86f)+14*Ease(t,11.86f,15.96f);
    void FlyIn(){
        System.Array.Clear(flowKeys,0,flowKeys.Length);
        Plane();
        Projector();
        var p=ship;
        Ignite();
        for(int i=0;i<stream.Length;i++){
            var line=stream[i]=Moving(p,P(.001f,.001f,.001f),i<2?0x9ad5ee:0x5886a8,default,true);
            line.MovementSmoothing=92;line.SyncInterval=.083f;
        }
        for(int i=0;i<2;i++){
            wake[i]=Moving(p,P(.05f,.05f,.2f),0x9dd5ec);
            wake[i].SyncInterval=.075f;wake[i].MovementSmoothing=89;
        }
        for(int i=0;i<streak.Length;i++){
            int c=i<2?0xc9f4ff:i<6?0xa7d0ea:0x6993af;
            streak[i]=Moving(p,P(.001f,.001f,.01f),c);
            if(i>=2){streak[i].MovementSmoothing=89;streak[i].SyncInterval=.078f;}
        }
        // Shadowed wind lanes replace the three opaque ellipsoids that used
        // to cross the lens like searchlights. Only the carrier translates.
        for(int i=0;i<slip.Length;i++){
            var h=slip[i]=Make(p,Vector3.one,navy,moving:true,pivot:true);
            h.SyncInterval=.088f;h.MovementSmoothing=104;
            for(int m=-1;m<=1;m++){
                float depth=18f+7*i-5*m;
                Make(P(m*3.06f,.24f*m,6.37f*m),P((m==0?1.58f:.37f),.062f,depth),
                    m==0?0x496b86:0x354e6a,Quaternion.Euler(0,1.8f*m,0),true,parent:h.Transform);
            }
        }
        Make(ship+P(0,-28,0),P(710,.25f,710),0x486280);
        Lamp(ship+P(-10,4,-19),0x8abff2,2390,178);
        rim=Lamp(p+P(-6,11,3),0xedfaff,1130,50);
        blue=Lamp(p+P(-5,-7,-2),0x8ecaff,720,43);
        key=Lamp(p+P(0,3,-8),0x7fd7ff,360,28);
    }
    // Rate-limit the outer wake by elapsed time. A skipped frame must not
    // starve one side of the plane or force both phases into a replay.
    readonly int[] flowKeys=new int[15];
    bool FlowDue(float t,int slot,int phase){
        int key=1+Mathf.FloorToInt((t*30+phase)/3);
        if(flowKeys[slot]==key)return false;
        flowKeys[slot]=key;return true;
    }
    void Cruise(float t){
        Projection(t);
        float chart=Holo(t);
        float mach=JetMach(t),distance=FlowDistance(t);
        float hit=Settle(t,4.15f,4.87f)-Settle(t,4.87f,5.58f);
        float power=mach/3.5f;
        float sweep=Mathf.Sin(Bank(t)*Mathf.Deg2Rad);
        float fadeout=(1-Settle(t,13.8f,15.87f))*(1-chart);
        // Trace paired flow over the shoulders and down the swept wing.
        // Path tangents turn the stream from the nose to the slipstream.
        for(int i=0;i<stream.Length;i++){
            int s=i%2==0?-1:1;
            float k=Mathf.Repeat(distance*.165f+(i>=2?.5f:0),1);
            float env=Settle(k,0,.16f)*(1-Settle(k,.64f,.99f))*Settle(t,.64f,2.3f)*(1-Settle(t,9.2f,11.8f));
            // The stream tips become invisible before wrapping. Do not
            // broadcast their off-screen path or update both pairs together.
            if(t<.60f || !FlowDue(t,i,i/2))continue;
            if(t>=11.8f||chart>.997f)env=0;
            if(env<.001f){
                if(stream[i].Scale.z>.012f)stream[i].Scale=P(.001f,.001f,.01f);
                continue;
            }
            float span=(i<2?2.72f:4.19f);
            float x=.89f+span*Ease(k,0,.52f)+.92f*k;
            float y=.17f+1.245f*Ease(k,.0f,.31f)-.97f*Ease(k,.41f,.86f);
            float slope=6*Mathf.Clamp01(k/.52f)*(1-Mathf.Clamp01(k/.52f))/.52f;
            stream[i].Position=ship+P(s*x,y,8.58f-19*k);
            stream[i].Rotation=Quaternion.LookRotation(P(s*(span*slope+.92f),4.1f*Mathf.Cos(k*5.3f),-19));
            stream[i].Scale=P(.002f+.084f*env,.002f+.041f*env,.01f+env*(1.34f+3.68f*k));
        }
        for(int i=0;i<2;i++){
            float s=2*i-1;
            if(chart>.996f){
                if(wake[i].Scale.x>.001f)wake[i].Scale=P(.001f,.001f,.002f);
                continue;
            }
            if(!FlowDue(t,i+4,i))continue;
            var tip=ship+P(s*15.46f,.55f,-4.08f);
            var tail=tip+P(1.46f*s-6*sweep,.38f-5.3f*s*sweep,-(28+45*power+8*hit));
            var delta=tip-tail;
            wake[i].Position=(tip+tail)*.5f;
            wake[i].Rotation=Quaternion.LookRotation(delta);
            float w=.002f+(.012f+.061f*power+.048f*hit)*(1-chart);
            wake[i].Scale=P(w,w,delta.magnitude);
        }
        Exhaust(t,(.18f+.74f*power+.08f*hit-.20f*Settle(t,14.2f,15.98f))*(1-.926f*chart));
        rim.Position=ship+P(6-14*Ease(t,1.5f,9),10,6-11*Ease(t,6,12));
        key.Intensity=(305+425*hit)*(1-.78f*chart);
        rim.Intensity=(1190+190*power+205*hit)*(1-.5f*chart);
        // The background flows at a third of the apparent speed of the near
        // particles. At both ends the lane is out of the lit region before wrap.
        
        for(int i=0;i<slip.Length;i++){
            if(chart>.997f||t>15.87f||!FlowDue(t,6+i,i))continue;
            float phase=Mathf.Repeat(.243f+.33f*i+.117f*distance,1);
            slip[i].Position=ship+P(-14+14*i-6*sweep,-17-3.4f*i,97-194*phase);
        }
        for(int i=0;i<streak.Length;i++){
            float s=(i%2==0?-1:1);
            var ray=streak[i];
            if(i<2&&t>=4.08f&&t<5.76f){
                // Wing condensation builds once, then sheds aft in a single pass.
                float shock=Ease(t,4.1f,5.65f);
                var a=ship+P(s*(1.8f+7*shock),1.02f,9.6f-13.82f*shock);
                var b=a+P(s*(8.5f+6*shock),-.42f,-9.3f);
                ray.Position=(a+b)*.5f;
                ray.Rotation=Quaternion.LookRotation(b-a);
                ray.Scale=P(.002f+.109f*hit,.002f+.30f*hit,.01f+hit*(b-a).magnitude);
                continue;
            }
            if(i<2 && t>=5.76f && t<6.08f)ray.Rotation=Quaternion.identity;
            // Both leading rays stay on the camera clock. Spread the far
            // layers over alternating ticks. Only run a final scale reset on
            // invisible streaks, never stream their return to the starting point.
            if(i>=2 && t<15.75f&&!FlowDue(t,7+i,i%3))continue;
            float phase=Mathf.Repeat(distance*(.201f+.009f*i)+i*.381966f+.19f,1);
            float amp=Ease(phase,.045f,.24f)*(1-Ease(phase,.74f,.94f))*fadeout;
            if(i<2)amp*=1-Settle(t,3.79f,4.08f)+Settle(t,5.76f,6.15f);
            if(t>15.96f)continue;
            if(amp<.001f){
                if(ray.Scale.z>.03f)ray.Scale=P(.001f,.001f,.01f);
                continue;
            }
            float width=.001f+(.049f+.023f*power-.0022f*i)*amp;
            float side=s*(7.5f+2.13f*i);
            ray.Position=ship+P(side-1.81f*sweep,(i%4<2?s:-s)*(4.25f+.68f*i),91-182*phase);
            ray.Scale=P(width,width,.02f+amp*(4+18*power+i*.42f));
        }
    }
    void Timeline(float t){
        if(t>=CabinStart){Frame(t-Lead);return;}
        int n=t<SealStart?4:t<FlyStart?5:6;
        if(stage!=n){
            BeginSet(n);
            if(n==4)Brief(); else if(n==5)Insignia(); else FlyIn();
            Note("Stage "+n+" t="+t.ToString("F3")+" network="+items.Count);
        }
        if(n==4)Route(t);else if(n==5)Assemble(t-SealStart);else Cruise(t-FlyStart);
    }
    static Vector3 FullEye(float t,out Quaternion q){
        if(t>=CabinStart)return Eye(t-Lead,out q);
        if(t<SealStart){
            float a=Ease(t,0,SealStart);
            var at=table+P(0,.5f,-6+6*Ease(t,.17f,3.96f));
            var cam=table+P(-17.5f+19.45f*a,17+5*Ease(t,0,2.56f)-5.6f*Ease(t,2.27f,4.8f),-24+13.8f*a);
            q=Quaternion.LookRotation(at-cam);return cam;
        }
        if(t<FlyStart){
            q=Quaternion.identity;return SealEye(t-SealStart);
        }
        float v=Mathf.Min(16.18f,t-FlyStart);
        float S(float a,float b)=>Ease(v,a,b);
        float reveal=Holo(v);
        float rad=(Azimuth(v)-11.7f*reveal)*Mathf.Deg2Rad;
        // Ease in log distance. A linear dolly over 65m concentrates almost
        // the entire change in image size into the last few frames.
        float r=64*Mathf.Exp(-1.326f*S(-.24f,2.54f)+.426f*S(2.52f,5.7f)
            -.301f*S(5.7f,7.96f)+.574f*S(7.92f,11.2f)-.409f*S(11.18f,14.13f)
            -.929f*S(14.10f,16.36f));
        float y=9.7f-6.65f*S(-.15f,2.28f)+17.63f*S(2.26f,7.1f)
             -23.6f*S(7.08f,11.69f)+6.53f*S(11.66f,14.1f)-3.47f*S(14.09f,16.18f);
        float close=S(.04f,2.45f)-S(2.42f,5.57f);
        var focus=P(-1.25f*(S(4,6.4f)-S(6.4f,8.82f)),.075f+.56f*close,
            3.11f*close-2.64f*S(13.37f,16.12f));
        r=Mathf.Lerp(r,32+6*Ease(v,8.09f,10.45f),reveal);
        y=Mathf.Lerp(y,33.7f-6.85f*Ease(v,8.39f,10.56f),reveal);
        focus=Vector3.Lerp(focus,P(0,-2.8f,1.45f),reveal);
        var lens=P(r*Mathf.Sin(rad),y,r*Mathf.Cos(rad));
        var inv=Quaternion.Euler(0,0,-Bank(v)*(1-reveal));
        float dock=Settle(t-FlyStart,15.45f,16.965f);
        q=Quaternion.Slerp(Quaternion.LookRotation(inv*(focus-lens)),Quaternion.identity,dock);
        return Vector3.Lerp(ship+inv*lens,HatchEye,dock);
    }
}
