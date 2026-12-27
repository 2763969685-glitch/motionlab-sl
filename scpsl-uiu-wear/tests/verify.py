"""Read back the submitted GLB, generated C# and source JSON. No game process required."""
from pathlib import Path
from collections import Counter
from struct import unpack_from
from math import radians, sin, cos, isclose
import json, csv, re, sys

root=Path(__file__).resolve().parents[1]
models=sorted((root/'models').glob('UIU-*.json'))
builds=[root/'bin'/a for a in (sys.argv[1:] or ['SL14','SL15'])]
output=root/'bin'
assert len(models)==4
allrows=[]
summaries=[]


def column_rotation(r):
    x,y,z=(radians(a) for a in r)
    def forward(p):
        a,b,c=p
        a,b=cos(z)*a-sin(z)*b, sin(z)*a+cos(z)*b
        b,c=cos(x)*b-sin(x)*c, sin(x)*b+cos(x)*c
        a,c=cos(y)*a+sin(y)*c, -sin(y)*a+cos(y)*c
        return [-a,b,c]
    return [forward(v) for v in ((-1,0,0),(0,1,0),(0,0,1))]


def near(a,b):
    assert len(a)==len(b) and all(isclose(x,y,abs_tol=1e-7) for x,y in zip(a,b)),(a,b)


def csvback(name,rows):
    path=output/(name+'.csv')
    with path.open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f, fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
    with path.open(encoding='utf-8') as f:
        return list(csv.DictReader(f))


for index,file in enumerate(models,1):
    src=json.loads(file.read_text('utf-8-sig'))
    blob=(builds[0]/file.with_suffix('.glb').name).read_bytes()
    assert blob[:4]==b'glTF' and unpack_from('<II',blob,4)==(2,len(blob))
    size,tag=unpack_from('<I4s',blob,12)
    assert tag==b'JSON'
    scene=json.loads(blob[20:20+size])
    binary,tag=unpack_from('<I4s',blob,20+size)
    assert tag==b'BIN\0' and len(blob)==28+size+binary
    for v in scene['bufferViews']:
        assert 0<=v['byteOffset']<=v['byteOffset']+v['byteLength']<=binary
    nodes=scene['nodes']
    parents={child:n for n,node in enumerate(nodes) for child in node.get('children',[])}
    assert len(nodes)==len(parents)+1==1+len(src['joints'])+len(src['parts'])
    assert len(src['joints'])==13
    for j,joint in enumerate(src['joints'],1):
        assert nodes[j]['name']==joint['name']
        assert nodes[parents[j]]['name']==(joint['parent'] or file.stem)
        x,y,z=joint['pos']
        near(nodes[j]['translation'],[-x*.001,y*.001,z*.001])
        allrows.append(dict(kit=index,part=j,bone=joint['name'],kind='joint',tier=0))
    for build in builds:
        assert (build/file.with_suffix('.glb').name).read_bytes()==blob
        code=(build/'Uniform.g.cs').read_text('utf-8')
        shapes=re.findall(r'Shape\("(.+?)",PrimitiveType\.(\w+),0x(\w+),(.+?),\(PartClass\)(\d)\);',code.split(f'case {index}:')[1].split('return;')[0])
        assert len(shapes)==len(src['parts'])
        for i,(part,shape) in enumerate(zip(src['parts'],shapes),14):
            name,kind,rgb,values,tier=shape
            assert name==part['bone'] and int(tier)==part['tier'] and '#'+rgb==part['color']
            assert kind==dict(box='Cube',sphere='Sphere',cylinder='Cylinder')[part['type']]
            dims=part['size'].copy()
            if kind=='Cylinder':dims[1]/=2
            near([float(v[:-1]) for v in values.split(',')],part['pos']+dims+part['rot'])
    for n,part in enumerate(src['parts'],14):
        node=nodes[n]
        mesh=scene['meshes'][node['mesh']]
        mat=scene['materials'][mesh['primitives'][0]['material']]
        assert mesh['name'].split()[0]==part['type'] and mat['name']==part['color']
        assert nodes[parents[n]]['name']==part['bone'] and node['extras']['tier']==part['tier']
        x,y,z=part['pos']
        near(node['translation'],[-x*.001,y*.001,z*.001])
        near(node['scale'],[a*.001 for a in part['size']])
        x,y,z,w=node['rotation']
        basis=[[1-2*(y*y+z*z),2*(x*y+w*z),2*(x*z-w*y)],
               [2*(x*y-w*z),1-2*(x*x+z*z),2*(y*z+w*x)],
               [2*(x*z+w*y),2*(y*z-w*x),1-2*(x*x+y*y)]]
        for a,b in zip(basis,column_rotation(part['rot'])):near(a,b)
        allrows.append(dict(kit=index,part=n,bone=part['bone'],kind=part['type'],tier=part['tier']))
    count=Counter(p['tier'] for p in src['parts'])
    summaries.append(dict(kit=index,initial=13+count[1],core=13+count[1]+count[2],full=len(nodes)-1,
                          extra=count[3],delta_vs_goc=len(nodes)-1-407))
details=csvback('rig-parts',allrows)
sums=csvback('rig-summary',summaries)
for item in sums:
    active=[d for d in details if d['kit']==item['kit']]
    assert len({r['part'] for r in active})==len(active)==int(item['full'])
    for i,col in enumerate(('initial','core','full'),1):
        assert sum(int(r['tier'])<=i for r in active)==int(item[col])
    assert sum(d['tier']=='3' for d in active)==int(item['extra'])==len(active)-int(item['core'])
    assert len(active)-407==int(item['delta_vs_goc'])
    assert len(active)==233 and int(item['core'])==85 and int(item['initial'])==32
    print(item)
assert len(details)==sum(int(s['full']) for s in sums)
assert len(details)-407*len(sums)==sum(int(s['delta_vs_goc']) for s in sums)
print('PASS',len(details),'rig objects, 0 unexplained differences')
