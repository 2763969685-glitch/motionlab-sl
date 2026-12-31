using System;
using System.IO;
using LabApi.Features.Wrappers;
using UnityEngine;
using Utils.Networking;
using VoiceChat.Networking;
using Log = LabApi.Features.Console.Logger;

public sealed partial class BlackSunLive
{
    // A single shared, pre-encoded soundtrack. No disk I/O, decoding or per-listener
    // encoding on the update loop. The decoder expects 480 mono samples per packet.
    const int PacketCount=12080, FrameBytes=45, FramesPerBatch=5;
    // Queue halfway between visual samples, leaving room for the HUD and
    // the fast descent on servers with enough ticks to separate them.
    const double TrackStart=Preload-1.0-.5/PoseRate;
    byte[][] track;
    SpeakerToy speaker;
    byte channel;
    int packet, skipped, audioBatches;
    float Volume => float.IsNaN(Config.MusicVolume) ? .55f : Mathf.Clamp01(Config.MusicVolume);

    void ReadTrack()
    {
        using var data=new BinaryReader(GetType().Assembly.GetManifestResourceStream("sun.track"));
        if(data.ReadUInt32()!=0x314e5553 || data.ReadInt32()!=PacketCount ||
           data.ReadInt32()!=FrameBytes || data.BaseStream.Length!=12+PacketCount*FrameBytes)
            throw new InvalidDataException("Invalid embedded audio cue.");
        track=new byte[PacketCount][];
        for(int i=0;i<PacketCount;i++)track[i]=data.ReadBytes(FrameBytes);
    }
    void CreateSpeaker()
    {
        if(track==null || !Config.MusicEnabled || Volume==0)return;
        var used=new bool[256];
        foreach(var item in SpeakerToy.List)
            if(!item.IsDestroyed)used[item.ControllerId]=true;
        int id=255;
        while(id>0 && used[id])id--;
        if(id==0)throw new InvalidOperationException("All speaker IDs are occupied.");
        channel=(byte)id;
        speaker=SpeakerToy.Create(origin+Vector3.up,null,false);
        speaker.ControllerId=channel;
        speaker.IsSpatial=false;
        speaker.MinDistance=1;
        speaker.MaxDistance=5000;
        speaker.Volume=Volume;
        speaker.IsStatic=true;
        speaker.Spawn();
    }
    void Pump(double elapsed)
    {
        if(speaker==null || elapsed<TrackStart || packet>=PacketCount)return;
        if(speaker.IsDestroyed){speaker=null;Log.Warn("[ScarletScion] Speaker was removed.");return;}
        // Keep separate 480-sample messages for the stock decoder. Queue five
        // together for Mirror's own batcher. Never flush the transport manually.
        int block=(int)((elapsed-TrackStart)*(100/FramesPerBatch));
        int target=Math.Min(PacketCount,(block+1)*FramesPerBatch);
        if(packet>=target)return;
        audioBatches++;
        // Limit catch-up on a server hitch. Resume at the current beat rather than
        // sending a burst of stale packets and delaying the rest of the music.
        if(target-packet>12){skipped+=target-packet-12;packet=target-12;}
        while(packet<target)
        {
            var bytes=track[packet++];
            NetworkUtils.SendToAuthenticated(new AudioMessage(channel,bytes,bytes.Length),0);
        }
    }
    void Silence()
    {
        // We send the frames ourselves, so there is no LabAPI playback queue to stop.
        var own=speaker;
        speaker=null;
        Destroy(own);
    }
}
