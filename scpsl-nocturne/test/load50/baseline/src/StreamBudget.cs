using System;
namespace Nocturne
{
    // Shared by all wearers. Credits are in nodes, not estimated UDP datagrams.
    // One call per simulation tick. Idle time and long frames cannot build a backlog.
    internal sealed class StreamBudget
    {
        public const int Batch=8;
        public const int DefaultRate=1280;
        public const int UrgentRate=7600;
        double last=-1, fraction;

        public int Take(double now, int rate)
        {
            double span=last<0?1.0/60:Math.Min(.04,Math.Max(0,now-last));
            last=now;
            double credit=span*rate+fraction;
            int groups=(int)(credit/Batch);
            fraction=credit-groups*Batch;
            return groups;
        }
        public void Reset(){last=-1;fraction=0;}
    }
}
