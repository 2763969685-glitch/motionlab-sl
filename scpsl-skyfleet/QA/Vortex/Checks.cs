using System;
using SkyDuel;
static class Checks {
    static int tests;
    static void Verify(bool ok,string label){if(!ok){Console.Error.WriteLine(label);throw new Exception(label);}tests++;}
    static void StormCheck(){
        var u=new Aim[]{new Aim(0,0),new Aim(180,0)};
        var g=new WingGame(2){Rain=true};
        var p=g.Jets[0];
        void Step(bool outside=false,bool above=false,bool other=false){
            var c=new Vortex(g.Frame+1).Center;
            p.P=c+new V(outside?170:0,above?335:0,0);
            g.Jets[1].P=c+new V(other?5:300,0,31);
            g.Tick(u);
        }
        for(int k=0;k<299;k++)Step();
        Verify(g.Hp[0]==5&&p.StormTicks==299,"under five seconds");
        Step(true);
        Verify(g.Hp[0]==5&&p.StormTicks==0,"reset after edge");
        for(int k=0;k<299;k++)Step();
        Step(false,true);
        Verify(g.Hp[0]==5&&p.StormTicks==0,"above vortex");
        for(int k=0;k<300;k++)Step();
        Verify(g.Hp[0]==4&&p.LastStormLoss==g.Frame&&g.LostAmount[0]==1&&p.StormSecondsLeft==5,"five seconds");
        for(int k=0;k<299;k++)Step();
        Verify(g.Hp[0]==4&&g.Jets[1].Points==0&&g.Hp[1]==5,"no attribution");
        Step();Verify(g.Hp[0]==3&&g.Struck[0]==-1,"ten seconds");
        g.Rain=false;Step();Verify(p.StormTicks==0,"weather reset");
        g.Rain=true;for(int k=0;k<299;k++)Step();
        g.Jets[1].Progress=1;
        Verify(g.Act(1,Move.Pulse),"simultaneous input");
        Step(false,false,true);
        Verify(g.Hp[0]==1&&g.Jets[1].Points==1&&g.LostAmount[0]==2,"separate credit");
        for(int k=0;k<300;k++)Step();
        Verify(g.Hp[0]==0&&g.Ended&&g.Winner==1&&g.Jets[1].Points==1,"storm elimination");
        g=new WingGame(2){Rain=true};p=g.Jets[0];g.Hp[0]=g.Hp[1]=1;
        for(int k=0;k<300;k++)Step(false,false,true);
        Verify(g.Ended&&g.Winner==-1&&g.Hp[0]==0&&g.Hp[1]==0,"double KO");
        g=new WingGame(2){Rain=true};p=g.Jets[0];g.Hp[0]=1;
        for(int k=0;k<299;k++)Step();
        g.Jets[1].Progress=1;g.Act(1,Move.Pulse);Step(false,false,true);
        Verify(g.Hp[0]==0&&g.LostAmount[0]==1&&p.LastStormLoss!=g.Frame,"no overkill");
        g=new WingGame(2);p=g.Jets[0];
        for(int k=0;k<310;k++){
            p.P=default;g.Jets[1].P=new V(0,0,118);
            g.Tick(u);
        }
        Verify(p.Charged&&p.Shots==0&&g.Hp[1]==5,"holds charge without pulse");
        Verify(g.Act(0,Move.Pulse)&&!g.Act(0,Move.Pulse),"manual request once");
        g.Tick(u);Verify(g.Hp[1]==4&&p.Shots==1,"single pulse");
        Verify(p.Pull==0,"cruise framing");
        for(int k=0;k<90;k++)p.Advance(new Aim(0,0,1),Match.Step);
        Verify(p.Pull>.63&&p.Pull<.72,"W framing");
        p.Activate(Move.Burst);
        for(int k=0;k<70;k++)p.Advance(u[0],Match.Step);
        Verify(p.Pull>.98,"boost framing");
        for(int k=0;k<150;k++)p.Advance(u[0],Match.Step);
        Verify(p.Pull<.001,"restore framing");
    }
    static void SightChecks(){
        var g=new WingGame(2);
        var p=g.Jets[0];
        var inputs=new[]{new Aim(0,0),new Aim(180,0)};
        void Tick(double yaw=0,double dist=125){
            p.P=default;g.Jets[1].P=new V(0,0,dist);
            inputs[0]=new Aim(yaw,0);
            g.Tick(inputs);
        }
        p.Nose=new Aim(90,0);
        Tick();Verify(p.Tracking&&p.Nose.Heading>80,"camera leads hull");
        double charge=p.Progress;
        for(int k=0;k<12;k++)Tick(16);
        Verify(!p.Tracking&&p.Progress==charge,"brief drift freezes partial charge");
        Tick(16);Verify(p.Progress<charge,"drift timeout");
        p.Nose=default;Tick(90);Verify(!p.Tracking&&p.Nose.Heading<5,"nose alone cannot charge");
        Tick(0,10);Verify(!p.Tracking,"inside minimum");
        Tick(0,540);Verify(!p.Tracking,"out of range");
        foreach(bool night in new[]{false,true})foreach(bool focus in new[]{false,true}){
            g=new WingGame(2){Rain=night};p=g.Jets[0];
            if(focus)g.FocusUntil[0]=200;
            int frames=night?(focus?23:39):(focus?40:69);
            for(int k=1;k<frames;k++)Tick();
            Verify(p.Tracking&&!p.Charged&&!g.Act(0,Move.Pulse),"no early release");
            Tick();Verify(p.Charged&&p.Shots==0&&!p.PulseQueued,"no auto or buffered release");
            Tick(16);Verify(!p.Tracking&&p.Charged,"ready grace");
            if(night){
                Tick(0,220);Verify(!p.Charged&&!p.Tracking&&p.Progress==0,"curtain clears charge");
            }else{
                Tick(40);Verify(!p.Charged&&!g.Act(0,Move.Pulse),"clean break");
            }
        }
        g=new WingGame(4);inputs=new Aim[4];p=g.Jets[0];Tick();
        Verify(p.Tracking&&g.Cycle(0)&&g.Focus[0]==3&&!p.Tracking&&p.Progress==0,"focus resets");
    }
    static void ContactCheck(){
        var g=new WingGame(6);
        var ids=new int[5];var distances=new double[5];
        g.Jets[0].P=new V(0,0,0);
        g.Jets[1].P=new V(0,0,-212);g.Focus[0]=1;
        g.Jets[2].P=new V(0,0,-80);
        g.Jets[3].P=new V(0,0,90);
        g.Jets[4].P=new V(0,0,-32);
        g.Jets[5].P=new V(250,0,1);
        var forward=new V(0,0,1);
        Verify(g.Contacts(0,ids,distances)==5,"unfiltered contacts");
        Verify(g.Contacts(0,ids,distances,forward)==3 && ids[0]==1 &&
            ids[1]==4 && ids[2]==3 && distances[2]==8100,"focus, close pass, forward order");
        Verify(g.Contacts(0,new int[1],new double[1],forward)==1,"single marker");
        g.Rain=true;
        Verify(g.Contacts(0,ids,distances,forward)==2 && ids[0]==4 && ids[1]==3,
            "rain must conceal a distant focus");
        Verify(g.Contacts(0,ids,distances,new V(0,0,-1))==2 &&
            ids[0]==4 && ids[1]==2,"turn and restore a culled marker");
    }
    static void Main(){
        ContactCheck();
        SightChecks();
        StormCheck();
        var m=new FlightMotion();
        Verify(m.Read(0,0,0,0)==0,"init");
        Verify(m.Read(.004,.004,0,.016)==0,"quantization");
        Verify(m.Read(-.027,.032,0,.03)==3,"northwest");
        Verify(m.Read(-.027,.032,0,.10)==3,"sample gap");
        Verify(m.Read(-.027,.032,0,.216)==0,"release");
        Verify(m.Read(.003,0,0,.23)==12,"southeast");
        m.Reset();
        m.Read(0,0,90,1);
        Verify(m.Read(.036,0,90,1.05)==1,"heading east");
        Verify(m.Read(.036,0,90,1.08)==1,"held");
        m.Recenter(1.09);
        Verify(m.Read(-.25,0,90,1.10)==1,"ignore recenter");
        Verify(m.Read(.36,0,90,1.20)==0,"ignore large jump");
        m.Key(0,true);m.Key(3,true);
        m.Reset(true);
        Verify(m.Read(0,0,0,1.3)==9,"start held");
        m.Key(0,false);
        Verify(m.Read(0,.024,0,1.35)==8,"bound overrides native");
        m.Key(3,false);
        Verify(m.Read(0,.002,0,1.4)==4,"unbound opposite");
        m.Reset();Verify(m.Read(0,0,0,2)==0,"disconnect");
        Verify(Drive.Throttle(5)==0&&Drive.Lateral(10)==0,"opposites");
        foreach(int key in new[]{0,1,2,4,8,9,6,15}){
            var p=new Pilot(default,new Aim(0,0));
            for(int k=0;k<120;k++)p.Advance(new Aim(0,0,key),Match.Step);
            int side=Drive.Lateral(key);
            Verify(Math.Abs(p.Speed-(91+34*Drive.Throttle(key)))<.1,"speed");
            Verify(Math.Sign(p.P.X)==side&&Math.Sign(p.Bank)==-side&&p.Nose.Heading==0,"lateral "+key);
            Verify(p.Accelerating==(Drive.Throttle(key)>0),"accelerating");
        }
        var pilot=new Pilot(new V(0,0,720),new Aim(0,0));
        pilot.Advance(new Aim(0,0,1),Match.Step);
        Verify(!pilot.Returning,"old edge");
        pilot.P=new V(0,0,1001);
        pilot.Advance(new Aim(0,0,1),Match.Step);
        Verify(pilot.Returning&&pilot.Input==0,"recovery overrides input");
        for(int k=0;k<350;k++)pilot.Advance(new Aim(180,0),Match.Step);
        Verify(!pilot.Returning&&pilot.P.Radius<805,"back inside");
        pilot.P=new V(0,339.99,0);pilot.Nose=new Aim(0,60);
        pilot.Advance(pilot.Nose,Match.Step);
        Verify(pilot.P.Y==340,"altitude");
        var v=new Vortex(0);
        Verify((v.Center-new Vortex(60).Center).Length>25 && new Vortex(60).Spin==154,"moving vortex");
        Verify(v.Strength(v.Center+new V(145,0,0))==0&&v.Strength(v.Center+new V(0,335,0))==0,"range");
        var a=v.Wind(v.Center+new V(40,0,0));var b=v.Wind(v.Center-new V(40,0,0));
        Verify(a.Z<0&&b.Z>0&&a.X<0&&b.X>0&&a.Y>0&&b.Y>0,"swirl and lift");
        var dry=new WingGame(2);
        var wet=new WingGame(2){Rain=true};
        foreach(var g in new[]{dry,wet}){
            g.Jets[0].P=v.Center+new V(0,0,25);
            for(int k=0;k<18;k++)g.Tick(new Aim[2]);
            Verify(g.Hp[0]==5&&g.Hp[1]==5,"no direct damage");
        }
        Verify(dry.Storm==null&&dry.Jets[0].Gust==0&&dry.Jets[0].P.Y==0,"dry");
        Verify(wet.Storm.HasValue&&wet.Jets[0].P.Y>1&&wet.Jets[0].P.X>dry.Jets[0].P.X+3&&wet.Jets[0].Gust>.5,"wet drift");
        wet.Rain=false;wet.Tick(new Aim[2]);Verify(wet.Jets[0].Gust==0,"weather reset");
        foreach(int n in new[]{2,8,16,32})foreach(bool rain in new[]{false,true}){
            var g=new WingGame(n){Rain=rain};var mirror=new WingGame(n){Rain=rain};
            var inputs=new Aim[n];
            for(int i=0;i<n;i++)g.Bots[i]=mirror.Bots[i]=true;
            while(!g.Ended&&g.Frame<5401){g.Tick(inputs);mirror.Tick(inputs);}
            Verify(g.Ended&&mirror.Ended&&g.Frame<=5400,"finish");
            for(int i=0;i<n;i++){
                var j=g.Jets[i];
                Verify((j.P-mirror.Jets[i].P).Length==0&&j.Points==mirror.Jets[i].Points&&g.Hp[i]==mirror.Hp[i]&&g.Hp[i]>=0&&Math.Abs(j.P.Y)<=340,"deterministic");
            }
        }
        Console.WriteLine("Flight controls, recovery, storm, full-length matches PASS. Assertions "+tests);
    }
}
