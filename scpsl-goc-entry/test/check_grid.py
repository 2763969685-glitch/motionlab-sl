"""Reconcile server mesh batches, reveal deadlines and prefetch counts."""
from pathlib import Path
import csv,sys
from collections import Counter,defaultdict
def read(p):
    with p.open(encoding="utf-8-sig",newline="") as f:
        return [{k:int(v) for k,v in r.items()} for r in csv.DictReader(f)]
def save(p,data):
    with p.open("w",encoding="utf8",newline="") as f:
        w=csv.DictWriter(f,data[0].keys());w.writeheader();w.writerows(data)
    assert read(p)==data
DEADLINES={5:4500,6:10500,0:27500,2:39650}
def compute(rows,staged):
    assert [s["stage"] for s in staged]==list(DEADLINES)
    assert all(a["ms"]<=b["ms"] for a,b in zip(rows,rows[1:]))
    groups=defaultdict(list)
    for x in rows:
        assert x["stage"] in DEADLINES and 0<=x["cell"]<6
        assert x["count"]>0 and x["late"] in (0,1)
        groups[x["stage"],x["cell"]].append(x)
    summary=[]
    for (stage,cell),data in sorted(groups.items()):
        n=0;late=0
        for x in data:
            assert x["offset"]==n and x["capacity"]==data[0]["capacity"]
            n+=x["count"];late+=x["count"]*x["late"]
        assert n==data[-1]["capacity"]
        end=data[-1]["ms"]
        summary.append(dict(stage=stage,cell=cell,count=n,batches=len(data),
            start_ms=data[0]["ms"],end_ms=end,margin_ms=DEADLINES[stage]-end,late=late))
    stages=[]
    for it in staged:
        st=it["stage"];g=[x for x in summary if x["stage"]==st]
        raw=[x for x in rows if x["stage"]==st]
        per_tick=Counter()
        for x in raw:per_tick[x["ms"]]+=x["count"]
        assert it["preloaded"]==sum(x["count"] for x in g)==sum(per_tick.values())
        assert len(g)==6
        late=sum(x["late"] for x in g)
        assert late==sum(x["late"]*x["count"] for x in raw)
        stages.append(dict(stage=st,cells=len(g),shapes=it["preloaded"],steps=len(per_tick),
            max_batch=max(per_tick.values()),margin_ms=min(x["margin_ms"] for x in g),late=late))
    assert sum(g["shapes"] for g in stages)==sum(r["count"] for r in rows)
    return summary,stages
def audit(base,create=False):
    rows=read(base/"mesh.csv")
    detail,stats=compute(rows,read(base/"staged-after.csv"))
    for name,items in [("grid-cells",detail),("grid-stats",stats)]:
        path=base/(name+".csv")
        if create:save(path,items)
        assert read(path)==items
    for row in stats:print(base.name,row)
    assert all(x["late"]==0 and x["margin_ms"]>0 for x in stats)
    return stats
if __name__=="__main__":
    if not __debug__:raise RuntimeError("Verification needs assertions")
    root=Path(__file__).resolve().parents[1]/"results"
    a,b,c=[audit(root/q) for q in ("screen","fleet","repeat")]
    assert [(r["stage"],r["shapes"]) for r in c]==[(r["stage"],r["shapes"]) for r in b]
    assert [(r["stage"],r["shapes"]) for r in a]==[(r["stage"],r["shapes"]) for r in b]
