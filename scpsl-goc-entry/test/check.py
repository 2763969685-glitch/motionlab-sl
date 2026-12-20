"""Check the public dataset without access to unredacted lab evidence (Python 3.10+)."""
import csv
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from measure import DETAIL, RUNS, verify, require

def read(f):
    with f.open(encoding="utf-8-sig", newline="") as src:
        return list(csv.DictReader(src))

def audit(path, n):
    detail = {key: read(path / f"{key}.csv") for key in DETAIL}
    for rows in detail.values():
        for row in rows:
            for k in row.keys() - {"run", "role", "reason", "shape"}:
                row[k] = float(row[k]) if k == "showWorkMs" else int(row[k])
    counts = {}
    for run in RUNS:
        keep = [r for r in detail["net-samples"] if r["run"] == run]
        exclude = [r for r in detail["net-exclusions"] if r["run"] == run]
        counts[run] = (max(r["line"] for r in keep+exclude),
                       len(keep) + sum(r["client_records"] for r in exclude))
    with TemporaryDirectory() as temp:
        copy = Path(temp)
        rebuilt = verify(copy, detail, counts)
        require(rebuilt == json.loads((path / "summary.json").read_text("utf8")), "Summary mismatch")
        for p in copy.glob("*.csv"):
            require(read(p) == read(path / p.name), f"Table mismatch in {p.name}")
    require(rebuilt["client_count"] == n, "Wrong audience size")
    live = peak = total = 0
    for event in read(path / "lifetime.csv"):
        delta = int(event["change"])
        live += delta
        require(live >= 0 and live == int(event["live"]), "Lifetime ledger drift")
        peak = max(peak, live)
        total += max(0, delta)
    show = rebuilt["after"]["show"]
    require((live, peak, total) == (show["live"], show["peak"], show["created"]), "Wrong live counts")
    staged = read(path / "staged.csv")
    require([(int(r["stage"]), int(r["preloaded"])) for r in staged] == [(6,132), (2,240)],
            "Unexpected preloaded object counts in the published run")
    if n == 40:
        transport = read(path / "peer-transport.csv")
        for run in RUNS:
            peers = [r for r in transport if r["run"] == run]
            require(sorted(int(r["peer"]) for r in peers) == list(range(1,n)), "Missing peer")
            require(all(min(int(r[k]) for k in ["sentBytes","receivedBytes","spawnMessages"]) > 0
                        for r in peers), "Missing traffic")
    else:
        for run in RUNS:
            frames = read(path / f"camera-{run}.csv")
            for cid in ("1","2"):
                *parts, full = [r for r in frames if r["client"] == cid]
                require(len(parts) == 7 and full["section"] == "full", "Missing capture range")
                require(sum(int(r["observed"]) for r in parts) == int(full["observed"]), "Capture mismatch")
                require(round(int(full["observed"])/46,2)==float(full["capture_fps"]), "Capture rate mismatch")
            motion = read(path / f"motion-{run}.csv")
            require([int(r["frame"]) for r in motion] == list(range(1380)), "Missing comparison frames")
    print(f"OK: {n} sessions | 46 seconds | {total} objects | peak {peak} | live {live}")

if __name__ == "__main__":
    results = Path(__file__).resolve().parents[1] / "results"
    audit(results / "pair", 2)
    audit(results / "fleet", 40)
