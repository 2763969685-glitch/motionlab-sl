"""SL 15.0. Each record is one solid-colour Unity primitive in socket-local metres."""
from pathlib import Path
from collections import Counter
import re
import numpy as np
from scipy.spatial.transform import Rotation as R
import livery
from helmet import helmet

ROOT=Path(__file__).resolve().parent
colors=livery.palette('blue')
white,navy,lining,shell,accent=(colors[k] for k in
    ('limb','rubber','base','porcelain','accent'))

def records():
    result=helmet()
    def part(socket,xyz,dim,color,rotation=None,kind='Cube'):
        q=(R.identity() if rotation is None else rotation).as_quat()
        result.append('|'.join([socket,*[str(round(float(i),7)) for i in (*xyz,*q,*dim)],color,kind]))

    # Keep the original liner and collar height. The white panels share a
    # front ridge. The blue panels cross behind that ridge and meet at a tip.
    part('Chest',(0,-.0705,-.009),(.270,.269,.176),lining)
    collar=np.array([0,.047,.219])
    tip=np.array([0,-.282,.135])
    for s in (-1,1):
        upper=R.from_euler('XY',(15,s*19),degrees=True)
        lower=R.from_euler('XYZ',(-2,s*6.5,s*23),degrees=True)
        def fold(r,anchor,w,h,d,paint):
            p=anchor+r.apply([s*w/2,h/2,-d/2])
            part('Chest',p,(w,abs(h),d),paint,r)
        fold(upper,collar,.160,-.218,.078,shell)
        fold(lower,tip,.143,.140,.017,accent)
        # The two crest bars follow the white faces 102 mm below the collar.
        stripe=upper*R.from_euler('z',s*24,degrees=True)
        inner=collar+upper.apply([0,-.102,.002])
        # Match the front lower corners at X=0 so the V has no notch.
        corner=inner+stripe.apply([-s*.032,-.0075,.003])
        along=-corner[0]/stripe.apply([1,0,0])[0]
        part('Chest',inner+stripe.apply([along,0,0]),(.064,.015,.006),accent,stripe)

    part('Hips',(0,.109,-.004),(.278,.181,.18),lining)
    for s,suffix in [(-1,'L'),(1,'R')]:
        # One sleeve per bone. Y is the full end-to-end height in metres.
        def capsule(socket,offset,diameter,height,paint):
            part(socket+suffix,offset,(diameter,height,diameter),paint,kind='Capsule')
        # The uniform white shoulder block is also the arm parent. Its child
        # wing can tilt without shearing the sleeve or requiring another pivot.
        def panel(center,dim,paint,r):
            part('Arm'+suffix,center/1000,np.array(dim)/1000,paint,r)
        main=R.from_euler('XYZ',(-1.5,s*5,s*2),degrees=True)
        pivot=np.array([s*19,141,-6])
        side=142
        panel(pivot,(side,)*3,shell,main)
        # The outside plate folds down along the full top edge. Overhang
        # fore and aft by 3 mm, keeping both faces clear of the blue inlay.
        edge=main*R.from_euler('z',s*17,degrees=True)
        hinge=pivot+main.apply([s*side/2,side/2,0])
        panel(hinge+edge.apply([-s*23,-64,0]),(46,128,148),white,edge)
        panel(pivot+main.apply([0,-47,0]),(106,12,147),accent,main)
        capsule('Arm',(-.015*s,.005,-.002),.137,.408,accent)
        capsule('Fore',(-.010*s,.017,-.002),.116,.300,shell)
        part('Fore'+suffix,(-.013*s,-.167,.007),(.113,.128,.121),navy)
        capsule('Thigh',(-.018*s,-.031,-.002),.155,.459,white)
        capsule('Shin',(-.020*s,.075,.004),.135,.414,shell)
        # Keep the round-helmet suit's pad dimensions. Lower the pad 30 mm
        # to clear the thigh and seat it 3.5 mm into the shin, axes aligned.
        part('Shin'+suffix,(-.020*s,.146,.089),(.106,.096,.042),navy)
        part('Foot'+suffix,(-.020*s,-.029,.046),(.146,.111,.250),navy)
    return result

if __name__=='__main__':
    rows=records()
    (ROOT/'head.txt').write_text(''.join(r+'\n' for r in rows if r.startswith('Head|')),encoding='ascii')
    for row in rows:
        f=row.split('|')
        assert len(f)==13 and f[-1] in ('Cube','Capsule') and re.fullmatch('[0-9A-F]{6}',f[11])
    (ROOT/'suit.txt').write_text('\n'.join(rows)+'\n',encoding='ascii')
    swatches=livery.table()
    used=sorted({r.split('|')[11] for r in rows})
    lines=['|'.join(livery.SCHEMES)]+['|'.join(swatches[k]) for k in used]
    (ROOT/'coats.txt').write_text('\n'.join(lines)+'\n',encoding='ascii')
    print(Counter(r.split('|')[-1] for r in rows))
