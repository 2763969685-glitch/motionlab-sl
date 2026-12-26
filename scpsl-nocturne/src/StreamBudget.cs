using System;
namespace Nocturne
{
    // Shared by all wearers. Credits are in nodes, not estimated UDP datagrams.
    // One call per simulation tick. Idle time and long frames cannot build a backlog.
    internal sealed class StreamBudget
    {
        // Six common spawns leave room for the game's own update in a
        // small datagram. Both the 48-node core and 204-node rig divide evenly.
        public const int Batch=6;
        public const int MaxPerPlayer=24/Batch;
        public const int DefaultRate=1280;
        public const int UrgentRate=7600;
        // Up to 50 first-time users, each with the original 48-node core.
        // Keep space for Opus and player state alongside each five-node grant.
        public const int BusyBatch=5;
        public const int BusyRate=6000;
        public const double FinishCore=.422;
        public const double ResumeDetails=1.90;
        public const int Crowd=36;
        public const int SwitchLimit=13;
        // Native night vision is replicated to other players too. Let a
        // late tick drain the queue instead of holding any effect indefinitely.
        public static bool ClaimSwitch(ref int used,double elapsed,double edge)
        {
            if(used>=SwitchLimit && elapsed<edge+.061)return false;
            used++;
            return true;
        }
        double last=-1, fraction;

        public int Take(double now, int rate, int batch=Batch)
        {
            double span=last<0?1.0/60:Math.Min(.04,Math.Max(0,now-last));
            last=now;
            double credit=span*rate+fraction;
            int groups=(int)((credit+1e-9)/batch);
            fraction=Math.Max(0,credit-groups*batch);
            return groups;
        }
        public void Reset(){last=-1;fraction=0;}

        // Stagger only the native switch and HUD. Never change the lens
        // trajectory, audio clock or number of scan steps.
        public static double Slot(int index,int count) =>
            count<12 ? 0 : ((index*7)%11 - 5)/5.0;
    }
}
