"""Reconcile per-root writes in the offline eight-player replay. No spawn or colour events."""
import csv
import json
from collections import Counter, defaultdict
from pathlib import Path

HERE=Path(__file__).resolve().parent

def summarize(filename, baseline=False):
    cases=defaultdict(list)
    with (HERE/filename).open(encoding='utf-8-sig') as src:
        for row in csv.DictReader(src):
            fps,hitch,frame,owner,root=map(int,(row[k] for k in ('fps','hitch','frame','owner','root')))
            assert 1<=frame<=6*fps and 0<=owner<8 and 0<=root<104
            limit=0 if baseline else int(row['budget'])
            cases[fps,hitch].append((frame,owner,root,limit))
    assert set(cases)==({(60,0)} if baseline else {(60,0),(60,1),(30,0),(20,0)})
    result={}
    for (fps,hitch),rows in cases.items():
        assert len({(f,r) for f,_,r,_ in rows})==len(rows)
        by_frame=Counter(f for f,_,_,_ in rows)
        by_owner=Counter(o for _,o,_,_ in rows)
        assert set(by_owner)==set(range(8))
        # Independently regroup by root and player, then reconstruct every frame.
        per_owner=[Counter() for _ in range(8)]
        identity={}
        limits={}
        for frame,owner,root,limit in rows:
            assert identity.setdefault(root,owner)==owner
            assert limits.setdefault(frame,limit)==limit
            per_owner[owner][frame]+=1
        assert all(sum(g.values())==by_owner[i] for i,g in enumerate(per_owner))
        for f in range(1,6*fps+1):
            n=sum(g[f] for g in per_owner)
            assert n==by_frame[f]
            if n and not baseline:assert n<=limits[f]<=8*(120//fps)
        assert sum(by_owner.values())==sum(by_frame.values())==len(rows)
        key=str(fps)+('-hitch' if hitch else '')
        result[key]=dict(peak=max(by_frame.values()),total=len(rows),players=[by_owner[i] for i in range(8)])
    return result

def report():
    old=summarize('crowd-1.21.csv',True)['60']
    modes=summarize('crowd-events.csv')
    current=modes['60']
    delta=[b-a for a,b in zip(old['players'],current['players'])]
    assert sum(delta)==current['total']-old['total']
    assert current['peak']<old['peak'] and current['total']<old['total']
    return {'1.21':old,'1.22':modes,'change_60hz':delta}

if __name__=='__main__':
    data=report()
    (HERE/'crowd.json').write_text(json.dumps(data,indent=2)+'\n','utf8')
    print(json.dumps(data))
