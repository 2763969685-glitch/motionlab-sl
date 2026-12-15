using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

namespace SkyDuel;

public sealed partial class DuelPlugin
{
    // Numeric order is part of the saved SL bindings; keep existing IDs stable.
    private enum ActionKey { Boost,Turn,Pulse,View,Leave,Light }
    private static readonly string[] ActionNames={"翻滚 / 自由之鸟","盘旋 / 女武神","脉冲","视角 / 邀请","退格","亮度"};
    private readonly Dictionary<Player,int> lastKey=new();
    private readonly Dictionary<Player,float> nextSync=new();
    private PilotKeys keys=new(-1);
    private Player? easyStart;
    private readonly Dictionary<Player,FlightLog> flightLogs=new();
    private FlightLog Book(Player p)
    {
        if(!flightLogs.TryGetValue(p,out var book)) flightLogs[p]=book=new FlightLog();
        return book;
    }
    private bool AtMenu(Player p)=>Available(p) && active==null && guest==null && host==null;
    private bool ChooseLevel(Player p,int index,out string result)
    {
        if(!AtMenu(p)) { result="请在空战服的机库中切换电脑难度。"; return false; }
        var book=Book(p);
        if(index<0) book.Cycle(); else book.Select((Difficulty)index);
        nextMenu=0;
        result="单人对手  ·  "+FlightHud.LevelName(book.Level);
        return true;
    }
    private bool Retry(Player p,out string result)
    {
        if(!AtMenu(p) || !flightLogs.TryGetValue(p,out var record) || !record.HasRun)
        { result="请先打完一局单人对抗。"; return false; }
        return record.LastAssist?Easy(p,record.LastSide,out result):ArcadeAction(p,"solo",record.LastSide,out result);
    }

    private void SyncKeys(Player p)
    {
        float now=Time.realtimeSinceStartup;
        if(nextSync.TryGetValue(p,out float next) && now<next) return;
        nextSync[p]=now+4;
        keys.Sync(p);
    }
    private bool KeyStatus(Player p,out string result)
    {
        SyncKeys(p);
        string last=lastKey.TryGetValue(p,out var id)?"最近收到  "+ActionNames[id]:"尚未收到自定义按键";
        result=last+"。Esc > 设置 > 服务器专属设置 > SkyDuel，绑定按键。单人辅助用 .skyduel easy。";
        return true;
    }
    private void Movement(PlayerMovementStateChangedEventArgs e)
    {
        // Native sneak also works when the client has not assigned SSS keys.
        // Defer the seat teleport until the old movement packet has finished.
        if(!Arcade || active!=null || guest!=null || easyStart!=null || !Available(e.Player)) return;
        if(IsSneaking(e)) easyStart=e.Player;
    }
    private void StartPending()
    {
        var p=easyStart;
        easyStart=null;
        if(p==null || p.IsDestroyed || active!=null || guest!=null || !Available(p)) return;
        if(!Easy(p,0,out var response)) InputHint(p,response);
    }
    private bool Easy(Player p,int team,out string result)
    {
        if(active==null && !ArcadeAction(p,"solo",team,out result)) return false;
        if(active==null || !active.Assist(p,true)) { result="辅助飞行仅限自己的单人对局。"; return false; }
        result="辅助已开启。用鼠标跟随光框，电脑代管脉冲、闪避和急转。输入 .skyduel manual 改为手动。";
        return true;
    }

    private void PressKey(Player p,int id,bool down)
    {
        if(p==null || p.IsDestroyed || (uint)id>=ActionNames.Length) return;
        var key=(ActionKey)id;
        if(!down && key!=ActionKey.Pulse) return;
        try
        {
            bool playing=Playing(p);
            if(down && (playing || Available(p) || p==guest || p==host)) lastKey[p]=id;
            if(key==ActionKey.Pulse)
            {
                if(playing) active!.PulseButton(p,down);
                else if(down && AtMenu(p) && Time.realtimeSinceStartup>=nextRetry && !Retry(p,out _))
                    InputHint(p,"按选机键开始，或按潜行键进入单人辅助模式。");
                return;
            }
            if(key==ActionKey.Leave) { Client(p,"leave",out _); return; }
            if(key==ActionKey.Light)
            {
                if(playing) CycleLight(p);
                else if(AtMenu(p)) ChooseLevel(p,-1,out _);
                return;
            }
            if(playing)
            {
                if(key==ActionKey.View) active!.SwitchView(p);
                else active!.Activate(p,key==ActionKey.Boost?Move.Burst:Move.Curve);
                return;
            }
            if(active!=null) return;
            if(p==guest && key==ActionKey.View)
            {
                if(!Client(p,"join",out var text)) InputHint(p,text);
                return;
            }
            if(!Available(p) || guest!=null) return;
            if(!ArcadeAction(p,key==ActionKey.View?"vs":"solo",key==ActionKey.Turn?1:0,out var response))
                InputHint(p,response);
        }
        catch(Exception ex) { Log.Error("[SkyDuel] Input: "+ex); if(Playing(p)) Stop(); }
    }
}