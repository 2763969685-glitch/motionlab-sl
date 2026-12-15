using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkyDuel;

// A local miniature sky surrounds each stationary camera. Only group roots move.
// The other scene is physically outside the opaque sky walls in all directions.
internal sealed partial class Sky : IDisposable
{
    private readonly List<Kit> pieces=new();
    private readonly Vector3 center;
    private Kit own=null!,other=null!,bracket=null!,guide=null!,cloud=null!,thrust=null!;
    private Kit deck=null!,ring=null!;
    private bool cockpit;
    private int chargeStart,warningStart,healthStart,guideMarks;
    private const int Segments=6;
    // Scale the distant scenery, rival and parallax together to preserve
    // angular size. The instruments and chase camera stay at their old depth.
    private const float Horizon=.60f;
    private int bracketMarks;
    private int paintedCharge=-1,paintedHealth=-1;
    private string paintedAlert="";
    private float lastGuideSize,lastThrust;
    internal void SetLight(int level)
    {
        float gain=level==1?.55f:level==3?1.60f:1f;
        foreach(var k in pieces) k.SetLight(gain);
    }
    private const string Ready="73FFC1",Evade="BAA3FF",Impact="FF6555",Dull="435768";
    private string accent="6BECFF",opponent="FFB15B";
    internal int Count { get { int n=0; foreach(var k in pieces) n+=k.Count; return n; } }
    internal Sky(Vector3 anchor) { center=anchor; }
    private Kit Add(bool visible=true,byte smoothing=80)
    {
        var k=new Kit(center,visible,smoothing);
        pieces.Add(k); return k;
    }
    internal bool SwitchView() => cockpit=!cockpit;
    private static Vector3 Pt(float x,float y,float z) => new(x,y,z);
    internal void Build(int side)
    {
        if(side==1) { accent="FFCB76"; opponent="66F5FF"; }
        var room=Add();
        room.Set(center,Quaternion.identity);
        room.EnsureSeatOrigin(center);
        BuildDawn(room);
        // Both long-range fills reach even the far corners of this sky.
        // The cameras are 410 m apart, well beyond either light's reach.
        room.Lamp(Pt(-8,18,10),"FFF6E9",156,1.70f);
        room.Lamp(Pt(8,-17,-8),"D5EDFF",150,1.35f);
        room.Lamp(Pt(0,1.1f,0),"F4FAFF",10,1.50f);
        own=Add(); Airframe(own,side,.127f);
        other=Add(); Airframe(other,1-side,.365f*Horizon);
        thrust=Add();
        for(int i=-1;i<=1;i+=2)
            thrust.Ball(Pt(i*.091f,0,-.14f),Pt(.057f,.057f,.32f),side==0?"81EEFF":"FFBC6D");
        guide=Add(true,112);
        // Tiny chevron at the actual direction of travel. The world-space nose lags the mouse.
        for(int s=-1;s<=1;s+=2)
            guide.Beam(Pt(s*.032f,0,0),Pt(s*.215f,-.065f,0),.016f,.021f,"C2FFF7");
        guide.Ball(Vector3.zero,Vector3.one*.041f,"FAFFFE");
        chargeStart=guide.Mark;
        for(int i=0;i<Segments;i++)
        {
            float u=i-(Segments-1)*.5f;
            guide.Box(Pt(.072f*u,-.165f+u*u*.004f,0),Pt(.058f,.024f,.018f),Dull,Pt(0,0,6*u));
        }
        warningStart=guide.Mark;
        for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
                guide.Beam(Pt(s*.72f,.016f*t,0),Pt(s*.63f,.175f*t,0),.025f,.025f,accent);
        guideMarks=guide.Mark;
        // Keep dark outlines independent of the changing warning colour.
        for(int s=-1;s<=1;s+=2)
            guide.Beam(Pt(s*.029f,0,.024f),Pt(s*.226f,-.069f,.024f),.014f,.046f,"173652");
        guide.Ball(Pt(0,0,.031f),Pt(.065f,.065f,.025f),"173652");
        bracket=Add();
        for(int i=-1;i<=1;i+=2)
        {
            bracket.Box(Pt(3.56f*i,0,0),Pt(.14f,1.6f,.095f),opponent);
            for(int j=-1;j<=1;j+=2)
                bracket.Box(Pt(3.34f*i,j*.77f,0),Pt(.5f,.13f,.095f),opponent);
        }
        bracketMarks=bracket.Mark;
        // Fixed dark edges preserve the shape against a bright cloud. The
        // bracket always faces the camera, so its fill follows the visible side.
        for(int i=-1;i<=1;i+=2)
        {
            bracket.Box(Pt(3.56f*i,0,.12f),Pt(.26f,1.74f,.09f),"173652");
            for(int j=-1;j<=1;j+=2)
                bracket.Box(Pt(3.34f*i,j*.77f,.12f),Pt(.62f,.25f,.09f),"173652");
        }
        bracket.Lamp(Pt(-1.5f,2.4f,-4.6f),"FFF6E8",9,1.95f);
        bracket.Scale(Vector3.one*Horizon);
        // A quick outgoing wave. The eight pieces share one transform and
        // remain hidden between pulses. No toy is spawned by an input event.
        ring=Add(false,0);
        for(int i=0;i<8;i++)
        {
            float angle=i*Mathf.PI/4;
            ring.Box(Pt(Mathf.Sin(angle),Mathf.Cos(angle),0),Pt(.6f,.055f,.045f),accent,Pt(0,0,-45*i));
        }
        deck=Add(false,100);
        BuildDeck(side);
        BuildFeedback();
    }
    private void BuildDeck(int side)
    {
        string rim=side==0?"3D6C88":"826346";
        // Open canopy with a clear centre. The dashboard is below the lower
        // edge of the tracking region and stays upright during a barrel roll.
        for(int s=-1;s<=1;s+=2)
        {
            Vector3 sill=Pt(s*1.75f,-.81f,2.21f);
            Vector3 mid=Pt(s*2.04f,.64f,2.44f),top=Pt(s*1.34f,1.44f,2.46f);
            deck.Beam(sill,mid,.085f,.085f,"293F53");
            deck.Beam(mid,top,.095f,.095f,rim);
            deck.Beam(Pt(s*1.73f,-.76f,2.21f),Pt(s*1.81f,-.38f,2.27f),.036f,.036f,accent);
            deck.Beam(Pt(s*.49f,-1.13f,2.54f),sill,.24f,.24f,"283E51");
            deck.Beam(Pt(s*.51f,-1.01f,2.49f),Pt(s*1.59f,-.73f,2.23f),.036f,.036f,rim);
            deck.Box(Pt(s*.88f,-1.12f,2.32f),Pt(.45f,.24f,.18f),rim,Pt(0,-s*14,s*13));
            deck.Box(Pt(s*.88f,-1.085f,2.21f),Pt(.33f,.035f,.03f),accent,Pt(0,-s*14,s*13));
        }
        deck.Box(Pt(0,-1.17f,2.52f),Pt(1.27f,.4f,.46f),"1A2F43");
        deck.Box(Pt(0,-1.005f,2.29f),Pt(1.18f,.04f,.07f),rim);
        healthStart=deck.Mark;
        for(int i=0;i<Match.Goal;i++)
            deck.Box(Pt((i-(Match.Goal-1)*.5f)*.179f,-1.105f,2.26f),Pt(.15f,.061f,.033f),accent);
    }
    private static void Airframe(Kit k,int side,float scale)
    {
        bool bird=side==0;
        string shell=bird?"EDF7FF":"75869E",steel=bird?"90BAD6":"46576D";
        string mark=bird?"22CEF5":"FFB048",ink=bird?"183A64":"212734";
        Vector3 S(float x,float y,float z)=>Pt(x,y,z)*scale;
        k.Ball(S(0,0,.45f),S(2.16f,1.65f,15.8f),shell);
        k.Ball(S(0,.41f,3.1f),S(1.38f,1.44f,4.35f),ink);
        k.Ball(S(0,.68f,3.19f),S(1.16f,1.08f,3.72f),bird?"52ACC8":"CE9257");
        k.Ball(S(0,.5f,-1.56f),S(1.23f,1.08f,6.18f),steel);
        k.Beam(S(0,.99f,-.75f),S(0,.92f,-4.9f),.25f*scale,.09f*scale,mark);
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*(bird?7.4f:6.5f),z=bird?-3.92f:-4.81f;
            k.Ball(S(s*.84f,-.08f,-1.7f),S(1.39f,1.35f,10.56f),steel);
            k.Beam(S(s*.81f,.01f,1.83f),S(x,z*.07f,z),1.53f*scale,.27f*scale,shell);
            k.Beam(S(s*1.01f,.05f,-.6f),S(.88f*x,z*.07f,z-.42f),1.8f*scale,.25f*scale,shell);
            k.Beam(S(s*1.13f,.03f,-2.8f),S(x*.74f,z*.07f,z-.51f),1.5f*scale,.18f*scale,steel);
            k.Beam(S(s*2.2f,.18f,.65f),S(x*.94f,z*.07f+.19f,z+.54f),.36f*scale,.094f*scale,mark);
            k.Beam(S(s*1.04f,.2f,-5.5f),S(x*.51f,.37f,-7.3f),1.57f*scale,.21f*scale,shell);
            k.Ball(S(s*.84f,0,-6.25f),S(1.27f,1.18f,2.96f),ink);
            k.Ball(S(s*.84f,0,-7.4f),S(.84f,.83f,1.4f),mark);
            k.Ball(S(s*.84f,0,-7.73f),S(.52f,.51f,.92f),"FFFBF2");
            float sweep=bird?3.25f:2.1f;
            k.Beam(S(s*1.23f,.36f,-4.67f),S(s*sweep,bird?1.95f:2.86f,-6.75f),.24f*scale,1.6f*scale,ink);
            k.Beam(S(s*sweep,bird?1.95f:2.86f,-6.75f),S(s*sweep,bird?1.95f:2.86f,-5.65f),.21f*scale,.21f*scale,mark);
            if(bird) k.Beam(S(s*.72f,.23f,3.13f),S(s*3.19f,.04f,1.58f),.74f*scale,.16f*scale,steel);
        }
    }
    private static Vector3 World(V v)=>new((float)v.X,(float)v.Y,(float)v.Z);
    private static Quaternion Facing(Pilot p)=>Quaternion.Euler((float)-p.Nose.Climb,(float)p.Nose.Heading,0);
    private static Quaternion Spin(Pilot p)=>Quaternion.AngleAxis((float)p.Roll,Vector3.forward);
    internal void Show(Match m,int slot,Vector3 eye)
        => Show(m,slot,eye,Facing(m.Pilots[slot]));
    internal void Show(Match m,int slot,Vector3 eye,Quaternion camera,int tailFrames=0)
    {
        var p=m.Pilots[slot]; var q=m.Pilots[1-slot];
        Quaternion facing=Facing(p);
        bool ready=m.CanPulse(slot);
        int feedbackFrame=m.Frame+tailFrames;
        int age=feedbackFrame-p.PulseFrame,incoming=feedbackFrame-q.PulseFrame;
        string alert=incoming<32 ? (q.PulseHit?Impact:Evade) : p.Shield?Evade:
            q.Charged?Impact:q.Progress>.55?"FF9B54":accent;
        float kick=Incoming(eye,camera,incoming,q.PulseHit);
        ShowSlipstream(eye,camera,p,tailFrames);
        if(cockpit)
        {
            deck.Set(eye+facing*Pt(0,-.037f*kick,.025f*kick),
                facing*Quaternion.AngleAxis((float)p.Bank*.16f+1.25f*kick,Vector3.forward));
            int health=m.Health(slot);
            if(health!=paintedHealth || alert!=paintedAlert)
            {
                deck.Tint(alert,healthStart,health);
                deck.Tint(Dull,healthStart+health,Match.Goal-health);
                paintedHealth=health;
                paintedAlert=alert;
            }
        }
        else
        {
            Quaternion rotation=facing*Quaternion.Euler(3*kick,0,5*kick)*Spin(p);
            Vector3 point=eye+facing*Pt(0,-1.31f-.094f*kick,4.13f+.075f*kick);
            own.Set(point,rotation);
            thrust.Set(point+rotation*Pt(0,0,-.99f),rotation);
            float length=p.Mode==Move.Burst?3.5f:p.Mode==Move.Curve?.33f:1;
            if(lastThrust!=length)
            {
                thrust.Scale(Pt(1,1,length));
                lastThrust=length;
            }
            thrust.Tint(alert);
        }
        own.Visible(!cockpit); thrust.Visible(!cockpit); deck.Visible(cockpit);
        guide.Set(eye+facing*Vector3.forward*4.4f,facing);
        // A single swell when full, then hold steady until the pilot acts.
        int fullAge=m.Frame-p.ChargedAt;
        float swell=ready && fullAge<14 ? .17f*(1-fullAge/14f):0;
        float size=ready?1.19f+swell:p.Tracking?1.09f:1;
        if(lastGuideSize!=size)
        {
            guide.Scale(Vector3.one*size);
            lastGuideSize=size;
        }
        guide.Tint(age<TravelFrames?"FFFBDF":ready?Ready:p.Tracking?accent:"E2F5FF",0,chargeStart);
        int lit=ready?Segments:(int)(p.Progress*Segments);
        int charge=ready?Segments+1:lit;
        if(paintedCharge!=charge)
        {
            guide.Tint(ready?Ready:accent,chargeStart,lit);
            guide.Tint(Dull,chargeStart+lit,Segments-lit);
            paintedCharge=charge;
        }
        guide.Tint(alert,warningStart,guideMarks-warningStart);
        Vector3 delta=World(m.Relative(slot));
        float range=delta.magnitude;
        Vector3 normal=range<.1f?Vector3.forward:delta/range;
        float distance=Horizon*(12+44*(1-Mathf.Exp(-range/326)));
        Vector3 enemy=eye+normal*distance;
        other.Set(enemy,Facing(q)*Spin(q));
        Quaternion billboard=Quaternion.LookRotation(normal,Math.Abs(normal.y)>.995f?Vector3.forward:Vector3.up);
        bracket.Set(enemy,billboard);
        string target=age<30?(p.PulseHit?Ready:Evade):q.Shield?Evade:ready?Ready:p.Tracking?"FFFBCA":opponent;
        bracket.Tint(target,0,bracketMarks);
        PointToRival(eye,camera,normal,target);
        Outgoing(eye,normal,distance,billboard,age,p.PulseHit);
        cloud.Set(center-Vector3.ClampMagnitude(World(p.P)*.013f,9f)*Horizon,Quaternion.identity);
    }
    public void Dispose()
    {
        foreach(var k in pieces) k.Dispose();
        pieces.Clear();
    }
}

