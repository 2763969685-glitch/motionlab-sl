using System;
using System.Linq;
using CommandSystem;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Features.Console;
using EchoEntry;
using PlayerRoles;
using MEC;
using UnityEngine;

internal static class Checks
{
    private static int checks;
    private static void Check(bool pass,string name)
    {
        if(!pass)throw new Exception("Failed: "+name);
        checks++;
    }
    private static bool Run(ICommand cmd, Sender sender,params string[] args) =>
        cmd.Execute(new ArraySegment<string>(new[]{cmd.Command}.Concat(args).ToArray(),1,args.Length),sender,out _);
    private static void Main()
    {
        var app=new EntryPlugin();
        var a=new Player(); var b=new Player(); var c=new Player();
        Player.Group.AddRange([a,b,c]);
        var home=a.Position;var look=a.LookRotation;var tool=a.CurrentItem=new Item(a);
        var ra=new Sender(a,true);var user=new Sender(b,false);
        var show=new PreviewCommand();var admin=new EntryAdminCommand();
        void Wave(Player p) { p.LifeId++; PlayerEvents.Change(p,RoleTypeId.NtfCaptain,RoleChangeReason.Respawn); }
        bool Idle() => World.All.All(x=>x.IsDestroyed) && EntrySound.Playing.Count==0 && app.Status.Contains("空闲");
        bool Home() => a.Position==home && a.Gravity.y==-10 && !a.IsGodModeEnabled && a.IsSpectatable && a.LookRotation==look &&
            a.CurrentItem==tool && a.Effects.Values.All(x=>x.Intensity==0);
        void Wait(float t)=>Timing.Advance(t);
        World.Reset(false);
        Check(!Run(show,ra),"not loaded");
        app.Enable();
        Check(!Run(show,user)&&!Run(admin,user,"play","1")&&Run(admin,ra,"status"),"permissions");
        Check(Run(show,ra)&&!Run(show,ra),"no double booking");
        Wait(.19f);
        Check(World.All.Count>0 && Home() && Run(show,ra,"stop") && Idle(),"skip during assembly");
        PlayerEvents.Change(b,RoleTypeId.NtfPrivate,RoleChangeReason.RoundStart);
        PlayerEvents.Change(a,RoleTypeId.Scientist,RoleChangeReason.Respawn);
        Check(Idle(),"filter round start or other roles");
        World.Reset(false);
        Wave(a);
        PlayerEvents.Change(b,RoleTypeId.NtfSpecialist,RoleChangeReason.RespawnMiniwave);
        Wait(2);
        int size=World.All.Count;
        Check(size>450 && size<=620 && World.All.Count(x=>x is WaypointToy)==1,"one shared set");
        Check(a.Camera.position==Stage.Eye && b.Camera.position==Stage.Eye && a.CurrentItem==null && a.IsGodModeEnabled && !b.IsSpectatable,"both seated");
        Check(EntrySound.Playing.SetEquals([a,b]),"joint sound audience");
        Check(!Run(admin,ra,"play","3") && c.Position==home,"no mid-show admission");
        Check(!PlayerEvents.DoChangingItem(a)&&!PlayerEvents.DoUsingItem(a)&&!PlayerEvents.DoDroppingItem(a)
            &&!PlayerEvents.DoDroppingAmmo(b)&&!PlayerEvents.DoThrowingItem(b)&&!PlayerEvents.DoTogglingNoclip(b),"on-stage input only");
        Check(PlayerEvents.DoDroppingItem(c)&&PlayerEvents.DoChangingItem(c),"bystander unaffected");
        Wait(4);
        Check(World.All.Count==size && World.All.OfType<PrimitiveObjectToy>().Any(x=>x.Writes>6),"physical 3D transforms, constant size");
        Check(Run(show,user,"stop") && b.Position==home && !b.IsGodModeEnabled && EntrySound.Playing.SetEquals([a]),"individual skip");
        Check(a.Camera.position==Stage.Eye && !Idle(),"other player continues");
        Wait(19);
        Check(a.Position!=home && EntrySound.Playing.Contains(a),"train still runs");
        Wait(4);
        Check(Idle() && Home() && PlayerEvents.DoChangingItem(a),"natural cleanup");
        Check(Logger.Warnings.Count==0,"no normal errors");
        Check(Run(show,user,"off") && !Run(admin,ra,"play","2"),"opt-out respected");
        Wave(b);Wait(2); Check(Idle(),"auto skipped");
        Check(Run(show,user,"on") && Run(admin,ra,"play","2"),"admin and opt in");
        Wait(2);
        Check(Run(admin,ra,"stop","2") && Idle() && b.Position==home,"RA stop");
        foreach(var end in new Action[]{ServerEvents.Start,ServerEvents.End,ServerEvents.Restart,ServerEvents.Wait,ServerEvents.Stop,
            WarheadEvents.Trigger,()=>PlayerEvents.DoChangingRole(a),()=>PlayerEvents.DoDying(a),()=>PlayerEvents.Die(a)})
        {
            Wave(a);Wait(2);Check(a.IsGodModeEnabled,"trigger accepted");
            end(); Check(Idle()&&Home(),"interruption cleanup");
        }
        World.Reset(false);World.FailAt=47;
        Wave(a);Wait(3); Check(Idle()&&Home(),"spawn rollback");
        World.Reset(false);
        a.DenyFreeze=true;
        Wave(a);Wave(b);Wait(2);Check(Home() && b.IsGodModeEnabled && EntrySound.Playing.SetEquals([b]),"one failed entry");
        a.DenyFreeze=false;
        PlayerEvents.Leave(b); Check(Idle(),"leave last seat");
        World.Reset(true);
        Wave(a);Wait(2);World.All.First(x=>!x.IsStatic).Destroy();Wait(.1f);
        Check(Idle()&&Home(),"broken parent cleanup");
        World.Reset(true);
        Wave(a);Wait(2);Time.realtimeSinceStartup+=4;Wait(.1f);
        Check(Idle()&&Home(),"watchdog");
        World.Reset(true);
        Wave(a);Wait(2);World.All.First(x=>x.IsStatic).Destroy();Wait(1.2f);
        Check(Idle()&&Home(),"broken static child cleanup");
        World.Reset(true);
        app.Config.BuildPerFrame=6;
        Wave(a);
        for(int n=0;n<135;n++){ Time.realtimeSinceStartup+=1f/15f; Timing.Loop!.MoveNext(); }
        Check(a.IsGodModeEnabled,"15Hz slow assembly succeeds");
        app.Skip(a,out _);
        PlayerEvents.Change(a,RoleTypeId.NtfCaptain,RoleChangeReason.Respawn);
        Wait(1);
        Check(Idle()&&Home(),"same-life duplicate event ignored after skip");
        app.Config.BuildPerFrame=18;
        Round.IsRoundInProgress=false;Check(!Run(show,ra),"outside match");
        Round.IsRoundInProgress=true;
        app.Config.AutoPlay=false;Wave(a);Wait(2);Check(Idle(),"auto disabled");
        app.Config.SoundEnabled=false;app.Config.AllowPublicPreview=true;
        Check(Run(show,new Sender(a,false)),"explicit public preview");
        Wait(2);Check(EntrySound.Playing.Count==0 && a.IsGodModeEnabled,"muted");
        app.Disable();Check(Home()&&Idle()&&Timing.Loop==null && PlayerEvents.Detached&&ServerEvents.Detached,"plugin unload");
        Console.WriteLine($"通过 {checks} 项联动检查。");
    }
}
