"""Check the physical lens and its marks, independently of the preview renderer."""
from itertools import product
import numpy as np
from clearance import parse_records
from neck import BASE
from goggle_span import (analyze_version, verify_comparison, parse_box, classify_features,
                         blocking_polygons, poly_area, TARGET_COLOURS)

def face(box):
    corners=np.array([(x,y,.5) for x,y in product([-.5,.5],repeat=2)])
    return box['center']+box['orientation'].apply(corners*box['size'])

def local(box,points):
    return box['orientation'].inv().apply(points-box['center'])

def check_shell(head):
    assert len(head)==31 and all(p['kind']=='Cube' for p in head)
    corners=np.array(list(product([-.5,.5],repeat=3)))
    shell=np.array([(p['center']+p['orientation'].apply(corners*p['size']))*1000
                    for p in head if p['paint']=='F3F7FF'])
    def edge(panels,start,end):
        a,b=np.array(start),np.array(end)
        dy,dz=b-a
        assert ((panels-a)@[-dz,dy]).max()<.01,(a,b)
        ends=np.linalg.norm(panels[:,:,None,:]-np.array([a,b]),axis=-1)
        assert (ends.min(axis=1)<.0001).all(axis=1).any(),(a,b)
    edge(shell[:,:,1:],[132,57],[132,-95])
    for sign in (1,-1):
        edge(shell[:,:,:2]*[sign,1],[68,132],[138,45])
    # A single wrap shows the same temple insert on both sides.
    panel,=[p for p in head if p['paint']=='8296B4']
    assert panel['size'][0]>.276 and panel['size'][1]>.07

def check_jaw(head):
    def plates(paint):
        return sorted([p for p in head if p['paint']==paint and p['center'][1]<-.03
                       and p['center'][2]>0],key=lambda p:p['center'][0])
    left,right=plates('DAE5F0')
    guard_l,guard_r=plates('F3F7FF')
    for l,r in [(left,right),(guard_l,guard_r)]:
        assert np.allclose(face(l)*[-1,1,1],face(r)[[2,3,0,1]],atol=1e-7)
    tip,join,outer,_=face(right)
    assert abs(tip[0])<1e-7 and join[0]<0
    assert -.140<tip[1]<-.130 and .05<tip[2]<.07 and outer[0]>.13
    # Only the cheeks define the V. Nothing else, including the new guard,
    # may protrude below the lower edge when projected from the front.
    slope=(outer[1]-tip[1])/(outer[0]-tip[0])
    angle=np.degrees(np.arctan(slope))
    assert 25<angle<29,angle
    corners=np.array(list(product([-.5,.5],repeat=3)))
    for p in head:
        v=p['center']+p['orientation'].apply(corners*p['size'])
        assert np.min(v[:,1]-tip[1]-slope*abs(v[:,0]))>=-1e-7,p['row']
    frames=[p for p in head if p['paint']=='111F33']
    assert np.allclose(face(guard_l)[2:],face(guard_r)[:2],atol=1e-7)
    for plate,cheek in [(guard_l,left),(guard_r,right)]:
        v=face(plate)
        # A free-floating chin can look convincing from the front. Each
        # upper edge must be seated in the folded frame across its width.
        for t in np.linspace(0,1,81):
            point=(1-t)*v[1]+t*v[3]
            assert any(np.all(abs(local(f,point))<=f['size']/2+1e-7) for f in frames)
        # The underside of the new part must meet the actual cheek solid.
        inside=plate['center']+plate['orientation'].apply(plate['size']*[0,-.43,-.43])
        assert np.all(abs(local(cheek,inside))<cheek['size']/2)
        # The face of the guard sits just below the central lower rim.
        root,top=face(plate)[:2] if plate is guard_r else face(plate)[2:]
        side=[p for p in frames if p['center'][0]*plate['center'][0]>0]
        rim=face(min(side,key=lambda p:abs(p['center'][0])))
        seam=rim[abs(rim[:,0])<1e-6]
        low=seam[np.argmin(seam[:,1])]
        assert root[1]<low[1]<top[1]
        setback=low[2]-np.interp(low[1],[root[1],top[1]],[root[2],top[2]])
        assert 0<setback<.009
    # Head/vest contact in all playback modes is checked by neck.verify_seat.
    print(f'Chin seated on both cheeks and frames, V {angle:.2f} degrees, centre setback {setback*1000:.2f} mm.')

def test():
    source=(BASE/'suit.txt').read_text('ascii').splitlines()
    head=[p for p in parse_records(source) if p['socket']=='Head']
    check_shell(head)
    check_jaw(head)
    pairs=[]
    for s in [-1,1]:
        def take(col):
            return sorted([p for p in head if p['paint']==col and s*p['center'][0]>0],
                          key=lambda p:abs(p['center'][0]))
        frames=take('111F33')
        panes=take('E0F3FF')
        marks=sorted(take('2865DE'),key=lambda p:p['size'][0])
        assert len(panes)==len(frames)==2 and len(marks)==4
        lines=sorted(marks[2:],key=lambda p:abs(p['center'][0]))
        for strip in (frames,panes,lines):
            inner,outer=map(face,strip)
            i,j=(0,2) if s>0 else (2,0)
            assert np.allclose(inner[j:j+2],outer[i:i+2],atol=1e-7)
            pairs.append(inner[i:i+2])
        def seated(p,base,offset):
            pts=local(base,face(p))
            assert abs(pts[:,1]).max()<base['size'][1]/2
            assert np.allclose(pts[:,2],base['size'][2]/2+offset,atol=1e-7)
            assert p['size'][2]>offset
        for frame,pane,line in zip(frames,panes,lines):
            seated(pane,frame,.003)
            seated(line,pane,.002)
        angles=[]
        for mark in marks[:2]:
            seated(mark,panes[0],.002)
            axis=panes[0]['orientation'].inv().apply(mark['orientation'].apply([1,0,0]))
            angles.append(np.degrees(np.arctan2(s*axis[1],axis[0])))
        assert np.allclose(sorted(angles),[-21,21],atol=.001)
    assert np.allclose(pairs[:3],pairs[3:],atol=1e-7)
    previous=(BASE/'tests/suit-v1.21.txt').read_text('ascii')
    old=analyze_version('1.21','suit-v1.21.txt',previous)
    new=analyze_version('1.22','suit.txt','\n'.join(source))
    verify_comparison(old,new)
    assert old.total.width<=new.total.width<1.05*old.total.width
    assert all(not t.blocked for t in new.targets.values() if t.colour=='2865DE')
    boxes=[parse_box(i,x.split('|')) for i,x in enumerate(source,1) if x.startswith('Head|')]
    shell=[b for b in boxes if b.colour not in (*TARGET_COLOURS,'111F33')]
    for key,target in classify_features(boxes).items():
        for b in shell:
            assert sum(map(poly_area,blocking_polygons(target,b)))<1e-4,(key,b.line_no)
    print(f'Four panels, continuous stripe. Visible width {old.total.width:.3f} -> {new.total.width:.3f} mm. No shell obstruction.')

if __name__=='__main__':
    test()
