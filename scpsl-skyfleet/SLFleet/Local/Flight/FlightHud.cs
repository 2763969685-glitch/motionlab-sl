using System;
using UnityEngine;
namespace SkyDuel;

internal static class FlightHud {
    const string Ice="8CDEFF",White="F1F5F8",Mint="8AF3C9",Gold="FFD184",Grey="BDD5DC",Alert="FF9976";
    static string Tint(string color,string text)=>HudLayout.Tint(color,text);
    static string Clock(double x)=>Math.Max(.1,Math.Ceiling(x*10)/10).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"s";
    static string CellColor(bool active,bool cooling)=>active?Mint:cooling?Grey:White;

    // Keep the original spacing but emit only one colour tag per run.
    struct ColorLine {
        string prefix,tone,run;
        internal void Add(string value,string color,string gap="    "){
            if(tone==color){run+=gap+value;return;}
            if(tone!=null)prefix=ToString()+gap;
            tone=color;run=value;
        }
        public override string ToString()=>tone==null?"":prefix+Tint(tone,run);
    }

    // ResolvePair lasts one simulation tick. Retain each event across HUD samples,
    // even if the next target is already selected or this was the final tick.
    internal static string Events(WingGame g,int i){
        var first=Feedback(g,i,out var second);
        return first.Length==0?second:second.Length==0?first:first+"\n"+second;
    }
    static string Feedback(WingGame g,int i,out string support){
        bool Recent(int tick)=>g.Frame>=tick&&g.Frame-tick<75;
        var score=new ColorLine();
        var p=g.Jets[i];
        if(Recent(p.PulseFrame)){
            if(p.PulseHit)score.Add("脉冲命中  ·  得分 +1",Mint);
            else score.Add(g.Deflected[i]==1?"对方翻滚闪避":g.Deflected[i]==2?"对方护航抵消":"脉冲未得分",Gold);
        }
        if(Recent(g.LastLost[i])){
            int contacts=g.LostAmount[i]-(p.LastStormLoss==g.LastLost[i]?1:0);
            if(contacts>0)score.Add("护盾 −"+contacts,Alert);
        }
        if(Recent(p.LastStormLoss))score.Add("龙卷风  ·  护盾 −1",Alert);
        var help=new ColorLine();
        if(Recent(g.LastRoll[i]))help.Add("翻滚闪避",Mint);
        if(Recent(g.LastBlock[i]))help.Add("护航抵消",Mint);
        if(Recent(g.Healed[i]))help.Add("补给 +1",Mint);
        if(g.SkillReady[i]>0&&Recent(g.SkillReady[i])&&g.Wait(i)==0)help.Add(g.SkillName(i)+"就绪",Mint);
        if(Recent(g.MoveReadyAt[i])&&p.Cooldown==0)help.Add("机动就绪",Mint);
        support=help.ToString();return score.ToString();
    }
    static string Warning(WingGame g,int i){
        if(g.Hp[i]<=0)return "";
        string text=g.Jets[i].Returning?"超出空域 · 自动回航":"";
        int t=g.Threat(i);
        if(t>=0){
            var j=g.Jets[t];
            if(j.Tracking&&j.Progress>=.32&&(!g.Rain||Recon.Nearby(j.P-g.Jets[i].P))){
                string action=g.Jets[i].Shield?"翻滚保护中":g.Guarded(i)?"临时盾保护中":
                    g.Jets[i].Cooldown<=0?"翻滚闪避":"改变航向";
                text+=(text==""?"":"    ")+"被追踪  "+(int)(j.Progress*100)+"%   ·   "+action;
            }
        }
        if(text==""&&g.Scan.Active(g,1-i%2))text="对方侦察生效";
        if(text==""&&g.Hp[i]==1)text="护盾仅剩 1 格";
        return text==""?"":Tint(Alert,text);
    }
    internal enum LockState{Hidden,Recovering,Rolling,Near,Far,Seeking,Charging,Ready}
    internal static LockState Lock(WingGame g,int i){
        var p=g.Jets[i];var other=g.Jets[g.Focus[i]];
        V delta=other.P-p.P;
        if(g.Rain&&!Recon.Nearby(delta))return LockState.Hidden;
        if(p.Rest>1e-9)return LockState.Recovering;
        if(other.Shield)return LockState.Rolling;
        if(delta.Length<Match.MinRange)return LockState.Near;
        if(delta.Length>Match.Range)return LockState.Far;
        return p.Charged?LockState.Ready:p.Tracking?LockState.Charging:LockState.Seeking;
    }
    internal static string Blocked(LockState state)=>state switch {
        LockState.Hidden=>"雨幕遮蔽  ·  视距 205 m",
        LockState.Recovering=>"脉冲恢复中",
        LockState.Rolling=>"目标翻滚保护中",
        LockState.Near=>"距离过近  ·  拉开至 14 m",
        LockState.Far=>"接近至 520 m 内",
        LockState.Charging=>"尚未充满  ·  变绿后再点",
        LockState.Ready=>"目标已离场",
        _=>"用准星对准黄框"
    };
    static string Guide(WingGame g,int i,LockState state,string bearing,string pulse){
        var p=g.Jets[i];
        if(state==LockState.Ready)return g.Guarded(g.Focus[i])?"目标有临时盾  ·  可抵消脉冲":"已锁定  ·  点一次 "+pulse;
        if(state==LockState.Charging)return "保持准星对准蓝框";
        if(state==LockState.Hidden&&Recon.Scout(g.Models[i])&&g.Wait(i)==0)return "使用侦察共享方位";
        if(state==LockState.Seeking&&bearing.Contains("后"))return p.Cooldown<=0?"目标在后方  ·  可急转":"转动视角找回目标";
        return Blocked(state);
    }
    internal static string Text(WingGame g,int slot,int i,string bearing,bool board,bool compact,float countdown,
        string note,int page=0,string team="",int keys=0,string shared="",string wind=""){
        string Key(int k,string fallback)=>(keys&(1<<k))==0?fallback:"{"+k+"}";
        string pulse=Key(7,"左键");
        string clock=$"{g.Remaining/60:00}:{g.Remaining%60:00}";
        var h=new HudLayout();
        if(countdown>0||board)
            h.Row(719,"<size=22>"+Tint(Ice,"GOC   "+g.Total(0))+"　　 "+clock+" 　　"+Tint(White,g.Total(1)+"   基金会")+"</size>");
        if(countdown>0){
            if(team.Length>0)h.Row(649,"<size=21>"+team+"</size>");
            h.Row(598,(g.Rain?"雨夜":"晴昼")+"    /    "+Tint(Mint,g.SkillName(slot))+"    "+AircraftInfo.Effect(g.Models[slot],g.Rain));
            h.Row(483,"<size=42><b>"+Math.Min(3,Mathf.CeilToInt(countdown))+"</b></size>");
            h.Row(156,"视角转向    W 加速   S 减速   A / D 横移");
            h.Row(106,Tint(Mint,"准星对准黄框    蓝框充能    绿框点 "+pulse));
            h.Row(56,Key(3,"R")+" / "+Key(6,"退格")+"  取消准备");
            return h.ToString();
        }
        var p=g.Jets[i];
        bool watching=slot!=i;
        string warning=Warning(g,slot);
        var events=Feedback(g,slot,out var support);
        int wait=g.Wait(i),j=g.Focus[i];
        string skill=g.SkillName(i)+(wait==0?" 就绪":" "+wait+"s");
        if(g.Frame<g.FocusUntil[i])skill="聚焦  "+Clock((g.FocusUntil[i]-g.Frame)*Match.Step);
        if(board){
            int pages=(g.Size+15)/16;page=Math.Max(0,Math.Min(page,pages-1));
            h.Row(663,"编队    /    护盾    /    个人得分");
            for(int side=0;side<2;side++){
                if(side==0)h.Left();else h.Right();
                for(int row=page*16+side;row<Math.Min(g.Size,page*16+16);row+=2){
                    string label=(row==slot?"› ":"")+g.Label(row)+" / "+PilotRoster.Short(g.Models[row])+"　"+g.Hp[row]+"　"+g.Jets[row].Points;
                    h.Row(615-row%16/2*38,label,row==slot?Mint:g.Hp[row]==0?"98A6B3":side==0?Ice:White);
                }
                h.End();
            }
            h.Row(295,watching?"同队观战  "+g.Call(i):"护盾 "+g.Hp[i]+"    "+skill+"    "+bearing);
            h.Row(255,warning);
            if(g.Rain && p.StormTicks>0)h.Row(215,Tint(Alert,"龙卷风   "+Clock(p.StormSecondsLeft)+" 后扣 1 格"));
            h.Row(175,events);
            h.Row(135,support);
            if(note.Length>0)h.Row(95,Tint(Gold,note));
            h.Row(48,(page+1)+"/"+pages+"　"+Key(5,"M")+(page+1<pages?" 下一页":" 收起计分板"));
            return h.ToString();
        }
        string own=i%2==0?Ice:White,other=i%2==0?White:Ice;
        string squad=i%2==0?"自由之鸟":"女武神",foe=i%2==0?"女武神":"自由之鸟";
        V delta=g.Jets[j].P-p.P;
        var state=Lock(g,i);
        bool visible=state!=LockState.Hidden;
        void Meter(int y,string title,double value,string label,string tint){
            const int units=18;
            int n=(int)Math.Round(Math.Min(1,Math.Max(0,value))*units);
            string bar=(n==0?"":Tint(tint,new string('█',n)))+(n==units?"":Tint("4D6679",new string('█',units-n)));
            h.Row(y,"<b>"+title+"</b>       "+Tint(tint,label));
            h.Row(y-23,"<size=9><mspace=9>"+bar+"</mspace></size>");
        }
        int hp=g.Hp[i];
        int fading=g.Frame-g.LastLost[i]<24?Math.Min(Match.Goal-hp,g.LostAmount[i]):0;
        string shields="<mspace=25>"+(hp==0?"":Tint(own,new string('■',hp)))+
            (fading==0?"":Tint(Alert,new string('■',fading)))+new string('□',Match.Goal-hp-fading)+"</mspace>";
        // TMP offsets are measured up from SL's hint anchor, near the bottom of
        // the screen. Keep the footer above it and leave the centre for the rig.
        h.Row(719,"<size=31><b>"+Tint(g.Remaining<=10?Alert:White,clock)+"</b></size>");
        if(watching)h.Row(670,Tint(Ice,"同队观战   /   "+g.Label(i)));
        else if(g.Remaining<=10)h.Row(670,Tint(Gold,"最后十秒"));
        else if(g.Frame<Match.Hz*6)h.Row(670,"准星对准黄框   ·   蓝框充能   ·   绿框点 "+pulse);
        if(!watching&&state==LockState.Ready)
            h.Row(351,Tint(Mint,"<b>已锁定    "+pulse+" 释放</b>"));
        else if(!watching&&state==LockState.Charging)
            h.Row(351,Tint(Ice,"<size=17>充能  "+(int)(p.Progress*100)+"%</size>"));
        h.Row(600,warning);
        h.Row(551,events);
        h.Row(509,support);
        if(note.Length>0)h.Row(464,Tint(Gold,note));
        if(g.Storm is Vortex vortex){
            var offset=vortex.Center-p.P;
            bool inside=p.StormTicks>0;
            string status=inside?(p.Gust>.46?"龙卷风  ·  强上升气流":"龙卷风  ·  侧风")+"   "+Clock(p.StormSecondsLeft)+" 后扣 1 格":"龙卷风";
            h.Row(635,Tint(!inside?Grey:p.StormSecondsLeft<=2?Alert:Gold,status+"    "+(wind.Length>0?wind:Recon.Direction(p.Nose,offset))+"   "+Math.Round(offset.Radius)+" m"));
        }
        string TeamShields(string name,string color,int side)=>
            "<size=21><b>"+Tint(color,name)+"    全队护盾  "+g.Total(side)+"</b></size>";
        h.Left();
        h.Row(719,TeamShields(squad,own,i%2));
        h.Row(677,g.Call(i)+"    "+PilotRoster.Names[g.Models[i]]+"    "+p.Points+" 分");
        // Keep the variable-width name and score off the fixed-width glyph row.
        h.Row(637,"<size=22>"+shields+"</size>");
        if(g.Guarded(i))h.Row(600,Tint(Mint,"临时盾  +"+g.Armor[i]+"    "+Clock((g.GuardUntil[i]-g.Frame)*Match.Step)));
        if(!compact)Meter(415,"空速",p.Speed/150,Math.Round(p.Speed)+" m/s",White);
        if(p.Rest>.001)Meter(340,"恢复",1-p.Rest/Match.Recovery,Clock(p.Rest),Gold);
        else Meter(340,"脉冲",p.Progress,(int)(p.Progress*100)+"%",p.Charged?Mint:Ice);
        Meter(265,"机动",1-p.Cooldown/Pilot.MoveRecovery,p.Cooldown>0?Clock(p.Cooldown):"就绪",p.Cooldown>0?Gold:Mint);
        if(!watching)h.Row(193,Tint(p.Charged?Mint:p.Tracking?Ice:White,Guide(g,i,state,bearing,pulse)));
        if(!watching&&!compact){
            string Held(int bit)=>(p.Input&bit)!=0?Mint:Grey;
            void Pair(int y,string a,int keyA,string b,int keyB){
                string ca=Held(keyA),cb=Held(keyB);
                if(ca==cb)h.Row(y,a+"    "+b,ca);
                else h.Row(y,Tint(ca,a)+"    "+Tint(cb,b));
            }
            Pair(151,"W 加速",Drive.Forward,"S 减速",Drive.Brake);
            Pair(115,"A 左移",Drive.Left,"D 右移",Drive.Right);
        }
        h.End();
        h.Right();
        h.Row(719,TeamShields(foe,other,1-i%2));
        if(!compact&&visible){
            int progress=(int)(g.Jets[j].Progress*100);
            Meter(415,"目标脉冲",g.Jets[j].Progress,progress+"%",progress>=75?Alert:Gold);
        }
        h.Row(340,"<size=20>"+bearing+(visible?"    <b>"+Math.Round(delta.Length)+" m</b>":"")+"</size>");
        if(visible)h.Row(300,Tint(Gold,"关注  "+g.Call(j))+"    护盾  "+g.Hp[j]+"/"+Match.Goal);
        if(shared!="")h.Row(265,Tint(Mint,"侦察共享    "+shared));
        h.Row(193,"<size=20><b>"+Tint(wait==0?Mint:Gold,(watching?"观战":Key(3,"R"))+"   /   "+skill)+"</b></size>");
        if(!compact&&!watching&&g.Frame<Match.Hz*8)
            h.Row(151,"<size=17>"+AircraftInfo.Effect(g.Models[i],g.Rain)+"</size>");
        h.End();
        // TMP highlights span multiple zero-height lines. Use text colour
        // alone for ready, active and recovering actions.
        if(!watching&&!compact){
            var actions=new ColorLine();
            actions.Add(Key(0,"J")+"  翻滚",CellColor(p.Mode==Move.Burst,p.Cooldown>0));
            actions.Add(Key(1,"K")+"  急转",CellColor(p.Mode==Move.Curve,p.Cooldown>0),"       ");
            actions.Add(pulse+"  脉冲",CellColor(p.Charged,p.Rest>0),"       ");
            h.Row(86,"<b>"+actions.ToString()+"</b>");
        }
        h.Row(48,"<size=17>"+Key(2,"V")+(watching?" 切换观战":" 切换关注")+"      "+Key(4,"L")+
            (compact?" 展开":" 精简")+"      "+Key(5,"M")+" 名单      "+Key(6,"退格")+" 离开</size>");
        return h.ToString();
    }
}
