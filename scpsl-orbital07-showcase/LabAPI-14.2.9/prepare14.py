"""Adapt the two LabAPI boundary differences inside the build directory only."""
from pathlib import Path
import sys

source = Path(__file__).resolve().parent.parent / "LabAPI"
dest = Path(sys.argv[1])
dest.mkdir(exist_ok=True, parents=True)


def adapt(name, substitutions):
    text = (source / name).read_text(encoding="utf-8")
    for old, new, count in substitutions:
        if text.count(old) != count:
            raise ValueError(f"Review LabAPI 1.x compatibility: {name}, expected {count} x {old!r}")
        text = text.replace(old, new)
    (dest / Path(name).name).write_text(text, encoding="utf-8")


adapt("Plugin.cs", [
    ("RequiredApiVersion => new(2, 0, 0)", "RequiredApiVersion => new(1, 1, 7)", 1),
    ("LabAPI 2 player API unavailable.", "LabAPI 1.1.7 player API unavailable.", 1),
])
adapt("Station.cs", [
    ("toy.IsNetworkSpawned", "Network14.Spawned(toy)", 1),
    ("The running 15.0 server", "The running 14.2.9 server", 1),
    ("Explicit local pose after parenting is required by some LabAPI 2 builds.",
     "LabAPI 1.x accepts local poses. Set them explicitly before marking a child static.", 1),
])
if "--checks" in sys.argv[2:]:
    adapt("tests/TestHost.cs", [
        ("public bool IsStatic, IsNetworkSpawned;",
         "public bool IsStatic, IsNetworkSpawned;\n"
         "        public readonly Mirror.MockToy Base = new();", 1),
        ("public void Spawn() => IsNetworkSpawned = Created.Count != FailOn;",
         "public void Spawn() { IsNetworkSpawned = Created.Count != FailOn; "
         "if (IsNetworkSpawned) Base.Add((uint)Created.Count); }", 1),
        ("IsNetworkSpawned = false;", "IsNetworkSpawned = false; Base.Remove();", 1),
    ])
    adapt("tests/Program.cs", [
        ("plugin.Enable();\nplugin.Enable();",
         "plugin.Enable();\nplugin.Enable();\n"
         'Check(plugin.RequiredApiVersion == new Version(1,1,7), "LabAPI 1.1.7");\n'
         'var probe = new Toy();\n'
         'Check(!Network14.Spawned(probe), "no network id");\n'
         'probe.Base.Add(71);\n'
         'Check(Network14.Spawned(probe), "live identity");\n'
         'Mirror.NetworkServer.spawned[71] = new object();\n'
         'Check(!Network14.Spawned(probe), "reused network id");\n'
         'probe.Base.Remove();', 1),
        ('Console.WriteLine($"PASS:',
         'Check(Mirror.NetworkServer.spawned.Count == 0, "no leaked identities");\n'
         'Console.WriteLine($"PASS:', 1),
    ])
