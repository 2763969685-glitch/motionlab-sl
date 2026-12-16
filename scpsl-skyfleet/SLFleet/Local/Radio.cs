#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace SkyDuel;

// Single-channel preemptive radio broadcast. PCM clips are embedded as
// Voices.<cue>.pcm in raw mono 48 kHz signed 16-bit little-endian format.
internal sealed class Radio : IDisposable
{
    private const string ResourcePrefix = "Voices.";
    private const string ResourceSuffix = ".pcm";

    private static readonly HashSet<string> KnownCues = new HashSet<string>(StringComparer.Ordinal)
    {
        "lobby", "ready", "start", "storm", "last",
        "goc", "foundation", "draw", "return",
        "tick", "scan", "score", "gate"
    };

    private readonly Dictionary<string, float[]> clips = new Dictionary<string, float[]>(StringComparer.Ordinal);
    private readonly HashSet<string> failedCues = new HashSet<string>(StringComparer.Ordinal);
    private SpeakerToy? speaker;
    private AudioTransmitter? transmitter;
    private Func<Player, bool>? validPlayers;
    private bool disposed;

    internal Radio()
    {
    }

    internal void Play(string cue, IEnumerable<Player> recipients)
    {
        if (disposed || string.IsNullOrEmpty(cue) || recipients == null) return;

        HashSet<Player> target;
        try
        {
            target = new HashSet<Player>();
            foreach (Player player in recipients)
                if (player != null) target.Add(player);
        }
        catch (Exception error)
        {
            Logger.Warn("[SkyDuel] 读取广播受众失败: " + error.Message);
            return;
        }
        if (target.Count == 0) return;
        if (!TryGetClip(cue, out float[]? samples)) return;

        try
        {
            if (speaker == null || speaker.IsDestroyed || transmitter == null)
            {
                if (!AcquireChannel())
                {
                    Logger.Warn("[SkyDuel] 没有空闲音频频道，跳过广播: " + cue);
                    return;
                }
            }

            AudioTransmitter channel = transmitter!;
            // Preempt any previous cue on this Radio and drop queued clips so
            // rapid calls can never layer or accumulate on the channel.
            if (channel.IsPlaying || channel.IsPaused) channel.Stop();
            else
            {
                channel.AudioClipSamples.Clear();
                channel.CurrentPosition = 0;
            }
            channel.Looping = false;
            Func<Player, bool> filter = target.Contains;
            channel.ValidPlayers = filter;
            validPlayers = filter;
            channel.Play(samples!, queue: false, loop: false);
        }
        catch (Exception error)
        {
            Logger.Warn("[SkyDuel] 播放广播失败: " + error.Message);
            ReleaseChannel();
        }
    }

    private bool TryGetClip(string cue, out float[]? samples)
    {
        if (clips.TryGetValue(cue, out samples)) return true;
        samples = null;
        if (failedCues.Contains(cue)) return false;
        if (!KnownCues.Contains(cue))
        {
            failedCues.Add(cue);
            Logger.Warn("[SkyDuel] 未知广播提示: " + cue);
            return false;
        }

        string resourceName = ResourcePrefix + cue + ResourceSuffix;
        try
        {
            using (Stream? stream = typeof(Radio).Assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new FileNotFoundException("缺少嵌入音频资源 " + resourceName);
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    samples = DecodePcm(buffer.ToArray(), resourceName);
                }
            }
            clips[cue] = samples;
            return true;
        }
        catch (Exception error)
        {
            samples = null;
            failedCues.Add(cue);
            Logger.Warn("[SkyDuel] 读取广播音频失败: " + error.Message);
            return false;
        }
    }

    // Raw mono 48 kHz signed 16-bit little-endian PCM -> normalized floats.
    internal static float[] DecodePcm(byte[] data, string source)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (data.Length == 0 || (data.Length & 1) != 0)
            throw new InvalidDataException("PCM 长度无效: " + source);

        int count = data.Length / 2;
        var samples = new float[count];
        int peak = 0;
        for (int i = 0, b = 0; i < count; i++, b += 2)
        {
            int raw = data[b] | (data[b + 1] << 8);
            if (raw >= 32768) raw -= 65536;
            int magnitude = raw < 0 ? -raw : raw;
            if (magnitude > peak) peak = magnitude;
            samples[i] = raw / 32768f;
        }
        if (peak == 0) throw new InvalidDataException("PCM 为静音: " + source);
        return samples;
    }

    private bool AcquireChannel()
    {
        ReleaseChannel();

        var used = new HashSet<byte>();
        foreach (SpeakerToy other in SpeakerToy.List)
        {
            if (other != null && !other.IsDestroyed) used.Add(other.ControllerId);
        }

        // Match RainAmbience: use dedicated high-numbered controller IDs first,
        // skipping any live speaker or busy transmitter owned by another system.
        for (int id = 254; id >= 1; id--)
        {
            byte controller = (byte)id;
            if (used.Contains(controller)) continue;

            AudioTransmitter channel = SpeakerToy.GetTransmitter(controller);
            if (channel.IsPlaying || channel.IsPaused || channel.Looping ||
                channel.ValidPlayers != null || channel.AudioClipSamples.Count != 0 ||
                channel.CurrentPosition != 0)
                continue;

            SpeakerToy? toy = null;
            try
            {
                toy = SpeakerToy.Create(Vector3.zero, (Transform?)null, false);
                if (toy == null) continue;
                toy.ControllerId = controller;
                toy.IsSpatial = false;
                toy.IsStatic = true;
                toy.Volume = 1f;
                toy.MinDistance = 1f;
                toy.MaxDistance = 100000f;
                toy.Spawn();
                speaker = toy;
                transmitter = channel;
                return true;
            }
            catch (Exception error)
            {
                Logger.Warn("[SkyDuel] 音频频道初始化失败，尝试下一频道: " + error.Message);
                try
                {
                    if (toy != null && !toy.IsDestroyed) toy.Destroy();
                }
                catch (Exception cleanupError)
                {
                    Logger.Warn("[SkyDuel] 回收失败频道时遇到异常: " + cleanupError.Message);
                }
            }
        }
        return false;
    }

    private void ReleaseChannel()
    {
        AudioTransmitter? oldTransmitter = transmitter;
        SpeakerToy? oldSpeaker = speaker;
        Func<Player, bool>? oldFilter = validPlayers;
        transmitter = null;
        speaker = null;
        validPlayers = null;

        if (oldTransmitter != null)
        {
            try
            {
                if (oldTransmitter.IsPlaying || oldTransmitter.IsPaused) oldTransmitter.Stop();
                oldTransmitter.Looping = false;
                oldTransmitter.AudioClipSamples.Clear();
                oldTransmitter.CurrentPosition = 0;
                if (oldFilter != null && oldTransmitter.ValidPlayers == oldFilter)
                    oldTransmitter.ValidPlayers = null;
            }
            catch (Exception error)
            {
                Logger.Warn("[SkyDuel] 停止广播频道时遇到异常: " + error.Message);
            }
        }
        if (oldSpeaker != null)
        {
            try
            {
                if (!oldSpeaker.IsDestroyed) oldSpeaker.Destroy();
            }
            catch (Exception error)
            {
                Logger.Warn("[SkyDuel] 回收广播喇叭时遇到异常: " + error.Message);
            }
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        ReleaseChannel();
        clips.Clear();
        failedCues.Clear();
    }
}
