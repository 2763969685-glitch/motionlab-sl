using System;
using System.Text;
using SkyDuel;

internal static class FlightChecks
{
    private static int checks, peak;
    private static void Check(bool condition,string message)
    {
        if(!condition) throw new InvalidOperationException(message);
        checks++;
    }
    private static Match Straight()
    {
        var m=new Match();
        m.Pilots[0].P=default;
        m.Pilots[1].P=new V(0,0,210);
        m.Pilots[1].Nose=default;
        return m;
    }
    private static void Fly(Match m,FlightControls controls,int ticks)
    {
        for(int i=0;i<ticks;i++) { controls.BeforeTick(m,0); m.Tick(default,default); }
    }
    internal static void Run()
    {
        var c=new FlightControls();
        var m=Straight();
        Check(c.Button(m,0,true,true)!=null && c.Held,"press arms");
        Fly(m,c,60);
        Check(c.Button(m,0,false,true)!=null && !c.Held,"release cancels");
        Fly(m,c,12);
        Check(m.CanPulse(0) && m.Pilots[0].Shots==0,"cancel is not buffered");
        c.Button(m,0,true,true);
        Check(!c.Held && c.Button(m,0,true,true)==null,"press when full and duplicate");
        Fly(m,c,1);
        Check(m.Pilots[0].Shots==1 && m.Pilots[0].Points==1,"successful press");
        var hud=new FlightHud();
        string Draw(int side)=>hud.Draw(m,side,default,0,false,2,0,false,false,0);
        Check(Draw(0).Contains("对手护盾 -1") && Draw(1).Contains("受击") && Draw(1).Contains("FFF0C1"),"event perspective and ghost");
        Fly(m,c,290);
        Check(m.Pilots[0].Shots==1 && !Draw(1).Contains("FFF0C1"),"no repeat and trail cleared");
        c=new FlightControls(); m=Straight();
        c.Button(m,0,true,false);
        Fly(m,c,69);
        Check(m.Pilots[0].Shots==0 && m.CanPulse(0),"held respects exact charge boundary");
        Fly(m,c,1);
        Check(m.Pilots[0].Points==1 && !c.Held,"hold auto-consumed once");
        c.Request(m,0,Move.Burst,true,out bool started);
        string cool=c.Request(m,0,Move.Curve,true,out bool changed);
        Check(started && !changed && cool.Contains("共用冷却"),"explain shared cooldown");
        Check(!String.IsNullOrEmpty(c.Request(m,0,Move.Pulse,false,out bool early)) && !early,"countdown feedback");
        m=Straight(); c=new FlightControls();
        Fly(m,c,69);
        c.Button(m,0,true,true);
        m.Activate(1,Move.Burst); Fly(m,c,1);
        Check(Draw(0).Contains("对手闪避") && Draw(1).Contains("闪避成功") && !Draw(1).Contains("FFF0C1"),"no fake hit");
        Check(FlightHud.Direction(new Aim(358,0),new Aim(2,0))=="正前方","north crossing");
        Check(FlightHud.Direction(default,new Aim(-154,24)).Contains("左后"),"rear cue");
        Check(FlightHud.Direction(default,new Aim(36,-9))=="右下方","diagonal cue");
        m=Straight(); c=new FlightControls();
        c.Assistance(true); Fly(m,c,70);
        Check(m.Pilots[0].Shots==1 && m.Pilots[0].Points==1,"guided shot");
        c.Assistance(false); Fly(m,c,290);
        Check(m.Pilots[0].Shots==1,"return to manual");
        m=Straight(); c.Assistance(true); m.Pilots[1].Progress=.82;
        Fly(m,c,1); Check(m.Pilots[0].Shield,"guided roll");
        m=Straight(); m.Pilots[0].Nose=new Aim(180,0);
        Fly(m,c,1); Check(m.Pilots[0].Mode==Move.Curve,"guided turn");
        string hangar=string.Format(FlightHud.Hangar(true),"J","K","M1","V","Del","L");
        Check(hangar.Contains("M1") && hangar.Contains(".skyduel easy") && !hangar.Contains("{"),"hangar format");
        m=new Match();
        for(int i=0;i<5400 && !m.Ended;i++)
        {
            m.Tick(m.Computer(0),m.Computer(1));
            if(i%4!=0) continue;
            for(int side=0;side<2;side++)
            {
                string frame=Draw(side);
                peak=Math.Max(peak,Encoding.UTF8.GetByteCount(frame));
                if(!frame.StartsWith("<line-height=0><voffset=") || !frame.EndsWith("</line-height>") ||
                    frame.Contains("NaN") || frame.Contains("Infinity")) throw new Exception("bad HUD");
            }
        }
        Check(peak<=1200,"HUD exceeds budget at "+peak+" bytes");
        Console.WriteLine($"OK: {checks} input and HUD checks, peak {peak} UTF-8 bytes");
    }
}
