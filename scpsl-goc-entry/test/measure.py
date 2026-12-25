"""Audit two 48.5 s passes SCP:SL takes. Python 3.10+, standard library only.

python measure.py <before-evidence-dir> <after-evidence-dir> <out-dir>
"""

import argparse
import csv
import json
import math
import re
from bisect import bisect_left, bisect_right
from collections import Counter, defaultdict
from datetime import datetime
from fractions import Fraction
from pathlib import Path
from tempfile import TemporaryDirectory

TICKS = 10_000_000
RUNS = ("before", "after")
FIELDS = ("sentBytes", "sentPackets")
RATES = ("KiB_s", "pps")
PEAKS = ("peak_KiB_s", "peak_pps")
STAGES = {4: "战术沙盘", 5: "平面徽标", 6: "高速飞行", 0: "驾驶舱",
          1: "机外投放", 2: "俯降地图", 3: "A 桥着陆"}
# Integer centiseconds keep every cut exact in .NET ticks.
EDGES = [x * (TICKS // 100) for x in (0, 450, 1050, 2750, 3432, 3965, 4290, 4850)]
NEW_EDGES = [x * (TICKS // 100) for x in (0, 450, 1050, 2750, 3432, 3965, 4290, 4850)]
SCENES = {name: list(zip(xs, xs[1:])) for name, xs in (("before", EDGES), ("after", NEW_EDGES))}
OBJECTS = ("cubes", "spheres", "cylinders", "lights", "blocks", "total")
SYNC = ("viewWrites", "hintWrites", "sceneSteps", "showWorkMs")
SHOW = ("frames", "peak", "created", "live")
DETAIL = {
    "net-samples": ("run", "line", "relative_ticks", "role", "client", *FIELDS),
    "net-exclusions": ("run", "line", "relative_ticks", "reason", "client_records"),
    "objects": ("run", "sequence", "stage", "index", "shape"),
    "show": ("run", *SHOW, *SYNC, "viewers"),
    "seats": ("run", "seat", "viewWrites", "hintWrites"),
}


def window(run):
    end = SCENES[run][-1][1]
    return end, [(t, min(t+TICKS, end)) for t in range(0, end, TICKS)]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def utc_ticks(value):
    # datetime alone truncates .NET's seventh fractional digit.
    match = re.fullmatch(r"(.{19})(?:\.(\d{1,7}))?Z", value)
    require(match, "Invalid UTC sample")
    delta = datetime.fromisoformat(match[1]) - datetime.min
    return (delta.days * 86400 + delta.seconds) * TICKS + int((match[2] or "").ljust(7, "0"))


def read_network(root, run, detail):
    END, SECS = window(run)
    cue = int((root / "goc/cue-real").read_text("utf-8-sig"))
    with (root / "bandwidth.jsonl").open(encoding="utf-8-sig") as stream:
        rows = [json.loads(line) for line in stream]
    times = [utc_ticks(r["utc"]) - cue for r in rows]
    require(all(a < b for a, b in zip(times, times[1:])), f"{run} UTC samples out of order")
    a, b = bisect_right(times, 0) - 1, bisect_left(times, END)
    require(0 <= a < b < len(rows), f"{run} missing show boundary data")
    ids = {}
    for i, (tick, row) in enumerate(zip(times, rows)):
        src = dict(run=run, line=i + 1, relative_ticks=tick)
        clients = row["clients"]
        require(isinstance(clients, list), f"{run} invalid clients at line {i+1}")
        if i < a or i > b:
            reason = "before-window" if i < a else "after-window"
            detail["net-exclusions"].append(dict(src, reason=reason, client_records=len(clients)))
            continue
        where = f"{run} line {i+1}"
        require(all(type(c["connected"]) is bool for c in clients), f"{where} invalid connected flag")
        live = [c for c in clients if c["connected"]]
        if len(live) < len(clients):
            detail["net-exclusions"].append(dict(src, reason="disconnected", client_records=len(clients)-len(live)))
        keys = [(c["session"], c["connectionId"], c.get("actor")) for c in live]
        require(len(keys) >= 2, f"{where} fewer than two connections")
        for j in (0, 1):
            values = {k[j] for k in keys}
            require(len(values) == len(keys) and None not in values and "" not in values,
                    f"{where} ambiguous session or connection")
        if i == a:
            ids = {key: n for n, key in enumerate(keys, 1)}
        require(set(keys) == ids.keys(), f"{where} connection identity changed")
        role = "start-anchor" if tick < 0 else "end-anchor" if tick > END else "window"
        for key, c in zip(keys, live):
            require(all(type(c[k]) is int and c[k] >= 0 for k in FIELDS), f"{where} bad counters")
            detail["net-samples"].append(dict(src, role=role, client=ids[key], **{k: c[k] for k in FIELDS}))
    return len(rows), sum(len(r["clients"]) for r in rows)


def read_show(root, run, detail):
    status = (root / "goc/status.txt").read_text("utf-8-sig")
    require("Sampling at 1x" in status, f"{run} missing 1x playback")
    report = status.rsplit("Sampling at 1x", 1)[1].split("Sampling at ", 1)[0]
    # Later disconnects belong to teardown, outside the performance.
    complete = re.search(r"SHOW complete[^\r\n]*", report)
    require(complete, f"{run} incomplete show or sync")
    report = report[:complete.end()]
    sync = re.findall(r"Sync viewWrites=(\d+) hintWrites=(\d+) sceneSteps=(\d+) showWorkMs=(\d+(?:\.\d+)?)", report)
    shows = re.findall(r"SHOW complete frames=(\d+) peak=(\d+) created=(\d+) live=(\d+)", report)
    require(len(sync) == len(shows) == 1 and "SHOW aborted" not in report, f"{run} incomplete show or sync")
    audience = {int(x) for x in re.findall(r"(?:Viewers ready|viewers)=(\d+)", report)}
    require(len(audience) <= 1 and "Viewer left" not in report, f"{run} audience changed")
    seats = re.findall(r"Seat (\d+) present=(True|False) writes=(\d+) hints=(\d+)", report)
    for seat, present, writes, hints in seats:
        require(present == "True", f"{run} seat left")
        detail["seats"].append(dict(run=run, seat=int(seat), viewWrites=int(writes), hintWrites=int(hints)))
    detail["show"].append(dict(run=run, viewers=next(iter(audience), None), **dict(zip(SHOW, map(int, shows[0]))),
                               **dict(zip(SYNC, [*map(int, sync[0][:3]), float(sync[0][3])]))))
    with (root / "goc/objects-real.csv").open(encoding="utf-8-sig", newline="") as stream:
        items = list(csv.DictReader(stream))
    require(len(set(int(r["netId"]) for r in items)) == len(items), f"{run} reused netId")
    for r in items:
        shape = r["shape"]
        require(shape in {"Cube", "Sphere", "Cylinder", "Light"}, f"{run} unknown shape")
        detail["objects"].append(dict(run=run, sequence=int(r["sequence"]), stage=int(r["stage"]),
                                      index=int(r["index"]), shape=shape))


def check_objects(items, show):
    counts, order = defaultdict(Counter), []
    for seq, item in enumerate(items, 1):
        stage = item["stage"]
        if not order or stage != order[-1]:
            order.append(stage)
        counts[stage][item["shape"]] += 1
        require(seq == item["sequence"] and item["index"] == sum(counts[stage].values()), "Object order invalid")
    require(order == list(STAGES), "Missing or reordered stages")
    groups = {}
    for stage, name in STAGES.items():
        c = counts[stage]
        blocks = c["Cube"] + c["Sphere"] + c["Cylinder"]
        groups[name] = dict(cubes=c["Cube"], spheres=c["Sphere"], cylinders=c["Cylinder"],
                            lights=c["Light"], blocks=blocks, total=blocks + c["Light"])
    total = {k: sum(g[k] for g in groups.values()) for k in OBJECTS}
    require(total["total"] == show["created"] == len(items) and show["live"] == 0
            and 0 < show["peak"] <= total["total"] <= 2000 and show["frames"] > 0,
            "SHOW counts disagree with object ledger")
    return dict(stage=groups, **total)


def counters(samples, replay, run):
    """Compute aligned interval increments in two ways, both with exact arithmetic."""
    END, SECS = window(run)
    xs = [r["relative_ticks"] for r in samples]
    require(xs[0] <= 0 < xs[1] and xs[-2] < END <= xs[-1], "Invalid boundary samples")
    for lo, hi in zip(samples, samples[1:]):
        require(hi["line"] == lo["line"] + 1 and hi["relative_ticks"] > lo["relative_ticks"]
                and all(hi[k] >= lo[k] for k in FIELDS), "Counter reset or sample gap")

    def at(t, k):
        j = max(bisect_left(xs, t), 1)
        lo, hi = samples[j-1][k], samples[j][k]
        return lo + Fraction((hi - lo) * (t - xs[j-1]), xs[j] - xs[j-1])

    def amount(a, b, k):
        if not replay:
            return at(b, k) - at(a, k)
        # Independent integration of each sample increment over its covered duration.
        total, covered = Fraction(), 0
        for j, (x, y) in enumerate(zip(xs, xs[1:])):
            span = min(y, b) - max(x, a)
            if span > 0:
                total += Fraction((samples[j+1][k] - samples[j][k]) * span, y - x)
                covered += span
        require(covered == b-a, "Incomplete interval")
        return total

    return {interval: tuple(amount(*interval, k) for k in FIELDS)
            for interval in SECS + SCENES[run] + [(0, END)]}


def amounts(pair, span):
    bs, ps = pair
    return dict(sentBytes=float(bs), sentPackets=float(ps),
                KiB_s=float(bs * TICKS / span / 1024), pps=float(ps * TICKS / span))


def aggregate(run, label, data, tables):
    END, SECS = window(run)
    identity = dict(run=run, client=label)
    total = data[0, END]
    for intervals in (SECS, SCENES[run]):
        require(tuple(map(sum, zip(*(data[x] for x in intervals)))) == total, "Interval total mismatch")
    for a, b in SECS:
        tables["net-seconds"].append(dict(identity, second=a//TICKS, **amounts(data[a,b], b-a)))
    stages = {}
    for (stage, name), (a, b) in zip(STAGES.items(), SCENES[run]):
        stages[name] = amounts(data[a,b], b-a)
        tables["net-scenes"].append(dict(identity, stage=stage, scene=name, start=a/TICKS, end=b/TICKS, **stages[name]))
    peak_b, peak_p = [max((pair for pair in SECS if pair[1]-pair[0]==TICKS), key=lambda i: data[i][j]) for j in (0, 1)]
    full = dict(**amounts(total, END), peak_KiB_s=float(data[peak_b][0]/1024),
                peak_pps=float(data[peak_p][1]), peak_second=peak_b[0]//TICKS, peak_packet_second=peak_p[0]//TICKS)
    tables["net-totals"].append(dict(identity, **full))
    return dict(**full, stage=stages)


def analyze(detail, source_counts, replay=False):
    tables, summary = defaultdict(list), {}
    for run in RUNS:
        rows = {key: [r for r in records if r["run"] == run] for key, records in detail.items()}
        show, = rows["show"]
        objects = check_objects(rows["objects"], show)
        for stage, name in STAGES.items():
            tables["object-counts"].append(dict(run=run, stage=stage, scene=name, **objects["stage"][name]))
        tables["object-counts"].append(dict(run=run, stage="all", scene="full", **{k: objects[k] for k in OBJECTS}))
        clients = defaultdict(list)
        for sample in rows["net-samples"]:
            clients[sample["client"]].append(sample)
        n = len(clients)
        require(n >= 2 and set(clients) == set(range(1, n+1)), "Client index mismatch")
        require(show["viewers"] in (None, n), f"{run} viewer and connection counts differ")
        seats = rows["seats"]
        if seats:
            require(sorted(s["seat"] for s in seats) == list(range(1, n+1)), f"{run} seat count mismatch")
            require(all(sum(s[k] for s in seats) == show[k] for k in ("viewWrites", "hintWrites")),
                    f"{run} seat counters disagree with Sync")
        axis = [(r["line"], r["relative_ticks"]) for r in clients[1]]
        require(all([(r["line"], r["relative_ticks"]) for r in rs] == axis for rs in clients.values()),
                "Clients do not cover identical samples")
        skip = rows["net-exclusions"]
        excluded = [r["line"] for r in skip if r["reason"] != "disconnected"]
        by_reason = Counter()
        for r in skip:
            by_reason[r["reason"]] += r["client_records"]
        raw_lines, raw_clients = source_counts[run]
        require(sorted(excluded + [i for i, _ in axis]) == list(range(1, raw_lines+1))
                and len(rows["net-samples"]) + sum(by_reason.values()) == raw_clients,
                "Unreconciled source lines or connections")
        records = dict(lines=raw_lines, retained_lines=len(axis), excluded_lines=len(excluded),
                       client_records=raw_clients, retained_client_records=n*len(axis),
                       excluded_client_records=raw_clients-n*len(axis),
                       excluded_lines_by_reason=dict(Counter(r["reason"] for r in skip if r["reason"] != "disconnected")),
                       excluded_client_records_by_reason=dict(by_reason),
                       max_gap_s=max(y[1]-x[1] for x, y in zip(axis, axis[1:]))/TICKS)
        detail_data = {i: counters(rs, replay, run) for i, rs in clients.items()}
        combined = {span: tuple(map(sum, zip(*(d[span] for d in detail_data.values()))))
                    for span in detail_data[1]}
        all_clients = aggregate(run, "all", combined, tables)
        per_client = [dict(client=i, **aggregate(run, i, data, tables)) for i, data in detail_data.items()]
        summary[run] = dict(**all_clients, estimated_bytes=all_clients["sentBytes"],
                            estimated_packets=all_clients["sentPackets"], client_count=n,
                            mean_client={k: all_clients[k]/n for k in FIELDS + RATES}, clients=per_client,
                            records=records, objects=objects, timed_steps=show["frames"],
                            show={k: show[k] for k in (*SHOW, "viewers")}, seat_counts_checked=bool(seats),
                            server_work={k: show[k] for k in SYNC})
    before, after = (summary[r] for r in RUNS)
    require(before["client_count"] == after["client_count"], "Different client counts")
    require(list(before["objects"]["stage"]) == list(after["objects"]["stage"]), "Scene mismatch")
    changes = tables["net-changes"]

    def compare(scope, group, keys, old, new):
        for metric in keys:
            a, b = old[metric], new[metric]
            changes.append(dict(scope=scope, group=group, metric=metric, before=a, after=b,
                                difference=b-a, pct=(b-a)*100/a if a else None))

    compare("network", "full", FIELDS + RATES + PEAKS, before, after)
    for key, fields in (("mean_client", FIELDS + RATES), ("show", SHOW), ("server_work", SYNC), ("objects", OBJECTS)):
        compare(key, "full", fields, before[key], after[key])
    for scene in STAGES.values():
        compare("scene", scene, FIELDS + RATES, before["stage"][scene], after["stage"][scene])
    seconds = [[r for r in tables["net-seconds"] if r["run"] == run and r["client"] == "all"] for run in RUNS]
    for i, (a, b) in enumerate(zip(*seconds)):
        require(a["second"] == b["second"] == i, "Second mismatch")
        compare("second", i, FIELDS + RATES, a, b)
    summary.update(client_count=before["client_count"], duration_s={run: window(run)[0]/TICKS for run in RUNS}, changes=[r for r in changes if r["group"] == "full"])
    return tables, summary


METHOD = """# 多客户端原速演出统计口径

每轮使用最后一段 Sampling at 1x、cue-real、objects-real.csv，以及 bandwidth.jsonl 的客户端连接累计发送计数。计数方向为服务器发往各连接，包含背景同步。仅凭这些文件不能证明操作者身份，也不能推算公网带宽、渲染帧率或整服 CPU 占用。

* net-samples.csv 仅保留覆盖两版演出窗口所需的最小样本集。relative_ticks 以开演为零，每秒一千万刻度。负值和超过结束时间的相邻样本仅作插值锚点，role 标为 start-anchor 和 end-anchor。其他窗外行、保留行内的断开连接单列在 net-exclusions.csv。line 为源文件行号，client_records 为该排除项涉及的连接记录数。
* 每个保留时刻要求至少两个已连接客户端。按 session、connectionId、actor 识别稳定连接，检查重复、换人、乱序和计数回退。client 序号按各轮首个保留样本分配，不跨轮配对。两轮人数相同，七段分镜按各版切点分别统计，开头黑幕不计入对比。before 和 after 都是同版镜头的 48.5 秒，分别是 1.8 和 1.9，分格均已启用。最后半秒计入平均值和总量，峰值只比较完整的秒。
* net-seconds、net-scenes 和 net-totals 分别按整秒、七段预定时间和全片统计。每张表的 all 已经包含全部客户端，三张表互不相加。累计发送字节与包数在边界线性插值后相减，因此有小数。KiB 为 1024 字节，pps 为每秒包数。峰值取对齐后的一秒区间，峰值秒从零起算，同值取最早一秒。mean_client 为全片合计除以客户端数。
* objects.csv 保留一次原速演出的全部对象。去掉原始网络 ID 前先核验唯一性。object-counts.csv 按物件首次使用的分镜归组，序号反映分镜台账顺序。实际增减顺序见 lifetime-before.csv 与 lifetime-after.csv，blocks 不含灯光。show.csv 为该轮 SHOW 和 Sync 计数，检查创建总数、峰值范围及结束时归零。逐项峰值另由 check.py 对增减记录复算。showWorkMs 是插件自身计时段的累计耗时，计时范围按插件定义，不能分摊到各客户端或分镜。
* 当日志提供观众数时，核对开场、演出中和结束时上报的人数与有效连接数。seats.csv 按插件座位序号记录视角与提示写入，检查全程在席和计数之和与 Sync 一致。座位号和连接序号独立。旧版缺少相应日志时 viewers 留空，seat_counts_checked 为 false。
* net-changes.csv 按同一秒序号、同一分镜或全片合计对比。difference 为 after 减 before，pct 为差额相对 before 的百分数，基数为零时留空。仅对比合计和人均，不推定两轮中的个人对应关系。
* 程序读回导出的明细，用相邻采样增量乘以区间重叠比例独立复算每个区间，核对各客户端、全体、对象、峰值、各组总和、差额及排除项。summary.json 中 checked 为 true 表示检查通过。原始采样间隔限制瞬时峰值精度，records.max_gap_s 报告各轮最大间隔。
"""


def roundtrip(out, key, rows):
    path = out / f"{key}.csv"
    fields = DETAIL[key] if key in DETAIL else tuple(rows[0])
    with path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fields)
        writer.writeheader()
        writer.writerows(rows)
    with path.open(newline="", encoding="utf-8-sig") as stream:
        reader = csv.DictReader(stream)
        require(tuple(reader.fieldnames) == fields, f"{key} header mismatch")
        saved = list(reader)
    require(saved == [{k: "" if v is None else str(v) for k, v in r.items()} for r in rows],
            f"{key} output mismatch")
    return saved


def check_exports(saved, n):
    """Reconcile the rounded CSV values by group independently of interpolation."""
    def equal(x, y):
        require(math.isclose(float(x), float(y), rel_tol=1e-12, abs_tol=1e-8), "Export totals disagree")

    indexes = {}
    for run in RUNS:
        index = indexes[run] = {}
        rows = {k: [r for r in table if r["run"] == run] for k, table in saved.items() if k != "net-changes"}
        totals = {r["client"]: r for r in rows["net-totals"]}
        require(len(totals) == n+1, "Total rows missing")
        index["network", "full"] = totals["all"]
        index["mean_client", "full"] = {k: float(totals["all"][k])/n for k in FIELDS + RATES}
        index["show", "full"] = index["server_work", "full"] = rows["show"][0]
        objects = rows["object-counts"]
        index["objects", "full"] = objects[-1]
        for k in OBJECTS:
            equal(objects[-1][k], sum(int(r[k]) for r in objects[:-1]))
        for scope, count in (("second", len(window(run)[1])), ("scene", 7)):
            by_client, by_group = defaultdict(list), defaultdict(dict)
            for r in rows[f"net-{scope}s"]:
                by_client[r["client"]].append(r)
                by_group[r[scope]][r["client"]] = r
            require(len(by_group) == count and by_client.keys() == totals.keys(), "Missing group")
            for label, items in by_group.items():
                require(items.keys() == totals.keys(), "Group clients differ")
                index[scope, label] = items["all"]
                for k in FIELDS + RATES:
                    equal(items["all"][k], math.fsum(float(r[k]) for c, r in items.items() if c != "all"))
            for client, items in by_client.items():
                total = totals[client]
                for k, rate, peak, unit in zip(FIELDS, RATES, PEAKS, (1024, 1)):
                    amount = math.fsum(float(r[k]) for r in items)
                    equal(amount, total[k])
                    equal(amount / (window(run)[0]/TICKS) / unit, total[rate])
                    if scope == "second":
                        equal(max(float(r[rate]) for r in items if int(r["second"]) < window(run)[0]//TICKS), total[peak])
    for r in saved["net-changes"]:
        a, b = [float(indexes[tag][r["scope"], r["group"]][r["metric"]]) for tag in RUNS]
        equal(r["before"], a)
        equal(r["after"], b)
        equal(r["difference"], b-a)
        if a:
            equal(r["pct"], (b-a)*100/a)
        else:
            require(not r["pct"], "Percentage with zero baseline")


def verify(out, detail, counts):
    tables, summary = analyze(detail, counts)
    replay, exported = {}, {}
    for key, rows in detail.items():
        saved = exported[key] = roundtrip(out, key, rows)
        for row in saved:
            for field in row.keys() - {"run", "role", "reason", "shape"}:
                if field == "viewers" and not row[field]:
                    row[field] = None
                else:
                    row[field] = float(row[field]) if field == "showWorkMs" else int(row[field])
        replay[key] = saved
    check_tables, check_summary = analyze(replay, counts, replay=True)
    require(summary == check_summary and tables == check_tables, "Recalculation failed")
    for key, rows in tables.items():
        exported[key] = roundtrip(out, key, rows)
    check_exports(exported, summary["client_count"])
    summary["checked"] = True
    (out / "method.md").write_text(METHOD, encoding="utf-8")
    report = out / "summary.json"
    report.write_text(json.dumps(summary, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8")
    require(json.loads(report.read_text("utf-8")) == summary, "Summary roundtrip failed")
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in (*RUNS, "out"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    require(args.before.resolve() != args.after.resolve(), "Use two distinct takes")
    detail, counts = {k: [] for k in DETAIL}, {}
    for run in RUNS:
        root = getattr(args, run)
        read_show(root, run, detail)
        counts[run] = read_network(root, run, detail)
    args.out.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=args.out) as tmp:
        folder = Path(tmp)
        summary = verify(folder, detail, counts)
        for path in sorted(folder.iterdir(), key=lambda p: p.name == "summary.json"):
            path.replace(args.out / path.name)
    for run in RUNS:
        r = summary[run]
        print(f"{run}  clients={r['client_count']}  KiB/s={r['KiB_s']:.3f}  pps={r['pps']:.3f}")
    print("Verified two 48.5 s passes, 7 scenes, totals, changes, objects and source counts.")


if __name__ == "__main__":
    main()
