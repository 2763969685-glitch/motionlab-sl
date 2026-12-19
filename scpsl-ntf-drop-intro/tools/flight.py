"""Camera-relative flight blocking. Units are metres and real seconds.

Each jump has its own distance curve so no easing can leak across a lens cut.
Each focal setting keeps the engine shafts fixed to the rigid wing assembly.
"""

import math

from airframe import ENGINES
from rig import CHASE, FLYBYS, PROP_DPS, RADOME_PASS, V, ease, ease_out, look, rot, tr
from scipy.interpolate import PchipInterpolator


def curve(keys):
    return PchipInterpolator(*zip(*keys), extrapolate=False)


HORIZON = curve([(0, 46.3), (0.38, 41.65), (0.60, 40.6), (0.8, 39.94), (1, 39.38)])
FORMATION = curve([(1, 10.94), (1.15, 10.8), (1.54, 10.18), (1.88, 9.61), (2.05, 9.39)])
RUSH = curve(
    [
        (2.05, 5.20),
        (2.12, 5.05),
        (2.25, 4.59),
        (2.37, 4.1),
        (2.5, 3.47),
        (2.60, 3.02),
        (2.65, 2.74),
        (2.70, 2.42),
        (2.75, 1.905),
        (2.80, 1.900),
        (2.85, 1.896),
    ]
)
# Position in the viewfinder, including the vertical settling just after each cut.
ALT = curve(
    [
        (0, 0.576),
        (0.32, 0.566),
        (0.64, 0.559),
        (0.86, 0.516),
        (0.99, 0.496),
        (1, 0.494),
        (1.28, 0.479),
        (1.70, 0.452),
        (2.03, 0.446),
        (2.05, 0.438),
        (2.32, 0.446),
        (2.55, 0.465),
        (2.77, 0.477),
        (2.91, 0.464),
        (3.05, 0.438),
        (3.15, 0.45),
        (3.30, 0.5),
    ]
)


def clearance(t):
    if t < 1.0:
        return float(HORIZON(t))
    if t < 2.05:
        return float(FORMATION(t))
    if t < 2.85:
        return float(RUSH(t))
    if t < 2.90:
        return 1.415
    if t < 3.0:
        return 1.229 - 0.006 * ease(t, 2.90, 2.95)
    if t < 3.1:
        return 0.75 - 0.002 * ease(t, 3.0, 3.05)
    if t < RADOME_PASS:
        return 0.610
    return 0.145


def wings(groups, ship, t):
    groups["wingbox"] = ship
    for i, (name, x, y, z, sign) in enumerate(ENGINES):
        groups[name] = ship @ tr((x, y, z + 0.33), rot(z=sign * (PROP_DPS * t + i * 17)))


def bump(t, at, width):
    return math.exp(-(((t - at) / width) ** 2))


def screen_pose(x, y, depth):
    # Inverse projection at the nominal 60 degree vertical client FOV, 16:9.
    return V((x - 0.5) * depth * 2.05280096, (0.5 - y) * depth * 1.15470054, -depth)


# x,y,z,pitch,yaw,bank
PORT_ESCORT = curve(
    [
        (0, (-7.24, 2.04, -8.77, -6, 168, -14)),
        (0.32, (-3.63, 1.39, -5.32, -5, 181, -14)),
        (0.47, (-0.68, 1.07, -3.22, 1, 197, -25)),
        (0.60, (2.61, 0.43, -1.47, 18, 212, -48)),
        (0.74, (5.54, -0.11, 1.26, 19, 216, -53)),
    ]
)
STARBOARD_ESCORT = curve(
    [
        (0, (4.16, -1.57, -11.21, 16, 167, 42)),
        (0.33, (2.76, -2.28, -11.37, 17, 171, 51)),
        (0.47, (1.0, -2.31, -10.67, 19, 173, 57)),
        (0.60, (-2.62, -3.53, -8.46, 20, 176, 61)),
        (0.733, (-4.76, -4.45, -6.03, 16, 179, 67)),
        (0.86, (-5.78, -5.39, -4.37, 13, 181, 70)),
        (0.95, (-7.12, -6.53, -2.22, 11, 182, 71)),
    ]
)


def escorts(G, t):
    for name, track, end in (("escortL", PORT_ESCORT, 0.74), ("escortR", STARBOARD_ESCORT, 0.95)):
        if t < end:
            key = track(t)
            G[name] = tr(key[:3], rot(*key[3:]))


def intercept(G, t):
    sin, cos = math.sin, math.cos
    G["skybox"] = tr()
    # The port aircraft punches across the upper field. Its wing passes over
    # the lens before the starboard escort clears the lower left corner.
    escorts(G, t)
    kick = bump(t, FLYBYS[0], 0.072) - 0.61 * bump(t, FLYBYS[1], 0.062)
    zap = bump(t, 1.013, 0.037) + 0.88 * bump(t, 2.067, 0.043)
    pressure = ease(t, 2.48, 3.15)
    d = clearance(t)
    x = 0.501 + 0.005 * math.sin((t - 0.76) * 1.98) + 0.0023 * sin(9.4 * t) + 0.003 * kick
    y = float(ALT(t)) + 0.003 * sin(8 * t) + 0.0018 * cos(17 * t)
    ship_rot = rot(
        -1.85 + 0.87 * sin(3 * t) - pressure * 1.6,
        -0.27 + 0.82 * cos(t * 3.09) + 0.25 * kick,
        -2.69 + 0.82 * cos(5.1 * t) + pressure * 2.4,
    )
    ship = tr(screen_pose(x, y, d), ship_rot) @ tr((0, 0.22, -8.0))
    G["airlift"] = ship
    # Fixed-FOV clients cannot pull a lens. Switch to the foreshortened
    # long-lens rig at the second cut. No scale change or visible wing slide.
    wing_rig = ship if t < 2.05 else ship @ tr((0.0, 0.0, 1.02))
    wings(G, wing_rig, t)
    eye = V(0, 0, 0)
    aim = V(
        0.022 * sin(t * 11.2) + kick * 0.16 + 0.056 * zap,
        0.022 * cos(t * 14) + 0.103 * kick - 0.11 * zap,
        -24.0,
    )
    roll = 0.21 * sin(t * 8.1) + 1.31 * kick - 0.44 * zap + 0.22 * pressure
    hub = ship[:3, 3]
    fade = 1.0 - ease(t, 2.83, 3.15)
    haze = 1.0 - ease(t, 0.33, 0.84)
    lamps = [
        (hub + V(-6, 5.81, 8.15), V(0.68, 0.79, 1), 23, (2.45 + 2.25 * haze) * fade),
        (hub + V(6, 3.18, 7.9), V(1, 0.825, 0.566), 19, (2.32 + 1.25 * haze) * fade),
        (hub + V(-0.41, 5.61, 2.67), V(1, 0.825, 0.55), 31, 13.5 * fade),
        (hub + V(0, -6.8, 6.54), V(0.65, 0.73, 0.89), 23, 1.98 * fade),
        (V(1, 5, -2.4), V(0.78, 0.84, 1), 18, 2.56 + 4.0 * abs(kick) + 4.5 * zap),
    ]
    return eye, aim, roll, lamps


# Coordinates in the aft camera. Both jets dive from behind the lens and
# settle into wide echelon. Compress distance only after the jet clears the
# camera so that it can stay above the game server's small physical sea.
OUTRUN = curve(
    [
        (-0.20, (11.0, 5.4, -14.0, -19.0, 28.0, -31.0)),
        (-0.055, (4.55, 2.8, -2.85, -23.0, 31.0, -29.0)),
        (0.0, (1.36, 0.65, 1.12, -22.0, 31.0, -32.0)),
        (0.05, (-1.63, -1.90, 4.88, -23.0, 29.0, -24.0)),
        (0.10, (-4.17, -4.37, 8.66, -22.0, 28.0, -18.0)),
        (0.19, (-8.45, -7.88, 15.26, -19.0, 25.0, -12.0)),
        (0.45, (-18.30, -14.12, 32.55, -12.0, 18.0, -19.0)),
        (0.80, (-28.22, -18.38, 53.81, -7.0, 15.0, -24.0)),
        (1.5, (-45.53, -24.37, 88.29, -6.0, 9.0, -15.0)),
        (2.95, (-72.17, -27.61, 147.0, -2.0, 5.0, -7.0)),
    ]
)


def chase_escorts(G, t, eye, aim, roll):
    camera = look(eye, aim, roll)
    for name, at, side in (("escortL", 18.961, 1), ("escortR", 19.378, -1)):
        age = t - at
        if age < -0.19:
            continue
        x, y, depth, pitch, yaw, bank = OUTRUN(age)
        scale = min(1.0, 21.8 / max(depth, 0.001))
        local = V(x * side, y, -depth) * scale
        basis = camera[:3, :3].T
        G[name] = tr(eye + basis @ local, basis @ rot(pitch, yaw * side, bank * side * 1.43), scale)


def formation_exit(G, t):
    """Reverse angle, same airframe. The lens clears the tailplane and climbs."""
    u = t - CHASE
    sin, cos = math.sin, math.cos
    distance = 10.15 + 5.64 * ease_out(u, 0.0, 1.80) + 8.62 * ease(u, 1.32, 3.54)
    climb = 2.93 + 2.47 * ease_out(u, 0, 2.8)
    y = 2.06 - 0.30 * ease(u, 0, 2.6)
    eye = V(0, climb, 0)
    aim = V(0.053 * sin(2.9 * u), y, -distance)
    swing = bump(t, 19.04, 0.086) - bump(t, 19.40, 0.081)
    roll = 0.52 * sin(3.4 * u) + 1.72 * swing
    origin = V(0.167 * sin(2.34 * u), 0.044 * cos(u * 4.6), -distance)
    plane = tr(origin, rot(-0.36 + 1.35 * cos(u * 1.8), 180 + 1.74 * sin(2.3 * u), 3.58 * sin(2.1 * u - 0.8)))
    G["airlift"] = plane
    wings(G, plane, t)
    G["skybox"] = tr()
    G["coast"] = tr((1.7 * sin(u * 0.5), 0, 5.8 * u))
    chase_escorts(G, t, eye, aim, roll)
    lamps = [
        (origin + V(-5, 10, 3), V(1, 0.91, 0.76), 31, 6.2),
        (origin + V(4, 3, 9), V(0.71, 0.84, 1), 24, 3.24),
        (origin + V(1, -3, 6), V(0.37, 0.59, 0.83), 24, 1.28),
        (V(3, 6, -3.2), V(1, 0.86, 0.74), 23, 4.2),
        (origin + V(0, 4, -6), V(0.96, 0.96, 1), 24, 4.4),
    ]
    return eye, aim, roll, lamps
