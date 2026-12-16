using System;
using Mirror;
using RainControl;
using UnityEngine;

namespace SkyDuel;

// Coordinates are the same 128-unit drawing used by Icons/*.svg, Y down.
internal readonly struct GatePart {
    readonly float x,y,w,h,angle;
    readonly string color;
    readonly bool oval;
    internal GatePart(float x,float y,float w,float h,float angle,string color,bool oval){
        this.x=x;this.y=y;this.w=w;this.h=h;this.angle=angle;this.color=color;this.oval=oval;
    }
    internal void Draw(Kit kit,int layer,float u=.0215f,float shift=0){
        var p=new Vector3(shift+x*u,-y*u,-layer*.005f);
        var q=Quaternion.Euler(0,0,-angle);
        if(oval)kit.Oval(p,new Vector3(w*u,.003f,h*u),color,q*Quaternion.Euler(90,0,0));
        else kit.Plate(p,new Vector3(w*u,h*u,.006f),color,q);
    }
}

// The eight static emblems form one rail. Only two indicator colors change
// when A/D swaps the centre badge. Its stream is independent of the doors.
internal sealed class GateStand : IDisposable {
    readonly SeatStream shell,railStream;
    readonly Kit frame,left,right,rail;
    readonly int[] lights=new int[10];
    readonly Vector3 stripOrigin;
    readonly Quaternion stripRotation;
    const float Pitch=.383f;
    internal const int Sun=8,Rain=9;
    int weather=-1;
    internal int Hover {get;private set;}=-1;
    internal bool RainSelected=>weather==Rain;
    // Gap before the two weather controls. Drawing and picking share this grid.
    static float TileX(int i)=>(i-4.5f)*Pitch+(i>=Sun?.082f:-.082f);
    internal Vector3 TileCenter(int i)=>stripOrigin+stripRotation*V(TileX(i),0,0);
    int lit=-1;
    bool railReady;
    readonly Vector3 center;
    readonly Quaternion facing;
    readonly float scale;
    SeatStream drawing;
    Kit badge;
    int shown;
    float begin=-1,next,from;
    bool first=true,closing;
    internal int Type {get;private set;}
    internal int Count=>frame.Count+left.Count+right.Count+badge.Count+rail.Count;
    internal int ActiveTile=>lit;
    internal int RailCount=>rail.Count;
    internal bool Settled {get;private set;}
    internal float Open {get;private set;}
    internal int Displayed=>shown;
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    Vector3 World(float x,float y,float z)=>center+facing*(V(x,y,z)*scale);
    internal GateStand(NetworkConnectionToClient peer,Vector3 ground,Quaternion angle,float size,int type,Vector3 pad){
        shell=new SeatStream(peer);scale=size;facing=angle;Type=type;
        center=ground+Vector3.up*Mathf.Max(1.96f,1.62f*scale);
        railStream=new SeatStream(peer);
        try{
            frame=new Kit(center,true,0,shell);
            frame.Set(center,angle);frame.Scale(Vector3.one*scale);
            frame.Box(V(0,0,.12f),V(3.12f,3.04f,.15f),"0D202F");
            foreach(int s in new[]{-1,1}){
                frame.Box(V(0,s*1.54f,0),V(4.25f,.135f,.55f),"425E70");
                frame.Box(V(0,s*1.54f,-.288f),V(2.82f,.031f,.025f),"81E4F7");
                frame.Box(V(s*1.543f,0,0),V(.094f,3,.18f),"314B5A");
                foreach(int t in new[]{-1,1}){
                    frame.Box(V(s*1.404f,t*1.31f,-.015f),V(.035f,.23f,.035f),"BCEFFF");
                    frame.Box(V(s*1.31f,t*1.41f,-.015f),V(.215f,.034f,.035f),"BCEFFF");
                }
            }
            frame.Lamp(V(0,.85f,-1.7f),"E4FCFF",5.2f,4.6f);
            left=new Kit(center,true,55,shell);right=new Kit(center,true,55,shell);
            Leaf(left,-1);Leaf(right,1);
            // Face the strip towards the nominal eye, independent of the
            // distance from the viewer to the common stage and any head bob.
            stripOrigin=pad+angle*V(0,-.16f,2.65f);
            stripRotation=angle*Quaternion.Euler(17,0,0);
            rail=new Kit(stripOrigin,true,0,railStream);
            rail.Set(stripOrigin,stripRotation);
            rail.Box(V(-Pitch-.082f,0,.046f),V(Pitch*8+.04f,.445f,.055f),"0D202F");
            rail.Box(V(Pitch*4+.082f,0,.046f),V(Pitch*2+.04f,.445f,.055f),"0D202F");
            for(int i=0;i<10;i++){
                float x=TileX(i);
                if(i<Sun){
                    var icon=GateBadges.Icons[i];
                    for(int j=0;j<icon.Length;j++)icon[j].Draw(rail,j,.00278f,x);
                }else if(i==Sun){
                    rail.Oval(V(x,0,0),V(.149f,.004f,.149f),"FFE19B",Quaternion.Euler(90,0,0));
                    for(int a=0;a<360;a+=45){
                        var q=Quaternion.Euler(0,0,a);
                        rail.Plate(V(x,0,0)+q*V(0,.119f,0),V(.018f,.053f,.009f),"FFE19B",q);
                    }
                }else{
                    // Three overlapping cloud lobes above three angled drops.
                    for(int s=-1;s<=1;s++){
                        float d=s==0?.148f:.112f;
                        rail.Oval(V(x+s*.077f,s==0?.07f:.05f,-.005f*(s+1)),V(d,.004f,d),"BCEDFF",Quaternion.Euler(90,0,0));
                        rail.Box(V(x+s*.065f,-.078f,-.016f),V(.019f,.084f,.011f),"72D6FF",V(0,0,-23));
                    }
                }
                lights[i]=rail.Mark;
                rail.Box(V(x,-.188f,-.009f),V(.336f,.026f,.014f),"354F60");
            }
            rail.Lamp(V(0,.42f,-1.18f),"E3F7FF",3.2f,2.2f);
            SetWeather(false);
            Highlight();
            Swap();
            Pose(0);
        }catch{Dispose();throw;}
    }
    static void Leaf(Kit k,int s){
        k.Box(V(0,0,0),V(1.53f,2.95f,.105f),"273E4D");
        k.Box(V(.07f*s,0,-.067f),V(1.23f,2.68f,.045f),"536E7C");
        k.Box(V(-.568f*s,0,-.105f),V(.055f,2.72f,.038f),"091E2B");
        k.Box(V(-.70f*s,0,-.087f),V(.032f,2.91f,.045f),"92EBFF");
        for(int t=-1;t<=1;t+=2){
            k.Box(V(.07f*s,.98f*t,-.105f),V(1.32f,.16f,.06f),"344E60",V(0,0,18*s*t));
            k.Box(V(-.52f*s,.44f*t,-.119f),V(.46f,.14f,.08f),"152B39");
            k.Box(V(-.52f*s,.44f*t,-.166f),V(.27f,.044f,.02f),"FFB55C");
        }
    }
    // The strip is private and non-colliding. Resolve the viewer's own ray
    // in its local plane so other players' overlapping pads cannot steal clicks.
    internal int Pick(Vector3 eye,Vector3 look){
        if(!railReady)return -1;
        var inv=Quaternion.Inverse(stripRotation);
        var dir=inv*look;
        var from=inv*(eye-stripOrigin);
        if(dir.z<=.01f||from.z>=0)return -1;
        var hit=from-dir*(from.z/dir.z);
        if(Mathf.Abs(hit.y)>.22f)return -1;
        for(int i=0;i<lights.Length;i++)
            if(Mathf.Abs(hit.x-TileX(i))<=Pitch*.49f)return i;
        return -1;
    }
    void Paint(int i){
        if(i<0)return;
        string color=i==Hover?"81F5BB":i==lit?(lit<4?"FFFFFF":"74E8FF"):
            i==weather?(i==Sun?"FFE19B":"72D6FF"):"354F60";
        rail.Tint(color,lights[i],1);
    }
    internal void SetHover(int target){
        if(target==Hover)return;
        int old=Hover;Hover=target;Paint(old);Paint(Hover);
    }
    internal void SetWeather(bool rain){
        int id=rain?Rain:Sun;
        if(id==weather)return;
        int old=weather;weather=id;Paint(old);Paint(weather);
    }
    void Highlight(){
        if(lit==Type)return;
        int old=lit;lit=Type;Paint(old);Paint(lit);
        string trim=lit<4?"D8E8EB":"81E4F7";
        frame.Tint(trim,2,1);frame.Tint(trim,9,1);
    }
    void Swap(){
        badge?.Dispose();
        drawing=new SeatStream(shell.Peer);
        badge=new Kit(center,true,45,drawing);
        badge.Scale(Vector3.one*scale);
        var icon=GateBadges.Icons[Type];
        for(int i=0;i<icon.Length;i++)icon[i].Draw(badge,i);
        shown=Type;badge.Set(World(0,-.12f,0),facing);
    }
    void Pose(float amount){
        Open=amount;
        // Telescope the outer section into each jamb to keep the text lanes clear.
        float span=1-.69f*amount;
        float x=.766f*span+1.495f*amount;
        left.Set(World(-x,0,-.265f),facing);right.Set(World(x,0,-.265f),facing);
        left.Scale(V(span,1,1)*scale);right.Scale(V(span,1,1)*scale);
        badge.Set(World(0,-.12f*(1-amount),0),facing);
    }
    internal void Select(int id,float now){
        if(id==Type)return;
        Type=id;Highlight();Settled=false;
        if(closing)return; // coalesce successive inputs, retain the current travel
        closing=true;from=Open;begin=now;next=0;
    }
    // Return one sound cue when the initial closed view has actually been sent.
    internal bool Tick(float now){
        if(!shell.Flush())return false;
        if(closing||Settled)railReady=railStream.Flush();
        if(closing){
            float u=from==0?1:Mathf.Clamp01((now-begin)/.145f);
            if(u<1&&now<next)return false;
            Pose(from*(1-u*u*(3-2*u)));next=now+.04f;
            if(u<1)return false;
            if(shown!=Type)Swap();
            closing=false;begin=-1;
        }
        if(!drawing.Flush()||Settled)return false;
        railReady=railStream.Flush();
        bool cue=begin<0&&first;
        if(begin<0){begin=now;next=now;}
        if(now>=next){
            float age=now-begin;
            float u=Mathf.Clamp01(first?(age-.18f)/.96f:age/.245f);
            float travel=u*u*(3-2*u);
            if(first&&age>1.14f&&age<1.39f)travel-=.018f*Mathf.Sin((age-1.14f)*Mathf.PI*4);
            Pose(travel);next=now+.044f;
            if(railReady&&age>=(first?1.40f:.245f)){Settled=true;first=false;}
        }
        return cue;
    }
    public void Dispose(){rail?.Dispose();badge?.Dispose();right?.Dispose();left?.Dispose();frame?.Dispose();}
}
