"""Audit a 1.9 dual-plugin 50-player trial directory. Python 3.10+, no dependencies."""
import argparse, math, statistics
from bisect import bisect_right, bisect_left
from collections import Counter, defaultdict
from pathlib import Path
from peak import read, export

if not __debug__:
    raise RuntimeError("Assertions must be enabled")
COUNTERS = "tx rx packets received loss spawns sbytes poses pbytes hints hbytes audio abytes triggers moved gc".split()
SIZES = "hbytes abytes sbytes pbytes".split()
SUMS = ["ticks","recognized","cpuTicks","cpuSpan",*COUNTERS]
WIDTHS = (100,250,1000)
PEAKS = [f"{k}{w}" for w in WIDTHS for k in ("mbps","pps")]
SHAPES = {"H":10200, "J":10150}
def save(out, name, rows):
    assert rows
    data = export(out/(name+".csv"), rows)
    assert len(data)==len(rows)
    for row,back in zip(rows,data):
        assert set(row)==set(back)
        for k,x in row.items():
            assert (x==float(back[k]) if isinstance(x,float) else x==back[k]),(name,k,x,back[k])
    return [{k:float(v) if isinstance(rows[0][k],float) else v for k,v in row.items()} for row in data]

def sockets(d,out):
    a,b = [read(d/f"{s}.csv") for s in ("before","after")]
    for batch in (a,b):
        assert len(batch)==49 and {r["slot"] for r in batch}==set(range(2,51))
        for k in ("localPort","netId"): assert len({r[k] for r in batch})==49
        assert all(r["connected"]==r["ready"]=="True" and r["error"]=="" for r in batch)
    rows=[]
    for s in sorted(a,key=lambda r:r["slot"]):
        e,=[r for r in b if r["slot"]==s["slot"]]
        assert all(s[k]==e[k] for k in ("netId","localPort"))
        dif={k:e[k]-s[k] for k in ("receivedBytes","sentBytes","receivedPackets","spawnMessages")}
        assert min(dif.values())>0
        rows.append(dict(slot=s["slot"],**dif))
    for row in save(out,"peers",rows):
        assert row["receivedBytes"]>0

def audit(d,out):
    out.mkdir(parents=True,exist_ok=True)
    sockets(d,out)
    raw=read(d/"raw.csv")
    ev=read(d/"events.csv")
    proc=read(d/"process.csv")
    hz=raw[0]["hz"]
    ts=[r["time"] for r in raw]
    assert hz==10_000_000 and sorted(set(ts))==ts and {r["hz"] for r in raw}=={hz}
    assert all(r["ready"]==50 and 0<=r["lit"]<=50 for r in raw)
    # Stopwatch in Unity/Mono and the Windows sampler have different origins.
    # UTC identifies the offset; all measured durations use monotonic counters.
    def epoch(rows):
        offsets=[r["utc"]-r["time"] for r in rows]
        ref=round(statistics.median(offsets))
        assert max(abs(x-ref) for x in offsets)<hz*.05
        return ref
    skew=epoch(raw)-epoch(proc)
    tick=[p["time"] for p in proc]
    cores=proc[0]["cores"]
    assert cores>0 and all(p["cores"]==cores for p in proc)
    assert sorted(set(tick))==tick and all(x["cpu"]<=y["cpu"] for x,y in zip(proc,proc[1:]))
    def cpu(a,b):
        i,j=[bisect_right(tick,ts[z]+skew)-1 for z in (a,b)]
        assert 0<=i<j<len(proc) and ts[b]+skew-tick[j]<hz*.25
        def rate(x,y):return 100*(proc[y]["cpu"]-proc[x]["cpu"])/(tick[y]-tick[x])/cores
        peak=max(rate(x,y) for y in range(i+1,j+1) if (x:=bisect_right(tick,tick[y]-hz)-1)>=i)
        return dict(cpuTicks=proc[j]["cpu"]-proc[i]["cpu"],cpuSpan=tick[j]-tick[i],cpuPct=rate(i,j),
                    cpuPeak1s=peak,rssMiB=max(r["rss"] for r in proc[i:j+1])/2**20,
                    privateMiB=max(r["private"] for r in proc[i:j+1])/2**20)
    def diff(i,j):
        v={k:raw[j][k]-raw[i][k] for k in COUNTERS}
        assert min(v.values())>=0,(i,j,v)
        return dict(ticks=ts[j]-ts[i],recognized=sum(v[k] for k in SIZES),**v)
    def rates(r):
        seconds=r["ticks"]/hz
        return dict(seconds=seconds,mbps=r["tx"]*8e-6/seconds,pps=r["packets"]/seconds)
    groups=defaultdict(list)
    for e in ev:groups[e["trial"]].append(e)
    assert list(groups)==list(range(1,17))
    assert [e["time"] for e in ev]==sorted(set(e["time"] for e in ev))
    idx={t:i for i,t in enumerate(ts)}
    bounds={}; assigned={};checks=[]; windows=[];excluded=[]; intervals=[]; idle=[]
    for trial,marks in groups.items():
        scene,={e["scenario"] for e in marks}
        code,mode=scene.split("_")
        assert code in ("H","J","HJ","JH") and mode in ("cold","warm")
        assert [e["key"] for e in marks]==list(code)+[code[-1],"END"]
        ids=[idx[e["time"]] for e in marks]
        start,off,end=ids[0],ids[-2],ids[-1]
        focus=ids[-3]  # target key, including the queued handoff
        assert raw[start]["lit"]==raw[end]["lit"]==0
        assert end>off and ts[end]-ts[off]>=hz*2.4
        def elapsed(i,j):return (ts[j]-ts[i])/hz
        on=next(i for i in range(start,ids[1]) if raw[i]["lit"]==50)
        assert all(r["lit"]==50 for r in raw[on:ids[1]+1])
        if len(code)==2:
            release=next(i for i in range(focus,off) if raw[i]["lit"]==0)
            on=next(i for i in range(release,off) if raw[i]["lit"]==50)
        down=next(i for i in range(off,end) if raw[i]["lit"]==0)
        assert all(r["lit"]==50 for r in raw[on:off+1]) and all(r["lit"]==0 for r in raw[down:end+1])
        for i,j in zip(ids,ids[1:]):
            assert raw[i+1]["triggers"]-raw[i]["triggers"]==50 and raw[j]["triggers"]-raw[i]["triggers"]==50
        expected=SHAPES[code[-1]] if mode=="cold" else 0
        assert diff(start,end)["spawns"]==diff(focus,off)["spawns"]==expected,(trial,diff(start,end))
        complete=next(i for i in range(focus,off+1) if raw[i]["spawns"]-raw[focus]["spawns"]==expected)
        checks.append(dict(trial=trial,scenario=scene,start=start,focus=focus,off=off,end=end,
                           allLitSec=elapsed(focus,on),allOffSec=elapsed(off,down),modelSec=elapsed(focus,complete)))
        bounds[trial]=(start,focus,off,end,scene)
        left=bisect_right(ts,ts[start]-hz*11//10)-1
        assert left>=0 and left not in assigned
        base=diff(left,start)
        assert base["recognized"]==base["triggers"]==0 and not any(r["lit"] for r in raw[left:start+1])
        idle.append(dict(trial=trial,start=left,end=start,**base,**rates(base),**cpu(left,start)))
        for i in range(start+1,end+1):
            assert i not in assigned
            assigned[i]=trial
            intervals.append(dict(trial=trial,scenario=scene,end=i,**diff(i-1,i)))
            for ms in WIDTHS:
                # Only whole observed intervals, at least the named width. Never
                # borrow a pre-press sample or extrapolate a short frame.
                j=bisect_right(ts,ts[i]-hz*ms//1000)-1
                if j<start:
                    excluded.append(dict(trial=trial,end=i,ms=ms,reason="pre-trigger"))
                    continue
                sp=elapsed(j,i)
                windows.append(dict(trial=trial,start=j,end=i,ms=ms,ticks=ts[i]-ts[j],
                    mbps=(raw[i]["tx"]-raw[j]["tx"])*8e-6/sp,pps=(raw[i]["packets"]-raw[j]["packets"])/sp))
    assert Counter(c["scenario"] for c in checks)==Counter({s+"_"+m:2 for s in ("H","J","HJ","JH") for m in ("cold","warm")})
    checks=save(out,"timings",checks)
    good=save(out,"intervals",intervals)
    other=save(out,"outside",[dict(end=i,**diff(i-1,i)) for i in range(1,len(ts)) if i not in assigned])
    assert len(good)+len(other)==len(ts)-1
    assert {r["end"] for r in good+other}==set(range(1,len(ts)))
    for k,v in diff(0,len(ts)-1).items():assert sum(x[k] for x in good+other)==v
    valid=save(out,"windows",windows)
    reject=save(out,"excluded",excluded)
    assert len(valid)+len(reject)==len(good)*3
    by_trial=defaultdict(list)
    for w in valid:by_trial[w["trial"]].append(w)
    pre=save(out,"baseline",idle)
    def summarize(records):
        t={k:sum(r[k] for r in records) for k in SUMS}
        return dict(**t,**rates(t),cpuPct=100*t["cpuTicks"]/t["cpuSpan"]/cores,
                    **{k:max(r[k] for r in records) for k in ("cpuPeak1s","rssMiB","privateMiB")})
    baseline=summarize(pre)
    def peak(tid,a,b):
        # Independently find the left endpoints with a moving pointer.
        p={}
        for ms in WIDTHS:
            ws=[w for w in by_trial[tid] if w["ms"]==ms and a<=w["start"]<w["end"]<=b]
            maximum=[0.,0.]
            left=a
            count=0
            for right in range(a+1,b+1):
                while (ts[right]-ts[left+1])*1000>=hz*ms:left+=1
                span=ts[right]-ts[left]
                if span*1000<hz*ms:continue
                count+=1
                maximum[0]=max(maximum[0],(raw[right]["tx"]-raw[left]["tx"])*hz*8e-6/span)
                maximum[1]=max(maximum[1],(raw[right]["packets"]-raw[left]["packets"])*hz/span)
            assert count==len(ws)>0
            for k,rate in zip(("mbps","pps"),maximum):
                v=max(w[k] for w in ws)
                assert math.isclose(rate,v,abs_tol=1e-9)
                p[k+str(ms)]=v
        return p
    for phase in ("cycle","target","first2s"):
        rows=[]
        for trial,(start,focus,off,end,scene) in bounds.items():
            a=start if phase=="cycle" else focus
            b=end if phase!="first2s" else bisect_left(ts,ts[focus]+2*hz)
            sample=[r for r in good if r["trial"]==trial and a<r["end"]<=b]
            actual=diff(a,b)
            for k,v in actual.items():assert sum(x[k] for x in sample)==v
            rows.append(dict(trial=trial,scenario=scene,start=a,end=b,**actual,**rates(actual),**peak(trial,a,b),**cpu(a,b)))
        rounds=save(out,phase+"_rounds",rows)
        totals=[]
        for scenario in sorted({row["scenario"] for row in rounds})+["all"]:
            sub=[r for r in rounds if scenario=="all" or r["scenario"]==scenario]
            total=summarize(sub)
            for k in diff(0,1):
                assert sum(raw[r["end"]][k]-raw[r["start"]][k] if k in COUNTERS else diff(r["start"],r["end"])[k] for r in sub)==total[k]
            totals.append(dict(scenario=scenario,trials=len(sub),**total,**{k:max(r[k] for r in sub) for k in PEAKS},
                        deltaMbps=total["mbps"]-baseline["mbps"],deltaPps=total["pps"]-baseline["pps"]))
        totals=save(out,phase+"_summary",totals)
        for k in SUMS:assert sum(r[k] for r in totals[:-1])==totals[-1][k]==sum(r[k] for r in rounds)
        for r in totals:
            assert math.isclose(r["mbps"]-r["deltaMbps"],baseline["mbps"],abs_tol=1e-10)
            assert math.isclose(r["pps"]-r["deltaPps"],baseline["pps"],abs_tol=1e-10)
        if phase=="cycle":
            for k in diff(0,1):
                assert totals[-1][k]+sum(x[k] for x in other)==diff(0,len(ts)-1)[k]
    save(out,"idle_summary",[dict(cores=cores,**baseline)])
    print(f"Verified {len(groups)} rounds, {len(good)} effective intervals, {len(other)} outside, {len(valid)} rolling windows.")
if __name__=="__main__":
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument("source",type=Path)
    ap.add_argument("output",type=Path)
    args=ap.parse_args()
    audit(args.source,args.output)
