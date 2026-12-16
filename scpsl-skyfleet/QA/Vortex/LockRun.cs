using System;
using SkyDuel;
using System.Globalization;

// Replay a fixed initial approach with a camera that follows the visible mark.
// No pilot presses anything. Count only the first pass up to minimum range.
internal static class LockRun {
    static void Main() {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.WriteLine("weather,scenario,first_visible,first_aligned,full,closest,max_charge,shots");
        foreach (bool rain in new[]{false,true}) foreach(int delay in new[]{0,6,12,18}){
            var g=new WingGame(2){Rain=rain};
            var p=g.Jets[0];var q=g.Jets[1];
            p.P=new V(-18,0,-192);q.P=new V(18,0,192);
            int start=-1,aligned=-1,full=-1;
            double best=0,near=1000;
            var inputs=new[]{new Aim(0,0),new Aim(180,0)};
            while(g.Frame<180){
                var delta=q.P-p.P;
                if(delta.Length<14 || delta.Length>near)break;
                near=delta.Length;
                if(start<0&&(!rain||Recon.Nearby(delta)))start=g.Frame;
                if(start>=0&&g.Frame>=start+delay)inputs[0]=delta.Bearing;
                g.Tick(inputs);
                if(aligned<0&&p.Tracking)aligned=g.Frame;
                if(full<0&&p.Charged)full=g.Frame;
                best=Math.Max(best,p.Progress);
            }
            Console.WriteLine($"{(rain?"rain":"day")},{delay},{start},{aligned},{full},{g.Frame},{best:F4},{p.Shots}");
            if(p.Shots!=0)throw new Exception("manual action required");
        }
    }
}
