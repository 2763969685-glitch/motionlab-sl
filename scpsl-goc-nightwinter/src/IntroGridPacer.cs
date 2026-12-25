using System;

// Same scalar scheduler in the lab plugin and in the cadence regression test.
// Inputs are absolute show times, in seconds. No wall clock or Unity dependency.
internal static class GridPacer {
    internal const float Reserve=.38f;
    internal static int Budget(float time,float from,float deadline,float elapsed,
                               int total,int loaded,int viewers,float pressure=0,bool hud=false){
        if(loaded>=total || time<from)return 0;
        float remaining=deadline-time;
        if(remaining<=0)return total-loaded;
        float span=deadline-from-Reserve;
        int target=Math.Min(total,(int)(total*(time-from)/span));
        int due=target-loaded;
        if(due<=0)return 0;
        // At full occupancy take small reliable batches on each available
        // simulation step. Only coalesce when a busy frame warrants it.
        if(remaining>.56f && due<6 && elapsed<.053f){
            if(hud && viewers>=12)return 0;
            if(due<2 && target<total)return 0;
        }
        // Do not treat every 33/50 ms update as a one-off stall. A slow server
        // must send more per update to sustain the same per-second throughput.
        float tick=Math.Min(.103f,Math.Max(.016f,elapsed));
        float rate=(total-loaded)/Math.Max(.18f,remaining-Reserve);
        int cap=Math.Max(3,1+(int)Math.Ceiling(tick*rate));
        // A stall must not push the unfinished tail into the cut. Close to
        // a deadline the measured service rate overrides all optional deferrals.
        if(pressure>.35f && due<=6 && remaining>.76f && elapsed<.086f)
            cap=Math.Min(3,cap);
        return Math.Min(due,Math.Min(10,cap));
    }
}
