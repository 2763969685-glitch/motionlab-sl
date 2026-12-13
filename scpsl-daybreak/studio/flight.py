"""Authoring coordinates in metres, +z forward. Bake once for both players."""
from pathlib import Path
from math import sin, cos, pi, radians, exp
import csv, struct, random
import numpy as np
from scipy.spatial.transform import Rotation
ROOT=Path(__file__).resolve().parent
FPS, SEC=30,18
N=FPS*SEC
def rot(x=0,y=0,z=0):
    return Rotation.from_euler('xyz',[x,y,z],degrees=True)
def smooth(t,a,b):
    x=min(1.,max(0.,(t-a)/(b-a)))
    return x*x*(3-2*x)
def V(*v):return np.asarray(v,dtype=float)
def pose(x=0,y=0,z=0,rx=0,ry=0,rz=0):return V(x,y,z),rot(rx,ry,rz)
def join(parent,child):
    p,r=parent
    return p+r.apply(child[0]),r*child[1]
# Shape IDs 0=box, 1=sphere, 2=cylinder, 3=point light.
# Paint tags are used for the offline shader only.
groups={}
class Rig:
    def __init__(self,name):
        assert name not in groups
        self.name=name
        self.parts=[]
        groups[name]=self
    def add(self,p,s,c,angle=(0,0,0),kind=0,tag=0):
        q=angle if isinstance(angle,Rotation) else rot(*angle)
        self.parts.append((kind,tag,int(c,16),p,s,q.as_quat()))
    def lamp(self,p,c,reach,power):self.add(p,(reach,power,1),c,kind=3)
    def radial(self,a,r,z,w,h,d,col,tag=0):
        self.add((cos(radians(a))*r,sin(radians(a))*r,z),(w,h,d),col,(0,0,a),tag=tag)
    def digits(self,x,y,z,h,c,which):
        for a,b,w,j,angle in ([(0,.46,.52,.09,0),(0,-.46,.52,.09,0),(-.22,0,.1,.9,0),(.22,0,.1,.9,0)] if which==0 else [(0,.46,.57,.09,0),(-.015,-.02,.12,.98,-24)]):
            self.add((x+a*h,y+b*h,z),(w*h,j*h,.027),c,(0,0,angle),tag=1)
ink,black,plate,ice,white,orange,gold,cyan='223344','0C1724','556D7E','96ADBA','EBEEE7','F37228','FFC278','72F3FF'
# Launch tube. The rotor has a clear bore for the capsule.
tube=Rig('barrel')
rotor=Rig('lock')
for i in range(12):
    a=i*30
    tube.radial(a,3.45,1,.46,1.87,11,ink if i%2 else black)
    tube.radial(a,3.15,1.4,.18,.095,9,ice if i%3 else cyan,i%3==0)
    tube.radial(a,3,0,.87,1.73,.46,plate if i%2 else ink)
    tube.radial(a,2.85,-.3,.21,1.22,.17,orange if i%3 else ice)
    tube.radial(a,3.03,5.8,.47,1.68,.36,ice)
    tube.radial(a,2.78,5.76,.05,1.34,.14,gold if i%2 else cyan,1)
    rotor.radial(a,2.39,0,.44,1.29,.55,plate if i%3 else white)
    rotor.radial(a,2.39,-.304,.18,.94,.09,black)
    rotor.radial(a,2.39,-.36,.07,.67 if i%3 else .22,.04,cyan if i%3 else gold,1)
    if not i%3:rotor.radial(a,2.13,-.15,.27,.38,.46,orange)
tube.lamp((-1.5,1.9,-3),'80D8FE',11,3.1)
tube.lamp((1.8,-.65,-2.4),'FFC385',8,2.4)
for s in (-1,1):
    g=Rig('leaf'+str(s))
    for x,w,d,col in [(1.92,3.84,.32,ink),(1.42,2.45,.16,plate),(.1,.14,.12,black),(1.55,.14,.08,orange)]:
        g.add((s*x,0,.29 if w>3 else .04 if w>1 else -.085),(w,7,d),col)
    g.add((s*.88,0,-.10),(1.17,2.05,.14),ink)
    g.add((s*.88,0,-.18),(1.02,1.82,.034),black)
    g.digits(s*.83,.05,-.22,1.14,white,0 if s<0 else 7)
    g.add((s*.087,0,-.18),(.029,3.86,.05),gold,tag=1)
    for k in (-1,1):
        g.add((s*.8,1.26*k,-.088),(1.17,.14,.09),black)
        g.add((s*.8,1.26*k,-.15),(.63,.045,.04),cyan,tag=1)
        g.add((s*1.8,1.55*k,-.11),(.19,1.03,.13),ice,(0,0,-s*k*36))
# The canopy remains a separate rigid body so that acceleration is visible.
cab=Rig('canopy')
for s in (-1,1):
    # Side rails and visible fasteners frame the exterior without crossing the horizon.
    cab.add((s*1.32,0,1.026),(.225,1.64,.23),black)
    cab.add((s*1.176,0,1.026),(.064,.55,.162),ink)
    cab.add((s*1.139,0,1.021),(.022,.248,.084),orange)
    cab.add((s*1.122,0,1.053),(.012,.176,.027),gold,tag=1)
    for k in (-1,1):
        cab.add((s*1.052,k*.394,1.037),(.15,.935,.205),black,(0,0,s*k*51))
        cab.add((s*1.023,k*.337,1.053),(.042,.762,.115),plate,(0,0,s*k*51))
        cab.add((s*1.009,k*.308,1.067),(.018,.52,.029),cyan if k==1 else gold,(0,0,s*k*51),tag=1)
        cab.add((s*.865,k*.499,1.043),(.155,.105,.255),ink,(0,0,s*k*51))
    cab.add((s*.64,-.54,1.027),(.9,.137,.255),ink,(0,0,7*s))
    cab.add((s*.673,-.489,1.036),(.59,.062,.088),black,(0,0,7*s))
    for k in range(5):
        cab.add((s*(.486+.043*k),-.477+.0052*k,1.081),(.024,.013,.016),gold if k<3 else cyan,tag=1)
cab.add((0,-.579,1.08),(1.12,.17,.22),black)
cab.add((0,-.511,1.09),(.25,.012,.012),cyan,tag=1)
# The original station's 326-part model is reduced for a distant, moving shot.
station=Rig('orbital')
pod=Rig('capsule')
with open(ROOT/'Orbital07.csv',encoding='utf-8-sig') as f:
    for row in list(csv.reader(f))[1:]:
        group,name,shape=row[:3]
        if group=='station':
            if name.startswith('wheel.') and not (name.endswith(('.shield','.spoke','.beacon','.link')) or name.endswith('index') and int(name.split('.')[1])%3==0):continue
            if name.startswith(('starboard.','port.')) and not any(k in name for k in ['.blanket','.spar','.bus','.tip','.pivot','.light']):continue
            if name.startswith(('core.stripe','core.clamp')):continue
        p=np.array(row[3:6],float)
        size=np.array(row[6:9],float)
        if name.endswith('.shield'):
            size[1]=2.12
            if int(name.split('.')[1])%5==1:row[13]='E58940'
        if group=='pod':p[2]-=10.2
        if name.endswith('.blanket'):row[13]='244986'
        if name.endswith('.bus'):row[13]='D79141'
        sc=.46 if group=='station' else .38
        (station if group=='station' else pod).add(p*sc,size*sc,row[13],Rotation.from_quat(np.array(row[9:13],float)),['Cube','Sphere','Cylinder'].index(shape),1 if row[13]=='34E7FF' else 2 if name.endswith('blanket') else 0)
station.lamp((-5,2,-7),'FFDFB8',25,4)
station.lamp((9,2,-4),'76BBFF',22,3)
pod.add((0,0,-1.07),(.75,.75,.22),cyan,kind=1,tag=1)
star=Rig('orbit')
star.add((0,0,103),(370,250,.5),'040A17',tag=3)
star.add((0,-67,78),(134,134,119),'246785',kind=1,tag=4)
star.add((30,3.2,79),(6.6,6.6,6.6),'FFF0BC',kind=1,tag=5)
star.lamp((23,7,52),'FFD697',62,5)
star.lamp((-19,-7,38),'83DAFF',61,3.2)
randomizer=random.Random(27)
for i in range(18):
    r=randomizer.uniform(.09,.28)
    star.add((randomizer.uniform(-79,75),randomizer.uniform(3,41),94),(r,r,r),ice,kind=1,tag=1)
# The deck approaches the eye. A second pair of doors opens toward the dawn.
deck=Rig('apron')
deck.add((0,-1.93,9),(148,.32,112),'2D4352',tag=6)
for s in (-1,1):
    for j in range(5):
        z=4+j*4.9
        deck.add((s*4.9,1,z),(.61,5.52,.8),ink)
        deck.add((s*4.9,3.85,z),(.88,.27,1.07),orange)
        deck.add((s*4.88,2.45,z-.425),(.118,1.95,.08),cyan,tag=1)
        deck.add((s*3.7,-1.49,z),(.5,.53,.57),plate)
        deck.add((s*3.7,-1.18,z),(.34,.1,.4),gold,tag=1)
        deck.add((s*2.31,-1.753,z),(.09,.032,2.65),gold if j%2 else ice,tag=1)
    deck.add((s*4.9,3.07,13),(.49,.54,25),plate)
    deck.add((s*4.9,-.83,13),(.32,.32,27),ice)
    deck.add((s*3.17,-1.76,12),(.11,.027,32),orange)
    deck.add((s*6.94,1.05,16),(5.2,6.7,3.08),ink)
    deck.add((s*5.11,1.14,14.22),(1.63,6.25,.59),plate)
    deck.add((s*4.55,1.05,13.82),(.175,5.72,.28),gold,tag=1)
    deck.add((s*5.04,5.36,15),(.57,4.55,1.24),black)
    deck.add((s*5.04,7.7,15),(.29,.37,.35),'FF5132',tag=1)
    deck.lamp((s*3.9,2.35,11),'B2E7FF',12,3.2)
    door=Rig('gate'+str(s))
    door.add((s*2.28,1,0),(4.56,6.98,.63),plate)
    door.add((s*2.28,1,-.35),(4.11,6.42,.17),ink)
    door.add((s*.17,1,-.49),(.18,6.8,.28),orange)
    door.add((s*.158,1,-.67),(.07,5.8,.07),gold,tag=1)
    door.add((s*2.18,.53,-.472),(3.53,4.08,.14),black)
    door.digits(s*1.76,.56,-.62,2.76,white,0 if s<0 else 7)
    for j in range(4):door.add((s*(1.18+.54*j),3.19,-.56),(.23,.58,.09),orange,(0,0,-28))
deck.add((0,5.51,15.86),(20,3.28,3.1),ink)
deck.add((0,4.19,14.15),(8.91,.25,.67),plate)
deck.add((0,4.07,13.79),(7.12,.078,.13),cyan,tag=1)
deck.lamp((0,3,21),'FFD692',20,4.2)
sky=Rig('day')
sky.add((0,11,48),(183,94,1),'7C9BAC',tag=7)
sky.add((0,1.1,46),(175,7,.4),'E7AF80',tag=7)
sky.add((0,4.12,41),(7.5,7.5,3),'FFF0B9',kind=1,tag=5)
sky.lamp((0,4,32),'FFBF7B',35,5)
for i in range(-10,11):
    if abs(i)<2:continue
    h=randomizer.uniform(4,17)
    deck.add((i*3.23,h*.5-2,randomizer.uniform(31,38)),(3.18,h,4),'435C73' if i%2 else '65829A')
    if i%2:deck.add((i*3.23,h-2.2,30),(.76,.22,.11),gold,tag=1)
for i in range(2):
    rail=Rig('rain'+str(i))
    for j in range(13):
        z=randomizer.uniform(2.45,9)
        rail.add((randomizer.uniform(-.95,.95)*z,randomizer.uniform(-3.2,3.2),z),(.012,randomizer.uniform(.18,.34),.012),'A5C2D6',(0,0,12),tag=8)
shade=Rig('shutter')
shade.add((0,0,0),(5,3,.03),'050A10',tag=9)
cloud=Rig('vapor')
cloud.add((0,0,0),(9,6,.07),'C1D8E1',tag=10)
cloud.lamp((0,.3,-.3),'FDF3D5',3,1.6)

def at(t):
    out={}
    S=lambda a,b:smooth(t,a,b)
    if t<=.43 or t>=17.48:out['shutter']=pose(0,1.94*(S(.09,.43)-S(17.48,17.87)),.34)
    if 10.74<=t<=11.81:out['vapor']=pose(0,3.7*(1-S(10.74,11.13)+S(11.33,11.81)),.75)
    if t<11.22:
        out['canopy']=pose(0,-.024*sin(2.4*t)+.05*S(3,4.4),0,0,0,.8*sin(1.6*t))
        if t<4.98:
            flight=16*max(0,(t-2.9)/2)**2
            launch=pose(.04*sin(3*t),.08*sin(t),6.16-.34*t-flight,0,0,2.7*sin(t*.88))
            out['barrel']=launch
            out['lock']=join(launch,pose(0,0,-.6+.32*S(1.4,1.8),0,0,-12+46*S(.36,1.73)))
            for s in (-1,1):out['leaf'+str(s)]=join(launch,pose(s*(.09*S(1.62,1.83)+3.43*S(1.89,3.19)),0,.21+.44*S(1.48,1.9)))
        p=S(3,10.6)
        bank=-7+17*S(3.6,7.2)-22*S(7.2,10.85)
        y=-5+4.2*S(3.4,7.5)+49*S(9.38,11.46)
        out['orbit']=pose(-7*p,y,0,0,0,bank)
        u=max(0,(t-3.0)/7.8)
        out['orbital']=pose(9-13*u-9*u*u,1.2+4*u+10*S(8.65,10.7),41-19*u,26-24*u,37-76*u,-34+69*u)
        out['capsule']=pose(-6.2+6*S(4,9)+10*S(8,11),-2.1+1.68*S(5,8)-3.4*S(8,11),17-10*S(3.5,6.9)+20*S(6.9,11),-11+25*S(7,11),51-76*S(4,10),-38+133*u)
    else:
        f=S(11.2,14.46)
        drop=max(0,t-14.39)
        bump=.135*sin(24*drop)*exp(-6*drop)
        z=-6.78*f-12.28*S(15.12,17.99)
        y=-9.32*(1-f)+bump
        cam=pose(.05*sin(t*3),y,z,-14*(1-f),0,-5*(1-f)+bump*5)
        out['apron']=cam
        out['day']=pose(0,y*.45,z*.53,-6*(1-f),0,-4*(1-f))
        for s in (-1,1):out['gate'+str(s)]=join(cam,pose(s*(.08*S(14.54,14.76)+4.55*S(14.8,16.21)),0,15.52))
        if t<16.77:
            for j in range(2):
                h=(t*(7+j*1.62)+j*4.57)%9.8
                out['rain'+str(j)]=pose(-1+h*.21,4.9-h,0)
    return out
def bake():
    animation=[at(i/FPS) for i in range(N)]
    count=sum(len(g.parts) for g in groups.values())
    print(len(groups),'rigs,',count,'parts,',sum(p[0]==3 for g in groups.values() for p in g.parts),'point lights')
    with open(ROOT.parent/'src'/'flight.bin','wb') as f:
        f.write(struct.pack('<4sIII',b'DB07',len(groups),N,FPS))
        for name,g in groups.items():
            print(name,len(g.parts))
            f.write(struct.pack('<I',len(g.parts)))
            for kind,tag,c,p,s,q in g.parts:
                assert min(s)>0 and abs(np.linalg.norm(q)-1)<1e-5
                f.write(struct.pack('<BI10f',kind,c,*p,*s,*q))
            for frame in animation:
                p,q=frame.get(name,pose())
                f.write(struct.pack('<B7f',name in frame,*p,*q.as_quat()))
if __name__=='__main__':bake()
