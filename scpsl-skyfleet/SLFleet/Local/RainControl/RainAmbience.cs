using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace RainControl;

// 只在后台计算纯 PCM。Unity、LabAPI、播放器和收听名单都留在主线程。
internal sealed class RainAmbience
{
    private Task<float[]>? samples;
    private SpeakerToy? speaker;
    private AudioTransmitter? transmitter;
    private bool failed;
    private float lastTime, gain;
    private readonly HashSet<Player> listeners;

    internal RainAmbience(HashSet<Player> listeners) => this.listeners = listeners;

    internal void Update(float now, float strength, float volume, float remaining)
    {
        if (listeners.Count == 0 || !(volume > 0f))
        {
            Close();
            return;
        }
        if (failed) return;

        try
        {
            if (samples != null && (samples.IsFaulted || samples.IsCanceled))
                samples = null;
            samples ??= Task.Run(() => RainSound.Create(AudioTransmitter.SampleRate));
            if (!samples.IsCompleted) return;

            if (speaker == null)
            {
                Start(samples.GetAwaiter().GetResult());
                lastTime = now;
            }
            else if (speaker.IsDestroyed || transmitter == null || !transmitter.IsPlaying)
            {
                throw new InvalidOperationException("雨声播放器已中断。");
            }

            float target = Math.Min(1f, volume) * (0.25f + 0.25f * strength);
            float fade = Math.Max(0f, Math.Min(1f, remaining / 1.6f));
            float fadeCurve = fade * fade * (3f - 2f * fade);
            // 下调音量上限时立即限制内部增益与输出，不短时超过新上限。
            if (gain > target)
            {
                gain = target;
                float clamped = gain * fadeCurve;
                if (Math.Abs(clamped - speaker!.Volume) > 0.001f) speaker.Volume = clamped;
            }

            float dt = now - lastTime;
            if (dt < 0.1f) return;
            lastTime = now;
            gain += (target - gain) * (1f - (float)Math.Exp(-dt / 0.65f));
            if (gain > target) gain = target;
            float value = gain * fadeCurve;
            if (Math.Abs(value - speaker!.Volume) > 0.001f) speaker.Volume = value;
        }
        catch (Exception error)
        {
            // 音频库、编码器或频道不可用时仍然保留视觉效果。故障任务不跨场缓存。
            if (samples != null && (samples.IsFaulted || samples.IsCanceled)) samples = null;
            failed = true;
            Close();
            Logger.Warn("[RainControl] 本场雨已转为静音。" + error.Message);
        }
    }

    private void Start(float[] audio)
    {
        // 同一控制器会驱动所有同 ID 的喇叭，避开已有物件和正在播放的频道。
        var used = new HashSet<byte>();
        foreach (var other in SpeakerToy.List)
            if (!other.IsDestroyed) used.Add(other.ControllerId);
        for (int id = 254; id >= 1; id--)
        {
            if (used.Contains((byte)id)) continue;
            var channel = SpeakerToy.GetTransmitter((byte)id);
            if (channel.IsPlaying || channel.IsPaused || channel.ValidPlayers != null) continue;
            speaker = SpeakerToy.Create(Vector3.zero, null, false);
            if (speaker == null) return;
            speaker.ControllerId = (byte)id;
            speaker.IsSpatial = false;
            speaker.IsStatic = true;
            speaker.Volume = 0f;
            speaker.Spawn();
            transmitter = channel;
            channel.ValidPlayers = listeners.Contains;
            channel.Play(audio, queue: false, loop: true);
            return;
        }
        throw new InvalidOperationException("没有空闲音频频道。");
    }

    private void Close()
    {
        try
        {
            if (transmitter != null && transmitter.ValidPlayers == listeners.Contains)
            {
                transmitter.Stop();
                transmitter.Looping = false;
                transmitter.ValidPlayers = null;
            }
        }
        catch (Exception e) { Logger.Warn("[RainControl] 停止雨声时遇到异常。" + e.Message); }
        try
        {
            if (speaker != null && !speaker.IsDestroyed) speaker.Destroy();
        }
        catch (Exception e) { Logger.Warn("[RainControl] 回收播放器时遇到异常。" + e.Message); }
        speaker = null;
        transmitter = null;
        gain = 0f;
    }

    internal void Clear()
    {
        Close();
        if (samples != null && (samples.IsFaulted || samples.IsCanceled)) samples = null;
        failed = false;
    }
}
