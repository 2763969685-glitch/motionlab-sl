using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Light=LabApi.Features.Wrappers.LightSourceToy;
using Letter=LabApi.Features.Wrappers.TextToy;

public sealed partial class NightWinter {
 Block pod,landingPulse;
 readonly Block[] shoes=new Block[4],pistons=new Block[4],flames=new Block[4],trails=new Block[4];
 readonly Block[] spark=new Block[4],streak=new Block[2];
 readonly bool[] sparkParked=new bool[4];
 bool pulseParked,legsSettled;
 Light podKey,podRim,flare;
 const float Ride=1.68f;
 const int Alloy=0xa6bed4,Carbon=0x101b2d,White=0xc0d1e5,Cobalt=0x194574;
 static Quaternion Radial(int k)=>Quaternion.Euler(0,45*k,0);
 void BuildPod(){
    // One rigid capsule, longitudinal in the bay. The lower heat shield faces the tail.
    pod=Make(deck+P(0,-48,0),Vector3.one,Carbon,moving:true,pivot:true);
    pod.MovementSmoothing=0;pod.SyncInterval=.012f;
    void Disc(float y,float radius,float height,int color)=>
       Make(P(0,y,0),P(radius*2,height*.5f,radius*2),color,disk:true,parent:pod.Transform);
    // A clipped square core replaces the round spine. The braking bell stays circular.
    void Core(float half,float cut,float y,float depth,int ink){
       Make(P(0,y,0),P(2*half,depth,2*(half-cut)),ink,parent:pod.Transform);
       Make(P(0,y,0),P(2*(half-cut),depth*.994f,2*half),ink,parent:pod.Transform);
       for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
          Make(P(a*(half-cut),y,b*(half-cut)),P(1.413f*cut,depth*.978f,1.413f*cut),
             ink,Radial(1),parent:pod.Transform);
       }
    }
    Core(.675f,.221f,0,2.36f,Carbon);
    Core(.653f,.225f,1.171f,.118f,0x53697e);
    Core(.673f,.209f,-1.176f,.17f,0x23334c);
    Disc(1.136f,.69f,.158f,steel);
    Disc(1.242f,.574f,.105f,Alloy);
    Disc(1.307f,.438f,.06f,Carbon);
    Disc(1.339f,.366f,.022f,ice);
    Disc(1.36f,.315f,.036f,navy);
    Disc(1.391f,.144f,.036f,Cobalt);
    Disc(-1.163f,.706f,.166f,Carbon);
    Disc(-1.246f,.585f,.068f,Alloy);
    Disc(-1.284f,.481f,.036f,navy);
    Disc(-1.31f,.388f,.031f,0x49b7fd);
    Disc(-1.327f,.333f,.034f,Carbon);
    Disc(-1.366f,.211f,.056f,steel);
    Disc(-1.401f,.149f,.031f,ice);
    for(int k=0;k<8;k++){
       var q=Radial(k);
       void Face(float x,float y,float r,float w,float h,float d,int color,float pitch=0,float tilt=0)=>
          Make(q*P(x,y,-r-((k&1)==1?.13f:0)),P(w,h,d),color,q*Quaternion.Euler(pitch,0,tilt),parent:pod.Transform);
       // Bevelled pressure shell with a dark gasket and a raised belt at either end.
       float span=(k&1)==0?.967f:.389f;
       Face(0,0,.649f,span,2.076f,.135f,k%2==0?steel:Carbon);
       Face(0,.998f,.675f,span*.99f,.432f,.118f,Alloy,24);
       Face(0,-1.012f,.669f,span*.97f,.395f,.132f,steel,-23);
       Face(0,1.122f,.645f,span*.938f,.088f,.157f,navy);
       Face(0,.836f,.732f,span*1.09f,.155f,.112f,Carbon);
       Face(0,-.859f,.741f,span*1.09f,.157f,.111f,Carbon);
       Face(0,.834f,.794f,span*.73f,.047f,.021f,k%2==0?0x87e3fc:ice);
       Face(0,-.849f,.805f,span*.74f,.049f,.023f,k%2==0?amber:steel);
       if(k%2==0){
          Face(0,0,.737f,.795f,1.47f,.083f,White);
          Face(0,.433f,.784f,.804f,.211f,.043f,Cobalt);
          Face(0,.629f,.783f,.561f,.1f,.041f,Carbon);
          Face(0,.629f,.808f,.421f,.031f,.014f,0x87e3fc);
          Face(0,-.59f,.792f,.582f,.148f,.054f,steel);
          for(int s=-1;s<=1;s+=2){
             Face(.432f*s,0,.758f,.103f,1.484f,.14f,0x344a60);
             Face(.376f*s,-.03f,.781f,.062f,1.38f,.067f,Alloy);
             Face(.44f*s,.538f,.842f,.088f,.34f,.059f,0x23374f);
             Face(.44f*s,.539f,.876f,.045f,.188f,.024f,ice);
             Face(.428f*s,-.561f,.883f,.069f,.059f,.036f,amber);
          }
          void Seal(float radius,float r,int ink)=>
             Make(q*P(0,-.028f,-r),P(2*radius,.006f,2*radius),ink,q*Quaternion.Euler(90,0,0),disk:true,parent:pod.Transform);
          Seal(.231f,.79f,navy);Seal(.21f,.801f,Alloy);Seal(.192f,.812f,0x123453);
          for(int j=0;j<5;j++){
             var pivot=Quaternion.Euler(0,0,72*j);
             Make(q*(P(0,-.028f,-.826f)+pivot*P(0,-.052f,0)),P(.322f,.013f,.012f),White,q*pivot,parent:pod.Transform);
          }
          void Print(float y,string txt,float unit,int color){
             var label=Letter.Create(q*P(0,y,-.824f),q,Vector3.one*unit,null,false);
             label.Parent=pod.Transform;label.DisplaySize=new Vector2(200,50);
             label.TextFormat="<size=38><b><color=#"+color.ToString("X6")+">"+txt+"</color></b></size>";
             label.IsStatic=true;Publish(label);
          }
          Print(.433f,"G O C",.045f,0xe8fbff);
          Print(-.382f,"01   //   A",.028f,0x101f34);
       }else{
          int i=k/2;
          Face(0,0,.736f,.362f,1.49f,.116f,0x33455b);
          Face(0,.14f,.808f,.234f,1.104f,.067f,Carbon);
          Face(0,.24f,.852f,.091f,.71f,.047f,0x49b7fd);
          Face(0,.278f,.88f,.029f,.55f,.016f,0xe1ffff);
          for(int s=-1;s<=1;s+=2)Face(.174f*s,.019f,.756f,.062f,1.446f,.118f,Alloy);
          Face(0,-.62f,.75f,.358f,.252f,.271f,steel);
          Face(0,-.645f,.891f,.212f,.089f,.017f,amber);
          var leg=shoes[i]=Make(q*P(0,-1.24f,-.734f),Vector3.one,navy,q,moving:true,parent:pod.Transform,pivot:true);
          leg.MovementSmoothing=0;
          Make(Vector3.zero,P(.349f,.118f,.351f),Carbon,parent:leg.Transform);
          Make(P(0,.066f,0),P(.31f,.064f,.285f),Alloy,parent:leg.Transform);
          Make(P(0,.027f,-.18f),P(.244f,.043f,.023f),amber,parent:leg.Transform);
          // Hip-hinged piston pivot: fixed position at hip eliminates per-frame Position SyncVar (77B -> 65B) with identical geometry.
          var pistonPivot=pistons[i]=Make(q*P(0,-.62f,-.873f),P(1f,.615f,1f),navy,q,moving:true,parent:pod.Transform,pivot:true);
          pistonPivot.MovementSmoothing=0;
          Make(P(0,-.5f,0),P(.179f,1f,.16f),0x61768b,parent:pistonPivot.Transform);
          var jet=flames[i]=Make(q*P(0,-1.18f,-.496f),Vector3.one*.001f,navy,q*Quaternion.Euler(18,0,0),moving:true,parent:pod.Transform,pivot:true);
          Make(P(0,-.795f,0),P(.25f,1.87f,.25f),0xf6fdff,ball:true,parent:jet.Transform);
          Make(P(0,-1.37f,0),P(.34f,2.88f,.34f),0x209fff,ball:true,parent:jet.Transform);
          Make(P(0,-1.2f,0),P(.156f,2.59f,.156f),0x49b7fd,ball:true,parent:jet.Transform);
          var trail=trails[i]=Make(q*P(0,.96f,-.863f),Vector3.one*.001f,navy,q,moving:true,parent:pod.Transform,pivot:true);
          // Small cold-gas puffs dissipate before the steady descent.
          Make(P(0,.347f,0),P(.062f,.752f,.062f),0x7fe5ff,ball:true,parent:trail.Transform);
       }
    }
    capsuleEnd=items.Count;
    podKey=Lamp(deck+P(0,-37,0),0xddecff,0,14);
    podRim=Lamp(deck+P(0,-37,0),0x36a9ff,0,17);
    flare=Lamp(deck+P(0,1,0),0x65caff,0,11);
    landingPulse=Moving(deck+P(0,.082f,0),Vector3.one*.001f,0x35bfff,ball:true);
    pulseParked=false;legsSettled=false;
    for(int i=0;i<4;i++){
       sparkParked[i]=false;
       var column=i<streak.Length?(streak[i]=Cell(deck+P(0,-56,0))):null;
       var burst=spark[i]=Cell(deck+P(0,-56,0));
       for(int j=0;j<8;j++){
          int n=4*j+i;
          float a=n*2.39996f,r=4.95f+.28f*(n%11);
          if(column!=null)Make(P(r*Mathf.Sin(a),Mathf.Sin(n*4.26f)*4.76f,r*Mathf.Cos(a)),
              P(.037f,1.56f+.31f*(n%5),.037f),n%3==0?0x87e3fc:0x5d9ace,ball:true,parent:column.Transform);
          if(j>=4)continue;
          var dir=P(Mathf.Sin(a),0,Mathf.Cos(a));
          Make(dir*(2.46f+.2f*(n%6)),P(.044f,.041f,.32f+.15f*(n%3)),n%4==0?0xe1ffff:amber,
              Quaternion.LookRotation(dir),ball:true,parent:burst.Transform);
       }
    }
 }

 // Integrate the final retro-burn backwards from touchdown. Speed is continuous
 // at ignition, zero at contact and rises during the unpowered fall.
 static float PodHeight(float t){
    const float burn=.36f,speed=80.5f;
    float d=Mathf.Max(0,Land-t);
    if(d<=burn)return .5f*speed*d*d/burn;
    float free=d-burn;
    // Increasing drag lowers acceleration from 6.70 to 5 m/s² before braking.
    return speed*(d-.5f*burn)-free*free*(2.5f+.04f*free);
 }
 // Avoid placing the spectator above the client's representable vertical range.
 // Translate the sky reference and pod together. The last 80 m use bridge coordinates.
 static float SkyOffset(float height){
    float d=Mathf.Max(0,height-80);
    return d>=64 ? d-32 : d*d/128;
 }
 static float Compression(float t){
    float d=t-Land;
    return .239f*Ease(d,0,.103f)-.161f*Ease(d,.103f,.259f)+.047f*Ease(d,.259f,.389f);
 }
 static Vector3 PodAt(float t){
    if(t<Fall){
       float a=Mathf.Max(0,t-Release);
       // Stay on the launch axis until the forward cap has cleared the
       // lowermost latch. Drift and pitch only start after that point.
       float b=Mathf.Max(0,a-.19f);
       return ship+P(1.07f*Settle(b,0,1.82f),BayY-3.84f*b-5.21f*b*b,
           -2.24f-.123f*Ease(t,11.81f,Release)-24.7f*a-2.3f*a*a);
    }
    // Work in the descending reference frame while high. Through the last
    // 64 m of the transition its velocity blends back to world coordinates.
    float h=PodHeight(t);
    return deck+P(0,Ride+(h>=144?112:h-SkyOffset(h))-Compression(t),0);
 }
 static Quaternion Attitude(float t){
    if(t<Fall){
       float f=Ease(t,Release+.19f,Fall);
       return Quaternion.Euler(90-82*f,34*f,-4.2f*f);
    }
    float settle=1-Settle(t,Fall,Fall+1.82f);
    return Quaternion.Euler(8*settle,34*(1-Settle(t,Dive-.27f,Final-.1f)),-4.2f*settle);
 }
 void PodMotion(float t){
    var at=PodAt(t);
    var q=Attitude(t);
    if(t<=Fall+.14f || t>=Dive || t<Pass+.06f)pod.Position=at;
    if(t<Fall+2.05f || t>=Dive-.3f&&t<=Final+.1f)pod.Rotation=q;
    float free=Ease(t,Release+.1f,Release+.46f);
    float u=t-Land;
    float ignition=Ease(u,-.59f,-.335f)-Ease(u,-.12f,.058f);
    float chute=Ease(u,-.896f,-.357f);
    float comp=Compression(t);
    float wake=Settle(t,Release+.24f,Release+.66f)*(1-Settle(t,Fall-.36f,Fall+.53f));
    if(t>Release-.08f && (t>Final || t<Fall+.1f || tick30%2==0)){
    podKey.Position=at+P(-2.44f,3.65f,-3.89f);
    podRim.Position=at+P(2.91f,2.1f,3.3f);
    podKey.Intensity=(209-103*chute)*free;
    podRim.Intensity=(265-132*chute)*free;
    }
    if(u>-.68f)flare.Position=at-P(0,1.073f,0);
    flare.Intensity=164*ignition+88*(Ease(u,-.05f,.021f)-Ease(u,.021f,.225f));
    bool updateLegs=t<Pass+.07f||(u>-1.075f&&(u<.63f||!legsSettled));
    for(int i=0;i<4;i++){
       if(updateLegs){
       var axis=Radial(2*i+1);
       var hip=P(0,-.62f,-.873f);
       var foot=P(0,-1.226f-(Ride-.059f-1.226f)*chute+comp,-.82f-.554f*chute);
       shoes[i].Position=axis*foot;
       var p=pistons[i];
       var span=foot-hip;
       p.Scale=P(1f,span.magnitude,1f);
       p.Rotation=axis*Quaternion.FromToRotation(Vector3.down,span.normalized);
       }
       if(t<Release+.19f||u>.25f)continue;
       float wave=.95f+.11f*Mathf.Cos(t*39+i*1.77f);
       if(u>-.66f)flames[i].Scale=Vector3.one*.003f+P(.87f,.98f*wave,1)*ignition;
       if(t<Fall+.71f && (t<Fall-1.28f||t>=Fall-.40f))trails[i].Scale=Vector3.one*.001f+P(.87f,1, .87f)*wake;
    }
    if(u>=.63f)legsSettled=true;
    if(t<Fall)return;
    if(t<Land+.09f){
       for(int i=0;i<streak.Length;i++){
          float v=Mathf.Repeat((t-Fall)*2.24f+.5f*i,1);
          var pos=at+P(0,-24+48*v,0);
          if(u>-.21f)pos=deck+P(0,-61,0);
          if(RefreshCell(i+10,pos,8,u>-.21f||t<Fall+.2f))streak[i].Position=pos;
       }
    }
    if(u<-.12f||u>.79f)return;
    float phase=Mathf.Clamp01((u+.014f)/.39f);
    if(phase<1f || !pulseParked){
       landingPulse.Scale=Vector3.one*.003f+P(6.8f,.115f,6.8f)*Mathf.Sin(phase*Mathf.PI);
       if(phase>=1f)pulseParked=true;
    }
    for(int i=0;i<spark.Length;i++){
       float v=Mathf.Clamp01((u-.017f*i)/(.37f+.069f*i));
       if(v>=1f && sparkParked[i])continue;
       float r=.18f+.86f*v;
       spark[i].Position=deck+P(0,v==0||v==1?-30:.061f+4*v*(1-v)*(.33f+.106f*i),0);
       spark[i].Scale=P(r,1,r);
       if(v>=1f)sparkParked[i]=true;
    }
 }
}
