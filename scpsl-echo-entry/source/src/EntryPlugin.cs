using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using PlayerRoles;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

namespace EchoEntry;

public sealed class EntryPlugin : Plugin<Config>
{
    public override string Name => "EchoEntry";
    public override string Description => "回响 07 · 九尾狐第一人称三维入场";
    public override string Author => "EchoEntry";
    public override Version Version => new(3,0,1);
    public override Version RequiredApiVersion => new(1,1,7);
    internal static EntryPlugin? Instance {get;private set;}

    private sealed class Viewer
    {
        internal readonly Player Player;
        internal readonly int Life;
        internal readonly RoleTypeId Role;
        internal Seat? Seat;
        internal bool Entered;
        internal Viewer(Player p) { Player=p; Life=p.LifeId; Role=p.Role; }
    }
    private readonly List<Viewer> viewers = new();
    private readonly Dictionary<Player, int> seen = new();
    private readonly HashSet<Player> optedOut = new();
    private readonly EntrySound score = new();
    private Stage? stage;
    private bool enabled, audio, playing, ending;
    private float requested, readyAt, start, lastCheck;
    private int previousFrame;
    private CoroutineHandle loop;

    public override void Enable()
    {
        if(enabled)return;
        if(Instance!=null){ Log.Warn("[EchoEntry] 已有运行中的实例，跳过重复加载。"); return; }
        enabled=true;
        Instance=this;
        try
        {
            PlayerEvents.ChangingRole+=BeforeChange;
            PlayerEvents.ChangedRole+=AfterChange;
            PlayerEvents.Dying+=BeforeDeath;
            PlayerEvents.Death+=AfterDeath;
            PlayerEvents.Left+=Leave;
            PlayerEvents.ChangingItem+=Hands;
            PlayerEvents.DroppingItem+=Drop;
            PlayerEvents.DroppingAmmo+=DropAmmo;
            PlayerEvents.ThrowingItem+=Throw;
            PlayerEvents.UsingItem+=Use;
            PlayerEvents.TogglingNoclip+=Fly;
            ServerEvents.RoundStarting+=BeforeRound;
            ServerEvents.RoundEnded+=AfterRound;
            ServerEvents.RoundRestarted+=ResetRound;
            ServerEvents.WaitingForPlayers+=ResetRound;
            ServerEvents.Shutdown+=ResetRound;
            WarheadEvents.Detonating+=Evacuate;
            if(Config.SoundEnabled)
            {
                try { score.Enable(); audio=true; }
                catch(Exception e) { Log.Warn("[EchoEntry] 配乐初始化失败，画面仍可用。"+e.Message); }
            }
            loop=Timing.RunCoroutine(Watch(),Segment.Update);
            Log.Info("[EchoEntry] 回响 3D 3.0.1 已启用。管理员 .echoentry 预览，.echoentry stop 跳过。");
        }
        catch { Disable(); throw; }
    }

    public override void Disable()
    {
        if(!enabled)return;
        enabled=false;
        Instance=null;
        PlayerEvents.ChangingRole-=BeforeChange;
        PlayerEvents.ChangedRole-=AfterChange;
        PlayerEvents.Dying-=BeforeDeath;
        PlayerEvents.Death-=AfterDeath;
        PlayerEvents.Left-=Leave;
        PlayerEvents.ChangingItem-=Hands;
        PlayerEvents.DroppingItem-=Drop;
        PlayerEvents.DroppingAmmo-=DropAmmo;
        PlayerEvents.ThrowingItem-=Throw;
        PlayerEvents.UsingItem-=Use;
        PlayerEvents.TogglingNoclip-=Fly;
        ServerEvents.RoundStarting-=BeforeRound;
        ServerEvents.RoundEnded-=AfterRound;
        ServerEvents.RoundRestarted-=ResetRound;
        ServerEvents.WaitingForPlayers-=ResetRound;
        ServerEvents.Shutdown-=ResetRound;
        WarheadEvents.Detonating-=Evacuate;
        Safe(()=>Timing.KillCoroutines(loop));
        ResetRound();
        optedOut.Clear();
        Safe(score.Disable);
        audio=false;
    }

    private void BeforeRound(RoundStartingEventArgs _) => ResetRound();
    private void AfterRound(RoundEndedEventArgs _) => ResetRound();
    private void ResetRound() { Reset(); seen.Clear(); }
    private void Evacuate(WarheadDetonatingEventArgs _) => Reset();
    private void BeforeChange(PlayerChangingRoleEventArgs e) => Stop(e.Player);
    private void BeforeDeath(PlayerDyingEventArgs e) => Stop(e.Player);
    private void AfterDeath(PlayerDeathEventArgs e) => Stop(e.Player);
    private void Leave(PlayerLeftEventArgs e) { optedOut.Remove(e.Player); seen.Remove(e.Player); Stop(e.Player,true); }

    private void AfterChange(PlayerChangedRoleEventArgs e)
    {
        Stop(e.Player);
        if(!Config.AutoPlay || e.ChangeReason is not (RoleChangeReason.Respawn or RoleChangeReason.RespawnMiniwave))return;
        if(e.NewRole.RoleTypeId is RoleTypeId.NtfCaptain or RoleTypeId.NtfPrivate or RoleTypeId.NtfSergeant or RoleTypeId.NtfSpecialist)
        {
            if(seen.TryGetValue(e.Player,out int life) && life==e.Player.LifeId)return;
            seen[e.Player]=e.Player.LifeId;
            Queue(e.Player,true,out _);
        }
    }
    private Viewer? Find(Player p)
    {
        foreach(var v in viewers)if(v.Player==p)return v;
        return null;
    }
    private bool Seated(Player p) => playing && Find(p)?.Entered==true;
    private void Hands(PlayerChangingItemEventArgs e) { if(e.NewItem!=null && Seated(e.Player))e.IsAllowed=false; }
    private void Drop(PlayerDroppingItemEventArgs e) { if(Seated(e.Player))e.IsAllowed=false; }
    private void DropAmmo(PlayerDroppingAmmoEventArgs e) { if(Seated(e.Player))e.IsAllowed=false; }
    private void Throw(PlayerThrowingItemEventArgs e) { if(Seated(e.Player))e.IsAllowed=false; }
    private void Use(PlayerUsingItemEventArgs e) { if(Seated(e.Player))e.IsAllowed=false; }
    private void Fly(PlayerTogglingNoclipEventArgs e) { if(Seated(e.Player))e.IsAllowed=false; }

    internal bool Preference(Player p,bool optIn,out string response)
    {
        if(optIn)optedOut.Remove(p);
        else { optedOut.Add(p); Stop(p); }
        response=optIn?"已允许本次连接的 3D 入场。":"已退出并关闭本次连接的 3D 入场。";
        return true;
    }
    internal bool Skip(Player p,out string response)
    {
        bool stopped=Stop(p);
        response=stopped?"已跳过本次 3D 入场。":"当前没有待播放或播放中的入场。";
        return stopped;
    }
    internal bool Play(Player p,out string response) => Queue(p,false,out response);
    internal string Status => stage==null?"摄影棚空闲。":
        $"摄影棚{(playing?"播放中":"装配中")}，共 {viewers.Count} 人，{stage.Count} 个网络物件。";

    private bool Queue(Player p,bool automatic,out string message)
    {
        if(ending || !Round.IsRoundInProgress) { message="请在回合开始后使用。"; return false; }
        if(optedOut.Contains(p)) { message="玩家已关闭入场，输入 .echoentry on 恢复。"; return false; }
        if(Find(p)!=null){message="已加入本次播放。用 .echoentry stop 跳过。";return false;}
        if(playing) { message="本次放映已经开始，请等本次结束。"; return false; }
        if(p==null || p.IsDestroyed || p.Connection==null || p.IsHost || !p.IsPlayer || !p.IsReady)
        { message="需要已连接的真人玩家。";return false; }
        // Newly assigned FPC roles can still be initializing on the role event.
        if(!automatic && Seat.Reason(p) is string reason){ message=reason;return false; }
        if(stage==null)
        {
            stage=new Stage();
            requested=lastCheck=Time.realtimeSinceStartup;
            readyAt=-1;
        }
        viewers.Add(new Viewer(p));
        message="三维场景正在装配，关闭控制台后观看。输入 .echoentry stop 可随时返回。";
        return true;
    }

    private static void Safe(Action action)
    {
        try { action(); }
        catch(Exception e) { Log.Warn("[EchoEntry] 清理异常。"+e.Message); }
    }
    private bool Stop(Player p,bool disconnected=false)
    {
        var viewer=Find(p);
        if(viewer==null)return false;
        // Remove first. Closing a seat may trigger another item or role callback.
        viewers.Remove(viewer);
        if(audio)Safe(()=>score.Stop(p));
        if(viewer.Seat!=null)Safe(()=>viewer.Seat.Close(disconnected));
        if(viewers.Count==0 && !ending)Reset();
        return true;
    }
    private void Reset()
    {
        if(ending)return;
        ending=true;
        try
        {
            while(viewers.Count>0)Stop(viewers[viewers.Count-1].Player);
            var old=stage;
            stage=null; playing=false;
            if(old!=null)Safe(old.Dispose);
            if(audio)Safe(score.Clear);
        }
        finally { ending=false; }
    }

    private void StartShow(float now)
    {
        playing=true;
        foreach(var v in viewers.ToArray())
        {
            if(!viewers.Contains(v))continue;
            var p=v.Player;
            try
            {
                if(p.IsDestroyed || p.LifeId!=v.Life || p.Role!=v.Role){Stop(p);continue;}
                // Snapshot after the actual spawn has settled, with no countdown-time movement override.
                v.Seat=new Seat(p);
                v.Seat.Enter(Stage.Eye);
                v.Entered=true;
            }
            catch(Exception e)
            {
                Log.Warn("[EchoEntry] 跳过一个无法入场的席位。"+e.Message);
                Stop(p);
            }
        }
        if(stage==null)return;
        start=now+.37f;
        previousFrame=-1;
    }

    private void Step(float now)
    {
        var set=stage;
        if(set==null)return;
        if(!Round.IsRoundInProgress || now-lastCheck>2 || now<lastCheck){ Reset(); return; }
        lastCheck=now;
        if(!playing)
        {
            int perFrame=Math.Max(6,Math.Min(32,Config.BuildPerFrame));
            float buildBudget=Math.Max(7f, (600f/perFrame)/12f + 2.5f);
            if(now-requested>buildBudget) { Log.Warn("[EchoEntry] 装配超时，已取消入场。");Reset();return; }
            if(!set.Ready)
            {
                set.Build(perFrame);
                return;
            }
            if(readyAt<0)readyAt=Math.Max(requested+.85f,now+.35f);
            if(now>=readyAt)StartShow(now);
            return;
        }
        float t=now-start;
        if(t>=Sequence.Duration){Reset();return;}
        int frame=(int)(t*Math.Max(15,Math.Min(30,Config.SceneFps)));
        if(t<0 || frame==previousFrame)return;
        bool first=previousFrame<0;
        previousFrame=frame;
        for(int i=viewers.Count-1;i>=0;i--)
        {
            if(i>=viewers.Count)continue;
            var v=viewers[i];
            try
            {
                if(v.Seat==null || !v.Seat.Hold()){Stop(v.Player);continue;}
                if(first && audio && Config.SoundEnabled)
                {
                    try { score.Play(v.Player, start); }
                    catch(Exception ex) { Log.Warn("[EchoEntry] 继续无声播放。"+ex.Message); }
                }
            }
            catch(Exception ex) { Log.Warn("[EchoEntry] 座位中止。"+ex.Message);Stop(v.Player); }
        }
        if(stage==set)set.Animate(t,Config.LightPulse);
    }

    private IEnumerator<float> Watch()
    {
        while(true)
        {
            yield return Timing.WaitForOneFrame;
            if(stage==null)continue;
            try { Step(Time.realtimeSinceStartup); }
            catch(Exception e) { Log.Warn("[EchoEntry] 演出已退出。"+e);Reset(); }
        }
    }
}
