using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using MapGeneration;
using Mirror;
using Mirror.LiteNetLib4Mirror;
using PlayerRoles;
using UnityEngine;
namespace UnityEngine {
 public static class Time {public static float unscaledTime,unscaledDeltaTime=1/60f;}
 public struct Vector3 {
   public float x,y,z;
   public float sqrMagnitude=>x*x+y*y+z*z;
   public static Vector3 operator -(Vector3 a,Vector3 b)=>new Vector3{x=a.x-b.x,y=a.y-b.y,z=a.z-b.z};
 }
 public readonly record struct Vector3Int(int x,int y,int z);
 public struct Quaternion {public float w;public static float Dot(Quaternion a,Quaternion b)=>a.w*b.w;}
 public static class Mathf {
   public static float Min(float a,float b)=>Math.Min(a,b);
   public static int Max(int a,int b)=>Math.Max(a,b);
   public static float Abs(float f)=>Math.Abs(f);
   public static int FloorToInt(float f)=>(int)Math.Floor(f);
   public static float Clamp(float v,float min,float max)=>v<min?min:v>max?max:v;
   public static int Clamp(int v,int min,int max)=>v<min?min:v>max?max:v;
 }
}
namespace MapGeneration {
 public enum FacilityZone { None, LightContainment, HeavyContainment, Entrance, Surface, Other }
}
namespace PlayerRoles {
 public enum RoleTypeId { None, Scp079, Overwatch, Filmmaker, FacilityGuard, Spectator }
}
namespace Mirror {
 public class NetworkConnectionToClient { public int connectionId; public bool isReady=true; }
 public class NetworkIdentity { public uint netId; }
}
namespace Mirror.LiteNetLib4Mirror {
 public static class LiteNetLib4MirrorCore {public static Server Host=new Server();}
 public class Server {public bool EnableStatistics=true;public Counters Statistics=new Counters();}
 public class Counters {public long BytesSent;}
}
namespace LabApi.Features.Wrappers {
 public class Room {}
 public class Player {
   public static List<Player> List=new List<Player>();
   public Player CurrentlySpectating;public bool IsAlive=true;
   public bool IsReady=true,IsNpc,IsHost,IsDestroyed,IsOverwatchEnabled;
   public RoleTypeId Role=RoleTypeId.FacilityGuard;
   public FacilityZone Zone=FacilityZone.None;
   public Room Room;
   public uint NetworkId;
   public object Connection;
   public Vector3 Position;
 }
 public class AdminToy {public Quaternion Rotation;public Vector3 Position;public bool IsDestroyed;public ToyBase Base=new ToyBase();}
 public class ToyBase {public NetworkIdentity netIdentity=new NetworkIdentity();}
}
internal enum VisualTier : byte { Hidden=0, Core=1, Full=2 }
internal static class ObserverScheduler { internal static void Reset(){} }
internal static class FacilityVisibility {
 internal static bool Dirty;
 internal static void ConsumeDirty(){Dirty=false;}
 internal static void EnsureGraph(){}
 internal static void SyncWearers(List<Shell> active){}
 internal static bool IsSurface(FacilityZone z,Vector3 p)=>z==FacilityZone.Surface||(z==FacilityZone.None&&p.y>800f);
 internal static bool TryResolveRoom(Room r,Vector3 p,out int id,out FacilityZone z){id=-1;z=FacilityZone.None;return false;}
}
internal sealed partial class Shell {
 internal static ArmorStreamSettings StreamConfig=new ArmorStreamSettings();
 internal static bool CanCullObservers=false;
 internal struct ViewerSnap {
   internal Player Player;internal NetworkConnectionToClient Conn;internal int Cid;
   internal bool AlwaysFull,AlwaysCore,Priority,HasEye,IsSpectator;
   internal Player EyePlayer;internal Vector3 EyePos;internal FacilityZone EyeZone;internal int EyeRoomId;internal uint TargetNetId;
 }
 internal sealed class ViewerLink { internal bool Priority; internal VisualTier Desired; }
 internal readonly Dictionary<int,ViewerLink> viewers=new Dictionary<int,ViewerLink>();
 readonly List<AdminToy> parts=new List<AdminToy>();
 internal bool HasAnyRecipient=true;
 internal bool HasCloseViewer=false;
 internal int ActiveViewers=>HasAnyRecipient?1:0;
 class PropStub { internal int Generation=0; internal bool Visible=false; internal bool AddViewer(NetworkConnectionToClient c)=>true; internal void RemoveViewer(NetworkConnectionToClient c){} }
 PropStub props=null;
 internal static bool AddSingle(NetworkIdentity id,NetworkConnectionToClient c)=>true;
 internal static void RemoveSingle(NetworkIdentity id,NetworkConnectionToClient c){}
 const int HeadPivot=2,Left=3,Right=8;
 int Writes;
    int strideKey,appliedKey;
    bool sparseStep, sprint, crouched;
    ContactGait cadence;
    bool StepEdge(bool stride){
        sparseStep=stride&&!FlightActive&&!crouched;
        return sparseStep&&strideKey!=appliedKey;
    }
    bool EconomyFlight => (busy||band==2)&&FlightActive&&!crouched;
 bool FlightActive,awake;
 void RefreshViewers(float t,List<ViewerSnap> snaps){}
 class ActionInfo {public bool PrecisionAction;}
 ActionInfo Actions=new ActionInfo();
 public readonly Player player=new Player();
 public bool Valid=true;
 static void Expect(bool cond,string label){
  if(!cond)throw new InvalidOperationException(label);
  Console.WriteLine("PASS "+label);
 }
 static void Pos(Player p,float x,float y=0,float z=0){p.Position=new Vector3{x=x,y=y,z=z};}
 static List<Shell> actors=new List<Shell>();
 static void Tick(float t){Time.unscaledTime=t; Begin(actors,t);}
 static void Main(){
   var a=new Shell();a.sentPosition=default;_ = a.sentPosition; var b=new Shell();var c=new Shell();var d=new Shell();var eye=new Player();
   actors.AddRange(new[]{a,b,c,d});foreach(var actor in actors)Player.List.Add(actor.player);
   Pos(a.player,-.01f);Pos(b.player,1);Pos(c.player,-1);Pos(d.player,0,14);
   Tick(1);
   Expect(a.busy&&b.busy&&c.busy&&!d.busy,"local crowd only");
   Expect(a.band==0&&d.band==2,"negative grid edge and vertical isolation");
   Pos(b.player,40);Pos(c.player,-40); Tick(1.2f);Expect(a.busy,"short hold after leaving");
   Tick(1.66f);Expect(!a.busy&&a.band==2,"cool after dispersion");
   Player.List.Add(eye);Pos(eye,5);Tick(2);Expect(a.band==1,"middle ring");
   Pos(eye,3.8f);Tick(2.25f);Expect(a.band==0,"enter near");
   Pos(eye,4.3f);Tick(2.50f);Expect(a.band==0,"no jitter at near edge");
   Pos(eye,4.7f);Tick(2.75f);Expect(a.band==1,"exit near");
   Pos(eye,7.2f);Tick(3);Expect(a.band==1,"no jitter at middle edge");
   Pos(eye,7.7f);Tick(3.25f);Expect(a.band==2,"exit middle");
   Pos(a.player,7.96f);Pos(b.player,8.05f);Pos(eye,7.96f);
   LiteNetLib4MirrorCore.Host.Statistics.BytesSent+=37000;Tick(3.55f);
   Expect(a.busy&&b.busy&&!c.busy&&!d.busy,"transport burst with two adjacent suits");
   Tick(4.20f);Expect(!a.busy,"clear transport pressure");
   Time.unscaledDeltaTime=.048f;Tick(4.5f);Expect(a.busy,"long frame");
   Time.unscaledDeltaTime=1/60f;Tick(5f);Expect(!a.busy,"recover frame");
   Pos(c.player,9);Tick(6);Expect(a.busy,"dense reentry");
   a.awake=false; int rt=0,lt=0,dt=0;
   for(int i=0;i<600;i++){
      float t=6f+i/60f+.001f;Tick(t);if(i%10==0)a.strideKey++;a.Due(t,true,true);
      if(a.bodyDue){rt++;if(a.detailsDue)dt++;}
      if(a.limbsDue)lt++;
   }
   Expect(rt==100&&lt==60&&dt==50,"primary 10, running contacts 6, small rotations 5 per second");
   a.FlightActive=true;a.awake=true;a.Due(16,true,true);
   Expect(a.bodyDue&&a.limbsDue&&a.detailsDue,"takeoff priority");
   a.awake=false;a.Actions.PrecisionAction=true;Tick(16.25f);a.Due(16.25f,true,true);
   Expect(a.detailsDue,"aim priority");
   a.pivots[1]=new AdminToy();a.sentAngles[1]=new Quaternion{w=1};a.force=false;
   a.Local(1,new Quaternion{w=.99999999f});
   Expect(a.Writes==0,"suppress tiny changes");
   a.Local(1,new Quaternion{w=.993f});Expect(a.Writes==1,"accumulated drift flush");
   var team=new List<Shell>();
   int mask=0;
   for(int i=0;i<4;i++){
      var rig=new Shell{Lane=ChooseLane(team)};team.Add(rig);mask|=1<<rig.Lane;
   }
   Expect(mask==15,"four distinct slots");
   team.RemoveAt(2);
   Expect(ChooseLane(team)==2&&team[2].Lane==3,"reuse hole without retiming");
   team.Insert(2,new Shell{Lane=ChooseLane(team)});
   actors=team;
   Player.List.Clear();
   foreach(var r in actors)Player.List.Add(r.player);
   ResetGrid();Tick(20.001f);
   foreach(var r in actors)r.Due(20.001f,true,true);
   var positions=new int[4];var knees=new int[4];int worst=0;
   for(int i=1;i<=600;i++){
      float now=20.001f+i/60f; Tick(now);
      int count=0;
      foreach(var r in actors){
        if(i%10==1)r.strideKey++;
        if(!r.Due(now,true,true))continue;
        if(r.bodyDue){count++;positions[r.Lane]++;}
        if(r.limbsDue)knees[r.Lane]++;
      }
      worst=Math.Max(worst,count);
   }
   Expect(worst==4 && squadBatch,"compact quartet shares a regular batch");
   Expect(Array.TrueForAll(positions,n=>n==100),"grouped compact sampling at 10 Hz");
   Expect(Array.TrueForAll(positions,n=>n==100)&&Array.TrueForAll(knees,n=>n==60),"all four keep 10 Hz compact updates and 6 stride edges");
   bool immediate=true;
   foreach(var r in actors){
     r.awake=true;r.FlightActive=true;
     immediate&=r.Due(30.001f,true,true)&&r.bodyDue&&r.limbsDue&&r.detailsDue;
     r.awake=false;
   }
   Expect(immediate,"simultaneous jump without queue");
   Array.Clear(positions,0,4);
   for(int i=1;i<=60;i++){
     float now=30.001f+i/60f;Tick(now);
     foreach(var r in actors)if(r.Due(now,true,true)&&r.limbsDue)positions[r.Lane]++;
   }
   Expect(Array.TrueForAll(positions,n=>n==0),"steady compact flight has no repeated knee updates");
   foreach(var r in actors){
      r.FlightActive=false;r.awake=true;
      immediate&=r.Due(31.001f,true,true)&&r.bodyDue&&r.limbsDue;
      r.awake=false;
   }
   Expect(immediate,"simultaneous touchdown without queue");
   Tick(32.501f);
   bool caught=true;
   foreach(var r in actors){
     caught&=r.Due(32.501f,true,true)&&r.bodyDue;
     caught&=!r.Due(32.501f,true,true);
   }
   Expect(caught,"no replay of skipped updates after hitch");
   a=actors[0];
   for(int i=1;i<=3;i++)Pos(actors[i].player,93+i);
   Tick(33);Expect(a.asleep,"no nearby viewer");
   a.Due(33,true,true);a.awake=false;
   Tick(33.201f);a.strideKey++;a.Due(33.201f,true,true);
   Expect(!a.limbsDue,"sleep skips cosmetic steps");
   Player.List.Add(eye);Pos(eye,0);eye.CurrentlySpectating=a.player;Tick(33.601f);
   Expect(a.asleep,"self view does not wake legs");
   eye.CurrentlySpectating=null;Tick(34);Expect(!a.asleep&&a.awake,"viewer immediately wakes current pose");
   a.awake=false;Pos(eye,39);Tick(34.4f);Expect(!a.asleep,"hysteresis after viewer leaves grid");
   Pos(eye,48);Tick(34.8f);Expect(a.asleep,"far viewer sleeps");
   Pos(eye,36);Tick(35.2f);Expect(!a.asleep,"viewer at indoor threshold");
   a.pivots[0]=new AdminToy();a.awake=false;a.force=false;
   a.RootAt(new Vector3{y=.15f});int n=a.Writes;
   a.RootAt(new Vector3{y=.154f});Expect(a.Writes==n,"suppress small local jitter");
   a.RootAt(new Vector3{y=.03f});Expect(a.Writes==n+1,"publish real root compression");
   for(int hz=20;hz<=60;hz+=10){
      foreach(var r in actors){r.awake=false;r.asleep=false;r.busy=true;r.band=0;r.FlightActive=false;
        pulse=2400;r.Due(40,true,true);int delivered=0;
        for(int i=1;i<=hz*2;i++){
          pulse=2400+(int)(60f*i/hz);
          if(i% (hz/5)==1)r.strideKey++;
          if(r.Due(40f+i/(float)hz,true,true)&&r.limbsDue)delivered++;
        }
        Expect(delivered==10,"stride survives "+hz+" Hz, lane "+r.Lane);
      }
   }
   foreach(int hz in new[]{20,30,60,120}){
     foreach(float v in new[]{3f,6f}){
       var m=new ContactGait();
       int actual=0;int rotations=0;
       bool run=v==6f;
       float prev=ContactGait.Knee(run,false);
       for(int i=0;i<hz*60;i++){
         int steps=m.Advance(v/hz,v);
         if(steps==0)continue;
         actual+=steps;rotations+=2;
         float k=ContactGait.Knee(run,actual%2!=0);
         if(prev!=k)rotations+=2;
         prev=k;
       }
       int expected=(int)(120d*v/(1.5d+.22d*v));
       Expect(actual==expected && rotations==expected*(run?4:2),"Pale Horse contacts "+v+" m/s at "+hz+" fps, 60 s, "+rotations+" rotations/person");
       Expect(Math.Abs(rotations*24d*12/60000d-(run?4.90213:1.6))<.013,"payload within one step of reference");
     }
   }
   a=actors[0];a.awake=false;a.busy=true;a.band=0;a.FlightActive=false;a.crouched=false;a.asleep=false;
   a.sprint=false;a.cadence=default;
   Expect(a.cadence.Advance(.5f,3)==0&&a.cadence.Advance(.58f,3)==1,"fractional distance carried to next contact");
   Expect(ContactGait.Knee(a.sprint,true)==10 && ContactGait.Knee(a.sprint,false)==10,"constant walk bend");
   a.sprint=true;
   Expect(ContactGait.Knee(a.sprint,true)==12&&ContactGait.Knee(a.sprint,false)==58,"alternating sprint bend");
   a.pivots[Left+3]=new AdminToy();a.sentAngles[Left+3]=new Quaternion{w=1};a.force=false;
   a.limbGate=.996917f; int written=a.Writes;
   for(int i=0;i<140;i++)a.Local(Left+3,new Quaternion{w=1});
   Expect(a.Writes==written,"walk: identical knees never resent");
   a.Local(Left+3,new Quaternion{w=.86f});
   Expect(a.Writes==written+1,"sprint: folded knee updates");
   a.crouched=true;a.StepEdge(true);Expect(!a.sparseStep,"crouch goes to two-link solver");
   a.crouched=false;a.FlightActive=true;a.StepEdge(true);Expect(!a.sparseStep,"jump suppresses ground gait");
   a.busy=false;a.band=0;Expect(!a.EconomyFlight,"close single observer retains airborne IK");
   a.busy=true;Expect(a.EconomyFlight,"adapt to dense jump");
   foreach(int hz in new[]{20,30,60,120}){
      foreach(var cfg in new[]{(3f,false,false),(5.65f,false,false),(7.73f,true,false),(7.73f,true,true)}){
         float speed=cfg.Item1; bool run=cfg.Item2, far=cfg.Item3;
         float cap=ContactGait.DenseCap(run,far);
         var timed=new ContactGait(); int nContacts=0;
         for(int f=0;f<hz*60;f++)nContacts+=timed.Advance(speed/hz,speed,true,cap);
         double target=60*Math.Min(cap,speed/(.75+.11*speed));
         Expect(Math.Abs(target-nContacts)<=1.001,"dense steps remain time based "+speed+"m/s cap="+cap+" "+hz+" fps");
      }
   }
   var change=new ContactGait();
   Expect(change.Advance(.64f,6f,true,3.0f)==0&&change.Advance(.96f,6f)==1,"phase survives density change");
   a.asleep=false;a.busy=true;a.FlightActive=false;a.crouched=false;a.awake=false;
   a.Due(51f,true,true);a.busy=false;
   Expect(a.Due(51.001f,true,true)&&a.limbsDue,"return to detailed stride immediately");
   foreach(var r in actors){Pos(r.player,0);r.FlightActive=false;r.awake=false;r.asleep=false;r.crouched=false;r.Actions.PrecisionAction=false;}
   Tick(50.001f);foreach(var r in actors){r.Due(50.001f,true,true);r.awake=false;}
   int batches=0;
   for(int i=1;i<=60;i++){
      float now=50.001f+i/60f;Tick(now);int posted=0;
      foreach(var r in actors)if(r.Due(now,true,true)&&r.bodyDue)posted++;
      if(posted!=0){batches++;if(posted!=4)throw new InvalidOperationException("partial batch");}
   }
   Expect(batches==10,"10 shared body refresh slots per second");
   var extra=new Shell{Lane=ChooseLane(actors)};
   actors.Add(extra);Tick(51.01f);Expect(!squadBatch,"larger groups retain phased updates");
   actors.Remove(extra);Tick(51.02f);
   var precisionRig=actors[1];precisionRig.Actions.PrecisionAction=true;precisionRig.awake=true;precisionRig.Due(51.02f,true,true);precisionRig.awake=false;
   pulse=3063;Expect(precisionRig.Due(51.05f,true,true)&&precisionRig.detailsDue&&precisionRig.bodyDue,"precision uses original lane");
   precisionRig.Actions.PrecisionAction=false;

   int epoch=55;
   foreach(int hz in new[]{20,30,50,60,120}){
      Time.unscaledDeltaTime=1f/hz;
      Tick(epoch+.001f);
      foreach(var r in actors){r.Due(epoch+.001f,true,true);r.awake=false;}
      int grouped=0,contacts=0;
      for(int i=1;i<=hz*4;i++){
         float now=epoch+.001f+i/(float)hz;
         Tick(now);int body=0,feet=0;
         foreach(var r in actors){
            if(i%(hz/2)==1)r.strideKey++;
            if(r.Due(now,true,true)){
               if(r.bodyDue)body++;
               if(r.limbsDue)feet++;
            }
         }
         if((body>0&&body!=4)||(feet>0&&feet!=4))throw new InvalidOperationException("lost compact phase at "+hz);
         if(body>0)grouped++;
         if(feet>0)contacts++;
      }
      Expect(grouped==40&&contacts==8,"shared clock and intact contacts at "+hz+" Hz");
      epoch+=6;
   }
   Time.unscaledDeltaTime=1f/60;
   actors.Add(extra);Tick(90.001f);foreach(var r in actors){r.Due(90.001f,true,true);r.awake=false;}
   int high=0,total=0;
   for(int i=1;i<=60;i++){
      float now=90.001f+i/60f;Tick(now);int nTick=0;
      foreach(var r in actors)if(r.Due(now,true,true)&&r.bodyDue)nTick++;
      high=Math.Max(high,nTick);total+=nTick;
   }
   Expect(total==75&&high==2,"five suits spread regular sends across four slots");
   actors.Remove(extra);Tick(92.001f);
   foreach(var r in actors){r.awake=true;r.FlightActive=true;}
   Expect(actors.TrueForAll(r=>r.Due(92.001f,true,true)&&r.limbsDue&&r.bodyDue),"jump during group resize");
   ResetGrid();Expect(!squadBatch&&heads.Count==0&&entries.Count==0,"remove stale references");
   // Dynamic TransportHot threshold scales with server player count (4p=76kB/s, 40p=760kB/s)
   Player.List.Clear();
   for(int i=0;i<40;i++)Player.List.Add(new Player());
   actors.Clear();actors.Add(new Shell{player={Position=new Vector3{x=0,y=0,z=0}}});
   ResetGrid();Tick(100f);
   LiteNetLib4MirrorCore.Host.Statistics.BytesSent+=50000;Tick(100.3f); // 166 kB/s << 760 kB/s (40p normal!)
   Expect(!TransportHot(100.3f),"40-player normal traffic does not trigger transport congestion");
   LiteNetLib4MirrorCore.Host.Statistics.BytesSent+=260000;Tick(100.6f); // 866 kB/s > 760 kB/s
   Expect(TransportHot(100.6f),"40-player real surge triggers transport congestion");
   // 5.0.0 ArmorStreamSettings normalization, NaN/bounds and cross-field ordering safety
   var acfg=new ArmorStreamSettings{FullEnterMetres=float.NaN,FullExitMetres=5f,MaxOperationsPerFrame=20,MaxShowPerConnection=999,OrdinaryRoomHops=99};
   acfg.Normalize();
   Expect(acfg.FullEnterMetres==18f && acfg.FullExitMetres>=20f,"ArmorStreamSettings NaN & hysteresis bounds");
   Expect(acfg.MaxOperationsPerFrame==64 && acfg.MaxShowPerConnection<=acfg.MaxOperationsPerFrame && acfg.OrdinaryRoomHops==8,"ArmorStreamSettings budget and hop clamps");
   var xcfg=new ArmorStreamSettings{IndoorShowMetres=24f,FullEnterMetres=45f,FullExitMetres=50f};
   xcfg.Normalize();
   Expect(xcfg.FullEnterMetres<=xcfg.IndoorShowMetres-4f && xcfg.FullExitMetres<=xcfg.IndoorShowMetres,"ArmorStreamSettings cross-field ordering");
   // 5.0.0 FacilityZone.Surface consistent threshold
   Expect(FacilityVisibility.IsSurface(FacilityZone.Surface,new Vector3{y=0}),"FacilityZone.Surface recognized regardless of y");
   Expect(!FacilityVisibility.IsSurface(FacilityZone.HeavyContainment,new Vector3{y=990}),"Indoor zone never misclassified as Surface");
   Expect(!FacilityVisibility.IsSurface(FacilityZone.None,new Vector3{y=335}),"Offline y=335 test floor treated as indoor");
   Expect(FacilityVisibility.IsSurface(FacilityZone.None,new Vector3{y=990}),"Unzoned y=990 treated as surface");
   // 5.0.0 SleepWithoutRecipients & ProtectCloseMotion
   CanCullObservers=true;
   StreamConfig=new ArmorStreamSettings(); StreamConfig.Normalize();
   var lone=new Shell{player={Position=new Vector3{x=0,y=0,z=0}},HasAnyRecipient=false,HasCloseViewer=false};
   Player.List.Clear();Player.List.Add(lone.player);
   actors.Clear();actors.Add(lone);
   ResetGrid();Tick(105f);
   Expect(lone.asleep,"zero recipients puts suit to sleep");
   lone.pivots[0]=new AdminToy();lone.pivots[1]=new AdminToy();lone.sentAngles[1]=new Quaternion{w=1};
   int preZeroWrites=lone.Writes;
   lone.RootAt(new Vector3{y=.25f});lone.Local(1,new Quaternion{w=.5f});
   Expect(lone.Writes==preZeroWrites,"ZeroRecipientSleep skips all toy writes when zero remote observers");
   lone.HasAnyRecipient=true;lone.viewers[2]=new ViewerLink{Priority=false,Desired=VisualTier.Core};
   FacilityVisibility.Dirty=true;Tick(105.05f);
   Expect(!lone.asleep,"far Core recipient keeps suit legs awake");
   lone.Due(105.05f,true,true);
   lone.RootAt(new Vector3{y=.25f});lone.Local(1,new Quaternion{w=.5f});
   Expect(lone.Writes==preZeroWrites+2,"remote recipient immediately resumes toy writes");
   lone.HasCloseViewer=true;FacilityVisibility.Dirty=true;Tick(105.1f);
   Expect(lone.band<=1,"ProtectCloseMotion prevents band=2 downgrade with close viewer");
   CanCullObservers=false;
   ResetGrid();
 }
}
