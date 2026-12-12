"""Build NightwatchHat.glb using Python 3 and NumPy. No external art assets.

Run python build_hat.py. Profiles use millimetres internally. The exported
origin is the centre of the brim. Coordinates are metres, Y up, Z forward.
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import struct
import zlib

import numpy as np

PI = np.pi
TAU = 2 * PI
sin, cos = np.sin, np.cos
N = 112
THETA = np.linspace(0, TAU, N + 1)
BUCKLE = np.deg2rad(55.)
OUTPUT = Path(__file__).with_name('NightwatchHat.glb')

# Colours are sRGB. Texture modulation is deliberately modest, so a plain
# viewport which does not support detail maps also shows the intended colours.
surfaces = {
    'Midnight felt': ((41, 45, 52), .93, .0, 'felt', .36),
    'Bound brim': ((27, 30, 36), .81, .0, 'felt', .26),
    'Blue charcoal lining': ((29, 36, 44), .82, .0, 'felt', .21),
    'Walnut leather': ((81, 54, 40), .66, .0, 'hide', .41),
    'Skived ends': ((97, 64, 43), .58, .0, 'hide', .34),
    'Inner sweatband': ((43, 32, 29), .68, .0, 'hide', .34),
    'Saddle thread': ((144, 106, 71), .76, .0, None, 0.),
    'Waxed thread': ((63, 69, 77), .78, .0, None, 0.),
    'Aged brass': ((184, 135, 76), .37, .83, 'brass', .14),
    'Burnished edge': ((210, 161, 97), .31, .82, 'brass', .10),
    'Punch recess': ((28, 16, 9), .84, 0., None, 0.),
}


def png(rgb):
    """Encode a calculated surface property field losslessly."""
    def chunk(t, payload):
        return (struct.pack('>I', len(payload)) + t + payload +
                struct.pack('>I', zlib.crc32(t + payload)))
    rgb = np.uint8(np.clip(rgb, 0., 1.) * 255 + .5)
    h, w, _ = rgb.shape
    scanlines = b''.join(b'\0' + row.tobytes() for row in rgb)
    header = struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0)
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header) +
            chunk(b'IDAT', zlib.compress(scanlines, 8)) + chunk(b'IEND', b''))


def unit(a):
    return a / np.maximum(1e-20, np.linalg.norm(a, axis=-1, keepdims=True))


def make_maps(kind):
    """Periodic procedural fields for the nap, grain or tarnish, and their gradients."""
    rng = np.random.default_rng({'felt': 111, 'hide': 223, 'brass': 127}[kind])
    n = 256
    f = np.fft.fftfreq(n)
    def field(sx, sy=None):
        sy = sx if sy is None else sy
        noise = rng.normal(size=(n, n))
        weight = np.exp(-18.*((f * sx)**2 + (f[:, None] * sy)**2))
        x = np.fft.ifft2(np.fft.fft2(noise) * weight).real
        return (x - x.mean()) / x.std()
    cloud = field(12) * .62 + field(3) * .38
    grain = field(.55)
    ones = np.ones_like(cloud)
    if kind == 'felt':
        lint = field(2.7, .32) + field(.48, 1.25) * .45
        height = .26 * grain + .22 * lint + .08 * cloud
        value = .906 + .038 * cloud + .039 * grain + .026 * lint
        albedo = np.stack([value] * 3, -1)
        roughness = .965 - .024 * grain
    elif kind == 'hide':
        creases = np.exp(-np.abs(field(2.2, 1.45)) * 5.)
        pores = np.maximum(-1.15 - grain, 0.)
        height = cloud * .18 + .20 * grain - creases * .57 - .35 * pores
        value = .904 + cloud * .067 + grain * .023 - creases * .103
        albedo = np.stack((value, value * .99, value * .969), -1)
        roughness = .92 - .047 * grain + .07 * creases
    else:
        patina = np.clip(-cloud * .62 - .46, 0, 1)
        height = field(8, .48) * .19 + grain * .09
        v = .949 - .04 * grain
        albedo = np.stack((v - .51 * patina, v - .29 * patina, v - .07 * patina), -1)
        roughness = .852 + .055 * grain + .18 * patina
    nx, ny = [np.roll(height, 1, axis) - np.roll(height, -1, axis) for axis in (1, 0)]
    nm = .5 + .5 * unit(np.stack((nx, ny, ones), -1))
    return {'Colour': png(albedo), 'Normal': png(nm),
            'Surface': png(np.stack((ones, roughness, ones), -1))}


class Model:
    """Store oriented quad strips with independent UV charts and shared normals."""
    def __init__(self):
        self.charts = defaultdict(list)
        self.edges = Counter()
        self.volume = 0.
        self.faces = 0

    def patch(self, key, xyz, uv, reverse=False):
        rows, cols, _ = xyz.shape
        grid = np.arange(rows*cols).reshape(rows, cols)
        a = grid[:-1, :-1].ravel()
        b, c, d = a + cols, a + cols + 1, a + 1
        tri = np.vstack((np.stack((a,b,c),1), np.stack((a,c,d),1)))
        if reverse:
            tri = tri[:, ::-1]
        pos = np.round(xyz.reshape(-1,3), 7)
        uv = uv.reshape(-1,2)
        p, q, r = pos[tri].transpose(1,0,2)
        tri = tri[np.linalg.norm(np.cross(q-p, r-p), axis=1) > 1e-10]
        self.charts[key].append((pos, uv, tri))

    def finish(self, name):
        pieces = self.charts[name]
        counts = [len(p[0]) for p in pieces]
        offsets = np.cumsum([0]+counts[:-1])
        p = np.concatenate([a for a, _, _ in pieces])
        tex = np.concatenate([a for _, a, _ in pieces])
        faces = np.concatenate([i + offset for (_, _, i),offset in zip(pieces,offsets)])
        # Reuse exactly matching chart corners, preserving UV splits and seams.
        _, idx, split = np.unique(np.round(np.column_stack((p,tex)),7),axis=0,
                                  return_index=True, return_inverse=True)
        faces = split.reshape(-1)[faces]
        active, inverse = np.unique(faces,return_inverse=True)
        idx = idx[active]
        faces = inverse.reshape(faces.shape)
        p, tex = p[idx], tex[idx]
        _, normal_idx = np.unique(p, axis=0, return_inverse=True)
        normal_idx = normal_idx.reshape(-1)
        p0, p1, p2 = p[faces].transpose(1,0,2)
        t0, t1, t2 = tex[faces].transpose(1,0,2)
        e1,e2 = p1-p0, p2-p0
        a,b = t1-t0, t2-t0
        area = np.cross(e1,e2)
        norm = unit(area)
        det = a[:,0]*b[:,1]-a[:,1]*b[:,0]
        det = np.where(abs(det)<1.e-13,1.,det)[:,None]
        du = unit((e1*b[:,1,None] - e2*a[:,1,None])/det)
        dv = unit((e2*a[:,0,None] - e1*b[:,0,None])/det)
        normals, tu, tv = np.zeros_like(p), np.zeros_like(p), np.zeros_like(p)
        for i in range(3):
            corner = faces[:,i]
            edge0 = unit(p[faces[:,(i+1)%3]] - p[corner])
            edge1 = unit(p[faces[:,(i+2)%3]] - p[corner])
            weight = np.arccos(np.clip(np.sum(edge0*edge1,axis=1),-1,1))[:,None]
            np.add.at(normals, normal_idx[corner], norm*weight)
            np.add.at(tu, corner, du*weight)
            np.add.at(tv, corner, dv*weight)
        normals = unit(normals[normal_idx])
        tangent = unit(tu - normals * np.sum(tu*normals,axis=1,keepdims=True))
        sign = np.where(np.sum(np.cross(normals,tangent)*tv,axis=1)<0,-1.,1.)
        tangent = np.column_stack((tangent,sign))
        for array in [normals, tangent[:,:3]]:
            assert np.isfinite(array).all() and np.min(np.linalg.norm(array,axis=1)) > .99, name
        assert np.min(np.sum(normals[faces].mean(axis=1)*norm,axis=1)) > .01, name
        self.volume += np.sum(p0 * area)/6.
        self.faces += len(faces)
        keys = [tuple(v) for v in p]
        for a,b,c in faces:
            self.edges.update([(keys[a],keys[b]),(keys[b],keys[c]),(keys[c],keys[a])])
        return p*.001, normals, tex, tangent, faces


def tex_grid(u,v):
    return np.stack(np.meshgrid(u,v),axis=-1)


def smooth(t):
    t = np.clip(t,0,1)
    return t*t*(3-2*t)


def crown_ring(x,z,y):
    t = THETA
    # A hand-blocked ridge has a subtle fore/aft indent, diminishing at the band.
    strength = smooth((y-42)/74) * smooth(x/80)
    pinch = (np.exp(-11*(1-cos(t-.61))) + np.exp(-11*(1-cos(t+.61))))
    warp = strength*(.65*sin(3*t+.29) - 1.7*pinch)
    h = y + strength*(.7*sin(2*t+.6) - 1.6*cos(t) - .6*pinch)
    return np.column_stack(((x+warp)*sin(t),h,(z+warp)*cos(t)))


def brim_ring(x,z,y):
    th = THETA
    t = np.clip((x-126)/106,0,1)
    # Sides curl up. The back, front and temples have different bends.
    edge = (11.4*sin(th)**2 - 1.9*cos(th) + 1.8*sin(2*th-.63) + .60*cos(3*th))
    h = y + edge*t**2.4 - 1.35*sin(PI*t)**2 + .94*sin(th+.27)*sin(PI*t)
    return np.column_stack((x*sin(th),h,z*cos(th)))


def lathe(model, name, rings, nrepeat, planar=False):
    pts=np.array(rings)
    arc = np.linalg.norm(np.diff(pts,axis=0),axis=2).mean(1).cumsum()
    uv = pts[:,:,(0,2)] / 90. if planar else tex_grid(THETA*nrepeat/TAU, np.r_[0,arc]/90.)
    model.patch(name,pts,uv)


def shell(model):
    # One continuous meridian from exterior top centre to interior top centre.
    # A shallow telescope depression softens the crown without thinning its lining.
    outer = [(0,0,113.5),(16,19,113.5),(38,45,113.1),(55,65,112.8),
             (68,81,112.3),(76,90,112.1),(80,95,112.6),(84,100,114.2),
             (88,104,116.7),(92,109,119.1),(96,114,120.5),(100,119,120.8),
             (104,124,120.1),(108,128.5,118.3),(111,132,115.5),
             (113.5,135.4,111.8),(115,137.2,107.6),(116.7,139,101.2),
             (118.2,140.9,90.1),(119.1,142.5,78),(120.5,144.8,65),
             (122.5,147,53),(124.4,149.2,41),(125.1,150.1,34),
             (125.6,150.6,24),(126,151,14),(126.45,151.45,10),
             (127.6,152.45,7.1),(129.5,154,5.2),(132,156,4.2),(137,160,3.65)]
    outside=[crown_ring(*r) for r in outer]
    lathe(model,'Midnight felt',outside[:16],8,True)
    lathe(model,'Midnight felt',outside[15:],9)
    top=[brim_ring(126+106*t,151+75*t,3.55-1.35*t) for t in np.linspace(.16,.95,15)]
    top.append(brim_ring(227.6,222.7,2.17))
    lathe(model,'Midnight felt',[outside[-1]]+top,12,True)
    rim = [(228,223.2,2.58),(228.6,223.8,2.88),(229.5,224.6,2.95),
           (230.4,225.1,2.7),(231.32,225.68,1.93),(231.84,225.94,1.1),
           (232,226,0),(231.84,225.94,-1.11),(231.32,225.68,-1.92),
           (230.43,225.1,-2.55),(229.6,224.6,-2.75),(228.55,223.8,-2.54),
           (227.6,222.7,-2.17)]
    binding=[brim_ring(*r) for r in rim]
    lathe(model,'Bound brim',[top[-1]]+binding,16)
    bottom=[brim_ring(126+106*t,151+75*t,-2.2-.72*(1-t)) for t in np.linspace(.95,.08,16)]
    bottom.extend(brim_ring(*r) for r in [(129,153.9,-3.12),(126,151,-3.25),(124.3,149.65,-3.)])
    lathe(model,'Midnight felt',[binding[-1]]+bottom,15,True)
    interior=[(123.45,149.14,-2.3),(123.16,148.92,-1.1),(123.15,148.95,1.5),
              (123.5,149.1,5),(123.7,149.11,12),(123.25,148.8,21),
              (122.8,148.25,30),(122.35,147.75,35),(121.3,146.53,42),
              (119.8,144.51,52),(118,142.0,65),(116.42,139.9,78),
              (115.5,138,90),(113.9,136.1,101),(112.4,134.6,106.6),
              (110,131.7,111),(106.8,127.4,114.2),(103,122.5,116.1),
              (98.3,116.7,117.1),(94.1,111.5,116.5),(90.5,107.1,114.9),
              (86,102,112.3),(81,96.25,109.8),(76,90,108.8),(68,81,108.7),
              (54,64,109.3),(34,40,109.6),(15,18,109.8),(0,0,109.8)]
    inside=[crown_ring(*r) for r in interior]
    lathe(model,'Blue charcoal lining',[bottom[-1]]+inside[:17],9)
    lathe(model,'Blue charcoal lining',inside[16:],9,True)


def closed_profile(model,name,profile):
    lathe(model,name,[crown_ring(*r) for r in profile+[profile[0]]],9)


def leather(model):
    closed_profile(model,'Walnut leather',[
        (124.88,149.88,34),(125.25,150.25,34.95),(126.0,151.0,35.29),
        (126.8,151.8,35.08),(127.33,152.33,34.31),(127.55,152.55,31.8),
        (127.83,152.83,25),(128.2,153.2,18),(128.57,153.57,10.6),
        (128.52,153.52,9.46),(127.9,152.9,8.89),(126.94,151.94,8.91),
        (126.22,151.22,9.4),(125.65,150.65,19),(125.15,150.15,27)])
    # Thin the rolled lip by a millimetre to clear the cowl at the rear seam.
    closed_profile(model,'Inner sweatband',[
        (121.12,147.14,27.2),(121.55,147.5,28.3),(122.2,148.04,28.65),
        (123.1,148.7,28.22),(123.3,149.0,24),(123.6,149.23,8),
        (123.45,149.16,.1),(123.20,148.93,-.52),(122.84,148.65,-.73),
        (122.45,148.52,-.56),(122.2,148.45,.25),(122.03,148.16,5),
        (121.6,147.8,12),(121.3,147.47,21)])


UP = np.array([0.,1.,0.])


def frame(a):
    t = unit(np.array([128*cos(a),0.,-153*sin(a)]))
    n = np.cross(t,UP)
    return t,n


def cord(model, name, path, axis, w, h, segments=8, closed=False):
    path=np.asarray(path)
    if closed:
        tangent=unit(np.roll(path,-1,axis=0)-np.roll(path,1,axis=0))
    else:
        tangent=unit(np.gradient(path,axis=0))
    side=unit(np.cross(tangent,axis))
    normal=np.cross(side,tangent)
    if closed:
        order=list(range(len(path))) + [0]
        scale=np.ones(len(order))
    else:
        order=[0]+list(range(len(path)))+[-1]
        scale=np.ones(len(order))
        scale[[0,-1]]=0
    center=path[order].copy()
    if not closed:
        center[0]-=.64*min(w,h)*tangent[0]
        center[-1]+=.64*min(w,h)*tangent[-1]
    t=np.linspace(0.,TAU,segments+1)[:,None,None]
    q=center[None,:,:]+scale[None,:,None]*(w*cos(t)*normal[order]+h*sin(t)*side[order])
    tex=tex_grid(np.r_[0,np.linalg.norm(np.diff(center,axis=0),axis=1).cumsum()]/58.,
                 t.ravel()*max(w,h)/58.)
    model.patch(name,q,tex)


def tailoring(model):
    # Saddle stitches follow the taper, with the ends sunk into the hide.
    for height,rx in [(11.78,128.47),(32.28,127.45)]:
        for a in np.arange(146)*TAU/146:
            if abs(a-BUCKLE)<.154: continue
            t,n=frame(a)
            center=[rx*sin(a),height,(rx+25)*cos(a)]+.025*n
            pitch=t+.055*UP
            cord(model,'Saddle thread',[center-pitch*1.85,center+pitch*1.85],n,.31,.30,6)
    for theta in np.arange(188)*TAU/188:
        t=unit(np.array([226*cos(theta),0.,-222*sin(theta)]))
        w=(226.3-126)/106
        h=2.27+(11.4*sin(theta)**2 - 1.9*cos(theta) + 1.8*sin(2*theta-.63)
                + .60*cos(3*theta))*w**2.4 - 1.35*sin(PI*w)**2 + .94*sin(theta+.27)*sin(PI*w)
        center=np.array([226.3*sin(theta),h,221.93*cos(theta)])
        cord(model,'Waxed thread',[center-2.66*t,center+2.66*t],UP,.26,.33,5)


def buckle(model):
    # Strap end wraps along the elliptical band. A keeper holds down the free end.
    t,n=frame(BUCKLE)
    base=np.array([128*sin(BUCKLE),22.02,153*cos(BUCKLE)])
    scale=np.linalg.norm([128*cos(BUCKLE),153*sin(BUCKLE)])
    def along(u,h,d):
        a=BUCKLE+u/scale
        return np.array([(128-.048*h)*sin(a),22.02+h,(153-.048*h)*cos(a)])+d*frame(a)[1]
    profile=[(.2,7.9),(.5,8.4),(1.8,8.4),(2.4,7.85),(2.4,-7.9),
             (1.8,-8.42),(.5,-8.42),(-.32,-7.9),(-.32,7.4),(.2,7.9)]
    stations=[(-29,0),(-28,.95),(-24,1),(-14,1),(-3,1),(8,1),(19,1),
              (30,1),(42,1),(50,1),(55,.91),(58,.65),(60,.23),(60.5,0)]
    tab=np.array([[along(u,h*size,(d-1)*min(size*4,1)+1) for u,size in stations]
                  for d,h in profile])
    model.patch('Skived ends',tab,tex_grid(np.array(stations)[:,0]/80,np.arange(len(profile))*.04))
    a=BUCKLE+33/scale
    _,normal=frame(a)
    cord(model,'Walnut leather',[along(33,h,d) for h,d in
        [(-12.7,-.1),(-11.7,2.25),(-9.,3.3),(0,3.54),(9.1,3.36),(11.5,2.1),(12.6,-.18)]],
        normal,1.21,3.06,10)
    for u in (-8.2, 8.8, 22., 44.2):
        cord(model,'Punch recess',[along(u,0,1.46),along(u,0,2.19)],UP,1.25,1.25,12)
    # Curved corners, substantial section at the hinge, separate worn tongue.
    corners=[]
    for i,(x,y) in enumerate([(13.85,7.03),(-13.85,7.03),(-13.85,-7.03),(13.85,-7.03)]):
        for b in np.linspace(i*PI/2,(i+1)*PI/2,7):
            u=x+3.6*cos(b)
            h=y+3.6*sin(b)
            corners.append(base+t*u+UP*h+n*(3.98-.045*h-u*u*.00185))
    cord(model,'Aged brass',corners,n,1.55,1.72,12,True)
    cord(model,'Burnished edge',[base-17.45*t+UP*y+n*3.35 for y in (-6.8,6.8)],n,1.93,1.93,14)
    cord(model,'Burnished edge',[base+u*t+UP*.03*u+n*d for u,d in
        [(-17.55,4.52),(-15.6,5.24),(-12,5.49),(11.,5.44),(16.8,5.53),(18.4,4.82)]],
         n,.94,1.11,10)
    cord(model,'Aged brass',[along(-23,0,1.65),along(-23,0,2.45)],UP,1.9,1.9,12)


def linear(v):
    v=v/255.
    return v/12.92 if v<.04045 else ((v+.055)/1.055)**2.4


def export(model):
    doc={'asset':{'version':'2.0','generator':'Nightwatch Atelier / build_hat.py'},
         'scenes':[{'name':'Nightwatch hat','nodes':[]}], 'scene':0,
         'accessors':[], 'bufferViews':[], 'textures':[], 'images':[],
         'materials':[], 'meshes':[], 'nodes':[], 'samplers':[{
             'magFilter':9729,'minFilter':9987,'wrapS':10497,'wrapT':10497}]}
    raw=bytearray()
    def add(key,obj):
        doc[key].append(obj)
        return len(doc[key])-1
    def view(blob,target=None):
        raw.extend(bytes(-len(raw)%4))
        obj={'buffer':0,'byteLength':len(blob),'byteOffset':len(raw)}
        if target: obj['target']=target
        raw.extend(blob)
        return add('bufferViews',obj)
    def attr(array,indices=False,bounds=False):
        if indices:
            assert array.max()<65535
            array=array.reshape(-1,1)
        array=np.ascontiguousarray(array,dtype='<u2' if indices else '<f4')
        a={'count':len(array),'type':('','SCALAR','VEC2','VEC3','VEC4')[array.shape[1]],
           'componentType':5123 if indices else 5126,
           'bufferView':view(array.tobytes(),34963 if indices else 34962)}
        if bounds:
            a['min']=array.min(0).tolist()
            a['max']=array.max(0).tolist()
        return add('accessors',a)
    maps={}
    for family in ('felt','hide','brass'):
        maps[family]={}
        for k,data in make_maps(family).items():
            img=add('images',{'name':family+' '+k,'mimeType':'image/png','bufferView':view(data)})
            tex=add('textures',{'source':img,'sampler':0})
            maps[family][k]={'index':tex}
    for name in model.charts:
        xyz,norms,tex,tangents,tri=model.finish(name)
        color,rough,metal,family,strength=surfaces[name]
        pbr={'baseColorFactor':[linear(c) for c in color]+[1.],
             'metallicFactor':metal,'roughnessFactor':rough}
        material={'name':name,'pbrMetallicRoughness':pbr}
        if family:
            pbr.update(baseColorTexture=maps[family]['Colour'],
                       metallicRoughnessTexture=maps[family]['Surface'])
            material['normalTexture']=dict(maps[family]['Normal'],scale=strength)
        attrs={'POSITION':attr(xyz,bounds=True),'NORMAL':attr(norms)}
        if family:
            attrs.update(TEXCOORD_0=attr(tex),TANGENT=attr(tangents))
        prim={'attributes':attrs,'indices':attr(tri,True),'material':add('materials',material)}
        mesh=add('meshes',{'name':name,'primitives':[prim]})
        node=add('nodes',{'name':name,'mesh':mesh})
        doc['scenes'][0]['nodes'].append(node)
        print(name,len(tri),'tris',len(xyz),'vertices')
    bad=[(a,b) for (a,b),n in model.edges.items() if n!=1 or model.edges[b,a]!=n]
    print('Open or duplicated halfedges:',len(bad),'volume cc:',round(model.volume/1000,2))
    assert not bad and model.volume>0, bad[:2]
    raw.extend(bytes(-len(raw)%4))
    doc['buffers']=[{'byteLength':len(raw)}]
    js=json.dumps(doc,separators=(',',':'),allow_nan=False).encode('utf8')
    js+=b' '*(-len(js)%4)
    binary=struct.pack('<4sIII4s',b'glTF',2,28+len(js)+len(raw),len(js),b'JSON')+js
    binary+=struct.pack('<I4s',len(raw),b'BIN\0')+raw
    OUTPUT.write_bytes(binary)
    print(OUTPUT,model.faces,'triangles',len(binary),'bytes')


if __name__=='__main__':
    model=Model()
    shell(model)
    leather(model)
    tailoring(model)
    buckle(model)
    export(model)
