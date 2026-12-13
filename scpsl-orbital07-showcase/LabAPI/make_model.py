"""Rebuild the two native toy groups in metres. Standard library only."""
from collections import Counter
import csv
from math import sin, cos, radians, hypot, atan2, degrees
from pathlib import Path

WHITE, SILVER, NAVY, DARK = 'E2EBF0', '899FB3', '27384E', '182532'
CYAN, GOLD, ORANGE = '34E7FF', 'CB9250', 'F07229'
parts = []


def rot(angle=0, axis='z'):
    u = radians(angle) / 2
    return tuple(sin(u) if axis == c else 0 for c in 'xyz') + (cos(u),)


def part(name, p, size, color, q=rot(), shape='Cube'):
    group = 'pod' if name.startswith('pod.') else 'station'
    parts.append([group, name, shape, *(f'{v:.7f}'.rstrip('0').rstrip('.') for v in (*p, *size, *q)), color])


def barrel(name, start, end, radius, color):
    part(name, (0, 0, (start + end)/2), (radius*2, end-start, radius*2), color,
         rot(90, 'x'), 'Cylinder')


def hull():
    bands = [
        (-13, 1.36, NAVY), (-12.6, 1.55, SILVER), (-12.3, 2.32, WHITE),
        (-9.6, 2.48, GOLD), (-9.2, 2.25, NAVY), (-8.5, 2.72, WHITE),
        (-6.3, 2.82, SILVER), (-5.7, 2.73, DARK), (-5, 3.21, WHITE),
        (-1.3, 3.32, NAVY), (0.9, 3.44, GOLD), (1.2, 3.22, WHITE),
        (3.6, 3.28, NAVY), (4.1, 3.19, CYAN), (4.25, 3.08, WHITE),
        (5.9, 2.75, SILVER), (6.4, 2.30, DARK), (7.4, 2.50, GOLD),
        (7.75, 2.32, NAVY), (8, 1.86, SILVER), (8.5, 2.05, NAVY),
        (8.98, 2.06, CYAN), (9.15, 2.02, WHITE), (11.6, 2.04, NAVY),
        (11.95, 1.83, WHITE), (12.45, 1.63, SILVER), (12.65, 1.44, DARK),
        (12.98, 1.32, CYAN), (13.06, 1.26, NAVY), (13.22, 0, DARK)]
    for i, ((s, r, color), (end, _, _)) in enumerate(zip(bands, bands[1:])):
        barrel(('pod.' if s >= 8 else 'core.') + f'band{i:02}', s, end, r, color)
    part('pod.canopy', (0, 0, 13.2), (2.32, 2.32, .80), '16446B', shape='Sphere')
    for i in range(6):
        t = i * 60
        def radial(name, r, z, size, color):
            part(f'{name}.{i}', (r*cos(radians(t)), r*sin(radians(t)), z), size, color, rot(t))
        radial('pod.bumper', 2, 10.3, (.20, .30, 1.95), ORANGE if i in [0, 3] else SILVER)
        radial('core.clamp', 2.54, 6.92, (.37, .73, 2.06), WHITE)
        radial('core.stripe', 3.18, 2.32, (.22, .42, 2.10), NAVY)


def wheel():
    for i in range(30):
        t = i*12
        def radial(name, r, z, size, color):
            part(f'wheel.{i:02}.{name}', (r*cos(radians(t)), r*sin(radians(t)), z), size, color, rot(t))
        radial('rim', 9.50, 0, (1.98, 2.22, 2.36), DARK)
        major = i % 5 == 0
        radial('shield', 9.58, 0, (2.04, 1.78, 2.65), NAVY if major else WHITE)
        radial('index', 9.52, 1.37, (1.5 if major else .24, .46 if major else 1.58, .12),
               ORANGE if major else CYAN if i % 5 in [1, 4] else GOLD)
        if major:
            radial('spoke', 5.83, 0, (5.68, 1.10, 1.24), SILVER)
            radial('inset', 5.74, .64, (4.93, .60, .15), NAVY)
            radial('link', 8.22, 0, (.58, 1.62, 1.68), GOLD)
            radial('shoe', 3.89, 0, (1.35, 1.79, 1.82), WHITE)
            radial('beacon', 10.65, 0, (.27, 1.35, 1.1), CYAN)


def wings():
    # PV plane normal is (0, sin(58°), cos(58°)); local +Y points rearward.
    tilt = radians(58)
    for side in [-1, 1]:
        label = 'port' if side < 0 else 'starboard'
        for h in [-1, 1]:
            part(f'{label}.spar{h}', (side*18.8, .66*h, -3.2), (32.5, .25, .4), WHITE)
        dx, dy = 2.5, 1.32
        for i in range(12):
            part(f'{label}.brace{i}', (side*(3.42 + dx*(i+.5)), 0, -3.2), (hypot(dx,dy), .18, .32),
                 SILVER, rot(side*(-1)**i*degrees(atan2(dy,dx))))
        for i, x in enumerate([16, 23, 30]):
            part(f'{label}.pivot{i}', (side*x, 0, -3.2), (1.78, 1.78, 1.78), GOLD, rot(90, 'z'), 'Cylinder')
            for h in [-1, 1]:
                def panel(name, lateral, length, depth, size, color):
                    d = h * 7.4 + length
                    part(f'{label}.pv{i}.{h}.{name}', (side*x+lateral, d*cos(tilt)+depth*sin(tilt),
                        -3.2-d*sin(tilt)+depth*cos(tilt)), size, color, rot(-58,'x'))
                panel('blanket', 0, 0, 0, (5.8, 12.6, .14), ['1C3871','273C7F','24386D'][i])
                for j in [-1,1]:
                    panel(f'edge{j}', j*2.84, 0, 0, (.12, 12.6, .19), GOLD)
                    panel(f'cap{j}', 0, j*6.24, 0, (5.8, .12, .18), GOLD)
                panel('bus', 0, -.48*h, 0, (.13, 13.56, .23), SILVER)
                for j in [-1,0,1]:
                    panel(f'strip{j}', 0, 3.13*j, 0, (5.68, .09, .20), '667BB0')
        part(f'{label}.tip', (side*34.37, 0, -3.2), (1.5, 1.53, 1.53), NAVY)
        part(f'{label}.light', (side*35.22, 0, -3.2), (.26, 1.32, 1.32), CYAN if side==1 else ORANGE)
        part(f'{label}.joint', (side*11.78, 0, -3.2), (1.88, 2.36, 2.36), SILVER)
        part(f'{label}.jointBand', (side*11.78, 0, -3.2), (.42, 2.43, 2.43), GOLD)
        part(f'{label}.radiator', (side*5.16, 0, -9.02), (5.95, .28, 4.74), WHITE)
        for j in range(3):
            part(f'{label}.rib{j}', (side*(3.70+1.48*j), 0, -9.02), (.10, .38, 4.74), SILVER)


if __name__ == '__main__':
    hull()
    wheel()
    wings()
    assert len(parts)+2 <= 350 and len(set(p[1] for p in parts))==len(parts)
    print(len(parts), Counter(p[0] for p in parts))
    with Path(__file__).with_name('Orbital07.csv').open('w', encoding='ascii', newline='') as fp:
        w = csv.writer(fp, lineterminator='\n')
        w.writerow('group,name,shape,x,y,z,sx,sy,sz,qx,qy,qz,qw,rgb'.split(','))
        w.writerows(parts)
