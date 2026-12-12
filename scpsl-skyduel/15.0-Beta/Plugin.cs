using System;
using System.Linq;
using CommandSystem;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using LabApi.Loader;
using UnityEngine;

using Log=LabApi.Features.Console.Logger;

[assembly:System.Reflection.AssemblyVersion("2.0.15.0")]
namespace SkyDuel;

public sealed partial class DuelPlugin : Plugin<FlightConfig>
{
    public override string Name=>"SkyDuel";
    public override string Author=>"Freebird / Sigma-9";
    public override string Description=>"GOC 1781 vs Sigma-9 | Arcade air duel for one or two pilots.";
    public override Version Version=>new(2,0,15);
    public override Version RequiredApiVersion { get; }=new(2,0,0);
    internal static DuelPlugin? Live { get; private set; }
    private GameObject? runner;
    private Session? active;
    private readonly IntroGate intro=new();
    // Optional handshake with FreebirdFlight. No hard dependency or command replay.
    public static Func<string?>? PrepareFreebird(Player pilot,out string message)
    {
        var owner=Live;
        if(owner==null) { message="SkyDuel 未启用。"; return null; }
        string? Available()
        {
            if(Live!=owner) return "SkyDuel 已停止。";
            if(owner.active!=null || owner.guest!=null || owner.host!=null) return "已有对局或待接受的邀请。";
            if(pilot==null || pilot.IsDestroyed || !Game15.Manager(pilot))
                return "请使用有玩家管理权限的角色。";
            return null;
        }
        return owner.intro.Prepare(pilot,Available,()=>
            owner.Begin(pilot,0,null,out var result)?null:result,out message);
    }
    private Player? host,guest;
    private int side;
    private float expiry;
    private ICommand? adminCommand,clientCommand;
    public override void Enable()
    {
        Game15.Validate();
        InstallCommands();
        runner=new GameObject("SkyDuel.Driver");
        UnityEngine.Object.DontDestroyOnLoad(runner);
        runner.AddComponent<DuelDriver>();
        Live=this;
        ServerEvents.WaitingForPlayers+=MapReady;
        ServerEvents.RoundRestarted+=NewRound;
        ServerEvents.RoundEnded+=RoundEnd;
        ServerEvents.Shutdown+=Stop;
        PlayerEvents.Left+=Left;
        PlayerEvents.ChangingRole+=Change;
        PlayerEvents.Death+=Death;
        PlayerEvents.ChangingItem+=Hands;
        PlayerEvents.DroppingItem+=Drop;
        PlayerEvents.TogglingNoclip+=Noclip;
        try { RegisterKeys(); }
        catch(Exception ex) { Log.Error("[SkyDuel] Key registration: "+ex.Message+" Use .skyduel boost / turn."); }
        Log.Info($"[SkyDuel] Ready | arcade={Arcade} | skyduel solo [goc|s9]  /  skyduel invite <id> [goc|s9]");
    }
    public override void Disable()
    {
        Live=null;
        ServerEvents.WaitingForPlayers-=MapReady;
        ServerEvents.RoundRestarted-=NewRound;
        ServerEvents.RoundEnded-=RoundEnd;
        ServerEvents.Shutdown-=Stop;
        PlayerEvents.Left-=Left;
        PlayerEvents.ChangingRole-=Change;
        PlayerEvents.Death-=Death;
        PlayerEvents.ChangingItem-=Hands;
        PlayerEvents.DroppingItem-=Drop;
        PlayerEvents.TogglingNoclip-=Noclip;
        Stop(); ResetArcade();
        if(runner!=null) UnityEngine.Object.Destroy(runner);
        runner=null;
        RemoveKeys();
        RemoveCommands();
    }
    private void InstallCommands()
    {
        try
        {
            if(!CommandLoader.TryRegisterCommand(typeof(AdminCommand),Game15.Remote,out adminCommand,Name) ||
               !CommandLoader.TryRegisterCommand(typeof(ClientCommand),Game15.ConsoleHandler,out clientCommand,Name))
                throw new InvalidOperationException("SkyDuel command registration failed.");
        }
        catch { RemoveCommands(); throw; }
    }
    private void RemoveCommands()
    {
        if(adminCommand!=null) CommandLoader.UnregisterCommand(adminCommand);
        if(clientCommand!=null) CommandLoader.UnregisterCommand(clientCommand);
        adminCommand=clientCommand=null;
    }
    private void PressKey(Player p,int id)
    {
        if(p==null || p.IsDestroyed) return;
        try
        {
            if(id==4) { Client(p,"leave",out _); return; }
            if(Playing(p))
            {
                if(id==3) active!.SwitchView(p);
                else if(id==2) active!.Activate(p,Move.Pulse);
                else if(id==0 || id==1)
                    active!.Activate(p,id==0?Move.Burst:Move.Curve);
                return;
            }
            if(active!=null) return;
            if(p==guest && id==3)
            {
                if(!Client(p,"join",out var text)) p.Hud(text,2);
                return;
            }
            if(!Available(p) || guest!=null || id==2) return;
            if(!ArcadeAction(p,id==3?"vs":"solo",id==1?1:0,out var response))
                p.Hud(response,2);
        }
        catch(Exception ex) { Log.Error("[SkyDuel] Input: "+ex); if(Playing(p)) Stop(); }
    }
    private bool Playing(Player p)=>active!=null && active.Index(p)>=0;
    private void Hands(PlayerChangingItemEventArgs e) { if(Playing(e.Player)) e.IsAllowed=false; }
    private void Drop(PlayerDroppingItemEventArgs e) { if(Playing(e.Player)) e.IsAllowed=false; }
    private void Noclip(PlayerTogglingNoclipEventArgs e) { if(Playing(e.Player)) e.IsAllowed=false; }
    private void RoundEnd(RoundEndedEventArgs _) => Stop();
    private void Left(PlayerLeftEventArgs e)=>Gone(e.Player,true);
    private void Change(PlayerChangingRoleEventArgs e)=>Gone(e.Player,false);
    private void Death(PlayerDeathEventArgs e)=>Gone(e.Player,false);
    private void Gone(Player p,bool disconnect)
    {
        if(disconnect) Departed(p);
        if(Playing(p) || p==host || p==guest)
            End("飞行员离场，对局结束。",disconnect?p:null);
    }
    private void ClearInvite() { host=guest=null; expiry=0; }
    private void End(string reason,Player? gone=null)
    {
        intro.Cancel();
        var s=active; active=null;
        if(guest!=null)
        {
            if(gone==null) CancelInvite("邀请已取消。"); else ClearInvite();
        }
        nextMenu=Time.realtimeSinceStartup+4.9f;
        s?.Close(reason,gone);
    }
    private void Stop()=>End("空中对抗已结束。");
    internal void Step()
    {
        try
        {
            var now=Time.realtimeSinceStartup;
            if(guest!=null && now>=expiry) CancelInvite("邀请已过期。");
            StepArcade(now);
            if(active!=null && !active.Tick())
            {
                Log.Info("[SkyDuel] "+active.Details);
                End("本次对抗已中止。");
            }
        }
        catch(Exception ex) { Log.Error("[SkyDuel] Step: "+ex); Stop(); }
    }
    private bool Begin(Player p,int s,Player? other,out string result)
    {
        string? reason=Seat.Reason(p);
        if(reason==null && other!=null) reason=Seat.Reason(other);
        if(reason!=null) { result=reason; return false; }
        intro.Cancel();
        ClearInvite();
        try
        {
            active=new Session(p,s,other);
            active.Begin();
            result="鼠标转向。方框变绿时按左键释放脉冲，J 翻滚，K 盘旋，V 切视角，退格退出。";
            return true;
        }
        catch(Exception ex)
        {
            Log.Error("[SkyDuel] Launch: "+ex); Stop();
            result="场景初始化失败，已尝试恢复两席。"; return false;
        }
    }
    internal bool Admin(ArraySegment<string> args,ICommandSender sender,out string result)
    {
        string op=args.Count==0?"status":args.Array![args.Offset].ToLowerInvariant();
        if(!Game15.Sender(sender,out var senderPlayer) || senderPlayer==null || !Game15.Manager(senderPlayer))
        { result="需要玩家管理权限。"; return false; }
        if(op=="status")
        {
            result=active?.Details??(guest!=null?$"等待 {guest.PlayerId} 接受邀请。":"就绪。skyduel solo [goc|s9] 或 skyduel invite <玩家ID> [goc|s9]");
            return true;
        }
        if(op=="stop") { Stop(); result="已停止对局或取消邀请。"; return true; }
        if(active!=null || guest!=null) { result="已有对局或待接受的邀请。"; return false; }
        if(!Game15.Sender(sender,out Player? p) || p==null) { result="请在游戏内的 RA 控制台运行。"; return false; }
        int pos=op=="solo"?1:2;
        string team=args.Count>pos?args.Array![args.Offset+pos].ToLowerInvariant():"goc";
        if(args.Count>pos+1 || args.Count<pos || (op!="solo" && op!="invite") || (team!="goc" && team!="s9"))
        { result=AdminCommand.Help; return false; }
        int who=team=="goc"?0:1;
        if(op=="solo") return Begin(p,who,null,out result);
        if(!int.TryParse(args.Array![args.Offset+1],out int id) || !Game15.ById(id,out Player? other) || other==null || p==other)
        { result="请输入另一位在线玩家的数字 ID。"; return false; }
        return Invite(p,other,who,out result);
    }
    internal bool Client(Player p,string verb,out string result,int team=0)
    {
        if(verb=="solo" || verb=="vs") return ArcadeAction(p,verb,team,out result);
        if(verb=="join")
        {
            if(host==null || p!=guest || Time.realtimeSinceStartup>=expiry)
            { result="没有有效邀请。"; return false; }
            var invitedBy=host;
            if(!Arcade && !Game15.Manager(invitedBy))
            { CancelInvite("邀请权限已变更。"); result="邀请已取消。"; return false; }
            return Begin(invitedBy,side,p,out result);
        }
        if(verb=="leave" && (Playing(p) || p==guest || p==host))
        { Stop(); result="已退出。"; return true; }
        if(verb=="view" && active!=null && Playing(p))
        {
            bool changed=active.SwitchView(p);
            result=changed?"视角已切换。":"请稍等再切换。"; return changed;
        }
        if((verb=="boost" || verb=="turn" || verb=="pulse") && active!=null && Playing(p))
        {
            bool ok=active.Activate(p,verb=="boost"?Move.Burst:verb=="turn"?Move.Curve:Move.Pulse);
            result=ok?"已启动。":"准备或恢复中。"; return ok;
        }
        result=Playing(p)?active!.Details:((Arcade?"空战服 .skyduel solo [goc|s9] / vs [goc|s9]  ":"")+".skyduel join / leave / boost / turn / pulse / view");
        return verb=="status";
    }
}

public sealed class DuelDriver : MonoBehaviour
{
    private void Update()=>DuelPlugin.Live?.Step();
}


public sealed class AdminCommand : ICommand
{
    internal const string Help="skyduel solo [goc|s9] | invite <id> [goc|s9] | stop | status";
    public string Command=>"skyduel";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>Help;
    public bool Execute(ArraySegment<string> arguments,ICommandSender sender,out string response)
    {
        var plugin=DuelPlugin.Live;
        if(plugin==null) { response="SkyDuel 未启用。"; return false; }
        return plugin.Admin(arguments,sender,out response);
    }
}


public sealed class ClientCommand : ICommand
{
    public string Command=>"skyduel";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>".skyduel solo [goc|s9] | vs [goc|s9] | join | leave | boost | turn | pulse | view | status";
    public bool Execute(ArraySegment<string> arguments,ICommandSender sender,out string response)
    {
        var plugin=DuelPlugin.Live;
        if(plugin==null || !Game15.Sender(sender,out Player? p) || p==null)
        { response="无法定位玩家或插件未启用。"; return false; }
        string verb=arguments.Count==0?"status":arguments.Array![arguments.Offset].ToLowerInvariant();
        string team=arguments.Count>1?arguments.Array![arguments.Offset+1].ToLowerInvariant():"goc";
        if(arguments.Count>2 || (team!="goc" && team!="s9") || (arguments.Count==2 && verb!="solo" && verb!="vs"))
        { response=Description; return false; }
        return plugin.Client(p,verb,out response,team=="s9"?1:0);
    }
}

