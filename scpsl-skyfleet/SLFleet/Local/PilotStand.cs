using System;
using System.Collections.Generic;
using Mirror;
using RainControl;
using UnityEngine;

namespace SkyDuel;

// One physical, owner-only miniature stage. Bone positions are in metres;
// only the roots animate. All local-space armor plates remain static.
internal sealed partial class PilotStand : IDisposable {
    internal readonly int Type;
    readonly SeatStream stream;
    readonly List<Kit> bones=new();
    readonly Vector3 origin;
    readonly Quaternion facing;
    readonly float scale;
    readonly Kit Head,Chest,Hips,ArmL,ArmR,ForeL,ForeR,ThighL,ThighR,ShinL,ShinR,FootL,FootR;
    readonly string rubber="102029",lining,trim,hinge,shell,glass,top;
    float begin=-1,next;
    bool done;
    internal bool Settled=>done;
    internal int Count {get{int n=0;foreach(var k in bones)n+=k.Count;return n;}}
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Quaternion Q(float x,float y,float z)=>Quaternion.Euler(x,y,z);
    internal PilotStand(NetworkConnectionToClient peer,Vector3 ground,Quaternion angle,float size,int type){
        Type=type;stream=new SeatStream(peer);facing=angle;scale=size;
        bool g=type>=4;
        origin=ground+Vector3.up*(g?.073f:FoundationDeckHeight);
        lining=g?"143547":"273139";trim=g?"047FAF":"8B999E";hinge=g?"769FAB":"465259";
        shell=g?"96D3ED":"BEC7C8";top=g?"E4F9FF":"E9EEEA";glass=g?"AEF5FF":"E1F7F7";
        Kit Bone(){
            var k=new Kit(origin,true,62,stream);bones.Add(k);k.Scale(Vector3.one*size);return k;
        }
        try{
            Head=Bone();Chest=Bone();Hips=Bone();
            ArmL=Bone();ArmR=Bone();ForeL=Bone();ForeR=Bone();
            ThighL=Bone();ThighR=Bone();ShinL=Bone();ShinR=Bone();FootL=Bone();FootR=Bone();
            if(g)BirdArmor();else FoundationArmor();
            var deck=new Kit(ground,stream:stream,stationary:true);
            bones.Add(deck);
            if(g)BirdDeck(deck);else FoundationDeck(deck);
            deck.Lamp(angle*V(-.83f,2.46f,1.42f),g?"E4FCFF":"FFFDF5",5.2f,g?10f:8f);
            Pose(0);
        }catch{Dispose();throw;}
    }
    void BirdArmor(){
        Suit();
        // Close the neck, waist, wrists and knees left open by the wearable mesh.
        Chest.Box(V(0,.129f,0),V(.145f,.114f,.14f),rubber);
        Chest.Box(V(0,.078f,0),V(.325f,.052f,.225f),shell);
        Chest.Box(V(0,-.177f,0),V(.267f,.167f,.188f),lining);
        Chest.Box(V(0,-.157f,.088f),V(.222f,.074f,.035f),hinge);
        Hips.Box(V(0,.116f,.103f),V(.313f,.065f,.052f),rubber);
        Hips.Box(V(0,.116f,.138f),V(.082f,.044f,.025f),glass);
        Hips.Box(V(0,.024f,0),V(.282f,.104f,.165f),lining);
        Chest.Box(V(0,-.042f,-.137f),V(.302f,.29f,.107f),lining);
        for(int s=-1;s<=1;s+=2){
            var arm=s<0?ArmL:ArmR;
            var fore=s<0?ForeL:ForeR;
            arm.Box(V(0,-.119f,0),V(.103f,.107f,.107f),rubber);
            fore.Box(V(s*.036f,.011f,.052f),V(.052f,.104f,.027f),shell);
            (s<0?ShinL:ShinR).Box(V(-s*.02f,.145f,0),V(.132f,.103f,.143f),lining);
            Signature(s,arm);
        }
    }
    void BirdDeck(Kit deck){
        float w=scale*.88f;
        deck.Cylinder(V(0,.024f,0),V(w,.021f,w),lining,Vector3.zero);
        deck.Cylinder(V(0,.051f,0),V(w*.96f,.006f,w*.96f),"80F3FF",Vector3.zero);
        deck.Cylinder(V(0,.063f,0),V(w*.90f,.007f,w*.90f),"253F4A",Vector3.zero);
    }
    // The silhouette follows the assigned airframe even on the opposite team.
    void Signature(int side,Kit arm){
        float s=side;
        void Crown(float y,float h,float z,float angle,string color)=>Head.Box(V(s*.095f,y,z),V(.032f,h,.057f),color,V(-18,0,s*angle));
        void Pad(float x,float y,float w,float h,float a,string col)=>arm.Box(V(s*x,y,0),V(w,h,.184f),col,V(0,0,s*a));
        void Fin(float x,float y,float endX,float endY,float w,string color,float z=-.19f)=>
            Chest.Beam(V(s*x,y,z),V(s*endX,endY,z-.054f),w,.067f,color);
        switch(Type){
            case 4: // falcon swept feathers
                Crown(.047f,.126f,-.045f,-32,trim);
                Pad(.057f,.163f,.175f,.099f,-19,top);
                for(int i=0;i<3;i++)Fin(.077f,-.081f-i*.027f,.382f+i*.018f,.212f-i*.103f,.041f,i==1?top:shell);break;
            case 5: // twin swept receiver rods
                Crown(.101f,.195f,-.03f,-12,trim);
                Pad(.052f,.145f,.153f,.063f,10,glass);
                Fin(.101f,-.147f,.217f,.219f,.037f,hinge);Fin(.16f,-.062f,.422f,.042f,.038f,top);
                Head.Box(V(s*.119f,-.004f,.054f),V(.033f,.056f,.096f),shell);break;
            case 6: // vaulted arch over broad pauldrons
                Crown(.017f,.113f,.012f,0,shell);
                Pad(.089f,.158f,.191f,.162f,-8,shell);Pad(.092f,.204f,.184f,.052f,-8,top);
                Fin(.372f,-.093f,.348f,.146f,.076f,trim);Fin(.348f,.146f,.127f,.283f,.077f,shell);
                Fin(.127f,.283f,0,.283f,.05f,top);break;
            case 7: // circular service pods
                Head.Cylinder(V(s*.117f,-.009f,-.005f),V(.091f,.017f,.091f),top,V(0,0,90));
                Pad(.038f,.15f,.158f,.096f,24,top);
                Fin(.115f,.027f,.336f,.137f,.04f,trim);
                Chest.Cylinder(V(s*.351f,.14f,-.151f),V(.167f,.033f,.167f),shell,V(90,0,0));
                Chest.Cylinder(V(s*.351f,.14f,-.111f),V(.108f,.009f,.108f),trim,V(90,0,0));
                Chest.Cylinder(V(s*.351f,.14f,-.1f),V(.066f,.009f,.066f),glass,V(90,0,0));break;
        }
    }
    static float Ease(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
    // Two planted steps. Calculate each knee using the fixed hip and ankle
    // separation instead of stretching the armor to reach a moving foot.
    void Pose(float t){
        if(Type<4){FoundationArrival(t);return;}
        float walk=Ease(t/.89f),salute=Ease((t-.64f)/.48f)*(1-.83f*Ease((t-1.56f)/.46f));
        float stride=Mathf.Sin(Mathf.PI*walk*2);
        float a=Ease(t/.52f),b=Ease((t-.34f)/.54f);
        var left=V(-.136f,.085f+.087f*Mathf.Sin(a*Mathf.PI),Mathf.Lerp(-.6f,.036f,a));
        var right=V(.136f,.085f+.087f*Mathf.Sin(b*Mathf.PI),Mathf.Lerp(-.51f,-.05f,b));
        float z=(left.z+right.z)*.5f;
        float reach=Mathf.Max(Mathf.Abs(left.z-z),Mathf.Abs(right.z-z));
        var hip=V(-stride*.034f,.085f+Mathf.Sqrt(.657f*.657f-reach*reach),z);
        float twist=(Type%2==0?1:-1)*(19-13*walk+salute*8);
        var torso=Q(4*(1-walk),twist+stride*6,0);
        var chest=hip+V(0,.441f,0);
        void Put(Kit k,Vector3 pos,Quaternion q)=>k.Set(origin+facing*(pos*scale),facing*q);
        Put(Hips,hip,Q(0,twist*.4f,0));Put(Chest,chest,torso);
        Put(Head,chest+torso*V(0,.248f,.013f),Q(8-7*walk+(Type==5?-9:3)*salute,
            (1-walk)*22+(Type==7?25:Type-4)*salute,0));
        for(int s=-1;s<=1;s+=2){
            bool l=s<0;
            var ankle=l?left:right;
            var h=hip+V(s*.111f,0,0);
            var d=h-ankle;
            var bend=Vector3.ProjectOnPlane(Vector3.forward,d).normalized;
            var knee=(h+ankle)*.5f+bend*Mathf.Sqrt(Mathf.Max(0,.334f*.334f-.25f*d.sqrMagnitude));
            Quaternion Link(Vector3 v)=>Quaternion.FromToRotation(Vector3.up,v);
            Put(l?ThighL:ThighR,(h+knee)*.5f,Link(h-knee));
            Put(l?ShinL:ShinR,(knee+ankle)*.5f,Link(knee-ankle));
            Put(l?FootL:FootR,ankle,Q(0,s*9,0));
            // Shoulder spread, upper arm pitch, forearm pitch and inward reach.
            var action=Gesture(Type,l);
            float w=salute;
            var upper=torso*Q(Mathf.Lerp(s*stride*24+1,action.x,w),0,s*Mathf.Lerp(9,action.y,w));
            var fore=torso*Q(Mathf.Lerp(s*stride*20-19,action.z,w),0,-s*Mathf.Lerp(4,action.w,w));
            var socket=chest+torso*V(s*.211f,.019f,0);
            var elbow=socket+upper*V(0,-.263f,0);
            Put(l?ArmL:ArmR,socket+upper*V(0,-.139f,0),upper);
            Put(l?ForeL:ForeR,elbow+fore*V(0,-.111f,0),fore);
        }
    }
    static Vector4 Gesture(int t,bool l){
        var rest=new Vector4(-7,13,-32,9);
        return t switch {
            4=>l?rest:new Vector4(-76,49,-154,40),
            5=>l?new Vector4(-47,12,-86,43):new Vector4(-25,32,-109,55),
            6=>new Vector4(-7,65,-36,-22),
            _=>l?new Vector4(-33,64,-167,-8):rest
        };
    }
    internal void Tick(float now){
        if(!stream.Flush()||done)return;
        if(begin<0)begin=now;
        if(now<next)return;
        float t=now-begin;Pose(Mathf.Min(2.04f,t));
        done=t>=2.04f;next=now+1f/18;
    }
    public void Dispose(){for(int i=bones.Count-1;i>=0;i--)bones[i].Dispose();bones.Clear();}
}
