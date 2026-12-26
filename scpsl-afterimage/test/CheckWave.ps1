$ErrorActionPreference='Stop'
# Simulated events and clock for testing the registration, presentation and cleanup paths.
# The graphical tests use Inspect.ps1 and the real game, not these stand-ins.
$stub=@'
using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using LabApi.Events.Arguments.ServerEvents;
public enum PlayerPermissions { ServerConfigs }
public static class Misc { public static bool CheckPermission(CommandSystem.ICommandSender who,PlayerPermissions _) => who is Player p && p.Admin; }
namespace PlayerRoles { public enum RoleTypeId { NtfSergeant, ChaosRifleman, Scientist, Spectator } }
namespace UnityEngine { public static class Time { public static float realtimeSinceStartup; } }
namespace CommandSystem {
    public interface ICommandSender {}
    public interface ICommand {}
    public class RemoteAdminCommandHandler {}
    public class ClientCommandHandler {}
    public class CommandHandlerAttribute:Attribute {public CommandHandlerAttribute(Type t){}}
}
namespace Hints {
    public abstract class HintParameter { public string Text; }
    public sealed class StringHintParameter:HintParameter {public StringHintParameter(string s){Text=s;}}
}
namespace LabApi.Loader.Features.Plugins {
    public abstract class Plugin {
        public abstract string Name{get;}
        public abstract string Author{get;}
        public abstract string Description{get;}
        public abstract Version Version{get;}
        public abstract Version RequiredApiVersion{get;}
        public abstract void Enable();
        public abstract void Disable();
    }
}
namespace LabApi.Events.Arguments.ServerEvents {
    public class RoundEndedEventArgs {}
    public class WaveRespawnedEventArgs { public Player[] Players; }
}
namespace LabApi.Events.Handlers {
    public static class ServerEvents {
        public static Action WaitingForPlayers,RoundRestarted;
        public static Action<RoundEndedEventArgs> RoundEnded;
        public static Action<WaveRespawnedEventArgs> WaveRespawned;
    }
}
namespace LabApi.Features.Console { public static class Logger { public static void Error(string x)=>throw new Exception(x); } }
namespace LabApi.Features.Wrappers {
    public class Player:CommandSystem.ICommandSender {
        public bool Admin,IsDestroyed,IsHost,IsDummy;
        public bool IsReady=true,IsAlive=true,isReady=true;
        public Player ConnectionToClient=>this;
        public PlayerRoles.RoleTypeId Role;
        public bool IsChaos=>Role==PlayerRoles.RoleTypeId.ChaosRifleman;
        public bool IsNTF=>Role==PlayerRoles.RoleTypeId.NtfSergeant;
        public readonly List<string> Seen=new List<string>();
        public void SendHint(string text,Hints.HintParameter[] fields,object fx,float duration) {
            if(duration<=0||duration>.5f)throw new Exception("stale hint risk");
            Seen.Add(string.Format(text,Array.ConvertAll<Hints.HintParameter,object>(fields,p=>p.Text)));
        }
        public static Player Get(CommandSystem.ICommandSender sender)=>(Player)sender;
        public static Player Get(int id)=>null;
    }
}
namespace MEC {
    public struct CoroutineHandle {}
    public static class Timing {
        static IEnumerator<float> current;
        public static CoroutineHandle RunCoroutine(IEnumerator<float> c){current=c;current.MoveNext();return new CoroutineHandle();}
        public static void KillCoroutines(CoroutineHandle c){current=null;}
        public static void At(float t){UnityEngine.Time.realtimeSinceStartup=t; if(current!=null&&!current.MoveNext())current=null;}
    }
}
namespace Afterimage {
    using MEC;
    using PlayerRoles;
    using LabApi.Events.Handlers;
    public static class Simulation {
        static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
        public static void Run(){
            var m=new Entrance();
            var blue=new Player{ Role=RoleTypeId.NtfSergeant };
            var lime=new Player{ Role=RoleTypeId.ChaosRifleman };
            var other=new Player{ Role=RoleTypeId.Scientist };
            var dummy=new Player{ Role=RoleTypeId.ChaosRifleman,IsDummy=true };
            var batch=new WaveRespawnedEventArgs{ Players=new[]{blue,lime,other,dummy,blue} };
            m.Enable(); ServerEvents.WaveRespawned(batch);
            Check(m.Count==2,"faction selection or duplicate");
            Timing.At(7.48f);Check(blue.Seen.Count+lime.Seen.Count==0,"delay");
            Timing.At(9.7f);Timing.At(9.701f);
            Check(blue.Seen.Count==1 && blue.Seen[0].Contains("护送"),"blue action");
            Check(lime.Seen.Count==1 && lime.Seen[0].Contains("接应"),"green action");
            Check(dummy.Seen.Count+other.Seen.Count==0,"other viewers");
            Check(!new Cue().Execute(new ArraySegment<string>(new[]{"status"}),blue,out _),"admin gate");
            Check(new Dismiss().Execute(default,blue,out _),"individual skip");
            Timing.At(10f);Check(blue.Seen.Count==1 && lime.Seen.Count==2,"skip scope");
            lime.isReady=false;Timing.At(10.1f);Check(m.Count==0,"disconnect");
            lime.isReady=true;ServerEvents.WaveRespawned(batch);
            blue.Role=RoleTypeId.Scientist;Timing.At(10.2f); Check(m.Count==1,"role change");
            Timing.At(24f);Check(m.Count==0,"time limit");
            ServerEvents.WaveRespawned(batch);ServerEvents.RoundEnded(null);Check(m.Count==0,"round end");
            ServerEvents.WaveRespawned(batch);ServerEvents.RoundRestarted();Check(m.Count==0,"restart");
            ServerEvents.WaveRespawned(batch);m.Disable();Timing.At(35f);
            Check(m.Count==0 && ServerEvents.WaveRespawned==null && ServerEvents.RoundEnded==null &&
                  ServerEvents.WaitingForPlayers==null && ServerEvents.RoundRestarted==null,"cleanup");
        }
    }
}
'@
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('Afterimage-'+[Guid]::NewGuid().ToString('N')+'.cs')
try{
    $stub|Set-Content -LiteralPath $tmp -Encoding utf8
    Add-Type -Path @($tmp,"$PSScriptRoot/../src/Plugin.cs","$PSScriptRoot/../src/Film.cs")
    [Afterimage.Simulation]::Run()
    'PASS simulated event, timing, audience and cleanup checks'
}finally{
    if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}
}
