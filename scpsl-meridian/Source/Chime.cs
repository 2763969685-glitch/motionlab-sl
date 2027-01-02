using System;
using System.IO;
using LabApi.Features.Wrappers;
using UnityEngine;
using Utils.Networking;
using VoiceChat.Networking;

// Encode once with pack_sound.py; embed as LogicalName="chime". No client mod,
// runtime codec or external audio files are needed. One speaker per performance.
internal sealed class Chime
{
    private const int FramesPerSecond = 25, BytesPerFrame = 80;
    private const int MaxFrames = Meridian.Length * FramesPerSecond;
    private (int stamp, byte[] data)[] frames;
    private SpeakerToy speaker;
    private byte channel;
    private int cursor, skipped;
    private string state = "idle";

    internal string Status => $"{state} ch={channel} sent={cursor - skipped}/{frames?.Length ?? 0} skipped={skipped}";

    internal void Prepare(string file)
    {
        using Stream stream = string.IsNullOrWhiteSpace(file)
            ? typeof(Chime).Assembly.GetManifestResourceStream("chime")
            : File.OpenRead(Path.GetFullPath(file));
        if (stream == null) throw new FileNotFoundException("No embedded chime resource");
        using var reader = new BinaryReader(stream);
        const int stride = 2 + BytesPerFrame;
        if (stream.Length <= 4 || (stream.Length - 4) % stride != 0 ||
            stream.Length > 4 + MaxFrames * stride || reader.ReadUInt32() != 0x3034414D) // MA40
            throw new InvalidDataException("Invalid chime resource header");
        var items = new (int, byte[])[(stream.Length - 4) / stride];
        int previous = -1;
        for (int i = 0; i < items.Length; i++)
        {
            int stamp = reader.ReadUInt16();
            var data = reader.ReadBytes(BytesPerFrame);
            if (stamp <= previous || stamp >= MaxFrames || data.Length != BytesPerFrame)
                throw new InvalidDataException("Invalid chime packet or timestamp");
            items[i] = (stamp, Compact(data));
            previous = stamp;
        }
        frames = items;
    }

    // A padded Opus code-3 packet containing exactly two equal frames
    // has an equivalent code-1 representation. The 76 coded bytes stay
    // untouched. Pass through all other MA40 framing, including VBR.
    internal static byte[] Compact(byte[] data)
    {
        if (data.Length != 80 || (data[0] & 3) != 3 || data[1] != 0x42 ||
            data[2] != 1 || data[79] != 0) return data;
        var packet = new byte[77];
        packet[0] = (byte)((data[0] & 0xfc) | 1);
        Buffer.BlockCopy(data, 3, packet, 1, 76);
        return packet;
    }

    private static byte FreeChannel()
    {
        var busy = new bool[256];
        foreach (var other in SpeakerToy.List)
            if (!other.IsDestroyed) busy[other.ControllerId] = true;
        for (int id = 254; id >= 1; id--)
            if (!busy[id]) return (byte)id;
        throw new InvalidOperationException("All speaker channels in use");
    }

    internal void Start(Vector3 at,float volume)
    {
        Stop();
        cursor = skipped = channel = 0;
        try
        {
            if (!(volume > 0)) { state="muted";return; }
            channel = FreeChannel();
            speaker = SpeakerToy.Create(at + Vector3.up * 8, null, false);
            speaker.ControllerId = channel;
            speaker.IsStatic = true;
            speaker.IsSpatial = false;
            speaker.Volume = volume;
            speaker.MinDistance = 150f;
            speaker.MaxDistance = 400f;
            speaker.Transform.gameObject.name="MD.speaker"; speaker.Spawn();
            state = "ready";
        }
        catch (Exception e) { Fail(e); }
    }

    // Use the same absolute show clock as the animation, including during low FPS.
    internal void Tick(float seconds)
    {
        if (speaker == null || seconds < 0 || cursor == frames.Length) return;
        int due = (int)(seconds * FramesPerSecond);
        if (frames[cursor].stamp > due) return;
        try
        {
            if (speaker.IsDestroyed || speaker.ControllerId != channel)
                throw new InvalidOperationException("Speaker unavailable");
            foreach (var other in SpeakerToy.List)
                if (other != speaker && !other.IsDestroyed && other.ControllerId == channel)
                    throw new InvalidOperationException("Speaker channel conflict");
            // A brief stall is recoverable. Spread its backlog over several
            // updates rather than sending the entire backlog to every listener.
            int remaining=3;
            while (remaining>0 && cursor < frames.Length && frames[cursor].stamp <= due)
            {
                var frame = frames[cursor];
                if (frame.stamp < due - 12) skipped++;
                else {
                    NetworkUtils.SendToAuthenticated(new AudioMessage(channel, frame.data, frame.data.Length), 0);
                    remaining--;
                }
                cursor++;
            }
            state = cursor == frames.Length ? "sent" : "playing";
        }
        catch (Exception e) { Fail(e); }
    }

    private void Fail(Exception e)
    {
        Stop();
        state = $"audio-error ({e.Message}) " + state;
    }

    internal void Stop()
    {
        if (speaker == null) return;
        try
        {
            if (!speaker.IsDestroyed) speaker.Destroy();
            state = "closed";
        }
        catch (Exception e) { state = $"audio-cleanup-error ({e.Message})"; }
        finally { speaker = null; }
    }
}
