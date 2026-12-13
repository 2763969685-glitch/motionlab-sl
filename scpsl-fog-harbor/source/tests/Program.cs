using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using CommandSystem;
using HintServiceMeow.Core.Models.Hints;
using HintServiceMeow.Core.Utilities;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using PlayerRoles;
using TandemEntry;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

if (args.Length == 2 && args[0] == "--export") { Export.Save(args[1]); return; }

int checks = 0;
void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException($"Check {checks + 1} failed: {detail}");
    checks++;
}

checks += HudChecks.Run();
var names = Sequence.CodeNames;

Check(FogPlugin.SafeName("  子夜 ", 1) == "子夜", "trim");
Check(FogPlugin.SafeName("你好01234567890123456789", 1) == "你好01234567", "mixed width");
Check(FogPlugin.SafeName("abcdefghijklmnop", 1) == "abcdefghijkl", "ASCII width");
Check(FogPlugin.SafeName("一二三四五六七八", 1) == "一二三四五六七", "CJK width");
Check(FogPlugin.SafeName(null, 2) == "FH-002", "fallback");
Check(FogPlugin.SafeName("🌱", 8) == "FH-008", "surrogates");
Check(FogPlugin.SafeName("a\u202e\n<b>\\\\x<α>", 0) == "abxα", "markup and bidi");

var pcm = Score.Read();
Check(pcm.Length == 1032000, "audio duration");
Check(pcm.All(x => x is >= -1 and <= 1), "audio range");
Check(pcm.Max() > .1, "present signal");
var synth = Score.Ambient();
Check(synth.Length == pcm.Length && synth.Max() > .15 && synth.Min() > -1, "source only fallback");

var plugin = new FogPlugin();
var cmd = new PlayerCommand();
var admin = new AdminCommand();
var ra = new Sender(null, true);
var anonymous = new Sender();
var group = new[]
{
    new Player(1,"北岸",1), new(2,"雾都",1), new(3,"长风",1), new(4,"回声",1),
    new(5,"天台",1), new(6,"<b>零度",2), new(7,"风雪",2), new(8,"研究员",3),
    new(9,"NPC",1){IsPlayer=false}, new(10,"伪服主",1){IsHost=true},
    new(11,"退出",1){Connection=null}, new(12,"加载中",1){IsReady=false}
};
Player.List.AddRange(group.Reverse());
var p1 = group[0];
var sender = new Sender(p1);
bool Run(ICommand c, ICommandSender who, params string[] parts)
{
    // 验证 ArraySegment 偏移没有被忽略。
    var input = new[] { "prefix" }.Concat(parts).ToArray();
    return c.Execute(new ArraySegment<string>(input, 1, parts.Length), who, out _);
}
void ClearHistory() { foreach (var person in group) person.Hints.Clear(); }
bool Play(params string[] args) => Run(admin, ra, new[] { "play" }.Concat(args).ToArray());
bool Stop(params string[] args) => Run(admin, ra, new[] { "stop" }.Concat(args).ToArray());
Player[] Team(int team) => group.Where(p => FogPlugin.Ready(p) && p.Team == team).ToArray();

Check(!Run(cmd, sender), "disabled");
Check(!Play("all"), "disabled RA");
plugin.Enable();
Check(FogPlugin.Active == plugin && Timing.Loop != null, "enabled");
Check(!Run(admin, sender, "play", "all"), "permission");
Check(!Run(cmd, anonymous), "missing player");
Check(!Run(cmd, sender, "stop"), "nothing to skip");
Check(!Run(cmd, sender, "play"), "player cannot choose targets");
Check(!Run(admin, ra, "pause", "1"), "unknown RA verb");
Check(!Run(admin, ra, "play"), "missing target");
Check(!Run(admin, ra, "stop", "all", "2"), "extra args");
Check(!Run(admin, ra, "play", "team"), "missing team ID");
Check(!Run(admin, ra, "play", "team", "all"), "invalid team ID");
Check(!Run(admin, ra, "play", "-1"), "negative ID");
Check(!Play("9999"), "unknown ID");
Check(Run(admin, ra, "status"), "status");
foreach (var inactive in group.Skip(8)) Check(!Play(inactive.PlayerId.ToString()), "nonhuman/unready");

Check(Run(cmd, sender), "preview");
Check(!Run(cmd, sender), "prevent overlap");
Timing.Advance(.22f);
Check(p1.Hints.Count == 0, "console grace");
Timing.Advance(.69f);
Check(p1.Hints.Count > 1, "display");
Check(group.Skip(1).All(p => p.Hints.Count == 0), "private preview");
// 让后台预解码在慢速 CI 环境也有机会完成。
for (int i = 0; i < 100 && SpeakerToy.List.Count == 0; i++)
{
    Thread.Sleep(10);
    Timing.Advance(.02f);
}
Check(SpeakerToy.List.Count == 1, "preview speaker");
var audio = SpeakerToy.List.Single();
Check(!audio.IsSpatial && audio.IsStatic && Math.Abs(audio.Volume - .35f) < .001, "global volume");
Check(audio.Transmitter.ValidPlayers!(p1) && !audio.Transmitter.ValidPlayers(group[1]), "private listeners");
Check(audio.Transmitter.Samples.Length == pcm.Length && audio.Transmitter.CurrentPosition % 480 == 0, "sample alignment");
Check(Run(cmd, sender, "stop"), "player skip");
Check(audio.IsDestroyed && !audio.Transmitter.IsPlaying && audio.Transmitter.ValidPlayers == null, "skip audio cleanup");
Check(p1.Hints.Last() != "", "skip preserves native hint channel by default");
Check(!Run(cmd, sender), "cooldown after skip");
Timing.Advance(26, 2);
Check(Run(cmd, sender), "cooldown expires");
Check(Stop("1"), "remove pending manual preview");
ServerEvents.Restart();
ClearHistory();

PlayerEvents.Change(p1, RoleTypeId.NtfPrivate, RoleChangeReason.RoundStart);
PlayerEvents.Change(group[1], RoleTypeId.NtfSergeant, RoleChangeReason.RemoteAdmin);
PlayerEvents.Change(group[7], RoleTypeId.Scientist);
Timing.Advance(1);
Check(group.All(p => p.Hints.Count == 0), "filter spawns");
Check(plugin.Config.AutoRoles.SequenceEqual(new[]{"NtfCaptain","NtfSergeant","NtfSpecialist","NtfPrivate"}),
    "NTF roles only by default");
foreach (var p in Team(2)) PlayerEvents.Change(p, RoleTypeId.ChaosConscript);
Timing.Advance(1);
Check(Team(2).All(p=>p.Hints.Count==0) && !SpeakerToy.List.Any(), "no automatic captions for Chaos");
plugin.Config.AutoPlay = false;
PlayerEvents.Change(p1, RoleTypeId.NtfPrivate);
ServerEvents.Wave(p1);
Timing.Advance(1);
Check(p1.Hints.Count == 0 && !AdminToy.List.Any(), "both automatic event sources disabled");
plugin.Config.AutoPlay = true;
PlayerEvents.Change(p1, RoleTypeId.NtfPrivate);
Check(Run(cmd,sender,"stop"), "cancel pending roster");
Timing.Advance(1);
Check(p1.Hints.Count == 0, "cancelled roster stays hidden");
// 关闭实景时，原有增援 HUD 和自定义阵营配置仍然可用。默认实景见 WaveChecks。
plugin.Config.EnableCaptainStage = false;
PlayerEvents.Change(group[0],RoleTypeId.NtfSergeant);
Timing.Advance(.2f);
foreach (var p in group.Skip(1).Take(4)) PlayerEvents.Change(p, RoleTypeId.NtfPrivate, RoleChangeReason.RespawnMiniwave);
plugin.Config.AutoRoles.Add("ChaosConscript"); // 显式选择其他阵营，验证分组。
foreach (var p in Team(2)) PlayerEvents.Change(p, RoleTypeId.ChaosConscript);
Timing.Advance(.8f);
Check(group.Take(7).All(p=>p.Hints.Count>0), "automatic reinforcements");
Check(SpeakerToy.List.Count == 1, "shared track for seven players");
var shared = SpeakerToy.List.Single().Transmitter;
Check(group.Take(7).All(p => shared.ValidPlayers!(p)), "all viewers");
Check(!shared.ValidPlayers!(group[7]), "other role excluded");
Timing.Advance(15.27f, 19);
string roster = group[0].Hints.Last();
Check(group.Take(4).All(p => roster.Contains(p.Nickname) && p.Hints.Last() == roster), "four synchronized names");
Check(!roster.Contains("天台") && !roster.Contains("风雪"), "extra member and opponent excluded");
Check(group[4].Hints.Last().Contains("天台") && !group[4].Hints.Last().Contains("北岸"), "fifth member separate");
Check(group[5].Hints.Last().Contains("b零度") && !group[5].Hints.Last().Contains("北岸"), "second team isolated");
PlayerEvents.Die(group[3]);
Check(!shared.ValidPlayers!(group[3]) && shared.ValidPlayers!(group[1]), "death");
int leaveCount = group[2].Hints.Count;
PlayerEvents.Leave(group[2]);
Check(group[2].Hints.Count == leaveCount && !shared.ValidPlayers!(group[2]), "no hint to departing player");
PlayerEvents.Change(group[0], RoleTypeId.Scientist);
Check(!shared.ValidPlayers!(group[0]), "change");
Check(Stop("team","1"), "stop team");
Check(shared.IsPlaying && shared.ValidPlayers!(group[6]), "other team unaffected");
Timing.Advance(7, 4);
Check(SpeakerToy.List.Count == 0 && group[6].Hints.Last() != "", "natural end at low FPS without wiping foreign hints");
ClearHistory();
Check(Play("team","6"), "manual team");
Check(!Play("team","6"), "no duplicate");
Timing.Advance(1);
Check(Team(2).All(p => p.Hints.Count != 0) && Team(1).All(p=>p.Hints.Count == 0), "correct group");
Check(Play("all"), "fill remaining");
Timing.Advance(1);
Check(group.Take(8).All(p=>p.Hints.Count>0) && group.Skip(8).All(p=>p.Hints.Count==0), "all ready humans");
Check(SpeakerToy.List.Count == 2, "offset tracks");
Check(Stop("all") && !Stop("all"), "stop all idempotent");
Check(SpeakerToy.List.Count == 0, "no stray speakers");
Check(Logger.Warnings.Count == 0, "normal flow clean");

plugin.Config.VolumePercent = 0;
ClearHistory();
plugin.Config.ShowNicknames = false;
Check(Play("1"), "muted manual");
Timing.Advance(16.7f, 13);
Check(!p1.Hints.Last().Contains("北岸") && names.All(p1.Hints.Last().Contains), "anonymous casts");
Check(SpeakerToy.List.Count == 0, "muted");
ServerEvents.Wait();
ClearHistory();

var hsm = PlayerDisplay.Instance = new();
var foreign = new Hint { Id = "foreign", Text = "保留" };
hsm.AddHint(foreign);
Check(Play("1"), "HSM");
Timing.Advance(1.2f);
Check(hsm.Hints.Count > 8 && hsm.Hints.All(h=>h==foreign || h.Id.StartsWith("fogin_")), "slot creation");
Check(p1.Hints.Count == 0 && hsm.Hints.Any(h => h.Text.Contains("海岸线")), "HSM only");
Timing.Advance(16);
Check(hsm.Hints.Count <= 37 && names.All(n=>hsm.Hints.Any(h=>!h.Hide && h.Text.Contains(n))), "HSM reuse");
Check(Stop("1") && hsm.Hints.SetEquals(new[] {foreign}) && !foreign.Hide, "remove only own slots");
hsm.Fail = true;
Check(Play("1"), "failed HSM starts");
Timing.Advance(1);
Check(p1.Hints.Count > 0 && hsm.Hints.Count == 1, "native fallback");
ServerEvents.End();
PlayerDisplay.Instance = null;
plugin.Config.VolumePercent = 40;
ClearHistory();
p1.Throw = true;
Check(Play("team","1"), "fault setup");
Timing.Advance(1f);
Check(!Stop("1") && group[1].Hints.Count > 0, "isolate broken client");
p1.Throw = false;
ServerEvents.Stop();
Check(SpeakerToy.List.Count == 0, "shutdown");
var external = SpeakerToy.GetTransmitter(240);
external.ValidPlayers = _ => false;
Check(Play("1"), "reserved channel");
Timing.Advance(1.1f);
var output = SpeakerToy.List.Single();
Check(output.ControllerId != 240, "reserved channel preserved");
output.Transmitter.ValidPlayers = _ => false;
Timing.Advance(.2f);
Check(output.IsDestroyed && output.Transmitter.IsPlaying && output.Transmitter.ValidPlayers != null, "ownership changed");
output.Transmitter.Stop(); output.Transmitter.ValidPlayers = null;
external.ValidPlayers = null;
ServerEvents.Restart();
for (int i = 1; i <= 7; i++)
{
    Check(Play(i.ToString()), "stream load");
    Timing.Advance(.11f);
}
Timing.Advance(.8f);
Check(SpeakerToy.List.Count == 6 && group[6].Hints.Last() != "", "track cap retains picture");
plugin.Disable();
Check(SpeakerToy.List.Count == 0 && Timing.Loop == null && FogPlugin.Active == null, "unload");
Check(ServerEvents.Detached && PlayerEvents.Detached, "unsubscribe");
Check(!Run(cmd,sender), "command disabled");
checks += StageChecks.Run();
checks += WaveChecks.Run();
Console.WriteLine($"PASS: {checks} checks. Expected simulated warning paths: {Logger.Warnings.Count}.");
