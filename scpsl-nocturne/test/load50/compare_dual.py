"""Recount both dual-model releases, compare matched trials and pose cadence.

python -B test/load50/compare_dual.py old/trials new/trials comparison
"""
import argparse
from bisect import bisect_right
from collections import Counter
import math
from pathlib import Path

import dual_report
import dual_check
from peak import read, export


def load_summary(path):
    return {r["scenario"]: r for r in read(path / "cycle_summary.csv")}


def recount(source, out):
    dual_report.audit(source, out)
    assert dual_check.run(source / "raw.csv", source / "events.csv", out / "cross") == 0
    cross = read(out / "cross/summary.csv")
    summary = load_summary(out)
    assert len(cross) == len(summary) == 9
    for row in cross:
        a = summary["all" if row["scenario"] == "ALL" else row["scenario"]]
        for key in ("ticks", "tx", "packets", "loss", "triggers", *dual_report.SIZES):
            assert a[key] == row[key]
        for ms in dual_report.WIDTHS:
            for unit in ("Mbps", "pps"):
                assert math.isclose(float(row[f"peak_{ms}ms_{unit}"]), float(a[unit.lower()+str(ms)]))
    # A pose is private to a wearer. Measure gaps between server frames with
    # at least one new pose, never the idle time between two distinct motions.
    raw = read(source / "raw.csv")
    stamps = [r["time"] for r in raw]
    edges = read(out / "timings.csv")
    gaps, runs, breaks = [], [], []
    for t in edges:
        start, focus, off, end = (t[k] for k in ("start", "focus", "off", "end"))
        spans = [("down", start, off), ("up", off, end)]
        if start != focus:
            spans[0] = ("down", start, focus)
            pivot = bisect_right(stamps, stamps[focus] + 10500000) - 1
            spans.insert(1, ("swap-up", focus, pivot))
            spans.insert(2, ("swap-down", pivot, off))
        count = 0
        for kind, begin, stop in spans:
            points = [i for i in range(begin+1, stop+1) if raw[i]["poses"] > raw[i-1]["poses"]]
            assert len(points) >= 2
            sent = raw[stop]["poses"] - raw[begin]["poses"]
            count += sent
            runs.append(dict(trial=t["trial"], motion=kind, first=points[0], last=points[-1],
                             frames=len(points), poses=sent))
            for i, j in zip(points, points[1:]):
                gaps.append(dict(trial=t["trial"], motion=kind, start=i, end=j, ticks=stamps[j]-stamps[i]))
            for i, j in ((begin, points[0]), (points[-1], stop)):
                breaks.append(dict(trial=t["trial"], motion=kind, start=i, end=j, ticks=stamps[j]-stamps[i]))
        assert count == raw[end]["poses"] - raw[start]["poses"]
    motions = export(out / "motions.csv", runs)
    valid = export(out / "pose_gaps.csv", gaps)
    excluded = export(out / "pose_edges.csv", breaks)
    assert len(motions) == 48 and sum(r["poses"] for r in motions) == summary["all"]["poses"]
    assert sum(r["frames"]-1 for r in motions) == len(valid)
    for r in valid + excluded:
        assert stamps[r["end"]] - stamps[r["start"]] == r["ticks"]
    for t in edges:
        assert sum(r["ticks"] for r in valid+excluded if r["trial"] == t["trial"]) == stamps[t["end"]] - stamps[t["start"]]
    return read(out / "cycle_rounds.csv"), summary, valid


def compare(before, after, dest):
    old, left, g0 = recount(before, dest / "before")
    new, right, g1 = recount(after, dest / "after")
    assert left.keys() == right.keys()
    assert [(x["trial"],x["scenario"]) for x in old] == [(x["trial"],x["scenario"]) for x in new]
    assert left["all"]["triggers"] == right["all"]["triggers"] == 2000
    assert left["all"]["spawns"] == right["all"]["spawns"] == 81400
    metrics = ("ticks","tx","rx","packets","loss","recognized","hints","audio","poses","spawns", *dual_report.SIZES)
    detail = []
    for a,b in zip(old,new):
        for m in metrics:
            detail.append(dict(trial=b["trial"],scenario=b["scenario"],metric=m,
                               before=a[m],after=b[m],delta=b[m]-a[m]))
    paired = export(dest / "paired.csv", detail)
    assert len(paired)==16*len(metrics)
    results = []
    for key in left:
        for m in metrics:
            rr = [r for r in paired if r["metric"]==m and (key=="all" or r["scenario"]==key)]
            assert len(rr) == (16 if key=="all" else 2)
            a,b = left[key][m],right[key][m]
            assert sum(r["before"] for r in rr)==a and sum(r["after"] for r in rr)==b
            assert sum(r["delta"] for r in rr)==b-a
            results.append(dict(scenario=key, metric=m, before=a, after=b, delta=b-a))
        for m in ["mbps","pps","cpuPct","cpuPeak1s",*dual_report.PEAKS]:
            a,b = float(left[key][m]),float(right[key][m])
            results.append(dict(scenario=key, metric=m, before=a, after=b, delta=b-a))
        for cut in (0,500000):
            trials = {t["trial"] for t in old if key=="all" or t["scenario"]==key}
            a,b = (sum(r["ticks"]>cut and r["trial"] in trials for r in rows) for rows in (g0,g1))
            m = "gaps" if not cut else "gapsOver50ms"
            results.append(dict(scenario=key, metric=m, before=a, after=b, delta=b-a))
    written = export(dest / "comparison.csv",results)
    assert Counter(r["scenario"] for r in written)==Counter({k:len(metrics)+12 for k in left})
    for row in written:
        assert math.isclose(float(row["before"])+float(row["delta"]),float(row["after"]),abs_tol=1e-8)
        if row["scenario"]=="all":
            print(row["metric"],row["before"],row["after"],row["delta"])
            if row["metric"] in (*metrics,"gaps","gapsOver50ms"):
                for field in ("before","after","delta"):
                    assert sum(r[field] for r in written if r["scenario"]!="all" and r["metric"]==row["metric"])==row[field]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("before","after","dest"):
        parser.add_argument(name,type=Path)
    args = parser.parse_args()
    compare(args.before,args.after,args.dest)
