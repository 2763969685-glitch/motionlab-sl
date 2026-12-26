using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using Mirror;
using UnityEngine;
using Block = LabApi.Features.Wrappers.PrimitiveObjectToy;
using Flags = AdminToys.PrimitiveFlags;

// One hidden, server-owned assembly per round. Its children never move relative
// to the hinge. Clients see their own isolated instance and receive one local
// transform per pose, even if other players are working the hinge concurrently.
namespace Nocturne
{
    internal sealed class OpticalRig
    {
        static readonly List<AdminToy> pieces = new List<AdminToy>(208);
        struct Part {
            public PrimitiveType kind;
            public Vector3 point,scale;
            public Quaternion orientation;
            public Color paint;
        }
        static readonly List<Part> layout = new List<Part>(208);
        static int coreCount;
        // Moving root, model geometry, two engraved plates and two fills.
        static int Count => 5 + layout.Count;
        static Block pivot;
        static readonly Vector3 park = new Vector3(0,200,0);
        static readonly Vector3 small = Vector3.one * .001f;
        static Action<NetworkIdentity,NetworkConnection> show;
        static Action<NetworkIdentity,bool,NetworkWriter,NetworkWriter> serialize;
        static bool unavailable;
        int loaded;
        int sample=-1;
        double contactStart=.14;
        bool moving;
        byte smoothing;
        readonly NetworkConnectionToClient initialConnection;
        readonly GameObject parent;
        public bool Pending => !unavailable && loaded<Count;
        public bool NeedsCore => loaded==0 || loaded<coreCount;
        public bool Parked => !moving;
        readonly Player owner;
        public bool Reusable => loaded>0 && !unavailable && !moving && pivot!=null && !pivot.IsDestroyed &&
            parent!=null && parent==owner.GameObject && initialConnection!=null &&
            ReferenceEquals(initialConnection,owner.ConnectionToClient) && initialConnection.isReady;
        public OpticalRig(Player wearer) {
            owner=wearer;
            parent=wearer.GameObject;
            initialConnection=wearer.ConnectionToClient;
        }

        // Use the installed Mirror serializers (including the game's parent
        // and material data). No client patches or hand-written sync bit masks.
        static void Bind()
        {
            if(show!=null && serialize!=null)return;
            const BindingFlags members=BindingFlags.Public|BindingFlags.NonPublic;
            show=(Action<NetworkIdentity,NetworkConnection>)Delegate.CreateDelegate(
                typeof(Action<NetworkIdentity,NetworkConnection>),
                typeof(NetworkServer).GetMethod("SendSpawnMessage",members|BindingFlags.Static));
            serialize=(Action<NetworkIdentity,bool,NetworkWriter,NetworkWriter>)Delegate.CreateDelegate(
                typeof(Action<NetworkIdentity,bool,NetworkWriter,NetworkWriter>),
                typeof(NetworkIdentity).GetMethod("SerializeServer",members|BindingFlags.Instance));
        }
        static void Spawn(AdminToy block)
        {
            pieces.Add(block);
            block.Base.netIdentity.visible=Visibility.ForceHidden;
            block.Spawn();
            if(block.Base.netIdentity.observers.Count!=0)
                throw new InvalidOperationException("Model must remain private");
        }
        static void Fill(Vector3 position,Color tint,float power,float range)
        {
            var light=LightSourceToy.Create(position,pivot.Transform,false);
            light.Type=LightType.Point;
            light.ShadowType=LightShadows.None;
            light.Range=range;
            light.Color=tint;
            light.Intensity=power;
            light.IsStatic=true;
            Spawn(light);
        }
        static void Plate(int side)
        {
            var caption=TextToy.Create(new Vector3(.11f*side,.060f,.0056f),
                Quaternion.identity,Vector3.one*.006f,pivot.Transform,false);
            caption.DisplaySize=new Vector2(220,35);
#if VESPER
            caption.TextFormat=side<0?"<nobr><color=#CDE3FF><size=19><b>VX-04   /   QD</b></size></color></nobr>":
                "<nobr><color=#BBCCDF><size=18>SN   08-00416</size></color></nobr>";
#else
            caption.TextFormat=side<0?"<nobr><color=#D4CCB5><size=19><b>PN-04   /   NVG</b></size></color></nobr>":
                "<nobr><color=#DAD1B9><size=18>SN   04-01728</size></color></nobr>";
#endif
            caption.IsStatic=true;
            Spawn(caption);
        }
        static void Ensure(int target)
        {
            if(pivot!=null && !pivot.IsDestroyed && pieces.Count>=target)return;
            try {
                if(pivot==null) {
                    Bind();
                    int first=0;
                    Housing.Build((type,p,q,scale,color)=>layout.Add(new Part{
                        kind=type,point=p,orientation=q,scale=scale,paint=color
                    }),(type,p,q,scale,color)=>layout.Insert(first++,new Part{
                        kind=type,point=p,orientation=q,scale=scale,paint=color
                    }));
                    coreCount=first+3; // parent and both fills
                    pivot=Block.Create(park,Quaternion.identity,Vector3.one,null,false);
                    pivot.Type=PrimitiveType.Cube;
                    pivot.Flags=Flags.None;
                    pivot.SyncInterval=0;
                    pivot.MovementSmoothing=0;
                    pivot.IsStatic=false;
                    Spawn(pivot);
                }
                if(pivot.IsDestroyed)throw new InvalidOperationException("Model was removed");
                while(pieces.Count<Math.Min(target,Count)) {
                    if(pieces.Count==1){
#if VESPER
                        Fill(new Vector3(-.067f,.125f,-.138f),new Color(.97f,.90f,1),.154f,.44f);
#else
                        Fill(new Vector3(-.08f,.147f,-.109f),new Color(1,.933f,.855f),.188f,.43f);
#endif
                        continue;
                    }
                    if(pieces.Count==2) {
#if VESPER
                        Fill(new Vector3(.146f,-.098f,-.117f),new Color(.59f,.81f,1),.079f,.42f);
#else
                        Fill(new Vector3(.185f,-.107f,-.078f),new Color(.52f,.78f,1),.043f,.416f);
#endif
                        continue;
                    }
                    int i=pieces.Count-3;
                    if(i>=layout.Count){
                        Plate(i==layout.Count?-1:1);
                        if(pieces.Count==Count)LabApi.Features.Console.Logger.Info("["+Variant.Name+"] Private 3D rig ready: "+pieces.Count+" nodes");
                        continue;
                    }
                    Part spec=layout[i];
                    var part=Block.Create(spec.point,spec.orientation,spec.scale,pivot.Transform,false);
                    part.Flags=Flags.Visible;
                    part.Type=spec.kind;
                    part.Color=spec.paint;
                    part.IsStatic=true;
                    part.MovementSmoothing=0;
                    Spawn(part);
                }
            }
            catch {Reset(); throw;}
        }
        public static void Reset()
        {
            for(int i=pieces.Count-1;i>=0;i--)if(!pieces[i].IsDestroyed)pieces[i].Destroy();
            pieces.Clear();layout.Clear();coreCount=0;pivot=null;unavailable=false;
        }
        // A grant is never per-player credit. All callers share one token pool.
        public bool SendBatch(int count)
        {
            if(!Pending || moving)return false;
            var connection=owner.ConnectionToClient;
            if(connection==null || !connection.isReady)return false;
            try { Assemble(connection,count);return true; }
            catch(Exception ex){
                unavailable=true;
                LabApi.Features.Console.Logger.Warn("["+Variant.Name+"] Model stream stopped: "+ex);
                Close();
                return false;
            }
        }
        void Assemble(NetworkConnectionToClient connection,int count)
        {
            int target=loaded+count;
            Ensure(target);
            if(loaded==0) {
                // The local player owns neither the object nor its authority.
                // Only the initial pose needs a player-relative parent ID.
                pivot.Base.NetworkPosition=park;
                pivot.Base.NetworkRotation=Quaternion.identity;
                pivot.Base.NetworkScale=small;
                pivot.Base.NetworkMovementSmoothing=0;
                try {
                    pivot.Parent=owner.GameObject.transform;
                    show(pivot.Base.netIdentity,connection);
                    loaded++;
                }finally{pivot.Parent=null;}
            }
            int end=Math.Min(pieces.Count,target);
            while(loaded<end)show(pieces[loaded++].Base.netIdentity,connection);
        }
        void Pose(Vector3 pos,Quaternion rot,bool visible,bool smooth=false)
        {
            var b=pivot.Base;
            b.NetworkPosition=pos;
            b.NetworkRotation=rot;
            byte next=smooth && moving?(byte)97:(byte)0;
            b.NetworkMovementSmoothing=next;
            b.NetworkScale=visible?Vector3.one:small;
            // The pivot is shared, so compare against this connection's last
            // reliable update. Re-send all four fields when entering or hiding.
            b.ClearAllDirtyBits();
            b.SetSyncVarDirtyBit(visible!=moving ? 0x0fUL : next!=smoothing ? 0x0bUL : 0x03UL);
            using(var first=NetworkWriterPool.Get())
            using(var peers=NetworkWriterPool.Get()) {
                serialize(b.netIdentity,false,first,peers);
                if(peers.Position==0)throw new InvalidOperationException("Missing pose state");
                owner.ConnectionToClient.Send(new EntityStateMessage{netId=b.netId,payload=peers.ToArraySegment()});
            }
            moving=visible;
            smoothing=next;
        }
        public bool Animate(Phase phase,double seconds)
        {
            if(unavailable){if(loaded>0)Close();return false;}
            try {
                if(phase==Phase.Lowering || phase==Phase.Raising) {
                    bool down=phase==Phase.Lowering;
                    // Never display a partially assembled set of tubes.
                    if(down && sample<0 && Pending && seconds<.34)return true;
                    // Start the same swing clock while still above the viewport.
                    // The first visible pose still requires all four tubes.
                    if(down && sample<0 && contactStart==.14)contactStart=Math.Min(.39,Math.Max(.14,seconds));
                    if(NeedsCore)return true;
                    double elapsed=down?seconds-contactStart:seconds-.15;
                    double length=down?Cycle.Contact+.06-contactStart:Cycle.RaiseTime-.17;
                    if(elapsed<0)return true;
                    if(elapsed<length){
                        int index=(int)(elapsed*30);
                        if(index==sample)return true;
                        sample=index;
                        float t=Mathf.Clamp01((float)(elapsed/length));
                        // Rotate the entire instrument about the helmet, including
                        // its translation. Negative pitch brings the objectives up.
                        float travel=down?1-t:t;
                        // The detent is entirely above the viewport. Preserve
                        // its timing and click but transmit only one park pose.
                        if(travel>=.86f){
                            if(moving)Pose(park,Quaternion.identity,false);
                            return true;
                        }
                        var camera=owner.Camera;
                        var body=owner.GameObject.transform;
                        var view=Quaternion.Inverse(body.rotation)*camera.rotation;
                        float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.245f,travel));
                        float swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.245f,.855f,travel));
                        float kick=Mathf.Sin(Mathf.PI*release);
                        float bank=Mathf.Sin(Mathf.PI*swing);
                        float stop=Mathf.Max(0,travel-.855f);
                        float detent=down?0:7.5f*Mathf.Sin(stop*61)*Mathf.Exp(-13*stop);
                        float pitch=3.2f*kick-108*swing-detent;
                        var rotation=Quaternion.Euler(pitch,bank*3,bank*4.6f-kick*2);
                        // The short arm clears the brow before the dovetail
                        // rises. Keep the roll axis close to the eyes.
                        float tuck=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,1,swing));
                        var pivotPoint=new Vector3(.006f*kick,.12f-.012f*kick+.14f*tuck,.124f+.093f*release-.045f*swing);
                        var offset=pivotPoint+rotation*new Vector3(0,-.12f,.032f);
                        // Do not interpolate across the off-screen parking distance,
                        // even when the client receives the first poses in a batch.
                        Pose(body.InverseTransformPoint(camera.position)+view*offset,view*rotation,true,elapsed>.12);
                        return true;
                    }
                }
                Park();
                return true;
            }
            catch(Exception e){
                Close();
                unavailable=true;
                LabApi.Features.Console.Logger.Warn("["+Variant.Name+"] Switching to HUD optics: "+e);
                return false;
            }
        }
        // No heartbeat is needed for a parked model.
        public void Park()
        {
            if(moving)Pose(park,Quaternion.identity,false);
            contactStart=.14;
            sample=-1;
        }
        public void Close()
        {
            var connection=owner.ConnectionToClient;
            if(connection!=null && ReferenceEquals(initialConnection,connection) && connection.isReady)
                for(int i=Math.Min(loaded,pieces.Count)-1;i>=0;i--){
                    var p=pieces[i];
                    if(!p.IsDestroyed)connection.Send(new ObjectDestroyMessage{netId=p.Base.netId});
                }
            loaded=0;sample=-1;moving=false;smoothing=0;
        }
    }
}
