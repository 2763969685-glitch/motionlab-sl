using System;
using System.Collections.Generic;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using UnityEngine;

namespace LabApi.Features.Audio
{
    // 记录传给 LabAPI 的单声道样本与收听条件，不进行 Opus 编码或实际播放。
    internal sealed class AudioTransmitter
    {
        internal const int SampleRate = 48000; internal const int FrameSize = 480; internal int CurrentPosition { get; set; }
        internal Func<Player, bool>? ValidPlayers { get; set; }
        internal bool IsPlaying { get; private set; }
        internal bool IsPaused { get; set; }
        internal bool Looping { get; set; }
        internal float[] Samples { get; private set; } = [];
        internal void Play(float[] samples, bool queue, bool loop)
        {
            if (samples.Length == 0) throw new InvalidOperationException("空音频");
            Samples = samples;
            Looping = loop;
            IsPlaying = true;
        }
        internal void Stop() => IsPaused = IsPlaying = false;
    }
}

namespace LabApi.Features.Wrappers
{
    internal sealed class SpeakerToy
    {
        internal static readonly HashSet<SpeakerToy> List = new();
        internal static readonly Dictionary<byte, AudioTransmitter> Channels = new();
        internal static AudioTransmitter GetTransmitter(byte controllerId)
        {
            if (!Channels.TryGetValue(controllerId, out var channel))
                Channels.Add(controllerId, channel = new());
            return channel;
        }
        internal byte ControllerId { get; set; }
        internal bool IsSpatial { get; set; } = true;
        internal bool IsStatic { get; set; }
        internal bool IsDestroyed { get; private set; }
        internal float Volume { get; set; }
        internal AudioTransmitter Transmitter => GetTransmitter(ControllerId);
        internal static SpeakerToy Create(Vector3 position, Transform? parent = null, bool networkSpawn = true)
        {
            var toy = new SpeakerToy();
            if (networkSpawn) toy.Spawn();
            return toy;
        }
        internal void Spawn() => List.Add(this);
        internal void Destroy()
        {
            List.Remove(this);
            IsDestroyed = true;
        }
    }
}
