"""Audit 50-connection, stationary, per-trial cache resets (A = 1.7, B = 1.8)."""
from bisect import bisect_left
from pathlib import Path
from peak import read, export
from argparse import ArgumentParser

WIDTHS = (1000,250,100)

def sockets(folder, out, reused=False):
    before, after = (read(folder / (s+".csv")) for s in ("before","after"))
    for group in (before, after):
        assert len(group) == 49
        for k in ("localPort","netId","slot"):
            assert len({r[k] for r in group}) == 49
        assert all(r["connected"] == r["ready"] == "True" and not r["error"] for r in group)
    changes = []
    keys = ("slot","netId","localPort")
    counts = ("receivedBytes","sentBytes","receivedPackets","spawnMessages")
    for b in before:
        a, = [r for r in after if r["slot"] == b["slot"]]
        assert all(a[k] == b[k] for k in keys)
        diff = {k:a[k]-b[k] for k in counts}
        assert all(v>0 or (reused and k=="spawnMessages" and v==0) for k,v in diff.items())
        changes.append(dict(**{k:b[k] for k in keys}, **diff))
    verified = export(out/"peers.csv",changes)
    assert changes == verified
    for k in counts:
        assert sum(r[k] for r in verified) == sum(r[k] for r in after) - sum(r[k] for r in before)

def audit(folder,out):
    out.mkdir(exist_ok=True,parents=True)
    sockets(folder,out)
    rows = read(folder/"raw.csv")
    t = [r["time"] for r in rows]
    hz = rows[0]["hz"]
    assert t == sorted(set(t)) and all(r["hz"]==hz and r["ready"]==50 for r in rows)
    # Load.Sample saves a frame just BEFORE dispatching all 50 toggles.
    boundaries = [i-1 for i in range(1,len(rows)) if rows[i]["triggers"]!=rows[i-1]["triggers"]]
    assert [rows[i]["triggers"] for i in boundaries] == list(range(0,800,50)) and rows[-1]["triggers"]==800
    fields = ("tx","packets","loss","spawns","sbytes","poses","pbytes","hints","hbytes","audio","abytes","allocated","gc","moved")
    windows, rejected, runs, intervals = [], [], [], []
    assigned = set()
    for run,ver in enumerate(("1.7","1.7","1.8","1.8","1.8","1.8","1.7","1.7"),1):
        fresh = run%2==1
        duration = 9.1 if fresh else 5
        a,off = boundaries[2*run-2:2*run]
        b = bisect_left(t,t[off]+24*hz//10)
        assert a>0 and b<len(rows) and duration*hz <= t[off]-t[a] < (duration+.4)*hz
        assert rows[a]["lit"]==rows[b]["lit"]==0
        light = next(i for i in range(a,off) if rows[i]["lit"] == 50)
        dark = next(i for i in range(off,b) if rows[i]["lit"]==0)
        assert all(rows[i]["lit"]==50 for i in range(light,off+1))
        assert all(rows[i]["lit"]==0 for i in range(dark,b+1))
        done = next(i for i in range(a,b+1) if rows[i]["spawns"]-rows[a]["spawns"]==(10200 if fresh else 0))
        pose = next(i for i in range(a+1,off) if rows[i]["poses"]>rows[a]["poses"])
        ready = rows[pose]["spawns"]-rows[a]["spawns"]
        # Aggregate service counters, not client-side render acknowledgments.
        assert ready>=50*48 if fresh else ready==0
        def ms(i): return (t[i]-t[a])*1000/hz
        for i in range(a+1,b+1):
            assert i not in assigned
            assigned.add(i)
            first = int(t[i]-t[a]<2*hz)
            delta = {k:rows[i][k]-rows[i-1][k] for k in fields}
            assert min(delta.values())>=0
            intervals.append(dict(run=run,ver=ver,end=i,ticks=t[i]-t[i-1],first=first,**delta))
            for width in WIDTHS:
                ticks = hz*width//1000
                j = bisect_left(t,t[i]-ticks)
                span = t[i]-t[j]
                w = dict(run=run,ver=ver,first=first,width=width,start=j,end=i,ticks=span,
                         tx=rows[i]["tx"]-rows[j]["tx"],packets=rows[i]["packets"]-rows[j]["packets"])
                (windows if 10*span>=9*ticks else rejected).append(w)
        runs.append(dict(run=run,ver=ver,mode="cold" if fresh else "warm",start=a,end=b,off=off,litMs=ms(light),modelMs=ms(done),
                         darkMs=ms(dark)-ms(off),poseMs=ms(pose),poseIndex=pose,createdByPose=ready,
                         firstPoseCount=rows[pose]["poses"]-rows[a]["poses"]))
    # Keep setup, reset and post-test traffic explicitly outside trial totals.
    gaps = [dict(end=i,ticks=t[i]-t[i-1],**{k:rows[i][k]-rows[i-1][k] for k in fields})
            for i in range(1,len(t)) if i not in assigned]
    valid = export(out/"intervals.csv",intervals)
    ignored = export(out/"outside.csv",gaps)
    assert len(ignored)+len(valid)==len(t)-1 and valid==intervals and ignored==gaps
    for k in fields:
        assert sum(d[k] for d in valid+ignored)==rows[-1][k]-rows[0][k]
    good = export(out/"windows.csv",windows)
    bad = export(out/"excluded.csv",rejected,windows[0])
    assert good==windows and bad==rejected and len(good)+len(bad)==len(WIDTHS)*len(valid)
    for r in runs:
        part = [x for x in valid if x["run"]==r["run"]]
        prefix = [x for x in part if x["end"]<=r["poseIndex"]]
        assert sum(x["poses"] for x in prefix)==prefix[-1]["poses"]==r["firstPoseCount"]
        assert sum(x["spawns"] for x in prefix)==r["createdByPose"]
        assert abs(r["poseMs"]-sum(x["ticks"] for x in prefix)*1000/hz)<1e-7
        for k in fields:
            r[k] = sum(x[k] for x in part)
            assert r[k]==rows[r["end"]][k]-rows[r["start"]][k]
        assert r["spawns"]==(10200 if r["mode"]=="cold" else 0) and r["moved"]==0 and r["litMs"]<2000
        r["maxBatch"]=max(x["spawns"] for x in part)
        r["firstSpawns"]=sum(x["spawns"] for x in part if x["first"])
        for width in WIDTHS:
            for name,first in (("on",True),("cycle",False)):
                group = [x for x in good if x["run"]==r["run"] and x["width"]==width and (not first or x["first"])]
                for k,label,factor in (("tx","Mbps",8e-6),("packets","Pps",1)):
                    best = max(group,key=lambda x:x[k]/x["ticks"])
                    assert all(best[k]*x["ticks"] >= x[k]*best["ticks"] for x in group)
                    r[name+str(width)+label]=best[k]*hz*factor/best["ticks"]
    saved = export(out/"trials.csv",runs)
    assert sum(r["spawns"] for r in saved)==40800
    for r in saved:
        print(r["run"],r["ver"], *(k+"="+str(round(float(r[k]),3)) for k in
              ("litMs","modelMs","loss","maxBatch","firstSpawns","on1000Mbps","on1000Pps","on250Mbps","on250Pps","cycle1000Mbps","cycle250Mbps")))
    for k in fields:
        assert sum(r[k] for r in saved)==sum(x[k] for x in valid)
    for ver in ("1.7","1.8"):
        subset=[r for r in saved if r["ver"]==ver]
        assert len(subset)==4
        for k in fields:
            assert sum(r[k] for r in subset)==sum(d[k] for d in valid if d["ver"]==ver)
    print("Verified all 4 resets and 800 toggles",out)

if __name__=="__main__":
    if not __debug__: raise SystemExit("Run without -O")
    p=ArgumentParser(description=__doc__)
    p.add_argument("folder",type=Path)
    p.add_argument("--out",required=True,type=Path)
    a=p.parse_args()
    audit(a.folder,a.out)
