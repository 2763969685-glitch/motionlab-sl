using System;
using System.Collections.Generic;
using Player=LabApi.Features.Wrappers.Player;
using UnityEngine;
using SkyDuel;
using Log=LabApi.Features.Console.Logger;

public sealed partial class FleetPreview {
    static void Dismiss(PilotCard c){
        c.Portrait?.Dispose();
        c.Portrait=null;
    }
    float nextPortrait;
    readonly List<(Radio channel,float until)> gateAudio=new();
    readonly List<Player> gatePending=new();
    float nextGateCue;
    void Showcase(float now){
        for(int i=gateAudio.Count-1;i>=0;i--){
            if(now<gateAudio[i].until)continue;
            gateAudio[i].channel.Dispose();gateAudio.RemoveAt(i);
        }

        foreach(var c in crew.Values){
            var p=c.Player;
            if(c.Planned>=0||c.InAir||p.IsDestroyed||!p.IsReady||!p.IsAlive||p.LifeId!=c.Life||p.Camera==null)continue;
            try{
                var pad=PadPosition(c);
                if(!c.Ready&&!c.Board&&now>=c.HudAfter-0.25f)ReadStrafe(c,pad,now);
                if(c.Portrait==null&&now>=c.BuildAt&&now>=nextPortrait){
                    // Shares the seat budget. No duplicate models while other pilots browse.
                    nextPortrait=now+.062f;

                    Vector3 aim=marks[0]-pad;aim.y=0;
                    // All views share the same physical footprint in the hangar.
                    // Only the private model's facing and scale vary by observer.
                    c.Portrait=new GateStand(p.ConnectionToClient,marks[0],Quaternion.LookRotation(aim),
                        Mathf.Clamp(aim.magnitude/6.12f,.55f,1.32f),c.Type,pad);
                }
                if(c.Portrait==null)continue;
                if(now>=c.BuildAt)c.Portrait.Select(c.Type,now);
                var gate=c.Portrait;
                if(gate.Tick(now)&&!p.IsDummy)gatePending.Add(p);
                gate.SetWeather(c.Night);
                int pick=c.Ready||c.Board||now<c.HudAfter?-1:gate.Pick(p.Camera.position,p.Camera.forward);
                if(gate.Hover!=pick){
                    gate.SetHover(pick);
                    c.HoverChanged=true;
                }
            }catch(Exception ex){
                Dismiss(c);c.BuildAt=now+5f;
                Log.Warn("[Fleet] Gate display "+ex.Message);
            }
        }
        // Mechanical sound has its own channel so it cannot interrupt a live match call.
        if(gatePending.Count>0&&now>=nextGateCue){
            gatePending.RemoveAll(p=>p.IsDestroyed||!crew.TryGetValue(p,out var c)||c.Portrait==null);
            if(gatePending.Count>0){
                // A new cohort at most every 160 ms, before the slide begins.
                var sound=new Radio();gateAudio.Add((sound,now+1.8f));
                sound.Play("gate",gatePending);nextGateCue=now+.16f;
            }
            gatePending.Clear();
        }
    }
    void PickBadge(PilotCard c){
        var p=c.Player;
        var gate=c.Portrait;
        if(gate==null||c.Board||c.InAir||c.Planned>=0||c.Result.Length!=0||p.IsDestroyed||p.Camera==null)return;
        if(c.Ready){Notify(c,"按 R 取消准备后可更改选择",1.3f);return;}
        int id=gate.Pick(p.Camera.position,p.Camera.forward);
        if(id<0)return;
        string choice=id==GateStand.Sun?"day":id==GateStand.Rain?"night":codes[id].ToLowerInvariant();
        if(Menu(p,choice,out string feedback)){
            gate.SetWeather(c.Night);
            Notify(c,id<8?"已选    "+labels[id]+"    /    "+roles[id%4]:feedback,1.1f);
        }
    }
    void ReadStrafe(PilotCard c,Vector3 pad,float now){
        // The unmodified client reports movement, not physical A/D keycodes.
        // Ignore forced returns until the platform has been quiet long enough.
        var p=c.Player;
        var d=p.Position-pad;d.y=0;
        float x=Vector3.Dot(d,p.Camera.right);
        if(d.sqrMagnitude>.85f*.85f){PlaceBehind(c,true);return;}
        if(Mathf.Abs(x)>.055f)c.NeutralAt=now+.155f;
        if(now>=c.NeutralAt||Mathf.Abs(x)>.14f){
            int direction=c.Selector.Read(x,now);
            if(direction!=0){
                Menu(p,direction>0?"next":"back",out _);c.Until=0;
            }
        }
        if(d.sqrMagnitude>.14f*.14f&&now>=c.NextSnap){
            var home=pad;home.y=p.Position.y;
            p.Position=home;c.NextSnap=now+.10f;
        }
    }
}
