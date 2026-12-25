using UnityEngine;

public sealed partial class NightWinter {
 // A non-uniform parent and a rotated child span an exact parallelogram.
 // This keeps adjoining panes on the same hard points even where the rake changes.
 void Skin(Vector3 centre,Vector3 width,Vector3 run,float depth,int ink){
    float theta=.5f*Mathf.Atan2(2*Vector3.Dot(width,run),width.sqrMagnitude-run.sqrMagnitude);
    float c=Mathf.Cos(theta),s=Mathf.Sin(theta);
    var major=width*c+run*s;
    var minor=run*c-width*s;
    var frame=Make(centre,P(major.magnitude,1,minor.magnitude),navy,
       Quaternion.LookRotation(minor,Vector3.Cross(minor,major)),parent:hullRoot.Transform,pivot:true);
    Make(Vector3.zero,P(1,depth,1),ink,Quaternion.Euler(0,theta*Mathf.Rad2Deg,0),parent:frame.Transform);
 }
 void BuildCanopy(){
    const int sill=0x263d52, rubber=0x07101f, satin=0x506c86, silver=0x90abc4;
    void Beam(Vector3 a,Vector3 b,float w,float h,int paint){
       var d=b-a;
       var up=Mathf.Abs(d.normalized.y)>.96f?Vector3.forward:Vector3.up;
       Make((a+b)*.5f,P(w,h,d.magnitude+.018f),paint,Quaternion.LookRotation(d,up),parent:hullRoot.Transform);
    }
    // Front apron, raked windscreen, short flat crown and armoured rear fairing.
    var station=new[]{P(0,.655f,6.735f),P(0,.975f,5.971f),P(0,2.121f,3.16f),
                      P(0,2.121f,1.83f),P(0,1.38f,-1.48f)};
    const float half=.811f;
    var top=P(half,0,0);
    var facet=P(.738f,-.788f,-.439f);
    int[] centreInk={satin,0x071929,0x152c43,0x3b5571};
    int[] sideInk={0x3a526b,0x0b263a,0x0b2035,0x324b64};
    for(int i=0;i<4;i++){
       var a=station[i];var b=station[i+1];
       var run=b-a;
       Skin((a+b)*.5f,top*2,run,.086f,centreInk[i]);
       for(int k=-1;k<=1;k+=2){
          var rim=top*k;var side=P(k*facet.x,facet.y,facet.z);
          Skin((a+b)*.5f+rim+.5f*side,side,run,.083f,sideInk[i]);
          Skin((a+b)*.5f+rim+side+P(.079f*k,-.374f,0),P(.158f*k,-.75f,0),run,.074f,sill);
          Beam(a+rim,b+rim,.142f,.143f,rubber);
          Beam(a+rim+side,b+rim+side,.153f,.159f,satin);
       }
    }
    // Black seals sit below the flange, leaving the edge of the glazing visible.
    for(int i=1;i<=3;i++){
       var p=station[i];
       Beam(p-top,p+top,.174f,.122f,rubber);
       for(int s=-1;s<=1;s+=2){
          var corner=p+s*top;var outer=corner+P(s*facet.x,facet.y,facet.z);
          Beam(corner,outer,.16f,.132f,rubber);
       }
    }
    // Narrow divided front glazing and a recessed skylight between the roof ribs.
    Beam(station[1],station[2],.071f,.147f,0x21384e);
    Beam(station[3]+P(0,.012f,0),station[2]+P(0,.012f,0),.068f,.1f,0x527088);
    for(int s=-1;s<=1;s+=2){
       Vector3 V(float x,float y,float z)=>P(s*x,y,z);
       void Rail(float x,float y,float z,float w,float h,float d,int color,float pitch=0,float yaw=0,float bank=0)=>
         Make(V(x,y,z),P(w,h,d),color,Quaternion.Euler(pitch,s*yaw,s*bank),parent:hullRoot.Transform);
       var rise=station[2]-station[1];
       // Blue-grey layers catch the canopy's upper edge under both red and blue key lights.
       Skin(station[1]+.83f*rise+V(.418f,.047f,.021f),P(.651f,0,0),.209f*rise,.009f,0x112e44);
       Beam(V(1.52f,1.281f,2.74f),V(.878f,.929f,5.994f),.134f,.142f,0x344e63);
       Beam(V(1.55f,1.328f,2.76f),V(.886f,.976f,5.97f),.059f,.061f,silver);
       // Broad stepped chines tie the canopy flange to both wing roots.
       Beam(V(1.67f,1.112f,.44f),V(1.67f,1.18f,2.876f),.386f,.22f,satin);
       Beam(V(1.655f,1.134f,2.875f),V(1.08f,.814f,6.031f),.382f,.196f,0x445f7a);
       Beam(V(1.932f,.949f,2.65f),V(1.38f,.668f,6.18f),.126f,.115f,0x223a54);
       Rail(1.918f,.948f,2.18f,.574f,.304f,2.337f,0x2e455c,3.45f,0,-23);
       Rail(2.16f,.961f,2.06f,.586f,.137f,1.6f,0x0c1e32,3.45f,0,-23);
       Beam(V(.379f,2.12f,1.595f),V(.379f,1.673f,-.399f),.249f,.079f,0x233e57);
       // Longitudinal radome seams on the upper chine, inset from the point.
       var shoulder=V(1.035f,.455f,6.281f);var tip=V(.014f,-.276f,10.626f);
       Beam(Vector3.Lerp(shoulder,tip,.035f),Vector3.Lerp(shoulder,tip,.67f),.045f,.041f,0x20354b);
       Beam(V(.996f,.665f,6.318f),V(.588f,.339f,7.643f),.086f,.061f,0x3c5066);
    }
 }
}
