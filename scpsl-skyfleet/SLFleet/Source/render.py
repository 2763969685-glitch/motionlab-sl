"""Offline studio views reconstructed exclusively from ProjectMER JSON. Run in Blender 4.2."""
from pathlib import Path
import bpy,sys,json
from mathutils import Vector as V, Matrix
from math import sin,cos,radians
base=Path(__file__).resolve().parents[1]
sc=bpy.context.scene
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
final='quick' not in args
pcache={}
def paint(rgb):
    if rgb in pcache:return pcache[rgb]
    col=tuple((x/255)**2.2 for x in rgb)+(1,)
    m=bpy.data.materials.new('SL'+str(rgb));m.use_nodes=True
    m.diffuse_color=col
    n=m.node_tree.nodes['Principled BSDF'].inputs
    n['Base Color'].default_value=col
    n['Roughness'].default_value=.32 if max(rgb)>45 else .24
    n['Metallic'].default_value=.24
    if rgb in ((243,251,255),(92,243,255)):
        n['Emission Color'].default_value=col;n['Emission Strength'].default_value=1.4
    pcache[rgb]=m
    return m
floor_mat=paint((66,79,96));floor_mat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.88
world=bpy.data.worlds.new('Hangar ambience');sc.world=world;world.use_nodes=True
bg=world.node_tree.nodes['Background'].inputs
bg['Color'].default_value=(.48,.57,.71,1);bg['Strength'].default_value=.34
sc.render.engine='CYCLES'
prefs=bpy.context.preferences.addons['cycles'].preferences
try:
    prefs.compute_device_type='OPTIX';prefs.get_devices()
    for dev in prefs.devices:dev.use=dev.type=='OPTIX'
    if any(v.use for v in prefs.devices):sc.cycles.device='GPU'
except Exception as e:print(e)
sc.cycles.samples=18 if final else 6
sc.cycles.max_bounces=5
sc.cycles.use_denoising=True;sc.cycles.sample_clamp_indirect=3
sc.render.resolution_x=1440 if final else 740;sc.render.resolution_y=1000 if final else 516
sc.render.resolution_percentage=100
sc.render.image_settings.compression=18
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGB'
sc.view_settings.exposure=-.32
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.use_nodes=True; nt=sc.node_tree;nt.nodes.clear()
inp=nt.nodes.new('CompositorNodeRLayers')
gl=nt.nodes.new('CompositorNodeGlare');gl.glare_type='FOG_GLOW';gl.quality='HIGH';gl.mix=-.59;gl.threshold=1.78;gl.size=7
nt.links.new(inp.outputs[0],gl.inputs[0])
nt.links.new(gl.outputs[0],nt.nodes.new('CompositorNodeComposite').inputs[0])
studio=bpy.data.collections.new('00 • Studio');sc.collection.children.link(studio)
def place(name,data,pos):
    ob=bpy.data.objects.new(name,data);studio.objects.link(ob);ob.location=pos;return ob
def softbox(name,pos,size,lum,color,width=None):
    data=bpy.data.lights.new(name,'AREA')
    data.energy=lum;data.color=color;data.shape='RECTANGLE';data.size=size;data.size_y=width or size
    ob=place(name,data,pos)
    ob.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
softbox('North softbox',(-4,-6,11),7,1480,(1.0,.988,.976),5)
softbox('Blue rim',(-4,7,6),9,1420,(.85,.915,1),1.65)
softbox('Side ribbon',(8,2,4),7,1080,(.89,.93,1),2.4)
softbox('Catchlight',(3,-9,3),4,530,(.81,.89,1),1.5)
softbox('Overhead',(-2,1,12),4,550,(.85,.93,1),9)
floor=bpy.data.meshes.new('Studio floor')
floor.from_pydata([(-120,-120,-2.35),(120,-120,-2.35),(120,120,-2.35),(-120,120,-2.35)],[],[(0,1,2,3)])
floor.materials.append(floor_mat)
ground=place('Soft shadow receiver',floor,(0,0,0))
camera=place('Survey',bpy.data.cameras.new('Product lens'),(0,0,0))
sc.camera=camera
camera.data.type='ORTHO';camera.data.clip_end=400
def frame(objs,i,view):
    az=radians([49,34,30,34][i])
    el=radians([34,39,39,37][i])
    direction=V((sin(az)*cos(el),-cos(az)*cos(el),sin(el)))
    if view=='top': direction=V((0,-.00001,1))
    if view=='rear': direction=V((-.46,.86,.37)).normalized()
    q=(-direction).to_track_quat('-Z','Y')
    camera.rotation_euler=q.to_euler()
    vals=[q.inverted()@(ob.matrix_world@v.co) for ob in objs if ob.type=='MESH' for v in ob.data.vertices]
    lo=V([min(v[j] for v in vals) for j in range(3)])
    hi=V([max(v[j] for v in vals) for j in range(3)])
    center=(lo+hi)*.5
    camera.location=direction*31 + q@center
    camera.data.ortho_scale=max((hi-lo).x,(hi-lo).y*sc.render.resolution_x/sc.render.resolution_y)*1.128

def parse(v):return [v[k] for k in 'xyz']
P=Matrix(((1,0,0),(0,0,1),(0,1,0)))
def create(b):
    p=b['Properties'];t=p['PrimitiveType']
    x,y,z=map(radians,parse(b['Rotation']))
    r=P@Matrix.Rotation(y,3,'Y')@Matrix.Rotation(x,3,'X')@Matrix.Rotation(z,3,'Z')@P
    if t==3:bpy.ops.mesh.primitive_cube_add(size=1)
    elif t==2:bpy.ops.mesh.primitive_cylinder_add(vertices=32,radius=.5,depth=2)
    elif t==0:bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,radius=.5)
    ob=bpy.context.object
    if t==0:bpy.ops.object.shade_smooth()
    if t==2:
        for f in ob.data.polygons:f.use_smooth=len(f.vertices)==4
    ob.name=b['Name']
    ob.location=P@V(parse(b['Position']))
    ob.scale=P@V(parse(b['Scale']))
    ob.rotation_euler=r.to_euler()
    ob.data.materials.append(paint(tuple(map(int,p['Color'].split(':')[:3]))))
    return ob
sc.render.resolution_x=1072 if final else 608
sc.render.resolution_y=764 if final else 430
sc.cycles.samples=12 if final else 4
for lite in (False,True):
    if lite and 'lite' not in args:continue
    folder=(base/'Lite' if lite else base)/'ProjectMER'/'Schematics'
    for path in sorted(folder.glob('Sky*/*.json')):
        name=path.stem
        if 'only' in args and name not in args:continue
        blocks=json.loads(path.read_text())['Blocks']
        objs=[create(b) for b in blocks if b['BlockType']==1]
        bpy.context.view_layer.update()
        for view in (['hero'] if not final or lite else ['hero','top','rear']):
            frame(objs,int(name[-1])-1,view)
            sc.render.filepath=str(base/'Preview'/(name+'_'+('lite' if lite else view)+'.png'))
            bpy.ops.render.render(write_still=True)
        for ob in objs:bpy.data.objects.remove(ob,do_unlink=True)
