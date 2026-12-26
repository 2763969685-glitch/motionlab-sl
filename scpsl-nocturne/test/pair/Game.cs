// Deterministic harness for the real plugin event loop and handoff logic.
// Game visuals, audio and transport are exercised separately by dual.ps1.
using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using UserSettings.ServerSpecific;
public enum ItemType { Flashlight }
public class ReferenceHub { public Player player; }
namespace PlayerRoles { public class PlayerRoleBase {} }
namespace CommandSystem {
    public class CommandHandlerAttribute : Attribute { public CommandHandlerAttribute(Type t){} }
    public interface ICommandSender {}
    public class ClientCommandHandler {}
    public interface ICommand { bool Execute(ArraySegment<string> args,ICommandSender p,out string message); }
}
namespace LabApi.Loader.Features.Plugins {
    public abstract class Plugin<T> {
        public T Config { get; set; }
        public abstract string Name { get; }
        public abstract string Author { get; }
        public abstract string Description { get; }
        public abstract Version Version { get; }
        public abstract Version RequiredApiVersion { get; }
        public abstract string ConfigFileName { get; }
        public abstract void Enable();
        public abstract void Disable();
    }
}
namespace LabApi.Features.Console {
    public static class Logger {
        public static void Warn(string reason)=>throw new Exception(reason);
        public static void Error(string reason)=>throw new Exception(reason);
    }
}
namespace LabApi.Features.Wrappers {
    public class Player : CommandSystem.ICommandSender {
        public static List<Player> ReadyList=new List<Player>();
        public static Player Get(ReferenceHub p)=>p.player;
        public static Player Get(CommandSystem.ICommandSender p)=>(Player)p;
        public bool IsHuman=true, IsAlive=true, IsReady=true, IsDummy, IsHost;
        public PlayerRoles.PlayerRoleBase RoleBase=new PlayerRoles.PlayerRoleBase();
        public Player ConnectionToClient=>this;
        public Player Camera=>this;
        public Player eulerAngles=>this;
        public int connectionId, y;
        public ItemType Type=>ItemType.Flashlight;
        public List<Player> Items=new List<Player>();
        public string Lit="", Visible="", Hud="";
        public readonly Dictionary<string,int> Nodes=new Dictionary<string,int>();
        readonly Stack<Tuple<string,float>> hints=new Stack<Tuple<string,float>>();
        public string CurrentHint {
            get {
                while(hints.Count>0 && hints.Peek().Item2<=UnityEngine.Time.realtimeSinceStartup)hints.Pop();
                return hints.Count==0?"":hints.Peek().Item1;
            }
        }
        public void SendHint(string s,float t){
            Hud=s=="<size=1%><#00000000>.</color></size>"?"":s;
            hints.Push(Tuple.Create(Hud,UnityEngine.Time.realtimeSinceStartup+t));
        }
        public void SendHint(string s,object a,object b,float t){SendHint(s,t);}
    }
}
namespace LabApi.Events.Arguments.PlayerEvents {
    public class PlayerLeftEventArgs {public Player Player;}
    public class PlayerDeathEventArgs {public Player Player;}
    public class PlayerChangedRoleEventArgs {public Player Player;}
}
namespace LabApi.Events.Arguments.ServerEvents { public class RoundEndedEventArgs {} }
namespace LabApi.Events.Handlers {
    public static class PlayerEvents {
        public static Action<PlayerLeftEventArgs> Left;
        public static Action<PlayerDeathEventArgs> Death;
        public static Action<PlayerChangedRoleEventArgs> ChangedRole;
    }
    public static class ServerEvents {
        public static Action RoundRestarted, WaitingForPlayers;
        public static Action<RoundEndedEventArgs> RoundEnded;
    }
}
namespace UserSettings.ServerSpecific {
    public class ServerSpecificSettingBase { public int SettingId; }
    public class SSKeybindSetting : ServerSpecificSettingBase {
        public bool SyncIsPressed=true;
        public UnityEngine.KeyCode Key;
        public SSKeybindSetting(int id,string name,UnityEngine.KeyCode k,bool a,bool b,string comment,int category) {SettingId=id; Key=k;}
    }
    public static class ServerSpecificSettingsSync {
        public static ServerSpecificSettingBase[] DefinedSettings;
        public static Action<ReferenceHub,ServerSpecificSettingBase> ServerOnSettingValueReceived;
        public static void SendToAll(){}
    }
}
namespace MEC {
    public struct CoroutineHandle {public IEnumerator<float> routine;}
    public static class Timing {
        public const float WaitForOneFrame=0;
        static readonly List<IEnumerator<float>> all=new List<IEnumerator<float>>();
        public static CoroutineHandle RunCoroutine(IEnumerator<float> routine){
            if(routine.MoveNext())all.Add(routine);
            return new CoroutineHandle{routine=routine};
        }
        public static void KillCoroutines(CoroutineHandle h)=>all.Remove(h.routine);
        public static void Step(int n){
            while(n-->0){
                UnityEngine.Time.realtimeSinceStartup+=UnityEngine.Time.unscaledDeltaTime;
                foreach(var r in all.ToArray())if(!r.MoveNext())all.Remove(r);
            }
        }
    }
}
namespace UnityEngine {
    public enum KeyCode { H, J }
    public static class Time { public static float realtimeSinceStartup,unscaledDeltaTime=1f/30; }
    public static class Mathf {
        public const float PI=(float)Math.PI;
        public static float Clamp01(float f)=>Math.Min(1,Math.Max(0,f));
        public static int Clamp(int i,int a,int b)=>Math.Min(b,Math.Max(a,i));
        public static int RoundToInt(float f)=>(int)Math.Round(f);
    }
    public class Keyframe {public Keyframe(params float[] data){}}
    public class AnimationCurve {
        public AnimationCurve(params Keyframe[] keys){}
        public static AnimationCurve Linear(params float[] data)=>new AnimationCurve();
        public static AnimationCurve EaseInOut(params float[] data)=>new AnimationCurve();
    }
}
namespace Hints {
    public class HintParameter {}
    public class StringHintParameter:HintParameter {public StringHintParameter(string value){}}
    public class AnimationCurveHintParameter:HintParameter {
        public AnimationCurveHintParameter(double origin,UnityEngine.AnimationCurve curve,string format,bool integer){}
    }
}
namespace Mirror {
    public static class NetworkTime {public static double time=>UnityEngine.Time.realtimeSinceStartup;}
    public static class NetworkServer {public static bool active=true;}
}
