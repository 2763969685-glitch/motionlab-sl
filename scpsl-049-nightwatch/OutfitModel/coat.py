"""Original long walking coat. Internal measurements are in millimetres.

The panels are drafted around independent chest, waist and skirt profiles.
No asset files or character geometry are required to build the garment.
"""
import numpy as np


PI = np.pi
SIN, COS = np.sin, np.cos


def _smooth(t):
    t = np.clip(t, 0., 1.)
    return t*t*(3.-2.*t)


def _unit(v):
    return v / np.maximum(1.e-10, np.linalg.norm(v, axis=-1, keepdims=True))


# Height, half-width, side line Z, front Z, back Z, front/back fullness.
# The two almost equal rows at the waist form a short, straight belt seat.
_BLOCK = np.array([
    [ 175, 223, -28, 144, -202, .84, .56],
    [ 330, 219, -28, 143, -201, .87, .58],
    [ 570, 210, -28, 139, -196, .85, .63],
    [ 760, 201, -28, 136, -192, .84, .67],
    [ 880, 195, -27, 133, -187, .85, .71],
    [ 939, 190, -26, 129, -182, .93, .86],
    [ 953, 188, -26, 126, -179, 1.0, 1.0],
    [ 993, 188, -26, 126, -179, 1.0, 1.0],
    [1022, 187, -26, 130, -183, .89, .78],
    [1090, 184, -26, 131, -187, .84, .72],
    [1180, 186, -26, 132, -190, .86, .72],
    [1240, 191, -27, 132, -191, .86, .72],
    [1290, 201, -30, 133, -196, .85, .68],
    [1320, 213, -34, 135, -204, .84, .66],
    [1342, 225, -38, 138, -213, .80, .62],
    [1360, 230, -43, 137, -218, .76, .62],
    [1380, 234, -46, 130, -218, .76, .62],
    [1400, 233, -49, 119, -217, .74, .62],
    [1420, 229, -53, 104, -214, .72, .64],
    [1440, 220, -57,  85, -207, .70, .66],
    [1450, 215, -59,  80, -204, .70, .66],
], dtype=float)


def _block(y):
    return [np.interp(y, _BLOCK[:, 0], c) for c in _BLOCK.T[1:]]


def _spread(y):
    """The front vent opens slowly, with no hard triangular cut at the knee."""
    return 24.*_smooth((552.-y)/385.)**1.5


def _point(side, angle, y, lift=0.):
    a, y = np.broadcast_arrays(angle, y)
    width, center, front, back, fp, bp = _block(y)
    s, c = SIN(a), COS(a)
    x = side*width*s
    z = center + np.where(c >= 0., (front-center)*abs(c)**fp,
                          (back-center)*abs(c)**bp)
    # Long uneven folds release below the waist. Gathered cloth around the
    # belt produces shorter diagonal creases which fade across the chest.
    fullness = _smooth((953.-y)/525.)
    phase = a + (.03*side + .047*SIN(y*.004 + side)) * fullness
    folds = (4.6*COS(13*phase + .25*side) + 2.4*SIN(21*phase + .46)
             + 1.9*COS(8*phase - y*.003) + 1.2*SIN(31*phase + y*.0037))
    folds *= fullness*(.45 + .55*_smooth(abs(s)/.55))
    gathers = _smooth((abs(y-973.)-21.)/37.) * np.exp(-((y-973.)/165.)**2)
    folds += gathers * (2.0*SIN(14*a + y*.013) + 1.8*COS(25*a - y*.011))
    folds += 2.5*_smooth((y-1120.)/150.)*_smooth(abs(s)/.7)*SIN(11*a+y*.012)
    # Set the chest canvas over the armhole, not straight across the ribs.
    canvas = _smooth((abs(x)-102.)/68.)*_smooth((y-1250.)/40.)
    canvas *= _smooth((1374.-y)/29.)
    ease = _smooth((abs(y-973.)-18.)/3.)*_smooth((43.-abs(y-973.))/16.)
    z += np.where(c > 0., canvas*15. + 5.7*ease*np.exp(-((x+125.)/25.)**2), 0.)
    # Displacement avoids any change to the front X coordinate. Front
    # furniture can therefore be drafted in (x, y) directly on this surface.
    z += c * (folds*_smooth(abs(s)/.24) + lift)
    x += side*s*lift
    return np.stack(np.broadcast_arrays(x, y, z), axis=-1)


def _front(x, y, lift=0.):
    x, y = np.broadcast_arrays(x, y)
    w = _block(y)[0]
    a = np.arcsin(np.clip(abs(x)/w, 0., 1.))
    p = _point(np.where(x < 0., -1., 1.), a, y)
    p[..., 2] += lift
    return p


def _hem(angle, side):
    return (185. + 4.5*COS(3*angle) + 3.*COS(9*angle) + 1.8*side*SIN(5*angle)
            - 6.5*SIN(angle)**2)


class _Draft:
    def __init__(self):
        self.meshes = {}

    def grid(self, name, mat, p, flip=False, uv=None):
        """Rows run up the panel, columns across it, front normal faces +Z."""
        p = np.asarray(p, float)
        rows, cols, _ = p.shape
        ii = np.arange(rows*cols).reshape(rows, cols)
        a, b = ii[:-1, :-1].ravel(), ii[1:, :-1].ravel()
        f = np.concatenate([np.stack([a, a+1, b], -1),
                            np.stack([a+1, b+1, b], -1)])
        if flip:
            f = f[:, ::-1]
        if uv is None:
            ds = np.linalg.norm(np.diff(p, axis=1), axis=-1).mean(0)
            dt = np.linalg.norm(np.diff(p, axis=0), axis=-1).mean(1)
            uv = np.stack(np.meshgrid(np.r_[0., ds.cumsum()], np.r_[0., dt.cumsum()]), -1)
        self.meshes.setdefault((name, mat), []).append(
            (p.reshape(-1, 3), f, np.asarray(uv, float).reshape(-1, 2)))

    def send(self, add):
        for (name, mat), arrays in self.meshes.items():
            p, f, uv = zip(*arrays)
            offsets = np.cumsum([0]+[len(x) for x in p[:-1]])
            fs = np.concatenate([ff+i for ff, i in zip(f, offsets)])
            add(name, mat, np.concatenate(p)*.001, fs, np.concatenate(uv)*.01, None)

    def cord(self, name, mat, path, r=.85, n=5):
        """A small rolled seam. Transport one transverse axis around bends."""
        path = np.asarray(path, float)
        tangent = _unit(np.gradient(path, axis=0))
        basis = np.eye(3)[np.argmin(abs(tangent[0]))]
        u = []
        for axis in tangent:
            basis = _unit(basis - np.dot(basis, axis)*axis)
            u.append(basis)
        u = np.asarray(u)
        v = np.cross(tangent, u)
        t = np.linspace(0, 2*PI, n+1)[None, :, None]
        self.grid(name, mat, path[:, None, :] +
                  r*(COS(t)*u[:, None, :]+SIN(t)*v[:, None, :]))

    def stitches(self, path, pitch=6., width=.78):
        """Lock stitches on the face of folded lapels and welt pockets."""
        steps = np.r_[0., np.linalg.norm(np.diff(path, axis=0), axis=1).cumsum()]
        middle = np.arange(2., steps[-1]-1., pitch)
        sample = middle[:, None] + np.array([-1.72, 0., 1.72])
        p = np.stack([np.interp(sample, steps, c) for c in path.T], axis=-1)
        p[:, 1, 2] += .20
        d = p[:, -1]-p[:, 0]
        scale = np.array([1., 1., 0.])
        normal = _unit(np.cross(d*scale, [0., 0., 1.]))
        strips = p[:, :, None, :] + normal[:, None, None, :]*np.array(
            [-width/2, width/2])[None, None, :, None]
        for strip in strips:
            self.grid('Lockstitch', 'thread', strip)


def _panels(d, side):
    rows = np.array([185,192,210,234,268,306,346,389,429,465,495,522,548,
                     578,614,648,682,714,746,775,798,823,845,866,882,896,
                     910,923,939,953,973,993,1007,1022,1038,1056,1075,
                     1094,1117,1140,1163,1186,1208,1225,1242,1260,1278,
                     1292,1306,1320,1332,1342,1351,1360,1370,1380,1390,
                     1400,1410,1420,1430,1440], float)
    for back in (False, True):
        columns = 21 if back else 38
        u, y = np.meshgrid(np.linspace(0., 1., columns+1), rows)
        # Leave a true scye on each side for the original arms.
        cut = .51*SIN(PI*np.clip((y-1225.)/215., 0., 1.))**.9
        if back:
            a = (PI/2+cut)*(1-u) + PI*u
        else:
            margin = np.arcsin(_spread(y)/_block(y)[0])
            a = margin*(1-u) + (PI/2-cut)*u
        y += (_hem(a, side)-185.)*_smooth((245.-y)/53.)
        p = _point(side, a, y)
        uv = np.stack([u*(277. if back else 288.), y], -1)
        d.grid('Back panels' if back else 'Front panels', 'coat', p,
               flip=side < 0, uv=uv)
        # Turned-up hems, lined inside. The folded edge follows each fluted
        # section, rather than hiding it behind a horizontal trim cylinder.
        t = a[0]
        q = y[0]
        seam = np.array([_point(side, t, q+dy, depth) for depth, dy in
                         [(0,0),(-.85,-.9),(-2.25,-.55),(-3.,1),(-3.8,20)]])
        d.grid('Turned hem', 'coat_dark', seam, flip=side > 0)
        d.cord('Hem piping', 'piping', _point(side, t, q+7.3, .9), 1., 5)
        d.cord('Armhole facing', 'coat_dark', (p[:,0] if back else p[:,-1])[42:], 2.1,4)
        if not back:
            d.cord('Front opening', 'coat_dark', p[:41,0], 1.27)
        # The neck edge dips below the stock cowl and cape.
        d.cord('Shoulder binding', 'cape_dark', p[-1], 2.,4)

    # Raised princess seams follow the change of direction around the waist.
    for i, theta in enumerate((.53, 1.23, 2.51)):
        if i == 0:
            a = theta + .12*_smooth((rows-987.)/325.) + .02*_smooth((900-rows)/365.)
        else:
            a = np.full_like(rows, theta)
        select = (rows >= 210.) & (rows <= (1225. if i == 1 else 1390.))
        a, y = a[select], rows[select]
        relief = .17 + .93*_smooth((abs(y-973.)-20.)/23.)
        d.cord('Princess seam', 'coat_dark', _point(side, a, y, relief), 1.36, 4)
        if i == 0:
            d.cord('Lapped seam', 'piping', _point(side, a+.021, y, 1.), .63, 4)


def _placket(d, side):
    # The facing is narrower at the waist so that the belt fits over it.
    y = np.array([193.,197.,205.,228.,258.,290.,324.,360.,394.,427.,459.,
                  490.,520.,545.,580.,620.,670.,730.,790.,850.,900.,932.,
                  951.,973.,993.,1015.,1040.,1062.,1086.,1102.,1110.])[:,None]
    dw = np.array([0.,1.4,4.,9.,13.,16.,17.6,18.5])[None,:]
    x = side*(_spread(y)+dw)
    h = np.array([1.1,2.8,3.2,3.6,3.5,3.1,2.0,.6])[None,:]
    h = 0.7+(h-0.7)*(.56+.44*_smooth((abs(y-973.)-17.)/21.))
    p = _front(x, y, h)
    d.grid('Button placket', 'coat_dark', p, flip=side < 0)
    d.cord('Facing bead', 'piping', p[:,2], .67, 4)
    # The vent is faced in lining fabric down both edges.
    folded = p[:14,0]
    step = np.array([[0.,0.,0.],[side*.85,0.,-2.],[side*5.,0.,-5.],
                     [side*16.,0.,-8.],[side*22.,0.,-9.]])
    d.grid('Vent facing','lining',folded[:,None,:]+step,flip=side>0)


def _underlap(d):
    # The two fronts can part over a slightly recessed box pleat. Its rounded
    # end stops above the turned hem, leaving the last part of the slit open.
    y = np.linspace(214., 551., 19)[:,None]
    u = np.array([-1.,-.68,-.53,-.31,-.06,.12,.42,.56,.74,1.])[None,:]
    x = u*(_spread(y) + 14.)
    y = y + 18.*(1.-abs(u))**2*_smooth((335.-y)/121.)
    inset = np.array([6.,4.6,3.7,5.8,7.4,7.5,5.,3.9,5.1,6.])
    p = _front(x,y,-inset)
    d.grid('Skirt underlap','coat_dark',p)
    d.cord('Underlap binding','lining',p[0],1.25)


def _lapel(d, side):
    # Inner and outer edges have independent grain lines. The shorter lower
    # collar is folded over the long revers at a narrow fish-mouth notch.
    lower = np.array([
        [3,1087,  9,1082], [8,1113, 27,1109], [17,1153, 48,1142],
        [26,1194, 68,1184], [35,1235, 86,1226], [44,1274,103,1260],
        [52,1305,116,1295], [59,1330,127,1317], [63,1348,134,1337]],float)
    upper = np.array([
        [62,1347,120,1351], [65,1357,128,1363], [72,1375,136,1381],
        [78,1393,141,1395], [83,1410,144,1411], [87,1425,146,1429]],float)
    for collar, pattern in enumerate((lower, upper)):
        count = 13 if collar else 24
        t = np.linspace(0.,1.,count)[:,None]
        edges = [np.interp(t, np.linspace(0.,1.,len(c)),c) for c in pattern.T]
        u = np.array([0.,.025,.075,.14,.23,.36,.52,.67,.79,.88,.94,.98,1.])[None,:]
        x = edges[0]*(1-u)+edges[2]*u
        y = edges[1]*(1-u)+edges[3]*u
        if not collar:
            y -= 8.5*_smooth((t-.88)/.12)*np.maximum(0.,1-abs(u-.61)/.39)
            roll = np.array([4.3,7.4,10.6,12.,12.2,11.4,9.7,8.9,8.,7.8,7.3,5.5,2.2])
            h = (4.+(roll-4.)*_smooth(t/.26)) + 3.*_smooth((t-.67)/.32)
            h += .92*SIN(u*PI)*SIN(t*6.)
        else:
            y -= 7.5*(1.-_smooth(t/.28))*(1.-np.maximum(0.,1.-abs(u-.65)/.44))
            h = np.array([8.,11.,13.,15.,16.,16.,15.,14.,13.,12.,11.,9.,6.])
            h = h*(1.-.18*t)+2.
        # Flatten the two chain mounting points into the raised collar roll.
        h -= 4.*np.exp(-((x-71.)/12.)**2 - ((y-1342.)/11.)**2)
        p = _front(side*x, y, h)
        d.grid('Collar leaves' if collar else 'Notched revers',
               'lapel', p, flip=side < 0, uv=np.stack([x,y],-1))
        for k in (0,-1):
            edge = p[:,k]
            base = _front(edge[:,0],edge[:,1],.15)
            d.grid('Felled lapel edges', 'coat_dark', np.stack([edge,base],1),
                   flip=(side < 0) ^ (k == 0))
        for k in (0,-1):
            edge = p[k]
            base = _front(edge[:,0],edge[:,1],.18)
            d.grid('Lapel facing', 'coat_dark', np.stack([edge,base],0),
                   flip=(side < 0) ^ (k == 0))
        d.cord('Lapel roll', 'piping', p[:,1],1.25)
        d.cord('Notch roll', 'piping', p[-1 if not collar else 0],.97)
        d.stitches(p[3:,-3]+[0.,0.,.55],5.7,.82)


def _pocket(d, side):
    t=np.linspace(0, 1, 15)[:,None]
    u=np.array([0.,1.,3.,6.,12.,17.,20.,22.,23.])[None,:]
    x=101.+50.*t+u*.947
    y=765.+126.*t-u*.33
    taper=_smooth(t/.12)*_smooth((1-t)/.12)
    h=np.array([1.,2.5,5.9,7.1,6.7,6.3,5.7,3.5,1.])[None,:]*taper+1.5
    p=_front(side*x,y,h)
    d.grid('Angled pocket welt','coat_dark',p,flip=side<0)
    d.cord('Pocket lip','piping',p[:,2],1.5)
    d.stitches(p[:,-3]+[0.,0.,.5],6.3)
    for row in (0,-1):
        d.cord('Pocket bar tacks','lapel',p[row]+[0.,0.,.45],1.65)


def _buttons(d):
    # Turned brass rim, darkened inset and raised centre. The caps sit on
    # separate cloth bases instead of intersecting the underlying garment.
    for y in (1071.,1022.,913.,834.,755.,676.,597.):
        x=8.5
        center=_front(x,y,3.0)
        theta=np.linspace(0,2*PI,17)[None,:]
        for name,mat,section in [
            ('Button foot','coat_dark',[(7.,-1.),(9.,.5),(8.,1.4)]),
            ('Button rim','brass',[(7.6,1.2),(7.9,2.5),(7.25,4.),(6.,4.4),(5.3,3.3)]),
            ('Button well','leather',[(5.3,3.3),(3.6,3.4)]),
            ('Button eye','brass',[(3.6,3.4),(2.7,4.4),(.15,4.7)])]:
            rad,z=np.asarray(section).T[:,:,None]
            ring=np.stack(np.broadcast_arrays(rad*COS(theta),rad*SIN(theta),z),-1)
            d.grid(name,mat,ring+center)


def build(add):
    d=_Draft()
    for side in (-1,1):
        _panels(d,side)
        _placket(d,side)
        _lapel(d,side)
        _pocket(d,side)
    _underlap(d)
    _buttons(d)
    d.send(add)


if __name__=='__main__':
    stats=[]
    def check(name,material,p,f,uv,poses):
        assert np.isfinite(p).all() and np.isfinite(uv).all()
        assert p.shape[1]==3 and uv.shape==(len(p),2)
        assert f.min()>=0 and f.max()<len(p)
        u,v,w=p[f].transpose(1,0,2)
        normal=np.cross(v-u,w-u)
        assert np.linalg.norm(normal,axis=1).min()>1.e-12, name
        waist=p[abs(p[:,1]-.973)<.018]
        if len(waist):
            r=(waist[:,0]/.19)**2+((waist[:,2]+.026)/.156)**2
            assert r.max()<1.001,(name,r.max())
        stats.append([len(p),len(f)])
    build(check)
    print('Coat parts:',len(stats),'vertices, triangles:',np.sum(stats,axis=0))
