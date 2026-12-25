using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using LampToy=LabApi.Features.Wrappers.LightSourceToy;

// An unmarked, twin-boom reconnaissance jet. One transform drives the full rig.
public sealed partial class NightWinter {
 Block scout;
 LampToy scoutTop,scoutNose;
 static Vector3 ScoutAt(float t){
   if(t>=6.985f){
      float d=t-Turn;
      return ship+P(-11.26f-1.26f*d,-3.94f-.08f*Ease(d,0,.8f),28.63f-70.52f*d-10.2f*d*d);
   }
   float breakaway=Ease(t,4.735f,5.462f);
   return ship+P(-.62f+1.32f*Settle(t,.12f,4.55f)-16.5f*breakaway,
            .94f-.15f*Settle(t,0,4.3f)+5.26f*breakaway,26.67f+8.22f*Ease(t,-.36f,2.8f)+5.56f*Ease(t,2.64f,4.77f)+8.45f*breakaway);
 }
 void BuildScout(){
   scout=Make(ScoutAt(0),Vector3.one,navy,moving:true,pivot:true);
   scout.MovementSmoothing=36;
   const int paint=0x6f8290,shadow=0x344558,trim=0x172233,glass=0x112538;
   void Part(Vector3 p,Vector3 d,int c,float pitch=0,float yaw=0,float bank=0,bool oval=false)
     =>Make(p,d,c,Quaternion.Euler(pitch,yaw,bank),oval,parent:scout.Transform);
   Part(P(0,0,0),P(2.15f,1.44f,11.3f),paint,2,0,0,true);
   Part(P(0,.45f,1.61f),P(1.61f,1.3f,5.35f),trim,9,0,0,true);
   Part(P(0,.516f,1.62f),P(1.53f,1.25f,5.14f),glass,9,0,0,true);
   Part(P(0,.925f,1.41f),P(1.28f,.37f,.09f),shadow,16,0,0,true);
   Part(P(0,-.163f,4.3f),P(1.22f,.81f,3.46f),0x394452,3,0,0,true);
   for(int s=-1;s<=1;s+=2){
     void W(float x,float y,float z,float a,float b,float d,int c,float pitch=0,float yaw=0,float roll=0,bool oval=false)
       =>Part(P(s*x,y,z),P(a,b,d),c,pitch,s*yaw,s*roll,oval);
     W(1.08f,-.035f,-.65f,1.44f,1.22f,8.6f,shadow,2,0,-9,true);
     W(1.065f,.165f,-.49f,1.43f,.94f,7.75f,paint,3,1,-9,true);
     W(1.082f,-.087f,2.401f,.982f,.68f,.85f,trim,10,12,-11);
     W(1.085f,-.107f,2.816f,.868f,.57f,.12f,0x040913,10,12,-11);
     W(1.066f,.208f,2.828f,1.01f,.068f,.25f,0xb3c5cf,10,12,-11);
     W(1.09f,-.45f,2.753f,1.005f,.068f,.161f,0x96aebf,10,12,-11);
     W(1.11f,-.022f,-4.26f,1.15f,1.06f,1.74f,trim,0,0,0,true);
     ScoutBurner(P(s*1.11f,-.022f,-4.955f));
     W(1.85f,.84f,-3.72f,.137f,2.78f,1.47f,shadow,-34,2,-30);
     W(1.84f,.805f,-3.22f,.155f,2.14f,1.07f,paint,-34,2,-30);
     W(2.39f,1.82f,-4.406f,.158f,.145f,1.448f,0xff9038,-34,2,-30);
     W(2.62f,.05f,-4.38f,3.58f,.128f,1.18f,shadow,3,21,-3);
     W(3.61f,.021f,-.32f,6.86f,.188f,1.055f,paint,2,31,-3);
     W(3.78f,.024f,-.113f,6.58f,.104f,.855f,0x99afba,4,31,-3);
     W(3.47f,-.029f,-1.2f,5.99f,.227f,1.166f,shadow,2,31,-3);
     W(2.802f,-.02f,-1.65f,4.425f,.196f,1.849f,paint,1,16,-3);
     W(2.83f,.142f,-1.8f,2.78f,.043f,.147f,trim,1,13,-3);
     W(2.241f,.11f,-.5f,2.04f,.16f,2.43f,paint,2,31,-3);
     W(5.12f,-.042f,-2.198f,2.77f,.135f,1.126f,paint,1,15,-3);
     W(6.54f,-.144f,-2.03f,.134f,.151f,1.22f,trim);
     W(6.537f,-.136f,-1.399f,.144f,.12f,.089f,s>0?0x74f7ca:0xff3b26);
     W(4.03f,-.253f,-1.07f,.23f,.49f,2.26f,shadow);
     W(4.03f,-.521f,-.56f,.51f,.511f,3.998f,0x677788,0,0,0,true);
     W(4.03f,-.52f,1.14f,.243f,.25f,.802f,trim,0,0,0,true);
   }
   scoutTop=Lamp(ScoutAt(0)+P(4,5,5),0xd8edff,700,21);
   scoutNose=Lamp(ScoutAt(0)+P(-4,-2,6),0x87b9ee,246,21);
 }
 void ScoutFlight(float t){
   if(t>8.11f){
      if(t<8.39f){
         scout.Position=ship+P(0,-72,-125);
         scoutTop.Intensity=scoutNose.Intensity=0;
      }
      return;
   }
   var p=ScoutAt(t);
   scout.Position=p;
   scout.Rotation=Quaternion.Euler(.8f-7*Ease(t,4.8f,5.94f),
      -3+4*Ease(t,0,4.13f)-23*Ease(t,4.87f,6),-8+15*Settle(t,0,2.68f)-11*Settle(t,2.69f,4.40f)+31*Settle(t,4.54f,5.31f));
   if(t>=6.985f){
      scout.Rotation=Quaternion.Euler(1.4f,2,-7+21*Ease(t,7.26f,7.93f));
      scoutTop.Intensity=310;scoutNose.Intensity=89;
   }
   scoutTop.Position=p+P(4,5,5);
   // Move the existing fill to the camera side ahead of the rear cut.
   float aft=Settle(t,2.16f,2.51f);
   scoutNose.Position=p+Vector3.Lerp(P(-4,-2,6),P(-2.1f,4.4f,-8.45f),aft);
   if(t<4.8f)scoutNose.Intensity=246+135*aft;
 }
}
