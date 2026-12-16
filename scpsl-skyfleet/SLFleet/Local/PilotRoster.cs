using System;
namespace SkyDuel;

// Index is the permanent airframe ID. Team assignment is a separate seat value.
internal static class PilotRoster {
    internal static readonly string[] Names={"Owen Vale","Iris Shaw","Grant Cole","Nora Hale","Finn West","Maya Reed","Leon Ward","Lucy Bell"};
    internal static readonly string[] Callsigns={"Edge","Veil","Bastion","Beacon","Gale","Echo","Atlas","Dawn"};
    static readonly string[] FirstNames=Array.ConvertAll(Names,n=>n.Split(' ')[0]);
    internal static string Short(int type)=>FirstNames[type];
    internal static readonly string[] Bios={
        "试飞队教官，擅长在交错的一瞬追上目标。",
        "曾在极夜绘制航线，能从雨幕里找出航迹。",
        "护航队长，总把最慢的僚机送回机库。",
        "前救援飞行员，习惯把最后一格能量留给队友。",
        "山谷竞速赛出身，喜欢贴着云隙率先破阵。",
        "气象观测员，靠风切声判断陌生空域的动向。",
        "高空编队领航员，习惯先替队友挡住压力。",
        "海上搜救队出身，黎明前仍会等最后一声应答。"
    };
    internal static readonly string[] Skills={
        "聚焦　4 秒内脉冲充能加快 75%　·　冷却 12 秒",
        "回旋　重置机动冷却　·　雨夜改为共享方位 4 秒　·　冷却 12 秒",
        "护航　全队临时盾 4 秒，遭侦察时加倍　·　冷却 16 秒",
        "补给　为护盾最低的队友恢复 1 格　·　冷却 15 秒"
    };
    internal static int Step(int type,int delta)=>(type+delta%8+8)%8;
}

internal sealed class StrafeSelect {
    int held;
    float next;
    internal int Read(float lateral,float now){
        if(Math.Abs(lateral)<.055f){held=0;return 0;}
        if(Math.Abs(lateral)<=.14f||now<next)return 0;
        int sign=lateral<0?-1:1;
        if(sign==held)return 0;
        held=sign;next=now+.4f;
        return sign;
    }
}
