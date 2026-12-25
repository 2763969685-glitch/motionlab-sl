using System;
using System.Collections.Generic;
using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    // Plan static shapes off the live list. Never expose a partly built plane or
    // terrain mesh. Network creation is paced, activation is tied to the cut.
    struct Shape {
        public Vector3 position,scale;
        public Quaternion rotation;
        public int color;
        public bool disk,ball;
    }
    readonly List<Shape> plan=new List<Shape>(320);
    readonly List<Block> pending=new List<Block>(400);
    readonly System.Text.StringBuilder counts=new System.Text.StringBuilder(16384);
    int target=-1,skipShapes,retired,listed;
    bool planning,staging;
    // The shell and the chart each keep their own root until their last shot.
    // Only the parent crosses the hide/reveal boundary, never its static children.
    int carry,reused;
    Block hullRoot;
    readonly List<Block> parked=new List<Block>(288);
    readonly List<Block> reliefBase=new List<Block>(160);
    readonly List<LabApi.Features.Wrappers.AdminToy> outgoing=new List<LabApi.Features.Wrappers.AdminToy>(640);
    readonly Block[] activeSceneRoots=new Block[Cells];
    int stagedPrefixCount;
    bool hudOnCurrentTick;
    int LiveCount=>items.Count+pending.Count+parked.Count+reliefBase.Count+outgoing.Count;
    void DrainOutgoing(int count){
        int destroyed=0;
        while(count-->0 && outgoing.Count>0){
            int end=outgoing.Count-1;
            var part=outgoing[end];outgoing.RemoveAt(end);
            if(part!=null&&!part.IsDestroyed)part.Destroy();
            destroyed++;
        }
        if(destroyed>0)Activity(-destroyed);
    }
    void ParkHull(){
        if(parked.Count!=0 || items[0]!=hullRoot || hullRoot.IsStatic)
            throw new InvalidOperationException("Hull root unavailable");
        hullRoot.Scale=Vector3.one*.002f;
        hullRoot.Position=ship+P(0,-76,0);
        Retire(hullCount,true);
    }
    void ArchiveTable(){
        if(parked.Count!=mapCount||reliefBase.Count!=0||chartRoot.IsDestroyed)
            throw new InvalidOperationException("Chart archive mismatch");
        chartRoot.MovementSmoothing=0;
        chartRoot.Scale=Vector3.one*.002f;
        chartRoot.Position=map+P(0,-85,0);
        reliefBase.AddRange(parked);parked.Clear();
    }
    void DropParked(){
        void Release(List<Block> list){
            int n=list.Count;
            for(int i=n-1;i>=0;i--){var b=list[i];if(b!=null&&!b.IsDestroyed)b.Destroy();}
            list.Clear();
            if(n>0)Activity(-n);
        }
        Release(parked);Release(reliefBase);
    }
    void Activity(int delta){
        counts.Append(delta).Append(',').Append(LiveCount).AppendLine();
    }
    void Scenery(Vector3 p,Vector3 d,int c,Quaternion rotation,bool disk=false,bool ball=false){
        if(planning){
            plan.Add(new Shape{position=p,scale=d,color=c,rotation=rotation,disk=disk,ball=ball});
            return;
        }
        if(skipShapes>0){skipShapes--;return;}
        Make(p,d,c,rotation,disk:disk,ball:ball);
    }
    // The heavy sets use a 2 x 3 grid in local X/Z. The hatch end of the
    // cabin is closest on entry. For the relief, serve the bridge strip first.
    // The emblem instead uses polar cells (centre and five lettering arcs).
    // The cabin shares space with its predecessor. Its six compressed
    // parents hide all detail until the actual hatch shot is ready.
    const int Cells=6;
    readonly List<int>[] cells=Array.ConvertAll(new int[Cells],_=>new List<int>(112));
    readonly Block[] roots=new Block[Cells];
    readonly System.Text.StringBuilder meshLog=new System.Text.StringBuilder(24576);
    int nextCell,within,loaded,limit,rootCount;
    float previousBatch,deadline;
    void StartGrid(int next,float at){
        target=next;
        foreach(var cell in cells)cell.Clear();
        Array.Clear(roots,0,Cells);
        loaded=nextCell=within=rootCount=0;
        previousBatch=at;
        plan.Clear();planning=true;
        try{
            if(next==5){staging=true;PlanSeal();rootCount=pending.Count;}
            else if(next==6){
                staging=true;
                hullRoot=Make(ship,Vector3.one,navy,moving:true,pivot:true);
                hullRoot.MovementSmoothing=0;rootCount=1;staging=false;
                Plane();
            }
            else if(next==0)CabinDetails();
            else SurveyDetails();
        }finally{planning=staging=false;}
        limit=plan.Count;
        if(next==5)return;
        for(int i=0;i<limit;i++){
            var v=plan[i].position-(next==2?map:ship);
            int row=next==0?(v.z<1?0:v.z<3.65f?1:2):
                    next==6?(v.z>2?0:v.z>0?1:2):
                    (Mathf.Abs(v.z)<5?0:v.z>0?1:2);
            cells[2*row+(v.x>0?1:0)].Add(i);
        }
    }
    void WriteGrid(float t,int budget,bool late){
        staging=true;
        try{
            while(budget>0 && loaded<limit){
                while(nextCell<Cells && within==cells[nextCell].Count){within=0;nextCell++;}
                var list=cells[nextCell];
                if(target==0 && roots[nextCell]==null){
                    var node=roots[nextCell]=Make(ship,Vector3.one*.002f,navy,moving:true,pivot:true);
                    node.MovementSmoothing=0;
                    rootCount++;
                    if(--budget==0)break;
                }
                int start=within;
                // The relief needs one reveal message, not a flag flip per tile.
                if(target==2 && roots[0]==null){
                    var relief=roots[0]=Make(map,Vector3.one*.002f,navy,moving:true,pivot:true);
                    relief.MovementSmoothing=0;rootCount++;
                    if(--budget==0)break;
                }
                var parent=target==6?hullRoot:roots[target==2?0:nextCell];
                while(budget>0 && within<list.Count){
                    var x=plan[list[within++]];
                    Make(target==0||target==6?x.position-ship:target==2?x.position-map:x.position,x.scale,x.color,x.rotation,
                        disk:x.disk,ball:x.ball,parent:parent?.Transform);
                    budget--;loaded++;
                }
                meshLog.Append(Mathf.RoundToInt(t*1000)).Append(',').Append(target).Append(',')
                    .Append(nextCell).Append(',').Append(start).Append(',').Append(within-start)
                    .Append(',').Append(list.Count).Append(',').Append(late?1:0).AppendLine();
            }
        }finally{staging=false;}
    }
    bool Prefetch(float t,float pressure,bool hud,ref int deferred){
        const float ink=.22f, warm=FlyStart-4.97f, bay=CabinStart-5.7f, reliefAt=Lead+4.73f;
        bool badge=stage==4 && t>=ink && t<SealStart;
        bool plane=stage==5 && t>=warm && t<FlyStart;
        bool cabin=stage==6 && t>=bay && t<CabinStart;
        bool chart=stage==1 && t>=reliefAt && t<Lead+9.15f;
        if(!badge&&!plane&&!cabin&&!chart)return false;
        bool didWork=false;
        float from=badge?ink:plane?warm:cabin?bay:reliefAt;
        if(target<0){
            StartGrid(badge?5:plane?6:cabin?0:2,from);
            deadline=badge?SealStart:plane?FlyStart:cabin?CabinStart:Lead+9.15f;
            didWork=true;
        }
        if(chart && t>=Lead+7.98f && retired<hullCount){
            int left=hullCount-retired;
            // Keep parents alive until their last child retires. Spreading
            // tear-down also avoids clashing with the incoming shutter.
            int n=Math.Min(left,pressure>.35f||hud?8:13);
            if(t>=Lead+8.96f)n=left;
            for(int i=0;i<n;i++){
                var piece=items[left-1-i];
                if(piece!=null&&!piece.IsDestroyed)piece.Destroy();
            }
            items.RemoveRange(left-n,n);retired+=n;Activity(-n);
            didWork=true;
        }
        if(loaded>=limit)return didWork;
        int batch=GridPacer.Budget(t,from,deadline,t-previousBatch,limit,loaded,audience.Count,pressure,hud);
        if(batch==0 && (hud||pressure>.35f) &&
           GridPacer.Budget(t,from,deadline,t-previousBatch,limit,loaded,audience.Count)>0)deferred++;
        if(batch>0){
            WriteGrid(t,batch,false);
            previousBatch=t;
            didWork=true;
        }
        return didWork;
    }
    void BeginSet(int next){
        // Flush any previously queued retiring scene before starting a new stage's retirement so LiveCount never stacks two old scenes.
        if(outgoing.Count>0)DrainOutgoing(outgoing.Count);
        if(stage==4&&next==5){
            chartRoot.Scale=Vector3.one*.002f;
            chartRoot.Position=ship+P(0,-61,0);
            Retire(1);
            Retire(mapCount,true);
            Note("Table retained="+mapCount);
        }
        if(stage==6&&next==0){
            if(parked.Count!=0)ArchiveTable();
            ParkHull();
        }
        // Defer large off-screen scene retirements to reverse-order paced DrainOutgoing (eliminates 474/444/268 destroy bursts).
        bool deferRetire=false;
        if(stage==4&&next==5){
            deferRetire=true;
        }else if(stage==5&&next==6){
            deferRetire=true;
        }else if(stage==0&&next==1){
            // Hide the 6 parented CabinDetails grid roots far below the ship so they can retire safely offscreen,
            // while immediately destroying the ~35 unparented cabin shell pieces at ship.
            for(int i=0;i<activeSceneRoots.Length;i++){
                var r=activeSceneRoots[i];
                if(r!=null&&!r.IsDestroyed){r.MovementSmoothing=0;r.Scale=Vector3.one*.002f;r.Position=ship+P(0,-92,0);}
            }
            int split=Math.Min(stagedPrefixCount,items.Count);
            if(split>0)Retire(split,retain:false,defer:true);
            ClearSet(defer:false);
            stagedPrefixCount=0;
            Array.Clear(activeSceneRoots,0,activeSceneRoots.Length);
            goto AfterClear;
        }else if(stage==2&&next==3){
            // Hide both chartRoot (149 reliefBase parts) and activeSceneRoots[0] (SurveyDetails parts) under bridge, then retire smoothly.
            if(chartRoot!=null&&!chartRoot.IsDestroyed){chartRoot.MovementSmoothing=0;chartRoot.Scale=Vector3.one*.002f;chartRoot.Position=deck+P(0,-92,0);}
            for(int i=0;i<activeSceneRoots.Length;i++){
                var r=activeSceneRoots[i];
                if(r!=null&&!r.IsDestroyed){r.MovementSmoothing=0;r.Scale=Vector3.one*.002f;r.Position=deck+P(0,-92,0);}
            }
            deferRetire=true;
        }
        ClearSet(defer:deferRetire);
        stagedPrefixCount=0;
        Array.Clear(activeSceneRoots,0,activeSceneRoots.Length);
        AfterClear:
        stage=next;
        if(next==2){
            if(reliefBase.Count!=mapCount || chartRoot.IsDestroyed)
                throw new InvalidOperationException("Missing Gate A chart");
            reused=reliefBase.Count;
            items.AddRange(reliefBase);reliefBase.Clear();
            chartRoot.Rotation=Quaternion.identity;
            chartRoot.Position=map;chartRoot.Scale=P(AtlasScale,1,AtlasScale);
            Note("Reused stage=2 static="+reused);
        }
        if(target==next){
            int late=limit-loaded;
            if(late!=0)WriteGrid(deadline,late+Cells,true);
            if(loaded!=limit||pending.Count!=loaded+rootCount)throw new InvalidOperationException("Grid incomplete");
            skipShapes=loaded;
            stagedPrefixCount=pending.Count;
            foreach(var b in pending){
                items.Add(b);
            }
            if(next==0||next==2){
                for(int i=0;i<roots.Length;i++){
                    var node=roots[i];
                    activeSceneRoots[i]=node;
                    if(node!=null)node.Scale=Vector3.one;
                }
            }
            Note("Staged scene="+next+" shapes="+skipShapes+" roots="+rootCount+" late="+late);
            pending.Clear();plan.Clear();target=-1;
        }else DiscardPlan();
        if(next==1){
            if(parked.Count!=hullCount || hullRoot.IsDestroyed)
                throw new InvalidOperationException("Missing parked aircraft");
            reused=parked.Count;
            items.AddRange(parked);parked.Clear();
            hullRoot.Position=ship;
            hullRoot.Scale=Vector3.one;
            Note("Reused stage=1 static="+reused);
        }
    }
    void DiscardPlan(){
        int n=pending.Count;
        for(int i=n-1;i>=0;i--){var b=pending[i];if(b!=null&&!b.IsDestroyed)b.Destroy();}
        pending.Clear();
        if(n>0)Activity(-n);
        plan.Clear();skipShapes=0;target=-1;
        planning=staging=false;
    }
}
