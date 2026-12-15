using System;
using SkyDuel;

internal static class RivalChecks
{
    private static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }

    internal static void Run()
    {
        Check(new Match().Difficulty==Difficulty.Standard,"default opponent");
        int previousScore=-1,previousTime=0;
        foreach(Difficulty level in new[]{Difficulty.Cadet,Difficulty.Standard,Difficulty.Ace})
        {
            int score=0,time=0,longest=0;
            for(int side=0;side<2;side++)
            for(int route=0;route<6;route++)
            {
                var m=new Match{Difficulty=level,Pattern=route};
                var controls=new FlightControls();
                controls.Assistance(true);
                var fixedView=new Aim(180*side+14.47,0);
                while(m.Frame<105)
                {
                    controls.BeforeTick(m,side);
                    Aim ai=m.Computer(1-side);
                    m.Tick(side==0?fixedView:ai,side==0?ai:fixedView);
                }
                Check(m.Pilots[side].Shots==1,"assisted opening within 1.75 s");

                // Same manual player, 200 ms reaction time, no special moves.
                m=new Match{Difficulty=level,Pattern=route};
                int last=0;
                while(!m.Ended)
                {
                    Aim player=m.Relative(side).Bearing;
                    Aim ai=m.Computer(1-side);
                    if(m.CanPulse(side) && m.Frame-m.Pilots[side].ChargedAt>=12)
                        m.Activate(side,Move.Pulse);
                    m.Tick(side==0?player:ai,side==0?ai:player);
                    longest=Math.Max(longest,m.Frame-last);
                    if(m.Frame==m.TagFrame) last=m.Frame;
                }
                Check(m.Winner==side,"accurate player can win from either seat");
                score+=m.Pilots[1-side].Points;
                time+=m.Frame;
            }
            Check(longest<=30*Match.Hz,"extended scoreless circling");
            Check(score>previousScore && time>previousTime,"difficulty progression");
            previousScore=score;
            previousTime=time;
            Console.WriteLine($"{level} (12 games): rival {score/12d:F2}, mean {time/12d/Match.Hz:F1}s, longest gap {longest*Match.Step:F1}s");
        }
    }
}
