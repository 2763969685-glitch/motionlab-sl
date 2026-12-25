from datetime import datetime
from pathlib import Path
import math, csv, json

stages = ['close', 'armed', 'apart', 'walk', 'sprint', 'plain']

def text(p): return p.read_text('utf-8-sig')
def j(p): return json.loads(text(p))
def read(p):
    with p.open(encoding='utf-8-sig', newline='') as f:
        return list(csv.DictReader(f))
def write(p, rows):
    with p.open('w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(rows)
    return read(p)

def version_of(name):
    if name.startswith('old'): return '3.9.0'
    if name in ('netA', 'netB'): return '3.9.1'
    if name in ('netC', 'netD'): return '3.9.2'
    if name in ('netE', 'netF'): return '4.0.0'
    if name in ('netG', 'netH'): return '5.0.0'
    raise ValueError(f'Unknown trial dir: {name}')

def produce(root):
    blocks = []; actors = []; audit = []
    for d in sorted(p for p in root.iterdir() if p.is_dir() and (p / 'meta.json').exists()):
        key = d.name; version = version_of(key)
        meta = j(d / 'meta.json'); seq = read(d / 'intervals.csv'); sums = read(d / 'summary.csv'); peers = read(d / 'peers.csv')
        assert [x['stage'] for x in sums] == stages and {x['stage'] for x in seq} == set(stages)
        assert all(int(x['total']) == 407 for x in read(d / 'parts.csv'))
        assert len(peers) == 3 * len(stages)
        audit.append(dict(name=key, version=version, sha=meta['plugin'], used=len(seq), excluded=meta['skippedIntervals']))
        for u in sums:
            stage = u['stage']; many = read(d / f'trace-{stage}.csv'); samples = read(d / f'pose-{stage}.csv')
            interval = [row for row in seq if row['stage'] == stage]; n = len(many)
            assert n == int(u['frames']) == len(samples) // 4
            assert all(int(a['frame']) == i for i, a in enumerate(many))
            assert len({x['peer'] for x in peers if x['stage'] == stage and int(x['movement']) > 0}) == 3
            for role in range(1, 5):
                g = samples[role - 1::4]; assert all(int(r['id']) == role for r in g)
                y = [float(r['y']) for r in g]; line = min(y) + .25
                jumps = sum(a <= line < b for a, b in zip(y, y[1:]))
                dist = sum(math.hypot(float(b['x']) - float(a['x']), float(b['z']) - float(a['z'])) for a, b in zip(g, g[1:]))
                assert jumps == (0 if stage in ['walk', 'sprint'] else 8), (key, stage, role, jumps)
                if stage in ['armed', 'close', 'plain']: assert dist > 90
                if stage in ['walk', 'sprint']: assert dist > 12
                if stage != 'plain': assert int(g[-1]['events']) == jumps
                delta = {k: int(g[-1][k]) - int(g[0][k]) for k in ['writes', 'hips', 'knees', 'props']}
                actors.append(dict(version=version, trial=key, stage=stage, player=role, jumps=jumps, metres=round(dist, 3), **delta))
            events = sum(int(x['states']) + int(x['rpc']) for x in many)
            octets = sum(int(x['bytes']) for x in many)
            active = sum(int(x['bytes']) > 0 for x in many)
            max_del = max((int(x['states']) + int(x['rpc']) for x in many), default=0)
            max_b = max((int(x['bytes']) for x in many), default=0)
            assert (events, octets, active) == tuple(int(u[k]) for k in ['deliveries', 'bytes', 'active'])
            assert (stage == 'plain') == (events == 0)
            blocks.append(dict(
                version=version, trial=key, stage=stage,
                armorTicks=int(u['ticks']), deliveries=events, active=active, armorBytes=octets,
                maxDel=max_del, maxBytes=max_b,
                **{k: sum(int(r[k]) for r in interval) for k in ['ticks', 'packets', 'octets', 'loss']}
            ))
    for v in ('3.9.0', '3.9.1', '3.9.2', '4.0.0', '5.0.0'):
        shas = {s['sha'] for s in audit if s['version'] == v}
        assert len(shas) <= 1, (v, shas)
    return blocks, actors, audit

def rates(g):
    c = {k: sum(int(r[k]) for r in g) for k in ['armorTicks', 'deliveries', 'active', 'armorBytes', 'ticks', 'packets', 'octets', 'loss']}
    t = c['ticks'] / 1e7; u = c['armorTicks'] / 1e7
    return dict(
        **c,
        maxDel=max(int(r['maxDel']) for r in g),
        maxBytes=max(int(r['maxBytes']) for r in g),
        kBps=round(c['octets'] / t / 1000, 4),
        pps=round(c['packets'] / t, 4),
        bytesPerPkt=round(c['octets'] / c['packets'], 4),
        armor_kBps=round(c['armorBytes'] / u / 1000, 4),
        armor_per_s=round(c['deliveries'] / u, 4),
        active_per_s=round(c['active'] / u, 4),
    )

def pool(blocks):
    result = []; diffs_392 = []; diffs_391 = []; diffs_390 = []
    versions = sorted({b['version'] for b in blocks})
    latest = '5.0.0' if '5.0.0' in versions else ('4.0.0' if '4.0.0' in versions else '3.9.2')
    for key in stages + ['worn']:
        by_v = {}
        for v in versions:
            g = [b for b in blocks if b['version'] == v and (b['stage'] == key or (key == 'worn' and b['stage'] != 'plain'))]
            if not g: continue
            q = dict(version=v, stage=key, **rates(g))
            result.append(q); by_v[v] = q
        if '3.9.2' in by_v and latest != '3.9.2' and latest in by_v:
            a, b = by_v['3.9.2'], by_v[latest]
            diffs_392.append(dict(stage=key, **{k: round(b[k] - a[k], 4) for k in ('kBps', 'pps', 'armor_kBps', 'armor_per_s', 'active_per_s', 'maxDel', 'maxBytes', 'loss')}))
        if '3.9.1' in by_v and latest in by_v:
            a, b = by_v['3.9.1'], by_v[latest]
            diffs_391.append(dict(stage=key, **{k: round(b[k] - a[k], 4) for k in ('kBps', 'pps', 'armor_kBps', 'armor_per_s', 'active_per_s', 'maxDel', 'maxBytes', 'loss')}))
        if '3.9.0' in by_v and latest in by_v:
            a, b = by_v['3.9.0'], by_v[latest]
            diffs_390.append(dict(stage=key, **{k: round(b[k] - a[k], 4) for k in ('kBps', 'pps', 'armor_kBps', 'armor_per_s', 'active_per_s', 'maxDel', 'maxBytes', 'loss')}))
    return result, diffs_392, diffs_391, diffs_390

def verify(root, build=False):
    def table(n, t):
        file = root / (n + '.csv')
        if build: write(file, t)
        a = read(file)
        assert a == [{k: str(v) for k, v in x.items()} for x in t], n
        return a
    blocks, actors, audit = produce(root)
    raw = table('trials', blocks)
    people = table('roles', actors)
    table('range', audit)
    p, d392, d391, d390 = pool(raw)
    assert (p, d392, d391, d390) == pool(blocks)
    rr = table('pooled', p)
    if d392: table('change_vs_392', d392)
    if d391: table('change', d391)
    if d390: table('change_vs_390', d390)
    for row in rr:
        trials = [x for x in raw if x['version'] == row['version'] and (x['stage'] == row['stage'] or (row['stage'] == 'worn' and x['stage'] != 'plain'))]
        for k in ('ticks', 'packets', 'octets', 'loss', 'armorTicks', 'deliveries', 'armorBytes', 'active'):
            assert sum(int(t[k]) for t in trials) == int(row[k])
        assert max(int(t['maxDel']) for t in trials) == int(row['maxDel'])
        assert max(int(t['maxBytes']) for t in trials) == int(row['maxBytes'])
        assert len(trials) * 4 == sum(1 for a in people if (a['stage'], a['trial']) in [(t['stage'], t['trial']) for t in trials])
    print('checked', len(audit), 'trials', len(actors), 'player segments')
    print(f"{'ver':5s} {'stage':6s} | {'kB/s':>6s} {'pps':>7s} {'B/pkt':>6s} | {'arm_kB':>6s} {'del/s':>7s} {'act/s':>5s} {'maxD':>4s} {'maxB':>5s} {'loss':>4s}")
    for x in p:
        print(f"{x['version']:5s} {x['stage']:6s} | {x['kBps']:6.3f} {x['pps']:7.3f} {x['bytesPerPkt']:6.2f} | {x['armor_kBps']:6.3f} {x['armor_per_s']:7.3f} {x['active_per_s']:5.2f} {x['maxDel']:4d} {x['maxBytes']:5d} {x['loss']:4d}")
    if d392:
        latest_ver = p[-1]['version']
        print(f"\n--- {latest_ver} minus 3.9.2 ---")
        for x in d392:
            print(f"{x['stage']:6s}: kB/s={x['kBps']:+7.3f} pps={x['pps']:+8.3f} arm_kB={x['armor_kBps']:+7.3f} del/s={x['armor_per_s']:+8.3f} act/s={x['active_per_s']:+6.2f} maxD={x['maxDel']:+4.0f} maxB={x['maxBytes']:+6.0f}")
    print("\n--- latest minus 3.9.1 ---")
    for x in d391:
        print(f"{x['stage']:6s}: kB/s={x['kBps']:+7.3f} pps={x['pps']:+8.3f} arm_kB={x['armor_kBps']:+7.3f} del/s={x['armor_per_s']:+8.3f} act/s={x['active_per_s']:+6.2f} maxD={x['maxDel']:+4.0f} maxB={x['maxBytes']:+6.0f}")
    print("\n--- latest minus 3.9.0 ---")
    for x in d390:
        print(f"{x['stage']:6s}: kB/s={x['kBps']:+7.3f} pps={x['pps']:+8.3f} arm_kB={x['armor_kBps']:+7.3f} del/s={x['armor_per_s']:+8.3f} act/s={x['active_per_s']:+6.2f} maxD={x['maxDel']:+4.0f} maxB={x['maxBytes']:+6.0f}")

if __name__ == '__main__':
    import sys
    verify(Path(__file__).resolve().parent, build=('--build' in sys.argv))
