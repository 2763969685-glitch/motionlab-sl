using System;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using Block = LabApi.Features.Wrappers.PrimitiveObjectToy;

public sealed partial class NightWinter
{
    readonly Queue<AdminToy> staticQueue = new Queue<AdminToy>(1650);
    readonly int[] lastSent = new int[16];
    int shipped, initialLoad, flightLoad, podLoad, arrivalFrame, tick30, slowUntil, slowTicks, simulatedTicks;
    int nearWrites, backgroundWrites, skips, maxBatch, lastNear, flightReady, podReady;
    bool simulateLoad;
    Vector3 gridEye, gridAxis;
    bool pressure;
    int required, served, frontMask, liveMask, skippedMask, backgroundMask;
    int frameGap;
    const int MaxBatch = 8;

    void InitGrid()
    {
        staticQueue.Clear();
        shipped = initialLoad = flightLoad = slowUntil = slowTicks = simulatedTicks = 0;
        cellTotal = 0; required = served = nearWrites = backgroundWrites = skips = maxBatch = 0;
        flightReady = podReady = lastNear = arrivalFrame = -1;
        for (int i = 0; i < lastSent.Length; i++) lastSent[i] = -100;
        simulateLoad = evidence.HasPressureFlag();
    }

    void SpawnOne(AdminToy x)
    {
        SpawnForAudience(x);
        shipped++;
    }

    void FlushStatic(int n)
    {
        int count = Math.Min(staticQueue.Count, Math.Min(n, MaxBatch));
        for (int i = 0; i < count; i++) SpawnOne(staticQueue.Dequeue());
        maxBatch = Math.Max(count, maxBatch);
    }

    void GridFrame(int showTick, float t, Vector3 eye, Quaternion facing)
    {
        gridEye = eye; gridAxis = facing * Vector3.forward;
        tick30 = showTick - (int)(Briefing.Pursuit * 30);
        if (t < 0) return;
        frontMask = liveMask = skippedMask = backgroundMask = 0;
        frameGap = arrivalFrame < 0 ? 1 : tick30 - arrivalFrame;
        if (frameGap > 1) slowUntil = tick30 + 15;
        arrivalFrame = tick30;
        float action = t < Pass ? t : t - Briefing.Duration + Briefing.Pursuit;
        bool pulse = simulateLoad && ((t > 1 && t < 3) || (t > 7.25f && t < 9.85f) || (t > 16 && t < 18) || (action > 10 && action < 13.4f) || (action > 15 && action < 19.7f));
        if (pulse) simulatedTicks++;
        pressure = pulse || tick30 < slowUntil;
        if (pressure) slowTicks++;
        int goal;
        const float untilTail = Briefing.Resume - Briefing.Pursuit;
        if (t < 5.22f)
        {
            goal = initialLoad + Mathf.CeilToInt((flightLoad - initialLoad) * Mathf.Clamp01(t / 4.87f));
        }
        else if (t < untilTail)
        {
            float a = .375f * Mathf.Clamp01((t - 5.35f) / 4.20f)
                    + .0625f * Mathf.Clamp01((t - 12.41f) / 1.62f)
                    + .5625f * Mathf.Clamp01((t - 17.55f) / (untilTail - 18.14f));
            goal = flightLoad + Mathf.CeilToInt((podLoad - flightLoad) * Mathf.Min(a, 1));
        }
        else
        {
            goal = podLoad + Mathf.CeilToInt((created - podLoad) * Mathf.Clamp01((t - untilTail) / 3.66f));
        }
        int due = goal - shipped;
        bool guard = (t > 4.36f && t < 5.40f) || t > untilTail - 1.13f;
        if (due > 0 && (!pressure || guard || due >= 3 || (tick30 % 3) == 0))
            FlushStatic(Math.Min(pressure && !guard ? 4 : MaxBatch, due));
        if (flightReady < 0 && shipped >= flightLoad) flightReady = tick30;
        if (podReady < 0 && shipped >= podLoad) podReady = tick30;
        if ((t > 5.24f && shipped < flightLoad) || (t > untilTail - .20f && shipped < podLoad) || (t > untilTail + 4.06f && staticQueue.Count != 0))
            throw new Exception("Missed model streaming deadline");
    }

    bool RefreshCell(int slot, Vector3 centre, float radius, bool force = false)
    {
        var delta = centre - gridEye;
        float depth = Vector3.Dot(delta, gridAxis);
        float sq = delta.sqrMagnitude;
        int bit = 1 << slot;
        bool near = depth >= -radius - 3 && depth < radius + 34 && sq < (radius + 41) * (radius + 41);
        bool outside = depth < -radius - 4 || sq > 110 * 110;
        int age = tick30 - lastSent[slot];
        if (near || force)
        {
            frontMask |= bit; required++;
        }
        else
        {
            int interval = outside ? (pressure ? 12 : 8) : (pressure ? 5 : 3);
            if (age < interval && (tick30 + slot) % interval != 0)
            {
                skips++; skippedMask |= bit; return false;
            }
            backgroundMask |= bit;
        }
        if (near || force) { nearWrites++; served++; liveMask |= bit; }
        else backgroundWrites++;
        lastSent[slot] = tick30;
        return true;
    }

    Block Cell(Vector3 p)
    {
        var b = Make(p, Vector3.one, navy, moving: true, pivot: true);
        b.MovementSmoothing = 0; b.SyncInterval = .021f;
        return b;
    }

    void GridReport()
    {
        SaveCells();
        Note($"PRIORITY required={required} delivered={served} deferred={skips}");
        Note($"GRID shipped={shipped} opening={initialLoad} flight={flightLoad} pod={podLoad} pending={staticQueue.Count} batch={maxBatch} aircraftTick={flightReady} podTick={podReady} immediate={nearWrites} background={backgroundWrites} skipped={skips} pressuredTicks={slowTicks} simulatedTicks={simulatedTicks}");
    }

    struct Sample
    {
        public float t;
        public int shot, line, live, sent, near, far, held, hot, requested, sentMask, heldMask, farMask, gap;
        public Vector3 angles;
        public Vector3 eye, shell, jet, forward;
    }
    readonly Sample[] samples = new Sample[712];
    struct Slice { public float at; public int frame, model, hot, front, sent, skip, far, pass; }
    readonly Slice[] slices = new Slice[1060];
    int cellTotal;

    void RecordCells(float time, bool interlude)
    {
        if (cellTotal < slices.Length)
            slices[cellTotal++] = new Slice { at = time, frame = tick30, model = shipped, hot = pressure ? 1 : 0, front = frontMask, sent = liveMask, skip = skippedMask, far = backgroundMask, pass = interlude ? 1 : 0 };
    }

    void SaveCells()
    {
        if (!evidence.IsLab) return;
        var s = new System.Text.StringBuilder(60000);
        s.AppendLine("at,tick,spawned,pressure,required,served,skipped,background,insert");
        for (int i = 0; i < cellTotal; i++)
        {
            var b = slices[i];
            s.AppendLine(FormattableString.Invariant($"{b.at:F4},{b.frame},{b.model},{b.hot},{b.front},{b.sent},{b.skip},{b.far},{b.pass}"));
        }
        evidence.WriteText("cells.csv", s.ToString());
    }

    void SaveSamples(int count)
    {
        if (!evidence.IsLab) return;
        var trace = new System.Text.StringBuilder(count * 159 + 250);
        trace.AppendLine("t,shot,caption,live,x,y,z,podX,podY,podZ,track,jetX,jetY,jetZ,lookX,lookY,lookZ,altitude,spawned,nearWrites,farWrites,skips,pressure,requiredMask,deliveredMask,heldMask,farMask,deltaTicks,pitch,yaw,bank");
        for (int i = 0; i < count; i++)
        {
            var r = samples[i]; float t = r.t;
            trace.AppendLine(FormattableString.Invariant($"{t:F4},{r.shot},{r.line},{r.live},{V(r.eye)},{V(r.shell)},{Road(Mathf.Min(t, Fall)):F4},{V(r.jet)},{V(r.forward)},{PodHeight(t):F3},{r.sent},{r.near},{r.far},{r.held},{r.hot},{r.requested},{r.sentMask},{r.heldMask},{r.farMask},{r.gap},{V(r.angles)}"));
        }
        evidence.WriteText("timeline.csv", trace.ToString());
    }
}
