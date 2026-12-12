using System;
using SkyDuel;

internal static class Checks
{
    private static int count;
    static void Check(bool condition,string reason)
    {
        if(!condition) { Console.Error.WriteLine("FAIL: "+reason); Environment.Exit(1); }
        count++;
    }
    static Match Chase()
    {
        var m=new Match();
        m.Pilots[0].P=new V(0,0,-110);
        m.Pilots[1].P=new V(0,0,110);
        m.Pilots[1].Nose=new Aim(0,0);
        return m;
    }
    static void Run(Match m,int frames)
    {
        for(int i=0;i<frames;i++) m.Tick(default,default);
    }
    static void ContestedPulse(bool dodgeFirst)
    {
        var m=Chase();
        Run(m,69);
        if(dodgeFirst) Check(m.Activate(1,Move.Burst),"early roll accepted");
        Check(m.Activate(0,Move.Pulse),"pulse submitted against last completed frame");
        if(!dodgeFirst) Check(m.Activate(1,Move.Burst),"late roll accepted");
        Run(m,1);
        var a=m.Pilots[0];
        Check(!a.PulseHit && a.PulseFrame==70 && m.LastTag==-1 && a.Rest>3,"same-tick roll blocks");
        Check(m.Health(0)==5 && m.Health(1)==5 && !a.Charged && !a.PulseQueued,"blocked pulse consumed");
    }
    static void Main()
    {
        Check(Aim.Delta(359,2)==3 && Aim.Delta(2,359)==-3,"yaw wrapping");
        var m=Chase();
        Check(!m.Activate(0,Move.Pulse) && !m.Pilots[0].Activate(Move.Pulse),"cannot start with pulse");
        Run(m,68);
        Check(m.Pilots[0].Points==0 && m.Pilots[0].Progress>.95,"hold incomplete");
        Check(!m.Activate(0,Move.Pulse),"premature input is not buffered");
        m.Tick(default,default);
        Check(m.Pilots[0].Charged && m.CanPulse(0) && !m.CanPulse(1),"ready cue");
        Run(m,96);
        Check(m.Pilots[0].Points==0 && m.Pilots[0].Progress==1 && m.LastTag==-1,"tracking alone never scores");
        Check(m.Activate(0,Move.Pulse) && !m.Activate(0,Move.Pulse) && !m.CanPulse(0),"submit only one pulse");
        Check(m.Health(1)==5 && m.Pilots[0].PulseFrame<0,"no immediate score");
        m.Tick(default,default);
        Check(m.Pilots[0].Points==1 && m.LastTag==0 && m.Pilots[1].Points==0,"pulse");
        Check(m.Health(0)==5 && m.Health(1)==4 && m.Pilots[0].PulseHit && m.Pilots[0].PulseFrame==m.Frame,"feedback");
        Check(!m.Activate(0,Move.Pulse) && m.Activate(0,Move.Curve),"pulse and turn cooldowns are independent");
        Run(m,185);
        Check(!m.Pilots[0].Tracking && m.Pilots[0].Points==1,"cooldown");
        ContestedPulse(true);
        ContestedPulse(false);
        m=Chase();
        Run(m,69);
        m.Pilots[1].P+=new V(64,0,0); // edge of ring, still inside the drift window
        Run(m,Match.GraceFrames);
        Check(m.CanPulse(0) && !m.Pilots[0].Tracking,"full charge survives brief drift");
        Run(m,1);
        Check(!m.CanPulse(0) && !m.Activate(0,Move.Pulse),"edge grace expires");
        m=Chase();
        Run(m,69);
        m.Pilots[1].P+=new V(120,0,0);
        Run(m,1);
        Check(!m.CanPulse(0),"large break cancels readiness immediately");
        m=Chase();
        Run(m,69);
        m.Activate(1,Move.Burst);
        Run(m,1);
        Check(!m.CanPulse(0) && !m.Activate(0,Move.Pulse),"active roll blocks readiness");
        m=Chase();
        for(int i=0;i<55;i++) m.Tick(default,default);
        Check(m.Activate(1,Move.Burst) && !m.Activate(1,Move.Curve),"mutually exclusive");
        for(int i=0;i<45;i++) m.Tick(default,default);
        Check(m.Pilots[1].Shield && m.Pilots[0].Progress==0,"burst shield");
        Check(m.Pilots[1].Speed>130 && m.Pilots[1].Roll>170,"burst animation");
        for(int i=0;i<317;i++) m.Tick(default,default);
        Check(m.Activate(1,Move.Curve),"recharge");
        m.Pilots[1].P=default;
        m.Pilots[1].Nose=default;
        for(int i=0;i<26;i++) m.Tick(default,new Aim(90,0));
        Check(m.Pilots[1].Nose.Heading>50 && m.Pilots[1].Speed<70,"curve");
        m=new Match();
        m.Pilots[0].P=new V(0,0,-200); m.Pilots[1].P=new V(0,0,200);
        m.Pilots[0].Points=m.Pilots[1].Points=4;
        for(int i=0;i<69;i++) m.Tick(default,new Aim(180,0));
        Check(m.Activate(1,Move.Pulse) && m.Activate(0,Move.Pulse),"simultaneous input");
        m.Tick(default,new Aim(180,0));
        Check(m.Ended && m.Winner==-1 && m.LastTag==2 && m.Frame==70 && m.Health(0)==0 && m.Health(1)==0,"simultaneous 5:5");
        Check(!m.Activate(0,Move.Curve) && !m.Activate(0,Move.Pulse),"closed match input");
        m=Chase();
        m.Pilots[0].Points=4;
        Run(m,69);
        Check(m.Activate(0,Move.Pulse),"deciding pulse");
        Run(m,6);
        Check(m.Winner==0 && m.Frame==70,"first to five");
        m=Chase();
        m.Pilots[0].P=new V(0,0,-350);m.Pilots[1].P=new V(0,0,350);
        for(int i=0;i<80;i++) m.Tick(default,default);
        Check(!m.Pilots[0].Tracking && m.Pilots[0].Progress==0,"out of range");
        m=new Match();
        m.Pilots[1].Points=2;
        for(int i=0;i<Match.Seconds*Match.Hz+30;i++)
        {
            m.Pilots[0].Rest=m.Pilots[1].Rest=10;
            m.Tick(new Aim(15,90),new Aim(175,-90));
        }
        Check(m.Ended && m.Winner==1 && m.Frame==5400 && m.Remaining==0,"timed win");
        m=new Match();
        while(!m.Ended) m.Tick(m.Relative(0).Bearing,m.Relative(1).Bearing);
        Check(m.Winner==-1 && m.Frame==5400 && m.Health(0)==5 && m.Health(1)==5,"no pulse inputs means no shield loss");
        m=new Match();
        while(!m.Ended) m.Tick(default,m.Computer(1));
        Check(m.Winner==1 && m.Health(0)<5 && m.Health(1)==5,"computer actively contests a solo match");
        Random random=new(1781);
        int rounds=0;
        for(int j=0;j<96;j++)
        {
            m=new Match();
            Aim a=default,b=default;
            while(!m.Ended)
            {
                if(m.Frame%75==0)
                {
                    a=new Aim(random.Next(-180,181),random.Next(-90,91));
                    b=new Aim(random.Next(-180,181),random.Next(-90,91));
                    m.Activate(0,(Move)random.Next(1,3));
                    if(j%2==0) m.Activate(1,(Move)random.Next(1,3));
                }
                if(m.Frame%9==0)
                {
                    m.Activate(0,Move.Pulse);
                    if(j%2==0) m.Activate(1,Move.Pulse);
                }
                m.Tick(a,j%2==0?b:m.Computer(1));
                foreach(Pilot p in m.Pilots)
                {
                    Check(p.P.Radius<830 && Math.Abs(p.P.Y)<300 && !double.IsNaN(p.Bank),"bounds");
                    Check(p.Speed>=57.99 && p.Speed<=144.01 && p.Progress>=0 && p.Progress<=1,"limits");
                    Check(!p.PulseQueued && p.Points>=0 && p.Points<=Match.Goal,"no repeated pulses");
                }
            }
            rounds++;
        }
        Console.WriteLine("OK: "+count+" assertions, "+rounds+" random matches");
        for(int s=0;s<2;s++)
        {
            m=new Match();
            while(!m.Ended)
            {
                Aim human=m.Relative(s).Bearing;
                Aim ai=m.Computer(1-s);
                if(m.CanPulse(s) && m.Frame-m.Pilots[s].ChargedAt>=12) m.Activate(s,Move.Pulse);
                m.Tick(s==0?human:ai,s==0?ai:human);
            }
            Console.WriteLine("Manual pulse test, human slot "+s+"  GOC shield "+m.Health(0)+" - S9 shield "+m.Health(1)+"  "+m.Elapsed.ToString("F2")+"s");
            Check(m.Winner==s,"accurate human should win");
        }
    }
}

