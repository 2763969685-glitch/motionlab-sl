using System;
namespace SkyDuel;

// Native movement arrives as quantized positions. Accumulate sub-centimetre
// deltas until the signs are reliable. Never count a server correction as input.
internal sealed class FlightMotion {
    int custom,held,native;
    double lastX,lastZ,validUntil,ignoreUntil;
    bool primed;
    internal void Key(int index,bool pressed){
        if(index<0||index>3)return;
        int bit=1<<index;
        if(pressed){
            custom|=bit;
            held|=bit;
        }else held&=~bit;
    }
    internal void Reset(bool keepHeld=false){
        primed=false;native=0;if(!keepHeld)held=0;validUntil=ignoreUntil=0;
    }
    internal void Recenter(double now){
        primed=false;ignoreUntil=now+.075;
    }
    internal int Read(double x,double z,double heading,double now){
        double dx=x-lastX,dz=z-lastZ;
        double d2=dx*dx+dz*dz;
        if(!primed||now<ignoreUntil||d2>.32*.32){
            lastX=x;lastZ=z;primed=true;
        }else if(d2>=.010*.010){
            double yaw=heading*Aim.Rad;
            double forward=dx*Math.Sin(yaw)+dz*Math.Cos(yaw);
            double lateral=dx*Math.Cos(yaw)-dz*Math.Sin(yaw);
            double threshold=Math.Sqrt(d2)*.44;
            native=(forward>threshold?Drive.Forward:forward< -threshold?Drive.Brake:0)|
                (lateral>threshold?Drive.Right:lateral< -threshold?Drive.Left:0);
            lastX=x;lastZ=z;validUntil=now+.145;
        }
        return held|(now<validUntil?native&~custom:0);
    }
}
