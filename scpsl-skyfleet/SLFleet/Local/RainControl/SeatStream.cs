using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using Mirror;
using UnityEngine;

namespace RainControl;

// The sky arena and its rain share one budget. This is compiled in RainControl,
// the dependency of FleetPreview. No host-wide interest manager or owner changes.
public sealed class SeatStream
{
    // Share one frame budget across lobby, rain, flight and reconnects.
    // The caller rotates the starting seat so large rooms make progress fairly.
    private const int PerPeer=7, PerFrame=42;
    private static int stamp=-1, total;
    private static readonly Dictionary<int,int> used=new();
    // The server build exposes AddObserver internally. Use its own path so that
    // both sets, initial serialization and subsequent Destroy are paired by Mirror.
    private static readonly Action<NetworkIdentity,NetworkConnectionToClient> Show=Bind();
    private static Action<NetworkIdentity,NetworkConnectionToClient> Bind()
    {
        var method=typeof(NetworkIdentity).GetMethod("AddObserver",
            BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,
            new[]{typeof(NetworkConnectionToClient)},null)
            ?? throw new MissingMethodException("Mirror.NetworkIdentity.AddObserver");
        return (Action<NetworkIdentity,NetworkConnectionToClient>)Delegate.CreateDelegate(
            typeof(Action<NetworkIdentity,NetworkConnectionToClient>),method);
    }
    private readonly List<NetworkIdentity> ordered=new();
    private int cursor;
    private float checkAt;
    public NetworkConnectionToClient Peer {get;}
    public SeatStream(NetworkConnectionToClient peer) => Peer=peer??throw new ArgumentNullException(nameof(peer));

    public void Spawn(AdminToy toy)
    {
        var id=toy.Base.netIdentity;
        id.visible=Visibility.ForceHidden; // before Spawn, including new-client initial snapshots
        toy.Spawn();
        if(id.netId==0 || id.observers.Count!=0)
            throw new InvalidOperationException("Expected unobserved seat object");
        ordered.Add(id); // roots are always registered before their static parts
    }

    public bool Flush()
    {
        if(!Peer.isReady){cursor=0;return false;}
        // Mirror can clear the complete observer set and mark the connection
        // ready again between two pumps. Never resume with children alone.
        if(cursor>0 && ordered[0]!=null && !Peer.observing.Contains(ordered[0]))cursor=0;
        if(cursor==ordered.Count){
            if(Time.unscaledTime<checkAt)return true;
            checkAt=Time.unscaledTime+.75f;
            cursor=0; // recover a connection that went not-ready between frames
            // Reused streams (badge swaps, weather changes) must not retain
            // destroyed identities for the lifetime of the lobby.
            if(ordered.Count>128)ordered.RemoveAll(x=>x==null||x.netId==0);
        }
        if(stamp!=Time.frameCount){stamp=Time.frameCount;used.Clear();total=0;}
        used.TryGetValue(Peer.connectionId,out int sent);
        while(cursor<ordered.Count){
            var id=ordered[cursor];
            if(id!=null && id.netId!=0 && !Peer.observing.Contains(id)){
                if(sent>=PerPeer||total>=PerFrame)return false;
                Show(id,Peer);
                if(!Peer.observing.Contains(id)||id.observers.Count!=1)
                    throw new InvalidOperationException("Seat visibility mismatch");
                used[Peer.connectionId]=++sent;total++;
            }
            cursor++;
        }
        return true;
    }
}
