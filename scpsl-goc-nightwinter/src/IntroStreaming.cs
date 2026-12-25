using System;
using System.Collections.Generic;
using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
internal sealed partial class Briefing {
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
    int reused;
    readonly List<Block> parked=new List<Block>(288);
    readonly List<Block> reliefBase=new List<Block>(160);
    readonly List<LabApi.Features.Wrappers.AdminToy> outgoing=new List<LabApi.Features.Wrappers.AdminToy>(370);
    void DrainSeal(int count){
        while(count-->0 && outgoing.Count>0){
            int end=outgoing.Count-1;
            var part=outgoing[end];outgoing.RemoveAt(end);
            if(part!=null&&!part.IsDestroyed)part.Destroy();
        }
    }
    int LiveCount=>accessParts.Count+standby.Count+interior.Count+outgoing.Count+items.Count+pending.Count+parked.Count+reliefBase.Count;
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
    // One polar cell for the map and five for the surrounding words.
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
            staging=warming=true;PlanSeal();rootCount=pending.Count;
        }finally{planning=staging=warming=false;}
        limit=plan.Count;
    }
    void WriteGrid(float t,int budget,bool late){
        staging=true;
        try{
            while(budget>0 && loaded<limit){
                while(nextCell<Cells && within==cells[nextCell].Count){within=0;nextCell++;}
                var list=cells[nextCell];
                int start=within;
                var parent=roots[nextCell];
                while(budget>0 && within<list.Count){
                    var x=plan[list[within++]];
                    Make(x.position,x.scale,x.color,x.rotation,
                        disk:x.disk,ball:x.ball,parent:parent?.Transform);
                    budget--;loaded++;
                }
                meshLog.Append(Mathf.RoundToInt(t*1000)).Append(',').Append(target).Append(',')
                    .Append(nextCell).Append(',').Append(start).Append(',').Append(within-start)
                    .Append(',').Append(list.Count).Append(',').Append(late?1:0).AppendLine();
            }
        }finally{staging=false;}
    }
    void Prefetch(float t,float pressure,bool hud,ref int deferred){
        const float from=.17f;
        if(stage!=4||t<from||t>=SealStart)return;
        if(target<0){
            StartGrid(5,from);
            deadline=SealStart;
        }
        // Carrier groups are prescheduled before their first static child.
        // Handle a late first callback without leaving a parent unregistered.
        if(introQueue.Count>0){
            Flush();
            if(t<SealStart-.4f)return;
            while(introQueue.Count>0)Flush();
        }
        if(loaded>=limit)return;
        int batch=GridPacer.Budget(t,from,deadline,t-previousBatch,limit,loaded,viewers,pressure,hud);
        if(batch==0 && (hud||pressure>.35f) &&
           GridPacer.Budget(t,from,deadline,t-previousBatch,limit,loaded,viewers)>0)deferred++;
        if(batch>0){
            WriteGrid(t,batch,false);
            previousBatch=t;
        }
    }
    void BeginSet(int next){
        if(stage==4&&next==5){
            chartRoot.Scale=Vector3.one*.002f;
            chartRoot.Position=ship+P(0,-61,0);
            Retire(1);
            Retire(mapCount,true);
            outgoing.AddRange(items);items.Clear();
            Note("Table retained="+mapCount);
        }
        if(stage==5&&next==6){
            // Keep the previous camera's set intact over the asynchronous
            // position correction, then retire children in reverse spawn order.
            outgoing.AddRange(items);items.Clear();
        }
        ClearSet();stage=next;
        if(target==next){
            while(introQueue.Count>0)Flush();
            int late=limit-loaded;
            if(late!=0)WriteGrid(deadline,late+Cells,true);
            if(loaded!=limit||pending.Count!=loaded+rootCount)throw new InvalidOperationException("Grid incomplete");
            skipShapes=loaded;
            foreach(var b in pending){
                items.Add(b);
                // All fixed tiles stay visible relative to their folded parent.
            }

            Note("Staged scene="+next+" shapes="+skipShapes+" roots="+rootCount+" late="+late);
            pending.Clear();plan.Clear();target=-1;
        }else DiscardPlan();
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
