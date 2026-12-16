"""Create the optional local viewing room and a matching server verification table."""
from fleet import Ship,root,codes,schems
import json,csv,math
from collections import Counter
from itertools import combinations
local=root/'Local'
stage=local/'Gallery'
def centre(i):
    return -27+18*(i%4),(-12 if i<4 else 12)
def make_gallery():
    h=Ship('S')
    # Two narrow bridges over open sky. Invisible side guards prevent falls.
    for z,accent in ((-12,'D5E0E8'),(12,'699FD8')):
        # The deck is above and in front of the exhibits. Keep the sight line open.
        h.box((0,z-10.9,6.81),(74,3.9,.38),'38485B',solid=True)
        h.box((0,z-9.09,7.013),(74,.119,.028),accent)
        for j in (-1,1):
            h.box((0,z-10.9+j*1.87,8.7),(74,.164,3.5),'566A7D',solid=True)
            h.blocks[-1]['Properties']['PrimitiveFlags']=1
            h.box((j*36.85,z-10.9,8.7),(.15,3.74,3.5),'566A7D',solid=True)
            h.blocks[-1]['Properties']['PrimitiveFlags']=1
        for x in (-27,-9,9,27):
            for s in (-1,1):
                h.box((x+s*1.448,z-10.862,7.018),(.083,1.388,.031),accent)
    h.save('SkyGallery',stage/'Schematics')
    lines=['schematics:']
    def instance(label,x,y,z,yaw):
        lines.extend(['  '+label.lower()+':','    schematic_name: '+label,f'    position: ({x}, {y}, {z})',
         f'    rotation: (0, {yaw}, 0)','    scale: (1, 1, 1)','    room: Unknown','    index: -1'])
    instance('SkyGallery',0,650,0,0)
    for i,code in enumerate(codes):
        x,z=centre(i)
        instance(code,x,653,z,34)
    (stage/'Maps').mkdir(exist_ok=True,parents=True)
    (stage/'Maps'/'SkyFleetView.yml').write_text('\n'.join(lines)+'\n',encoding='ascii')
def check(path):
    data=json.loads(path.read_text(encoding='utf8'))
    items=data['Blocks']
    assert {b['ObjectId'] for b in items}==set(range(1,len(items)+1))
    assert all(b['ParentId']==data['RootObjectId']==0 for b in items)
    assert all(b['Properties']['Static'] for b in items)
    assert all(math.isfinite(v) for b in items for axis in ['Position','Rotation','Scale'] for v in b[axis].values())
    assert all(min(b['Scale'].values())>0 for b in items)
    assert all(b['BlockType'] in [1,2] for b in items)
    props=[b['Properties'] for b in items if b['BlockType']==1]
    assert all(p['PrimitiveFlags'] in ((1,2,3) if path.stem=='SkyGallery' else (2,)) for p in props)
    assert all(b['Properties']['Shadows'] is False for b in items if b['BlockType']==2)
    solids=sum(p['PrimitiveFlags']&1 for p in props)
    counts=Counter(p['PrimitiveType'] for p in props)
    assert set(counts)<={0,2,3}
    return (len(props),len(items)-len(props),solids,counts[3],counts[0],counts[2])
def report():
    rows=[];lists=[]
    for mode,folder in [('Show',schems),('Lite',root/'Lite'/'ProjectMER'/'Schematics')]:
        assert sorted(p.stem for p in folder.glob('*/*.json'))==sorted(codes)
        for name in codes:
            path=folder/name/(name+'.json')
            n,lamps,solid,cube,ball,cyl=check(path)
            assert solid==0 and lamps==int(mode=='Show') and n==cube+ball+cyl
            rows.append((mode,name,n,lamps,solid,cube,ball,cyl))
            if mode=='Show':
                lists.append(f'new Expected("{name}", {n}, {lamps}, 0)')
        designs=[]
        for code in codes:
            blocks=json.loads((folder/code/(code+'.json')).read_text())['Blocks']
            designs.append(set(str((b['Position'],b['Rotation'],b['Scale'],b['Properties']['PrimitiveType'])) for b in blocks if b['BlockType']==1))
        for a,b in combinations(designs,2):assert len(a&b)/len(a|b)<.5
    table=root/'counts.csv'
    with table.open('w',newline='') as f:
        w=csv.writer(f);w.writerow('variant code primitives lights solid boxes spheres cylinders'.split());w.writerows(rows)
    with table.open() as f:real=list(csv.DictReader(f))
    assert len(real)==16
    for mode,folder in [('Show',schems),('Lite',root/'Lite'/'ProjectMER'/'Schematics')]:
        sums=Counter()
        for row in real:
            if row['variant']!=mode:continue
            name=row['code'];raw=json.loads((folder/name/(name+'.json')).read_text())['Blocks']
            per=Counter()
            for b in raw:
                if b['BlockType']==2:per['lights']+=1;continue
                p=b['Properties'];per['primitives']+=1;per[{0:'spheres',2:'cylinders',3:'boxes'}[p['PrimitiveType']]]+=1
                per['solid']+=p['PrimitiveFlags']&1
            assert all(int(row[key])==per[key] for key in row if key not in ('variant','code'))
            sums.update(per)
        for key in 'primitives lights solid boxes spheres cylinders'.split():
            assert sum(int(r[key]) for r in real if r['variant']==mode)==sums[key]
        print(mode,dict(sums))
    n,l,s,*_=check(stage/'Schematics'/'SkyGallery'/'SkyGallery.json')
    lists.append(f'new Expected("SkyGallery", {n}, {l}, {s}, 8)')
    (local/'Counts.cs').write_text('partial class FleetPreview { static readonly Expected[] inventory = {\n'+',\n'.join(lists)+'\n}; }\n',encoding='ascii')
if __name__=='__main__':
    make_gallery()
    report()
    from skies import write_scenes
    write_scenes()
