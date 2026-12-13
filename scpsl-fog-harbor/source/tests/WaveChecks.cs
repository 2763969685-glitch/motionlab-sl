using System;
using System.Linq;
using System.Threading;
using CommandSystem;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using Mirror;
using NetworkManagerUtils.Dummies;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using TandemEntry;
using UnityEngine;

// 只从游戏事件发起增援。通过玩家、联网物件和音频的公开状态判断是否真的看到实景。
internal static class WaveChecks
{
    private static readonly RoleTypeId[] Roles =
        { RoleTypeId.NtfCaptain, RoleTypeId.NtfSergeant, RoleTypeId.NtfSpecialist, RoleTypeId.NtfPrivate };

    private static Vector3 Spawn(int id) => new(id * .125f, 3, 12 - id * .05f);
    private static Vector3 Gravity(int id) => new(0, -16 - id % 4, 0);
    private static Vector2 Look(int id) => new(id % 8, id % 160);

    private static Player Make(int id, int team = 1)
    {
        var p = new Player(id, $"队员{id}", team)
        {
            Position = Spawn(id), LookRotation = Look(id), Gravity = Gravity(id),
            IsGodModeEnabled = id % 4 == 0, IsSpectatable = id % 5 != 0
        };
        p.Camera.localPosition = p.Position + Vector3.up * .65f;
        Player.List.Add(p);
        return p;
    }

    private static bool Home(Player p) => p.Position.Equals(Spawn(p.PlayerId)) &&
        p.LookRotation.Equals(Look(p.PlayerId)) && p.Gravity.Equals(Gravity(p.PlayerId)) &&
        p.Hold.Intensity == 0 && p.IsGodModeEnabled == (p.PlayerId % 4 == 0) && p.IsSpectatable == (p.PlayerId % 5 != 0);

    private static bool Seated(Player p) => !p.IsDestroyed && p.Position.y > 250 &&
        p.IsGodModeEnabled && !p.IsSpectatable && p.Hold.Intensity > 0 && p.Gravity.Equals(Vector3.zero);

    private static bool Command(Player p, params string[] args) =>
        new PlayerCommand().Execute(new ArraySegment<string>(args), new Sender(p), out _);
    private static bool Skip(Player p) => Command(p, "stop");
    private static CharacterController Body(Player p) => ((IFpcRole)p.RoleBase).FpcModule.CharController;
    private static bool Ignored(Player a, Player b) => Physics.GetIgnoreCollision(Body(a), Body(b));
    private static Player[] Cast() => Player.List.Where(p => p.IsDummy).ToArray();
    private static int Sets() => AdminToy.List.OfType<WaypointToy>().Count();
    private static bool Clear() => !AdminToy.List.Any() && !Cast().Any() && !NetworkServer.connections.Any();
    private static void SpawnWave(Player[] players, RoleChangeReason reason = RoleChangeReason.Respawn)
    {
        for (int i = players.Length - 1; i >= 0; i--)
            PlayerEvents.Change(players[i], Roles[i % Roles.Length], reason);
    }

    internal static int Run()
    {
        int checks = 0;
        void Test(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException($"Wave check {checks + 1}: {detail}");
            checks++;
        }

        var previous = Player.List.ToArray();
        Player.List.Clear();
        var plugin = new FogPlugin();
        plugin.Enable();
        try
        {
            Test(plugin.Config.AutoPlay && plugin.Config.EnableCaptainStage, "automatic full stage is the default");
            Test(!Round.IsLocked && SpeakerToy.List.Count == 0 && Clear(), "starts in a normal round");
            var crew = Enumerable.Range(110, 6).Select(id => Make(id)).ToArray();
            var outsider = Make(120, 2);
            var incumbent = Make(121);
            var skipped = Make(122);
            var pending = Make(123);
            var npc = Make(124);
            npc.IsPlayer = false;
            var held = new Item();
            crew[1].Items.Add(held);
            crew[1].CurrentItem = held;
            Physics.IgnoreCollision(Body(crew[1]), Body(crew[4]), true);
            PlayerEvents.Change(outsider, RoleTypeId.ChaosConscript);
            PlayerEvents.Change(incumbent, RoleTypeId.NtfCaptain, RoleChangeReason.RemoteAdmin);
            PlayerEvents.Change(npc, RoleTypeId.NtfCaptain);
            PlayerEvents.Change(skipped, RoleTypeId.NtfSergeant);
            PlayerEvents.Change(pending, RoleTypeId.NtfPrivate);
            Test(Skip(skipped), "skip before seating");
            PlayerEvents.Change(pending, RoleTypeId.Scientist, RoleChangeReason.RemoteAdmin);
            SpawnWave(crew[..3]);
            Timing.Advance(.22f);
            foreach (var p in crew.Skip(3)) PlayerEvents.Change(p, RoleTypeId.NtfPrivate);
            ServerEvents.Wave(crew.Append(skipped).Append(outsider).Append(npc).ToArray());
            Test(Clear() && crew.All(Home), "coalesce same wave before allocating");
            var roles = crew.Select(p => p.Role).ToArray();
            var lives = crew.Select(p => p.LifeId).ToArray();
            Timing.Advance(.62f);
            Test(crew.All(Seated) && Sets() == 1, "all NTF ranks seated on a single stage without RA");
            Test(crew.All(p => p.Hints.LastOrDefault()?.Contains(".fogin stop") == true), "personal skip during preroll");
            Test(new[]{outsider, incumbent, skipped, pending, npc}.All(Home), "opponents, existing NTF, skips, NPC and changed lives excluded");
            Test(!Round.IsLocked && AdminToy.List.Count > 60, "live round continues with the full exterior");
            Test(crew[1].CurrentItem == null && crew[1].Items.Contains(held) && !PlayerEvents.Equip(crew[1], held),
                "stowed inventory is protected during the show");
            Test(crew.All(p => crew.All(q => p == q || !PlayerEvents.Visible(p,q))), "other viewers cannot block the lens");
            Test(crew.All(p => crew.All(q => p == q || Ignored(p,q))) &&
                crew.All(p => !Ignored(p,incumbent)), "collision filtering is confined to shared seats");
            Test(!PlayerEvents.Visible(crew[0], outsider, false), "preserve other plugins' visibility veto");
            Test(!Command(crew[0]), "no simultaneous private preview");
            Timing.Advance(1.53f);
            for (int i = 0; i < 100 && !SpeakerToy.List.Any(); i++)
            {
                Thread.Sleep(10);
                Timing.Advance(.001f);
            }
            Test(SpeakerToy.List.Count == 1 && SpeakerToy.List.Single().Transmitter.IsPlaying, "one shared score");
            var track = SpeakerToy.List.Single().Transmitter;
            Test(crew.All(p => track.ValidPlayers!(p)) && !track.ValidPlayers!(outsider) &&
                !track.ValidPlayers!(incumbent) && !track.ValidPlayers!(skipped), "audio only to wave");
            Test(crew.All(p => p.Hints.Last().Contains("海岸线以北")) && crew.Select(p => p.Hints.Last()).Distinct().Count() == 1,
                "synchronized approach");
            ServerEvents.Wave(crew);
            Timing.Advance(4.2f);
            var actors = Cast();
            Test(actors.Length == 4 && actors.All(p => p.Role == RoleTypeId.NtfCaptain && p.Cleared),
                "four real dummy roles for the whole wave");
            Test(crew.All(p => actors.All(q => PlayerEvents.Visible(p,q))) &&
                actors.All(p => p.Hints.Count == 0 && !track.ValidPlayers!(p)), "actors visible but never join audience");
            Test(!Round.IsLocked && Sets() == 1 && SpeakerToy.List.Count == 1, "no lock or duplicate stage on late wave event");
            Test(Command(crew[0], "minimal"), "per-viewer simplified HUD");
            Timing.Advance(5.5f);
            Test(crew.All(p => p.Hints.Last().Contains("九尾狐指挥官")) &&
                !crew[0].Hints.Last().Contains("COMMS") && crew[1].Hints.Last().Contains("COMMS"),
                "HUD preferences independent, same scene");
            Test(Command(crew[0], "full"), "restore full HUD");
            Timing.Advance(5.6f);
            string a = crew[0].Hints.Last(), b = crew[4].Hints.Last();
            Test(crew.Take(4).All(p => a.Contains(p.Nickname) && p.Hints.Last() == a && !b.Contains(p.Nickname)),
                "group-of-four nameplates independent of callback order");
            Test(crew.Skip(4).All(p => b.Contains(p.Nickname) && p.Hints.Last() == b && !a.Contains(p.Nickname)),
                "remaining viewers get separate nameplates");
            Test(crew.Select(p => p.Role).SequenceEqual(roles) && crew.Select(p => p.LifeId).SequenceEqual(lives) &&
                crew.All(p => !p.Cleared), "no role reset or inventory wipe for viewers");
            Test(actors.SequenceEqual(Cast()) && !Round.IsLocked, "same four actors through the group shot");
            Timing.Advance(4.1f);
            Test(Cast().Length == 0 && crew.All(Seated) && crew.All(p => p.Hints.Last().Contains("雾   港")),
                "harbor shot survives actor removal");
            Timing.Advance(1.8f);
            Test(Clear() && !Round.IsLocked && !SpeakerToy.List.Any() && crew.All(Home), "full run restores each viewer's spawn state");
            Test(crew.All(p => p.Hints.Any() && p.Hints.Last() != "") && new[]{outsider, incumbent, skipped, pending, npc}.All(p => !p.Hints.Any()),
                "HUD finished without wiping foreign hints and unrelated players untouched");
            Test(crew[1].CurrentItem == held && PlayerEvents.Equip(crew[1], held), "selected item restored");
            Test(crew.All(p => crew.All(q => p == q || PlayerEvents.Visible(p,q))), "no stale hidden viewers");
            Test(Ignored(crew[1], crew[4]) && crew.Sum(p => crew.Count(q => p != q && Ignored(p,q))) == 2,
                "restore only the collision pairs owned by this wave");
            Physics.IgnoreCollision(Body(crew[1]), Body(crew[4]), false);
            ServerEvents.Wave(crew);
            Timing.Advance(.85f);
            Test(Clear() && crew.All(Home), "duplicate notification after completion does not replay the same life");

            // 新生命可以再看。第一名退出、换角、离线或死亡均不应让其他人被迫退场。
            Round.IsLocked = true;
            SpawnWave(crew, RoleChangeReason.RespawnMiniwave);
            Timing.Advance(6.3f);
            Test(crew.All(Seated) && Cast().Length == 4 && Sets() == 1 && Round.IsLocked, "miniwave and existing lock");
            var miniTrack = SpeakerToy.List.Single().Transmitter;
            Test(Skip(crew[0]) && Home(crew[0]) && !Skip(crew[0]), "first viewer leaves only their own seat");
            Test(crew.Skip(1).All(p => !Ignored(crew[0],p)) && Ignored(crew[2],crew[5]),
                "unseat only detaches the leaver's collision pairs");
            Test(!miniTrack.ValidPlayers!(crew[0]) && crew.Skip(1).All(p => miniTrack.ValidPlayers!(p)) &&
                PlayerEvents.Visible(crew[0],crew[2]) && PlayerEvents.Visible(crew[2],crew[0]), "independent audio and visibility teardown");
            ServerEvents.Wave(crew);
            Timing.Advance(.8f);
            Test(Home(crew[0]) && crew.Skip(1).All(Seated) && Sets() == 1, "late event cannot replay a skipped life");
            crew[1].Items.Remove(held);
            held.IsDestroyed = true;
            PlayerEvents.Change(crew[1], RoleTypeId.Scientist, RoleChangeReason.RemoteAdmin);
            Test(Home(crew[1]) && crew[1].CurrentItem == null, "change role restores seat but never recreates removed items");
            PlayerEvents.Die(crew[2]);
            Test(Home(crew[2]) && !miniTrack.ValidPlayers!(crew[2]), "death drops only that seat");
            int sends = crew[3].Hints.Count;
            crew[3].IsDestroyed = true;
            PlayerEvents.Leave(crew[3]);
            Test(crew[3].Hints.Count == sends && !miniTrack.ValidPlayers!(crew[3]), "no sends after disconnect");
            crew[4].LifeId++;
            crew[4].Position = new Vector3(42, 19, 71);
            crew[4].Gravity = new Vector3(0,-13,0);
            Timing.Advance(.19f);
            Test(crew[4].Position.x == 42 && crew[4].Gravity.y == -13 && !miniTrack.ValidPlayers!(crew[4]),
                "never overwrite a replacement life");
            Test(Seated(crew[5]) && miniTrack.ValidPlayers!(crew[5]) && Cast().Length == 4, "last viewer keeps stage");
            Test(Skip(crew[5]) && Home(crew[5]) && Clear() && Round.IsLocked && !SpeakerToy.List.Any(), "last skip removes only owned resources");
            Round.IsLocked = false;

            var backup = Make(140);
            backup.Role = RoleTypeId.NtfPrivate;
            ServerEvents.Wave(backup);
            Timing.Advance(6.5f);
            Test(Seated(backup) && Cast().Length == 4, "wave event alone reaches full stage");
            var firstActors = Cast();
            var second = new[]{ Make(141), Make(142) };
            SpawnWave(second, RoleChangeReason.RespawnMiniwave);
            Timing.Advance(6.5f);
            Test(Seated(backup) && second.All(Seated) && Sets() == 2 && Cast().Length == 8, "overlapping waves both get complete scenes");
            Test((backup.Position - second[0].Position).sqrMagnitude > 1 && firstActors.All(x => Cast().Contains(x)),
                "independent studio positions without rewinding older wave");
            Test(SpeakerToy.List.Count == 2 && SpeakerToy.List.All(s => s.Transmitter.ValidPlayers!(backup) !=
                s.Transmitter.ValidPlayers!(second[0])), "isolated staggered tracks");
            Test(Skip(backup) && Home(backup) && second.All(Seated) && Cast().Length == 4 &&
                !Cast().Intersect(firstActors).Any() && SpeakerToy.List.Count == 1, "one show ends while the other continues");
            Timing.Advance(5.9f);
            Test(second.All(Seated) && Cast().Length == 4 && second.All(p => p.Hints.Last().Contains("九尾狐指挥官")),
                "the remaining show's coordinates stay valid after the older set is removed");
            ServerEvents.Restart();
            Test(Clear() && second.All(Home) && !Round.IsLocked && !SpeakerToy.List.Any(), "restart restores remaining seats");

            plugin.Config.VolumePercent = 0;
            AdminToy.FailAfter = 8;
            SpawnWave(second);
            Timing.Advance(2.3f);
            AdminToy.FailAfter = -1;
            Test(Clear() && !Round.IsLocked && second.All(Home), "failed exterior rolls back whole wave");
            Test(second.All(p => p.Hints.Last().Length > 0), "HUD fallback on setup failure");
            ServerEvents.End();
            DummyUtils.Budget = 2;
            SpawnWave(second);
            Timing.Advance(6.3f);
            DummyUtils.Budget = -1;
            Test(Clear() && second.All(Home) && !Round.IsLocked, "interrupted cast creation restores everyone");
            ServerEvents.Restart();

            plugin.Config.AutoRoles.Add("ChaosConscript");
            PlayerEvents.Change(outsider, RoleTypeId.ChaosConscript);
            Timing.Advance(2.2f);
            Test(Clear() && Home(outsider) && outsider.Hints.LastOrDefault()?.Length > 0,
                "explicitly configured non-NTF role gets HUD only");
            ServerEvents.Restart();

            // 不满足入席条件的玩家（含已有定身）降级为 HUD 而不被移动。另一个人的字幕故障也不应拆掉整组舞台。
            var flying = Make(150);
            var restricted = Make(151);
            var broken = Make(152);
            var intact = Make(153);
            flying.IsNoclipEnabled = true;
            restricted.Hold.Intensity = 2;
            SpawnWave(new[] { flying, restricted, broken, intact });
            Timing.Advance(6.4f);
            Test(Home(flying) && flying.Hints.LastOrDefault()?.Length > 0 &&
                restricted.Position.Equals(Spawn(151)) && restricted.Hold.Intensity == 2 && restricted.Hints.LastOrDefault()?.Length > 0 &&
                Seated(broken) && Seated(intact),
                "unavailable or already-ensnared viewers get HUD without displacing the wave");
            Test(Cast().Length == 4 && !Ignored(flying, intact) && PlayerEvents.Visible(flying, intact),
                "fallback viewers stay outside shared-seat overrides");
            broken.Throw = true;
            Timing.Advance(.9f);
            broken.Throw = false;
            Test(Home(broken) && !Ignored(broken, intact) && Seated(intact) && Cast().Length == 4,
                "single caption failure releases only the affected viewer");
            // F1: 外部传送、视角、重力与定身覆盖应全部保留
            intact.Position = new Vector3(11, 9, 7);
            intact.LookRotation = new Vector2(12, 44);
            intact.Gravity = new Vector3(0, -7, 0);
            intact.Hold.Intensity = 2;
            intact.Hold.Duration = 12f;
            Timing.Advance(.25f);
            Test(intact.Position.Equals(new Vector3(11, 9, 7)) && intact.LookRotation.Equals(new Vector2(12, 44)) &&
                intact.Gravity.Equals(new Vector3(0, -7, 0)) && intact.Hold.Intensity == 2 && !intact.IsGodModeEnabled && Clear(),
                "F1 external teleport, gaze, gravity and ensnare preserved on exit");
            Test(Skip(flying) && Skip(restricted) && restricted.Hold.Intensity == 2, "HUD fallback can still be skipped and preserves pre-existing restriction");
            ServerEvents.Restart();

            // F2: 外部解除定身应退出观察席
            var freed = Make(160);
            SpawnWave(new[] { freed });
            Timing.Advance(2.0f);
            Test(Seated(freed), "F2 seated before unfreeze");
            freed.DisableEffect<CustomPlayerEffects.Ensnared>();
            Timing.Advance(.25f);
            Test(Home(freed) && Clear(), "F2 external unfreeze exits seat promptly");
            ServerEvents.Restart();

            // F5: 连续错峰波次受 MaxConcurrentStages 上限约束，超出部分降级为轻量 HUD
            var waves = Enumerable.Range(170, 5).Select(id => Make(id)).ToArray();
            for (int w = 0; w < waves.Length; w++)
            {
                SpawnWave(new[] { waves[w] });
                Timing.Advance(.65f);
            }
            Timing.Advance(2.0f);
            Test(Sets() == 2 && Cast().Length <= 8 && waves.Take(2).All(Seated) && waves.Skip(2).All(p => Home(p) && p.Hints.Any()),
                "F5 concurrent stage cap bounds toys/dummies and falls back to HUD");
            ServerEvents.Restart();

            var large = Enumerable.Range(200, 24).Select(id => Make(id)).ToArray();
            SpawnWave(large);
            Timing.Advance(6.35f);
            Test(large.All(Seated) && Sets() == 1 && Cast().Length == 4 && AdminToy.List.Count < 310,
                "24 viewers share one stage and four captains");
            plugin.Disable();
            Test(large.All(Home) && Clear() && !Round.IsLocked && !SpeakerToy.List.Any(), "unload restores a full wave");
            Test(large.All(p => large.All(q => p == q || !Ignored(p,q))), "unload removes all pairwise overrides");
            Test(PlayerEvents.Detached && ServerEvents.Detached && Timing.Loop == null, "all wave handlers removed");
        }
        finally
        {
            if (FogPlugin.Active == plugin) plugin.Disable();
            Round.IsLocked = false;
            DummyUtils.Budget = AdminToy.FailAfter = -1;
            Player.List.Clear();
            Player.List.AddRange(previous);
        }
        Console.WriteLine($"Reinforcements: {checks} checks, whole waves and miniwaves.");
        return checks;
    }
}
