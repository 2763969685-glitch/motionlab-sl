using System;
using System.Linq;
using Daybreak;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using CustomPlayerEffects;
using UnityEngine;

internal static class SeatChecks { internal static int Run() { var eye = new Vector3(173, 260, -209);
var start = new Player();
int checks = 0;
void Check(bool result, string what)
{
    if (!result) throw new Exception(what);
    checks++;
}
bool Restored(Player p) => p.Position==start.Position && p.Gravity==start.Gravity &&
    p.LookRotation==start.LookRotation && p.IsSpectatable && !p.IsGodModeEnabled &&
    p.Effects.Values.All(e=>e.Intensity==0);

Check(Seat.Reason(new())==null,"fresh human");
foreach (Player p in new Player[]{new(){IsHost=true},new(){IsPlayer=false},new(){IsDestroyed=true},
    new(){Connection=null},new(){IsReady=false},new(){IsHuman=false},new(){IsAlive=false},
    new(){RoleBase=new object()},new(){IsNoclipEnabled=true},new(){IsDisarmed=true}})
    Check(Seat.Reason(p)!=null && p.NumWrites==0,"preflight guard");
{
    var p=new Player();
    p.EnableEffect<Ensnared>(1,9,false);
    Check(Seat.Reason(p)!=null && p.Effects[typeof(Ensnared)].Duration==9,"keep existing freeze");
    p.DisableEffect<Ensnared>();
    p.EnableEffect<Invisible>(1,10,false);
    Check(Seat.Reason(p)!=null && p.Effects[typeof(Invisible)].Duration==10,"keep existing cloak");
    p.Effects.Remove(typeof(Invisible));
    Check(Seat.Reason(p)!=null,"missing effect");
}
{
    var p=new Player();
    Item item = new Item(p);
    p.CurrentItem=item;
    var s=new Seat(p);
    Check(!s.Hold(),"inactive");
    s.Enter(eye);
    Check(s.Hold() && p.Camera.position==eye && p.LookRotation==default && p.Gravity==default,"seat alignment");
    Check(!p.IsSpectatable && p.IsGodModeEnabled && p.CurrentItem==null,"temporary protection and empty hands");
    Check(p.Effects.Values.All(e=>e.Intensity==1 && e.Duration==26),"bounded effects");
    int n=p.NumWrites;
    for(int k=0;k<360;k++) if(!s.Hold())throw new Exception("premature exit");
    Check(n==p.NumWrites,"stationary seat sends no overrides");
    p.LookRotation=new(.01f,359.93f);
    n=p.NumWrites;
    s.Hold();
    Check(n==p.NumWrites,"angles wrapped");
    p.LookRotation=new(-2,18);
    p.Height=.375f;
    Check(s.Hold() && p.Camera.position==eye && p.LookRotation==default,"track crouch and look");
    p.Position=p.Position-new Vector3(.14f,.1f,.2f);
    Check(s.Hold() && p.Camera.position==eye,"drift");
    s.Close(false);
    Check(Restored(p) && p.CurrentItem==item,"full restoration");
    n=p.NumWrites;
    s.Close(false);
    Check(n==p.NumWrites && !s.Hold(),"idempotent");
}
foreach(string step in new[]{"CurrentItem","EnableInvisible","EnableEnsnared","IsSpectatable","IsGodModeEnabled","Gravity","Position","LookRotation"})
{
    var p=new Player();
    var item=p.CurrentItem=new Item(p);
    p.FailOnce=step;
    var s=new Seat(p);
    bool failed=false;
    try {s.Enter(eye);} catch(InvalidOperationException){failed=true;}
    Check(failed && Restored(p) && p.CurrentItem==item,"rollback "+step);
}
foreach(string field in new[]{"CurrentItem","DisableInvisible","DisableEnsnared","IsSpectatable","IsGodModeEnabled","Gravity","Position","LookRotation"})
{
    var p=new Player();
    var item=p.CurrentItem=new Item(p);
    var s=new Seat(p);
    s.Enter(eye);
    p.FailOnce=field;
    s.Close(false);
    Check(Restored(p) && p.CurrentItem==item,"exit setter throws after "+field);
}
foreach(var p in new Player[]{new(){DenyStow=true},new(){DenyFreeze=true}})
{
    var item=p.CurrentItem=new Item(p);
    var s=new Seat(p);
    bool failed=false;
    try {s.Enter(eye);} catch(InvalidOperationException){failed=true;}
    Check(failed && Restored(p) && p.CurrentItem==item,"denied operation");
}
{
    var p=new Player();
    var s=new Seat(p);
    s.Enter(eye);
    Vector3 other=p.Position=new(800,100,33);
    Vector2 newLook=p.LookRotation=new(10,4);
    Check(!s.Hold(),"external teleport");
    s.Close(false);
    Check(p.Position==other && p.LookRotation==newLook && p.Gravity==start.Gravity && !p.IsGodModeEnabled,"external teleport respected");
}
{
    var p=new Player();
    var s=new Seat(p);
    s.Enter(eye);
    p.LifeId++;
    Vector3 other=p.Position=new(801,111,22);
    Vector2 newLook=p.LookRotation=new(11,8);
    Vector3 g=p.Gravity=new(3,1,1);
    p.EnableEffect<Invisible>(1,16,false);
    Check(!s.Hold(),"different life");
    s.Close(false);
    Check(p.Position==other && p.LookRotation==newLook && p.Gravity==g && !p.IsGodModeEnabled &&
          p.IsSpectatable && p.Effects[typeof(Invisible)].Duration==16 && p.Effects[typeof(Invisible)].Intensity==1,"other life untouched");
}
{
    var p=new Player{IsSpectatable=false,IsGodModeEnabled=true};
    var s=new Seat(p);
    s.Enter(eye);
    s.Close(false);
    Check(p.IsGodModeEnabled && !p.IsSpectatable,"respect original flags");
}
{
    var p=new Player();
    var s=new Seat(p);
    s.Enter(eye);
    var n=p.NumWrites;
    p.Connection=null;
    s.Close(true);
    Check(p.NumWrites==n,"disconnected");
}
{
    var p=new Player();
    var item=p.CurrentItem=new Item(p);
    var s=new Seat(p);
    s.Enter(eye);
    item.CurrentOwner=new Player();
    p.EnableEffect<Ensnared>(1,12,false);
    p.Gravity=new Vector3(0,-2,0);
    s.Close(false);
    Check(p.CurrentItem==null && p.Gravity.y==-2 && p.Effects[typeof(Ensnared)].Intensity==1,"other systems own their changes");
}
{
    var p=new Player();
    var s=new Seat(p);
    s.Enter(eye);
    p.DisableEffect<Invisible>();
    Check(!s.Hold(),"visibility expired");
    s.Close(false);
    Check(Restored(p),"early exit");
}
{
    var p=new Player();
    var s=new Seat(p);
    p.OnWrite = field=>{if (field=="EnableInvisible")s.Close(false);};
    bool failed=false;
    try {s.Enter(eye);} catch(InvalidOperationException){failed=true;}
    Check(failed && Restored(p),"reentrant stop");
}
foreach (string phase in new[] { "CurrentItem", "EnableInvisible", "EnableEnsnared" })
{
    var p = new Player();
    var item = p.CurrentItem = new Item(p);
    var s = new Seat(p);
    p.BeforeWrite = field => { if (field == phase) s.Close(false); };
    bool stopped = false;
    try { s.Enter(eye); } catch (InvalidOperationException) { stopped = true; }
    Check(stopped && Restored(p) && p.CurrentItem == item, "pre-write cancellation " + phase);
}
Check(Logger.Warnings.Count==0,"no permanent errors");
return checks;
}
}
