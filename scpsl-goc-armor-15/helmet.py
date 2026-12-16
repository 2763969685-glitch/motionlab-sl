"""Single-colour SL cubes. Coordinates in millimetres, +Z facing forward."""
from pathlib import Path
from scipy.spatial.transform import Rotation as R
import numpy as np
from livery import palette
HERE=Path(__file__).resolve().parent
c=palette('blue')
def helmet():
    rows=[]
    def box(p,dim,col,r):
        xyz=np.array(p)/1000
        size=np.array(dim)/1000
        rows.append('|'.join(['Head',*[str(round(float(x),8)) for x in (*xyz,*r.as_quat(),*size)],c[col],'Cube']))
    def pair(p,dim,col,pitch,yaw,roll=0):
        for s in (-1,1):
            r=R.from_euler('XYZ',(pitch,s*yaw,s*roll),degrees=True)
            box(np.array(p)+r.apply([s*dim[0]/2,dim[1]/2,-dim[2]/2]),dim,col,r)
    pair((0,27.5,138),(127,57,84),'limb',-26,22,16)
    # The wide cheeks define the lower V. The two front plates share a
    # vertical centre seam, inset under the frame and seated in the cheeks.
    pair((0,-137,58),(151,108,117),'limb',3,-.12,26.75)
    pair((0,-124,75),(92,90,30),'porcelain',33,34,0)
    # Follow two polygonal arcs. Adjacent strips meet at their outer edges,
    # with thickness extending into the helmet instead of above the crown.
    def roof(start,end,width,depth):
        y,z=start
        dy,dz=np.subtract(end,start)
        r=R.from_euler('x',np.arctan2(-dy,dz))
        length=np.hypot(dy,dz)
        box(np.array([0,y,z])+r.apply([0,-depth/2,length/2]),(width,depth,length),'porcelain',r)
    def sides(start,end,back,front,depth):
        x,y=start
        dx,dy=np.subtract(end,start)
        length=np.hypot(dx,dy)
        for s in (-1,1):
            r=R.from_euler('z',s*np.arctan2(dy,dx))
            box(np.array([s*x,y,(front+back)/2])+r.apply([s*length/2,-depth/2,0]),(length,depth,front-back),'porcelain',r)
    roof((132,-95),(132,57),136,84)
    roof((132,57),(76,93),86,73)
    roof((-63,-126),(132,-95),136,80)
    nape,wall=(-122,-56),(-63,-126)
    rise,run=np.subtract(wall,nape)
    length=np.hypot(rise,run)
    slope=R.from_euler('x',np.arctan2(-rise,run))
    sides((68,132),(138,45),-95,60,75)
    box((0,-10.5,-22),(276,111,148),'porcelain',R.identity())
    box((0,-5,16),(282,77,68),'metal',R.identity())
    for s in (-1,1):
        angle=np.arctan(.579)
        span=125/np.cos(angle)
        turn=slope*R.from_euler('z',-s*angle)
        box(np.array([0,*nape])+turn.apply([s*span*.5,-36,length/2]),
            (span,72,length),'limb',turn)
    # Four panes share the edges of a bent strip. Its frame, lens and
    # centreline each have their own concentric path to avoid gaps at folds.
    lower=np.array([0.,-54.,126.])
    tilt=R.from_euler('x',8,degrees=True)
    for s in (-1,1):
        def pane(a,b,y,h,d,col,angle=0):
            dx,dz=b-a
            w=np.hypot(dx,dz)
            yaw=np.arctan2(-dz,dx)
            r=tilt*R.from_euler('y',s*yaw)
            anchor=lower+tilt.apply([s*a[0],y,a[1]])
            plate=r*R.from_euler('z',s*angle,degrees=True)
            box(anchor+plate.apply([s*w/2,0,-d/2]),(w,h,d),col,plate)
        for depth,extent,y,height,thick,col in [
            (0,132,42,84,72,'rubber'),(3,126,42,71,6,'frost'),(5,117,42,5.6,3,'accent')]:
            inner,outer=20/71,.88
            shift=depth*(np.hypot(1,outer)-np.hypot(1,inner))/(outer-inner)
            a=np.array([0.,depth*np.hypot(1,inner)])
            b=np.array([71+shift,a[1]-inner*(71+shift)])
            c1=np.array([extent,b[1]-(extent-b[0])*outer])
            pane(a,b,y,height,thick,col)
            pane(b,c1,y,height,thick,col)
            if col=='accent':
                for d in (-1,1):
                    pane(a+(b-a)*.48,a+(b-a)*.90,42+d*9,4.5,3,col,d*21)
    return rows
if __name__=='__main__':
    (HERE/'head.txt').write_text(chr(10).join(helmet())+chr(10),'ascii')
