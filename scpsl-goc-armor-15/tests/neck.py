"""Check the full boxes at standing pitch/yaw, beyond the walking trajectory."""
from pathlib import Path
import itertools
import numpy as np
from scipy.spatial.transform import Rotation

BASE=Path(__file__).resolve().parents[1]

def sweep_gaps(measure, a, b, centers, orient):
    """Bound SAT scratch memory while keeping one result per sampled pose."""
    result = np.empty(len(centers))
    for start in range(0, len(centers), 2048):
        block = slice(start, start + 2048)
        result[block] = measure(a, b, centers[block], orient[block])
    return result

def gap(a,b,centers,orient):
    # Separating axis theorem. Work in the chest box's local coordinate frame.
    ax=b['orientation'].as_matrix()
    t=(centers+orient.apply(a['center'])-b['center'])@ax
    r=ax.T@(orient*a['orientation']).as_matrix()
    ea,eb=a['size']/2,b['size']/2
    axes=np.eye(3)
    edge=np.cross(axes[:,None,:],r.transpose(0,2,1)[:,None,:,:]).reshape(len(t),9,3)
    dirs=np.concatenate([np.broadcast_to(axes,r.shape),r.transpose(0,2,1),edge],axis=1)
    d=np.linalg.norm(dirs,axis=2)
    sep=np.abs(np.einsum('nij,nj->ni',dirs,t))-np.abs(dirs)@eb-np.abs(dirs@r)@ea
    return np.max(np.where(d>1e-7,sep/np.maximum(d,1e-7),-np.inf),axis=1)

def verify_seat(rows, poses, label=None, sweep=False):
    """Test every head/chest pair. Only shell against the upper vest may nest."""
    if sweep:
        xy=np.array(list(itertools.product(range(-75,76),range(-85,86))))
        delta=poses['Head'][0,:3]-poses['Chest'][0,:3]
        centers=Rotation.from_euler('y',xy[:,0:1],degrees=True).apply(delta)
        xy[:,1]=np.minimum(xy[:,1],35)  # helmet only, see Fit.TrySample
        orient=Rotation.from_euler('YX',xy,degrees=True)
    else:
        inv=Rotation.from_quat(poses['Chest'][:,3:]).inv()
        centers=inv.apply(poses['Head'][:,:3]-poses['Chest'][:,:3])
        orient=inv*Rotation.from_quat(poses['Head'][:,3:])
    head=[r for r in rows if r['socket']=='Head']
    chest=[r for r in rows if r['socket']=='Chest']
    assert head and chest and all(b['kind']=='Cube' for b in head+chest)
    contact=set()
    closest=np.full(len(centers),np.inf)
    clearance=np.inf
    for a,b in itertools.product(head,chest):
        sep=sweep_gaps(gap,a,b,centers,orient) if sweep else gap(a,b,centers,orient)
        assert np.isfinite(sep).all()
        if a['paint'] in ('DAE5F0','F3F7FF') and b['paint'] in ('233249','F3F7FF'):
            if sep.min() < 0:
                contact.add(tuple(sorted((a['row'],b['row']))))
            np.minimum(closest,sep,out=closest)
        else:
            # Keep all lens, marking, trim and lower plate surfaces clear.
            clearance=min(clearance,sep.min())
            assert sep.min()>.001,(a['row'],b['row'],sep.min(),sep.argmin())
    assert closest.max()<=-.001,('open collar',label,closest.argmax(),closest.max())
    assert closest.min()>=-.030,('helmet sinks too far',label,closest.argmin(),closest.min())
    if label:
        print(f'{label}: {len(centers)} poses, {len(head)*len(chest)} pairs, '
              f'seat {-closest.max()*1000:.2f}..{-closest.min()*1000:.2f} mm, '
              f'other clearance {clearance*1000:.2f} mm')
    return contact

def check_ridge(rows):
    """Check the shared upper ridge and the swept, overlapping lower V."""
    chest=[r for r in rows if r['socket']=='Chest']
    assert len(chest)==7
    def corners(panel):
        x,y,z=panel['size']/2
        x*=np.sign(panel['center'][0])
        return panel['center']+panel['orientation'].apply([[-x,-y,z],[-x,y,z],[x,-y,z],[x,y,z]])
    def touching(a,b):
        return gap(a,b,np.zeros((1,3)),Rotation.identity(1))[0]<0
    for i,j in [(1,4),(2,5),(3,6)]:
        assert chest[i]['paint']==chest[j]['paint']
        assert np.allclose(corners(chest[i])*[-1,1,1],corners(chest[j]),atol=1e-6)
    for s,i in [(-1,1),(1,4)]:
        upper,lower,crest=chest[i:i+3]
        assert touching(upper,chest[0]) and touching(upper,lower) and touching(upper,crest)
        top,hem=corners(upper),corners(lower)
        assert np.allclose(top[:2,0],0,atol=1e-6)
        assert abs(corners(crest)[0,0])<1e-6
        assert top[2,1]>top[0,1] and top[2,2]<top[0,2]
        assert np.allclose(hem[0],[0,-.282,.135],atol=1e-6)
        assert hem[1,0]*s<0 and hem[1,1]>top[0,1]
        assert .125<hem[2,0]*s<.140 and hem[2,2]<hem[0,2]
        assert .050<hem[2,1]-hem[0,1]<.065
        assert np.isclose(top[1,1]-hem[0,1],.329,atol=1e-6)

if __name__=='__main__':
    from clearance import load_frames,parse_records
    rows=parse_records((BASE/'suit.txt').read_text('ascii').splitlines())
    check_ridge(rows)
    for f in ('targets','poses','poses-far','lite-poses'):
        poses,_=load_frames(BASE/'tests'/f'{f}.csv')
        verify_seat(rows,poses,f)
    verify_seat(rows,poses,'standing camera sweep',sweep=True)
