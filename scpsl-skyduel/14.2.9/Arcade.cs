using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using PlayerRoles;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

namespace SkyDuel;

public sealed class FlightConfig
{
    // Explicit opt-in for a dedicated arcade. Never change a normal round on a shared server.
    public bool ArcadeServer { get; set; } = false;
}

public sealed partial class DuelPlugin
{
    private bool Arcade=>Config?.ArcadeServer==true;
    private bool ownsRound, priorLock, priorKeep, mapReady;
    private void MapReady()=>mapReady=true;
    private float nextLobby, retryStart, nextMenu, allowSpawn, nextRetry;
    private readonly HashSet<Player> pilots=new();
    private readonly Dictionary<Player,float> nextInvite=new();

    private readonly Dictionary<Player,int> brightness=new();
    private void CycleLight(Player p)
    {
        int level=brightness.TryGetValue(p,out int current)?current:2;
        SetBrightness(p,level%3+1,out _);
    }
    internal bool SetBrightness(Player p,int level,out string response)
    {
        if(level<1 || level>3 || (!Playing(p) && !Available(p)))
        { response="请在机库或空战对局中设置亮度（1–3）。"; return false; }
        if(Playing(p) && !active!.SetLight(p,level))
        { response="当前无法调整亮度。"; return false; }
        brightness[p]=level;
        response=$"亮度已设为 {level}/3，飞行中可按 L 切换。";
        return true;
    }
    private void ResetArcade()
    {
        if(ownsRound)
        {
            Round.IsLocked=priorLock;
            Round.KeepRoundOnOne=priorKeep;
        }
        ownsRound=false;
        pilots.Clear(); nextInvite.Clear(); brightness.Clear(); lastKey.Clear(); nextSync.Clear(); easyStart=null; flightLogs.Clear(); nextRetry=0;
        nextLobby=nextMenu=allowSpawn=retryStart=0;
    }
    private void NewRound()
    {
        mapReady=false; Stop(); ResetArcade();
    }
    private void Departed(Player p)
    {
        pilots.Remove(p); nextInvite.Remove(p); brightness.Remove(p); lastKey.Remove(p); nextSync.Remove(p); flightLogs.Remove(p);
        if(easyStart==p) easyStart=null;
    }
    private void StepArcade(float now)
    {
        if(!mapReady || !Arcade || now<nextLobby) return;
        nextLobby=now+.35f;
        if(Round.IsRoundEnded) return;
        var users=Player.ReadyList.Where(x=>x.IsPlayer && !x.IsDummy && !x.IsDestroyed).ToArray();
        if(users.Length>0) EnterArcade(now,users);
    }
    private void EnterArcade(float now, Player[] users)
    {
        if(!ownsRound)
        {
            priorLock=Round.IsLocked; priorKeep=Round.KeepRoundOnOne;
            ownsRound=true;
        }
        Round.KeepRoundOnOne=true;
        Round.IsLocked=true;
        if(!Round.IsRoundStarted)
        {
            if(now>=retryStart)
            {
                retryStart=now+8;
                allowSpawn=now+2;
                Log.Info("[SkyDuel] Arcade starting for connected pilots.");
                Round.Start();
            }
            return;
        }
        if(!Round.IsRoundInProgress || now<allowSpawn) return;
        foreach(var player in users)
        {
            if(Playing(player)) continue;
            if(!pilots.Contains(player) || player.Role!=RoleTypeId.ClassD)
            {
                // On an arcade-only map everyone has the same first-person rig.
                if(player.Role!=RoleTypeId.ClassD)
                    player.SetRole(RoleTypeId.ClassD,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.UseSpawnpoint);
                pilots.Add(player);
                SyncKeys(player);
                nextMenu=now+.6f;
                continue;
            }
            if(now<nextMenu || player==host || player==guest || player.IsDisarmed) continue;
            if(active!=null || guest!=null) continue;
            if(Seat.Reason(player) is string why)
            {
                player.SendHint(why,2.4f);
                continue;
            }
            keys.Hangar(player,FlightHud.Hangar(users.Length>1,Book(player)),2.6f);
        }
        if(now>=nextMenu) nextMenu=now+2;
    }
    private bool Available(Player p)=>Arcade && pilots.Contains(p) && Round.IsRoundInProgress;
    private bool ArcadeAction(Player p,string action,int team,out string response)
    {
        if(!Available(p)) { response="请等待空战服完成开局。普通服由管理员在 RA 发起。"; return false; }
        if(active!=null || guest!=null) { response="已有对局或邀请。"; return false; }
        if(action=="solo") return Begin(p,team,null,out response);
        var rival=pilots.FirstOrDefault(x=>x!=p && Seat.Reason(x)==null);
        if(rival==null) { response="没有第二位就绪玩家，按 J 或 K 可单人出击。"; return false; }
        float now=Time.realtimeSinceStartup;
        if(nextInvite.TryGetValue(p,out float until) && now<until)
        { response="请稍等再发邀请。"; return false; }
        nextInvite[p]=now+8;
        return Invite(p,rival,team,out response);
    }
    private bool Invite(Player p,Player other,int who,out string result)
    {
        string? why=Seat.Reason(p)??Seat.Reason(other);
        if(why!=null) { result=why; return false; }
        other.SendHint($"<size=23>玩家 #{p.PlayerId} 邀请你参加 90 秒空中对抗\n你将驾驶{(who==0?"女武神":"自由之鸟")}，按 V 接受，退格拒绝\n也可在 30 秒内输入 .skyduel join</size>",29);
        intro.Cancel();
        host=p; guest=other; side=who; expiry=Time.realtimeSinceStartup+30;
        result=$"已邀请 #{other.PlayerId}，等待 30 秒。对方按 V 接受，退格取消。";
        p.SendHint(result,8); return true;
    }
    private void CancelInvite(string message)
    {
        var a=host; var b=guest;
        ClearInvite();
        if(a!=null && !a.IsDestroyed) a.SendHint(message,2);
        if(b!=null && !b.IsDestroyed) b.SendHint(message,2);
    }
}
