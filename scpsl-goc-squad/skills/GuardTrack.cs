using System;
using System.IO;
using System.Collections.Generic;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;
using VoiceChat.Networking;
using Log = LabApi.Features.Console.Logger;

public sealed partial class GocSkills
{
    const int HoldSeconds = 90;
    const int FrameBytes = 60, Frames = HoldSeconds * 100;
    public static event Action DaylightVictory;
    public static bool DaylightWon => live?.won == true;
    public static int MusicFrames => live?.frame ?? 0;
    bool won, awaitingDetonation;
    float detonationDeadline;
    int frame;
    byte[] opus;
    readonly byte[] packet = new byte[FrameBytes];
    SpeakerToy audio;
    CoroutineHandle playback;

    void LoadTrack()
    {
        using (var file = typeof(GocSkills).Assembly.GetManifestResourceStream("Daylight.opuspack"))
        {
            // The public distribution does not embed a soundtrack.
            if (file == null) { opus = null; return; }
            if (file.Length != Frames * FrameBytes)
                throw new InvalidDataException("Expected 9000 Daylight frames");
            using (var reader = new BinaryReader(file)) opus = reader.ReadBytes(Frames * FrameBytes);
        }
    }

    void PrepareSound()
    {
        if (opus == null || (audio != null && !audio.IsDestroyed)) return;
        int channel = 250;
        while (channel > 0)
        {
            bool busy = false;
            foreach (var speaker in SpeakerToy.List)
                if (!speaker.IsDestroyed && speaker.ControllerId == channel) { busy = true; break; }
            if (!busy) break;
            channel--;
        }
        if (channel == 0) { Log.Warn("Daylight: no speaker channel"); return; }
        audio = SpeakerToy.Create(Vector3.zero, null, false);
        audio.ControllerId = (byte)channel;
        audio.IsSpatial = false;
        // SL culls even non-spatial SpeakerToy voices by distance to the camera.
        audio.MaxDistance = 4096f;
        audio.MinDistance = 1024f;
        audio.Volume = .74f;
        audio.Spawn();
    }

    void StopSound()
    {
        Timing.KillCoroutines(playback);
        if (audio != null && !audio.IsDestroyed) audio.Destroy();
        audio = null;
    }

    // Same audio clock as the server's independent hold timer. One encoded frame
    // is reused for the squad. Mirror serializes the payload on Send.
    IEnumerator<float> StreamMusic(Member s)
    {
        float origin = s.SpecialUntil - HoldSeconds;
        while (live == this && s.SpecialUntil > 0 && audio != null && !audio.IsDestroyed && frame < Frames)
        {
            int due = Mathf.Min(Frames, Mathf.FloorToInt((Now - origin) * 100f) + 1);
            if (due - frame > 10) frame = due - 10;
            while (frame < due)
            {
                Buffer.BlockCopy(opus, frame * FrameBytes, packet, 0, FrameBytes);
                var msg = new AudioMessage(audio.ControllerId, packet, FrameBytes);
                for (int i = 1; i <= 4; i++)
                {
                    var mate = slots[i];
                    if (mate != null && mate.Valid && !mate.Owner.IsNpc && !mate.Owner.IsDummy &&
                        mate.Owner.Connection != null) mate.Owner.Connection.Send(msg, 0);
                }
                frame++;
            }
            yield return Timing.WaitForOneFrame;
        }
    }

    void CompleteHold()
    {
        StopSound();
        awaitingDetonation = true;
        detonationDeadline = Now + 2f;
        // Request immediate native resolution once. Never start a second countdown.
        Warhead.Detonate();
    }

    void ConfirmDetonation(WarheadDetonatedEventArgs e)
    {
        if (!awaitingDetonation || won || failed) return;
        awaitingDetonation = false;
        won = true;
        var listeners = DaylightVictory;
        if (listeners == null) PlayVictoryTitle();
        else foreach (Action subscriber in listeners.GetInvocationList())
        {
            try { subscriber(); } catch (Exception err) { Log.Error(err.ToString()); }
        }
    }

    void ResolveTimeout()
    {
        if (!awaitingDetonation || Now < detonationDeadline) return;
        awaitingDetonation = false;
        if (roundFinished) Defeat("回合结束 · 弹头未获引爆确认");
        else Announce("白昼弹头未获引爆确认 · 行动中止");
    }

    public static void PlayVictoryTitle()
    {
        if (live != null && live.won) Timing.RunCoroutine(live.ShowResult());
    }

    IEnumerator<float> ShowResult()
    {
        // Fallback while no separate cinematic is installed.
        string[] lines = { "白　昼", "白　昼    /    DAYLIGHT", "白　昼    /    DAYLIGHT\n守核成功　·　GOC 任务胜利" };
        for (int step = 0; step < lines.Length && live == this && won; step++)
        {
            foreach (var viewer in Player.List)
                if (viewer.IsReady && !viewer.IsHost && !viewer.IsDummy && !viewer.IsNpc && viewer.Connection != null)
                    viewer.SendHint("<size=82%><color=#BAE9FF>" + lines[step] + "</color></size>",step==2 ? 4.5f : .5f);
            yield return Timing.WaitForSeconds(.35f);
        }
    }
}
