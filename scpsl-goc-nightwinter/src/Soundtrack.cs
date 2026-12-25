using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;
using VoiceChat.Networking;
using Human = LabApi.Features.Wrappers.Player;

public sealed partial class NightWinter
{
    const int FrameBytes = 25;
    const int ControlFrame = (int)((Briefing.AccessDuration + Briefing.Duration + End) * 100 + .5f);
    const int IntroLength = 5850, FullLength = 15305;
    SpeakerToy speaker;
    int musicGeneration;

    void StopScore()
    {
        ++musicGeneration;
        codaMode = false;
        if (speaker != null && !speaker.IsDestroyed) speaker.Destroy();
        speaker = null;
    }

    void PrepareScore()
    {
        StopScore();
        var used = new HashSet<byte>(SpeakerToy.List.Select(x => x.ControllerId));
        int id = 1;
        while (id <= 255 && used.Contains((byte)id)) id++;
        if (id > 255) throw new InvalidOperationException("No free sound channel");
        speaker = SpeakerToy.Create(P(-48, 357, 0), null, false);
        speaker.ControllerId = (byte)id;
        speaker.IsSpatial = false; speaker.Volume = 1f;
        speaker.MaxDistance = 512f; speaker.MinDistance = 256f;
        speaker.MovementSmoothing = 0;
        SpawnForAudience(speaker);
    }

    IEnumerator<float> StreamScore(float origin, int token)
    {
        int next = 0, skipped = 0, sends = 0, after = 0;
        const int reserve = 6;
        bool coda = false, completedClean = false; int lastBatch = int.MinValue, groups = 0, worstStart = 0, maxBatch = 0;
        float prevSend = 0, longest = 0;
        var packet = new byte[FrameBytes];
        try
        {
            using (var track = typeof(NightWinter).Assembly.GetManifestResourceStream("Winter.opusframes"))
            {
                if (track == null) { Note("SCORE skipped: public silent build (no bundled audio)"); yield break; }
                if (track.Length != FrameBytes * IntroLength && track.Length != FrameBytes * FullLength)
                    throw new InvalidDataException("Invalid Night Winter track");
                int frameCount = (int)(track.Length / FrameBytes);
                Note($"SCORE frames={frameCount} handoff={ControlFrame}");
                while (active && token == musicGeneration && speaker != null && next < frameCount)
                {
                    if (activeAudioListeners.Count == 0)
                    {
                        Note("MUSIC stopped: no remaining listeners");
                        break;
                    }
                    float elapsed = Time.realtimeSinceStartup - origin;
                    if (elapsed < .012f) { yield return Timing.WaitForOneFrame; continue; }
                    int batch = Mathf.FloorToInt(elapsed * 15f);
                    if (batch == lastBatch && next < frameCount - 8 && elapsed - .01f * (next - reserve) < .081f) { yield return Timing.WaitForOneFrame; continue; }
                    lastBatch = batch;
                    int due = Math.Min(frameCount, Mathf.FloorToInt((elapsed - .012f) * 100) + 1 + reserve);
                    if (!coda && elapsed >= Briefing.AccessDuration + Briefing.Duration + End)
                    {
                        coda = true; Note("MUSIC free-play frame=" + next);
                    }
                    due = Math.Min(next + 8, due);
                    if (next < due)
                    {
                        if (groups > 0 && elapsed - prevSend > longest) { longest = elapsed - prevSend; worstStart = next; }
                        prevSend = elapsed; groups++; maxBatch = Math.Max(maxBatch, due - next);
                    }
                    while (next < due)
                    {
                        if (track.Read(packet, 0, FrameBytes) != FrameBytes) throw new EndOfStreamException();
                        var msg = new AudioMessage(speaker.ControllerId, packet, FrameBytes);
                        for (int i = activeAudioListeners.Count - 1; i >= 0; i--)
                        {
                            var p = activeAudioListeners[i];
                            var conn = p?.ConnectionToClient;
                            if (p == null || p.IsDestroyed || !p.IsReady || conn == null || !conn.isReady)
                            {
                                activeAudioListeners.RemoveAt(i);
                                continue;
                            }
                            conn.Send(msg, Mirror.Channels.Unreliable);
                            sends++;
                            if (next >= ControlFrame) after++;
                        }
                        next++;
                    }
                    yield return Timing.WaitForOneFrame;
                }
            }
            if (token != musicGeneration) yield break;
            yield return Timing.WaitForSeconds(.28f);
            if (token != musicGeneration) yield break;
            completedClean = true;
        }
        finally
        {
            if (token == musicGeneration)
            {
                StopScore();
                if (!busy) { activeAudioListeners.Clear(); codaHandoverAllowed.Clear(); ClearOwnedToysRegistry(); }
            }
        }
        if (completedClean)
        {
            Note($"AUDIO intervals={groups} largest={maxBatch} gapMs={1000f * longest:F2} atFrame={worstStart}");
            Note($"MUSIC complete frames={next} skipped={skipped} deliveries={sends} freePlay={after}");
            evidence.WriteTicks("music-ended");
        }
    }
}
