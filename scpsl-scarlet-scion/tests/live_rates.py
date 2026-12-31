"""Aggregate simultaneous per-session LiteNetLib deltas, then project from the measured cohort."""
from datetime import datetime, timedelta
import re
from pathlib import Path
from collections import defaultdict
import csv, json, math, sys

lab,out=map(Path,sys.argv[1:3])
n=int(sys.argv[3])
out.mkdir(parents=True,exist_ok=True)
def dt(x):return datetime.fromisoformat(x[:26])
def read(p):
    with p.open(encoding='utf-8-sig') as f:return list(csv.DictReader(f))
def lines(p):
    with p.open(encoding='utf-8-sig') as f:return [json.loads(s) for s in f if s.strip()]
def save(name,items):
    dest=out/name
    with dest.open('w',newline='',encoding='utf-8-sig') as f:
        w=csv.DictWriter(f,fieldnames=list(items[0]))
        w.writeheader()
        w.writerows(items)
    rows=read(dest)
    assert len(rows)==len(items)
    return rows
def near(a,b):assert math.isclose(float(a),float(b),abs_tol=1e-7),(a,b)
columns=['sentBytes','sentPackets','receivedBytes','receivedPackets']
phases=['idle','load','effect','release']
ticks=lines(lab/'bandwidth.jsonl')
cohort={x['phase']:x for x in lines(lab/'cohort.jsonl')} if n>1 else {}
commands=lines(lab/'server-commands.jsonl')
begun=[r for r in commands if 'BSSTART canopy' in r['reply'] and 'bridge' in r['command'][0]]
finished=[r for r in commands if 'BSDONE completed' in r['reply']]
assert len(begun)==len(finished)==(2 if n>1 else 1)
details=[]; windows=[]; evidence=[]; observed=set(); lifecycle=[]
for initial_command,receipt in zip(begun,finished):
    rings='mode=rings' in initial_command['reply']
    mode='Rings' if rings else 'Streams'
    assert mode not in observed
    observed.add(mode)
    assert 'bgm=on' in initial_command['reply'] and 'target=0.335,300.000,-41.530' in initial_command['reply']
    assert initial_command['matched'] and initial_command['accepted'] and initial_command['elapsedMs']<400
    items=re.search(r'objects=(\d+) audio=(\d+) skipped=(\d+)',receipt['reply'])
    objects,emitted,skipped=map(int,items.groups())
    assert objects==1433+18*rings and emitted+skipped==12080
    batches=int(re.search(r'batches=(\d+)',receipt['reply'])[1])
    assert 0<batches<=12080//5
    lifecycle.append(dict(mode=mode,objects=objects,emitted=emitted,skipped=skipped,batches=batches,payload_bytes=emitted*45,cmd_ms=initial_command['elapsedMs']))
    if n>1:
        a,z=[cohort[x+'-'+mode.lower()] for x in ['before','after']]
        assert a['clients']==z['clients']==n
        peers={r['slot']:r for r in a['peers']}
        assert len(peers)==len(z['peers'])==n-1
        for q in z['peers']:
            old=peers[q['slot']]
            inc={k:q[k]-old[k] for k in ('receivedBytes','sentBytes','spawnMessages')}
            assert q['connected'] and old['connected'] and min(inc.values())>0,(mode,q['slot'],inc)
            evidence.append(dict(mode=mode,slot=q['slot'],**inc))
    # The companion reports the reply time, within a server frame of the trigger.
    start=dt(initial_command['utc'])
    stop=start+timedelta(seconds=139)
    assert dt(receipt['utc'])>stop
    begin=max(i for i,x in enumerate(ticks) if dt(x['utc'])<=start)
    end=next(i for i,x in enumerate(ticks) if (dt(x['utc'])-stop).total_seconds()>=.15)
    first=next(i for i,x in enumerate(ticks) if (dt(x['utc'])-start).total_seconds()>=14)
    last=max(i for i,x in enumerate(ticks) if (dt(x['utc'])-start).total_seconds()<=134)
    assert 0<begin<first<last<end
    spans=[(begin-(12 if n>1 else 8),begin-2),(begin,first),(first,last),(last,end)]
    if n>1:assert dt(ticks[spans[0][0]]['utc'])>dt(a['utc'])
    def connected(i):
        return {c['session']:c for c in ticks[i]['clients'] if c['connected'] and c['actor'] is not None}
    ref=connected(begin)
    assert len(ref)==n and len({x['actor'] for x in ref.values()})==n
    for phase,(low,up) in zip(phases,spans):
        initial=len(details)
        for i in range(low,up):
            a0,a1=connected(i),connected(i+1)
            d=ticks[i+1]['seconds']-ticks[i]['seconds']
            assert .75<d<3 and abs((dt(ticks[i+1]['utc'])-dt(ticks[i]['utc'])).total_seconds()-d)<.08
            assert ref.keys()==a0.keys()==a1.keys(),(mode,phase,i,len(a0),len(a1))
            t0,t1=[(dt(ticks[j]['utc'])-start).total_seconds()-14 for j in (i,i+1)]
            for idx,session in enumerate(sorted(ref),1):
                for k in ['connectionId','actor']:assert a0[session][k]==a1[session][k]==ref[session][k]
                value={k:a1[session][k]-a0[session][k] for k in columns}
                assert min(value.values())>=0
                details.append(dict(mode=mode,phase=phase,tick=i,recipient=idx,t0=t0,t1=t1,seconds=d,**value))
            total={k:sum(r[k] for r in details[-n:]) for k in columns}
            windows.append(dict(mode=mode,phase=phase,tick=i,clients=n,t0=t0,t1=t1,seconds=d,**total))
        for k in columns:
            exact=sum(connected(up)[s][k]-connected(low)[s][k] for s in ref)
            assert exact==sum(r[k] for r in details[initial:])
if n>1:
    assert observed=={'Rings','Streams'}
    cancelled,=[r for r in commands if 'BSDONE cancelled' in r['reply']]
    assert any('BSCLEANUP cancelled' in r['reply'] for r in commands)
    assert cohort['after-cancel']['clients']==n
    assert 0<int(re.search(r'audio=(\d+)',cancelled['reply'])[1])<12080
    print('separate stop test',cancelled['reply'])
    save('peers.csv',evidence)
    (out/'stop.txt').write_text(cancelled['reply']+'\n',encoding='utf8')
for item in save('lifecycle.csv',lifecycle):
    assert int(item['emitted'])+int(item['skipped'])==12080
    assert int(item['payload_bytes'])==int(item['emitted'])*45 and int(item['batches'])<=2416
parts=save('recipients.csv',details)
rows=save('windows.csv',windows)
bytick=defaultdict(list)
for r in parts:bytick[r['mode'],r['tick']].append(r)
assert len(bytick)==len(rows)
for r in rows:
    clients=bytick[r['mode'],r['tick']]
    assert len(clients)==len({x['recipient'] for x in clients})==n
    assert all(x['phase']==r['phase'] and x['seconds']==r['seconds'] for x in clients)
    for k in columns:assert sum(int(x[k]) for x in clients)==int(r[k])
def calculate(raw,scale=1):
    duration=sum(float(r['seconds']) for r in raw)
    counter={k:sum(int(r[k]) for r in raw)*scale for k in columns}
    rates=dict(seconds=duration,**counter)
    for col,unit,factor in [('sentBytes','Mbit_s',8e-6),('sentPackets','pps',1),('receivedBytes','in_Mbit_s',8e-6),('receivedPackets','in_pps',1)]:
        s=sorted(int(r[col])*factor*scale/float(r['seconds']) for r in raw)
        rates[unit]=counter[col]*factor/duration
        rates['max_'+unit]=max(s)
        rates['p95_'+unit]=s[math.ceil(.95*len(s))-1]
    rates['IPv4_Mbit_s']=rates['Mbit_s']+rates['pps']*28*8e-6
    rates['max_IPv4_Mbit_s']=max((int(r['sentBytes'])+28*int(r['sentPackets']))*8e-6*scale/float(r['seconds']) for r in raw)
    return rates
def select(raw,mode,phase):
    return [r for r in raw if r['mode']==mode and (r['phase']==phase or phase=='strike' and float(r['t1'])>118.6 and float(r['t0'])<119.6)]
def summarize(data):
    values=[]
    for mode in sorted(observed):
        for size in ([n,50] if n>1 and n!=50 else [n]):
            ratio=size/n
            base=calculate(select(data,mode,'idle'),ratio)
            for phase in phases+['strike']:
                r=calculate(select(data,mode,phase),ratio)
                diff={'delta_'+k:r[k]-base[k] for k in ['Mbit_s','pps','IPv4_Mbit_s','in_Mbit_s','in_pps']}
                values.append(dict(mode=mode,clients=size,kind='measured' if size==n else 'projected',phase=phase,**r,**diff))
    return values
reports=save('rates.csv',summarize(rows))
for r,raw in zip(reports,summarize(windows)):
    for k in raw:
        if isinstance(raw[k],str): assert r[k]==raw[k]
        else:near(raw[k],r[k])
    if r['phase'] in ('load','effect','strike','release'):
        print(r['mode'],r['clients'],r['phase'],*(round(float(r[k]),3) for k in ['Mbit_s','max_Mbit_s','pps','max_pps','delta_Mbit_s','delta_pps','IPv4_Mbit_s']))
for mode in observed:
    for size in {int(r['clients']) for r in reports}:
        group=[r for r in reports if r['mode']==mode and int(r['clients'])==size and r['phase']!='strike']
        assert len(group)==4
        for k in columns:
            near(sum(float(r[k]) for r in group),sum(int(r[k]) for r in parts if r['mode']==mode)*size/n)
        for r in group:
            for k in ('Mbit_s','pps','IPv4_Mbit_s'):
                near(float(r[k])-float(group[0][k]),r['delta_'+k])
print(len(rows),'intervals',len(parts),'session deltas reconciled')
