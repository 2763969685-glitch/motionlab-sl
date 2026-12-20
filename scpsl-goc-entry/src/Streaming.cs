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
        public bool disk;
    }
    readonly List<Shape> plan=new List<Shape>(320);
    readonly List<Block> pending=new List<Block>(260);
    readonly System.Text.StringBuilder counts=new System.Text.StringBuilder(16384);
    int target=-1,skipShapes,retired,listed;
    bool planning,staging;
    int LiveCount=>items.Count+pending.Count;
    void Activity(int delta){
        counts.Append(delta).Append(',').Append(LiveCount).AppendLine();
    }
    void Scenery(Vector3 p,Vector3 d,int c,Quaternion rotation,bool disk=false){
        if(planning){
            plan.Add(new Shape{position=p,scale=d,color=c,rotation=rotation,disk=disk});
            return;
        }
        if(skipShapes>0){skipShapes--;return;}
        Make(p,d,c,rotation,disk:disk);
    }
    void Prefetch(float t){
        bool plane=stage==5 && t>=7 && t<12;
        bool chart=stage==1 && t>=35.98f && t<37.15f;
        if(!plane&&!chart)return;
        if(target<0){
            target=plane?6:2;
            plan.Clear();planning=true;
            try{if(plane)Plane();else SurveyDetails();}
            finally{planning=false;}
        }
        if(chart && retired<HullCount){
            // The last 44 objects form two parented door leaves. Retire that
            // entire suffix together, children first, after the aircraft exits.
            int left=HullCount-retired;
            Retire(left<=72?left:28);
        }
        int limit=plane?132:plan.Count;
        int goal=Math.Min(limit,(int)((t-(plane?7f:35.98f))*(plane?36:235)));
        int budget=Math.Min(plane?3:7,goal-pending.Count);
        staging=true;
        try{
            while(budget-->0 && LiveCount<380){
                var s=plan[pending.Count];
                Make(s.position,s.scale,s.color,s.rotation,disk:s.disk);
            }
        }finally{staging=false;}
    }
    void BeginSet(int next){
        ClearSet();
        stage=next;
        if(target==next){
            skipShapes=pending.Count;
            foreach(var b in pending){items.Add(b);b.Flags=AdminToys.PrimitiveFlags.Visible;}
            Note("Staged scene="+next+" shapes="+skipShapes);
            pending.Clear();plan.Clear();target=-1;
        }else DiscardPlan();
    }
    void DiscardPlan(){
        int n=pending.Count;
        foreach(var b in pending)if(b!=null&&!b.IsDestroyed)b.Destroy();
        pending.Clear();
        if(n>0)Activity(-n);
        plan.Clear();skipShapes=0;target=-1;
        planning=staging=false;
    }
}
