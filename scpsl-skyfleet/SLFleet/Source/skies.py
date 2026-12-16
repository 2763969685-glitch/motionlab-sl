"""Author the two open-air environments and bake in-game rigs from their actual MER files."""
from fleet import root,Ship,codes
import json,math
from math import sin,cos,pi
local=root/'Local'
def sky(night,flight):
    h=Ship('G')
    # Room coordinates are relative to the pilot or the centre of the skywalk.
    r=61 if flight else 96
    y=0 if flight else 7
    def tone(day,storm):return storm if night else day
    zenith=tone('298ECD','06171F')
    upper=tone('38AFEC','0A202C')
    low=tone('80CFF4','16384B')
    fringe=tone('C0E6FF','213954')
    haze=tone('DAF0FF','294459')
    water=tone('78B5E9','12243F')
    h.box((0,0,r+y),(2*r+3,2*r+3,1),zenith)
    h.box((0,0,y-r),(2*r+3,2*r+3,1),water)
    for i in range(4):
        for dz,height,at,col in ((0,1.13,.466,upper),(1,.41,.102,low),(2,.215,.011,tone('9DD6FF','1A3355')),(3,.110,-.033,fringe),(4,.038,-.065,haze),(0,1.08,-.546,water)):
            offset=r-dz-.5
            h.box((sin(i*pi/2)*offset,cos(i*pi/2)*offset,y+at*r),(2*r+1,1,height*r),col,90*i)
    # Warm sun by day and diffused silver moon by night. Behind all flying bodies.
    d=r*.78
    diameter=(8.4 if flight else 12.6)*(.79 if night else 1)
    for i,c in enumerate([tone('FCE9AB','52799B'),tone('FFFCE0','D7ECFF')]):
        h.add(2,(-.461*d,d-i*.24,y+d*.115),(diameter*(1.15-i*.15),diameter*(1.15-i*.15),.18),c,(82,-25,0),'Moon' if night else 'Sun')
    # Group curved billows along the flanks. The central approach stays clear.
    groups=5 if flight else 8
    for j in range(groups):
        t=(j+.5)*2*pi/groups
        x,z=sin(t)*r*.776,cos(t)*r*.776
        a=y-r*(.281+.046*((j*5)%4))
        for k,(shift,w,b,hue) in enumerate([(-.019,.75,.157,0),(.092,.386,.221,1),(-.132,.272,.185,2)]):
            if flight and k==2:continue
            h.bulb((x+cos(t)*r*shift,z-sin(t)*r*shift,a+r*(.057*k)),(r*w,r*(.29-.029*k),r*b),
                (['BAD5F3','E6F3FF','FAFCFF'] if not night else ['172C47','2B425F','354D6D'])[hue],math.degrees(t),'Cloud')
        if not flight:
            h.bulb((x*.68,z*.68,a-r*.18),(r*.695,r*.236,r*.085),tone('D9F0FF','243E5F'),math.degrees(t),'Cirrus')
    if night:
        for j in range(4 if flight else 10):
            h.panel((-r*.68+(j*13)%(r*1.36),r*.671,y+r*(.211+(j*7)%17*.017)),(r*.34,r*.044,1.29),'172D4B',j*7)
    # SL's point lights fall off with distance. The large fills illuminate
    # the sky shell, and a separate nearby light models the pilot's hull.
    h.lamps((-10,4,y+19),tone('EEFFF9','ABE7EF'),r*1.84,tone(770,116) if flight else tone(4.1,1.6))
    h.lamps((15,-12,y-1),tone('CBFAFF','67B9D4'),r*1.68,tone(465,65) if flight else tone(2.5,.74))
    h.lamps((-.461*d,d-6,y+d*.115),tone('FFFADD','C6DFFF'),r*.84,tone(48,17) if flight else tone(4.5,2.7))
    if flight:
        h.lamps((0,-.35,1.1),tone('F0FFF8','C9F5FF'),25,tone(64,29))
    else:
        for x in (-27,-9,9,27):
            for z in (-12,12):
                h.lamps((x-3,z-4,11),tone('FFF9F2','A0C8FF'),18,1.98 if night else 4.55)
                h.lamps((x+4,z+5,7),tone('BDE4FF','609DE7'),15,1.54 if night else 2.72)
    return h

def write_scenes():
    paths=[]
    for flight in [False,True]:
        for night in [False,True]:
            key=('Air' if flight else 'Sky')+('Night' if night else 'Day')
            item=sky(night,flight)
            item.save(key,local/'Scenes')
            paths.append(local/'Scenes'/key/(key+'.json'))
    paths.extend(root/'Lite'/'ProjectMER'/'Schematics'/k/(k+'.json') for k in codes)
    code=['// Generated from ProjectMER JSON. Regenerate with Source/gallery.py.','using UnityEngine;','namespace SkyDuel;','internal static class Patterns {']
    def point(vec):return 'new Vector3('+','.join(str(vec[k])+'f' for k in 'xyz')+')'
    for p in paths:
        items=json.loads(p.read_text())['Blocks']
        code.append(f'internal static void {p.stem}(Kit k) {{')
        for b in items:
            q=b['Properties'];v=point(b['Position']);c=bytes(map(int,q['Color'].split(':')[:3])).hex()
            if b['BlockType']==2:
                assert not q['Shadows']
                code.append(f'k.Lamp({v},"{c}",{q["Range"]}f,{q["Intensity"]}f);')
            else:
                assert q['PrimitiveFlags']==2 and q['Static']
                t={3:'Box',2:'Cylinder',0:'Ball'}[q['PrimitiveType']]
                code.append(f'k.{t}({v},{point(b["Scale"])},"{c}",{point(b["Rotation"])});')
        code.append('}')
    code.append('internal static readonly System.Action<Kit>[] Plane={'+','.join(codes)+'};')
    code.append('internal static readonly int[] Size={'+','.join(str(len(json.loads(p.read_text())['Blocks'])) for p in paths)+'};')
    code.append('}')
    (local/'Flight/Patterns.cs').write_text('\n'.join(code)+'\n',encoding='utf8')
if __name__=='__main__':write_scenes()
