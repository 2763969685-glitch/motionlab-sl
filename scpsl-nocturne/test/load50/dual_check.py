"""Independent verifier for the 50-connection H/J benchmark. Python 3.10+, stdlib only."""
import argparse
from bisect import bisect_right
from collections import defaultdict
import csv
from fractions import Fraction
from pathlib import Path


HERE = Path(__file__).resolve().parent
BYTES = ("hbytes", "abytes", "sbytes", "pbytes")
COUNTERS = ("triggers", "tx", "packets", "loss", *BYTES)
SUMS = ("ticks", "intervals", *COUNTERS, "message_bytes")
WINDOWS = (100, 250, 1000)
PEAKS = tuple(f"peak_{w}ms_{unit}" for w in WINDOWS for unit in ("Mbps", "pps"))
SEQUENCES = {"H": "HH", "J": "JJ", "HJ": "HJJ", "JH": "JHH"}
RATES = ("seconds", "mean_Mbps", "mean_pps")
TRIAL = ("trial", "scenario", "keys", "start", "end", "hz", "ready_min",
         "ready_max", "lit_path", "triggers_per_key", *SUMS, *RATES, *PEAKS)
SUMMARY = ("scenario", "trials", "hz", *SUMS, *RATES, *PEAKS)


def check(ok, msg):
    if not ok:
        raise ValueError(msg)


def read(path, required):
    with path.open("r", encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        fields = reader.fieldnames or []
        check(len(set(fields)) == len(fields) and set(required) <= set(fields),
              f"{path}: duplicate or missing columns, expected {required}")
        rows = list(reader)
        check(all(None not in r and None not in r.values() for r in rows), f"{path}: malformed CSV")
        return rows


def write(path, fields, rows):
    with path.open("w", encoding="utf-8", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def delta(frames, a, b):
    result = {k: frames[b][k] - frames[a][k] for k in COUNTERS}
    result.update(ticks=frames[b]["time"] - frames[a]["time"], intervals=b-a,
                  message_bytes=sum(result[k] for k in BYTES))
    return result


def decimal(value):
    return f"{float(value):.9f}"


def rates(row, hz):
    duration = Fraction(int(row["ticks"]), hz)
    return dict(seconds=decimal(duration), mean_Mbps=decimal(int(row["tx"]) / duration / 125000),
                mean_pps=decimal(int(row["packets"]) / duration))


def lit_path(segment):
    # Keep extrema, permitting monotone staggered transitions such as 0,13,26,39,50.
    extrema = []
    for frame in segment:
        n = frame["lit"]
        if extrema and n == extrema[-1]:
            continue
        if len(extrema) >= 2 and (n-extrema[-1]) * (extrema[-1]-extrema[-2]) > 0:
            extrema.pop()
        extrema.append(n)
    return ">".join(map(str, extrema))


def validate(marker_rows, index, frames):
    scenario = marker_rows[0]["scenario"]
    check(all(e["scenario"] == scenario for e in marker_rows), "scenario changed within trial")
    stem = scenario.partition("_")[0]
    check(stem in SEQUENCES, f"unknown scenario {scenario!r}")
    keys = SEQUENCES[stem]
    sequence = [r["key"] for r in marker_rows]
    check(sequence == [*keys, "END"], f"expected {keys} END, got {sequence}")
    check(all(e["time"] in index for e in marker_rows), "marker tick absent from raw.csv")
    ids = [index[e["time"]] for e in marker_rows]
    check(all(x < y for x, y in zip(ids, ids[1:])), "markers must increase strictly")
    a, b = ids[0], ids[-1]
    span = frames[a:b+1]
    for k in COUNTERS:
        check(all(x[k] <= y[k] for x, y in zip(span, span[1:])), f"{k} decreased within trial")
    ready = [r["ready"] for r in span]
    check(min(ready) == max(ready) == 50, f"ready range {min(ready)}..{max(ready)}")
    paths, counts = [], []
    for j, (i, stop) in enumerate(zip(ids, ids[1:])):
        n = frames[stop]["triggers"] - frames[i]["triggers"]
        check(n == 50, f"press {j+1}: {n} triggers, expected 50")
        path = lit_path(frames[i:stop+1])
        expect = "0>50" if j == 0 else "50>0" if j == len(keys)-1 else "50>0>50"
        check(path == expect, f"press {j+1}: lit {path}, expected {expect}")
        paths.append(path)
        counts.append(str(n))
    return a, b, dict(keys=keys, ready_min=min(ready), ready_max=max(ready),
                      lit_path="|".join(paths), triggers_per_key="|".join(counts))


def peaks(frames, a, b, hz, trial):
    results, windows = {}, []
    for ms in WINDOWS:
        # Integer comparison also works when hz*ms is not divisible by 1000.
        left = a-1
        best = {}
        for right in range(a+1, b+1):
            while (frames[right]["time"]-frames[left+1]["time"])*1000 >= ms*hz:
                left += 1
            if left < a:
                continue
            dt = frames[right]["time"] - frames[left]["time"]
            for counter, unit, scale in (("tx", "Mbps", 125000), ("packets", "pps", 1)):
                amount = frames[right][counter] - frames[left][counter]
                speed = Fraction(amount * hz, dt * scale)
                if unit not in best or speed > best[unit][0]:
                    best[unit] = speed, left, right, amount, dt
        for unit in ("Mbps", "pps"):
            name = f"peak_{ms}ms_{unit}"
            results[name] = ""
            if unit in best:
                speed, i, j, amount, dt = best[unit]
                results[name] = decimal(speed)
                windows.append(dict(trial=trial, metric=name, start=frames[i]["time"],
                                    end=frames[j]["time"], ticks=dt, amount=amount, value=decimal(speed)))
    return results, windows


def summarize(scenario, records, hz):
    row = dict(scenario=scenario, trials=len(records), hz=hz)
    row.update({k: sum(r[k] for r in records) for k in SUMS})
    row.update(rates(row, hz))
    for p in PEAKS:
        row[p] = max((r[p] for r in records if r[p]), key=Fraction, default="")
    return row


def reconcile(out, frames, index, good, rejected, hz):
    # Read the files back. Compare each accepted interval with summed frame increments.
    detail = read(out/"trials.csv", TRIAL)
    summary = read(out/"summary.csv", SUMMARY)
    gaps = read(out/"excluded_ranges.csv", ("start", "end", *SUMS))
    bad = read(out/"rejected.csv", ("trial", "scenario", "reason"))
    check([r["trial"] for r in bad] == [r["trial"] for r in rejected], "rejected trials differ")
    check([r["trial"] for r in detail] == [r["trial"] for r in good], "accepted trials differ")
    ticks = list(index)
    partition = []
    for row in detail + gaps:
        a, b = index[int(row["start"])], index[int(row["end"])]
        partition.append((a, b))
        check(int(row["intervals"]) == b-a and int(row["ticks"]) == ticks[b]-ticks[a], "span differs")
        for k in COUNTERS:
            amount = sum(frames[i][k] - frames[i-1][k] for i in range(a+1, b+1))
            check(int(row[k]) == amount, f"{row['start']}: {k} differs")
        check(sum(int(row[k]) for k in BYTES) == int(row["message_bytes"]), "message bytes differ")
        if "trial" not in row:
            continue
        check(int(row["triggers"]) == len(row["keys"])*50, "trigger total differs")
        for w in WINDOWS:
            # Independent check of each maximum by binary search, using ceil(window in ticks).
            need = (w*hz+999)//1000
            pairs = [(bisect_right(ticks, ticks[j]-need, a, j)-1, j) for j in range(a+1, b+1)]
            for k, unit, scale in (("tx", "Mbps", 125000), ("packets", "pps", 1)):
                best = max((Fraction((frames[j][k]-frames[i][k])*hz, (ticks[j]-ticks[i])*scale)
                            for i, j in pairs if i >= a), default=None)
                expected = "" if best is None else decimal(best)
                check(row[f"peak_{w}ms_{unit}"] == expected, f"{row['trial']}: {w}ms {unit} differs")
    cursor = 0
    for a, b in sorted(partition):
        check(a == cursor and b > a, "interval gap or double count")
        cursor = b
    check(cursor == len(frames)-1, "incomplete coverage")
    scenarios = {r["scenario"] for r in detail}
    if detail:
        scenarios.add("ALL")
    check({r["scenario"] for r in summary} == scenarios and len(summary) == len(scenarios),
          "scenario list differs")
    for row in summary:
        name = row["scenario"]
        members = [r for r in detail if name == "ALL" or r["scenario"] == name]
        check(int(row["trials"]) == len(members), f"{name}: trial count differs")
        for k in SUMS:
            check(int(row[k]) == sum(int(r[k]) for r in members), f"{name}: {k} total differs")
        for p in PEAKS:
            maxima = [Fraction(r[p]) for r in members if r[p]]
            check(row[p] == (decimal(max(maxima)) if maxima else ""), f"{name}: {p} differs")
    for row in summary + detail:
        check(int(row["hz"]) == hz and all(row[k] == v for k, v in rates(row, hz).items()),
              "weighted rate differs")
    total = delta(frames, 0, len(frames)-1)
    balance = []
    for k in SUMS:
        included = sum(int(r[k]) for r in detail)
        excluded = sum(int(r[k]) for r in gaps)
        difference = total[k]-included-excluded
        check(difference == 0, f"{k}: nonzero balance {difference}")
        balance.append(dict(metric=k, raw=total[k], valid=included, excluded=excluded, difference=difference))
    write(out/"balance.csv", ("metric", "raw", "valid", "excluded", "difference"), balance)
    return summary


def run(raw, events, out):
    fields = ("time", "hz", "ready", "lit", *COUNTERS)
    frames = [{k: int(row[k]) for k in fields} for row in read(raw, fields)]
    check(len(frames) >= 2, "need at least two raw samples")
    hz = frames[0]["hz"]
    check(hz > 0 and all(r["hz"] == hz for r in frames), "invalid or changing frequency")
    check(all(x["time"] < y["time"] for x, y in zip(frames, frames[1:])), "invalid sample order")
    index = {r["time"]: i for i, r in enumerate(frames)}
    groups = defaultdict(list)
    for e in read(events, ("trial", "scenario", "time", "key")):
        e["time"] = int(e["time"])
        groups[e["trial"]].append(e)
    valid, rejected, witnesses, gaps = [], [], [], []
    grouped = defaultdict(list)
    cursor = 0

    def exclude(start, end):
        if start < end:
            gaps.append(dict(start=frames[start]["time"], end=frames[end]["time"], **delta(frames, start, end)))

    for trial, markers in sorted(groups.items(), key=lambda item: item[1][0]["time"]):
        scenario = markers[0]["scenario"]
        try:
            check(trial.strip(), "blank trial id")
            a, b, states = validate(markers, index, frames)
        except ValueError as err:
            rejected.append(dict(trial=trial, scenario=scenario, reason=str(err)))
            continue
        check(a >= cursor, f"{trial}: overlapping trials, cannot assign measurements uniquely")
        exclude(cursor, a)
        cursor = b
        data = delta(frames, a, b)
        maxima, evidence = peaks(frames, a, b, hz, trial)
        witnesses.extend(evidence)
        row = dict(trial=trial, scenario=scenario, start=frames[a]["time"], end=frames[b]["time"],
                   hz=hz, **states, **data, **rates(data, hz), **maxima)
        valid.append(row)
        grouped[scenario].append(row)
    exclude(cursor, len(frames)-1)
    summary = [summarize(s, r, hz) for s, r in grouped.items()]
    if valid:
        summary.append(summarize("ALL", valid, hz))
    out.mkdir(exist_ok=True, parents=True)
    write(out/"trials.csv", TRIAL, valid)
    write(out/"summary.csv", SUMMARY, summary)
    write(out/"rejected.csv", ("trial", "scenario", "reason"), rejected)
    write(out/"excluded_ranges.csv", ("start", "end", *SUMS), gaps)
    write(out/"peaks.csv", ("trial", "metric", "start", "end", "ticks", "amount", "value"), witnesses)
    verified = reconcile(out, frames, index, valid, rejected, hz)
    print(f"{len(valid)} valid, {len(rejected)} rejected, {len(gaps)} excluded ranges. "
          f"All scenario totals, peak rates and {len(SUMS)} balances verified. Output: {out}")
    for row in verified:
        print(" ".join(f"{k}={row[k]}" for k in ("scenario", "trials", "triggers", "tx", "packets",
              "loss", "message_bytes", *PEAKS)))
    return 0 if valid and not rejected else 2


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path, help="Capture directory or raw.csv")
    parser.add_argument("--events", type=Path, help="Defaults to events.csv alongside raw.csv")
    parser.add_argument("--out", type=Path, default=HERE/"results")
    args = parser.parse_args()
    raw = args.capture/"raw.csv" if args.capture.is_dir() else args.capture
    raise SystemExit(run(raw, args.events or raw.with_name("events.csv"), args.out))
