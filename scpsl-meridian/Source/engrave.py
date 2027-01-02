"""Model in metres. Clock lies in XY, front faces -Z. One 48-byte record per primitive."""
from math import pi,tau,cos,sin,sqrt,dist,isfinite
from collections import Counter
from pathlib import Path
import struct
pieces=[]
midnight,enamel,lapis,azure,ice,cream,bronze,turquoise,gold,glass,mist,shadow,white,sky,amber,opal,periwinkle,lichen,deep,indigo=range(20)
O=(0,0,0)
def prim(g,kind,color,p,d,v=(0,1,0)):
    assert min(d)>0 and 0<=g<23 and 0<=color<20 and dist(v,O)>.001
    row=(g,kind,color,*p,*d,*v)
    assert len(row)==12 and all(map(isfinite,row))
    pieces.append(row)
def ball(g,c,p,w):prim(g,1,c,p,(w,w,w))
def disc(g,c,p,w,d):prim(g,2,c,p,(w,d/2,w),(0,0,1))
def bar(g,c,a,b,w,d=None,k=0):
    u=tuple(j-i for i,j in zip(a,b))
    prim(g,k,c,tuple((i+j)/2 for i,j in zip(a,b)),(w,(dist(a,b)+w*.37)/(2 if k==2 else 1),d or w),u)
def line(g,c,w,pts,d=None):
    for a,b in zip(pts,pts[1:]):bar(g,c,a,b,w,d)
def xy(a,r,z=0):return (r*sin(a),r*cos(a),z)
def floor(a,r,y=0):return (r*sin(a),y,r*cos(a))
def arc(g,c,w,r,a,b,n,z=0,d=None,point=xy):
    line(g,c,w,[point(a+(b-a)*i/n,r,z) for i in range(n+1)],d)
def diamond(g,c,x,y,z,h,w,th):
    line(g,c,th,[(x,y+h,z),(x+w,y,z),(x,y-h,z),(x-w,y,z),(x,y+h,z)])
# Lens-shaped slivers have genuine depth. The local normal to each face is Z.
def lens(g,c,a,b,width,depth):
    prim(g,1,c,tuple((x+y)/2 for x,y in zip(a,b)),(width,dist(a,b),depth),tuple(y-x for x,y in zip(a,b)))
def star(g,c,p,r,angle=0):
    x,y,z=p
    for a,length in ((angle,r),(angle+pi/2,r*.48)):
        dx,dy,_=xy(a,length)
        lens(g,c,(x-dx,y-dy,z),(x+dx,y+dy,z),.16*r,.19*r)
def kite(g,c,p,h,w,d):
    # A faceted inset rotated 45 degrees in the plane of the blade.
    prim(g,0,c,p,(w,h,d),(1,1,0))

# Four independent arcs trace the meridian. Each cardinal carries one
# spear-shaped finial cut from the same light as the hands.
for j in range(2):
    for k,sg in enumerate((-1,1)):
        g=1+2*j+k
        def P(a,r,z=0):
            u=a-pi/4
            return (sg*(r*sin(u)+32/sqrt(2)),32/sqrt(2)-r*cos(u),z)
        line(g,cream,.60,[P(i*pi/12,32) for i in range(7)],1.18)
        for i in [1,2]:
            a=i*pi/6
            lens(g,ice,P(a,26.7,-.44),P(a,35.8,-.44),1.05,.68)
        a=0 if sg<0 else pi/2
        lens(g,gold,P(a,29.1,-.18),P(a,41.3,-.18),1.74,1.03)
        text=(('VI','III'),('IX','XII'))[j][k]
        widths=[.59 if c=='I' else 2.41 for c in text]
        left=-(sum(widths)+(len(text)-1)*.8)/2
        mid=sg*(j+.5)*pi/2
        def N(x,y):
            px,py,pz=P(a,26.35,-.71)
            return (px+x*cos(mid)+y*sin(mid),py-x*sin(mid)+y*cos(mid),pz)
        for c,w in zip(text,widths):
            if c=='I':bar(g,cream,N(left+.29,-1.9),N(left+.29,1.9),.6)
            else:
                for i in [0,1]:bar(g,cream,N(left+i*w,1.9),N(left+(.5 if c=='V' else 1-i)*w,-1.9),.57)
            left+=w+.8

# Hollow astrolabe. A ring and an independent {10/3} star turn with
# the existing pendulum and minute hand. Keep the sky between the strokes.
arc(7,sky,.53,22.36,0,tau,16,5.8)
for j in range(10):
    a=j*pi/5
    bar(6,periwinkle if j%2 else azure,xy(a,21.65,4.66),xy(a+3*pi/5,21.65,4.66),.48)
# Mechanical sun bearing and crystal pendulum.
for g,r,c in [(5,23.7,gold),(6,16.1,opal)]:
    bar(g,c,(0,-5,0),(0,r,0),.8)
    for s in [-1,1]:line(g,cream,.5,[(0,2,0),(s*1.65,r-6,0),(0,r,0)])
ball(5,mist,(0,0,-1.65),4.93)
ball(5,opal,(0,0,-2.94),2.74)
bar(7,gold,O,(0,-21,0),.72)
diamond(7,cream,0,-23,0,5.35,2.91,.71)
ball(7,turquoise,(0,-23,0),3.63)
star(7,white,(0,-23,-1.88),3.72)
# An inclined orbit passes in front of the clock. Two pole stars travel
# with it while the much larger seal counter-rotates in a separate plane.
for j in range(2):
    a=j*pi
    arc(8,sky,.56,41.8,a+.062,a+pi-.062,10)
    ball(8,mist,xy(a,41.8),3.84)
    star(8,white,xy(a,41.8,-1.58),6.34,a)

# The lunar seal is a pair of interlocking squares. Its perimeter is
# interrupted at each glyph so no rim line ever runs through a character.
# Strokes are authored in tangential/radial coordinates, in metres.
sigils=[
    # crescent tether
    [[(-3,2.4),(-2.45,-.9),(0,-2.35),(2.45,-.9),(3,2.4)],[(0,-4.6),(0,4.75)]],
    # split plume
    [[(-3.12,2.56),(0,-.35),(3.12,2.56)],[(0,-5.3),(0,5.3)],[(-1.64,-2.21),(1.64,-2.21)]],
    # key
    [[(0,4.7),(2.55,1.61),(0,-1.5),(-2.55,1.61),(0,4.7)],[(0,-1.5),(0,-4.68)]],
    # falling star
    [[(-3.44,-.1),(0,4.7),(3.44,-.1)],[(0,-5.4),(0,1.3)],[(-2.7,-2.25),(2.7,-2.25)]],
    # lyre
    [[(-3.44,3.14),(-1.99,-1.15),(0,-3.08),(1.99,-1.15),(3.44,3.14)],[(-2.62,1.05),(2.62,1.05)]],
    # forked reed
    [[(-3.14,3.92),(0,.34),(3.14,3.92)],[(0,5.7),(0,-5.3)],[(-2.3,-3.2),(2.3,-1.42)]],
    # aperture
    [[(-3.72,0),(0,2.52),(3.72,0),(0,-2.52),(-3.72,0)],[(0,-4.67),(0,4.67)]],
    # equinox
    [[(0,-5.45),(-2.88,0),(0,5.45),(2.88,0),(0,-5.45)]],
]
for i,glyph in enumerate(sigils):
    a=i*pi/4
    seal=i%2==0
    r=47.4
    # Boundaries of the two crossing squares are behind the inscriptions.
    # Stop both chords short of each letter. The empty centre remains readable
    # even when the orbit is seen from the back.
    def chord(end,u):
        x,y,z=xy(a+end*pi/2,r,1.15)
        X,Y,_=xy(a+(1-end)*pi/2,r,1.15)
        return x+(X-x)*u,y+(Y-y)*u,z
    inset=.096 if seal else .067
    bar(9,periwinkle if seal else amber,chord(0,inset),chord(1,inset),.4,.42)
    arc(9,ice,.54,r,a+(.142 if seal else .084),a+pi/4-(.084 if seal else .142),2,.3)
    def stamp(x,y):
        return (cos(a)*x+sin(a)*(r+y),-sin(a)*x+cos(a)*(r+y),-.97)
    if seal:
        line(9,sky,.48,[stamp(x,y) for x,y in [(0,8),(6.5,0),(0,-8),(-6.5,0),(0,8)]])
    for j,stroke in enumerate(glyph):
        ink=cream if seal and j==0 else opal if j==0 else gold if seal else ice
        line(9,ink,.63 if seal else .69,[stamp(x,y) for x,y in stroke],.71)

# A narrow crystal sword. Blue core, mirrored silver bevels, gilded
# chevrons and a glint on the chain of lozenges. Keep the grip plain.
lens(10,glass,(0,2,0),(0,49,0),5.63,1.8)
for side in [-1,1]:
    def X(x,y,z=0):return x*side,y,z
    line(10,indigo,1.44,[O,X(1.39,10),X(2,45),X(1.28,49)],1.72)
    line(10,ice,.61,[O,X(2.33,10),X(2.94,45),X(1.8,49)],1.87)
    line(10,sky,.31,[X(.13,3,-.98),X(1.43,10,-.98),X(1.9,44,-.98)])
    line(10,gold,.37,[X(.19,31,-1.14),X(2.75,42,-1.14),X(.28,47.9,-1.14)])
    line(11,sky,.96,[O,X(6.71,.14),X(10,1.54)],1.65)
    lens(11,cream,X(.1,-.43,-1),X(9.95,1.17,-1),.78,.59)
lens(10,white,(0,6,-1.09),(0,33,-1.09),.67,.52)
for y,w in [(32,.67),(35,1.1),(39,1.85),(43,1.24)]:
    kite(10,cream if y!=39 else sky,(0,y,-1.32),w,w,.49)
star(10,white,(0,39,-1.74),3.3)
bar(12,azure,O,(0,10,0),1.15,k=2)
for y in [1.2,9.7]:prim(12,2,gold,(0,y,0),(2.2,.55,2.2))
ball(12,cream,(0,11.1,0),2.15)
kite(13,mist,O,4.4,4.4,2.8)
star(13,white,(0,0,-2.07),4.2)
# Lance pairs share one profile. The travelling tip remains the local origin.
for j in range(3):
    for i,s in enumerate([-1,1]):
        g=14+j*2+i
        lens(g,gold if j==1 else sky,O,(s*31,0,0),.9,.75)
        for k in [-1,1]:lens(g,cream,O,(s*8,1.49*k,0),.67,.52)
        lens(g,white,O,(s*10,0,0),.86,.71)
bar(20,turquoise,O,(0,32,0),.83)
star(20,cream,(0,32,0),6.72)
# Filaments in the glass cross the full diameter, including both tips.
for i in range(4):
    a=i*pi/4
    if i%2==0:lens(21,ice,floor(a,-5.28,.19),floor(a,5.28,.19),.54,.61)
    lens(22,cream if i%2 else sky,floor(a,-20,.18),floor(a,20,.18),.57,.61)
prim(21,2,glass,(0,.10,0),(9.1,.07,9.1))
prim(22,2,shadow,(0,0,0),(35.5,.22,35.5))
assert len(pieces)==273,len(pieces)
assert set(p[0] for p in pieces)==set(range(1,23)) and len(set(pieces))==len(pieces)
Path(__file__).with_name('clock.bin').write_bytes(b''.join(struct.pack('<12f',*p) for p in pieces))
print(len(pieces),sorted(Counter(p[0] for p in pieces).items()))
