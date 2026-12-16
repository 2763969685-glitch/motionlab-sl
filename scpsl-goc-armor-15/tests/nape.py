"""Standing head-vs-arm regression sweep for the helmet and nape.

Uses the first (standing) frame of tests/poses.csv, the Fit.cs head centre
offset (yaw * (0, 0, .025)), and tests/block_fit.py's SAT gap(). All
solid pairs between Head and ArmL/ArmR are evaluated; same-socket pairs
and all other sockets are excluded.
"""
from collections import Counter
from itertools import product
import numpy as np
from scipy.spatial.transform import Rotation

from clearance import CONTACT_EPS, load_frames, pair_type, parse_records
from block_fit import gap
from neck import BASE, sweep_gaps

STEP_DEG = 1
YAW_MIN, YAW_MAX = -75, 75
PITCH_MIN, PITCH_MAX = -85, 85
FIT_HEAD_OFFSET = np.array([0.0, 0.0, 0.025])
SIDES = (('L', 'ArmL'), ('R', 'ArmR'))


def make_sweep(poses):
    yaw_axis = np.arange(YAW_MIN, YAW_MAX + STEP_DEG, STEP_DEG, dtype=float)
    pitch_axis = np.arange(PITCH_MIN, PITCH_MAX + STEP_DEG, STEP_DEG, dtype=float)
    yaw_grid, pitch_grid = np.meshgrid(yaw_axis, pitch_axis, indexing='ij')
    yaw = yaw_grid.ravel()
    pitch = pitch_grid.ravel()

    head0 = poses['Head'][0]
    bone_head = head0[:3] - FIT_HEAD_OFFSET
    yaw_rot = Rotation.from_euler('y', yaw[:, None], degrees=True)
    head_rot = Rotation.from_euler('YX', np.column_stack((yaw, np.minimum(pitch, 35))), degrees=True)
    head_centers = bone_head + yaw_rot.apply(FIT_HEAD_OFFSET)

    rest = int(np.flatnonzero((yaw == 0) & (pitch == 0))[0])
    assert np.allclose(head_centers[rest], head0[:3], atol=1e-12)
    assert np.allclose(head_rot[rest].as_matrix(), np.eye(3), atol=1e-12)
    return yaw, pitch, head_rot, head_centers


def side_details(side, socket, rows, poses, yaw, pitch, head_rot, head_centers):
    head = [r for r in rows if r['socket'] == 'Head']
    arms = [r for r in rows if r['socket'] == socket]
    assert head and arms, f'missing rows for Head or {socket}'

    arm0 = poses[socket][0]
    arm_rot = Rotation.from_quat(arm0[3:])
    inverse = arm_rot.inv()
    centers = inverse.apply(head_centers - arm0[:3])
    orient = inverse * head_rot
    details = []
    for head_part, arm_part in product(head, arms):
        sep = sweep_gaps(gap, head_part, arm_part, centers, orient)
        assert len(sep) == len(yaw) and np.all(np.isfinite(sep))
        i = int(np.argmin(sep))
        margin = float(sep[i])
        kind = pair_type(head_part['kind'], arm_part['kind'])
        if 'Capsule' in kind and abs(margin) <= CONTACT_EPS:
            margin = 0.  # unresolved numerical noise at tangency
        details.append({
            'side': side,
            'socket': socket,
            'type': kind,
            'head_row': head_part['row'],
            'arm_row': arm_part['row'],
            'margin_mm': margin * 1000.0,
            'yaw': int(round(float(yaw[i]))),
            'pitch': int(round(float(pitch[i]))),
        })
    return details


def pair_accounting(rows, valid_count):
    total = len(rows) * (len(rows) - 1) // 2
    counts = Counter(r['socket'] for r in rows)
    same_socket = sum(n * (n - 1) // 2 for n in counts.values())
    cross_socket = total - same_socket
    target_cross = counts['Head'] * (counts['ArmL'] + counts['ArmR'])
    other_parts = cross_socket - target_cross
    assert valid_count == target_cross and other_parts >= 0
    accounting_diff = total - (valid_count + other_parts + same_socket)
    assert accounting_diff == 0
    return {
        'total': total,
        'cross_socket': cross_socket,
        'same_socket': same_socket,
        'other_parts': other_parts,
        'accounting_diff': accounting_diff,
    }


def summarize(details, rows):
    head_rows = {r['row'] for r in rows if r['socket'] == 'Head'}
    arm_rows = {
        side: {r['row'] for r in rows if r['socket'] == socket}
        for side, socket in SIDES
    }
    expected = {
        (head_row, arm_row)
        for head_row in head_rows
        for side, _ in SIDES
        for arm_row in arm_rows[side]
    }
    keys = [(d['head_row'], d['arm_row']) for d in details]
    assert len(keys) == len(set(keys)) == len(expected)
    assert set(keys) == expected
    assert all(d['side'] in ('L', 'R') for d in details)

    left = [d for d in details if d['side'] == 'L']
    right = [d for d in details if d['side'] == 'R']
    count_diff = len(details) - (len(left) + len(right))
    assert count_diff == 0
    assert len(left) == len(head_rows) * len(arm_rows['L'])
    assert len(right) == len(head_rows) * len(arm_rows['R'])
    assert len(details) == len(head_rows) * (len(arm_rows['L']) + len(arm_rows['R']))

    groups = {}
    for side, subset in (('L', left), ('R', right)):
        socket = dict(SIDES)[side]
        assert all(d['socket'] == socket and d['arm_row'] in arm_rows[side] for d in subset)
        by_type = Counter(d['type'] for d in subset)
        expected_types = Counter(
            pair_type(h['kind'], a['kind']) for h, a in product(rows, rows)
            if h['socket'] == 'Head' and a['socket'] == socket
        )
        assert by_type == expected_types and sum(by_type.values()) == len(subset)
        best = min(subset, key=lambda d: (d['margin_mm'], d['yaw'], d['pitch'], d['head_row'], d['arm_row']))
        groups[side] = {'count': len(subset), 'best': best, 'by_type': dict(by_type)}
    overall = min(details, key=lambda d: (d['margin_mm'], d['yaw'], d['pitch'], d['head_row'], d['arm_row']))
    min_diff = overall['margin_mm'] - min(
        groups['L']['best']['margin_mm'], groups['R']['best']['margin_mm']
    )
    assert abs(min_diff) < 1e-12
    collisions = [d for d in details if d['margin_mm'] < 0.0]
    return groups, overall, collisions, count_diff, min_diff


def main():
    records = parse_records((BASE / 'suit.txt').read_text('ascii').splitlines())
    rows = [r for r in records if r['kind'] != 'Text']
    poses, _ = load_frames(BASE / 'tests' / 'poses.csv')
    assert 'Head' in poses and all(socket in poses for _, socket in SIDES)
    yaw, pitch, head_rot, head_centers = make_sweep(poses)

    details = []
    for side, socket in SIDES:
        details.extend(
            side_details(side, socket, rows, poses, yaw, pitch, head_rot, head_centers)
        )

    groups, overall, collisions, count_diff, min_diff = summarize(details, rows)
    accounting = pair_accounting(rows, len(details))

    print(
        f'Head-vs-arm sweep: step={STEP_DEG} deg, yaw={YAW_MIN}..{YAW_MAX}, '
        f'camera pitch={PITCH_MIN}..{PITCH_MAX}, poses={len(yaw)}, pairs={len(details)}, '
        f'checks={len(yaw) * len(details)}'
    )
    for side, _ in SIDES:
        best = groups[side]['best']
        state = 'INTERSECT' if best['margin_mm'] < 0.0 else 'clear'
        print(
            f"{side} ({best['socket']}): pairs={groups[side]['count']}, "
            f"min={best['margin_mm']:+.3f} mm at yaw={best['yaw']:+d}, "
            f"pitch={best['pitch']:+d}, Head row={best['head_row']}, "
            f"{best['socket']} row={best['arm_row']} [{state}], by type={groups[side]['by_type']}"
        )
    print(
        f"Total: pairs={len(details)}, left+right={len(details) - count_diff}, "
        f"count_diff={count_diff}, min_diff={min_diff:+.6f} mm; "
        f"overall_min={overall['margin_mm']:+.3f} mm at yaw={overall['yaw']:+d}, "
        f"pitch={overall['pitch']:+d}, Head row={overall['head_row']}, "
        f"{overall['socket']} row={overall['arm_row']}; collisions={len(collisions)}"
    )
    print(
        f"Excluded row pairs={accounting['total'] - len(details)}: "
        f"same_socket={accounting['same_socket']}, "
        f"other_parts={accounting['other_parts']}, "
        f"accounting_diff={accounting['accounting_diff']}, excluded text rows={len(records)-len(rows)}"
    )
    if collisions:
        print(f'COLLISIONS ({len(collisions)}):')
        for d in sorted(
            collisions,
            key=lambda x: (x['margin_mm'], x['side'], x['yaw'], x['pitch'], x['head_row'], x['arm_row']),
        ):
            print(
                f"  {d['margin_mm']:+.3f} mm side={d['side']} yaw={d['yaw']:+d} "
                f"pitch={d['pitch']:+d} Head row={d['head_row']} "
                f"{d['socket']} row={d['arm_row']}"
            )
        return 1
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
