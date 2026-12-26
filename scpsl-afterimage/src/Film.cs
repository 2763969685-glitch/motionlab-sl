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
        // The timeline remains 24 Hz. Sample the moving letters at full rate,
        // never send a catch-up burst, and refresh a held hint before its 450 ms TTL.
        internal static int Sample(int tick)
        {
            if(tick<1)return -1;
            if(tick<=54)return tick;                        // callsign, reveal and glint
            if(tick<71)return 54+(tick-54)/6*6;             // settle
            if(tick<79)return 71+(tick-71)/2*2;             // background fade
            if(tick<95)return tick;                        // collapse
            if(tick<107)return 95+(tick-95)/2*2;           // task bar opens
            if(tick<128)return 107+(tick-107)/7*7;         // static task bar
            if(tick<143)return 128+(tick-128)/2*2;         // task bar closes
            return tick;
        }
        internal sealed class Frame
        {
            internal readonly string Body;
            internal readonly HintParameter[] Parameters;
            internal Frame(string raw)
            {
                // Parameters are serialized on EVERY SendHint. Select only tags
                // whose repetitions pay back the parameter and formatting cost.
                var used=new HintParameter[Pieces.Length];
                int count=0;
                for(int i=0;i<Pieces.Length;i++)
                {
                    string piece=Pieces[i];
                    int hits=0, pos=0;
                    while((pos=raw.IndexOf(piece,pos,StringComparison.Ordinal))>=0)
                    {
                        pos+=piece.Length;
                        if(++hits*(piece.Length-3)<=piece.Length+8)continue;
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
        static readonly Frame[,] Frames=new Frame[2,Count];
        static readonly string[] Pieces={
            "</i></b></mspace></color></size><pos=0><size=1%><alpha=#00>.</size>\n<voffset=",
            "em>.</mark></size><pos=0><size=1%>.</size>\n<voffset=",
            "</color></size>\n<voffset=", "em><pos=", "em><size=",
            "%><alpha=#FF><mark=#", "><alpha=#00>.<space=", "%><#",
            "</rotate></size></color><#", "><mspace=1em><b><i>"};
        static readonly string[] Keys={"{0}","{1}","{2}","{3}","{4}","{5}","{6}","{7}","{8}","{9}"};
        static readonly HintParameter[] Fields=Array.ConvertAll<string,HintParameter>(Pieces,x=>new StringHintParameter(x));
        internal static void Clear()=>Array.Clear(Frames,0,Frames.Length);
        internal static Frame Get(bool chaos, int index)
        {
            int side=chaos?1:0;
            if(Frames[side,index]!=null)return Frames[side,index];
            return Frames[side,index]=new Frame(new Film(chaos).Draw(index/(double)Fps));
        }
        readonly StringBuilder b=new StringBuilder(6400);
        readonly bool green;
        readonly string light, ink, foil, title, objective, id;
        Film(bool chaos)
        {
            green=chaos;
            light=chaos?"66FF53":"40DFFF";
            ink=chaos?"EAFFD6":"F0FCFF";
            foil=chaos?"D0FF47":"FF7652";
            title=chaos?"混沌分裂者":"九尾狐";
            objective=chaos?"接应 Ｄ 级人员撤离":"护送科学家撤离";
            id=chaos?"ＣＨＡＯＳ　ＩＮＳＵＲＧＥＮＣＹ":"ＭＴＦ　／　ＥＰＳＩＬＯＮ－１１";
        }
        static string N(double x)=>x.ToString("0.##",CultureInfo.InvariantCulture);
        static double S(double x)=>Math.Min(1,Math.Max(0,x));
        static double E(double x){x=S(x);return x*x*(3-2*x);}
        static double Out(double x)=>1-Math.Pow(1-S(x),3);
        static string A(string rgb,double opacity)=>rgb+((int)Math.Round(S(opacity)*255)).ToString("X2");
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
             .Append(N(size/Em*100)).Append("%><#").Append(A(rgb,a)).Append('>');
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
                if(u>=1){row.Append(id[j]);continue;}
                if(u<=0)
                {
                    row.Append("<#00000000><size=").Append(N(px*.21*100/Em)).Append("%>")
                       .Append(id,j,id.Length-j).Append("</size></color>");
                    break;
                }
                double r=Out(u);
                row.Append("<#").Append(A(ink,a*E(u*1.8))).Append("><size=")
                   .Append(N(px*(.21+.79*r)*100/Em)).Append("%><rotate=")
                   .Append(N((green?1:-1)*54*(1-r))).Append('>').Append(id[j])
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
            for(int pass=0;pass<5;pass++)
            {
                double offset=pass==0?-3.5:pass==1?3.5:pass==2?-1:pass==3?1:0;
                string col=pass<2?light:pass==2?foil:pass==3?light:green?"ADFF85":ink;
                // Once all glyphs share a baseline, the client's monospace
                // layout can position the entire layer with one set of tags.
                if(t>=(green?1.008:.90))
                {
                    double opacity=alpha*(pass<2?.12:pass==2?.84:pass==3?.98:1);
                    b.Append("<voffset=").Append(N((Base-y-px*.346+offset*1.1)/Em)).Append("em><pos=")
                     .Append(N((offset*3.85-(n*advance+px)*.5)/Em)).Append("em><size=").Append(N(100*px/Em)).Append("%><#")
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
                    if(u==0)continue;
                    double k=Out(u), wave=Math.Sin(u*Math.PI);
                    double side=(j%2==0?1:-1);
                    double sc=.085+.915*k+.055*wave;
                    double x=(j-(n-1)*.5)*advance;
                    if(green)x+=side*95*(1-k);
                    double dy=(1-k)*(green?side*66:66)-wave*6;
                    double rot=(green?side*51:-68)*(1-k);
                    double opacity=alpha*E(u*2.8)*(pass<2?.12+.13*wave:pass==2?.84:pass==3?.98:1);
                    string tint=(pass==4 && t>1 && Math.Abs(j-(t-1.05)*8)<.76)?"FFFFFF":col;
                    double size=px*sc;
                    double dx=offset*(3.85+7.5*wave);
                    // A centered, fixed-advance CJK cell is one full em from
                    // its zero-width sentinel to the optical centre.
                    b.Append("<voffset=").Append(N((Base-y-dy-size*.346+offset*1.1)/Em)).Append("em><pos=")
                     .Append(N((x+dx-size)/Em)).Append("em><size=").Append(N(100*size/Em)).Append("%><#")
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
            Line(-radius*.65,y,radius*1.3,3,light,a*.22);
            Line(-radius*.38,y,radius*.76,8,light,a*.08);
            Line(-radius*.22,y,radius*.44,15,light,a*.048);
            Line(-radius*.12,y,radius*.24,2.3,ink,a*.98);
            Line(-radius-7,y,3,3,ink,a);
            Line(radius+4,y,3,3,ink,a);
        }
        void Crest(double y,double a,double t)
        {
            // Nine independent strokes for the fox. Broken opposing chevrons for Chaos.
            for(int j=-4;j<=4;j++)
            {
                double r=Out((t-.036*Math.Abs(j))/.28);
                if(r<.02)continue;
                double x=j*(8+13*(1-r));
                double h=(green?8+Math.Abs(j)*2:21-Math.Abs(j)*3)*r;
                double shift=green?Math.Sign(j)*4:Math.Abs(j)*1.9;
                if(green&&j==0)continue;
                double stroke=j==0?6.4:5.5;
                Line(x-stroke*.5,y+shift-(green?0:h*.26),stroke,h,Math.Abs(j)<2?ink:light,a*r);
            }
        }
        string Draw(double t)
        {
            b.Append("<line-height=0%><align=center><voffset=20em><size=65%><#00000000>.</size>\n");
            double intro=Out(t/.34),fade=1-E((t-3.29)/.65),lift=E((t-3.48)/.83);
            double a=intro*(1-E((t-3.38)/.55));
            double dark=intro*(1-E((t-2.94)/1.34));
            Veil(green?"020A06":"020712",dark*.952);
            if(a>.003)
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
                double edge=green?145:111;
                double width=69*Out((t-1.62)/.5);
                Line(-edge-width,k,width,1.4,light,read*.86);
                Line(edge,k,width,1.4,light,read*.86);
                Text(k,22,ink,read,Tracked(objective,.21));
                if(hit>0)Veil(light,.055*hit);
            }
            if(t>3.55 && t<4.33)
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
