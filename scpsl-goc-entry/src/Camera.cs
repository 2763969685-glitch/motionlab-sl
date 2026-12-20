using UnityEngine;
public sealed partial class GocLive {
 static float Ease(float t,float a,float b){
    float v=Mathf.Clamp01((t-a)/(b-a));return v*v*(3-2*v);
 }
 // Resolve after the deck field of the other partial class is initialized.
 static Vector3 map => deck+P(0,22,0);

 void Survey(){
   void B(float x,float z,float w,float d,int c,float y=0)=>Make(map+P(x,y,z),P(w,.12f,d),c);
   B(0,0,260,245,0x102d42,-.2f);
   for(int i=-4;i<=4;i++){
     B(i*10,0,.105f,134,0x4a8299);
     B(0,i*10,176,.105f,0x4a8299);
   }
   B(0,1,2.4f,34,0x66afcd,.2f); B(6,5,34,2.8f,0x4c89a2,.2f);
   B(-3,-10,41,2.3f,0x408094,.2f);B(18,-3,2,16,0x367ea0,.2f);
   B(0,16,12,6,0x59b4c5,.24f); B(14,9,8,5,0x4793a7,.24f);
   B(-8,8,7,5,0x487e99,.24f); B(21,-10,6,5,0x43849c,.24f);
   B(-18,-10,8,5,0x43849c,.24f);B(0,0,1.8f,8,ice,.42f);
   for(int i=-1;i<=1;i+=2){
     B(4*i,0,.21f,8,amber,.47f); B(0,i*4,8,.21f,amber,.47f);
   }
   SurveyDetails();
   MapScope(map);
   Lamp(map+P(0,18,0),0xa6ecff,1090,66);
   Lamp(map+P(23,14,-11),0x6ac2ff,680,54);
   Lamp(map+P(-22,14,8),0x649bdd,625,54);
   B(6,-17,2.1f,16,0x4f819c,.21f); B(-13,5,3,15,0x45849b,.21f);
   B(9,-19,8,5,0x658ea9,.29f);
 }
 static Vector3 Eye(float t,out Quaternion look){
   float E(float a,float b)=>Ease(t,a,b);
   float K(float a,float b)=>Settle(t,a,b);
   if(t<9.15f){
     // Cross the cabin on one axis and draw back through the opening gate.
     var drift=K(.22f,1.89f)-K(1.83f,3.81f);
     var cam=ship+P(-.44f*drift+6.64f*K(4.98f,6.68f)-6.64f*K(6.6f,9.15f),
          .11f+.21f*drift+4.57f*K(4.98f,6.54f)+7.6f*K(6.6f,8.37f)-5.85f*K(8.28f,9.2f),
         -3.52f+5.92f*K(0,1.81f)-5.39f*K(1.94f,3.78f)-(t<3.82f?0:5.069f+1.05f*K(3.82f,5.53f)+14.56f*K(4.93f,6.485f))+1.1f*K(6,9.08f));
     var target=ship+P(.45f*drift,.1f-.29f*drift-1.71f*K(4.72f,6.02f)-11.92f*K(6,8.77f),
         4.1f-4.2f*K(3.13f,5.8f)-13.42f*K(5.95f,8.75f));
     look=Quaternion.Slerp(Quaternion.LookRotation(target-cam),Quaternion.Euler(84,-22,0),K(6.75f,9.15f));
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
     var slide=Settle(t,2.42f,3.39f);
     horizon.Rotation=Quaternion.Euler(0,0,12*Mathf.Sin(2.25f*t)*(1-slide));
     for(int i=0;i<2;i++){
       float s=i*2-1;
       float fill=.98f-.43f*Ease(t,.3f,2.24f)+.067f*Mathf.Sin(5*t+i);
       throttle[i].Position=ship+P(s*(.84f+fill*.5f),-.724f,4.004f);
       throttle[i].Scale=P(fill,.059f,.047f);
       throttle[i].Color=Tint(t<2.42f?amber:ice);

     }
   }else if(n==1)Drop(t);
   else if(n==2)Sweep(map,t-9.15f,false);
   Aperture(t);
 }
}
