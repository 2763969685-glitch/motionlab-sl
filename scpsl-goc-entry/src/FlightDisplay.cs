using UnityEngine;
using System.Text;
public sealed partial class GocLive {
    static readonly string[] Tenets={
        "生存    /    SURVIVAL","隐藏    /    CONCEALMENT","保护    /    PROTECTION",
        "消灭    /    DESTRUCTION","教化    /    EDUCATION"
    };
    static readonly string[] Checklist={"01   外环   RIM","02   经纬网   GRID","03   双枝   LEAF","04   五角星   STAR","05   交织   WEAVE"};
    static string Readout(float t,Vector3 eye){
        const string clear="#ECFAFF",cold="#94DBFF",warm="#FFC477",dim="#5485A6",good="#78FADD";
        var hud=new StringBuilder(3100);
        string U(float v)=>v.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
        void Row(float y,string a,string b,string col,int size=66,float gap=22.6f){
            hud.Append("<voffset="+U(y)+"em><"+col+"><size="+size+"%>"+a+"</size><space="+U(gap)+"em><size="+size+"%>"+b+"</size></color></voffset>\n");
        }
        void Single(float y,string a,bool right,string col,int size,float gap){
            string ghost="<#00000000>"+a+"</color>";
            Row(y,right?ghost:a,right?a:ghost,col,size,gap);
        }
        void Mid(float y,string a,string col,int size){
            hud.Append("<voffset="+U(y)+"em><size="+size+"%><"+col+">"+a+"</color></size></voffset>\n");
        }
        string Bar(int n,int max)=>new string('|',n)+"<color="+dim+">"+new string('|',max-n)+"</color>";
        void Rails(float a,float b,bool landing){
            // The split tape scrolls past two stationary pointers.
            // Shared colour across the two tapes. Keep the 12 ticks, with a
            // brighter highlight every third division and explicit font reset.
            hud.Append("<").Append(cold).Append(">");
            for(int i=-6;i<=6;i++){
                if(i==0)continue;
                float y=8.04f+i*.735f;
                bool l=(i+Mathf.FloorToInt(a))%4==0,r=(i+Mathf.FloorToInt(b))%4==0;
                if(i%3==0)hud.Append("<").Append(clear).Append(">");
                hud.Append("<voffset=").Append(U(y)).Append("em><size=55%>")
                   .Append(l?"––|":"–|").Append("</size><space=25.9em><size=55%>")
                   .Append(r?"|––":"|–").Append("</size></voffset>\n");
                if(i%3==0)hud.Append("</color>");
            }
            hud.Append("</color>");
            Row(13.72f,landing?"相对高度":"真空速",landing?"垂直速度":"气压高度",cold,69,23.7f);
            Row(12.85f,landing?"ALT M":"KM / H",landing?"V/S M/S":"ALT M",clear,56,24.3f);
        }
        float u=t-28;
        bool seal=t>=2&&t<12;
        string center,sub,topL,topR,compass;
        if(t<2){
            int pct=Mathf.RoundToInt(100*Ease(t,0,1.48f));
            topL="GOC  /  RECON";topR="SITE–02  /  A";
            compass="地表区域     +     SURFACE ZONE";
            Row(11.2f,"地形回波","航线识别",cold);
            Row(9.7f,"LIDAR","ROUTE",clear,59);
            Row(8.04f,pct.ToString("000")+" %",pct<95?"SEARCH":"LOCK",warm,85);
            Row(6.45f,Bar(Mathf.FloorToInt(.14f*pct),14),pct<95?"–  +  –":"[   A   ]",good,65);
            center=pct<100?"航线扫描    /    PATH SCAN":"航线锁定    /    ROUTE LOCKED";
            sub="SITE–02     +     A 桥    /    BRIDGE A";
        }else if(seal){
            float v=t-2;int n=SealPhase(v);
            topL="GOC  /  02";topR="SITE–02  /  A";
            compass="全球超自然联盟    /    GLOBAL OCCULT COALITION";
            Single(14.13f,"徽标识别   /   IDENT",false,cold,66,20.85f);
            for(int j=0;j<5;j++){
                Single(12.35f-j*1.85f,Checklist[j],false,n>j?clear:n==j?warm:dim,64,21.53f);
            }
            int k=Mathf.Clamp(Mathf.RoundToInt(v*100/3.4f),0,100);
            Single(8.65f,k.ToString("000"),true,clear,123,23.75f);
            Single(7.33f,"%",true,cold,72,25.36f);
            Single(3.55f,k<100?"同步中":"识别完成",true,k<100?warm:good,68,23.68f);
            Single(2.58f,k<100?"SYNC":"VERIFIED",true,cold,56,23.81f);
            center=n<6?SealLabels[n]:"GOC   急袭小组    /    STRIKE TEAM";
            sub=v<3.40f?"联合国    /    UNITED NATIONS":v<8.9f?
                "0"+(1+(int)((v-3.4f)/1.1f))+"   +   "+Tenets[Mathf.Clamp((int)((v-3.4f)/1.1f),0,4)]:
                "空降目标    /    A 桥     +     BRIDGE A";
        }else if(t<28){
            float v=t-12;
            float mach=1.66f+1.27f*Ease(v,.01f,1.61f)+.67f*Ease(v,3.6f,4.87f)-.63f*Ease(v,5.2f,9.1f)+.35f*Ease(v,9.14f,10.9f)-2.64f*Ease(v,11.6f,16);
            int hdg=Mathf.RoundToInt(319+33*Ease(v,1,12.7f));
            int speed=Mathf.RoundToInt(mach*1188);
            int alt=Mathf.RoundToInt(3920-620*Ease(v,.2f,6)-2690*Ease(v,5.28f,16));
            topL="GOC  /  VECTOR";topR="GATE A  /  01";
            compass=(hdg-20)+"    "+(hdg-10)+"    [ "+hdg+" ]    "+((hdg+10)%360).ToString("000")+"    "+((hdg+20)%360).ToString("000");
            Rails(speed/45f,alt/80f,false);
            Row(8.04f,"| "+speed+" >","< "+alt.ToString("0000")+" |",clear,81,22.70f);
            Row(2.14f,"M "+mach.ToString("0.00"),"T–"+(16-v).ToString("00.0"),warm,64,23.4f);
            center=v<4.53f?"高速突入    /    INGRESS":v<5.50f?"激波    /    SHOCK FRONT":v<11?"转向    /    BANK":"抵近空降点    /    FINAL APPROACH";
            sub="航向    /    HDG   "+hdg+"      +      SITE–02";
        }else if(u<3.82f){
            topL="GOC  /  CABIN";topR="BAY  /  04";
            compass="机载系统     +     FLIGHT DECK";
            Row(11.4f,"座舱联检","尾舱气闸",cold);
            Row(10.11f,"SYSTEM","AIRLOCK",clear,58);
            Row(8.04f,"04 / 04",u<2.42f?"HOLD":u<3.39f?"VENT":"READY",u<2.42f?warm:good,76);
            Row(6.44f,"A   B   C   D",Bar((int)(14*Ease(u,2.42f,3.39f)),14),cold);
            center=u<2.42f?"准备投放    /    STANDBY":"气闸平衡    /    EQUALIZE";
            sub="机内通话    /    INTERCOM";
        }else if(u<9.15f){
            topL="GOC  /  DROP";topR="LINK  /  04";
            compass="投放走廊    /    DROP CORRIDOR";
            int count=0;foreach(float x in launch)if(u>=x)count++;
            Row(13,"投放序列","信标追踪",cold);
            Row(11.8f,"RELEASE","BEACON",clear,56);
            for(int i=0;i<4;i++)Row(10.07f-i*1.6f,"0"+(i+1)+"    "+(count>i?"OUT":"ARM"),count>i?"[ LINK ]":"–  –  –",count>i?good:warm,64,22.86f);
            center=u<4.36f?"解除闭锁    /    UNLOCK":u<5.41f?"舱门开启    /    RAMP OPEN":u<8.19f?"急袭小组    /    AIR DROP":"接入导航    /    UPLINK";
            sub="GOC–02     +     "+count+"  /  4";
        }else{
            bool map=u<12.4f,land=u>=16.88f;
            float h=Mathf.Max(0,eye.y-301.65f);
            float speed=land?0:map?4.2f:5.02f+2.776f*(16.88f-u);
            topL=map?"GOC  /  LOCK":"GOC  /  DESCENT";topR="GATE A  /  01";
            compass="330    340    350    [ 000 ]    010    020    030";
            Rails(h/2,speed*1.5f,true);
            Row(8.04f,"| "+Mathf.RoundToInt(h).ToString("0000")+" >","< "+(land?"00.0":"–"+speed.ToString("00.0"))+" |",clear,82,22.36f);
            Row(2.14f,map?"TERRAIN":land?"GROUND":"FLARE",map?"LZ  01":land?"SECURE":"BRIDGE A",land?good:warm,64,22.6f);
            center=map?"锁定 A 桥    /    TARGET LOCK":land?"抵达 A 桥    /    ON DECK":"末段下降    /    DESCENT";
            sub=u<16.7f?"全站广播    /    SITE ANNOUNCEMENT":"GOC    /    04   ON SITE";
        }
        // TMP measures the top and bottom from the first/last lines, even
        // at zero line height. Place the compass first for all seven scenes.
        string panels=hud.ToString();
        hud.Clear();
        hud.Append("<line-height=0%><b>");
        Row(19.28f,topL,topR,cold,61,22.96f);
        Mid(19.28f,compass,clear,61);
        if(!seal)Mid(18.38f,"|  '  '  |  '  '  |  '  '  |  '  '  |  '  '  |  '  '  |",cold,53);
        hud.Append(panels);
        Mid(-2.36f,center,t>=40.4f&&t<44.8f?warm:clear,seal&&t>=6.9f?94:76);
        Mid(-4,sub,cold,61);
        // Balance the native, vertically centred hint container above its 63% baseline.
        Mid(-12.18f,".","#00000000",60);
        return hud.Append("</b></line-height>").ToString();
    }
}
