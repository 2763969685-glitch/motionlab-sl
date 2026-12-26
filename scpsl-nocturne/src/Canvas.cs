using System;
using System.Globalization;
using System.Text;

namespace Nocturne
{
    // SL's native TextMeshPro hint. Coordinates below are 1280x720 reference
    // units. The same em values scale with the client's UI reference height.
    internal sealed class Canvas
    {
        const double Em = 23.11, Height = 26.73, Origin = 553.9;
        readonly StringBuilder s = new StringBuilder(2560);
        string alignment = "center";
        public Canvas()
        {
            // Fixed first/last baselines prevent changes in the ink bounds from
            // re-centering the entire hint as the optics slide over the screen.
            // The first visible row is always centered. Keep a transparent
            // base colour on the stack for all subsequent alignment markers.
            s.Append("<line-height=0%><align=center><voffset=20em><size=65%><#00000000>.</size>\n");
        }
        static string N(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);
        void Align(string a)
        {
            if (a == alignment) return;
            s.Append("<align=").Append(a).Append('>');
            alignment = a;
        }
        public void Bar(double x, double y, double w, double h, string color, string offset=null)
        {
            if (h < .65 || w < 1 || y+h < 0 || y>720 || x+w < -185 || x>1465) return;
            // Centered rows end with a zero-advance marker. This gives a
            // continuous span even if the visible mark exceeds the hint box.
            int size = Math.Max(3,(int)Math.Round(h*100/Height));
            double scale = size*.01;
            double width = w/(Em*scale) - .427;
            if (width < -.15) return;
            Align("center");
            s.Append("<voffset=").Append(offset ?? N((Origin-y-h*.5-8.02*scale)/Em)).Append("em>");
            s.Append("<pos=").Append(N((x-640)/Em)).Append("em>");
            s.Append("<size=").Append(size).Append("%><alpha=#FF><mark=#").Append(color)
             .Append("><alpha=#00>.<space=").Append(N(width)).Append("em>.</mark>");
            s.Append("</size><pos=0><size=1%>.</size>\n");
        }
        public void Glass(string color)
        {
            Align("center");
            // 60 em covers 16:9 with overscan. At 68 em the right glyph can
            // wrap onto its own row, leaving a vertical strip instead.
            s.Append("<voffset=-1em><pos=-30em><size=2800%><alpha=#FF><mark=#").Append(color)
             .Append("><alpha=#00>.<space=1.716em>.</mark></size><pos=0><size=1%>.</size>\n");
        }
        public void Shape(double x,double y,double size,string col,string symbol)
        {
            if (size<1 || y+size*.5 < 0 || y-size*.5 > 720) return;
            Align("center");
            s.Append("<#").Append(col).Append("><voffset=").Append(N((Origin-y-size*.374)/Em)).Append("em><pos=")
             .Append(N((x-640-size*.5)/Em)).Append("em><size=").Append(N(size*100/Em))
             .Append("%>").Append(symbol)
             .Append("</size></color><pos=0><size=1%>.</size>\n");
        }
        // Share font size for both markers. TMP measures the second absolute
        // position in glyph-sized em, so convert the original coordinate.
        public void Pair(double x,double y,double size,string col,string left,string right)
        {
            Align("center");
            string scale=N(size*100/Em);
            s.Append("<#").Append(col).Append("><voffset=").Append(N((Origin-y-size*.374)/Em))
             .Append("em><pos=").Append(N((x-640-size*.5)/Em)).Append("em><size=").Append(scale)
             .Append("%>").Append(left)
             .Append("<pos=").Append(((640-x-size*.5)/size).ToString("0.####",CultureInfo.InvariantCulture))
             .Append("em>").Append(right)
             .Append("</size></color><pos=0><size=1%>.</size>\n");
        }
        public void Text(double x, double y, double px, string col, string text, bool bold=false)
        {
            bool center = x == 640, right = x > 1010;
            Align(center ? "center" : right ? "right" : "left");
            s.Append("<voffset=").Append(N((Origin-y-px*.346)/Em)).Append("em>");
            if (!center && !right) s.Append("<pos=").Append(N((x-240)/Em)).Append("em>");
            s.Append("<size=").Append(N(px*100/Em)).Append("%><#").Append(col).Append('>');
            if (bold) s.Append("<b>");
            s.Append(text);
            if (bold) s.Append("</b>");
            if (right) s.Append("<space=").Append(N((1040-x)/px-.22)).Append("em><alpha=#00>.");
            s.Append("</color></size>\n");
        }
        public override string ToString()
        {
            return s.Append("<voffset=-12em><size=60%>.</size></line-height>").ToString();
        }
    }
}
