// Runs Session.cs against a narrow fake of the seat, clock and sky APIs.
// This executable never loads the game client or a Unity server.
using System;
using SkyDuel;
using UnityEngine;
using LabApi.Features.Wrappers;
using CustomPlayerEffects;
using PlayerRoles.FirstPersonControl;

namespace UnityEngine
{
    internal struct Vector2
    {
        internal float x,y;
        internal Vector2(float a,float b) { x=a;y=b; }
    }
    internal struct Vector3
    {
        internal float x,y,z;
        internal Vector3(float a,float b,float c) { x=a;y=b;z=c; }
        internal static Vector3 up=>new(0,1,0);
        internal static Vector3 zero=>default;
        internal float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float x)=>new(a.x*x,a.y*x,a.z*x);
    }
    internal static class Mathf { internal static int CeilToInt(float v)=>(int)Math.Ceiling(v); }
    internal static class Time { internal static float realtimeSinceStartup; }
    internal sealed class CameraStub { internal Vector3 position=new(7,15.6f,6), forward=new(0,0,1); }
}
namespace PlayerRoles.FirstPersonControl { internal class IFpcRole {} }
namespace CustomPlayerEffects { internal class Ensnared { internal int Intensity; } }
namespace LabApi.Features.Console
{
    internal static class Logger { internal static void Error(string s) => throw new Exception(s); }
}
namespace LabApi.Features.Wrappers
{
    internal sealed class Player
    {
        internal bool IsDestroyed=false,IsPlayer=true,IsDummy=false,IsReady=true,IsAlive=true,IsHuman=true;
        internal bool IsNoclipEnabled=false,IsDisarmed=false,IsGodModeEnabled=false;
        internal int LifeId=31;
        internal Vector3 Position=new(7,15,6),Gravity=new(0,-16,0);
        internal Vector2 LookRotation=new(-16,83);
        internal readonly Ensnared Effect=new();
        internal readonly CameraStub Camera=new();
        internal object RoleBase=new IFpcRole();
        internal object? CurrentItem=null;
        internal bool TryGetEffect(out Ensnared e) { e=Effect;return true; }
        internal void EnableEffect<T>(int power,int duration,bool add) { Effect.Intensity=power; }
        internal void DisableEffect<T>() { Effect.Intensity=0; }
        internal string LastHint="";
        internal void Hud(string s,float sec) { LastHint=s; }
        internal bool Normal=>Effect.Intensity==0 && Gravity.y== -16 && Position.x==7 &&
            Position.y==15 && Position.z==6 && LookRotation.y==83 && LookRotation.x== -16;
    }
}
namespace SkyDuel
{
    // Session tests never load the native SL server.
    internal static class Game15
    {
        internal static bool FirstPerson(Player p)=>p.RoleBase is IFpcRole;
        internal static bool Busy(Player p)=>p.Effect.Intensity>0;
        internal static void Restrict(Player p,bool on)=>p.Effect.Intensity=on?1:0;
    }
    internal sealed class Sky
    {
        internal static bool Fail;
        internal static int CountAlive;
        internal int Count=>1;
        private bool cockpit;
        internal bool SwitchView()=>cockpit=!cockpit;
        internal Sky(Vector3 v) { CountAlive++; }
        internal void Build(int side) { if(Fail && side==1) throw new InvalidOperationException("fake error"); }
        internal void Show(Match m,int slot,Vector3 eye) {}
        internal void Dispose() { CountAlive--; }
    }
}
internal static class SessionChecks
{
    static int checks;
    static void Test(bool ok,string msg)
    {
        checks++; if(!ok) { Console.Error.WriteLine("FAIL: "+msg);Environment.Exit(1); }
    }
    static void Main()
    {
        var a=new Player(); var b=new Player{IsGodModeEnabled=true};
        var stranger=new Player();
        Test(Seat.Reason(a)==null,"ready");
        a.CurrentItem=new object();
        Test(Seat.Reason(a)!=null,"hands");
        a.CurrentItem=null; a.Effect.Intensity=1;
        Test(Seat.Reason(a)!=null,"another instance");
        a.Effect.Intensity=0; a.IsNoclipEnabled=true;
        Test(Seat.Reason(a)!=null,"noclip");
        a.IsNoclipEnabled=false;
        var probe=new Seat(a,0);
        a.Camera.forward=new Vector3(0,1,1);
        Test(Math.Abs(probe.Input.Climb-45)<.001 && probe.Input.Heading==0,"camera pitches up");
        a.Camera.forward=new Vector3(-1,-1,0);
        Test(Math.Abs(probe.Input.Climb+45)<.001 && Math.Abs(probe.Input.Heading+90)<.001,"camera pitches down and left");
        a.Camera.forward=new Vector3(1,0,0);
        Test(Math.Abs(probe.Input.Heading-90)<.001 && probe.Input.Climb==0,"camera turns right");
        a.Camera.forward=new Vector3(0,0,1);
        probe.Close("test",null);
        var gate=new IntroGate();
        int launched=0;
        string? blocked="pending invitation";
        Func<string?>? Request()=>gate.Prepare(a,()=>blocked,()=>{ launched++; return null; },out _);
        Test(Request()==null,"reject busy");
        blocked=null;
        var handoff=Request()!;
        Test(launched==0 && handoff()==null && launched==1 && handoff()!=null && launched==1,"single use");
        handoff=Request()!; gate.Cancel();
        Test(handoff()!=null && launched==1,"stop or unload");
        handoff=Request()!; a.LifeId++;
        Test(handoff()!=null && launched==1,"changed life");
        handoff=Request()!; a.IsDestroyed=true;
        Test(handoff()!=null && launched==1,"disconnected");
        a.IsDestroyed=false;
        handoff=Request()!; blocked="busy";
        Test(handoff()!=null && launched==1,"new game after preflight");
        blocked=null;
        handoff=Request()!; a.CurrentItem=new object();
        Test(handoff()!=null && launched==1,"eligibility changed");
        a.CurrentItem=null;
        handoff=Request()!; var latest=Request()!;
        Test(handoff()!=null && latest()==null && launched==2,"superseded launch");
        var s=new Session(a,0,b);
        s.Begin();
        Test(!a.Normal && !b.Normal && a.IsGodModeEnabled && b.IsGodModeEnabled,"seat");
        Test(a.Position.x== -205 && b.Position.x==205 && a.LookRotation.y==0 && b.LookRotation.y==180,"slot assignment");
        Test(s.Index(stranger)== -1 && !s.Activate(a,Move.Burst),"countdown");
        Test(!s.SwitchView(stranger) && s.SwitchView(a) && !s.SwitchView(a),"view belongs to the seat, rate limited");
        Test(!s.Activate(a,Move.Pulse),"no pulse in countdown");
        Time.realtimeSinceStartup=2;
        Test(s.Tick() && a.LastHint.Contains("准备"),"countdown HUD");
        Test(a.LastHint.Contains("V 跟拍") && b.LastHint.Contains("V 座舱") && a.LastHint.Contains("护盾 5/5"),"private cockpit and shields HUD");
        Test(s.SwitchView(a),"return to chase");
        Time.realtimeSinceStartup=3.2f;
        Test(!s.Activate(stranger,Move.Burst) && s.Activate(a,Move.Burst) && !s.Activate(a,Move.Curve),"identity and cooldown");
        Test(s.Tick() && a.LastHint.Contains("翻滚冲刺") && b.LastHint.Contains("对手翻滚"),"asymmetric HUD");
        s.Close("STOP",null); s.Close("STOP",null);
        Test(a.Normal && !a.IsGodModeEnabled && b.Normal && b.IsGodModeEnabled && Sky.CountAlive==0,"restore and idempotence");
        Sky.Fail=true; s=new Session(a,0,b);
        try { s.Begin();Test(false,"expected failure"); }
        catch(InvalidOperationException) { s.Close("failed",null); }
        Test(a.Normal && b.Normal && !a.IsGodModeEnabled && Sky.CountAlive==0,"second seat rollback");
        Sky.Fail=false;
        s=new Session(a,1,b);s.Begin();
        Test(a.Position.x==205 && b.Position.x== -205,"alternate teams");
        Time.realtimeSinceStartup+=6;
        Test(!s.Tick() && !s.Ended,"server stall");
        s.Close("stall",null);
        s=new Session(a,0,b);s.Begin();
        b.IsDestroyed=true;
        Test(!s.Tick(),"disconnect"); s.Close("left",b);
        Test(a.Normal && Sky.CountAlive==0,"remaining player restored");
        s=new Session(a,1,null); s.Begin();
        Time.realtimeSinceStartup+=3;
        for(int f=0;f<91*30;f++)
        {
            Time.realtimeSinceStartup+=1f/30;
            if(!s.Tick()) break;
        }
        Test(s.Ended,"full solo match");
        s.Close("finished",null);
        Test(a.LastHint.Contains("GOC") && a.Normal && !a.IsGodModeEnabled && Sky.CountAlive==0,"result and restoration");
        Console.WriteLine("OK: "+checks+" session assertions with fake game services");
    }
}

