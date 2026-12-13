using System;
using System.Linq;
using System.Threading;
using System.IO;
using EchoEntry;
using LabApi.Features.Wrappers;
using LabApi.Features.Audio;
using MEC;
using UnityEngine;
int checks = 0;
void Test(bool ok, string msg) { if (!ok) throw new Exception(msg); checks++; Console.WriteLine("PASS "+msg); }
var soundtrack = new EntrySound();
var participants = Enumerable.Range(0,20).Select(i=>new Player()).ToArray();
var outsider = new Player();
var used = SpeakerToy.Create(Vector3.zero);
used.ControllerId = 253;
var preTx = SpeakerToy.GetTransmitter(252);
preTx.IsPaused = true;
var reserved = SpeakerToy.GetTransmitter(251);
reserved.ValidPlayers = p=>p==outsider;
var live = SpeakerToy.GetTransmitter(250);
var otherLoop = new float[]{1,0,-1};
live.Play(otherLoop,false,true);
soundtrack.Enable();
soundtrack.Play(participants[0]);
soundtrack.Stop(participants[0]);
Timing.Advance(.012f); Test(SpeakerToy.List.Count==1,"stop before render");
for(int i=0;i<12;i++)soundtrack.Play(participants[i]);
if(!SpinWait.SpinUntil(()=>{Timing.Advance(.011f); return SpeakerToy.List.Count > 1;},4000)) throw new Exception("player timeout");
var speaker = SpeakerToy.List.Single(item=>item!=used);
var tx = speaker.Transmitter;
Test(speaker.ControllerId==249,"skips other users including paused and reserved");
Test(!speaker.IsSpatial && speaker.IsStatic,"2D player");
Test(tx.ValidPlayers!=null && participants.Take(12).All(p=>tx.ValidPlayers(p)) && !tx.ValidPlayers(outsider) && !tx.ValidPlayers(participants[19]),"wave shares one, audience only");
Test(tx.Samples.Length==1270560 && tx.Samples.All(x=>float.IsFinite(x)&& Math.Abs(x)<.8) && !tx.Looping,"48k x 26.47s PCM correct");
Test(tx.CurrentPosition > 0 && tx.CurrentPosition % 480 == 0,"seek after warmup");
{
 var reference=new EchoScore().Render(true);
 int cursor=0;
 float delta=0;
 foreach(var v in tx.Samples) {
  float stereo=(reference[cursor++]+reference[cursor++])*.5f;
  delta=Math.Max(delta,Math.Abs(v-stereo));
 }
 Test(delta < .000017,"game PCM matches video fold-down within quantization "+delta);
}
soundtrack.Stop(participants[5]);
Test(!tx.ValidPlayers!(participants[5])&&tx.IsPlaying,"remove one listener without interrupt");
for(int i=12;i<19;i++){
 Timing.Advance(.141f);
 soundtrack.Play(participants[i]); Timing.Advance(.02f);
}
Test(SpeakerToy.List.Count==7,"cap at 6 isolated streams");
Test(SpeakerToy.List.Count(s=>s!=used && s.Transmitter.ValidPlayers!(participants[12]))==1,"per-person separation");
Test(SpeakerToy.List.All(s=>s==used || !s.Transmitter.ValidPlayers!(participants[18])),"overflow stays muted");
foreach(var p in participants.Take(12)) soundtrack.Stop(p);
Test(speaker.IsDestroyed && !tx.IsPlaying && tx.ValidPlayers==null,"last listener closes shared player");
soundtrack.Clear();
Test(SpeakerToy.List.Count==1 && SpeakerToy.List.Contains(used),"clear only own speakers");
Test(live.IsPlaying && live.Looping && live.Samples==otherLoop && preTx.IsPaused && reserved.ValidPlayers(outsider),"existing audio untouched");
soundtrack.Play(participants[5]); Timing.Advance(.03f); var next=SpeakerToy.List.Single(s=>s!=used);
Test(next.Transmitter.IsPlaying,"playback after reset");
Timing.Advance(26.56f);
Test(next.IsDestroyed && !next.Transmitter.IsPlaying,"natural end releases player");
soundtrack.Play(participants[0]); Timing.Advance(.05f);
soundtrack.Disable();
Test(SpeakerToy.List.Count==1 && Timing.Count==0,"disable kills coroutines and speakers");
Console.WriteLine($"{checks} checks passed.");
