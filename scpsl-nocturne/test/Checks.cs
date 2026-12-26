using System;
using System.Text;
using System.Globalization;
using System.Threading;
using Nocturne;

static class Checks {
    static int total, largest;
    static void Check(bool b,string m){if(!b){Console.Error.WriteLine(m);throw new Exception(m);}total++;}
    static void Main(){
        Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
        Check(Display.Frame(Phase.Active,3,98,15,false).Contains(Variant.Icon),"quad display");
        Check(Display.Frame(Phase.Lowering,.4,98,15,false).Split(Variant.Face[0]).Length==25,"four fallback apertures");
        foreach(double at in new[]{.25,2.1,2.75,3.75}) {
            var outgoing=new Cycle(120,60);
            outgoing.Toggle(0);
            if(at>=2.75)outgoing.Toggle(2.5);
            outgoing.RequestRemoval();
            outgoing.Advance(at);
            double finish=(at>=2.75?2.5:Math.Max(at,Cycle.LowerTime))+Cycle.RaiseTime;
            for(double t=at;t<finish-.001;t+=.016){
                outgoing.Advance(t);
                Check(!outgoing.CanStart && outgoing.Releasing,"cannot race handover");
            }
            double done=Math.Max(finish+.01,at);
            outgoing.Advance(done);
            Check(outgoing.CanStart && !outgoing.Powered(done) && !outgoing.Releasing,"handover released");
            Check(outgoing.Cell<1,"battery retained");
        }
        var g = new Cycle(120,60);
        Check(g.Toggle(0),"start");
        Check(!g.Toggle(.22) && !g.Powered(.22),"bounce");
        g.Advance(Cycle.Contact+.02);
        Check(g.Powered(Cycle.Contact+.02),"power on");
        g.Advance(2.5);
        Check(g.Mode==Phase.Active && g.Percent==99,"battery");
        Check(g.Toggle(2.6) && !g.Toggle(2.7),"off");
        g.Advance(2.81);
        Check(!g.Powered(2.81),"power off");
        g.Advance(2.6+Cycle.RaiseTime+.1);
        Check(g.Mode==Phase.Afterglow,"end card");
        g.Advance(5.7);
        Check(g.Mode==Phase.Stowed && g.Percent==100,"recharge");
        foreach(int hz in new[]{15,30,60,144}) {
            g=new Cycle(10,5);g.Toggle(1);
            for(int i=1;i<=hz*14;i++)g.Advance(1+i/(double)hz);
            Check(g.Empty && g.Mode==Phase.Stowed && Math.Abs(g.Cell-(14-10-Cycle.Contact-Cycle.EndTime)/5)<.015,"auto off "+hz);
            g=new Cycle(10,5);g.Toggle(0);g.Advance(11);
            Check(g.Empty && g.Mode==Phase.Raising && !g.Powered(11),"auto after lag");
            double stowed=11+Cycle.EndTime;
            Check(!g.Toggle(stowed+.3) && g.Toggle(stowed+.51),"reserve");
        }
        // A warm cache must never carry the last amber bar into automatic stow.
        for (int pct=100;pct>=0;pct--) {
            var hud=Display.Frame(Phase.Active,0,pct,35,pct==0);
            var gauge=new Canvas();
            if(pct>0)gauge.Bar(1027,69,12*Math.Ceiling(pct/12.5),4,pct<=15?"FFBE72FF":Variant.White+"FF");
            Check(pct==0 ? !hud.Contains("<mark=#FFBE72FF") : hud.Contains(gauge.ToString().Split('\n')[1].Replace("<align=center>","")),"battery "+pct);
            Check(hud.Contains("低电量")== (pct<=15),"amber "+pct);
            var small=Display.Wire(Phase.Active,0,pct,315,pct==0);
            int budget=Encoding.UTF8.GetByteCount(small);
            if(small.Contains("{"))foreach(var part in Display.Parts)budget+=3+Encoding.UTF8.GetByteCount(part);
            Check(budget<=1050,"active HUD and argument budget "+pct);
            Check(string.Format(CultureInfo.InvariantCulture,small,(object[])Display.Parts)==
                Display.Frame(Phase.Active,0,pct,315,pct==0),"active HUD expansion "+pct);
        }
        var boot=new System.Collections.Generic.HashSet<int>();
        var end=new System.Collections.Generic.HashSet<int>();
        for(int ms=0;ms<1060;ms++){
            end.Add(Display.Step(Phase.Afterglow,.79+ms*.001));
            if(ms>=760)continue;
            double t=.60+ms*.001;
            boot.Add(Display.Step(Phase.Lowering,t));
            string wire=Display.Wire(Phase.Lowering,t,87,265,false);
            Check(wire.Contains("光学自检") && !wire.Contains("电池") && Encoding.UTF8.GetByteCount(wire)<720,
                "self test is a standalone compact frame");
        }
        Check(boot.Count==5 && end.Count==3,"HUD transition budgets");
        // Exercise the exact argument indices that an unmodified client formats.
        // A different Windows decimal separator must not change the TMP syntax.
        var args=new object[11];
        Display.Parts.CopyTo(args,0);
        for(int pct=0;pct<=100;pct++) {
            args[10]=pct.ToString(CultureInfo.InvariantCulture);
            for(int yaw=0;yaw<360;yaw++) {
                var text=string.Format(CultureInfo.InvariantCulture,Display.Meter(pct,yaw),args);
                Check(text==Display.Frame(Phase.Active,0,pct,yaw,false),"native meter");
            }
        }
        for(int i=0;i<=100;i++) {
            string hex=i.ToString("X2",CultureInfo.InvariantCulture);
            string value=i.ToString("00",CultureInfo.InvariantCulture);
            string sample=string.Format(CultureInfo.InvariantCulture,Display.Boot,hex,"-3.21",hex,hex,value);
            Check(sample.Contains("光学自检   /   "+value+"%") &&
                sample.Contains("<voffset=-3.21em>") && sample.Contains("<mark=#"+Variant.Field+hex+">") &&
                sample.Contains("<mark=#"+Variant.Sweep+hex+">") && !sample.Contains("{"),"scan format");
        }
        foreach(int life in new[]{10,120,3600}) {
            var cell=new Cycle(life,60);
            for(int round=0;round<3;round++){
                double on=round*(life+70);
                Check(cell.Toggle(on),"cycle re-arm");
                for(int i=0;i<1000;i++){
                    double elapsed=(i+.5)*life/1000;
                    cell.Advance(on+Cycle.Contact+elapsed);
                    int readout=(int)Math.Round(100.49999f-100f*(float)(elapsed/life));
                    Check(cell.Percent==readout,"battery curve");
                }
                cell.Advance(on+Cycle.Contact+life+.001);
                Check(cell.Empty && !cell.Powered(on+Cycle.Contact+life+.001),"auto close");
                cell.Advance(on+Cycle.Contact+life+Cycle.EndTime+.01);
                Check(cell.Mode==Phase.Stowed,"end reached");
            }
        }
        foreach(int hz in new[]{15,30,60,144}){
            var rate=new StreamBudget();
            int nodes=0;
            rate.Take(0,0);
            for(int i=1;i<=hz*10;i++){
                int sent=StreamBudget.Batch*rate.Take((double)i/hz,StreamBudget.DefaultRate);
                nodes+=sent;
                Check(sent<=54 && nodes<=1280.0*i/hz+1e-7,"global node budget "+hz);
            }
            if(hz>=30)Check(nodes>=12792,"preparation throughput "+hz);
            Check(rate.Take(45,StreamBudget.DefaultRate)*StreamBudget.Batch<=54,"server hitch cannot bank unlimited credit");
            Check(rate.Take(45,StreamBudget.UrgentRate)==0,"no second grant in same frame");
            rate.Reset();
            Check(rate.Take(80,StreamBudget.DefaultRate)==3,"fresh stream starts small");
            Check(StreamBudget.Batch*StreamBudget.MaxPerPlayer==24 && 48%StreamBudget.Batch==0 &&
                204%StreamBudget.Batch==0,"batch respects existing core and individual budgets");
        }
        for(int i=0;i<50;i++){
            double slot=StreamBudget.Slot(i,50);
            Check(Math.Abs(slot)<=1 && StreamBudget.Slot(i,1)==0,"switch stagger limits");
            var steps=new System.Collections.Generic.HashSet<int>();
            for(int k=0;k<45;k++)
                steps.Add(Display.Step(Phase.Lowering,Math.Max(.60,.60+k/60.0-(.05+.044*slot))));
            Check(steps.Count==5,"all five scan steps survive staggering");
        }
        foreach(int hz in new[]{30,45,60,90,120,144}){
            foreach(double edge in new[]{Cycle.Contact,Cycle.Cut}){
                int left=50;
                for(int frame=0;frame<4;frame++){
                    int used=0;
                    double t=edge-Math.Min(.052,1.5/hz+.006)+frame/(double)hz;
                    while(left>0 && StreamBudget.ClaimSwitch(ref used,t,edge))left--;
                    Check(used==(frame==3 ? 11 : 13),"replication batch limit");
                }
                int full=StreamBudget.SwitchLimit;
                Check(StreamBudget.ClaimSwitch(ref full,edge+.063,edge),"switch drains on hitch");
            }
            var rate=new StreamBudget();
            int count=0;
            // Stream() makes its first grant on the activation tick.
            for(int i=0;i/(double)hz<StreamBudget.FinishCore;i++){
                int grants=rate.Take(i/(double)hz,StreamBudget.BusyRate,StreamBudget.BusyBatch);
                Check(grants*StreamBudget.BusyBatch<=245,"busy rate cap");
                count+=grants;
            }
            Check(count/50*StreamBudget.BusyBatch>=48,"all players ready before visible swing");
        }
        foreach(var phase in new[]{Phase.Active,Phase.Lowering,Phase.Raising,Phase.Afterglow}) {
            for(int i=0;i<240;i++) {
                double f=i/240.0;
                double t=phase==Phase.Lowering?1.36*f:phase==Phase.Raising?.79*f:phase==Phase.Afterglow?.79+1.06*f:2;
                string str=Display.Frame(phase,t,i%101,(i*17)%360,i%2==0);
                string encoded=Display.Wire(phase,t,i%101,(i*17)%360,i%2==0);
                Check(Encoding.UTF8.GetByteCount(encoded)<2600,"encoded frame budget");
                Check(string.Format(CultureInfo.InvariantCulture,encoded,(object[])Display.Dictionary(Display.Step(phase,t)))==str,"parameter expansion");
                Check(str.IndexOf('~')<0 && str.IndexOf('^')<0,"unresolved slot");
                int size=Encoding.UTF8.GetByteCount(str);
                Check(size<32000 && !str.Contains("NaN") && !str.Contains("Infinity") && !str.Contains(","),"layout");
                Check(str.Split(new[]{"<mark="},StringSplitOptions.None).Length==str.Split(new[]{"</mark>"},StringSplitOptions.None).Length,"unclosed");
                largest=Math.Max(largest,size);
            }
        }
        Console.WriteLine("Passed {0} assertions. Max frame {1} UTF-8 bytes. Steady frame {2}.",total,largest,
            Encoding.UTF8.GetByteCount(Display.Frame(Phase.Active,4,100,215,false)));
    }
}
