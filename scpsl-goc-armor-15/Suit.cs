using System;
using System.Collections.Generic;
using System.Reflection;
using Mirror;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

namespace Goc09.Wear15;

internal sealed class Suit:IDisposable
{
    private static readonly PropertyInfo Kind=typeof(PrimitiveObjectToy).GetProperty("Type")!;
    private static readonly PropertyInfo Flags=typeof(PrimitiveObjectToy).GetProperty("Flags")!;
    private static readonly object Cube=Enum.Parse(Kind.PropertyType,"Cube");
    private static readonly object Cylinder=Enum.Parse(Kind.PropertyType,"Cylinder");
    private static readonly object Capsule=Enum.Parse(Kind.PropertyType,"Capsule");
    private static readonly object Hide=Enum.Parse(Flags.PropertyType,"None");
    private static readonly object Show=Enum.Parse(Flags.PropertyType,"Visible");
    private static readonly Plate[] Plates=Plate.Load();
    private static bool IsCore(Plate p)=>p.Socket=="Head"||p.Socket=="Chest";
    private static readonly int CoreSize=Array.FindAll(Plates,IsCore).Length;
    private static readonly HashSet<string> LimbNames=new(Array.ConvertAll(
        Array.FindAll(Plates,p=>!IsCore(p)),p=>p.Socket));
    internal static void Validate()
    {
        if(!Flags.CanWrite||!Kind.CanWrite||Plates.Length==0)throw new InvalidOperationException("15.0 装甲接口不可用。");
        for(int i=0;i<Plates.Length;i++)
            if(IsCore(Plates[i])!=(i<CoreSize))throw new InvalidOperationException("头胸甲必须排在清单前面。");
    }
    // Reuse the first visible part as the pivot when its transform scale is uniform,
    // or all child axes match it. Rotated parts on an anisotropic parent
    // would shear, so those sockets retain a hidden unit pivot.
    private static readonly HashSet<string> Direct=FindRoots();
    private static HashSet<string> FindRoots()
    {
        var first=new Dictionary<string,Plate>();
        var usable=new HashSet<string>();
        foreach(var part in Plates)
        {
            if(!first.TryGetValue(part.Socket,out var a))
            {
                first.Add(part.Socket,part);usable.Add(part.Socket);continue;
            }
            var scale=a.TransformScale;
            bool uniform=scale.x==scale.y&&scale.x==scale.z;
            if(!uniform&&Math.Abs(Quaternion.Dot(a.Rotation,part.Rotation))<.9999999f)
                usable.Remove(part.Socket);
        }
        return usable;
    }
    private static Vector3 Divide(Vector3 a,Vector3 b)=>new(a.x/b.x,a.y/b.y,a.z/b.z);
    // Convert rigid children to their parent's space once for all wearers.
    private static readonly (Vector3 p,Quaternion q,Vector3 scale)[] Bindings=Bind();
    private static (Vector3,Quaternion,Vector3)[] Bind()
    {
        var first=new Dictionary<string,Plate>();
        return Array.ConvertAll(Plates,p=>{
            if(!Direct.Contains(p.Socket))return (p.Position,p.Rotation,p.TransformScale);
            if(!first.TryGetValue(p.Socket,out var parent))
            {
                first.Add(p.Socket,p);
                return (p.Position,p.Rotation,p.TransformScale);
            }
            var inverse=Quaternion.Inverse(parent.Rotation);
            return (Divide(inverse*(p.Position-parent.Position),parent.TransformScale),
                    inverse*p.Rotation,Divide(p.TransformScale,parent.TransformScale));
        });
    }

    private sealed class Joint
    {
        internal readonly PrimitiveObjectToy Toy;
        internal readonly Plate? Offset;
        internal readonly int Lane;
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal double MissingSince=-1;
        internal Joint(PrimitiveObjectToy toy,string name,Plate? offset)
        {
            Toy=toy;Offset=offset;
            boot=name=="FootL"||name=="FootR";
            pivot=offset==null?Vector3.zero:Quaternion.Inverse(offset.Rotation)*offset.Position;
            Lane=name switch {
                "ArmL" or "ForeL"=>1, "ArmR" or "ForeR"=>2,
                "ThighL" or "ShinL" or "FootL"=>3, "ThighR" or "ShinR" or "FootR"=>4,
                _=>0
            };
        }
        private readonly bool boot;
        private readonly Vector3 pivot;
        private Vector3 nextP;
        private Quaternion nextQ;
        private float deltaSq,dot;
        private double lastMotion;
        private bool settling,rest;
        internal bool NeedsWrite;
        internal bool Stage((Vector3 p,Quaternion q) pose,bool far,bool restore,bool primary,double now,bool lite=false)
        {
            // Test the anatomical pivot (a shoulder block's centre is offset).
            // Compare against the last published pose, not the last sample.
            var previous=nextP;
            var rotation=nextQ;
            nextP=pose.p;
            nextQ=pose.q;
            if(Offset!=null)
            {
                nextP+=nextQ*Offset.Position;
                nextQ*=Offset.Rotation;
            }
            if((nextP-previous).sqrMagnitude>.00000225f||Math.Abs(Quaternion.Dot(nextQ,rotation))<.9999939f)
            {
                settling=true;
                lastMotion=now;
            }
            rest=settling&&now-lastMotion>=.18;
            float error=(pose.p-(Position-Rotation*pivot)).sqrMagnitude;
            deltaSq=(nextP-Position).sqrMagnitude;
            dot=Math.Abs(Quaternion.Dot(Rotation,nextQ));
            float limit=primary ? (far ? .061f : Lane==0 ? .017f : Lane<3 ? .021f : .016f) : (far ? .090f : .034f);
            if(boot&&!far)limit=Math.Min(limit,.024f);
            float turn=primary ? (far ? .99580493f : Lane>=3 ? .99965732f : .9988484f) : (far ? .99144486f : .99862953f);
            // Head and chest alone have no moving pelvis to trigger the lane.
            if(lite)
            {
                limit=far ? .032f : .016f;
                turn=far ? .9978589f : .9993908f;
            }
            // Wake the entire linked chain on significant motion. Smaller
            // corrections ride on that sample only if visible at this range.
            bool wake=restore||error>limit*limit||dot<turn;
            float follow=Lane==0 ? (far ? .014f : .009f) : Lane>=3 ? (far ? .012f : .008f) : (far ? .044f : .03f);
            NeedsWrite=wake||Lane==0&&dot<.9998477f||error>follow*follow||dot<(far ? .99756405f : .9988484f);
            if(rest&&(deltaSq>.000009f||dot<.99997563f))
            {
                NeedsWrite=true;
                return true;
            }
            return wake;
        }
        internal void Publish(bool far)
        {
            bool arm=Lane==1||Lane==2;
            if(rest)settling=false;
            float moveSq=!settling ? .000009f : arm ? (far ? .000625f : .000196f) : far ? .000196f : .000049f;
            float cosHalf=!settling ? .99997563f : arm ? (far ? .9986295f : .99965732f) : Lane==0 ? .9998477f : far ? .9993908f : .9998477f;
            if(deltaSq>moveSq)Toy.Position=Position=nextP;
            if(dot<cosHalf)Toy.Rotation=Rotation=nextQ;
            NeedsWrite=false;
        }
        internal void Initialize((Vector3 p,Quaternion q) pose)
        {
            Stage(pose,false,true,true,0);
            Toy.Position=Position=nextP;
            Toy.Rotation=Rotation=nextQ;
            NeedsWrite=false;
        }
    }
    private readonly Player owner;
    private readonly int life;
    private readonly Fit fit;
    private readonly List<(PrimitiveObjectToy toy,NetworkIdentity id)> owned=new();
    private readonly Dictionary<string,Joint> joints=new();
    private readonly HashSet<string> available;
    private readonly List<(PrimitiveObjectToy toy,Plate plate,int coat)> painted=new();
    private readonly bool[] due=new bool[5];
    private int coat,buildIndex,paintIndex,checkIndex,pending;
    private int firstLimb=-1;
    internal bool CoreOnly {get;private set;}
    private int Limit=>CoreOnly?CoreSize:Plates.Length;
    private double sampleAt,rangeAt,missingAt=-1,repaintAt;
    private readonly double startFraction;
    private bool odd,far,disposed,ready,repainting,started,alone;
    internal bool SameLife=>!disposed&&GocArmor.Valid(owner)&&owner.LifeId==life;
    internal string Status=>!fit.HasBody?"未取得完整人形骨架，仅按视角跟随头胸":CoreOnly?"轻量模式，仅跟随头胸":"跟随角色骨架";
    internal Suit(Player p,int paintIndex,int slot,bool coreOnly=false)
    {
        owner=p;life=p.LifeId;coat=paintIndex;CoreOnly=coreOnly;
        odd=(slot&1)!=0;startFraction=(slot*3%8)/8.0;
        fit=new Fit(p);
        fit.Sample();
        available=new HashSet<string>(fit.Poses.Keys);
        if(!SameLife||fit.Poses.Count<2)throw new InvalidOperationException("角色已失效。");
    }
    internal void SetCoreOnly(bool lite)
    {
        if(CoreOnly==lite)return;
        CoreOnly=lite;
        // Keep the exact same head and chest identities across both modes.
        ready=false;waitSince=-1;pending=0;
        if(!lite||firstLimb<0)return;
        RemoveFrom(firstLimb);
        firstLimb=-1;checkIndex=0;buildIndex=CoreSize;
        foreach(var key in LimbNames)joints.Remove(key);
        painted.RemoveAll(item=>!IsCore(item.plate));
        paintIndex=Math.Min(paintIndex,painted.Count);
    }
    private PrimitiveObjectToy Create(Vector3 scale,Transform? parent,object shape)
    {
        var toy=PrimitiveObjectToy.Create(Vector3.zero,Quaternion.identity,scale,parent,false)
            ??throw new InvalidOperationException("无法创建挂甲物件。");
        var id=toy.GameObject.GetComponent<NetworkIdentity>();
        if(id==null){UnityEngine.Object.Destroy(toy.GameObject);throw new InvalidOperationException("没有挂甲网络标识。");}
        owned.Add((toy,id));
        Kind.SetValue(toy,shape);
        return toy;
    }
    private void HideOwner(NetworkIdentity id)
    {
        var peer=owner.ConnectionToClient??throw new InvalidOperationException("穿戴者已断线。");
        // Mirror may rebuild observers. Only send a hide on an actual transition.
        if(!id.observers.ContainsKey(peer.connectionId))return;
        peer.Send(new ObjectHideMessage{netId=id.netId});
        id.observers.Remove(peer.connectionId);
        peer.observing.Remove(id);
    }
    private void Spawn(PrimitiveObjectToy toy,bool child)
    {
        toy.IsStatic=child;
        toy.SyncInterval=child ? .1f : far ? .10f : .05f;
        toy.MovementSmoothing=(byte)(child?0:4);
        toy.Spawn();
        if(toy.IsDestroyed||!toy.IsNetworkSpawned)throw new InvalidOperationException("挂甲同步失败。");
        HideOwner(owned[owned.Count-1].id);
    }
    internal void Repaint(int index)
    {
        if(coat==index)return;
        coat=index;
        paintIndex=0;repainting=true; // Only the most recent request is retained.
    }

    // The caller owns the shared work budget. A pivot and its first child
    // are separate operations, even if a batch ends between them.
    private double waitSince=-1;
    internal void Flush(double now,ref int remaining)
    {
        if(!ready||!SameLife)return;
        while(remaining>0&&buildIndex<Limit)
        {
            if(buildIndex==CoreSize&&firstLimb<0)firstLimb=owned.Count;
            var plate=Plates[buildIndex];
            if(!fit.Poses.TryGetValue(plate.Socket,out var pose))
            {
                if(available.Contains(plate.Socket))
                {
                    if(waitSince<0)waitSince=now;
                    if(now-waitSince<.5)return;
                    throw new InvalidOperationException("装配期间丢失骨架挂点 "+plate.Socket);
                }
                ++buildIndex;continue;
            }
            waitSince=-1;
            bool root=!joints.TryGetValue(plate.Socket,out var joint);
            bool visible=!root||Direct.Contains(plate.Socket);
            var (position,rotation,scale)=Bindings[buildIndex];
            if(!visible)scale=Vector3.one;
            --remaining;
            var shape=visible?plate.Kind switch {
                "Capsule"=>Capsule, "Cylinder"=>Cylinder, "Cube"=>Cube,
                "Sphere"=>Enum.Parse(Kind.PropertyType,"Sphere"),
                _=>throw new InvalidOperationException("Unsupported suit part: "+plate.Kind)
            }:Cube;
            var toy=Create(scale,root?null:joint!.Toy.Transform,shape);
            Flags.SetValue(toy,visible?Show:Hide);
            if(root)
            {
                toy.Parent=(owner.GameObject??throw new InvalidOperationException("Player root")).transform;
                joint=new Joint(toy,plate.Socket,visible?plate:null);
                joint.Initialize(pose);
                joints.Add(plate.Socket,joint);
            }
            else
            {
                toy.Position=position;toy.Rotation=rotation;
            }
            if(visible)
            {
                toy.Scale=scale;
                toy.Color=plate.Colors[coat];
                painted.Add((toy,plate,coat));
                ++buildIndex;
            }
            Spawn(toy,!root);
        }
        if(now<repaintAt)return;
        while(remaining>0&&paintIndex<painted.Count)
        {
            var part=painted[paintIndex];
            if(part.coat!=coat&&!part.toy.IsDestroyed)
            {
                --remaining;
                part.toy.Color=part.plate.Colors[coat];
                painted[paintIndex]=(part.toy,part.plate,coat);
            }
            ++paintIndex;
        }
        if(paintIndex==painted.Count&&buildIndex==Limit&&repainting)
        {
            repaintAt=now+.25;repainting=false;
        }
    }
    private bool Distant()
    {
        // One shared network state: use the nearest other viewer. An observer
        // without a reliable body position gets full rate (spectators, etc.).
        alone=false;
        if(owner.GameObject==null)return false;
        var center=owner.GameObject.transform.position;
        float radius=far?14f:18f;
        bool viewer=false;
        foreach(var p in Player.List)
        {
            if(p==owner||p.IsDestroyed||!p.IsReady||!p.IsPlayer||p.IsHost)continue;
            viewer=true;
            if(!p.IsAlive||p.GameObject==null||(p.GameObject.transform.position-center).sqrMagnitude<radius*radius)return false;
        }
        alone=!viewer;
        return true;
    }
    internal bool Update(double now)
    {
        if(!SameLife)return false;
        if(now<sampleAt)return true;
        // A fresh sample supersedes outstanding work, including a missed tick.
        pending=0;
        if(now>=rangeAt)
        {
            bool distant=Distant();
            // Apply the far cadence only at a range transition. Up close the
            // 50 ms floor allows a fast motion to take the intervening sample.
            if(far!=distant)
            {
                far=distant;
                foreach(var j in joints.Values)
                    if(!j.Toy.IsDestroyed)j.Toy.SyncInterval=far ? .10f : .05f;
            }
            rangeAt=now+(alone ? .10 : .25);
        }
        // Do not replay missed poses after a server hitch.
        double step=alone ? .10 : .05;
        if(!started||sampleAt<=now-step)
        {
            // Distribute simultaneous equips over the following sample window.
            started=true;sampleAt=now+step*(1-startFraction);
        }
        else sampleAt+=step;
        for(int i=0;i<Math.Min(6,owned.Count);i++)
        {
            if(checkIndex>=owned.Count)checkIndex=0;
            var part=owned[checkIndex++];
            if(part.toy.IsDestroyed||!part.toy.IsNetworkSpawned)return false;
            HideOwner(part.id);
        }
        if(alone){ready=false;return true;}
        ready=fit.TrySample(CoreOnly);
        if(!ready)
        {
            if(missingAt<0)missingAt=now;
            return now-missingAt<.5;
        }
        missingAt=-1;
        odd=!odd;
        Array.Clear(due,0,due.Length);
        foreach(var pair in joints)
        {
            var j=pair.Value;
            if(j.Toy.IsDestroyed||!j.Toy.IsNetworkSpawned)return false;
            if(!fit.Poses.TryGetValue(pair.Key,out var pose))
            {
                if(j.MissingSince<0)j.MissingSince=now;
                if(now-j.MissingSince>=.5)return false;
                j.NeedsWrite=false;
                continue;
            }
            bool first=far ? j.Lane==0||j.Lane>=3 : j.Lane<3;
            due[j.Lane]|=j.Stage(pose,far,j.MissingSince>=0,first==odd,now,CoreOnly);
            j.MissingSince=-1;
        }
        if(far&&joints.TryGetValue("Hips",out var hip)&&hip.NeedsWrite)
            due[0]=due[3]=due[4]=due[0]||due[3]||due[4];
        foreach(var j in joints.Values)
            if(due[j.Lane]&&j.NeedsWrite)pending++;
        return true;
    }
    internal bool TryPublish(ref int budget)
    {
        if(pending==0)return true;
        if(pending>budget)return false;
        budget-=pending;
        pending=0;
        foreach(var j in joints.Values)
            if(due[j.Lane]&&j.NeedsWrite)j.Publish(far);
        return true;
    }
    private void RemoveFrom(int start)
    {
        for(int i=owned.Count-1;i>=start;--i)
        {
            var item=owned[i].toy;
            try
            {
                if(item.IsDestroyed)continue;
                if(item.IsNetworkSpawned)item.Destroy();
                else UnityEngine.Object.Destroy(item.GameObject);
            }
            catch(Exception ex){Log.Warn("[GocArmor15] 无法回收挂甲物件。"+ex.Message);}
        }
        owned.RemoveRange(start,owned.Count-start);
    }
    public void Dispose()
    {
        disposed=true;
        RemoveFrom(0);
        painted.Clear();joints.Clear();
    }
}
