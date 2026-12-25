// Local metres, +Z forward. Both exterior shots use the same stations.
using UnityEngine;
public sealed partial class GocLive {
 int hullCount;
 void Plane(){
   const int joint=0x162a40, carbon=0x0b192c, cobalt=0x205487, alloy=0x819ab0, white=0xc3deeb;
   void Part(Vector3 origin,Quaternion axes,Vector3 p,Vector3 size,int color,
             float pitch=0,float yaw=0,float bank=0){
     Scenery(ship+origin+axes*p,size,color,axes*Quaternion.Euler(pitch,yaw,bank));
   }
   void Body(float y,float z,float w,float h,float d,int color,float pitch=0,float yaw=0){
     Scenery(ship+P(0,y,z),P(w,h,d),color,Quaternion.Euler(pitch,yaw,0));
   }

   // Narrow keel, sloping launch deck and raised dorsal spine. The sloped
   // panels on either side carry these lines out to the two nozzle lips.
   Body(-.02f,.71f,2.56f,2.29f,2.35f,0x233952);
   Body(-.06f,-.49f,2.71f,2.04f,.09f,0x061327);
   Body(-1.259f,-1.10f,1.91f,.177f,6.14f,0x344962,-2.4f);
   Body(-1.202f,-2.28f,1.79f,.048f,3.66f,0x172b40,-2.4f);
   Body(-1.37f,-4.172f,1.95f,.213f,.227f,0x607c95);
   Body(1.247f,-1.03f,2.041f,.314f,6.46f,0x47617d,-6.4f);
   Body(.854f,-4.198f,1.929f,.255f,.231f,0x47637e);
   Body(.864f,-4.319f,1.723f,.107f,.047f,carbon);
   Body(.869f,-4.348f,1.28f,.034f,.021f,ice);
   Body(1.435f,-1.07f,.69f,.092f,6.28f,0x637f99,-6.4f);

   // The forward shoulder buries the returns of the pointed radome.
   // The oblique windscreen is embedded into the shoulder below its widest line.
   void Lens(float x,float y,float z,float w,float h,float len,int color,float rake=0,float toe=0,float bank=0) =>
     Scenery(ship+P(x,y,z),P(w,h,len),color,Quaternion.Euler(rake,toe,bank),ball:true);
   Lens(0,-.028f,2.366f,6.36f,2.177f,10.39f,0x4e6884,1.45f);
   Lens(0,.334f,2.732f,4.91f,2.246f,8.66f,0x4a6480,8.1f);
   Lens(0,.623f,3.375f,3.47f,2.05f,6.83f,0x10243a,11.35f);
   Lens(0,.68f,3.39f,3.214f,2.024f,6.58f,0x082f48,11.48f);
   // The narrow back edge is entirely within the canopy footprint.
   Lens(0,1.48f,2.335f,2.53f,.503f,.109f,0x345169,10);
   for(int s=-1;s<=1;s+=2){
     void Side(float x,float y,float z,float w,float h,float d,int color,
               float pitch=0,float yaw=0,float bank=0){
       Scenery(ship+P(s*x,y,z),P(w,h,d),color,Quaternion.Euler(pitch,s*yaw,s*bank));
     }

     // The opening is an octagonal throat. Four broad chines fair the short
     // vertical jambs into the engine shoulders and the underside of the wing.
     Side(1.527f,.852f,-1.008f,1.654f,.328f,6.47f,0x5a7692,-6.4f,0,-24);
     Side(2.115f,-.611f,-.987f,2.566f,.248f,6.43f,0x354e68,-2.4f,0,27);
     Side(1.765f,-.157f,-1.007f,.532f,1.089f,6.43f,0x344e68);
     Side(1.247f,.543f,-4.192f,1.033f,.253f,.221f,0x69839a,0,0,-45);
     Side(1.564f,-.243f,-4.193f,.272f,.992f,.248f,0x526e89);
     Side(1.237f,-1.018f,-4.178f,.997f,.254f,.228f,0x607c95,0,0,45);
     Side(1.246f,.544f,-4.315f,.872f,.092f,.046f,joint,0,0,-45);
     Side(1.568f,-.24f,-4.329f,.093f,.889f,.049f,joint);
     Side(1.24f,-1.015f,-4.303f,.881f,.089f,.045f,joint,0,0,45);
     Side(1.206f,.584f,-4.345f,.517f,.032f,.021f,0x91c7dc,0,0,-45);
     Side(1.227f,-1.028f,-4.335f,.366f,.034f,.021f,amber,0,0,45);
     // Inset dark returns and two progressively recessed illuminated hoops.
     Side(1.293f,.545f,-2.27f,.981f,.156f,3.723f,0x243b53,0,0,-45);
     Side(1.277f,-1.046f,-2.237f,1.065f,.165f,3.733f,0x172b40,0,0,45);
     Side(1.519f,-.227f,-2.258f,.149f,1.103f,3.719f,0x10223a);
     Side(.802f,-1.168f,-2.268f,.043f,.025f,3.562f,0x9cbdca,-2.4f);
     for(int i=0;i<2;i++){
       Side(1.424f,-.218f,-2.975f+i*1.626f,.131f,1.132f,.147f,0x34526b);
       Side(1.35f,-.065f,-2.975f+i*1.626f,.032f,.581f,.102f,0x97c4df);
     }
     // Join the low chine to the wing root. No raised longitudinal boxes.
     Lens(s*1.51f,-.184f,2.48f,3.37f,1.31f,7.28f,0x48627e,1,-10*s);
     Lens(s*1.877f,.257f,2.22f,2.47f,1.13f,7.63f,0x486582,6.2f,-10*s);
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
     Band(.76f,14.07f,0,.23f,.044f,.109f,.123f,alloy);
     Band(.88f,14.04f,.19f,.89f,.087f,.216f,.194f,0x536e8a);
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
     for(int j=0;j<3;j++){
       float x=5.47f+j*3.39f;
       float flap=j==1?.46f:.64f;
       Wing(x,-3.865f-.5f*flap,3.346f,flap+.073f,.069f,.148f,j%2==0?0x435c76:0x374e68);
       Wing(x,-3.88f-flap,3.327f,.096f,.033f,.077f,0x829aad);
       Wing(x+1.27f,-3.827f,.139f,.399f,.1f,.21f,0x293c53);
     }
     Band(4.82f,12.18f,1.04f,1.115f,.224f,.231f,.046f,0x6d8ea7);
     for(int k=0;k<3;k++){
       float u=10.48f+k*.302f;
       Band(u,u+.125f,.33f,.784f,.14f,.223f,.056f,k==0?white:0x6084a0);
     }
     Band(5.11f,10.96f,2.19f,2.253f,-.153f,-.153f,.051f,0x21364d);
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

     // Streamlined fairings. Their dark inlets lie on the same swept plane
     // as the upper wing skin, with a thin accent inside the intake boundary.
     Lens(2.84f*s,.327f,.27f,2.42f,1.396f,8.77f,0x415c78,2.27f,0,-7*s);
     Lens(3.47f*s,.196f,.764f,2.36f,.855f,7.84f,0x4b6784,2.7f,-5*s);
     Lens(2.855f*s,.557f,2.141f,1.844f,.59f,4.74f,0x5d7a92,7.51f,-5*s,-7*s);
     Lens(2.817f*s,.588f,3.281f,1.572f,.375f,2.21f,0x0a1f33,9.1f,-17*s,-8*s);
     Lens(2.844f*s,.684f,3.272f,1.44f,.217f,1.347f,0x314c64,10.8f,-25*s,-7*s);
     Lens(2.885f*s,.818f,.69f,1.364f,.441f,5.88f,0x516c88,2.94f,-1*s,-5*s);
     Side(2.73f,.27f,-3.79f,1.901f,.885f,1.047f,0x283c56);
     Lens(s*2.76f,.560f,-2.788f,1.951f,.942f,3.07f,0x415976,-8.12f);
     for(int j=0;j<3;j++)Side(2.76f,.99f-.008f*j,-2.33f+.30f*j,1.06f,.033f,.078f,carbon,-12,-11*s);
     Side(2.73f,.27f,-4.303f,1.94f,.817f,.161f,0x667e96);
     Side(2.73f,.27f,-4.375f,1.767f,.636f,.09f,0x0b1c2d);
     Side(2.73f,.27f,-4.421f,1.581f,.316f,.043f,0x157caa);
     Side(2.73f,.27f,-4.447f,1.42f,.137f,.026f,0x40ceff);
     for(int v=-1;v<=1;v+=2){
       Side(2.73f,.27f+v*.293f,-4.404f,1.672f,.104f,.22f,0x3f5870,-v*18);
       Side(2.73f+v*.76f,.27f,-4.437f,.058f,.503f,.12f,alloy);
     }
     for(int j=-1;j<=1;j+=2){
       Side(2.73f+j*.37f,.27f,-4.451f,.035f,.442f,.046f,0x236887);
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
   if(!planning){
     // The remaining static group is never split across preloading or retirement.
     if(skipShapes>0)skipShapes-=2*NoseFaces;
     else BuildNose();
     if(skipShapes!=0)throw new System.InvalidOperationException("Incomplete airframe group");
     int front=items.Count;
     carry=front;
     TailGate();
     // Both calls start with an empty scene or the precached prefix of this
     // hull. Measure the last door leaf before attaching the exhaust rig.
     hullCount=items.Count;
     Note("Airframe stage="+stage+" static="+front+" gate="+(hullCount-front)+" total="+hullCount);
   }
 }

 // Each face is a single stretched diamond. Divide the angle between the
 // two chine vectors in half, then use its sine and cosine as local axes.
 // The forward corners all meet at the same vertex. The other half of
 // every diamond is concealed inside the shoulder behind the windscreen.
 const int NoseFaces=12;
 void BuildNose(){
   // Keep the original shoulder at z=6.256, y=-.129. Only the cone
   // changes length; neither the wing sweep nor the glass is translated.
   const float shoulder=6.256f, cone=4.394f;
   var tip=P(0,-.302f,shoulder+cone);
   Vector3 Ray(int i){
     float a=(i%NoseFaces)*(2*Mathf.PI/NoseFaces);
     return P(2.083f*Mathf.Sin(a),.173f+.675f*Mathf.Cos(a),-cone);
   }
   for(int i=0;i<NoseFaces;i++){
     var a=Ray(i);var b=Ray(i+1);
     float len=Mathf.Max(a.magnitude,b.magnitude);
     var bisect=(a.normalized+b.normalized)*(.5f*len);
     var across=(b.normalized-a.normalized)*(.5f*len);
     var normal=Vector3.Cross(bisect,across).normalized;
     var rotation=Quaternion.LookRotation(bisect,normal);
     var frame=Make(tip+bisect,P(across.magnitude*1.012f,1,bisect.magnitude),navy,rotation,parent:hullRoot.Transform,pivot:true);
     int facet=Mathf.Min(i,NoseFaces-1-i);
     int shade=facet<1?0x526e8a:facet<2?0x4d6985:facet<3?0x435f7b:facet<4?0x354e69:0x283e57;
     Make(Vector3.zero,P(1.414214f,.026f,1.414214f),shade,Quaternion.Euler(0,45,0),parent:frame.Transform);
   }
 }
}
