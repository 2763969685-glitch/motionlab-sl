"""Check the v1.19 shoulder plates and v1.20 knee pads in socket space."""
from collections import Counter
import re

import numpy as np
from scipy.optimize import linear_sum_assignment
from scipy.spatial.transform import Rotation

from block_fit import TOL, gap
from clearance import parse_records
from neck import BASE

ARMS = ('ArmL', 'ArmR')
SHINS = ('ShinL', 'ShinR')
MIRROR = np.diag([-1., 1., 1.])


def solids(lines, label):
    rows = []
    excluded = {'blank': [i for i, line in enumerate(lines, 1) if not line.strip()], 'Text': []}
    for part in parse_records(lines):
        i = part['row']
        if part['kind'] == 'Text':
            excluded['Text'].append(i)
            continue
        part['line'] = lines[i - 1]
        part['quat'] = np.array(part['line'].split('|')[4:8], dtype=np.float32)
        assert np.isfinite(part['center']).all() and np.isfinite(part['size']).all(), (label, i)
        assert abs(np.linalg.norm(part['quat']) - 1.) < 1e-6, (label, i, 'non-unit quaternion')
        assert re.fullmatch('[0-9A-Fa-f]{6}', part['paint']), (label, i, 'invalid paint')
        rows.append(part)
    assert len(rows) + sum(map(len, excluded.values())) == len(lines)
    print('Excluded', label, excluded)
    return rows


def check_mirror(left, right):
    assert len(left) == len(right) > 0, ('mirrored cube counts', len(left), len(right))

    def matches(a, b):
        rot = MIRROR @ a['orientation'].as_matrix() @ MIRROR
        return (a['paint'] == b['paint']
                and np.max(abs(a['size'] - b['size'])) <= 1e-7
                and np.max(abs(MIRROR @ a['center'] - b['center'])) <= 1e-7
                and np.max(abs(rot - b['orientation'].as_matrix())) <= 1e-6)

    # One-to-one matching independent of row order, including repeated colours.
    cost = np.array([[int(not matches(a, b)) for b in right] for a in left])
    pairs = [(left[i]['row'], right[j]['row'])
             for i, j in zip(*linear_sum_assignment(cost)) if not cost[i, j]]
    assert len(pairs) == len(left), ('unmatched mirrors', [a['row'] for a in left],
                                      [b['row'] for b in right], 'matched', pairs)
    print('Mirrored cubes (L, R)', pairs)


def check_limb(arm, parts):
    sleeves = [p for p in parts if p['kind'] == 'Capsule']
    assert len(sleeves) == 1, (arm, 'expected one retained sleeve')
    # Match Plate.TransformScale and Suit.FindRoots, including float precision.
    first = parts[0]
    scale = first['size'].astype(np.float32)
    if first['kind'] == 'Capsule':
        scale[1] *= .5
    uniform = scale[0] == scale[1] == scale[2]
    for p in parts[1:]:
        assert uniform or abs(first['quat'] @ p['quat']) >= np.float32(.9999999), (
            arm, 'anisotropic parent with rotated child', first['row'], p['row'])

    # Walk from the sleeve. Two detached plates touching each other still fail.
    loose = {p['row']: p for p in parts if p['kind'] == 'Cube'}
    stack = sleeves.copy()
    while stack and loose:
        a = stack.pop()
        for i, b in list(loose.items()):
            if gap(a, b, np.zeros((1, 3)), Rotation.identity(1))[0] < TOL:
                stack.append(loose.pop(i))
    assert not loose, (arm, 'disconnected from sleeve', sorted(loose))
    print(arm, 'parent', first['row'], 'uniform' if uniform else 'aligned',
          'all connected to sleeve', sleeves[0]['row'])


def report(before, after, details, current):
    """Recount the reported row IDs directly from the source lines."""
    def group(line):
        fields = line.split('|')
        return fields[0], fields[-1]

    expected = tuple(Counter(map(group, raw.elements())) for raw in (before, after - before, after))
    kept, added = Counter(), Counter()
    retained_rows, new_rows = Counter(), Counter()
    for (socket, kind), (old_ids, new_ids) in sorted(details.items()):
        key = socket, kind
        assert all(group(current[i - 1]) == key for i in old_ids + new_ids)
        retained_rows.update(current[i - 1] for i in old_ids)
        new_rows.update(current[i - 1] for i in new_ids)
        kept[key], added[key] = len(old_ids), len(new_ids)
        total = expected[2][key]
        delta = total - kept[key] - added[key]
        assert (kept[key], added[key], delta) == (expected[0][key], expected[1][key], 0), key
        print(socket, kind, 'retained', kept[key], old_ids, 'added', added[key], new_ids,
              'total', total, 'delta', delta)
    assert retained_rows == before and new_rows == after - before
    assert (kept, added, kept + added) == expected
    delta = after.total() - kept.total() - added.total()
    assert kept.total() == before.total() and delta == 0
    print('Total retained', kept.total(), 'added', added.total(), 'solids', after.total(), 'delta', delta)


def validate(baseline, current, sockets=ARMS):
    old = solids(baseline, 'baseline')
    rows = solids(current, 'current')
    before = Counter(p['line'] for p in old)
    after = Counter(p['line'] for p in rows)
    assert not before - after, ('missing or edited original rows', before - after)
    assert Counter(s for s in baseline if s.endswith('|Text')) == Counter(
        s for s in current if s.endswith('|Text')), 'unexpected text change'
    palette = {s.split('|')[0] for s in (BASE / 'coats.txt').read_text('ascii').splitlines()[1:]}
    remaining = before.copy()
    details = {}
    cubes = {socket: [] for socket in sockets}
    for p in rows:
        key = p['socket'], p['kind']
        kept, added = details.setdefault(key, ([], []))
        if remaining[p['line']]:
            remaining[p['line']] -= 1
            kept.append(p['row'])
        else:
            assert p['socket'] in sockets and p['kind'] == 'Cube', ('unexpected addition', p['row'], key)
            assert p['paint'] in palette, ('unmapped paint', p['row'], p['paint'])
            cubes[p['socket']].append(p)
            added.append(p['row'])
    assert not +remaining
    check_mirror(*(cubes[socket] for socket in sockets))
    for socket in sockets:
        check_limb(socket, [p for p in rows if p['socket'] == socket])
        if socket in SHINS:
            pad, = cubes[socket]
            sleeve, = [p for p in rows if p['socket'] == socket and p['kind'] == 'Capsule']
            boot, = [p for p in rows if p['socket'] == 'Foot' + socket[-1]]
            assert pad['paint'] == boot['paint']
            assert np.allclose(pad['size'], [.106, .096, .042])
            offset = pad['center'] - sleeve['center']
            assert np.allclose(offset, [0, .071, .085])
            inset = (sleeve['size'][2] + pad['size'][2]) / 2 - offset[2]
            assert np.isclose(inset, .0035)
    report(before, after, details, current)


if __name__ == '__main__':
    shoulders = (BASE / 'tests' / 'suit-v1.19.txt').read_text('ascii').splitlines()
    validate((BASE / 'tests' / 'suit-v1.18.txt').read_text('ascii').splitlines(),
             shoulders, ARMS)
    knees = (BASE / 'tests' / 'suit-v1.20.txt').read_text('ascii').splitlines()
    validate(shoulders, knees, SHINS)
    current = (BASE / 'suit.txt').read_text('ascii').splitlines()
    # The chest revision must leave every earlier limb and the helmet intact.
    assert [r for r in current if not r.startswith('Chest|')] == [
        r for r in knees if not r.startswith('Chest|')]
