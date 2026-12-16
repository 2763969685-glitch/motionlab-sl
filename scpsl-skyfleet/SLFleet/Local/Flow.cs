using System;
using System.Collections.Generic;
using System.Linq;
using SkyDuel;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

public sealed partial class FleetPreview {
    float allAt;
    void GameStep(float now){
        AirRun.Drain();
        Welcome(now);
        Showcase(now);
        if(now>=nextCheck){
            nextCheck=now+.4f;
            foreach(var c in crew.Values.ToArray()){
                var player=c.Player;
                if(player.IsDestroyed){Depart(player,false);continue;}
                if(player.LifeId!=c.Life||!player.IsAlive){DropLife(player);continue;}
                if(air?.Flying(player)!=true)PlaceBehind(c,false);
            }
        }
        if(phase==State.Lobby){
            int count=crew.Values.Count(c=>c.Ready);
            if(count==0){waitUntil=allAt=0;}
            else{
                if(waitUntil==0)waitUntil=now+12;
                if(count!=crew.Count)allAt=0;else if(allAt==0)allAt=now+1.75f;
                if(now>=welcomeEnd&&((allAt>0&&now>=allAt)||now>=waitUntil))LockTeams();
            }
        }else if(phase==State.Preparing){
            // Spread the initial network objects over multiple server frames.
            if(pending.Count>0&&now>=nextCreate){
                var c=pending.Dequeue();
                if(!c.Ready||!crew.ContainsKey(c.Player)){CancelStart("编队已变更",true);return;}
                if(!air.Join(c.Player,c.FlightType,out var info,c.Planned)){
                    c.Ready=false;Notify(c,info,3);CancelStart("有成员暂时无法出发");return;
                }
                c.Slot=air.SeatOf(c.Player);
                air.SetKeys(c.Player,c.UsedKeys);
                air.SeatLabel(c.Player,(c.Side==Recon.Team(c.Type)?"":"跨队　")+(c.Side==0?"GOC　":"基金会　")+PilotRoster.Names[c.Type]+"　/　"+labels[c.FlightType]);
                nextCreate=Time.realtimeSinceStartup+.115f;
            }
            if(air.Pump()&&pending.Count==0){
                phase=State.Countdown;lastSecond=-1;
                deadline=Time.realtimeSinceStartup+3.25f;air.Arm(deadline);
                Announce("编队就绪　"+(night?"雨夜":"晴昼")+"　"+air.Game.Width+"v"+air.Game.Width+"　"+frozen.Count+" 人　"+(air.Game.Size-frozen.Count)+" AI","ready",2);
            }
        }else if(phase==State.Countdown){
            int left=Mathf.CeilToInt(deadline-now);
            if(left<=0){
                phase=State.Playing;ten=stormCue=false;reported=0;
                foreach(var c in frozen){c.Board=false;c.Page=0;air.Board(c.Player,false);}
                Announce("比赛开始　视角转向　W / S 调速　A / D 横移　R 技能　满充点左键","start");
            }else if(left!=lastSecond){
                lastSecond=left;
                if(left<=3)Voice("tick",Competitors());
            }
        }
        if(phase==State.Playing||phase==State.Countdown){
            bool running=air.Update();
            if(phase==State.Playing){
                foreach(var c in frozen)if(c.Slot>=0&&!air.Flying(c.Player)){
                    c.Ready=false;c.Planned=c.Slot=-1;c.Board=false;
                    if(crew.TryGetValue(c.Player,out var live)&&c==live)PlaceBehind(c,true);
                }
            }
            if(!running){Finish(now);return;}
            if(phase==State.Countdown&&air.Count!=frozen.Count){CancelStart("席位变更，重新集合");return;}
            var g=air.Game;
            if(!stormCue&&night&&g.Frame>2*Match.Hz){
                Announce("龙卷风内每 5 秒扣 1 格盾　侦察机可共享方位","storm",4);stormCue=true;
            }
            if(!ten&&g.Remaining<=10){Announce("最后十秒","last",2);ten=true;}
            int points=0;foreach(var pilot in g.Jets)points+=pilot.Points;
            if(points!=reported){reported=points;Voice("score",Competitors());}
        }
        if(phase==State.Results && now>=deadline){
            Voice("return",Competitors());
            foreach(var c in frozen){c.Result="";c.Planned=c.Slot=-1;c.Board=false;}
            frozen.Clear();phase=State.Lobby;waitUntil=allAt=0;nextHud=0;
            Log.Info("[Fleet] Returned to Transit07");
        }
        bool refreshLobby=now>=nextHud;
        if(refreshLobby)nextHud=now+.34f;
        foreach(var c in crew.Values){
            if(!refreshLobby&&!c.HoverChanged)continue;
            c.HoverChanged=false;
            if(c.Player.IsDestroyed||!c.Player.IsReady)continue;
            try{
                if(phase==State.Preparing&&frozen.Contains(c)){
                    Show(c.Player,"<size=28>编队集合　"+air.Count+" / "+frozen.Count+"</size>\n<size=18>"+((c.UsedKeys&8)!=0?"{3}":"R / 退格")+"  取消准备</size>",.73f);
                }else if(air?.Flying(c.Player)!=true && (now>=c.HudAfter||c.Ready||c.Board||c.Until>now))
                    Show(c.Player,LobbyHud(c,now),.76f);
            }catch(Exception e){Log.Warn("[Fleet] Lobby HUD "+e.Message);}
        }
    }
    void LockTeams(){
        waitUntil=allAt=0;pending.Clear();frozen.Clear();
        frozen.AddRange(crew.Values.Where(x=>x.Ready&&!x.Player.IsDestroyed&&x.Player.IsReady).OrderBy(x=>x.Pad));
        if(frozen.Count==0)return;
        foreach(var c in frozen)Dismiss(c);
        int n=frozen.Count;
        int requested=frozen[0].Size;
        int size=WingGame.Seats(n,frozen.All(x=>x.Size==requested)?requested:0);
        int[] seats=WingGame.Assign(frozen.Select(c=>Recon.Team(c.Type)).ToArray(),size);
        for(int j=0;j<n;j++)frozen[j].Planned=seats[j];
        bool rain=frozen.Count(x=>x.Night)*2>n;
        welcomes.Clear();matchId++;phase=State.Preparing;
        SetWeather(rain);
        air=new AirRun(size,rain);
        air.Seated=p=>{if(crew.TryGetValue(p,out var c))LightView(c,true);};
        air.Send=Show;
        air.Sound=(cue,side)=>Voice(cue,frozen.Where(x=>x.Side==side&&x.Slot>=0&&air.Flying(x.Player)).Select(x=>x.Player));
        foreach(var c in frozen){c.Board=false;c.Slot=-1;c.Size=0;pending.Enqueue(c);}
        nextCreate=nextHud=0;
        Log.Info($"[Fleet] Locked match {matchId} humans={n} size={size} rain={rain}");
    }
    void ShutdownFlight(bool completed=false){
        var session=air;air=null;
        try{if(completed)session?.Retire();else session?.Dispose();}finally{if(night)SetWeather(false);}
        pending.Clear();
    }
    void CancelStart(string reason,bool regroup=false){
#if FLEET_QA
        Log.Info($"[TEST] Cancel {phase} {reason} crew={crew.Count} seats={air?.Count}");
#endif
        ShutdownFlight();
        foreach(var c in frozen){
            c.Planned=c.Slot=-1;c.Board=false;if(!regroup)c.Ready=false;
            if(crew.TryGetValue(c.Player,out var live)&&c==live){
                PlaceBehind(c,true);
                if(c.Until<=Time.realtimeSinceStartup)Notify(c,reason,2);
            }
        }
        frozen.Clear();phase=State.Lobby;nextHud=allAt=0;
        waitUntil=regroup&&crew.Values.Any(x=>x.Ready)?Time.realtimeSinceStartup+3:0;
    }
    void AbortMatch(){
        foreach(var c in crew.Values){c.Ready=false;c.Result="";}
        CancelStart("本局已取消，请重新准备。");
    }
    void Finish(float now){
        var g=air.Game;
        if(!g.Ended){CancelStart("本局结束，已回到大厅。");return;}
        string winner=g.Winner<0?"平局":g.Winner==0?"自由之鸟获胜":"女武神获胜";
        Announce(winner,g.Winner<0?"draw":g.Winner==0?"goc":"foundation",4);
        foreach(var c in frozen){
            if(c.Slot<0||!crew.TryGetValue(c.Player,out var live)||c!=live)continue;
            c.Ready=false;c.Board=false;
            int i=c.Slot;
            string result=g.Winner<0?"平局":g.Winner==c.Side?"胜利":"惜败";
            string last=FlightHud.Events(g,i);
            c.Result=$"<size=30><color=#8DE4FF>{result}</color>　·　{winner}</size>\n"+
                $"<size=22>剩余护盾　GOC  {g.Total(0)}　/　基金会  {g.Total(1)}</size>\n"+
                $"<size=19>最佳飞行员　{g.Label(g.MVP)} / {PilotRoster.Names[g.Models[g.MVP]]}　{g.Jets[g.MVP].Points} 分</size>\n"+
                $"<size=18>{PilotRoster.Names[c.FlightType]}　{labels[c.FlightType]}　个人 {g.Jets[i].Points} 分　防护 {g.Dodged[i]}　技能 {g.Uses[i]} 次</size>"+
                (last==""?"":"\n<size=18>"+last+"</size>");
        }
        ShutdownFlight(true);phase=State.Results;deadline=now+7;nextHud=0;
        foreach(var c in crew.Values)if(c.Result.Length>0)PlaceBehind(c,true);
        Log.Info($"[Fleet] Results match={matchId} winner={g.Winner} frame={g.Frame}");
    }
}
