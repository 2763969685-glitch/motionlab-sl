using System;
using System.IO;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using UnityEngine;

namespace NtfDropIntro;

// Exercise the production coordinator, seats, stage, audio and HUD against local
// test doubles. This does not simulate Mirror packets or an actual Unity client.
internal static class RuntimeChecks
{
    private static readonly NtfService Service = new();
    private static int _checks;
    private static void Check(bool value, string name)
    {
        _checks++;
        if (!value) throw new Exception(name + Environment.NewLine + string.Join(Environment.NewLine, Logger.Messages));
    }

    private static double Now => Time.realtimeSinceStartupAsDouble;
    private static void Advance(double seconds) => Service.Tick(Time.realtimeSinceStartupAsDouble += seconds);
    private static void Changed(Player p) => Service.Changed(new() { Player = p }, true);
    private static void Wave(RespawnWave wave, params Player[] players) =>
        ServerEvents.WaveRespawned!(new() { Wave = wave, Players = players });
    private static bool Command(Player p, params string[] args) => Service.Command(p, args, out _);
    private static bool AtOrigin(Player p) => (p.Position - new Vector3(2,5,9)).sqrMagnitude < 0.001f;
    private static bool Restored(Player p) => AtOrigin(p) && p.LookRotation.y == 89 && p.Gravity.y == -24 &&
        !p.Has<Invisible>() && !p.Has<Ensnared>() && !p.IsGodModeEnabled && p.IsSpectatable && p.CurrentItem != null;
    private static bool AtSeat(Player p) => (p.Position - Stage.Eye).sqrMagnitude < 1f && p.Has<Invisible>() &&
        p.Has<Ensnared>() && !p.IsSpectatable && p.IsGodModeEnabled && p.Gravity.y == 0 && p.CurrentItem == null;
    private static bool Clean => AdminToy.Live.Count == 0 && DisplayView.Shown.Count == 0 &&
        Physics.Pairs.Count == 0 && PlayerEvents.ValidatedVisibility == null;

    private static double Launch(Player p)
    {
        for (int i = 0; i < 180 && !DisplayView.Shown.Contains(p); i++) Advance(0.02);
        Check(DisplayView.Shown.Contains(p) && AtOrigin(p) && SpeakerToy.List.Count() == 1, "mask and speaker before teleport");
        Advance(0.06);
        Check(AtSeat(p), "viewer admitted");
        return Now;
    }

    private static void CheckStage(bool compact)
    {
        using var stream = File.OpenRead("assets/NtfDrop.stage");
        var clip = new Stage.Clip(stream);
        using var stage = new Stage(clip, compact);
        int first = 0, last = Stage.FrameAt(NtfHud.WhiteFlashPeak);
        bool Played(int f) => !compact || f <= 65 || f >= 172;
        Check(Enumerable.Range(0, Stage.Frames).Where(f => clip.Cut[f]).SequenceEqual(
            new[] {20, 41, 57, 58, 60, 62, 66, 113, 166, 252, 271, 364, 434}),
            "shot boundaries must be hard cuts");
        var groups = Enumerable.Range(0,clip.Groups)
            .Where(g => Enumerable.Range(first, last - first).Any(f => Played(f) && clip.Poses[f,g].Scale > 0f)).ToArray();
        int parts = clip.Parts.Count(p => groups.Contains(p.Group));
        while (!stage.Ready)
        {
            int old = AdminToy.Live.Count;
            stage.Build(34);
            Check(AdminToy.Live.Count - old <= 34, "build budget");
        }
        stage.CheckBeforeAdmission();
        Check((Stage.Eye - new Vector3(188,384,-206)).sqrMagnitude > 300f * 300f, "independent GOC stage location");
        RelativePositioning.RelativePosition.ForceOutOfRange = true;
        bool rejected = false;
        try { stage.CheckBeforeAdmission(); }
        catch (InvalidOperationException) { rejected = true; }
        finally { RelativePositioning.RelativePosition.ForceOutOfRange = false; }
        Check(rejected, "lost relative-position bounds abort admission");
        int total = groups.Length + parts + clip.LightCount + 2;
        Check(AdminToy.Live.Count + 1 == total && total <= 650, "stage count including waypoint and speaker");
        var lamps = AdminToy.Live.OfType<LightSourceToy>().ToArray();
        var roots = AdminToy.Live.OfType<PrimitiveObjectToy>().Where(t => !t.IsStatic).ToArray();
        Check(roots.Length == groups.Length && lamps.Length == clip.LightCount, "active roots and lamps");
        int initialWrites = roots.Sum(r => r.PoseWrites);
        var rootIndex = groups.Select((g, i) => (g,i)).ToDictionary(pair => pair.g, pair => pair.i);
        float maxDrift = 0;
        for (int f = first; f < last; f++)
        {
            if (!Played(f)) continue;
            stage.Seek(f / (float)Stage.Fps);
            for (int i = 0; i < lamps.Length; i++)
            {
                var sent = lamps[i];
                var key = clip.Lights[f,i];
                float tol = f == first || clip.Cut[f] || (compact && f == 172) ? 0f : 0.0201f;
                Check(Math.Abs(sent.Intensity - key.Intensity) <= tol, $"lamp intensity {f}/{i}");
                if (key.Intensity == 0f) continue;
                Check((sent.Position - (Stage.Eye + key.Position)).sqrMagnitude <= 0.00011f &&
                    Math.Abs(sent.Range - key.Range) <= 0.051f &&
                    Math.Abs(sent.Color.r - key.Color.r) + Math.Abs(sent.Color.g - key.Color.g) +
                    Math.Abs(sent.Color.b - key.Color.b) <= 0.0151f, $"lamp transform/color {f}/{i}");
            }
            for (int i = 0; i < groups.Length; i++)
            {
                int g = groups[i];
                if (clip.Poses[f,g].Scale == 0) continue;
                var root = roots[i];
                var worldPos = root.Position;
                var worldRot = root.Rotation;
                if (clip.Parent[g] >= 0)
                {
                    var parent = roots[rootIndex[clip.Parent[g]]];
                    Check(root.Parent == parent.Transform && parent.Parent == null, "one-level rig parent");
                    worldPos = parent.Position + parent.Rotation * worldPos;
                    worldRot = parent.Rotation * worldRot;
                }
                else Check(root.Parent == null, "free root has no parent");
                var expected = clip.Poses[f,g];
                // A client must not ease the transport across a focal jump.
                // Require immediate transforms on each moving, visible root.
                if (clip.Cut[f] && f > 0 && clip.Parent[g] < 0 &&
                    clip.Poses[f-1,g].Scale > 0 && (expected.Position-clip.Poses[f-1,g].Position).sqrMagnitude > .001f)
                    Check(root.MovementSmoothing == 0,$"cut smoothing {f}/{g}");
                var drift = (worldPos - (Stage.Eye + expected.Position)).sqrMagnitude;
                maxDrift = Math.Max(maxDrift, drift);
                Check(drift < 0.000004f && Math.Abs(Quaternion.Dot(worldRot, expected.Rotation)) > .999998f,
                    $"reconstructed pose {f}/{g}, parent {clip.Parent[g]}, mm={Math.Sqrt(drift)*1000}, dot={Math.Abs(Quaternion.Dot(worldRot, expected.Rotation))}");
                var key = clip.At(f,g);
                var pos = roots[i].Parent == null ? Stage.Eye + key.Position : key.Position;
                Check((roots[i].Position - pos).sqrMagnitude < 0.000001f &&
                    Math.Abs(Quaternion.Dot(roots[i].Rotation,key.Rotation)) > 0.999f &&
                    Math.Abs(roots[i].Scale.x - key.Scale) <= 0.0001f, $"active pose {f}/{g}");
            }
        }
        Console.WriteLine($"Maximum reconstructed root position error: {Math.Sqrt(maxDrift)*1000:F3} mm");
        Console.WriteLine($"Root transform writes, excluding build and teardown: {roots.Sum(r => r.PoseWrites) - initialWrites}");
        var snapshot = roots.Select(r => r.Position).ToArray();
        stage.Seek(21.9f);
        Check(roots.Select(r => r.Position).SequenceEqual(snapshot), "no post-handoff stage updates");
        while (!stage.Teardown(36)) { }
        Check(Clean, "stage teardown");
        Console.WriteLine($"compact {compact}, {Enumerable.Range(0,last).Count(Played)} stage keys, roots {groups.Length}, parts {parts}, " +
            $"lights {clip.LightCount}, + waypoint + speaker = {total}/650");
    }

    private static void CheckWide(bool compact)
    {
        using var stream = File.OpenRead("assets/NtfDrop.stage");
        var clip = new Stage.Clip(stream);
        using var stage = new Stage(clip, compact, true);
        while (!stage.Ready) stage.Build(34);
        var actors = AdminToy.Live.OfType<PrimitiveObjectToy>().Where(t=>!t.IsStatic).ToArray();
        bool[] active = clip.ActiveGroups(compact);
        var roots = Enumerable.Range(0,clip.Groups).Where(i=>active[i])
            .Select((g,i)=>(g,i)).ToDictionary(pair=>pair.g,pair=>actors[pair.i]);
        int body = clip.Parts.Single(p=>p.Kind==2 && Math.Abs(p.Position.z+7.186f)<.001f).Group;
        var tips = clip.Parts.Where(p=>p.Kind==2 && Math.Abs(Math.Abs(p.Position.x)-12.34f)<.001f).ToArray();
        Check(tips.Length==2 && clip.Parent[body]<0,"wide transport identifiers");
        static Vector3 Point(PrimitiveObjectToy t, Vector3 p) =>
            t.Position + t.Rotation * new Vector3(t.Scale.x*p.x,t.Scale.y*p.y,t.Scale.z*p.z);
        Vector3 View(int g,Vector3 local)
        {
            Vector3 p=Point(roots[g],local);
            if(clip.Parent[g]>=0) p=Point(roots[clip.Parent[g]],p);
            return p-Stage.Eye;
        }
        double Span()
        {
            var x=tips.Select(part=>{
                var p=View(part.Group,part.Position);
                return .5+.5*p.x/(p.z*Math.Tan(75*Math.PI/360)*16/9);
            }).ToArray();
            return x.Max()-x.Min();
        }
        var tip=new Vector3(0,-.22f,-8f);
        double before=0;
        for(int i=0;i<66;i++)
        {
            stage.Seek(i/20f);
            var ship=clip.Poses[i,body];
            Check((View(body,tip)-(ship.Position+ship.Rotation*tip)).sqrMagnitude<.000006f,"wide tip drift");
            Check(Math.Abs(roots[body].Scale.z-1f)<.0001f,"wide depth correction");
            var span=Span();
            if(i==19)before=span;
            if(i==20)Check(span/before>2.55 && span/before<2.68,"wide first step");
            if(i==41)
            {
                Check(span>1.08 && span<1.16,"wide tips out of frame");
                Console.WriteLine($"75 deg wide setup: {before:P2} at 0.95s, {span:P2} at 2.05s");
            }
        }
        stage.Seek(compact?8.60f:3.30f);
        stage.Seek(18.20f);
        foreach (var pair in roots)
        {
            var p=clip.Poses[364,pair.Key];
            if(p.Scale>0f)
                Check(Math.Abs(pair.Value.Scale.x-p.Scale)<.001f && Math.Abs(pair.Value.Scale.y-p.Scale)<.001f,"wide leaked into chase");
        }
        while (!stage.Teardown(36)) { }
        Check(Clean, "wide rig cleanup");
    }

    private static void CheckWave()
    {
        var squad = Enumerable.Range(0,12).Select(i => new Player { Role = (RoleId)(i % 4) }).ToArray();
        var captain = squad[0];
        var disabled = new Player();
        var other = new Player();
        var cancelled = new Player();
        var custom = new Player { Role = RoleId.CustomRole };
        var goc = new Player { Role = RoleId.NtfSpecialist, CustomInfo = "GOC · 奇术打击二组" };
        var leader = new Player { Role = RoleId.NtfCaptain };
        var protectedRole = new Player();
        protectedRole.EnableEffect<Invisible>(1,60,false);
        cancelled.RoleBase.ServerSpawnReason = "RemoteAdmin";
        Check(!Command(captain,"compact") && !Command(captain,"mode","compact"), "preview permissions");
        Check(!Command(captain,"lens","wide"), "wide switch requires preview permissions");
        Check(Command(disabled,"off"), "opt out");
        Changed(other);
        Wave(new RespawnWave(),other);
        Changed(other);
        foreach (var p in squad) Changed(p);
        Wave(new MtfWave(),squad.Concat(new[]{captain,disabled,cancelled,custom,protectedRole,goc,leader}).ToArray());
        var pending = new Player();
        Changed(pending);
        Command(pending,"skip");
        Wave(new MtfWave(), pending);
        Advance(0.03);
        Changed(captain);
        Service.Left(squad[11]);
        Advance(0.44); // Let the first roster and canvases be prepared.
        leader.CustomInfo = "GOC · 奇术打击二组队长";
        double start = Launch(captain);
        Check(DisplayView.Shown.SetEquals(squad.Take(11)) && squad.Take(11).All(AtSeat), "only eligible MTF viewers");
        Check(Restored(goc) && Restored(leader), "GOC excluded including delayed assignment");
        var roster = (SquadRoster)typeof(NtfService).GetField("_roster",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Service);
        Check(roster.TotalCount == 11 && roster.IndexOf(leader) < 0, "frozen roster excludes late GOC assignment");
        Check(Physics.Pairs.Count == 55 && protectedRole.Has<Invisible>(), "eleven seats and existing protection");
        var tx = SpeakerToy.GetTransmitter(SpeakerToy.List.Single().ControllerId);
        var soundtrack = tx.AudioClipSamples.Peek();
        Check(tx.IsPlaying && tx.FirstSample == 0 && tx.ValidPlayers!(captain) && !tx.ValidPlayers!(other), "full audio scope");
        Check(tx.AudioClipSamples.Peek().Max(x => Math.Abs(x))*1.414214f < 0.641f, "encoder headroom");
        var visibility = new LabApi.Events.Arguments.PlayerEvents.PlayerValidatedVisibilityEventArgs { Player = captain, Target = squad[1] };
        PlayerEvents.ValidatedVisibility!(visibility);
        Check(!visibility.IsVisible, "mutual invisibility");
        Changed(captain);
        Advance(1.35);
        PlayerEvents.Dying!(new() { Player = captain, IsAllowed = false });
        PlayerEvents.ChangingRole!(new() { Player = captain, IsAllowed = false });
        Check(AtSeat(captain), "previously cancelled event leaves viewer alone");
        Check(Command(squad[1],"skip") && Restored(squad[1]) && !tx.ValidPlayers!(squad[1]), "personal skip restores player and audio");
        PlayerEvents.Dying!(new() { Player = squad[2] });
        PlayerEvents.Death!(new() { Player = squad[2] });
        Check(Restored(squad[2]), "death cleanup is idempotent");
        PlayerEvents.ChangingRole!(new() { Player = squad[3] });
        Check(Restored(squad[3]), "pre-change restore");
        squad[3].LifeId++;
        squad[3].Position = Vector3.one;
        Changed(squad[3]);
        squad[4].Connection = null;
        Service.Left(squad[4]);
        squad[5].Position = Vector3.zero;
        squad[6].EnableEffect<Invisible>(1,90,false);
        Advance(0.05);
        Check(squad[3].Position.y == 1 && squad[5].Position.y == 0 && !squad[5].IsGodModeEnabled, "respect replacement and external teleport");
        Check(squad[6].Has<Invisible>() && !squad[6].Has<Ensnared>() && !squad[6].IsGodModeEnabled, "preserve replacement effect");
        Check(Physics.Pairs.Count == 10 && AtSeat(captain) && !tx.ValidPlayers!(squad[4]), "remaining five still seated");
        squad[7].RefuseMoves = 1;
        Advance(start + NtfHud.WhiteFlashPeak + 0.002 - Now);
        Check(Restored(squad[7]), "failed return retried on release");
        Check(AtOrigin(captain) && !captain.Has<Invisible>() && captain.IsGodModeEnabled && captain.Has<Ensnared>(), "protected flash handoff");
        visibility.IsVisible = true;
        visibility.Target = squad[8];
        PlayerEvents.ValidatedVisibility!(visibility);
        Check(visibility.IsVisible, "mutual visibility after live handoff");
        Advance(start + 22.06 - Now);
        Check(Restored(captain) && !tx.IsPlaying && tx.ValidPlayers == null, "unlock and release private channel");
        for (int i = 0; i < 22; i++) Advance(0.05);
        Check(Clean, "last departure cleans up");
        Wave(new MtfWave(),captain);
        Advance(0.5);
        Check(Clean, "same-life duplicate blocked");

        Service.Left(disabled);
        disabled.Connection = new object();
        disabled.LifeId++;
        disabled.RoleBase.ServerSpawnReason = "RespawnMiniwave";
        captain.Admin = true;
        Check(Command(captain,"lens") && !Command(captain,"lens","unknown"), "lens query and invalid variant");
        Check(Command(captain,"lens","wide"), "wide switch");
        Check(Command(captain,"mode","compact"), "admin mode");
        Wave(new MiniMtfWave(),disabled);
        Changed(disabled);
        Launch(disabled);
        Check(AdminToy.Live.OfType<PrimitiveObjectToy>().Any(t=>!t.IsStatic && t.Scale.x>1.32f), "wide preset enabled");
        Check(Command(captain,"lens","standard"), "default lens for next wave");
        Check(tx.FirstSample == 0 && tx.ValidPlayers!(disabled), "miniwave starts on aircraft");
        var shortMix = tx.AudioClipSamples.Peek();
        Check(shortMix.Length == 802400 && soundtrack.Length == 1058400, "compact edit splice");
        for (int i = 0; i < 2880; ++i)
        {
            double x = i / 2879d;
            double w = x*x*(3-2*x);
            double mix = (1-w)*soundtrack[155360+i]+w*soundtrack[411360+i];
            Check(Math.Abs(shortMix[155360+i]-mix) < .000001, "centered crossfade");
        }
        Check(shortMix.Take(156800-1440).SequenceEqual(soundtrack.Take(156800-1440)), "compact opening preserved");
        Check(shortMix.Skip(156800+1440).SequenceEqual(soundtrack.Skip(412800+1440)), "compact remainder in sync");
        int ServiceFrame() => (int)typeof(NtfService).GetField("_shown",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Service);
        Advance(1.75);
        Check(ServiceFrame() == 35, "plane occupies both edits");
        Advance(1.51);
        Check(ServiceFrame() == 65, "compact holds covered nose and skips cabin");
        Advance(.015);
        Check(ServiceFrame() == 172 && AtSeat(disabled), "compact hard cut to aisle");
        Advance(16.73-3.275);
        Check(Restored(disabled), "compact finish");
        Service.Reset();
        Check(Clean, "reset while retiring");
        var delayed = new Player();
        var teammate = new Player();
        Wave(new MtfWave(), delayed, teammate);
        Launch(delayed);
        delayed.CustomInfo = "GOC · 奇术打击二组队长";
        Advance(0.1);
        Check(Restored(delayed) && AtSeat(teammate), "GOC assigned during playback releases only that player");
        Service.Reset();
        Check(Clean && Restored(teammate), "teammate cleanup after GOC change");
        Check(Service.TryBeginNtf(goc), "explicit API accepts GOC when requested");
        Launch(goc);
        Advance(0.1);
        Check(AtSeat(goc), "explicit API GOC player stays in preview");
        Service.Reset();
        Check(Clean && Restored(goc), "explicit API cleanup");
    }

    private static void CheckEditClock()
    {
        foreach (bool compact in new[]{false,true})
        {
            int length = compact ? 1003 : 1323;
            for (int frame = 0; frame < length; ++frame)
            {
                float real = frame / 60f;
                int source = Stage.FrameAt(NtfHud.SourceTime(real, compact));
                int expected = (frame + (compact && frame >= 196 ? 320 : 0)) / 3;
                int displayed = Stage.PlaybackKey(NtfHud.SourceTime(real,compact));
                int presented = frame == 174 ? 57 : frame == 179 ? 60 : expected;
                Check(displayed == presented, $"Aperture phase mismatch at {frame} compact={compact}");
                Check(source == expected, $"60 Hz to 20 Hz mapping at {frame} compact={compact}");
            }
            int samples = (int)Math.Round((Stage.Duration - (compact ? NtfHud.CompactOffset : 0f))*48000);
            Check(samples == length * 800, "one video frame equals 800 audio samples");
            var roster = SquadRoster.CreatePreviewSample();
            var hud = NtfHud.Build(roster,roster.IndexOf("me"),compact);
            bool Covered(float t)
            {
                hud.Seek(t);
                return hud.Nodes.Any(n => n.Parent == -1 && n.Color.Length>0 && n.W==1920 &&
                    n.H==1080 && n.X==0 && n.Y==0 && n.Alpha >= .9999f);
            }
            Check(!Covered(.95f) && !Covered(1f) && !Covered(2.05f) && !Covered(3.10f),
                "both pushes and the final full nose must be visible");
            Check(Covered(3.15f) && Covered(3.25f) &&
                Covered(compact ? NtfHud.CompactResume : NtfHud.CabinCut), "covered aperture cut");
            Check(Covered(18.2f) && !Covered(19f) && Covered(21.65f) && Covered(21.70f)
                && Covered(21.75f) && !Covered(22.05f), "rear exterior and live handoff");
            var title = hud.Nodes.First(n=>n.Content=="SITE-02" && n.Color=="#F1F7F9");
            hud.Seek(18.8f);
            float start = title.Font;
            hud.Seek(20.9f);
            Check(title.Font > start*1.65f,"title passes overhead");
            hud.Seek(18.8f);
            Check(title.Font == start,"reversible title scale");
        }
    }

    private static void CheckReentry()
    {
        var p = new Player { IsGodModeEnabled = true, IsSpectatable = false };
        Changed(p);
        Launch(p);
        Command(p,"stop");
        Check(AtOrigin(p) && p.IsGodModeEnabled && !p.IsSpectatable, "preserve pre-existing flags");
        Service.Reset();
        var interrupted = new Player();
        interrupted.Moved = () => { interrupted.Moved = null; Service.Stop(interrupted); };
        var survivor = new Player();
        Check(Service.TryBeginNtf(interrupted) && Service.TryBeginNtf(survivor), "server API queue");
        var lateDeath = new Player();
        var leaving = new Player();
        Check(Service.TryBeginNtf(lateDeath) && Service.TryBeginNtf(leaving), "fallback cleanup queue");
        Launch(survivor);
        lateDeath.IsAlive = false;
        PlayerEvents.Death!(new() { Player = lateDeath });
        Service.Left(leaving);
        foreach (var old in new[]{lateDeath,leaving})
            Check(old.Gravity.y == -24 && !old.IsGodModeEnabled && !old.Has<Ensnared>() &&
                !old.Has<Invisible>() && old.IsSpectatable, "late cleanup restores owned controls");
        Check(Restored(interrupted) && DisplayView.Shown.SetEquals(new[]{survivor}), "stop during teleport rolls back");
        ServerEvents.RoundEnded!(new());
        Check(Clean && Restored(survivor), "round reset");
        Check(Service.TryBeginNtf(survivor), "explicit preview after cleanup");
        Advance(0.48);
        Check(AdminToy.Live.Count > 0 && !DisplayView.Shown.Any(), "no HUD during partial build");
        Service.Disable();
        Check(Clean && ServerEvents.WaveRespawned == null && PlayerEvents.ChangingRole == null, "disable during build");
    }

    public static int Main()
    {
        try
        {
            Service.Enable();
            CheckEditClock();
            CheckStage(false);
            CheckStage(true);
            CheckWide(false);
            CheckWide(true);
            CheckWave();
            CheckReentry();
            Check(Logger.Messages.Count == 2, "only expected rejected teleport and re-entrant stop logged");
            Console.WriteLine($"PASS {_checks} offline assertions. Unity and Mirror client behavior requires a live server.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { Service.Disable(); }
    }
}
