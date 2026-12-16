"""Recompute scene and HUD metrics from every connection sample using Python 3."""
import csv
import gzip
import itertools
import math
from collections import Counter, defaultdict
from pathlib import Path

root = Path(__file__).resolve().parent
if not __debug__:
    raise RuntimeError("Run with assertions enabled")

def table(name):
    with (root / name).open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source))

def stats(version):
    groups = defaultdict(Counter)
    peaks = defaultdict(Counter)
    inputs = []
    with gzip.open(root / (version + ".csv.gz"), "rt", encoding="utf-8-sig", newline="") as source:
        for n, row in enumerate(csv.DictReader(source)):
            day, ordinal = divmod(n, 904 * 17)
            frame, link = divmod(ordinal, 17)
            weather, phase = row.pop("weather"), row.pop("phase")
            values = {k: int(v) for k, v in row.items()}
            stage = ("setup" if frame < 240 else "countdown" if frame < 420
                     else "flight" if frame < 900 else "close")
            assert weather == ("day", "night")[day] and phase == stage
            assert (values["frame"], values["link"], values["players"]) == (frame, link, 16)
            inputs.append(tuple(values[k] for k in ("reads", "yaw_mdeg", "pitch_mdeg")))
            assert values["reads"] == int(link < 16 and 240 <= frame < 900)
            if values["reads"]:
                t = 10 + frame / 60
                yaw = link % 2 * 180 + 32 * math.sin(t + link)
                pitch = 17 * math.cos(.7 * t + link)
                assert abs((values["yaw_mdeg"] / 1000 - yaw + 180) % 360 - 180) < .002
                assert abs(values["pitch_mdeg"] / 1000 - pitch) < .002
            metrics = {k: v for k, v in values.items()
                       if k.endswith(("_bytes", "_count")) or k in ("hud_utf8", "hud_serialized", "batches")}
            assert min(metrics.values()) >= 0 and values["observing"] >= 0
            assert metrics["other_bytes"] == metrics["other_count"] == 0
            metrics["samples"] = 1
            metrics["messages"] = metrics["spawn_count"] + metrics["state_count"] + metrics["destroy_count"]
            metrics["serialized_bytes"] = sum(metrics[k + "_bytes"] for k in ("spawn","state","destroy"))
            assert metrics["batch_bytes"] >= metrics["serialized_bytes"] + metrics["messages"] + 8 * metrics["batches"]
            assert bool(metrics["hud_count"]) == bool(metrics["hud_utf8"]) == bool(metrics["hud_serialized"])
            if stage == "flight":
                assert metrics["spawn_count"] == metrics["destroy_count"] == 0
            if link == 16:
                assert metrics["state_count"] == metrics["hud_count"] == 0
            if frame == 903:
                assert values["observing"] == 0
            phases = [stage, "all"] + (["preflight"] if frame < 420 else [])
            scope = "pilots" if link < 16 else "lobby"
            for key in itertools.product((weather, "all"), phases, (scope, "all")):
                data = groups[key]
                data.update(metrics)
                data["peak_observing"] = max(data["peak_observing"], values["observing"])
                data["peak_link_frame_bytes"] = max(data["peak_link_frame_bytes"], metrics["batch_bytes"])
                peaks[key][day, frame] += metrics["batch_bytes"]
    assert len(inputs) == 30736 and len(groups) == 54
    for key, data in groups.items():
        data["peak_server_frame_bytes"] = max(peaks[key].values())
        data["frames"] = len(peaks[key])
    assert groups["all","all","all"]["samples"] == len(inputs)
    assert groups["all","all","all"]["spawn_count"] == groups["all","all","all"]["destroy_count"]
    return groups, inputs

old, before = stats("before")
new, after = stats("after")
assert before == after
expected = {(w,p,s,k): (v,new[w,p,s][k],v-new[w,p,s][k])
            for (w,p,s), data in old.items() for k,v in data.items()}
for row in table("comparison.csv"):
    key = tuple(row[k] for k in ("weather","phase","scope","metric"))
    assert expected.pop(key) == tuple(int(row[k]) for k in ("before","after","saved")), key
assert not expected
print("Two runs of 30,736 samples, no exclusions, 54 groups and all deltas verified.")
for w in ("day","night","all"):
    for phase in ("setup","countdown","flight","close","all"):
        a, b = [test[w,phase,"pilots"] for test in (old,new)]
        print(w,phase,*(f"{k}={a[k]}->{b[k]} ({(a[k]-b[k])*100/max(1,a[k]):.2f}% saved)"
              for k in ("batch_bytes","batches","state_count","peak_server_frame_bytes","hud_serialized")))
        if phase == "flight":
            print("KiB/s per seat", *(round(d["batch_bytes"] * 60 / d["frames"] / 16 / 1024, 4) for d in (a,b)))

# Inventory across all eight airframes. These are mesh estimates, not network bytes.
triangles = {"0":768, "2":80, "3":12}
rigs = defaultdict(Counter)
parts = table("parts.csv")
seen = set()
for row in parts:
    identity = (row["version"],row["model"],row["rig"],row["shape"])
    assert identity not in seen and row["version"] in ("before","after")
    seen.add(identity)
    count = int(row["parts"])
    assert count > 0 and 0 <= int(row["model"]) < 8
    for model in (row["model"],"all"):
        category = "hull" if row["rig"] == "plane" else "effects_and_marker"
        for kind in (category,"all"):
            data = rigs[model,kind,row["version"]]
            data["parts"] += count
            data["triangles"] += count * triangles[row["shape"]]
assert len(rigs) == 54
for row in table("meshes.csv"):
    key = (row["model"],row["kind"])
    a,b = (rigs.pop((*key,v)) for v in ("before","after"))
    for k in ("parts","triangles"):
        assert (a[k], b[k], a[k]-b[k]) == tuple(int(row[k+"_"+s]) for s in ("before","after","saved"))
        assert 0 < b[k] <= a[k]
    if key[0] == "all":
        print(key,a,b)
assert not rigs
