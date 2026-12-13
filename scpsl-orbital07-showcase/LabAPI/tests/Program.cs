using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using Orbital07;
using UnityEngine;
using Toy = LabApi.Features.Wrappers.PrimitiveObjectToy;

int checks = 0;
void Check(bool ok, string test)
{
    if (!ok) throw new Exception("Failed: " + test);
    checks++;
}
bool Near(float a, float b) => Math.Abs(a-b) < .00001f;
bool Same(Vector3 a, Vector3 b) => Near(a.x,b.x) && Near(a.y,b.y) && Near(a.z,b.z);
var all = Toy.Created;
var parts = Part.Load();
Check(parts.Count(p => p.Pod) == 17 && parts.Count(p => !p.Pod) == 309, "group counts");
Check(parts.Count(p => p.Name.EndsWith(".blanket")) == 12, "PV count");
Check(parts.Count(p => p.Name.EndsWith(".shield")) == 30, "clock sectors");
Check(parts.Count(p => p.Name.EndsWith(".spoke")) == 6, "spokes");
var nose = parts.Single(p => p.Name == "pod.canopy");
Check(Near(nose.Position.z+nose.Size.z/2,13.6f), "canopy");
var panel = parts.First(p => p.Name.EndsWith(".blanket"));
var u = panel.Orientation * Vector3.up;
Check(Near(u.y,.52991926f) && Near(u.z,-.84804810f), "panel angle");
Check(parts.Where(p => p.Shape == "Cylinder" && p.Name.Contains(".band"))
    .All(p => Same(p.Orientation * Vector3.up, Vector3.forward)), "axial cylinders");
Check(Near(parts.First().Size.y, .2f), "unit cylinder convention");
Check(Near(parts.Max(p => p.Position.x + p.Size.x/2),35.35f), "span");

var plugin = new OrbitalPlugin();
var player = new Player();
plugin.Enable();
plugin.Enable();
var command = CommandLoader.Handler.Current!;
string reply = "";
bool Run(params string[] args) =>
    command.Execute(new ArraySegment<string>(["RA", ..args], 1, args.Length), player, out reply);
void At(float time) { Time.realtimeSinceStartup = time; plugin.Step(); }
void Full() { for (int i = 0; i < 21; i++) plugin.Step(); }
At(1);
Check(command.Command == "orbital07" && all.Count == 0 && Run(), "no auto spawn");
player.Manager = false;
Check(!Run("show") && !Run("release") && !Run("clear"), "permission");
player.Manager = true;
player.IsAlive = false;
Check(!Run("show"), "dead sender");
player.IsAlive = true;
player.Camera.forward = Vector3.up;
Check(!Run("show"), "vertical camera");
player.Camera.forward = Vector3.forward;
Check(!Run("show","NaN") && !Run("show","0.99") && !Run("show","0.09") &&
    !Run("show","bad") && !Run("show","0.1","x") && !Run("oops") && !Run("release"),
    "bad arguments");
Check(Run("show") && !Run("show") && !Run("release"), "one instance");
At(2);
Check(all.Count == 18 && Run("status") && reply.Contains("16/326"), "batched spawn");
Full();
Check(all.Count == 328 && all.All(t => t.IsNetworkSpawned), "all spawned");
Check(all.Take(2).All(t => t.Flags == ToyState.None && t.Parent == null) &&
    all.Skip(2).All(t => t.Flags == ToyState.Visible && t.IsStatic), "visibility without collision");
var core = all[0];
var pod = all[1];
Check(core.IsStatic && !pod.IsStatic && all.Count(t => t.Parent == pod.Transform) == 17, "dynamic root");
Check(Same(core.Position,new(0,.72f,6.12f)) && Same(pod.Position,core.Position), "spawn origin");
Check(all.Skip(2).Zip(parts).All(pair =>
    Same(pair.First.Position,pair.Second.Position*.12f) && pair.First.Rotation == pair.Second.Orientation &&
    Same(pair.First.Scale,pair.Second.Size*.12f) && pair.First.Color == pair.Second.Color &&
    pair.First.Type.ToString() == pair.Second.Shape &&
    pair.First.Parent == (pair.Second.Pod ? pod : core).Transform), "local poses and color");
Check(Run("release"), "release");
At(3.2f);
Check(Near(pod.Position.z,5.58f), "halfway");
Check(Run("release"), "idempotent motion");
At(4.41f);
Check(Near(pod.Position.z,5.04f), "9 m stroke");
int writes = pod.Writes;
At(9);
Check(writes == pod.Writes && core.Writes == 1, "no idle writes");
Check(Run("dock"), "dock");
At(10.2f);
Check(Near(pod.Position.z,5.58f) && Run("release"), "in-flight reversal");
At(10.2f);
Check(Near(pod.Position.z,5.58f), "no reversal snap");
At(16);
Check(Near(pod.Position.z,5.04f) && Run("dock"), "frame skip");
At(20);
Check(Same(pod.Position,core.Position), "home");
Check(Run("clear") && Run("clear") && Toy.Destroyed.SequenceEqual(all.AsEnumerable().Reverse()), "reverse cleanup");
Check(Run("show","0.20"), "maximum scale");
At(21);
ServerEvents.RoundEnded!(new());
At(22);
Check(all.All(t => t.IsDestroyed), "stop during build");
Check(Run("show","0.10"), "minimum scale");
Full();
ServerEvents.RoundRestarted!();
Check(all.All(t => t.IsDestroyed), "restart cleanup");
Toy.FailOn = all.Count + 6;
Check(Run("show"), "prepare fault");
At(23);
Check(Logger.Errors.Count == 1 && all.All(t => t.IsDestroyed) && Run("show"), "rollback on spawn error");
At(24);
ServerEvents.WaitingForPlayers!();
Check(all.All(t => t.IsDestroyed), "waiting cleanup");
Check(Run("show"), "recreate");
Full();
ServerEvents.Shutdown!();
Check(all.All(t => t.IsDestroyed), "shutdown");
// FERRY-02 is mutually exclusive with ORBITAL-07 and has a vertical pod path.
var ship = Part.Load("Ferry02.csv");
Check(ship.Count(p => p.Pod) == 17 && ship.Count(p => !p.Pod) == 243, "ferry groups");
Check(ship.Count(p => p.Name.Contains(".exhaust18")) == 2 &&
    ship.Count(p => p.Name.Contains(".stage5")) == 4, "2 main and 4 auxiliary engines");
Check(ship.Where(p => p.Shape == "Cylinder")
    .All(p => Same(p.Orientation * Vector3.up, new Vector3(1,0,0))), "ferry X cylinder axes");
var bow = ship.Single(p => p.Name == "bow.led");
var tail = ship.First(p => p.Name.EndsWith(".exhaust18"));
Check(Near(bow.Position.x-bow.Size.x/2,-24) && Near(tail.Position.x+tail.Size.y,24), "48 m overall");
var ferryNose = ship.Single(p => p.Name == "pod.canopy");
Check(Near(ferryNose.Position.x-ferryNose.Size.x/2,-3.8f) && Near(ferryNose.Position.y,-2.95f), "underbelly pod");
Check(!Run("ferry", "0.00") && !Run("ferry","NaN") && !Run("ferry","0.201") &&
    !Run("ferry","0.18","extra"), "ferry invalid scale or extra args");
player.Manager = false;
Check(!Run("ferry"), "ferry permission");
player.Manager = true;
int first = all.Count;
Check(Run("FERRY") && reply.Contains("FERRY-02") && !Run("show") && !Run("ferry") &&
    !Run("release"), "exclusive loading");
At(25);
Check(Run("status") && reply.Contains("FERRY-02") && reply.Contains("16/260"), "ferry build progress");
Full();
Check(Run("status") && reply.Contains("262") && !Run("show") &&
    all.Count-first == 262, "exclusive after loading");
var ferryCore = all[first];
var ferryPod = all[first+1];
Check(Same(ferryCore.Position,new(0,.72f,4.32f)) && Same(ferryPod.Position,ferryCore.Position),
    "ferry broadside origin");
Check(all.Skip(first+2).Zip(ship).All(pair =>
    Same(pair.First.Position,pair.Second.Position*.12f) && pair.First.Rotation == pair.Second.Orientation &&
    Same(pair.First.Scale,pair.Second.Size*.12f) && pair.First.Color == pair.Second.Color &&
    pair.First.Type.ToString() == pair.Second.Shape && pair.First.Flags == ToyState.Visible && pair.First.IsStatic &&
    pair.First.Parent == (pair.Second.Pod ? ferryPod : ferryCore).Transform), "ferry poses and static groups");
Check(Run("release"), "lower underbelly pod");
At(26.2f);
Check(Same(ferryPod.Position,new(0,.42f,4.32f)), "straight vertical half stroke");
At(27.5f);
Check(Same(ferryPod.Position,new(0,.12f,4.32f)) && ferryCore.Writes == 1, "5 m descent");
Check(Run("dock"), "recover pod");
At(30);
Check(Same(ferryPod.Position,ferryCore.Position) && Run("clear") && all.All(t=>t.IsDestroyed), "ferry recovery and cleanup");
Check(Run("show") && !Run("ferry") && Run("clear"), "station blocks ferry");
player.Camera.forward = new(1,0,0);
first = all.Count;
Check(Run("ferry","0.20"), "ferry custom scale and yaw");
Full();
Check(Run("release"), "rotated release");
At(33);
Check(Same(all[first+1].Position,new(7.2f,.2f,0)), "gravity axis independent of yaw");
ServerEvents.RoundEnded!(new());
Check(all.All(t => t.IsDestroyed), "ferry round cleanup");

Check(Run("show"), "recreate after shutdown mock");
Full();
all.Last(t => !t.IsDestroyed && t.Flags == ToyState.None).Destroy();
At(34.5f);
Check(all.All(t => t.IsDestroyed) && Run("status") && reply.Contains("未生成"), "O1 external root loss resets display");
Check(Run("show"), "O1 can recreate after external root loss");
Full();
plugin.Disable();
Check(all.All(t => t.IsDestroyed) && !Run("show") && CommandLoader.Handler.Current == null &&
    ServerEvents.RoundEnded == null && ServerEvents.RoundRestarted == null &&
    ServerEvents.WaitingForPlayers == null && ServerEvents.Shutdown == null, "unload");
plugin.Enable();
Check(!Run("show"), "stale command");
plugin.Disable();
Console.WriteLine($"PASS: {checks} offline assertions | station 326 + 2, 9 m forward | ferry 260 + 2, 5 m down");
