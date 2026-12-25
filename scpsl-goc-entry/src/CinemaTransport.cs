using LiteNetLib;
using Mirror.LiteNetLib4Mirror;
using UnityEngine;

public sealed partial class GocLive
{
    // Guarded host-level batching for isolated full-audience screenings only.
    // Strictly bypassed whenever any non-audience player is connected or AllowGlobalTransportPacing=false in Production.
    // Dynamically wakes LiteNetLib on every camera/HUD/scene/prefetch tick so 6/30/60 Hz transitions keep exact fidelity.
    const int CinemaIntervalMs = 40;
    bool flushDue;
    int pulses;
    NetManager pacedHost;
    int priorInterval;
    float since;

    bool OwnsRoom(NetManager host)
    {
        if (!evidence.IsLab && (Config == null || !Config.AllowGlobalTransportPacing)) return false;
        var peers = LiteNetLib4MirrorServer.Peers;
        if (host == null || !ReferenceEquals(host, LiteNetLib4MirrorCore.Host)
            || peers == null || audience.Count == 0 || peers.Count != audience.Count
            || host.ConnectedPeersCount != audience.Count || seats.Count != audience.Count) return false;
        foreach (var s in seats)
        {
            var p = s.player;
            if (!s.armed || s.left || s.released || p == null || !p.IsReady || p.Role != s.stagedRole ||
                p.Connection == null || !peers.ContainsKey(p.Connection.connectionId)) return false;
        }
        return true;
    }

    void StartPacing()
    {
        var host = LiteNetLib4MirrorCore.Host;
        if (!OwnsRoom(host))
        {
            Note("PACE bypass mixed audience");
            return;
        }
        priorInterval = host.UpdateTime;
        if (priorInterval <= 0 || priorInterval >= CinemaIntervalMs)
        {
            Note($"PACE bypass current={priorInterval}");
            return;
        }
        since = Time.realtimeSinceStartup;
        pulses = 0; flushDue = false;
        pacedHost = host;
        host.UpdateTime = CinemaIntervalMs;
        Note($"PACE start old={priorInterval} ms={host.UpdateTime} peers={audience.Count}");
    }

    void CheckPacing(bool half)
    {
        var host = pacedHost;
        if (host == null) return;
        float limit = half ? 115f : 58f;
        if (!OwnsRoom(host) || host.UpdateTime != CinemaIntervalMs || Time.realtimeSinceStartup - since > limit)
            EndPacing("guard");
        if (pacedHost != null && flushDue)
        {
            flushDue = false;
            host.TriggerUpdate();
            pulses++;
        }
    }

    void EndPacing(string why)
    {
        var host = pacedHost;
        if (host == null) return;
        pacedHost = null;
        flushDue = false;
        if (host.UpdateTime == CinemaIntervalMs)
        {
            host.UpdateTime = priorInterval;
            if (ReferenceEquals(host, LiteNetLib4MirrorCore.Host)) host.TriggerUpdate();
        }
        Note($"PACE stop reason={why} ms={host.UpdateTime} duration={Time.realtimeSinceStartup - since:F3} pulses={pulses}");
    }
}
