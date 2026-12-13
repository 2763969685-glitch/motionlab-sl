namespace Mirror;

internal static class NetworkServer
{
    internal static readonly Dictionary<uint,object> spawned = new();
}

public sealed class MockToy
{
    public uint netId;
    public readonly object netIdentity = new();

    public void Add(uint id)
    {
        netId = id;
        NetworkServer.spawned.Add(netId, netIdentity);
    }

    public void Remove() => NetworkServer.spawned.Remove(netId);
}
