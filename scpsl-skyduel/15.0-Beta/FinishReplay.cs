using System;

namespace SkyDuel;

// This rolling window contains only simulation poses. Never play back input,
// damage, audio, RNG or role changes. Both seats sample the same timeline.
internal readonly struct FlightPose
{
    internal readonly V Position;
    internal readonly Aim Nose;
    internal readonly double Roll;
    internal FlightPose(Pilot p) { Position=p.P; Nose=p.Nose; Roll=p.Roll; }
    private FlightPose(V pos,Aim nose,double roll) { Position=pos; Nose=nose; Roll=roll; }
    internal static FlightPose Between(FlightPose a,FlightPose b,double t)
    {
        var direction=new Aim(a.Nose.Heading+Aim.Delta(a.Nose.Heading,b.Nose.Heading)*t,
            a.Nose.Climb+(b.Nose.Climb-a.Nose.Climb)*t);
        return new FlightPose(a.Position+(b.Position-a.Position)*t,direction,
                              a.Roll+Aim.Delta(a.Roll,b.Roll)*t);
    }
}

internal readonly struct ReplayShot
{
    internal readonly FlightPose Lead,Other;
    internal readonly V FinishAxis;
    internal readonly float Seconds;
    internal readonly int Winner;
    internal ReplayShot(FlightPose lead,FlightPose other,V axis,float seconds,int winner)
    {
        Lead=lead; Other=other; FinishAxis=axis; Seconds=seconds; Winner=winner;
    }
    internal float Contact=>Seconds-FinishReplay.Approach;
}

internal sealed class FinishReplay
{
    internal const float LiveTail=.68f,Approach=1.55f,Duration=Approach+.64f;
    internal const int History=72;
    private const int Capacity=History+1;
    private readonly FlightPose[] left=new FlightPose[Capacity],right=new FlightPose[Capacity];
    private int count,next;
    internal void Record(Match game)
    {
        left[next]=new FlightPose(game.Pilots[0]);
        right[next]=new FlightPose(game.Pilots[1]);
        next=(next+1)%Capacity;
        if(count<Capacity) count++;
    }
    internal bool Available(Match game)=>count==Capacity && game.Ended && game.Winner>=0 &&
        game.TagFrame==game.Frame && game.Health(1-game.Winner)==0;
    internal ReplayShot Sample(float seconds,int winner)
    {
        if(count<Capacity || (uint)winner>1) throw new InvalidOperationException("No winning clip");
        var lead=winner==0?left:right;
        var other=winner==0?right:left;
        double u=Math.Max(0,Math.Min(1,seconds/Approach));
        // Ease towards the last recorded tick, then hold the scene for the ripple.
        double cursor=History*u*(1.23-.23*u);
        int index=Math.Min(History-1,(int)cursor),a=(next+index)%Capacity,b=(a+1)%Capacity;
        int end=(next+History)%Capacity;
        return new ReplayShot(FlightPose.Between(lead[a],lead[b],cursor-index),
            FlightPose.Between(other[a],other[b],cursor-index),other[end].Position-lead[end].Position,seconds,winner);
    }
}