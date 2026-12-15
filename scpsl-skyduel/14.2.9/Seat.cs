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
    internal readonly FlightControls Controls=new();
    private readonly FlightHud hud=new();
    internal Action<Player,string,float>? SendHud;
    internal bool ToggleHud()=>hud.ToggleDetails();
    internal void Feedback(string text)=>hud.Notify(text,Time.realtimeSinceStartup);
    internal void Confirm()
    {
        if(!Player.IsDummy) Safe(()=>Player.SendHitMarker(.8f));
    }
    private bool seated,ownedEffect,closed,cockpit;
    private float nextView;
    private int lightLevel;
    private byte ownedLight;
    private bool TryAmbient(byte power)
    {
        if(!Player.TryGetEffect(out NightVision? effect) || effect==null || effect.Intensity!=ownedLight) return false;
        if(power==0) Player.DisableEffect<NightVision>();
        else Player.EnableEffect<NightVision>(power,110,false);
        return true;
    }
    internal bool SetLight(int level)
    {
        if(level<1 || level>3 || !seated || !Valid) return false;
        sky.SetLight(level);
        // Only claim an inactive effect on entry. Yield to any subsequent external change.
        if(lightLevel==0 || ownedLight!=0)
        {
            byte power=(byte)(level==1?22:level==2?45:72);
            ownedLight=TryAmbient(power)?power:(byte)0;
        }
        lightLevel=level;
        return true;
    }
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
        SetLight(2);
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
    internal void Render(Match m,int countdown,bool refresh,int tail)
    {
        var shift=Player.Position-seat;
        if(shift.sqrMagnitude>9) throw new InvalidOperationException("Seat moved by another system.");
        if(shift.sqrMagnitude>.04f) Player.Position=seat;
        Vector3 eye=Player.Camera.position;
        sky.Show(m,slot,(eye-anchor).sqrMagnitude<1f?eye:anchor,Player.Camera.rotation,tail);
        if(!refresh) return;
        string panel=hud.Draw(m,slot,Input,countdown,cockpit,lightLevel,Time.realtimeSinceStartup,
            Controls.Held,Controls.Assisted,tail);
        if(SendHud!=null) SendHud(Player,panel,.4f);
        else Player.SendHint(string.Format(panel,FlightHud.DefaultKeys),.4f);
    }
    internal void PlayReplay(ReplayShot shot,bool refresh)
    {
        var camera=Player.Camera;
        Vector3 eye=camera.position;
        sky.Replay(shot,slot,(eye-anchor).sqrMagnitude<1f?eye:anchor,camera.rotation);
        if(refresh) Player.SendHint(FlightHud.Replay(shot),.4f);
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
            if(Player.LifeId==life && ownedLight!=0) Safe(()=>TryAmbient(0));
            Safe(()=>Player.IsGodModeEnabled=god);
            Safe(()=>Player.SendHint(message,5));
        }
        sky.Dispose();
    }
}

