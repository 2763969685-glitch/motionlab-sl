using UnityEngine;

public sealed partial class GocLive {
    void CabinDetails(){
        const int graphite=0x101c2c, rubber=0x0a1420, fabric=0x294054;
        const int trim=0x617991, alloy=0x91a9bb, chalk=0xacc7d7;
        const int glass=0x112e45, teal=0x438da4, strap=0xb0834d;
        void B(float x,float y,float z,float w,float h,float d,int c,float pitch=0,float roll=0) =>
            Make(ship+P(x,y,z),P(w,h,d),c,Quaternion.Euler(pitch,0,roll));

        // Recessed walkway between the two existing amber floor strips.
        B(0,-1.338f,-.47f,1.97f,.024f,6.86f,0x24364b);
        for(int j=0;j<9;j++)
            B(0,-1.321f,-3.74f+.81f*j,1.94f,.017f,.042f,graphite);

        // Switch panel above the windscreen and air return grilles.
        B(0,1.43f,2.88f,1.12f,.19f,2.98f,graphite);
        B(0,1.32f,3.68f,.94f,.073f,1.13f,steel);
        B(0,1.28f,3.29f,.76f,.038f,.094f,glass);
        B(0,1.25f,3.29f,.32f,.029f,.042f,ice);
        for(int j=0;j<6;j++)
            B(0,1.318f,1.65f+j*.17f,.78f,.045f,.063f,trim);
        B(0,1.087f,5.08f,5.25f,.105f,.42f,graphite);
        B(0,.51f,5.225f,.055f,1.07f,.074f,trim);
        B(0,.006f,5.13f,.34f,.135f,.38f,steel);

        // Leave the full sweep of the existing attitude indicator clear.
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

            // Windscreen coaming, sun shades and the overhead switch banks.
            S(2.47f,.47f,5.18f,.19f,1.42f,.41f,steel,-13,17);
            S(2.56f,.48f,4.71f,.24f,1.11f,.45f,graphite);
            S(1.59f,.977f,5.05f,1.83f,.16f,.29f,navy);
            S(1.59f,.896f,4.92f,1.72f,.034f,.049f,trim);
            S(.62f,1.4f,2.88f,.11f,.16f,2.98f,trim);
            for(int j=0;j<4;j+=2)
                S(.091f+.095f*j,1.248f,3.78f,.056f,.094f,.28f,j==1?amber:alloy,17);
            S(1.59f,-.148f,3.847f,1.93f,.096f,.085f,steel);
            S(1.35f,-.103f,3.79f,1.32f,.031f,.049f,alloy);

            // Bezels and soft keys lie outside the live bar and display areas.
            S(.515f,-.51f,4.039f,.069f,.525f,.134f,graphite);
            S(.43f,-.51f,4.023f,.038f,.224f,.045f,teal);
            S(.19f,-.366f,4.023f,.125f,.021f,.045f,chalk);
            S(.19f,-.654f,4.023f,.125f,.021f,.045f,chalk);
            S(.628f,-.519f,4.054f,.115f,.524f,.133f,steel);
            for(int j=0;j<3;j++)
                S(.628f,-.365f-.151f*j,3.969f,.07f,.083f,.058f,j==1?ice:alloy);
            S(1.35f,-.25f,4.012f,1.29f,.052f,.086f,trim);
            S(1.35f,-.847f,4.012f,1.29f,.053f,.086f,trim);
            S(1.35f,-.645f,4.008f,1.07f,.022f,.047f,teal);
            for(int j=1;j<2;j++){
                S(.757f,-.375f-.115f*j,4.006f,.052f,.063f,.051f,alloy);
                S(1.945f,-.375f-.115f*j,4.006f,.052f,.063f,.051f,j==0?amber:trim);
            }
            S(2.308f,-.5f,4.068f,.535f,.56f,.129f,graphite);
            S(2.308f,-.352f,3.989f,.423f,.112f,.044f,teal);
            for(int j=0;j<4;j+=2){
                S(2.14f+.11f*j,-.5f,3.976f,.072f,.075f,.082f,j==2?amber:alloy);
                S(2.14f+.11f*j,-.665f,3.976f,.067f,.118f,.091f,steel,22);
            }

            // Two independent throttle slots, raised handles and detents.
            S(.344f,-.842f,3.54f,.05f,.055f,.99f,alloy);
            S(.144f,-.85f,3.515f,.105f,.05f,.78f,rubber);
            S(.144f,-.749f,3.51f,.045f,.24f,.066f,alloy,-21);
            S(.144f,-.637f,3.467f,.225f,.088f,.117f,rubber);
            S(.144f,-.63f,3.402f,.153f,.033f,.021f,amber);
            for(int j=0;j<4;j+=2)
                S(.258f,-.843f,3.23f+.19f*j,.066f,.034f,.038f,teal);

            // Rudder pedals and a low, open-topped control yoke.
            S(1.77f,-1.3f,3.54f,1.05f,.118f,1.1f,steel);
            S(1.77f,-1.122f,3.49f,.16f,.36f,.138f,graphite,-15);
            S(1.77f,-.97f,3.344f,.155f,.152f,.22f,trim);
            S(1.77f,-.975f,3.215f,.31f,.164f,.106f,graphite);
            S(1.77f,-.967f,3.151f,.127f,.06f,.038f,alloy);
            for(int k=-1;k<=1;k+=2){
                S(1.77f+.228f*k,-.988f,3.228f,.251f,.077f,.077f,trim,0,13*k);
                S(1.77f+.35f*k,-.878f,3.218f,.095f,.237f,.123f,rubber,-9,-7*k);
                S(1.77f+.36f*k,-.766f,3.201f,.082f,.045f,.101f,k==1?amber:alloy);
            }

            // Outboard seat rails, padded shell, dual shoulder harness and clasp.
            const float seat=2.09f;
            S(seat,-1.29f,2.156f,.78f,.136f,1.3f,graphite);
            S(seat,-1,2.200f,.52f,.52f,.62f,steel);
            S(seat,-.705f,2.220f,.843f,.16f,.952f,graphite);
            S(seat,-.58f,2.240f,.77f,.139f,.875f,fabric);
            S(seat,-.18f,1.744f,.771f,1.036f,.202f,graphite,-9);
            S(seat,-.148f,1.866f,.672f,.926f,.15f,fabric,-9);
            S(seat,-.096f,1.651f,.555f,.706f,.063f,steel,-9);
            S(seat,.407f,1.650f,.243f,.177f,.108f,alloy);
            S(seat,.553f,1.624f,.524f,.285f,.241f,rubber,-7);
            S(seat,.557f,1.735f,.448f,.207f,.107f,fabric,-7);
            S(seat,.536f,1.492f,.258f,.041f,.042f,trim);
            for(int k=-1;k<=1;k+=2){
                S(seat+.359f*k,-.166f,1.779f,.108f,.918f,.282f,navy,-9);
                S(seat+.403f*k,-.533f,2.165f,.083f,.265f,.18f,steel);
                S(seat+.403f*k,-.379f,2.190f,.115f,.096f,.584f,rubber);
                S(seat+.124f*k,-.069f,1.594f,.071f,.765f,.05f,strap,-9,-13*k);
                S(seat+.125f*k,-.082f,1.951f,.069f,.773f,.035f,strap,-9,-13*k);
            }
            S(seat,-.415f,1.620f,.166f,.124f,.074f,alloy,-9);
            S(seat,-.415f,1.573f,.073f,.071f,.037f,amber,-9);

            // Outboard control shelf and the two banks of guarded switches.
            S(2.349f,-.64f,3.4f,.604f,.111f,1.182f,graphite);
            S(2.349f,-.577f,3.723f,.49f,.043f,.301f,glass);
            S(2.349f,-.548f,3.723f,.378f,.027f,.076f,ice);
            for(int j=0;j<4;j+=2){
                S(2.223f,-.549f,2.963f+.15f*j,.137f,.091f,.087f,j==0?amber:trim);
                S(2.451f,-.549f,2.963f+.15f*j,.135f,.091f,.087f,j==3?chalk:steel);
            }
            S(2.228f,-.622f,-.25f,.685f,.146f,2.365f,graphite);
            S(2.074f,-.545f,-.24f,.076f,.043f,2.096f,trim);
            S(2.343f,-.548f,-.852f,.298f,.033f,.704f,glass);
            S(2.343f,-.521f,-.852f,.077f,.031f,.524f,teal);
            for(int j=0;j<5;j++)
                S(2.318f,-.507f,-.295f+.225f*j,.238f,.108f,.098f,j==3?amber:alloy,-18);

            // Ribs turn inwards at the roof. LEDs sit on the aft faces.
            for(int j=0;j<3;j++){
                float z=-1.87f+j*3.23f;
                if(j==2)S(2.48f,.26f,z,.37f,2.42f,.24f,steel);
                S(2.253f,1.123f,z,.212f,.976f,.257f,steel,0,42);
                S(2.229f,1.096f,z-.142f,.089f,.74f,.039f,trim,0,42);
                S(2.33f,.38f,z-.139f,.117f,.53f,.051f,graphite);
                S(2.33f,.38f,z-.173f,.045f,.405f,.028f,chalk);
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
            S(2.35f,.29f,-2.888f,.57f,1.919f,1.393f,steel);
            S(2.04f,.36f,-2.883f,.083f,1.462f,1.118f,graphite);
            S(1.986f,.36f,-2.883f,.059f,1.324f,.971f,navy);
            S(1.94f,.436f,-2.883f,.087f,.075f,.557f,alloy);
            for(int j=0;j<4;j+=2)
                S(1.939f,-.144f+.083f*j,-2.883f,.053f,.041f,.709f,trim);
        }
    }
}
