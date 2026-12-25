using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class NightWinter {
 Block ring,corners,scan,guides;
 LabApi.Features.Wrappers.LightSourceToy ringKey;
 readonly Block[] shutter=new Block[2];
 void BuildLZ(){
   // The pod is queued before these ground-only assets.
   beaconStart=items.Count;
   guides=Make(deck+P(0,-430,0),Vector3.one,navy,moving:true,pivot:true);
   guides.MovementSmoothing=0;
   // Build the guide rails once in descent coordinates, centred along the curved descent.
   // The capsule crosses each level exactly once. Nothing is attached to the lens.
   for(int j=0;j<19;j++){
     float y=35+19.5f*j;
     int tint=j%5==2?amber:0x87e3fc;
     for(int s=-1;s<=1;s+=2){
       float z=j%2==0?4.2f:-4.2f;
       var l=P(5.73f*s,Ride+y,z);
       Make(l,P(.058f,5.04f,.066f),tint,parent:guides.Transform);
       if(j%3==0)Make(l+P(-.465f*s,-2.32f,0),P(.97f,.085f,.085f),tint,parent:guides.Transform);
     }
   }
   beaconEnd=items.Count;
   LandingMarks();
   Lamp(deck+P(-4,8,4),0x8cd8ff,240,22);
   Lamp(deck+P(4,7,-7),0x589ddd,112,23);
   Lamp(deck+P(0,16,12),0x99ccff,475,42);
   Lamp(deck+P(0,20,-15),0x6888ba,350,45);
   ringKey=Lamp(deck+P(0,31,0),0xb7e6ff,0,21);
   ring=Make(deck+P(0,22,0),Vector3.one,navy,moving:true,pivot:true);
   corners=Make(deck+P(0,21.83f,0),Vector3.one,navy,moving:true,pivot:true);
   for(int j=0;j<16;j++){
     var q=Quaternion.Euler(0,j*22.5f,0);
     bool tick=j%2==0;
     Make(q*P(0,0,10.6f),P(tick?.37f:.14f,.113f,tick?1.63f:.68f),tick?0xe1ffff:0x6ebbd4,
       q,parent:ring.Transform);
     if(j%4<2)Make(q*P(0,0,9.34f),P(2.04f,.081f,.088f),j%6<2?0xe1ffff:0x40ceff,q,parent:ring.Transform);
   }
   for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
     Make(P(4*i,0,3*j),P(.155f,.145f,2.04f),amber,parent:corners.Transform);
     Make(P(3*i,0,4*j),P(2.04f,.145f,.155f),amber,parent:corners.Transform);
   }
   scan=Moving(deck+P(0,21.6f,-15),P(18,.1f,.07f),ice);
   for(int i=0;i<2;i++){
     shutter[i]=Make(ship+P(0,80,0),P(.002f,.002f,.002f),0x01050a,moving:true);
     shutter[i].MovementSmoothing=0;
     Make(P(0,i==0?.499f:-.499f,-1),P(1,.006f,1),ice,parent:shutter[i].Transform);
   }
 }
 int retireAt;
 bool skyOff;
 void Descent(float t,Vector3 eye,Quaternion q){
   if(!skyOff&&t>=Fall-.087f){
     floor.Scale=P(.001f,.001f,.001f);
     under.Intensity=0;ringKey.Intensity=2280;guides.Position=deck;skyOff=true;
   }
   if(t>=Fall&&t<20.33f)
     guides.Position=deck-P(0,SkyOffset(PodHeight(t)),0);
   if(t>Fall&&t<20.62f){
     ring.Position=deck+P(0,22+42*(1-Ease(t,Dive,19.59f)),0);
     ringKey.Position=ring.Position+P(1,6,-2);
   }
   if(t>Fall && t<Dive+.1f && (tick30%3==0 || t>Dive-.12f)){
     float f=Ease(t,Fall,Dive);
     ring.Rotation=Quaternion.Euler(0,-86+139*f,0);
     ring.Scale=Vector3.one*(1.09f-.31f*f);
     corners.Scale=Vector3.one*(1.93f-1.02f*Settle(t,Fall+.16f,Dive-.5f));
     scan.Position=deck+P(0,21.6f,-14+28*Ease(t,Fall,Dive-.36f));
     scan.Scale=P(.003f+18*Mathf.Sin(f*Mathf.PI),.09f,.07f);
   }
   if(t>=20.33f&&t<20.69f&&ring!=null&&!ring.IsDestroyed){
     guides.Position=deck+P(0,-430,0);ringKey.Intensity=0;
     ring.Scale=corners.Scale=Vector3.one*.001f;
     scan.Scale=Vector3.one*.001f;
   }
   float dt=t-Fall;
   if(dt>=-.3f&&dt<.51f){
     float gap=3.12f*(1-Settle(dt,-.22f,-.053f)+Settle(dt,.006f,.18f))-.078f;
     for(int i=0;i<2;i++){
       var b=shutter[i];int sign=i==0?-1:1;
       b.Position=eye+q*P(0,sign*(gap+2.5f),2.41f);
       b.Rotation=q;
       b.Scale=dt>.32f?Vector3.one*.001f:P(15,5,.014f);
     }
   }
   // The guide rack is fully outside the lens before the last ground shot.
   if(t>20.75f && beaconEnd>beaconStart){
     for(int n=0;n<3 && beaconEnd>beaconStart;n++){
        var b=items[--beaconEnd];items[beaconEnd]=null;
        if(b!=null&&!b.IsDestroyed)b.Destroy();
     }
   }
   // Retire the high-altitude set in small, child-first batches out of view.
   if(t>=Fall+.24f&&retireAt>0){
     int n=Mathf.Min(9,retireAt);
     for(int i=0;i<n;i++){
       var b=items[--retireAt];items[retireAt]=null;
       if(b!=null&&!b.IsDestroyed)b.Destroy();
     }

   }
 }
}
