using System;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using P=LabApi.Features.Wrappers.PrimitiveObjectToy;

internal enum VisualTier : byte { Hidden = 0, Core = 1, Full = 2 }
internal enum PartClass : byte { Joint = 0, Silhouette = 1, Armor = 2, Detail = 3 }

// Local dimensions are millimetres. +Z faces forward. Only the joint carriers move.
internal sealed partial class Shell : IDisposable {
    // The original bridge suit is one static shell on thirteen animation pivots.
    public const int Budget=407;
    public const int JointCount=13;
    public const int FirstCount=32;
    public const int CoreCount=112;
    const int white=0xe5edf1, pearl=0xbdcbd3, bevel=0x8297a7, titanium=0x4b6174;
    const int rubber=0x101722, weave=0x202c39, seal=0x070e17, navy=0x12355c, blue=0x0869b1;
    const int trace=0x00bfff;
    const int optic=0x83efff, strip=0x37bbff, amber=0xf69536;
    public static Vector3 M(float x,float y,float z)=>new Vector3(x,y,z)*.001f;
    static Quaternion R(float x=0,float y=0,float z=0)=>Quaternion.Euler(x,y,z);
    static Color Pigment(int c) {
        if(c==white)return new Color(1.24f,1.29f,1.31f,1);
        if(c==pearl)return new Color(.88f,.94f,1.02f,1);
        if(c==blue)return new Color(.08f,.56f,1.30f,1);
        if(c==navy)return new Color(.059f,.19f,.35f,1);
        if(c==optic)return new Color(1.65f,3.56f,4.0f,1);
        if(c==trace)return new Color(.025f,1.60f,4.0f,1);
        if(c==strip)return new Color(.11f,1.75f,3.70f,1);
        if(c==amber)return new Color(1.56f,.72f,.14f,1);
        return new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
    }
    readonly List<AdminToy> parts=new List<AdminToy>(Budget);
    readonly Dictionary<string,AdminToy> joints=new Dictionary<string,AdminToy>(13);
    readonly List<Action> plan=new List<Action>(Budget);
    readonly List<PartClass> planClass=new List<PartClass>(Budget);
    readonly PartClass[] partClass=new PartClass[Budget];
    public int Cubes,Cylinders,Capsules,Spheres,TextCount;
    public int Count=>parts.Count;
    public int Pending=>plan.Count-cursor;
    public int Drivers=>joints.Count;
    public int Writes{get;private set;}
    public Transform Root=>joints["pelvis"].Transform;
    int cursor;
    string bone;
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
            if(name=="wrist1" && GocMotion.HeldPropRig.CanAnchor()){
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
    void Bone(string name){bone=name;}
    void Shape(PrimitiveType type,int c,float x,float y,float z,float a,float b,float d,float rx,float ry,float rz,PartClass lod=PartClass.Detail){
        // Move the head pivot inside the helmet without changing its resting outline.
        if(bone=="head")y-=111f;
        string anchor=bone;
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
    TextToy chestLabel;
    string Stencil => $"<size=36><b><color=#192F48>{Title} / 0{Kit}</color></b></size>";
    internal void SetKit(int number){
        if (Kit==number) return;
        Kit=number;
        if(chestLabel!=null)chestLabel.TextFormat=Stencil;
    }
    internal string BadgeText=>chestLabel?.TextFormat;
    void Label(float x,float y,float z,float tilt,float unit,float yaw=180){
        string anchor=bone;
        planClass.Add(PartClass.Detail);
        plan.Add(()=>{
            var label=TextToy.Create(M(x,y,z),(R(-tilt,yaw)),Vector3.one*unit,null,false);
            label.Parent=joints[anchor].Transform;
            label.DisplaySize=new Vector2(200f,50f);
            chestLabel=label;
            label.TextFormat=Stencil;
            TextCount++;
            Add(label);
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
        Belt();Body();Head();
        for(int s=-1;s<=1;s+=2){Arm(s);Leg(s);}
        if(plan.Count!=Budget||planClass.Count!=Budget)throw new InvalidOperationException("Geometry budget exceeded");
        // Stable LOD reorder: 0..12 joints, 13..31 silhouette, 32..111 core armor, 112..406 micro details.
        // Because all 13 parent joints stay at 0..12, every static child at 13..406 already has its parent.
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
        try{props?.Dispose();RemoveNext(int.MaxValue);}
        finally{
            viewers.Clear();joints.Clear();Array.Clear(pivots,0,pivots.Length);plan.Clear();cursor=0;
            ReleaseMask();
        }
    }

    void B(int c,float x,float y,float z,float a,float b,float d,float rx=0,float ry=0,float rz=0,PartClass lod=PartClass.Detail)=>
        Shape(PrimitiveType.Cube,c,x,y,z,a,b,d,rx,ry,rz,lod);
    void E(int c,float x,float y,float z,float a,float b,float d,float rx=0,float ry=0,float rz=0,PartClass lod=PartClass.Detail)=>
        Shape(PrimitiveType.Sphere,c,x,y,z,a,b,d,rx,ry,rz,lod);
    void Disc(int c,float x,float y,float z,float diam,float thick,float rx=0,float rz=0,PartClass lod=PartClass.Detail)=>
        Shape(PrimitiveType.Cylinder,c,x,y,z,diam,thick*.5f,diam,rx,0,rz,lod);
    public int Kit{get;private set;}
    string Title=>Kit==1?"CMD":Kit==2?"ARC":Kit==3?"NGT":"HVY";
    // Three unbroken strokes in lens space. The six tips fold over the temples.
    // All nine segments are static children of the head, including during jumps.
    void CrossLens(){
        Vector3 Lens(float x,float y,float wrap=0) => new Vector3(x,135+y,152.8f-.14f*y-wrap);
        void Line(Vector3 a,Vector3 b){
            Vector3 delta=b-a, mid=(a+b)*.5f;
            var r=Quaternion.FromToRotation(Vector3.right,delta.normalized).eulerAngles;
            // Keep the horizontal stroke slightly narrower at the three-way crossing.
            float width=Mathf.Abs(delta.y)<2f ? 5.6f : 6.2f;
            B(trace,mid.x,mid.y,mid.z,delta.magnitude+1.05f,width,1.9f,r.x,r.y,r.z);
        }
        for(int i=-1;i<=1;i++){
            var left=Lens(-65,-i*23f);
            var right=Lens(65,i*23f);
            Line(Lens(-84,i==0?1.4f:-i*27f,6.4f),left);
            Line(left,right);
            Line(right,Lens(84,i*27f,6.4f));
        }
    }
    // Compact sealed helmet. A sunken continuous lens sits behind two swept white brows.
    void Head(){
        Bone("head");
        E(rubber,0,114,-11,226,267,254,lod:PartClass.Armor);
        E(white,0,156,-13,244,211,282,lod:PartClass.Silhouette);
        B(pearl,0,222,-8,130,44,162,5);
        B(white,0,237,-5,110,26,143,5);
        B(navy,0,251,-2,23,4,119,5);
        B(white,0,193,97,149,59,56,-20,lod:PartClass.Armor);
        B(white,0,216,72,135,39,76,-32);
        B(titanium,0,201,124,37,12,6,-20);
        B(blue,0,201,129,20,5,4,-20);
        B(seal,0,129,116,163,96,57,-9,lod:PartClass.Silhouette);
        B(navy,0,135,145,148,56,9,-8,lod:PartClass.Armor);
        CrossLens();
        B(white,0,180,130,149,22,46,-13,lod:PartClass.Armor);
        B(titanium,0,168,148,154,7,13,-9);
        B(seal,0,101,136,104,19,31,-16);
        B(navy,0,53,145,28,10,8,-19);
        B(rubber,0,65,111,118,72,61,-16,lod:PartClass.Armor);
        B(pearl,0,31,106,98,26,51,-17);
        B(white,0,50,130,68,32,28,-19,lod:PartClass.Armor);
        B(seal,0,77,138,60,24,14,-20);
        for(int k=-1;k<=1;k++)B(titanium,k*14,77,147,5,17,5,-20);
        B(pearl,0,124,-124,158,92,37,6,lod:PartClass.Armor);
        B(weave,0,135,-145,116,32,14);
        B(strip,0,138,-153,51,6,4);
        for(int s=-1;s<=1;s+=2) {
            B(pearl,s*91,179,82,52,74,80,-8,30*s,-16*s,PartClass.Armor);
            B(seal,s*92,132,110,64,84,29,-9,45*s);
            B(white,s*89,176,120,55,20,32,-8,37*s,-10*s);
            B(white,s*60,80,133,22,60,21,-18,30*s,-33*s);
            B(weave,s*59,68,142,8,27,7,-18,30*s,-33*s);
            B(white,s*95,186,104,56,35,43,-18,41*s,-20*s);
            B(white,s*71,76,107,39,85,52,-17,30*s,-34*s,PartClass.Armor);
            B(pearl,s*99,87,70,33,92,53,-8,15*s,-14*s);
            B(weave,s*112,122,-2,29,123,111,9,lod:PartClass.Armor);
            Disc(titanium,s*129,122,0,92,12,0,90);
            Disc(white,s*137,122,0,76,10,0,90);
            Disc(navy,s*144,122,0,40,6,0,90);
            B(strip,s*148,122,0,3,9,21);
            B(white,s*83,119,-99,44,84,66,7,-33*s);
            B(titanium,s*60,226,-72,10,13,62,25);
            B(pearl,s*108,192,-24,22,42,94,11,3*s,-26*s);
            B(navy,s*119,187,-20,7,12,58,11,0,-21*s);
        }
    }
    void Body(){
        Bone("chest");
        // The origin is 320 mm above the hips. Flexible seals are visible at the waist.
        E(weave,0,54,-4,411,434,251,lod:PartClass.Silhouette);
        E(rubber,0,-125,0,298,290,204,lod:PartClass.Silhouette);
        Disc(seal,0,230,-7,170,109,lod:PartClass.Silhouette);
        Disc(titanium,0,251,-7,181,24);
        Disc(rubber,0,265,-7,169,13);
        Disc(pearl,0,231,-5,207,17,lod:PartClass.Armor);
        B(navy,0,217,95,90,19,17,-6);
        B(strip,0,218,105,43,4,4,-6);
        B(pearl,0,174,-7,321,65,217,lod:PartClass.Armor);
        B(weave,0,131,95,361,118,64,lod:PartClass.Armor);
        B(navy,0,124,132,221,77,18,5,lod:PartClass.Armor);
        B(white,0,160,129,196,34,23,5,lod:PartClass.Armor);
        // Thin staggered abdominal lamellae, each narrower than the upper plate.
        for(int i=0;i<3;i++){
            B(i==0?white:pearl,0,-15-i*55,115-i*6,206-i*16,46,28,-9,lod:PartClass.Armor);
            B(titanium,0,-34-i*55,131-i*6,171-i*16,7,7);
            for(int s=-1;s<=1;s+=2)B(bevel,s*(83-8*i),-14-i*55,130-i*6,13,24,7,-10,0,-9*s);
        }
        B(white,0,61,119,139,83,57,-11,lod:PartClass.Silhouette);
        B(navy,0,81,148,64,15,6,-11);
        B(strip,0,82,152,35,5,3,-11);
        // Reuse the small trim slot as a single role label above the raised GOC letters.
        Label(0,168,146,-5,.0096f);
        // Very shallow carried back shell, no projecting pack.
        B(rubber,0,66,-108,284,269,55,lod:PartClass.Armor);
        B(pearl,0,92,-133,162,208,37,-3,lod:PartClass.Armor);
        B(white,0,168,-141,181,72,47,-7,lod:PartClass.Armor);
        B(weave,0,76,-158,66,140,20);
        B(navy,0,100,-171,39,81,7);
        B(strip,0,112,-176,9,45,4);
        for(int j=0;j<3;j++)B(titanium,0,48-j*13,-171,39,6,6);
        for(int s=-1;s<=1;s+=2){
            B(weave,s*151,15,-1,57,211,163,0,0,-10*s);
            B(white,s*124,120,114,120,113,47,-8,21*s,-7*s,PartClass.Armor);
            B(white,s*82,77,126,130,59,46,-9,10*s,23*s,PartClass.Armor);
            B(white,s*136,165,98,83,53,62,15,29*s,-18*s);
            B(pearl,s*169,75,74,42,101,78,0,24*s,-14*s);
            B(white,s*104,225,-12,36,71,181,-7,0,-21*s,PartClass.Armor);
            B(weave,s*90,171,144,28,42,13,-12,11*s,-7*s);
            B(bevel,s*90,176,153,18,16,7,-12,11*s,-7*s);
            B(blue,s*91,158,148,17,5,7,-12,11*s,-7*s);
            B(titanium,s*134,108,141,45,9,10,-9,20*s,-7*s);
            B(s==1?strip:amber,s*134,109,148,24,5,4,-9,20*s,-7*s);
            B(bevel,s*144,127,-139,18,69,9,0,-20*s,-13*s);
            B(navy,s*72,173,-166,21,35,8,-9,0,-11*s);
            B(pearl,s*18,113,-175,9,58,8);
            B(white,s*84,-21,-124,33,47,24,0,-15*s,-16*s);
            B(pearl,s*122,10,89,54,103,48,-10,26*s,-23*s);
            B(navy,s*166,148,123,36,21,6,-8,24*s,-6*s);
            B(white,s*137,204,-6,79,38,156,1,0,-15*s);
            B(titanium,s*139,225,-18,31,9,121,0,0,-15*s);
            B(white,s*111,116,-117,68,172,65,1,-22*s,-15*s,PartClass.Armor);
            B(pearl,s*92,11,-122,52,117,42,0,-14*s,-22*s);
            B(navy,s*95,147,-154,16,65,8,0,-20*s,-12*s);
            B(weave,s*134,-60,0,46,156,125,0,0,-8*s,PartClass.Armor);
            for(int i=0;i<3;i++){
                B(bevel,s*(157-i*4),-19-44*i,2,15,28,121,-7,0,-7*s);
                B(weave,s*69,-42-37*i,-112,79,22,22,0,0,-6*s);
            }
        }
        // Raised GOC lettering facing the viewer.
        B(white,0,125,145,114,43,6,5);
        B(navy,0,125,149,110,38,6,5);
        for(int i=0;i<3;i++){
            float x=33-i*33;
            B(white,x+11,125,154,5,24,4);
            B(white,x,135,155,24,5,4);
            B(white,x,115,153,24,5,4);
            if(i<2)B(white,x-11,i==0?120:125,154,5,i==0?14:24,4);
            if(i==0)B(white,x-6,125,155,14,4,4);
        }
    }
    void Belt(){
        Bone("pelvis");
        E(rubber,0,19,-8,317,210,213,lod:PartClass.Silhouette);
        E(weave,0,145,-7,289,220,199,lod:PartClass.Armor);
        B(weave,0,98,-3,312,59,198,lod:PartClass.Armor);
        B(titanium,0,98,107,87,53,28);
        B(rubber,0,98,123,64,35,10);
        B(blue,0,98,130,33,10,6);
        B(pearl,0,20,88,109,63,28,-16,lod:PartClass.Armor);
        B(bevel,0,14,103,39,14,6,-16);
        B(pearl,0,81,-102,142,67,40,lod:PartClass.Armor);
        for(int s=-1;s<=1;s+=2){
            B(white,s*118,64,69,60,120,55,8,31*s,-21*s,PartClass.Armor);
            B(navy,s*157,96,6,25,62,73);
            B(pearl,s*111,65,-78,64,94,49,9,-27*s,-12*s,PartClass.Armor);
            B(weave,s*68,99,102,24,53,24);
        }
    }
}

