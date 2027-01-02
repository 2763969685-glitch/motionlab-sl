using System;
using UnityEngine;
using LabApi.Features.Wrappers;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

// An upright sword enclosed by three independently turning ecliptics. Y is up.
// Distances are relative to the locked hit, never to the observer.
public sealed partial class Meridian
{
    // The native surface sky can occlude transparent toys. Keep every
    // structural line depth-writing, with blue glass only in the inlays.
    readonly Color[] ink={
        new(.17f,.45f,1.3f,.11f),new(.22f,.8f,1.5f,.3f),new(.33f,.8f,1.8f,.26f),
        new(.46f,.85f,2.52f),new(.79f,1.39f,3.3f),new(2.08f,2.5f,3.29f),
        new(1.31f,1.16f,.94f),new(.52f,2.13f,2.85f),new(2.72f,1.12f,.6f),
        new(.28f,1.05f,2.12f,.12f),new(.52f,1.46f,2.71f,.16f),new(.32f,1.39f,2.67f,.16f),
        new(2.35f,2.93f,3.64f),new(.51f,1.03f,3.12f),new(1.72f,.92f,.62f),new(.63f,2.31f,3.19f),
        new(.47f,.65f,2.48f),new(.32f,.89f,1.43f,.54f),new(.23f,.56f,1.35f,.49f),new(.24f,1.06f,2.41f,.28f)
    };
    // Local roots 1..7 share one moving clock. The sword has its own plumb line.
    static Vector3 Hub=>new(0,61,20);
    static int Parent(int i)=>i>=1&&i<=7?0:i>=11&&i<=13?10:-1;
    static bool Mounted(int i)=>Parent(i)>=0;
    static Vector3 Home(int i)=>i switch {
        20=>Hub+down*32,
        21 or 22=>zero,
        10=>up*12,
        _=>Hub
    };
    static Quaternion Turn(float a)=>Quaternion.AngleAxis(a,forward);
    static float S(float t,float lo,float hi){float a=Clamp01((t-lo)/(hi-lo));return a*a*(3-2*a);}
    static float W(float t,float a,float b,float c,float d)=>S(t,a,b)*(1-S(t,c,d));
    static float Burst(float t,float duration){float u=1-Clamp01(t/duration);return 1-u*u*u;}
    static float Pulse(float t,float time,float width)=>Exp(-Pow((t-time)/width,2));
    // Capture the first pose before spawning. Even an invisible pivot would
    // otherwise send a second transform after all children were loaded.
    readonly (Vector3 position,Quaternion rotation)[] initial = new (Vector3,Quaternion)[Roots];
    bool staging,thirdPair;
    void Stage(){
        staging=true;thirdPair=false;
        try {
            Dial(0);Metal(0);Volley(0);Blade(0,0,Size(0));
            initial[22]=(target+Home(22),Turn(0));
        } finally { staging=false; }
    }
    void Pose(int i,Vector3 local,Quaternion q,float size)=>Pose(i,local,q,one*size);
    void Pose(int i,Vector3 local,Quaternion q,Vector3 size){
        if(staging){initial[i]=(Mounted(i)?local:target+local,q);return;}
        var r=rigs[i];
        if(size.x<.001f||size.y<.001f){
            // Preposition hidden pivots before interpolation starts.
            if(last<=0){r.Position=Mounted(i)?local:target+local;r.Rotation=q;}
            if(r.Scale.x>.0002f)r.Scale=one*.0001f;
            return;
        }
        var p=Mounted(i)?local:target+local;
        if((r.Position-p).sqrMagnitude>.0000001f)r.Position=p;
        bool strike=i==10&&last==14*Rate;
        if(strike||((i==5||i==6)&&last==352)||Abs(Quaternion.Dot(r.Rotation,q))<.999998f)r.Rotation=q;
        if(strike||(r.Scale-size).sqrMagnitude>.00000001f)r.Scale=size;
    }
    internal static float Angle(float t)=>12*Sin((t-5)*1.8f)*W(t,5,5.85f,7.88f,8.92f);
    internal static float Size(float t)=>(.985f+.11f*S(t,5.02f,8.45f))*(1-S(t,14.61f,15.78f));
    static float Lift(float t){
        float u=Clamp01((t-12.94f)/1.045f);
        return (12+3*S(t,8.12f,8.95f)+40*S(t,8.82f,11.72f))*(1-u*u*(.55f+.45f*u));
    }
    void Dial(float t){
        float a=S(t,.13f,1.45f);
        for(int i=1;i<=4;i++){
            int j=(i-1)/2,sign=i%2==1?-1:1;
            float open=Clamp01(a*2-j);
            var pin=Turn(sign*j*90)*down*32;
            Pose(i,pin,Turn(sign*(j+.5f)*90),new Vector3(open,S(open,0,.7f),S(open,0,.25f)));
        }
        float h=W(t,0,1.02f,1.38f,2.18f);
        Pose(20,Home(20),Turn(0),new Vector3(1,h,1));
        Pose(21,up*.14f,Turn(0),W(t,.12f,.83f,13.89f,14.15f));
    }
    void Metal(float t){
        float w=Max(0,t-1.21f),live=S(t,1.21f,2.31f);
        // Keep rocking throughout the suspended beat. The impact kicks the rim back.
        float swing=Sin(w*1.51f),kick=t<14?0:Sin((t-14)*6)*Exp(-3*(t-14));
        var tilt=Quaternion.Euler(live*(7+13*Sin(w*1.36f)) + kick*24,
                       live*(26*Sin(w*1.08f)),live*13*swing);

        Pose(0,Hub,tilt,W(t,.02f,.14f,14.32f,15.71f));
        float hands=W(t,.89f,1.76f,14.05f,14.77f);
        float rewind=S(t,8.82f,11.68f);
        float time=Max(0,t-1.17f)*2;
        float tooth=Floor(time)+S(time-Floor(time),0,.32f);
        Pose(5,forward*-1.15f,Turn((-30*tooth)*(1-rewind)),new Vector3(hands,hands,1));
        Pose(6,forward*-1.85f,Turn((62-2.5f*tooth)*(1-rewind)),new Vector3(hands,hands,1));
        Pose(7,forward*-2.62f,Turn(-41*Sin(w*2.81f)-13*swing),new Vector3(hands,hands,1));
        float ease=S(t,8.91f,11.75f);
        for(int j=0;j<2;j++){
            float f=Max(0,t-.49f-j*.51f);
            // The outer inscription stays readable even while the foreground
            // ecliptic turns edge-on. It uses the former inner orbit's pivot.
            var q=j==0?Quaternion.Euler(54+18*Sin(f*1.46f),34*Sin(f*.92f),f*24)
                      :Quaternion.Euler(-10+8*Sin(f*.84f),16*Sin(f*.76f+1.68f),22.5f-f*13.5f);
            var pivot=Hub+forward*(j==0?-13:10)+up*(j==0?ease*7:-ease*2.5f);
            float u=S(f,0,1.19f)*(1-S(t,14.04f+.17f*j,15.03f+.17f*j));
            Pose(j+8,pivot,q,u);
        }
    }
    internal static float Arrival(int j)=>3.06f+.68f*j;
    internal static Vector3 Socket=>up*(12+49*.985f);
    void Volley(float t){
        // Pairs 1 and 3 have identical glass, tips and fins. Pair 1 is
        // invisible from 3.19 s, pair 3 only emerges at 3.81 s. Move once
        // inside that gap, or directly to its current pose after a stall.
        bool swap=!thirdPair && t>=3.40f;
        if(swap)thirdPair=true;
        for(int j=thirdPair?1:0;j<=(thirdPair?2:1);j++){
            float dt=t-Arrival(j);
            var q=Quaternion.Euler(0,j==1?-16:9,j==0?33:j==1?-29:9);
            float u=Clamp01(-dt/.58f);
            float travel=73*u*(1.2f-.2f*u);
            float alpha=W(dt,-.61f,-.45f,.013f,.13f);
            for(int side=0;side<2;side++){
                var p=Socket+q*new Vector3((side*2-1)*travel,0,0);
                int id=14+(j%2)*2+side;
                if(swap && j==2){
                    rigs[id].Scale=one*.0001f;
                    rigs[id].Position=target+p;
                    rigs[id].Rotation=q;
                }
                Pose(id,p,q,new Vector3(alpha*(.18f+.82f*S(-dt,0,.17f)),alpha,alpha));
            }
        }
    }
    void Blade(float t,float angle,float size){
        float length=S(t,1.26f,2.87f);
        float width=S(t,1.36f,2.23f);
        Pose(10,up*Lift(t),Quaternion.Euler(0,angle,0),new Vector3(width,length,width)*size);
        if(!locked){
            var socket=up*49;
            float gem=S(t,3.05f,3.32f),grip=S(t,3.72f,4.12f),guard=S(t,4.41f,4.84f);
            Pose(13,socket,Turn(0),gem);
            Pose(12,socket,Turn(0),new Vector3(1,grip,1));
            Pose(11,socket,Turn(0),new Vector3(guard,guard,1));
            if(t>=4.85f)locked=true;
        }
        if(t>=12.94f&&t<=14.5f){
            byte gain=Gain(t>=13.98f&&t<14.1f?0:52);
            if(rigs[10].MovementSmoothing!=gain)rigs[10].MovementSmoothing=gain;
        }
    }
    void Light(int i){
        int node=i==2?10:i==3?0:-1;
        Vector3 p=i switch{
            1=>Hub+new Vector3(-21,3,-29),
            2=>new(0,32,-9),
            3=>new(21,3,-29),
            _=>up*5
        };
        var l=LightSourceToy.Create(node<0?target+p:zero,node<0?null:rigs[node].Transform,false);
        if(node>=0)l.Position=p;
        l.IsStatic=true;l.ShadowType=LightShadows.None;
        l.Type=i==0?LightType.Directional:LightType.Point;
        if(i==0)l.Rotation=Quaternion.Euler(-29,178,0);
        l.Range=i==4?58:i==1||i==3?84:32;
        l.Color=i switch{0=>new(.81f,.9f,1),1=>new(.37f,.74f,1),2=>new(.38f,.81f,1),3=>new(.46f,.69f,1),_=>new(.75f,.94f,1)};
        l.Intensity=0;lamps[i]=l;Spawn(l,Roots+i);
    }
    void Illuminate(float t){
        float sky=W(t,0,.42f,15.42f,15.96f);
        float hit=t<14||t>15.5f?0:Exp(-6.8f*(t-14));
        for(int i=0;i<Lights;i++){
            float power=i switch{
                0=>2.25f*sky,
                1=>36400*sky,
                2=>W(t,1.93f,3,14.7f,15.86f)*1460,
                3=>W(t,.73f,1.62f,14.52f,15.78f)*36500,
                _=>13400*hit
            };
            if(Abs(lamps[i].Intensity-power)>(power==0?0:.02f))lamps[i].Intensity=power;
        }
    }
    bool locked,volleyDone;
    int metalSlot,bladeSlot,arcSlot;
    void Frame(float t){
        bool impact=last==14*Rate,final=last==EndFrame;
        // Align background pivots on the same six sends per second. The
        // drawing, the three converging pairs and the drop keep their own beats.
        int metal=last/5,arc=last/2,blade=t>=12.9f&&t<=14.13f?last:t>=5?last/3:last/2;
        if(metalSlot!=metal||last==352||impact||final){
            metalSlot=metal;Metal(t);Illuminate(t);
            if(t>=14){
                float u=t-14;
                float a=1-S(u,.42f,1.30f);
                float r=(.13f+2.72f*Burst(u,1.42f))*a;
                Pose(22,up*(.51f+u*1.29f),Turn(0),new Vector3(r,a,r));
            }
        }
        if((arcSlot!=arc&&(t<2.4f||t>=13.86f&&t<=14.52f))||final){arcSlot=arc;Dial(t);}
        if(!volleyDone&&(t>2.4f||final)){Volley(t);volleyDone=t>=4.6f;}
        float angle=Angle(t),size=Size(t);
        if(bladeSlot!=blade||last==352||impact||final){bladeSlot=blade;Blade(t,angle,size);}
        if((int)t!=sec){sec=(int)t;if(Config.ShowHud)Hud(sec);}
        if(logDir!=null){
            var tip=rigs[10].Position;
            string V(Vector3 v)=>FormattableString.Invariant($"{v.x:F4},{v.y:F4},{v.z:F4}");
            path.Add(FormattableString.Invariant($"{t:F3},{V(target)},{V(tip)},{angle:F4},{rigs[10].Scale.y:F5},{V(viewer?.Position??zero)}"));
        }
    }

    void Hud(int s){
        if(s!=0&&s!=12)return;
        string phase=s==0?"启钟":"锁定";
        int next=s+2;
        string place=onBridge?"A 桥":"落点";
        string hint=$"<align=center><size=32>{new string('\n',14)}</size><size=22><mark=#091521CF>  <color=#E4F9FF>天 衡   {phase}</color>    <color=#FFC873>{place}</color>  </mark></size></align>";
        foreach(var p in Player.List){
            if(p.IsAlive&&(p==viewer||(p.Position-target).sqrMagnitude<=240*240))
                p.SendHint(hint,next-s-.04f);
        }
    }
}
