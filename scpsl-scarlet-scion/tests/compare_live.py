"""Compare two complete ScarletScion offline runs. Run with python (assertions enabled).

Network rates use the same complete sample windows as live_rates.py. 'strike' is
an overlapping diagnostic, 'show' sums load + effect + release just once.
Differences are new minus old. Percentages are blank for non-positive baselines.
Motion uses adjacent grayscale changes in matching live-sound.ps1 camera spans.
The CV describes temporal variation in picture changes, not client frame rate.
"""
import argparse
import csv
import json
import math
import statistics
import subprocess
from collections import defaultdict
from pathlib import Path


MODES = ("Rings", "Streams")
PHASES = ("idle", "load", "effect", "release")
COUNTERS = ("sentBytes", "sentPackets", "receivedBytes", "receivedPackets")
UNITS = ("Mbit_s", "pps", "in_Mbit_s", "in_pps", "IPv4_Mbit_s")
SIZES = {40: "measured", 50: "projected"}
SPANS = (("stable", 45, 59), ("stable", 85, 98), ("fall", 115, 120))
FPS = 30


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def save(path, rows):
    """Read back every cell, retaining numeric types for downstream calculations."""
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0])
        writer.writeheader()
        writer.writerows(rows)
    parsed = read(path)
    for row, expected in zip(parsed, rows, strict=True):
        for name, value in expected.items():
            row[name] = type(value)(row[name])
        assert row == expected, (path, row, expected)
    return parsed


def check(actual, expected, key):
    assert math.isclose(float(actual), expected, rel_tol=1e-10, abs_tol=1e-8), (
        key, actual, expected)


def comparison(old, new):
    change = new - old
    return dict(old=old, new=new, change=change,
                change_pct=change * 100 / old if old > 0 else "")


def totals(rows):
    return {k: sum(int(r[k]) for r in rows) for k in COUNTERS}


def load_windows(folder, version):
    recipients = read(folder / "recipients.csv")
    groups = defaultdict(list)
    for r in recipients:
        assert min(int(r[k]) for k in COUNTERS) >= 0, r
        groups[r["mode"], int(r["tick"])].append(r)

    windows = []
    for w in read(folder / "windows.csv"):
        mode, tick, phase = w["mode"], int(w["tick"]), w["phase"]
        assert mode in MODES and phase in PHASES and int(w["clients"]) == 40, w
        rows = groups.pop((mode, tick))
        assert sorted(int(r["recipient"]) for r in rows) == list(range(1, 41)), w
        for r in rows:
            assert r["phase"] == phase, r
            for k in ("t0", "t1", "seconds"):
                check(r[k], float(w[k]), (version, mode, tick, k))
        t0, t1, seconds = (float(rows[0][k]) for k in ("t0", "t1", "seconds"))
        assert .75 < seconds < 3 and abs(t1 - t0 - seconds) < .08, w
        counts = totals(rows)
        assert counts == totals([w]), (w, counts)
        windows.append(dict(version=version, mode=mode, phase=phase, tick=tick,
                            clients=40, t0=t0, t1=t1, seconds=seconds,
                            strike=int(t1 > 118.6 and t0 < 119.6), **counts))
    assert not groups, (version, list(groups))
    return windows, recipients


def counter_rates(row):
    sent, packets, received, incoming = (row[k] for k in COUNTERS)
    return dict(zip(UNITS, (sent * 8e-6, packets, received * 8e-6, incoming,
                            (sent + 28 * packets) * 8e-6)))


def summarize(windows, scale):
    duration = sum(r["seconds"] for r in windows)
    counts = {k: v * scale for k, v in totals(windows).items()}
    stats = dict(windows=len(windows), seconds=duration, **counts)
    for unit, amount in counter_rates(counts).items():
        values = sorted(counter_rates(r)[unit] * scale / r["seconds"] for r in windows)
        stats[unit] = amount / duration
        stats["max_" + unit] = values[-1]
        if unit != "IPv4_Mbit_s":
            stats["p95_" + unit] = values[math.ceil(.95 * len(values)) - 1]
    return stats


def network_groups(folder, windows, recipients):
    published = {}
    for row in read(folder / "rates.csv"):
        key = (row["mode"], int(row["clients"]), row["phase"])
        assert key not in published, key
        published[key] = row
    result = {}
    for mode in MODES:
        run = sorted((r for r in windows if r["mode"] == mode), key=lambda r: r["tick"])
        parts = [r for r in recipients if r["mode"] == mode]
        groups = {p: [r for r in run if r["phase"] == p] for p in PHASES}
        assert all(groups.values()) and run == sum(groups.values(), []), mode
        for a, b in zip(run, run[1:]):
            if a["phase"] == "idle" and b["phase"] == "load":
                assert a["t1"] <= b["t0"]
            else:
                assert b["tick"] == a["tick"] + 1 and b["t0"] == a["t1"], (a, b)
        groups["strike"] = [r for r in run if r["strike"]]
        groups["show"] = [r for r in run if r["phase"] != "idle"]
        assert groups["strike"] and groups["strike"][0]["t0"] <= 118.6
        assert groups["strike"][-1]["t1"] >= 119.6
        # Cross-check against the original session rows without using window flags.
        for phase, subset in groups.items():
            if phase == "strike":
                raw = [r for r in parts if float(r["t1"]) > 118.6 and float(r["t0"]) < 119.6]
            elif phase == "show":
                raw = [r for r in parts if r["phase"] != "idle"]
            else:
                raw = [r for r in parts if r["phase"] == phase]
            assert totals(subset) == totals(raw) and len(raw) == 40 * len(subset)
            for clients, kind in SIZES.items():
                key = mode, clients, phase
                stats = summarize(subset, clients / 40)
                idle = stats if phase == "idle" else result[mode, clients, "idle"]
                for unit in UNITS:
                    stats["delta_" + unit] = stats[unit] - idle[unit]
                if phase != "show":
                    report = published.pop(key)
                    assert report["kind"] == kind, key
                    for k, value in stats.items():
                        if k != "windows":
                            check(report[k], value, (key, k))
                if clients == 50:
                    for k, value in result[mode, 40, phase].items():
                        factor = 1 if k in ("seconds", "windows") else 1.25
                        check(stats[k], value * factor, (key, k))
                result[key] = stats
        for n in SIZES:
            for k in (*COUNTERS, "seconds", "windows"):
                total = sum(result[mode, n, p][k] for p in PHASES[1:])
                check(result[mode, n, "show"][k], total, (mode, n, k))
                if k in COUNTERS:
                    check(total + result[mode, n, "idle"][k], totals(parts)[k] * n / 40, k)
    assert not published, list(published)
    return result


def network(roots, out):
    runs = {v: load_windows(path / "Network", v) for v, path in roots.items()}
    rows = save(out / "network-windows.csv", [r for windows, _ in runs.values() for r in windows])
    groups = {}
    for v, root in roots.items():
        windows = [r for r in rows if r["version"] == v]
        groups[v] = network_groups(root / "Network", windows, runs[v][1])
        print(v, len(runs[v][1]), "session deltas,", len(windows), "windows checked")
    report = []
    for (mode, n, phase), stats in groups["old"].items():
        for metric, old in stats.items():
            new = groups["new"][mode, n, phase][metric]
            report.append(dict(mode=mode, clients=n, kind=SIZES[n], phase=phase,
                               metric=metric, **comparison(old, new)))
    for r in save(out / "network-comparison.csv", report):
        values = [g[r["mode"], r["clients"], r["phase"]][r["metric"]] for g in groups.values()]
        check(r["change"], values[1] - values[0], r)
        if values[0] > 0:
            check(r["change_pct"], (values[1] / values[0] - 1) * 100, r)
        if r["clients"] == 40 and r["phase"] == "effect" and r["metric"] in (
                "Mbit_s", "max_Mbit_s", "pps", "max_pps", "delta_Mbit_s", "delta_pps"):
            print(r["mode"], r["metric"], round(r["old"], 4), "->", round(r["new"], 4))


def video_samples(root, palette):
    import numpy as np

    folder = root / palette
    video = folder / "ScarletScion-Live.mp4"
    if (folder / "test.json").exists():
        receipt = json.loads((folder / "test.json").read_text(encoding="utf-8-sig"))
        mode = "rings" if palette == "Red" else "streams"
        assert "mode=" + mode in receipt["start"] and "BSDONE completed" in receipt["end"]
        assert "target=0.335,300.000,-41.530" in receipt["start"], folder
    meta, = json.loads(subprocess.check_output([
        "ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
        "stream=width,height,start_time,avg_frame_rate,r_frame_rate,nb_frames,duration",
        "-of", "json", video]))["streams"]
    assert (meta["width"], meta["height"]) == (1280, 720), meta
    assert meta["avg_frame_rate"] == meta["r_frame_rate"] == "30/1", meta
    assert int(meta["nb_frames"]) == 3624 and float(meta["duration"]) == 120.8, meta
    assert float(meta["start_time"]) == 0, meta

    for phase, start, stop in SPANS:
        # Assign each pair to its later frame. Include one preceding frame so
        # every second has exactly 30 deltas and the 120.0 s flash is excluded.
        count = (stop - start) * FPS
        n = 1 + count + (12 if phase == "fall" else 0)
        data = subprocess.check_output([
            "ffmpeg", "-nostdin", "-v", "error", "-xerror", "-threads", "3",
            "-ss", str(start - 1), "-i", video, "-map", "0:v:0", "-an", "-vf",
            "trim=start_frame=29,setpts=PTS-STARTPTS,crop=960:500:160:70,"
            "scale=480:250:flags=area,format=gray",
            "-fps_mode", "passthrough", "-frames:v", str(n), "-f", "rawvideo", "-"])
        frames = np.frombuffer(data, np.uint8).reshape(n, 250, 480)
        if phase == "fall":
            # verify_live.py trims to the hit. Reject an unaligned comparison.
            flash = np.diff(frames[:, 25:, 170:310].mean(axis=(1, 2)))
            assert flash.argmax() == count and flash[count] > 3, (video, flash.argmax())
        for i in range(count):
            change = np.abs(frames[i + 1].astype(np.int16) - frames[i]).mean()
            yield dict(phase=phase, frame=start * FPS + i,
                       second=start + i // FPS, mean_abs_delta=float(change))


def by_second(rows):
    grouped = defaultdict(list)
    for r in rows:
        grouped[r["palette"], r["phase"], r["second"]].append(r)
    output = []
    for (palette, phase, sec), frames in grouped.items():
        assert [r["frame"] for r in frames] == list(range(sec * FPS, (sec + 1) * FPS))
        row = dict(palette=palette, phase=phase, second=sec, pairs=len(frames))
        for version in ("old", "new"):
            deltas = [r[version] for r in frames]
            mean = statistics.fmean(deltas)
            assert mean > 0, (palette, phase, sec, version, "frozen or blank second")
            row[version + "_mean_abs_delta"] = mean
            row[version + "_cv"] = statistics.pstdev(deltas) / mean
        row["cv_change"] = row["new_cv"] - row["old_cv"]
        output.append(row)
    return output


def motion_groups(seconds, palettes):
    report = []
    for palette in palettes:
        for phase in ("stable", "fall"):
            rows = [r for r in seconds if r["phase"] == phase and r["palette"] == palette]
            expected = [s for p, a, b in SPANS if p == phase for s in range(a, b)]
            assert [r["second"] for r in rows] == expected
            for metric in ("cv", "mean_abs_delta"):
                old = statistics.median(r["old_" + metric] for r in rows)
                new = statistics.median(r["new_" + metric] for r in rows)
                report.append(dict(palette=palette, phase=phase, seconds=len(rows),
                                   metric="median_" + metric, **comparison(old, new)))
    return report


def motion(roots, out, palettes):
    frames = []
    for palette in palettes:
        old, new = [video_samples(root, palette) for root in roots.values()]
        for a, b in zip(old, new, strict=True):
            previous, current = a.pop("mean_abs_delta"), b.pop("mean_abs_delta")
            assert a == b, (a, b)
            frames.append(dict(palette=palette, **a, old=previous, new=current))
    raw = save(out / "motion-frames.csv", frames)
    seconds = save(out / "motion-seconds.csv", by_second(raw))
    groups = save(out / "motion-comparison.csv", motion_groups(seconds, palettes))
    assert seconds == by_second(frames)
    assert groups == motion_groups(by_second(raw), palettes)
    for r in groups:
        if r["metric"] == "median_cv":
            print(r["palette"], r["phase"], r["seconds"], "s, median frame-change CV",
                  round(r["old"], 5), "->", round(r["new"], 5))


def main():
    if not __debug__:
        raise RuntimeError("Enable Python assertions to run this audit")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("old", type=Path)
    parser.add_argument("new", type=Path)
    parser.add_argument("--out", type=Path, help="default NEW/Comparison")
    only = parser.add_mutually_exclusive_group()
    only.add_argument("--network-only", action="store_true")
    only.add_argument("--motion-only", action="store_true")
    parser.add_argument("--palette", choices=("Red", "Gold"), help="default both")
    args = parser.parse_args()
    roots = dict(old=args.old, new=args.new)
    out = args.out or args.new / "Comparison"
    out.mkdir(parents=True, exist_ok=True)
    if not args.motion_only:
        network(roots, out)
    if not args.network_only:
        motion(roots, out, [args.palette] if args.palette else ["Red", "Gold"])
    print("Verified CSVs in", out)


if __name__ == "__main__":
    main()
