"""Offscreen GL 3.3 cinematic player. Run render.py stills for dailies, render.py film for MP4."""
from flight import *
import moderngl as gl
from PIL import Image, ImageDraw, ImageFont
import subprocess, sys, os, time
vert="""#version 330
uniform mat4 tf[16];
uniform vec2 zoom,jitter;
in vec3 pos,norm,xyz,local,dimension,base,attr;
out vec3 eye,face,world,cell,part,side;
flat out vec3 color;
flat out int tag,shape;
void main(){
    mat4 rig=tf[int(attr.x)];
    cell=xyz; side=local; part=dimension;
    world=pos;
    eye=(rig*vec4(pos,1)).xyz;
    face=mat3(rig)*norm;
    color=base; tag=int(attr.y); shape=int(attr.z);
    gl_Position=vec4(eye.xy*zoom+jitter*eye.z,1.00035006*eye.z-.07001225,eye.z);
}"""
fsvert="""#version 330
out vec2 uv;
void main(){
    uv=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    gl_Position=vec4(uv*2.-1.,0.,1.);
}"""
def geo(shape):
    data=[]
    def quad(p):
        for i in (0,1,2,2,3,0):data.append(p[i])
    if shape==0:
        for i in range(3):
            for s in (-1,1):
                quad([(np.roll([s,a,b],i)*.5,np.roll([s,0,0],i)) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]])
    elif shape==1:
        def sph(x,y):
            a=x*pi/64;b=(y/64-.5)*pi
            v=V(cos(a)*cos(b),sin(b),sin(a)*cos(b))
            return (v*.5,v)
        for i in range(128):
            for j in range(64):quad([sph(i,j),sph(i+1,j),sph(i+1,j+1),sph(i,j+1)])
    else:
        def cyl(i,h=1):
            x=cos(i*pi/24);z=sin(i*pi/24)
            return (V(x,h,z)*.5,V(x,0,z))
        for i in range(48):
            quad([cyl(i),cyl(i,-1),cyl(i+1,-1),cyl(i+1)])
            for s in (-1,1):
                normal=V(0,s,0)
                data.extend([(normal*.5,normal),(cyl(i,s)[0],normal),(cyl(i+1,s)[0],normal)])
    return np.asarray(data)
def geometry():
    cache=[geo(i) for i in range(3)]
    records=[]
    for i,g in enumerate(groups.values()):
        for kind,tag,c,p,s,q in g.parts:
            if kind==3:continue
            src=cache[kind]
            r=Rotation.from_quat(q)
            v=src[:,0]
            normal=src[:,1]
            rgb=np.array([c>>16,(c>>8)&255,c&255])/255.
            records.append(np.column_stack((r.apply(v*s)+p,r.apply(normal/s),v,normal,
                np.tile([*s,*rgb,i,tag,kind],(len(src),1)))))
    return np.concatenate(records).astype('f4').tobytes()
def fonts(role):
    if role=='cn':return os.environ.get('DAYBREAK_CJK','C:/Windows/Fonts/msyhbd.ttc')
    return os.environ.get('DAYBREAK_LATIN','C:/Windows/Fonts/consolab.ttf')
def overlay(which):
    img=Image.new('RGBA',(1920,816))
    draw=ImageDraw.Draw(img)
    def text(x,y,s,h,col,spacing=0,role='en',center=False,stroke='#071520B0',sw=2):
        ft=ImageFont.truetype(fonts(role),h)
        if center:x-=(sum(ft.getlength(a) for a in s)+spacing*(len(s)-1))*.5
        for a in s:
            draw.text((x+2,y+3),a,font=ft,fill='#050E17C8',anchor='lm',stroke_width=sw,stroke_fill=stroke)
            draw.text((x,y),a,font=ft,fill=col,anchor='lm')
            x+=ft.getlength(a)+spacing
    if which in [1,2,3]:
        label,sub=[('七号发射舱','01    /    LAUNCH LOCK'),('轮回轨道站','02    /    ORBITAL  07'),('地表接驳区','03    /    SURFACE BAY')][which-1]
        for j in range(3):
            x=103+j*13
            draw.polygon([(x,650),(x+6,650),(x+15,631),(x+9,631)],fill='#FFAD59')
        text(155,641,sub,21,'#D6F4FA',2,sw=2)
        text(102,692,label,42,'#FFFFFF',6,'cn',sw=3)
    if which==4:
        draw.rectangle([710,432,1210,434],fill='#FFBE73CC')
        text(960,356,'破晓航线',108,'#F9F6EE',30,'cn',True,stroke='#0A1624E0',sw=4)
        text(960,474,'DAYBREAK    /    07',29,'#FFE4B8',8,center=True,stroke='#0A1624E0',sw=3)
    return img.tobytes()
class Player:
    def __init__(self,w,h):
        self.w,self.h=w,h
        ctx=self.ctx=gl.create_standalone_context(require=330)
        print(ctx.info['GL_RENDERER'],flush=True)
        prog=self.scene=ctx.program(vertex_shader=vert,fragment_shader=(ROOT/'scene.frag').read_text())
        self.models=ctx.vertex_array(prog,[(ctx.buffer(geometry()),'3f 3f 3f 3f 3f 3f 3f','pos','norm','xyz','local','dimension','base','attr')])
        self.zoom=np.array([h/w,1])*1.88
        prog['zoom'].value=tuple(self.zoom)
        self.noise=ctx.texture((256,256),1,np.random.default_rng(7).integers(0,256,(256,256),dtype=np.uint8).tobytes())
        self.noise.use(2);prog['noiseMap']=2
        self.color=ctx.texture((w,h),4,dtype='f2')
        self.depth=ctx.depth_texture((w,h))
        self.depth.compare_func=''
        for tx in (self.color,self.depth):tx.repeat_x=tx.repeat_y=False
        self.depth.filter=(gl.NEAREST,gl.NEAREST)
        self.layer=ctx.framebuffer([self.color],self.depth)
        self.output=ctx.simple_framebuffer((w,h),components=3)
        post=self.post=ctx.program(vertex_shader=fsvert,fragment_shader=(ROOT/'finish.frag').read_text())
        post['image']=0;post['depthMap']=1;post['titles']=3;post['size']=(w,h)
        self.overlays=[ctx.texture((1920,816),4,overlay(i)) for i in range(5)]
        self.quad=ctx.vertex_array(post,[])
    def frame(self,t,shift=0.):
        self.scene["jitter"]=(shift/self.w,-shift/self.h)
        posemap=at(t)
        self.layer.use()
        self.ctx.enable(gl.DEPTH_TEST)
        self.layer.clear(.001,.002,.005,1)
        mat=np.tile(np.eye(4),(16,1,1))
        for i,k in enumerate(groups):
            if k in posemap:
                p,r=posemap[k]
                mat[i,:3,:3]=r.as_matrix()
                mat[i,:3,3]=p
            else:mat[i,2,3]=-500
        self.scene['tf'].write(mat.transpose(0,2,1).astype('f4').tobytes())
        self.scene['t']=t
        self.scene['terrain']=float(t>=11.22)
        self.scene['lightDir']=(.74,.64,-.38) if t<11.22 else (.19,.85,.53)
        def point(g,x,y,z):
            p,r=posemap[g]
            return p+r.apply([x,y,z])
        if t<11.22:
            sun=point('orbit',30,3.2,79)
            center=point('orbit',0,-67,78)
            flare=smooth(t,3.86,4.79)-smooth(t,10.55,11.)
        else:
            sun=point('day',0,4.12,41)
            center=[0,0,0]
            flare=smooth(t,15.02,15.87)-smooth(t,17.25,17.6)
        self.scene['center']=tuple(center)
        self.scene['sun']=tuple(sun)
        self.models.render()
        self.ctx.disable(gl.DEPTH_TEST)
        self.output.use()
        self.color.build_mipmaps()
        self.color.use(0);self.depth.use(1)
        self.post['sun']=(*(.5+.5*self.zoom*sun[:2]/sun[2]),flare)
        self.post['t']=t
        self.post['rain']=int(11.45<t<=16.6)
        idx=0;alpha=0.
        for j,(a,b) in enumerate([(.35,2.99),(5.1,8.55),(11.68,14.49),(15.81,17.58)]):
            if a<t<b:idx=j+1;alpha=smooth(t,a,a+.33)-smooth(t,b-.36,b)
        self.overlays[idx].use(3)
        self.post['caption']=alpha
        self.quad.render(vertices=3)
        return self.output.read(components=3,alignment=1)
if __name__=='__main__':
    mode=sys.argv[1] if len(sys.argv)>1 else 'stills'
    w,h=(1920,816) if mode in ('film','cover') else (960,408)
    viewer=Player(w,h)
    if mode=='film':
        cmd=['ffmpeg','-hide_banner','-loglevel','error','-y','-f','rawvideo','-pixel_format','rgb24','-s',f'{w}x{h}','-r',str(FPS),'-i','-','-an','-vf','vflip,scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-c:v','libx264','-threads','6','-crf','15','-preset','fast','-movflags','+faststart',str(ROOT/'silent.mp4')]
        proc=subprocess.Popen(cmd,stdin=subprocess.PIPE)
        try:
            for i in range(N):
                if i%60==0:print(i,N,flush=True)
                # Two temporal samples with complementary subpixel offsets.
                a=np.frombuffer(viewer.frame(max(0,(i-.15)/FPS),-.5),np.uint8)
                b=np.frombuffer(viewer.frame((i+.15)/FPS,.5),np.uint8)
                proc.stdin.write(((a.astype(np.uint16)+b+1)>>1).astype(np.uint8).tobytes())
        finally:
            proc.stdin.close()
            if proc.wait()!=0:raise RuntimeError('Encoder interrupted')
        if (ROOT/'score.wav').exists():
            subprocess.run(['ffmpeg','-y','-v','error','-i',str(ROOT/'silent.mp4'),'-i',str(ROOT/'score.wav'),'-c:v','copy','-c:a','aac','-b:a','256k','-movflags','+faststart',str(ROOT/'Daybreak.mp4')],check=True)
    else:
        for t in (list(map(float,sys.argv[2:])) or [1.35,2.65,3.8,4.55,5.56,6.67,7.69,8.7,9.7,10.44,11.99,12.96,14.3,15.35,16.5,17.29]):
            arr=viewer.frame(t)
            Image.frombytes('RGB',(w,h),arr,'raw','RGB',0,-1).save(ROOT/f'frame-{t:.2f}.png')
