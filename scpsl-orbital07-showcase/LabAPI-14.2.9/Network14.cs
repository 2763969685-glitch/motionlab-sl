using LabApi.Features.Wrappers;
using Mirror;

namespace Orbital07;

// In LabAPI 1.1.7 AdminToy has no IsNetworkSpawned property.
// Test the exact network identity, so a recycled id never matches a stale toy.
internal static class Network14
{
    internal static bool Spawned(PrimitiveObjectToy toy)
    {
        var native = toy.Base;
        uint id = native.netId;
        return id != 0 && NetworkServer.spawned.TryGetValue(id, out var identity) &&
               ReferenceEquals(identity, native.netIdentity);
    }
}
