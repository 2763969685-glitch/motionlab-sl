using System;
using System.Numerics;
using static EchoEntry.Motion;

namespace EchoEntry;

// The rotor, pull-out lock and two sliding leaves each have an independent axis.
internal sealed class Hatch
{
    private const float Scale=2.65f, Depth=.042f;
    private readonly Rig shell, badge, ring, key, port, starboard, fill, lamp;
    private static readonly Vector3 Flat=V(90,0,0);
    private static readonly Vector3 Center=Handoff.FinalCenter*Scale;

    internal Hatch(Set set)
    {
        shell=set.Group("ceramic airlock");
        badge=set.Group("blued cobalt seal");
        ring=set.Group("index collar");
        key=set.Group("locking shoes");
        port=set.Group("left carriage"); starboard=set.Group("right carriage");
        fill=set.Group("bay work lights"); lamp=set.Group("release indicator");

        // The front of each slash is at local z=0. Scaling all three offsets by the
        // same factor as the pivot preserves its pinhole projection across the cut.
        for(int i=-1;i<=1;i++)
            badge.Box(V(i*Scale*Handoff.SlashPitch,0,Depth/2),
                V(Scale*Handoff.SlashWidth,Scale*Handoff.SlashHeight,Depth),0xA6F7FF,V(0,0,Handoff.SlashAngle));
        badge.Tube(V(0,0,.115f),V(1.13f,.13f,1.13f),0x13283F,Flat);
        badge.Tube(V(0,0,.172f),V(1.21f,.12f,1.21f),0x7CAEBD,Flat);
        badge.Tube(V(0,0,.25f),V(1.30f,.2f,1.30f),0x091B32,Flat);
        ring.Tube(V(0,0,.271f),V(1.78f,.127f,1.78f),0x305171,Flat);
        ring.Tube(V(0,0,.317f),V(1.88f,.126f,1.88f),0x7CCBE3,Flat);
        key.Tube(V(0,0,.438f),V(2.23f,.15f,2.23f),0x17283C,Flat);
        for(int i=0;i<16;i++)
        {
            float a=22.5f*i;
            ring.Box(V(.75f*Cos(a*Rad),.75f*Sin(a*Rad),.18f),
                V(.148f,i%4==0?.14f:.038f,.07f),i%4==0?0xA9F3FFu:0x769BB7u,V(0,0,a));
        }
        for(int i=0;i<8;i++)
        {
            float a=i*45;
            key.Box(V(1.064f*Cos(a*Rad),1.064f*Sin(a*Rad),.225f),V(.205f,.562f,.29f),0x8599AD,V(0,0,a));
            key.Box(V(1.063f*Cos(a*Rad),1.063f*Sin(a*Rad),.068f),V(.085f,.436f,.036f),
                i%2==1?0x1E3A52u:0xFBA85Cu,V(0,0,a));
        }
        foreach(int side in new[]{-1,1})
        {
            var g=side<0?port:starboard;
            g.Box(V(side*1.79f,0,.84f),V(3.571f,5.79f,.47f),0x475C73);
            g.Box(V(side*.105f,0,.569f),V(.18f,5.79f,.098f),0x121D2B);
            g.Box(V(side*.076f,0,.508f),V(.038f,5.56f,.034f),0xFFBF71);
            g.Box(V(side*2.82f,0,.508f),V(.22f,5.27f,.23f),0x1C324B);
            foreach(int y in new[]{-1,1})
            {
                g.Box(V(side*1.46f,y*1.09f,.552f),V(2.39f,1.95f,.125f),0xAAB3BC);
                g.Box(V(side*.7f,y*1.08f,.465f),V(1.52f,.14f,.14f),0x24394D,V(0,0,-side*y*42));
                g.Box(V(side*2.06f,y*1.81f,.46f),V(.9f,.087f,.075f),0xFFCE85);
            }
            g.Box(V(side*1.76f,0,.538f),V(1.6f,.2f,.1f),0x192D42);
            g.Box(V(side*1.81f,0,.48f),V(1.43f,.054f,.018f),0x9FEDFF);
            shell.Box(V(side*3.94f,0,.7f),V(1.99f,6.1f,4.72f),0x1C2C3E);
            shell.Box(V(side*2.86f,0,.12f),V(.43f,5.38f,.58f),0x49596D);
            shell.Box(V(side*2.86f,0,-.2f),V(.095f,4.34f,.094f),0xF6BC72);
            shell.Box(V(0,side*2.725f,.82f),V(16,1.43f,11),0x1F3046);
            shell.Box(V(0,side*1.93f,-.15f),V(6.3f,.192f,.3f),0x899CAC);
            shell.Box(V(0,side*1.9f,-.323f),V(4.53f,.062f,.058f),0xC1F5FF);
        }
        fill.Light(V(-.35f,.48f,-.92f),0x89DAFF,6.1f,2.2f);
        fill.Light(V(1.57f,-.8f,-.37f),0x4776FF,5.5f,1.28f);
        lamp.Light(V(.1f,1,-1.02f),0xFFAD5B,8,3.85f);
        lamp.Light(V(-1.2f,-.94f,-.45f),0xFFE8BC,5,1.93f);
    }

    internal void At(float t)
    {
        float retreat=Smooth(t,11.03f,13.2f), push=Smooth(t,13.15f,14.8f);
        float exit=Smooth(t,16.25f,17.665f);
        float decouple=Smooth(t,14.93f,15.43f);
        float part=Smooth(t,15.62f,16.93f);
        var p=Vector3.Lerp(Center,V(.025f,-.03f,3.53f),retreat) + V(0,.06f*push, -.85f*push-6.7f*exit);
        var angles=Handoff.FinalEuler*(1-retreat) + V(0,0,6*Sin(retreat*3.14159f)-2.45f*Sin(3.14f*exit));
        var q=Turn(angles);
        shell.Pose(p,q);
        float slide=3.42f*part;
        port.Pose(p+Rot(q,V(-slide,0,.19f*decouple)),q);
        starboard.Pose(p+Rot(q,V(slide,0,.19f*decouple)),q);
        if(t<16.54f)
        {
            var block=p+Rot(q,V(0,4.82f*Smooth(t,15.33f,16.47f),-.32f*decouple));
            badge.Pose(block,q);
            float detents=0;
            for(int i=0;i<3;i++)detents+=Smooth(t,13.12f+i*.43f,13.54f+i*.43f);
            ring.Pose(block,q*Turn(V(0,0,68*retreat + detents*45-24*decouple)));
            key.Pose(block,q*Turn(V(0,0,-detents*22.5f+90*decouple)));
        }
        if(t<15.02f)fill.Pose(p,q); else lamp.Pose(p,q);
    }
}
