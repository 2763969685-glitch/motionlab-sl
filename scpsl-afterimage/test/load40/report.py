"""Audit 40-player in-game samples from the offline host. Python 3.9+, stdlib."""
import csv
import itertools
import sys
from pathlib import Path

LABELS = ('blue_old','blue_new','gold_old','gold_new','green_new','green_old')
LEGACY = tuple(g for g in LABELS if g!='gold_old')
METRICS = ('recipients','hintBytes','packets','bytes')
def check(ok, *why):
    if not ok:
        raise ValueError(why)
def read(path):
    with path.open(encoding='utf-8-sig', newline='') as f:
        return [{k:int(v) if v.lstrip('-').isdigit() else v for k,v in r.items()} for r in csv.DictReader(f)]
def write(path,rows,keys=None):
    with path.open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,fieldnames=keys or list(rows[0]))
        w.writeheader()
        w.writerows(rows)
def bucket(rows,key):
    return [r for r in rows if (r['label'],r['phase'])==key]
def sums(rows,k):
    return sum(r[k] for r in rows)

def main(src,out):
    check(src.resolve()!=out.resolve(),'keep raw and derived files separate')
    out.mkdir(parents=True,exist_ok=True)
    raw={k:read(src/(k+'.csv')) for k in ('frames','windows','starts','peers','hints','audio')}
    labels=tuple(r['label'] for r in raw['windows'] if r['phase']=='play')
    check(labels in (LABELS,LEGACY),'unexpected trial order',labels)
    keys=[(g,phase) for g in labels for phase in ('idle','play')]
    check([(r['label'],r['phase']) for r in raw['windows']]==keys,'windows')
    check(len(raw['starts'])==40*len(labels) and len(raw['peers'])==78*len(labels),'incomplete cohort')
    for source,fields in [('starts',('player','connection','netId')),('peers',('slot','netId','localPort'))]:
        identities={tuple(r[k] for k in fields) for r in raw[source]}
        check(len(identities)==(40 if source=='starts' else 39),source,'cohort changed')
    check(all(m['type']=='AudioMessage' for m in raw['audio']) and
          all(m['type']!='AudioMessage' for m in raw['hints']),'message streams')
    valid,excluded=[],[]
    for r in raw['hints']+raw['audio']:
        check((r['label'],r['phase']) in keys and r['totalBytes']==r['bytes']*r['count']
              and 0<r['count']<=40 and r['bytes']>0,'message',r)
        if r['phase']=='play' and r['type']=='TextHint':
            valid.append(r)
        else:
            excluded.append(dict(r,reason='idle' if r['phase']=='idle' else 'non-text'))
    check(valid,'no play TextHint')
    write(out/'details.csv',valid)
    write(out/'excluded.csv',excluded,[*valid[0],'reason'])
    retained=read(out/'details.csv')
    check(valid==retained and excluded==read(out/'excluded.csv'),'detail round trip')
    results=[]
    intervals=[]
    accepted=[]
    for key,w in zip(keys,raw['windows']):
        label,phase=key
        old=label.endswith('_old')
        playing=phase=='play'
        role='ChaosRifleman' if label.startswith('green') else 'NtfSergeant'
        series=bucket(raw['frames'],key)
        check(len(series)>1,key,'missing samples')
        first,last=series[0],series[-1]
        hz=first['hz']
        ticks=last['time']-first['time']
        check(8*hz<=ticks<8.25*hz and w['role']==role and w['hz']==hz and len(series)==w['frames'],key,'window')
        check(w['start']==first['time'] and w['stop']==last['time'] and abs(float(w['elapsedMs'])-ticks*1000/hz)<.00001,key,'clock')
        for f in series:
            check(f['peers']==f['roleCount']==f['ready']==40 and f['hz']==hz,key,'continuity')
            check(f['oldActive' if old else 'newActive'] in (0,40) and not f['newActive' if old else 'oldActive'],key,'cross-talk')
        active=[f['oldActive']+f['newActive'] for f in series]
        check(active==sorted(active,reverse=True) and active[0]==40*playing and not active[-1],key,'active')
        for k in ('packets','bytes','loss','ready','roleCount','oldActive','newActive'):
            cap=k[0].upper()+k[1:]
            check(w['start'+cap]==first[k] and w['stop'+cap]==last[k],key,'bounds',k)
        for source,n,c,b in [('hints','events','recipients','hintBytes'),('audio','audioEvents','audioRecipients','audioBytes')]:
            msgs=bucket(raw[source],key)
            check([m['seq'] for m in msgs]==list(range(1,len(msgs)+1)),key,source,'sequence')
            for msg in msgs:
                check(w['start']<=msg['time']<=w['stop'] and msg['hz']==hz and
                      abs(float(msg['elapsedMs'])-(msg['time']-w['start'])*1000/hz)<.00001,key,source,'offset')
            for field,j in ((n,len(msgs)),(c,sums(msgs,'count')),(b,sums(msgs,'totalBytes'))):
                check(first[field]==0 and last[field]==w[field]==j,key,field)
        text=bucket(retained,key)
        hints=bucket(raw['hints'],key)
        retained_seq={r['seq'] for r in text}
        check([m['frame'] for m in text]==sorted(m['frame'] for m in text),key,'frame order')
        for num,items in itertools.groupby(text,key=lambda r:r['frame']):
            batch=list(items)
            check(len(batch)==40 and all(m['count']==1 for m in batch) and len({m['bytes'] for m in batch})==1,key,num,'partial batch')
        if playing:
            check(text and series[0]['time']==prev['time'] and all(prev[k]==first[k] for k in ['packets','bytes','loss']),key,'boundary')
            starts=[s for s in raw['starts'] if s['label']==label]
            check(len(starts)==40 and len({s['startAt'] for s in starts})==1 and
                  all(s['accepted']==1 and s['frame']==first['frame'] and s['role']==role for s in starts),key,'trigger')
            check(all(len({s[k] for s in starts})==40 for k in ('connection','player','netId')),key,'duplicate')
            edges=[]
            for edge in ('before','after'):
                peers=[p for p in raw['peers'] if p['label']==label and p['edge']==edge]
                check(len(peers)==39 and {p['slot'] for p in peers}==set(range(2,41)) and
                      len({p['netId'] for p in peers})==len({p['localPort'] for p in peers})==39 and
                      {p['netId'] for p in peers}<{s['netId'] for s in starts} and
                      all(p['ready']==p['connected']=='True' and not p['error'] for p in peers),key,edge)
                edges.append({p['slot']:p for p in peers})
            for slot,p in edges[0].items():
                q=edges[1][slot]
                check(all(q[k]==p[k] for k in ['netId','localPort']) and
                      all(q[k]>p[k] for k in ['sentBytes','receivedBytes','receivedPackets']),key,'peer',slot)
                got=q['hintMessages']-p['hintMessages']
                # The peer meter covers both windows, including excluded HintMessage types.
                check(got*40==prev['recipients']+last['recipients'],key,slot,'hint receipts',got)
                accepted.append(dict(label=label,slot=slot,receivedHints=got))
        prev=last
        detail=[]
        for a,b in zip(series,series[1:]):
            d=dict(label=label,phase=phase,time=b['time'],ticks=b['time']-a['time'],hz=hz)
            for k in ('packets','bytes','loss','received','rx'):
                d[k]=b[k]-a[k]
            # Validate all raw hint counters, then retain only the exported play TextHint rows.
            check(0<=a['events']<=b['events']<=len(hints),key,'event counters')
            batch=hints[a['events']:b['events']]
            check(all(a['time']<=m['time']<=b['time'] for m in batch),key,'event timestamps')
            kept=[m for m in batch if m['seq'] in retained_seq]
            for k,field in [('recipients','count'),('hintBytes','totalBytes')]:
                check(b[k]-a[k]==sums(batch,field),key,'event counters',k)
                d[k]=sums(kept,field)
            check(d['ticks']>0 and all(d[k]>=0 for k in ('packets','bytes','received','rx','recipients','hintBytes')),key,'counters')
            detail.append(d)
        intervals.extend(detail)
        r=dict(label=label,phase=phase,seconds=ticks/hz)
        for k,n in [('packets','sentPackets'),('bytes','sentBytes'),('loss','lossDelta')]:
            r[k]=sums(detail,k)
            check(r[k]==w[n],key,k)
        r.update(recipients=sums(text,'count'),hintBytes=sums(text,'totalBytes'))
        r.update(perPlayer=len(text)//40,perPlayerBytes=sums(text,'totalBytes')//40,
                 Mbps=round(8*r['bytes']*hz/ticks/1e6,6),pps=round(r['packets']*hz/ticks,3))
        for suffix,width in [('1s',hz),('100ms',hz//10)]:
            for k in ('packets','bytes'):
                name='peak'+k.title()+suffix
                # Exhaustive frame-pair search, independent of the plugin's sliding window.
                peak=max(b[k]-a[k] for i,b in enumerate(series) for a in series[:i] if 0<b['time']-a['time']<=width)
                check(peak==w[name],key,name,peak,w[name])
                r[name]=peak
        r.update(peakMbps=r['peakBytes1s']*8/1e6,peak100msMbps=r['peakBytes100ms']*80/1e6)
        results.append(r)
    check(len(intervals)+len(keys)==len(raw['frames']) and sums(results,'recipients')==len(retained) and
          sums(results,'hintBytes')==sums(retained,'totalBytes') and len(accepted)==39*len(labels),'totals')
    write(out/'intervals.csv',intervals)
    write(out/'receipts.csv',accepted)
    write(out/'windows.csv',results)
    # Reconstruct each measurement and the A/B differences from exported interval and message rows.
    saved=read(out/'intervals.csv')
    windows=read(out/'windows.csv')
    check(saved==intervals and accepted==read(out/'receipts.csv'),'intervals and receipts on disk')
    check([(w['label'],w['phase']) for w in windows]==keys,'window order on disk')
    def group(groupkeys):
        detail=[r for r in saved if (r['label'],r['phase']) in groupkeys]
        rows=[r for r in windows if (r['label'],r['phase']) in groupkeys]
        hints=[r for r in retained if (r['label'],r['phase']) in groupkeys]
        metrics={k:sums(detail,k) for k in ('recipients','hintBytes','packets','bytes','loss')}
        check(all(sums(rows,k)==v for k,v in metrics.items()) and metrics['recipients']==sums(hints,'count')
              and metrics['hintBytes']==sums(hints,'totalBytes'),groupkeys,'reconciliation')
        return metrics
    for key in keys:
        group([key])
    # The historical five-trial run has no matching gold baseline.
    pairs=tuple(label[:-4] for label in labels if label.endswith('_old'))
    aggregate='classic' if labels==LEGACY else 'overall'
    def play(teams,suffix):
        return [(team+'_'+suffix,'play') for team in teams]
    scopes={'old':play(pairs,'old'),'new':play(pairs,'new'),
            'all_play':keys[1::2],'all_idle':keys[::2],'all':keys}
    totals=[dict(scope=k,**group(v)) for k,v in scopes.items()]
    write(out/'totals.csv',totals)
    check(totals==read(out/'totals.csv'),'totals on disk')
    changes=[]
    for g in (*pairs,aggregate):
        teams=pairs if g==aggregate else (g,)
        x,y=(group(play(teams,s)) for s in ('old','new'))
        for k in METRICS:
            changes.append(dict(team=g,metric=k,old=x[k],new=y[k],saved=x[k]-y[k],percent=round(100*(x[k]-y[k])/x[k],4)))
    write(out/'changes.csv',changes)
    deltas=read(out/'changes.csv')
    check([(r['team'],r['metric']) for r in deltas]==list(itertools.product((*pairs,aggregate),METRICS)),'delta rows')
    for r in deltas:
        k=r['metric']
        teams=pairs if r['team']==aggregate else (r['team'],)
        # Recompute UI differences from details.csv and server differences from intervals.csv.
        field={'recipients':'count','hintBytes':'totalBytes'}.get(k,k)
        rows=retained if field!=k else saved
        x,y=(sum(sums(bucket(rows,key),field) for key in play(teams,suffix)) for suffix in ('old','new'))
        check((x,y,x-y)==(r['old'],r['new'],r['saved']) and round(100*(x-y)/x,4)==float(r['percent']),r,'delta')
        if r['team']==aggregate:
            check(r['saved']==sum(d['saved'] for d in deltas if d['metric']==k and d['team'] in pairs),k,'paired totals')
    print('Verified',len(retained),'UI sends,',len(excluded),'excluded,',len(saved),'intervals,',len(accepted),'peer receipts')
    print((out/'windows.csv').read_text(encoding='utf-8-sig'))
    print((out/'changes.csv').read_text(encoding='utf-8-sig'))

if __name__=='__main__':
    main(Path(sys.argv[1]),Path(sys.argv[2]))
