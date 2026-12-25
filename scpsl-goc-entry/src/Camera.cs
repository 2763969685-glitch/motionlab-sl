using UnityEngine;
public sealed partial class GocLive {
 static float Ease(float t,float a,float b){
    float v=Mathf.Clamp01((t-a)/(b-a));return v*v*(3-2*v);
 }
 // Resolve after the deck field of the other partial class is initialized.
 static Vector3 map => deck+P(0,22,0);

 void Survey(){
   // The same bridge, road junctions and roofs were visible on the table.
   // Only peripheral markings and the live scan are unique to this cut.
   SurveyDetails();
   MapScope(map);
   Lamp(map+P(0,18,0),0xa6ecff,1090,66);
   Lamp(map+P(23,14,-11),0x6ac2ff,680,54);
   Lamp(map+P(-22,14,8),0x649bdd,625,54);
 }
 static Vector3 HatchEye=>ship+P(0,-.21f,-4.82f);
 static Vector3 Eye(float t,out Quaternion look){
   float E(float a,float b)=>Ease(t,a,b);
   float K(float a,float b)=>Settle(t,a,b);
   if(t<3.82f){
     // Sweep from the port bulkhead to starboard, with a single continuous
     // arc past the instruments. Match the tail lens on BOTH scene changes.
     // Let the two bulkhead crests read in the open doorway before the dolly.
     float inside=K(-2.38f,.21f)-K(.62f,3.49f);
     float sweep=K(-2.7f,-.94f)-2*K(-.94f,1.48f)+K(1.48f,3.65f);
     float neck=K(-2.85f,-1.67f)-K(2.52f,3.72f);
     var cam=HatchEye+P(-.50f*sweep,.24f*neck+.24f*inside,7.025f*inside);
     var target=ship+P(.17f*sweep,-.21f+.337f*neck-.21f*inside,4.14f);
     look=Quaternion.LookRotation(target-cam);
     return cam;
   }
   if(t<9.15f){
     var cam=ship+P(6.64f*K(4.98f,6.68f)-6.64f*K(6.6f,9.15f),
          .11f+4.57f*K(4.98f,6.54f)+7.6f*K(6.6f,8.37f)-5.85f*K(8.28f,9.2f),
         -8.73f-.69f*K(3.82f,5.53f)-14.56f*K(4.93f,6.485f)+1.1f*K(6,9.08f));
     float back=K(3.82f,4.71f);
     cam=Vector3.Lerp(HatchEye,cam,back);
     var target=ship+P(0,.1f-1.71f*K(4.72f,6.02f)-11.92f*K(6,8.77f),
         4.1f-4.2f*K(3.13f,5.8f)-13.42f*K(5.95f,8.75f));
     look=Quaternion.Slerp(Quaternion.Slerp(Quaternion.identity,Quaternion.LookRotation(target-cam),back),Quaternion.Euler(84,-22,0),K(6.75f,9.15f));
     return Vector3.Lerp(cam,deck+P(2.15f,63,-4.1f),K(8.42f,9.13f));
   }
   if(t<12.4f){
     float f=K(9.15f,12.4f);
     float slide=K(9.16f,12.39f);
     look=Quaternion.Euler(84+2*f,-22+18*slide,0);
     return deck+P(2.15f-1.70f*slide,63-11.010f*f,-4.1f-.9f*slide);
   }
   float x=Mathf.Max(0,16.88f-t),j=K(16.84f,17.12f)-K(17.12f,17.61f);
   float h=x*(5.02f+1.388f*x);
   float yaw=-4+4*E(12.4f,16.83f);
   float pitch=86-16*E(12.4f,15.2f)-68*K(14.64f,17.14f)+1.85f*j;
   look=Quaternion.Euler(pitch,yaw,0);
   return deck+P(.45f-1.02f*E(12.4f,15.26f)+.57f*E(15.26f,16.88f),1.65f+h-.047f*j,-5-5.3f*E(12.4f,14.78f)+10.3f*E(14.78f,16.88f));
 }
 int stage;
 void Frame(float t){
   int n=t<3.82f?0:t<9.15f?1:t<12.4f?2:3;
   if(n!=stage){
     BeginSet(n);
     if(n==0)Cabin();
     if(n==1)Exterior();
     if(n==2)Survey();
     if(n==3)Approach();
     Note("Stage "+n+" t="+(t+Lead).ToString("F3")+" network="+items.Count);
   }
   if(n==0){
     FlightDeck(t);
   }else if(n==1)Drop(t);
   else if(n==2)Sweep(map,t-9.15f,false);
   Aperture(t);
 }
}
