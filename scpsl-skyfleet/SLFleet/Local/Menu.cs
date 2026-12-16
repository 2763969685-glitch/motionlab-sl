using System;
using System.Linq;
using System.Text;
using LabApi.Features.Wrappers;
using UnityEngine;
using SkyDuel;
public sealed partial class FleetPreview {
    bool Menu(Player p,string a,out string msg){
        msg="请等待大厅就绪。";
        if(!crew.TryGetValue(p,out var c))return false;
        if(a=="help"){msg="对准下方图标点左键选机或投天气票，A / D 换机，L 切天气，R 或跳跃准备。飞行中准星对准黄框，变绿点左键。 .fleet 1-8 | team | size auto | day / night | light 1-3 | ready | skill | pulse | next | turn | boost | board | leave";return true;}
        if(a=="light"||a.StartsWith("light "))return Brightness(c,a,out msg);
        if(a=="status"){msg=(air?.Status??"07 大厅")+"　"+labels[c.FlightType]+"　"+phase+"　"+(c.Ready?"已准备":"未准备");return true;}
        if(a=="board"){
            if(c.Result.Length>0||(frozen.Contains(c)&&phase!=State.Playing)){
                msg="进入对战后可查看计分板。";return false;
            }
            int n=air?.Flying(p)==true?air.Game.Size:crew.Count;
            if(!c.Board){c.Page=0;c.Board=true;}
            else if(++c.Page*16>=n)c.Board=false;
            nextHud=0;msg=c.Board?"显示队伍名单":"已收起名单";
            air?.Board(p,c.Board,c.Page);return true;
        }
        if(phase==State.Results && c.Result.Length>0){msg="结算结束后可再次准备。";return false;}
        if(frozen.Contains(c) && (phase==State.Preparing||phase==State.Countdown)){
            if(a=="leave"||a=="ready"||a=="action"){
                c.Ready=false;CancelStart("人数有变，已准备成员将自动重新分组。",true);msg="已取消准备。";return true;
            }
            msg="倒计时已锁定，取消准备后可更换。";return false;
        }
        if(air?.Flying(p)==true){
            if(a=="leave"){
                air.Leave(p,true);c.Planned=c.Slot=-1;c.Ready=false;c.Board=false;
                PlaceBehind(c,true);msg="已回到 07 号大厅，原机位由 AI 接手。";return true;
            }
            if(a=="action")a="skill";
            if(a=="day"||a=="night"||a=="晴昼"||a=="雨夜"){msg="对局天气已锁定，请在大厅准备前投票。";return false;}
            if(a=="weather")a="compact";
            if(a!="pulse"&&a!="scan"&&a!="skill"&&a!="turn"&&a!="boost"&&a!="next"&&a!="compact"){msg="已在对局中。";return false;}
            return air.Command(p,a,out msg);
        }
        if(a=="ready"||a=="action"||a=="leave"||a=="fly"||a.StartsWith("fly ")){
            if(c.Ready && a.StartsWith("fly ")){msg="请先取消准备再更改训练人数。";return false;}
            if(a.StartsWith("fly ") && !SetSize(c,a.Substring(4),out msg))return false;
            bool want=a.StartsWith("fly")||(a!="leave"&&!c.Ready);
            c.Ready=want;c.Board=false;
            msg=want?(phase==State.Lobby?"已准备，等待集合。":"已排入下一局。"):"已取消准备。";
            if(!crew.Values.Any(x=>x.Ready))waitUntil=0;
            nextHud=0;return true;
        }
        if(c.Ready){msg="请先取消准备再更改选择。";return false;}
        if(a=="size"||a.StartsWith("size "))return SetSize(c,a=="size"?"auto":a.Substring(5),out msg);
        if(a=="weather"||a=="day"||a=="night"||a=="雨夜"||a=="晴昼"){
            c.Night=a=="weather"?!c.Night:a=="night"||a=="雨夜";
            c.Portrait?.SetWeather(c.Night);
            msg="天气已选　"+(c.Night?"雨夜":"晴昼");nextHud=0;return true;
        }
        int k=c.Type;
        if(a=="team")k=(k+4)%8;
        else if(a==""||a=="next")k=PilotRoster.Step(k,1);
        else if(a=="back")k=PilotRoster.Step(k,-1);
        else if(int.TryParse(a,out var num))k=num-1;
        else k=Array.FindIndex(codes,x=>x.Equals(a,StringComparison.OrdinalIgnoreCase));
        if(k<0||k>7){msg="请用 .fleet help 查看命令。";return false;}
        c.Type=k;index[p]=k;c.Board=false;c.BuildAt=Time.realtimeSinceStartup+.075f;
        c.HudAfter=0;msg=PilotRoster.Names[k]+"　/　"+labels[k];nextHud=0;return true;
    }
    static int TrainingLimit=>WingGame.Seats(Math.Max(1,(int)Server.MaxPlayers));
    bool SetSize(PilotCard c,string input,out string msg){
        if(input=="auto"||input=="自动"||input=="0"){
            c.Size=0;msg="按准备人数自动匹配";nextHud=0;return true;
        }
        if(!int.TryParse(input,out var n)||n<2||n>TrainingLimit||n%2!=0){
            msg="默认自动匹配。单局训练总席位可选 2 至 "+TrainingLimit+" 的偶数。";return false;
        }
        c.Size=n;msg="训练偏好　"+n/2+"v"+n/2+"　全员一致时生效";nextHud=0;return true;
    }
    const string Blue="8ADFFF",White="EAF1F5",Mint="84F6CB",Amber="FFD28C";
    static string Ink(string c,string text)=>"<color=#"+c+">"+text+"</color>";
    string LobbyHud(PilotCard c,float now){
        if(c.Result.Length>0)return c.Result+"\n<size=17>返回选机　"+Mathf.CeilToInt(Math.Max(0,deadline-now))+"s</size>";
        var pool=crew.Values.Where(x=>x.Ready&&x.Planned<0).ToArray();
        int readyCount=pool.Length;
        int projected=readyCount+(c.Ready?0:1);
        int planned=WingGame.Seats(Math.Max(projected,1),pool.All(v=>v.Size==c.Size)?c.Size:0);
        string scale=(c.Size>0&&planned==c.Size?"训练 ":"自动 ")+planned/2+"v"+planned/2+"　补 "+Math.Max(0,planned-projected)+" AI";
        int blue=crew.Values.Count(x=>x.Side==0);
        float lockAt=Mathf.Max(welcomeEnd,allAt>0?Mathf.Min(waitUntil,allAt):waitUntil);
        string top=phase==State.Lobby?(waitUntil>0?"集合 "+Mathf.CeilToInt(Mathf.Max(0,lockAt-now))+"s":"选择专机"):"本局进行中　下一局候场";
        if(c.Board){
            var text=new StringBuilder(520);
            text.Append("<size=22>").Append(Ink(Blue,"TRANSIT   07")).Append("　/　编队名单</size>\n");
            text.Append("<size=17>").Append(Ink(Blue,"GOC  "+blue)).Append("　·　基金会  ").Append(crew.Count-blue).Append("　·　准备  ").Append(readyCount).Append(" / ").Append(crew.Count).Append("</size>\n");
            int pages=(crew.Count+15)/16;
            int page=Math.Min(c.Page,pages-1);
            int row=0; text.Append("<size=16>");
            foreach(var x in crew.Values.OrderBy(x=>x.Side).ThenBy(x=>x.Pad).Skip(page*16).Take(16)){
                text.Append(Ink(x==c?Mint:x.Side==0?Blue:White,(x==c?"› ":"")+codes[x.FlightType]+" "+PilotRoster.Short(x.FlightType)+" / "+x.Name)).Append(x.Slot>=0?" 飞行中":x.Ready?" 已准备":" 选机中").Append("　");
                if(++row%2==0)text.Append("\n");
            }
            text.Append("</size>\n<size=17>").Append(page+1).Append("/").Append(pages).Append((c.UsedKeys&32)!=0?"　{5} ":"　M ").Append(page+1<pages?"下一页":"返回选机").Append("</size>");return text.ToString();
        }
        int id=c.Type;
        string tone=id>=4?Blue:White;
        var h=new HudLayout();
        h.Row(719,"<size=22><b>"+top+"</b>    "+Ink(tone,(id+1).ToString("00")+" / 08")+"</size>");
        h.Left();
        h.Row(719,"<b>"+Ink(Blue,"///")+"   TRANSIT  "+Ink(Blue,"07")+"</b>");
        h.Row(678,"<size=16>"+Ink(Blue,"GOC  "+blue)+"    /    基金会  "+(crew.Count-blue)+"</size>");
        h.Row(513,Ink(tone,id>=4?"GOC     /     自由之鸟":"基金会     /     女武神"));
        h.Row(451,"<size=38><b>"+labels[id]+"</b></size>");
        h.Row(398,"<size=22>"+roles[id%4]+"</size>");
        h.Row(345,Ink(tone,"━━━"));
        h.Row(301,Ink("CDDFE8",PilotRoster.Names[id]));
        h.Row(263,"<size=24><b>"+PilotRoster.Callsigns[id]+"</b></size>");
        h.End();
        h.Right();
        h.Row(719,"已准备    "+readyCount+" / "+crew.Count);
        h.Row(678,"<size=16>"+scale+"</size>");
        h.Row(513,Ink(tone,"主动技能"));
        h.Row(451,"<size=34><b>"+WingGame.Ability(id,c.Night)+"</b></size>    "+Ink("CCE3EF","冷却 "+WingGame.Delay(id)+" 秒"));
        h.Row(398,AircraftInfo.Effect(id,c.Night));
        h.Row(358,"<size=16>"+Ink("CBDFE9",AircraftInfo.Detail(id,c.Night))+"</size>");
        h.Row(302,Ink(tone,"━━━"));
        h.Row(259,Ink(tone,"适用场景"));
        h.Row(218,AircraftInfo.Use(id,c.Night));
        h.End();
        string Key(int n)=>((c.UsedKeys>>n)&1)!=0?"{"+n+"}":keypad[n];
        int over=c.Ready?-1:c.Portrait?.Hover??-1;
        string picked=over<0?"":over<8?labels[over]+"    /    "+roles[over%4]:
            over==GateStand.Sun?"晴昼    /    开阔视野":"雨夜    /    龙卷风与侦察";
        string prompt=c.Ready?"已锁定    "+labels[id]+"    ·    "+Key(3)+" 或跳跃取消准备":
            over>=0?Key(7)+(over<8?"选择    ":"投票    ")+picked:
            "对准下方图标点"+Key(7)+"    /    A / D 换机    /    "+Key(3)+" 或跳跃准备";
        h.Row(658,"<size=20><b>"+Ink(c.Ready||over>=0?Mint:White,prompt)+"</b></size>");
        string weather=Ink(!c.Night?Amber:"9DBAC6",!c.Night?"[ 晴昼 ]":"晴昼")+"    "+
            Ink(c.Night?Blue:"9DBAC6",c.Night?"[ 雨夜 ]":"雨夜");
        h.Row(615,"<size=18>"+(c.Ready?"我的天气票":Key(4)+" 天气")+"    "+weather+
            "      "+Ink("C3DAE4",Key(5)+" 名单")+"</size>");
        if(c.Until>now)h.Row(570,"<size=17>"+Ink(Amber,c.Notice)+"</size>");
        else if(over==GateStand.Rain||over==GateStand.Sun)
            h.Row(570,Ink("DAE8F1","雨夜票过半生效    /    平票为晴昼"));
        return h.ToString();
    }
}
