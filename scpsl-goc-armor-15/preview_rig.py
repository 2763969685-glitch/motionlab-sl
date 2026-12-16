"""Translate recorded SL socket motion into the offline viewer's animation tracks."""
from collections import defaultdict
import csv
import numpy as np

def rig(folder, full_motion='poses.csv', lite_motion='lite-poses.csv'):
    def tracks(file):
        groups=defaultdict(list)
        with (folder/file).open(encoding='utf-8-sig') as f:
            for r in csv.DictReader(f):
                groups[r['name']].append([float(r[k]) for k in 'time x y z qx qy qz qw'.split()])
        result={}
        for key,samples in groups.items():
            a=np.asarray(samples)
            assert a.shape==(121,8) and np.isfinite(a).all()
            assert np.allclose(a[:,0],np.arange(121)*.05)
            assert np.allclose(np.linalg.norm(a[:,4:],axis=1),1,atol=1e-6)
            seq=a[:,0].tolist()
            result[key]=dict(translation=[seq,a[:,1:4].flatten().tolist()],
                             rotation=[seq,a[:,4:].flatten().tolist()])
        return result
    full,lite=tracks(full_motion),tracks(lite_motion)
    assert len(full)==13 and set(lite)=={'Head','Chest'}
    result={}
    for name,frame in full.items():
        part=dict(name=name,tr=frame['translation'][1][:3],q=frame['rotation'][1][:4],
                  tracks=frame,vertices=[],tris=[])
        if name in lite:part['liteTracks']=lite[name]
        result[name]=part
    return result
