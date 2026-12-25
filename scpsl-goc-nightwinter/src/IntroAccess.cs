using System.Collections.Generic;
using UnityEngine;
using LabApi.Features.Wrappers;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;

internal sealed partial class Briefing {
    // Two extra 30 Hz ticks place the entire flight on the original song grid.
    internal const float AccessDuration=152f/30f;
    const float Drop=13.380625f;
    const float edge=2.48f;
    static Vector3 station=>table+P(0,3.08f,0);
    readonly List<AdminToy> accessParts=new List<AdminToy>(176);
    Block lattice,rows,cols,traces,glints,terminal,meter,halo;
    readonly Block[] shutters=new Block[2];
    int comm=-1;
    bool accessClosed;
    static Vector3 AccessEye(float t,out Quaternion q){
        // Track the centre of a real opening in the projection table. Maintain
        // a shallow azimuth until the lens has cleared the near edge.
        float k=Settle(t,2.83f,4.88f),s=Ease(t,.02f,2.94f);
        var end=FullEye(0,out var finish);
        q=Quaternion.Slerp(Quaternion.Euler(87,0,0),finish,k);
        // Solve the radius from the height so a pitching orbit never
        // exceeds the playable ceiling at y=400 midway through its arc.
        var target=Vector3.Lerp(station,table+P(-2.45f,.48f,-.45f),k);
        var axis=q*Vector3.forward;
        float height=Mathf.Lerp(station.y+11.38f-1.2f*s,end.y,k);
        return target-axis*((target.y-height)/axis.y);
    }
    void BuildAccess(){
        int first=items.Count;
        Block Rig(Block parent=null){
            var b=Make(parent==null?station:Vector3.zero,Vector3.one,navy,
                       moving:true,parent:parent?.Transform,pivot:true);
            b.MovementSmoothing=55;b.SyncInterval=.033f;
            return b;
        }
        void Ink(Block b,float x,float z,float y,float w,float d,int c,float yaw=0){
            Make(P(x,y,z),P(w,.008f,d),c,Quaternion.Euler(0,yaw,0),parent:b.Transform);
        }
        void Type(Block b,float x,float z,float size,string title){
            var label=TextToy.Create(P(x,.155f,z),XY,Vector3.one*size,null,false);
            label.Parent=b.Transform;label.IsStatic=true;
            label.DisplaySize=new Vector2(465,128);
            label.TextFormat="<size=38>"+title+"</size>";
            Publish(label);
        }
        // A hollow surround, two perpendicular groups of rules and a sliding
        // mask. Never replicate the transform of an individual tick or tile.
        lattice=Rig();rows=Rig(lattice);cols=Rig(lattice);
        glints=Rig(lattice);traces=Rig(lattice);terminal=Rig(lattice);
        halo=Rig(lattice);
        const int field=0x070e1c,rule=0x53738f;
        for(int s=-1;s<=1;s+=2){
            Ink(lattice,0,s*(edge+22),0,92,44.03f,field);
            Ink(lattice,s*(edge+22),0,.009f,44.03f,2*edge+.016f,field);
            Ink(lattice,s*edge,0,.106f,.021f,41,rule);
            Ink(lattice,0,s*edge,.113f,57,.021f,rule);
            Ink(halo,0,s*edge,.138f,2*edge,.025f,0xf6fdff);
            Ink(halo,s*edge,0,.138f,.024f,2*edge,0x87e3fc);
            Ink(halo,0,s*(edge+.035f),.129f,2*edge,.06f,0x35bfff);
            Ink(halo,s*(edge+.035f),0,.129f,.06f,2*edge,0x35bfff);
            Type(traces,0,2.79f*s,.058f,s==1?
                "<#6B97B7>GOC    /    02        +        DEFENSE GRID        +        BRIDGE    A</color>":
                "<#6B97B7>CHANNEL   01      /      SECURE          +          VECTOR   337</color>");
            for(int a=-1;a<=1;a+=2){
                float x=a*edge,z=s*edge;
                Ink(traces,2*x,2*z,.095f,edge*2.82843f,.019f,0x8195aa,-45*a*s);
                Ink(lattice,x-.17f*a,z,.125f,.34f,.039f,0xc6faff);
                Ink(lattice,x,z-.17f*s,.124f,.04f,.34f,0xc6faff);
                Ink(lattice,x*3,z*3,.075f,.14f,.14f,0x86aec7);
            }
        }
        // Minute graduations: 12x12 sectors, sparse active quadrants, plus
        // registration marks. Hide the centre of every rule under the iris.
        const float unit=edge*.5f;
        for(int i=-6;i<=6;i++){
            if(Mathf.Abs(i)==2)continue;
            float x=unit*i;
            int tone=i%2==0?0x365171:0x263d5a;
            Ink(rows,0,x,.041f,edge*6,.022f,tone);
            Ink(cols,x,0,.052f,.022f,edge*6,tone);
            if(i%2!=0)continue;
            for(int a=-1;a<=1;a+=2){
                Ink(rows,a*4*unit,x,.063f,.143f,.029f,0x83a4c3);
                Ink(cols,a*4*unit,x,.072f,.029f,.143f,0x83a4c3);
                if(i!=0)continue;
                Ink(rows,0,a*4*unit,.065f,.143f,.03f,0x89a8c0);
                Ink(cols,0,a*4*unit,.073f,.03f,.143f,0x89a8c0);
            }
        }
        for(int a=0;a<4;a++){
            // Three finer sub-cells per quadrant. Avoid lining up a solid
            // shelf of pixels when the camera tilts towards the far rim.
            float sx=a%2==0?1:-1,sz=a<2?1:-1;
            float x=(sx==sz?3:5)*sx*unit,z=(sx==sz?5:1)*sz*unit;
            for(int i=-1;i<=1;i+=2){
                Ink(rows,x,z+unit*.5f*i,.04f,2*unit,.017f,0x314b69);
                Ink(cols,x+unit*.5f*i,z,.05f,.017f,2*unit,0x314b69);
                Ink(glints,x+unit*.75f*i,z+unit*.25f*i,.028f,.58f,.58f,i>0?0x2a486b:0x1a314f);
            }
            Ink(glints,sx*unit*3.5f,sz*unit*2.5f,.02f,1.21f,1.21f,0x1c3355);
            Ink(glints,sx*unit*1.5f,sz*unit*4.5f,.02f,1.21f,1.21f,0x132a48);
            Ink(glints,sx*unit*5.5f,sz*unit*3.5f,.02f,1.21f,1.21f,0x294566);
        }
        // Both leaves retract from the centreline. The bridge appears first
        // and remains visible as the near and far edges roll off the screen.
        for(int i=0;i<2;i++){
            int sign=2*i-1;
            var side=shutters[i]=Rig(lattice);
            side.Position=P(0,0,sign*edge);
            Ink(side,0,-sign*edge*.5f,.084f+i*.001f,edge*2+.009f,edge+.008f,0x060e1a);
            Type(side,-1.38f,-sign*.97f,.043f,i==0?
                "<#385B77>AZ    337    /    R  02\nALT   035    /    A  01</color>":
                "<#385B77>SYS    02    /   RLY  1\nD/L   002    /   RX   3</color>");
            Type(side,1.31f,-sign*1.12f,.049f,i==0?
                "<#385B77>+   02 / A    +\n LZ    01   07</color>":
                "<#385B77>+    02   RF   +\n 01   /    137</color>");
            Ink(side,0,-sign*(edge-.024f),.097f,edge*2,.024f,0x1e344d);
        }
        Type(terminal,0,.38f,.139f,"<b><#E2F5FF>S I T E   /   0 2</color></b>");
        Type(terminal,0,-.53f,.081f,"<#84BBDC>A I R    D E F E N S E</color>");
        for(int s=-1;s<=1;s+=2){
            float z=1.81f*s;
            Ink(terminal,0,z,.116f,3.92f,.015f,0x28415b);
            Ink(terminal,-1.88f,z-.16f*s,.116f,.16f,.04f,0x7fe5ff);
            for(int i=0;i<6;i++)
                Ink(terminal,1.01f+i*.17f,z-.166f*s,.12f,.084f,.12f+(i%3)*.056f,0x416888);
        }
        Ink(terminal,0,-.133f,.116f,2.56f,.067f,0x28425c);
        meter=Rig(terminal);
        Ink(meter,1.28f,-.133f,.133f,2.56f,.047f,0xc6faff);
        meter.Position=P(-1.28f,0,0);
        AccessMotion(0);
        accessParts.AddRange(items.GetRange(first,items.Count-first));
        items.RemoveRange(first,accessParts.Count);
        Note("ACCESS ready pieces="+accessParts.Count);
    }
    void AccessMotion(float t){
        float stride=.001f+.999f*Settle(t,.03f,.96f);
        rows.Scale=P(stride,1,1);
        cols.Scale=P(1,1,.001f+.999f*Settle(t,.15f,1.12f));
        glints.Position=P(0,-.12f*(1-Settle(t,.44f,1.07f))-.16f*Settle(t,2.92f,3.38f),0);
        traces.Position=P(0,-.2f*(1-Settle(t,.99f,1.44f)),0);
        terminal.Scale=P(1,1,.001f+.999f*Settle(t,1.05f,1.52f)-.999f*Settle(t,3.28f,3.86f));
        meter.Scale=P(.001f+.999f*Ease(t,1.37f,3.15f),1,1);
        // The portal grows in perspective, then exposes the same relief that
        // the native survey scanner will sweep. No camera cut or extra map.
        float zoom=Settle(t,3.19f,4.73f),escape=Settle(t,4.57f,5.08f);
        lattice.Scale=P(1+4.77f*zoom+18*escape,1,1+2.98f*zoom+20*escape);
        if(t>=2.92f)lattice.Position=station+P(-1.85f*zoom,0,-3.48f*zoom);
        halo.Position=P(0,-.32f*(1-Settle(t,3.90f,4.28f)),0);
        if(t>=4.02f){
            rows.Position=cols.Position=terminal.Position=P(0,-7,0);
            var aperture=Settle(t,4.09f,4.68f);
            shutters[0].Scale=shutters[1].Scale=P(1,1,1-.999f*aperture);
            siteBeacon.Intensity=92*Settle(t,4.34f,4.82f);
        }
    }
    internal Vector3 Access(float t,out Quaternion q,out string msg){
        msg=null;
        if(t>=0){
            if(comm==-1)Reveal();
            AccessMotion(t);
            int state=t<.32f?0:t<1.52f?1:t<2.72f?2:t<2.98f?3:t<4.32f?4:5;
            if(comm!=state){
                comm=state;
                var h=new EdgeDisplay();
                h.Pair("20.22","GOC   /   02","SITE–02   /   A",EdgeDisplay.Ice,64);
                h.Pair("18.64","防空链路   /   AIR DEFENSE",state<4?"UPLINK    02":"LINKED    02",EdgeDisplay.White);
                h.Pair("7.98",state<2?"RX   01":state<4?"RX   02":"RX   03",state<2?"SYNC":state<4?"AUTH":"LOCK",EdgeDisplay.Gold,58);
                if(state==1||state==2||state==4){
                    h.Center("-2.56",state==4?"准备切入。":"接入 Site-02 防空。",EdgeDisplay.White,92);
                    h.Center("-4.35",state==4?"Stand by for entry.":"Linking to Site-02 air defense.","C2E8FF",70);
                }
                msg=h.ToString();
                Note($"ACCESS phase={comm} at={t:F3}");
            }
        }
        return AccessEye(t,out q);
    }
    internal void ReleaseAccess(float time){
        if(!accessClosed){
            accessClosed=true;
            siteBeacon.Intensity=92;
            lattice.Scale=Vector3.one*.001f;
            lattice.Position=table+P(0,-12,0);
            Note($"MAP at={time:F3} linkParts={accessParts.Count}");
        }
        for(int i=0;i<3&&accessParts.Count>0;i++){
            int index=accessParts.Count-1;
            var obj=accessParts[index];accessParts.RemoveAt(index);
            if(obj!=null&&!obj.IsDestroyed)obj.Destroy();
        }
    }
}
