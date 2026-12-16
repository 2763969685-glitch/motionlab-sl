"""Verify actual post-spawn toy setters over the same six seconds as the 1.10 replay."""
from pathlib import Path
import csv,json
from collections import Counter
from itertools import product
import baseline

HERE=Path(__file__).resolve().parent
FIELDS=('position','rotation','changes')
MODES=('old','near','far')
def report(lite=False):
    ts,sockets,frames=baseline.load_frames(HERE/'targets.csv')
    if lite:sockets=['Head','Chest']
    expected=set(product(range(1,len(ts)),sockets))
    # Keep a full timeseries for verification, then count only effective updates.
    data={m:{} for m in (MODES[1:] if lite else MODES)}
    if not lite:
        old=baseline.simulate(ts,sockets,frames)
        data['old']=dict.fromkeys(expected,(0,0))
        for e in old['event_details']:
            data['old'][ts.index(e['time']),e['socket']]=(int(e['position_write']),int(e['rotation_write']))
    maxima={m:[0.,0.] for m in MODES[1:]}
    prefix='lite-' if lite else ''
    with (HERE/(prefix+'changes.csv')).open(encoding='utf-8-sig') as f:
        for r in csv.DictReader(f):
            m,k,name=r['mode'],int(r['frame']),r['name']
            assert m in maxima and name in sockets
            p,q=int(r['position']),int(r['rotation'])
            assert p in (0,1) and q in (0,1)
            if k==0:
                assert not (p or q)
                continue
            assert (k,name) not in data[m]
            data[m][k,name]=(p,q)
            for j,metric in enumerate(['error_mm','error_deg']):
                maxima[m][j]=max(maxima[m][j],float(r[metric]))
    assert all(set(samples)==expected for samples in data.values())
    # Round-trip the event list before grouping to keep totals tied to the delivered detail.
    path=HERE/(prefix+'traffic-events.csv')
    with path.open('w',newline='',encoding='utf8') as f:
        w=csv.writer(f)
        w.writerow(['mode','frame','name',*FIELDS[:2]])
        for m,samples in data.items():
            for (k,name),(p,q) in sorted(samples.items()):
                if p or q:w.writerow([m,k,name,p,q])
    with path.open(encoding='utf8') as f:
        events=list(csv.DictReader(f))
    assert len(events)==len({(r['mode'],r['frame'],r['name']) for r in events})
    result={}
    for m,values in data.items():
        rows=[r for r in events if r['mode']==m]
        assert {(int(r['frame']),r['name']):(int(r['position']),int(r['rotation'])) for r in rows}=={k:v for k,v in values.items() if any(v)}
        groups={}
        for name in sorted(sockets):
            pieces=[r for r in rows if r['name']==name]
            got=[sum(int(r[f]) for r in pieces) for f in FIELDS[:2]]+[len(pieces)]
            pairs=[values[k,name] for k in range(1,len(ts))]
            want=[sum(p[i] for p in pairs) for i in (0,1)]+[sum(any(p) for p in pairs)]
            assert got==want,(m,name,got,want)
            groups[name]=got
        sums=list(map(sum,zip(*groups.values())))
        assert sums==[sum(p[i] for p in values.values()) for i in (0,1)]+[len(rows)]
        peak=max(Counter(r['frame'] for r in rows).values())
        assert peak==max(sum(any(values[k,s]) for s in sockets) for k in range(1,len(ts)))
        result[m]=dict(groups=groups,totals=sums,peak=peak)
        if m in maxima:result[m]['max_error_mm_deg']=maxima[m]
    if not lite:
        assert result['old']['totals']==[old['totals'][k] for k in ('position_writes','rotation_writes','union_events')]
    for i in range(3):
        assert result['far']['totals'][i]<result['near']['totals'][i]
        if not lite:assert result['near']['totals'][i]<result['old']['totals'][i]
    assert sum(v['totals'][2] for v in result.values())==len(events)
    return result

if __name__=='__main__':
    for prefix in ('','lite-'):
        result=report(bool(prefix))
        for m,item in result.items():
            print(prefix+m,item['totals'],'peak',item['peak'],'max error',item.get('max_error_mm_deg'),'delta 0')
        (HERE/(prefix+'traffic.json')).write_text(json.dumps(result,indent=2)+'\n','utf8')
