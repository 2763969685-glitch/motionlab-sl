"""Verify the actual buffers and in-game rows again, then create portable bundles."""
from collections import Counter
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import json,re,sys,subprocess
from scipy.spatial.transform import Rotation
import numpy as np

here=Path(__file__).resolve().parent
out=here/'out'
sl=here
spec=(sl/'suit.txt').read_bytes()
assert spec in (sl/'out/GocArmor15.dll').read_bytes()
assert (sl/'coats.txt').read_bytes() in (sl/'out/GocArmor15.dll').read_bytes()
rows=[line.split('|') for line in spec.decode('ascii').splitlines() if line.strip()]
assert all(len(r)==13 and r[12] in ('Cube','Capsule') and re.fullmatch('[0-9A-F]{6}',r[11]) for r in rows)
assert all(all(np.isfinite(float(v)) for v in r[1:11]) for r in rows)
assert ['|'.join(r) for r in rows if r[0]=='Head']==(sl/'head.txt').read_text('ascii').splitlines()
sockets={r[0] for r in rows}
pivots={'Head','Chest'}
check=subprocess.check_output([str(sl/'tests/Northwood.SCPSL.exe')],cwd=sl).decode('utf8')
actual=Counter()
for row in check.splitlines():
    if row.startswith('GROUP|'):
        _,socket,kind,pred,got,delta=row.split('|')
        assert int(pred)==int(got) and int(delta)==0
        actual[socket,kind]+=int(got)
assert actual==Counter((r[0],r[-1]) for r in rows)
assert sum(actual.values())==len(rows)
paint_lines=[s.split('|') for s in (here/'coats.txt').read_text('ascii').splitlines()]
names=paint_lines[0]
colours={s[0]:s for s in paint_lines[1:]}
expected_colours={(name,j):(r[0],colours[r[11]][i]) for j,r in enumerate(rows) for i,name in enumerate(names)}
runtime={}
for line in check.splitlines():
    if not line.startswith('PAINT|'): continue
    _,name,num,socket,colour=line.split('|')
    key=name,int(num)
    assert key not in runtime
    runtime[key]=socket,colour
assert runtime==expected_colours
groups=Counter((name,socket,c) for (name,_),(socket,c) in runtime.items())
assert groups==Counter((name,r[0],colours[r[11]][i]) for r in rows for i,name in enumerate(names))
assert sum(groups.values())==len(rows)*len(names)
print('Reconciled wearable colours:',len(runtime),'records;',len(groups),'groups; delta 0')
print('SL',len(rows),'wearable parts +',len(pivots),'hidden parents =',len(rows)+len(pivots),'total. All groups match.')
assert 'BATCH|4|4' in check
assert any(s.startswith('HITCH|') and 0<int(s.split('|')[1])<=int(s.split('|')[2]) for s in check.splitlines())
core=sum(r[0] in pivots for r in rows)
assert f'LITE|{core}|{len(pivots)}|{core+len(pivots)}' in check
subprocess.run([sys.executable,'-B','tests/traffic.py'],cwd=here,check=True)
subprocess.run([sys.executable,'-B','tests/crowd.py'],cwd=here,check=True)
crowd=json.loads((here/'tests/crowd.json').read_text('utf8'))['1.22']
objects=8*(len(rows)+len(pivots))
batches=(objects+3)//4
assert f"CROWD|8|{objects}|{2*batches-1}|{batches}|{crowd['60']['peak']}" in check
assert f"HITCH|{crowd['60-hitch']['peak']}|16" in check
assert f"SLOW|{crowd['30']['peak']}|{crowd['20']['peak']}" in check
print(check.splitlines()[-1])

def bundle(name,files):
    path=out/name
    with ZipFile(path,'w',ZIP_DEFLATED,compresslevel=9) as z:
        for filename,src in files.items():z.write(src,filename)
    with ZipFile(path) as z:
        assert z.testzip() is None
        for name,src in files.items():assert z.read(name)==src.read_bytes()
    print(path.name,path.stat().st_size,'bytes',len(files),'files verified')

# Re-count from actual records. The wireframe and dark simulation body are preview only.
from itertools import combinations
import csv
for label,expected in [('SOCKET',Counter(r[0] for r in rows)),('KIND',Counter(r[-1] for r in rows)),('HIDDEN',Counter(pivots))]:
    result=Counter()
    for line in check.splitlines():
        if not line.startswith(label+'|'):continue
        _,key,want,got,delta=line.split('|')
        assert int(want)==int(got) and int(delta)==0
        if key=='TOTAL':assert int(got)==len(pivots)
        else:result[key]+=int(got)
    assert expected==result
with (here/'tests/poses.csv').open(encoding='utf-8-sig') as f:
    poses=list(csv.DictReader(f))
frames=Counter((r['time'],r['name']) for r in poses)
assert len(set(t for t,_ in frames))==121 and all(n==1 for n in frames.values())
assert Counter(name for _,name in frames)=={s:121 for s in sockets}
pairs=Counter('-'.join(sorted((a[-1],b[-1]),key=('Cube','Cylinder','Sphere','Capsule').index,reverse=True)) for a,b in combinations(rows,2) if a[0]!=b[0])
clearance=subprocess.check_output([sys.executable,'-B','tests/clearance.py'],cwd=here).decode('utf8')
checked=Counter()
for line in clearance.splitlines():
    if line.startswith('PAIR_GROUP|'):
        _,pair,pred,got,diff,*_=line.split('|')
        assert int(pred)==int(got) and int(diff)==0
        checked[pair]+=int(got)
assert checked==pairs and f'PAIR_TOTAL|{sum(pairs.values())}|{sum(checked.values())}|0|0' in clearance
subprocess.run([sys.executable,'-B','tests/shoulder.py'],cwd=here,check=True)
subprocess.run([sys.executable,'-B','tests/visor.py'],cwd=here,check=True)
subprocess.run([sys.executable,'-B','tests/neck.py'],cwd=here,check=True)
subprocess.run([sys.executable,'-B','tests/nape.py'],cwd=here,check=True)
subprocess.run([sys.executable,'-B','tests/block_fit.py'],cwd=here,check=True)
print('Cross-socket pairs:',dict(pairs),'Excluded same-socket pairs:',len(rows)*(len(rows)-1)//2-sum(pairs.values()))
html=(out/'GocArmor15.html').read_text(encoding='utf8')
for var,file in [('traffic','traffic.json'),('prior','traffic-1.21.json'),('lite','lite-traffic.json')]:
    assert json.JSONDecoder().raw_decode(html.split('const '+var+'=',1)[1])[0]==json.loads((here/'tests'/file).read_text('utf8'))
with (here/'tests/lite-poses.csv').open(encoding='utf-8-sig') as f:
    lightweight=list(csv.DictReader(f))
assert Counter(r['name'] for r in lightweight)=={s:121 for s in pivots}
parts=json.JSONDecoder().raw_decode(html.split('const parts=',1)[1])[0]
seen=Counter()
for item in parts:
    if item.get('source'):continue
    seen[item['name']]+=len(item['tris'])
    sample=[r for r in poses if r['name']==item['name']]
    for typ,fields in [('translation',['x','y','z']),('rotation',['qx','qy','qz','qw'])]:
        times,values=item['tracks'][typ]
        assert times==[float(r['time']) for r in sample]
        assert values==[float(r[key]) for r in sample for key in fields]
        if item['name'] in pivots:
            lite_sample=[r for r in lightweight if r['name']==item['name']]
            assert item['liteTracks'][typ]==[[float(r['time']) for r in lite_sample],[float(r[key]) for r in lite_sample for key in fields]]
expected=Counter()
layout={'Cube':(24,12),'Cylinder':(82,80),'Capsule':(202,400)}
for row in rows:expected[row[0]]+=layout[row[-1]][1]
assert seen==expected and sum(seen.values())==sum(expected.values())

# Check each primitive in its local reference frame and all three solid paints.
from itertools import product
detail=json.JSONDecoder().raw_decode(html.split('detail=',1)[1])[0]
coats=json.JSONDecoder().raw_decode(html.split('coats=',1)[1])[0]
assert len(detail)==len(rows) and len(coats)==len(names)
corners=np.array(list(product((-.5,.5),repeat=3)))
previous=json.JSONDecoder().raw_decode(html.split('const previous=',1)[1])[0]
assert previous.pop('crowd')==json.loads((here/'tests/crowd.json').read_text('utf8'))
def inspect_mesh(part,source,entries):
    assert len(part['rows'])==len(part['spans'])
    vi=ti=0
    for j,number in enumerate(part['rows']):
        assert 0<number<=len(source) and number not in entries
        r=source[number-1]
        assert r[0]==part['name']
        dims=np.array(r[8:11],float)
        center=np.array(r[1:4],float)
        rot=Rotation.from_quat(np.array(r[4:8],float))
        nv,nt=layout[r[-1]]
        assert part['spans'][j]==nt
        pts=part['vertices'][vi:vi+nv]
        ids=np.array(part['tris'][ti:ti+nt])-vi
        vi+=nv
        ti+=nt
        assert ids.shape==(nt,3) and set(ids.flatten())==set(range(nv))
        xyz=np.array([v[0] for v in pts])
        normal=np.array([v[1] for v in pts])
        assert np.max(np.abs(np.linalg.norm(normal,axis=1)-1))<1e-6
        a,b,c=xyz[ids].transpose(1,0,2)
        assert np.all((np.cross(b-a,c-a)*normal[ids].mean(axis=1)).sum(axis=1)>1e-10)
        if r[-1]=='Cube':
            target=center+rot.apply(corners*dims)
            dist=np.linalg.norm(xyz[:,None]-target,axis=2)
            assert dist.min(axis=1).max()<1e-6 and np.all(np.bincount(dist.argmin(axis=1),minlength=8)==3)
        elif r[-1]=='Cylinder':
            # Normalized coordinates must match the full authored height and both diameters.
            pos=rot.inv().apply(xyz-center)/dims
            norm=rot.inv().apply(normal)
            assert np.allclose(abs(pos[:,1]),.5,atol=1e-6)
            for sign in (-1,1):
                cap=pos[:,1]*sign>0
                rim=np.linalg.norm(pos[:,[0,2]],axis=1)>.25
                assert np.sum(cap & ~rim)==1 and np.max(np.abs(pos[cap & ~rim][:,[0,2]]))<1e-6
                for flat in (True,False):
                    ring=cap & rim & ((abs(norm[:,1])>.5)==flat)
                    u=pos[ring][:,[0,2]]
                    assert len(u)==20 and np.allclose(np.linalg.norm(u,axis=1),.5,atol=1e-6)
                    angles=np.sort(np.arctan2(u[:,1],u[:,0]))
                    assert np.allclose(np.diff(angles),np.pi/10,atol=3e-6)
                    if not flat:
                        assert np.allclose(norm[ring][:,[0,2]],u*2,atol=2e-6)
                    else:
                        assert np.allclose(norm[ring | (cap & ~rim)],[0,sign,0],atol=1e-6)
        else:
            # Map back to the native unit capsule. Test both curved ends,
            # all radial normals, full height, the equators and closed topology.
            scale=dims*[1,.5,1]
            local=rot.inv().apply(xyz-center)/scale
            axis_y=np.clip(local[:,1],-.5,.5)
            radial=local.copy()
            radial[:,1]-=axis_y
            assert np.max(np.abs(np.linalg.norm(radial,axis=1)-.5))<2e-6
            assert np.allclose(local.min(0),[-.5,-1,-.5],atol=1e-6)
            assert np.allclose(local.max(0),[.5,1,.5],atol=1e-6)
            expected_normal=radial/scale
            expected_normal/=np.linalg.norm(expected_normal,axis=1)[:,None]
            assert np.allclose(rot.inv().apply(normal),expected_normal,atol=3e-6)
            for sign in (-1,1):
                levels=local[:,1]*sign
                assert np.sum(levels>.999)==1 and np.sum(abs(levels-.5)<1e-6)==20
                assert np.sum((levels>.50001)&(levels<.999))==80
            edges=Counter(tuple(sorted((int(t[i]),int(t[i-1])))) for t in ids for i in range(3))
            assert set(edges.values())=={2} and nv-len(edges)+nt==2
        assert len({v[2] for v in pts})==1
        codes=tuple(bytes(round(x**(1/2.2)*255) for x in coat[pts[0][2]]).hex().upper() for coat in coats)
        assert codes==tuple(colours[r[11]])
        entries[number]=(r[0],codes)
    assert vi==len(part['vertices']) and ti==len(part['tris'])

def verify_view(rig,source,detail):
    entries={}
    for part in rig:
        if not part.get('source'):
            inspect_mesh(part,source,entries)
    assert set(entries)==set(range(1,len(source)+1)) and len(detail)==len(source)
    for number,r in enumerate(source,1):
        assert detail[number-1]==[r[0],*[round(float(x)*1000,1) for x in r[8:11]],*entries[number][1],r[12]]
    return entries

archive=[s.split('|') for s in (here/'tests/suit-v1.21.txt').read_text('ascii').splitlines()]
assert archive==rows and set(previous)=={'motion'}
by_name={p['name']:p for p in parts if not p.get('source')}
assert Counter(p['name'] for p in previous['motion'])==Counter(sockets)
assert all(set(p)<={'name','tr','q','tracks','liteTracks'} for p in previous['motion'])
previous['parts']=[{**by_name[m['name']],**m} for m in previous['motion']]
verify_view(previous['parts'],archive,detail)
with (here/'tests/lite-poses-1.21.csv').open(encoding='utf-8-sig') as f:
    previous_lite=list(csv.DictReader(f))
assert Counter(r['name'] for r in previous_lite)=={s:121 for s in pivots}
with (here/'tests/poses-1.21.csv').open(encoding='utf-8-sig') as f:
    archived_poses=list(csv.DictReader(f))
assert all(x['name']!='baseNeck' for x in parts)
for old in previous['parts']:
    samples=[r for r in archived_poses if r['name']==old['name']]
    assert len(samples)==121
    for track,fields in [('translation',('x','y','z')),('rotation',('qx','qy','qz','qw'))]:
        if old['name'] in pivots:
            sub=[r for r in previous_lite if r['name']==old['name']]
            assert old['liteTracks'][track]==[[float(r['time']) for r in sub],
                                              [float(r[k]) for r in sub for k in fields]]
        assert old['tracks'][track]==[[float(r['time']) for r in samples],
                                     [float(r[k]) for r in samples for k in fields]]
proxy=0
for part in parts:
    if part.get('source'):
        assert part['source'] in sockets and not any(part['rows'])
        proxy+=len(part['rows'])
verified=verify_view(parts,rows,detail)
for number,(socket,codes) in verified.items():
    for key,code in zip(names,codes):
        assert (socket,code)==runtime[key,number-1]
tally=Counter((key,socket,paints[i]) for socket,paints in verified.values() for i,key in enumerate(names))
assert tally==groups and sum(tally.values())==len(rows)*len(names)
print('Preview vs plugin:',len(verified),'single-colour primitives,',sum(seen.values()),'triangles,',len(tally),'paint groups, delta 0. Excluded mannequin parts:',proxy)
files={'说明.md':here/'方块版说明.md','GocArmor15.dll':out/'GocArmor15.dll',
       'tests/crowd-events.csv':here/'tests/crowd-events.csv','tests/crowd-1.21.csv':here/'tests/crowd-1.21.csv',
       'tests/crowd.json':here/'tests/crowd.json',
       'tests/traffic-1.21.json':here/'tests/traffic-1.21.json',
       'tests/lite-traffic-events.csv':here/'tests/lite-traffic-events.csv','tests/lite-traffic.json':here/'tests/lite-traffic.json',
       'tests/traffic-events.csv':here/'tests/traffic-events.csv','tests/traffic.json':here/'tests/traffic.json',
       'GocArmor15.html':out/'GocArmor15.html','suit.txt':here/'suit.txt','coats.txt':here/'coats.txt'}
bundle('GOC-09-Blocks-SL15.zip',files)
