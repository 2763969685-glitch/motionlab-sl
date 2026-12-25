using System;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
#if SL15
using PrimitiveType=AdminToys.PrimitiveToyType;
#endif
public sealed partial class NightWinter {
 static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
#if SL15
 // SurfaceZone_ArtPass, the elevated roadway by Gate A above Garage_Underpass.
 // The old bridge at z=-42 no longer has a walkable surface in 15.0.
 static readonly Vector3 deck=P(-13.5f,301.025f,-4f),ship=deck+P(4,56,19);
#else
 static readonly Vector3 deck=P(0,300,-42),ship=deck+P(4,56,19);
#endif

 readonly List<AdminToy> items=new List<AdminToy>(1900);
 Block hullRoot;
 int stage=6;
 const int ice=0x72e9ff, amber=0xffb556, steel=0x465770, navy=0x172739;
 int peak,created;
 static Color Tint(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
 void Publish(AdminToy x){
   if(created>=2000 || items.Count>=2000)throw new Exception("Show budget exceeded");
   items.Add(x);
   // Sync moving toy groups at up to 30 Hz. Coalesce intra-frame
   // transforms while keeping the player camera on its 30 Hz clock.
   x.SyncInterval=.026f;x.MovementSmoothing=38;
   // Record in strict construction order. Parents, then their moving and
   // fixed children, share the same launch budget even for the LZ.
   staticQueue.Enqueue(x);
   created++; peak=Math.Max(peak,items.Count);

 }
 Block Moving(Vector3 p,Vector3 scale,int color,Quaternion rot=default,bool ball=false)=>
   Make(p,scale,color,rot,ball,true);
 Block Make(Vector3 pos,Vector3 dim,int color,Quaternion rot=default,bool ball=false,bool moving=false,bool disk=false,Transform parent=null,bool pivot=false){
   var x=Block.Create(pos,rot.Equals(default(Quaternion))?Quaternion.identity:rot,dim,null,false);
   if(parent!=null)x.Parent=parent;
   x.Type=disk?PrimitiveType.Cylinder:ball?PrimitiveType.Sphere:PrimitiveType.Cube;
   // Static toys send their initial transform and take no part in LateUpdate.
   x.IsStatic=!moving;
   var tint=Tint(color);
   if(color==ice || color==amber || color==0x40ceff || color==0xe1ffff || color==0xacc7d7)
     tint=new Color(tint.r*1.7f,tint.g*1.7f,tint.b*1.7f,1);

   if(color==0xf6fdff)
     tint=new Color(tint.r*3.45f,tint.g*3.45f,tint.b*3.45f,1);
   if(color==0x1975e5)tint=new Color(.09f,.416f,1.33f,1);
   if(color==0x209de8)tint=new Color(.075f,.735f,1.84f,1);
   if(color==0x49b7fd)tint=new Color(.13f,1.02f,2.05f,1);
   if(color==0x87e3fc)tint=new Color(.52f,1.52f,2.25f,1);
   if(color==0x257ff7)tint=new Color(.084f,.486f,1.37f,.24f);
   if(color==0x209fff)tint=new Color(.116f,.687f,1.57f,.26f);
   if(color==0x35bfff)tint=new Color(.17f,.775f,1.65f,.26f);
   if(color==0x7fe5ff)tint=new Color(.5f,1.36f,1.94f,.68f);
   if(color==0xc6faff)tint=new Color(1.21f,1.92f,2.32f,.82f);
   x.Color=tint; x.Flags=pivot?(AdminToys.PrimitiveFlags)0:AdminToys.PrimitiveFlags.Visible;
   Publish(x);return x;
 }
 LightSourceToy Lamp(Vector3 p,int c,float intensity,float range){
   var l=LightSourceToy.Create(p,null,false);
   l.Type=LightType.Point;l.Color=Tint(c);l.Range=range;l.Intensity=intensity;l.ShadowType=LightShadows.None;
   Publish(l);l.SyncInterval=.117f;return l;
 }

 static float Ease(float t,float a,float b){
   float k=Mathf.Clamp01((t-a)/(b-a));return k*k*(3-2*k);
 }
 static float Settle(float t,float a,float b){
   float k=Mathf.Clamp01((t-a)/(b-a));return k*k*k*(10+k*(-15+6*k));
 }
 struct Panel {
   public Vector3 p,d;
   public Quaternion q;
   public int c;
   public bool ball,disk;
 }
 readonly List<Panel> panels=new List<Panel>(240);
 void Scenery(Vector3 p,Vector3 d,int c,Quaternion rotation,bool disk=false,bool ball=false) =>
    panels.Add(new Panel{p=p-ship,d=d,c=c,q=rotation,ball=ball,disk=disk});
 int capsuleEnd,beaconStart,beaconEnd;
 readonly List<AdminToy> leaving=new List<AdminToy>(320);
 void HideCapsule(){
   // Return control immediately. Only the non-colliding capsule tree can
   // disappear as one parent and be dismantled safely behind the handoff.
   pod.Scale=Vector3.one*.001f;
   pod.Position=LZHidden;
   for(int i=landingBegin;i<capsuleEnd;i++){
     leaving.Add(items[i]);items[i]=null;
   }
 }
 void Reclaim(int limit){
   while(leaving.Count>0 && limit-->0){
     int n=leaving.Count-1;var item=leaving[n];leaving.RemoveAt(n);
     if(item!=null&&!item.IsDestroyed)item.Destroy();
   }
 }
 void ClearSet(){
   for(int i=items.Count-1;i>=0;i--){
     var b=items[i];
     if(b!=null && b.Base!=null){if(b.Base.netId!=0)b.Destroy();else UnityEngine.Object.Destroy(b.Base.gameObject);}
   }
   staticQueue.Clear();items.Clear();panels.Clear();bay.Clear();
 }
}
