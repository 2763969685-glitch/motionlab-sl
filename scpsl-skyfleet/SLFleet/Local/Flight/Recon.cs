using System;
namespace SkyDuel;

// One short readout per side. Neither geometry nor other pilot names are sent
// to the HUD. The target remains a normal participant in the simulation.
internal sealed class Recon {
    readonly int[] until = new int[2], next = new int[2], contact={-1,-1};
    internal const int Duration=Match.Hz*4, Cooldown=Match.Hz*12;
    internal static bool Scout(int type)=> type==1 || type==5;
    internal static int Team(int type)=>type>=4 ? 0 : 1;
    internal static bool Nearby(V offset)=>offset.Length<=205;
    internal int Wait(WingGame g,int i)=>Math.Max(0,(next[i%2]-g.Frame+Match.Hz-1)/Match.Hz);
    internal bool Active(WingGame g,int side)=>g.Rain && g.Frame<until[side] && contact[side]>=0 && g.Hp[contact[side]]>0;
    internal int Read(WingGame g,int i,bool night){
        int side=i%2,id=contact[side];
        return night && !g.Ended && g.Frame<until[side] && id>=0 && g.Hp[id]>0 && g.Hp[i]>0?id:-1;
    }
    internal bool Scan(WingGame g,int i,int type,bool night,out string msg){
        if(!night){msg="晴昼视野清晰，雨夜可侦察。";return false;}
        if(!Scout(type)||g.Models[i]!=type){msg="请选幽灵或银翼。";return false;}
        if(g.Ended||g.Hp[i]==0){msg="当前无法侦察。";return false;}
        int side=i%2,id=g.Focus[i];
        if(Wait(g,i)>0){msg="队伍侦察冷却 "+Wait(g,i)+" 秒";return false;}
        if(id<0||id%2==side||g.Hp[id]<=0){msg="没有可读方位。";return false;}
        contact[side]=id;until[side]=g.Frame+Duration;next[side]=g.Frame+Cooldown;
        msg="已向同队共享 4 秒方位。";return true;
    }
    internal void Clear(){Array.Clear(until,0,2);contact[0]=contact[1]=-1;}
    internal static string Direction(Aim camera,V relative){
        Aim bearing=relative.Bearing;
        int sector=(int)Math.Round(Aim.Delta(camera.Heading,bearing.Heading)/45);
        string yaw=sector switch {0=>"前方",1=>"右前",2=>"右侧",3=>"右后",-1=>"左前",-2=>"左侧",-3=>"左后",_=>"后方"};
        double pitch=bearing.Climb-camera.Climb;
        return yaw+(pitch>12?"偏上":pitch< -12?"偏下":"");
    }
}
