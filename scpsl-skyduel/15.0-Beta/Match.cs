using System;

namespace SkyDuel;

// Engine-independent simulation. Coordinates and velocities only belong to the game board.
internal readonly struct V
{
    internal readonly double X,Y,Z;
    internal V(double x, double y, double z) { X=x; Y=y; Z=z; }
    public static V operator +(V a,V b) => new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public static V operator -(V a,V b) => new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    public static V operator *(V a,double k) => new(a.X*k,a.Y*k,a.Z*k);
    internal double Dot(V b) => X*b.X+Y*b.Y+Z*b.Z;
    internal double Length => Math.Sqrt(Dot(this));
    internal double Radius => Math.Sqrt(X*X+Z*Z);
    internal Aim Bearing => new(Math.Atan2(X,Z)/Aim.Rad,Math.Atan2(Y,Radius)/Aim.Rad);
}

internal readonly struct Aim
{
    internal const double Rad=Math.PI/180;
    internal readonly double Heading,Climb;
    internal Aim(double heading, double climb) { Heading=heading; Climb=climb; }
    internal V Forward => new(Math.Sin(Heading*Rad)*Math.Cos(Climb*Rad),
         Math.Sin(Climb*Rad), Math.Cos(Heading*Rad)*Math.Cos(Climb*Rad));
    internal static double Delta(double from,double to) => ((to-from)%360+540)%360-180;
}

internal enum Move { Cruise, Burst, Curve, Pulse }

internal sealed class Pilot
{
    internal V P;
    internal Aim Nose;
    internal double Speed=91, Bank, PowerTime, Cooldown, Progress, Rest;
    internal bool Returning, Tracking;
    internal bool PulseQueued, PulseHit;
    internal int PulseFrame=-500, ChargedAt=-500, AlignedAt=-500;
    internal bool Charged=>Progress>=1;
    internal int Points;
    internal Move Mode;
    internal bool Shield => Mode==Move.Burst && PowerTime>.85;
    internal double Roll => Bank+(Mode==Move.Burst?360*Smooth((1.8-PowerTime)/1.16):0);
    internal Pilot(V position,Aim nose) { P=position; Nose=nose; }
    private static double Cap(double a,double min,double max)=>Math.Max(min,Math.Min(a,max));
    private static double Smooth(double x) { x=Cap(x,0,1); return x*x*(3-2*x); }

    internal bool Activate(Move kind)
    {
        if((kind!=Move.Burst && kind!=Move.Curve) || Cooldown>0) return false;
        Cooldown=6; Mode=kind; PowerTime=1.8; return true;
    }
    internal void Advance(Aim target,double dt)
    {
        Cooldown=Math.Max(0,Cooldown-dt); Rest=Math.Max(0,Rest-dt);
        PowerTime=Math.Max(0,PowerTime-dt);
        if(PowerTime<=0) Mode=Move.Cruise;
        if(P.Radius>650) Returning=true;
        else if(P.Radius<480) Returning=false;
        double turnRate=Mode==Move.Curve?139:Mode==Move.Burst?49:83;
        double desired=Mode==Move.Curve?58:Mode==Move.Burst?144:91;
        if(Returning) { target=(P*-1).Bearing; turnRate=144; desired=98; }
        // Ease into the vertical boundaries. Level flight is always possible near a boundary.
        double climb=Cap(target.Climb,-62,62);
        if(P.Y>160) climb=Math.Min(climb,Cap((220-P.Y)*1.1,-38,62));
        if(P.Y< -160) climb=Math.Max(climb,Cap((-220-P.Y)*1.1,-62,38));
        double yaw=Aim.Delta(Nose.Heading,target.Heading);
        double step=turnRate*dt;
        Nose=new Aim(Aim.Delta(0,Nose.Heading+Cap(yaw,-step,step)),
            Nose.Climb+Cap(climb-Nose.Climb,-step*.77,step*.77));
        Bank+=(Cap(-yaw*2,-65,65)-Bank)*(1-Math.Exp(-6*dt));
        Speed+=(desired-Speed)*(1-Math.Exp(-3.8*dt));
        P+=Nose.Forward*(dt*Speed);
    }
}

internal sealed class Match
{
    internal const int Goal=5,Seconds=90,Hz=60;
    internal const double Step=1.0/Hz, Range=520, Hold=1.15, Recovery=3.2;
    internal const int GraceFrames=12;
    private static readonly double Gate=Math.Cos(13*Aim.Rad);
    private static readonly double GraceGate=Math.Cos(19*Aim.Rad);
    internal readonly Pilot[] Pilots={
        new(new V(-56,0,-217),new Aim(0,0)),
        new(new V(56,0,217),new Aim(180,0))
    };
    // Slot zero always represents GOC. Slot one always represents Sigma-9.
    internal int Frame {get;private set;}
    internal double Elapsed=>Frame*Step;
    internal int Remaining=>Math.Max(0,Seconds-Frame/Hz);
    internal bool Ended=>Frame>=Seconds*Hz || Pilots[0].Points>=Goal || Pilots[1].Points>=Goal;
    internal int Winner=>!Ended?-2:Pilots[0].Points==Pilots[1].Points?-1:Pilots[0].Points>Pilots[1].Points?0:1;
    internal int LastTag {get;private set;}=-1;
    internal int TagFrame {get;private set;}=-500;
    internal V Relative(int slot)=>Pilots[1-slot].P-Pilots[slot].P;

    internal int Health(int slot)=>Goal-Pilots[1-slot].Points;
    internal bool CanPulse(int slot)=>!Ended && Pilots[slot].Charged && !Pilots[slot].PulseQueued;
    internal bool Activate(int slot,Move m)
    {
        if(Ended) return false;
        if(m!=Move.Pulse) return Pilots[slot].Activate(m);
        if(!CanPulse(slot)) return false;
        // Use the last completed frame for both seats. A roll submitted in this
        // same input interval can block the pulse, regardless of packet order.
        Pilots[slot].PulseQueued=true;
        return true;
    }
    internal void Tick(Aim a,Aim b)
    {
        if(Ended) return;
        Frame++;
        Pilots[0].Advance(a,Step); Pilots[1].Advance(b,Step);
        // Both pulse outcomes are evaluated before scores change, including the last tick.
        bool first=Resolve(0),second=Resolve(1);
        if(!first&&!second) return;
        if(first) Pilots[0].Points++;
        if(second) Pilots[1].Points++;
        TagFrame=Frame; LastTag=first&&second?2:first?0:1;
    }
    private bool Resolve(int n)
    {
        Pilot p=Pilots[n],other=Pilots[1-n];
        if(p.PulseQueued)
        {
            p.PulseQueued=false;
            p.PulseFrame=Frame;
            p.PulseHit=!other.Shield;
            p.Tracking=false;
            p.Progress=0;
            p.Rest=Recovery;
            return p.PulseHit;
        }
        V delta=other.P-p.P;
        double d=delta.Length, alignment=p.Nose.Forward.Dot(delta);
        bool open=p.Rest<=1e-9 && !other.Shield && d>=14 && d<=Range;
        p.Tracking=open && alignment>=Gate*d;
        if(p.Tracking)
        {
            p.AlignedAt=Frame;
            if(!p.Charged)
            {
                p.Progress+=Step/Hold;
                if(p.Progress>=1-1e-10)
                {
                    p.Progress=1;
                    p.ChargedAt=Frame;
                }
            }
        }
        else if(!(open && p.Charged && Frame-p.AlignedAt<=GraceFrames && alignment>=GraceGate*d))
        {
            // Forgive a small drift while the HUD reaches the client. A roll or
            // a clean break from the ring always cancels readiness immediately.
            p.Progress=Math.Max(0,p.Progress-2.35*Step);
        }
        return false;
    }
    // The solo rival alternates between arcs and short pursuit windows.
    internal Aim Computer(int slot)
    {
        Pilot p=Pilots[slot], rival=Pilots[1-slot];
        V delta=Relative(slot); Aim direction=delta.Bearing;
        double phase=Elapsed%10.6;
        // Wait for the ready cue, giving a human opponent time to react.
        if(CanPulse(slot) && Frame-p.ChargedAt>=20) Activate(slot,Move.Pulse);
        if(p.Cooldown<=0)
        {
            if(rival.Progress>.65 && phase>5.5) Activate(slot,Move.Burst);
            else if(phase>3 && Math.Abs(Aim.Delta(p.Nose.Heading,direction.Heading))>111)
                Activate(slot,Move.Curve);
        }
        // Break mirrored circles: the computer crosses the arena on a long arc.
        if(phase>4.4 && phase<8.6 && delta.Length<390)
            return new Aim(Elapsed*17+slot*180,15*Math.Cos(Elapsed*.60));
        double sway=phase<4.4 || delta.Length>470?6:27;
        return new Aim(direction.Heading+sway*Math.Sin(Elapsed*1.09+1.4),
                       direction.Climb+sway*.55*Math.Sin(Elapsed*.79));
    }
}

