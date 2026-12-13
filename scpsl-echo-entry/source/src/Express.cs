using System;
using System.Numerics;
using static EchoEntry.Motion;

namespace EchoEntry;

internal sealed class Express
{
    private readonly Rig city, track, train, tunnel, far, window;
    private const uint Blue=0x91F3FF, Gold=0xFFE4A7, Black=0x121F30, Steel=0x44586F;
    internal Express(Set set)
    {
        far=set.Group("evening cloudbank");
        far.Box(V(0,0,61),V(190,149,1),0xA5B6C4);
        far.Box(V(0,1,60),V(190,20,1),0xFFCDA1);
        far.Box(V(56,0,5),V(1,149,160),0xABBAC2);
        far.Box(V(55,2,5),V(1,25,160),0xF1BFA4);
        far.Ball(V(40,9,23),V(11,11,11),Gold);
        far.Light(V(39,10,15),0xFFEBC5,55,4.8f);
        far.Light(V(0,8,39),0xFFB882,67,4.1f);
        city=set.Group("elevated district");
        // Two different setbacks alternate across the line. Every tower occupies a fixed world point.
        foreach(int side in new[]{1,-1})
        {
            for(int i=0;i<10;i++)
            {
                float z=i*7.2f-2, x=side*(11+(i*17%4)*2.44f);
                float height=5.7f+((i*7+side+1)%5)*3.81f;
                uint tone=i%3==0?0x344960u:i%3==1?0x567185u:0x3A5266u;
                city.Box(V(x,height*.5f-4,z),V(5,height+8,4.88f),tone);
                city.Box(V(x-2.51f*side,1,z-.85f),V(.12f,11,.66f),Black);
                city.Box(V(x-2.62f*side,1,z-.75f),V(.11f,10.8f,.13f),i%3==1?Gold:Blue);
                city.Box(V(x,height*.43f,z-2.46f),V(4.72f,.4f,.081f),i%2==0?0xF3C197u:0x85BEC9u);
                if(side==1 || i%3==0)
                {
                    city.Box(V(x,1.5f,z),V(5.28f,.39f,5.12f),0x819099);
                    city.Box(V(x+side*11,3.4f,z+1.28f),V(8.22f,23+(i%4)*3,7),0x8197AF);
                }
            }
        }
        track=set.Group("guideway");
        track.Box(V(0,-1.69f,44.4f),V(13.8f,.9f,93),Steel);
        for(int s=-1;s<=1;s+=2)
        {
            track.Box(V(s*.95f,-1.05f,44.4f),V(.31f,.38f,93),Black);
            track.Box(V(s*.95f,-.85f,44.4f),V(.091f,.04f,93),Blue);
            track.Box(V(s*4.33f,-.8f,44.4f),V(.47f,1.12f,93),0x526379);
            track.Box(V(s*4.33f,-.21f,44.4f),V(.48f,.085f,93),Gold);
        }
        for(int i=0;i<=8;i++)
        {
            float z=7.4f*i+.68f;
            track.Box(V(0,-1.18f,z),V(8.3f,.25f,.49f),0x9AABAF);
            track.Box(V(3.46f,1.57f,z),V(.31f,5.72f,.54f),Black,V(0,0,-8));
            track.Box(V(3.25f,1.82f,z-.25f),V(.086f,4.19f,.124f),Blue,V(0,0,-8));
            if(i%2==0)
            {
                track.Box(V(-3.44f,1.57f,z),V(.29f,5.72f,.54f),Black,V(0,0,8));
                track.Box(V(0,4.32f,z),V(7.92f,.6f,.71f),Black);
                track.Box(V(0,4.07f,z-.36f),V(5.28f,.096f,.08f),Gold);
            }
        }
        train=set.Group("crossing train");
        train.Box(V(0,0,0),V(2.58f,2.41f,18),0xCDD0C8);
        train.Box(V(-1.33f,.24f,0),V(.13f,1,17.61f),0x153046);
        train.Box(V(-1.35f,-.55f,0),V(.14f,.18f,18.1f),0xE86F47);
        for(int i=0;i<10;i++)train.Box(V(-1.414f,.24f,8-i*1.8f),V(.08f,1.04f,.15f),0x85949A);
        train.Box(V(0,.22f,-9),V(2.34f,.99f,.075f),0x83B7CC);
        train.Light(V(-1.56f,-.15f,-9.56f),0xFFD689,9,1.6f);
        tunnel=set.Group("arrival throat");
        tunnel.Box(V(0,4.13f,72),V(12,.55f,39),Black);
        for(int s=-1;s<=1;s+=2)
        {
            tunnel.Box(V(s*4.53f,1.06f,72),V(.85f,6.9f,39),0x15273B);
            tunnel.Box(V(s*3.17f,3.59f,72),V(.13f,.15f,39),Blue);
            tunnel.Box(V(s*3.48f,.56f,72),V(.12f,.14f,39),Gold);
        }
        for(int i=0;i<8;i++)
        {
            float z=52.5f+i*4.41f;
            tunnel.Box(V(0,3.51f,z),V(7.28f,.57f,.36f),Steel);
            tunnel.Box(V(0,3.13f,z),V(5.1f,.14f,.22f),Blue);
            foreach(int s in new[]{-1,1})tunnel.Box(V(s*3.46f,.99f,z),V(.21f,4.71f,.39f),0x708395,V(0,0,-s*8));
        }
        tunnel.Box(V(0,1,86.25f),V(12,7,.36f),0x1A283A);
        for(int i=-1;i<=1;i++)tunnel.Box(V(i*.73f,0,86),V(.437f,1.9f,.14f),0xFF735D,V(0,0,-21));
        tunnel.Light(V(0,1.83f,82.93f),0xFF997D,12,2.3f);
        window=set.Group("cockpit lighting");
        window.Light(V(0,1.28f,.2f),0x9ED6FF,20,2.7f);
        window.Light(V(2.35f,4.52f,8),0xFFE3BC,29,3.8f);
    }

    internal void At(float t)
    {
        float elapsed=Math.Max(0,t-17.35f);
        // Integrate a constant acceleration for the first second, then coast toward the last arch.
        float distance=elapsed<1 ? 5.18f*elapsed*elapsed : 10.36f*(elapsed-.5f);
        distance-=4.55f*Smooth(t,24,26.3f);
        float side=Smooth(t,17.24f,17.49f) * (1-Smooth(t,19.76f,20.55f));
        float roll=Sin(Smooth(t,19.76f,20.55f)*3.14159f);
        float zoom=Smooth(t,16.35f,17.42f);
        var basePosition=V(.16f*Sin(1.66f*elapsed),.066f*Sin(5*t),6.64f*(1-zoom)-distance);
        var view=Turn(V(-1.65f+.91f*Sin(elapsed*1.61f),-68*side+2.5f*Sin(elapsed*1.45f),2.33f*side+8.78f*roll-2.5f*Sin(elapsed*1.67f)));
        Vector3 offset=Rot(view,basePosition);
        far.Pose(V(0,0,0),view); city.Pose(offset,view); track.Pose(offset,view); tunnel.Pose(offset,view);
        if(t>17.26f)window.Pose(Vector3.Zero);
        if(t>=17.3f && t<21.47f)
            train.Pose(offset+Rot(view,V(6.38f,.1f,39.77f-15.61f*elapsed)),view);
    }
}
