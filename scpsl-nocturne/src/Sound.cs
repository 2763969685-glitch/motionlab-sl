using System;
using System.Linq;
using LabApi.Features.Wrappers;
using UnityEngine;
using VoiceChat.Networking;
using Logger = LabApi.Features.Console.Logger;

namespace Nocturne
{
    // One non-spatial playback device. Only a wearer's connection gets the audio.
    internal sealed class Sound
    {
        const int PacketSize = 20;
        readonly byte[][] on = Decode("on"), off = Decode("off");
        SpeakerToy emitter;
        bool failed;

        static byte[][] Decode(string name)
        {
            using (var f = typeof(Sound).Assembly.GetManifestResourceStream("Nocturne." + name)) {
                if (f == null || f.Length % PacketSize != 0) throw new InvalidOperationException("Audio resource: " + name);
                var frames = new byte[f.Length / PacketSize][];
                for (int i = 0; i < frames.Length; i++) {
                    frames[i] = new byte[PacketSize];
                    if (f.Read(frames[i], 0, PacketSize) != PacketSize) throw new InvalidOperationException("Incomplete audio");
                }
                return frames;
            }
        }
        public void Stop()
        {
            if (emitter != null && !emitter.IsDestroyed) emitter.Destroy();
            emitter = null;
            failed = false;
        }
        public void Pump(Player p, bool lowering, float volume, double seconds, ref int cursor)
        {
            if (failed || volume <= 0 || p.ConnectionToClient == null) return;
            var packets = lowering ? on : off;
            if (cursor >= packets.Length) return;
            try {
                if (emitter == null || emitter.IsDestroyed) {
                    var used = SpeakerToy.List.Select(x => x.ControllerId).ToArray();
                    int id = 1;
                    while (id <= 255 && used.Contains((byte)id)) id++;
                    if (id > 255) throw new InvalidOperationException("No available speaker channel");
                    emitter = SpeakerToy.Create(Vector3.zero, null, false);
                    emitter.ControllerId = (byte)id;
                    emitter.IsSpatial = false;
                    emitter.MaxDistance = 4096;
                    emitter.MinDistance = 2048;
                    emitter.Volume = volume;
                    emitter.IsStatic = true;
                    emitter.Spawn();
                    return;
                }
                if (seconds < .045) return;
                // SL decodes one 10 ms Opus frame per AudioMessage. Let Mirror
                // batch four messages in one network update instead of sending
                // a trickle every simulation tick. Flush a partial tail too.
                int clock = (int)((seconds + .052) * 100);
                int due = clock>=packets.Length ? packets.Length : clock/4*4;
                // Phase the burst by connection. Keep the same first audio
                // block and every 10 ms frame, including the partial tail.
                if(seconds<.24 && Time.unscaledDeltaTime<=.041f){
                    int phase=p.ConnectionToClient.connectionId&3;
                    due=Math.Min(packets.Length,clock-Math.Max(0,(clock+phase)%4));
                    due=Math.Min(cursor+(cursor==0 ? 4 : 5),due);
                }
                cursor = Math.Max(cursor, due - 9);
                while (cursor < due) {
                    p.ConnectionToClient.Send(new AudioMessage(emitter.ControllerId, packets[cursor++], PacketSize),
                        Mirror.Channels.Unreliable);
                }
            }
            catch (Exception e) {
                failed = true;
                Logger.Warn("["+Variant.Name+"] Disabling sounds for this round. " + e.Message);
            }
        }
    }
}
