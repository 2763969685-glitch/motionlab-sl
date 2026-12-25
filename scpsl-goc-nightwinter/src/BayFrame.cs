using UnityEngine;

public sealed partial class NightWinter {
 void BuildCollar(){
    // All four rings share a 45-degree chamfer and a continuous dark inner reveal.
    void Rim(float x,float h,float cut,float gauge,float z,float depth,int color){
       void Bar(float px,float py,float span,float roll)=>
          Make(P(px,py+BayY,z),P(span,gauge,depth),color,Quaternion.Euler(0,0,roll),parent:hullRoot.Transform);
       for(int s=-1;s<=1;s+=2){
          Bar(0,s*h,2*(x-cut)+.404f*gauge,0);
          Bar(s*x,0,2*(h-cut)+.404f*gauge,90);
          for(int j=-1;j<=1;j+=2)
             Bar(s*(x-.5f*cut),j*(h-.5f*cut),cut*1.414214f+.404f*gauge,-45*s*j);
       }
    }
    Rim(1.578f,1.126f,.465f,.264f,-4.198f,.399f,0x30435c);
    Rim(1.576f,1.125f,.465f,.199f,-4.417f,.057f,0x7f99ae);
    Rim(1.536f,1.085f,.442f,.107f,-4.454f,.042f,0x192c40);
    Rim(1.455f,1.003f,.399f,.048f,-4.424f,.088f,0x516782);
    for(int s=-1;s<=1;s+=2){
       void B(float x,float y,float z,float w,float h,float d,int ink,float tilt=0)=>
          Make(P(s*x,y+BayY,z),P(w,h,d),ink,Quaternion.Euler(0,0,s*tilt),parent:hullRoot.Transform);
       // Open-ended guides sit on the straight jambs, clear of the mitres.
       // The shoes slide out past the ends as the leaves clear the opening.
       B(1.578f,0,SlideZ+.135f,.154f,1.18f,.120f,0x30435c);
       B(1.620f,0,SlideZ,.070f,1.16f,.150f,0x192c40);
       B(1.578f,0,SlideZ-.095f,.154f,1.14f,.040f,0x516782);
       B(1.578f,0,SlideZ-.120f,.078f,.806f,.010f,0x0b1d2c);
       B(1.578f,0,SlideZ-.130f,.032f,.428f,.010f,0x87e3fc);
       for(int j=-1;j<=1;j+=2){
          // Mitred pockets, status lights and internal launch rails.
          B(1.343f,j*.894f,-4.489f,.496f,.159f,.061f,0x28394b,-45*j);
          B(1.343f,j*.894f,-4.529f,.249f,.068f,.029f,j<0?amber:0x87e3fc,-45*j);
          B(1.23f,j*.659f,-2.56f,.203f,.281f,2.932f,0x172a40,-45*j);
          B(1.136f,j*.573f,-2.675f,.093f,.073f,2.764f,0x96b2cb,-45*j);
       }
       // Paired rollers and illuminated guide strips inside the bay.
       for(int j=0;j<3;j++){
          B(1.334f,.232f,-3.98f+j*.511f,.179f,.338f,.102f,0x526980);
          B(1.308f,.21f,-4.046f+j*.511f,.093f,.22f,.051f,0x7fe5ff);
       }
       B(.553f,-1.098f,-4.477f,.584f,.085f,.039f,0x122439);
       for(int k=0;k<5;k++)B(.336f+.103f*k,-1.097f,-4.506f,.054f,.068f,.025f,amber,-32);
       B(.331f,1.112f,-4.486f,.61f,.041f,.038f,0x87e3fc);
    }
 }
}
