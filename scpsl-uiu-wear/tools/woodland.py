"""UIU / MOOT wearable geometry, millimetres, Unity +Z forward, Y up.
Run only when regenerating the editable JSON designs. Keep the 13 FPC sockets fixed.
"""
import json
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "models"
KITS = ("Lead", "Senior", "Occult", "Agent")
GUM, BLACK, METAL, EDGE = "#131814", "#090F11", "#414945", "#777D68"
PLATE, FABRIC, STRAP, TRIM = "#323D2B", "#505B3F", "#20291F", "#817C55"
SAGE, SAND, BARK, MOSS = "#64714A", "#9C8F63", "#594634", "#2C3925"
GOLD, LENS = "#FFCD38", "#0C2229"


def joints():
    data = []

    def socket(name, parent, *xyz):
        data.append(dict(name=name, parent=parent, pos=list(xyz)))

    socket("pelvis", None, 0, 997, 0)
    socket("chest", "pelvis", 0, 320, 0)
    socket("head", "chest", 0, 359, 10)
    for s in (-1, 1):
        socket(f"arm{s}", "chest", 223*s, 179, 0)
        socket(f"wrist{s}", f"arm{s}", 0, -287, 0)
        socket(f"thigh{s}", "pelvis", 90*s, 0, 0)
        socket(f"shin{s}", f"thigh{s}", 0, -443, 0)
        socket(f"boot{s}", f"shin{s}", 0, -443, 0)
    return data


def design(kit):
    parts = []
    shell = (SAGE, "#74714A", "#727957", "#5A684B")[kit-1]
    optic = ("#FFCF59", "#A2E8E4", "#D0F3F9", "#FF9D4A")[kit-1]
    a, b, c = ((SAND, BARK, MOSS), (BARK, MOSS, SAND), (MOSS, SAND, BARK),
               (BARK, SAND, MOSS))[kit-1]

    def shape(kind):
        def put(color, x,y,z, w,h,d, rx=0,ry=0,rz=0, t=3):
            parts.append(dict(bone=bone, type=kind, pos=[x,y,z], size=[w,h,d],
                              rot=[rx,ry,rz], color=color, tier=t))
        return put
    box, egg, tube = map(shape, ("box", "sphere", "cylinder"))

    def patch(y, z, side):
        # One mesh per stroke. No font atlas or TextToy dependency.
        box(GUM,0,y,z,210,81,12,t=2)
        for x,dy,w,h in ((-82,3,14,57),(-44,3,14,57),(-63,-25,52,14),
                         (0,0,18,64),(44,3,14,57),(82,3,14,57),(63,-25,52,14)):
            box(GOLD,x,y+dy,z+side*8,w,h,5,t=2 if side==1 else 3)

    bone = "pelvis"
    egg(FABRIC,0,1,-3,347,202,253,t=1)
    tube(STRAP,0,30,0,374,61,291,t=2)
    box(METAL,0,31,146,86,42,21)
    box(BLACK,0,31,159,61,23,8)
    for s in (-1,1):
        box(MOSS,s*153,18,-56,73,105,131,0,-20*s,4*s)
        box(GUM,s*158,44,-61,80,29,136,0,-20*s,4*s)

    bone = "chest"
    egg(FABRIC,0,51,-9,428,397,271,t=1)
    tube(MOSS,0,-108,0,342,337,262,t=1)
    tube(BLACK,0,216,-6,190,139,175,t=1)
    tube(FABRIC,0,226,-6,222,47,194,t=2)
    box(PLATE,0,19,96,307,314,93,t=2)
    box(MOSS,0,73,137,263,173,29,t=2)
    patch(110,159,1)
    for j in range(3):
        box(STRAP,0,43-28*j,155,288,15,12)
    for s in (-1,1):
        box(STRAP,s*131,134,79,62,223,90,16,s*18,-s*12,t=2)
        box(shell,s*142,174,73,60,98,98,15,s*17,-s*12)
        box(METAL,s*143,76,135,44,24,21,0,0,-s*10)
        box(MOSS,s*166,-77,-8,49,143,182,0,s*7,0)
        for y in (-54,-91):
            box(STRAP,s*192,y,0,8,17,152,0,s*7)
    for k in (-1,0,1):
        x=k*83
        box(BLACK,x,-59,167,68,133,52)
        box((MOSS,FABRIC,PLATE)[k+1],x,-91,164,78,115,72,t=2)
        box(STRAP,x,-69,201,74,22,10)
        box(TRIM,x,-52,207,11,34,7)
    # Webbing, comms and a separate back panel visible during turns.
    box(STRAP,0,14,-121,319,321,94,t=2)
    box(PLATE,0,-26,-162,272,200,91,t=2)
    patch(113,-172,-1)
    for y in (38,-9,-56,-103):
        box(GUM,0,y,-208,247,20,11)
    for s in (-1,1):
        box(FABRIC,s*80,-30,-213,22,183,9)
    box(GUM,-172,45,-115,63,144,74)
    tube(BLACK,-172,190,-130,10,186,10,-6)
    box(METAL,-171,79,-154,44,24,7)

    bone = "head"
    egg(GUM,0,-11,-5,215,248,218,t=1)
    egg(shell,0,56,-13,268,206,283,t=1)
    box(BLACK,0,15,102,204,89,60,-7,t=1)
    egg(a,-24,66,1,230,179,252,2,12,-8)
    egg(c,20,58,-34,237,182,253,-6,-11,5)
    box(STRAP,0,68,110,214,31,69,-8,t=2)
    box(METAL,0,84,126,69,55,39,-18)
    box(GUM,0,87,149,48,38,13,-18)
    for s in (-1,1):
        box(LENS if kit!=4 else "#452917",s*50,12,131,102,59,20,-6,s*10,0,t=2)
        box(STRAP,s*110,68,57,32,49,128,-4,s*11,-18*s)
        box(BLACK,s*122,21,-9,29,142,115,7)
        tube(FABRIC,s*137,4,-9,112,26,107,0,0,90,t=2)
        tube(GUM,s*153,4,-9,82,11,78,0,0,90)
        tube(METAL,s*160,4,-9,51,6,48,0,0,90)
        box(PLATE,s*79,-57,63,54,79,67,-12,s*30,-s*18)
        tube(STRAP,s*63,-62,103,64,68,64,104,s*34,0,t=2)
        tube(EDGE,s*84,-71,132,64,8,64,104,s*34)
        tube(BLACK,s*88,-72,137,51,6,51,104,s*34)
        for k in (-1,0,1):
            box(METAL,s*91+k*10,-72,141-s*k*7,4,32-6*abs(k),4,14,34*s)
    egg(PLATE,0,-60,107,116,115,101,-9,t=2)
    box(GUM,0,-57,152,54,71,25,-14,t=2)
    for y in (-78,-63,-48,-33):
        box(EDGE,0,y,166+(y+57)*.24,44,5,6,-14)
    box(STRAP,0,47,-132,133,61,33,7)
    box(BLACK,0,41,-151,84,31,14,7)
    # Six detail pieces per role, with distinct night optics and visor signatures.
    for s in (-1,1):
        box(optic,s*49,14,144,75,6,4,-6,s*10,(14 if kit==3 else -4)*s)
        if kit==1 or (kit==2 and s==-1):
            x=33*s if kit==1 else 0
            tube(BLACK,x,116,164,55,119,55,44)
            tube("#43777C",x,160,207,40,7,40,44)
        elif kit==3:
            box(optic,s*49,1,143,75,6,4,-6,s*10,-14*s)
            box(TRIM,s*97,53,101,12,39,39,-18,21*s)
        else:
            box(PLATE,s*75,101,-55,31,31,115,16,0,-12*s)
            box(TRIM,s*75,119,-49,13,4,75,16,0,-12*s)

    for s in (-1,1):
        bone=f"arm{s}"
        tube(FABRIC,0,-125,0,125,256,140,t=1)
        egg(shell,0,-9,-3,160,172,183,t=2)
        egg(STRAP,0,-271,0,112,114,113,t=2)
        box(shell,s*40,5,1,69,99,155,0,0,-18*s)
        box(STRAP,s*74,-23,0,17,97,116,0,0,-9*s)
        box(TRIM,s*85,-23,0,7,56,56,45,0,-9*s)
        box(PLATE,s*89,-23,0,5,39,39,45,0,-9*s)
        box(GOLD,s*92,-15,0,4,45,8,0,0,-9*s)
        egg(a if s<0 else b,6*s,-134,13,114,181,126,2,4*s,19*s,t=2)
        egg(c,4*s,-177,-14,117,160,124,-3,5*s,-18*s)
        tube(MOSS,0,-223,0,133,41,151)
        box(GUM,s*7,-267,-46,94,87,43,21)
        bone=f"wrist{s}"
        tube(FABRIC,0,-117,0,104,224,110,t=1)
        egg(b if s<0 else a,-4*s,-93,10,98,147,102,3,2,-19*s)
        box(PLATE,s*38,-111,-9,47,135,103,0,0,6*s,t=2)
        tube(STRAP,0,-204,0,114,40,118)
        box(METAL,s*55,-203,1,19,49,57)
        box(BLACK,s*66,-203,1,7,34,41)
        egg(GUM,0,-277,4,83,125,98,4,t=1)
        box(PLATE,s*32,-273,4,23,66,79,0,0,-6*s,t=2)
        for k in range(4):
            box(BLACK,6*s,-317+abs(k-2)*4,35-k*22,58,44,19,6,0,-17*s)
        egg(STRAP,-s*29,-277,39,41,70,45,18,0,-22*s)
        bone=f"thigh{s}"
        tube(FABRIC,0,-185,0,160,402,181,t=1)
        egg(FABRIC,0,-38,-6,181,227,208)
        egg(b if s<0 else c,2*s,-151,17,149,209,160,3,-2,19*s,t=2)
        egg(a,9*s,-261,19,148,189,161,5,-6*s,-18*s)
        egg(c,4*s,-187,-15,156,240,168,3,3*s,-15*s)
        box(PLATE,s*77,-188,2,58,150,135,8,0,0,t=2)
        box(MOSS,s*92,-139,11,42,58,137,7)
        box(STRAP,s*115,-165,8,8,60,31,8)
        tube(STRAP,0,-337,0,166,35,187)
        egg(GUM,0,-435,0,138,163,149,t=2)
        bone=f"shin{s}"
        tube(FABRIC,0,-181,-7,130,355,147,t=1)
        egg(MOSS,4*s,-141,-17,130,218,141,3,0,9*s)
        box(STRAP,0,-7,62,124,140,64,7,t=2)
        box(shell,0,6,88,99,89,40,10,t=2)
        box(PLATE,0,-47,91,93,38,31,-22)
        for j in (-1,1):
            box(GUM,0,8+13*j,109-2*j,69,6,6,10)
        egg(b,-6*s,-211,9,121,195,132,4,4,17*s)
        tube(GUM,0,-369,0,129,157,141,t=2)
        tube(STRAP,0,-324,0,144,32,157)
        bone=f"boot{s}"
        box(GUM,0,-56,41,127,94,235,t=1)
        box(BLACK,0,-98,48,131,26,252,t=2)
        box(STRAP,0,-35,113,122,59,102,13)
        box(GUM,0,-6,68,106,90,101,29)
        for k in range(3):
            box(METAL,0,35-18*k,106+10*k,76,6,7,29)
    return dict(name=f"UIU-0{kit}-{KITS[kit-1]}", joints=joints(), parts=parts)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for k in range(1,5):
        model=design(k)
        text=json.dumps(model, separators=(",",":")).replace("},{","},\n{")
        (OUT/(model["name"]+".json")).write_text(text+"\n", encoding="utf-8")
