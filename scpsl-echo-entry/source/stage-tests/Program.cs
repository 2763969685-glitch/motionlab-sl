using System;
using System.Collections.Generic;
using System.Linq;
using AdminToys;
using EchoEntry;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using UnityEngine;
using N = System.Numerics;

internal static class Program
{
    private static int checks, samples;
    private static readonly Sequence Scene = new();
    private static readonly List<Rig> Rigs = Scene.World.Groups;
    private static readonly int Size = Rigs.Count+Rigs.Sum(r=>r.Parts.Count);
    private static void Check(bool result, string label)
    {
        if (!result) throw new Exception(label);
        checks++;
    }
    private static void Reject(Action action, string label)
    {
        try {action();}
        catch (InvalidOperationException) { checks++; return; }
        throw new Exception("should reject " +label);
    }
    private static bool Finite(N.Vector3 p)=>float.IsFinite(p.LengthSquared());
    private static bool Unit(N.Quaternion q)=>Math.Abs(q.LengthSquared()-1)<.00001f;
    private static Rig Named(string name)=>Rigs.Single(r=>r.Name==name);
    private static bool Visible(params string[] names)=>names.All(n=>Named(n).Visible);

    private static N.Vector2[] Logo(Rig node)
    {
        // 针孔投影比较三道条纹正面的全部十二个角，镜头远近改变后也应对位。
        var corners=new List<N.Vector2>();
        var strips=node.Parts.Where(p=>p.Shape=="box" && p.P.Z>0 &&
            Math.Abs(p.P.Z-.5f*p.S.Z)<.00001f && Math.Abs(p.P.Y)<.00001f &&
            Math.Abs(p.S.X/p.S.Y-Handoff.SlashWidth/Handoff.SlashHeight)<.0001f).OrderBy(p=>p.P.X);
        foreach(var p in strips)
        foreach(int i in new[]{-1,1})
        foreach(int j in new[]{-1,1})
        {
            var v=new N.Vector3(i*.5f*p.S.X,j*.5f*p.S.Y,-.5f*p.S.Z);
            v=node.P+N.Vector3.Transform(p.P+N.Vector3.Transform(v,p.Q),node.Q);
            if(v.Z<=0)throw new Exception("logo behind eye");
            corners.Add(new(v.X/v.Z,v.Y/v.Z));
        }
        return corners.ToArray();
    }
    private static void Story()
    {
        Check(Rigs.Select(r=>r.Name).Distinct().Count()==Rigs.Count && Rigs.All(r=>r.Parts.Count!=0),"all groups identified");
        var parts=Rigs.SelectMany(r=>r.Parts).ToList();
        Check(parts.All(p=>Finite(p.P)&&Finite(p.S)&&Unit(p.Q)&&p.S.X>0&&p.S.Y>0&&p.S.Z>0&&p.Color<=0xFFFFFF),"valid meshes");
        Check(parts.Where(p=>p.Shape=="light").All(p=>p.Range>0&&p.Intensity>0&&float.IsFinite(p.Range*p.Intensity)),"finite lights");
        Check(parts.Select(p=>p.Shape).ToHashSet().SetEquals(new[]{"box","tube","ball","light"}),"shape vocabulary");
        foreach(float t in new[]{-1f,float.NaN,float.PositiveInfinity,Sequence.Duration})
        {
            Scene.At(t);
            Check(Rigs.All(r=>!r.Visible),"invalid time clears scene");
        }
        Scene.At(0);
        Check(Visible("memorial","blink") && !Named("recall-pass").Visible,"opening");
        Scene.At(1.72f);
        Check(Visible("recall-pass","courier","courier-pincer")&&!Named("right-glove").Visible,"approach");
        Scene.At(3.15f);
        Check(Visible("courier","right-glove","sleeve","thumb","recall-pass"),"handoff");
        Scene.At(4.78f);
        Check(Visible("right-glove","recall-pass")&&!Named("courier").Visible,"release");
        Scene.At(6.52f);
        Check(!Named("recall-pass").Visible&&!Named("right-glove").Visible&&Visible("memorial"),"look up");
        Scene.At(8.94f);
        Check(Visible("right-glove","recall-pass","read-head"),"read");
        float z=Named("recall-pass").P.Z;
        Scene.At(10.82f);
        var card=Logo(Named("recall-pass"));
        Check(Named("recall-pass").P.Z<z*.7f&&card.Length==12,"real approach");
        Scene.At(10.84f);
        Check(Visible("light-leak")&&!Named("recall-pass").Visible,"flash");
        Scene.At(10.98f);
        Check(Visible("blink","blued cobalt seal")&&!Named("light-leak").Visible,"cut");
        Scene.At(11.03f);
        var emblem=Logo(Named("blued cobalt seal"));
        Check(emblem.Length==12&&card.Zip(emblem,N.Vector2.Distance).Max()<.00001f,"12 projected corners match");
        Scene.At(12.98f);
        Check(Visible("blink")&&!Named("light-leak").Visible,"blink");
        Scene.At(13.12f);
        var before=Named("locking shoes").Q;
        Scene.At(14.55f);
        Check(Math.Abs(N.Quaternion.Dot(before,Named("locking shoes").Q))<.95f,"rotor motion");
        Scene.At(15.18f);
        var left=Named("left carriage"); var right=Named("right carriage");
        Check(Visible("release indicator")&&!Named("bay work lights").Visible && (left.P-right.P).Length()<.0001f,"latched");
        Scene.At(16.21f);
        float gap=(left.P-right.P).Length();
        Check(gap>1 && gap<5.8f && Named("blued cobalt seal").P.Y>2,"open");
        Scene.At(17.05f);
        Check((left.P-right.P).Length()>6&& !Named("blued cobalt seal").Visible,"clear");
        Scene.At(18.34f);
        var rail=Named("guideway");
        var side=rail.Q;
        Check(Visible("crossing train","guideway","elevated district")&&!Named("ceramic airlock").Visible,"passing train");
        Scene.At(21.68f);
        Check(Math.Abs(N.Quaternion.Dot(side,rail.Q))<.95f&&!Named("crossing train").Visible,"turn");
        float start=rail.P.Z;
        Scene.At(25.47f);
        Check(rail.P.Z<start-20 && Visible("arrival throat"),"advance");
        Scene.At(26.36f);
        Check(Visible("blink"),"exit");
        foreach(float t in new[]{10.87f,14.96f,17.35f})
        {
            Scene.At(t,true);bool lit=Named("light-leak").Visible;
            Scene.At(t,false);
            Check(lit&&!Named("light-leak").Visible,"light switch");
        }
    }

    private static Stage Build(bool withWaypoint,int amount)
    {
        World.Reset(!withWaypoint);
        var stage=new Stage();
        Reject(()=>stage.Animate(.5f,true),"before ready");
        stage.Build(amount);
        Check(!stage.Ready && stage.Count==(withWaypoint?1:0),"coordinate preparation");
        if(withWaypoint)Check(World.All[0] is WaypointToy {IsStatic:false,VisualizeBounds:false,Spawned:true},"waypoint active");
        int prior=stage.Count;
        stage.Build(0);
        Check(stage.Count==prior,"zero budget");
        int hops=0;
        while(!stage.Ready)
        {
            int before=stage.Count;
            stage.Build(amount);
            if(stage.Count-before>amount || stage.Count<=before || ++hops>Size)throw new Exception("assembly budget");
        }
        Check(hops==(Size+amount-1)/amount,"batch budget including parents");
        stage.Build(amount);
        Check(stage.Count==Size+prior && World.All.Count==stage.Count && World.All.All(x=>x.Spawned),"exact count");
        return stage;
    }

    private static void Stream(int hz,bool pulse)
    {
        var stage=Build(hz==24,hz==24?17:1);
        var roots=World.All.OfType<PrimitiveObjectToy>().Where(x=>x.Parent==null).ToArray();
        var pieces=World.All.Where(x=>x.Parent!=null).ToArray();
        Check(roots.Length==Rigs.Count&&roots.All(x=>!x.IsStatic&&x.Flags==PrimitiveFlags.None&&x.SyncInterval==0),"dynamic invisible roots");
        Check(pieces.All(x=>x.IsStatic && x.Parent!.Owner.Spawned && x.MovementSmoothing==0),"static parented children");
        Check(World.All.OfType<PrimitiveObjectToy>().All(x=>(x.Flags&PrimitiveFlags.Collidable)==0),"no colliders");
        int n=0;
        for(int i=0;i<Rigs.Count;i++)
            foreach(var p in Rigs[i].Parts)
            {
                var o=pieces[n++];
                if(o.Parent!.Owner!=roots[i]||o.Position.Num!=p.P||o.Rotation.Num!=p.Q)throw new Exception("local pose");
                if(p.Shape=="light")
                {
                    if(o is not LightSourceToy l || l.Color.Packed!=p.Color||l.Range!=p.Range||l.Intensity!=p.Intensity||
                        l.Type!=LightType.Point||l.ShadowType!=LightShadows.None)throw new Exception("light conversion");
                }
                else
                {
                    var size=p.S;
                    if(p.Shape=="tube")size.Y*=.5f;
                    var shape=p.Shape switch {"tube"=>PrimitiveType.Cylinder,"ball"=>PrimitiveType.Sphere,_=>PrimitiveType.Cube};
                    if(o is not PrimitiveObjectToy obj||obj.Scale.Num!=size||obj.Color.Packed!=p.Color||obj.Color.A!=255||
                        obj.Type!=shape||obj.Flags!=PrimitiveFlags.Visible)throw new Exception("primitive conversion");
                }
            }
        Check(n==pieces.Length,"all children match authoring poses and dimensions");
        var visited=new HashSet<string>();
        float displacement=0;
        var first=pieces[0].WorldPosition;
        for(int k=0;k<Math.Ceiling(Sequence.Duration*hz);k++)
        {
            float t=k/(float)hz;
            Scene.At(t,pulse);
            stage.Animate(t,pulse);
            if(!Rigs.Any(x=>x.Visible))throw new Exception("empty frame "+t);
            for(int i=0;i<Rigs.Count;i++)
            {
                var r=Rigs[i];var o=roots[i];
                if(!Finite(r.P)||!Unit(r.Q)||!Finite(o.Position.Num)||!Unit(o.Rotation.Num))throw new Exception("nonfinite root");
                if(r.Visible)
                {
                    visited.Add(r.Name);
                    if(o.Position.Num!=Stage.Eye.Num+r.P||o.Rotation.Num!=r.Q)throw new Exception("animated pose mismatch "+t);
                    if(r.Name is "blink" or "light-leak" && o.MovementSmoothing!=0)throw new Exception("smoothed cut");
                }
                else if((o.Position-Stage.Eye).sqrMagnitude<100*100)throw new Exception("hidden group not parked");
            }
            foreach(var o in pieces)
                if(!Finite(o.WorldPosition)||o.Writes!=0)throw new Exception("child moved independently");
            displacement=Math.Max(displacement,N.Vector3.Distance(first,pieces[0].WorldPosition));
            samples++;
        }
        Check(visited.Count==Rigs.Count-(pulse?0:1),"all applicable groups visited");
        Check(displacement>1 && pieces.All(x=>x.Writes==0),"child world motion only from parents");
        stage.Animate(Sequence.Duration,pulse);
        Check(roots.All(x=>(x.Position-Stage.Eye).sqrMagnitude>100*100),"final park");
        int unchanged=roots.Sum(x=>x.Writes);
        stage.Animate(Sequence.Duration,pulse);
        Check(roots.Sum(x=>x.Writes)==unchanged,"no parked writes");
        World.ThrowOnDestroy=World.All.Count/2;
        stage.Dispose();
        stage.Dispose();
        Check(stage.Count==0 && World.Deaths.SequenceEqual(Enumerable.Range(0,World.All.Count).Reverse()),"retry, reverse-order disposal once");
        Reject(()=>stage.Build(32),"post disposal build");
        Reject(()=>stage.Animate(0,true),"post disposal draw");
    }

    private static void Errors()
    {
        for(int n=0;n<3;n++)
        {
            World.Reset(false);
            World.BadRoundTrip=n==1;World.OutOfRange=n==2;World.AllowWaypoint=n!=0;
            using var stage=new Stage();
            stage.Build(7);
            Reject(()=>stage.Build(7),"waypoint invalid "+n);
            Check(stage.Count==1&&!stage.Ready,"abort before scenery");
        }
        foreach(int at in new[]{0,1,17,Size/2,Size})
        foreach(bool fail in new[]{true,false})
        {
            World.Reset(false);
            if(fail)World.FailAt=at; else World.NullAt=at;
            var stage=new Stage();
            Reject(()=>{stage.Build(24);stage.Build(Size+1);},"partial setup");
            stage.Dispose();stage.DisposeStage();
            Check(World.All.All(x=>x.IsDestroyed)&&World.Deaths.Count==World.All.Count && stage.Count==0,"partial cleanup");
        }
        using(var stage=Build(true,29))
        {
            World.All[0].Destroy();
            Reject(()=>stage.Animate(2,true),"lost waypoint");
        }
        using(var stage=Build(false,32))
        {
            World.All[0].Destroy();
            Reject(()=>stage.Animate(5,true),"lost root");
        }
        Check(World.All.All(x=>x.IsDestroyed)&&Logger.Warnings.Count==0,"all disposed without unhandled errors");
    }

    private static void Main()
    {
        Story();Stream(24,true);Stream(30,false);Errors();
        Console.WriteLine($"{Rigs.Count} 组，{Size-Rigs.Count} 子物件，{Rigs.Sum(r=>r.Parts.Count(p=>p.Shape=="light"))} 灯光。");
        Console.WriteLine($"24 / 30 Hz 共扫描 {samples} 帧，通过 {checks} 项三维场景检查。");
    }
}
