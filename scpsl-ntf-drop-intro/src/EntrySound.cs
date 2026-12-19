using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace NtfDropIntro;

/// <summary>
/// Single shared non-spatial 48 kHz PCM16 transmitter per wave, restricted strictly via
/// ValidPlayers so only active intro viewers hear the synchronized source soundtrack.
/// </summary>
internal sealed class EntrySound
{
    // Unity and desktop .NET Framework put Queue<T> in different assemblies.
    private static readonly System.Reflection.PropertyInfo? Clips = typeof(AudioTransmitter).GetProperty("AudioClipSamples");
    private static bool Idle(AudioTransmitter tx) =>
        !tx.IsPlaying && !tx.IsPaused && Clips?.GetValue(tx) is ICollection { Count: 0 };

    private HashSet<Player> _people = new();
    private float[]? _samples, _compactSamples;
    private SpeakerToy? _speaker;
    private AudioTransmitter? _transmitter;
    private bool _muted;

    internal void Enable()
    {
        if (_samples != null) return;
        using var src = typeof(EntrySound).Assembly.GetManifestResourceStream("NtfDrop.pcm")
            ?? throw new InvalidDataException("Missing embedded resource NtfDrop.pcm");
        int count = (int)Math.Round(Stage.Duration * AudioTransmitter.SampleRate);
        if (src.Length != 2 * count || !BitConverter.IsLittleEndian)
            throw new InvalidDataException($"Expected PCM16 LE 48kHz ({2 * count} bytes), got {src.Length}");
        using var reader = new BinaryReader(src);
        var pcm = reader.ReadBytes(count * 2);
        if (pcm.Length != count * 2) throw new InvalidDataException("Short soundtrack buffer");
        var decoded = new float[count];
        float peak = 0f;
        for (int i = 0; i < count; i++)
        {
            decoded[i] = (short)(pcm[2 * i] | (pcm[2 * i + 1] << 8)) / 32768f;
            peak = Math.Max(peak, Math.Abs(decoded[i]));
        }
        // LabAPI 2.0 applies sqrt(2) before Opus encoding. Leave additional
        // headroom for codec overshoot, before the client-side speaker gain.
        float scale = 0.64f / Math.Max(1f, peak * 1.414214f);
        for (int i = 0; i < count; i++) decoded[i] *= scale;
        // One contiguous PCM buffer for the edit avoids a mid-show seek.
        // Same centered 60 ms crossfade as tools/rig.py. Preserve the low end
        // without a hole in the beat, and never sum above either local peak.
        const int intro = NtfHud.IntroSamples, resume = NtfHud.ResumeSamples, fade = 1440;
        var shortMix = new float[count - resume + intro];
        Array.Copy(decoded, shortMix, intro);
        Array.Copy(decoded, resume, shortMix, intro, count - resume);
        for (int i = 0; i < 2*fade; ++i)
        {
            float x = i / (2f*fade - 1f);
            float gain = x*x*(3f - 2f*x);
            int a = intro - fade + i, b = resume - fade + i;
            shortMix[a] = decoded[a]*(1f-gain) + decoded[b]*gain;
        }
        _compactSamples = shortMix;
        _samples = decoded;
    }

    // Spawn the non-spatial speaker during stage warm-up. No audio leaves the
    // reserved channel until the final seat list has been committed.
    internal void Prepare(float volume = 0.50f)
    {
        if (_muted || _samples == null || _transmitter != null) return;
        float gain = float.IsNaN(volume) || float.IsInfinity(volume) ? 0.50f : Math.Max(0.05f, Math.Min(1f, volume));
        try
        {
            var occupied = new HashSet<byte>();
            foreach (var other in SpeakerToy.List)
                if (!other.IsDestroyed) occupied.Add(other.ControllerId);
            for (int id = 240; id > 0; id--)
            {
                if (occupied.Contains((byte)id)) continue;
                var tx = SpeakerToy.GetTransmitter((byte)id);
                if (tx.ValidPlayers != null || !Idle(tx)) continue;
                _speaker = SpeakerToy.Create(Vector3.zero, null, false)
                    ?? throw new InvalidOperationException("无法创建音源。");
                _speaker.ControllerId = (byte)id;
                _speaker.IsSpatial = false;
                _speaker.IsStatic = true;
                _speaker.Volume = gain;
                _speaker.Spawn();
                if (!_speaker.IsNetworkSpawned) throw new InvalidOperationException("Speaker spawn failed");
                _transmitter = tx;
                tx.ValidPlayers = _people.Contains;
                return;
            }
            throw new InvalidOperationException("所有声音频道都在使用。");
        }
        catch
        {
            Clear();
            _muted = true;
            throw;
        }
    }

    internal void Play(IEnumerable<Player> audience, double scheduledStart, bool compact = false, float volume = 0.50f)
    {
        var mix = compact ? _compactSamples : _samples;
        if (_muted || mix == null || _people.Count != 0) return;
        Prepare(volume);
        try
        {
            var tx = _transmitter!;
            if (_speaker == null || !Kit.Live(_speaker) || _speaker.ControllerId != tx.ControllerId ||
                tx.ValidPlayers != _people.Contains || !Idle(tx))
                throw new InvalidOperationException("预留音源不可用。");
            _people.UnionWith(audience);
            if (_people.Count == 0) { Clear(); return; }
            double elapsed = Math.Max(0.0, Time.realtimeSinceStartupAsDouble - scheduledStart);
            int offset = (int)Math.Round(elapsed * AudioTransmitter.SampleRate);
            if (offset >= mix.Length) { Clear(); return; }
            // Play(queue:false) resets the cursor and can synchronously transmit the
            // opening packet. An idle, empty queue preserves the scheduled start.
            tx.CurrentPosition = Math.Max(0, offset);
            tx.Play(mix, queue: true, loop: false);
        }
        catch
        {
            Clear();
            _muted = true;
            throw;
        }
    }

    internal void Stop(Player player)
    {
        if (_people.Remove(player) && _people.Count == 0) Clear();
    }

    internal void Clear()
    {
        _people.Clear();
        _muted = false;
        var tx = _transmitter;
        var toy = _speaker;
        _transmitter = null;
        _speaker = null;
        if (tx != null && tx.ValidPlayers == _people.Contains)
        {
            for (int attempt = 0; attempt < 2 && tx.ValidPlayers == _people.Contains; attempt++)
            {
                try { tx.Stop(); }
                catch (Exception err)
                {
                    if (attempt == 1) Log.Warn("[NtfDrop] 停止音轨失败。" + err.Message);
                }
                if (!tx.IsPlaying && !tx.IsPaused) break;
            }
            if (tx.ValidPlayers == _people.Contains)
            {
                if (tx.IsPlaying || tx.IsPaused) _people = new HashSet<Player>();
                else tx.ValidPlayers = null;
            }
        }
        if (toy != null)
        {
            try { Release(toy); }
            catch
            {
                try { Release(toy); }
                catch (Exception ex) { Log.Warn("[NtfDrop] 回收音源失败。" + ex.Message); }
            }
        }
    }

    private static void Release(SpeakerToy toy)
    {
        if (toy.IsDestroyed) return;
        if (toy.IsNetworkSpawned) toy.Destroy();
        else UnityEngine.Object.Destroy(toy.GameObject);
    }

    internal void Disable()
    {
        Clear();
        _samples = _compactSamples = null;
    }
}
