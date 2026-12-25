using UnityEngine;

public sealed partial class NightWinter {
 // The first reveal remains on the same beat as the calls. All later marks are at 145 BPM.
 const float Contact=5.435f, Turn=7.090f, Roll=7.918f, Crossing=9.159f, Pass=9.987f,
   Unlock=10.815f, Release=12.470f, Clear=12.650f, Fall=14.537f,
   Dive=17.849f, Final=20.746f, Land=21.987f, End=23.400f;
 static int Shot(float t)=>t<Contact?0:t<Turn?1:t<Pass?2:t<Unlock?3:
     t<Release?4:t<Fall?5:t<Dive?6:t<Land?7:8;
 static float Kick(float t,float start,float speed=9f){
    float d=t-start;
    return d<0?0:Mathf.Exp(-d*speed)*Mathf.Cos(27*d);
 }
 // Move the whole airframe (including both nozzles and the bay) past two fixed observers.
 // The forward lens tracks the canopy with only a small pan. The chase lens never rolls.
 static Vector3 JetAt(float t){
    if(t<Turn){
       float u=Mathf.Clamp01((t-Contact)/(Turn-Contact));
       float gain=1-Mathf.Exp(-6.1f*u);
       return ship+P(1.45f-2.36f*u,.045f*Ease(u,0,1),-19.63f+17.12f*gain+6.35f*u*u);
    }
    if(t<Pass){
       float u=Mathf.Clamp01((t-Turn)/(Pass-Turn));
       float leave=Ease(t,8.10f,10.16f);
       return ship+P(-1.32f+2.22f*Ease(t,Turn,8.63f)+6.94f*leave,.17f*Settle(u,0,1)+3.76f*leave,
                    -2.65f+7.34f*u+53.4f*leave*leave);
    }
    return ship;
 }
 // One shallow bank into the pass, then level off. Keep the horizon stable.
 static float Bank(float t)=>-7.2f+12.4f*Settle(t,Contact,Turn+.47f)
     -16.4f*Settle(t,Turn+.47f,8.87f)+11.2f*Settle(t,8.87f,Pass);
 static float Stretch(float t)=>Settle(t,Turn-.07f,Turn+.24f)-Settle(t,Turn+.26f,Turn+.98f)
      +.76f*(Settle(t,8.73f,9.32f)-Settle(t,9.38f,9.98f));
 static Vector3 View(float t,out Quaternion q){
   float E(float a,float b)=>Ease(t,a,b);
   Vector3 cam,aim;
   if(t<Contact){
      var p=ScoutAt(Mathf.Min(t,4.77f));
      if(t<2.529f){
        cam=ship+P(2.18f,2.58f,43.74f);
        aim=p+P(.02f,.18f,2.28f);
      }else{
        cam=ship+P(-2.01f,3.1f,23.72f);
        aim=p+P(.15f,.16f,-.81f);
      }
   }else if(t<Turn){
      cam=ship+P(-1.67f,2.94f,14.63f);
      aim=JetAt(t)+P(0,1.19f,4.34f);
   }else if(t<Pass){
      cam=ship+P(-9.88f,5.83f,-20.73f);
      aim=JetAt(t)+P(-1.76f,-1.16f,1.36f);
   }else if(t<Clear){
      float follow=E(Pass,11.48f);
      cam=ship+P(-.81f+.92f*follow,.49f-.5f*follow,-11.01f+1.41f*follow);
      aim=ship+P(0,-.21f,-2.9f);
      // Open the tracking distance with the same capsule as it leaves the rail.
      float recoil=Settle(t,Release-.16f,Clear);
      cam+=P(-.58f*recoil,.29f*recoil,-2.38f*recoil);
      aim=Vector3.Lerp(aim,PodAt(t),recoil);
   }else if(t<Fall){
      var p=PodAt(t);
      float u=(t-Clear)/(Fall-Clear);
      cam=p+P(-4.31f-.64f*u,-1.79f-1.66f*u,-3.05f-3.38f*u);
      aim=p+P(.21f,.23f+.51f*u,.82f);
   }else if(t<Final){
      // Follow the same centre of mass through the call, with a gradual downward tilt.
      var p=PodAt(t);
      float u=E(Fall+.17f,Final+.24f),alpha=.05f+1.24f*u;
      float radius=5.36f+1.99f*E(Fall,18.5f)-1.46f*E(19,Final);
      cam=p+P(-.55f*Mathf.Cos(alpha),Mathf.Sin(alpha),-.835f*Mathf.Cos(alpha))*radius;
      aim=p+P(.03f,.27f-.96f*u,.13f);
   }else{
      float rush=E(Final,Land-.031f),finish=E(Land,End-.075f);
      float sink=Settle(t,Land-.026f,Land+.115f)-Settle(t,Land+.115f,Land+.47f);
      cam=deck+P(-1.75f+1.36f*rush+1.39f*finish,.52f+.37f*rush-.094f*sink+.29f*finish,
         -6.11f+1.19f*rush+.59f*finish);
      aim=PodAt(t)+P(0,.08f-.047f*sink+.055f*finish,0);
   }
   q=Quaternion.LookRotation(aim-cam);return cam;
 }
}
