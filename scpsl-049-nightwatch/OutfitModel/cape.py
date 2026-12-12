"""A lined walking mantle. Coordinates are metres with +Z at the wearer's face.

build(add) emits the rest mesh and four snapshots. All edging is sampled from
the deformed fabric so that bindings and saddle stitches follow the drape.
"""
import numpy as np

PI = np.pi
sin, cos = np.sin, np.cos


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1.e-12)


def smooth(x):
    t = np.clip(x, 0., 1.)
    return t*t * (3. - 2.*t)


def lengths(xyz, axis=0):
    d = np.linalg.norm(np.diff(xyz, axis=axis), axis=-1)
    return np.cumsum(np.insert(d, 0, 0., axis=axis), axis=axis)


def curve(samples, t):
    """Cardinal interpolation of the profile of a cut pattern."""
    k = len(samples)-1
    u = t*k
    i = np.minimum(k-1, u.astype(int))
    a, b, c, d = np.pad(samples, (1, 1), mode='edge')[i[..., None]+np.arange(4)].T
    u = u-i
    return b + .5*u*(c-a + u*(2*a-5*b+4*c-d + u*(3*(b-c)+d-a)))


def back():
    # The outer flutes open up gradually. The middle stays broad enough for
    # the coat below and has a soft inverted fold instead of a central slit.
    v, u = np.meshgrid(np.linspace(0., 1., 43), np.linspace(-1., 1., 81), indexing='ij')
    a = abs(u)
    width = .212 + .015*v + .095*v**2.85
    x = u*width + .004*v*sin(PI*v + 1.6*u) + .005*v**2*sin(5*u)
    top = 1.362 - .018*u**2
    edge = .164 + .030*a**3 + .007*sin(9*u+.16) + .015*np.exp(-55*u*u)
    y = top - (1.362-.164)*v + (edge-.164+.018*u**2)*v**2.6
    z = -.242 - .014*v - .028*v*v + (.041+.030*smooth((v-.07)/.38))*u**4
    # Asymmetric, converging ridges gather into the shoulder seam.
    s = u + .041*sin(4.2*v+u)*v - .026*v
    z += .011*np.exp(-(s/.075)**2) * (.42+.58*v)
    for pos, shift, w, amplitude in [
            (-.72, .108, .108, .032), (-.315, .119, .155, .024),
            (.36, -.130, .172, .029), (.75, -.13, .093, .024)]:
        d = s - (pos+shift*v**1.4)
        ridge = np.exp(-(d/(w*(1.+.16*sin(5*v+pos))))**2)
        crease = np.exp(-((d-np.sign(pos)*w*.94)/(w*.41))**2)
        z += (.30+.7*v**.82)*amplitude*(.55*crease-ridge)
    z -= .011 * np.exp(-((a-.974)/.057)**2) * (.5+.5*v)
    rest = np.stack([x,y,z],axis=-1)
    frames = [rest]
    # Travel rotates each horizontal section rather than pulling a corner
    # away from its neighbour. Preserve each warp segment's arc length.
    seglen2 = np.sum(np.diff(rest,axis=0)**2,axis=-1)
    free = np.maximum((v-.153)/.847,0.)
    for phase in np.arange(4)*PI*.5:
        lag = phase + .95*(1.-v)
        twist = -.214*free**1.9*cos(lag) + .037*free**1.7*sin(2*lag+.43)
        midline = -.244 - .045*v*v
        dx = .014*sin(lag-.52)*free**1.5
        retreat = (.249+.015*cos(2*lag-.58)+.006*sin(lag))*free**1.56
        xx = x*cos(twist)+(z-midline)*sin(twist)+dx
        zz = midline+(z-midline)*cos(twist)-x*sin(twist)-retreat
        dy2 = seglen2 - np.diff(xx,axis=0)**2 - np.diff(zz,axis=0)**2
        assert np.all(dy2>0.)
        yy = np.vstack([y[0], y[0] - np.cumsum(np.sqrt(dy2),axis=0)])
        frames.append(np.stack([xx,yy,zz],axis=-1))
    return np.stack(frames)


def mantle():
    """Drape a narrow yoke from the nape over the clavicle to the front pin.

    The last curve turns up over the armhole, leaving the sleeve head exposed.
    The back still covers the full attachment line of the moving mantle.
    Each row describes one half of a cutting line in millimetres, back to front.
    """
    profiles = np.array([
        [(0,1494,-180), (26,1496,-181), (49,1498,-181), (70,1501,-178),
         (85,1506,-168), (97,1510,-149), (106,1517,-119), (111,1520,-81),
         (110,1517,-41), (106,1511,-5), (99,1504,26), (87,1499,47), (72,1494,59)],
        [(0,1470,-233), (40,1473,-233), (80,1479,-231), (119,1487,-221),
         (147,1496,-202), (160,1504,-168), (164,1511,-129), (165,1514,-81),
         (161,1509,-32), (152,1499,9), (136,1488,45), (116,1477,71), (90,1466,87)],
        [(0,1378,-259), (51,1385,-259), (100,1395,-258), (148,1411,-247),
         (185,1433,-224), (203,1465,-184), (206,1484,-134), (204,1493,-80),
         (199,1484,-25), (187,1470,23), (167,1447,70), (141,1421,108), (99,1400,135)],
        [(0,1210,-272), (54,1225,-272), (109,1247,-272), (160,1269,-261),
         (206,1294,-240), (231,1359,-199), (234,1447,-144), (228,1479,-82),
         (223,1464,-18), (206,1435,39), (184,1402,87), (154,1366,122), (110,1333,149)]
    ], dtype=float)
    t = np.linspace(0., 1., 23)
    a = np.linspace(-1., 1., 129)
    # Mirror around the back seam with continuous tangents at the centre.
    full = np.concatenate((profiles[:, :0:-1]*[-1,1,1], profiles),axis=1)
    cross = np.array([[curve(line,(a+1.)*.5) for line in row.T] for row in full])
    grid = np.array([curve(line,t) for line in cross.reshape(4,-1).T])
    p = grid.reshape(3,len(a),len(t)).transpose(2,1,0)*.001
    # Tuck the inside front edge towards the collar, tapering out above
    # the raised lapel roll. Leave the sleeve opening unchanged.
    tuck = np.exp(-((t[:,None]-.45)/.102)**2)
    p[:,:,2] -= .011*tuck*smooth((abs(a)[None,:]-.76)/.23)
    return p[None]



def faces(rows, cols):
    k = np.arange(rows*cols).reshape(rows,cols)[:-1,:-1].reshape(-1,1)
    return (k[:,None,:]+np.array([[0,1,cols],[1,cols+1,cols]])).reshape(-1,3).astype(np.int32)


def emit(add, name, material, p, uv=None, reverse=False):
    n,r,c,_ = p.shape
    f = faces(r,c)
    if reverse:
        f = f[:,::-1].copy()
    if uv is None:
        uv = np.stack([lengths(p[0],axis=1),lengths(p[0])],axis=-1)*10.
    poses = p[1:].reshape(4,-1,3) if n>1 else None
    add(name, material, p[0].reshape(-1,3), f, uv.reshape(-1,2), poses)


class Pattern:
    def __init__(self, add, name, p, material, thickness):
        self.add, self.name, self.p = add,name,p
        self.n = unit(np.cross(np.gradient(p, axis=2), np.gradient(p,axis=1)))
        self.thickness = thickness
        lining = p-thickness*self.n
        emit(add, name+' wool',material,p)
        emit(add, name+' facing','lining',lining,reverse=True)
        # Close the perimeter. Keeping these faces separate gives the bound
        # edge a crisp textile profile without contaminating the wool normals.
        for tag,op,reverse in [('top',lambda q:q[:,0],True),('bottom',lambda q:q[:,-1],False),
                               ('left',lambda q:q[:,:,0],False),('right',lambda q:q[:,:,-1],True)]:
            emit(add,name+' '+tag+' edge','cape_dark',
                 np.stack([op(p),op(lining)],axis=1),reverse=reverse)

    def sample(self, a, t):
        # Interpolate on the same diagonal as faces(), including the edges.
        r, c = self.p.shape[1:3]
        x,y = np.broadcast_arrays(np.clip(a,0.,1.)*(c-1),np.clip(t,0.,1.)*(r-1))
        i = np.minimum(x.astype(int),c-2)
        j = np.minimum(y.astype(int),r-2)
        x,y = (x-i)[...,None], (y-j)[...,None]
        f = np.maximum(x+y-1.,0.)
        def mix(q):
            return (q[:,j,i]*(1.-x-y+f) + q[:,j,i+1]*(x-f) +
                    q[:,j+1,i]*(y-f) + q[:,j+1,i+1]*f)
        return mix(self.p),unit(mix(self.n))

    def band(self, tag, material, a, t, off, inside=False):
        center,n = self.sample(a,t)
        height = -self.thickness-off if inside else off
        p = center + n*height
        emit(self.add,self.name+' '+tag,material,p,reverse=inside)

    def trim(self, side, spacing, depth):
        # One continuous bias binding and two fine lines on each visible edge.
        r,c = self.p.shape[1:3]
        horizontal = side in ('bottom','top')
        end = side in ('right','bottom')
        n = c if horizontal else r
        along = np.linspace(0.,1.,n)
        def band(tag, mat, begin, width, lift):
            coords = begin + np.linspace(0.,width,3)
            if end: coords = (1.-coords)[::-1]
            u,v = np.meshgrid(along,coords) if horizontal else np.meshgrid(coords,along)
            self.band(side+' '+tag,mat,u,v,lift)
        band('binding','cape_dark',0.,depth,.00065)
        band('inner braid','piping',depth-spacing*1.40,spacing,.00142)
        band('welt','lining',.0002,spacing*1.55,.00120)

    def darts(self, cut, tag, half):
        t = np.linspace(.01,.978,55)
        a = cut(t)
        lines = a[:,None] + np.array([-half,0.,half])[None,:]
        self.band(tag,'cape_dark',lines,t[:,None],.0008)
        self.band(tag+' seam','piping',a[:,None]+np.array([-.84,-.52,.0])[None,:]*half,
                  t[:,None],.00125)


def stitch(panel, seam, count, horizontal=True):
    # Paired short strips form running stitches above the tape.
    u=(np.arange(count)[:,None]+np.array([.18,.69]))/count
    s = np.broadcast_to(seam+np.array([-.00055,.00055])[None,:,None],(count,2,2))
    a = np.broadcast_to(u[:,None,:],s.shape)
    if not horizontal:
        a,s = s.transpose(0,2,1), a.transpose(0,2,1)
    p,n = panel.sample(a,s)
    p += n*.00180
    uval = (a if horizontal else s)*7.
    uv=np.stack([uval, (s if horizontal else a)*4.],axis=-1)
    f=faces(2,2)[None]+(np.arange(count)*4)[:,None,None]
    panel.add(panel.name+' seam '+str(seam),'thread',p[0].reshape(-1,3),
              f.reshape(-1,3),uv.reshape(-1,2),p[1:].reshape(4,-1,3) if len(p)>1 else None)


def medallion(add, yoke, a=.5, t=.706, scale=1.):
    # A faceted roundel sits at the end of the centre dart. Metal and glass
    # are embedded into a leather backing rather than floating in front.
    base,n = yoke.sample(a,t)
    n = n[0]; base = base[0]
    right = np.array([1.,0.,0.])
    up = unit(np.cross(n,right))
    right=unit(np.cross(up,n))
    def boss(name, mat, radii, x=0., y=0., sides=32):
        theta=np.linspace(0.,2.*PI,sides+1)
        rings = [base + scale*((x+r*cos(theta)[:,None])*right + (y+r*sin(theta)[:,None])*up + d*n)
                 for r,d in radii]
        emit(add,name+' '+str(a),mat,np.array(rings)[None])
    boss('Clasp mount','leather',[(.033,-.008),(.033,.002),(.031,.004),(.001,.004)])
    boss('Clasp engraved bezel','brass',[(.024,.003),(.024,.006),(.022,.008),(.019,.008),
                                         (.018,.006),(.017,.006),(.016,.007),(.013,.007)])
    boss('Clasp glass','enamel',[(.014,.005),(.013,.008),(.010,.010),(.005,.0115),(.0001,.012)])
    for i in range(8):
        theta=i*PI*.25
        boss('Clasp stud '+str(i),'brass',[(.00185,.0032),(.0018,.005),(.0002,.0058)],
             .028*cos(theta),.028*sin(theta),8)


def build(add):
    tail=Pattern(add,'Walking mantle',back(),'cape',.004)
    tail.trim('left',.0032,.019)
    tail.trim('right',.0032,.019)
    tail.trim('bottom',.00162,.014)
    stitch(tail,.991,94)
    for side in (-1,1):
        tail.darts(lambda t:.5+side*(.245-.042*t+.013*t*t), 'side dart '+str(side),.0044)
    tail.darts(lambda t:.5+.012*sin(t*PI), 'centre dart',.0035)
    yoke=Pattern(add,'Shoulder capelet',mantle(),'cape_light',.0048)
    yoke.trim('bottom',.0045,.031)
    yoke.trim('top',.004,.025)
    yoke.trim('left',.0018,.012)
    yoke.trim('right',.0018,.012)
    stitch(yoke,.983,145)
    for side in (-1,1):
        yoke.darts(lambda t:.5+side*(.159+.019*t),'shoulder dart '+str(side),.0037)
        medallion(add,yoke,.5+side*.476,.85,.45)
    medallion(add,yoke)
