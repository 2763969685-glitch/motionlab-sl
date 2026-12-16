"""Pack a private QA session's Unity local geometry and animated parent poses."""
from pathlib import Path
import csv, json, math, sys
from collections import Counter
here=Path(__file__).resolve().parent
source=Path(sys.argv[1]) if len(sys.argv)>1 else here/'motion.csv'
hulls=[[] for _ in range(8)]
fx=[{} for _ in hulls]
clips=[[None]*90 for _ in hulls]
raw=Counter()
with source.open(encoding="utf-8-sig") as f:
    for row in csv.reader(f):
        kind,m=row[:2]; m=int(m)
        assert 0<=m<8
        pose=list(map(float,row[-10:]))
        assert all(math.isfinite(v) for v in pose) and min(pose[-3:])>0
        assert abs(sum(v*v for v in pose[3:7])-1)<.001
        if kind=='p':
            assert len(row)==15
            name,shape,col=row[2:5]
            assert int(shape) in [0,2,3] and len(col)==6 and int(col,16)>=0
            grp=hulls[m] if name=='plane' else fx[m].setdefault(name,[])
            grp.append([int(shape),col,*pose])
        else:
            assert kind=='a' and len(row)==(22 if row[5]=='target' else 16)
            idx,speed,boost=map(int,row[2:5])
            name=row[5]
            assert 0<=idx<90 and (name=='plane' or name in fx[m])
            if clips[m][idx] is None:clips[m][idx]=dict(speed=speed,boost=boost,rigs={})
            frame=clips[m][idx]
            assert (frame['speed'],frame['boost'])==(speed,boost)
            assert name not in frame['rigs']
            frame['rigs'][name]=pose
            if name=='target':
                frame['lock']=row[6:12]
                assert all(len(c)==6 and int(c,16)>=0 for c in frame['lock'])
        raw[m,kind,name]+=1
doc=dict(fps=15,hulls=hulls,fx=fx,frames=clips)
tmpl=(here/'flight_replay.html').read_text(encoding='utf-8-sig')
assert tmpl.count('@REPLAY@')==1
out=here.parent/'Flight.html'
out.write_text(tmpl.replace('@REPLAY@',json.dumps(doc,separators=(',',':'))),encoding='utf8')
# Read the packed file again and reconcile every model and rig against source.
packed=json.JSONDecoder().raw_decode(out.read_text(encoding='utf-8').split('const data=',1)[1])[0]
assert packed==doc
counts=Counter()
for m,clip in enumerate(packed['frames']):
    counts[m,'p','plane']=len(packed['hulls'][m])
    for name,shapes in packed['fx'][m].items():counts[m,'p',name]=len(shapes)
    assert {'FFAE32','4CE4FF','42FF84'}=={frame['lock'][0] for frame in clip}
    assert all(c=='42FF84' for c in clip[24]['lock'])
    for frame in clip:
        assert {'plane','flame','target','stormFunnel','stormCloud'}<=frame['rigs'].keys()
        for name in frame['rigs']:counts[m,'a',name]+=1
    for rig in ('motes','launch','pulse','impact','inbound','shear','spray','wake'):assert counts[m,'a',rig]>0
    assert not {'shock','ring','streak'} & packed['fx'][m].keys()
    assert not any(name in clip[0]['rigs'] for name in ('shear','spray','wake','pulse','impact'))
    assert min(i for i,f in enumerate(clip) if 'pulse' in f['rigs'])==25
    assert max(f['rigs']['plane'][2] for f in clip)>6.30
    assert abs(clip[-1]['rigs']['plane'][2]-4.28)<.01
    assert max(f['rigs']['flame'][-1] for f in clip)>2
    for rig in ('flame','stormFunnel','stormCloud'):assert len({tuple(f['rigs'][rig]) for f in clip})>20
assert raw==counts
with (source.parent/'replay_audit.csv').open('w',newline='') as f:
    w=csv.writer(f);w.writerow(['model','kind','rig','raw','packed','delta'])
    for k,v in sorted(counts.items()):w.writerow([*k,raw[k],v,v-raw[k]])
with (source.parent/'replay_audit.csv').open() as f:
    records=list(csv.DictReader(f))
    check=Counter({(int(r['model']),r['kind'],r['rig']):int(r['packed']) for r in records})
assert raw==check and sum(check.values())==sum(raw.values()) and not any(int(r['delta']) for r in records)
print('Confirmed',sum(map(len,clips)),'frames,',sum(map(len,hulls)),'hull parts,',sum(check.values()),'rows, excluded 0, delta 0')
