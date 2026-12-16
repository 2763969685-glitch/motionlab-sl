"""Estimate interference of the actual armour shells across simulated skeleton poses.

Supports mixed Cylinder, Capsule, Sphere and Cube armour. Overlapping layers on a common socket
are intentional and are not tested here. Text panels are checked separately
against their host surface (Cylinder tangent plane: 1.8 mm offset; Cube front
or back Z face: 3.5 mm offset). The simulated skeleton is only used to pose the
sockets, never as collision geometry.
"""
from collections import Counter, defaultdict
import csv
import re
from dataclasses import dataclass
from pathlib import Path
import sys
import numpy as np
from scipy.spatial import ConvexHull
from scipy.spatial.transform import Rotation
from neck import verify_seat

CYLINDER_TEXT_OFFSET = 0.0018
CUBE_TEXT_OFFSET = 0.0035
OVERLAP_LIMIT = 0.0005
NORMAL_DOT_MIN = 0.99999
RATIO_TOL = 1e-5
FACE_TOL = 1e-5
CUBE_GRID = 11
KIND_ORDER = ('Cube', 'Cylinder', 'Sphere', 'Capsule', 'Text')
PAIR_TYPES = tuple(f'{a}-{b}' for i,a in enumerate(KIND_ORDER[:-1]) for b in KIND_ORDER[:i+1])
CONTACT_EPS = 1e-8  # metres, well below block_fit's 1 micrometre tolerance
JOINTS = (('ArmL', 'ForeL'), ('ArmR', 'ForeR'),
          ('ThighL', 'ShinL'), ('ThighR', 'ShinR'))
MIN_JOIN = .003  # minimum diameter of a ball shared by the two facing end caps


def _cylinder_unit_samples():
    angles = np.arange(48) * 2 * np.pi / 48
    ring = np.column_stack([np.sin(angles), np.zeros(48), np.cos(angles)])
    return np.concatenate(
        [ring + [0, t, 0] for t in np.linspace(-1, 1, 5)]
        + [ring * r + [0, t, 0] for r in (0, .33, .67) for t in (-1, 1)]
    )


def _cube_unit_samples(grid=CUBE_GRID):
    axis = np.linspace(-1.0, 1.0, grid)
    chunks = []
    for fixed in range(3):
        a, b = [i for i in range(3) if i != fixed]
        A, B = np.meshgrid(axis, axis, indexing='ij')
        for sign in (-1.0, 1.0):
            face = np.zeros((A.size, 3), dtype=float)
            face[:, fixed] = sign
            face[:, a] = A.ravel()
            face[:, b] = B.ravel()
            chunks.append(face)
    return np.unique(np.concatenate(chunks), axis=0)


CYLINDER_UNIT = _cylinder_unit_samples()
CUBE_UNIT = _cube_unit_samples()
_az, _el = np.meshgrid(np.arange(48)*np.pi/24, np.arange(-11,12)*np.pi/24)
SPHERE_UNIT = np.vstack((np.stack((np.sin(_az)*np.cos(_el), np.sin(_el),
                                   np.cos(_az)*np.cos(_el)),axis=-1).reshape(-1,3),
                         [0,1,0], [0,-1,0]))
_tips = SPHERE_UNIT[SPHERE_UNIT[:,1]!=0].copy()
_tips[:,1] = (_tips[:,1]+np.sign(_tips[:,1]))*.5
_ring = SPHERE_UNIT[SPHERE_UNIT[:,1]==0]
CAPSULE_UNIT = np.vstack([_tips]+[_ring+[0,t,0] for t in np.linspace(-.5,.5,7)])
UNITS={'Cylinder':CYLINDER_UNIT,'Sphere':SPHERE_UNIT,'Cube':CUBE_UNIT,'Capsule':CAPSULE_UNIT}


@dataclass
class Solid:
    row: int
    socket: str
    kind: str
    center: np.ndarray
    orientation: Rotation
    half: np.ndarray
    origin: np.ndarray
    rot: np.ndarray
    radius: float
    samples: np.ndarray


@dataclass
class Label:
    row: int
    socket: str
    center: np.ndarray
    orientation: Rotation


def pair_type(kind_a, kind_b):
    return '-'.join(sorted((kind_a,kind_b), key=KIND_ORDER.index, reverse=True))


def load_frames(path):
    raw = defaultdict(list)
    times = defaultdict(list)
    with open(path, encoding='utf-8-sig', newline='') as f:
        rows = list(csv.reader(f))
    assert rows, 'poses.csv is empty'
    for row in rows[1:]:
        if not row:
            continue
        assert len(row) == 9, f'poses.csv malformed row: {row}'
        name = row[1].strip()
        assert name, 'poses.csv has an empty socket name'
        times[name].append(float(row[0]))
        raw[name].append([float(v) for v in row[2:]])
    frames = {k: np.array(v, dtype=float) for k, v in raw.items()}
    time_map = {k: np.array(v, dtype=float) for k, v in times.items()}
    assert frames, 'poses.csv has no pose rows'
    lengths = {k: len(v) for k, v in frames.items()}
    assert len(set(lengths.values())) == 1, f'pose group frame counts differ: {lengths}'
    first = next(iter(time_map))
    for k in time_map:
        assert np.allclose(time_map[k], time_map[first]), f'pose times differ for socket {k}'
    return frames, time_map


def parse_records(lines):
    records = []
    for row_no, line in enumerate(lines, 1):
        if not line.strip():
            continue
        fields = line.split('|')
        assert len(fields) == 13, f'suit.txt line {row_no}: expected 13 columns, got {len(fields)}'
        socket = fields[0]
        kind = fields[12]
        assert socket, f'suit.txt line {row_no}: empty socket'
        assert kind in KIND_ORDER, f'suit.txt line {row_no}: unknown kind {kind}'
        size = np.array([float(v) for v in fields[8:11]], dtype=float)
        assert np.all(size > 0), f'suit.txt line {row_no}: non-positive size {size}'
        records.append({
            'row': row_no,
            'socket': socket,
            'kind': kind,
            'center': np.array([float(v) for v in fields[1:4]], dtype=float),
            'orientation': Rotation.from_quat(np.array([float(v) for v in fields[4:8]], dtype=float)),
            'size': size,
            'paint': fields[11],
        })
    return records


def build_geometry(records, frames):
    solids = []
    labels = []
    for rec in records:
        if rec['kind'] == 'Text':
            labels.append(Label(rec['row'], rec['socket'], rec['center'], rec['orientation']))
            continue
        socket = rec['socket']
        assert socket in frames, f'Missing pose frames for socket {socket} (row {rec["row"]})'
        pose = frames[socket]
        assert pose.ndim == 2 and pose.shape[1] == 7, f'Bad pose shape for socket {socket}'
        local = rec['orientation']
        center = rec['center']
        half = rec['size'] * .5
        pose_r = Rotation.from_quat(pose[:, 3:])
        rot_r = pose_r * local
        origin = pose[:, :3] + pose_r.apply(center)
        rot = rot_r.as_matrix()
        unit = UNITS[rec['kind']]
        local_points = unit * half
        samples = local_points @ rot.transpose(0, 2, 1) + origin[:, None, :]
        solids.append(Solid(
            row=rec['row'], socket=socket, kind=rec['kind'], center=center,
            orientation=local, half=half, origin=origin, rot=rot,
            radius=float(np.linalg.norm(half)), samples=samples,
        ))
    return solids, labels


def point_depths(source_samples, target):
    p = (source_samples - target.origin[:, None, :]) @ target.rot
    h = target.half
    if target.kind in ('Sphere','Capsule'):
        if target.kind=='Capsule':
            # Distance to the central line segment in unit cap coordinates.
            p[...,1]=np.maximum(np.abs(p[...,1])-h[1]*.5,0)
            h=h*[1,.5,1]
        return (1-np.linalg.norm(p/h, axis=-1).min(axis=1))*min(h)
    if target.kind == 'Cylinder':
        side = (1 - np.hypot(p[..., 0] / h[0], p[..., 2] / h[2])) * min(h[0], h[2])
        cap = h[1] - np.abs(p[..., 1])
        return np.minimum(side, cap).max(axis=1)
    axis_depth = [
        h[0] - np.abs(p[..., 0]),
        h[1] - np.abs(p[..., 1]),
        h[2] - np.abs(p[..., 2]),
    ]
    return np.minimum.reduce(axis_depth).max(axis=1)


def projection_radius(kind, half, axes):
    """Support value along each local axis, including non-uniform scaling."""
    q = np.abs(axes) * half
    if kind == 'Cube':
        return q.sum(axis=-1)
    if kind == 'Cylinder':
        return q[..., 1] + np.hypot(q[..., 0], q[..., 2])
    if kind == 'Capsule':
        # A segment with endpoints at +/- full height / 4 plus an ellipsoid
        # whose Y radius is also full height / 4.
        q[..., 1] *= .5
        return q[..., 1] + np.linalg.norm(q, axis=-1)
    assert kind == 'Sphere'
    return np.linalg.norm(q, axis=-1)


def _cap_contact(upper, lower):
    """Bound a common ball inside both facing half-ellipsoids in each pose."""
    a, b = upper, lower
    ra, rb = (s.half * [1, .5, 1] for s in (a, b))
    na, nb = -a.rot[:, :, 1], b.rot[:, :, 1]
    delta = b.origin - a.origin
    # The opposite part must stay entirely on the joint side of each
    # centre plane. A folded-back shaft cannot qualify as a joint.
    def closest(n, offset, other):
        axes = (n[:, None, :] @ other.rot)[:, 0]
        return (n * offset).sum(axis=1) - projection_radius('Capsule', other.half, axes)

    clearance = np.minimum(closest(na, delta, b), closest(nb, -delta, a))
    # Choose the point between cap centres at equal normalized ellipsoid
    # radius. The smallest semiaxis converts radial slack into a lower
    # bound on Euclidean depth. Also clip the ball to each cap's equator.
    line = delta + nb * rb[1] - na * ra[1]
    da = np.linalg.norm((line[:, None, :] @ a.rot)[:, 0] / ra, axis=1)
    db = np.linalg.norm((line[:, None, :] @ b.rot)[:, 0] / rb, axis=1)
    t = np.divide(db, da + db, out=np.zeros_like(db), where=da + db > 0)
    radius = np.minimum.reduce(((1 - t * da) * min(ra),
                                (1 - (1 - t) * db) * min(rb),
                                t * (line * na).sum(axis=1),
                                (t - 1) * (line * nb).sum(axis=1)))
    return 2 * radius, clearance


def verify_joints(records, frames, times, solids=None):
    """Only the four exact, unique Capsule row pairs can qualify for a join."""
    sockets = {s for pair in JOINTS for s in pair}
    rows = [r for r in records if r['socket'] in sockets and r['kind'] == 'Capsule']
    assert Counter(r['socket'] for r in rows) == Counter(sockets), 'Need one Capsule per limb socket'
    assert all(re.fullmatch('[0-9a-fA-F]{6}', r['paint']) for r in rows), 'Invalid solid limb colour'
    if solids is None:
        solids, _ = build_geometry(rows, frames)
    parts = {s.socket: s for s in solids if s.socket in sockets and s.kind == 'Capsule'}
    joins = {}
    for upper, lower in JOINTS:
        a, b = parts[upper], parts[lower]
        diameter, clearance = _cap_contact(a, b)
        assert len(diameter) == len(times[upper]) == len(times[lower]) > 0
        for values, limit, check in ((diameter, MIN_JOIN, 'end-cap join'),
                                     (clearance, 0., 'shaft clearance')):
            j = int(values.argmin())
            assert np.all(np.isfinite(values)) and values[j] >= limit, (
                f'{upper}/{lower} {check} failed at frame {j}, {times[upper][j]:.2f}s, '
                f'{values[j]*1000:.3f} mm below required {limit*1000:.3f} mm')
        key = tuple(sorted((a.row, b.row)))
        joins[key] = (upper, lower, diameter, clearance, times[upper])
    assert len(joins) == len(JOINTS)
    return joins


def report_joints(joins, pair_rows, frame_count):
    counts = Counter(tuple(sorted(pair)) for pair in pair_rows)
    assert {key: counts[key] for key in joins} == {key: 1 for key in joins}
    actual = 0
    for (i, j), (upper, lower, diameter, clearance, times) in joins.items():
        valid = int(np.count_nonzero((diameter >= MIN_JOIN) & (clearance >= 0)))
        assert valid == frame_count == len(diameter)
        actual += valid
        k = int(diameter.argmin())
        print(f'JOINT_ROW|{upper}|{lower}|{i}|{j}|{frame_count}|{valid}|{frame_count-valid}|'
              f'{diameter[k]*1000:.3f}|{times[k]:.2f}|{min(clearance)*1000:.3f}')
    expected = len(JOINTS) * frame_count
    assert actual == expected
    print(f'JOINT_TOTAL|{len(joins)}|{expected}|{actual}|{expected-actual}')


def _support(kind, half, rot, axes):
    """World offsets of extreme points along the supplied world directions."""
    local = axes @ rot
    if kind == 'Cube':
        return (np.sign(local) * half) @ rot.T
    segment = {'Cylinder': half[1], 'Capsule': half[1] * .5, 'Sphere': 0.}[kind]
    radii = half.copy()
    radii[1] -= segment
    q = local * radii
    length = np.linalg.norm(q, axis=1, keepdims=True)
    points = np.divide(q * radii, length, out=np.zeros_like(q), where=length > 0)
    points[:, 1] += np.sign(local[:, 1]) * segment
    return points @ rot.T


def _closest_plane(points):
    """Normal and signed distance from the inscribed polytope to the origin."""
    hull = ConvexHull(points)
    planes = hull.equations
    face = planes[planes[:, 3].argmax()]
    normal, offset = face[:3], face[3]
    if offset <= 0 or np.max(planes[:, :3] @ (-offset * normal) + planes[:, 3]) < 1e-13:
        return normal[None, :], offset
    # Outside and projecting beyond the face. The nearest point lies on an
    # edge (possibly at a vertex), so a face normal alone can miss a gap.
    triangles = points[hull.simplices]
    start = triangles.reshape(-1, 3)
    edge = np.roll(triangles, 1, axis=1).reshape(-1, 3) - start
    u = -np.sum(start * edge, axis=1) / np.sum(edge * edge, axis=1)
    nearest = start + np.clip(u, 0, 1)[:, None] * edge
    distance = np.linalg.norm(nearest, axis=1)
    i = distance.argmin()
    return -nearest[i:i+1] / distance[i], distance[i]


def _refine_contact(a, b, delta, axes, lower):
    """Refine ambiguous SAT contacts using an inscribed Minkowski polytope.

    Each exact support plane gives a conservative separating margin. Once
    the origin is inside the hull of the support points, its closest face
    also bounds penetration from below. Expand towards the closest face
    until the sign and depth are resolved, including between sample rings.
    """
    axes = np.vstack((axes, -axes))
    points = _support(*a, axes) + _support(*b, axes) - delta
    for step in range(128):
        normal, offset = _closest_plane(points)
        point = _support(*a, normal) + _support(*b, normal) - delta
        lower = max(lower, -float(np.sum(normal * point)))
        if offset - lower <= CONTACT_EPS:
            return lower
        # A deep, nearly concentric intersection may have an entire ring
        # of equally close faces. Both bounds already prove interference.
        if step >= 32 and offset < -OVERLAP_LIMIT:
            return lower
        points = np.vstack((points, point))
    raise AssertionError(f'Unresolved contact: {lower} to {offset} m')


def rounded_gaps(kind_a, half_a, ra, kind_b, half_b, rb, delta, refine=0.):
    """Conservative margins for arrays of rotations and centre differences."""
    ra = np.broadcast_to(ra, (len(delta), 3, 3))
    rb = np.broadcast_to(rb, ra.shape)
    xa, xb = ra.transpose(0, 2, 1), rb.transpose(0, 2, 1)
    edge = np.cross(xa[:, :, None, :], xb[:, None, :, :]).reshape(len(delta), 9, 3)
    axes = np.concatenate((xa, xb, edge, delta[:, None, :]), axis=1)
    lengths = np.linalg.norm(axes, axis=-1)
    valid = lengths > 1e-10
    axes /= np.where(valid, lengths, 1.)[..., None]
    margins = (np.abs(np.einsum('nij,nj->ni', axes, delta))
               - projection_radius(kind_a, half_a, axes @ ra)
               - projection_radius(kind_b, half_b, axes @ rb))
    result = np.where(valid, margins, -np.inf).max(axis=1)
    for i in np.flatnonzero(result <= refine):
        result[i] = _refine_contact(
            (kind_a, half_a, ra[i]), (kind_b, half_b, rb[i]),
            delta[i], axes[i, valid[i]], result[i],
        )
    return result


def penetration_between(a, b):
    if 'Capsule' in (a.kind, b.kind):
        margins = rounded_gaps(a.kind, a.half, a.rot, b.kind, b.half, b.rot, a.origin - b.origin)
        frame = int(margins.argmin())
        return max(0., -float(margins[frame])), frame, 'convex-support'
    a_in_b = point_depths(a.samples, b)
    b_in_a = point_depths(b.samples, a)
    per_frame = np.maximum(a_in_b, b_in_a)
    frame = int(per_frame.argmax())
    depth = float(per_frame[frame])
    direction = 'a-in-b' if a_in_b[frame] >= b_in_a[frame] else 'b-in-a'
    return max(0.0, depth), frame, direction


def text_matches(label, solids):
    # The local -Z of each printed text plane must face away from its host surface.
    normal = label.orientation.apply([0, 0, -1])
    matches = []
    for solid in solids:
        if solid.socket != label.socket:
            continue
        half = solid.half
        if solid.kind in ('Sphere','Capsule'):
            continue  # No flat graphics mounted on rounded shells.
        if solid.kind == 'Cylinder':
            v = solid.orientation.inv().apply(
                label.center - solid.center - CYLINDER_TEXT_OFFSET * normal
            )
            ratio = np.hypot(v[0] / half[0], v[2] / half[2])
            if abs(v[1]) >= half[1] or abs(ratio - 1) > RATIO_TOL:
                continue
            n = np.array([v[0], 0.0, v[2]]) / (half * half)
            n = n / np.linalg.norm(n)
            dot = float(np.dot(solid.orientation.apply(n), normal))
            if dot > NORMAL_DOT_MIN:
                matches.append({
                    'host_row': solid.row, 'host_kind': 'Cylinder', 'face': 'ellipse',
                    'offset_mm': CYLINDER_TEXT_OFFSET * 1000, 'dot': dot,
                })
            continue
        # Cube: the panel sits 3.5 mm outside either Z face, facing outward.
        v = solid.orientation.inv().apply(
            label.center - solid.center - CUBE_TEXT_OFFSET * normal
        )
        if abs(abs(v[2]) - half[2]) > FACE_TOL:
            continue
        if abs(v[0]) > half[0] + FACE_TOL or abs(v[1]) > half[1] + FACE_TOL:
            continue
        sign = 1.0 if v[2] >= 0 else -1.0
        face_normal = np.array([0.0, 0.0, sign])
        dot = float(np.dot(solid.orientation.apply(face_normal), normal))
        if dot > NORMAL_DOT_MIN:
            matches.append({
                'host_row': solid.row, 'host_kind': 'Cube', 'face': '+Z' if sign > 0 else '-Z',
                'offset_mm': CUBE_TEXT_OFFSET * 1000, 'dot': dot,
            })
    return matches


def analyze(records, frames, times=None):
    assert frames, 'No pose frames available'
    lengths = {k: len(v) for k, v in frames.items()}
    assert len(set(lengths.values())) == 1, f'pose group frame counts differ: {lengths}'
    frame_count = next(iter(lengths.values()))
    if times is None:
        times = {k: np.arange(frame_count, dtype=float) * .05 for k in frames}

    solids, labels = build_geometry(records, frames)
    joins = verify_joints(records, frames, times, solids)
    seat = verify_seat(records, frames)
    raw_solid = [r for r in records if r['kind'] != 'Text']
    raw_text = [r for r in records if r['kind'] == 'Text']
    assert len(solids) == len(raw_solid), f'solid record count {len(raw_solid)} vs built {len(solids)}'
    assert len(labels) == len(raw_text), f'text record count {len(raw_text)} vs built {len(labels)}'
    assert len(solids) + len(labels) == len(records), 'classified records do not cover suit rows'

    raw_groups = Counter((r['socket'], r['kind']) for r in records)
    actual_groups = Counter(
        [(s.socket, s.kind) for s in solids] + [(l.socket, 'Text') for l in labels]
    )
    group_keys = sorted(
        set(raw_groups) | set(actual_groups),
        key=lambda k: (k[0], KIND_ORDER.index(k[1]), k[1]),
    )
    record_groups = []
    for key in group_keys:
        expected = raw_groups.get(key, 0)
        actual = actual_groups.get(key, 0)
        delta = expected - actual
        assert delta == 0, f'record group {key}: expected {expected}, actual {actual}, delta {delta}'
        record_groups.append({
            'socket': key[0], 'kind': key[1],
            'expected': expected, 'actual': actual, 'delta': delta,
        })

    raw_kinds = Counter(r['kind'] for r in records)
    actual_kinds = Counter([s.kind for s in solids] + ['Text'] * len(labels))
    kind_counts = []
    for kind in KIND_ORDER:
        expected = raw_kinds.get(kind, 0)
        actual = actual_kinds.get(kind, 0)
        delta = expected - actual
        assert delta == 0, f'record kind {kind}: expected {expected}, actual {actual}, delta {delta}'
        kind_counts.append({
            'kind': kind, 'expected': expected, 'actual': actual, 'delta': delta,
        })
    total_record_expected = len(records)
    total_record_actual = sum(g['actual'] for g in record_groups)
    total_record_delta = total_record_expected - total_record_actual
    assert total_record_delta == 0, (
        f'record total: expected {total_record_expected}, actual {total_record_actual}, '
        f'delta {total_record_delta}'
    )
    assert total_record_actual == len(solids) + len(labels), 'group sum does not match built objects'

    text_records = []
    for label in labels:
        matches = text_matches(label, solids)
        assert matches, f'Text panel row {label.row} socket {label.socket} has no valid host surface'
        host_kinds = {m['host_kind'] for m in matches}
        assert len(host_kinds) == 1, (
            f'Text panel row {label.row} socket {label.socket} matches multiple host kinds '
            f'{sorted(host_kinds)}'
        )
        best = max(matches, key=lambda m: m['dot'])
        text_records.append({
            'row': label.row, 'socket': label.socket, 'host_kind': best['host_kind'],
            'host_row': best['host_row'], 'face': best['face'],
            'offset_mm': best['offset_mm'], 'dot': best['dot'], 'matches': len(matches),
        })
    text_group_counts = Counter(r['host_kind'] for r in text_records)
    text_groups = [
        {'host_kind': k, 'actual': text_group_counts.get(k, 0)}
        for k in ('Cylinder', 'Cube')
    ]
    text_expected = len(raw_text)
    text_actual = len(text_records)
    text_delta = text_expected - text_actual
    assert text_delta == 0, f'text total: expected {text_expected}, actual {text_actual}, delta {text_delta}'
    assert sum(g['actual'] for g in text_groups) == text_actual, 'text group sum mismatch'

    raw_pair_counts = Counter()
    raw_same_socket = Counter()
    for i, a in enumerate(raw_solid):
        for b in raw_solid[i + 1:]:
            t = pair_type(a['kind'], b['kind'])
            if a['socket'] == b['socket']:
                raw_same_socket[t] += 1
                continue
            raw_pair_counts[t] += 1
    assert sum(raw_pair_counts.values()) + sum(raw_same_socket.values()) == (
        len(raw_solid) * (len(raw_solid) - 1) // 2
    ), 'raw solid pair partition mismatch'

    pair_records = []
    excluded_same_socket = Counter()
    for i, a in enumerate(solids):
        for b in solids[i + 1:]:
            t = pair_type(a.kind, b.kind)
            if a.socket == b.socket:
                excluded_same_socket[t] += 1
                continue
            distance = float(np.linalg.norm(a.origin - b.origin, axis=1).min())
            key = tuple(sorted((a.row, b.row)))
            if key in joins:
                # A shared ball certifies at least its diameter of penetration.
                diameters = joins[key][2]
                frame = int(diameters.argmax())
                max_m, direction, evaluated = float(diameters[frame]), 'end-cap-ball', True
            elif distance > a.radius + b.radius:
                max_m, frame, direction, evaluated = 0.0, 0, None, False
            else:
                max_m, frame, direction = penetration_between(a, b)
                evaluated = True
            pair_records.append({
                'joint': key in joins or key in seat,
                'type': t, 'a': a, 'b': b, 'max_m': max_m, 'frame': frame,
                'time': float(times[a.socket][frame]), 'direction': direction,
                'evaluated': evaluated,
            })
    assert excluded_same_socket == raw_same_socket, (
        f'same-socket exclusion mismatch: raw {dict(raw_same_socket)}, '
        f'actual {dict(excluded_same_socket)}'
    )

    actual_pair_counts = Counter(r['type'] for r in pair_records)
    pair_groups = []
    for t in PAIR_TYPES:
        expected = raw_pair_counts.get(t, 0)
        actual = actual_pair_counts.get(t, 0)
        delta = expected - actual
        assert delta == 0, f'pair group {t}: expected {expected}, actual {actual}, delta {delta}'
        recs = [r for r in pair_records if r['type'] == t]
        ordinary = [r for r in recs if not r['joint']]
        overlaps = [r for r in ordinary if r['max_m'] > OVERLAP_LIMIT]
        deepest = max(ordinary, key=lambda r: r['max_m'], default=None)
        pair_groups.append({
            'type': t, 'expected': expected, 'actual': actual, 'delta': delta,
            'evaluated': sum(1 for r in recs if r['evaluated']),
            'bounding_skip': sum(1 for r in recs if not r['evaluated']),
            'overlaps': len(overlaps),
            'max_mm': (deepest['max_m'] * 1000 if deepest else 0.0),
            'max_time': (deepest['time'] if deepest else 0.0),
        })
    pair_expected_total = sum(raw_pair_counts.values())
    pair_actual_total = len(pair_records)
    pair_delta = pair_expected_total - pair_actual_total
    assert pair_delta == 0, (
        f'pair total: expected {pair_expected_total}, actual {pair_actual_total}, delta {pair_delta}'
    )
    assert pair_actual_total + sum(excluded_same_socket.values()) == (
        len(solids) * (len(solids) - 1) // 2
    ), 'solid pair partition mismatch'
    assert sum(r['joint'] for r in pair_records) == len(joins) + len(seat)
    overlaps = [r for r in pair_records if not r['joint'] and r['max_m'] > OVERLAP_LIMIT]
    assert sum(g['actual'] for g in pair_groups) == pair_actual_total
    assert sum(g['overlaps'] for g in pair_groups) == len(overlaps)
    assert all(g['evaluated'] + g['bounding_skip'] == g['actual'] for g in pair_groups)
    assert {(r['a'].row, r['b'].row) for r in pair_records} == {
        (a['row'], b['row']) for i, a in enumerate(raw_solid)
        for b in raw_solid[i+1:] if a['socket'] != b['socket']
    }

    return {
        'frame_count': frame_count,
        'pose_groups': len(frames),
        'records': len(records),
        'record_groups': record_groups,
        'kind_counts': kind_counts,
        'record_total': {
            'expected': total_record_expected, 'actual': total_record_actual,
            'delta': total_record_delta,
        },
        'solids': solids,
        'labels': labels,
        'samples_per_cylinder': len(CYLINDER_UNIT),
        'samples_per_cube': len(CUBE_UNIT),
        'samples_per_sphere': len(SPHERE_UNIT),
        'samples_per_capsule': len(CAPSULE_UNIT),
        'text_records': text_records,
        'text_groups': text_groups,
        'text_total': {
            'expected': text_expected, 'actual': text_actual, 'delta': text_delta,
        },
        'pair_groups': pair_groups,
        'pair_records': pair_records,
        'joins': joins,
        'pair_total': {
            'expected': pair_expected_total, 'actual': pair_actual_total,
            'delta': pair_delta, 'overlaps': len(overlaps),
        },
        'same_socket_pairs': sum(excluded_same_socket.values()),
        'raw_text_count': len(raw_text),
        'overlaps': overlaps,
    }


def report(result):
    print(
        f'Pose groups {result["pose_groups"]} frames per group {result["frame_count"]} '
        f'raw rows {result["records"]}'
    )
    print(
        f'Samples: cylinders {result["samples_per_cylinder"]}, '
        f'cubes {result["samples_per_cube"]}, spheres {result["samples_per_sphere"]}, '
        f'capsules {result["samples_per_capsule"]}'
    )
    for g in result['record_groups']:
        print(
            f'RECORD_GROUP|{g["socket"]}|{g["kind"]}|'
            f'{g["expected"]}|{g["actual"]}|{g["delta"]}'
        )
    for g in result['kind_counts']:
        print(
            f'RECORD_KIND|{g["kind"]}|{g["expected"]}|{g["actual"]}|{g["delta"]}'
        )
    rt = result['record_total']
    print(f'RECORD_TOTAL|{rt["expected"]}|{rt["actual"]}|{rt["delta"]}')
    for r in result['text_records']:
        print(
            f'TEXT_ROW|{r["row"]}|{r["socket"]}|{r["host_kind"]}|{r["face"]}|'
            f'{r["offset_mm"]:.1f}|{r["dot"]:.6f}|{r["matches"]}'
        )
    for g in result['text_groups']:
        print(f'TEXT_GROUP|{g["host_kind"]}|{g["actual"]}')
    tt = result['text_total']
    print(f'TEXT_TOTAL|{tt["expected"]}|{tt["actual"]}|{tt["delta"]}')
    print(f'EXCLUDED|same_socket_solid_pairs|{result["same_socket_pairs"]}')
    print(f'EXCLUDED|text_rows_from_penetration|{result["raw_text_count"]}')
    print('EXCLUDED|simulated_body|pose_skeleton_not_collision_geometry')
    report_joints(result['joins'], ((r['a'].row, r['b'].row) for r in result['pair_records']),
                  result['frame_count'])
    for g in result['pair_groups']:
        print(
            f'PAIR_GROUP|{g["type"]}|{g["expected"]}|{g["actual"]}|{g["delta"]}|'
            f'{g["evaluated"]}|{g["bounding_skip"]}|{g["overlaps"]}|'
            f'{g["max_mm"]:.3f}|{g["max_time"]:.2f}'
        )
    pt = result['pair_total']
    print(
        f'PAIR_TOTAL|{pt["expected"]}|{pt["actual"]}|{pt["delta"]}|{pt["overlaps"]}'
    )
    for rec in result['overlaps']:
        a, b = rec['a'], rec['b']
        print(
            f'overlap (rows {a.row},{b.row}; {a.socket}/{a.kind},{b.socket}/{b.kind}) '
            f'mm={rec["max_m"] * 1000:.2f} time={rec["time"]:.2f} direction={rec["direction"]}'
        )


def main(base=None):
    base = Path(base) if base is not None else Path(__file__).resolve().parents[1]
    frames, times = load_frames(base / 'tests' / 'poses.csv')
    records = parse_records((base / 'suit.txt').read_text(encoding='utf-8').splitlines())
    result = analyze(records, frames, times)
    report(result)
    if result['overlaps']:
        detail = ', '.join(
            f'rows {r["a"].row}/{r["b"].row} {r["max_m"] * 1000:.2f} mm at {r["time"]:.2f} s'
            for r in result['overlaps']
        )
        raise AssertionError(f'Cross-socket overlap above 0.5 mm: {detail}')
    cyl_text = next(g['actual'] for g in result['text_groups'] if g['host_kind'] == 'Cylinder')
    cube_text = next(g['actual'] for g in result['text_groups'] if g['host_kind'] == 'Cube')
    pair_summary = ', '.join(
        f'{g["type"]}={g["actual"]}' for g in result['pair_groups']
    )
    print(
        f'PASS: {len(result["labels"])} surface panels '
        f'({cyl_text} cylinder at 1.8 mm, {cube_text} cube at 3.5 mm); '
        f'{result["pair_total"]["actual"]} cross-socket solid pairs checked '
        f'({pair_summary}); helmet seat and four limb joins checked, no other overlap above 0.5 mm.'
    )
    return result


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else None)
