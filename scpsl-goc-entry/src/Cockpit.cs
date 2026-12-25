using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;

public sealed partial class GocLive {
    readonly Block[] innerGate=new Block[2],needle=new Block[4],lever=new Block[2];
    readonly Block[] pathLights=new Block[8],approach=new Block[2];
    LabApi.Features.Wrappers.LightSourceToy cabinWarm;
    int aisleMode;
    // Interior faces line up with the centre belt and catches on the external hatch.
    // Their child panels travel on just two channels.
    void CabinGate(){
        aisleMode=-1;
        for(int i=0;i<2;i++){
            int s=2*i-1;
            // The mechanical gauges move slowly. Leave the sliding panels,
            // rolling horizon and moving light paths on the fast channel.
            lever[i].SyncInterval=.063f;lever[i].MovementSmoothing=89;
            throttle[i].SyncInterval=.063f;throttle[i].MovementSmoothing=89;
            for(int j=0;j<2;j++){
                needle[2*i+j].SyncInterval=.063f;
                needle[2*i+j].MovementSmoothing=89;
            }
            var door=innerGate[i]=Make(ship+P(s,-.21f,-3.774f),Vector3.one,navy,moving:true,pivot:true);
            door.MovementSmoothing=37;
            void Leaf(float x,float y,float z,float w,float h,int ink,float roll=0,float depth=.032f)=>
                Make(P((x-1)*s,y,-z),P(w,h,depth),ink,Quaternion.Euler(0,0,roll*s),parent:door.Transform);
            Leaf(1.00f,0,.058f,2.002f,3.12f,0x405b75);
            Leaf(.875f,0,.121f,1.53f,.466f,0x10243a);
            Leaf(.956f,0,.156f,1.149f,.195f,0x14587c);
            Leaf(1.071f,.03f,.18f,.814f,.037f,ice);
            Leaf(.069f,0,.111f,.129f,2.05f,0x0b1829);
            Leaf(.074f,0,.157f,.029f,1.832f,amber);
            Leaf(.203f,0,.196f,.388f,.406f,0x14273b,0,.064f);
            Leaf(.179f,0,.235f,.319f,.209f,0x8296a9,0,.036f);
            Leaf(.174f,0,.259f,.167f,.069f,amber,0,.019f);
            for(int k=-1;k<=1;k+=2)Leaf(.981f,-.014f+k*.623f,.118f,.937f,.066f,0x87a3b8,-k*38,.046f);
        }
    }
    static float DeckPower(float t)=>90-38*Ease(t,-2.7f,3.45f);
    static float DeckVent(float t)=>Ease(t,1.14f,3.02f);
    static int BayCheck(float t)=>Mathf.Clamp((int)((t+2.38f)/1.046f)+1,0,4);
    void FlightDeck(float t){
        float gate=Settle(t,-2.93f,-2.17f)-Settle(t,2.97f,3.72f);
        float vent=DeckVent(t),power=DeckPower(t);
        float roll=(9.7f*Mathf.Sin(t*1.81f+.59f)+2.1f)*(1-vent);
        horizon.Rotation=Quaternion.Euler(0,0,roll);
        int ok=BayCheck(t);
        int mode=ok+(vent>.94f?1:0);
        cabinWarm.Intensity=8+8*vent;
        for(int i=0;i<2;i++){
            int s=i*2-1;
            if(t<-1.95f||t>2.87f)
                innerGate[i].Position=ship+P(s*(1+2.16f*gate),-.21f,-3.774f);
            if(mode!=aisleMode){
                for(int j=0;j<4;j++)pathLights[4*i+j].Color=Tint(mode>4?0x7fffe0:j<ok?ice:0x925e38);
                throttle[i].Color=Tint(mode>4?ice:amber);
            }
            float thrust=(power-i)*.01f,fill=1.01f*thrust;
            throttle[i].Position=ship+P(s*(.84f+fill*.5f),-.724f,4.004f);
            throttle[i].Scale=P(fill,.059f,.047f);
            lever[i].Position=ship+P(s*.144f,-.749f,3.27f+.59f*(thrust-.34f));
            needle[2*i].Rotation=Spin(s*(84-153*thrust));
            needle[2*i+1].Rotation=Spin(s*(51-78*vent));
            // Runway strobes advance towards the windscreen in pairs.
            float k=Mathf.Repeat(.5f*i+(t+3)*.813f,1);
            approach[i].Position=ship+P(0,.054f,9-3.28f*k);
            float v=.001f+Ease(k,0,.15f)*(1-Ease(k,.81f,1));
            approach[i].Scale=P(1,v,v);
        }
        aisleMode=mode;
    }
    void CabinDetails(){
        const int graphite=0x101c2c, rubber=0x0a1420, fabric=0x294054;
        const int trim=0x617991, alloy=0x91a9bb, chalk=0xacc7d7;
        const int glass=0x112e45, teal=0x438da4, strap=0xb0834d;
        void B(float x,float y,float z,float w,float h,float d,int c,float pitch=0,float roll=0) =>
            Scenery(ship+P(x,y,z),P(w,h,d),c,Quaternion.Euler(pitch,0,roll));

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
            for(int j=0;j<3;j++)B(a*.46f,.119f+.153f*j,4.782f,j==1?.106f:.053f,.014f,.017f,j==1?chalk:teal);
            B(a*.056f,.277f,4.765f,.13f,.016f,.012f,amber,0,a*25);
        }
        // Recessed walkway between the two existing amber floor strips.
        B(0,-1.338f,-.47f,1.97f,.024f,6.86f,0x24364b);
        for(int j=0;j<4;j++){
            float z=-1.42f+1.09f*j;
            B(0,-1.321f,z,1.94f,.017f,.042f,graphite);
            if(!planning)for(int i=0;i<2;i++)pathLights[4*i+j]=Make(ship+P((2*i-1)*.798f,-1.301f,z+.21f),P(.102f,.013f,.32f),ice);
        }

        // Night approach. A sky gap above the haze, two overlapping ridge
        // lines and a near apron give the forward move real parallax.
        B(0,-.32f,10.44f,23,1.55f,.14f,0x406792);
        B(0,.446f,10.32f,23,.034f,.05f,0x83bddd);
        B(0,.351f,10.30f,23,.139f,.07f,0x5788ad);
        B(-3.96f,.982f,9.62f,3.25f,.033f,.09f,0x5686a7,0,2);
        B(2.44f,1.19f,9.35f,2.54f,.037f,.09f,0x436886,0,-3);
        B(3.57f,1.034f,9.32f,1.88f,.019f,.09f,0x5884a1,0,-3);
        B(-4.54f,-.364f,9.02f,9.4f,1.49f,.3f,0x1d3552,0,-6);
        B(-1.41f,-.428f,8.83f,3.88f,1.37f,.32f,0x203c58,0,-8);
        B(3.43f,-.423f,9.23f,5.9f,1.38f,.3f,0x233e5a,0,9);
        B(5.58f,-.631f,8.53f,7.54f,1.25f,.29f,0x13253b,0,8);
        B(-3.7f,-.702f,7.94f,6.19f,1.19f,.36f,0x122438,0,-7);
        B(0,-.124f,7.67f,16,.25f,4.07f,0x0f2033);

        // Switch panel above the windscreen and air return grilles.
        B(0,1.43f,2.88f,1.12f,.19f,2.98f,graphite);
        B(0,1.32f,3.68f,.94f,.073f,1.13f,steel);
        B(0,1.28f,3.29f,.76f,.038f,.094f,glass);
        B(0,1.25f,3.29f,.32f,.029f,.042f,ice);
        for(int j=0;j<4;j++)
            B(0,1.318f,1.65f+j*.268f,.78f,.045f,.063f,trim);
        B(0,1.427f,-.405f,.93f,.146f,3.57f,graphite);
        B(0,1.356f,-.31f,.61f,.048f,2.94f,steel);
        for(int j=0;j<3;j++)
            B(0,1.32f,-1.31f+j*.97f,.37f,.034f,.49f,chalk);
        B(0,1.087f,5.08f,5.25f,.105f,.42f,graphite);
        if(!planning)for(int i=0;i<2;i++){
            var h=approach[i]=Make(ship+P(0,.054f,9),Vector3.one,navy,moving:true,pivot:true);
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
            S(1.35f,-.103f,3.79f,1.32f,.031f,.049f,alloy);

            // Bezels and soft keys lie outside the live bar and display areas.
            S(.515f,-.51f,4.039f,.069f,.525f,.134f,graphite);
            S(.43f,-.51f,4.023f,.038f,.224f,.045f,teal);
            S(.19f,-.366f,4.016f,.125f,.021f,.045f,chalk);
            S(.19f,-.654f,4.016f,.125f,.021f,.045f,chalk);
            S(.079f,-.493f,3.987f,.148f,.026f,.019f,amber,0,14);
            S(.17f,-.476f,3.987f,.061f,.026f,.019f,chalk);
            S(.628f,-.519f,4.054f,.115f,.524f,.133f,steel);
            for(int j=0;j<3;j++)
                S(.628f,-.365f-.151f*j,3.969f,.07f,.083f,.058f,j==1?ice:alloy);
            S(1.35f,-.25f,4.012f,1.29f,.052f,.086f,trim);
            S(1.35f,-.847f,4.012f,1.29f,.053f,.086f,trim);
            S(1.35f,-.645f,4.008f,1.07f,.022f,.047f,teal);
            S(.757f,-.49f,4.006f,.052f,.063f,.051f,alloy);
            S(1.945f,-.49f,4.006f,.052f,.063f,.051f,trim);

            // Retain a luminous rim around each pair of engine gauges.
            // Cylinder height in Unity is twice its local Y scale.
            S(1.35f,-.45f,3.976f,1.041f,.225f,.021f,0x08223a);
            for(int j=0;j<2;j++){
                float x=.963f+j*.23f;
                Scenery(ship+P(s*x,-.45f,3.956f),P(.186f,.011f,.186f),j==0?ice:teal,Quaternion.Euler(90,0,0),disk:true);
                Scenery(ship+P(s*x,-.45f,3.943f),P(.155f,.01f,.155f),graphite,Quaternion.Euler(90,0,0),disk:true);
                if(!planning)needle[2*((s+1)/2)+j]=Moving(ship+P(s*x,-.45f,3.928f),P(.022f,.134f,.015f),j==0?chalk:amber);
            }
            S(1.334f,-.45f,3.958f,.016f,.182f,.021f,teal);
            for(int j=0;j<3;j++){
                float w=j==0?.386f:j==1?(s<0?.23f:.306f):.148f;
                S(1.398f+w*.5f,-.39f-.06f*j,3.953f,w,.026f,.029f,j==0?ice:j==1?teal:alloy);
            }
            S(2.308f,-.5f,4.068f,.535f,.56f,.129f,graphite);
            S(2.308f,-.352f,3.989f,.423f,.112f,.044f,teal);
            S(2.153f,-.487f,3.976f,.079f,.085f,.082f,alloy);
            S(2.37f,-.487f,3.976f,.079f,.085f,.082f,amber);

            // Two independent throttle slots, raised handles and detents.
            S(.344f,-.842f,3.54f,.05f,.055f,.99f,alloy);
            S(.144f,-.85f,3.515f,.105f,.05f,.78f,rubber);
            if(!planning){
                var handle=lever[(s+1)/2]=Make(ship+P(s*.144f,-.749f,3.51f),Vector3.one,navy,moving:true,pivot:true);
                Make(Vector3.zero,P(.045f,.24f,.066f),alloy,Quaternion.Euler(-21,0,0),parent:handle.Transform);
                Make(P(0,.112f,-.043f),P(.225f,.088f,.117f),rubber,parent:handle.Transform);
                Make(P(0,.119f,-.108f),P(.153f,.033f,.021f),amber,parent:handle.Transform);
            }
            for(int j=0;j<4;j+=2)
                S(.258f,-.843f,3.23f+.19f*j,.066f,.034f,.038f,teal);

            // Rudder pedals and a low, open-topped control yoke.
            const float shaft=1.53f;
            S(shaft,-1.049f,3.49f,.16f,.51f,.138f,graphite,-15);
            S(shaft,-.821f,3.344f,.155f,.152f,.22f,trim);
            S(shaft,-.826f,3.215f,.31f,.164f,.106f,graphite);
            S(shaft,-.818f,3.151f,.127f,.06f,.038f,alloy);
            for(int k=-1;k<=1;k+=2){
                S(shaft+.228f*k,-.839f,3.228f,.251f,.077f,.077f,trim,0,13*k);
                S(shaft+.35f*k,-.729f,3.218f,.095f,.237f,.123f,rubber,-9,-7*k);
                S(shaft+.36f*k,-.617f,3.201f,.082f,.045f,.101f,k==1?amber:alloy);
            }

            // Outboard seat rails, padded shell, dual shoulder harness and clasp.
            const float seat=1.81f;
            S(seat,-1.029f,2.200f,.57f,.636f,.71f,steel);
            S(seat,-.705f,2.220f,.843f,.16f,.952f,graphite);
            S(seat,-.58f,2.240f,.77f,.139f,.875f,fabric);
            S(seat,-.18f,1.744f,.771f,1.036f,.202f,graphite,-9);
            S(seat,-.096f,1.651f,.555f,.706f,.063f,steel,-9);
            S(seat,.407f,1.650f,.243f,.177f,.108f,alloy);
            S(seat,.553f,1.624f,.524f,.285f,.241f,rubber,-7);
            S(seat,.536f,1.492f,.258f,.041f,.042f,trim);
            S(seat-.403f,-.533f,2.165f,.083f,.265f,.18f,steel);
            S(seat-.403f,-.379f,2.190f,.115f,.096f,.584f,rubber);
            for(int k=-1;k<=1;k+=2){
                S(seat+.359f*k,-.166f,1.779f,.108f,.918f,.282f,navy,-9);
                S(seat+.124f*k,-.069f,1.594f,.071f,.765f,.05f,strap,-9,-13*k);
            }
            S(seat,-.415f,1.620f,.166f,.124f,.074f,alloy,-9);
            S(seat,-.415f,1.573f,.073f,.071f,.037f,amber,-9);

            // Outboard control shelf and the two banks of guarded switches.
            S(2.349f,-.64f,3.4f,.604f,.111f,1.182f,graphite);
            S(2.349f,-.577f,3.723f,.49f,.043f,.301f,glass);
            S(2.349f,-.548f,3.723f,.378f,.027f,.076f,ice);
            for(int j=0;j<2;j++){
                S(2.223f,-.549f,2.963f+.30f*j,.137f,.091f,.087f,j==0?amber:trim);
                S(2.451f,-.549f,2.963f+.30f*j,.135f,.091f,.087f,j==1?chalk:steel);
            }
            S(2.228f,-.622f,-.25f,.685f,.146f,2.365f,graphite);
            S(2.074f,-.545f,-.24f,.076f,.043f,2.096f,trim);
            S(2.318f,-.507f,-.295f,.238f,.108f,.098f,amber,-18);

            // Ribs turn inwards at the roof. LEDs sit on the aft faces.
            for(int j=0;j<3;j++){
                float z=-1.87f+j*3.23f;
                if(j==2)S(2.48f,.26f,z,.37f,2.42f,.24f,steel);
                S(2.253f,1.123f,z,.212f,.976f,.257f,steel,0,42);
                S(2.229f,1.096f,z-.142f,.089f,.74f,.039f,trim,0,42);
                if(j>0){
                    S(2.33f,.38f,z-.139f,.117f,.53f,.051f,graphite);
                    S(2.33f,.38f,z-.173f,.045f,.405f,.028f,chalk);
                }
                S(1.216f,1.447f,z,1.724f,.132f,.173f,steel);
            }
            S(1.755f,1.407f,.54f,.114f,.195f,9.025f,graphite);
            S(2.599f,.914f,.507f,.163f,.123f,8.928f,trim);
            S(2.57f,-.205f,.601f,.209f,.125f,9.148f,steel);
            S(2.498f,-.203f,.601f,.114f,.051f,9.148f,teal);
            for(int j=0;j<2;j++){
                float z=-.255f+3.23f*j;
                S(2.63f,.34f,z,.128f,.925f,2.641f,steel);
                S(2.55f,.34f,z,.084f,.789f,2.465f,glass);
                S(2.498f,.35f,z,.079f,.82f,.083f,trim);
                S(2.492f,.747f,z,.081f,.051f,2.479f,alloy);
                S(2.477f,.003f,z,.084f,.042f,2.445f,teal);
                S(2.487f,1.181f,z,.353f,.143f,2.028f,graphite);
                S(2.461f,1.096f,z,.217f,.044f,1.898f,chalk);
            }
            // Blue-white star, latitude marks and meridians in the two wall recesses.
            var face=Quaternion.Euler(0,s*90,0);
            var patch=ship+P(2.449f*s,.34f,-.88f);
            S(2.487f,.34f,-.88f,.051f,.616f,.977f,0x0b2041);
            void Disc(float d,float z,int col)=>Scenery(patch+face*P(0,0,-z),
                P(d,.0018f,d),col,face*XY,disk:true);
            Disc(.568f,0,0xd9f6ff); Disc(.536f,.006f,0x134ca1);
            Disc(.387f,.012f,0x79bddc);Disc(.366f,.018f,0x103e81);
            for(int n=0;n<3;n++)
                Scenery(patch+face*P(0,0,-.024f),P(.361f,.009f,.005f),teal,face*Spin(60*n));
            for(int n=0;n<5;n++){
                var q=face*Spin(72*n);
                Scenery(patch+q*P(0,-.073f,-.034f),P(.457f,.024f,.012f),0xe1ffff,q);
            }
            for(int j=-1;j<=1;j+=2)
                S(2.442f,.34f,-.88f+j*.386f,.024f,.38f,.025f,ice);
            // Aft power distribution rack and a smaller repeater ahead of
            // the seats. Both panels are inset between the structural ribs.
            S(2.448f,.335f,.378f,.164f,.606f,.943f,graphite);
            S(2.349f,.505f,.378f,.045f,.128f,.765f,steel);
            for(int j=0;j<3;j++){
                S(2.317f,.505f,.112f+.265f*j,.031f,.059f,.154f,j==1?amber:ice);
                S(2.347f,.15f+.085f*j,.378f,.062f,.038f,.745f,trim);
            }
            S(2.454f,.347f,3.61f,.183f,.572f,.927f,graphite);
            S(2.345f,.412f,3.61f,.05f,.274f,.743f,0x235779);
            for(int j=0;j<3;j++)
                S(2.306f,.329f+.076f*j,3.724f-.055f*j,.036f,.025f,.35f+.11f*j,j==1?ice:alloy);
        }
    }
}
