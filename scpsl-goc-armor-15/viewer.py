"""Replay the socket poses sampled from Fit.cs. The charcoal mannequin is preview-only."""
import json,collections,subprocess,sys
import numpy as np
from primitive_mesh import TRIS, add_part, bake
from preview_rig import rig
from pathlib import Path
import parts
import livery

BASE=Path(__file__).resolve().parent
OUT=BASE/'out'
records=(BASE/'suit.txt').read_text('ascii').splitlines()
assert records==parts.records(), 'Regenerate suit.txt before rendering.'
obj=rig(BASE/'tests')
palette=[]
detail=bake(records,obj,palette,livery.table())

# Same single-colour primitives in both versions. Reuse the geometry and
# material palette and keep only the independent pose tracks for the A/B view.
assert records==(BASE/'tests/suit-v1.21.txt').read_text('ascii').splitlines()
old_rig=rig(BASE/'tests','poses-1.21.csv','lite-poses-1.21.csv')
previous=dict(motion=[{k:v for k,v in part.items() if k not in ('vertices','tris')}
                      for part in old_rig.values()])

# Dark body only shows the space occupied by a player in the simulator.
def under(g,p,size,shape='Capsule'):
    body=obj['base'+g]=dict(source=g,name='base'+g,vertices=[],tris=[])
    add_part(palette,body,np.array(p),[0,0,0,1],np.array(size),'263549',kind=shape)
under('Chest',[0,-.106,-.007],[.257,.350,.156],'Cube')
under('Hips',[0,.003,0],[.266,.169,.166],'Cube')
for side in ('L','R'):
    s=-1 if side=='L' else 1
    under('Arm'+side,[0,-.008,0],[.085,.363,.09])
    under('Fore'+side,[0,.008,0],[.085,.365,.094])
    under('Thigh'+side,[-s*.018,.002,0],[.117,.489,.119])
    under('Shin'+side,[-s*.020,0,0],[.106,.497,.111])
expected=collections.Counter()
for line in records:
    expected[line.split('|')[0]]+=TRIS[line.split('|')[-1]]
for name,body in obj.items():
    if not name.startswith('base'):assert len(body['tris'])==expected[name]
    # Consistent winding, unit normals and no zero-area triangles, including panel backs.
    points,normals=[np.array([v[i] for v in body['vertices']]) for i in (0,1)]
    assert np.max(np.abs(np.linalg.norm(normals,axis=1)-1))<.000001
    idx=np.array([face[:3] for face in body['tris']])
    a,b,c=points[idx].transpose(1,0,2)
    assert np.all(np.sum(np.cross(b-a,c-a)*normals[idx].mean(axis=1),axis=1)>1e-10),name
print('Preview-only triangles per socket',dict(expected),'total',sum(expected.values()))
table=livery.table()
def rgb(c,i):
    shade=table[c][i] if c in table else c
    return [round((x/255)**2.2,6) for x in bytes.fromhex(shade)]
materials=[[rgb(c,i) for c in palette] for i in range(len(livery.SCHEMES))]
template=livery.viewer_template()
subprocess.run([sys.executable,'-B','tests/traffic.py'],cwd=BASE,check=True)
subprocess.run([sys.executable,'-B','tests/crowd.py'],cwd=BASE,check=True)
previous['crowd']=json.loads((BASE/'tests/crowd.json').read_text('utf8'))
traffic=json.loads((BASE/'tests/traffic.json').read_text('utf8'))
prior=json.loads((BASE/'tests/traffic-1.21.json').read_text('utf8'))
lite=json.loads((BASE/'tests/lite-traffic.json').read_text('utf8'))
for key,content in [('POSES',list(obj.values())),('DETAIL',detail),('MATERIALS',materials),
                    ('TRAFFIC',traffic),('PRIOR',prior),('LITE',lite),('PREVIOUS',previous)]:
    tag='@@'+key+'@@'
    assert template.count(tag)==1
    template=template.replace(tag,json.dumps(content,separators=(',',':')))
OUT.mkdir(exist_ok=True)
(OUT/'GocArmor15.html').write_text(template.replace('@@COUNT@@',str(len(detail))),encoding='utf8')
