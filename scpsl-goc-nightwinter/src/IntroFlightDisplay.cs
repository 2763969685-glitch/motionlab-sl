using UnityEngine;
using System.Text;

// A hint is assembled only at a change of state. Align to the two margins
// independently so a long destination cannot displace the callsign.
internal sealed class EdgeDisplay {
    internal const string White="EFF9FF",Ice="8BDAFF",Gold="FFC074",Muted="A3C7E0";
    readonly StringBuilder h=new StringBuilder(1360);
    internal EdgeDisplay(){h.Append("<line-height=0%><b>");}
    internal void Pair(string y,string a,string b,string col=Ice,int size=60){
        // TMP ignores trailing whitespace in right alignment. A transparent glyph keeps the final advance.
        h.Append("<voffset=").Append(y).Append("em><size=").Append(size).Append("%><#").Append(col)
         .Append("><align=left><space=-11em>").Append(a).Append("\n<align=right>").Append(b)
         .Append("<space=-11em><alpha=#00>.</color></size>\n");
    }
    internal void Center(string y,string text,string col,int size,string gap=""){
        h.Append("<voffset=").Append(y).Append("em><align=center>").Append(gap).Append("<size=")
         .Append(size).Append("%><#").Append(col).Append('>').Append(text).Append("</color></size>\n");
    }
    public override string ToString(){
        Center("-12.18",".","00000000",60);
        return h.Append("</voffset></b></line-height>").ToString();
    }
}
internal sealed partial class Briefing {
    static string Readout(float t){
        int key=DispatchKey(t);
        bool survey=key< -1,seal=key==-1;
        int stage=seal?SealPhase(t-SealStart):0;
        float v=t-FlyStart;
        var h=new EdgeDisplay();
        string section=survey?"地形侦察   /   SURVEY":seal?"身份认证   /   AUTH":key<2?"全息航迹   /   TRACK":"飞行矢量   /   VECTOR";
        h.Pair("20.22","GOC   /   02", "SITE–02   /   A",EdgeDisplay.Ice,64);
        h.Pair("18.64",section,seal?"联合国   /   UN":"目标区   /   A 桥",EdgeDisplay.White);
        int step=survey?Mathf.Clamp(1+(int)(t*1.5f),1,6):seal?Mathf.Min(6,1+stage):3+key;
        string meter=new string('|',step)+"<#517493>"+new string('|',6-step)+"</color>";
        h.Pair("16.95",meter,seal?"KEY   0"+step:survey?"GRID   04":"TRK   01",EdgeDisplay.Gold);
        if(seal&&stage==6){
            // The type is in two independent scene labels. The margins are sent once.
            h.Pair("-2.63","全球超自然联盟","授权通过",EdgeDisplay.White,68);
            h.Pair("-4.25","GLOBAL  OCCULT  COALITION","VERIFIED",EdgeDisplay.Ice,53);
        }else{
            string l=survey?"LIDAR   "+Mathf.RoundToInt(100*Sweep(t))+" %":seal?"GOC   /   UN":"HDG   "+Mathf.RoundToInt(319+33*Ease(v,1,12.7f))+"°";
            string r=survey?(key==-2?"LOCK":"SCAN"):seal?"SYNC   "+Mathf.RoundToInt(100*Ease(t-SealStart,0,SealLock))+" %":
                "M   "+JetMach(v).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
            h.Pair("7.98",l,r,EdgeDisplay.Gold,62);
            h.Pair("-2.63",survey?(key==-4?"地形测绘":key==-3?"搜索航路":"航线锁定"):seal?SealLabels[Mathf.Min(5,stage)]:TrackZh[key],
                   survey?"桥面识别":seal?"安全链路":"幽灵一号",EdgeDisplay.White,66);
            h.Pair("-4.25",survey?(key==-4?"TERRAIN  SCAN":key==-3?"ROUTE  SEARCH":"ROUTE  LOCKED"):seal?"GLOBAL  OCCULT  COALITION":TrackEn[key],
                   survey?"BRIDGE   A":seal?"SECURE   /   06":"GHOST   01",EdgeDisplay.Muted,55);
        }
        return h.ToString();
    }
    static readonly string[] CabinZh={"谈判已经破裂。","准备进入 Site-02。","拯救我们的谈判专员。"};
    static readonly string[] CabinEn={"Talks have broken down.","Prepare to enter Site-02.","Rescue our negotiator."};
    static readonly string[] CabinZhEmergency={"谈判已经破裂。","准备进入 Site-02。","谈判专员已阵亡，立刻介入肃清。"};
    static readonly string[] CabinEnEmergency={"Talks have broken down.","Prepare to enter Site-02.","Negotiator KIA. Secure Site-02."};
    static string CockpitInfo(int page,bool emergency=false){
        bool ready=page>0;
        var h=new EdgeDisplay();
        h.Pair("20.22","GOC   /   01","SITE–02   /   A");
        h.Pair("18.64","座舱    /    FLIGHT DECK",ready?"ARMED":"STANDBY",EdgeDisplay.Gold);
        h.Pair("-2.63","幽灵一号",ready?"投放就绪":"投放许可",EdgeDisplay.White,68);
        h.Pair("-4.25","GHOST   ONE",ready?"BAY   READY":"CLEARED   FOR   DROP",EdgeDisplay.Muted);
        h.Center("-2.56",(emergency?CabinZhEmergency:CabinZh)[page],EdgeDisplay.White,93);
        h.Center("-4.35",(emergency?CabinEnEmergency:CabinEn)[page],"C2E8FF",70);
        return h.ToString();
    }
}
