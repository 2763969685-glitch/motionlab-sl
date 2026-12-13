"""FERRY-02. Metres in Unity axes, bow toward -X, belly toward -Y."""
from collections import Counter
import csv
from math import sin, cos, radians
from pathlib import Path
import make_model as primitives

part, rot = primitives.part, primitives.rot
CHALK, ICE, GRAY = 'D7DCDB', 'BAC3C6', '798B97'
DARK, TITAN, INK, GLASS = '212B32', '414F59', '111C26', '184362'
HOT, ORANGE, BRASS, COPPER = '53EEFC', 'E65A25', 'CC9857', '985C3A'


def tube(name, left, right, y, z, r, rgb):
    part(name, ((left + right)/2, y, z), (2*r, right-left, 2*r), rgb, rot(-90), 'Cylinder')


def bow():
    # Tapering bow with sloped cheek plates, a recessed dark visor and raised crown.
    part('bow.chin', (-23.67, -.26, 0), (.54, .85, 3.80), TITAN)
    part('bow.led', (-23.94, -.1, 0), (.12, .11, 2.76), HOT)
    part('bow.keel', (-15.5,-.34,0), (16.1,1.25,4.06), DARK)
    part('bow.inner', (-14.42,.13,0), (13.62,1.73,5.28), TITAN)
    part('bow.belt', (-11.74,0,0), (9.6,2.52,6.21), DARK)
    part('bow.nose', (-21.31,.39,0), (4.75,.46,4.16), CHALK, rot(7.5))
    part('bow.visor', (-18.24,1.01,0), (3.64,.72,5.22), GLASS, rot(12))
    part('bow.windshield', (-19.94,.82,0), (.50,.57,4.66), INK, rot(-30))
    part('bow.windowEdge', (-20.16,.80,0), (.11,.12,4.18), HOT, rot(-30))
    for i in [-1,0,1]:
        part(f'bow.mullion{i}', (-18.33,1.31,i*1.38), (3.63,.22,.12), DARK, rot(12))
    part('bow.roof', (-15.55,1.74,0), (3.88,.73,5.78), CHALK, rot(8))
    part('bow.deck', (-10.68,1.85,0), (5.83,1.12,6.12), CHALK)
    part('bow.dorsal', (-10.8,2.428,0), (4.43,.075,1.47), GRAY)
    part('bow.airlock', (-7.33,.02,0), (1.1,4.28,7.19), ICE)
    part('bow.seam', (-7.76,0,0), (.18,4.43,7.3), TITAN)
    part('bow.sole', (-17.5,-1.28,0), (11.68,.74,4.06), ICE, rot(-6))
    part('bow.tray', (-9.92,-1.70,0), (5.32,1.42,5.44), TITAN)
    for s in [-1,1]:
        prefix = f'bow.{s}.'
        part(prefix+'chine', (-17.05,-.41,s*3.05), (12.57,1.47,1.28), ICE, rot(-9*s,'y'))
        part(prefix+'lip', (-17.18,-.90,s*3.63), (12.01,.31,.28), DARK, rot(-9*s,'y'))
        part(prefix+'cheek', (-17.7,.44,s*3.03), (8.86,.65,.84), CHALK, rot(-8*s,'y'))
        part(prefix+'stripe', (-18.68,.38,s*3.35), (4.12,.16,.32), HOT, rot(-8*s,'y'))
        part(prefix+'darkRecess', (-10.56,-.09,s*3.79), (6.07,2.88,1.04), DARK)
        part(prefix+'upperJaw', (-10.95,.99,s*3.77), (6.34,1.21,1.2), CHALK, rot(5.9))
        part(prefix+'lowerJaw', (-10.74,-1.24,s*3.65), (6.24,1.3,1.49), ICE, rot(-5.8))
        part(prefix+'window', (-11.14,.02,s*4.32), (4.82,.44,.11), GLASS)
        part(prefix+'marker', (-11.84,.1,s*4.39), (2.67,.12,.07), HOT)
        for i in range(2):
            part(prefix+f'orange{i}', (-9.39+i*.71,.14,s*4.41), (.39,3.24,.11), ORANGE, rot(-25))
        for i in range(5):
            part(prefix+f'fin{i}', (-12.91+i*.47,-1.29,s*4.405), (.22,.72,.105), TITAN, rot(-22))
        part(prefix+'trim', (-7.45,-.12,s*3.75), (1.18,2.83,.43), ORANGE)
        part(prefix+'runningLight', (-21.75,-.39,s*2.97), (1.4,.33,.21), HOT, rot(-9*s,'y'))


def spine():
    part('spine.keel', (-1,.75,0), (12.8,2.36,3.44), DARK)
    part('spine.rail', (-1,1.96,0), (12.3,.37,4.1), TITAN)
    part('spine.dock', (-1,-.71,0), (5.09,.76,1.82), GRAY)
    part('spine.index', (-1,-.72,0), (3.25,.28,2.21), ORANGE)
    for i in range(3):
        part(f'spine.shield{i}', (-5.0+i*4,2.31,0), (3.72,.52,3.88), ICE if i==1 else CHALK)
    for s in [-1,1]:
        prefix = f'spine.{s}.'
        for h in [-1,1]:
            part(prefix+f'stringer{h}', (-1,.75+h*.97,s*1.96), (12.47,.23,.26), GRAY)
        for i in range(6):
            part(prefix+f'web{i}', (-6+i*2,.75,s*1.93), (2.79,.24,.27), TITAN, rot((-1)**i*44))
        for i in range(4):
            part(prefix+f'louver{i}', (-2.35+i*.88,1.24,s*2.08), (.53,1.86,.27), ORANGE, rot(-19))
        for x in [-5.84,3.84]:
            part(prefix+f'brace{x}', (x,.64,s*2.07), (.87,2.49,.52), ICE)
            part(prefix+f'key{x}', (x,.69,s*2.36), (.54,.20,.11), HOT)


def pod():
    # Rotate the original station pod about Y. Old +Z points toward the ferry bow.
    # The same offset applies to every member of the rigid pod group.
    table = [(-3.42,1.26,INK),(-3.26,1.32,HOT),(-3.18,1.44,DARK),(-2.85,1.63,GRAY),
             (-2.65,1.83,ICE),(-2.15,2.04,DARK),(-1.8,2.02,CHALK),(.65,2.06,HOT),
             (.82,2.05,DARK),(1.3,1.86,GRAY),(1.8,0,DARK)]
    for j, ((a,r,c),(b,_,_)) in enumerate(zip(table, table[1:])):
        tube(f'pod.band{j}', a, b, -2.95, 0, r, c)
    part('pod.canopy', (-3.4,-2.95,0), (.80,2.32,2.32), GLASS, shape='Sphere')
    for i in range(6):
        t = i*60
        part(f'pod.runner{i}', (-.5,-2.95+2*sin(radians(t)),2*cos(radians(t))),
             (1.95,.30,.20), ORANGE if i in [0,3] else GRAY, rot(-t,'x'))


def stern():
    part('stern.block', (12.93,.03,0), (15.58,5.29,7.1), TITAN)
    part('stern.collar', (5.57,.12,0), (1.42,4.67,6.30), DARK)
    part('stern.crown', (12.31,2.88,0), (13.32,1.22,6.77), CHALK)
    part('stern.ventral', (12.81,-2.81,0), (14.22,1.24,6.43), ICE)
    part('stern.aftShield', (20.42,.04,0), (1.14,6.45,7.83), DARK)
    part('stern.cap', (20.98,.04,0), (.19,6.24,7.55), GRAY)
    for s in [-1,1]:
        prefix = f'stern.{s}.'
        part(prefix+'shoulder', (7.61,.02,s*3.62), (4.35,4.88,1.58), CHALK, rot(-8*s,'y'))
        part(prefix+'badge', (7.28,.21,s*4.51), (1.48,.52,.17), TITAN, rot(-8*s,'y'))
        part(prefix+'sill', (7.68,-1.75,s*4.43), (3.70,.33,.21), ORANGE, rot(-8*s,'y'))
        for h in [-1,1]:
            part(prefix+f'bevel{h}', (12.79,h*2.68,s*3.68), (13.74,.88,1.64), ICE, rot(h*s*33,'x'))
        for i in range(5):
            part(prefix+f'grille{i}', (5.83+i*.31,.59,s*(4.23+.046*i)), (.18,1.79,.25), DARK, rot(-12))
        for i in range(7):
            part(prefix+f'heat{i}', (12.33+i*.83,3.50,s*1.75), (.55,.17,2.14), TITAN)
        for i in range(3):
            part(prefix+f'stripe{i}', (19.12,1.41-i*1.31,s*3.77), (2.13,.66,.41), BRASS)
    for n,(x,y,sx,sy,sz,c) in enumerate([
            (9.41,3.82,5.34,.81,5.15,TITAN), (9.06,4.32,4.88,.65,4.85,CHALK),
            (9.12,4.78,4.60,.51,4.51,GLASS), (9.07,5.13,4.87,.29,4.79,ICE),
            (9.52,5.41,3.45,.42,3.62,DARK),(9.59,5.79,3.24,.39,3.49,GLASS),
            (9.56,6.08,3.56,.23,3.81,CHALK),(9.61,6.31,1.53,.34,1.47,TITAN)]):
        part(f'bridge.deck{n}', (x,y,0), (sx,sy,sz), c)
    for s in [-1,1]:
        for i in range(3):
            part(f'bridge.{s}.rib{i}',(7.65+i*1.41,4.79,s*2.26),(.17,.51,.12),INK,rot(-17))
        part(f'bridge.{s}.lamp',(8.81,5.76,s*1.76),(1.47,.11,.08),HOT)
        part(f'bridge.{s}.post',(10.54,6.59,s*1.33),(.16,1.07,.16),GRAY)
    part('bridge.mast',(9.55,7.00,0),(.18,1.20,.18),TITAN)
    part('bridge.cross',(9.55,7.24,0),(.18,.14,2.3),GRAY)
    part('bridge.tip',(9.55,7.51,0),(.2,.18,.2),ORANGE)


def engines():
    for s in [-1,1]:
        z = s*5.3
        pref = f'engine.{s}.'
        rings = [(8.76,1.25,INK), (9.1,1.71,GRAY), (9.54,1.96,CHALK), (11.61,2.07,TITAN),
                 (12.00,2.12,ORANGE), (12.40,2.06,ICE), (15.6,2.07,DARK), (16.2,2.08,CHALK),
                 (19.44,2.12,TITAN), (19.87,2.08,GRAY), (20.59,1.91,DARK), (21.20,1.99,COPPER),
                 (21.68,1.86,DARK), (22.32,1.96,BRASS), (22.66,1.80,COPPER), (23.54,1.76,TITAN),
                 (23.70,1.53,HOT), (23.79,1.27,GLASS), (23.91,.88,HOT), (24.,0,INK)]
        for i, ((a,r,c), (b,_,_)) in enumerate(zip(rings,rings[1:])):
            tube(pref+f'exhaust{i}', a,b,0,z,r,c)
        part(pref+'backbone', (15.31,.06,s*7.29), (8.12,.56,.24), TITAN)
        part(pref+'edge', (15.12,.03,s*7.43), (4.60,.13,.10), HOT)
        for h in [-1,1]:
            part(pref+f'arm{h}', (15.61,h*1.69,s*6.39), (6.6,.35,.55), GRAY,rot(31*h*s,'x'))
            for i in range(3):
                part(pref+f'gill{h}.{i}', (18.18+i*.37,h*.73,s*7.19), (.17,.69,.25), DARK,rot(-18))
            for i,(a,b,r,c) in enumerate([(12.9,21.21,1.31,DARK),(21.21,21.64,1.33,BRASS),
                                          (21.64,22.52,1.15,TITAN),(22.52,22.74,1.20,COPPER),
                                          (22.74,22.85,1.03,GLASS),(22.85,23,.80,HOT)]):
                tube(f'aux.{s}.{h}.stage{i}',a,b,h*1.62,s*1.87,r,c)


if __name__ == '__main__':
    bow()
    spine()
    pod()
    stern()
    engines()
    parts = primitives.parts
    print(len(parts), Counter(p[0] for p in parts))
    assert 210 <= len(parts) <= 300 and len({p[1] for p in parts}) == len(parts)
    with Path(__file__).with_name('Ferry02.csv').open('w', encoding='ascii', newline='') as fp:
        w = csv.writer(fp, lineterminator='\n')
        w.writerow('group,name,shape,x,y,z,sx,sy,sz,qx,qy,qz,qw,rgb'.split(','))
        w.writerows(parts)
