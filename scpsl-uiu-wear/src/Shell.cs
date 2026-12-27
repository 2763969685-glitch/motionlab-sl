using System;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using P=LabApi.Features.Wrappers.PrimitiveObjectToy;

internal enum VisualTier : byte { Hidden = 0, Core = 1, Full = 2 }
internal enum PartClass : byte { Joint = 0, Silhouette = 1, Armor = 2, Detail = 3 }

// Local dimensions are millimetres. +Z faces forward. Only the joint carriers move.
internal sealed partial class Shell : IDisposable {
    // Geometry and exact per-tier counts come from the same validated model.
    const int JointCount=13;
    internal const int FirstCount=32;
    public static Vector3 M(float x,float y,float z)=>new Vector3(x,y,z)*.001f;
    static Quaternion R(float x=0,float y=0,float z=0)=>Quaternion.Euler(x,y,z);
    public int Kit { get; }
    static Color Pigment(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
    readonly List<AdminToy> parts=new List<AdminToy>(Budget);
    readonly Dictionary<string,AdminToy> joints=new Dictionary<string,AdminToy>(13);
    readonly List<Action> plan=new List<Action>(Budget);
    readonly List<PartClass> planClass=new List<PartClass>(Budget);
    readonly PartClass[] partClass=new PartClass[Budget];
    public int Cubes,Cylinders,Capsules,Spheres;
    public int Count=>parts.Count;
    public int Pending=>plan.Count-cursor;
    public int Drivers=>joints.Count;
    public int Writes{get;private set;}
    public Transform Root=>joints["pelvis"].Transform;
    int cursor;

    // Client-side Lerp weight is clamp01(frameSeconds * 0.3 * smoothing).
    // LabAPI 1.1.7 writes 256 - MovementSmoothing for nonzero settings.
    // Configure just the four hinges once at spawn. No recurring SyncVar write.
    const byte LegClientRate=32;
    const byte LegSmoothing=256-LegClientRate;
    const byte CoreSmoothing=256-56;
    const byte PelvisSmoothing=256-48;
    void Add(AdminToy x,bool moving=false,bool leg=false){
        int index=parts.Count;
        parts.Add(x);
        x.IsStatic=!moving;
        x.SyncInterval=moving?0f:1f;
        x.MovementSmoothing=(byte)(!moving||Drivers==1?0:Drivers<=3?CoreSmoothing:leg?LegSmoothing:116);
        if(CanCullObservers)x.Base.netIdentity.visible=Mirror.Visibility.ForceHidden;
        x.Spawn();
        if(x.Base.netId==0)throw new InvalidOperationException("Unregistered piece");
        ExposeNewPart(x,index);
    }
    void Joint(string name,string parent,Vector3 offset){
        planClass.Add(PartClass.Joint);
        plan.Add(()=>{
            AdminToy x;
            // A movable waypoint can carry the stock pickup in the observer's local space.
            // Reuse the existing joint. Never let this anchor claim surrounding players.
            if(name=="wrist1" && UiuMotion.HeldPropRig.CanAnchor()){
                var wrist=WaypointToy.Create(offset,Quaternion.identity,Vector3.one,null,false);
                wrist.BoundsSize=Vector3.zero;
                wrist.PriorityBias=-10000f;
                x=wrist;
            }else{
                var pivot=P.Create(offset,Quaternion.identity,Vector3.one,null,false);
                pivot.Flags=(AdminToys.PrimitiveFlags)0;
                pivot.Type=PrimitiveType.Cube;
                x=pivot;
            }
            x.Parent=parent==null ? player.ReferenceHub.transform : joints[parent].Transform;
            pivots[joints.Count]=x;
            joints.Add(name,x);
            Add(x,true,name.StartsWith("thigh",StringComparison.Ordinal)||name.StartsWith("shin",StringComparison.Ordinal));
        });
    }
    void Shape(string anchor,PrimitiveType type,int c,float x,float y,float z,float a,float b,float d,float rx,float ry,float rz,PartClass lod=PartClass.Detail){
        planClass.Add(lod);
        plan.Add(()=>{
            var piece=P.Create(M(x,y,z),R(rx,ry,rz),M(a,b,d),null,false);
            piece.Parent=joints[anchor].Transform;
            piece.Type=type;piece.Color=Pigment(c);
            piece.Flags=AdminToys.PrimitiveFlags.Visible;
            if(type==PrimitiveType.Cube)Cubes++;
            else if(type==PrimitiveType.Cylinder)Cylinders++;
            else if(type==PrimitiveType.Capsule)Capsules++;
            else if(type==PrimitiveType.Sphere)Spheres++;
            Add(piece);
        });
    }
    // Fixed array order for the hot path. Each side is upper arm, wrist, thigh, shin, boot.
    const int Pelvis=0,Chest=1,HeadPivot=2,Left=3,Right=8;
    public void Assemble(){
        // Parent first. Both legs and both arms use fixed local pivots.
        Joint("pelvis",null,Vector3.down*1200f);
        Joint("chest","pelvis",M(0,320,0));
        Joint("head","chest",M(0,359,10));
        for(int s=-1;s<=1;s+=2){
            Joint("arm"+s,"chest",M(s*223,179,0));
            Joint("wrist"+s,"arm"+s,M(0,-287,0));
            Joint("thigh"+s,"pelvis",M(s*90,0,0));
            Joint("shin"+s,"thigh"+s,M(0,-443,0));
            Joint("boot"+s,"shin"+s,M(0,-443,0));
        }
        AddUniform(Kit);
        if(plan.Count!=Budget||planClass.Count!=Budget)throw new InvalidOperationException("Geometry budget exceeded");
        // Stable order for every tier, with parents always before their children.
        var orderedPlan=new List<Action>(Budget);
        int jointCnt=0,silCnt=0,armorCnt=0;
        for(int tier=0;tier<=3;tier++){
            var target=(PartClass)tier;
            for(int i=0;i<Budget;i++){
                if(planClass[i]!=target)continue;
                partClass[orderedPlan.Count]=target;
                orderedPlan.Add(plan[i]);
                if(target==PartClass.Joint)jointCnt++;
                else if(target==PartClass.Silhouette)silCnt++;
                else if(target==PartClass.Armor)armorCnt++;
            }
        }
        if(jointCnt!=JointCount||jointCnt+silCnt!=FirstCount||jointCnt+silCnt+armorCnt!=CoreCount||orderedPlan.Count!=Budget)
            throw new InvalidOperationException($"LOD partition mismatch: j={jointCnt} s={silCnt} a={armorCnt} tot={orderedPlan.Count}");
        plan.Clear();plan.AddRange(orderedPlan);
        planClass.Clear();
    }
    public void PublishNext(int limit){
        int end=Math.Min(plan.Count,cursor+limit);
        while(cursor<end){plan[cursor]();plan[cursor]=null;cursor++;}
    }
    public void RemoveNext(int limit){
        while(parts.Count>0&&limit-->0){
            var x=parts[parts.Count-1];parts.RemoveAt(parts.Count-1);
            if(!x.IsDestroyed)x.Destroy();
        }
    }
    public void Dispose(){
        try{try{props?.Dispose();}finally{RemoveNext(int.MaxValue);}}
        finally{
            viewers.Clear();joints.Clear();Array.Clear(pivots,0,pivots.Length);plan.Clear();cursor=0;
            ReleaseMask();
        }
    }

}
