using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;
using Watch = System.Diagnostics.Stopwatch;

public sealed class ScionSettings
{
    public bool MusicEnabled { get; set; } = true;
    public float MusicVolume { get; set; } = .55f;
    public bool ShowHud { get; set; } = true;
    public bool ClearSurfaceFog { get; set; } = true;
}

public sealed partial class BlackSunLive : Plugin<ScionSettings>
{
#if GOLD
    const string Palette = "Gold";
#else
    const string Palette = "Red";
#endif
    public override string Name => "ScarletScion";
    public override string Author => "BlackSun";
    public override string Description => "猩红之子 · " + Palette + " · 三环与流火";
    public override Version Version => new(7,2,2);
    public override Version RequiredApiVersion => new(1,1,7);
    internal static BlackSunLive Current;
    readonly List<AdminToy> live = new(1620);
    readonly Watch clock = new();
    Vector3 origin;
    Quaternion basis;
    int lastFrame, batch, cue;
    double due;
    bool closing;
    string status = "BSREADY";
    internal bool Busy => clock.IsRunning;
    internal string Status => status + " palette=" + Palette +
        (Busy ? FormattableString.Invariant($" elapsed={clock.Elapsed.TotalSeconds:F2}s live={live.Count} audio={packet}/{PacketCount} skipped={skipped} batches={audioBatches}") : "");

    public override void Enable()
    {
        if(Config==null) throw new InvalidOperationException("Invalid ScarletScion configuration.");
        ReadCanopy();
        if(Config.MusicEnabled && Volume>0) ReadTrack();
        ServerEvents.RoundEnded+=RoundEnded;
        ServerEvents.RoundRestarted+=Reset;
        ServerEvents.WaitingForPlayers+=Reset;
        StaticUnityMethods.OnUpdate+=Tick;
        Current=this;
        Log.Info($"[ScarletScion] {Palette} ready, audio frames={track?.Length??0}.");
    }

    public override void Disable()
    {
        Current=null;
        StaticUnityMethods.OnUpdate-=Tick;
        ServerEvents.RoundEnded-=RoundEnded;
        ServerEvents.RoundRestarted-=Reset;
        ServerEvents.WaitingForPlayers-=Reset;
        Reset();
        track=null;
    }
    void RoundEnded(RoundEndedEventArgs _) => Stop();
    void Reset()
    {
        clock.Stop();
        Silence();
        Clear(live.Count);
        ReleaseReferences();
        status="BSREADY";
    }
    void ReleaseReferences()
    {
        Array.Clear(canopyLights,0,canopyLights.Length);
        Array.Clear(canopyRigs,0,canopyRigs.Length);
        visible.Clear();
        closing=false;
    }
    static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

    internal bool Start(Vector3 target,bool bridge,bool threeRings,out string response)
    {
        if(Busy) {response="Another show is active or cleaning up.";return false;}
        if(!Round.IsRoundInProgress) {response="Start the round before the show.";return false;}
        useRings=threeRings;
        origin=target;
        onBridge=bridge;
        basis=Quaternion.Euler(0,180f,0);
        batch=0; cue=lastFrame=lastStep=-1; due=0;
        packet=skipped=audioBatches=0;
        try { CreateSpeaker(); }
        catch(Exception error)
        {
            Silence();
            Log.Error(error);
            response="No available speaker. Check server logs.";
            return false;
        }
        status=FormattableString.Invariant($"BSSTART canopy target={target.x:F3},{target.y:F3},{target.z:F3} objects={AnchorCount+strokes.Count} mode={(useRings?"rings":"streams")} bgm={(speaker==null?"off":"on")}");
        clock.Restart();
        response=Status;
        Log.Info("[ScarletScion] "+response);
        return true;
    }
    void Add(AdminToy toy,int index)
    {
        live.Add(toy);
        toy.Spawn();
    }
    static void Destroy(AdminToy toy)
    {
        try { if(toy!=null&&!toy.IsDestroyed)toy.Destroy(); }
        catch(Exception error){Log.Warn("[ScarletScion] Destroy: "+error.Message);}
    }
    void Clear(int count)
    {
        while(live.Count>0 && count-->0) {
            int i=live.Count-1;
            var toy=live[i];
            live.RemoveAt(i);
            Destroy(toy);
        }
    }
    internal void Stop()
    {
        if(!Busy||closing)return;
        closing=true;
        Silence();
        // Hide all parent rigs immediately. Release children before parents in small batches.
        foreach(var rig in canopyRigs)
            if(rig!=null&&!rig.IsDestroyed){rig.MovementSmoothing=0;rig.Scale=Vector3.one*.0001f;}
        foreach(var light in canopyLights)
            if(light!=null&&!light.IsDestroyed)light.Intensity=0;
        due=0;
        status="BSCLEANUP cancelled";
    }
    void Tick()
    {
        if(!Busy)return;
        try
        {
            double t=clock.Elapsed.TotalSeconds;
            if(!closing)
            {
                Pump(t);
                if(t<due)return;
                if(t<Preload+Duration+.05) { PlayCanopy(t);return; }
                closing=true;
                Silence();
                status="BSCLEANUP completed";
            }
            if(t<due)return;
            Clear(22);
            due=t+.045;
            if(live.Count==0) {
                clock.Stop();
                ReleaseReferences();
                status=$"BSDONE {(status.EndsWith("completed")?"completed":"cancelled")} objects={batch} audio={packet-skipped} skipped={skipped} batches={audioBatches}";
                Log.Info("[ScarletScion] "+status);
            }
        }
        catch(Exception error)
        {
            Log.Error(error);
            Reset();
            status="BSERROR check server logs";
        }
    }
}
