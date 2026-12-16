using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using CommandSystem;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using LabApi.Loader.Features.Plugins;
using Mirror;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

#if TEST_HOST
[assembly: AssemblyVersion("2.0.0.0")]
#else
[assembly: AssemblyVersion("1.22.0.0")]
#endif
namespace Goc09.Wear15;

// This addon is independent of the entry sequence. It never changes the character,
// sends a model file, changes the camera or replaces physics on a player.
public sealed class GocArmor : Plugin
{
    public override string Name => "GocArmor15";
    public override string Author => "MotionLabSL";
    public override string Description => "GOC 09 · SCP SL 15.0 角色挂甲";
    public override Version Version => new(1,22,0);
    public override Version RequiredApiVersion => new(2,0,0);
    public static GocArmor? Instance { get; private set; }
    private readonly Dictionary<Player,Suit> suits = new();
    private readonly Dictionary<Player,double> next = new();
    private readonly List<Player> order = new();
    internal const int BatchLimit=4;
    // Allow one complete rig even in a small lobby. No accumulated credits.
    private double lastTick,frameTime=1.0/60;
    internal int MotionBudget(int players)
    {
        int allowance=Math.Max(2,Math.Min(6,(int)Math.Round(frameTime*120)));
        return Math.Max(13,allowance*players);
    }
    private double batchAt;
    private int cursor,motionCursor;
    private int phase;
    private ArmorCommand? command;
    private Runner? runner;
    private static readonly PropertyInfo Role = typeof(Player).GetProperty("Role")!;
    private static readonly Assembly Host = Role.PropertyType.Assembly;

    public override void Enable()
    {
        if (Host.GetName().Name!="Northwood.SCPSL" || typeof(Player).Assembly.GetName().Version.Major!=2)
            throw new NotSupportedException("GocArmor15 需要 15.0 测试服和 LabAPI 2。");
        Suit.Validate();
        var handler = Host.GetType("CommandSystem.ClientCommandHandler",true)!;
        if(!CommandLoader.TryRegisterCommand(typeof(ArmorCommand),handler,out var c,Name))
            throw new InvalidOperationException("无法注册 .goc09。");
        command=(ArmorCommand)c;
        GameObject? go=null;
        try
        {
            command.Owner=this;
            go=new GameObject(Name);
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner=go.AddComponent<Runner>(); runner.Owner=this;
            PlayerEvents.Death+=Died;
            PlayerEvents.Left+=Left;
            PlayerEvents.ChangedRole+=Changed;
            ServerEvents.RoundEnded+=Ended;
            ServerEvents.WaitingForPlayers+=Clear;
            ServerEvents.RoundRestarted+=Clear;
            ServerEvents.Shutdown+=Clear;
            Instance=this;
        }
        catch { if(runner==null&&go!=null)UnityEngine.Object.Destroy(go); Disable(); throw; }
    }
    public override void Disable()
    {
        Instance=null;
        PlayerEvents.Death-=Died;
        PlayerEvents.Left-=Left;
        PlayerEvents.ChangedRole-=Changed;
        ServerEvents.RoundEnded-=Ended;
        ServerEvents.WaitingForPlayers-=Clear;
        ServerEvents.RoundRestarted-=Clear;
        ServerEvents.Shutdown-=Clear;
        if(runner!=null){runner.Owner=null;UnityEngine.Object.Destroy(runner.gameObject);runner=null;}
        if(command!=null){command.Owner=null;CommandLoader.UnregisterCommand(command);command=null;}
        Clear();
    }
    private void Left(PlayerLeftEventArgs e){Remove(e.Player);next.Remove(e.Player);}
    private void Died(PlayerDeathEventArgs e)=>Remove(e.Player);
    private void Changed(PlayerChangedRoleEventArgs e)=>Remove(e.Player);
    private void Ended(RoundEndedEventArgs e)=>Clear();
    private void Clear()
    {
        foreach(var s in suits.Values)s.Dispose();
        suits.Clear();next.Clear();cursor=motionCursor=phase=0;batchAt=0;
        lastTick=0;frameTime=1.0/60;
    }
    public void Remove(Player p)
    {
        if(!suits.TryGetValue(p,out var s))return;
        suits.Remove(p);s.Dispose();
    }
    internal static bool Valid(Player p)=>p!=null&&!p.IsDestroyed&&p.IsReady&&p.IsAlive&&p.IsPlayer&&
        p.IsHuman&&!p.IsHost&&p.ConnectionToClient!=null&&p.Camera!=null;
    internal static bool Permitted(Player p)
    {
        var id=Role.GetValue(p)?.ToString();
        if((id=="NtfCaptain" && p.CustomInfo=="GOC · 奇术打击二组队长") ||
           (id=="NtfSpecialist" && p.CustomInfo=="GOC · 奇术打击二组"))return true;
        var perm=Host.GetType("PlayerPermissions");
        return perm!=null && typeof(Player).GetMethod("HasPermission",new[]{perm})?
            .Invoke(p,new[]{Enum.Parse(perm,"PlayersManagement")}) is true;
    }
    // Main-thread API for the role provider. Call after positioning and finishing the intro.
    public bool TryEquip(Player p,out string response)=>TryEquip(p,null,out response);
    internal bool TryEquip(Player p,int? coat,out string response,bool? coreOnly=null)
    {
        if(Instance!=this||!Valid(p)){response="需要在线且存活的人类角色。";return false;}
        double now=Time.realtimeSinceStartupAsDouble;
        if(suits.TryGetValue(p,out var old))
        {
            if(old.SameLife)
            {
                if(coreOnly.HasValue&&old.CoreOnly!=coreOnly.Value)
                {
                    if(next.TryGetValue(p,out double until)&&now<until){response="请稍后再切换模式。";return false;}
                    next[p]=now+2;
                    old.SetCoreOnly(coreOnly.Value);
                    if(coat.HasValue)old.Repaint(coat.Value);
                    response="GOC 09 已切换，"+old.Status+"。";
                    return true;
                }
                if(coat.HasValue)
                {
                    old.Repaint(coat.Value);
                    response="已选涂装 "+Plate.Coats[coat.Value]+"，分批同步中。";
                }
                else response="当前角色已申请穿戴。";
                return true;
            }
            Remove(p);
        }
        if(next.TryGetValue(p,out double wait)&&now<wait){response="请稍后再装配。";return false;}
        next[p]=now+2;
        try
        {
            var suit=new Suit(p,coat??0,phase,coreOnly??false);
            phase=(phase+1)%8;
            suits.Add(p,suit);
            response="GOC 09 正在分批装配，"+suit.Status+"。由其他玩家查看，输入 .goc09 off 卸下。";
            return true;
        }
        catch(Exception ex)
        {
            Log.Error("[GocArmor15] "+ex);
            response="挂甲失败，已撤回本次装配。"+ex.Message;
            return false;
        }
    }
    internal void Tick(double now)
    {
        if(suits.Count==0)return;
        // Adapt to sustained 20/30 Hz servers, but never repay a long stall.
        double elapsed=now-lastTick;
        lastTick=now;
        if(elapsed>0&&elapsed<.080)frameTime+=.2*(elapsed-frameTime);
        order.Clear();order.AddRange(suits.Keys);
        // Share one spawn/recolour allowance across all players. Rotate the
        // first recipient and never release a backlog in a single LateUpdate.
        bool flush=now>=batchAt;
        int remaining=flush?BatchLimit:0;
        if(flush)batchAt=now+1.0/30;
        int start=cursor%order.Count;
        for(int i=0;i<order.Count;i++)
        {
            var p=order[(start+i)%order.Count];
            if(!suits.TryGetValue(p,out var s))continue;
            try
            {
                if(!s.Update(now)){Remove(p);continue;}
                if(remaining>0)s.Flush(now,ref remaining);
            }
            catch(Exception ex){Remove(p);Log.Error("[GocArmor15] 已回收角色挂甲。"+ex.Message);}
        }
        if(flush)cursor=(start+1)%order.Count;
        // Keep a wearer's selected chains together. Give the first deferred
        // rig priority next tick, independently of the construction queue.
        int budget=MotionBudget(order.Count),first=motionCursor%order.Count;
        int deferred=-1;
        for(int i=0;i<order.Count;i++)
        {
            int index=(first+i)%order.Count;
            var p=order[index];
            if(!suits.TryGetValue(p,out var s))continue;
            try
            {
                if(!s.TryPublish(ref budget)&&deferred<0)deferred=index;
            }
            catch(Exception ex){Remove(p);Log.Error("[GocArmor15] 已回收角色挂甲。"+ex.Message);}
        }
        motionCursor=deferred>=0?deferred:(first+1)%order.Count;
        order.Clear();
    }
}

public sealed class Runner:MonoBehaviour
{
    internal GocArmor? Owner;
    private void LateUpdate()=>Owner?.Tick(Time.realtimeSinceStartupAsDouble);
}
public sealed class ArmorCommand:ICommand
{
    internal GocArmor? Owner;
    public string Command=>"goc09";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>".goc09 on|lite [blue|amber|night] / .goc09 off";
    public bool Execute(ArraySegment<string> arguments,ICommandSender sender,out string response)
    {
        response=Description;
        if(Owner==null||arguments.Count<1||arguments.Count>2||!Player.TryGet(sender,out var p)||p.IsDestroyed)return false;
        string op=arguments.Array![arguments.Offset].ToLowerInvariant();
        if(op=="off"&&arguments.Count==1){Owner.Remove(p);response="已卸下 GOC 09。";return true;}
        if(op!="on"&&op!="lite")return false;
        if(!GocArmor.Permitted(p)){response="需要奇术打击二组身份或玩家管理权限。";return false;}
        int? coat=null;
        if(arguments.Count==2)
        {
            int index=Array.IndexOf(Plate.Coats,arguments.Array[arguments.Offset+1].ToLowerInvariant());
            if(index<0)return false;
            coat=index;
        }
        return Owner.TryEquip(p,coat,out response,op=="lite");
    }
}

internal sealed class Plate
{
    internal static readonly string[] Coats;
    private static readonly Dictionary<string,Color[]> Palette=new();
    internal readonly Color[] Colors;
    static Plate()
    {
        using var stream=typeof(Plate).Assembly.GetManifestResourceStream("Goc09.coats");
        using var reader=new StreamReader(stream??throw new FileNotFoundException("Goc09.coats"));
        Coats=(reader.ReadLine()??throw new InvalidDataException("Missing coat names")).Split('|');
        while(reader.ReadLine() is string row)
        {
            var v=row.Split('|');
            if(v.Length!=Coats.Length)throw new InvalidDataException("Invalid coat table");
            Palette.Add(v[0],Array.ConvertAll(v,hex=>{
                if(hex.Length!=6||!Array.TrueForAll(hex.ToCharArray(),Uri.IsHexDigit))
                    throw new InvalidDataException("Expected one RRGGBB per part.");
                int rgb=int.Parse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                return new Color((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,1f);
            }));
        }
    }
    internal readonly string Socket,Paint,Kind;
    internal readonly Vector3 Position,Scale,TransformScale;
    internal readonly Quaternion Rotation;
    internal Plate(string line)
    {
        string[] v=line.Split('|');
        if(v.Length!=13)throw new InvalidDataException("suit.txt");
        Kind=v[12];
        if(Kind is not ("Cube" or "Cylinder" or "Capsule" or "Sphere"))
            throw new InvalidDataException("Unsupported suit part: "+Kind);
        float F(int i)=>float.Parse(v[i],CultureInfo.InvariantCulture);
        Socket=v[0];Position=new(F(1),F(2),F(3));Rotation=new(F(4),F(5),F(6),F(7));
        Scale=new(F(8),F(9),F(10));Paint=v[11];
        if(!Palette.TryGetValue(Paint,out var colors)||
            !(Scale.x>0&&Scale.y>0&&Scale.z>0))
            throw new InvalidDataException("Invalid suit material or dimensions.");
        // suit.txt gives the full height, including the caps. Both Unity
        // Cylinder and Capsule span -1..1 along local Y before scaling.
        TransformScale=Kind is "Cylinder" or "Capsule"?new Vector3(Scale.x,Scale.y*.5f,Scale.z):Scale;
        Colors=colors;
    }
    internal static Plate[] Load()
    {
        using var stream=typeof(Plate).Assembly.GetManifestResourceStream("Goc09.suit");
        using var input=new StreamReader(stream??throw new FileNotFoundException("Goc09.suit"));
        var parts=new List<Plate>();
        while(input.ReadLine() is string line)if(line.Length>0)parts.Add(new Plate(line));
        return parts.ToArray();
    }
}
