"""Rebuild the raw-data audit from a PN-04 1.8 release folder. Standard library only."""
import argparse, hashlib, json
from pathlib import Path
import peak, cold
from peak import read, export

def recalc(rows, hz, left, right, width, column):
    # Independently scan raw counters, no precomputed windows or bisect.
    j=0
    best=0
    for i in range(left,right):
        span=rows[i]["time"]-rows[j]["time"]
        while span*1000>width*hz:
            j+=1
            span=rows[i]["time"]-rows[j]["time"]
        if span*10000>=9*width*hz:
            rate=(rows[i][column]-rows[j][column])*hz/span
            best=max(best,rate)
    return best * (8e-6 if column=="tx" else 1)

def process(folder):
    ps=read(folder/"process.csv")
    hz=10_000_000
    def cpu(i,j):
        return (ps[j]["cpu"]-ps[i]["cpu"])*100/(ps[j]["time"]-ps[i]["time"])/ps[i]["cores"]
    assert {p["cores"] for p in ps}=={32}
    speeds=[]
    j=0
    for i in range(1,len(ps)):
        while ps[i]["time"]-ps[j]["time"]>hz: j+=1
        if ps[i]["time"]-ps[j]["time"]>=hz*.9: speeds.append(cpu(j,i))
    return dict(cpuAvg=cpu(0,-1),cpuMax1s=max(speeds),peakRssMiB=max(p["rss"] for p in ps)/2**20,
                peakPrivateMiB=max(p["private"] for p in ps)/2**20)

def graphics(folder,out):
    peak.audit(folder,out)
    cold.sockets(folder,out)
    rows=read(folder/"raw.csv")
    tally=read(out/"totals.csv")
    records=read(out/"peaks.csv")
    hz=rows[0]["hz"]
    k1,k2,k3,k4=[next(i for i,r in enumerate(rows) if r["triggers"]==v) for v in (50,100,150,200)]
    def ends(start):
        return next(i for i in range(start,len(rows)) if rows[i]["time"]-rows[start]["time"]>=2*hz)
    groups={"pre":(1,k1),"first":(k1,ends(k1)),"again":(k3,ends(k3)),"all":(1,len(rows))}
    for name,(a,b) in groups.items():
        total,=[r for r in tally if r["phase"]==name]
        for field in peak.COUNTERS:
            assert rows[b-1][field]-rows[a-1][field]==total[field]
        for p in (x for x in records if x["group"]==name):
            number=recalc(rows,hz,a,b,p["ms"],"tx" if p["metric"]=="Mbps" else "packets")
            assert abs(number-float(p["value"]))<1e-7
    def delay(k):
        t=next(r["time"] for r in rows[k:] if r["lit"]==50)
        return (t-rows[k]["time"])*1000/hz
    a=next(i for i,r in enumerate(rows) if r["spawns"]>0)
    b=next(i for i,r in enumerate(rows) if r["spawns"]==10200)
    assert rows[0]["spawns"]==0 and rows[-1]["spawns"]==10200 and a>0
    def seconds(i,j):return (rows[j]["time"]-rows[i]["time"])/hz
    more={k:rows[-1][k]-rows[0][k] for k in ("gc","loss","hints","hbytes","poses","pbytes","audio","abytes","spawns","sbytes")}
    details=dict(folder=folder.name,litMs=delay(k1),litAgainMs=delay(k3),
                 seconds=seconds(0,-1),beforeSeconds=seconds(0,k1),buildSeconds=seconds(a-1,b),
                 buildEndFromKey=seconds(k1,b),sentBeforeKey=rows[k1-1]["spawns"],
                 frameMax=max(rows[i]["spawns"]-rows[i-1]["spawns"] for i in range(1,len(rows))),
                 **more,**process(folder))
    return {(r["group"],r["ms"],r["metric"]):float(r["value"]) for r in records},details

def role_check(root,out):
    folder=root/"reuse"
    dest=out/"reuse"
    dest.mkdir(exist_ok=True)
    cold.sockets(folder,dest,True)
    summary=json.loads((folder/"scene.json").read_text(encoding="utf8"))
    assert summary["switches"]==[["Scientist",50],["FacilityGuard",50]]
    rows=read(folder/"raw.csv")
    hz=rows[0]["hz"]
    assert all(r["ready"]==50 and r["hz"]==hz for r in rows)
    on,off=[i for i in range(1,len(rows)) if rows[i]["triggers"]!=rows[i-1]["triggers"]]
    assert [rows[i]["triggers"] for i in (0,on,off)]==[0,50,100]
    lit=next(i for i in range(on,off) if rows[i]["lit"]==50)
    assert rows[-1]["lit"]==0 and rows[-1]["poses"]>0
    assert all(r["lit"]==50 for r in rows[lit:off])
    cols=("tx","packets","spawns","sbytes","poses","pbytes","loss","hbytes","abytes")
    intervals=export(dest/"intervals.csv",[
        dict(end=i,ticks=rows[i]["time"]-rows[i-1]["time"],
             **{k:rows[i][k]-rows[i-1][k] for k in cols}) for i in range(1,len(rows))])
    totals={k:sum(row[k] for row in intervals) for k in cols}
    assert all(totals[k]==rows[-1][k]-rows[0][k] for k in cols)
    assert all(row["ticks"]>0 and row["spawns"]==0 for row in intervals)
    export(dest/"summary.csv",[dict(ready=50,litMs=(rows[lit]["time"]-rows[on]["time"])*1000/hz,**totals)])
    print("Verified two role changes and 50 simultaneous users with no new model nodes")

def totals_report(src,hz,out,trials):
    # Cross-check saved interval and per-run detail against the two original
    # counter endpoints for each trial. Never combine recordings of different lengths.
    intervals=read(out/"cold/intervals.csv")
    metrics=("tx","packets","spawns","sbytes","poses","pbytes","hints","hbytes","audio","abytes","loss")
    summaries=[]
    for version in ("1.7","1.8"):
        runs=[r for r in trials if r["ver"]==version]
        detail=[r for r in intervals if r["ver"]==version]
        assert len(runs)==4
        total={k:sum(i[k] for i in detail) for k in metrics}
        elapsed=sum(r["ticks"] for r in detail)
        assert elapsed==sum(src[r["end"]]["time"]-src[r["start"]]["time"] for r in runs)
        for k in metrics:
            assert total[k]==sum(r[k] for r in runs)==sum(src[r["end"]][k]-src[r["start"]][k] for r in runs)
        summaries.append(dict(version=version,ticks=elapsed,seconds=elapsed/hz,**total,
            payload=sum(total[k] for k in ("sbytes","pbytes","hbytes","abytes")),
            avgMbps=total["tx"]*8e-6*hz/elapsed,avgPps=total["packets"]*hz/elapsed))
    a,b=export(out/"rounds.csv",summaries)
    assert a["spawns"]==b["spawns"]==20400 and a["sbytes"]==b["sbytes"]
    for k in metrics:
        assert a[k]+b[k]==sum(r[k] for r in intervals)
    fields=("tx","packets","avgMbps","avgPps","payload","hbytes","pbytes","sbytes","abytes")
    diffs=export(out/"savings.csv",[dict(metric=k,old=a[k],new=b[k],
        saved=float(a[k])-float(b[k]),pct=100*(1-float(b[k])/float(a[k]))) for k in fields])
    for row in diffs:
        k=row["metric"]
        delta=float(summaries[0][k])-float(summaries[1][k])
        assert abs(float(row["saved"])-delta)<1e-8
        assert abs(float(row["pct"])-delta*100/float(a[k]))<1e-8
        print(k,a[k],b[k],round(float(row["pct"]),3))

def main(root,out,network_only=False):
    out.mkdir(parents=True,exist_ok=True)
    a,b={},{}
    if not network_only:
        a,b=recordings(root,out)
    evaluate(root,out,a,b)
    if (root/"graphical/cold/raw.csv").exists():
        other=out/"graphical"
        other.mkdir(parents=True,exist_ok=True)
        evaluate(root/"graphical",other,{}, {})
        combine(root,out,other)

def combine(root,out,other):
    # Only pool counters from the two stationary A-B-B-A comparisons, never
    # H-key footage, reset traffic or connection setup.
    trials=[]
    usage=[]
    for name,src,dest in (("headless",root,out),("graphical",root/"graphical",other)):
        meta=json.loads((src/"cold/scene.json").read_text(encoding="utf8"))
        assert meta["headless"]==(name=="headless")
        if name=="headless": first=meta
        else: assert first["plugins"]==meta["plugins"] and first["mtu"]==meta["mtu"]
        raw=read(src/"cold/raw.csv")
        proc=read(src/"cold/process.csv")
        assert {p["cores"] for p in proc}=={32}
        assert all(p["utc"]<q["utc"] and p["time"]<q["time"] and p["cpu"]<=q["cpu"]
                   for p,q in zip(proc,proc[1:]))
        for r in read(dest/"cold/trials.csv"):
            assert raw[r["start"]]["hz"]==10_000_000
            duration=raw[r["end"]]["time"]-raw[r["start"]]["time"]
            trials.append(dict(client=name,ticks=duration,**r))
            # Take only whole OS sampling intervals inside the trigger bounds.
            start,end=raw[r["start"]]["utc"],raw[r["end"]]["utc"]
            points=[p for p in proc if start<=p["utc"]<=end]
            assert len(points)>2 and points[0]["utc"]-start<2_500_000 and end-points[-1]["utc"]<2_500_000
            def span(i,j): return points[j]["time"]-points[i]["time"]
            def cpu(i,j): return points[j]["cpu"]-points[i]["cpu"]
            k=0
            costs=[]
            for j in range(1,len(points)):
                while span(k,j)>10_000_000:k+=1
                if span(k,j)>=9_000_000:costs.append(100*cpu(k,j)/span(k,j)/32)
            usage.append(dict(client=name,run=r["run"],version=r["ver"],mode=r["mode"],
                firstUtc=points[0]["utc"],lastUtc=points[-1]["utc"],ticks=span(0,-1),cpu=cpu(0,-1),
                cpuMax1s=max(costs),peakRss=max(p["rss"] for p in points)))
    valid=export(out/"combined_trials.csv",trials)
    assert valid==trials and len(valid)==16
    process_rows=export(out/"process_trials.csv",usage)
    assert [(p["client"],p["run"]) for p in process_rows]==[(r["client"],r["run"]) for r in valid]
    sums=[]
    versions=("1.7","1.8")
    metrics=("ticks","tx","packets","spawns","sbytes","poses","pbytes","hints","hbytes","audio","abytes","loss")
    for ver in versions:
        runs=[r for r in valid if r["ver"]==ver]
        saved=[r for folder in (out,other) for r in read(folder/"rounds.csv") if r["version"]==ver]
        assert len(saved)==2 and len(runs)==8
        row={k:sum(r[k] for r in runs) for k in metrics}
        for k in metrics: assert row[k]==sum(r[k] for r in saved)
        sec=row["ticks"]/10_000_000
        group=[p for p in process_rows if p["version"]==ver]
        avg=100*sum(p["cpu"] for p in group)/sum(p["ticks"] for p in group)/32
        sums.append(dict(version=ver,seconds=sec,**row,avgMbps=row["tx"]*8e-6/sec,avgPps=row["packets"]/sec,
            cpuAvg=avg,cpuMax1s=max(float(p["cpuMax1s"]) for p in group),peakRssMiB=max(p["peakRss"] for p in group)/2**20))
    old,new=export(out/"combined_totals.csv",sums)
    for item in (old,new):
        subset=[p for p in usage if p["version"]==item["version"]]
        assert len(subset)==8 and abs(float(item["cpuAvg"])*sum(p["ticks"] for p in subset)*32/100-sum(p["cpu"] for p in subset))<1e-5
        assert max(p["cpuMax1s"] for p in subset)==float(item["cpuMax1s"])
        assert max(p["peakRss"] for p in subset)==float(item["peakRssMiB"])*2**20
    for k in metrics: assert old[k]+new[k]==sum(r[k] for r in valid)
    comparison=[]
    for phase in ("cold","warm","cycle"):
        for ms in cold.WIDTHS:
            for unit in ("Mbps","pps"):
                k=("cycle" if phase=="cycle" else "on")+str(ms)+unit.replace("pps","Pps")
                x,y=[max(float(r[k]) for r in valid if r["ver"]==ver and phase in ("cycle",r["mode"])) for ver in versions]
                pair=[r for d in (out,other) for r in read(d/"comparison.csv")
                      if (r["phase"],r["ms"],r["unit"])==(phase,ms,unit)]
                assert len(pair)==2 and x==max(float(r["old"]) for r in pair) and y==max(float(r["new"]) for r in pair)
                comparison.append(dict(phase=phase,ms=ms,unit=unit,old=x,new=y,change=y-x,reduction=100*(1-y/x)))
    for row in export(out/"combined_peaks.csv",comparison):
        x,y=float(row["old"]),float(row["new"])
        assert abs(float(row["change"])-(y-x))<1e-8 and abs(float(row["reduction"])-100*(x-y)/x)<1e-8
    print("Checked 16 paired trials and 1,600 toggles across both client modes.")

def cadence(folder,out):
    # Native frame timestamps, before the recorder resamples the video at 30 Hz.
    meta=json.loads((folder/"timing.json").read_text(encoding="utf8"))
    rows=read(folder/"render.csv")
    hz=meta["hz"]
    gaps=[]
    for i,r in enumerate(rows):
        q=r["qpc"]
        a,b=meta["cuts"][r["scene"]]
        assert a*hz<=(q-meta["origin"])*meta["fps"]<b*hz
        action=next((j for j,k in enumerate(meta["keys"]) if 0<=q-k<(1.05 if j%2 else .86)*hz),-1)
        assert r["action"]==action
        if i and rows[i-1]["scene"]==r["scene"]:
            prev=rows[i-1]
            assert r["index"]==prev["index"]+1 and q>prev["qpc"]
            if action>=0 and prev["action"]==action:
                gaps.append(dict(action=action,frame=r["index"],ticks=q-prev["qpc"]))
    detail=export(out/"render_intervals.csv",gaps)
    summary=[]
    for j in range(4):
        stamps=[r["qpc"] for r in rows if r["action"]==j]
        ticks=[r["ticks"] for r in detail if r["action"]==j]
        assert len(ticks)==len(stamps)-1 and sum(ticks)==stamps[-1]-stamps[0]
        summary.append(dict(action=j,frames=len(stamps),fps=len(ticks)*hz/sum(ticks),maxMs=max(ticks)*1000/hz))
    saved=export(out/"render.csv",summary)
    assert sum(r["frames"] for r in saved)==len(detail)+4
    assert all(abs(float(r["fps"])-s["fps"])<1e-6 for r,s in zip(saved,summary))

def recordings(root,out):
    current=root/"Nocturne.dll"
    if current.exists():
        assert hashlib.sha256(current.read_bytes()).hexdigest()==json.loads((root/"capture/timing.json").read_text())["dll"]
    a,old=graphics(root/"reference",out/"reference")
    b,new=graphics(root/"capture",out/"capture")
    cadence(root/"reference",out/"reference")
    cadence(root/"capture",out/"capture")
    assert old["sentBeforeKey"]==10200 and new["sentBeforeKey"]==10200
    assert old["sbytes"]==new["sbytes"] and new["frameMax"]<=54
    export(out/"recordings.csv",[old,new])
    role_check(root,out)
    return a,b

def evaluate(root,out,a,b):
    cold.audit(root/"cold",out/"cold")
    src=read(root/"cold/raw.csv")
    hz=src[0]["hz"]
    trials=read(out/"cold/trials.csv")
    totals_report(src,hz,out,trials)
    for r in trials:
        lo=r["start"]+1
        for label,end in (("on",next(i for i in range(lo,len(src)) if src[i]["time"]-src[lo-1]["time"]>=2*hz)),("cycle",r["end"]+1)):
            for length in cold.WIDTHS:
                for unit,key in (("Mbps","tx"),("Pps","packets")):
                    v=recalc(src,hz,lo,end,length,key)
                    assert abs(v-float(r[label+str(length)+unit]))<1e-6
    for version,values in (("1.7",a),("1.8",b)):
        runs=[r for r in trials if r["ver"]==version]
        for length in cold.WIDTHS:
            for unit in ("Mbps","pps"):
                for name,kind in (("cold","on"),("warm","on"),("cycle","cycle")):
                    values[name,length,unit]=max(float(r[kind+str(length)+unit.replace("pps","Pps")]) for r in runs if name=="cycle" or r["mode"]==name)
    assert a.keys()==b.keys()
    diff=export(out/"comparison.csv",[
        dict(phase=k[0],ms=k[1],unit=k[2],old=a[k],new=b[k],change=b[k]-a[k],reduction=100*(1-b[k]/a[k]))
        for k in a])
    for r in diff:
        k=r["phase"],r["ms"],r["unit"]
        assert abs(float(r["change"])-(b[k]-a[k]))<1e-8
        assert abs(float(r["reduction"])-100*(a[k]-b[k])/a[k])<1e-8
    print("All saved totals, peaks and changes verified.", out)

if __name__=="__main__":
    if not __debug__: raise SystemExit("Run without -O")
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("root",type=Path)
    p.add_argument("--out",type=Path,required=True)
    p.add_argument("--network-only",action="store_true")
    args=p.parse_args()
    main(args.root,args.out,args.network_only)
