"""Split a UIU 4.6.0 NtfDrop.stage into poseable actor GLBs, including the original gear.
Requires numpy and scipy. No game or music files are embedded in the GLBs.
"""
from pathlib import Path
from collections import Counter
import csv, json, struct, sys
import numpy as np
from scipy.spatial.transform import Rotation
from export_glb import export

BONES="torso head upperL foreL thighL shinL bootL upperR foreR thighR shinR bootR gear".split()
PARENTS=[None,0,0,2,0,4,5,0,7,0,9,10,0]
SHOTS=[("Ready",66,113),("Ramp",113,166),("Advance",166,252),
       ("Signal",252,271),("Formation",271,364)]
CREW=[("01-Lead",59),("02-Senior",46),("03-Occult",20),("04-Agent",33)]


def read(path):
    raw=path.read_bytes()
    ver,hz,n,groups,count,lamps,cuts=struct.unpack_from('<7i',raw)
    assert (ver,hz,n,groups)==(2,20,862,82)
    timeline=struct.unpack_from(f'<{cuts}i',raw,28)
    assert all(a in timeline and b in timeline for _,a,b in SHOTS)
    base=28+4*cuts
    parts=[struct.unpack_from('<iB10f3Bf',raw,base+52*i) for i in range(count)]
    base+=52*count
    assert len(raw)==base+n*(groups+lamps)*32
    values=np.frombuffer(raw,'<f4',n*groups*8,base).astype(float).reshape(n,groups,8)
    # Reverse stage Z reflection to the author's right-handed coordinates.
    values[:,:,2:5]*=-1
    root=np.broadcast_to(np.eye(4),(n,groups,4,4)).copy()
    root[:,:,:3,3]=values[:,:,:3]
    root[:,:,:3,:3]=Rotation.from_quat(values[:,:,3:7].reshape(-1,4)).as_matrix().reshape(n,groups,3,3)
    mask=values[:,:,7]>.99
    assert mask[66:364,12].all()
    return parts,mask,np.linalg.inv(root[:,12:13])@root


def unpack(blob):
    n=struct.unpack_from('<I',blob,12)[0]
    data=bytearray(blob[28+n:])
    doc=json.loads(blob[20:20+n])
    assert len(blob)==struct.unpack_from('<I',blob,8)[0] and len(data)==doc['buffers'][0]['byteLength']
    return doc,data


def save(path,doc,data):
    doc['buffers'][0]['byteLength']=len(data)
    text=json.dumps(doc,separators=(',',':'),allow_nan=False).encode()
    text+=b' '*(-len(text)%4)
    head=struct.pack('<4sIII4s',b'glTF',2,28+len(text)+len(data),len(text),b'JSON')
    path.write_bytes(head+text+struct.pack('<I4s',len(data),b'BIN\0')+data)


def split(name,first,records,mask,mats,out,rows):
    active=mask[:,first]
    assert np.all(mask[:,first:first+13]==active[:,None])
    joints=[dict(name=b,parent=None if parent is None else BONES[parent],pos=[0]*3)
            for b,parent in zip(BONES,PARENTS)]
    body=[];quats=[]
    for p in records:
        if first<=p[0]<first+13:
            body.append(dict(bone=BONES[p[0]-first],type=('box','cylinder','sphere')[p[1]],
                             pos=[-1000*p[2],1000*p[3],-1000*p[4]],size=[1000*d for d in p[9:12]],
                             rot=[0,0,0],color='#%02X%02X%02X'%p[12:15]))
            quats.append([-p[5],-p[6],p[7],p[8]])
    doc,data=unpack(export(dict(name=name,joints=joints,parts=body)))
    doc['asset']['generator']='MotionLab UIU 4.6.0 actor extraction'
    for node,q in zip(doc['nodes'][14:],quats):
        node['rotation']=q
    doc['animations']=[]
    def buffer(a,kind):
        a=np.asarray(a,dtype='<f4')
        view=len(doc['bufferViews'])
        doc['bufferViews'].append(dict(buffer=0,byteOffset=len(data),byteLength=a.nbytes))
        data.extend(a.tobytes())
        ac=dict(bufferView=view,componentType=5126,count=len(a),type=kind)
        if kind=='SCALAR':
            ac.update(min=[float(a[0])],max=[float(a[-1])])
        doc['accessors'].append(ac)
        return len(doc['accessors'])-1

    summaries=[]
    for shot,lo,hi in SHOTS:
        frames=np.where(active[lo:hi])[0]+lo
        if len(frames)==0:continue
        assert np.all(np.diff(frames)==1)
        world=mats[frames,first:first+13].copy()
        # Center each take independently and keep physical displacement inside it.
        world[:,:,:3,3]-=world[0,0,:3,3].copy()*[1,0,1]
        clip=dict(name=shot,samplers=[],channels=[])
        time=buffer((frames-frames[0])/20,'SCALAR')
        for j,parent in enumerate(PARENTS):
            local=world[:,j] if parent is None else np.linalg.inv(world[:,parent])@world[:,j]
            q=Rotation.from_matrix(local[:,:3,:3]).as_quat()
            for f in range(1,len(q)):
                if q[f-1]@q[f]<0:q[f]*=-1
            for path,values,kind in [('translation',local[:,:3,3],'VEC3'),('rotation',q,'VEC4')]:
                if shot=='Formation':
                    doc['nodes'][j+1][path]=values[min(52,len(values)-1)].tolist()
                sampler=len(clip['samplers'])
                clip['channels'].append(dict(sampler=sampler,target=dict(node=j+1,path=path)))
                clip['samplers'].append(dict(input=time,output=buffer(values,kind),interpolation='LINEAR'))
        doc['animations'].append(clip)
        summaries.append((world,frames))
    assert sum(len(f) for w,f in summaries)==active.sum()
    path=out/(name+'.glb')
    save(path,doc,data)
    # Read the serialized samplers back, reconstruct all joints and compare
    # with the stage records in the cabin coordinate frame.
    doc,data=unpack(path.read_bytes())
    assert len(doc['nodes'])==14+len(body) and len(summaries)==len(doc['animations'])
    def fetch(i):
        a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']]
        return np.frombuffer(data,'<f4',v['byteLength']//4,v['byteOffset']).reshape(a['count'],-1)
    for (world,frames),clip in zip(summaries,doc['animations']):
        back=np.broadcast_to(np.eye(4),world.shape).copy()
        for chan in clip['channels']:
            s=clip['samplers'][chan['sampler']]
            a=fetch(s['output'])
            j=chan['target']['node']-1
            assert np.allclose(fetch(s['input'])[:,0],(frames-frames[0])/20)
            if chan['target']['path']=='translation':
                back[:,j,:3,3]=a
            else:
                back[:,j,:3,:3]=Rotation.from_quat(a).as_matrix()
        for j,parent in enumerate(PARENTS):
            if parent is not None:
                assert j+1 in doc['nodes'][parent+1]['children']
                back[:,j]=back[:,parent]@back[:,j]
        err=np.abs(world-back).max()
        assert err<2e-6,err
        rows.append(dict(name=name,shot=clip['name'],first=int(frames[0]),last=int(frames[-1]),
                         keys=len(frames),parts=len(body),max_matrix_delta=round(float(err),10)))
    return int(active.sum())


if __name__=='__main__':
    out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=True)
    records,mask,mats=read(Path(sys.argv[1]))
    rows=[];expected={}
    for name,first in CREW:
        key='UIU-Cabin-'+name
        expected[key]=split(key,first,records,mask,mats,out,rows)
    file=out/'cabin-clips.csv'
    with file.open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
    actual=Counter()
    with file.open(encoding='utf-8') as f:
        for row in csv.DictReader(f):
            assert int(row['keys'])==int(row['last'])-int(row['first'])+1
            actual[row['name']]+=int(row['keys'])
    assert actual==expected and sum(actual.values())==sum(expected.values())
    print(dict(actual),sum(actual.values()),'actor keys verified')
