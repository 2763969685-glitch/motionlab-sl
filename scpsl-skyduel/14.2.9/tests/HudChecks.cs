using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Match=SkyDuel.Match;
using MatchTag=System.Text.RegularExpressions.Match;
using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using SkyDuel;

internal static class HudChecks
{
    private static int peak,frames;
    private static readonly Regex Tags=new(@"<([^>]+)>");
    private static readonly Regex Meter=new(@"<mspace=16><#[A-F0-9]{6}>[█─]{10}</color></mspace>");
    private static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }
    private static void Validate(string text,bool full)
    {
        frames++;
        int bytes=Encoding.UTF8.GetByteCount(text);
        peak=Math.Max(peak,bytes);
        Check(bytes<=1200,"panel too large: "+bytes+" "+text);
        Check(Meter.Matches(text).Count==(full?3:0),"three instruments or compact");
        Check(text.Contains("<align=left>")&&text.Contains("<align=right>")&&
              text.Contains("<margin=3%>")&&text.EndsWith("</line-height>"),"anchor groups");
        var stack=new Stack<string>();
        foreach(MatchTag tag in Tags.Matches(text))
        {
            var name=tag.Groups[1].Value.Split('=')[0];
            if(name.StartsWith("/")) Check(stack.Pop()==name.Substring(1),"unbalanced "+name);
            else stack.Push(name.StartsWith("#")?"color":name);
        }
        Check(stack.Count==0,"unclosed TMP scope");
        string localized=string.Format(text,"Shift","T","M1","Q","Esc","F");
        Check(localized.Contains("Shift 闪避") && localized.Contains("T 急转") &&
              localized.Contains("M1 脉冲")&&!localized.Contains("{"),"binding substitution");
    }
    internal static void Run()
    {
        var hud=new FlightHud(); var m=new Match();
        var a=m.Pilots[0];var b=m.Pilots[1];
        a.P=default; b.P=new V(0,0,210); b.Nose=default;
        string Panel(bool held=false,int count=0,float now=4)=>hud.Draw(m,0,default,count,false,2,now,held,false,0);
        var start=Panel(false,3);
        Validate(start,true);
        Check(start.Contains("<voffset=-365>【")&&start.Contains("<voffset=-267><size=16>"),
              "view help must not overlap long bindings");
        Check(start.Contains("准备 3")&&start.Contains("■■■■■")&&start.Contains("1:30"),"opening");
        for(int i=0;i<40;i++) m.Tick(default,default);
        var charge=Panel(true);
        Check(charge.Contains("保持按住") && charge.Contains("57%")&&charge.Contains("91 m/s"),"real speed and tracking");
        while(!m.CanPulse(0)&&m.Frame<72) m.Tick(default,default);
        Check(Panel().Contains("已充满")&&Panel().Contains("100%")&&Panel().Contains("单击{2}"),"armed");
        Check(m.Activate(0,Move.Pulse),"fire"); m.Tick(default,default);
        var hit=Panel();
        Check(hit.Contains("3.2s")&&hit.Contains("◇ 4/5")&&hit.Contains("对手护盾 -1"),"outgoing");
        Check(m.Activate(0,Move.Burst),"evade"); m.Tick(default,default);
        Check(Panel().Contains("6.0s")&&Panel().Contains("<#78E5FF>【↗ {0} 闪避】"),"J active");
        Check(!m.Activate(0,Move.Curve),"shared cooldown");
        a.Cooldown=.40000000000000036;
        Check(Panel().Contains("0.4s"),"tenths at a tick boundary");
        b.Progress=.81; a.PowerTime=0;
        Check(Panel().Contains("对手充能 81%"),"opponent progress");
        Check(!hud.ToggleDetails(),"compact"); var compact=Panel();
        Validate(compact,false);
        Check(compact.Contains("对手充能 81%")&&compact.Contains("护盾")&&compact.Contains(" m"),"compact warning");
        Check(hud.ToggleDetails(),"restore");
        var old=CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("fr-FR");
            hud.Notify("已松开  /  框变绿再点，或按住等充满",4);
            b.PulseFrame=a.PulseFrame=m.Frame; a.PulseHit=b.PulseHit=true;
            b.Points=2;
            var simultaneous=Panel(true);
            Validate(simultaneous,true);
            Check(simultaneous.Contains("双方命中")&&simultaneous.Contains("已松开")&&simultaneous.Contains("0.4s"),"event and keys");
            Check(!Panel(false,0,5).Contains("已松开"),"notice expires");
        }
        finally { CultureInfo.CurrentCulture=old; }

        for(int n=0;n<3;n++)
        {
            m=new Match { Difficulty=(Difficulty)n };
            for(int f=0;f<5400&&!m.Ended;f++)
            {
                m.Tick(m.Computer(0),m.Computer(1));
                if(m.Ended||f%6!=0)continue;
                for(int side=0;side<2;side++)
                {
                    float t=f/60f;
                    hud.Notify("已按下  /  保持按住，充满释放一次",t);
                    Validate(hud.Draw(m,side,new Aim(139,-33),0,side==1,3,t,true,false,0),true);
                }
            }
        }
        // All transient layers may be visible together after a late camera switch.
        m=new Match();
        while(m.Remaining>15) m.Tick(default,default);
        a=m.Pilots[0]; b=m.Pilots[1];
        a.P=default; b.P=new V(0,120,410); a.Speed=138; a.Rest=2.8;
        a.Points=b.Points=3; a.PulseFrame=b.PulseFrame=m.Frame; a.PulseHit=b.PulseHit=true;
        a.Mode=Move.Burst; a.Cooldown=5.6; a.PowerTime=1.4;
        hud.Notify("已松开  /  框变绿再点，或按住等充满",85);
        var late=hud.Draw(m,0,new Aim(171,-30),0,false,1,85,true,false,0);
        Validate(late,true);
        Check(late.Contains("双方命中")&&late.Contains("已松开")&&late.Contains("亮度1")&&
              late.Contains("后方")&&late.Contains("0:15"),"overlapping events late in the match");

        var left=new Player();var right=new Player();
        float before=Time.realtimeSinceStartup;
        var session=new Session(left,0,right);
        int writes=0;
        session.BindHud((who,panel,duration)=>{
            writes++;
            Check(duration==.4f,"refresh interval");
            who.LastHint=string.Format(panel,"R","T","M1","Q","Esc","F");
        });
        try
        {
            session.Begin();
            Check(!session.ToggleHud(new Player(),out _),"spectator");
            Check(session.ToggleHud(left,out _),"pilot switch");
            Time.realtimeSinceStartup+=.2f; Check(session.Tick(),"HUD tick");
            Check(writes==2&&!left.LastHint.Contains("空速")&&right.LastHint.Contains("空速")&&
                   left.LastHint.Contains("R 闪避")&&right.LastHint.Contains("F 亮度"),"isolated, remapped HUD");
        }
        finally { session.Close("test",null);Time.realtimeSinceStartup=before; }
        Check(!session.ToggleHud(left,out _),"closed");
        Console.WriteLine($"OK: flight panel PASS | {frames} detailed/compact frames | peak {peak} UTF-8 bytes");
    }
}
