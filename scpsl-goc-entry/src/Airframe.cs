// Local metres, +Z forward. Both exterior shots use the same stations.
using UnityEngine;
public sealed partial class GocLive {
 const int HullCount=337;
 void Plane(){
   const int joint=0x162a40, carbon=0x0b192c, cobalt=0x205487, alloy=0x819ab0, white=0xc3deeb;
   void Part(Vector3 origin,Quaternion axes,Vector3 p,Vector3 size,int color,
             float pitch=0,float yaw=0,float bank=0){
     Scenery(ship+origin+axes*p,size,color,axes*Quaternion.Euler(pitch,yaw,bank));
   }
   void Body(float y,float z,float w,float h,float d,int color,float pitch=0,float yaw=0){
     Scenery(ship+P(0,y,z),P(w,h,d),color,Quaternion.Euler(pitch,yaw,0));
   }

   // Recessed bay. Leave the centre of the last 4 m clear for the lens
   // and the four departure tracks. The sill is below the launch line.
   Body(-.02f,.71f,3.82f,2.47f,2.35f,0x233952);
   Body(.04f,-.49f,3.19f,2.28f,.09f,0x061327);
   Body(-1.23f,-1.29f,3.77f,.27f,6.18f,0x344962);
   Body(-1.12f,-2.43f,3.12f,.09f,3.91f,0x172b40);
   Body(-1.24f,-4.39f,3.47f,.18f,.08f,0x607c95);
   Body(1.35f,-1.08f,3.47f,.41f,6.47f,0x47617d,-4.2f);
   Body(1.08f,-4.31f,3.54f,.41f,.19f,0x2e4661);
   Body(1.11f,-4.42f,2.97f,.123f,.065f,carbon);
   Body(1.11f,-4.46f,2.39f,.049f,.036f,ice);
   Body(1.564f,-1.07f,.95f,.103f,6.28f,0x637f99,-4.2f);
   Body(1.62f,-1.07f,.125f,.037f,6.24f,0x2c425d,-4.2f);
   for(int n=0;n<4;n+=2){
     Body(1.47f+.044f*n,-3.31f+.6f*n,.657f,.045f,.22f,0x2d425b,-4.2f);
   }

   // The two tilted diamonds form the upper and lower facets of the beak.
   var nose=Quaternion.Euler(8,0,0);
   var keel=Quaternion.Euler(-10,0,0);
   Part(P(0,.365f,4.48f),nose,P(0,0,0),P(6.38f,.5f,6.38f),0x5c7893,0,45);
   Part(P(0,-.49f,4.38f),keel,P(0,0,0),P(6.25f,.48f,6.25f),0x334a65,0,45);
   Body(-.09f,3.65f,4.68f,.73f,4.02f,0x405875);
   Body(-.93f,3.44f,3.61f,.41f,3.63f,0x2a415b,-13);
   Body(.88f,3.79f,1.91f,.65f,4.42f,0x3a536d,18);
   Part(P(0,.365f,4.48f),nose,P(0,.243f,2.84f),P(2.25f,.046f,2.25f),0x405972,0,45);
   Part(P(0,.365f,4.48f),nose,P(0,.271f,3.12f),P(.054f,.018f,1.93f),alloy);
   Part(P(0,-.49f,4.38f),keel,P(0,-.252f,2.49f),P(.54f,.072f,1.23f),joint);
   Part(P(0,-.49f,4.38f),keel,P(0,-.299f,2.89f),P(.29f,.034f,.21f),0x64a7c6);
   Body(1.17f,4.25f,.122f,.125f,4.61f,alloy,17);

   for(int s=-1;s<=1;s+=2){
     void Side(float x,float y,float z,float w,float h,float d,int color,
               float pitch=0,float yaw=0,float bank=0){
       Scenery(ship+P(s*x,y,z),P(w,h,d),color,Quaternion.Euler(pitch,s*yaw,s*bank));
     }

     // Aft collar, folded lower chines and ribs visible through the open ramp.
     Side(1.75f,-.05f,-1.05f,.39f,2.45f,6.57f,0x354c67);
     Side(1.6f,.01f,-2.37f,.152f,2.12f,3.81f,0x10223a);
     Side(1.642f,-.032f,-4.337f,.277f,2.28f,.157f,0x68849e);
     Side(1.648f,-.049f,-4.43f,.126f,1.81f,.049f,joint);
     Side(1.648f,.212f,-4.46f,.06f,1.13f,.026f,0x89b6cf);
     Side(1.17f,-1.075f,-2.44f,.045f,.019f,3.88f,0x9cbdca);
     Side(1.38f,-.069f,-.548f,.049f,1.72f,.054f,0x3887a4);
     for(int i=0;i<3;i++){
       Side(1.51f,-.015f,-3.64f+i*1.23f,.124f,2.15f,.115f,0x34526b);
       Side(1.444f,.48f,-3.64f+i*1.23f,.031f,.66f,.095f,0x97c4df);
       Side(1.14f-.242f*i,-1.24f,-4.44f,.083f,.136f,.032f,0xe5ab61,0,0,-22);
     }
     Side(1.99f,-.899f,-.74f,.86f,.32f,7.09f,0x435c78,0,0,49);
     Side(2.22f,-.59f,2.89f,.97f,.65f,5.26f,0x395570,-8,-13,29);
     Side(1.57f,1.173f,-1.04f,.84f,.36f,6.32f,0x5a7692,-4.2f,0,-32);
     Side(1.21f,1.557f,-1.09f,.042f,.029f,6.14f,joint,-4.2f);
     Side(.85f,1.59f,-.67f,.58f,.036f,.047f,0x324962,-4.2f);

     // The secondary bank is around the windscreen's own raked centreline.
     // The mullions, reflections and sill all use that same local plane.
     var glass=Quaternion.Euler(17,0,0)*Quaternion.Euler(0,0,-s*19);
     var bridge=P(0,1.17f,4.25f);
     void Pane(float x,float y,float z,float w,float h,float d,int color){
       Part(bridge,glass,P(s*x,y,z),P(w,h,d),color);
     }
     Pane(.871f,-.293f,-.02f,1.779f,.53f,4.52f,0x2b435f);
     Pane(.834f,-.04f,-.035f,1.68f,.122f,4.38f,0x081927);
     Pane(.493f,.013f,.047f,.85f,.053f,4.029f,0x0c405e);
     Pane(1.272f,.015f,-.285f,.629f,.049f,3.34f,0x112e46);
     Pane(.938f,.048f,-.265f,.066f,.064f,3.85f,alloy);
     Pane(1.66f,.019f,-.328f,.117f,.106f,3.52f,0x6e8da9);
     Pane(.84f,.034f,-2.109f,1.72f,.105f,.151f,0x89a3b9);
     Pane(.475f,.04f,2.103f,.968f,.077f,.092f,alloy);
     Pane(1.274f,.049f,1.428f,.65f,.094f,.092f,0x7391ad);
     Pane(.474f,.042f,-1.459f,.826f,.028f,.076f,0x245877);
     Pane(.156f,.044f,.9f,.062f,.021f,1.83f,0x26799a);
     Pane(1.474f,.048f,-.723f,.062f,.023f,2.12f,0x21546e);
     Side(1.61f,.611f,4.087f,.752f,.407f,4.37f,0x516e88,16,-7,-29);
     Part(P(0,.365f,4.48f),nose,P(1.324f*s,.255f,2.953f),P(.081f,.042f,3.23f),alloy,0,-45*s);
     Part(P(0,.365f,4.48f),nose,P(.836f*s,.267f,2.083f),P(.074f,.054f,2.24f),joint,0,-45*s);
     Part(P(0,-.49f,4.38f),keel,P(1.89f*s,-.249f,2.237f),P(.127f,.041f,4.51f),0x59758d,0,-45*s);

     // Sweep is 38 degrees. Projected span is measured along X. Depth
     // runs perpendicular to the leading edge, towards the trailing edge.
     var root=P(0,0,0);
     var wing=Quaternion.Euler(0,0,s);
     var sweep=wing*Quaternion.Euler(0,38*s,0);
     var apex=P(0,0,8.58f);
     void Band(float from,float to,float near,float far,float y0,float y1,float thick,int color){
       float depth=far-near, rise=y1-y0;
       var slope=Mathf.Atan2(rise,depth)*Mathf.Rad2Deg;
       var top=P(s*(from+to)*.5f/.788011f,(y0+y1)*.5f,-(near+far)*.5f);
       var a=sweep*Quaternion.Euler(slope,0,0);
       Scenery(ship+apex+sweep*top+a*P(0,-thick*.5f,0),
            P((to-from)/.788011f,thick,Mathf.Sqrt(depth*depth+rise*rise)),color,a);
     }
     void Wing(float x,float z,float w,float d,float top,float h,int color,float yaw=0){
       Part(root,wing,P(s*x,top-h*.5f,z),P(w,h,d),color,0,s*yaw);
     }
     Band(1.06f,14.07f,0,.23f,.044f,.109f,.123f,alloy);
     Band(1.25f,14.04f,.19f,.89f,.087f,.216f,.194f,0x536e8a);
     Band(1.44f,13.89f,.83f,1.68f,.183f,.259f,.288f,0x435c79);
     Band(2.16f,13.21f,1.59f,2.34f,.227f,.234f,.329f,0x3d5672);
     Band(2.29f,11.12f,1.61f,4.51f,.299f,.299f,.468f,0x486481);
     Band(5.39f,9.44f,4.39f,6.13f,.256f,.187f,.409f,0x364d69);
     Band(6.14f,7.68f,6.04f,7.34f,.142f,.064f,.368f,0x2c405c);
     // The straight aft spar closes the wedge. Each cover overlaps the
     // next at a different height so no two exposed faces are coplanar.
     Wing(6.15f,-2.11f,5.17f,3.36f,.125f,.367f,0x415c76);
     Wing(9.03f,-2.43f,3.49f,2.75f,.155f,.261f,0x3e5570);
     Wing(11.64f,-3.14f,3.71f,1.34f,.148f,.211f,0x47607c);
     Wing(13.61f,-3.25f,1.22f,1.13f,.104f,.152f,0x516984);
     Wing(8.86f,-3.77f,10.29f,.24f,.081f,.182f,joint);
     for(int j=0;j<4;j++){
       float x=5.05f+j*2.544f;
       float flap=j==0||j==3?.64f:.46f;
       Wing(x,-3.865f-.5f*flap,2.503f,flap+.073f,.069f,.148f,j%2==0?0x435c76:0x374e68);
       Wing(x,-3.88f-flap,2.484f,.096f,.033f,.077f,0x829aad);
       Wing(x+.9f,-3.827f,.139f,.399f,.1f,.21f,0x293c53);
     }
     Band(4.28f,13.89f,.254f,.297f,.125f,.132f,.038f,0x263e58);
     Band(4.82f,12.18f,1.04f,1.115f,.224f,.231f,.046f,0x6d8ea7);
     Band(5.53f,10.95f,1.758f,1.81f,.317f,.317f,.034f,joint);
     Band(6.54f,10.98f,4.343f,4.395f,.317f,.317f,.042f,joint);
     for(int k=0;k<3;k++){
       float u=10.48f+k*.302f;
       Band(u,u+.125f,.33f,.784f,.14f,.223f,.056f,k==0?white:0x6084a0);
     }
     Band(5.11f,10.96f,2.19f,2.253f,-.153f,-.153f,.051f,0x21364d);
     Band(6.38f,10.81f,4.075f,4.13f,-.153f,-.153f,.051f,0x6c88a1);
     Band(5.59f,8.89f,4.93f,5.13f,-.197f,-.205f,.071f,0x15273b);

     // A folded outer panel puts the position light at the vortex origin.
     var fold=P(13.83f*s,.241f,-4.08f);
     var tip=Quaternion.Euler(0,0,10.7f*s);
     Part(fold,tip,P(s*.798f,0,.239f),P(1.81f,.147f,.96f),0x3e5671);
     Part(fold,tip,P(s*.589f,.022f,.796f),P(1.335f,.123f,.586f),0x566f89);
     Part(fold,tip,P(s*.782f,.017f,1.097f),P(2.151f,.092f,.242f),alloy,0,38*s);
     Part(fold,tip,P(s*1.607f,.005f,.116f),P(.165f,.195f,.72f),joint);
     Part(fold,tip,P(s*1.662f,.014f,.091f),P(.125f,.165f,.583f),s<0?0xee525a:0x41e6bd);
     Part(fold,tip,P(s*1.68f,.032f,-.221f),P(.116f,.11f,.079f),0xe1ffff);
     Part(fold,tip,P(s*.854f,.071f,.132f),P(.088f,.034f,.635f),white);

     // A reduced version of the briefing seal. Inset discs and strokes
     // follow the dihedral, including the central five-pointed star.
     var badge=P(s*6.63f,.299f,-.397f);
     var field=wing*badge;
     void Disc(float diameter,float y,int color){
       Scenery(ship+field+wing*P(0,y,0),P(diameter,.015f,diameter),color,wing,disk:true);

     }
     Disc(2.46f,-.001f,white);
     Disc(2.32f,.012f,0x174774);
     Disc(1.49f,.026f,0x789fbf);
     Disc(1.382f,.039f,0x173956);
     for(int n=0;n<5;n++){
       float angle=36+72*n;
       var spoke=wing*Quaternion.Euler(0,angle,0);
       Part(field,spoke,P(0,.061f,-.221f),P(1.454f,.032f,.075f),white);
       float a=(-61+26*n)*Mathf.Deg2Rad;
       for(int h=-1;h<=1;h+=2){
         Part(field,wing,P(h*.939f*Mathf.Cos(a),.035f,.939f*Mathf.Sin(a)),
              P(.123f,.044f,.267f),white,0,h*(-88+26*n));
       }
     }
     Disc(.444f,.074f,white);

     // Twin buried ducts. Leave a lip around the dark intake and recess
     // the vane roots into the duct. The aft slots match the moving plume.
     Side(2.81f,.361f,.117f,1.96f,1.309f,7.54f,0x415b76);
     Side(3.732f,.481f,.35f,.658f,.79f,7.04f,0x506b87,0,0,-39);
     Side(2.73f,.27f,-3.79f,1.901f,.885f,1.047f,0x283c56);
     Side(2.806f,.722f,-3.64f,1.796f,.252f,1.456f,0x445e7b,-16);
     Side(2.796f,1.021f,.603f,1.664f,.13f,6.5f,0x607c96);
     Side(2.796f,1.075f,-1.49f,1.292f,.081f,1.978f,carbon);
     for(int j=0;j<5;j+=2){
       Side(2.796f,1.126f,-2.289f+ .389f*j,1.152f,.065f,.116f,0x7893a9,23);
     }
     Side(2.796f,1.087f,1.618f,1.643f,.041f,.044f,0x263f57);
     Side(2.796f,1.095f,3.383f,.956f,.044f,.11f,white);
     Side(2.794f,.676f,3.971f,1.888f,.838f,.281f,0x708ca4,12);
     Side(2.794f,.65f,4.099f,1.624f,.654f,.127f,carbon,12);
     Side(2.794f,.403f,4.16f,1.484f,.067f,.15f,0x29435b,12);
     for(int j=0;j<4;j++){
       Side(2.174f+j*.416f,.667f,4.167f,.048f,.529f,.079f,0x425d74,12,0,-12);
     }
     Side(2.73f,.27f,-4.303f,1.94f,.817f,.161f,0x667e96);
     Side(2.73f,.27f,-4.375f,1.767f,.636f,.09f,0x0b1c2d);
     Side(2.73f,.27f,-4.421f,1.581f,.316f,.043f,0x157caa);
     Side(2.73f,.27f,-4.447f,1.42f,.137f,.026f,0x40ceff);
     for(int v=-1;v<=1;v+=2){
       Side(2.73f,.27f+v*.293f,-4.404f,1.672f,.104f,.22f,0x3f5870,-v*18);
       Side(2.73f+v*.76f,.27f,-4.437f,.058f,.503f,.12f,alloy);
     }
     for(int j=0;j<5;j+=2){
       Side(2.73f+(j-2)*.238f,.27f,-4.451f,.035f,.442f,.046f,0x236887);
     }

     // Canted stabilisers, with a buried root and a separate trailing rudder.
     var fin=P(4.38f*s,1.23f,-2.85f);
     var rake=Quaternion.Euler(-34,5*s,-29*s);
     Part(fin,rake,P(0,0,0),P(.191f,3.29f,2.14f),0x37516e);
     Part(fin,rake,P(0,-.58f,.873f),P(.219f,2.16f,1.283f),0x476480);
     Part(fin,rake,P(0,-.097f,-1.186f),P(.136f,3.083f,.287f),0x243a53);
     Part(fin,rake,P(0,1.589f,0),P(.218f,.142f,2.188f),alloy);
     Part(fin,rake,P(0,1.352f,0),P(.211f,.236f,2.095f),cobalt);
     Part(fin,rake,P(0,1.194f,0),P(.215f,.057f,2.088f),white);
     Part(fin,rake,P(0,.66f,.019f),P(.216f,.559f,.092f),white,0,0);
     Part(fin,rake,P(0,.66f,.019f),P(.227f,.088f,.54f),white);
   }
   if(!planning)TailGate();
 }
}
