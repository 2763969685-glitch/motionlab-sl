using System;
using System.Linq;
using System.Reflection;
using CommandSystem;
using LabApi.Features.Wrappers;

namespace SkyDuel;

// LabAPI 2 exposes role, permission and effect types owned by the server.
// Resolve them from the *running* game once, not a bundled copy of the game.
internal static class Game15
{
    private static readonly Type P=typeof(Player);
    private static PropertyInfo Property(string name)=>P.GetProperty(name)??throw new MissingMemberException(P.FullName,name);
    private static readonly PropertyInfo Role=Property("Role"),Base=Property("RoleBase");
    private static readonly Assembly Host=Role.PropertyType.Assembly;
    private static Type Native(string name)=>Host.GetType(name,true)!;
    internal static readonly Type Remote=Native("CommandSystem.RemoteAdminCommandHandler");
    internal static readonly Type ConsoleHandler=Native("CommandSystem.ClientCommandHandler");
    private static readonly Type Fpc=Native("PlayerRoles.FirstPersonControl.IFpcRole");
    private static readonly object ClassD=Enum.Parse(Role.PropertyType,"ClassD");
    private static readonly MethodInfo Spawn=P.GetMethods().Single(m=>m.Name=="SetRole" && m.GetParameters().Length==3);
    private static readonly object[] SpawnArgs={ClassD,Enum.Parse(Spawn.GetParameters()[1].ParameterType,"RemoteAdmin"),
        Enum.Parse(Spawn.GetParameters()[2].ParameterType,"UseSpawnpoint")};
    private static readonly MethodInfo Has=P.GetMethod("HasPermission",new[]{Native("PlayerPermissions")})!;
    private static readonly object[] Management={Enum.Parse(Has.GetParameters()[0].ParameterType,"PlayersManagement")};
    private static readonly Type Hold=Native("CustomPlayerEffects.Ensnared");
    private static MethodInfo Effect(string name,int count)=>P.GetMethods().Single(m=>m.Name==name && m.IsGenericMethodDefinition &&
        m.GetParameters().Length==count).MakeGenericMethod(Hold);
    private static readonly MethodInfo GetHold=Effect("TryGetEffect",1), Freeze=Effect("EnableEffect",3), Release=Effect("DisableEffect",0);
    private static readonly PropertyInfo Intensity=Hold.GetProperty("Intensity")??throw new MissingMemberException(Hold.FullName,"Intensity");
    private static readonly MethodInfo Who=P.GetMethod("Get",new[]{typeof(ICommandSender)})!;
    private static readonly MethodInfo Id=P.GetMethod("Get",new[]{typeof(int)})!;
    // Bind exactly the text overload. The other overloads need the optional
    // native hint parameter types even during compile-time method resolution.
    private static readonly Action<Player,string,float> Hint=(Action<Player,string,float>)Delegate.CreateDelegate(
        typeof(Action<Player,string,float>),P.GetMethod("SendHint",new[]{typeof(string),typeof(float)})!);
    internal static void Hud(this Player p,string text,float duration)=>Hint(p,text,duration);
    internal static void Validate()
    {
        if(Host.GetName().Name!="Northwood.SCPSL" || typeof(Player).Assembly.GetName().Version.Major!=2 || Who==null || Id==null)
            throw new NotSupportedException("SkyDuel 15 requires the SL 15 server with LabAPI 2.");
    }
    internal static bool Manager(Player pilot)=>Has.Invoke(pilot,Management) is true;
    internal static bool Sender(ICommandSender sender,out Player? p)=>(p=Who.Invoke(null,new object[]{sender}) as Player)!=null;
    internal static bool ById(int id,out Player? p)=>(p=Id.Invoke(null,new object[]{id}) as Player)!=null;
    internal static bool FirstPerson(Player p)=>Fpc.IsInstanceOfType(Base.GetValue(p));
    internal static bool HumanRig(Player p)=>ClassD.Equals(Role.GetValue(p));
    internal static void AssignRig(Player p)=>Spawn.Invoke(p,SpawnArgs);
    internal static bool Busy(Player p)
    {
        var args=new object?[]{null};
        return GetHold.Invoke(p,args) is true && args[0]!=null && Convert.ToInt32(Intensity.GetValue(args[0]))>0;
    }
    // Some beta hosts may omit NightVision. Resolve separately from mandatory effects
    // so an absent or incompatible effect never prevents the plugin from loading.
    private static class Ambient
    {
        private static readonly Type? Night=Host.GetType("CustomPlayerEffects.NightVision",false);
        private static MethodInfo? Bind(MethodInfo method)=>Night==null?null:method.GetGenericMethodDefinition().MakeGenericMethod(Night);
        internal static readonly MethodInfo? Read=Bind(GetHold),Enable=Bind(Freeze),Disable=Bind(Release);
        internal static readonly PropertyInfo? Power=Night?.GetProperty("Intensity");
    }
    internal static bool TryAmbient(Player p,byte expected,byte power)
    {
        try
        {
            if(Ambient.Read==null || Ambient.Power==null || Ambient.Enable==null || Ambient.Disable==null) return false;
            var args=new object?[]{null};
            if(Ambient.Read.Invoke(p,args) is not true || args[0]==null ||
                Convert.ToInt32(Ambient.Power.GetValue(args[0]))!=expected) return false;
            if(power==0) Ambient.Disable.Invoke(p,null);
            else Ambient.Enable.Invoke(p,new object[]{power,110f,false});
            return true;
        }
        catch(Exception) { return false; } // Keep the local sky lights working on incompatible hosts.
    }
    internal static void Restrict(Player p,bool on)
    {
        if(on) Freeze.Invoke(p,new object[]{(byte)1,110f,false});
        else Release.Invoke(p,null);
    }
}
