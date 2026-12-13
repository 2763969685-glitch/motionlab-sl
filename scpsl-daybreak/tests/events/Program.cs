using System;
using System.Linq;
using CommandSystem;
using CustomPlayerEffects;
using Daybreak;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

int seatChecks = SeatChecks.Run(), checks = 0;
void Check(bool condition, string label)
{
    if (!condition) throw new Exception($"Check {checks + 1} failed: {label}");
    checks++;
}
bool Run(ICommand cmd, Sender sender, params string[] args) =>
    cmd.Execute(new ArraySegment<string>(new[] { cmd.Command }.Concat(args).ToArray(), 1, args.Length), sender, out _);
void Wait(float seconds) => Timing.Advance(seconds);
void Tick(float dt)
{
    Time.realtimeSinceStartup += dt;
    Timing.Loop!.MoveNext();
}
var app = new EntryPlugin();
var admin = new EntryAdminCommand();
var client = new PreviewCommand();
var a = new Player();
var b = new Player();
var c = new Player();
var other = new Player();
var dummy = new Player { IsDummy = true };
Player.Group.AddRange([a,b,c,other,dummy]);
var ra = new Sender(a, true);
var user = new Sender(b, false);
var home = a.Position;
var gaze = a.LookRotation;
var gravity = a.Gravity;
var hand = a.CurrentItem = new Item(a);
bool Home(Player p) => p.Position == home && p.Gravity == gravity && p.LookRotation == gaze &&
    p.IsSpectatable && !p.IsGodModeEnabled && p.Effects.Values.All(e => e.Intensity == 0) &&
    p.CurrentItem == (p == a ? hand : null);
bool Idle() => Stage.Spawned == Stage.Destroyed && EntrySound.Playing.Count == 0 && app.Status.Contains("空闲");
void Auto(Player p, RoleTypeId role = RoleTypeId.NtfCaptain, RoleChangeReason reason = RoleChangeReason.Respawn)
{
    p.LifeId++;
    PlayerEvents.Change(p, role, reason);
}
CharacterController Body(Player p) => ((IFpcRole)p.RoleBase).FpcModule.CharController;

Check(!Run(client, ra), "disabled");
app.Enable();
app.Enable();
var duplicate = new EntryPlugin();
duplicate.Enable();
duplicate.Disable();
Check(EntryPlugin.Instance == app && Timing.Loop != null, "ignore repeated loading");
Check(!app.Config.AutoPlay && app.Config.HintsEnabled && app.Config.SceneFps == 30, "manual by default");
Check(!Run(client, user) && !Run(admin, user, "play", "1") && !Run(admin, user, "status"), "permissions");
Check(!Run(admin, ra, "play", "999") && !Run(admin, ra, "play", "all") && !Run(admin, ra,"play","-1") &&
      !Run(admin, ra, "play", "1", "2") && !Run(admin, ra, "play", "5"), "reject invalid targets");
Check(Run(admin, ra, "status") && !Run(admin, ra, "stop", "all"), "idle status");
Auto(a);
ServerEvents.Wave(a,b);
Wait(1);
Check(Idle() && Home(a) && Home(b), "auto disabled for both event sources");
Check(Run(client, ra) && !Run(client, ra), "preview starts once");
Wait(.19f);
Check(Home(a) && Stage.Latest!.Count > 0 && Run(client, ra, "stop") && Idle(), "skip before entry");
app.Config.AutoPlay = true;
Auto(a, RoleTypeId.NtfPrivate, RoleChangeReason.RemoteAdmin);
Auto(b, RoleTypeId.NtfSergeant, RoleChangeReason.RoundStart);
Auto(other, RoleTypeId.Scientist);
Auto(dummy);
Check(Idle(), "filter respawn reasons and dummies");
Auto(a);
Auto(b, RoleTypeId.NtfPrivate, RoleChangeReason.RespawnMiniwave);
c.LifeId++;
ServerEvents.Wave(c,a,b,other,dummy);
Physics.IgnoreCollision(Body(a), Body(c), true);
int stageNumber = Stage.Spawned;
Wait(.4f);
Check(Stage.Latest!.Count == 0 && Home(a), "grace period");
Wait(2);
Check(Stage.Spawned == stageNumber && Stage.Latest.Count == 527 && Stage.Latest.TotalFrames > 0, "one shared stage");
Check(a.Camera.position == Stage.Eye && b.Camera.position == Stage.Eye && c.Camera.position == Stage.Eye, "shared eye");
Check(Home(other) && Home(dummy) && EntrySound.Playing.SetEquals([a,b,c]), "filtered audio and role");
Check(Physics.Count == 3 && !PlayerEvents.Visible(a,b) && !PlayerEvents.Visible(b,c) &&
      PlayerEvents.Visible(a,a) && PlayerEvents.Visible(other,a), "same-seat physics and visibility");
Check(!PlayerEvents.DoChangingItem(a) && !PlayerEvents.DoDroppingAmmo(b) && !PlayerEvents.DoDroppingItem(c) &&
      !PlayerEvents.DoThrowingItem(a) && !PlayerEvents.DoUsingItem(a) && !PlayerEvents.DoTogglingNoclip(a) &&
      PlayerEvents.DoDroppingItem(other), "seated input controls only");
Check(Run(client,user,"stop") && Home(b) && EntrySound.Playing.SetEquals([a,c]) && Physics.Count == 1,
      "one skip releases its pairs");
ServerEvents.Wave(b);
PlayerEvents.Change(b, b.Role, RoleChangeReason.RespawnMiniwave);
Auto(other, RoleTypeId.NtfSpecialist, RoleChangeReason.RespawnMiniwave);
Wait(.20f);
Check(app.Status.Contains("跳过 1 人次") && Home(other) && Home(b), "one missed wave, two duplicate callbacks");
Check(!Run(admin,ra,"play","2"), "no admission during playback");
Check(Run(admin,ra,"stop","3") && Home(c) && Physics.GetIgnoreCollision(Body(a),Body(c)), "existing collision override retained");
Physics.IgnoreCollision(Body(a),Body(c),false);
Wait(19);
Check(Idle() && Home(a) && PlayerEvents.Visible(a,c) && PlayerEvents.DoUsingItem(a), "natural end");
Check(a.Hints.Count == 4 && a.Hints[0].Contains(".daybreak stop") && a.Hints[1].Contains("轨道站解锁") &&
    a.Hints[2].Contains("破晓航线") && a.Hints[3].Contains("地表着陆"), "four short messages, no blank clear");
ServerEvents.Wave(other,b);
Wait(2);
Check(Idle() && Home(other) && Home(b), "no postponed relocation");
Check(Run(client,user,"off") && !Run(admin,ra,"play","2"), "admin respects opt-out");
ServerEvents.Restart();
Auto(b);
Check(Idle() && Run(client,user,"on"), "opt-out lasts through round");
Auto(b);
Wait(.30f);
Check(Run(client,user,"stop") && Idle(), "skip pending");
ServerEvents.Wave(b);
Wait(2);
Check(Idle() && Home(b), "wave dedup after skip");
Check(Run(admin,ra,"play","2"), "manual after skip");
Wait(2);
Check(b.IsGodModeEnabled && Run(admin,ra,"stop","all") && Idle() && Home(b), "admin stop all");

// An earlier plugin has already claimed this player. Refuse before creating a single prop.
Auto(a);
a.EnableEffect<Ensnared>(1,28,false);
Wait(1);
Check(Idle() && Stage.Latest.Count == 0 && a.Effects[typeof(Ensnared)].Duration == 28, "respect existing effects");
a.DisableEffect<Ensnared>();
foreach (var end in new Action[] {ServerEvents.Start,ServerEvents.End,ServerEvents.Wait,ServerEvents.Stop,
         ServerEvents.Restart,WarheadEvents.Trigger,()=>PlayerEvents.DoChangingRole(a),
         ()=>PlayerEvents.DoDying(a),()=>PlayerEvents.Die(a)})
{
    Auto(a); Wait(2.2f);
    Check(a.IsGodModeEnabled, "seated for interruption");
    end();
    Wait(.5f);
    Check(Idle() && Home(a), "interruption cleanup");
}
ServerEvents.Restart();
Auto(a); Wait(2.2f);
var elsewhere = a.Position = new Vector3(91,12,33);
var newView = a.LookRotation = new Vector2(8,108);
var newGravity = a.Gravity = new Vector3(0,-7,0);
a.EnableEffect<Ensnared>(2,12,false);
Wait(.6f);
Check(Idle() && a.Position == elsewhere && a.LookRotation == newView && a.Gravity == newGravity &&
      a.Effects[typeof(Ensnared)].Intensity == 2 && !a.IsGodModeEnabled, "external teleport, gravity, effect preserved");
a.Position=home; a.LookRotation=gaze; a.Gravity=gravity; a.DisableEffect<Ensnared>();
Auto(a); Wait(2.2f);
a.OnWrite = field => { if (field == "Position") { a.OnWrite=null; a.Position=elsewhere; a.LookRotation=newView; } };
app.Skip(a,out _);
Wait(.5f);
Check(a.Position == elsewhere && a.LookRotation == newView && Idle(), "external teleport inside exit callback");
a.Position=home; a.LookRotation=gaze;
Auto(a); Wait(2.2f);
a.LifeId++;
a.Position=elsewhere; a.LookRotation=newView; a.Gravity=newGravity;
a.DisableEffect<Invisible>(); a.DisableEffect<Ensnared>();
Wait(.6f);
Check(Idle() && a.Position==elsewhere && a.LookRotation==newView && a.Gravity==newGravity &&
      a.CurrentItem==null && !a.IsGodModeEnabled, "new life gets no old item or transform");
a.Position=home; a.LookRotation=gaze; a.Gravity=gravity; a.CurrentItem=hand;
Auto(a); Auto(b);
a.OnWrite = field => { if (field == "EnableInvisible") app.Skip(a,out _); };
Wait(2.3f);
a.OnWrite=null;
Check(Home(a) && b.IsGodModeEnabled && EntrySound.Playing.SetEquals([b]) && Physics.Count==0, "reentrant stop during seat");
PlayerEvents.Leave(b);
Check(Stage.Latest!.Hidden && !Stage.Latest.Closed && app.Status.Contains("回收中"), "staged teardown starts hidden");
Wait(.5f);
Check(Idle() && Stage.Latest.DisposeSteps > 1, "disconnect last viewer finishes staged teardown");
var d = new Player();
Player.Group.Add(d);
Auto(a); Auto(d);
Wait(2.2f);
Check(Physics.Count==1, "pair before disconnect");
int writes=d.NumWrites;
d.Connection=null;
PlayerEvents.Leave(d);
Check(d.NumWrites==writes && Physics.Count==0 && a.IsGodModeEnabled, "no writes on disconnect");
ServerEvents.Restart();

Stage.FailInit=true;
Check(!Run(client,ra) && Idle(), "failed stage initialization");
Stage.FailInit=false;
Stage.FailBuild=true; Auto(a); Wait(1); Stage.FailBuild=false;
Check(Idle() && Home(a), "assembly exception");
Stage.FailFrame=true; Auto(a); Wait(2.2f); Stage.FailFrame=false;
Check(Idle() && Home(a), "animation exception");
Stage.Stall=true; Auto(a); Wait(10.2f); Stage.Stall=false;
Check(Idle() && Home(a), "assembly timeout");
Auto(a); Wait(2.2f); Tick(2.1f);
Check(Idle() && Home(a), "stall watchdog");
Auto(a); Wait(2.2f); Tick(-.1f);
Check(Idle() && Home(a), "reversed clock");
app.Config.BuildPerFrame=0;
app.Config.SceneFps=42;
Auto(a);
for (int n=0;n<120;n++) Tick(1f/15f);
Check(Stage.Latest!.LastAllowance==6 && a.IsGodModeEnabled && EntrySound.Playing.Contains(a), "15 Hz with six spawns per tick");
ServerEvents.Restart();
app.Config.BuildPerFrame=90;
app.Config.SceneFps=0;
Auto(a);
for (int i=0;i<150 && !a.IsGodModeEnabled;i++) Tick(1f/60);
float expected=Time.realtimeSinceStartup+.37f;
Tick(1.12f);
Check(Stage.Latest!.LastAllowance==32 && Math.Abs(EntrySound.LastStart-expected)<.001f &&
      Math.Abs(Stage.Latest.LastTime-.75f)<.001f, "late first frame and audio use one start time");
int oldFrames=Stage.Latest.TotalFrames;
Wait(1);
Check(Stage.Latest.TotalFrames-oldFrames is >=14 and <=16, "clamp minimum scene FPS");
ServerEvents.Restart();
app.Config.BuildPerFrame=18;
app.Config.SceneFps=30;
a.DenyFreeze=true; Auto(a); Auto(c); Wait(2.3f); a.DenyFreeze=false;
Check(Home(a) && c.IsGodModeEnabled && Physics.Count==0 && EntrySound.Playing.SetEquals([c]), "one bad seat leaves others intact");
ServerEvents.Restart();
Physics.FailOnce=true; Auto(a); Auto(c); Wait(2.3f);
Check(Physics.Count==0 && (a.IsGodModeEnabled ^ c.IsGodModeEnabled), "collision setup rollback");
ServerEvents.Restart();
EntrySound.Fail=true; a.HintBroken=true; Auto(a); Wait(2.2f); EntrySound.Fail=false; a.HintBroken=false;
Check(a.IsGodModeEnabled && !EntrySound.Playing.Any(), "hint and audio failure do not cancel stage");
ServerEvents.Restart();
Round.IsRoundInProgress=false;
Check(!Run(client,ra), "round required");
Round.IsRoundInProgress=true;
app.Config.HintsEnabled=false; app.Config.SoundEnabled=false;
var large=Enumerable.Range(0,24).Select(i=>new Player()).ToArray();
ServerEvents.Wave(large); Wait(2.3f);
Check(large.All(p=>p.IsGodModeEnabled && p.Hints.Count==0) && Physics.Count==276 && !EntrySound.Playing.Any(), "24-seat mute without hints");
Physics.FailOnce=true;
app.Disable();
app.Disable();
Check(Idle() && large.All(Home) && Physics.Count==0 && !EntrySound.Enabled, "full unload restores pairs");
Check(Timing.Loop==null && PlayerEvents.Detached && ServerEvents.Detached && WarheadEvents.Detached, "unsubscribe once");
app.Config.SoundEnabled = true;
app.Config.HintsEnabled = true;
app.Enable();
app.Config.LiteMode = true;
app.Config.Volume = .72f;
app.Config.TeardownPerFrame = 24;
Check(Run(client, ra), "lite mode preview");
Wait(2.2f);
Check(Stage.Latest!.Lite && Stage.Latest.Count == 360 && Math.Abs(EntrySound.LastVolume - .72f) < .001f && app.Status.Contains("轻量"), "lite mode and custom volume");
Check(Run(client, ra, "stop") && Stage.Latest.Hidden && !Stage.Latest.Closed, "skip triggers staged teardown");
Check(Run(client, ra) && Stage.Latest!.Count == 0 && Stage.Spawned == Stage.Destroyed + 1, "new show drains previous retiring stage");
Wait(2.0f);
app.Config.LiteMode = false;
app.Disable();
Check(Idle() && Home(a) && EntryPlugin.Instance==null, "reload cleanup");
Console.WriteLine($"PASS {seatChecks} seat checks + {checks} lifecycle/command checks = {seatChecks+checks} checks.");
Console.WriteLine($"Simulated stages {Stage.Spawned}, disposed {Stage.Destroyed}. Warning paths exercised: {Log.Warnings.Count}.");
