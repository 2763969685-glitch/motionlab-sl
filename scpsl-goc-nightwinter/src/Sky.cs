using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Source=LabApi.Features.Wrappers.LightSourceToy;

public sealed partial class NightWinter {
 Block sky,floor,fade;
 readonly Block[] ribbons=new Block[3],iceMist=new Block[2];
 Source sun,fill,edge,back,cargo,under,sideFill;
 int landingBegin;
 static readonly Vector3 LZHidden=P(0,227,-42);
 void BuildSky(){
   stage=6;
   var p=View(0,out var q);
   fade=Make(p+q*P(0,0,1),P(8,6,.038f),0x000000,q,moving:true);
   fade.MovementSmoothing=0;
   // A deep, horizonless storm behind the incoming nose. All layers are 3D geometry.
   // Keep the large chase backdrop below the bridge until the cockpit reveal.
   sky=Make(LZHidden,Vector3.one,navy,moving:true,pivot:true);
   sky.MovementSmoothing=0;
   Make(P(0,0,-4),P(280,135,.39f),0x5f1522,parent:sky.Transform);
   var random=new System.Random(4847);
   float R(float lo,float hi)=>lo+(float)random.NextDouble()*(hi-lo);
   for(int i=0;i<8;i++){
     float w=R(12,33),a=i%2==0?-1:1;
     Make(P(a*R(12,40),R(-14,12),R(-2,2)),P(w,R(.18f,1.04f),R(.13f,1.65f)),
       i%4==0?0x670916:i%4==1?0x310b16:0x40091b,
       Quaternion.Euler(0,R(-23,23),R(-10,10)),ball:true,parent:sky.Transform);
   }
   back=Lamp(ship+P(-3,3,-9),0xff1812,0,26);
   floor=Make(ship+P(0,-21,0),Vector3.one,navy,moving:true,pivot:true);
   floor.MovementSmoothing=0;
   Make(Vector3.zero,P(450,.24f,580),0x21304a,parent:floor.Transform);
   // One moving carrier for every slice of the corridor. The aircraft rolls within a 40 m clear span.
   for(int k=0;k<ribbons.Length;k++){
     var b=ribbons[k]=Make(ship,Vector3.one,navy,moving:true,pivot:true);
     b.MovementSmoothing=0;b.SyncInterval=.022f;
     void B(float x,float y,float z,float w,float h,float d,int ink,float angle=0)
       =>Make(P(x,y,z),P(w,h,d),ink,Quaternion.Euler(0,0,angle),parent:b.Transform);
     // Two continuous lanes per span, with only the visually important
     // seams and buttresses. Port and starboard share the same transform.
     bool gate=k!=2;
     int glow=k==0?0xffa55e:0x87e3fc;
     float cross=k==0?14.5f:-13.5f;
     if(gate){
        B(0,16.21f,cross,38.7f,1.62f,2.3f,0x2e4662);
        B(0,15.32f,cross,26.1f,.19f,1.37f,glow);
        B(0,-16.22f,cross,35.7f,1.42f,2.1f,0x324664);
        B(0,-15.41f,cross,29.71f,.07f,1.78f,glow);
     }
     B(0,-18.42f,0,46,.16f,56.4f,0x22334d);
     for(int s=-1;s<=1;s+=2){
        B(s*6.82f,-18.28f,0,.21f,.041f,55.98f,0xc6faff);
        B(s*1.47f,-18.24f,5*s,.30f,.075f,24,0x8bb5d0);
        float y=R(4.6f,8.25f);
        B(s*17,-18+y/2,0,7,y,55.5f,0x253450);
        B(s*13.46f,-18+y-.5f,0,.065f,.21f,51,0x49b7fd);
        B(26*s,-3,0,6,33,56.6f,0x1a2c42);
        B(22.86f*s,-8,0,.2f,.14f,55,0x40ceff);
        B(22.7f*s,1.65f,3.6f,.39f,.23f,42,glow);
        for(int j=-1;j<=1;j+=2){
           B(22.4f*s,-3.4f,14*j,1.41f,29,1.36f,0x506c87);
           B(21.65f*s,1.3f,14*j,.158f,7.24f,.28f,j>0?0x87e3fc:0x40ceff);
        }
        if(gate){
           B(s*20.26f,-1.68f,cross,2.77f,33.2f,2.19f,0x324560);
           B(s*18.81f,-.77f,cross,.53f,31.44f,2.74f,0x142437);
           B(s*18.44f,.52f,cross,.23f,14.93f,1.7f,glow);
           B(s*16.18f,12.51f,cross,1.66f,10.45f,2.22f,0x394e65,44*s);
           B(s*15.74f,11.99f,cross-1.22f,.21f,8.82f,.31f,glow,44*s);
           B(s*16.18f,-12.51f,cross,1.42f,10.45f,2.06f,0x394e65,-44*s);
        }
     }
   }
   for(int i=0;i<iceMist.Length;i++){
     var b=iceMist[i]=Cell(ship);
     for(int j=0;j<4;j++){
       int index=j*2+i;
       float x=((index+j)%2==0?1:-1)*(3.54f+.55f*index);
       float y=((index/2+j)%2==0?1:-1)*(1.96f+.296f*(index%9));
       float w=index%3==0?.093f:.043f;
       Make(P(x,y,R(-9.6f,9.6f)),P(w,.48f*w,R(6.2f,16.4f)),
          index%4==0?0x7fe5ff:index%3==1?0x69829e:0xdde8ed,ball:true,parent:b.Transform);
     }
   }
   for(int s=-1;s<=1;s+=2){
     // Keep only the two fin lights and wingtip vapour.
     Make(P(s*5.02f,2.438f,-3.69f),P(.215f,.075f,1.6f),ice,Quaternion.Euler(-34,5*s,-29*s),parent:hullRoot.Transform);
     Make(P(s*15.45f,.57f,-22.87f),P(.031f,.029f,37.6f),0x7fe5ff,ball:true,parent:hullRoot.Transform);
   }
   sun=Lamp(ship+P(-6,9,6),0xf0faff,742,37);
   edge=Lamp(ship+P(5,6,-8),0x7be8ff,595,32);
   fill=Lamp(ship+P(2,-6,4),0x6194bc,256,31);
   under=Lamp(ship+P(-3,-8,4),0x73bcff,1850,46);
   sideFill=Lamp(ship+P(8,1,-1),0x8dceff,570,37);
   cargo=Lamp(ship+P(0,.46f,-2.27f),0x60bcff,0,3.44f);
   Make(P(0,-.18f,-.61f),P(2.82f,2.36f,.137f),0x142537,parent:hullRoot.Transform);
   for(int s=-1;s<=1;s+=2){
     Make(P(s*1.025f,.537f,-2.02f),P(.055f,.049f,2.71f),ice,parent:hullRoot.Transform);
     Make(P(s*1.024f,-.958f,-2.17f),P(.039f,.029f,2.74f),amber,parent:hullRoot.Transform);
   }
 }
 static float Road(float t){
    // Integrated throttle. Vary the rate of passage slightly so that regularly
    // spaced ribs cannot lock to the capture cadence during a sustained run.
    float d=Mathf.Max(0,t-4.7f),boost=Mathf.Max(0,t-6.245f);
    return 187*t+191*(d-.48f*(1-Mathf.Exp(-d/.48f)))
        +65*(boost-.46f*(1-Mathf.Exp(-boost/.46f)))
        +4.74f*Mathf.Sin(4.78f*boost)-158*Mathf.Max(0,t-Pass);
 }
 // Repurpose the same three lane parents. The moving rails frame the
 // tracking display below the carrier, with a clear vertical gap to the map.
 void ProjectionRun(float t){
   if(t>7.72f)return;
   // The solid chart covers the moving corridor. Park its three roots
   // below the display until the exit sweep exposes the corridor again.
   if(t>=1.12f && t<5.68f){
      for(int i=0;i<ribbons.Length;i++)
         if((ribbons[i].Position-LZHidden).sqrMagnitude>.1f)ribbons[i].Position=LZHidden;
      return;
   }
   var runway=Briefing.Runway;
   float pull=Settle(t,0,.53f)-Settle(t,.54f,1.68f);
   float d=171*t+56*(1-Mathf.Exp(-t*2.4f))+22*Settle(t,3.32f,4.62f);
   for(int i=0;i<ribbons.Length;i++){
      var r=ribbons[i];
      r.Position=t<7.5f?runway+P(0,-21.12f,84-Mathf.Repeat(d+56*i,168)):LZHidden;
      if(t<5.84f)r.Scale=P(1.13f+.25f*pull,.336f,1);
   }
 }
 void Stream(float t){
   if(t>=13.07f)return;
   float dist=Road(t);
   bool fast=t>=Turn-.029f;
   for(int k=0;k<ribbons.Length;k++){
     float z=84-Mathf.Repeat(dist+56*k,168);
     bool approach=t<5.285f;
     var pos=ship+P(0,fast?0:approach?-1:-42,z+(approach?28:0));
     if(!approach&&!fast){
       if(t<5.42f)ribbons[k].Position=LZHidden;
     }else if(RefreshCell(k,pos,32,t<.05f||Mathf.Abs(t-Turn)<.09f||Mathf.Abs(t-2.529f)<.07f||Mathf.Abs(z)>69||Mathf.Abs(t-Pass)<.08f))
       ribbons[k].Position=pos;
     if(t<.06f||t>=5.285f&&t<5.62f||t>=Pass&&t<Pass+.17f)ribbons[k].Scale=approach?P(.512f,.59f,1):Vector3.one;
     // Transverse lens pull. Keep the centre plane, horizon, and longitudinal
     // joint spacing fixed. Only the corridor opens, never the tracked jet.
     if(t>=Turn-.03f && t<Pass+.10f){
        float pull=Stretch(t);
        ribbons[k].Scale=P(1+.245f*pull,1+.112f*pull,1);
     }
   }
   if(t>Unlock+.19f)return;
   for(int i=0;i<iceMist.Length;i++){
     float u=Mathf.Repeat(dist/98f+.5f*i,1);
     var pos=ship+P(0,0,(t<Contact?29:0)+49-98*u);
     if(t>Unlock)pos=LZHidden;
     if(RefreshCell(i+6,pos,13,t>Unlock||Mathf.Abs(t-Contact)<.09f))iceMist[i].Position=pos;
   }
 }
 void SkyMotion(float t){
   ScoutFlight(t);Stream(t);
   if(t<.52f)fade.Color=new Color(0,0,0,1-Ease(t,-.05f,.215f));
   if(t>=.52f&&t<.76f)fade.Flags=(AdminToys.PrimitiveFlags)0;
   if(t>=5.30f&&t<Contact){
     var eye=View(t,out var q);
     fade.Flags=AdminToys.PrimitiveFlags.Visible;
     fade.Position=eye+q*P(0,0,.83f);fade.Rotation=q;fade.Color=new Color(0,0,0,1);
   }else if(t>=Contact&&t<Contact+.35f)fade.Flags=(AdminToys.PrimitiveFlags)0;
   if(t<5.34f){
     if(t>.2f){under.Position=ScoutAt(t)+P(1,-4,-1);return;}
     hullRoot.Position=ship+P(0,-51,0);sky.Position=ship+P(0,-54,-17);
     sun.Intensity=fill.Intensity=edge.Intensity=back.Intensity=cargo.Intensity=sideFill.Intensity=0;
     under.Position=ScoutAt(t)+P(1,-4,-1);under.Intensity=565;
     for(int i=0;i<2;i++){plume[i].Scale=Vector3.one*.001f;jetLight[i].Intensity=0;}
     return;
   }
   var jetPos=JetAt(t);
   if(t<Turn-.029f)sky.Position=jetPos+P(0,0,-16.7f);
   if(t<Pass+.25f){
      hullRoot.Position=jetPos;
      if(tick30%4==0||Mathf.Abs(t-Turn)<.1f||Mathf.Abs(t-Contact)<.1f){
      // Hold light on nearby walls as the carrier leaves the corridor.
      float tunnel=Ease(t,8.6f,9.54f)*(1-Ease(t,Pass,Pass+.18f));
      under.Position=Vector3.Lerp(jetPos+P(-3,-8,4),ship+P(-5,-6,0),tunnel);
      edge.Position=jetPos+P(5,6,-8);
      fill.Position=jetPos+P(2,-6,4);
      sideFill.Position=jetPos+P(8,1,-1);
      if(t<Turn)back.Position=jetPos+P(-3,3,-9);
   }
   }
   if(t>=Turn-.029f&&t<Turn+.4f)sky.Position=LZHidden;
   if(t>6.05f&&t<Turn-.029f)sky.Rotation=Quaternion.Euler(0,-7*Ease(t,6.05f,Turn),0);
   if(t<Pass+.18f)hullRoot.Rotation=Quaternion.Euler(0,0,Bank(t));
   if(t>=Turn-.029f&&t<Turn+.12f){edge.Color=Tint(0x579fff);fill.Color=Tint(0x599dde);}
   if(t<5.65f){edge.Color=Tint(0xff250c);fill.Color=Tint(0xd52620);}
   float hit=Mathf.Abs(Kick(t,Contact,9))+.51f*Mathf.Abs(Kick(t,6.263f));
   float red=1-Ease(t,7.026f,Turn);
   float jet=Ease(t,7.02f,Turn+.1f);
   float pulse=Mathf.Pow(1-Mathf.Repeat(Mathf.Max(0,t-Contact)*145/60,1),4);
   back.Intensity=(2270+600*hit+190*pulse)*red;
   sun.Intensity=763-123*red+737*hit+86*pulse;
   edge.Intensity=720+red*(1143+316*pulse);
   fill.Intensity=189+97*jet;
   under.Intensity=(1530+560*pulse)*jet*(1-Ease(t,12.43f,13.06f));
   sideFill.Intensity=jet*(527+244*pulse);
   if((tick30&1)==0)sun.Position=jetPos+P(-4.7f+9.74f*Ease(t,Turn,9.45f),7.64f,5.86f-11*Ease(t,Turn,9.57f));
   float power=.42f+.57f*Ease(t,6.04f,6.42f)-.87f*Ease(t,9.62f,10.66f)+.42f*Ease(t,12.44f,13.54f);
   if(t>=Pass)stage=1;
   Exhaust(t-Contact,power);
   if(t>=Unlock-.11f){
     ReleaseDoor(t-Unlock+3.96f);
     cargo.Intensity=4.4f*Ease(t,Unlock,11.61f);
   }
   if(t>=13.036f&&t<13.48f){
     floor.Position=LZHidden;
     foreach(var r in ribbons)r.Position=LZHidden;
   }
 }
}
