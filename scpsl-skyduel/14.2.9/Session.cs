using System;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

namespace SkyDuel;

internal sealed class Session
{
    private readonly Seat?[] seats=new Seat?[2];
    private readonly Match game=new();
    private readonly FinishReplay replay=new();
    private FlightLog? log;
    private float start,lastDraw,lastHint,finalAt=-1;
    private bool closed,replaying;
    internal void SetRival(FlightLog history,int pattern)
    {
        if(!Solo || game.Frame!=0) return;
        log=history;
        game.Difficulty=history.Level;
        game.Pattern=pattern;
    }
    private bool dirty;
    private int lastShot0=-500,lastShot1=-500;
    private bool Solo=>seats[0]==null || seats[1]==null;
    internal string Inputs=>$"{(Solo?game.Difficulty.ToString():"PvP")} {game.Pattern} | manual/attempts {seats[0]?.Controls.Summary??"AI"} {seats[1]?.Controls.Summary??"AI"}";
    private int previousTag=-500;
    private bool wasReady0,wasReady1;
    internal bool Started=>Time.realtimeSinceStartup>=start;
    internal bool Ended=>game.Ended;
    internal string Result=>(!Ended?"对局中":game.Winner==0?"自由之鸟胜":game.Winner==1?"女武神胜":"平局")+
        $"    护盾  GOC  {game.Health(0)}  –  {game.Health(1)}  Σ-9";
    internal string Details=>$"{Result}  |  {game.Remaining} s  |  {(seats[0]?.Count??0)+(seats[1]?.Count??0)} objects";
    internal Session(Player host,int side,Player? guest)
    {
        game.Versus=guest!=null;
        seats[side]=new Seat(host,side);
        if(guest!=null) seats[1-side]=new Seat(guest,1-side);
    }
    internal int Index(Player p)=>seats[0]?.Player==p?0:seats[1]?.Player==p?1:-1;
    internal void BindHud(Action<Player,string,float> send)
    {
        foreach(var seat in seats) if(seat!=null) seat.SendHud=send;
    }
    internal bool ToggleHud(Player player,out string result)
    {
        int i=Index(player);
        if(i<0 || closed || Ended) { result="请在自己的对局中切换仪表。"; return false; }
        result=seats[i]!.ToggleHud()?"两侧仪表已展开":"两侧仪表已收起";
        dirty=true;
        return true;
    }
    internal void Begin()
    {
        foreach(var s in seats) s?.Begin(game);
        replay.Record(game);
        start=Time.realtimeSinceStartup+3;
        lastDraw=lastHint=start-4;
    }
    internal bool SetLight(Player p,int level)
    {
        int i=Index(p);
        return i>=0 && level>=1 && level<=3 && seats[i]!.SetLight(level);
    }
    internal bool SwitchView(Player p)
    {
        int i=Index(p);
        return i>=0 && seats[i]!.SwitchView();
    }
    internal bool Assist(Player p,bool enable)
    {
        int i=Index(p);
        if(closed || i<0 || !Solo || Ended) return false;
        var seat=seats[i]!;
        seat.Controls.Assistance(enable);
        seat.Feedback(enable?"辅助开启  /  只需用鼠标跟随光框":"手动飞行  /  按住左键释放");
        dirty=true;
        return true;
    }
    internal void PulseButton(Player p,bool down)
    {
        int i=Index(p);
        if(closed || i<0 || Ended) return;
        var seat=seats[i]!;
        var text=seat.Controls.Button(game,i,down,Started);
        if(text!=null) { seat.Feedback(text); dirty=true; }
    }
    internal bool Activate(Player p,Move move)=>Command(p,move,out _);
    internal bool Command(Player p,Move move,out string result)
    {
        int i=Index(p);
        if(closed || i<0) { result="请先选机。"; return false; }
        var seat=seats[i]!;
        result=seat.Controls.Request(game,i,move,Started,out bool ok);
        seat.Feedback(result);
        dirty=true;
        return ok;
    }
    internal bool Tick()
    {
        if(closed || seats[0]?.Valid==false || seats[1]?.Valid==false) return false;
        float now=Time.realtimeSinceStartup;
        int target=Math.Max(0,(int)((now-start)*Match.Hz));
        // A long stall would otherwise award points on stale directions.
        if(!game.Ended && target-game.Frame>Match.Hz*2) return false;
        Aim? a=seats[0]?.Input, b=seats[1]?.Input;
        while(game.Frame<target && !game.Ended)
        {
            seats[0]?.Controls.BeforeTick(game,0);
            seats[1]?.Controls.BeforeTick(game,1);
            game.Tick(a??game.Computer(0), b??game.Computer(1));
            replay.Record(game);
            // Notify on the simulation edge, including simultaneous and final hits.
            if(game.TagFrame==game.Frame)
            {
                if(game.LastTag!=1) seats[0]?.Confirm();
                if(game.LastTag!=0) seats[1]?.Confirm();
            }
        }
        int tail=0;
        if(game.Ended)
        {
            if(game.Frame-game.TagFrame>24) return false;
            if(finalAt<0) finalAt=now;
            float position=now-finalAt-FinishReplay.LiveTail;
            if(position>=0)
            {
                if(position>=FinishReplay.Duration || !replay.Available(game)) return false;
                if(now-lastDraw<.033f) return true;
                var shot=replay.Sample(position,game.Winner);
                bool send=!replaying || now-lastHint>=.1f;
                foreach(var s in seats) s?.PlayReplay(shot,send);
                replaying=true;
                lastDraw=now;
                if(send) lastHint=now;
                return true;
            }
            tail=(int)((now-finalAt)*Match.Hz);
        }
        if(now-lastDraw<.033f) return true;
        lastDraw=now;
        bool ready0=game.CanPulse(0),ready1=game.CanPulse(1);
        bool pulse=lastShot0!=game.Pilots[0].PulseFrame || lastShot1!=game.Pilots[1].PulseFrame;
        bool refresh=now-lastHint>=.1f || (dirty && now-lastHint>=.065f) || pulse ||
            ready0!=wasReady0 || ready1!=wasReady1 || previousTag!=game.TagFrame;
        lastShot0=game.Pilots[0].PulseFrame; lastShot1=game.Pilots[1].PulseFrame;
        wasReady0=ready0; wasReady1=ready1; previousTag=game.TagFrame;
        if(refresh) { lastHint=now; dirty=false; }
        foreach(var s in seats) s?.Render(game,Math.Max(0,Mathf.CeilToInt(start-now)),refresh,tail);
        return true;
    }
    internal void Close(string reason,Player? gone)
    {
        if(closed) return;
        closed=true;
        for(int index=0;index<seats.Length;index++)
        {
            var s=seats[index];
            if(s==null) continue;
            string text=reason;
            try
            {
                if(game.Ended)
                {
                    bool assisted=s.Controls.UsedAssistance;
                    string summary=log?.Complete(game,index,assisted)??"";
                    text=FlightHud.Results(game,index,summary,assisted,Solo);
                }
            }
            catch(Exception ex) { Log.Error("[SkyDuel] Results "+ex); }
            try { s.Close(text,gone); }
            catch(Exception ex) { Log.Error("[SkyDuel] Seat cleanup "+ex); }
        }
    }
}


// An opt-in, one-use callback. SkyDuel never queues a start, holds the screen
// or reserves a seat. Any newer game, invite or lifecycle event cancels it.
internal sealed class IntroGate
{
    private object epoch=new();
    internal void Cancel()=>epoch=new object();
    internal Func<string?>? Prepare(Player p,Func<string?> available,Func<string?> launch,out string message)
    {
        string? reason=available()??Seat.Reason(p);
        if(reason!=null) { message=reason; return null; }
        Cancel();
        object token=epoch;
        int life=p.LifeId;
        message="入场结束后将以自由之鸟对战电脑。";
        return ()=>
        {
            if(token!=epoch) return "对局状态已变更，已取消自动开始。";
            Cancel();
            if(p.IsDestroyed || p.LifeId!=life) return "角色已变更。";
            return available()??Seat.Reason(p)??launch();
        };
    }
}
