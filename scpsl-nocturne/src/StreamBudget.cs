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
        public const int MaxNodesPerTick=24;
        public const int DefaultRate=1280;
        public const int UrgentRate=7600;
        // Keep a cold grant below 600 bytes on the common primitive path.
        // Only the 48-node core is urgent. Never send accessory batches
        // against the first boot scan or the outgoing device's power cut.
        public const int BusyBatch=4;
        public const int BusyRate=5550;
        public const int HandoffRate=3410;
        public const double WaitForLift=.335;
        public const double ResumeDetails=1.90;
        public const int Crowd=36;

        // At a 1024-byte MTU, six spawns plus a pose, movement and
        // audio frequently force a second datagram. Keep the same total
        // node rate but rotate smaller grants across more connections.
        public static int BatchSize(bool busy,bool lifting,int count) =>
            busy || lifting || count>=Crowd ? BusyBatch : Batch;

        // Synchronize against the original clock, not a queue length. A late
        // frame consumes all due slots, so stalls cannot postpone a switch.
        public static double SwitchOffset(int index,int count) =>
            count<14 ? 0 : -.096 + .168*(index+.5)/count;

        // A 30 Hz server jitters around the boundary between two samples.
        // Grant up to 5 ms of leeway to the next pose, never a second sample
        // of the same slot, and skip elapsed slots after a genuine stall.
        public static bool NextPose(double elapsed,ref int previous)
        {
            int index=(int)(elapsed*30);
            if(index<=previous){
                if(elapsed*30+.15<previous+1)return false;
                index=previous+1;
            }
            previous=index;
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
