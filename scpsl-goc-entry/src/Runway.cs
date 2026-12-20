using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    readonly Block[] streak=new Block[12], cloud=new Block[3], wake=new Block[2];
    LightSourceToy rim,blue;
    // The camera crosses the starboard bow, climbs over the port wing
    // and settles below the trailing edge. Azimuth never reverses.
    // Advance through the bow, wingtip and wake at three distinct rates.
    // Both the camera and the slipstream use the same continuous clock.
    static float FlightTime(float v)=>.39f*v+2.21f*Settle(v,-.02f,1.75f)+
        2.87f*Settle(v,3.88f,5.83f)+2.65f*Settle(v,8.72f,10.91f)+2.03f*Settle(v,13.16f,16.30f);
    static float Arc(float u)=>23-67*Settle(u,-.2f,6.35f)
                               -85*Settle(u,3.35f,10.7f)-51*Settle(u,8.28f,15.1f);
    static Vector3 TrackJet(float u){
        float sweep=Settle(u,.03f,10.4f);
        return ship+P(-8+10*sweep-2*Settle(u,9.2f,14.7f),
                1.65f-3.02f*Settle(u,2.7f,6.58f)+1.37f*Settle(u,7.4f,13.8f),
                -31+31*Settle(u,-3,15.8f));
    }
    static Quaternion Roll(float u){
        return Quaternion.Euler(-1.5f+6.4f*Settle(u,1.4f,5.4f)-8.5f*Settle(u,5.2f,9.4f)
                +3.6f*Settle(u,9.2f,14.9f),0,5-15*Settle(u,-.5f,2.98f)
                +29*Settle(u,2.78f,6.4f)-33*Settle(u,6.46f,10.72f)+14*Settle(u,10.64f,14.7f));
    }
    void FlyIn(){
        Plane();
        var p=ship;
        Note("Airframe actual="+items.Count+" specified="+HullCount);
        Ignite();
        for(int i=0;i<2;i++){
            wake[i]=Moving(p,P(.05f,.05f,.2f),0xacc7d7);

        }
        for(int i=0;i<streak.Length;i++)streak[i]=Moving(p,P(.01f,.01f,4),0xacc7d7);
        for(int i=0;i<3;i++)cloud[i]=Moving(p+P(0,-17,0),P(.01f,.01f,1),
            i==0?0x81a9ca:i==1?0x5a7b9f:0x6386a1,Quaternion.Euler(0,-19+13*i,0),true);
        Make(ship+P(0,-28,0),P(710,.25f,710),0x486280);
        Lamp(ship+P(-10,4,-19),0x8abff2,2390,178);
        rim=Lamp(p+P(-6,11,3),0xedfaff,1130,50);
        blue=Lamp(p+P(-5,-7,-2),0x8ecaff,720,43);
        key=Lamp(p+P(0,3,-8),0x7fd7ff,360,28);
    }
    static float Pulse(float u,float x)=>Ease(u,x-.29f,x)-Ease(u,x,x+.57f);
    void Cruise(float u){
        // Work in the aircraft frame. The hull is sent once and never streamed per frame.
        Vector3 root=ship;
        var q=Quaternion.identity;
        float real=u;
        float hit=Pulse(u,4.87f);
        float rush=.76f*Pulse(u,1.11f)+hit+.94f*Pulse(u,9.98f);
        float travel=u+1.2f*Settle(u,0,1.78f)+1.95f*Settle(u,3.6f,5.96f)+1.54f*Settle(u,8.64f,11.11f);
        u=FlightTime(u);
        for(int i=0;i<2;i++){
            float s=2*i-1, len=68+7*Mathf.Sin(2.41f*u)+26*rush;
            var tip=root+q*P(s*15.46f,.55f,-4.08f);
            var tail=ship+Quaternion.Inverse(Roll(u))*(TrackJet(u-.42f)-TrackJet(u)+Roll(u-.42f)*P(s*15.93f,.63f,-4.08f-len));
            var delta=tip-tail;
            wake[i].Position=(tip+tail)*.5f;
            wake[i].Rotation=Quaternion.LookRotation(delta);
            float w=.074f+.112f*rush;
            wake[i].Scale=P(w,w,delta.magnitude);
        }
        Exhaust(real,.84f+.16f*rush-.56f*Settle(real,12.2f,14.1f));
        rim.Position=root+P(6-14*Ease(u,1.3f,8),10,6-11*Ease(u,6,11));


        key.Intensity=305+1050*rush;
        rim.Intensity=1260+119*Mathf.Cos(1.72f*u)+335*hit;
        // Short billows and a distant shelf cross under the aircraft at
        // different depths. Scale out of view before wrapping in depth.
        for(int i=0;i<cloud.Length;i++){
            if(real>.1f && (((int)(real*30)+i)&1)!=0)continue;
            float k=Mathf.Repeat(.223f+.343f*i+travel*(1.154f-.138f*i),1);
            float fade=Ease(k,0,.19f)*(1-Ease(k,.78f,1));
            cloud[i].Position=root+P((i-1)*21+8*Mathf.Sin(.81f*u+3*i),-8.1f-4.33f*i,106-212*k);
            cloud[i].Scale=P(.1f+(37+12*i)*fade,.03f+(2.3f+.47f*i)*fade,.1f+(21+7*i)*fade);
        }
        // Keep the two leading shock fronts at 30 Hz. Update the ten shallow
        // peripheral trails in opposite banks. Skip hidden updates after fade-out.
        int tick=(int)(real*30);
        for(int i=0;i<streak.Length;i++){
            if(i>=2 && real>.08f && ((tick+i)&1)!=0 && real<14.36f)continue;
            if(real>14.55f)continue;
            float s=i%2==0?-1:1;
            float k=Mathf.Repeat(travel*(1.78f+.094f*i)+.419f*i+.39f*Ease(real,2,6),1);
            float fade=Ease(k,0,.17f)*(1-Ease(k,.71f,1));
            float w=.002f+(.062f-.0033f*i+.023f*rush)*fade*(1-Settle(real,12.8f,14.37f));
            if(i<2 && real>=4.53f && real<5.43f){
                // One expanding V of vapour, synchronized to the sound barrier.
                float z=Ease(real,4.53f,5.43f);
                Vector3 a=root+q*P(s*(.45f+14*z),.85f,10-26*z);
                Vector3 b=a+q*P(s*(9+12*z),1.08f,-13);
                streak[i].Position=(a+b)*.5f;
                streak[i].Rotation=Quaternion.LookRotation(b-a);
                streak[i].Scale=P(.01f+.31f*hit,.01f+.85f*hit,.03f+hit*(b-a).magnitude);
            }else{
                streak[i].Position=root+P(s*(5.6f+2*i+2.8f*Mathf.Cos(u+i)),(i%4<2?s:-s)*(3.85f+.63f*i),85-170*k);
                if(i<2 && real>=5.43f && real<5.7f)streak[i].Rotation=Quaternion.identity;
                streak[i].Scale=P(w,w,.06f+fade*(21+1.52f*i+17*rush));
            }
        }
    }
    void Timeline(float t){
        if(t>=Lead){Frame(t-Lead);return;}
        int n=t<2?4:t<12?5:6;
        if(stage!=n){
            BeginSet(n);
            if(n==4)Brief(); else if(n==5)Insignia(); else FlyIn();
            Note("Stage "+n+" t="+t.ToString("F3")+" network="+items.Count);
        }
        if(n==4)Route(t);else if(n==5)Assemble(t-2);else Cruise(t-12);
    }
    static Vector3 FullEye(float t,out Quaternion q){
        if(t>=Lead)return Eye(t-Lead,out q);
        if(t<2){
            float a=Ease(t,0,2.31f);
            var at=table+P(0,.5f,-3+3*a);
            var cam=table+P(-15+13*a,17+3*a,-21+9*a);
            q=Quaternion.LookRotation(at-cam);return cam;
        }
        if(t<12){
            q=Quaternion.identity;return SealEye(t-2);
        }
        float v=FlightTime(t-12);
        float K(float a,float b)=>Settle(v,a,b);
        float rad=Arc(v)*Mathf.Deg2Rad;
        float r=101-85.72f*K(-.29f,2.92f)+9.22f*K(2.93f,5.54f)
                 -9.8f*K(5.48f,7.1f)+18.65f*K(6.92f,10.35f)-13*K(10.25f,13.3f)
                 -12.83f*K(12.99f,16.55f);
        float y=15-11.7f*K(-.4f,2.95f)+17.4f*K(3.12f,7.32f)
                 -24.2f*K(7.17f,11.71f)+3.61f*K(11.72f,15.8f);
        Vector3 root=TrackJet(v);
        Vector3 lens=root+P(r*Mathf.Sin(rad),y,r*Mathf.Cos(rad));
        float close=K(.2f,2.89f)-K(2.85f,5.68f);
        Vector3 focus=root+P(-1.7f*(K(4,6)-K(6,8.1f)),.11f+.71f*close,
                                 4.15f*close-2.53f*K(12.62f,15.97f));
        // Both the eye and its focus must be expressed in the fixed hull frame.
        // The local camera path reproduces the original flight without moving every panel.
        var inv=Quaternion.Inverse(Roll(v));
        var localLens=inv*(lens-root);
        var localFocus=inv*(focus-root);
        q=Quaternion.LookRotation(localFocus-localLens);
        return ship+localLens;
    }
}
