using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LabApi.Features.Audio;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace EchoEntry;

// 同批增援共享一条 Opus 流，单独预览使用独立进度。
// 后台线程只生成波形，频道分配与玩家名单都在主线程操作。
internal sealed class EntrySound
{
    private const int MaxStreams = 6;
    private readonly List<Stream> streams = new();
    private Task<float[]>? score;
    private CoroutineHandle worker;
    private bool warned;

    private sealed class Stream
    {
        internal HashSet<Player> Listeners = new();
        internal readonly float Start;
        internal SpeakerToy? Speaker;
        internal AudioTransmitter? Tx;
        internal Stream(float start) { Start = start; }
    }

    internal void Enable()
    {
        if (score != null) return;
        if (AudioTransmitter.SampleRate != EchoScore.Rate)
            throw new InvalidOperationException("当前游戏音频采样率不匹配。");
        score = Task.Run(() => new EchoScore().Render());
        worker = Timing.RunCoroutine(Update(), Segment.Update);
    }

    internal void Play(Player player, float scheduledStart = -1f)
    {
        if (score == null) return;
        float anchor = scheduledStart >= 0f ? scheduledStart : Time.realtimeSinceStartup;
        foreach (var s in streams)
            if (s.Listeners.Contains(player)) return;
        foreach (var s in streams)
        {
            if (Math.Abs(anchor - s.Start) > .10f) continue;
            s.Listeners.Add(player);
            return;
        }
        if (streams.Count >= MaxStreams)
        {
            Warn("错峰音轨已满，新增预览只显示画面。");
            return;
        }
        var stream = new Stream(anchor);
        stream.Listeners.Add(player);
        streams.Add(stream);
    }

    private IEnumerator<float> Update()
    {
        while (score != null)
        {
            yield return Timing.WaitForOneFrame;
            if (score == null || streams.Count == 0 || !score.IsCompleted) continue;
            float now = Time.realtimeSinceStartup;
            for (int i = streams.Count - 1; i >= 0; i--)
            {
                var s = streams[i];
                try
                {
                    float[] pcm = score.GetAwaiter().GetResult();
                    int start = (int)((now - s.Start) * EchoScore.Rate);
                    if (start >= pcm.Length) Release(i);
                    else if (s.Tx == null) Open(s, pcm, Math.Max(start, 0));
                    else if (s.Speaker == null || s.Speaker.IsDestroyed || !s.Tx.IsPlaying ||
                        s.Tx.ValidPlayers != s.Listeners.Contains) Release(i);
                }
                catch (Exception ex)
                {
                    Release(i);
                    Warn("本次音效不可用，动画继续播放。" + ex.Message);
                }
            }
        }
    }

    private static void Open(Stream s, float[] pcm, int start)
    {
        var occupied = new HashSet<byte>();
        foreach (var other in SpeakerToy.List)
            if (!other.IsDestroyed) occupied.Add(other.ControllerId);

        for (int id = 253; id > 0; id--)
        {
            if (occupied.Contains((byte)id)) continue;
            var tx = SpeakerToy.GetTransmitter((byte)id);
            if (tx.IsPlaying || tx.IsPaused || tx.ValidPlayers != null)
                continue;
            var speaker = s.Speaker = SpeakerToy.Create(Vector3.zero, null, false);
            speaker.ControllerId = (byte)id;
            speaker.IsSpatial = false;
            speaker.IsStatic = true;
            speaker.Volume = .39f;
            speaker.Spawn();

            s.Tx = tx;
            tx.ValidPlayers = s.Listeners.Contains;
            tx.Play(pcm, queue: false, loop: false);
            // 服务器刚启动时，预合成可能晚于第一帧。跳到对应时间，保持转场同步。
            tx.CurrentPosition = start - start % AudioTransmitter.FrameSize;
            return;
        }
        throw new InvalidOperationException("未找到可用的音频频道。");
    }

    internal void Stop(Player player)
    {
        for (int i = streams.Count - 1; i >= 0; i--)
        {
            var s = streams[i];
            if (s.Listeners.Remove(player) && s.Listeners.Count == 0) Release(i);
        }
    }

    private void Release(int i)
    {
        var s = streams[i];
        streams.RemoveAt(i);
        s.Listeners.Clear();
        try
        {
            if (s.Tx != null && s.Tx.ValidPlayers == s.Listeners.Contains)
            {
                try { s.Tx.Stop(); }
                catch (Exception ex) { Warn("音轨清理失败。" + ex.Message); }
                if (s.Tx.IsPlaying || s.Tx.IsPaused) s.Listeners = new HashSet<Player>();
                else s.Tx.ValidPlayers = null;
            }
        }
        catch (Exception ex) { Warn("音轨清理失败。" + ex.Message); }
        try
        {
            if (s.Speaker != null && !s.Speaker.IsDestroyed) s.Speaker.Destroy();
        }
        catch (Exception ex) { Warn("播放器回收失败。" + ex.Message); }
    }

    private void Warn(string message)
    {
        if (!warned) Log.Warn("[EchoEntry] " + message);
        warned = true;
    }

    internal void Clear()
    {
        while (streams.Count > 0) Release(streams.Count - 1);
        warned = false;
    }

    internal void Disable()
    {
        if (score != null) Timing.KillCoroutines(worker);
        score = null;
        Clear();
    }
}
