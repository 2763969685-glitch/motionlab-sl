using System;
using System.Globalization;
using System.Text;
using Hints;

namespace Afterimage
{
    // The hint canvas is 800 units wide on a 1280 x 720 reference screen.
    // Invisible end points keep the native layout from moving with the ink.
    internal sealed class Film
    {
        internal const int Fps=24, Count=Fps*6;
        const double Em=23.11, Base=553.90;
        // Keep the spark at 24 Hz and letter motion at 12 Hz. Leave settled
        // frames on the client until the next visible change.
        static readonly int[] Exit={76,80,83,86,89,92,95,98,101,106,128,132,136,139};
        static readonly int[] Classic=Schedule(new[]{1,3,5,7,9,11,14,17,20,22,24,26,28,30,32,34,36,38,41,44,47,50,54});
        static readonly int[] Gold=Schedule(new[]{1,2,3,4,5,6,7,8,10,12,14,16,18,20,22,24,27,30,34,38,42,46});
        static int[] Schedule(int[] intro)
        {
            var result=new int[Count];
            result[0]=-1;
            foreach(int tick in intro)result[tick]=tick;
            foreach(int tick in Exit)result[tick]=tick;
            for(int i=1;i<Count;i++)
            {
                if(result[i]==0)result[i]=result[i-1];
            }
            return result;
        }
        internal static int Sample(int tick,bool gold=false)=>tick<1?-1:(gold?Gold:Classic)[tick];
        internal static float Lifetime(int tick,bool gold)
        {
            // A late update must never restart a complete hold. The final cue
            // expires at the end of the film without sending an empty Hint.
            int end=tick+1;
            int frame=Sample(tick,gold);
            while(end<Count && Sample(end,gold)==frame)end++;
            float remaining=(end-tick)/(float)Fps;
            return end==Count?remaining:Math.Max(.45f,remaining+.17f);
        }
        internal sealed class Frame
        {
            internal readonly string Body;
            internal readonly HintParameter[] Parameters;
            internal Frame(string raw)
            {
                // Parameters are serialized on EVERY SendHint. Select only tags
                // whose repetitions pay back the parameter and formatting cost.
                var used=new HintParameter[Keys.Length];
                int count=0;
                // All title layers share the width, emphasis and often the
                // whole word. Capture it once, including its full-width text.
                int begin=raw.Contains("<mspace=1em>")?-1:raw.IndexOf("<mspace=",StringComparison.Ordinal);
                if(begin>=0)
                {
                    int end=raw.IndexOf("</i>",begin,StringComparison.Ordinal);
                    if(end>begin)
                    {
                        var run=raw.Substring(begin,end-begin);
                        if(raw.IndexOf(run,end,StringComparison.Ordinal)>=0)
                        {
                            raw=raw.Replace(run,Keys[count]);
                            used[count++]=new StringHintParameter(run);
                        }
                    }
                }
                for(int i=0;i<Pieces.Length;i++)
                {
                    string piece=Pieces[i];
                    int hits=0, pos=0;
                    while((pos=raw.IndexOf(piece,pos,StringComparison.Ordinal))>=0)
                    {
                        pos+=piece.Length;
                        if(++hits*(piece.Length-Keys[count].Length)<=piece.Length+3)continue;
                        raw=raw.Replace(piece,Keys[count]);
                        used[count++]=Fields[i];
                        break;
                    }
                }
                Array.Resize(ref used,count);
                Parameters=used;
                Body=raw;
            }
        }
        static readonly Frame[,] Frames=new Frame[4,Count];
        static readonly string[] Pieces={
            "</i></b></mspace></color></size><pos=0><size=1%><alpha=#00>.</size>\n<voffset=",
            "em>.</mark></size><pos=0><size=1%>.</size>\n<voffset=",
            "</color></size>\n<voffset=", "em><pos=", "em><size=",
            "%><alpha=#FF><mark=#", "><alpha=#00>.<space=",
            "</rotate></size></color><#", "><mspace=1em><b><i>",
            "%><#00000000>.</size>", "%><rotate=", "><size=", "</rotate>", "</cspace></b>", "%><#"};
        static readonly string[] Keys=MakeKeys();
        static string[] MakeKeys()
        {
            var keys=new string[Pieces.Length+1];
            for(int i=0;i<keys.Length;i++) keys[i]="{"+i.ToString(CultureInfo.InvariantCulture)+"}";
            return keys;
        }
        static readonly HintParameter[] Fields=Array.ConvertAll<string,HintParameter>(Pieces,x=>new StringHintParameter(x));
        internal static void Clear()=>Array.Clear(Frames,0,Frames.Length);
        internal static Frame Get(bool chaos, int index,bool gold=false)
        {
            int side=(chaos?1:0)+(gold?2:0);
            if(Frames[side,index]!=null)return Frames[side,index];
            return Frames[side,index]=new Frame(Render(chaos,index,gold));
        }
        internal static string Render(bool chaos,int index,bool gold)=>new Film(chaos,gold).Draw(index/(double)Fps);
        readonly StringBuilder b=new StringBuilder(6400);
        readonly bool green, gold;
        readonly string light, ink, foil, title, objective, id;
        Film(bool chaos,bool aureate)
        {
            gold=aureate;
            green=chaos;
            light=gold?"FFBD59":chaos?"66FF53":"40DFFF";
            ink=gold?"FFF0D2":chaos?"EAFFD6":"F0FCFF";
            foil=chaos?"D0FF47":"FF7652";
            title=chaos?"混沌分裂者":"九尾狐";
            objective=chaos?"接应 Ｄ 级人员撤离":"护送科学家撤离";
            id=chaos?"ＣＨＡＯＳ　ＩＮＳＵＲＧＥＮＣＹ":"ＭＴＦ　／　ＥＰＳＩＬＯＮ－１１";
        }
        static string N(double x)=>x.ToString("0.##",CultureInfo.InvariantCulture);
        static double S(double x)=>Math.Min(1,Math.Max(0,x));
        static double E(double x){x=S(x);return x*x*(3-2*x);}
        static double Out(double x)=>1-Math.Pow(1-S(x),3);
        static string A(string rgb,double opacity)=>opacity>=1?rgb:rgb+((int)Math.Round(S(opacity)*255)).ToString("X2");
        static string Size(double px)=>N(Math.Round(px/Em*100));
        static string Tracked(string text,double em)=>"<cspace="+N(em)+"em>"+text+"</cspace>";
        void Veil(string rgb,double a)
        {
            if(a<.004)return;
            b.Append("<voffset=-1em><pos=-30em><size=2800%><alpha=#FF><mark=#").Append(A(rgb,a))
             .Append("><alpha=#00>.<space=1.716em>.</mark></size><pos=0><size=1%>.</size>\n");
        }
        void Line(double x,double y,double w,double h,string rgb,double a)
        {
            if(w<1||a<.004)return;
            double scale=Math.Max(.03,Math.Round(h/26.73,2));
            double len=w/(Em*scale)-.427;
            if(len<-.12)return;
            b.Append("<voffset=").Append(N((Base-y-8.02*scale)/Em)).Append("em><pos=").Append(N(x/Em))
             .Append("em><size=").Append(N(100*scale)).Append("%><alpha=#FF><mark=#").Append(A(rgb,a))
             .Append("><alpha=#00>.<space=").Append(N(len)).Append("em>.</mark></size><pos=0><size=1%>.</size>\n");
        }
        void Text(double y,double size,string rgb,double a,string text,bool bold=false)
        {
            if(a<=.004||size<.5)return;
            b.Append("<voffset=").Append(N((Base-y-size*.346)/Em)).Append("em><size=")
             .Append(Size(size)).Append("%><#").Append(A(rgb,a)).Append('>');
            if(bold)b.Append("<b>");
            b.Append(text);
            if(bold)b.Append("</b>");
            b.Append("</color></size>\n");
        }
        // Use full-width letters to keep the English line in the same fallback
        // font and draw order as the Chinese, above the tint on the base material.
        void Callsign(double y, double px, double a, double t, double spread)
        {
            if(t>=.71) {Text(y,px,ink,a,Tracked(id,spread),true);return;}
            var row=new StringBuilder(1000);
            for(int j=0;j<id.Length;j++)
            {
                double u=S((t-.44*j/(id.Length-1))/.27);
                // In the last 20% of cubic easing rotation is below half a
                // degree and size differs by less than one percent.
                if(u>=.8){row.Append(id[j]);continue;}
                if(u<=0)
                {
                    row.Append("<#00000000><size=").Append(Size(px*.21)).Append("%>")
                       .Append(id,j,id.Length-j).Append("</size></color>");
                    break;
                }
                double r=Out(u);
                row.Append("<#").Append(A(ink,a*E(u*1.8))).Append("><size=")
                   .Append(Size(px*(.21+.79*r))).Append("%><rotate=")
                   .Append(N(Math.Round((green?1:-1)*54*(1-r)))).Append('>').Append(id[j])
                   .Append("</rotate></size></color>");
            }
            Text(y,px,ink,a,Tracked(row.ToString(),spread),true);
        }
        // Characters are pivoted separately before they converge. Give the second
        // identity a different ordering and arc, including a slight overshoot.
        void Word(double t,double y,double px,double alpha)
        {
            if(t<0||alpha<.01)return;
            double spread=1+(.23*(1-Out(t/.85)))+.040*E((t-.82)/1.72);
            double advance=px*(green?1.12:1.28)*spread;
            int n=title.Length;
            for(int pass=2;pass<5;pass++)
            {
                double offset=pass==2?-1:pass==3?1:0;
                string col=pass==2?foil:pass==3?light:green?"ADFF85":ink;
                // Once all glyphs share a baseline, the client's monospace
                // layout can position the entire layer with one set of tags.
                if(t>=(green?1.008:.90))
                {
                    double opacity=alpha*(pass==2?.84:pass==3?.98:1);
                    b.Append("<voffset=").Append(N((Base-y-px*.346+offset*1.1)/Em)).Append("em><pos=")
                     .Append(N((offset*3.85-(n*advance+px)*.5)/Em)).Append("em><size=").Append(Size(px)).Append("%><#")
                     .Append(A(col,opacity)).Append("><mspace=").Append((advance/px).ToString("0.###",CultureInfo.InvariantCulture))
                     .Append("em><b><i>");
                    for(int j=0;j<n;j++)
                    {
                        bool white=pass==4 && t>1 && Math.Abs(j-(t-1.05)*8)<.76;
                        if(white)b.Append("<#").Append(A("FFFFFF",alpha)).Append('>');
                        b.Append(title[j]);
                        if(white)b.Append("</color>");
                    }
                    b.Append("</i></b></mspace></color></size><pos=0><size=1%><alpha=#00>.</size>\n");
                    continue;
                }
                for(int j=0;j<n;j++)
                {
                    int order=green?(j*3+4)%n:j;
                    double u=S((t-order*(green?.117:.18))/.54);
                    // Moving letters use a single trailing tint. The second
                    // fringe comes back once an entire row fits in one tag.
                    if(u<.045 || pass==2 || (pass==3 && (u<.12 || u>=.70)))continue;
                    double k=Out(u), wave=Math.Sin(u*Math.PI);
                    double side=(j%2==0?1:-1);
                    double sc=.085+.915*k+.055*wave;
                    double x=(j-(n-1)*.5)*advance;
                    if(green)x+=side*95*(1-k);
                    double dy=(1-k)*(green?side*66:66)-wave*6;
                    double rot=Math.Round((green?side*51:-68)*(1-k));
                    double opacity=alpha*E(u*2.8)*(pass==3?.90:1);
                    string tint=(pass==4 && t>1 && Math.Abs(j-(t-1.05)*8)<.76)?"FFFFFF":col;
                    double size=px*sc;
                    double dx=offset*(3.85+12*wave);
                    // A centered, fixed-advance CJK cell is one full em from
                    // its zero-width sentinel to the optical centre.
                    b.Append("<voffset=").Append(N((Base-y-dy-size*.346+offset*1.1)/Em)).Append("em><pos=")
                     .Append(N((x+dx-size)/Em)).Append("em><size=").Append(Size(size)).Append("%><#")
                     .Append(A(tint,opacity)).Append("><mspace=1em><b><i>");
                    if(rot!=0)b.Append("<rotate=").Append(N(rot)).Append('>');
                    b.Append(title[j]);
                    if(rot!=0)b.Append("</rotate>");
                    b.Append("</i></b></mspace></color></size><pos=0><size=1%><alpha=#00>.</size>\n");
                }
            }
        }
        void Beam(double y,double radius,double a)
        {
            if(radius<1||a<.005)return;
            Line(-radius,y,2*radius,1.25,light,a*.62);
            Line(-radius*.12,y,radius*.24,2.3,ink,a*.98);
        }
        void Crest(double y,double a,double t)
        {
            double r=Out(t/.36);
            Text(y,16*r,light,a*r,Tracked(green?"◢◢　◤◤":"◢◢◇◣◣",.08+.34*(1-r)),true);
        }
        // All strokes are native glyphs in the same hint as the name. No networked
        // scene props, prefabs, lights, audio streams or per-particle updates.
        void Solar(double t)
        {
            double drop=E(t/.30),birth=Out((t-.30)/.65),open=E((t-.42)/.78);
            double collapse=E((t-3.14)/.65),fade=1-E((t-3.25)/.70);
            double flare=Math.Exp(-Math.Abs(t-.35)*9)+.72*Math.Exp(-Math.Abs(t-3.43)*11);
            double ring=404*birth+168*collapse, y=348+116*(1-birth);
            if(t<.38)
            {
                double tip=-40+508*drop;
                Text(tip-43,113,light,.82,"│");
                Text(tip,24,ink,1,"◆");
            }
            if(birth>.01)
            {
                double opacity=fade*(1-collapse*.55);
                Text(y,ring,"FFC66D",opacity*.75,"○");
                Text(y,ring*.92,"CD8032",opacity*.33,"○");
                if(t<1.28 || collapse>0)
                    Text(y,ring*(1.04+.46*(1-open)+.19*collapse),light,.31*(1-open+collapse)*fade,"○");
                double center=348+116*(1-open);
                double glow=opacity*(1-open+collapse);
                Text(center,308*birth,"EB9023",glow*.078,"●");
                Text(center,191*birth,"FFC755",glow*.15,"●");
                // Nest two portals, with a bar of negative space for the unit name.
                double a=E((t-.48)/.48)*(1-E((t-3.17)/.40));
                double height=111*open;
                if(a>0)
                {
                    Text(center-height*.82,76,light,a,"◢◣");
                    Text(center-height*.72,59,"110B06",a,"◢◣");
                    Text(center-height*.61,36,ink,a,"◢◣");
                    Text(center-height*.50,23,"160C03",a,"◢◣");
                    Text(center+height*.76,54,"DC8D34",a*.83,"◥◤");
                    Text(center+height*.84,41,"0C0805",a,"◥◤");
                    Text(center-height-30,99,ink,a,"│");
                    Text(center+height+27,86,light,a*.93,"│");
                    Text(center-height-62,16,ink,a,"◇");
                    Text(center+height+61,14,ink,a,"◆");
                }
                double title=E((t-.75)/.44)*(1-E((t-3.19)/.39));
                if(title>0)
                {
                    Text(337,26,ink,title,Tracked(green?"ＣＨＡＯＳ":"ＥＰＳＩＬＯＮ－１１",(green?.55:.14)+.28*(1-title)),true);
                    Text(374,17,light,title,Tracked(this.title,.42),true);
                    Text(337,13,light,title,"───────◇<space=28.7em>◇───────");
                }
                if(t<.8||t>3.58)
                {
                    double drift=80+125*birth+77*collapse;
                    Text(y-33-76*collapse,12,ink,opacity,Tracked("◇　◆",(2*drift/12-3)/2));
                    Text(y+25+70*collapse,9,light,opacity,Tracked("◆　◇",(2*drift/9-3)/2));
                }
            }
            double floor=E((t-.22)/.20)*fade;
            if(floor>.01)
            {
                double radius=Math.Min(240,189*floor+57*flare);
                if(open<1||collapse>0)Line(-radius,470+48*open,2*radius,1.25,light,.8*floor*(1-open+collapse));
                if(flare>.05)Veil("FFC777",.13*flare);
            }
            Text(573,18,ink,E((t-1.33)/.55)*(1-E((t-3.0)/.4)),Tracked(objective,.18));
        }
        string Draw(double t)
        {
            b.Append("<line-height=0%><align=center><voffset=20em><size=65%><#00000000>.</size>\n");
            double intro=Out(t/.34),fade=1-E((t-3.29)/.65),lift=E((t-3.48)/.83);
            double a=intro*(1-E((t-3.38)/.55));
            double dark=intro*(1-E((t-2.94)/1.34));
            Veil(gold?"060400":green?"020A06":"020712",dark*(gold?.994:.952));
            if(gold && t<4.1) Solar(t);
            if(!gold && a>.003)
            {
                double hit=Math.Pow(1-S(Math.Abs(t-.90)/.33),2);
                double emerge=E((t-.5)/.62);
                double stage=E((t-.54)/.67);
                double y=347-100*stage-28*(1-fade);
                double pulse=(1+.03*Math.Cos(t*6))*a;
                Crest(y-37,pulse,t);
                Callsign(y,26-6*emerge,pulse,t,.02+.22*(1-emerge));
                Beam(y+35,Out((t-.09)/.67)*(140+(green?154:81)*stage+62*hit),pulse);
                double ypos=365-32*(1-fade);
                Word(t-.79,ypos,(green?94:108)*(1-.20*(1-fade)),a);
                double read=E((t-1.54)/.45)*a;
                double k=465+13*(1-read)-32*(1-fade);
                Text(k,22,light,read*.86,green?"───<space=13.2em>───":"───<space=10.1em>───");
                Text(k,22,ink,read,Tracked(objective,.21));
                if(hit>.24)Veil(light,.055*hit);
            }
            if(!gold && t>3.55 && t<4.33)
            {
                double collapse=E((t-3.55)/.78);
                double glint=Math.Sin(Math.PI*collapse);
                Beam(285-206*collapse,60+101*collapse+.5*glint,glint*.82);
            }
            if(t>=3.93)
            {
                double tail=E((t-3.93)/.47)*(1-E((t-5.30)/.65));
                double y=111+40*(1-lift)-12*E((t-5.31)/.64);
                double w=161*Out((t-3.93)/.48);
                Line(-w,y,2*w,65,"020712",tail*.80);
                Line(-w,y-32,2*w,1.8,light,tail);
                Text(y-12,14,light,tail,Tracked(green?"混沌分裂者":"机动特遣队　·　九尾狐",.12),true);
                Text(y+12,19,ink,tail,objective,true);
            }
            b.Append("<voffset=-12em><size=60%><#00000000>.</size></line-height>");
            return b.ToString();
        }
    }
}
