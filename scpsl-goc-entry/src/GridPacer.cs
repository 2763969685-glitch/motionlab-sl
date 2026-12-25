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
        // Batch the reliable small writes, not the camera. With a full cohort
        // service the queue at ~30 Hz even when the sim is running at 60 Hz.
        // Save the headroom at the end of each cell window. Park work on a
        // heavy HUD tick only while the queue is still within one batch.
        if(remaining>.56f && due<9 && elapsed<.111f){
            if(hud && (viewers>=12||pressure>.26f) && elapsed<.102f)return 0;
            int minimum=viewers>=20?5:3;
            if(pressure>.35f)minimum=3;
            if(due<minimum && target<total)return 0;
            if(elapsed<.029f && viewers>=20)return 0;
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
