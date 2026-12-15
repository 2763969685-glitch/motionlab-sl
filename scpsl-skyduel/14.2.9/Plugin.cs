using System;
using System.Linq;
using CommandSystem;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using RemoteAdmin;
using UnityEngine;
using UserSettings.ServerSpecific;
using Log=LabApi.Features.Console.Logger;

[assembly:System.Reflection.AssemblyVersion("2.4.0.0")]
namespace SkyDuel;

public sealed partial class DuelPlugin : Plugin<FlightConfig>
{
    public override string Name=>"SkyDuel";
    public override string Author=>"Freebird / Sigma-9";
    public override string Description=>"GOC 1781 vs Sigma-9 | Arcade air duel for one or two pilots.";
    public override Version Version=>new(2,4,0);
    public override Version RequiredApiVersion { get; }=new(LabApiProperties.CompiledVersion);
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
            if(pilot==null || pilot.IsDestroyed || !pilot.HasPermission(PlayerPermissions.PlayersManagement))
                return "请使用有玩家管理权限的角色。";
            return null;
        }
        return owner.intro.Prepare(pilot,Available,()=>
            owner.Begin(pilot,0,null,out var result)?null:result,out message);
    }
    private Player? host,guest;
    private int side;
    private float expiry;
    private SSKeybindSetting? boost,curve,pulse,view,leave,light;
    private SSKeybindSetting[] registered=Array.Empty<SSKeybindSetting>();

    public override void Enable()
    {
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
        PlayerEvents.MovementStateChanged+=Movement;
        try { RegisterKeys(); }
        catch(Exception ex) { Log.Error("[SkyDuel] Key registration: "+ex.Message+" Use .skyduel boost / turn."); }
        Log.Info($"[SkyDuel] Ready | arcade={Arcade} | daylight=2 | hud=2.4 | skyduel solo [goc|s9]  /  skyduel invite <id> [goc|s9]");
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
        PlayerEvents.MovementStateChanged-=Movement;
        Stop(); ResetArcade();
        if(runner!=null) UnityEngine.Object.Destroy(runner);
        runner=null;
        ServerSpecificSettingsSync.ServerOnSettingValueReceived-=Key;
        try
        {
            var existing=ServerSpecificSettingsSync.DefinedSettings;
            if(existing!=null && registered.Length>0)
            {
                ServerSpecificSettingsSync.DefinedSettings=existing.Where(s=>!registered.Any(k=>ReferenceEquals(k,s))).ToArray();
                ServerSpecificSettingsSync.SendToAll();
            }
        }
        catch(Exception ex) { Log.Error("[SkyDuel] Key cleanup: "+ex.Message); }
        boost=curve=pulse=view=leave=light=null; registered=Array.Empty<SSKeybindSetting>();
    }
    private void RegisterKeys()
    {
        var existing=ServerSpecificSettingsSync.DefinedSettings??Array.Empty<ServerSpecificSettingBase>();
        int id=17810;
        while(existing.Any(s=>s.SettingId>=id && s.SettingId<id+6)) id+=6;
        boost=new SSKeybindSetting(id,"SkyDuel · 翻滚 / 自由之鸟",KeyCode.J,true,false,"冲刺并短暂闪避，机库选自由之鸟");
        curve=new SSKeybindSetting(id+1,"SkyDuel · 盘旋 / 女武神",KeyCode.K,true,false,"减速盘旋，机库选女武神");
        pulse=new SSKeybindSetting(id+2,"SkyDuel · 释放脉冲",KeyCode.Mouse0,true,false,"按住至充满，或变绿时按下");
        view=new SSKeybindSetting(id+3,"SkyDuel · 切换视角 / 双人",KeyCode.V,true,false,"座舱和跟拍切换，机库邀请或接受");
        leave=new SSKeybindSetting(id+4,"SkyDuel · 离开",KeyCode.Backspace,true,false,"离开对局或取消邀请");
        light=new SSKeybindSetting(id+5,"SkyDuel · 亮度 / 难度",KeyCode.L,true,false,"机库切换电脑难度，对局中调节亮度");
        registered=new[]{boost,curve,pulse,view,leave,light};
        ServerSpecificSettingsSync.DefinedSettings=existing.Concat(registered).ToArray();
        keys=new PilotKeys(id);
        ServerSpecificSettingsSync.ServerOnSettingValueReceived+=Key;
        ServerSpecificSettingsSync.SendToAll();
    }
    private void Key(ReferenceHub hub,ServerSpecificSettingBase setting)
    {
        if(!(setting is SSKeybindSetting k) || registered.Length==0) return;
        int index=k.SettingId-registered[0].SettingId;
        if((uint)index>=registered.Length) return;
        var p=Player.Get(hub);
        if(p!=null) PressKey(p,index,k.SyncIsPressed);
    }
    private static bool IsSneaking(PlayerMovementStateChangedEventArgs e)
        =>e.NewState==PlayerRoles.FirstPersonControl.PlayerMovementState.Sneaking;
    private static void InputHint(Player p,string text)=>p.SendHint(text,2);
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
        nextRetry=Time.realtimeSinceStartup+.5f;
        s?.Close(reason,gone);
    }
    private void Stop()=>End("空中对抗已结束。");
    internal void Step()
    {
        try
        {
            var now=Time.realtimeSinceStartup;
            if(guest!=null && now>=expiry) CancelInvite("邀请已过期。");
            StartPending();
            StepArcade(now);
            if(active!=null && !active.Tick())
            {
                Log.Info("[SkyDuel] "+active.Details+" | "+active.Inputs);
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
            active.BindHud(keys.Flight);
            if(other==null)
            {
                var record=Book(p);
                active.SetRival(record,record.Runs%6);
            }
            active.Begin();
            if(brightness.TryGetValue(p,out int level)) active.SetLight(p,level);
            if(other!=null && brightness.TryGetValue(other,out int second)) active.SetLight(other,second);
            result="鼠标转向。跟住光框，按住左键直到充满，J 翻滚，K 盘旋，V 切视角，L 调亮度，退格退出。";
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
        string op=args.Count==0?"status":args.At(0).ToLowerInvariant();
        if(!(sender is CommandSender cs) || !cs.CheckPermission(PlayerPermissions.PlayersManagement))
        { result="需要玩家管理权限。"; return false; }
        if(op=="status")
        {
            result=active?.Details??(guest!=null?$"等待 {guest.PlayerId} 接受邀请。":"就绪。skyduel solo [goc|s9] 或 skyduel invite <玩家ID> [goc|s9]");
            return true;
        }
        if(op=="stop") { Stop(); result="已停止对局或取消邀请。"; return true; }
        if(active!=null || guest!=null) { result="已有对局或待接受的邀请。"; return false; }
        if(!Player.TryGet(sender,out Player? p) || p==null) { result="请在游戏内的 RA 控制台运行。"; return false; }
        int pos=op=="solo"?1:2;
        string team=args.Count>pos?args.At(pos).ToLowerInvariant():"goc";
        if(args.Count>pos+1 || args.Count<pos || (op!="solo" && op!="invite") || (team!="goc" && team!="s9"))
        { result=AdminCommand.Help; return false; }
        int who=team=="goc"?0:1;
        if(op=="solo") return Begin(p,who,null,out result);
        if(!int.TryParse(args.At(1),out int id) || !Player.TryGet(id,out Player? other) || other==null || p==other)
        { result="请输入另一位在线玩家的数字 ID。"; return false; }
        return Invite(p,other,who,out result);
    }
    internal bool Client(Player p,string verb,out string result,int team=0)
    {
        if(verb=="keys") return KeyStatus(p,out result);
        if(verb=="retry") return Retry(p,out result);
        if(verb=="level") return ChooseLevel(p,team,out result);
        if(verb=="easy") return Easy(p,team,out result);
        if(verb=="manual")
        {
            bool ok=active?.Assist(p,false)==true;
            result=ok?"已切回手动。":"请先进入自己的单人对局。";
            return ok;
        }
        if(verb=="solo" || verb=="vs") return ArcadeAction(p,verb,team,out result);
        if(verb=="join")
        {
            if(host==null || p!=guest || Time.realtimeSinceStartup>=expiry)
            { result="没有有效邀请。"; return false; }
            var invitedBy=host;
            if(!Arcade && !invitedBy.HasPermission(PlayerPermissions.PlayersManagement))
            { CancelInvite("邀请权限已变更。"); result="邀请已取消。"; return false; }
            return Begin(invitedBy,side,p,out result);
        }
        if(verb=="leave" && (Playing(p) || p==guest || p==host))
        { Stop(); result="已退出。"; return true; }
        if(verb=="hud")
        {
            if(active!=null) return active.ToggleHud(p,out result);
            result="请先进入一局空战。"; return false;
        }
        if(verb=="view" && active!=null && Playing(p))
        {
            bool changed=active.SwitchView(p);
            result=changed?"视角已切换。":"请稍等再切换。"; return changed;
        }
        if((verb=="boost" || verb=="turn" || verb=="pulse") && active!=null && Playing(p))
        {
            return active.Command(p,verb=="boost"?Move.Burst:verb=="turn"?Move.Curve:Move.Pulse,out result);
        }
        result=Playing(p)?active!.Details:((Arcade?"空战服 .skyduel solo [goc|s9] / vs [goc|s9]  ":"")+".skyduel join / leave / boost / turn / pulse / view / hud / light [1-3] / easy / manual / keys / retry / level [1-3]");
        return verb=="status";
    }
}

public sealed class DuelDriver : MonoBehaviour
{
    private void Update()=>DuelPlugin.Live?.Step();
}

[CommandHandler(typeof(RemoteAdminCommandHandler))]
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

[CommandHandler(typeof(ClientCommandHandler))]
public sealed class ClientCommand : ICommand
{
    public string Command=>"skyduel";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>".skyduel solo [goc|s9] | vs [goc|s9] | join | leave | boost | turn | pulse | view | hud | light [1-3] | easy [goc|s9] | manual | keys | retry | level [1-3] | status";
    public bool Execute(ArraySegment<string> arguments,ICommandSender sender,out string response)
    {
        var plugin=DuelPlugin.Live;
        if(plugin==null || !Player.TryGet(sender,out Player? p) || p==null)
        { response="无法定位玩家或插件未启用。"; return false; }
        string verb=arguments.Count==0?"status":arguments.At(0).ToLowerInvariant();
        if(verb=="level")
        {
            if(arguments.Count!=2 || !int.TryParse(arguments.Array![arguments.Offset+1],out int selection) || selection<1 || selection>3)
            { response=".skyduel level 1 练习、2 标准、3 王牌"; return false; }
            return plugin.Client(p,verb,out response,selection-1);
        }
        if(verb=="light")
        {
            if(arguments.Count!=2 || !int.TryParse(arguments.Array![arguments.Offset+1],out int level) || level<1 || level>3)
            { response="请输入 .skyduel light 1、2 或 3。"; return false; }
            return plugin.SetBrightness(p,level,out response);
        }
        string team=arguments.Count>1?arguments.At(1).ToLowerInvariant():"goc";
        if(arguments.Count>2 || (team!="goc" && team!="s9") || (arguments.Count==2 && verb!="solo" && verb!="vs" && verb!="easy"))
        { response=Description; return false; }
        return plugin.Client(p,verb,out response,team=="s9"?1:0);
    }
}

