using System;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
 static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
 static readonly Vector3 deck=P(0,300,-42),ship=deck+P(4,56,19);
 static readonly float[] launch={5.747f,6.014f,6.542f,6.868f};
 readonly List<AdminToy> items=new List<AdminToy>(400);
 readonly Block[] trails=new Block[4], tips=new Block[4];
 Block speed, horizon;
 readonly Block[] throttle=new Block[2];
 LightSourceToy tracker,portFill,starboardFill;
 int peak,created;
 static Color Tint(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
 void Publish(AdminToy x){
   if(created>=2000 || LiveCount>=2000)throw new Exception("Show budget exceeded");
   if(staging)pending.Add((Block)x);else items.Add(x);
   x.SyncInterval=.016f;x.MovementSmoothing=38;x.Spawn();
   if(x.Base.netId==0)throw new Exception("Unregistered network object");
   created++; peak=Math.Max(peak,LiveCount);Activity(1);

 }
 Block Moving(Vector3 p,Vector3 scale,int color,Quaternion rot=default,bool ball=false)=>
   Make(p,scale,color,rot,ball,true);
 Block Make(Vector3 pos,Vector3 dim,int color,Quaternion rot=default,bool ball=false,bool moving=false,bool disk=false,Transform parent=null){
   var x=Block.Create(pos,rot.Equals(default(Quaternion))?Quaternion.identity:rot,dim,null,false);
   if(parent!=null)x.Parent=parent;
   x.Type=disk?PrimitiveType.Cylinder:ball?PrimitiveType.Sphere:PrimitiveType.Cube;
   // Static toys send their initial transform and take no part in LateUpdate.
   x.IsStatic=!moving;
   var tint=Tint(color);
   if(color==ice || color==amber || color==0x40ceff || color==0xe1ffff || color==0xacc7d7)
     tint=new Color(tint.r*1.7f,tint.g*1.7f,tint.b*1.7f,1);
   x.Color=tint; x.Flags=staging?(AdminToys.PrimitiveFlags)0:AdminToys.PrimitiveFlags.Visible;
   Publish(x);return x;
 }
 LightSourceToy Lamp(Vector3 p,int c,float intensity,float range){
   var l=LightSourceToy.Create(p,null,false);
   l.Type=LightType.Point;l.Color=Tint(c);l.Range=range;l.Intensity=intensity;l.ShadowType=LightShadows.None;
   Publish(l);l.SyncInterval=.05f;return l;
 }
 readonly System.Text.StringBuilder record=new System.Text.StringBuilder(65536);
 void Retire(int n){
   for(int i=0;i<n;i++){
     var x=items[i];
     if(x==null||x.IsDestroyed)continue;
     record.Append(++listed).Append(',').Append(stage).Append(',').Append(retired+i+1)
           .Append(',').Append(x is Block b?b.Type.ToString():"Light").Append(',').Append(x.Base.netId).AppendLine();
   }
   for(int i=n-1;i>=0;i--){var x=items[i];if(x!=null&&!x.IsDestroyed)x.Destroy();}
   if(n>0){items.RemoveRange(0,n);retired+=n;Activity(-n);}
 }
 void ClearSet(){
   Retire(items.Count);retired=0;skipShapes=0;
   Array.Clear(trails,0,4);Array.Clear(tips,0,4);
 }
 const int ice=0x72e9ff, amber=0xffb556, steel=0x465770, navy=0x172739;
 void Cabin(){
   Block B(float x,float y,float z,float w,float h,float d,int c,bool moving=false)=>Make(ship+P(x,y,z),P(w,h,d),c,moving:moving);
   B(0,-1.47f,.8f,5.6f,.25f,10,0x354658);B(0,1.62f,.8f,5.6f,.25f,10,navy);
   // Open, split windscreen. The sky remains visible above the instrument brow.
   B(0,1.31f,5.32f,5.63f,.45f,.87f,steel);
   B(0,.51f,5.34f,.125f,1.6f,.19f,navy);
   B(0,-.747f,4.92f,5.48f,1.23f,1.61f,0x263954);
   B(0,-.13f,4.38f,5.49f,.145f,1.01f,0x101d31);
   B(0,-.51f,4.085f,.96f,.51f,.1f,0x197a90);
   horizon=B(0,-.51f,4.02f,.78f,.031f,.03f,ice,true);
   B(0,1.37f,-4.12f,5.6f,.32f,.45f,steel);
   B(0,1.24f,-4.39f,3f,.057f,.045f,ice);
   for(int i=0;i<2;i++){
     int s=2*i-1;
     B(s*2.75f,0,.8f,.17f,3.2f,10,navy);
     B(s*2.26f,0,-4.04f,1.11f,2.9f,.22f,steel);
     B(s*1.6f,1.47f,.7f,.095f,.06f,9.45f,ice);
     B(s*1.06f,-1.32f,.74f,.047f,.028f,9.6f,amber);
     B(s*2.25f,-.77f,.77f,.86f,.2f,6.7f,0x283951);
     for(int n=0;n<2;n++)
       B(s*2.48f,.26f,-1.87f+n*3.23f,.37f,2.42f,.24f,steel);
     Make(ship+P(s*1.71f,.52f,5.25f),P(.156f,1.74f,.32f),steel,Quaternion.Euler(-19,0,29*s));
     B(s*1.35f,-.55f,4.08f,1.29f,.65f,.12f,0x071d34);
     B(s*1.35f,-.45f,4.004f,1.083f,.257f,.047f,0x40ceff);
     throttle[i]=B(s*1.09f,-.724f,4.004f,.52f,.059f,.047f,amber,true);

   }
   CabinDetails();
   Lamp(ship+P(-1.15f,.3f,-.7f),0x70bcff,9,6);
   Lamp(ship+P(1.18f,.12f,-1.6f),0xffbd79,5,5);
   Lamp(ship+P(0,.75f,2.87f),0xa9daff,23,9);Lamp(ship+P(0,.65f,-2.96f),0x8edfff,18,7);
 }
 void Exterior(){
   Plane();Ignite();
   portFill=Lamp(ship+P(-6,9,-5),0xe7f6ff,630,32);
   starboardFill=Lamp(ship+P(10,5,2),0x85bfff,440,29);
   tracker=Lamp(ship+P(0,-10,-14),0x86dfff,1050,42);
   Lamp(ship+P(0,5,-18),0x91deff,610,38);
   Make(ship+P(0,-39,0),P(610,.18f,610),0x365779);
   speed=Moving(ship+P(-8,-3,0),P(.05f,.05f,6),0xacc7d7);
 }
 void Approach(){
   LandingMarks();
   Lamp(deck+P(-4,8,4),0x8cd8ff,240,22);
   Lamp(deck+P(4,7,-7),0x589ddd,112,23);
   Lamp(deck+P(0,16,12),0x99ccff,475,42);
   Lamp(deck+P(0,20,-15),0x6888ba,350,45);
 }
 void Drop(float t){
   if(retired==0){ReleaseDoor(t);Exhaust(t,.51f-.46f*Ease(t,4.2f,6.8f));}
   float handoff=Ease(t,7.32f,8.42f);
   // The three key lights follow the drop after the aircraft exits the frame.
   tracker.Position=Vector3.Lerp(ship+P(0,-10,-14),ship+P(-1,-19,-15),Ease(t,7.1f,8.91f));
   tracker.Intensity=Mathf.Lerp(1050,338,handoff);
   portFill.Position=Vector3.Lerp(ship+P(-6,9,-5),ship+P(-9,-22,-23),handoff);
   starboardFill.Position=Vector3.Lerp(ship+P(10,5,2),ship+P(11,-18,-18),handoff);
   float phase=Mathf.Repeat((t-4.3f)*1.8f,1);
   speed.Position=ship+P(-8,-3,15-53*phase-80*Ease(t,7.2f,7.65f));
   speed.Scale=P(.05f,.05f,.01f+6*Ease(phase,0,.13f)*(1-Ease(phase,.78f,1)));
   for(int i=0;i<4;i++){
     float a=t-launch[i];if(a<0)continue;
     Vector3 Track(float k)=>ship+P((i%2*2-1)*(.36f+(i<2?3.38f:1.68f)*k)*(1-.65f*Ease(k,1.55f,3.5f)),-.8f-1.86f*k-2.96f*k*k,-3.84f-5.6f*k);
     var lead=Track(a);var tail=Track(Mathf.Max(0,a-.54f));var delta=lead-tail;
     if(trails[i]==null){
       trails[i]=Moving(lead,P(.1f,.1f,.12f),ice);
       tips[i]=Moving(lead,P(.46f,.46f,.58f),0xe1ffff,default,true);
     }
     tips[i].Position=lead;trails[i].Position=(lead+tail)*.5f;
     if(delta.sqrMagnitude>.0001f)trails[i].Rotation=Quaternion.LookRotation(delta);
     trails[i].Scale=P(.137f,.137f,Mathf.Max(.015f,delta.magnitude));
   }
 }
}
