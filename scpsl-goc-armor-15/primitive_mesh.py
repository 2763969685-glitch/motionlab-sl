"""Bake single-colour Unity primitives for both offline model viewers."""
import numpy as np
from scipy.spatial.transform import Rotation

def clean(v):
    return [round(float(x),7) for x in v]
# Each pickable primitive owns a consecutive run of triangles.
SEGMENTS=20
CAP_STEPS=5
TRIS={'Cube':12,'Cylinder':4*SEGMENTS,'Capsule':4*SEGMENTS*CAP_STEPS,
      'Sphere':2*SEGMENTS*(2*CAP_STEPS-1)}

def add_part(palette,dest,p,q,whd,color,row=0,*,kind="Cube"):
    r=Rotation.from_quat(q)
    dest.setdefault('rows',[]).append(row)
    points,faces=dest['vertices'],dest['tris']
    dest.setdefault('spans',[]).append(TRIS[kind])
    if color not in palette:palette.append(color)
    material=palette.index(color)
    def vertex(x,n):
        points.append([clean(p+r.apply(x*whd)),clean(r.apply(n)),material])
        return len(points)-1
    if kind in ('Capsule','Sphere'):
        # Unity's unscaled capsule has height 2 and radius .5. In authored
        # coordinates the poles are at ±height/2 and the equators at ±height/4.
        axis=np.array([0.,1.,0.])
        theta=np.arange(SEGMENTS)*2*np.pi/SEGMENTS
        radial=np.stack([np.sin(theta),np.zeros(SEGMENTS),np.cos(theta)],axis=1)
        rings=[]
        for sign in (-1,1):
            for k in (reversed(range(CAP_STEPS)) if sign<0 else range(CAP_STEPS)):
                if kind=='Sphere' and sign>0 and k==0:continue  # shared equator
                angle=k*np.pi/(2*CAP_STEPS)
                radius=.5 if kind=='Sphere' else .25
                points_on_ring=.5*radial*np.cos(angle)+sign*axis*(.5-radius+radius*np.sin(angle))
                n=(radial*np.cos(angle)+(.5/radius)*sign*axis*np.sin(angle))/whd
                n/=np.linalg.norm(n,axis=1)[:,None]
                rings.append([vertex(v,u) for v,u in zip(points_on_ring,n)])
        for lo,hi in zip(rings,rings[1:]):
            for i in range(SEGMENTS):
                j=(i+1)%SEGMENTS
                faces.extend([[lo[i],lo[j],hi[j]],[lo[i],hi[j],hi[i]]])
        for sign,ring in [(-1,rings[0]),(1,rings[-1])]:
            pole=vertex(sign*axis*.5,sign*axis)
            for i in range(SEGMENTS):
                faces.append([pole,ring[i],ring[(i+sign)%SEGMENTS]])
        return
    if kind=='Cylinder':
        # Author heights are full lengths. Side rings share smooth normals;
        # flat end caps use separate vertices so the rim stays sharp.
        theta=np.arange(SEGMENTS)*2*np.pi/SEGMENTS
        radial=np.stack([np.sin(theta),np.zeros(SEGMENTS),np.cos(theta)],axis=1)
        normals=radial/whd
        normals/=np.linalg.norm(normals,axis=1)[:,None]
        axis=np.array([0.,1.,0.])
        bottom,top=([vertex((u+sign*axis)*.5,n) for u,n in zip(radial,normals)]
                    for sign in (-1,1))
        for i in range(SEGMENTS):
            j=(i+1)%SEGMENTS
            faces.extend([[bottom[i],bottom[j],top[j]],[bottom[i],top[j],top[i]]])
        for sign in (-1,1):
            normal=sign*axis
            centre=vertex(normal*.5,normal)
            rim=[vertex((u+normal)*.5,normal) for u in radial]
            for i in range(SEGMENTS):
                faces.append([centre,rim[i],rim[(i+sign)%SEGMENTS]])
        return
    assert kind=='Cube'
    for j in range(3):
        for s in [-1,1]:
            m=np.eye(3);n=m[j]*s;u=m[(j+1)%3];v=m[(j+2)%3]*s
            a,b,c,d=[vertex((n+x*u+y*v)*.5,n) for x,y in ((-1,-1),(1,-1),(1,1),(-1,1))]
            faces.extend([[a,b,c],[a,c,d]])

def bake(lines,groups,palette,table):
    detail=[]
    for n,line in enumerate(lines,1):
        f=line.split('|')
        assert f[12] in TRIS and f[0] in groups
        add_part(palette,groups[f[0]],np.array(f[1:4],float),np.array(f[4:8],float),np.array(f[8:11],float),f[11],n,kind=f[12])
        detail.append([f[0],*[round(float(x)*1000,1) for x in f[8:11]],*table[f[11]],f[12]])
    return detail
