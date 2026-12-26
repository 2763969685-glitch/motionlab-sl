using System;

namespace Nocturne
{
    internal enum Phase { Stowed, Lowering, Active, Raising, Afterglow }

    // All transition boundaries are absolute. A server hitch skips stale frames
    // but never skips a power-off or earns extra run time.
    internal sealed class Cycle
    {
        public const double Contact = .80, LowerTime = Contact+.82, Cut = .16, RaiseTime = 1.05, EndTime = RaiseTime+1.06;
        public const double Reserve = .10;
        readonly double life, recharge;
        double start, change;
        public double Cell { get; private set; } = 1;
        public Phase Mode { get; private set; } = Phase.Stowed;
        public bool Empty { get; private set; }
        public double Elapsed(double now) => Math.Max(0, now - start);
        public bool Powered(double now) => (Mode == Phase.Lowering && Elapsed(now) >= Contact) ||
            Mode == Phase.Active || (Mode == Phase.Raising && !Empty && Elapsed(now) < Cut);
        public int Percent => (int)Math.Ceiling(100 * Cell - 1e-7);
        public Cycle(double seconds, double rechargeSeconds)
        {
            life = seconds;
            recharge = rechargeSeconds;
        }
        public void Advance(double now)
        {
            if (Mode == Phase.Lowering && Elapsed(now) >= LowerTime) Mode = Phase.Active;
            if (Mode == Phase.Active || Mode == Phase.Lowering) {
                Cell = Math.Max(0, Cell - Math.Max(0, now - change) / life);
                change = Math.Max(change, now);
                if (Cell <= 1e-8) {
                    Cell = 0;
                    Empty = true;
                    Mode = Phase.Raising;
                    start = now;
                    change = now + EndTime;
                }
            }
            if (Mode == Phase.Raising && Elapsed(now) >= RaiseTime) Mode = Phase.Afterglow;
            if (Mode == Phase.Afterglow && Elapsed(now) >= EndTime) Mode = Phase.Stowed;
            if (Mode == Phase.Stowed) {
                Cell = Math.Min(1, Cell + Math.Max(0, now - change) / recharge);
                change = Math.Max(now, change);
            }
        }
        public bool Toggle(double now)
        {
            Advance(now);
            if (Mode == Phase.Stowed && Cell + 1e-8 >= Reserve) {
                Mode = Phase.Lowering;
                Empty = false;
                start = now;
                change = now + Contact;
                return true;
            }
            if (Mode != Phase.Active) return false;
            Mode = Phase.Raising;
            start = now;
            change = now + EndTime;
            return true;
        }
    }
}
