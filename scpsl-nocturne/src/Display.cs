using System;
using System.Globalization;

namespace Nocturne
{
    internal static class Display
    {
        public const string Transparent="<size=1%><#00000000>.</color></size>";
        const string Luminous=Variant.Luminous, Mint=Variant.Mint, White=Variant.White, Amber="FFBE72";
        static double Sat(double n) => Math.Max(0,Math.Min(1,n));
        static double Ease(double n) { n=Sat(n); return n*n*(3-2*n); }
        static string Fade(string rgb,double a) => rgb + ((int)Math.Round(255*Sat(a))).ToString("X2");
        static readonly string[] Points = {"N","NE","E","SE","S","SW","W","NW"};
        // Single pass colour across the optical field. Edge cutouts and lenses
        // are antialiased glyph contours, independent of the screen pixel grid.
        static void Aperture(Canvas c,double a)
        {
            if (a<=0) return;
            c.Glass(Fade(Variant.Field,a*.156));
            c.Pair(48,45,224,Fade(Variant.Ink,a*.68),"◤","◥");
            c.Pair(48,668,168,Fade(Variant.Vignette,a*.48),"◣","◢");
        }
        static void Instruments(Canvas c,int pct,int yaw,double a)
        {
            string ink=Fade(Luminous,a), white=Fade(White,a);
            string charge=pct<=15 ? Fade(Amber,a) : white;
            // The device symbol and a thin registration line frame the type plate.
            c.Text(161,51,17,white,Variant.Icon,true);
            c.Text(1123,51,18,charge,(pct<=15?"低电量   ":"电池   ")+"~%",true);
            // The length alone shows the charge. A covered track costs a
            // second complete text-mark line on every compass update.
            int level=(pct*8+99)/100;
            if(level>0)c.Bar(1027,69,12*level,4,charge);
            c.Text(640,51,18,white,"·  ·  |   ^°   |  ·  ·",true);
            c.Pair(68,360,16,ink,"▶","◀");
        }
        // Compact two-pair fallback when private native props are unavailable.
        static void FrameBody(Canvas c,double progress, double light)
        {
            double u=Ease(progress), seat=Ease((progress-.74)/.26);
            double k=.68+.32*u+.61*seat;
            double y=-159+507*Ease(progress*1.36)+12*seat;
            double bank=Math.Sin(Math.PI*u)*13;
            c.Bar(640-331*k,y-89*k,662*k,54*k,Variant.Cap+"FF");
            c.Bar(640-323*k,y-88*k,646*k,4*k,Variant.Trim+"FF");
            c.Bar(640-32*k,y-124*k,64*k,63*k,"292622FF");
            c.Bar(640-10*k,y-85*k,20*k,4*k,Variant.Status+"FF");
            for(int j=-3;j<=3;j+=2) {
                double x=640+j*132*k, cy=y+j*bank;
                double r=(Math.Abs(j)==3?117:127)*k;
                c.Shape(x,cy,r*2.12,"15191B",Variant.Face);
                c.Shape(x,cy,r*1.89,Variant.Rim,Variant.Face);
                c.Shape(x,cy,r*1.82,"090B11",Variant.Face);
                c.Shape(x,cy,r*1.55,Variant.Glass,Variant.Face);
                c.Shape(x,cy-r*.06,r*1.41,Variant.Lens,Variant.Face);
                c.Shape(x-r*.26,cy-r*.39,r*.14,Variant.Edge,Variant.Face);
            }
            if(seat>.55)c.Glass(Fade("52FFAD",.12*Ease((seat-.55)/.45)));
        }

        static void Sweep(Canvas c,double u)
        {
            double y = 60+600*Ease(u);
            double b = Math.Sin(Math.PI*Sat(u));
            if(u<1)c.Bar(118,y,1044,2.5,Fade(Variant.Sweep,b*.85));
            c.Text(640,574,16,Fade(White,b),"光学自检   /   "+((int)(100*u)).ToString("00")+"%",true);
        }
        static void Stowed(Canvas c,double t,int pct,bool empty)
        {
            double enter=Ease((t-.73)/.24), leave=Ease((t-1.51)/.34);
            double a=enter*(1-leave);
            double y=554+14*(1-enter)+7*leave;
            string col=Fade(empty ? Amber : "D8FBE4",a);
            string line=Fade(empty ? Amber : Mint,a);
            double w=116*a;
            c.Bar(640-w,y-22,2*w,57,Fade("050F0F",.56*a));
            c.Bar(640-w,y-22,2*w,2,line);
            c.Text(640,y-2,19,col,empty?"电量耗尽  ·  自动收起":Variant.End,true);
            c.Text(640,y+20,13,Fade("D6FFDF",a),"剩余电量  ~%");
        }
        // Only immutable formatting sequences are substituted by SL's built-in
        // TextHint formatter. No player strings or client code are required.
        internal static readonly string[] Parts = {
            "<pos=0><size=1%>.</size>\n",
            "%><alpha=#FF><mark=#",
            "%><#"+White+"FF><b>",
            "><alpha=#00>.",
            "<voffset=",
            "em><size=",
            "em><pos=",
            "</color>",
            "</size>",
            "<align="
        };
        internal static readonly string[] Scan = {
            "em>.</mark></size><pos=0><size=1%>.</size>\n<voffset=",
            "em><size=",
            "><alpha=#00>.<space=",
            "%><alpha=#FF><mark=#",
            "</size>\n<voffset=-1",
            "line-height"};
        // Match the three outer rings before the generic offset. They are
        // repeated even on the first and last partially visible frames.
        internal static readonly string[] Body = {
            "%>"+Variant.Face+"</size></color><pos=0><size=1%>.</size>\n<",
            "em>.</mark></size><pos=0><size=1%>.</size>\n",
            "em><size=",
            "em><pos=",
            "><alpha=#00>.<space=",
            "%><alpha=#FF><mark=#",
            "#15191B><voffset=",
            "#"+Variant.Rim+"><voffset=",
            "#090B11><voffset=",
            "<voffset="};
        internal static string[] Dictionary(int step) => step==0 ? Parts :
            (step>=13 && step<=31 || step>=59) ? Scan : Body;
        static readonly string[] Tags = {"{0}","{1}","{2}","{3}","{4}","{5}","{6}","{7}","{8}","{9}"};
        static readonly string[] Headings = new string[360], Charges = new string[101];
        const int Slots=72, Levels=10;
        // A bounded shared cache. Neither direction nor the exact battery
        // percentage is a cache key, so player count cannot multiply the cache.
        static readonly Template[] cache = new Template[2*Slots*Levels];
        sealed class Template
        {
            readonly string first, middle, last;
            public Template(string raw,bool pack,int step)
            {
                if (pack) {
                    var parts=Dictionary(step);
                    string compressed=raw;
                    int cost=0;
                    for(int i=0;i<parts.Length;i++) {
                        compressed=compressed.Replace(parts[i],Tags[i]);
                        cost+=System.Text.Encoding.UTF8.GetByteCount(parts[i])+3; // type and length go over the wire too
                    }
                    if(System.Text.Encoding.UTF8.GetByteCount(compressed)+cost<System.Text.Encoding.UTF8.GetByteCount(raw))raw=compressed;
                }
                int charge=raw.IndexOf('~'), heading=raw.IndexOf('^');
                if (charge<0) {first=raw;return;}
                first=raw.Substring(0,charge);
                if (heading<0) {middle=raw.Substring(charge+1);return;}
                middle=raw.Substring(charge+1,heading-charge-1);
                last=raw.Substring(heading+1);
            }
            public string Render(int pct,int yaw,bool live)
            {
                if (middle==null) return first;
                string p=live ? "{10}" : Charges[pct] ?? (Charges[pct]=pct.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if(last==null) return string.Concat(first,p,middle);
                string angle=Headings[yaw] ?? (Headings[yaw]=Points[((yaw+22)%360)/45]+"   "+yaw.ToString("000",System.Globalization.CultureInfo.InvariantCulture));
                return string.Concat(first,p,middle,angle,last);
            }
        }
        // Sample motion against absolute time, never queue delayed frames.
        internal static int Step(Phase mode,double elapsed)
        {
            if(mode==Phase.Active)return 0;
            if(mode==Phase.Afterglow){
                return elapsed<.93 ? 59 : elapsed<1.62 ? 63 : 69;
            }
            if(mode==Phase.Lowering) {
                if(elapsed<.60)return 1+Math.Min(11,(int)(elapsed*20));
                // Keep the 3-D motion clock independent of this short boot scan.
                return 13+3*Math.Min(4,(int)((elapsed-.60)/.15));
            }
            return elapsed<.15 ? (elapsed<.075 ? 29 : 31) : 29+Math.Min(15,(int)(elapsed*20));
        }
        static string View(Phase mode,double t,int pct,int yaw,bool empty,bool pack,bool live=false)
        {
            int step=Step(mode,t);
            double at=mode==Phase.Lowering?(step-1)*.05:mode==Phase.Raising?(step-29)*.05:
                mode==Phase.Afterglow?(step==63?1.2:(step-49+.5)/12):0;
            bool gauge=mode==Phase.Active;
            // Empty, 1 and 2 amber bars, then 2..8 normal bars.
            int variant=gauge ? Gauge(pct) : (empty ? 1 : 0);
            int slot=(pack ? Slots*Levels : 0)+step*Levels+variant;
            var v=cache[slot];
            if(v==null) cache[slot]=v=new Template(Build(mode,at,pct,empty),pack,step);
            return v.Render(pct,yaw,live);
        }
        internal static void Clear()=>Array.Clear(cache,0,cache.Length);
        internal static int Gauge(int pct)=>(pct*8+99)/100+(pct>15 ? 1 : 0);
        public static string Frame(Phase mode,double t,int pct,int yaw,bool empty)=>View(mode,t,pct,yaw,empty,false);
        public static string Wire(Phase mode,double t,int pct,int yaw,bool empty)=>View(mode,t,pct,yaw,empty,true);
        public static string Meter(int pct,int yaw)=>View(Phase.Active,0,pct,yaw,false,true,true);
        // The client substitutes a colour byte, vertical position, two more
        // opacity values and progress, all from the same network clock.
        internal static readonly string Boot=MakeBoot();
        static string MakeBoot()
        {
            var c=new Canvas();
            c.Glass(Variant.Field+"{0}");
            c.Bar(118,60,1044,2.5,Variant.Sweep+"{2}","{1}");
            c.Text(640,574,16,White+"{3}","光学自检   /   {4}%",true);
            return c.ToString();
        }
        // One network-clock animation per phase. The server still has
        // the static templates for clients using the flat fallback.
        public static readonly string Cut=MakeCut();
        static string MakeCut()
        {
            var c=new Canvas();
            c.Glass(Variant.Field+"{0}");
            c.Bar(175,357,930,5,"9CFFD5{1}");
            return c.ToString();
        }
        static readonly string normal=MakeEnd(false), exhausted=MakeEnd(true);
        public static string EndCard(bool empty,int pct) =>
            (empty?exhausted:normal).Replace("~",pct.ToString(CultureInfo.InvariantCulture));
        static string MakeEnd(bool empty)
        {
            var c=new Canvas();
            c.Bar(524,532,232,57,"050F0F{1}",null,"{2}","{3}");
            c.Bar(524,532,232,2,(empty?Amber:Mint)+"{0}",null,"{2}","{4}");
            c.Text(640,552,19,(empty?Amber:"D8FBE4")+"{0}",empty?"电量耗尽  ·  自动收起":Variant.End,true);
            c.Text(640,574,13,"D6FFDF{0}","剩余电量  ~%");
            return c.ToString();
        }
        static string Build(Phase mode,double t,int pct,bool empty)
        {
            var c=new Canvas();
            if(mode==Phase.Active) {
                Aperture(c,1);
                Instruments(c,pct,0,1);
            }
            else if(mode==Phase.Lowering) {
                if (t<.59) FrameBody(c,t/.54,0);
                else {
                    double u=Sat((t-.54)/.81);
                    // One continuous field during self-test. Only transmit the
                    // permanent dials when power-up is complete.
                    c.Glass(Fade(Variant.Field,.156+.125*(1-Ease(u/.37))));
                    Sweep(c,Sat((t-.54)/.66));
                }
            }
            else if(mode==Phase.Raising) {
                double off=Ease(t/.22);
                // Switch to the tubes on the contact frame. Avoid sending two
                // complete overlays in one fragmented hint at the handoff.
                if(t<.15) {
                    c.Glass(Fade(Variant.Field,.156*(1-off)));
                }
                else FrameBody(c,1-(t-.15)/.62,1-off);
                if(t<.39) {
                    double w=465*(1-Ease((t-.10)/.29));
                    c.Bar(640-w,357,w*2,5,Fade("9CFFD5",.92*Math.Sin((t+.04)/.43*Math.PI)));
                }
            }
            else if(mode==Phase.Afterglow) Stowed(c,t,pct,empty);
            return c.ToString();
        }
    }
}
