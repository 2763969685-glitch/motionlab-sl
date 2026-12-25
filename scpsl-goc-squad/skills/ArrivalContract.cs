using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public enum NegotiationPhase
{
    Disabled, Waiting, Assigned, Channeling,
    Agreed, Broken, Lost, Cancelled
}

public enum RaidPhase
{
    None, Recruiting, Reserved, Cinematic,
    Deploying, Active, Aborted, Finished
}

public enum RescuePhase
{
    None, Pending, Located, Escorted,
    Rescued, Killed, Lost, Abandoned
}

public enum BreachReason
{
    None, Timeout, Detained, ScpKilled,
    HumanKilled, EnvironmentalDeath, ManualBreak,
    Administrative
}

public enum BriefingVariant
{
    RescueNegotiator,
    EmergencyIntervention
}

public enum ArrivalOutcome
{
    Completed,
    Cancelled,
    SceneFailed,
    TimedOut
}

public sealed class NegotiationSnapshot
{
    public int Generation;
    public NegotiationPhase Phase;
    public BreachReason Reason;
    public Player Expert;
    public string RoomName;
    public float RemainingSeconds;
    public float ChannelProgress;
}

public sealed class RaidSnapshot
{
    public int Generation;
    public long RaidId;
    public RaidPhase Phase;
    public BreachReason Reason;
    public BriefingVariant Briefing;
    public bool ExpertAlive;
    public int SeatCount;
    public int DeployedCount;
}

public sealed class RescueSnapshot
{
    public int Generation;
    public RescuePhase Phase;
    public Player Expert;
    public string Detail;
}

public sealed class ArrivalSeatSnapshot
{
    public int SlotNumber;
    public Player Player;
    public int ReservedLife;
}

public sealed class ArrivalRequest
{
    public int Generation;
    public long RaidId;
    public BreachReason Reason;
    public BriefingVariant Briefing;
    public bool ExpertAlive;
    public ArrivalSeatSnapshot[] Seats;
    public float ControlDeadline;
    public Vector3[] ValidatedLandingPoints;
    public Func<bool> IsExpertAliveQuery;
}

public sealed class ArrivalResult
{
    public int Generation;
    public long RaidId;
    public ArrivalOutcome Outcome;
    public Player[] SurvivingPlayers;
    public string Reason;
}

public interface IGocArrival
{
    bool TryBegin(ArrivalRequest request, Action<ArrivalResult> completed);
    void RemoveSeat(long raidId, int slotNumber);
    void Cancel(long raidId);
}

public sealed partial class GocSkills
{
    static IGocArrival arrivalProvider;
    static object arrivalOwner;
    static readonly Queue<ArrivalResult> pendingArrivalResults = new Queue<ArrivalResult>(4);
    static readonly object arrivalQueueLock = new object();

    public static event Action<NegotiationSnapshot> NegotiationChanged;
    public static event Action<RaidSnapshot> RaidRequested;
    public static event Action<RaidSnapshot> RaidDeployed;
    public static event Action<RescueSnapshot> RescueResolved;

    // Zero-dependency delegate adapter preserving exact SlotNumber[] + ReservedLife[] mapping and live expertAlive query.
    sealed class DelegateArrivalAdapter : IGocArrival
    {
        readonly Func<int, long, int, int, bool, int[], int[], Player[], Vector3[], Func<bool>, Action<int, long, int, Player[], string>, bool> tryBegin;
        readonly Action<long, int> removeSeat;
        readonly Action<long> cancel;

        public DelegateArrivalAdapter(
            Func<int, long, int, int, bool, int[], int[], Player[], Vector3[], Func<bool>, Action<int, long, int, Player[], string>, bool> tryBegin,
            Action<long, int> removeSeat,
            Action<long> cancel)
        {
            this.tryBegin = tryBegin;
            this.removeSeat = removeSeat;
            this.cancel = cancel;
        }

        public bool TryBegin(ArrivalRequest request, Action<ArrivalResult> completed)
        {
            if (request == null || tryBegin == null || request.Seats == null || request.Seats.Length == 0) return false;
            int n = request.Seats.Length;
            var slotNums = new int[n];
            var reservedLives = new int[n];
            var players = new Player[n];
            for (int i = 0; i < n; i++)
            {
                slotNums[i] = request.Seats[i].SlotNumber;
                reservedLives[i] = request.Seats[i].ReservedLife;
                players[i] = request.Seats[i].Player;
            }
            return tryBegin(
                request.Generation,
                request.RaidId,
                (int)request.Reason,
                (int)request.Briefing,
                request.ExpertAlive,
                slotNums,
                reservedLives,
                players,
                request.ValidatedLandingPoints ?? Array.Empty<Vector3>(),
                request.IsExpertAliveQuery ?? (() => request.ExpertAlive),
                (gen, raidId, outcomeCode, survivors, reason) =>
                {
                    if (completed == null) return;
                    var outcome = Enum.IsDefined(typeof(ArrivalOutcome), outcomeCode)
                        ? (ArrivalOutcome)outcomeCode
                        : ArrivalOutcome.Cancelled;
                    completed(new ArrivalResult
                    {
                        Generation = gen,
                        RaidId = raidId,
                        Outcome = outcome,
                        SurvivingPlayers = survivors,
                        Reason = reason
                    });
                });
        }

        public void RemoveSeat(long raidId, int slotNumber) => removeSeat?.Invoke(raidId, slotNumber);
        public void Cancel(long raidId) => cancel?.Invoke(raidId);
    }

    public static bool HasArrivalProvider => arrivalProvider != null;

    public static bool RegisterArrival(IGocArrival provider)
    {
        if (provider == null) return false;
        if (arrivalProvider != null && !ReferenceEquals(arrivalProvider, provider)) return false;
        arrivalProvider = provider;
        arrivalOwner = provider;
        return true;
    }

    public static bool RegisterArrivalDelegates(
        object owner,
        Func<int, long, int, int, bool, int[], int[], Player[], Vector3[], Func<bool>, Action<int, long, int, Player[], string>, bool> tryBegin,
        Action<long, int> removeSeat,
        Action<long> cancel)
    {
        if (owner == null || tryBegin == null) return false;
        if (arrivalProvider != null && !ReferenceEquals(arrivalOwner, owner)) return false;
        arrivalProvider = new DelegateArrivalAdapter(tryBegin, removeSeat, cancel);
        arrivalOwner = owner;
        return true;
    }

    public static bool IsArrivalOwnerRegistered(object owner) =>
        owner != null && arrivalProvider != null && ReferenceEquals(arrivalOwner, owner);

    public static void UnregisterArrivalOwner(object owner)
    {
        if (owner == null || !ReferenceEquals(arrivalOwner, owner)) return;
        UnregisterArrival(arrivalProvider);
    }

    public static void UnregisterArrival(IGocArrival provider)
    {
        if (provider == null || !ReferenceEquals(arrivalProvider, provider)) return;
        if (live != null && live.campaign.Raid == RaidPhase.Cinematic)
        {
            long rid = live.campaign.RaidId;
            live.CancelCinematicForFallback(provider, rid);
            live.FinishCinematic(new ArrivalResult
            {
                Generation = live.campaign.Generation,
                RaidId = rid,
                Outcome = ArrivalOutcome.SceneFailed,
                SurvivingPlayers = null,
                Reason = "provider-unregistered"
            });
        }
        arrivalProvider = null;
        arrivalOwner = null;
    }

    internal static void SafeRaise<T>(Action<T> handlers, T payload)
    {
        if (handlers == null) return;
        foreach (var d in handlers.GetInvocationList())
        {
            try { ((Action<T>)d)(payload); }
            catch (Exception ex) { Log.Warn("[GocSkills] Event subscriber threw: " + ex.Message); }
        }
    }

    internal static void EnqueueArrivalResult(ArrivalResult result)
    {
        if (result == null) return;
        lock (arrivalQueueLock) pendingArrivalResults.Enqueue(result);
    }

    void DrainArrivalResults()
    {
        for (;;)
        {
            ArrivalResult next = null;
            lock (arrivalQueueLock)
            {
                if (pendingArrivalResults.Count > 0) next = pendingArrivalResults.Dequeue();
            }
            if (next == null) break;
            FinishCinematic(next);
        }
    }
}
