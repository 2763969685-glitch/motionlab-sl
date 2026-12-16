using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using LabApi.Loader;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using Goc09.Wear15;
using UnityEngine;
using Bone=UnityEngine.HumanBodyBones;
using N=System.Numerics;

internal static class Cases
{
    static int assertions;
    static void Check(bool condition,string note)
    {
        if(!condition){Console.Error.WriteLine("FAIL: "+note);throw new Exception(note);}
        assertions++;
    }
    static int Batches(int items)=>(items+GocArmor.BatchLimit-1)/GocArmor.BatchLimit;
    sealed class Row
    {
        internal readonly string Socket,Kind,Paint;
        internal readonly Vector3 Position,Scale;
        internal readonly Quaternion Rotation;
        internal Row(string socket,Vector3 position,Quaternion rotation,Vector3 scale,string kind,string paint)
        {
            Socket=socket;Position=position;Rotation=rotation;Scale=scale;Kind=kind;Paint=paint;
        }
    }
    static Row[] ReadRows()
    {
        using var stream=typeof(Plate).Assembly.GetManifestResourceStream("Goc09.suit")??throw new FileNotFoundException("Goc09.suit");
        using var reader=new StreamReader(stream);
        var rows=new List<Row>();
        int lineNo=0;
        while(reader.ReadLine() is string line)
        {
            lineNo++;
            if(line.Length==0)continue;
            string[] v=line.Split('|');
            Check(v.Length==13,$"suit.txt line {lineNo}: expected 13 columns, got {v.Length}");
            float F(int i)=>float.Parse(v[i],CultureInfo.InvariantCulture);
            string kind=v[12];
            Check(kind is "Cube" or "Cylinder" or "Capsule" or "Sphere",$"suit.txt line {lineNo}: unsupported kind {kind}");
            string paint=v[11];
            Check(paint.Length==6&&paint.All(Uri.IsHexDigit),$"suit.txt line {lineNo}: expected single RRGGBB colour, got {paint}");
            rows.Add(new Row(v[0],new Vector3(F(1),F(2),F(3)),new Quaternion(F(4),F(5),F(6),F(7)),new Vector3(F(8),F(9),F(10)),kind,paint));
        }
        return rows.ToArray();
    }
    static void Main()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var wearer=new Player();
        var viewer=new Player();
        viewer.ConnectionToClient.connectionId=43;
        Player.List.Add(wearer);Player.List.Add(viewer);
        var app=new GocArmor();app.Enable();
        Check(app.Version==new Version(1,22,0),"plugin version");
        var rows=ReadRows();
        Check(rows.Length>0,"suit.txt has valid details");
        Check(rows.Count(r=>r.Kind=="Text")==0,"no text rows in suit.txt");
        var pivotSockets=new HashSet<string>{"Head","Chest"};
        int networkExpected=rows.Length+pivotSockets.Count;
        int peakSpawn=0,peakPaint=0;
        void Pump(int frames=-1,double step=.05001)
        {
            if(frames<0)frames=Math.Max(18,Batches(networkExpected));
            for(int i=0;i<frames;i++)
            {
                int n=AdminToy.SpawnCalls,c=AdminToy.PaintCalls;
                Time.realtimeSinceStartupAsDouble+=step;
                app.Tick(Time.realtimeSinceStartupAsDouble);
                int creates=AdminToy.SpawnCalls-n,paint=AdminToy.PaintCalls-c;
                peakSpawn=Math.Max(peakSpawn,creates);peakPaint=Math.Max(peakPaint,paint);
                Check(creates+paint<=GocArmor.BatchLimit,"global spawn/paint work cap");
            }
        }
        var animator=wearer.RoleBase.FpcModule.CharacterModelInstance!.AddComponent<Animator>();
        var origin=new Vector3(103,27,-214);
        wearer.GameObject.transform.position=origin;
        void Animate(double t)
        {
            float swing=(float)Math.Sin(Math.PI*t/2), crouch=(float)Math.Pow(Math.Max(0,-Math.Sin(Math.PI*t/3)),2);
            float pelvis=.955f-.238f*crouch;
            void Set(Bone b,float x,float h,float z)
            {
                if(!animator.Bones.TryGetValue(b,out var tr))animator.Bones[b]=tr=new Transform();
                tr.position=origin+new Vector3(x,h,z);
            }
            wearer.Camera.rotation=Quaternion.From(N.Quaternion.CreateFromYawPitchRoll(.68f*swing,.46f*crouch,0));
            wearer.Camera.position=origin+new Vector3(0,pelvis+.717f,.099f);
            Set(Bone.Hips,0,pelvis,-.122f*crouch);
            Set(Bone.Neck,0,pelvis+.563f,.049f*crouch);
            Set(Bone.Head,0,pelvis+.621f,.049f*crouch);
            foreach(int s in new[]{-1,1})
            {
                float lift=(float)Math.Pow(Math.Max(0,s*swing),2);
                var shoulder=new Vector3(s*.237f,pelvis+.472f,.026f*crouch);
                var elbow=shoulder+new Vector3(s*.072f,-.294f*(float)Math.Cos(lift*1.21),.294f*(float)Math.Sin(lift*1.21));
                var hand=elbow+new Vector3(s*.012f,-.272f*(float)Math.Cos(.29+lift*1.87),.272f*(float)Math.Sin(.29+lift*1.87));
                void Arm(Bone a,Bone b,Vector3 p)=>Set(s<0?a:b,p.x,p.y,p.z);
                Arm(Bone.LeftUpperArm,Bone.RightUpperArm,shoulder);Arm(Bone.LeftLowerArm,Bone.RightLowerArm,elbow);Arm(Bone.LeftHand,Bone.RightHand,hand);
                Set(s<0?Bone.LeftUpperLeg:Bone.RightUpperLeg,.132f*s,pelvis,-.123f*crouch);
                Set(s<0?Bone.LeftLowerLeg:Bone.RightLowerLeg,.155f*s,.506f-.08f*crouch,.041f+.213f*crouch);
                float step=.075f*(float)Math.Pow(Math.Max(0,Math.Sin(Math.PI*t)*s),2)*(1-crouch);
                Set(s<0?Bone.LeftFoot:Bone.RightFoot,.174f*s,.089f+step,step);
                Set(s<0?Bone.LeftToes:Bone.RightToes,.174f*s+s*.024f,.044f+step,.149f+step);
            }
        }
        viewer.GameObject.transform.position=origin;
        Animate(0);
        bool Cmd(params string[] args)=>CommandLoader.Cmd!.Execute(new ArraySegment<string>(args),wearer,out _);
        Check(!Cmd("on"),"role guard");
        Check(!Cmd("lite"),"lite role guard");
        Check(!Cmd("on","night"),"palette command honours role guard");
        wearer.Role=RoleId.NtfSpecialist;wearer.CustomInfo="GOC · 奇术打击二组";
        Check(Cmd("on"),"wear");

        Check(AdminToy.All.Count==0,"spawn deferred to scheduler");
        Pump(1);
        Check(AdminToy.All.Count==GocArmor.BatchLimit,"first bounded batch");
        Check(Cmd("on","amber")&&Cmd("on","blue"),"coalesce while building");
        Pump();
        var parts=Plate.Load();
        Check(parts.Length==rows.Length,"plate count matches suit.txt detail");
        foreach(string unsupported in new[]{"sphere","cylinder","capsule","Text",""})
        {
            bool rejected=false;
            try { _=new Plate($"Head|0|0|0|0|0|0|1|1|1|1|{rows[0].Paint}|{unsupported}"); }
            catch(InvalidDataException) { rejected=true; }
            Check(rejected,"unsupported record rejected "+unsupported);
        }
        foreach(string shape in new[]{"Cube","Cylinder","Capsule","Sphere"})
        {
            // Exercise the legacy cylinder even when the current manifest has none.
            var test=new Plate($"ArmL|0|0|0|0|0|0|1|2|6|4|{rows[0].Paint}|{shape}");
            Check(test.Kind==shape&&(test.Scale-new Vector3(2,6,4)).sqrMagnitude==0,"authored dimensions "+shape);
            Check((test.TransformScale-new Vector3(2,shape is "Cube" or "Sphere"?6:3,4)).sqrMagnitude==0,"Unity transform scale "+shape);
            foreach(string bad in new[]{"","<b>09</b>","112233,445566","12345678","FFFFFF|000000"})
            {
                bool rejected=false;
                try { _=new Plate($"ArmL|0|0|0|0|0|0|1|1|1|1|{bad}|{shape}"); }
                catch(InvalidDataException) { rejected=true; }
                Check(rejected,"invalid paint rejected "+shape+" "+bad);
            }
        }
        for(int i=0;i<rows.Length;i++)
        {
            var row=rows[i];var plate=parts[i];
            Check(plate.Socket==row.Socket,$"Plate.Socket row {i}");
            Check((plate.Position-row.Position).sqrMagnitude==0,$"Plate.Position row {i}");
            Check(Math.Abs(Quaternion.Dot(plate.Rotation,row.Rotation)-1)<.00001f,$"Plate.Rotation row {i}");
            Check((plate.Scale-row.Scale).sqrMagnitude==0,$"Plate.Scale keeps physical size row {i}");
            Check(plate.Kind==row.Kind,$"Plate.Kind row {i}");
            Check(plate.Paint==row.Paint,$"Plate.Paint row {i}");
        }

        var kindOrder=new[]{"Cube","Cylinder","Sphere","Capsule","Text"};
        var socketOrder=rows.Select(x=>x.Socket).Distinct().ToArray();
        var expectedSockets=new[]{"Head","Chest","Hips","ArmL","ForeL","ThighL","ShinL","FootL","ArmR","ForeR","ThighR","ShinR","FootR"};
        Check(socketOrder.Length==expectedSockets.Length&&expectedSockets.All(s=>socketOrder.Contains(s)),
            "13 expected sockets from suit.txt");
        var expectedGroups=rows.GroupBy(r=>(r.Socket,r.Kind)).ToDictionary(g=>g.Key,g=>g.Count());
        var expectedByKind=kindOrder.ToDictionary(k=>k,k=>rows.Count(r=>r.Kind==k));

        void ExpectShapes(string socket,params string[] shapes)=>
            Check(rows.Where(r=>r.Socket==socket).Select(r=>r.Kind).SequenceEqual(shapes),"part budget and order "+socket);
#if PALE_OUTFIT
        Check(rows.Length<=51 && expectedByKind["Sphere"]==2,"part budget and shoulder caps");
        Check(new[]{"Cube","Capsule","Cylinder"}.All(k=>expectedGroups.ContainsKey(("Head",k))),"mixed helmet");
        Check(rows.Where(r=>r.Socket=="Chest").All(r=>r.Kind=="Cube"),"chest cubes");
        Check(rows.Count(r=>r.Socket=="Head"&&r.Paint=="618DFF")==6,"six visor strokes");
        var armShapes=new[]{"Capsule","Sphere"};
#else
        Check(rows.Where(r=>r.Socket=="Head").All(r=>r.Kind=="Cube"),"helmet uses cubes");
        ExpectShapes("Chest",Enumerable.Repeat("Cube",7).ToArray());
        Check(expectedByKind["Capsule"]==8&&expectedByKind["Cube"]+8==rows.Length,"eight capsule sleeves and only cubes elsewhere");
        Check(rows.Any(r=>r.Socket=="Head"&&r.Paint=="2865DE"),"blue visor markings");
        var armShapes=new[]{"Cube","Cube","Cube","Capsule"};
#endif
        ExpectShapes("Hips","Cube");
        foreach(string side in new[]{"L","R"})
        {
            ExpectShapes("Arm"+side,armShapes);
            ExpectShapes("Fore"+side,"Capsule","Cube");
            ExpectShapes("Thigh"+side,"Capsule");
            ExpectShapes("Shin"+side,"Capsule","Cube");
            ExpectShapes("Foot"+side,"Cube");
        }

        var sockets=parts.Select(x=>x.Socket).Distinct().ToArray();
        var roots=AdminToy.All.OfType<PrimitiveObjectToy>().Where(p=>!p.IsStatic).ToArray();
        Check(roots.Length==13&&sockets.Length==roots.Length&&socketOrder.SequenceEqual(sockets),"all sockets");
        Check(roots.Length==socketOrder.Length,"socket count matches suit.txt");
        Check(roots.Length==expectedSockets.Length,"one root per socket");
        var hidden=roots.Where(r=>r.Flags==Style.None).ToArray();
        var directRoots=new HashSet<string>(sockets.Except(pivotSockets));
        int headIndex=Array.IndexOf(sockets,"Head");
        Vector3 Product(Vector3 a,Vector3 b)=>new(a.x*b.x,a.y*b.y,a.z*b.z);
        Check(hidden.Length==pivotSockets.Count&&hidden.All(r=>r.Type==Shape.Cube&&(r.Scale-Vector3.one).sqrMagnitude==0),"unit cube pivots");
        int expectedCapsuleRoots=armShapes[0]=="Cube"?6:8;
        Check(roots.Count(r=>r.Flags==Style.Visible&&r.Type==Shape.Capsule)==expectedCapsuleRoots,"capsule roots");
        Check(roots.Count(r=>r.Flags==Style.Visible&&r.Type==Shape.Cube)==directRoots.Count-expectedCapsuleRoots,"waist, boot and shoulder roots");
        Check(roots.All(r=>r.SyncInterval>=.05f&&r.MovementSmoothing>0),"joint cadence and smoothing");
        Check(roots.All(r=>r.Parent==wearer.GameObject.transform),"network parenting");
        Check(AdminToy.All.OfType<TextToy>().Count()==0,"no world text panel");
        Check(AdminToy.All.Count==rows.Length+hidden.Length,"complete rig network budget");
        Check(wearer.ConnectionToClient.Hidden.SetEquals(AdminToy.All.Select(x=>x.GameObject.Id.netId)),"owner visibility");
        Check(Cmd("on")&&hidden.Length+rows.Length==AdminToy.All.Count,"duplicate equip");

        var visible=AdminToy.All.OfType<PrimitiveObjectToy>().Where(x=>x.Flags==Style.Visible).ToArray();
        var bones=new Fit(wearer);bones.Sample();
        (Vector3 p, Quaternion q) Logical(int i)
        {
            var t=roots[i];var id=sockets[i];
            if(!directRoots.Contains(id))return (t.Position,t.Rotation);
            var local=rows.First(r=>r.Socket==id);
            var q=t.Rotation*Quaternion.Inverse(local.Rotation);
            return (t.Position-q*local.Position,q);
        }
        Check(visible.Length==rows.Length,"visible count matches suit.txt detail");
        Check(visible.Count(p=>p.Type==Shape.Capsule)==expectedByKind["Capsule"],"visible capsules");
        var details=new List<(string Socket,string Kind)>();
        for(int i=0;i<rows.Length;i++)
        {
            var row=rows[i];var item=visible[i];
            bool direct=!item.IsStatic;
            int ix=Array.FindIndex(roots,r=>direct?r==item:r.Transform==item.Parent);
            Check(ix>=0&&sockets[ix]==row.Socket,$"parent socket row {i}");
            Check(direct==(directRoots.Contains(row.Socket)&&row==rows.First(r=>r.Socket==row.Socket)),$"direct parent row {i}");
            var initialPose=bones.Poses[row.Socket];
            var wantP=initialPose.p+initialPose.q*row.Position;
            var wantQ=initialPose.q*row.Rotation;
            var anchor=roots[ix];
            Vector3 Point(Vector3 local)
            {
                var pt=item.Position+item.Rotation*Product(item.Scale,local);
                if(!direct)pt=anchor.Position+anchor.Rotation*Product(anchor.Scale,pt);
                return pt;
            }
            var actualQ=direct?item.Rotation:anchor.Rotation*item.Rotation;
            Check((Point(Vector3.zero)-wantP).sqrMagnitude<1e-10f,$"world centre row {i}");
            Check(Math.Abs(Math.Abs(Quaternion.Dot(actualQ,wantQ))-1)<.00001f,$"world rotation row {i}");
            // Check cube corners, cylinder rims, or capsule tips and equators
            // through the full parent chain, including each glove on its forearm.
            int k=0;
            foreach(var local in item.SurfacePoints())
            {
                var fraction=local;
                if(row.Kind is "Cylinder" or "Capsule")fraction.y*=.5f;
                var expectedPoint=wantP+wantQ*Product(row.Scale,fraction);
                Check((Point(local)-expectedPoint).sqrMagnitude<1e-10f,$"world point {k++} row {i} {row.Kind}");
            }
            Check(k==(row.Kind=="Capsule"?10:row.Kind=="Sphere"?6:8),$"surface point count row {i}");
            string actualKind=item.Type.ToString();
            Check(item.Flags==Style.Visible,$"visible cosmetic row {i}");
            int rgb=int.Parse(row.Paint,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
            var color=item.Color;
            Check(color.r==(rgb>>16)/255f&&color.g==((rgb>>8)&255)/255f&&
                  color.b==(rgb&255)/255f&&color.a==1f,$"paint row {i}");
            Check(actualKind==row.Kind,$"runtime type row {i}: expected {row.Kind}, got {actualKind}");
            var dimensions=direct?item.Scale:Product(item.Scale,anchor.Scale);
            if(item.Type is Shape.Cylinder or Shape.Capsule)dimensions.y*=2;
            Check((dimensions-row.Scale).sqrMagnitude<1e-10f,$"runtime {actualKind} size row {i}: expected ({row.Scale.x},{row.Scale.y},{row.Scale.z}), got ({dimensions.x},{dimensions.y},{dimensions.z})");
            details.Add((sockets[ix],actualKind));
            Console.WriteLine($"DETAIL|{i}|{sockets[ix]}|{actualKind}|{dimensions.x}|{dimensions.y}|{dimensions.z}");
        }

        var actualGroups=details.GroupBy(d=>d).ToDictionary(g=>g.Key,g=>g.Count());
        var groupKeys=expectedGroups.Keys.Union(actualGroups.Keys)
            .OrderBy(k=>Array.IndexOf(socketOrder,k.Socket)).ThenBy(k=>Array.IndexOf(kindOrder,k.Kind)).ToArray();
        int groupExpectedTotal=0, groupActualTotal=0;
        foreach(var key in groupKeys)
        {
            expectedGroups.TryGetValue(key,out int expected);
            actualGroups.TryGetValue(key,out int actual);
            int delta=expected-actual;
            Check(delta==0,$"group {key.Socket}/{key.Kind}: expected {expected}, actual {actual}, delta {delta}");
            groupExpectedTotal+=expected;groupActualTotal+=actual;
            Console.WriteLine($"GROUP|{key.Socket}|{key.Kind}|{expected}|{actual}|{delta}");
        }
        Check(groupExpectedTotal==rows.Length,$"group sum matches suit.txt valid rows: {groupExpectedTotal} vs {rows.Length}");
        Check(groupActualTotal==visible.Length,$"group sum matches runtime visible parts: {groupActualTotal} vs {visible.Length}");
        int socketExpectedTotal=0, socketActualTotal=0;
        foreach(var socket in socketOrder)
        {
            int expected=rows.Count(r=>r.Socket==socket);
            int actual=actualGroups.Where(g=>g.Key.Socket==socket).Sum(g=>g.Value);
            int delta=expected-actual;
            Check(delta==0,$"socket {socket}: expected {expected}, actual {actual}, delta {delta}");
            socketExpectedTotal+=expected;socketActualTotal+=actual;
            Console.WriteLine($"SOCKET|{socket}|{expected}|{actual}|{delta}");
        }
        Check(socketExpectedTotal==groupExpectedTotal&&socketActualTotal==groupActualTotal,"socket sums match group sums");
        int kindExpectedTotal=0, kindActualTotal=0;
        foreach(var kind in kindOrder)
        {
            int expected=expectedByKind[kind];
            int actual=actualGroups.Where(g=>g.Key.Kind==kind).Sum(g=>g.Value);
            int delta=expected-actual;
            Check(delta==0,$"kind {kind}: expected {expected}, actual {actual}, delta {delta}");
            kindExpectedTotal+=expected;kindActualTotal+=actual;
            Console.WriteLine($"KIND|{kind}|{expected}|{actual}|{delta}");
        }
        Check(kindExpectedTotal==groupExpectedTotal&&kindActualTotal==groupActualTotal,"kind sums match group sums");
        foreach(var socket in expectedSockets)
        {
            int expected=directRoots.Contains(socket)?0:1;
            int actual=roots[Array.IndexOf(sockets,socket)].Flags==Style.None?1:0;
            int delta=expected-actual;
            Check(delta==0,$"hidden socket {socket}: expected {expected}, actual {actual}, delta {delta}");
            Console.WriteLine($"HIDDEN|{socket}|{expected}|{actual}|{delta}");
        }
        int hiddenTotalDelta=expectedSockets.Length-directRoots.Count-hidden.Length;
        Check(hiddenTotalDelta==0,$"hidden total: expected {expectedSockets.Length-directRoots.Count}, actual {hidden.Length}, delta {hiddenTotalDelta}");
        Console.WriteLine($"HIDDEN|TOTAL|{expectedSockets.Length-directRoots.Count}|{hidden.Length}|{hiddenTotalDelta}");
        int expectedTotal=rows.Length;
        int actualTotal=actualGroups.Values.Sum();
        int totalDelta=expectedTotal-actualTotal;
        Check(totalDelta==0,$"total: expected {expectedTotal}, actual {actualTotal}, delta {totalDelta}");
        Check(expectedTotal==groupExpectedTotal&&actualTotal==groupActualTotal,"totals match group sums");
        Check(visible.Length==actualTotal,"visible detail total");
        Console.WriteLine($"TOTAL|{expectedTotal}|{actualTotal}|{totalDelta}");
        int networkDelta=networkExpected-AdminToy.All.Count;
        Check(networkDelta==0&&AdminToy.All.Count==actualTotal+hidden.Length,"network object total");
        Console.WriteLine($"NETWORK|{networkExpected}|{AdminToy.All.Count}|{networkDelta}");

        var coats=File.ReadAllLines("coats.txt");
        var coatIds=coats[0].Split('|');
        var swatches=coats.Skip(1).Select(r=>r.Split('|')).ToDictionary(r=>r[0]);
        Check(coatIds.SequenceEqual(new[]{"blue","amber","night"}),"available coats");
        var sameObjects=AdminToy.All.ToArray();
        Check(!Cmd("on","unknown")&&!Cmd("off","amber"),"reject invalid colour or extra argument");
        for(int k=coatIds.Length-1;k>=0;k--)
        {
            Check(Cmd("on",coatIds[k].ToUpperInvariant()),"colour change");
            Check(Cmd("on"),"repeat equip preserves current colours");
            Pump();
            Check(sameObjects.SequenceEqual(AdminToy.All),"repaint without respawning");
            for(int j=0;j<rows.Length;j++)
            {
                var c=visible[j].Color;
                int value=((int)Math.Round(c.r*255)<<16)|((int)Math.Round(c.g*255)<<8)|(int)Math.Round(c.b*255);
                string got=value.ToString("X6");
                Check(got==swatches[rows[j].Paint][k]&&c.a==1f,"repaint "+coatIds[k]+" row "+j);
                Console.WriteLine($"PAINT|{coatIds[k]}|{j}|{rows[j].Socket}|{got}");
            }
        }
        int counts=AdminToy.All.Sum(a=>a.Paints);
        Check(Cmd("on","amber")&&Cmd("on","blue"),"rapid reselect");
        Pump();
        Check(counts==AdminToy.All.Sum(a=>a.Paints),"superseded paint skipped");
        Check(roots.Sum(a=>a.Positions+a.Rotations)==0,"stationary silence");
        Check(wearer.ConnectionToClient.Hides==sameObjects.Length,"only one owner hide per spawn");
        var restored=roots[headIndex].GameObject.Id;
        restored.observers.Add(wearer.ConnectionToClient.connectionId,wearer.ConnectionToClient);
        wearer.ConnectionToClient.observing.Add(restored);
        Pump(12);
        Check(wearer.ConnectionToClient.Hides==sameObjects.Length+1&&wearer.ConnectionToClient.observing.Count==0,"owner interest rebuild");
        Check(viewer.ConnectionToClient.observing.Count==sameObjects.Length,"other viewer unchanged");
        var initial=roots.Select(r=>r.Position).ToArray();
        var target=new Fit(wearer);
        using var changes=new StreamWriter("tests/changes.csv");
        changes.WriteLine("mode,frame,name,position,rotation,error_mm,error_deg");
        using var raw=new StreamWriter("tests/targets.csv");
        raw.WriteLine("time,name,x,y,z,qx,qy,qz,qw");
        using var distant=new StreamWriter("tests/poses-far.csv");
        distant.WriteLine("time,name,x,y,z,qx,qy,qz,qw");
        void Measure(int k,string mode)
        {
            target.Sample();
            var before=roots.Select(r=>(r.Positions,r.Rotations)).ToArray();
            if(k!=0)Pump(1);
            for(int i=0;i<roots.Length;i++)
            {
                var t=target.Poses[sockets[i]];
                var pose=Logical(i);
                if(mode=="near")raw.WriteLine(string.Join(",",(k*.05).ToString("F2"),sockets[i],t.p.x,t.p.y,t.p.z,t.q.x,t.q.y,t.q.z,t.q.w));
                else distant.WriteLine(string.Join(",",(k*.05).ToString("F2"),sockets[i],pose.p.x,pose.p.y,pose.p.z,pose.q.x,pose.q.y,pose.q.z,pose.q.w));
                int dp=roots[i].Positions-before[i].Positions,dq=roots[i].Rotations-before[i].Rotations;
                Check(dp>=0&&dp<=1&&dq>=0&&dq<=1,"no redundant writes");
                double mm=Math.Sqrt((t.p-pose.p).sqrMagnitude)*1000;
                double angle=360/Math.PI*Math.Acos(Math.Min(1,Math.Abs(Quaternion.Dot(t.q,pose.q))));
                changes.WriteLine(string.Join(",",mode,k,sockets[i],dp,dq,mm.ToString("F4"),angle.ToString("F4")));
                if(mode=="near")Check(mm<=35.0&&angle<=6.1,"close pose error "+sockets[i]+" "+k+" "+mm+" "+angle);
                else Check(mm<=108&&angle<=17,"distant pose error "+sockets[i]+" "+k+" "+mm+" "+angle);
            }
        }
        using(var file=new StreamWriter("tests/poses.csv"))
        {
            file.WriteLine("time,name,x,y,z,qx,qy,qz,qw");
            for(int k=0;k<=120;k++)
            {
                double time=k*.05;
                Animate(time);
                Measure(k,"near");
                Check(AdminToy.All.Count==hidden.Length+rows.Length,"rig lost");
                for(int i=0;i<roots.Length;i++)
                {
                    var (p,q)=Logical(i);
                    Check(p.sqrMagnitude<6&&Math.Abs(Quaternion.Dot(q,q)-1)<.0001f,"bad transform");
                    file.WriteLine(string.Join(",",time.ToString("F2"),sockets[i],p.x,p.y,p.z,q.x,q.y,q.z,q.w));
                }
                foreach(int sign in new[]{-1,1})
                {
                    var boot=Logical(Array.IndexOf(sockets,sign<0?"FootL":"FootR"));
                    var ankle=animator.Bones[sign<0?Bone.LeftFoot:Bone.RightFoot].position-origin;
                    Check((boot.p-ankle).sqrMagnitude<=.000626f,"boot follows ankle");
                    var heading=boot.q*Vector3.forward;
                    Check(heading.x*sign>.14f&&heading.z>.97f&&Math.Abs(heading.y)<.0001f,"level toe heading");
                }
                if(k==20)
                {
                    Check(Math.Abs(roots[headIndex].Rotation.y)>.27,"head turn");
                    var hip=roots[Array.IndexOf(sockets,"Hips")];
                    Check(Math.Abs(hip.Rotation.y)<.001f,"pelvis follows leg roots, not camera yaw");
                    int j=Array.IndexOf(sockets,"ForeR");Check((roots[j].Position-initial[j]).sqrMagnitude>.08f,"raised forearm");
                }
                if(k==90)Check(roots[headIndex].Position.y<initial[headIndex].y-.19f,"crouch");
            }
        }
        var oldCountViewer=viewer.IsReady;
        viewer.IsReady=false;Pump(12);
        var stopped=roots.Sum(a=>a.Positions+a.Rotations);
        for(int k=0;k<20;k++){Animate(k*.05);Pump(1);}
        Check(stopped==roots.Sum(a=>a.Positions+a.Rotations),"no other clients, no pose writes");
        viewer.IsReady=oldCountViewer;
        Animate(0);Pump(12);
        Check(visible.Where(x=>x.IsStatic).All(t=>t.Positions==0&&t.Rotations==0),"no static writes");
        viewer.GameObject.transform.position=origin+new Vector3(0,0,55);
        Animate(0);Pump(19);
        Check(roots.All(r=>r.SyncInterval==.10f),"distant cadence");
        for(int i=0;i<=120;i++){Animate(i*.05);Measure(i,"far");}
        viewer.GameObject.transform.position=origin;
        Animate(0);Pump();
        Check(roots.All(r=>r.SyncInterval==.05f),"resume near cadence");
        var lost=animator.Bones[Bone.LeftHand];
        var saved=lost.position;lost.position=animator.Bones[Bone.LeftLowerArm].position;
        Pump(2);lost.position=saved;Pump(2);
        Check(sameObjects.SequenceEqual(AdminToy.All),"brief missing segment keeps model");
        var nod = new Fit(wearer);
        foreach(int yaw in new[]{-75,0,75})
        foreach(int degrees in new[]{-85,-60,-30,0,30,35,36,60,85})
        {
            const float rad=(float)Math.PI/180;
            var view=Quaternion.From(N.Quaternion.CreateFromYawPitchRoll(yaw*rad,degrees*rad,0));
            wearer.Camera.rotation=view;
            nod.Sample();
            var helmet=nod.Poses["Head"];
            Check(Math.Abs(helmet.p.y-nod.Poses["Chest"].p.y-.184f)<.00001f,"helmet seated at chest");
            var expected=Quaternion.From(N.Quaternion.CreateFromYawPitchRoll(yaw*rad,Math.Min(35,degrees)*rad,0));
            var heading=Quaternion.From(N.Quaternion.CreateFromYawPitchRoll(yaw*rad,0,0));
            Check((helmet.p-initial[headIndex]-(heading*Vector3.forward-Vector3.forward)*.025f).sqrMagnitude<.000001f,"stable helmet pivot");
            Check(Math.Abs(Quaternion.Dot(helmet.q,expected))>.99999f,"visor clears chest");
            Check(Math.Abs(Quaternion.Dot(wearer.Camera.rotation,view))>.99999f,"camera unaffected");
            Check(nod.TrySample(true)&&(nod.Poses["Head"].p-helmet.p).sqrMagnitude<.000001f&&
                Math.Abs(Quaternion.Dot(nod.Poses["Head"].q,helmet.q))>.99999f,"lite helmet pose");
        }
        Animate(0);
        void Start(){Time.realtimeSinceStartupAsDouble+=3;Check(Cmd("on"),"reequip");Pump(1);}
        void Empty()=>Check(AdminToy.All.Count==0&&viewer.ConnectionToClient.observing.Count==0,"orphan");
        wearer.LifeId++;Pump(1);Empty();
        Time.realtimeSinceStartupAsDouble+=3;
        Check(!Cmd("lite","unknown")&&Cmd("lite","blue"),"lite mode request");
        Check(!Cmd("on"),"switch cooldown");
        Pump();
        var liteRows=rows.Where(r=>pivotSockets.Contains(r.Socket)).ToArray();
        var liteAll=AdminToy.All.ToArray();
        var liteRoots=liteAll.Where(t=>!t.IsStatic).ToArray();
        var liteKeys=liteRows.Select(r=>r.Socket).Distinct().ToArray();
        Check(liteRoots.Length==pivotSockets.Count&&pivotSockets.SetEquals(liteKeys)&&liteAll.Length==liteRows.Length+liteKeys.Length,"no limb objects in lite mode");
        Check(liteAll.All(t=>t is PrimitiveObjectToy),"lite uses only primitives");
        var liteVisible=liteAll.OfType<PrimitiveObjectToy>().Where(p=>p.Flags==Style.Visible).ToArray();
        Check(liteVisible.Length==liteRows.Length,"lite visible parts");
        for(int i=0;i<liteKeys.Length;i++)
        {
            string socket=liteKeys[i];
            Check(liteRoots[i] is PrimitiveObjectToy p&&p.Flags==Style.None&&p.Type==Shape.Cube&&
                (p.Scale-Vector3.one).sqrMagnitude==0,"lite hidden parent "+socket);
            foreach(var group in expectedGroups.Where(g=>g.Key.Socket==socket))
            {
                string kind=group.Key.Kind;
                int actual=liteVisible.Count(t=>t.IsStatic&&t.Parent==liteRoots[i].Transform&&t.Type.ToString()==kind);
                Check(group.Value==actual,"lite group "+socket+"/"+kind);
                Console.WriteLine($"LITE_GROUP|{socket}|{kind}|{group.Value}|{actual}|{group.Value-actual}");
            }
        }
        for(int i=0;i<liteRows.Length;i++)
        {
            var t=liteVisible[i];var row=liteRows[i];
            int parent=Array.FindIndex(liteRoots,r=>r.Transform==t.Parent);
            Check(t.IsStatic&&parent>=0&&liteKeys[parent]==row.Socket&&t.Type.ToString()==row.Kind,"lite part "+i);
            Check((t.Position-row.Position).sqrMagnitude<1e-10f&&(t.Scale-parts[i].TransformScale).sqrMagnitude<1e-10f&&
                Math.Abs(Quaternion.Dot(t.Rotation,row.Rotation)-1)<.00001f,"lite transform "+i);
            Console.WriteLine($"LITE_DETAIL|{i}|{liteKeys[parent]}|{t.Type}");
        }
        using(var litePose=new StreamWriter("tests/lite-poses.csv"))
        using(var liteFile=new StreamWriter("tests/lite-changes.csv"))
        {
            liteFile.WriteLine("mode,frame,name,position,rotation,error_mm,error_deg");
            litePose.WriteLine("time,name,x,y,z,qx,qy,qz,qw");
            foreach(string mode in new[]{"near","far"})
            {
                viewer.GameObject.transform.position=mode=="near"?origin:origin+new Vector3(0,0,55);
                Animate(0);Pump(19);
                for(int k=0;k<=120;k++)
                {
                    Animate(k*.05);target.Sample();
                    var before=liteRoots.Select(t=>(t.Positions,t.Rotations)).ToArray();
                    if(k!=0)Pump(1);
                    for(int j=0;j<liteRoots.Length;j++)
                    {
                        var t=liteRoots[j];var expected=target.Poses[liteKeys[j]];
                        if(mode=="near")litePose.WriteLine(string.Join(",",(k*.05).ToString("F2"),liteKeys[j],t.Position.x,t.Position.y,t.Position.z,t.Rotation.x,t.Rotation.y,t.Rotation.z,t.Rotation.w));
                        int dp=t.Positions-before[j].Positions,dq=t.Rotations-before[j].Rotations;
                        double mm=Math.Sqrt((expected.p-t.Position).sqrMagnitude)*1000;
                        double deg=360/Math.PI*Math.Acos(Math.Min(1,Math.Abs(Quaternion.Dot(expected.q,t.Rotation))));
                        Check(mm<=(mode=="near"?35:108)&&deg<=(mode=="near"?6.1:17),"lite follows same bones");
                        liteFile.WriteLine(string.Join(",",mode,k,liteKeys[j],dp,dq,mm.ToString("F4"),deg.ToString("F4")));
                    }
                }
            }
        }
        viewer.GameObject.transform.position=origin;Animate(0);
        Check(Cmd("lite","night"),"lite repaint");
        Pump();
        Check(liteAll.SequenceEqual(AdminToy.All),"lite repaint preserves objects");
        Check(Cmd("on","blue"),"upgrade in place");Pump();
        Check(AdminToy.All.Count==sameObjects.Length&&liteAll.SequenceEqual(AdminToy.All.Take(liteAll.Length)),"upgrade preserves head and chest");
        Check(AdminToy.All.OfType<PrimitiveObjectToy>().Where(t=>t.Flags==Style.Visible).Select(t=>t.Type.ToString()).SequenceEqual(details.Select(d=>d.Kind)),"upgrade restores all shapes");
        Time.realtimeSinceStartupAsDouble+=3;
        Check(Cmd("lite","amber"),"downgrade in place");Pump();
        Check(liteAll.SequenceEqual(AdminToy.All)&&viewer.ConnectionToClient.observing.Count==liteAll.Length,"no leftover limb objects");
        Check(Cmd("off"),"strip lite");Empty();
        Console.WriteLine($"LITE|{liteRows.Length}|{liteRoots.Length}|{liteAll.Length}");
        Start();PlayerEvents.ChangedRole!(new(){Player=wearer});Empty();
        Start();PlayerEvents.Death!(new(){Player=wearer});Empty();
        Start();PlayerEvents.Left!(new(){Player=wearer});Empty();
        Start();ServerEvents.RoundEnded!(new());Empty();
        Start();Cmd("off");Empty();Check(!Cmd("on"),"cooldown");
        Time.realtimeSinceStartupAsDouble+=3;
        Check(Cmd("on","amber"),"initial non-default colour");
        Pump();Check(AdminToy.All.OfType<PrimitiveObjectToy>().First(o=>o.IsStatic).Color.g==
            int.Parse(swatches[rows[0].Paint][1].Substring(2,2),NumberStyles.HexNumber)/255f,"initial paint");
        Cmd("off");Empty();
        viewer.IsReady=false;
        Time.realtimeSinceStartupAsDouble+=3;
        int initialSpawns=AdminToy.SpawnCalls;
        Check(Cmd("on"),"no viewer on equip");Pump();
        Check(Cmd("on","amber"),"queue unseen colour");Pump();
        Check(AdminToy.SpawnCalls==initialSpawns,"no creation without viewers");
        viewer.IsReady=true;Pump(Batches(networkExpected)+5);
        Check(AdminToy.All.Count==networkExpected,"deferred equip after viewer joins");
        Cmd("off");Empty();
        Time.realtimeSinceStartupAsDouble+=4;AdminToy.FailAt=12;Check(Cmd("on"),"queued spawn");Pump(Batches(13));Empty();AdminToy.FailAt=-1;
        Check(peakSpawn==GocArmor.BatchLimit&&peakPaint==GocArmor.BatchLimit,"spawn and repaint peaks");
        Console.WriteLine($"BATCH|{peakSpawn}|{peakPaint}");
        Start();Cmd("off");Pump();Empty();
        // Both players have a full rig. Their combined server-frame work is
        // counted by Pump, including a simulated hitch and a partial repaint.
        Time.realtimeSinceStartupAsDouble+=3;
        viewer.RoleBase.FpcModule.CharacterModelInstance=wearer.RoleBase.FpcModule.CharacterModelInstance;
        viewer.Camera=wearer.Camera;
        Check(Cmd("on")&&app.TryEquip(viewer,out _),"concurrent equip");
        Pump(1);Pump(1,.001);
        Check(AdminToy.All.Count==GocArmor.BatchLimit,"no second batch in the same time slot");
        Pump(1,.8);
        Check(AdminToy.All.Count==2*GocArmor.BatchLimit,"no catch-up spike");
        Check(AdminToy.All.Count(a=>a.Parent==viewer.GameObject.transform)>0,"round-robin shared work");
        // Two batches were already spent before and after the simulated hitch.
        Pump(Batches(2*sameObjects.Length)-2);
        Check(AdminToy.All.Count==2*sameObjects.Length,"both rigs complete");
        Check(Cmd("on","night")&&app.TryEquip(viewer,1,out _),"two queued repaints");
        Pump(2);
        Check(Cmd("on","amber")&&app.TryEquip(viewer,2,out _),"replace partial repaint");
        Pump(Batches(2*rows.Length));
        foreach(var t in AdminToy.All.OfType<PrimitiveObjectToy>().Where(a=>a.Flags==Style.Visible))
        {
            var root=t.IsStatic?AdminToy.All.Single(a=>a.Transform==t.Parent):t;
            var side=root.Parent==wearer.GameObject.transform?1:2;
            int rgb=((int)Math.Round(t.Color.r*255)<<16)|((int)Math.Round(t.Color.g*255)<<8)|(int)Math.Round(t.Color.b*255);
            Check(swatches.Values.Any(v=>v[side]==rgb.ToString("X6")),"newest colour wins");
        }
        ServerEvents.RoundEnded!(new());Pump();Empty();
        // Eight clients start together at 60 server frames/s. Keep the input
        // identical so phase spreading cannot be attributed to different motions.
        var crowd=new List<Player>{wearer,viewer};
        for(int id=44;id<50;id++)
        {
            var p=new Player();
            p.ConnectionToClient.connectionId=id;
            p.GameObject.transform.position=origin;
            p.RoleBase.FpcModule.CharacterModelInstance=wearer.RoleBase.FpcModule.CharacterModelInstance;
            p.Camera=wearer.Camera;
            crowd.Add(p);Player.List.Add(p);
        }
        foreach(var p in crowd)Check(app.TryEquip(p,out _),"crowd suit queued");
        int duration=0,occupied=0;
        int plannedBatches=Batches(crowd.Count*sameObjects.Length);
        while(AdminToy.All.Count<crowd.Count*sameObjects.Length&&duration<2*plannedBatches)
        {
            int oldCount=AdminToy.All.Count;
            Pump(1,.016667);duration++;
            if(AdminToy.All.Count!=oldCount)occupied++;
        }
        Check(AdminToy.All.Count==crowd.Count*sameObjects.Length,"shared queue drained");
        Check(occupied==(AdminToy.All.Count+GocArmor.BatchLimit-1)/GocArmor.BatchLimit,"no wasted batch capacity");
        foreach(var p in crowd)
        {
            Check(AdminToy.All.Count(a=>a.Parent==p.GameObject.transform)==roots.Length,"crowd root count");
            Check(p.ConnectionToClient.observing.Count==(crowd.Count-1)*sameObjects.Length,"owner excluded from own suit only");
        }
        var allRoots=AdminToy.All.Where(a=>!a.IsStatic).ToArray();
        using var events=new StreamWriter("tests/crowd-events.csv");
        events.WriteLine("fps,hitch,frame,owner,root,budget");
        int Stress(bool hitch,int fps=60)
        {
            var work=new List<(int frame,int owner,int root)>();
            int peak=0;
            for(int frame=1;frame<=6*fps;frame++)
            {
                Animate((double)frame/fps+(hitch&&frame>=2*fps ? .5 : 0));
                var before=allRoots.Select(a=>a.Positions+a.Rotations).ToArray();
                Pump(1,hitch&&frame==2*fps ? .5 : Math.Ceiling(1e6/fps)/1e6);
                int budget=app.MotionBudget(crowd.Count);
                Check(budget<=crowd.Count*(120/fps),"no hitch credits");
                int changed=0;
                for(int i=0;i<allRoots.Length;i++)
                {
                    var root=allRoots[i];
                    if(root.Positions+root.Rotations==before[i])continue;
                    int owner=crowd.FindIndex(p=>p.GameObject.transform==root.Parent);
                    work.Add((frame,owner,i));
                    events.WriteLine($"{fps},{(hitch?1:0)},{frame},{owner},{i},{budget}");
                    changed++;
                }
                peak=Math.Max(peak,changed);
                Check(changed<=budget,"shared motion budget");
            }
            var totals=work.GroupBy(x=>x.owner).ToDictionary(g=>g.Key,g=>g.Count());
            Check(totals.Count==crowd.Count&&totals.Values.Sum()==work.Count,"every player served");
            Check(work.GroupBy(x=>x.frame).Max(g=>g.Count())==peak,"frame peak reconciled");
            for(int i=0;i<crowd.Count;i++)
                Check(totals[i]==work.Count(x=>allRoots[x.root].Parent==crowd[i].GameObject.transform),"owner total");
            return peak;
        }
        int busyPeak=Stress(false);
        Console.WriteLine($"HITCH|{Stress(true)}|{app.MotionBudget(crowd.Count)}");
        Console.WriteLine($"SLOW|{Stress(false,30)}|{Stress(false,20)}");
        Console.WriteLine($"CROWD|{crowd.Count}|{AdminToy.All.Count}|{duration}|{occupied}|{busyPeak}");
        ServerEvents.RoundEnded!(new());Pump();Empty();
        foreach(var p in crowd)Check(p.ConnectionToClient.observing.Count==0,"observer cleanup");
        Player.List.RemoveRange(2,crowd.Count-2);
        Animate(0);
        animator.Bones.Remove(Bone.LeftToes);
        animator.Bones.Remove(Bone.RightFoot);
        var partial=new Fit(wearer);
        partial.Sample();
        Check(!partial.Poses.ContainsKey("FootR")&&!partial.Poses.ContainsKey("ShinR"),"missing foot skipped");
        Check(Math.Abs(Quaternion.Dot(partial.Poses["FootL"].q,partial.Poses["Hips"].q))>.99999f,"missing toe fallback");
        wearer.RoleBase.FpcModule.CharacterModelInstance=null;
        var fallback=new Fit(wearer);
        fallback.Sample();
        Check(Math.Abs(fallback.Poses["Head"].p.y-fallback.Poses["Chest"].p.y-.184f)<.00001f,"fallback helmet height");
        Start();Pump();Check(AdminToy.All.Count(x=>!x.IsStatic)==2,"fallback");
        app.Disable();Empty();
        Check(CommandLoader.Cmd==null&&LabApi.Features.Console.Logger.Errors==1,"teardown");
        Console.WriteLine($"PASS {assertions} checks, 121 simulated frames, {roots.Length} sockets, {expectedTotal} decorations, groups {groupKeys.Length}, total {expectedTotal+hidden.Length}, delta {totalDelta}");
    }
}
