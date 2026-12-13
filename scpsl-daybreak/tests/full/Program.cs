// Compile all production .cs files and the exact embedded resources. Mock only the host boundary.
using System;
using System.Linq;
using System.Diagnostics;
using CommandSystem;
using Daybreak;
using LabApi.Features.Wrappers;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using MEC;
using Mirror;
using UnityEngine;
using Flags=AdminToys.PrimitiveFlags;

int checks=0;
void Check(bool condition,string why)
{
    if (!condition) throw new Exception(why);
    ++checks;
}
void Clean()
{
    Check(World.All.All(o=>o.IsDestroyed) && NetworkServer.spawned.Count==0 &&
        SpeakerToy.List.Count==0 && Physics.Count==0, "leaked toy, network identity, collision or speaker");
}
int Assemble(Stage set,int n=18)
{
    int count=0;
    while(!set.Ready && count<120)
    {
        int before=set.Count;
        set.Build(n);
        if(set.Count-before>n)throw new Exception("assembly budget");
        ++count;
    }
    Check(set.Ready,"never ready");
    return count;
}
World.Reset(false);
using(var s=new Stage())
{
    int updates=Assemble(s);
    var roots=World.All.OfType<PrimitiveObjectToy>().Where(g=>!g.IsStatic).ToArray();
    var pieces=World.All.OfType<PrimitiveObjectToy>().Where(g=>g.IsStatic).ToArray();
    Check(s.Count==527 && updates==31 && roots.Length==16 && pieces.Length==499,"incorrect budget");
    Check(roots.All(n=>n.Flags==Flags.None && n.SyncInterval==0 && n.Parent==null),"roots");
    Check(pieces.All(n=>n.Flags==Flags.Visible && n.Parent!=null && n.Scale.x>0 && n.Scale.y>0 && n.Scale.z>0),"geometry");
    Check(World.All.OfType<LightSourceToy>().Count(n=>n.IsStatic && n.ShadowType==LightShadows.None)==11,"lamps");
    int total=0,peak=0;
    for(int i=0;i<540;i++)
    {
        s.Animate(i/30f);
        int writes=roots.Sum(n=>n.Writes);
        peak=Math.Max(peak,writes-total);
        total=writes;
        if(roots.Any(n=>!float.IsFinite(n.Position.sqrMagnitude) || Math.Abs(n.Rotation.Num.Length()-1)>1e-4))
            throw new Exception("invalid keyframe "+i);
        if(i==202)Check(roots.Count(n=>(n.Position-Stage.Eye).sqrMagnitude<10000)==4,"orbital cut");
        if(i==420)Check(roots.Count(n=>(n.Position-Stage.Eye).sqrMagnitude<10000)==6,"apron cut");
    }
    Check(pieces.All(n=>n.Writes==0),"static child transform was modified");
    Check(total>1000 && peak<=32 && s.Count==527,"animation writes");
    Console.WriteLine($"SCENE frames=540 rigs=16 primitives=499 lights=11 waypoint=1 assemblyCalls={updates} transformWrites={total} peakWrites={peak}");
    // Warmed-up managed code only. No allocations by the player inside this loop.
    long mem=GC.GetAllocatedBytesForCurrentThread();
    for(int j=0;j<10;j++)for(int i=0;i<540;i++)s.Animate(i/30f);
    long bytes=GC.GetAllocatedBytesForCurrentThread()-mem;
    Console.WriteLine($"MOCK steady-state allocations in 5400 Animate calls = {bytes} bytes");
    Check(bytes==0,"per-frame allocations");
    World.ThrowOnDestroy=69;
}
Clean();
Check(World.Deaths.SequenceEqual(Enumerable.Range(0,527).Reverse()),"reverse cleanup");
World.Reset(false);
using(var lite=new Stage(true))
{
    int liteUpdates=Assemble(lite);
    int liteCount=lite.Count;
    Check(lite.Lite && liteCount<420 && liteCount>280 && World.All.OfType<LightSourceToy>().Count()==11,"lite mode budget");
    for(int i=0;i<540;i++) lite.Animate(i/30f);
    lite.HideAll();
    int steps=0;
    while(!lite.DisposeStep(28) && steps<30) steps++;
    Check(steps>5 && lite.Count==0,"staged teardown");
    Console.WriteLine($"LITE count={liteCount} assemblyCalls={liteUpdates} teardownSteps={steps+1}");
}
Clean();
foreach(int fail in new[]{0,1,2,75,135,266,360,448,526})
{
    for(int mode=0;mode<3;mode++)
    {
        World.Reset(false);
        if(mode==0)World.FailAt=fail;
        if(mode==1)World.NullAt=fail;
        if(mode==2)AdminToy.SilentFail=fail;
        using(var s=new Stage())
        {
            bool caught=false;
            try { Assemble(s); } catch(InvalidOperationException){caught=true;}
            Check(caught && !s.Ready,"missed spawn failure");
        }
        AdminToy.SilentFail=-1;
        Clean();
    }
}
foreach(int mode in new[]{1,2,3})
{
    World.Reset(false);
    World.AllowWaypoint=mode!=1;World.BadRoundTrip=mode==2;World.OutOfRange=mode==3;
    using(var s=new Stage())
    {
        bool caught=false;
        try { Assemble(s); }catch(InvalidOperationException){caught=true;}
        Check(caught,"coordinate failure");
    }
    Clean();
}
World.Reset();
using(var s=new Stage())
{
    Assemble(s,6);
    var stale=World.All.First(n=>n is PrimitiveObjectToy && !n.IsStatic);
    uint id=stale.Base.netId;
    var fresh=NetworkServer.spawned[id]=new object();
    bool caught=false;
    try { s.Animate(1); }catch(InvalidOperationException){caught=true;}
    Check(caught,"reused id");
    s.Dispose();
    Check(ReferenceEquals(NetworkServer.spawned[id],fresh),"destroyed unrelated replacement");
    NetworkServer.spawned.Remove(id);
}
Clean();
World.Reset(false);
var app=new EntryPlugin();
var team=Enumerable.Range(0,24).Select(_=>new Player()).ToArray();
Player.Group.AddRange(team);
var a=team[0];
var b=team[1];
var origin=a.Position;
var stranger=new Player();
app.Enable();
app.Enable();
ServerEvents.Wave(team);
Timing.Advance(2);
Check(World.All.Count==0,"automatic must be off by default");
Check(!app.Config.AutoPlay && app.Config.SceneFps==30 && app.Config.BuildPerFrame==18,"defaults");
app.Config.AutoPlay=true;
var paused=SpeakerToy.GetTransmitter(245);
paused.IsPaused=true;
var foreign=SpeakerToy.GetTransmitter(244);
foreign.ValidPlayers=p=>p==stranger;
var busy=SpeakerToy.GetTransmitter(243);
busy.Play([0,.2f],false,true);
ServerEvents.Wave(team);
ServerEvents.Wave(team);
Timing.Advance(2.5f);
var speaker=SpeakerToy.List.Single();
var track=speaker.Transmitter;
Check(speaker.ControllerId==242 && !speaker.IsSpatial && track.Samples.Length==864000 && track.IsPlaying,"shared track");
Check(track.Samples.All(v=>float.IsFinite(v) && Math.Abs(v)<1) && track.Samples.Max()>.1,"invalid waveform");
Check(Physics.Count==276 && World.All.Count==528 && NetworkServer.spawned.Count==528,"duplicate or missing objects");
Check(team.All(p=>p.Camera.position==Stage.Eye && p.IsGodModeEnabled && track.ValidPlayers!(p)) && !track.ValidPlayers!(stranger),"filter");
Check(app.Skip(a,out _) && !track.ValidPlayers!(a) && a.Position==origin && Physics.Count==253,"individual skip");
b.Position=new Vector3(22,101,29);
b.Gravity=new Vector3(0,-3,0);
Timing.Advance(.2f);
Check(b.Position==new Vector3(22,101,29) && b.Gravity.y==-3 && !b.IsGodModeEnabled,"external teleport or gravity");
Timing.Advance(20f);
Check(team.Skip(2).All(p=>p.Hints.Count==4 && p.Position==origin && !p.IsGodModeEnabled),"natural end");
Check(!track.IsPlaying && track.ValidPlayers==null && foreign.ValidPlayers(stranger) && paused.IsPaused && busy.IsPlaying,"channel cleanup");
Clean();
Console.WriteLine("INTEGRATION 24 viewers, 276 pairs, 528 objects including waypoint and speaker, 1 stream, 4 cues per full view");
World.Reset();
app.Config.Volume=.8f;
Check(app.Play(a,out _),"manual preview");
Timing.Advance(2);
Check(Math.Abs(SpeakerToy.List.Single().Volume-.8f)<.001f,"custom volume applied");
World.All.First(p=>p is PrimitiveObjectToy && p.IsStatic).Destroy();
Timing.Advance(1.2f);
Check(a.Position==origin && !a.IsGodModeEnabled,"lost static mesh should exit");
Clean();
World.Reset(false);
AdminToy.SilentFail=527;
Check(app.Play(a,out _),"muted preview");
Timing.Advance(2);
Check(a.IsGodModeEnabled && SpeakerToy.List.Count==0 && NetworkServer.spawned.Count==527,"audio failure interrupted scene");
AdminToy.SilentFail=-1;
app.Disable();
Clean();
Check(Timing.Loop==null && PlayerEvents.Detached && ServerEvents.Detached && a.Position==origin,"unload");
World.Reset();
var sound=new EntrySound();
sound.Enable();
sound.Play(a,Time.realtimeSinceStartup-.75f);
var late=SpeakerToy.List.Single().Transmitter;
Check(late.CurrentPosition==36000,"late playback origin");
late.ValidPlayers=foreign.ValidPlayers;
sound.Disable();
Check(late.IsPlaying && late.ValidPlayers!(stranger),"interference with replacement");
late.Stop();
Clean();
World.Reset();
sound.Enable();
sound.Play(a,Time.realtimeSinceStartup);
var faulty=SpeakerToy.List.Single().Transmitter;
faulty.StopFailures=1;
sound.Stop(a);
Check(!faulty.IsPlaying && faulty.ValidPlayers==null,"one stop retry");
sound.Play(a,Time.realtimeSinceStartup);
faulty.StopFailures=2;
sound.Stop(a);
Check(faulty.IsPlaying && faulty.ValidPlayers!=null && !faulty.ValidPlayers(a) && !faulty.ValidPlayers(stranger),"isolate failed transmitter");
sound.Play(b,Time.realtimeSinceStartup);
Check(!faulty.ValidPlayers!(b) && SpeakerToy.List.Single().Transmitter!=faulty,"stale filter inherited new audience");
sound.Disable();
faulty.Stop();
Clean();
Console.WriteLine($"PASS {checks} full-source checks with simulated host. Injected warnings = {Logger.Warnings.Count}.");
