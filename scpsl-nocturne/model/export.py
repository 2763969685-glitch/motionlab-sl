"""Export the native rig to glTF 2.0 for inspection and editing. Requires numpy and scipy."""
from collections import Counter
from functools import lru_cache
from pathlib import Path
import argparse, json, struct, subprocess, os, zlib
import numpy as np
from scipy.ndimage import gaussian_filter
from scipy.spatial.transform import Rotation
root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--diamond',action='store_true',help='Export Vesper from DiamondHousing.cs')
parser.add_argument('output',nargs='?',type=Path,help='Override the output GLB path')
args=parser.parse_args()
model='Vesper' if args.diamond else 'PN-04'
housing=root/'src'/('DiamondHousing.cs' if args.diamond else 'Housing.cs')
if not housing.is_file():parser.error(f'Missing housing source: {housing}')
sdk=Path(os.environ['DOTNET_ROOT']) if os.environ.get('DOTNET_ROOT') else Path(os.environ['LOCALAPPDATA'])/'Microsoft/dotnet'
net=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
source=sdk/'sdk/8.0.428/Roslyn/bincore/csc.dll'
temp=root/'build'
temp.mkdir(exist_ok=True)
exporter=temp/('ExportVesper.exe' if args.diamond else 'Export.exe')
subprocess.run([sdk/'dotnet.exe',source,'/nologo','/nostdlib+','/langversion:latest','/target:exe',
                '/out:'+str(exporter),'/r:'+str(net/'mscorlib.dll'),'/r:'+str(net/'System.dll'),
                root/'model/Export.cs',housing],check=True)
parts=subprocess.check_output([exporter],text=True).splitlines()
doc=dict(asset=dict(version='2.0',generator='Nocturne 1.4 / Housing.Build'),scene=0,scenes=[{'nodes':[0]}],
         extensionsUsed=['KHR_materials_clearcoat','KHR_materials_iridescence'],
         images=[],textures=[],samplers=[dict(magFilter=9729,minFilter=9987,wrapS=10497,wrapT=10497)],
         nodes=[dict(name=model+' / Flip mount',children=[])],meshes=[],accessors=[],bufferViews=[],materials=[])
buf=bytearray()
def buffer_view(raw,target=None):
    while len(buf)%4:buf.append(0)
    view=dict(buffer=0,byteOffset=len(buf),byteLength=len(raw))
    if target:view['target']=target
    doc['bufferViews'].append(view)
    buf.extend(raw)
    return len(doc['bufferViews'])-1

def data(arr,kind,target=None):
    indices=target==34963
    arr=np.asarray(arr,dtype='<u2' if indices else '<f4')
    assert np.isfinite(arr).all()
    i=buffer_view(arr.tobytes(),target)
    doc['accessors'].append(dict(bufferView=i,componentType=5123 if indices else 5126,count=len(arr),type=kind,
        min=np.atleast_1d(arr.min(0)).tolist(),max=np.atleast_1d(arr.max(0)).tolist()))
    return len(doc['accessors'])-1

def texture(name,rgb):
    # Minimal RGB8 PNG, without colour metadata. Both maps contain linear data.
    def block(tag,payload):
        return struct.pack('>I',len(payload))+tag+payload+struct.pack('>I',zlib.crc32(tag+payload))
    h,w,_=rgb.shape
    rows=np.rint(np.clip(rgb,0,1)*255).astype('u1')
    scanlines=b''.join(b'\0'+row.tobytes() for row in rows)
    png=(b'\x89PNG\r\n\x1a\n'+block(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2,0,0,0))+
         block(b'IDAT',zlib.compress(scanlines,9))+block(b'IEND',b''))
    doc['textures'].append(dict(source=len(doc['images']),sampler=0))
    doc['images'].append(dict(name=name,mimeType='image/png',bufferView=buffer_view(png)))
    return len(doc['textures'])-1

def unit(v):
    return v/np.linalg.norm(v,axis=-1,keepdims=True)

@lru_cache(None)
def finish(turned):
    # Periodic height field. The tool marks run along U, around a cylindrical part.
    rng=np.random.Generator(np.random.PCG64(4104+int(turned)))
    def noise(sigma):
        a=gaussian_filter(rng.standard_normal((256,256)),sigma,mode='wrap')
        return (a-a.mean())/a.std()
    name='Turned' if turned else 'Moulded'
    grain=noise((.55,11) if turned else .8)
    relief=grain+.45*noise(1.8)
    du,dv=[np.roll(relief,1,i)-np.roll(relief,-1,i) for i in (1,0)]
    normal=unit(np.stack([du,dv,np.full_like(du,9)],axis=-1))
    rough=.82+.055*grain+.034*noise(5)
    mr=np.ones_like(normal)
    mr[:,:,1]=rough
    return texture(name+' normal',normal*.5+.5),texture(name+' roughness',mr)

TILE=48.0  # millimetres per texture repeat

@lru_cache(None)
def shape(kind,size,textured):
    # Form small edge radii in physical space, then undo the node scale so
    # every editable TRS and the outside dimensions still match Housing.Build.
    scale=np.array(size)*1000
    points=[];normals=[];uvs=[];tangents=[];faces=[]
    def grid(p,n,uv,t,sign):
        rows,cols=p.shape[:2]
        idx=np.arange(rows*cols).reshape(rows,cols)+sum(map(len,points))
        a,b,c,d=idx[:-1,:-1],idx[:-1,1:],idx[1:,1:],idx[1:,:-1]
        faces.append(np.stack([a,b,c,a,c,d],axis=-1).reshape(-1,3))
        points.append(p.reshape(-1,3)/scale)
        normals.append(unit(n.reshape(-1,3)*scale))
        if textured:
            uvs.append(uv.reshape(-1,2))
            tangent=unit(t.reshape(-1,3)/scale)
            tangents.append(np.column_stack([tangent,np.full(len(tangent),sign)]))

    if kind=='Cube':
        half=scale/2
        radius=min(1.2,.19*min(scale))
        core=half-radius
        def cuts(i):
            edge=np.linspace(core[i],half[i],3)
            return np.r_[-edge[::-1],edge]
        for axis in range(3):
            u,v=(axis+1)%3,(axis+2)%3
            for s in (-1,1):
                p=np.empty((6,6,3))
                p[:,:,axis]=half[axis]*s
                p[:,:,u],p[:,:,v]=np.meshgrid(cuts(u),cuts(v))
                nearest=np.clip(p,-core,core)
                n=unit(p-nearest)
                p=nearest+radius*n
                t=np.zeros_like(p)
                t[:,:,u]=1
                t[:,:,axis]=-n[:,:,u]/n[:,:,axis]
                grid(p,n,p[:,:,[u,v]]/TILE,t,s)
    else:
        u=np.linspace(0,1,65)
        def pack(*channels):
            return np.stack(np.broadcast_arrays(*channels),axis=-1)
        c,s=np.cos(2*np.pi*u),np.sin(2*np.pi*u)
        # Integral repeats close the UV seam. Advance V by meridian arc length.
        def wrap(p,diameter):
            path=np.linalg.norm(np.diff(p[:,0],axis=0),axis=1)
            return pack(u*max(1,round(np.pi*diameter/TILE)),np.r_[0,np.cumsum(path)][:,None]/TILE)
        if kind=='Cylinder':
            r,h=scale[0]/2,scale[1]
            bevel=min(1.0,.12*r,.3*h)
            angles=np.linspace(0,np.pi/2,4)
            arc=np.r_[-angles[::-1],angles][:,None]
            nr,ny=np.cos(arc),np.sin(arc)
            radial=r-bevel+bevel*nr
            y=np.copysign(h-bevel,arc)+bevel*ny
            p=pack(c*radial,y,s*radial)
            grid(p,pack(c*nr,ny,s*nr),wrap(p,2*r),pack(-s,0*arc,c),-1)
            for side in (-1,1):
                rho=np.array([0,r-bevel])[:,None]
                cap=pack(c*rho,h*side,s*rho)
                grid(cap,np.broadcast_to([0,side,0],cap.shape),cap[:,:,[0,2]]/TILE,
                     np.broadcast_to([1,0,0],cap.shape),-side)
        else:
            assert kind=='Sphere'
            phi=np.linspace(-np.pi/2,np.pi/2,33)[:,None]
            n=pack(c*np.cos(phi),s*np.cos(phi),np.sin(phi))
            p=n*scale/2
            grid(p,n/scale,wrap(p,scale[0]),pack(-s,0*phi+c,0)*scale,1)

    p,n,f=map(np.concatenate,(points,normals,faces))
    # Skip the collapsed triangles at the poles and disc centres.
    a,b,c=p[f].transpose(1,0,2)
    orient=np.sum(np.cross(b-a,c-a)*n[f[:,0]],axis=1)
    f[orient<0]=f[orient<0,::-1]
    f=f[np.abs(orient)>1e-12]
    assert len(p)<65536
    attrs=dict(POSITION=data(p,'VEC3',34962),NORMAL=data(n,'VEC3',34962))
    if textured:
        attrs.update(TEXCOORD_0=data(np.concatenate(uvs),'VEC2',34962),
                     TANGENT=data(np.concatenate(tangents),'VEC4',34962))
    elif kind=='Sphere':
        # Keep the centre of the optical stack darker than the coated rim,
        # including in viewers without support for the optional thin film.
        rim=1-n[:,2:3]**2
        tint=1-(1-rim)*np.array([.38,.27,.17])
        attrs['COLOR_0']=data(tint,'VEC3',34962)
    return dict(attributes=attrs,indices=data(f.ravel(),'SCALAR',34963))
rubber={0x08090B,0x121517,0x222629,0x0D1012,0x282A29}
alloy={0x383C40,0x66696A,0x65553D,0x998E77,0x4C5358,0xA69371,0x252D32,0x938875,0x474A46}
if args.diamond:
    rubber.update({0x10121A,0x191B24,0x181B22})
    alloy.update({0x444653,0x282C36,0x818494})
    doc['asset']['generator']='Nocturne / Vesper / Housing.Build'
    covers=Counter()
inner,outer=(3,17) if args.diamond else (4,28)
axes={-outer:'Left outer',-inner:'Left inner',inner:'Right inner',outer:'Right outer'}
pods={yaw:[] for yaw in axes}
mats={};meshes={}
def quat(x,y,z):
    q=Rotation.from_euler('zxy',[z,x,y],degrees=True).as_quat()*[-1,-1,1,1]
    return q.tolist()
for i,line in enumerate(parts):
    t,*numbers=line.split(',')
    x,y,z,rx,ry,rz,sx,sy,sz,r,g,b,alpha=map(float,numbers)
    col=(r,g,b)
    hexcol=sum(round(c*255)<<shift for c,shift in zip(col,(16,8,0)))
    indicator=max(col)>1
    if args.diamond:
        # A tilted, square cover keeps its actual bevel radius. The slender
        # reflections on top have a separate glossy finish and no normal map.
        diamond=t=='Cube' and abs(rz%90-45)<.01 and abs(sx-sy)<.001 and sz<.25*sx
        if diamond and alpha<1 and sx>.05:covers[ry]+=1
        indicator=indicator or hexcol==0x77FFDF
        glass=alpha<1 or hexcol in (0xC8C6EF,0xADA7E1,0x8F8BC1,0xA69FDC,0x827BB9,0xA5A1D7,0x6A659E,0x908FC7)
        glint=not indicator and not diamond and sz<=.002 and (glass or min(col)>.74)
    else:
        glass=t=='Sphere' and hexcol not in rubber
        glint=glass and sz<.0015
    # Roughness factors multiply the green channel (mean .82) for textured parts.
    if glint:label,m,rgh,strength='Lens glint',0,.11,0
    elif glass:label,m,rgh,strength='Optical coating',0,.10 if alpha<1 else .17,0
    elif hexcol in rubber:label,m,rgh,strength='Moulded rubber',0,.88,.30
    elif hexcol in alloy:label,m,rgh,strength='Machined alloy',.88,.39,.19
    elif indicator:label,m,rgh,strength='Indicator',0,.21,0
    elif hexcol in (0xEE9040,0xE3D7C0,0xC07A3F,0xC8BFAA):label,m,rgh,strength='Index paint',0,.48,0
    else:label,m,rgh,strength='Composite' if args.diamond else 'Sand composite',0,.68,.48
    film=(375 if abs(ry)==outer else 320) if glass and not glint else None
    key=col,label,alpha,film
    if key not in mats:
        mats[key]=len(mats)
        rgb=np.minimum(col,1)
        lin=np.where(rgb<.04045,rgb/12.92,((rgb+.055)/1.055)**2.4)
        pbr=dict(baseColorFactor=[*lin,alpha],metallicFactor=m,roughnessFactor=rgh)
        matdef=dict(name=label+' %02d'%len(mats),pbrMetallicRoughness=pbr,
            emissiveFactor=(lin*(.14 if glint and max(col)>.58 else .43 if indicator else .0)).tolist())
        if strength:
            normal,mr=finish(hexcol in alloy)
            pbr['metallicRoughnessTexture']=dict(index=mr)
            matdef['normalTexture']=dict(index=normal,scale=strength)
        if alpha<1:matdef['alphaMode']='BLEND'
        if film:
            matdef['extensions']={
                'KHR_materials_clearcoat':dict(clearcoatFactor=.62 if alpha<1 else .26,clearcoatRoughnessFactor=.076),
                'KHR_materials_iridescence':dict(iridescenceFactor=.16,iridescenceIor=1.42,
                    iridescenceThicknessMaximum=film)}
        doc['materials'].append(matdef)
    mat=mats[key]
    size=(sx,sy,sz)
    assert min(size)>0
    # Smooth untextured lenses share a unit sphere.
    dimensions=(1.,1.,1.) if glass and t=='Sphere' else size
    meshkey=(t,mat,dimensions)
    if meshkey not in meshes:
        meshes[meshkey]=len(meshes)
        geometry=shape(t,dimensions,bool(strength))
        doc['meshes'].append(dict(primitives=[dict(**geometry,material=mat)]))
    name=axes.get(ry,'Mount')
    if ry in pods:pods[ry].append((t,(x if ry>0 else -x,y,z,*size)))
    doc['nodes'][0]['children'].append(i+1)
    doc['nodes'].append(dict(name=f'{name} / {t} {i+1:03}',mesh=meshes[meshkey],translation=[x,y,-z],rotation=quat(rx,ry,rz),scale=[sx,sy,sz]))

# The mounts and highlight marks can be asymmetric. Check the four component
# inventories, then check mirrored positions and sizes of each lens barrel.
if args.diamond:
    assert covers==Counter(axes.keys()),f'Missing transparent diamond cover on one or more axes: {covers}'
else:
    assert len(parts)-sum(map(len,pods.values()))>=40
    counts=[Counter(t for t,_ in pod) for pod in pods.values()]
    assert all(c==counts[0] and sum(c.values())>=20 and c['Cylinder']>=8 and c['Sphere']>=3 for c in counts)
    for yaw in (4,28):
        pair=[sorted(dim for t,dim in pods[side] if t=='Cylinder') for side in (-yaw,yaw)]
        np.testing.assert_allclose(*pair,rtol=0,atol=1e-6)
# Rest pose is deployed; preview the same sweep and detent with GLB animation enabled.
def ease(t):
    t=np.clip(t,0,1)
    return t*t*(3-2*t)
times=np.arange(170)/60
xyz=[];rot=[]
for sec in times:
    down=sec<1.72
    travel=np.clip(1-(sec-.31)/.55 if down else (sec-1.72)/.88,0,1)
    release=ease(travel/.245)
    swing=ease((travel-.245)/.61)
    kick=np.sin(np.pi*release);bank=np.sin(np.pi*swing)
    stop=max(0,travel-.855)
    detent=0 if down else 7.5*np.sin(stop*61)*np.exp(-13*stop)
    pitch=3.2*kick-108*swing-detent
    q=quat(pitch,bank*3,bank*4.6-kick*2)
    tuck=ease((swing-.64)/.36)
    pos=Rotation.from_quat(q).apply([0,-.12,-.032])+[.006*kick,.12-.012*kick+.14*tuck,.156-(.124+.093*release-.045*swing)]
    xyz.append(pos.tolist())
    rot.append(q)
inp=data(times,'SCALAR')
doc['animations']=[dict(name='Lower / latch / lift',channels=[dict(sampler=i,target=dict(node=0,path=p)) for i,p in enumerate(('translation','rotation'))],
    samplers=[dict(input=inp,output=data(a,k),interpolation='LINEAR') for a,k in [(xyz,'VEC3'),(rot,'VEC4')]])]
doc['buffers']=[dict(byteLength=len(buf))]
def chunk(k,v,pad):
    v+=pad*((-len(v))%4)
    return struct.pack('<I4s',len(v),k)+v
body=chunk(b'JSON',json.dumps(doc,separators=(',',':')).encode(),b' ')+chunk(b'BIN\x00',buf,b'\x00')
out=args.output or temp/(model+'.glb')
out.write_bytes(struct.pack('<4sII',b'glTF',2,len(body)+12)+body)
print(out,len(parts),'pieces',len(pods[inner]),'per pod',len(mats),'materials',len(doc['images']),'maps',len(times),'keyframes')
