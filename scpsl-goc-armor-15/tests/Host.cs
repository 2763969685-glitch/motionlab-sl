// Offline host. No client or server process is started.
using System;
using System.Collections.Generic;
using System.Linq;
using CommandSystem;
using LabApi.Features.Wrappers;
using UnityEngine;
using N=System.Numerics;
using Mirror;
[assembly:System.Reflection.AssemblyFileVersion("2.0.0.0")]
public enum PlayerPermissions{PlayersManagement}
public enum RoleId{NtfCaptain,NtfSpecialist,Other}
namespace CommandSystem
{
 public interface ICommandSender {}
 public interface ICommand {string Command{get;} bool Execute(ArraySegment<string> arguments,ICommandSender sender,out string response);}
 public class ClientCommandHandler {}
}
namespace LabApi.Loader.Features.Plugins
{
 public abstract class Plugin{public abstract string Name{get;} public abstract string Author{get;} public abstract string Description{get;} public abstract Version Version{get;}public abstract Version RequiredApiVersion{get;}public abstract void Enable();public abstract void Disable();}
}
namespace LabApi.Loader
{
 public static class CommandLoader
 {
  public static ICommand? Cmd;
  public static bool TryRegisterCommand(Type t,Type h,out ICommand c,string s){c=(ICommand)Activator.CreateInstance(t);Cmd=c;return true;}
  public static void UnregisterCommand(ICommand c)=>Cmd=null;
 }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
 public class PlayerChangedRoleEventArgs{public Player Player=null!;}
 public class PlayerDeathEventArgs{public Player Player=null!;}
 public class PlayerLeftEventArgs{public Player Player=null!;}
}
namespace LabApi.Events.Arguments.ServerEvents {public class RoundEndedEventArgs{}}
namespace LabApi.Events.Handlers
{
 using LabApi.Events.Arguments.PlayerEvents;
 using LabApi.Events.Arguments.ServerEvents;
 public static class PlayerEvents {public static Action<PlayerChangedRoleEventArgs>? ChangedRole;public static Action<PlayerDeathEventArgs>? Death;public static Action<PlayerLeftEventArgs>? Left;}
 public static class ServerEvents {public static Action<RoundEndedEventArgs>? RoundEnded;public static Action? RoundRestarted,Shutdown,WaitingForPlayers;}
}
namespace LabApi.Features.Console
{
 public static class Logger {public static int Errors; public static void Error(string s){Errors++;}public static void Warn(string s)=>throw new Exception(s);}
}
namespace UnityEngine
{
 public class Object
 {
  public static void DontDestroyOnLoad(Object o){}
  public static void Destroy(GameObject? g){if(g!=null)AdminToy.All.RemoveAll(x=>x.GameObject==g);}
 }
 public class Component:Object{public GameObject gameObject=null!;}
 public class MonoBehaviour:Component{}
 public static class Time {public static double realtimeSinceStartupAsDouble;}
 public enum HumanBodyBones {Hips,Chest,UpperChest,Neck,Head,LeftUpperArm,LeftLowerArm,LeftHand,RightUpperArm,RightLowerArm,RightHand,LeftUpperLeg,LeftLowerLeg,LeftFoot,RightUpperLeg,RightLowerLeg,RightFoot,LeftToes,RightToes}
 public class Animator:Component
 {
  public bool isHuman=true;
  public Avatar avatar=new();
  public Dictionary<HumanBodyBones,Transform> Bones=new();
  public Transform? GetBoneTransform(HumanBodyBones b)=>Bones.TryGetValue(b,out var t)?t:null;
 }
 public class Avatar{public bool isValid=true;}
 public class GameObject:Object
 {
  public Transform transform=new();
  public NetworkIdentity Id=new();
  public List<Component> Parts=new();
  public GameObject(string name=""){}
  public T AddComponent<T>()where T:Component,new(){var item=new T{gameObject=this};Parts.Add(item);return item;}
  public T[] GetComponentsInChildren<T>(bool all)=>Parts.OfType<T>().ToArray();
  public T GetComponent<T>()where T:class=>(Id as T)!;
 }
 public class Transform:Component
 {
  public string name="";
  public Quaternion rotation=Quaternion.identity;
  public Vector3 position;
  public Vector3 InverseTransformPoint(Vector3 p)=>Quaternion.Inverse(rotation)*(p-position);
 }
 public struct Vector3
 {
  public float x,y,z;
  public Vector3(float a,float b,float c){x=a;y=b;z=c;}
  internal N.Vector3 V=>new(x,y,z);
  internal static Vector3 From(N.Vector3 p)=>new(p.X,p.Y,p.Z);
  public static Vector3 one=>new(1,1,1);
  public static Vector3 zero=>default;
  public static Vector3 up=>new(0,1,0);
  public static Vector3 forward=>new(0,0,1);
  public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>From(N.Vector3.Lerp(a.V,b.V,t));
  public static Vector3 Cross(Vector3 a,Vector3 b)=>From(N.Vector3.Cross(a.V,b.V));
  public float sqrMagnitude=>V.LengthSquared();
  public static Vector3 operator+(Vector3 a,Vector3 b)=>From(a.V+b.V);
  public static Vector3 operator-(Vector3 a,Vector3 b)=>From(a.V-b.V);
  public static Vector3 operator*(Vector3 a,float b)=>From(a.V*b);
 }
 public struct Quaternion
 {
  public float x,y,z,w;
  public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
  public static Quaternion identity=>new(0,0,0,1);
  internal N.Quaternion Q=>new(x,y,z,w);
  public static Quaternion From(N.Quaternion q)=>new(q.X,q.Y,q.Z,q.W);
  public static Quaternion Inverse(Quaternion q)=>From(N.Quaternion.Inverse(q.Q));
  public static float Dot(Quaternion a,Quaternion b)=>N.Quaternion.Dot(a.Q,b.Q);
  public static Vector3 operator*(Quaternion a,Vector3 b)=>Vector3.From(N.Vector3.Transform(b.V,a.Q));
  public static Quaternion operator*(Quaternion a,Quaternion b)=>From(a.Q*b.Q);
  public static Quaternion FromToRotation(Vector3 a,Vector3 b)
  {
   var x=N.Vector3.Normalize(a.V);var y=N.Vector3.Normalize(b.V);
   return From(N.Quaternion.Normalize(new N.Quaternion(N.Vector3.Cross(x,y),1+N.Vector3.Dot(x,y))));
  }
  public static Quaternion LookRotation(Vector3 forward,Vector3 up)
  {
   var z=N.Vector3.Normalize(forward.V);var x=N.Vector3.Normalize(N.Vector3.Cross(up.V,z));var y=N.Vector3.Cross(z,x);
   return From(N.Quaternion.CreateFromRotationMatrix(new N.Matrix4x4(x.X,x.Y,x.Z,0,y.X,y.Y,y.Z,0,z.X,z.Y,z.Z,0,0,0,0,1)));
  }
 }
 public struct Vector2{public Vector2(float a,float b){}}
 public readonly struct Color
 {
  public readonly float r,g,b,a;
  public Color(float r,float g,float b,float a){this.r=r;this.g=g;this.b=b;this.a=a;}
 }
}
namespace Mirror
{
 public struct ObjectHideMessage{public uint netId;}
 public class NetworkIdentity {internal static uint Counter;public uint netId=++Counter;public Dictionary<int,Peer> observers=new();}
 public class Peer
 {
  public int connectionId=42,Hides;
  public HashSet<NetworkIdentity> observing=new();
  public HashSet<uint> Hidden=new();
  public void Send(ObjectHideMessage m){Hides++;Hidden.Add(m.netId);}
 }
}
namespace PlayerRoles.FirstPersonControl
{
 public class Movement{public GameObject? CharacterModelInstance{get;set;}=new();}
 public interface IFpcRole{Movement FpcModule{get;}}
 public class Role:IFpcRole{public Movement FpcModule{get;}=new();}
}
namespace LabApi.Features.Wrappers
{
 public class Player:ICommandSender
 {
  public static List<Player> List=new();
  public PlayerRoles.FirstPersonControl.Role RoleBase{get;}=new();
  public RoleId Role{get;set;}=RoleId.Other;
  public bool IsDestroyed,IsHost,Admin;
  public bool IsReady=true,IsAlive=true,IsPlayer=true,IsHuman=true;
  public string CustomInfo="";
  public GameObject GameObject=new();
  public Transform Camera=new();
  public Peer ConnectionToClient=new();
  public int LifeId=1;
  public static bool TryGet(ICommandSender s,out Player p){p=(s as Player)!;return p!=null;}
  public bool HasPermission(PlayerPermissions perm)=>Admin;
 }
 public class AdminToy
 {
  public static List<AdminToy> All=new();public static int FailAt=-1;
  public GameObject GameObject=new();public Transform Transform=>GameObject.transform;
  public Transform? Parent;
    Quaternion rotation;
    Vector3 position;
    public int Rotations,Positions,Paints;
    public Quaternion Rotation { get=>rotation; set {rotation=value;if(IsNetworkSpawned)Rotations++;} }
    public Vector3 Position { get=>position; set {position=value;if(IsNetworkSpawned)Positions++;} }
    public Vector3 Scale;
  public bool IsStatic,IsDestroyed,IsNetworkSpawned;
  public float SyncInterval; public byte MovementSmoothing;
  public AdminToy(){All.Add(this);}
  public static int SpawnCalls,PaintCalls;
  public void Spawn(){
   if(All.Count==FailAt)throw new Exception("test failure");
   IsNetworkSpawned=true;SpawnCalls++;
   foreach(var p in Player.List){
    var peer=p.ConnectionToClient;
    GameObject.Id.observers.Add(peer.connectionId,peer);peer.observing.Add(GameObject.Id);
   }
  }
  public void Destroy(){
   if(IsDestroyed)throw new Exception("double remove");
   foreach(var peer in GameObject.Id.observers.Values)peer.observing.Remove(GameObject.Id);
   GameObject.Id.observers.Clear();IsDestroyed=true;All.Remove(this);
  }
 }
 public enum Shape{Cube,Cylinder,Capsule,Sphere} public enum Style{None,Visible}
 public class PrimitiveObjectToy:AdminToy
 {
  public Shape Type{get;set;}
  public Style Flags{get;set;}
  // Unit mesh landmarks before any Transform scale. The capsule's two
  // hemisphere centres sit at y = +/-0.5, and its tips at y = +/-1.
  public IEnumerable<Vector3> SurfacePoints()
  {
   foreach(float sign in new[]{-1f,1f})
   {
    if(Type==Shape.Cube)
    {
     for(int k=0;k<4;k++)
      yield return new Vector3((k&1)==0?-.5f:.5f,sign*.5f,(k&2)==0?-.5f:.5f);
     continue;
    }
    if(Type==Shape.Sphere)
    {
     yield return new Vector3(sign*.5f,0,0);
     yield return new Vector3(0,sign*.5f,0);
     yield return new Vector3(0,0,sign*.5f);
     continue;
    }
    if(Type==Shape.Capsule)yield return new Vector3(0,sign,0);
    else if(Type!=Shape.Cylinder)throw new NotSupportedException(Type.ToString());
    float rim=Type==Shape.Capsule?sign*.5f:sign;
    yield return new Vector3(-.5f,rim,0);
    yield return new Vector3(.5f,rim,0);
    yield return new Vector3(0,rim,-.5f);
    yield return new Vector3(0,rim,.5f);
   }
  }
  Color colour;
  public Color Color{get=>colour;set{colour=value;if(IsNetworkSpawned){Paints++;PaintCalls++;}}}
  public static PrimitiveObjectToy Create(Vector3 v,Quaternion r,Vector3 s,Transform? p,bool spawn)=>new(){Parent=p,Scale=s};
 }
 public class TextToy:AdminToy
 {
  public Vector2 DisplaySize;public string TextFormat="";
  public static TextToy Create(Vector3 v,Quaternion r,Vector3 s,Transform? p,bool spawn)=>new(){Parent=p,Scale=s};
 }
}
