using System;
using System.Numerics;
using static EchoEntry.Motion;

namespace EchoEntry;

internal sealed class Sequence
{
    internal const float Duration = 26.47f;
    internal readonly Set World = new();
    private readonly Rig court, skyline, curtain, shade;
    private readonly Handoff card;
    private readonly Rig[] rain=new Rig[2], sparks=new Rig[3];
    private readonly Hatch hatch;
    private readonly Express rail;

    internal Sequence()
    {
        court = World.Group("memorial");
        skyline = World.Group("winter sun");
        BuildMemorial();
        // Two offset lattices fall past the colonnade. The right hand and the pass
        // always stay in front of the rain. No per-drop network update.
        for(int lane=0;lane<rain.Length;lane++)
        {
            var r=rain[lane]=World.Group("rain "+lane);
            for(int i=0;i<12;i++)
            {
                float z=2.2f+((i*7+lane*5)%11)*.54f;
                r.Box(V(z*((i*5+7*lane)%12-5.5f)/5.8f, (i*7%11)*.44f-1.42f,z),
                    V(.012f,.132f+.035f*(i%4),.012f),i%2==0?0x9FBAC8u:0x7D929Fu,V(-2,0,8));
            }
        }
        for(int i=0;i<sparks.Length;i++)
        {
            var r=sparks[i]=World.Group("ember "+i);
            r.Box(V(0,0,0),V(.018f,.122f,.021f),0xFFDC86);
            r.Box(V(.082f,.088f,.03f),V(.012f,.075f,.017f),0xFF9550,V(0,0,-12));
        }
        card = new Handoff(World);
        hatch = new Hatch(World);
        rail = new Express(World);
        // Two actual pieces of geometry perform the edit, hiding the off-stage swaps.
        curtain = World.Group("light-leak");
        curtain.Box(V(0,0,0),V(2.6f,1.7f,.018f),0xF4EBD9);
        curtain.Light(V(0,0,-.13f),0xFFF1D0,1.5f,1.1f);
        shade = World.Group("blink");
        shade.Box(V(0,0,0),V(2.6f,1.7f,.015f),0x040810);
    }

    private void BuildMemorial()
    {
        const uint basalt = 0x192838, edge = 0x61717B, ice=0xA2C4D0, gold=0xFFCB85;
        var g = court;
        g.Box(V(0,-1.91f,12),V(74,.25f,50),0x344957);
        g.Box(V(0,-1.76f,12),V(3.5f,.11f,39),0x546875);
        for(int i=0;i<11;i++)g.Box(V(0,-1.701f,1.4f+1.95f*i),V(3.5f,.015f,.044f),basalt);
        foreach(int side in new[]{-1,1})
        {
            g.Box(V(side*1.78f,-1.72f,12),V(.078f,.2f,39),gold);
            for(int i=0;i<8;i++)
            {
                float z = i*2.68f + 1.05f, x=side*2.47f;
                g.Box(V(x,-1.11f,z),V(1,.23f+1.19f,.46f),basalt);
                g.Box(V(x,-.36f,z),V(1.02f,.08f,.47f),edge);
                g.Box(V(x,-.78f,z-.241f),V(.066f,.52f,.024f),i%3==1?gold:ice);
                g.Box(V(side*5.12f,-.98f,z+.98f),V(1.74f,1.83f,.47f),0x394F60);
                if(i%2==0)
                {
                    g.Box(V(side*3.62f,.28f,z+.09f),V(.112f,4.18f,.112f),basalt);
                    g.Box(V(side*3.62f,2.39f,z+.09f),V(.24f,.54f,.24f),gold);
                }
            }
            g.Box(V(side*8.2f,-.2f,12),V(1,3.3f,41),0x586776);
            g.Box(V(side*2.08f,1.1f,23.2f),V(1.5f,6.1f,1.72f),basalt);
            g.Box(V(side*1.27f,1.23f,22.4f),V(.12f,5.85f,.25f),gold);
        }
        g.Box(V(0,4.47f,23.2f),V(8.5f,1.12f,1.9f),basalt);
        g.Box(V(0,5.08f,23.2f),V(9.26f,.13f,2.3f),edge);
        // The three leaning strips return on the pass and on the lock rotor.
        for(int i=-1;i<=1;i++)g.Box(V(.39f*i,4.45f,22.21f),V(.23f,.78f,.09f),gold,V(0,0,-21));
        g.Light(V(0,3.75f,11.2f),0xFFDBA0,24,3.25f);
        g.Light(V(-2.2f,2.15f,-.8f),0xCCE6FF,12,2.05f);
        g.Light(V(1.75f,.2f,2.42f),0xFFBF88,7,1.55f);
        // Stratified haze and a low, distant sun. No imported textures or sprites.
        var sky = skyline;
        sky.Box(V(0,0,46),V(170,110,.5f),0x849CAF);
        sky.Box(V(0,6.5f,45),V(170,14,.4f),0xB7BAC0);
        sky.Box(V(0,4.5f,44),V(170,11,.4f),0xD8B69B);
        sky.Ball(V(-7.6f,9.45f,41),V(9,9,1),0xFFDFAB);
        for(int i=0;i<11;i++)
        {
            float x=(i-5)*7.1f;
            float h=4.4f + (i*7%4)*1.3f;
            sky.Ball(V(x,-1.6f,32+(i%3)*1.45f),V(16,h*1.8f,9),i%2==0?0x5D7083u:0x526879u);
        }
        sky.Light(V(-7.8f,7.3f,36),0xFFD799,33,3.9f);
    }

    internal void At(float t, bool lightPulse=true)
    {
        foreach(var g in World.Groups)g.Hide();
        if (!(t>=0 && t<Duration))return;
        if(t<10.86f)
        {
            // Inverse eye motion. The near and far sets move at different depths under one camera.
            float lift=Smooth(t,5.15f,6.45f)-Smooth(t,7.13f,8.22f);
            float look=Smooth(t,1.43f,2.77f)-Smooth(t,5.18f,6.1f)+Smooth(t,7.32f,8.61f);
            var face=Turn(V(2-6.4f*look+6.2f*lift,-2.3f*lift+.6f*Sin(t*.8f),.83f*Sin(.84f*t)));
            var origin=V(.046f*Sin(t*1.41f),.031f*Sin(t*2.63f),-1.46f*Smooth(t,0,4.36f));
            court.Pose(Rot(face,origin),face);
            skyline.Pose(Rot(face,origin),face);
            card.At(t);
            for(int i=0;i<rain.Length;i++)
            {
                float drop=(t*(i==0?6.1f:7.4f)+i*3.6f)%8.75f;
                rain[i].Pose(Rot(face,origin+V(-.58f+.14f*drop,3.85f-drop,0)),face);
            }
        }
        if(t>=10.85f && t<17.69f)hatch.At(t);
        if(t>=15.4f)rail.At(t);
        for(int i=0;i<sparks.Length;i++)
        {
            float u=t-15.46f-i*.094f;
            if(u<0 || u>.81f)continue;
            float vx=i==1?-2.88f:1.85f+.63f*i;
            float vy=1.86f-i*.79f-9.81f*u;
            sparks[i].Pose(V(vx*u,.51f+u*(vy+4.905f*u),2.53f-u*1.44f),
                V(-23,0,-(float)Math.Atan2(vx,vy)/Rad));
        }
        if(t<.32f)shade.Pose(V(0,1.2f*Smooth(t,0,.32f),.29f));
        if(t>=10.83f && t<11.03f)
        {
            if(t<10.935f && lightPulse)curtain.Pose(V(0,0,.27f));
            else shade.Pose(V(0,0,.27f));
        }
        if(t>=12.93f && t<13.10f)shade.Pose(V(0,0,.28f));
        if(t>=14.93f && t<15.045f && lightPulse)curtain.Pose(V(0,0,.28f));
        if(t>=17.31f && t<17.48f)
        {
            if(lightPulse)curtain.Pose(V(0,0,.28f));
            else shade.Pose(V(0,0,.28f));
        }
        if(t>25.83f)shade.Pose(V(0,1.3f*(1-Smooth(t,25.83f,26.22f)),.28f));
    }
}
