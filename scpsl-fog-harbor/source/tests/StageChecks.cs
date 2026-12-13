using System;
using System.Linq;
using CommandSystem;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using Mirror;
using NetworkManagerUtils.Dummies;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using RelativePositioning;
using TandemEntry;
using UnityEngine;

internal static class StageChecks
{
    internal static int Run()
    {
        int n = 0;
        void Test(bool ok, string label)
        {
            if (!ok) throw new Exception($"Stage check {n+1}: {label}");
            n++;
        }
        var plugin = new FogPlugin();
        var admin = new AdminCommand();
        var cmd = new PlayerCommand();
        var viewer = new Player(321, "观众", 1);
        var manager = new Sender(viewer, true, false);
        var ra = new Sender(viewer, true);
        Player.List.Add(viewer);
        var before = Player.List.ToArray();
        bool Send(ICommand command, Sender sender, params string[] args) => command.Execute(new ArraySegment<string>(args),sender,out _);
        bool Stage() => Send(admin,ra,"stage");
        bool End() => Send(admin,ra,"stage","stop");
        bool Empty() => !Player.List.Any(p=>p.IsDummy) && !NetworkServer.connections.Any() &&
            !AdminToy.List.Any() && !SpeakerToy.List.Any();
        bool Ready() => viewer.Position.Equals(new Vector3(4,3,7)) && viewer.Gravity.Equals(new Vector3(0,-18,0)) &&
            viewer.LookRotation.x == -8 && viewer.LookRotation.y == 27 && viewer.Hold.Intensity == 0 &&
            viewer.IsSpectatable && !viewer.IsGodModeEnabled;
        void Settle() => Test(Ready() && Empty() && !Round.IsLocked, "normal cleanup");
        Player[] Cast() => Player.List.Where(p=>p.IsDummy).ToArray();
        Vector3 OnScreen(int i) => Cast()[i].Position - new Vector3(267, 323, -249);
        bool Portrait(int i)
        {
            var p = OnScreen(i);
            return Math.Abs(p.x) < .103f && p.y is > -.61f and < -.47f && p.z is > .89f and < .98f;
        }
        PrimitiveObjectToy[] Mesh() => AdminToy.List.OfType<PrimitiveObjectToy>().ToArray();
        Vector3 Airframe() => Mesh().Single(m=> Math.Abs(m.Scale.z-6.28f)<.001f).Transform.position;
        float Range() => Airframe().z + 249;
        var cfg=plugin.Config;
        cfg.VolumePercent=0;
        plugin.Enable();
        Test(!Send(admin,new Sender(viewer),"stage"), "no permission");
        Test(!Send(admin,new Sender(null,true),"stage"), "no player");
        Test(!Send(admin,manager,"stage") && !Round.IsLocked, "insufficient round event permission");
        Test(!Send(admin,ra,"stage","all") && !Send(admin,ra,"stage","321"), "never target another player");
        Test(!Send(admin,ra,"stage","stop","all"), "strict argument count");
        Test(!End(), "not running");
        cfg.EnableCaptainStage=false;
        Test(!Stage(),"disabled in config");
        cfg.EnableCaptainStage=true;
        Round.IsRoundInProgress=false; Test(!Stage(),"no active round"); Round.IsRoundInProgress=true;
        viewer.IsAlive=false;Test(!Stage(),"dead");viewer.IsAlive=true;
        viewer.IsHuman=false;Test(!Stage(),"non-human");viewer.IsHuman=true;
        viewer.IsNoclipEnabled=true;Test(!Stage(),"noclip");viewer.IsNoclipEnabled=false;
        viewer.IsDisarmed=true;Test(!Stage(),"disarmed");viewer.IsDisarmed=false;
        viewer.CurrentItem=new();Test(!Stage(),"hands");viewer.CurrentItem=null;
        viewer.Hold.Intensity=1;Test(!Stage(),"already held");viewer.Hold.Intensity=0;
        Settle();

        Test(Send(cmd,ra,"minimal") && Send(cmd,ra), "minimal before preview");
        Test(!Stage(), "busy HUD");
        Timing.Advance(1.7f);
        Test(!viewer.Hints.Last().Contains("RANGE") && Ready() && Empty() && !Round.IsLocked, "preview is HUD only");
        Test(Send(cmd,ra,"full"),"switch while playing");
        Timing.Advance(.28f);
        Test(viewer.Hints.Last().Contains("RANGE"),"full HUD while playing");
        Test(Send(cmd,ra,"stop"), "leave HUD");
        Settle();

        RelativePosition.OutOfBounds=true;
        Test(!Stage(),"bad waypoint rollback");
        RelativePosition.OutOfBounds=false;
        Settle();
        AdminToy.FailAfter=8;
        Test(!Stage(),"partial rig rollback");
        AdminToy.FailAfter=-1;
        Settle();
        Player.FailEnter=true;
        Test(!Stage(),"partial owner rollback");
        Player.FailEnter=false;
        Settle();

        Test(Stage(),"enter");
        Test(Round.IsLocked && viewer.Hold.Intensity==1 && viewer.IsGodModeEnabled && !viewer.IsSpectatable &&
            viewer.Gravity.y==0 && viewer.Position.y>300, "protected seat");
        Test(viewer.LookRotation.x==0 && viewer.LookRotation.y==0 && viewer.Role==RoleTypeId.Scientist,"fixed seat");
        Test(AdminToy.List.OfType<WaypointToy>().Count()==1 && Mesh().Length>60, "exterior and origin");
        Test(!Stage() && !Send(admin,new Sender(before[0],true),"stage"),"single studio");
        Test(!Send(cmd,ra),"stage cannot overlap private HUD");
        float at=Time.realtimeSinceStartup+1.12f;
        void Seek(float t) => Timing.Advance(at + t - Time.realtimeSinceStartup);
        Seek(.55f);
        float first=Range();
        var heldPosition=Airframe();
        var rotor=Mesh().First(m=>m.MovementSmoothing==28);
        var wings=rotor.Transform.parent!;
        var heldRotation=wings.rotation;
        var previous=rotor.Rotation;
        Seek(.87f);
        Test(Math.Abs(first-20.5f)<.01 && Math.Abs(first-Range())<.01, "first hold");
        Test(heldPosition.Equals(Airframe()) && wings.rotation.Equals(heldRotation), "hold position and attitude");
        Test(wings.position.Equals(Airframe()) && wings.lossyScale.x==1, "airframe and wings in formation");
        Test(!rotor.Rotation.Equals(previous) && Mesh().Count(m=>m.MovementSmoothing==28)==4,"four spinning propellers");
        Test(AdminToy.List.Count(a=>a.Transform.parent!=null)>60,"child transforms");
        Seek(1.14f); Test(Range()<first && Range()>6.6f,"first push");
        Seek(1.41f);float second=Range();Seek(1.77f);
        Test(Math.Abs(second-6.6f)<.01 && Math.Abs(second-Range())<.01,"second hold");
        Seek(2.07f);Test(Range()<second && Range()>3.96,"second push");
        Seek(2.5f);float third=Range();Seek(2.64f);
        Test(Math.Abs(third-3.96f)<.01 && Math.Abs(third-Range())<.01,"near hold");
        Seek(2.99f);Test(Range()>3.3f && Range()<3.38f, "last lunge");
        Seek(3.26f);Test(Cast().Length==1, "staggered spawning");
        Seek(4.41f);
        Test(Cast().Length==4 && NetworkServer.connections.Count==4,"four cast members");
        Test(wings.lossyScale.x>3 && wings.position.z>-245 && wings.forward.z<-.99f, "wings join cabin");
        Test(Cast().All(p=>p.Role==RoleTypeId.NtfCaptain && p.IsGodModeEnabled && !p.IsSpectatable && !p.IsPlayer &&
            p.Flags==RoleSpawnFlags.None && p.Cleared && p.CurrentItem==null), "empty-handed captain dummies");
        Test(Mesh().All(m=>m.Flags is AdminToys.PrimitiveFlags.None or AdminToys.PrimitiveFlags.Visible),
            "scenery has no colliders");
        var shutters=Mesh().Where(m=>m.MovementSmoothing==42).OrderBy(m=>m.Position.y).ToArray();
        float Gap()=>shutters[1].Position.y-shutters[0].Position.y;
        Test(shutters.Length==2 && Gap()<1.66f, "closed");
        Seek(5.95f); Test(Gap() is >2 and <4.9f,"opening");
        Seek(7.49f); Test(Gap()>5f,"open");
        float far=Cast().Average(p=>p.Position.z);
        Seek(10.32f);
        Test(Cast().Average(p=>p.Position.z)<far-.91f,"advance");
        Test(Cast().All(p=>((IFpcRole)p.RoleBase).FpcModule.Motor.MovementDetected), "walking");
        Test(viewer.Hints.Last().Contains("九尾狐指挥官"), "captain caption");
        Test(Portrait(1), "captain two, helmet and shoulders");
        Seek(10.75f); Test(Portrait(1), "track captain two");
        Seek(11.23f); Test(OnScreen(1).x<-.28f && OnScreen(2).x>.28f, "cross the aisle");
        Seek(11.91f); Test(Portrait(2), "captain three, helmet and shoulders");
        Seek(12.32f); Test(Portrait(2), "track captain three");
        Seek(12.55f);
        Test(AdminToy.List.OfType<LightSourceToy>().Count(l=>l.Color.r>.92f && l.Color.g<.41f)==4, "red signal");
        Seek(12.79f);
        Test(AdminToy.List.OfType<LightSourceToy>().Count(l=>l.Color.g>.93f && l.Color.r<.38f)==4, "green signal");
        Seek(14.37f);
        Test(OnScreen(1).z is >2.15f and <2.35f && Enumerable.Range(0,4).All(i=>Math.Abs(OnScreen(i).x)<.85f*OnScreen(i).z),
            "all four in frame at low angle");
        Seek(15.91f);
        Test(Cast().All(p=>p.LookRotation.y is >140 and <220 && Math.Abs(p.LookRotation.x)<15),
            "captains face the lens using (pitch, yaw)");
        Test(Cast().All(p=>!((IFpcRole)p.RoleBase).FpcModule.Motor.MovementDetected), "settle");
        Test(Cast().Select(p=>p.Position.x).SequenceEqual(Cast().Select(p=>p.Position.x).OrderBy(v=>v)),"left to right");
        Test(Sequence.CodeNames.All(viewer.Hints.Last().Contains) && Cast().All(p=>p.Hints.Count==0),"private call signs");
        Test(Send(cmd,ra,"minimal"), "change quality while in studio");
        Seek(16.47f); Test(!viewer.Hints.Last().Contains("CAPT."),"minimal roster");
        Test(Send(cmd,ra,"full"), "restore quality");
        Seek(17.49f);
        float near=Cast().Average(p=>p.Position.z);
        float wingNear=wings.position.z;
        Seek(18.08f);
        Test(Gap() is >2 and <5, "shutters closing");
        Seek(18.26f);
        Test(Cast().Average(p=>p.Position.z)>near+8,"pullback");
        Test(wings.position.z>wingNear+8, "wing pullback");
        Seek(18.345f);
        Test(Gap()<1.72f && Cast().Length==4,"rear doors close before exterior");
        Seek(18.61f);
        Test(wings.position.Equals(Airframe()) && wings.lossyScale.x==1 && wings.forward.z<-.99f,
            "exterior reuses wing rig, now facing away");
        Test(Cast().Length==0 && NetworkServer.connections.Count==0 && Round.IsLocked && !Ready(), "remove cast without re-entering finish");
        Seek(20.14f);
        Test(Range()>10 && viewer.Hints.Last().Contains("雾   港"),"outro");
        Seek(21.69f);
        Settle();
        Test(before.SequenceEqual(Player.List), "roster unchanged");
        Test(AdminToy.Peak<300,"network object budget");

        Round.IsLocked=true;
        viewer.IsGodModeEnabled=true; viewer.IsSpectatable=false;
        Test(Send(admin,manager,"stage"),"preserve external lock");
        Timing.Advance(5.4f);
        Test(End() && Empty() && Round.IsLocked && viewer.IsGodModeEnabled && !viewer.IsSpectatable, "preserve original protection and lock");
        viewer.IsGodModeEnabled=false; viewer.IsSpectatable=true; Round.IsLocked=false;
        Settle();
        Test(Stage(),"external unlock case");
        Timing.Advance(5.4f);
        Round.IsLocked=false;
        ServerEvents.Evaluate();
        Settle();
        Test(Stage(), "timeout setup");
        Time.realtimeSinceStartup+=2.1f;
        Timing.Advance(.05f);
        Settle();
        Test(Stage(), "role change setup");
        Timing.Advance(5.4f);
        PlayerEvents.Change(viewer, RoleTypeId.ClassD,RoleChangeReason.RemoteAdmin);
        Settle();
        Test(Stage(), "life id rollback protection");
        viewer.LifeId++;
        viewer.Position=new Vector3(17,4,4); viewer.Gravity=new Vector3(0,-16,0); viewer.Hold.Intensity=0;
        Timing.Advance(.1f);
        Test(Empty() && !Round.IsLocked && viewer.Position.x==17 && viewer.Gravity.y==-16,"do not teleport a later life");
        viewer.Position=new(4,3,7);viewer.Gravity=new(0,-18,0);viewer.LookRotation=new(-8,27);
        Test(Stage(), "death case");PlayerEvents.Die(viewer);Settle();
        Test(Stage(), "end case");ServerEvents.End();Settle();
        Test(Stage(), "restart case");ServerEvents.Restart();Settle();
        Test(Stage(), "new round case");ServerEvents.Begin();Settle();
        Test(Stage(), "shutdown case");ServerEvents.Stop();Settle();
        Test(Stage(), "wait case");ServerEvents.Wait();Settle();
        Test(Stage(),"partial cabin");
        AdminToy.FailAfter=AdminToy.List.Count+13;Timing.Advance(5);
        AdminToy.FailAfter=-1;Settle();
        Test(Stage(),"dummy count interruption");
        DummyUtils.Budget=2;Timing.Advance(5.3f);
        DummyUtils.Budget=-1;Settle();
        Test(Stage(),"role error");
        Player.FailRole=true;Timing.Advance(5.4f);Player.FailRole=false;Settle();
        Test(Stage(),"missing actor");
        Timing.Advance(5.4f);Cast()[0].IsAlive=false;Timing.Advance(.1f);Settle();
        Test(Stage(),"cleanup failure retry");
        Timing.Advance(5.4f);AdminToy.FailRemovalOnce=true;NetworkServer.FailOnce=true;
        Test(Send(cmd,ra,"stop"),"player cancels studio");
        Settle();
        var other=DummyUtils.SpawnDummy("原有外部假人");
        Test(Stage(),"other dummy setup");
        Timing.Advance(5.4f);
        Test(Send(admin,ra,"stop","all"), "stop all stops stage");
        Test(Player.Get(other)!=null && Cast().Length==1 && !Round.IsLocked,"retain external dummy");
        NetworkServer.RemoveConnection(other.networkIdentity.connectionToClient!.connectionId);
        NetworkServer.Destroy(other);
        Settle();
        Test(Stage(), "unload");
        Timing.Advance(5.4f);
        Round.FailUnlockOnce=true;
        viewer.FailRestoreOnce=true;
        plugin.Disable();
        Test(!Round.FailUnlockOnce && !viewer.FailRestoreOnce, "unload retries both seat and lock");
        Settle();
        Test(PlayerEvents.Detached && ServerEvents.Detached, "stage events removed");
        plugin.Enable();
        Test(Stage(),"disconnect");
        Timing.Advance(5.4f);
        int sends=viewer.Hints.Count;
        viewer.IsDestroyed=true;
        PlayerEvents.Leave(viewer);
        Test(!Round.IsLocked && Empty() && viewer.Hints.Count==sends,"no post-disconnect message");
        plugin.Disable();
        Console.WriteLine($"Studio: {n} checks. Peak {AdminToy.Peak} scenery toys plus four dummies.");
        return n;
    }
}
