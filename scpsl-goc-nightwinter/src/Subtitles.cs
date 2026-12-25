using System.Text;
using UnityEngine;
public sealed partial class NightWinter {
 // The zero-line-height hint is a single native text layout, with paired lines.
 static int Line(float t)=> t<.24f?0:t<2.53f?1:t<2.82f?0:t<5.02f?2:t<5.53f?0:t<8.16f?3:
    t<Unlock?0:t<13.14f?4:t<15.56f?0:t<18.72f?5:t<20.01f?6:0;
 static readonly string[] zh={"","塔台，我六点钟方向有东西。","雷达上只有你。","幽灵一号，已接管空域。",
   "目标 A 桥。跳！","注意，全球超自然联盟急袭小组","已进入设施。"};
 static readonly string[] en={"","Tower, something’s on my six.","You’re the only one on radar.","Ghost One. Airspace secured.",
   "Target, Bridge A. Jump!","Attention. A Global Occult Coalition strike team","has entered the facility."};
 static string Display(float t){
   int s=Shot(t),line=Line(t);
   var h=new EdgeDisplay();
   string tint=s==1?"FF916E":EdgeDisplay.Ice;
   string lamp=s==1?"FFA37F":s>=8?"83F8D3":EdgeDisplay.Gold;
   string op=s<1?(t<2.82f?"RADAR":"VISUAL"):s==1?"CONTACT":s==2?"INTERCEPT":
          s==3?"STANDBY":s==4?"BAY OPEN":s==5?"RELEASE":s==6?"DESCENT":s==7?"APPROACH":"TOUCHDOWN";
   string status=s==0?"空域警戒":s==1?"发现目标":s==2?"空域接管":s==3?"投放待命":
        s==4?"舱门解锁":s==5?"舱体分离":s==6?"快速下降":s==7?(t<Final?"着陆引导":"反推制动"):"GOC急袭小组";
   int alt=Mathf.Max(0,Mathf.RoundToInt(PodHeight(t)));
   string value=s<1?"CH   06":s<=2?"AIR   01":s<=5?"BAY   01":s==8?"ON SITE":"ALT   "+alt.ToString("000")+" M";
   h.Pair("20.22",s<=2?"GOC   /   GHOST  01":"GOC   /   POD  01","SITE–02   /   A",tint,64);
   h.Pair("18.64",status,op,EdgeDisplay.White,62);
   int phase=s<3?s+1:s<6?s-2:s==8?6:Mathf.Clamp(1+(430-alt)/76,1,6);
   h.Pair("16.95",new string('|',phase)+"<#517493>"+new string('|',6-phase)+"</color>",value,lamp);
   if(s==6||s==7){
      int eta=Mathf.Max(1,Mathf.CeilToInt(Land-t));
      int rate=Mathf.RoundToInt((PodHeight(t-.015f)-PodHeight(t+.015f))/.03f);
      h.Pair("8.89","垂直速度","预计着陆",tint,58);
      h.Pair("7.33",rate+" M/S","T − 0"+eta+" S",lamp,62);
   }
   h.Pair("-2.63",s<=2?"战术链路":"引导信标",s<=2?"幽灵一号":"A 桥  /  01",tint);
   h.Pair("-4.25",s<=2?"DATALINK":"BEACON",s<=2?"GHOST  ONE":"BRIDGE  A",EdgeDisplay.Muted,54);
   if(line!=0){
     h.Center("-2.56",zh[line],EdgeDisplay.White,93);
     h.Center("-4.35",en[line],s==1?"FFD4C2":"C2E8FF",70);
   }
   return h.ToString();
 }
}
