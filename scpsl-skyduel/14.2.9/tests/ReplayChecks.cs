using System;
using SkyDuel;
using UnityEngine;
using LabApi.Features.Wrappers;

internal static class ReplayChecks
{
    private static int checks;
    private static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidOperationException(reason);
        checks++;
    }
    private static Match Game(Session s)=>(Match)typeof(Session).GetField("game",
        System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(s);
    private static void PlayFinal(int side)
    {
        var player=new Player();
        var history=new FlightLog();
        var session=new Session(player,side,null);
        session.SetRival(history,5);
        session.Begin();
        var m=Game(session);
        Check(m.Pattern==5 && !m.Versus,"route setup");
        Time.realtimeSinceStartup+=3;
        for(int i=0;i<40;i++)
        {
            Time.realtimeSinceStartup+=.034f;
            if(!session.Tick()) throw new InvalidOperationException("unexpected end");
        }
        m.Pilots[side].Points=4;
        m.Pilots[side].Progress=1;
        Check(session.Activate(player,Move.Pulse),"final pulse");
        Time.realtimeSinceStartup+=.05f;
        Check(session.Tick() && session.Ended && m.Winner==side,"resolved");
        int markers=player.Markers,frame=m.Frame,before=Sky.ReplayFrames;
        Time.realtimeSinceStartup+=.78f;
        Check(session.Tick() && Sky.ReplayFrames>before && player.LastHint.Contains("决胜回放"),"start clip");
        Check(!session.Activate(player,Move.Burst) && !session.Assist(player,true),"input locked on replay");
        Time.realtimeSinceStartup+=1.51f;
        Check(session.Tick() && m.Frame==frame && player.Markers==markers && markers==1,"no replay scoring or duplicate marker");
        Time.realtimeSinceStartup+=.82f;
        Check(!session.Tick(),"replay completes");
        session.Close("done",null); session.Close("done",null);
        Check(history.Runs==1 && history.Streak==1 && history.LastSide==side && player.Normal && Sky.CountAlive==0,"restore and single record");
        Check(FlightHud.Hangar(false,history).Contains("再战") && player.LastHint.Contains("最快"),"rematch and record");
    }
    internal static void Run()
    {
        float old=Time.realtimeSinceStartup;
        var log=new FlightLog();
        Check(log.Level==Difficulty.Standard && !log.HasRun,"fresh profile");
        log.Cycle();Check(log.Level==Difficulty.Ace,"ace");
        log.Cycle();Check(log.Level==Difficulty.Cadet,"cadet");
        var m=new Match();
        var clip=new FinishReplay();
        for(int i=0;i<421;i++)
        {
            m.Pilots[0].P=new V(i,0,0); m.Pilots[1].P=new V(0,1,i);
            m.Pilots[0].Nose=new Aim(i%2==0?179:-179,0);
            clip.Record(m);
        }
        Check(clip.Sample(0,0).Lead.Position.X==348 && clip.Sample(0,1).Lead.Position.Z==348,"wrapped window");
        Check(clip.Sample(FinishReplay.Approach,1).Other.Position.X==420,"final pose retained");
        Check(Math.Abs(clip.Sample(.009f,0).Lead.Nose.Heading)>170,"shortest rotation");
        Check(!clip.Available(m),"unfinished game");
        var c=new FlightControls();
        m.Pilots[0].Cooldown=.13;
        c.Request(m,0,Move.Burst,true,out bool ok);
        Check(ok && !m.Pilots[0].Shield,"input buffer without early use");
        c.Request(m,0,Move.Curve,true,out _);
        for(int i=0;i<10;i++) { c.BeforeTick(m,0); m.Tick(default,default); }
        Check(m.Pilots[0].Mode==Move.Curve && m.Pilots[0].Cooldown>5.9,"latest queued move only");
        PlayFinal(0);
        PlayFinal(1);
        Time.realtimeSinceStartup=old;
        Console.WriteLine($"OK: {checks} replay, lobby and buffered-control checks");
    }
}