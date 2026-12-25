using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;

internal sealed partial class Briefing {
    readonly Block[] needle=new Block[4],lever=new Block[2];
    readonly Block[] pathLights=new Block[8],approach=new Block[2];
    LabApi.Features.Wrappers.LightSourceToy cabinWarm;
    int aisleMode;
    static float DeckPower(float t)=>90-38*Ease(t,-2.7f,3.45f);
    static float DeckVent(float t)=>Ease(t,1.14f,3.02f);
    static int BayCheck(float t)=>Mathf.Clamp((int)((t+2.38f)/1.046f)+1,0,4);
    void FlightDeck(float t){
        float vent=DeckVent(t),power=DeckPower(t);
        float roll=3.5f*(1-vent);
        horizon.Rotation=Quaternion.Euler(0,0,roll);
        int ok=BayCheck(t);
        int mode=ok+(vent>.94f?1:0);
        cabinWarm.Intensity=8+8*vent;
        for(int i=0;i<2;i++){
            int s=i*2-1;
            if(mode!=aisleMode){
                for(int j=0;j<4;j++)pathLights[4*i+j].Color=Tint(mode>4?0x7fffe0:j<ok?ice:0x925e38);
                throttle[i].Color=Tint(mode>4?ice:amber);
            }
            float thrust=(power-i)*.01f,fill=1.01f*thrust;
            throttle[i].Position=cabin+P(s*(.84f+fill*.5f),-.724f,4.004f);
            throttle[i].Scale=P(fill,.059f,.047f);
            lever[i].Position=cabin+P(s*.144f,-.749f,3.27f+.59f*(thrust-.34f));
            needle[2*i].Rotation=Spin(s*(84-153*thrust));
            needle[2*i+1].Rotation=Spin(s*(51-78*vent));
            // Runway strobes advance towards the windscreen in pairs.
            float k=Mathf.Repeat(.5f*i+(t+3)*.813f,1);
            approach[i].Position=cabin+P(0,.054f,9-3.28f*k);
            float v=.001f+Ease(k,0,.15f)*(1-Ease(k,.81f,1));
            approach[i].Scale=P(1,v,v);
        }
        aisleMode=mode;
    }
    void CabinDetails(){
        const int graphite=0x101c2c, rubber=0x0a1420;
        const int trim=0x617991, alloy=0x91a9bb, chalk=0xacc7d7;
        const int glass=0x112e45, teal=0x438da4, strap=0xb0834d;
        void B(float x,float y,float z,float w,float h,float d,int c,float pitch=0,float roll=0) =>
            Make(cabin+P(x,y,z),P(w,h,d),c,Quaternion.Euler(pitch,0,roll));

        // Three raised, continuous GOC letterforms on a blue bulkhead plate.
        B(0,.792f,4.894f,1.21f,.321f,.042f,0x0b356d);
        B(0,.635f,4.87f,1.21f,.013f,.012f,ice);
        for(int i=0;i<3;i++){
            float x=(i-1)*.274f;
            void Bar(float dx,float dy,float w,float h)=>
                B(x+dx,.794f+dy,4.853f,w,h,.014f,0xe1ffff);
            Bar(0,.091f,.194f,.033f);
            Bar(0,-.091f,.194f,.033f);
            Bar(-.081f,0,.032f,.168f);
            if(i==1)Bar(.081f,0,.032f,.168f);
            if(i==0){
                Bar(.081f,-.049f,.032f,.098f);
                Bar(.047f,-.004f,.10f,.032f);
            }
        }
        for(int s=-1;s<=1;s+=2)B(.502f*s,.798f,4.853f,.043f,.139f,.012f,amber,0,-17);
        // Collimated attitude sight at the windscreen.
        for(int a=-1;a<=1;a+=2){
            B(a*.257f,.276f,4.765f,.225f,.017f,.015f,ice);
            B(a*.139f,.242f,4.766f,.018f,.078f,.015f,ice);
            B(a*.056f,.277f,4.765f,.13f,.016f,.012f,amber,0,a*25);
        }
        // Recessed walkway between the two existing amber floor strips.
        B(0,-1.338f,-.47f,1.97f,.024f,6.86f,0x24364b);
        for(int j=0;j<4;j++){
            float z=-1.42f+1.09f*j;
            B(0,-1.321f,z,1.94f,.017f,.042f,graphite);
            for(int i=0;i<2;i++)pathLights[4*i+j]=Make(cabin+P((2*i-1)*.798f,-1.301f,z+.21f),P(.102f,.013f,.32f),ice);
        }

        // Night approach. A sky gap above the haze, two overlapping ridge
        // lines and a near apron give the forward move real parallax.
        B(0,-.32f,10.44f,23,1.55f,.14f,0x406792);
        B(0,.446f,10.32f,23,.034f,.05f,0x83bddd);
        B(0,.351f,10.30f,23,.139f,.07f,0x5788ad);
        B(-1.41f,-.428f,8.83f,3.88f,1.37f,.32f,0x203c58,0,-8);
        B(3.43f,-.423f,9.23f,5.9f,1.38f,.3f,0x233e5a,0,9);
        B(-3.7f,-.702f,7.94f,6.19f,1.19f,.36f,0x122438,0,-7);
        B(0,-.124f,7.67f,16,.25f,4.07f,0x0f2033);

        // Switch panel above the windscreen and air return grilles.
        B(0,1.43f,2.88f,1.12f,.19f,2.98f,graphite);
        B(0,1.32f,3.68f,.94f,.073f,1.13f,steel);
        for(int j=0;j<4;j++)
            B(0,1.318f,1.65f+j*.268f,.78f,.045f,.063f,trim);
        B(0,1.427f,-.405f,.93f,.146f,3.57f,graphite);
        B(0,1.356f,-.31f,.61f,.048f,2.94f,steel);
        for(int j=0;j<3;j++)
            B(0,1.32f,-1.31f+j*.97f,.37f,.034f,.49f,chalk);
        B(0,1.087f,5.08f,5.25f,.105f,.42f,graphite);
        for(int i=0;i<2;i++){
            var h=approach[i]=Make(cabin+P(0,.054f,9),Vector3.one,navy,moving:true,pivot:true);
            h.MovementSmoothing=63;
            for(int s=-1;s<=1;s+=2)Make(P(s*.88f,0,0),P(.13f,.043f,.38f),0x87e3fc,parent:h.Transform);
        }

        // The needle swings in front of the two-tone attitude card.
        B(0,-.628f,4.033f,.82f,.233f,.013f,glass);
        B(0,-.392f,4.033f,.82f,.232f,.013f,0x246584);
        B(0,-.228f,4.038f,1.11f,.065f,.144f,graphite);
        B(0,-.792f,4.038f,1.11f,.065f,.144f,graphite);
        B(0,-.318f,4.02f,.035f,.089f,.04f,chalk);
        B(0,-.698f,4.02f,.035f,.089f,.04f,chalk);
        // Throttle quadrant ends well ahead of the camera's forward stop.
        B(0,-1.127f,3.55f,.82f,.47f,1.16f,graphite);
        B(0,-.892f,3.55f,.76f,.075f,1.12f,steel);
        B(0,-1.106f,2.955f,.65f,.29f,.045f,navy);
        B(0,-1.064f,2.925f,.43f,.032f,.027f,teal);

        for(int s=-1;s<=1;s+=2){
            void S(float x,float y,float z,float w,float h,float d,int c,float pitch=0,float roll=0) =>
                B(s*x,y,z,w,h,d,c,pitch,s*roll);

            for(int j=0;j<4;j++)
                S(.88f,.021f,5.87f+.84f*j,.165f,.043f,.089f,j==0?amber:ice);
            S(1.95f,.058f,7.28f,.79f,.029f,.086f,0x86bed8);

            // Windscreen coaming, sun shades and the overhead switch banks.
            S(2.47f,.47f,5.18f,.19f,1.42f,.41f,steel,-13,17);
            S(1.59f,.977f,5.05f,1.83f,.16f,.29f,navy);
            S(1.59f,.896f,4.92f,1.72f,.034f,.049f,trim);
            S(.62f,1.4f,2.88f,.11f,.16f,2.98f,trim);
            for(int j=0;j<2;j++)
                S(.091f+.19f*j,1.248f,3.78f,.056f,.094f,.28f,j==1?amber:alloy,17);
            S(1.59f,-.148f,3.847f,1.93f,.096f,.085f,steel);

            // Retain a luminous rim around each pair of engine gauges.
            // Cylinder height in Unity is twice its local Y scale.
            S(1.35f,-.45f,3.976f,1.041f,.225f,.021f,0x08223a);
            for(int j=0;j<2;j++){
                float x=.963f+j*.23f;
                Make(cabin+P(s*x,-.45f,3.956f),P(.186f,.011f,.186f),j==0?ice:teal,Quaternion.Euler(90,0,0),disk:true);
                Make(cabin+P(s*x,-.45f,3.943f),P(.155f,.01f,.155f),graphite,Quaternion.Euler(90,0,0),disk:true);
                needle[2*((s+1)/2)+j]=Moving(cabin+P(s*x,-.45f,3.928f),P(.022f,.134f,.015f),j==0?chalk:amber);
            }
            S(1.334f,-.45f,3.958f,.016f,.182f,.021f,teal);
            for(int j=0;j<3;j++){
                float w=j==0?.386f:j==1?(s<0?.23f:.306f):.148f;
                S(1.398f+w*.5f,-.39f-.06f*j,3.953f,w,.026f,.029f,j==0?ice:j==1?teal:alloy);
            }
            // Two independent throttle slots, raised handles and detents.
            S(.344f,-.842f,3.54f,.05f,.055f,.99f,alloy);
            S(.144f,-.85f,3.515f,.105f,.05f,.78f,rubber);
            {
                var handle=lever[(s+1)/2]=Make(cabin+P(s*.144f,-.749f,3.51f),Vector3.one,navy,moving:true,pivot:true);
                Make(Vector3.zero,P(.045f,.24f,.066f),alloy,Quaternion.Euler(-21,0,0),parent:handle.Transform);
                Make(P(0,.112f,-.043f),P(.225f,.088f,.117f),rubber,parent:handle.Transform);
                Make(P(0,.119f,-.108f),P(.153f,.033f,.021f),amber,parent:handle.Transform);
            }
            for(int j=0;j<4;j+=2)
                S(.258f,-.843f,3.23f+.19f*j,.066f,.034f,.038f,teal);

            // Outboard seat rails, padded shell, dual shoulder harness and clasp.
            const float seat=1.81f;
            S(seat,-.97f,2.200f,.69f,.804f,.84f,steel);
            S(seat,-.18f,1.744f,.771f,1.036f,.202f,graphite,-9);
            S(seat,-.096f,1.651f,.555f,.706f,.063f,steel,-9);
            S(seat,.553f,1.624f,.524f,.285f,.241f,rubber,-7);
            for(int k=-1;k<=1;k+=2){
                S(seat+.359f*k,-.166f,1.779f,.108f,.918f,.282f,navy,-9);
                S(seat+.124f*k,-.069f,1.594f,.071f,.765f,.05f,strap,-9,-13*k);
            }
            S(seat,-.415f,1.620f,.166f,.124f,.074f,alloy,-9);

            // Ribs turn inwards at the roof. LEDs sit on the aft faces.
            for(int j=0;j<3;j++){
                float z=-1.87f+j*3.23f;
                if(j==2)S(2.48f,.26f,z,.37f,2.42f,.24f,steel);
                S(2.253f,1.123f,z,.212f,.976f,.257f,steel,0,42);
                if(j>0){
                    S(2.33f,.38f,z-.173f,.045f,.405f,.028f,chalk);
                }
                S(1.216f,1.447f,z,1.724f,.132f,.173f,steel);
            }
            S(1.755f,1.407f,.54f,.114f,.195f,9.025f,graphite);
            S(2.57f,-.205f,.601f,.209f,.125f,9.148f,steel);
            S(2.498f,-.203f,.601f,.114f,.051f,9.148f,teal);
            for(int j=0;j<2;j++){
                float z=-.255f+3.23f*j;
                S(2.63f,.34f,z,.128f,.925f,2.641f,steel);
                S(2.55f,.34f,z,.084f,.789f,2.465f,glass);
                S(2.492f,.747f,z,.081f,.051f,2.479f,alloy);
                S(2.477f,.003f,z,.084f,.042f,2.445f,teal);
                S(2.461f,1.096f,z,.217f,.044f,1.898f,chalk);
            }
            // Blue-white star, latitude marks and meridians in the two wall recesses.
            var face=Quaternion.Euler(0,s*90,0);
            var patch=cabin+P(2.449f*s,.34f,-.88f);
            S(2.487f,.34f,-.88f,.051f,.616f,.977f,0x0b2041);
            void Disc(float d,float z,int col)=>Make(patch+face*P(0,0,-z),
                P(d,.0018f,d),col,face*XY,disk:true);
            Disc(.568f,0,0xd9f6ff); Disc(.536f,.006f,0x134ca1);
            Disc(.387f,.012f,0x79bddc);Disc(.366f,.018f,0x103e81);
            for(int n=0;n<5;n++){
                var q=face*Spin(72*n);
                Make(patch+q*P(0,-.073f,-.034f),P(.457f,.024f,.012f),0xe1ffff,q);
            }
            for(int j=-1;j<=1;j+=2)
                S(2.442f,.34f,-.88f+j*.386f,.024f,.38f,.025f,ice);
        }
    }
 void Cabin(){
   Block B(float x,float y,float z,float w,float h,float d,int c,bool moving=false)=>Make(cabin+P(x,y,z),P(w,h,d),c,moving:moving);
   B(0,-1.47f,.8f,5.6f,.25f,10,0x354658);B(0,1.62f,.8f,5.6f,.25f,10,navy);
   // Open, split windscreen. The sky remains visible above the instrument brow.
   B(0,1.31f,5.32f,5.63f,.45f,.87f,steel);
   B(0,-.747f,4.92f,5.48f,1.23f,1.61f,0x263954);
   B(0,-.13f,4.38f,5.49f,.145f,1.01f,0x101d31);
   B(0,-.51f,4.085f,.96f,.51f,.1f,0x197a90);
   horizon=B(0,-.51f,4.02f,.78f,.031f,.03f,ice,true);
   for(int i=0;i<2;i++){
     int s=2*i-1;
     B(s*2.75f,0,.8f,.17f,3.2f,10,navy);
     B(s*1.6f,1.47f,.7f,.095f,.06f,9.45f,ice);
     B(s*1.06f,-1.32f,.74f,.047f,.028f,9.6f,amber);
     B(s*2.25f,-.77f,.77f,.86f,.2f,6.7f,0x283951);
     for(int n=0;n<2;n++)
       B(s*2.48f,.26f,-1.87f+n*3.23f,.37f,2.42f,.24f,steel);
     Make(cabin+P(s*1.71f,.52f,5.25f),P(.156f,1.74f,.32f),steel,Quaternion.Euler(-19,0,29*s));
     B(s*1.35f,-.55f,4.08f,1.29f,.65f,.12f,0x071d34);
     B(s*1.35f,-.45f,4.004f,1.083f,.257f,.047f,0x40ceff);
     throttle[i]=B(s*1.09f,-.724f,4.004f,.52f,.059f,.047f,amber,true);

   }
   CabinDetails();
   Lamp(cabin+P(-1.15f,.3f,-.7f),0x70bcff,10,6);
   cabinWarm=Lamp(cabin+P(1.18f,.12f,-1.6f),0xffb46f,8,5);
   Lamp(cabin+P(0,.75f,2.87f),0xb2e2ff,22,8);
   Lamp(cabin+P(0,.65f,-2.96f),0x8edfff,18,6);
   Lamp(cabin+P(-.2f,1.45f,6.52f),0x97d2ff,53,10);
   Lamp(cabin+P(0,.04f,-6.96f),0x9dceff,146,7);
 }

    static Vector3 cabin=>deck+P(-6,0,-61);
    Block horizon;
    readonly Block[] throttle=new Block[2];
    readonly System.Collections.Generic.List<LabApi.Features.Wrappers.AdminToy> interior=
        new System.Collections.Generic.List<LabApi.Features.Wrappers.AdminToy>(380);
    int onboard;
    bool buildingCabin,entered;
    // Fill the interior through the chase while the cabin is occluded.
    // Leave the projection colour sweeps and seal impact room on the wire.
    internal void StageCabin(float elapsed,float chase=0){
        if(onboard==interior.Count)return;
        // Warm the last third while the chart holds its final colour. The
        // 12.41–14.03 s insert interval excludes both high-write sweeps.
        float g= .15625f*Mathf.Clamp01((elapsed-.18f)/3.89f)
               +.125f*Mathf.Clamp01((elapsed-6.00f)/2.30f)
               +.40625f*Mathf.Clamp01((chase-.48f)/9.28f)
               +.3125f*Mathf.Clamp01((elapsed-12.41f)/1.62f);
        int desired=Mathf.Min(interior.Count,Mathf.Min(onboard+4,Mathf.CeilToInt(g*interior.Count)));
        while(onboard<desired)Register(interior[onboard++]);
        if(onboard==interior.Count)Note($"CABIN loaded={elapsed:F3}");
    }
    void RetireCabinPart(){
        int last=interior.Count-1;
        var b=interior[last];interior.RemoveAt(last);
        if(b!=null&&b.Base!=null){
            if(b.Base.netId!=0)b.Destroy();else UnityEngine.Object.Destroy(b.Base.gameObject);
        }
    }
    Vector3 Inside(float u,out Quaternion look,out string msg){
        msg=null;
        if(!entered){
            if(onboard!=interior.Count)throw new System.InvalidOperationException("Interior not ready");
            entered=true;Note($"CABIN at={u+WalkIn:F3} ready={onboard}");
        }
        // The public-address cue is already part of the single Opus track.
        // Keep each pair on one hint so the two languages change together.
        int page=u<1.10f?0:u<2.72f?1:2;
        if(lastLabel!=-8-page){
            bool emergency=isEmergencyBriefing!=null && isEmergencyBriefing();
            msg=CockpitInfo(page,emergency);
            lastLabel=-8-page;
            Note($"CABIN VO page={page} at={u:F3}");
        }
        int phase=(int)(u*12);
        if(phase!=lastFx){FlightDeck(u*1.34f-2.32f);lastFx=phase;}
        // The centre aisle is clear beyond the seat backs. The lens settles
        // at the instrument brow without backing through the closed pressure doors.
        float left=Settle(u,0,1.15f),right=Settle(u,1.06f,2.84f),lockOn=Settle(u,2.65f,3.91f);
        float sweep=.64f*(left-2*right+lockOn);
        float enter=Settle(u,-.37f,3.43f);
        var cam=cabin+P(-.43f*sweep,-.055f+.31f*enter-.27f*lockOn,-3.48f+5.69f*enter);
        var aim=cabin+P(1.45f*sweep,.08f-.27f*enter+.28f*lockOn,4.12f+.68f*lockOn);
        look=Quaternion.LookRotation(aim-cam);
        return cam;
    }
}
