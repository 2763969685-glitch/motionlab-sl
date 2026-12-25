using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using Mirror;
using UnityEngine;
using Human = LabApi.Features.Wrappers.Player;

public sealed partial class NightWinter
{
    delegate void AddObserverDelegate(NetworkIdentity identity, NetworkConnectionToClient connection);
    delegate void RemoveObserverDelegate(NetworkIdentity identity, NetworkConnection connection);
    delegate void RemoveFromObservingDelegate(NetworkConnectionToClient connection, NetworkIdentity identity, bool isDestroyed);

    static bool observerHooksBound;
    static bool observerHooksReady;
    static AddObserverDelegate addObserverDel;
    static RemoveObserverDelegate removeObserverDel;
    static RemoveFromObservingDelegate removeFromObservingDel;

    const string LeaseOwnerTag = "NightWinter";
    readonly List<AdminToy> ownedToys = new List<AdminToy>(2300);
    int privateSpawnCount, privateObserverAddCount, privateDetachCount;
    int frameSpawnsUsed, frameBudgetOverruns, lastSpawnFrame, prepMaxFrameSpawns, showMaxFrameSpawns;
    bool showLoopActive;
    Type registeredGocSkillsType;

    static Dictionary<uint, string> GetLeaseRegistry()
    {
        if (AppDomain.CurrentDomain.GetData("GocCinema.LeaseRegistry") is Dictionary<uint, string> existing)
            return existing;
        var created = new Dictionary<uint, string>(64);
        AppDomain.CurrentDomain.SetData("GocCinema.LeaseRegistry", created);
        return created;
    }

    internal static bool TryAcquirePlayerLease(uint hubNetId)
    {
        if (hubNetId == 0) return false;
        var reg = GetLeaseRegistry();
        lock (reg)
        {
            if (reg.TryGetValue(hubNetId, out string owner) && owner != LeaseOwnerTag) return false;
            reg[hubNetId] = LeaseOwnerTag;
            return true;
        }
    }

    internal static void ReleasePlayerLease(uint hubNetId)
    {
        if (hubNetId == 0) return;
        var reg = GetLeaseRegistry();
        lock (reg)
        {
            if (reg.TryGetValue(hubNetId, out string owner) && owner == LeaseOwnerTag)
                reg.Remove(hubNetId);
        }
    }

    internal static void ReleaseAllOwnLeases()
    {
        var reg = GetLeaseRegistry();
        lock (reg)
        {
            var drop = new List<uint>();
            foreach (var kv in reg) if (kv.Value == LeaseOwnerTag) drop.Add(kv.Key);
            for (int i = 0; i < drop.Count; i++) reg.Remove(drop[i]);
        }
    }

    static void EnsureObserverHooks()
    {
        if (observerHooksBound) return;
        observerHooksBound = true;
        try
        {
            var mAdd = typeof(NetworkIdentity).GetMethod(
                "AddObserver",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(NetworkConnectionToClient) },
                null);
            // Use exact Mirror signature NetworkConnection (fallback to NetworkConnectionToClient if changed).
            var mRem = typeof(NetworkIdentity).GetMethod(
                "RemoveObserver",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(NetworkConnection) },
                null) ?? typeof(NetworkIdentity).GetMethod(
                "RemoveObserver",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(NetworkConnectionToClient) },
                null);
            var mRemObs = typeof(NetworkConnectionToClient).GetMethod(
                "RemoveFromObserving",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(NetworkIdentity), typeof(bool) },
                null);

            if (mAdd != null && mRem != null && mRemObs != null)
            {
                addObserverDel = (AddObserverDelegate)mAdd.CreateDelegate(typeof(AddObserverDelegate));
                if (mRem.GetParameters()[0].ParameterType == typeof(NetworkConnection))
                    removeObserverDel = (RemoveObserverDelegate)mRem.CreateDelegate(typeof(RemoveObserverDelegate));
                else
                {
                    var typed = (Action<NetworkIdentity, NetworkConnectionToClient>)mRem.CreateDelegate(typeof(Action<NetworkIdentity, NetworkConnectionToClient>));
                    removeObserverDel = (id, c) => { if (c is NetworkConnectionToClient nc) typed(id, nc); };
                }
                removeFromObservingDel = (RemoveFromObservingDelegate)mRemObs.CreateDelegate(typeof(RemoveFromObservingDelegate));
                observerHooksReady = true;
            }
        }
        catch
        {
            observerHooksReady = false;
        }
    }

    internal bool UsePrivatePublishing => Config != null && Config.PrivateObjects;

    internal bool CanStartPrivateSession(out string reason)
    {
        if (!UsePrivatePublishing) { reason = null; return true; }
        EnsureObserverHooks();
        if (!observerHooksReady)
        {
            if (Config.StrictIsolationFailClosed)
            {
                reason = "Mirror private observer hooks unavailable (fail-closed)";
                return false;
            }
            Note("WARN Mirror private observer hooks unavailable; falling back to public spawn.");
        }
        reason = null;
        return true;
    }

    internal void SpawnForAudience(AdminToy toy)
    {
        if (toy == null || toy.Base == null) throw new Exception("Null scene item");
        var id = toy.Base.netIdentity;
        if (id == null) throw new Exception("Missing NetworkIdentity");

        bool priv = UsePrivatePublishing && observerHooksReady;
        if (priv) id.visible = Mirror.Visibility.ForceHidden;

        toy.Spawn();
        if (id.netId == 0) throw new Exception("Unregistered scene item");

        ownedToys.Add(toy);
        int fc = Time.frameCount;
        if (fc != lastSpawnFrame)
        {
            lastSpawnFrame = fc;
            frameSpawnsUsed = 0;
        }
        frameSpawnsUsed++;
        if (showLoopActive)
        {
            if (frameSpawnsUsed > showMaxFrameSpawns) showMaxFrameSpawns = frameSpawnsUsed;
            if (frameSpawnsUsed > 6) frameBudgetOverruns++;
        }
        else
        {
            if (frameSpawnsUsed > prepMaxFrameSpawns) prepMaxFrameSpawns = frameSpawnsUsed;
        }
        if (priv)
        {
            privateSpawnCount++;
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                if (s.left || s.released) continue;
                var conn = s.connection ?? s.player?.ConnectionToClient;
                if (conn == null || !conn.isReady) continue;
                if (!id.observers.ContainsKey(conn.connectionId))
                {
                    addObserverDel(id, conn);
                    privateObserverAddCount++;
                }
            }
        }
    }

    internal void DetachViewerFromOwnedToys(NetworkConnectionToClient conn)
    {
        if (conn == null || !observerHooksReady || !UsePrivatePublishing) return;
        for (int i = ownedToys.Count - 1; i >= 0; i--)
        {
            var toy = ownedToys[i];
            if (toy == null || toy.IsDestroyed || toy.Base == null) continue;
            var id = toy.Base.netIdentity;
            if (id == null || id.netId == 0) continue;
            if (!id.observers.ContainsKey(conn.connectionId)) continue;
            try
            {
                if (conn.isReady) removeFromObservingDel(conn, id, false);
                else conn.observing?.Remove(id);
                removeObserverDel(id, conn);
                privateDetachCount++;
            }
            catch { }
        }
    }

    internal void ClearOwnedToysRegistry() => ownedToys.Clear();

    static bool HasActiveLiveInstance(Type t)
    {
        if (t == null) return false;
        var liveProp = t.GetProperty("LiveInstance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (liveProp == null) return false;
        try { return liveProp.GetValue(null) != null; } catch { return false; }
    }

    static Type FindActiveGocSkillsType()
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType("GocSkills", false);
            if (t == null) continue;
            if (HasActiveLiveInstance(t)) return t;
        }
        return null;
    }

    // Queries active GocSkills live registration state so hot-reloading GocSkills automatically re-registers NightWinter.
    bool IsBridgeRegistered()
    {
        try
        {
            var gocType = registeredGocSkillsType;
            if (gocType == null || !HasActiveLiveInstance(gocType))
            {
                registeredGocSkillsType = null;
                gocType = FindActiveGocSkillsType();
            }
            if (gocType == null) return false;
            var chk = gocType.GetMethod("IsArrivalOwnerRegistered", BindingFlags.Public | BindingFlags.Static);
            bool ok = chk != null && (bool)chk.Invoke(null, new object[] { this });
            if (ok) registeredGocSkillsType = gocType;
            return ok;
        }
        catch { }
        return false;
    }

    void TryRegisterWithGocSkills()
    {
        if (Config == null || !Config.RegisterWithGocSkills || evidence.IsLab) return;
        if (IsBridgeRegistered()) return;
        try
        {
            var gocType = FindActiveGocSkillsType();
            if (gocType == null) return;
            var reg = gocType.GetMethod("RegisterArrivalDelegates", BindingFlags.Public | BindingFlags.Static);
            if (reg == null) return;

            Func<int, long, int, int, bool, int[], int[], Human[], Vector3[], Func<bool>, Action<int, long, int, Human[], string>, bool> onBegin = OnGocRaidBegin;
            Action<long, int> onRemove = OnGocRaidRemoveSeat;
            Action<long> onCancel = OnGocRaidCancel;

            bool ok = (bool)reg.Invoke(null, new object[] { this, onBegin, onRemove, onCancel });
            if (ok)
            {
                registeredGocSkillsType = gocType;
                Note("Registered with GocSkills 5.0.0 IGocArrival bridge.");
            }
        }
        catch (Exception ex)
        {
            Note("GocSkills bridge registration skipped: " + ex.Message);
        }
    }

    void TryUnregisterFromGocSkills()
    {
        try
        {
            var targets = new List<Type>(2);
            if (registeredGocSkillsType != null) targets.Add(registeredGocSkillsType);
            var activeType = FindActiveGocSkillsType();
            if (activeType != null && !targets.Contains(activeType)) targets.Add(activeType);
            for (int i = 0; i < targets.Count; i++)
            {
                var unreg = targets[i].GetMethod("UnregisterArrivalOwner", BindingFlags.Public | BindingFlags.Static);
                if (unreg != null) unreg.Invoke(null, new object[] { this });
            }
        }
        catch { }
        finally { registeredGocSkillsType = null; }
    }
}
