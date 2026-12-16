"""Build the SL-native family, both exhibition and distance variants.
Coordinates below are x across the wings, y nose to tail, z height, in metres.
The exported Unity axes are right, up, aft. Identity faces local -Z.
"""
from pathlib import Path
import json, math
from math import pi, sin, cos, atan2, degrees, radians
import numpy as np
root=Path(__file__).resolve().parents[1]
schems=root/'ProjectMER'/'Schematics'
V=lambda x:np.asarray(x,dtype=float)
def vec(p):
    return {k:round(float(v),5)+0.0 for k,v in zip("xyz",p)}
# Distinguish paint and lights by value even without bloom on a vanilla client.
colors={
'S':dict(skin='333940',bright='EBEDEC',under='11161D',metal='85929E',glass='101F2A',trim='B8C6CF',glow='F3FBFF',shade='566372',blue='91B3C6'),
'G':dict(skin='164C88',bright='91DAFF',under='091E3D',metal='567C9A',glass='07192B',trim='3784BA',glow='5CF3FF',shade='123465',blue='268FCC')}
W,B,D,M,C,T,L,N,A='bright skin under metal glass trim glow shade blue'.split()
def to_rgb(h):return ':'.join(str(a) for a in bytes.fromhex(h))+':1'
class Ship:
    def __init__(self,side,low=False):
        self.side=side;self.low=low;self.blocks=[]
    def add(self,typ,where,size,color,rot=(0,0,0),label='Shell',solid=False):
        assert min(size)>0
        props={'PrimitiveType':typ,'Color':to_rgb(colors[self.side].get(color,color)),'PrimitiveFlags':3 if solid else 2,'Static':True}
        x,y,z=where;w,d,h=size
        self.blocks.append(dict(Name=label,ObjectId=len(self.blocks)+1,ParentId=0,AnimatorName=None,Position=vec([x,z,y]),Rotation=vec(rot),Scale=vec([w,h/2 if typ==2 else h,d]),BlockType=1,Properties=props))
    def box(self,p,size,c,a=0,name='Panel',solid=False):self.add(3,p,size,c,(0,a,0),name,solid)
    def bulb(self,p,size,c,a=0,name='Fairing'):self.add(0,p,size,c,(0,a,0),name)
    def panel(self,p,size,c,a=0,name='Elliptical plate'):
        self.add(2,p,size,c,(0,a,0),name)
    def disc(self,p,r,h,c,name='Hub'):self.add(2,p,(2*r,2*r,h),c,label=name)
    def beam(self,p,q,w,h,c,name='Spar',oval=False):
        x,y,z=V(q)-p
        a=degrees(atan2(x,y))
        b=-degrees(atan2(z,math.hypot(x,y)))
        self.add(0 if oval else 3,(V(p)+q)*.5,[w,math.hypot(x,y,z),h],c,(b,a,0),name)
    def tip(self,p,q,w,t,h,c,name='Taper'):
        # One primary fairing, or a slim planar blade for the paired booms.
        a=V(p);v=V(q)-a
        if w<.85:
            self.beam(a,q,w*.62,h*.74,c,name)
        else:
            self.beam(a-v*.15,q,w*.705,h*.795,c,name,True)
            if not self.low:
                self.beam(a-v*.19,a+v*.625,w*.92,h*.895,c,name,True)
    def ring(self,p,r,w,h,c,edges=16,start=0,arc=360,gap=0,tilt=0,name='Arc'):
        # Tangents maintain the same thickness across the open ends.
        p=V(p);alpha=radians(arc/edges)
        for j in range(edges):
            a=radians(start)+(j+.5)*alpha
            d=V([cos(a),sin(a)*cos(tilt),sin(a)*sin(tilt)])
            mid=p+r*d
            t=V([-sin(a),cos(a)*cos(tilt),cos(a)*sin(tilt)])*((r+w*.36)*math.tan(alpha/2)*(1-gap))
            self.beam(mid-t,mid+t,w,h,c,name)
    def heart(self,x,y,z,r):
        self.disc((x,y,z),r,.16,D,'Core well')
        if not self.low or self.kind=='frost':self.disc((x,y,z+.102),r*.872,.089,M,'Core rim')
        if not self.low:
            self.disc((x,y,z+.16),r*.741,.045,C,'Core seal')
            self.disc((x,y,z+.191),r*.574,.032,L,'Flux')
        self.disc((x,y,z+.22),r*.393,.085,T if not self.low else L,'Aperture')
    def cab(self,y,z,w,d,h):
        if self.kind=='frost':self.bulb((0,y,z),[w*1.142,d*1.084,h*.95],D,name='Cockpit gasket')
        self.bulb((0,y,z+h*.114),[w,d,h],C,name='Smoked canopy')
        if self.kind=='frost' and not self.low:
            for s in (-1,1):
                self.beam((s*.167*w,y-.415*d,z+.33*h),(s*.403*w,y-.042*d,z+.41*h),.038,.043,M,'Canopy frame',True)
                self.beam((s*.403*w,y-.042*d,z+.41*h),(s*.258*w,y+.344*d,z+.343*h),.034,.042,M,'Canopy frame',True)
    def port(self,x,y,z,r):
        if self.kind!='frost':
            self.add(2,[x,y-.134*r,z],[2*r,2*r,1.122*r],D,(90,0,0),'Iris')
            self.add(2,[x,y+.483*r,z],[1.476*r,1.476*r,.122*r],L,(90,0,0),'Iris')
            if not self.low:self.add(2,[x,y+.558*r,z],[.826*r,.826*r,.067*r],N,(90,0,0),'Iris')
            return
        for y1,scale,dep,c in [(-.36,1.02,1.05,D),(.17,.94,.16,M),(.36,.868,.27,D),(.52,.695,.095,L),(.575,.343,.056,A)]:
            if self.low and c not in (D,L):continue
            if self.low and y1==.36:continue
            if self.low and c==D:y1=0;dep=1.05
            self.add(2,[x,y+y1*r,z],[2*scale*r,2*scale*r,dep*r],c,(90,0,0),'Iris')
    def grille(self,x,y,z,w,d,n=5):
        if self.low:return
        n=min(n,3)
        self.box([x,y,z],[w,d,.048],D,name='Recess')
        for i in range(n):
            self.box([x,y+d*((i+.5)/n-.5),z+.037],[w*.86,d/n*.46,.045],M,name='Rib')
    def fin(self,s,x,y,z,dx,dy,dz,w):
        p=V((x*s,y,z));q=V(((x+dx)*s,y+dy,z+dz))
        self.beam(p,q,w,.135,B,'Fin')
        if not self.low:
            self.beam(p+(q-p)*.74,q+(q-p)*.05,w+.043,.16,W,'Fin cap')
            self.beam(p+V((0,.31,0)),q+V((0,.1,0)),w*.91,.095,D,'Trailing vane')
    def lamps(self,p,color,r,intensity):
        x,y,z=p
        props=dict(Color=to_rgb(color),LightType=2,Range=r,Intensity=intensity,Shadows=False,Static=True)
        self.blocks.append(dict(Name='Fill',ObjectId=len(self.blocks)+1,ParentId=0,AnimatorName=None,Position=vec((x,z,y)),Rotation=vec((0,0,0)),Scale=vec((1,1,1)),BlockType=2,Properties=props))
    def save(self,label,folder=None):
        path=(folder or (root/'Lite'/'ProjectMER'/'Schematics' if self.low else schems))/label
        path.mkdir(exist_ok=True,parents=True)
        (path/(label+'.json')).write_text(json.dumps(dict(RootObjectId=0,Blocks=self.blocks),ensure_ascii=False,indent=2),encoding='utf8')
    def launch(self,kind):
        self.kind=kind
        getattr(self,kind)()
        if not self.low:
            self.lamps((-.22,-.4,3.86),'E4EEFF' if self.side=='S' else 'C0E9FF',8.5,1.32)
    def star(self):
        self.panel((0,-.51,-.115),[1.849,7.016,.545],D)
        self.bulb((0,-1.525,.162),[1.634,7.316,.932],W)
        self.tip((0,-3.11,.144),(0,-6.31,-.089),1.512,.053,.722,B,'Beak')
        self.cab(-1.95,.575,1.111,3.29,1.05)
        self.panel((0,1.69,.231),[1.244,4.33,.855],B)
        if not self.low:
            self.heart(0,.778,.716,.319)
            self.grille(0,1.847,.707,.508,.911)
            self.beam((0,-3.61,.382),(0,-6.01,.012),.288,.096,W,'Bridge',True)
        for s in (-1,1):
            self.beam((s*.77,-1.943,0),(s*5.647,3.593,.019),.53,.216,D)
            self.beam((s*1.22,-.716,.047),(s*5.293,3.375,.062),.685,.178,W)
            self.beam((s*1.096,.264,-.04),(s*4.317,3.147,-.039),1.017,.228,B)
            self.beam((s*1.238,1.322,-.02),(s*4.093,3.139,-.01),1.216,.181,W)
            self.beam((s*1.256,2.452,-.11),(s*3.689,2.833,-.121),1.013,.194,N)
            self.beam((s*4.732,2.538,.067),(s*5.652,3.654,.077),.646,.264,W,'Wingtip')
            self.beam((s*5.407,3.093,.056),(s*5.832,4.388,.127),.319,.184,B)
            self.beam((s*.452,-2.836,.019),(s*2.156,-1.566,.041),.365,.126,W)
            self.beam((s*1.108,2.156,-.025),(s*3.58,4.741,-.052),.881,.217,B)
            self.panel((s*1.179,1.05,-.081),[1.433,5.964,.859],D)
            (self.panel if self.low else self.bulb)((s*1.217,.815,.27),[1.15,5.1,.846],W)
            self.panel((s*1.194,.813,.598),[.456,4.135,.241],B)
            self.port(s*1.165,3.799,.056,.559)
            self.fin(s,1.29,1.628,.487,1.096,2.294,1.886,.636)
            if not self.low:
                self.grille(s*1.683,1.14,.533,.227,.816,4)
                self.beam((s*1.09,.267,.219),(s*3.98,2.603,.203),.181,.05,N)
                self.beam((s*1.86,1.112,.177),(s*4.205,2.919,.134),.053,.038,T)
                self.beam((s*4.858,2.59,.21),(s*5.604,3.514,.208),.057,.033,B)
                self.beam((s*1.804,1.808,.094),(s*3.833,2.951,.084),.22,.058,W)
                self.beam((s*2.799,3.699,.069),(s*3.618,4.608,.074),.509,.076,W)
                self.beam((s*.61,-3.27,.203),(s*.83,-1.661,.371),.054,.065,L)
                self.beam((s*1.221,-.841,.677),(s*1.222,.092,.759),.079,.044,T)
                self.beam((s*1.832,-.12,.053),(s*1.85,2.026,.12),.061,.055,L)
                self.box([s*1.222,3.095,.201],[.81,.487,.554],N)
    def wraith(self):
        self.bulb((0,-.717,-.038),[2.342,6.917,.975],D)
        self.tip((0,-1.731,.093),(0,-5.226,-.09),1.716,.047,.687,B)
        self.cab(-1.569,.488,.967,2.788,.859)
        self.heart(0,.921,.447,.654)
        self.box((0,.921,1.016),(.604,.604,1.034),N,45,'Prism')
        self.disc((0,.921,.992),.454,.093,L)
        self.ring((0,.921,.936),.755,.079,.072,L,6 if self.low else 10,tilt=.71)
        for s in (-1,1):
            self.beam((s*.676,-2.568,0),(s*2.303,-.307,0),.754,.366,W)
            self.beam((s*2.228,-.582,.033),(s*1.344,2.786,.079),.918,.354,B)
            (self.panel if self.low else self.bulb)((s*1.284,.491,.113),[1.351,4.901,1.029],N,s*6)
            self.fin(s,1.23,.36,.309,.854,2.899,1.381,.422)
            self.port(s*1.29,2.277,.055,.408)
            self.tip((s*.419,.693,.04),(s*.32,4.457,.014),.677,.053,.316,M)
            # Floating forward swept blades. Keep a real gap right through the wing.
            self.beam((s*2.261,3.263,.164),(s*4.699,-1.91,.169),.89,.327,D)
            self.beam((s*2.881,1.599,.321),(s*4.747,-1.894,.342),.844,.246,W)
            self.beam((s*3.783,1.128,.177),(s*5.033,-2.783,.201),.372,.216,B)
            self.beam((s*3.008,.736,.492),(s*4.332,-1.374,.49),.142,.082,B)
            self.beam((s*4.501,1.709,.31),(s*5.856,-1.326,.312),.216,.123,W)
            if not self.low:
                self.beam((s*.244,-4.408,.111),(s*.811,-2.433,.214),.054,.054,L)
                self.beam((s*.699,-.751,.465),(s*.702,1.824,.347),.052,.052,L)
                self.beam((s*1.627,1.901,.417),(s*2.526,-.333,.397),.285,.147,W)
                self.beam((s*1.793,1.013,.518),(s*2.326,-.282,.517),.056,.051,L)
                self.beam((s*2.096,3.527,.317),(s*3.423,-.351,.419),.074,.058,L)
                self.beam((s*4.413,1.639,.404),(s*5.779,-1.279,.406),.063,.068,L)
                self.beam((s*.341,4.292,.117),(s*.521,1.753,.238),.07,.048,L)
                self.beam((s*2.778,2.992,.306),(s*3.833,.816,.357),.204,.135,N)
                self.grille(s*1.251,.41,.629,.341,.723,4)
                for j in range(3):self.box((s*(4.401-j*.102),-.194+.233*j,.491),(.167,.073,.064),B,-32*s)

    def aegis(self):
        self.panel((0,-.22,-.211),[3.375,8.018,1.043],B)
        self.bulb((0,-1.096,.258),[2.799,7.069,1.247],W)
        self.panel((0,-3.061,.001),[1.983,3.375,.691],B)
        self.cab(-1.963,.782,1.776,3.023,1.123)
        self.heart(0,1.317,.971,1.147)
        if not self.low:
            self.ring((0,1.317,1.171),.997,.207,.16,W,12,gap=.103)
            self.panel((0,-3.984,.352),[.955,1.31,.25],T)
            self.box([0,-4.421,.156],[.804,.359,.288],M)
            self.box([0,-4.609,.164],[.586,.042,.061],L)
        for s in (-1,1):
            self.box((2.686*s,.497,-.092),(3.593,3.582,.766),D,4*s)
            self.beam((s*.733,-1.449,.121),(s*4.49,-.86,.143),1.369,.761,M)
            self.beam((s*.943,.776,.195),(s*4.383,.733,.186),1.943,.55,B)
            self.box((2.229*s,.727,-.063),(1.482,4.710,1.158),B)
            self.panel((s*2.232,.449,.355),[1.681,5.947,1.147],N)
            (self.panel if self.low else self.bulb)((s*2.252,-.814,.69),[1.256,3.395,.936],W)
            self.fin(s,2.481,1.61,.673,.567,.855,1.197,.664)
            self.port(s,3.384,-.036,.521)
            self.port(s*2.238,2.954,.019,.634)
            n=6 if self.low else 10
            self.ring((0,.351,.018),5.937,.632,.489,B,n,(-60 if s==1 else 120),120,.046,name='Guard')
            for j in (-1,1):
                self.beam((s*4.265,.351+j*1.391,.077),(s*5.636,.351+j*2.082,.094),.285,.281,M)
            if not self.low:
                self.grille(s*2.221,1.41,.946,.727,1.431,6)
                self.beam((s*3.087,-1.347,.551),(s*4.608,-1.058,.568),.734,.238,W)
                self.box([3.86*s,.945,.482],[1.027,1.244,.088],T,4*s)
                for j in range(3):
                    self.box([s*3.827,.637+.281*j,.536],[.561,.11,.05],B,4*s)
                self.beam((s*1.375,-1.502,.773),(s*1.423,.523,.823),.086,.071,L)
                for j in range(5):
                    a=(-60 if s==1 else 120)+j*24+1.85
                    self.ring((0,.351,.311),5.942,.498,.126,W if j%2==0 else N,2,a,20.3,.007)
    def angel(self):
        self.panel((0,-.095,-.223),[3.176,8.529,.762],B)
        self.bulb((0,-.286,.23),[3.016,7.788,1.513],N)
        self.cab(-1.714,.749,1.71,3.411,1.289)
        self.heart(0,1.152,1.0,1.048)
        self.panel((0,2.979,.171),[1.257,3.117,.958],W)
        if not self.low:
            for j in range(6):
                t=j*pi/3
                self.box([.334*cos(t),1.152+.334*sin(t),1.29],[.277,.108,.075],L,-degrees(t))
            self.grille(0,2.793,.635,.529,.697,4)
            self.panel((0,-3.702,.281),[.626,1.259,.371],T)
        for s in (-1,1):
            self.panel((s*1.646,.248,0),[3.466,3.01,.612],D,11*s)
            self.panel((s*1.724,.203,.103),[3.39,2.842,.594],W,11*s)
            (self.panel if self.low else self.bulb)((s*1.639,1.291,.22),[1.249,5.493,1.163],W)
            self.panel((s*1.687,1.257,.616),[.627,3.948,.517],N)
            self.beam((s*1.317,1.383,-.077),(s*2.479,3.657,.134),.496,.253,W)
            self.port(1.497*s,3.184,-.105,.448)
            x,y,z=4.932*s,.198,.711
            self.ring((x,y,z),1.034,.294,.244,N,6 if self.low else 12)
            self.disc((x,y,z),.476,.439,W)
            self.disc((x,y,z+.227),.303,.149,D)
            if not self.low:
                self.box((2.486*s,.01,.375),(.679,.162,.077),D)
                self.box((2.486*s,.01,.373),(.163,.658,.084),D)
                self.beam((s*1.071,-2.467,.572),(s*1.37,-.603,.65),.068,.072,L)
                self.panel((s*1.662,1.404,.827),[.143,2.419,.126],L)
                self.disc((x,y,z-.244),.349,.162,L)
                self.panel((x,y,z+.269),[.426,.426,.277],C)
                for j in range(3):
                    a=120*j+19;t=radians(a+22)
                    self.ring((x,y,z+.178),1.027,.262,.16,W,3,a,53,.011)
                    self.beam((x,y,z),(x+.994*cos(t),y+.994*sin(t),z),.125,.104,M)
                self.beam((x-.382*s,y+.525,z+.224),(x-.13*s,y+1.329,z+.778),.078,.097,W)
                self.panel((x-.131*s,y+1.342,z+.78),[.136,.137,.137],L)
    def frost(self):
        self.bulb((0,-.846,-.066),[2.32,6.958,1.354],D)
        self.bulb((0,-1.253,.209),[2.164,6.896,1.368],B)
        self.cab(-1.704,.688,1.276,3.151,1.088)
        self.port(0,2.606,-.032,.767)
        self.heart(0,.681,.815,.532)
        for s in (-1,1):
            # A continuous nose, with two recessed, swept cheeks. No separate beak.
            self.beam((s*.143,-4.513,.195),(s*1.387,-1.562,.193),.487,.399,N,'Chine',True)
            self.beam((s*.745,-1.427,.058),(s*3.184,-.697,.231),2.272,.57,D,'Wing deck')
            self.beam((s*.616,-2.463,.252),(s*3.258,-1.562,.492),.717,.394,B,'Leading edge')
            self.beam((s*1.229,.121,.338),(s*3.398,-1.123,.451),1.545,.395,B,'Shoulder')
            if not self.low:
                self.beam((s*1.035,-2.291,.513),(s*3.104,-1.604,.702),.153,.067,W,'Leading stripe')
                def chine(t):
                    x=.156+.646*t
                    y=-4.436+1.862*t
                    h=.209+.684*math.sqrt(1-(x/1.082)**2-((y+1.253)/3.448)**2)
                    return s*x,y,h+.007
                for j in range(3):
                    self.beam(chine(j/3),chine((j+1)/3),.081,.054,W,'Chine stripe')
            self.fin(s,1.227,-.273,.677,.662,1.992,1.318,.473)
            self.bulb((s*1.267,.279,.627),[.858,3.614,.617],M)
            # Four planar pinions. Each cap uses the same tangent as its blade.
            for j,(x,y,ex,ey,w) in enumerate(((2.78,-1.623,7.184,.481,1.125),
                        (2.247,-1.037,5.963,2.01,1.041),(1.908,-.319,4.528,3.286,.956),
                        (1.234,.123,2.933,4.152,.883))):
                p=V([s*x,y,.294-j*.061])
                v=V([s*ex,ey,.843-j*.216])-p
                self.beam(p-v*.055,p+v,w,.251,B if j%2==0 else N,'Feather')
                if not self.low or j==0:
                    self.beam(p+v*.839,p+v*1.006,w+.017,.277,W,'Feather tip')
            if not self.low:
                self.beam((s*1.792,.032,.552),(s*3.101,-1.009,.648),.528,.126,N,'Shoulder insert')
                for j in range(3):
                    self.beam((s*(2.13+j*.189),-.501-j*.122,.666+j*.016),(s*(2.237+j*.182),-.197-j*.145,.666+j*.016),.068,.063,W,'Shoulder vent')
                self.port(s*1.134,1.722,.213,.336)
    def silver(self):
        self.panel((0,-.057,.104),[1.466,4.608,.709],D)
        self.tip((0,-.661,.28),(0,-2.797,.117),1.119,.058,.638,B)
        self.cab(-.653,.621,1.049,2.587,.883)
        self.panel((0,1.097,.351),[.834,3.671,.622],A)
        self.ring((0,2.365,.546),1.052,.139,.124,W,6 if self.low else 12,tilt=1.19)
        self.box((0,2.371,.547),(.579,.559,.701),C,45)
        for s in (-1,1):
            self.beam((s*.304,-.837,.076),(s*1.811,-2.124,.032),.504,.22,N)
            self.beam((s*.299,.825,.14),(s*1.784,2.225,.166),.721,.19,B)
            x=1.739*s
            self.panel((x,1.07,-.013),[1.348,7.59,.805],D)
            (self.panel if self.low else self.bulb)((x,1.011,.5),[1.247,7.038,.634],B)
            self.tip((x,-.508,.019),(x,-6.343,-.166),1.063,.046,.748,B)
            self.beam((x,-1.023,.513),(x,-6.23,-.107),.241,.134,W,'Rail',True)
            self.port(s*1.722,4.596,.055,.505)
            self.fin(s,1.737,.873,.429,.982,3.696,1.883,.546)
            self.fin(s,1.693,1.416,-.396,.798,2.698,-1.133,.469)
            self.beam((2.067*s,.197,.028),(3.875*s,4.145,.034),.636,.211,B)
            self.beam((2.153*s,1.179,.037),(3.027*s,3.524,.025),.671,.291,A)
            for j in range(2):
                ax=2.468+j*.516;ay=.458+j*.996
                self.beam((s*ax,ay,.082),(s*(ax+1.484),ay+2.29,.113),.304,.175,W)
            if not self.low:
                self.grille(x,2.192,.684,.643,1.251,7)
                self.beam((x,-2.019,.442),(x,-4.913,.135),.072,.064,L)
                self.beam((s*.367,.768,.274),(s*1.567,1.846,.298),.059,.068,L)
                self.beam((s*2.717,1.475,.166),(s*3.953,4.161,.174),.075,.051,L)
                self.panel((x,.566,.621),[.672,2.815,.364],T)
                for j in range(3):
                    self.box((x,-.65+.19*j,.704+j*.035),(.466,.082,.056),L)
                self.ring((0,2.365,.546),.743,.076,.089,L,7,-4 if s<0 else 176,150,tilt=1.919)


    def bulwark(self):
        self.box((0,.396,-.633),(6.33,5.68,1.195),D)
        self.box((0,.321,.092),(5.99,5.64,.594),B)
        self.panel((0,-1.564,.228),(3.77,4.79,1.054),N)
        self.cab(-2.33,.684,2.742,2.879,1.054)
        self.box((0,-1.066,1.002),(2.637,1.52,.431),B)
        self.heart(0,1.338,.875,1.44)
        if not self.low:
            self.disc((0,1.338,.588),1.64,.632,N)
            self.ring((0,1.338,1.104),1.282,.191,.158,W,6,gap=.06)
            self.grille(0,-1.066,1.241,1.651,.807,3)
            for i in range(6):
                a=radians(60*i+30)
                self.disc((.716*cos(a),1.338+.716*sin(a),1.094),.234,.132,W)
            self.box((0,-3.879,.227),(1.214,.08,.134),L)
        for s in [-1,1]:
            x=3.526*s
            self.box((x,-.128,-.357),(3.208,6.653,1.572),D)
            self.box((x,-2.579,.125),(3.078,2.921,.972),B,7*s)
            self.box((x,-3.526,.549),(2.651,1.051,.261),W,14*s)
            self.box((x,.358,.362),(3.122,3.363,1.162),N)
            self.box((x,2.456,.305),(2.6,1.641,.941),B,-12*s)
            self.box((x,.336,.945),(2.456,3.45,.242),B)
            self.fin(s,4.482,1.27,.89,.124,1.793,1.31,.475)
            for j in range(3):
                y=-1.864+1.254*j
                self.box((5.491*s,y,.076),(2.324,1.034,.693),N,-s*17)
                self.box((6.085*s,y+.18,.429),(.866,.89,.199),W,-s*17)
                if not self.low:
                    self.box((5.404*s,y+.066,.478),(.861,.736,.19),A,-s*17)
            self.port(x,3.245,-.122,.756)
            self.port(s*1.232,3.01,-.194,.555)
            if self.low:continue
            self.box((x,-2.397,.659),(2.713,1.204,.235),A,s*7)
            self.box((x,-2.37,.781),(1.034,.633,.08),N,s*7)
            self.box((x,-3.981,-.133),(.578,.267,.376),D,7*s)
            self.box((x,.47,1.094),(1.382,2.84,.117),T)
            self.grille(x,.678,1.164,.861,1.714,6)
            self.box((s*2.092,.086,1.008),(.088,2.926,.092),L)
            for j in range(4):self.box((s*2.548,-.333+.53*j,1.09),(.348,.292,.161),W)
            self.box((s*4.935,.038,.986),(.233,2.565,.184),A)
            self.beam((s*2.069,-3.591,.554),(s*1.348,-2.324,.408),.293,.27,B)
            self.beam((s*2.547,2.658,.542),(s*1.532,3.42,.369),.828,.611,N)
    def aurora(self):
        n=12 if self.low else 20
        self.ring((0,.525,-.092),3.016,1.364,.74,B,n)
        if self.low:self.ring((0,.525,.195),3.015,.825,.189,W,n,gap=.115)
        else:
            self.ring((0,.525,.223),2.638,.116,.152,L,n,gap=.075)
            for i in range(12):
                a=radians(i*30+15)
                self.box((3.132*cos(a),.525+3.132*sin(a),.327),(.695,1.437,.232),W if i%3==1 else A,-degrees(a))
                self.box((3.132*cos(a),.525+3.132*sin(a),.451),(.096,.886,.04),C,-degrees(a))
            self.ring((0,.525,.287),1.129,.099,.093,W,11,tilt=.311)
            self.ring((0,.525,.281),.755,.174,.129,T,8,tilt=-.51)
            for j in range(6):
                t=radians(60*j)
                self.box((1.583*cos(t),.525+1.583*sin(t),.206),(.121,.121,.212),L,45)
        self.box((0,.525,.281),(.654,.654,1.353),C,45)
        self.box((0,.525,.281),(.936,.936,.499),L,45)
        self.panel((0,-3.465,-.054),(2.49,3.924,.726),D)
        self.bulb((0,-3.401,.217),(2.314,3.945,1.31),B)
        self.cab(-3.404,.725,1.454,2.52,.97)
        self.panel((0,-4.741,.468),(.748,1.007,.236),W)
        self.panel((0,3.919,.132),(2.201,2.356,.84),B)
        if not self.low:self.heart(0,3.939,.712,.61)
        self.port(0,4.822,.08,.514)
        for s in (-1,1):
            self.beam((s*.811,-4.012,.013),(s*2.826,-1.217,-.089),.849,.41,B)
            self.beam((s*3.012,-1.229,-.171),(s*4.678,1.213,.178),1.291,.628,N)
            self.beam((s*4.692,.286,.168),(s*3.79,3.604,-.101),.926,.517,B)
            for j in range(3):
                xx=s*(4.096-j*.137);yy=-.62+j*.79
                self.beam((xx,yy,.024),(xx+s*1.858,yy+1.766,.106),.632,.373,B)
                if not self.low:self.beam((xx+.835*s,yy+.614,.205),(xx+s*1.899,yy+1.797,.153),.306,.128,W)
            if self.low:continue
            self.beam((s*.966,-4.034,.305),(s*1.87,-2.437,.251),.08,.085,L)
            self.beam((s*3.808,-.589,.246),(s*4.459,1.652,.483),.801,.283,A)
            self.beam((s*4.151,-.47,.326),(s*4.773,1.25,.511),.295,.267,W)
            self.fin(s,.663,3.549,.344,.566,1.314,1.166,.292)
            self.port(s*4.085,2.873,-.022,.329)

types=['star','wraith','aegis','angel','frost','silver','bulwark','aurora']
codes=['Sky'+s+'0'+str(i) for s in 'SG' for i in range(1,5)]
def build():
    for low in (False,True):
        for code,kind in zip(codes,types):
            ship=Ship(code[3],low)
            ship.launch(kind)
            ship.save(code)
            print(code, 'Lite' if low else 'Full', len(ship.blocks))
if __name__=='__main__':build()
