"""Belt, suspended cases, apothecary flasks and pendant for the Nightwatch coat.

Profile coordinates are in millimetres. build(add) supplies static triangle
meshes in metres, Y up and Z forward, with 100 mm repeating UV charts.
"""
from collections import defaultdict

import numpy as np


X, Y, Z = np.eye(3)
TAU = np.pi * 2
sin, cos = np.sin, np.cos


def unit(x):
    return x / np.maximum(np.linalg.norm(x, axis=-1, keepdims=True), 1.e-10)


def frame(normal):
    """Orthonormal frame for a fastening on the face of a strap."""
    n = unit(np.asarray(normal))
    across = unit(np.cross(Y, n))
    return np.column_stack((across, n, np.cross(across, n)))


class Parts:
    def __init__(self):
        self.patches = defaultdict(list)

    def patch(self, group, material, grid):
        rows, cols = grid.shape[:2]
        a = np.arange(rows * cols).reshape(rows, cols)[:-1, :-1].ravel()
        triangles = np.vstack([np.stack((a, a+1, a+cols+1), 1),
                               np.stack((a, a+cols+1, a+cols), 1)])
        pos = grid.reshape(-1, 3)
        p, q, r = pos[triangles].transpose(1, 0, 2)
        # At a lathed pole only one of each pair of triangles has area.
        valid = np.linalg.norm(np.cross(q-p, r-p), axis=1) > 1.e-6
        used, ix = np.unique(triangles[valid].ravel(), return_inverse=True)
        def arc(axis):
            length = np.linalg.norm(np.diff(grid, axis=axis), axis=2)
            return np.r_[0., np.cumsum(length.mean(1-axis))] / 100.
        uv = np.stack(np.meshgrid(arc(1), arc(0)), axis=2).reshape(-1, 2)
        self.patches[group, material].append((pos[used], ix.reshape(-1, 3), uv[used]))

    def emit(self, add):
        for (group, material), pieces in self.patches.items():
            p, f, uv = zip(*pieces)
            offset = np.cumsum([0]+[len(v) for v in p[:-1]])
            add(group + ' - ' + material, material, np.concatenate(p) * .001,
                np.vstack([t+i for t, i in zip(f, offset)]), np.concatenate(uv), None)

    def turn(self, group, material, at, profile, steps=18, basis=None):
        """Lathed solid. Profile runs from the bottom outwards and then upwards."""
        radius, height = np.asarray(profile, float).T
        a = np.linspace(0., TAU, steps+1)
        grid = np.stack((radius[:, None]*sin(a), height[:, None]+0.*a,
                         radius[:, None]*cos(a)), axis=-1)
        if basis is not None:
            grid = grid @ basis.T
        self.patch(group, material, grid + at)

    def sweep(self, group, material, path, width, depth=None, across=Z,
              sides=8, closed=False, squared=False):
        """Skin a closed or capped rail. Width and depth are section radii."""
        p = np.asarray(path, float)
        if closed:
            t = unit(np.roll(p, -1, 0)-np.roll(p, 1, 0))
        else:
            t = unit(np.gradient(p, axis=0))
        u = unit(across - (t @ across)[:, None] * t)
        v = np.cross(t, u)
        angle = np.linspace(0, TAU, sides+1)
        if squared:
            angle = angle + np.pi/sides
        def radius(c):
            return np.sign(c)*abs(c)**.28 if squared else c
        grid = (p[:, None, :] + width*u[:, None, :]*radius(cos(angle))[None, :, None]
                + (depth or width)*v[:, None, :]*radius(sin(angle))[None, :, None])
        if closed:
            grid = np.concatenate((grid, grid[:1]))
        else:
            grid = np.concatenate((np.broadcast_to(p[0], grid[:1].shape), grid,
                                   np.broadcast_to(p[-1], grid[:1].shape)))
        self.patch(group, material, grid)

    def stud(self, group, at, radius, normal=Z, material='brass', steps=12):
        profile = np.array([(0., -.65), (.88, -.65), (1., -.22), (.96, .14),
                            (.72, .41), (.36, .56), (0., .59)]) * radius
        self.turn(group, material, at, profile, steps, frame(normal))


def belt_point(x, y=0., out=0.):
    # Distance is along the surface normal, so the keeper straps fit the sides.
    s = x / 190.
    c = np.sqrt(1-s*s)
    n = unit(np.array([156.*s, 0., 190.*c]))
    return np.array([x, 973.+y, -26.+156.*c]) + n*out


def belt(m):
    name = 'Waist belt'
    a = np.linspace(-np.pi, np.pi, 89)
    center = np.stack((190.*sin(a), 973.+0.*a, -26.+156.*cos(a)), axis=-1)
    normal = unit(np.stack((156.*sin(a), 0.*a, 190.*cos(a)), axis=-1))
    profile = [(1.8, -17.5), (2.5, -18.5), (4.85, -18.5), (5.8, -17.6),
               (6., -16.85), (6., 16.85), (5.8, 17.6), (4.85, 18.5),
               (2.5, 18.5), (1.8, 17.5), (1.8, -17.5)]
    grid = np.asarray([center + d*normal + y*Y for d, y in profile])
    m.patch(name, 'leather', grid[3:8])
    m.patch(name, 'leather_edge', grid[:4])
    m.patch(name, 'leather_dark', grid[7:])
    for y in (-14., 14.):
        for angle in np.linspace(-1.47, 1.47, 71):
            if -.15 < angle < .485:
                continue
            p = [belt_point(190.*sin(angle+t), y, 5.98) for t in (-.014, .014)]
            m.sweep(name, 'thread', p, .42, sides=5, across=Y)

    # The pointed return of the strap curls along the belt, through a keeper.
    stations = [(-27, .86), (-23, 1), (0, 1), (22, 1), (44, 1), (61, 1),
                (73, .98), (81, .72), (85, .34), (86, .1)]
    cross = [(6., -13.7), (6.7, -14.9), (8.8, -14.6), (9.4, -13.8),
             (9.4, 13.8), (8.8, 14.6), (6.7, 14.9), (6., 13.7), (6., -13.7)]
    tip = np.array([[belt_point(x, y*s, d) for d, y in cross] for x, s in stations])
    m.patch(name, 'leather_edge', np.concatenate((tip[:1]*0+belt_point(-27, 0, 7.),
                                                 tip, tip[-1:]*0+belt_point(86.4, 0, 7.)))[:, ::-1])
    for y in (-11., 11.):
        for x in np.arange(27., 72., 7.):
            m.sweep(name, 'thread', [belt_point(x+d, y, 9.43) for d in (-2.3, 2.3)],
                    .39, sides=5, across=Y)
    for x in (14., 30., 46., 62., 76.):
        m.stud(name, belt_point(x, 0, 9.3), 1.96, belt_point(x, 0, 1.)-belt_point(x),
               'leather_dark', 10)
    for x in (-50., 54.):
        path = [belt_point(x, y, d) for y, d in
                [(14., 1.), (19., 1.), (20.5, 3.), (20.3, 9.), (17.9, 11.),
                 (0., 11.3), (-17.9, 11.), (-20.3, 9.), (-20.5, 3.), (-19., 1.), (-14., 1.)]]
        m.sweep(name, 'leather_dark', path, 5.35, 1.49, across=frame(belt_point(x, 0, 1.)-belt_point(x))[:,0],
                squared=True)
        m.stud(name, belt_point(x, 0., 12.4), 2.5, belt_point(x, 0, 1.)-belt_point(x))
    # Rounded buckle frame, hinge, tongue and riveted anchor.
    arc = []
    for i, (x, y) in enumerate([(18., 12.), (-18., 12.), (-18., -12.), (18., -12.)]):
        for a in np.linspace(np.pi*i/2, np.pi*(i+1)/2, 6):
            arc.append([x+5.5*cos(a), 973.+y+5.5*sin(a), 141.6])
    m.sweep(name, 'brass', arc, 2.1, 2.4, sides=10, closed=True)
    m.sweep(name, 'brass', [[-23.5, 962, 141.6], [-23.5, 984, 141.6]], 3.15, sides=12)
    m.sweep(name, 'brass', [[-24., 973., 141.6], [-20., 973., 144.8], [1., 973., 144.],
                             [15., 973., 142.5], [16.9, 973., 139.]], 1.72, across=Y)
    m.stud(name, belt_point(-32., 0., 6.), 3.4)


def bottle(m, i, material, center, radius, height):
    name = 'Dispensary flask ' + str(i)
    x, y, z = center
    bottom = -.5 * height
    neck = .5 * height
    # Rounded heel and a short, stepped neck under the ferrule.
    profile = [(0., bottom+1.8), (.73, bottom+1.8), (.83, bottom), (.93, bottom+.3),
               (.985, bottom+1.), (1., bottom+2.9), (1., neck-12.), (.975, neck-9.),
               (.87, neck-6.9), (.67, neck-5.), (.53, neck-3.), (.515, neck+2.),
               (.6, neck+2.5), (.61, neck+4.2), (.53, neck+5.), (0., neck+5.)]
    m.turn(name, material, center, [(radius*r, h) for r,h in profile], 22)
    m.turn(name, 'brass', center, [(r*radius, neck+h) for r,h in
           [(0., 3.), (.6, 3.), (.67, 4.), (.67, 5.6), (.612, 6.2), (.612, 11.),
            (.65, 11.6), (.65, 12.3), (.588, 13.5), (.38, 13.5), (.34, 13.1), (0., 13.1)]], 18)
    m.turn(name, 'leather_dark', center, [(r*radius, neck+h) for r,h in
           [(.51, -.7), (.56, -.7), (.56, 2.3), (.51, 2.3), (.51, -.7)]], 16)
    m.turn(name, 'enamel', center, [(r*radius, neck+h) for r,h in
           [(0., 13.), (.335, 13.), (.31, 13.55), (0., 13.55)]], 14)
    # The loop continues over the top edge and down behind the flask.
    start_x = (70., 106., 138.)[i-1]
    rise = [belt_point(start_x, h, d) for h,d in
            [(13., 1.), (19., 1.), (20., 5.), (20., 10.), (17., 12.),
             (0., 12.), (-17., 12.)]]
    end = [x, y-8., z-radius-1.]
    bridge = [rise[-1]*.51+np.array(end)*.49, end, [x, y-13., z-radius-1.]]
    m.sweep(name, 'leather', rise+bridge, 6.2, 1.56, across=frame(
            belt_point(start_x, 0, 1.)-belt_point(start_x))[:,0], squared=True)
    m.stud(name, belt_point(start_x, 0., 13.), 3., belt_point(start_x, 0, 1.)-belt_point(start_x))
    m.turn(name, 'leather_dark', center, [(radius+r, h) for r,h in
           [(-.1,-13.7), (1.4,-13.7), (2.,-13.), (2.,-5.), (1.45,-4.4),
            (-.1,-4.4), (-.1,-13.7)]], 20)
    m.stud(name, [x,y-9.,z+radius+1.8], 1.95, steps=10)
    # Curved parchment wraps a small portion of the face, with a tally mark.
    angle = .10 + i * .075
    a = np.linspace(angle-.76,angle+.76,12)
    paper = np.array([np.stack(((radius+d)*sin(a), h+0*a, (radius+d)*cos(a)), -1)
                      for d,h in [(-.14,-2.5),(.46,-2.5),(.46,10.),(-.14,10.),(-.14,-2.5)]])
    m.patch(name, 'paper', paper + center)
    for edge in (paper[:,0], paper[::-1,-1]):
        middle = np.broadcast_to(edge[:-1].mean(0), edge.shape)
        m.patch(name, 'paper', np.array([edge, middle]) + center)
    for j in range(i):
        a = angle + .195*(j-.5*(i-1))
        n = np.array([sin(a),0.,cos(a)])
        p = center + n*(radius+.44)
        m.sweep(name, 'enamel', [p+Y, p+6.4*Y], .55, across=n, sides=5)


def instruments(m):
    name = 'Medical roll'
    t = np.array([.95, 0., .31225])
    n = np.cross(t, Y)
    def p(x, y, z):
        return np.array([-141.,936.,110.])+x*t+y*Y+z*n
    for x, station in [(-155., -31.), (-100., 32.)]:
        path = [belt_point(x, h, d) for h,d in
                [(10.,1.), (19.,1.), (20.,4.), (20.,8.), (18.,9.8), (-7.,10.)]]
        path += [p(station, 6., -.8), p(station,-9.,-.8)]
        m.sweep(name, 'leather', path, 7.2, 1.7, across=t, squared=True)
        m.stud(name, belt_point(x, 0, 10.), 3.1, belt_point(x, 0, 1.)-belt_point(x))
    m.sweep(name, 'leather_dark', [p(q, 0., d) for q,d in
            [(-51.,-1.),(-48.,0.),(-38.,1.), (38.,1.),(48.,0.),(51.,-1.)]],
            16., 2.7, across=Y, squared=True)
    # Closed tool sleeves, with a narrow shaped silver trim on each.
    for x,width,length in [(-40.,5.8,52.),(-8.,10.,69.),(29.,10.5,78.)]:
        m.sweep(name,'leather',[p(x,-2.,9.), p(x,-length+5.,9.), p(x,-length,8.)],
                width, 5.5, across=t, squared=True)
        m.sweep(name,'brass',[p(x,-3.,9.),p(x,-6.,9.)],width+.7,6.,across=t,squared=True)
    m.sweep(name,'leather_edge',[p(-50.,0.,14.),p(-41.,0.,15.),p(38.,0.,16.),
                                 p(50.,0.,13.)],7.3,2.15,across=Y,squared=True)
    for x in (-26.,10.,44.):
        m.stud(name,p(x,0.,17.),2.9,n)
    # Paired open finger rings of the decorative forceps and their hinge.
    for s in (-1.,1.):
        circle = [p(-8.+s*10.3+8.6*sin(a), 27.6+10.*cos(a), 10.+s*.8)
                  for a in np.arange(18)*TAU/18]
        m.sweep(name,'steel',circle,1.73,across=n,closed=True)
        m.sweep(name,'steel',[p(-8.+s*8.6,18.,10.+s*.8),p(-8.+s*4.4,14.,10.+s*.8),
                               p(-8.-s*2.,-4.,10.+s*.8)],1.74,2.05,across=n)
    m.stud(name,p(-8.,9.,12.3),2.55,n)
    for x,mat,wide in [(-40.,'steel',2.6),(29.,'enamel',5.9)]:
        m.sweep(name,mat,[p(x,-5.,9.),p(x,20.,9.),p(x,24.,9.)],wide,3.,across=t,squared=True)
        m.sweep(name,'steel',[p(x,20.,9.),p(x,24.,9.)],wide+.7,3.45,across=t,squared=True)
        m.stud(name,p(x,14.,12.),1.45,n)


def pendant(m):
    name = 'Pectoral cross'
    for s in (-1,1):
        top=np.array([71.*s,1342.,147.])
        m.stud(name, top-2.*Z, 6.65)
        m.stud(name, top+1.8*Z, 3.5, material='enamel')
        end=np.array([s*4.5,1260.,155.])
        # Each alternating oval lies at an angle to its neighbours.
        def point(f):
            return top*(1-f)+end*f+np.array([-s*2.6,-2.,3.])*sin(f*np.pi)+Z*3.
        for j,u in enumerate(np.linspace(.015,.99,17)):
            k=unit(point(u+.002)-point(u-.002))
            b=unit(np.cross(k,Z))
            n=np.cross(b,k)
            a=(1 if j%2 else -1)*.74
            axis=b*cos(a)+n*sin(a)
            path=[point(u)+4.39*k*cos(w)+2.11*axis*sin(w) for w in np.arange(14)*TAU/14]
            m.sweep(name,'steel',path,.69,across=np.cross(k,axis),sides=6,closed=True)
    m.stud(name,[0.,1259.,155.],7.8)
    m.stud(name,[0.,1259.,159.],4.4,material='enamel')
    # A continuous cruciform bezel avoids crossing bars and coplanar faces.
    def crucifix(material, width, end, z, depth, bevel):
        def rim(offset, height):
            w=width-offset; e=28.8-end-offset
            t=28.2-end-offset; b=-52.7+end+offset
            corners=[(w,b),(w,-w),(e,-w),(e,w),(w,w),(w,t),
                     (-w,t),(-w,w),(-e,w),(-e,-w),(-w,-w),(-w,b)]
            return np.array([[x,1228.+y,z+height] for x,y in corners+[corners[0]]])
        rings=[rim(bevel,0.),rim(0.,bevel),rim(0.,depth-bevel),rim(bevel,depth)]
        m.patch(name,material,np.array(rings))
        for side,pts in [(-1,rings[0][:-1]),(1,rings[-1][:-1])]:
            center=np.array([0.,1228.,pts[0,2]])
            grid=np.array([np.tile(center,(13,1)),np.vstack([pts,pts[0]])])
            m.patch(name,material,grid if side<0 else grid[::-1])
    crucifix('brass',7.7,0.,149.,7.,1.1)
    crucifix('enamel',6.15,1.65,155.65,1.3,.31)
    crucifix('glow',4.55,3.15,156.75,2.05,.48)


def build(add):
    parts = Parts()
    belt(parts)
    instruments(parts)
    for i,(tint,at,r,h) in enumerate([('amber',(76.,895.,146.),16.,61.),
                                      ('green_glass',(117.,902.,133.),15.5,53.),
                                      ('amber',(153.,892.,115.),14.5,52.)],1):
        bottle(parts,i,tint,np.array(at),r,h)
    pendant(parts)
    parts.emit(add)
