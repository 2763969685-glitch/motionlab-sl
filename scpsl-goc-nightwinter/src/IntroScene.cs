using System;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
#if SL15
using PrimitiveType=AdminToys.PrimitiveToyType;
#endif
internal sealed partial class Briefing {
 static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
 // The full camera orbit must stay in the playable position range.
 // The previous origin clipped the lens at the west and upper limits.
 static readonly Vector3 deck=P(-116,356,-42),ship=P(-61,373,73);
 readonly List<AdminToy> items=new List<AdminToy>(400);
 int peak,created;
 static Color Tint(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
 void Publish(AdminToy x){
   if(buildingCabin){
      x.SyncInterval=.079f;x.MovementSmoothing=88;
      interior.Add(x);created++;return;
   }
   if(created>=2000 || LiveCount>=2000)throw new Exception("Show budget exceeded");
   if(staging)pending.Add((Block)x);else items.Add(x);
   // Default to 30 steps/s outside active seal drivers. Coalesce intra-frame
   // transforms while keeping the player camera on its own 30 Hz clock.
   x.SyncInterval=.026f;x.MovementSmoothing=38;
   if(warming)introQueue.Enqueue(x);else Register(x);
   created++;peak=Math.Max(peak,LiveCount);Activity(1);
 }
 void Register(AdminToy x){
   if(spawnToy!=null){
     spawnToy(x);
     return;
   }
   x.Spawn();
   if(x.Base.netId==0)throw new Exception("Unregistered network object");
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
   if(color==porcelain)
     tint=new Color(1.42f,1.31f,1.225f,1);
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
   if(color==0xffdb72)tint=new Color(3.7f,1.35f,.26f,1);
   if(color==0xff8d38)tint=new Color(2.57f,.58f,.104f,.35f);
   if(color>=0xff7120 && color<=0xff7123)tint=new Color(2.91f,.55f,.075f,.36f-.08f*(color-0xff7120));
   x.Color=tint; x.Flags=pivot?(AdminToys.PrimitiveFlags)0:AdminToys.PrimitiveFlags.Visible;
   Publish(x);return x;
 }
 LightSourceToy Lamp(Vector3 p,int c,float intensity,float range){
   var l=LightSourceToy.Create(p,null,false);
   l.Type=LightType.Point;l.Color=Tint(c);l.Range=range;l.Intensity=intensity;l.ShadowType=LightShadows.None;
   Publish(l);l.SyncInterval=.095f;return l;
 }
 readonly System.Text.StringBuilder record=new System.Text.StringBuilder(65536);
 void Retire(int n,bool retain=false){
   for(int i=0;i<n;i++){
     var x=items[i];
     if(x==null||x.IsDestroyed)continue;
     if(retired+i<reused)continue;
     record.Append(++listed).Append(',').Append(stage).Append(',').Append(retired+i+1-reused)
           .Append(',').Append(x is Block b?b.Type.ToString():"Light").Append(',').Append(x.Base.netId).AppendLine();
   }
   if(retain){
     for(int i=0;i<n;i++)parked.Add((Block)items[i]);
     items.RemoveRange(0,n);retired+=n;return;
   }
   for(int i=n-1;i>=0;i--){var x=items[i];if(x!=null&&x.Base!=null){if(x.Base.netId!=0)x.Destroy();else UnityEngine.Object.Destroy(x.Base.gameObject);}}
   if(n>0){items.RemoveRange(0,n);retired+=n;Activity(-n);}
 }
 void ClearSet(){
   Retire(items.Count);retired=reused=0;skipShapes=0;

 }
 const int ice=0x72e9ff, amber=0xffb556, steel=0x465770, navy=0x172739;
}
