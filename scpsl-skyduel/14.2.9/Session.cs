using System;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

namespace SkyDuel;

internal sealed class Seat
{
    internal readonly Player Player;
    private readonly int slot,life;
    private readonly Vector3 origin,gravity,anchor,seat;
    private readonly Vector2 look;
    private readonly bool god;
    private readonly Sky sky;
    private bool seated,ownedEffect,closed,cockpit;
    private float nextView;
    internal bool SwitchView()
    {
        if(!seated || closed || Time.realtimeSinceStartup<nextView) return false;
        nextView=Time.realtimeSinceStartup+.4f;
        cockpit=sky.SwitchView();
        return true;
    }
    internal int Count=>sky.Count;

    internal static string? Reason(Player? p)
    {
        if(p==null || p.IsDestroyed || !p.IsPlayer || p.IsDummy || !p.IsReady ||
            !p.IsAlive || !p.IsHuman || !(p.RoleBase is IFpcRole) || p.Camera==null)
            return "需要在线、存活的第一人称人类角色。";
        if(p.IsNoclipEnabled || p.IsDisarmed || p.TryGetEffect(out Ensnared? effect) && effect.Intensity>0)
            return "请先解除飞行或行动限制，等入场动画结束。";
        if(p.CurrentItem!=null) return "请先收起手中的物品。";
        return null;
    }
    internal Seat(Player p,int side)
    {
        Player=p; slot=side; life=p.LifeId;
        origin=p.Position; look=p.LookRotation; gravity=p.Gravity; god=p.IsGodModeEnabled;
        anchor=new Vector3(side==0?-205:205,302,274);
        float offset=p.Camera.position.y-origin.y;
        seat=anchor-Vector3.up*(offset>.1f && offset<1.5f?offset:.65f);
        sky=new Sky(anchor);
    }
    internal void Begin(Match m)
    {
        sky.Build(slot); sky.Show(m,slot,anchor);
        seated=true;
        Player.IsGodModeEnabled=true;
        Player.Gravity=Vector3.zero;
        ownedEffect=true;
        Player.EnableEffect<Ensnared>(1,110,false);
        Player.Position=seat;
        Player.LookRotation=new Vector2(0,slot==0?0:180);
    }
    internal bool Valid=>!closed && !Player.IsDestroyed && Player.LifeId==life && Player.IsAlive &&
        Player.RoleBase is IFpcRole && Player.Camera!=null && Player.CurrentItem==null && !Player.IsNoclipEnabled;
    internal Aim Input
    {
        get
        {
            // World-space forward already incorporates the client's pitch convention.
            var forward=Player.Camera.forward;
            return new V(forward.x,forward.y,forward.z).Bearing;
        }
    }
    internal void Render(Match m,int countdown,bool hud)
    {
        var shift=Player.Position-seat;
        if(shift.sqrMagnitude>9) throw new InvalidOperationException("Seat moved by another system.");
        if(shift.sqrMagnitude>.04f) Player.Position=seat;
        Vector3 eye=Player.Camera.position;
        sky.Show(m,slot,(eye-anchor).sqrMagnitude<1f?eye:anchor);
        if(hud) Player.SendHint(Display(m,countdown),.4f);
    }
    private string Display(Match m,int countdown)
    {
        var p=m.Pilots[slot]; var rival=m.Pilots[1-slot];
        string name=slot==0?"GOC · 自由之鸟":"Σ-9 · 女武神";
        string tone=slot==0?"7AE7FF":"FFD18B";
        V rel=m.Relative(slot); Aim bearing=rel.Bearing, sight=Input;
        double x=Aim.Delta(sight.Heading,bearing.Heading),y=bearing.Climb-sight.Climb;
        string heading=(x< -8?"左 ":x>8?"右 ":"")+(y< -7?"下":y>7?"上":"");
        if(heading.Length==0) heading="正前方";
        string status=p.Rest>.01?$"冷却 {p.Rest:F1}s":rival.Shield?"对手翻滚":
            m.CanPulse(slot)?"<color=#9DFFCD><b>已充满　左键释放</b></color>":
            rel.Length>Match.Range?"距离过远":rel.Length<14?"交错":
            p.Tracking?"脉冲充能":"机首对准光框";
        string mode=p.Mode==Move.Burst?"翻滚冲刺":p.Mode==Move.Curve?"减速盘旋":
            p.Cooldown>0?$"机动 {p.Cooldown:F1}s":"J 冲刺   K 盘旋";
        string info=p.Returning?"自动返场":rival.Progress>.50?"<color=#FF927A>对手充能中</color>":
            p.Shield?"翻滚保护":$"{Math.Round(p.Speed)} m/s";
        if(countdown>0) info=$"准备  {countdown}   鼠标转向";
        else if(m.Frame-m.TagFrame<60) info=m.LastTag==2?"双方护盾 -1":m.LastTag==slot?"<color=#99FFCA>命中  -1</color>":"<color=#FF866E>护盾 -1</color>";
        else if(m.Frame-p.PulseFrame<54 && !p.PulseHit) info="对手闪避";
        else if(m.Frame-rival.PulseFrame<54 && !rival.PulseHit) info="闪避成功";
        int n=Math.Min(12,(int)(p.Progress*12));
        string bar=new string('|',n)+new string('·',12-n);
        string view=cockpit?"跟拍":"座舱";
        return $"<size=22><voffset=-8.7em><color=#{tone}>{name}   护盾 {m.Health(slot)}/5</color>    {m.Remaining:00}s    <color=#FFD19C>对手 {m.Health(1-slot)}/5</color>   {info}</voffset>\n"+
          $"<voffset=-8.7em><color=#EFF7FF>{heading}   {rel.Length:F0} m     {status}   <mspace=0.5em>{bar}</mspace>     {mode}    V {view}</color></voffset></size>";
    }
    private static void Safe(Action act)
    {
        try { act(); } catch(Exception ex) { Log.Error("[SkyDuel] Cleanup: "+ex.Message); }
    }
    internal void Close(string message,Player? disconnected)
    {
        if(closed) return; closed=true;
        if(seated && Player!=disconnected && !Player.IsDestroyed)
        {
            if(Player.LifeId==life && Player.RoleBase is IFpcRole)
            {
                Safe(()=>Player.Position=origin);
                Safe(()=>Player.LookRotation=look);
                Safe(()=>Player.Gravity=gravity);
                if(ownedEffect) Safe(()=>Player.DisableEffect<Ensnared>());
            }
            Safe(()=>Player.IsGodModeEnabled=god);
            Safe(()=>Player.SendHint("<size=28><color=#CEF3FF>"+message+"</color></size>",5));
        }
        sky.Dispose();
    }
}

internal sealed class Session
{
    private readonly Seat?[] seats=new Seat?[2];
    private readonly Match game=new();
    private float start,lastDraw,lastHint;
    private int previousTag=-500;
    private bool wasReady0,wasReady1;
    internal bool Started=>Time.realtimeSinceStartup>=start;
    internal bool Ended=>game.Ended;
    internal string Result=>(!Ended?"对局中":game.Winner==0?"自由之鸟胜":game.Winner==1?"女武神胜":"平局")+
        $"    护盾  GOC  {game.Health(0)}  –  {game.Health(1)}  Σ-9";
    internal string Details=>$"{Result}  |  {game.Remaining} s  |  {(seats[0]?.Count??0)+(seats[1]?.Count??0)} objects";
    internal Session(Player host,int side,Player? guest)
    {
        seats[side]=new Seat(host,side);
        if(guest!=null) seats[1-side]=new Seat(guest,1-side);
    }
    internal int Index(Player p)=>seats[0]?.Player==p?0:seats[1]?.Player==p?1:-1;
    internal void Begin()
    {
        foreach(var s in seats) s?.Begin(game);
        start=Time.realtimeSinceStartup+3;
        lastDraw=lastHint=start-4;
    }
    internal bool SwitchView(Player p)
    {
        int i=Index(p);
        return i>=0 && seats[i]!.SwitchView();
    }
    internal bool Activate(Player p,Move m)
    {
        int i=Index(p);
        return i>=0 && Started && game.Activate(i,m);
    }
    internal bool Tick()
    {
        if(seats[0]?.Valid==false || seats[1]?.Valid==false) return false;
        float now=Time.realtimeSinceStartup;
        int target=Math.Max(0,(int)((now-start)*Match.Hz));
        // A long stall would otherwise award points on stale directions.
        if(target-game.Frame>Match.Hz*2) return false;
        Aim? a=seats[0]?.Input, b=seats[1]?.Input;
        while(game.Frame<target && !game.Ended) game.Tick(a??game.Computer(0), b??game.Computer(1));
        if(game.Ended) return false;
        if(now-lastDraw<.033f) return true;
        lastDraw=now;
        bool ready0=game.CanPulse(0),ready1=game.CanPulse(1);
        bool refresh=now-lastHint>=.125f || (!wasReady0 && ready0) || (!wasReady1 && ready1) || previousTag!=game.TagFrame;
        wasReady0=ready0; wasReady1=ready1; previousTag=game.TagFrame;
        if(refresh) lastHint=now;
        foreach(var s in seats) s?.Render(game,Mathf.CeilToInt(start-now),refresh);
        return true;
    }
    internal void Close(string reason,Player? gone)
    {
        foreach(var s in seats)
        {
            try { s?.Close(game.Ended?Result:reason,gone); }
            catch(Exception ex) { Log.Error("[SkyDuel] Seat cleanup "+ex); }
        }
    }
}


// An opt-in, one-use callback. SkyDuel never queues a start, holds the screen
// or reserves a seat. Any newer game, invite or lifecycle event cancels it.
internal sealed class IntroGate
{
    private object epoch=new();
    internal void Cancel()=>epoch=new object();
    internal Func<string?>? Prepare(Player p,Func<string?> available,Func<string?> launch,out string message)
    {
        string? reason=available()??Seat.Reason(p);
        if(reason!=null) { message=reason; return null; }
        Cancel();
        object token=epoch;
        int life=p.LifeId;
        message="入场结束后将以自由之鸟对战电脑。";
        return ()=>
        {
            if(token!=epoch) return "对局状态已变更，已取消自动开始。";
            Cancel();
            if(p.IsDestroyed || p.LifeId!=life) return "角色已变更。";
            return available()??Seat.Reason(p)??launch();
        };
    }
}
