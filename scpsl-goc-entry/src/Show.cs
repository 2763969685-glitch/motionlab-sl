using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Handlers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;
using PlayerRoles;
using Human=LabApi.Features.Wrappers.Player;
using Match=LabApi.Features.Wrappers.Round;
public sealed partial class GocLive {
 sealed class Seat {
   public Human player;
   public int seat,writes,hints;
   public Vector3 gravity;
   public float offset;
   public bool god,armed,left;
 }
 // Only one show owns the scene. Each viewer has independent state to restore.
 readonly List<Seat> seats=new List<Seat>();
 readonly HashSet<Human> audience=new HashSet<Human>();
 bool ready,busy;
 int generation;
 bool Present(Human p)=>active && p!=null && Human.List.Contains(p) && !p.IsHost && !p.IsNpc && p.IsReady;
 partial void Hook(){
   PlayerEvents.Left+=Left;
   PlayerEvents.ValidatedVisibility+=Visibility;
   ServerEvents.RoundStarted+=RoundStart;
 }
 partial void Unhook(){
   PlayerEvents.Left-=Left;
   PlayerEvents.ValidatedVisibility-=Visibility;
   ServerEvents.RoundStarted-=RoundStart;
   generation++;ready=false;Finish();
 }
 void Visibility(PlayerValidatedVisibilityEventArgs e){
   if(busy && e.Player!=e.Target && audience.Contains(e.Player) && audience.Contains(e.Target))e.IsVisible=false;
 }
 partial void OnMap(){
   generation++;ready=false;Finish();
   var hits=Physics.RaycastAll(deck+P(0,145,0),Vector3.down,155,-1,QueryTriggerInteraction.Ignore);
   if(!hits.Any(h=>(h.point-deck).sqrMagnitude<.01f))throw new Exception("Missing Gate A bridge");
   ready=true;
   Timing.RunCoroutine(Control(generation));
   Note("READY at local port "+Server.Port);
 }
 IEnumerator<float> Control(int id){
   string path=Path.Combine(root,"replay");
   while(active && generation==id){
     if(File.Exists(path)){
       string request=File.ReadAllText(path).Trim();
       File.Delete(path);
       if(busy)Note("Already playing");
       else if(request=="half"||request=="once") Begin(request=="half");
     }
     yield return Timing.WaitForSeconds(.11f);
   }
 }
 void Left(PlayerLeftEventArgs ev){
   if(!audience.Remove(ev.Player))return;
   foreach(var s in seats)if(s.player==ev.Player){s.left=true;Note("Viewer left "+s.seat);}
 }
 void RoundStart(){
   if(!ready)return;
   Match.IsLocked=true;Match.KeepRoundOnOne=true;
 }
 void Begin(bool half){
   if(busy||!ready||!Match.IsRoundStarted)return;
   foreach(var p in Human.ReadyList.Where(Present).ToArray()){
     if(seats.Count==40)break;
     if(p.Role!=RoleTypeId.Tutorial || !audience.Add(p))continue;
     seats.Add(new Seat{player=p,seat=seats.Count+1});
   }
   if(seats.Count==0){Note("No local Tutorial participants");return;}
   busy=true;
   Timing.RunCoroutine(Run(generation,half));
 }
 void Finish(){
   ClearSet();DiscardPlan();
   foreach(var s in seats){
     var p=s.player;
     if(!s.armed||s.left||p==null||!p.IsReady)continue;
     if(p.Role!=RoleTypeId.Tutorial){p.IsGodModeEnabled=s.god;continue;}
     try {
       int width=Math.Min(5,seats.Count),row=(s.seat-1)/width;
       int cols=Math.Min(width,seats.Count-row*width);
       float x=((s.seat-1)%width-(cols-1)*.5f)*.84f;
       float z=((seats.Count-1)/width*.5f-row)*.90f;
       p.Position=deck+P(x,1.07f,z);
       p.LookRotation=new Vector2(-2,0);
       p.SendHint("",.01f);
     }catch(Exception ex){Note("Exit placement error "+ex.Message);}
     finally{p.Gravity=s.gravity;p.IsGodModeEnabled=s.god;}
   }
   seats.Clear();audience.Clear();busy=false;
 }
 IEnumerator<float> Run(int id,bool half){
   string tag=half?"":"-real";
   Note(half?"Sampling at 0.5x":"Sampling at 1x");
   yield return Timing.WaitForSeconds(.62f);
   if(id!=generation)yield break;
   stage=-1;peak=created=listed=0;counts.Clear();counts.AppendLine("change,live");record.Clear();record.AppendLine("sequence,stage,index,shape,netId");
   try {
     foreach(var s in seats){
       var p=s.player;
       if(s.left||!Present(p)||p.Role!=RoleTypeId.Tutorial){s.left=true;audience.Remove(p);continue;}
       s.gravity=p.Gravity;s.god=p.IsGodModeEnabled;s.armed=true;
       p.IsGodModeEnabled=true;p.Gravity=Vector3.zero;
       float y=p.Camera.position.y-p.Position.y;
       s.offset=y>.25f&&y<1.5f?y:.65f;
     }
   }catch(Exception e){Note("Seat setup error "+e);Finish();yield break;}
   int frames=0,second=-1;
   float start=Time.realtimeSinceStartup+2.4f,nextHint=-2.4f;
   bool started=false,done=false;
   int lastLabel=-1,lastView=-1,lastFx=-1,lastLens=-1;
   string lastMsg=null;
   float lastSent=-4f;
   int viewWrites=0,hints=0,sceneUpdates=0;
   long cpuTicks=0;
   Vector3 sealCamera=Vector3.zero;
   Note("Viewers ready="+audience.Count);
   while(active && id==generation && audience.Count>0){
     float elapsed=Time.realtimeSinceStartup-start;
     float t=elapsed>0 && half?elapsed*.5f:elapsed;
     if((!started && t<0 && lastView==0)||(started && t>=0 && (int)(t*60)==lastView && t<Lead+18)){
       yield return Timing.WaitForOneFrame;continue;
     }
     try{
       if(!started&&t>=0){
         started=true;Note("SHOW begin");
         File.WriteAllText(Path.Combine(root,"cue"+tag),DateTime.UtcNow.Ticks.ToString());
       }
       float time=Mathf.Clamp(t,0,Lead+18);
       long begin=System.Diagnostics.Stopwatch.GetTimestamp();
       lastView=(int)(time*60);
       var eye=FullEye(time,out var q);
       bool flat=time>=2 && time<12;
       int label=flat?SealPhase(time-2):time<2?-2:time<28?-3:time<31.82f?-4:time<37.15f?-5:time<40.4f?-6:time<44.88f?-7:-8;
       bool transition=label!=lastLabel,hold=flat || time>=45.65f;
       bool move=!hold || transition || (sealCamera-eye).sqrMagnitude>.000006f;
       if(hold)sealCamera=eye;
       // Short stationary holds need only a drift check. Preserve 60 Hz for fast
       // motion, the near-ground flare, shutter sweeps and all shot boundaries.
       bool steady=flat || time>=45.65f;
       bool slow=time>=31.88f && time<32.98f || time>=37.84f && time<39.8f;
       int lensRate=steady?6:slow?30:60;
       int lensTick=(int)(time*lensRate)+lensRate*3000;
       bool lens=transition||lensTick!=lastLens;
       lastLens=lensTick;
       var a=lens?q.eulerAngles:Vector3.zero;
       var look=new Vector2(-Mathf.DeltaAngle(0,a.x),a.y);
       string msg=null;
       if(t>=0 && (transition||t>=nextHint)){
         string newMsg=Readout(time,eye);
         if(newMsg!=lastMsg||elapsed-lastSent>.71f){
           msg=lastMsg=newMsg;lastSent=elapsed;
         }
         float delay=flat?(time<5.41f?.145f:.28f):time>=31.82f&&time<35.12f?.112f:
             time>=12&&time<28?.248f:time>=37.15f&&time<40.4f?.24f:.205f;
         nextHint=t+delay;lastLabel=label;
       }
       if(lens||msg!=null)foreach(var s in seats){
         if(s.left)continue;
         var p=s.player;
         if(!p.IsReady||p.Role!=RoleTypeId.Tutorial){
           audience.Remove(p);s.left=true;
           if(p.IsReady){p.IsGodModeEnabled=s.god;p.SendHint("",.01f);}
           continue;
         }
         var pos=eye-P(0,s.offset,0);
         if(lens && (move||(p.Position-pos).sqrMagnitude>.005f)){
           p.Position=pos;s.writes++;viewWrites++;
         }
         if(lens&&(!hold||transition||(flat && p.Camera.forward.z<.99999f)))p.LookRotation=look;
         if(msg!=null){p.SendHint(msg,1.2f);s.hints++;hints++;}
       }
       int scene=time<2?4:time<12?5:time<28?6:time<31.82f?0:time<37.15f?1:time<40.4f?2:3;
       bool shutterNow=(time>=36.59f&&time<37.80f)||(time>=39.85f&&time<41.05f);
       // Rates are integral divisors of the shared lens clock. Keep assembly
       // strokes and all moving parts in the drop shot at their original rate.
       int hz=shutterNow?30:(scene==0||scene==4||scene==2)?20:30;
       int fx=(int)(time*hz)+hz*3000;
       bool asleep=(scene==5 && stage==5 && time>6.5f && strokes.Count==0)||(scene==3&&time>=41.1f);
       if(stage!=scene||(!asleep&&lastFx!=fx)){
         Timeline(time);sceneUpdates++;lastFx=fx;
       }
       Prefetch(time);
       cpuTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-begin;
       if(started)frames++;
       if(started && (int)t!=second){
         second=(int)t;
         Note("t="+time.ToString("F3")+" eye="+V(eye)+" objects="+LiveCount+" ticks="+frames+" viewers="+audience.Count);
       }
       if(t>=Lead+18){done=true;break;}
     }catch(Exception ex){Note("Scene error "+ex);break;}
     yield return Timing.WaitForOneFrame;
   }
   if(id!=generation)yield break;
   int n=audience.Count;
   foreach(var s in seats)Note("Seat "+s.seat+" present="+(!s.left)+" writes="+s.writes+" hints="+s.hints);
   Finish();
   if(done)Note("Sync viewWrites="+viewWrites+" hintWrites="+hints+" sceneSteps="+sceneUpdates+
      " showWorkMs="+(cpuTicks*1000.0/System.Diagnostics.Stopwatch.Frequency).ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
   if(done)File.WriteAllText(Path.Combine(root,"lifetime"+tag+".csv"),counts.ToString());
   if(done)File.WriteAllText(Path.Combine(root,"objects"+tag+".csv"),record.ToString());
   Note((done?"SHOW complete":"SHOW aborted")+" frames="+frames+" peak="+peak+" created="+created+" live="+LiveCount+" viewers="+n);
   if(done)File.WriteAllText(Path.Combine(root,"ended"+tag),DateTime.UtcNow.Ticks.ToString());
 }
}
