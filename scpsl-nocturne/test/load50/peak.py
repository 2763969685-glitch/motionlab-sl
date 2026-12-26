"""Offline 50-player capture audit. Run python test/load50/peak.py <capture>.

Groups use the ending server sample of each interval or rolling window.
The first and second activation ranges are [H, H + 2 s).
Start samples may precede H. A rolling maximum is a rate over the observed
duration, not a packet count. The initial counter levels are not traffic.
"""

import argparse
from bisect import bisect_left, bisect_right
import csv
import json
from pathlib import Path


COUNTERS = "tx packets loss spawns sbytes poses pbytes".split()
WIDTHS = (1000, 250, 100)


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return [{k: int(v) if v.lstrip("-").isdigit() else v for k, v in r.items()}
                for r in csv.DictReader(f)]


def export(path, rows, fields=None):
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields or rows[0])
        w.writeheader()
        w.writerows(rows)
    return read(path)


def validate(raw, proc, frames, meta, t):
    hz = meta["hz"]
    p = [r["time"] for r in proc]
    assert t == sorted(set(t)) and p == sorted(set(p)) and hz > 0
    assert all(r["ready"] == 50 and r["hz"] == hz and 0 <= r["lit"] <= 50 for r in raw)
    assert len({r["cores"] for r in proc}) == 1 and proc[0]["cores"] > 0
    keys = [i for i in range(1, len(t)) if raw[i]["triggers"] != raw[i-1]["triggers"]]
    assert [t[i] for i in keys] == meta["keys"]
    assert raw[0]["triggers"] == 0 and [raw[i]["triggers"] for i in keys] == [50, 100, 150, 200]
    assert all(r["lit"] == 0 for r in raw[:keys[0]])
    for j, on in enumerate(keys[::2]):
        off = keys[2*j+1]
        end = keys[2] if j == 0 else len(t)
        active = [i for i in range(on, off) if raw[i]["lit"] > 0]
        full = [i for i in active if raw[i]["lit"] == 50]
        dark = [i for i in range(off, end) if raw[i]["lit"] == 0]
        assert full and dark and t[full[0]] - t[on] <= 2*hz and t[off] - t[on] >= 2*hz
        assert all(r["lit"] == 50 for r in raw[full[0]:off])
        assert all(r["lit"] == 0 for r in raw[dark[0]:end])
        print(f"Scene {j+1}: first lit {(t[active[0]]-t[on])*1000/hz:.4f} ms, "
              f"50/50 lit {(t[full[0]]-t[on])*1000/hz:.4f} ms, "
              f"all off {(t[dark[0]]-t[off])*1000/hz:.4f} ms after off key")

    expected = [(j, i) for j, (a, b) in enumerate(meta["cuts"]) for i in range(a, b)]
    assert len(frames) == len(expected) > 0
    for n, (f, (scene, index)) in enumerate(zip(frames, expected)):
        time = meta["origin"] + round(index * hz / meta["fps"])
        assert (f["index"], f["scene"], f["time"]) == (n, scene, time)
        b, v = bisect_right(t, time)-1, bisect_right(p, time)-1
        assert b > 0 and v > 0
        a, u = bisect_left(t, t[b]-hz), bisect_left(p, p[v]-hz)
        assert f["lit"] == raw[b]["lit"] and f["ready"] == 50
        assert f["span"] == t[b]-t[a] and u < v
        assert all(f[k] == raw[b][k]-raw[a][k] for k in ("tx", "packets"))
        cpu = 100 * (proc[v]["cpu"]-proc[u]["cpu"]) / (p[v]-p[u]) / proc[v]["cores"]
        assert abs(float(f["cpu"])-cpu) < 0.000051
    print(f"Verified {len(t)} server samples, {len(p)} process samples, {len(frames)} video frames")
    return keys[0], keys[2]


def audit(capture, out):
    meta = json.loads((capture/"timing.json").read_text(encoding="utf-8-sig"))
    raw, proc, frames = (read(capture/name) for name in ("raw.csv", "process.csv", "frames.csv"))
    hz = meta["hz"]
    t = [r["time"] + meta["offset"] for r in raw]
    on, again = validate(raw, proc, frames, meta, t)
    bounds = [1, on, bisect_left(t, t[on]+2*hz), again, bisect_left(t, t[again]+2*hz), len(t)]
    groups = dict(zip(("pre", "first", "between", "again", "tail"), zip(bounds, bounds[1:])))
    out.mkdir(parents=True, exist_ok=True)

    # Each row covers (i-1, i]. Read the exported rows back before aggregation.
    intervals = []
    for phase, (a, b) in groups.items():
        for i in range(a, b):
            d = {k: raw[i][k]-raw[i-1][k] for k in COUNTERS}
            assert min(d.values()) >= 0, (i, d)
            intervals.append(dict(phase=phase, end=i, ticks=t[i]-t[i-1], **d))
    rows = export(out/"intervals.csv", intervals)
    assert rows == intervals and [r["end"] for r in rows] == list(range(1, len(t)))
    totals = []
    for phase, (a, b) in {**groups, "all": (1, len(t))}.items():
        g = rows[a-1:b-1]
        d = {k: sum(r[k] for r in g) for k in ["ticks", *COUNTERS]}
        assert all(d[k] == raw[b-1][k]-raw[a-1][k] for k in COUNTERS)
        assert d["ticks"] == t[b-1]-t[a-1]
        summary = dict(phase=phase, intervals=len(g), **d)
        for k in ("ticks", "tx", "packets", "spawns", "sbytes"):
            m = max(g, key=lambda r: r[k], default=None)
            summary["max_"+k] = m[k] if m else 0
            summary["end_"+k] = m["end"] if m else ""
        totals.append(summary)
        print(f"{phase:8} {d['ticks']/hz:.4f} s | {d['tx']} B, {d['packets']} packets, "
              f"loss +{d['loss']} | {d['spawns']} spawns, {d['sbytes']} B | "
              f"frame maxima {summary['max_ticks']*1000/hz:.3f} ms, {summary['max_tx']} B, "
              f"{summary['max_packets']} packets, {summary['max_spawns']} spawns")
    totals = export(out/"totals.csv", totals)
    for k in ("intervals", "ticks", *COUNTERS):
        assert sum(r[k] for r in totals[:-1]) == totals[-1][k] == sum(
            1 if k == "intervals" else r[k] for r in rows)
    print(f"Loss counter: {raw[0]['loss']} -> {raw[-1]['loss']} (+{totals[-1]['loss']})")
    model = []
    for k in ("spawns", "sbytes", "poses", "pbytes"):
        initial, pre, at = raw[0][k], totals[0][k], rows[on-1][k]
        post = sum(r[k] for r in rows[on:])
        model.append(dict(counter=k, initial=initial, beforeH=pre, atH=at,
                          afterH=post, delta=totals[-1][k], final=raw[-1][k]))
        print(f"{k}: initial {initial} + before H {pre} + H sample {at} + after H {post} = {raw[-1][k]}")
    for m in export(out/"model.csv", model):
        k = m["counter"]
        assert m["initial"] + m["beforeH"] == raw[on-1][k] == raw[on][k] - m["atH"]
        assert m["beforeH"] + m["atH"] + m["afterH"] == m["delta"] == m["final"] - m["initial"]

    good, short = [], []
    for ms in WIDTHS:
        width = hz*ms//1000
        for i, r in enumerate(rows, 1):
            a = bisect_left(t, t[i]-width)
            ticks = t[i]-t[a]
            item = dict(phase=r["phase"], ms=ms, start=a, end=i, ticks=ticks,
                        tx=raw[i]["tx"]-raw[a]["tx"], packets=raw[i]["packets"]-raw[a]["packets"])
            (good if 10*ticks >= 9*width else short).append(item)
    fields = ("phase", "ms", "start", "end", "ticks", "tx", "packets")
    valid = export(out/"windows.csv", good, fields)
    excluded = export(out/"excluded.csv", short, fields)
    assert valid == good and excluded == short
    assert len(valid) + len(excluded) == len(rows)*len(WIDTHS)
    for w in valid:
        part = rows[w["start"]:w["end"]]
        assert all(sum(r[k] for r in part) == w[k] for k in ("ticks", "tx", "packets"))

    # Keep independent peak endpoints. Recheck the winners against exact ratios.
    peaks = []
    for phase, ref in (("pre", on), ("first", on), ("again", again), ("all", on)):
        for ms in WIDTHS:
            g = [w for w in valid if w["ms"] == ms and (phase == "all" or w["phase"] == phase)]
            n = len(rows) if phase == "all" else groups[phase][1]-groups[phase][0]
            line = f"{phase:8} {ms:4} ms ({len(g)}/{n})"
            if not g:
                print(line, "no window with >=90% coverage")
                continue
            for k, unit, factor in (("tx", "Mbps", 8e-6), ("packets", "pps", 1)):
                top = max(g, key=lambda w: w[k]/w["ticks"])
                assert all(top[k]*w["ticks"] >= w[k]*top["ticks"] for w in g)
                value = top[k]*hz*factor/top["ticks"]
                dt = (t[top["end"]]-t[ref])*1000/hz
                line += f" | {value:.5f} {unit} at H{dt:+.4f} ms"
                peaks.append(dict(group=phase, metric=unit, value=value, endFromHms=dt,
                                  retained=len(g), excluded=n-len(g), **top))
            print(line)
    for peak in export(out/"peaks.csv", peaks,
                       ("group", "metric", "value", "endFromHms", "retained", "excluded", *fields)):
        k, factor = ("tx", 8e-6) if peak["metric"] == "Mbps" else ("packets", 1)
        a, b = peak["start"], peak["end"]
        assert float(peak["value"]) == (raw[b][k]-raw[a][k])*hz*factor/(t[b]-t[a])
    print("H refers to first activation except in 'again'. Verified output:", out)


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run without -O to enable verification.")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    folder = args.capture.resolve()
    audit(folder, args.out or Path(__file__).with_suffix("") / (folder.parent.name+"-"+folder.name))
