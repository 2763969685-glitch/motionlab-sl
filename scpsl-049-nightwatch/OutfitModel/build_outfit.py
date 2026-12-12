"""Build the original Nightwatch garments with NumPy, without any game files.

Run python OutfitModel/build_outfit.py. The GLB is in metres, +Y up, +Z front.
At rest all morph weights are zero. The animation contains a start and stop.
"""
from collections import defaultdict
import json
from pathlib import Path
import struct
import sys
import numpy as np

import accessories
import cape
import coat

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'HatModel'))
from build_hat import make_maps, png, linear, unit

# sRGB tint, roughness, metalness, map set, normal strength
SWATCHES = {
    'coat':         ((69, 69, 67), .92, 0., 'twill', .46),
    'coat_dark':    ((44, 46, 49), .94, 0., 'twill', .46),
    'lapel':        ((81, 83, 84), .83, 0., 'twill', .32),
    'cape':         ((43, 51, 61), .96, 0., 'wool', .48),
    'cape_dark':    ((28, 32, 40), .97, 0., 'wool', .44),
    'cape_light':   ((58, 66, 74), .92, 0., 'wool', .38),
    'lining':       ((99, 39, 42), .72, 0., 'sateen', .24),
    'piping':       ((80, 83, 82), .8, 0., 'sateen', .2),
    'thread':       ((142, 127, 103), .86, 0., None, 0.),
    'brass':        ((198, 150, 87), .46, .76, 'brass', .14),
    'steel':        ((176, 183, 183), .37, .81, None, 0.),
    'leather':      ((86, 57, 42), .7, 0., 'hide', .48),
    'leather_edge': ((116, 80, 53), .62, 0., 'hide', .32),
    'leather_dark': ((47, 32, 26), .78, 0., 'hide', .4),
    'enamel':       ((20, 42, 44), .33, .16, None, 0.),
    'amber':        ((148, 74, 30), .24, .12, None, 0.),
    'green_glass':  ((47, 96, 89), .22, .11, None, 0.),
    'paper':        ((195, 176, 139), .9, 0., 'felt', .14),
    'glow':         ((255, 231, 163), .46, .12, None, 0.),
}


def fabric(kind):
    """A 10 cm repeat of woven cloth with periodic thread and nap relief."""
    rng = np.random.default_rng(dict(twill=47, wool=103, sateen=99)[kind])
    n = 256
    y, x = np.mgrid[:n, :n]/n
    f = np.fft.fftfreq(n)
    def field(w, h):
        spec = np.exp(-((f[None, :]*w)**2 + (f[:, None]*h)**2))
        q = np.fft.ifft2(np.fft.fft2(rng.normal(size=x.shape))*spec).real
        return (q-q.mean())/q.std()
    tau = 2*np.pi
    nap = field(1., 3.7)
    slub = field(3., 22.)
    dye = field(25., 24.)
    grain = field(.42, .58)
    u = x + .0007*slub
    v = y + .0006*field(12., 3.)
    # The twill direction reverses across a 12.5 mm herringbone stripe.
    course = np.abs((u*4)%1.-.5)/4 if kind == 'twill' else u
    over = np.sin(tau*(24*course+24*v)+.08*grain)
    warp = np.cos(tau*u*72)
    weft = np.cos(tau*v*72)
    stitch = .5*(warp+weft)+.5*over*(warp-weft)
    weight = dict(wool=.45, twill=1., sateen=.69)[kind]
    relief = weight*(.22*stitch + .125*over) + .072*slub + .086*grain + .11*nap
    tone = .888+.033*dye+.017*slub+.028*nap+.042*grain+weight*(.048*stitch+.037*over)
    colour = np.stack((tone+.007*dye, tone, tone-.009*dye), -1)
    nx, ny = [np.roll(relief,1,k)-np.roll(relief,-1,k) for k in (1,0)]
    one = np.ones_like(nx)
    normal = .5+.5*unit(np.stack((nx, ny, one), -1))
    rough = .955-.028*nap-.034*over-.018*grain
    return dict(Colour=png(colour), Normal=png(normal), Surface=png(np.stack((one,rough,one),-1)))


def basis(p, uv, faces):
    """Angle-weighted normals and UV frame. Preserve disconnected hard edges."""
    tri = p[faces]
    ab = tri[:, 1] - tri[:, 0]
    ac = tri[:, 2] - tri[:, 0]
    d1 = uv[faces[:,1]] - uv[faces[:,0]]
    d2 = uv[faces[:,2]] - uv[faces[:,0]]
    det = d1[:,0]*d2[:,1] - d2[:,0]*d1[:,1]
    s = np.where(det<0,-1.,1.)[:,None]
    normal = unit(np.cross(ab,ac))
    u = unit((ab*d2[:,1:]-ac*d1[:,1:])*s)
    v = unit((ac*d1[:,:1]-ab*d2[:,:1])*s)
    nsum, usum, vsum = [np.zeros_like(p) for _ in range(3)]
    for k in range(3):
        edge = unit(tri[:,(k+1)%3]-tri[:,k])
        other = unit(tri[:,(k+2)%3]-tri[:,k])
        angle = np.arccos(np.clip(np.sum(edge*other,axis=-1),-1.,1.))[:,None]
        for dest, src in ((nsum,normal),(usum,u),(vsum,v)):
            np.add.at(dest,faces[:,k],src*angle)
    n = unit(nsum)
    t = unit(usum-n*np.sum(usum*n,axis=1,keepdims=True))
    weak = np.linalg.norm(t,axis=1)<.9
    axis = np.eye(3)[np.argmin(np.abs(n[weak]),axis=1)]
    t[weak] = unit(np.cross(n[weak],axis))
    w = np.sum(np.cross(n,t)*vsum,axis=1)
    assert np.allclose(np.linalg.norm(n,axis=1),1.)
    return n, np.column_stack((t,np.where(w<0,-1.,1.)))


def gait():
    """Circular four-pose blend with smooth take-up and a trailing return."""
    t = np.arange(181)/30
    smooth = lambda x: np.clip(x,0.,1.)**2*(3-2*np.clip(x,0.,1.))
    speed = smooth((t-2.25)/.45)
    gain = smooth((t-.5)/.69)*(.69+.31*speed)*(1.-smooth((t-4.45)/.94))
    phase = np.cumsum((.87+.53*speed)*(1.-smooth((t-4.45)/.52))*4./30)
    a = np.floor(phase).astype(int)
    blend = smooth(phase-a)
    w = np.zeros((len(t),4))
    w[np.arange(len(t)),a%4] = gain*(1-blend)
    w[np.arange(len(t)),(a+1)%4] = gain*blend
    assert (w>=0).all() and (w.sum(1)<=1.00001).all() and not w[[0,-1]].any()
    return t,w


def export():
    doc = dict(asset=dict(version='2.0',generator='Nightwatch tailoring 1.12.1'),
               scene=0, scenes=[dict(name='Nightwatch',nodes=[])],
               nodes=[], meshes=[], materials=[], textures=[], images=[],
               buffers=[], bufferViews=[], accessors=[])
    buf = bytearray()
    def append(kind, data):
        doc[kind].append(data)
        return len(doc[kind])-1
    def view(data, target=None):
        buf.extend(b'\0'*(-len(buf)%4))
        v = dict(buffer=0,byteOffset=len(buf),byteLength=len(data))
        if target:
            v['target'] = target
        buf.extend(data)
        return append('bufferViews',v)
    def acc(a, dims, target=34962, bounds=False):
        a = np.asarray(a)
        if target==34963:
            component = 5123 if a.max()<65536 else 5125
            a = a.astype('<u2' if component==5123 else '<u4')
        else:
            component = 5126
            a = a.astype('<f4')
        a = a.reshape(-1,dims)
        assert np.isfinite(a).all()
        spec = dict(bufferView=view(a.tobytes(),target),componentType=component,
                    count=len(a),type='SCALAR' if dims==1 else 'VEC'+str(dims))
        if bounds:
            spec.update(min=a.min(0).tolist(),max=a.max(0).tolist())
        return append('accessors',spec)

    textures, materials = {}, {}
    for key,(colour,rough,metal,kind,strength) in SWATCHES.items():
        mr = dict(baseColorFactor=[*(linear(ch) for ch in colour),1.],
                  roughnessFactor=rough,metallicFactor=metal)
        spec = dict(name=key,pbrMetallicRoughness=mr)
        if kind:
            if kind not in textures:
                maps = fabric(kind) if kind in ('wool','twill','sateen') else make_maps(kind)
                pack = {}
                for channel, content in maps.items():
                    name = kind + ' ' + channel
                    source = append('images',dict(name=name,mimeType='image/png',bufferView=view(content)))
                    pack[channel] = append('textures',dict(name=name,source=source))
                textures[kind] = pack
            pack = textures[kind]
            mr.update(baseColorTexture=dict(index=pack['Colour']),metallicRoughnessTexture=dict(index=pack['Surface']))
            spec.update(normalTexture=dict(index=pack['Normal'],scale=strength))
        if key=='glow':
            spec['emissiveFactor'] = [1.,.78,.39]
        materials[key] = append('materials',spec)

    time, weights = gait()
    animation = dict(name='Walk and settle',
                     samplers=[dict(input=acc(time,1,None,True),output=acc(weights,1,None),interpolation='LINEAR')],
                     channels=[])
    count = 0
    for label, module in [('Overcoat',coat),('Cape',cape),('Accessories',accessories)]:
        batches = defaultdict(list)
        def add(name, mat, p, f, uv, poses=None):
            batches[mat,poses is not None].append((name,p,f,uv,poses))
        module.build(add)
        for (material,moving), batches_in_mat in batches.items():
            names, pts, tri, uvs, poses = zip(*batches_in_mat)
            offsets = np.cumsum([0]+[len(p) for p in pts])
            f = np.vstack([np.asarray(t,dtype=int)+off for t,off in zip(tri,offsets)])
            p, uv = np.vstack(pts).astype(float), np.vstack(uvs).astype(float)
            assert f.min()>=0 and f.max()<len(p) and uv.shape==(len(p),2)
            n, tangent = basis(p,uv,f)
            textured = bool(SWATCHES[material][3])
            attrs = dict(POSITION=acc(p,3,bounds=True), NORMAL=acc(n,3))
            if textured:
                attrs.update(TEXCOORD_0=acc(uv,2), TANGENT=acc(tangent,4))
            prim = dict(attributes=attrs,indices=acc(f,1,34963),material=materials[material])
            name = label + ' / ' + material + (' drape' if moving else '')
            mesh = dict(name=name,primitives=[prim],extras=dict(parts=list(names)))
            if moving:
                snapshots = np.concatenate(poses,axis=1)
                assert snapshots.shape==(4,len(p),3)
                prim['targets'] = []
                for q in snapshots:
                    nn,tt = basis(q,uv,f)
                    target = dict(POSITION=acc(q-p,3,bounds=True), NORMAL=acc(nn-n,3))
                    if textured:
                        target['TANGENT'] = acc(tt[:,:3]-tangent[:,:3],3)
                    prim['targets'].append(target)
                mesh['weights'] = [0.]*4
                mesh['extras']['targetNames'] = ['Left lift','Left follow','Right lift','Right follow']
            node = append('nodes',dict(name=name,mesh=append('meshes',mesh)))
            doc['scenes'][0]['nodes'].append(node)
            if moving:
                animation['channels'].append(dict(sampler=0,target=dict(node=node,path='weights')))
            count += len(f)
    assert animation['channels']
    doc['animations'] = [animation]
    buf.extend(b'\0'*(-len(buf)%4))
    doc['buffers'] = [dict(byteLength=len(buf))]
    header = json.dumps(doc,separators=(',',':'),allow_nan=False).encode('utf-8')
    header += b' '*(-len(header)%4)
    data = struct.pack('<4sIII4s',b'glTF',2,28+len(header)+len(buf),len(header),b'JSON')
    data += header+struct.pack('<I4s',len(buf),b'BIN\0')+buf
    output = HERE/'NightwatchOutfit.glb'
    output.write_bytes(data)
    print(output.name, len(data),'bytes,',count,'triangles,',len(animation['channels']),'animated meshes')


if __name__ == '__main__':
    export()
