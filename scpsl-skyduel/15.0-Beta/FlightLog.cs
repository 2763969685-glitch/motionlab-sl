using System;
using System.Globalization;

namespace SkyDuel;

// Session-only, keyed by the live player in the lobby. Never write identities
// or scores to disk. Each side, AI level and control scheme has its own record.
internal sealed class FlightLog
{
    private readonly int[] bestTicks=new int[12];
    internal Difficulty Level {get;private set;}=Difficulty.Standard;
    internal int LastSide {get;private set;}=-1;
    internal bool LastAssist {get;private set;}
    internal string LastResult {get;private set;}="";
    internal int Runs {get;private set;}
    internal int Streak {get;private set;}
    internal bool HasRun=>LastSide>=0;
    internal void Cycle()=>Select((Difficulty)(((int)Level+1)%3));
    internal void Select(Difficulty level)
    {
        if((uint)level>2) throw new ArgumentOutOfRangeException(nameof(level));
        Level=level;
    }
    internal string Complete(Match game,int side,bool assisted)
    {
        if(!game.Ended || (uint)side>1) throw new InvalidOperationException("No finished solo round");
        LastSide=side;
        LastAssist=assisted;
        Runs++;
        bool won=game.Winner==side;
        Streak=won?Streak+1:0;
        LastResult=(won?"胜":game.Winner<0?"平":"负")+$"   {game.Health(side)} – {game.Health(1-side)}";
        int index=(int)game.Difficulty*4+side*2+(assisted?1:0);
        int old=bestTicks[index];
        bool record=won && (old==0 || game.Frame<old);
        if(record) bestTicks[index]=game.Frame;
        string result=$"本次连接   {Runs} 局   ·   {Streak} 连胜";
        if(record && old>0) result+="   ·   刷新纪录";
        if(bestTicks[index]>0) result+="   ·   最快 "+(bestTicks[index]*Match.Step).ToString("0.00",CultureInfo.InvariantCulture)+"s";
        return result;
    }
}