"""Check Cube/Cylinder/Capsule pairs, including thin markings and edge contacts."""
from collections import Counter
from itertools import combinations
from scipy.spatial.transform import Rotation
from clearance import load_frames, parse_records, pair_type, projection_radius, rounded_gaps
from clearance import verify_joints, report_joints
from neck import BASE, gap as box_gap, verify_seat
import numpy as np

KINDS = ('Cube', 'Cylinder', 'Capsule')
TOL = 1e-6  # metres


def _axes(part, rot, sides):
    """Unique face normals and edge directions of a box or tangent prism."""
    if part['kind'] == 'Cube':
        return rot.T, rot.T
    assert part['kind'] == 'Cylinder'
    # Scale a regular polygon to the X/Z ellipse. Opposite faces share an axis.
    angle = np.arange(sides // 2) * (2 * np.pi / sides)
    radial = np.column_stack((np.cos(angle), np.zeros_like(angle), np.sin(angle)))
    normals = radial / part['size']
    normals /= np.linalg.norm(normals, axis=1)[:, None]
    up = [0., 1., 0.]
    return np.vstack((up, normals)) @ rot.T, np.vstack((up, np.cross(up, normals))) @ rot.T


def _radius(part, axes):
    """Exact projection half-widths in the part's local coordinates."""
    return projection_radius(part['kind'], part['size'] * .5, axes)


def gap(a, b, centers, orient):
    """Conservative separating margins. Refine potential curved contacts."""
    assert a['kind'] in KINDS and b['kind'] in KINDS
    if 'Capsule' in (a['kind'], b['kind']):
        return rounded_gaps(
            a['kind'], a['size'] * .5, (orient * a['orientation']).as_matrix(),
            b['kind'], b['size'] * .5, b['orientation'].as_matrix(),
            centers + orient.apply(a['center']) - b['center'], refine=TOL,
        )
    result = box_gap(a, b, centers, orient)
    if a['kind'] == b['kind'] == 'Cube':
        return result
    for i in np.flatnonzero(result <= TOL):
        t = centers[i] + orient[i].apply(a['center']) - b['center']
        ra = (orient[i] * a['orientation']).as_matrix()
        rb = b['orientation'].as_matrix()
        for sides in (64, 1024):
            na, ea = _axes(a, ra, sides)
            nb, eb = _axes(b, rb, sides)
            edges = np.cross(ea[:, None], eb).reshape(-1, 3)
            axes = np.vstack((na, nb, edges))
            axes = axes[np.linalg.norm(axes, axis=1) > 1e-10]
            axes /= np.linalg.norm(axes, axis=1)[:, None]
            sep = np.abs(axes @ t) - _radius(a, axes @ ra) - _radius(b, axes @ rb)
            result[i] = max(result[i], sep.max())
            # Refine grazing cases within the circumscribed prisms' radial excess.
            radii = sum(max(p['size'][0], p['size'][2]) / 2
                        for p in (a, b) if p['kind'] == 'Cylinder')
            if result[i] > TOL or result[i] < -TOL - radii * (1 / np.cos(np.pi / sides) - 1):
                break
    return result


def validate(filename='poses.csv'):
    records=parse_records((BASE/'suit.txt').read_text('ascii').splitlines())
    rows=[r for r in records if r['kind'] != 'Text']
    poses,times=load_frames(BASE/'tests'/filename)
    joins=verify_joints(records,poses,times)
    contacts=set(joins) | verify_seat(records,poses)
    assert all(r['kind'] in KINDS for r in rows)
    coords={}
    details=[]
    local=[]
    for a,b in combinations(rows,2):
        sa,sb=a['socket'],b['socket']
        if sa==sb:
            local.append((a,b))
            continue
        if (sa,sb) not in coords:
            inverse=Rotation.from_quat(poses[sb][:,3:]).inv()
            coords[sa,sb]=(inverse.apply(poses[sa][:,:3]-poses[sb][:,:3]),
                           inverse*Rotation.from_quat(poses[sa][:,3:]))
        key=tuple(sorted((a['row'],b['row'])))
        # For intentional joins, record the certified overlap lower bound.
        d=-joins[key][2] if key in joins else gap(a,b,*coords[sa,sb])
        j=int(np.argmin(d))
        details.append((float(d[j]*1000),a['row'],b['row'],sa,sb,times[sa][j]))
    by_socket=Counter(r['socket'] for r in rows)
    counts=Counter(tuple(sorted((sa,sb))) for _,_,_,sa,sb,_ in details)
    expected={tuple(sorted((sa,sb))):by_socket[sa]*by_socket[sb] for sa,sb in combinations(by_socket,2)}
    assert counts==expected and sum(counts.values())==len(details)==sum(expected.values())
    assert len(local)+len(details)==len(rows)*(len(rows)-1)//2
    kinds={r['row']: r['kind'] for r in rows}
    actual=Counter(pair_type(kinds[i], kinds[j]) for _,i,j,*_ in details)
    expected_types=Counter(pair_type(a['kind'], b['kind']) for a,b in combinations(rows,2)
                           if a['socket'] != b['socket'])
    assert actual==expected_types and sum(actual.values())==len(details)
    assert {(i,j) for _,i,j,*_ in details} == {
        (a['row'],b['row']) for a,b in combinations(rows,2) if a['socket'] != b['socket']
    }
    report_joints(joins, ((i,j) for _,i,j,*_ in details), len(next(iter(poses.values()))))
    ordinary=[r for r in details if tuple(sorted(r[1:3])) not in contacts]
    assert len(ordinary)+len(contacts)==len(details)
    print('Solid SAT:',filename,len(details),'pairs, excluded same-socket',len(local),
          'text rows',len(records)-len(rows),'delta',sum(expected.values())-len(details),
          'by type',dict(actual),'closest outside joints:',min(ordinary,default=None))
    collisions=[r for r in ordinary if r[0] < -TOL*1000]
    assert not collisions,collisions
    # On a single socket, attached plates may intersect by design. Every part
    # must touch another same-socket solid unless it is a singleton.
    linked=set()
    for a,b in local:
        if gap(a,b,np.zeros((1,3)),Rotation.from_quat([[0,0,0,1]]))[0]<TOL:
            linked.update([a['row'],b['row']])
    loose=[r['row'] for r in rows if by_socket[r['socket']]>1 and r['row'] not in linked]
    assert not loose,loose
    return details

if __name__=='__main__':
    validate()
    validate('poses-far.csv')
