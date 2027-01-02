using System;
using System.Threading;
using LiteNetLib;
using Mirror.LiteNetLib4Mirror;

// The transport update loop is shared by all connected peers. Only an
// explicit, privileged "batch" invocation may borrow a longer interval.
internal sealed class BatchWindow : IDisposable
{
    internal const int MinMs=12, MaxMs=24;
    private readonly NetManager host;
    private readonly int before, requested;
    private Timer watchdog;
    private int released;
    private readonly bool changed;
    internal static int CurrentMs => LiteNetLib4MirrorCore.Host?.UpdateTime ?? -1;
    internal string Detail => $"previous={before}ms requested={requested}ms changed={changed}";

    internal static BatchWindow Acquire(int ms)
    {
        if (ms<MinMs || ms>MaxMs) throw new ArgumentOutOfRangeException(nameof(ms));
        var server=LiteNetLib4MirrorCore.Host;
        if (server==null || !server.IsRunning) throw new InvalidOperationException("Transport not running.");
        return new BatchWindow(server,ms);
    }
    private BatchWindow(NetManager server,int ms)
    {
        host=server;
        before=Volatile.Read(ref host.UpdateTime);
        requested=ms;
        if (before<1) throw new InvalidOperationException("Unsupported transport interval.");
        if (before>=ms) return;
        if (Interlocked.CompareExchange(ref host.UpdateTime,ms,before)!=before)
            throw new InvalidOperationException("Transport changed. Try again.");
        changed=true;
        try {
            // Does not touch Unity objects, even on a blocked main thread.
            watchdog=new Timer(_=>Dispose(),null,35000,Timeout.Infinite);
        } catch { Dispose(); throw; }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref released,1)!=0) return;
        // Only write back to the instance we borrowed, and leave any newer
        // value set by the host or another plugin alone.
        if (changed) Interlocked.CompareExchange(ref host.UpdateTime,before,requested);
        watchdog?.Dispose();
    }
}
