using System;
using System.Collections.Generic;
using System.IO;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace ClassifiedEntry;

// 定向音频发送器：同波观众共用单一 SpeakerToy / AudioTransmitter，严格限定 ValidPlayers，非观演玩家零音频带宽。
internal sealed class EntrySound
{
    private HashSet<Player> people = new();
    private float[]? samples;
    private SpeakerToy? speaker;
    private AudioTransmitter? transmitter;
    private bool muted;

    internal void Enable()
    {
        if (samples != null) return;
        using var src = typeof(EntrySound).Assembly.GetManifestResourceStream("ClassifiedEntry.pcm")
            ?? throw new InvalidDataException("Missing embedded ClassifiedEntry.pcm soundtrack.");
        int count = (int)Math.Round(Stage.Duration * AudioTransmitter.SampleRate);
        if (src.Length != 2 * count || !BitConverter.IsLittleEndian)
            throw new InvalidDataException("Expected 48 kHz mono PCM16 LE soundtrack.");
        using var reader = new BinaryReader(src);
        var pcm = reader.ReadBytes(count * 2);
        if (pcm.Length != count * 2) throw new InvalidDataException("Truncated soundtrack.");
        var decoded = new float[count];
        for (int i = 0; i < count; i++)
            decoded[i] = (short)(pcm[2 * i] | (pcm[2 * i + 1] << 8)) / 32768f;
        samples = decoded;
    }

    internal void Play(Player player, float scheduledStart, float volume = 0.45f)
    {
        if (muted || samples == null || !people.Add(player)) return;
        if (transmitter != null) return;
        float gain = float.IsNaN(volume) || float.IsInfinity(volume) ? 0.45f : Math.Max(0.05f, Math.Min(1f, volume));
        try
        {
            var occupied = new HashSet<byte>();
            foreach (var other in SpeakerToy.List)
                if (!other.IsDestroyed) occupied.Add(other.ControllerId);
            for (int id = 240; id > 0; id--)
            {
                if (occupied.Contains((byte)id)) continue;
                var tx = SpeakerToy.GetTransmitter((byte)id);
                if (tx.IsPlaying || tx.IsPaused || tx.ValidPlayers != null) continue;
                speaker = SpeakerToy.Create(Vector3.zero, null, false)
                    ?? throw new InvalidOperationException("无法创建音源。");
                speaker.ControllerId = (byte)id;
                speaker.IsSpatial = false;
                speaker.IsStatic = true;
                speaker.Volume = gain;
                Stage.Spawn(speaker);
                transmitter = tx;
                tx.ValidPlayers = people.Contains;
                tx.Play(samples, queue: false, loop: false);
                int offset = Math.Max(0, (int)((Time.realtimeSinceStartup - scheduledStart) * AudioTransmitter.SampleRate));
                tx.CurrentPosition = Math.Min(samples.Length - AudioTransmitter.FrameSize, offset - offset % AudioTransmitter.FrameSize);
                return;
            }
            throw new InvalidOperationException("所有声音频道均在使用中。");
        }
        catch
        {
            Clear();
            muted = true;
            throw;
        }
    }

    internal void Stop(Player player)
    {
        if (people.Remove(player) && people.Count == 0) Clear();
    }

    internal void Clear()
    {
        people.Clear();
        muted = false;
        var tx = transmitter;
        var toy = speaker;
        transmitter = null;
        speaker = null;
        if (tx != null && tx.ValidPlayers == people.Contains)
        {
            for (int attempt = 0; attempt < 2 && tx.ValidPlayers == people.Contains; attempt++)
            {
                try { tx.Stop(); }
                catch (Exception error)
                {
                    if (attempt == 1) Log.Warn("[ClassifiedEntry] 停止音轨失败。" + error.Message);
                }
                if (!tx.IsPlaying && !tx.IsPaused) break;
            }
            if (tx.ValidPlayers == people.Contains)
            {
                if (tx.IsPlaying || tx.IsPaused) people = new HashSet<Player>();
                else tx.ValidPlayers = null;
            }
        }
        if (toy != null)
        {
            try { Stage.Release(toy); }
            catch
            {
                try { Stage.Release(toy); }
                catch (Exception ex) { Log.Warn("[ClassifiedEntry] 回收音源失败。" + ex.Message); }
            }
        }
    }

    internal void Disable() { Clear(); samples = null; }
}
