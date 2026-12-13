using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace TandemEntry;

// 一个音轨可服务同一时刻进场的多支小队，频道中只会加入正在观看的真人玩家。
internal sealed class AudioBus
{
    private const int MaxTracks = 6;
    private readonly List<Track> tracks = new();
    private Task<float[]>? sampleTask;
    private bool warned;
    internal int Count => tracks.Count;

    private sealed class Track(float start, float volume)
    {
        internal readonly float Start = start;
        internal readonly float Volume = volume;
        internal readonly HashSet<Player> Members = new();
        internal SpeakerToy? Output;
        internal AudioTransmitter? Source;
    }

    internal void Prepare()
    {
        int engineRate = AudioTransmitter.SampleRate;
        if (engineRate != Score.Rate)
        {
            Warn("音频采样率不匹配，使用静音模式。");
            return;
        }
        sampleTask = Task.Run(Score.Read);
    }

    internal void Join(Player p, float start, float volume)
    {
        if (sampleTask == null) return;
        foreach (var row in tracks)
        {
            if (Math.Abs(row.Start - start) > .04f) continue;
            row.Members.Add(p);
            return;
        }
        if (tracks.Count >= MaxTracks)
        {
            Warn("并行音轨已满，新增预览仅显示画面。");
            return;
        }
        var next = new Track(start, volume);
        next.Members.Add(p);
        tracks.Add(next);
    }

    internal void Update(float now)
    {
        if (sampleTask == null || !sampleTask.IsCompleted) return;
        for (int i = tracks.Count - 1; i >= 0; i--)
        {
            Track row = tracks[i];
            try
            {
                int at = (int)((now - row.Start) * Score.Rate);
                var pcm = sampleTask.GetAwaiter().GetResult();
                if (at >= pcm.Length) Close(i);
                else if (row.Source == null) Open(row, pcm, Math.Max(at, 0));
                else if (!row.Source.IsPlaying || row.Output == null || row.Output.IsDestroyed ||
                    row.Source.ValidPlayers != row.Members.Contains) Close(i);
            }
            catch (Exception ex)
            {
                Close(i);
                Warn("本次音轨不可用，继续入场画面。" + ex.Message);
            }
        }
    }

    private static void Open(Track row, float[] samples, int at)
    {
        var unavailable = new HashSet<byte>();
        foreach (var speaker in SpeakerToy.List)
            if (!speaker.IsDestroyed) unavailable.Add(speaker.ControllerId);
        for (int id = 240; id > 0; id--)
        {
            if (unavailable.Contains((byte)id)) continue;
            var source = SpeakerToy.GetTransmitter((byte)id);
            if (source.IsPlaying || source.IsPaused || source.ValidPlayers != null) continue;
            var speaker = row.Output = SpeakerToy.Create(Vector3.zero, null, false);
            speaker.IsSpatial = false;
            speaker.IsStatic = true;
            speaker.ControllerId = (byte)id;
            speaker.Volume = row.Volume;
            speaker.Spawn();
            row.Source = source;
            source.ValidPlayers = row.Members.Contains;
            source.Play(samples, queue: false, loop: false);
            source.CurrentPosition = at - at % AudioTransmitter.FrameSize;
            return;
        }
        throw new InvalidOperationException("没有可用的音频频道。");
    }

    internal void Drop(Player player)
    {
        for (int i = tracks.Count - 1; i >= 0; i--)
        {
            var members = tracks[i].Members;
            if (members.Remove(player) && members.Count == 0) Close(i);
        }
    }

    private void Close(int i)
    {
        var row = tracks[i];
        tracks.RemoveAt(i);
        row.Members.Clear();
        // 频道若已被第三方接手，只回收本插件创建的播放器。
        try
        {
            if (row.Source != null && row.Source.ValidPlayers == row.Members.Contains)
            {
                row.Source.Stop();
                row.Source.ValidPlayers = null;
            }
        }
        catch (Exception ex) { Warn("停止音轨失败。" + ex.Message); }
        try
        {
            if (row.Output != null && !row.Output.IsDestroyed) row.Output.Destroy();
        }
        catch (Exception ex) { Warn("回收播放器失败。" + ex.Message); }
    }

    internal void Clear()
    {
        while (tracks.Count > 0) Close(tracks.Count - 1);
        warned = false;
    }

    internal void Unload() { Clear(); sampleTask = null; }
    private void Warn(string message)
    {
        if (!warned) Log.Warn("[TandemEntry] " + message);
        warned = true;
    }
}

internal static class Score
{
    internal const int Rate = 48000;
    internal const int Count = (int)(Rate * Sequence.Duration);

    internal static float[] Read()
    {
        using var stream = typeof(Score).Assembly.GetManifestResourceStream("TandemEntry.FogHarbor.pcm");
        if (stream == null) return Ambient();
        if (stream.Length != Count * 2L) throw new InvalidDataException("配乐长度应为 21.5 秒。");
        using var pcm = new BinaryReader(stream);
        var audio = new float[Count];
        for (int i = 0; i < Count; i++) audio[i] = pcm.ReadInt16() / 32768f;
        return audio;
    }

    // 从纯源码重建且省略原声资源时，合成低频气流、舱门、脚步和提示音。
    internal static float[] Ambient()
    {
        var audio = new float[Count];
        var rng = new System.Random(4821);
        double rumble = 0, air = 0;
        for (int i = 0; i < Count; i++)
        {
            double t = i / (double)Rate;
            double n = rng.NextDouble() * 2 - 1;
            rumble += .015 * (n - rumble);
            air += .16 * (n - air);
            double gust = Math.Exp(-Math.Pow((t - 2.78) * 1.9, 2)) + Math.Exp(-Math.Pow((t - 18.32) * 1.3, 2));
            double whirr = .045 * Math.Sin(339 * t + 4 * Math.Sin(.87 * t)) + .026 * Math.Sin(675 * t);
            double master = Math.Min(1, Math.Min(4 * t, (Sequence.Duration - t) * 2));
            audio[i] = (float)(master * ((.58 + gust) * (rumble + whirr) + (.026 + .29 * gust) * air));
        }
        void Pulse(double t0, double hz, double duration, double gain, double slide)
        {
            int offset = (int)(Rate * t0);
            for (int i = 0; i < duration * Rate && offset + i < Count; i++)
            {
                double dt = i / (double)Rate;
                double env = Math.Min(1, dt * 260) * Math.Exp(-6 * dt / duration);
                audio[offset + i] += (float)(gain * env * Math.Sin(2 * Math.PI * hz * dt + slide * (1 - Math.Exp(-35 * dt))));
            }
        }
        Pulse(3, 49, 1.44, .31, 28);
        Pulse(5.06, 72, .86, .27, 15);
        for (int i = 0; i < 10; i++) Pulse(8.12 + i * .47, 74, .41, .24, 9);
        Pulse(12.71, 523.25, .56, .093, 0);
        Pulse(12.91, 783.99, .67, .082, 0);
        Pulse(14.4, 49, 1.61, .36, 18);
        Pulse(18.55, 44, 1.98, .34, 14);
        foreach (double tone in new[] { 146.83, 220, 293.66, 349.23, 523.25 })
            Pulse(18.72, tone, 2.5, .054, .28);
        for (int i = 0; i < Count; i++) audio[i] = (float)Math.Tanh(audio[i]);
        return audio;
    }
}
