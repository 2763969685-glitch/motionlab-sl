using System;
using System.Collections.Generic;
using System.Globalization;

// Deterministic scheduling test only. This does not emulate a network or
// rendering. The six cockpit carriers consume slots in the same queue.
public static class GridCadence {
    public static string[] Exercise(int stage,int[] sizes,float from,float cut){
        var lines=new List<string>();
        int total=0;
        foreach(int n in sizes)total+=n;
        foreach(int viewers in new[]{1,40})
        foreach(int hz in new[]{60,45,30,24,20,15,12,10})
        foreach(int pressure in new[]{0,1})
        foreach(int stall in new[]{0,125}){
            int loaded=0,group=0,inCell=0,high=0;
            bool needRoot=stage==0||stage==2;
            float previous=from;
            int steps=0,carriers=0;
            double next=Math.Ceiling(from*hz)/hz;
            double hitch=from+.64;
            for(;next<cut;next+=1.0/hz){
                if(stall>0 && next>=hitch){
                    hitch+=.83;
                    next+=stall*.001;
                    if(next>=cut)break;
                }
                float time=(float)next;
                if(time>=cut)break;
                int budget=GridPacer.Budget(time,from,cut,time-previous,total,loaded,viewers,pressure*.86f,pressure>0 && (int)(time*hz)%3==0);
                if(budget==0)continue;
                if(budget<0||budget>10)throw new Exception("Batch out of range");
                previous=time;
                steps++;high=Math.Max(budget,high);
                while(budget-->0 && loaded<total){
                    if(needRoot){carriers++;needRoot=false;continue;}
                    loaded++;inCell++;
                    if(inCell==sizes[group]){
                        group++;inCell=0;needRoot=stage==0;
                    }
                }
            }
            if(loaded!=total || group!=sizes.Length || carriers!=(stage==0?6:stage==2?1:0))
                throw new Exception($"stage {stage}, {hz} Hz, delay {stall} ms, backlog {total-loaded}");
            lines.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}",
                stage,viewers,hz,stall,pressure,total,loaded,carriers,steps,high,(int)Math.Round(1000*(cut-previous))));
        }
        return lines.ToArray();
    }
}
