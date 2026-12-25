"""Independent raw-record verifier for GOC 5.0.0 Fleet40 (comparing 3.9.2, 4.0.0, and 5.0.0)."""
from pathlib import Path
import csv, json, math

def text(p): return p.read_text('utf-8-sig')
def j(p): return json.loads(text(p))
def read(p):
    with p.open(encoding='utf-8-sig', newline='') as f:
        return list(csv.DictReader(f))
def write(p, rows):
    fields = list(dict.fromkeys(k for r in rows for k in r))
    with p.open('w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        w.writerows(rows)
    return read(p)

GROUPS_LEGACY = ('goc', 'near', 'scp079', 'far')
GROUP_COUNTS_LEGACY = {'goc': 3, 'near': 6, 'scp079': 1, 'far': 29}
GROUPS_500 = ('goc', 'close', 'mid', 'scp079', 'far')
GROUP_COUNTS_500 = {'goc': 3, 'close': 3, 'mid': 3, 'scp079': 1, 'far': 29}

def produce(root):
    equip_rows = []; run_rows = []; peer_group_rows = []; audit = []
    for d in sorted(p for p in root.iterdir() if p.is_dir() and (p / 'meta.json').exists()):
        meta = j(d / 'meta.json')
        eq = j(d / 'equip40.json')
        checks = j(d / 'checks.json')
        seq = read(d / 'intervals.csv')
        sums = read(d / 'summary.csv')
        peers = read(d / 'peers.csv')
        parts = read(d / 'parts.csv')
        assert len(parts) == 4 and all(int(x['total']) == 407 for x in parts), (d.name, parts)
        assert int(meta['players']) == int(eq['players']) == 40
        assert bool(meta['cull']) == bool(eq['cull'])
        assert checks['clean'] is True and checks['failed'] == 0, (d.name, checks)

        is_500 = str(meta['version']).startswith('5.')
        if is_500:
            req = [
                'fleet40-rigs-ready', 'fleet40-close-all-407', 'fleet40-mid-tier-112',
                'fleet40-scp079-tier-112', 'fleet40-far-initial', 'fleet40-four-jumping',
                'fleet40-arrive8-mid-core', 'fleet40-arrive8-all-407', 'fleet40-arrive8-localgrip',
                'fleet40-downgrade8-to-112', 'fleet40-depart8-zero',
                'fleet40-overwatch-407', 'fleet40-dead-spec-0', 'fleet40-scp079-still-112'
            ]
            assert checks['farSeen'] == 0 and checks['farProps'] == 0
            assert checks['depart8RemainingParts'] == 0 and checks['depart8RemainingProps'] == 0
        else:
            req = ['fleet40-rigs-ready', 'fleet40-near-all-407', 'fleet40-scp079-all-407', 'fleet40-far-initial', 'fleet40-four-jumping']
            if meta['cull']:
                req += ['fleet40-arrive8-all-407', 'fleet40-arrive8-localgrip', 'fleet40-depart8-zero',
                        'fleet40-overwatch-407', 'fleet40-dead-spec-0', 'fleet40-scp079-still-407']
                assert checks['farSeen'] == 0 and checks['farProps'] == 0
                assert checks['depart8RemainingParts'] == 0 and checks['depart8RemainingProps'] == 0
            else:
                assert checks['farSeen'] == 29 * 4 * 407 and checks['farProps'] == 29 * 4

        for name in req:
            assert name in checks['passed'], (d.name, name)

        audit.append(dict(
            trial=d.name, version=meta['version'], cull=meta['cull'], lod=meta.get('lod', False),
            sha=meta['plugin'], players=meta['players'],
            intervals=len(seq), skippedIntervals=meta['skippedIntervals'],
            passedChecks=len(checks['passed']),
            arrive8MidSec=checks.get('arrive8MidSec', ''),
            arrive8CloseSec=checks.get('arrive8CloseSec', checks.get('arrive8Sec', '')),
            arrive8SpawnMsgs=checks.get('arrive8SpawnMsgs', ''),
            arrive8SpawnBytes=checks.get('arrive8SpawnBytes', ''),
        ))

        eq_iv = [r for r in seq if r['stage'] == 'equip40']
        assert len(eq_iv) >= 10, (d.name, len(eq_iv))
        eq_ticks = sum(int(r['ticks']) for r in eq_iv)
        eq_octets = sum(int(r['octets']) for r in eq_iv)
        eq_packets = sum(int(r['packets']) for r in eq_iv)
        eq_loss = sum(int(r['loss']) for r in eq_iv)
        eq_peak_kBps = max(int(r['octets']) / (int(r['ticks']) / 1e7) / 1000.0 for r in eq_iv)
        eq_t = eq_ticks / 1e7
        equip_rows.append(dict(
            version=meta['version'], trial=d.name, cull=meta['cull'],
            equipSec=round(float(eq['sec']), 4),
            spawnMsgs=int(eq['spawnMsgs']), spawnBytes=int(eq['spawnBytes']), hideMsgs=int(eq['hideMsgs']),
            ticks=eq_ticks, octets=eq_octets, packets=eq_packets, loss=eq_loss,
            kBps=round(eq_octets / eq_t / 1000.0, 4),
            peak_kBps=round(eq_peak_kBps, 4),
            pps=round(eq_packets / eq_t, 4),
            totalMB=round(eq_octets / 1e6, 4),
        ))

        assert len(sums) == 1 and sums[0]['stage'] == 'run40'
        u = sums[0]
        many = read(d / 'trace-run40.csv')
        samples = read(d / 'pose-run40.csv')
        assert len(many) == int(u['frames']) == len(samples) // 4
        assert all(int(a['frame']) == i for i, a in enumerate(many))
        for role in range(1, 5):
            g = samples[role - 1::4]
            assert all(int(r['id']) == role for r in g)
            y = [float(r['y']) for r in g]; line = min(y) + 0.25
            jumps = sum(a <= line < b for a, b in zip(y, y[1:]))
            dist = sum(math.hypot(float(b['x']) - float(a['x']), float(b['z']) - float(a['z'])) for a, b in zip(g, g[1:]))
            assert jumps == 8 and dist > 90 and int(g[-1]['events']) == 8, (d.name, role, jumps, dist)

        events = sum(int(x['states']) + int(x['rpc']) for x in many)
        octets_arm = sum(int(x['bytes']) for x in many)
        active = sum(int(x['bytes']) > 0 for x in many)
        max_del = max((int(x['states']) + int(x['rpc']) for x in many), default=0)
        max_b = max((int(x['bytes']) for x in many), default=0)
        assert (events, octets_arm, active) == tuple(int(u[k]) for k in ('deliveries', 'bytes', 'active'))

        r_iv = [r for r in seq if r['stage'] == 'run40']
        assert len(r_iv) >= 10
        r_ticks = sum(int(r['ticks']) for r in r_iv)
        r_octets = sum(int(r['octets']) for r in r_iv)
        r_packets = sum(int(r['packets']) for r in r_iv)
        r_loss = sum(int(r['loss']) for r in r_iv)
        r_peak_kBps = max(int(r['octets']) / (int(r['ticks']) / 1e7) / 1000.0 for r in r_iv)
        r_t = r_ticks / 1e7
        a_t = int(u['ticks']) / 1e7
        run_rows.append(dict(
            version=meta['version'], trial=d.name, cull=meta['cull'],
            frames=len(many), armorTicks=int(u['ticks']),
            deliveries=events, active=active, armorBytes=octets_arm,
            maxDel=max_del, maxBytes=max_b,
            ticks=r_ticks, octets=r_octets, packets=r_packets, loss=r_loss,
            kBps=round(r_octets / r_t / 1000.0, 4),
            peak_kBps=round(r_peak_kBps, 4),
            pps=round(r_packets / r_t, 4),
            armor_kBps=round(octets_arm / a_t / 1000.0, 4),
            armor_per_s=round(events / a_t, 4),
            active_per_s=round(active / a_t, 4),
        ))

        groups = GROUPS_500 if is_500 else GROUPS_LEGACY
        counts = GROUP_COUNTS_500 if is_500 else GROUP_COUNTS_LEGACY
        for st in ('equip40', 'run40'):
            sp = [r for r in peers if r['stage'] == st]
            assert len(sp) == 39, (d.name, st, len(sp))
            total_rx = 0; total_spawns = 0; total_peers = 0
            for grp in groups:
                gp = [r for r in sp if r['group'] == grp]
                assert len(gp) == counts[grp], (d.name, st, grp, len(gp))
                rx_sum = sum(int(r['rxBytes']) for r in gp)
                sp_sum = sum(int(r['spawns']) for r in gp)
                mv_sum = sum(int(r['movement']) for r in gp)
                total_rx += rx_sum; total_spawns += sp_sum; total_peers += len(gp)
                peer_group_rows.append(dict(
                    version=meta['version'], trial=d.name, stage=st, group=grp,
                    peers=len(gp),
                    totalRxBytes=rx_sum, avgRxKB=round(rx_sum / len(gp) / 1000.0, 4),
                    totalSpawns=sp_sum, avgSpawns=round(sp_sum / len(gp), 4),
                    avgMovement=round(mv_sum / len(gp), 4),
                ))
            assert total_peers == 39
            assert total_rx == sum(int(r['rxBytes']) for r in sp)
            assert total_spawns == sum(int(r['spawns']) for r in sp)

    for v in sorted({a['version'] for a in audit}):
        shas = {a['sha'] for a in audit if a['version'] == v}
        assert len(shas) == 1, (v, shas)
    return equip_rows, run_rows, peer_group_rows, audit

def pool_equip(rows):
    out = []
    for v in sorted({r['version'] for r in rows}):
        g = [r for r in rows if r['version'] == v]
        n = len(g)
        ticks = sum(int(r['ticks']) for r in g)
        octets = sum(int(r['octets']) for r in g)
        packets = sum(int(r['packets']) for r in g)
        loss = sum(int(r['loss']) for r in g)
        t = ticks / 1e7
        out.append(dict(
            version=v, trials=n,
            avgEquipSec=round(sum(float(r['equipSec']) for r in g) / n, 4),
            avgSpawnMsgs=round(sum(int(r['spawnMsgs']) for r in g) / n, 2),
            avgSpawnBytes=round(sum(int(r['spawnBytes']) for r in g) / n, 2),
            avgHideMsgs=round(sum(int(r['hideMsgs']) for r in g) / n, 2),
            ticks=ticks, octets=octets, packets=packets, loss=loss,
            kBps=round(octets / t / 1000.0, 4),
            peak_kBps=round(max(float(r['peak_kBps']) for r in g), 4),
            pps=round(packets / t, 4),
            avgTotalMB=round(octets / n / 1e6, 4),
        ))
    return out

def pool_run(rows):
    out = []
    for v in sorted({r['version'] for r in rows}):
        g = [r for r in rows if r['version'] == v]
        n = len(g)
        ticks = sum(int(r['ticks']) for r in g)
        octets = sum(int(r['octets']) for r in g)
        packets = sum(int(r['packets']) for r in g)
        loss = sum(int(r['loss']) for r in g)
        aticks = sum(int(r['armorTicks']) for r in g)
        adel = sum(int(r['deliveries']) for r in g)
        aact = sum(int(r['active']) for r in g)
        abytes = sum(int(r['armorBytes']) for r in g)
        t = ticks / 1e7; at = aticks / 1e7
        out.append(dict(
            version=v, trials=n,
            ticks=ticks, octets=octets, packets=packets, loss=loss,
            armorTicks=aticks, deliveries=adel, active=aact, armorBytes=abytes,
            kBps=round(octets / t / 1000.0, 4),
            peak_kBps=round(max(float(r['peak_kBps']) for r in g), 4),
            pps=round(packets / t, 4),
            armor_kBps=round(abytes / at / 1000.0, 4),
            armor_per_s=round(adel / at, 4),
            active_per_s=round(aact / at, 4),
            maxDel=max(int(r['maxDel']) for r in g),
            maxBytes=max(int(r['maxBytes']) for r in g),
        ))
    return out

def diff_rows(a, b, keys):
    return {k: round(float(b[k]) - float(a[k]), 4) for k in keys}

def verify(root, build=False):
    def table(name, rows):
        p = root / f"{name}.csv"
        if build:
            write(p, rows)
        got = read(p)
        assert got == [{k: str(v) for k, v in r.items()} for r in rows], name
        return got

    eq, rn, pg, au = produce(root)
    pe = pool_equip(eq); pr = pool_run(rn)

    # Assert pooled totals equal exact sum of underlying trial details
    for row in pe:
        ts = [r for r in eq if r['version'] == row['version']]
        for k in ('ticks', 'octets', 'packets', 'loss'):
            assert sum(int(t[k]) for t in ts) == int(row[k])
    for row in pr:
        ts = [r for r in rn if r['version'] == row['version']]
        for k in ('ticks', 'octets', 'packets', 'loss', 'armorTicks', 'deliveries', 'active', 'armorBytes'):
            assert sum(int(t[k]) for t in ts) == int(row[k])

    eq_by_v = {r['version']: r for r in pe}
    rn_by_v = {r['version']: r for r in pr}
    c_vs_400 = [
        dict(stage='equip40', **diff_rows(eq_by_v['4.0.0'], eq_by_v['5.0.0'], ('avgEquipSec', 'avgSpawnMsgs', 'avgSpawnBytes', 'kBps', 'peak_kBps', 'pps', 'avgTotalMB'))),
        dict(stage='run40', **diff_rows(rn_by_v['4.0.0'], rn_by_v['5.0.0'], ('kBps', 'peak_kBps', 'pps', 'armor_kBps', 'armor_per_s', 'active_per_s', 'maxDel', 'maxBytes'))),
    ]
    c_vs_392 = [
        dict(stage='equip40', **diff_rows(eq_by_v['3.9.2'], eq_by_v['5.0.0'], ('avgEquipSec', 'avgSpawnMsgs', 'avgSpawnBytes', 'kBps', 'peak_kBps', 'pps', 'avgTotalMB'))),
        dict(stage='run40', **diff_rows(rn_by_v['3.9.2'], rn_by_v['5.0.0'], ('kBps', 'peak_kBps', 'pps', 'armor_kBps', 'armor_per_s', 'active_per_s', 'maxDel', 'maxBytes'))),
    ]

    table('equip_trials', eq)
    table('equip_pooled', pe)
    table('run_trials', rn)
    table('run_pooled', pr)
    table('peer_groups', pg)
    table('range', au)
    if build:
        write(root / 'change_500_vs_400.csv', c_vs_400)
        write(root / 'change_500_vs_392.csv', c_vs_392)
    print("OK fleet40 5.0.0 verified & built:", json.dumps({'equip': pe, 'run': pr, 'vs_400': c_vs_400, 'vs_392': c_vs_392}, indent=2, ensure_ascii=False))

if __name__ == '__main__':
    import sys
    verify(Path(__file__).resolve().parent, build=('--build' in sys.argv))
