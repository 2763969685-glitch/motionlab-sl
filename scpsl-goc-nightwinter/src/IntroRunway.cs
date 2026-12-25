using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
internal sealed partial class Briefing {
    readonly Block[] streak=new Block[2], wake=new Block[2];

    LightSourceToy rim,blue;
    readonly Block[] stream=new Block[2];
    // Integrate the same cubic ease that drives the instruments. Count distance,
    // not frames, so a late server update never restarts the wake or the camera.
    static float JetMach(float t)=>2.52f+1.92f*Ease(t,0,4.87f)-.36f*Ease(t,5,10.2f)
        -3.46f*Ease(t,10.45f,16.38f);
    static float FlowDistance(float t){
        float Integral(float a,float b){
            float f=Mathf.Clamp01((t-a)/(b-a));
            return (b-a)*f*f*f*(1-.5f*f)+Mathf.Max(0,t-b);
        }
        return 2.52f*t+1.92f*Integral(0,4.87f)-.36f*Integral(5,10.2f)-3.46f*Integral(10.45f,16.38f);
    }
    // A banking flyby, followed by an unbroken pursuit arc. The angular
    // velocity tapers at the tail. Radius and elevation have their own easing.
    static float Azimuth(float t)=>32-11.45f*t-28*Ease(t,.3f,8.8f)-8*Ease(t,8.5f,13.5f)
        +7.2f*Ease(t,13.2f,16.8f);
    static float Bank(float t)=>6.4f-8.8f*Settle(t,6.1f,11.65f)+2.4f*Settle(t,11.65f,15.95f);
    // Warm only the folded reticle, tiny particles and dark lamps. Keep
    // background planes and active lighting out of the other two shots.
    readonly System.Collections.Generic.List<AdminToy> standby=new System.Collections.Generic.List<AdminToy>(25);
    void WarmProjection(){
        int first=items.Count;
        warming=true;
        try{
            BuildLocator();
            BuildSlipstream();
        } finally {warming=false;}
        int added=items.Count-first;
        for(int i=first;i<items.Count;i++)standby.Add(items[i]);
        items.RemoveRange(first,added);
        Note("Tracking reserve="+added);
    }
    void BuildSlipstream(){
        var p=ship;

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
            {streak[i].MovementSmoothing=89;streak[i].SyncInterval=.078f;}
        }
    }
    void FlyIn(){
        System.Array.Clear(flowKeys,0,flowKeys.Length);
        // Cold path if a late server frame skipped the entire title window.
        if(standby.Count==0){BuildLocator();BuildSlipstream();}
        else{items.AddRange(standby);standby.Clear();}
        Projector();
        var p=ship;
        Make(ship+P(0,-28,0),P(274,.25f,162),0x486280);
        Lamp(ship+P(-10,4,-19),0x8abff2,2390,178);
        rim=Lamp(p+P(-6,11,3),0xedfaff,1130,50);
        blue=Lamp(p+P(-5,-7,-2),0x8ecaff,875,43);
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
        float power=mach/4.44f;
        float sweep=Mathf.Sin(Bank(t)*Mathf.Deg2Rad);
        // Dissolve the thin contrails before scan acquisition and bring
        // them back as the map clears. The ship itself never changes rate.
        float tracking=Settle(t,5.5f,5.96f)-Settle(t,11.35f,12.10f);
        float fadeout=(1-Settle(t,13.8f,15.87f))*(1-tracking);
        // Trace paired flow over the shoulders and down the swept wing.
        // Path tangents turn the stream from the nose to the slipstream.
        for(int i=0;i<stream.Length;i++){
            int s=i%2==0?-1:1;
            float k=Mathf.Repeat(distance*.165f+(i>=2?.5f:0),1);
            float env=Settle(k,0,.16f)*(1-Settle(k,.64f,.99f))*Settle(t,.64f,2.3f)*(1-Settle(t,9.2f,11.8f));
            // The stream tips become invisible before wrapping. Do not
            // broadcast their off-screen path or update both pairs together.
            if(t<.60f || !FlowDue(t,i,i/2))continue;
            env*=1-tracking;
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
            if(tracking>.996f){
                if(wake[i].Scale.x>.001f)wake[i].Scale=P(.001f,.001f,.002f);
                continue;
            }
            if(!FlowDue(t,i+4,i))continue;
            var tip=ship+P(s*15.46f,.55f,-4.08f);
            var tail=tip+P(1.46f*s-6*sweep,.38f-5.3f*s*sweep,-(28+45*power+8*hit));
            var delta=tip-tail;
            wake[i].Position=(tip+tail)*.5f;
            wake[i].Rotation=Quaternion.LookRotation(delta);
            float w=.002f+(.012f+.061f*power+.048f*hit)*(1-tracking);
            wake[i].Scale=P(w,w,delta.magnitude);
        }
        // At map scale the exhaust is a few pixels. Hold its projected
        // plume through the lock instead of streaming subpixel flicker.
        if(chart<.998f)thrust(t,(.18f+.74f*power+.08f*hit-.20f*Settle(t,14.2f,15.98f))*(1-.926f*chart));
        rim.Position=ship+P(6-14*Ease(t,1.5f,9),10,6-11*Ease(t,6,12));
        key.Intensity=(362+405*hit)*(1-.78f*chart);
        rim.Intensity=(1310+205*power+184*hit)*(1-.5f*chart);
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
            if(t<15.75f&&!FlowDue(t,7+i,i%3))continue;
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

        // Bring the new lamps and the hatch online just before the cut.
        // Both sets live at separate locations. The seal is frozen for the last 0.2 s.
        int n=t<SealStart?4:t<WarmCut?5:6;
        if(n==6)t=Mathf.Max(t,Cut+Omit);
        if(stage!=n){
            BeginSet(n);
            if(n==4)Brief(); else if(n==5)Insignia(); else FlyIn();
            Note("Stage "+n+" t="+t.ToString("F3")+" network="+items.Count);
        }
        if(n==4)Route(t);else if(n==5)Assemble(t-SealStart);else Cruise(t-FlyStart);
    }
    static Vector3 FullEye(float t,out Quaternion q){

        if(t<SealStart){
            float push=Settle(t,1.27f,4.47f),pan=Ease(t,0,3.9f);
            var at=table+P(-2.45f*(1-pan),.48f,-.45f+.45f*pan);
            var cam=table+P(-4.6f+6.84f*pan,14.82f-5.31f*push,-19.58f+12.81f*push);
            q=Quaternion.LookRotation(at-cam);return cam;
        }
        if(t<FlyStart){
            q=Quaternion.identity;return SealEye(t-SealStart);
        }
        float v=Mathf.Min(16.18f,t-FlyStart);
        float S(float a,float b)=>Ease(v,a,b);
        float reveal=Settle(v,5.79f,6.96f)-Settle(v,9.86f,11.99f);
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
        // A short radial pull at scan onset, followed by a held wide
        // orbit. Keep both wing tips inside the matte at maximum bank.
        r=Mathf.Lerp(r*(.83f+.31f*Ease(v,9.8f,11.67f)),30+6*Ease(v,7.1f,10.45f),reveal);
        y=Mathf.Lerp(y-3.45f*(1-Ease(v,6,9)),30.5f-6*Ease(v,7.1f,10.56f),reveal);
        focus=Vector3.Lerp(focus,P(-1.49f,-1.05f,-1.83f),reveal);
        var lens=P(r*Mathf.Sin(rad),y,r*Mathf.Cos(rad));
        var inv=Quaternion.Euler(0,0,-Bank(v)*(1-reveal));
        float dock=Settle(t-FlyStart,15.57f,16.96f);
        q=Quaternion.Slerp(Quaternion.LookRotation(inv*(focus-lens)),Quaternion.identity,dock);
        return Vector3.Lerp(ship+inv*lens,HatchEye,dock);
    }
}
