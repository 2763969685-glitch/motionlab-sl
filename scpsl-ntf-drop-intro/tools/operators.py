"""Original cold-weather crew. World-space foot contacts and two-bone limb solves."""

import math

import numpy as np
from rig import STRIDE, V, add, ease, lerp, normal, rot, tr

# Colors and profile vary at a glance, even in the red cargo compartment.
#                         shell     soft suit  plates   lens       flashes
SUITS = {
    "op1": ("#254961", "#293B50", "#141F2B", "#6491A7", "#93C3D2"),
    "op2": ("#52524D", "#495048", "#292D2E", "#C87D3F", "#C5AB81"),
    "op3": ("#817661", "#918777", "#423F36", "#88BDCA", "#ECB650"),
    "op4": ("#243D53", "#394755", "#242C32", "#76B1BD", "#E1EFF4"),
}
DARK, RUBBER, STEEL = "#111920", "#0B1019", "#576576"


def build_operator(tag):
    shell, cloth, plate, lens, trim = SUITS[tag]
    cap, sgt = tag == "op4", tag == "op3"
    torso, head = tag + "_torso", tag + "_head"

    # Articulated thorax with a canted vest, padded webbing, buckles and radio.
    add(torso, "sphere", (0, 0.265, 0), (0.471, 0.595, 0.331), cloth)
    add(torso, "sphere", (0, 0.005, -0.017), (0.391, 0.243, 0.259), DARK)
    add(torso, "box", (0, 0.037, 0.003), (0.407, 0.077, 0.289), plate)
    add(torso, "box", (0, 0.043, 0.157), (0.089, 0.058, 0.032), STEEL)
    add(torso, "box", (0, 0.302, 0.088), (0.365, 0.383, 0.168), plate, (-5, 0, 0))
    add(torso, "box", (0, 0.275, -0.171), (0.352, 0.405, 0.17), DARK, (7, 0, 0))
    add(torso, "sphere", (0, 0.506, -0.026), (0.361, 0.172, 0.314), DARK)
    for s in (-1, 1):
        add(torso, "box", (0.148 * s, 0.403, 0.135), (0.062, 0.27, 0.071), cloth, (-13, 0, 9 * s))
        add(torso, "box", (0.144 * s, 0.407, 0.178), (0.065, 0.042, 0.022), STEEL, (-8, 0, 9 * s))
    for x in (-0.094, 0, 0.094):
        add(torso, "box", (x, 0.216, 0.187), (0.086, 0.158, 0.09), DARK, (-6, 0, 0))
        add(torso, "box", (x, 0.262, 0.202), (0.083, 0.052, 0.073), cloth, (-6, 0, 0))
    # Twin white identifier strokes, black unit tape; different rack hardware.
    add(torso, "box", (0, 0.393, 0.171), (0.178, 0.069, 0.029), RUBBER, (-5, 0, 0))
    for i in (-1, 1):
        add(torso, "box", (i * 0.021, 0.393, 0.188), (0.019, 0.042, 0.009), trim, (-5, 0, -16), 0.35)
    if cap or sgt:
        add(
            torso,
            "cylinder",
            (-0.179, 0.282, 0.183),
            (0.062, 0.193, 0.062),
            "#B0271A" if cap else "#C77B29",
            (-5, 0, -6),
        )
        add(torso, "cylinder", (-0.171, 0.378, 0.176), (0.063, 0.054, 0.063), STEEL, (-5, 0, -6))
        add(torso, "cylinder", (0.177, 0.57, -0.18), (0.013, 0.516, 0.013), RUBBER, (8, 0, -7))
    if cap:
        add(torso, "box", (0.202, 0.313, 0.11), (0.056, 0.136, 0.092), RUBBER)
        add(torso, "box", (0.202, 0.347, 0.158), (0.039, 0.011, 0.009), lens, glow=1.3)

    # Recessed visor with sloped temples, vented jaw and ear seals.
    add(head, "sphere", (0, 0.078, 0.002), (0.246, 0.297, 0.248), RUBBER)
    add(head, "sphere", (0, 0.158, -0.019), (0.311, 0.236, 0.332), shell)
    add(head, "box", (0, 0.163, 0.105), (0.263, 0.038, 0.126), plate, (9, 0, 0))
    add(head, "sphere", (0, 0.102, 0.088), (0.277, 0.129, 0.153), DARK)
    for s in (-1, 1):
        add(
            head,
            "box",
            (s * 0.06, 0.111, 0.149),
            (0.115, 0.066, 0.037),
            "#102D40" if tag != "op2" else "#47281D",
            (-5, 19 * s, 8 * s),
        )
        add(
            head,
            "box",
            (s * 0.056, 0.119, 0.17),
            (0.096, 0.008 if not sgt else 0.012, 0.012),
            lens,
            (-5, 19 * s, 8 * s),
            0.84,
        )
        add(
            head,
            "box",
            (s * 0.075, 0.044, 0.103),
            (0.065, 0.084, 0.067),
            plate if not cap else shell,
            (-18, 27 * s, -23 * s),
        )
        add(head, "cylinder", (s * 0.135, 0.086, -0.025), (0.104, 0.056, 0.115), DARK, (0, 0, 90))
    add(head, "sphere", (0, 0.023, 0.108), (0.148, 0.14, 0.15), plate)
    add(head, "cylinder", (0, 0.021, 0.153), (0.067, 0.041, 0.067), STEEL, (-73, 0, 0))
    add(head, "cylinder", (0, 0.015, 0.173), (0.05, 0.026, 0.05), RUBBER, (-73, 0, 0))
    if cap or tag == "op1":
        add(head, "box", (0, 0.217, 0.122), (0.133, 0.089, 0.082), DARK, (14, 0, 0))
        for s in (-1, 1):
            add(head, "cylinder", (s * 0.045, 0.252, 0.139), (0.073, 0.097, 0.073), plate, (65, 0, 0))
            add(head, "cylinder", (s * 0.045, 0.274, 0.184), (0.049, 0.012, 0.049), "#347082", (65, 0, 0), 0.7)
    else:
        add(head, "box", (0, 0.204, 0.124), (0.078, 0.073, 0.044), STEEL, (23, 0, 0))
        add(head, "box", (0, 0.205, 0.148), (0.051, 0.031, 0.029), RUBBER, (23, 0, 0))
    if cap:
        add(head, "box", (0, 0.265, -0.035), (0.086, 0.014, 0.112), trim, (5, 0, 0))
    for s, label in ((-1, "L"), (1, "R")):
        upper, lower = tag + "_upper" + label, tag + "_fore" + label
        add(upper, "sphere", (0, -0.144, 0), (0.182, 0.405, 0.184), cloth)
        add(upper, "box", (0.036 * s, -0.097, 0), (0.115, 0.166, 0.181), shell, (0, 0, 8 * s))
        add(upper, "box", (0.052 * s, -0.111, 0.089), (0.064, 0.032, 0.011), trim, (0, 0, 8 * s))
        add(lower, "sphere", (0, -0.11, 0), (0.158, 0.361, 0.164), cloth)
        add(lower, "cylinder", (0, -0.228, 0), (0.135, 0.087, 0.134), DARK)
        add(lower, "box", (0, -0.307, 0), (0.098, 0.129, 0.094), RUBBER, (0, 14 * s, 6 * s))
        add(lower, "sphere", (0, -0.336, 0.032), (0.097, 0.079, 0.086), plate)
        thigh, shin, boot = tag + "_thigh" + label, tag + "_shin" + label, tag + "_boot" + label
        add(thigh, "sphere", (0, -0.193, 0), (0.207, 0.576, 0.218), cloth)
        add(thigh, "box", (0.083 * s, -0.2, 0.017), (0.079, 0.177, 0.16), plate)
        add(shin, "sphere", (0, -0.188, 0), (0.176, 0.521, 0.172), cloth)
        add(shin, "box", (0, -0.023, 0.074), (0.137, 0.15, 0.071), plate, (8, 0, 0))
        add(boot, "box", (0, -0.064, 0.053), (0.152, 0.103, 0.266), RUBBER)
        add(boot, "cylinder", (0, 0.013, 0), (0.154, 0.159, 0.16), DARK)

    gun = tag + "_gear"
    # One rigid prop. Both hands solve to its sockets instead of swinging independently.
    add(gun, "box", (0.035, 0.048, 0), (0.298, 0.092, 0.068), DARK)
    add(gun, "box", (-0.188, 0.06, 0), (0.168, 0.074, 0.058), plate, (0, 0, -4))
    add(gun, "box", (0.253, 0.055, 0), (0.182, 0.077, 0.062), STEEL if sgt else plate)
    add(gun, "box", (0.099, -0.038, 0), (0.068, 0.115, 0.05), DARK, (0, 0, 12))
    add(gun, "cylinder", (0.396, 0.05, 0), (0.033, 0.13, 0.033), RUBBER, (0, 0, -90))
    add(gun, "cylinder", (-0.002, 0.124, 0), (0.051, 0.115, 0.051), RUBBER, (0, 0, -90))
    if cap or sgt:
        add(gun, "box", (0.133, 0.099, 0), (0.38, 0.014, 0.053), STEEL)
        add(gun, "cylinder", (0.474, 0.05, 0), (0.052, 0.085, 0.052), plate, (0, 0, -90))


def solve(a, b, bend, l1, l2):
    d = b - a
    n = normal(d)
    length = min(np.linalg.norm(d), l1 + l2 - 0.00001)
    along = (length * length + l1 * l1 - l2 * l2) / (2 * max(0.01, length))
    plane = normal(bend - n * np.dot(n, bend))
    return a + n * along + plane * math.sqrt(max(0, l1 * l1 - along * along))


def segment(a, b, forward, length):
    # Local -Y points down the bone, +Z is the surface normal of its front.
    y = normal(a - b)
    x = normal(np.cross(y, forward))
    return tr(a, np.stack((x, y, np.cross(x, y)), axis=1), np.linalg.norm(a - b) / length)


def actor(
    G,
    tag,
    t,
    path,
    *,
    yaw=0,
    head_yaw=0,
    nod=0,
    lean=0,
    walk=0,
    phase=0,
    crouch=0,
    tap=0,
    signal=0,
    check=0,
    relax=0,
):
    """Path returns ground origin in a camera-independent frame. Walks sample
    the midpoint of each planted foot's support window; feet stay there until liftoff."""
    i = int(tag[-1])
    yaw_rad = rot(y=yaw)
    pos = path(t) if callable(path) else V(*path)
    q = (t - phase) / STRIDE
    wave = math.sin(2 * math.pi * q)
    breath = math.sin(2.48 * t + 1.61 * i)
    stance = {1: 0.128, 2: 0.145, 3: 0.15, 4: 0.149}[i]
    hip = pos + V(
        0.025 * walk * wave, 0.983 - 0.058 * walk - 0.023 * walk * math.cos(4 * math.pi * q) - 0.359 * crouch, 0
    )
    base = tr(
        hip,
        yaw_rad
        @ rot(
            lean - 4.7 - 15 * crouch + breath * 0.92,
            4.8 * walk * wave + 1.61 * math.sin(t * 1.7 + i),
            -2 * walk * wave + 0.83 * breath,
        ),
    )
    G[tag + "_torso"] = base
    skull = base @ tr(
        (0, 0.56, 0.024),
        rot(
            nod + 5 + 10 * crouch + 0.65 * breath,
            head_yaw + 1.28 * math.sin(2.3 * t + i),
            -2.5 * tap + 1.53 * breath,
        ),
    )
    G[tag + "_head"] = skull
    # Carry across the chest, subtle breathing and wrist roll are shared by the hands.
    gear = base @ tr(
        (
            -0.098 - 0.029 * relax,
            0.174 + 0.09 * check + 0.01 * walk * wave - 0.057 * relax,
            0.297 + 0.043 * check,
        ),
        rot(-6, -13 - 6 * relax, -19 + 17 * check + 1.68 * breath - 6 * signal - 22 * relax),
    )
    G[tag + "_gear"] = gear

    def point(parent, local):
        return parent[:3, :3] @ V(*local) + parent[:3, 3]

    for s, label in ((-1, "L"), (1, "R")):
        # Hip, knee and ankle. The foot has its own orientation throughout stance.
        anchor = hip + yaw_rad @ V(s * 0.101, 0, 0)
        step = q + (0 if s < 0 else 0.5)
        k = math.floor(step)
        sub = step - k
        lift = ease(sub, 0.52, 1)
        pitch = 0
        if callable(path):
            p0 = phase + (k + 0.26 - (0 if s < 0 else 0.5)) * STRIDE
            plant = lerp(path(p0), path(p0 + STRIDE), lift)
            elevation = math.sin(math.pi * lift) * min(1, np.linalg.norm(path(p0 + STRIDE) - path(p0)) / 0.55)
            pitch = 19 * elevation
            plant = plant + V(0, 0.128 * elevation, 0)
        else:
            plant = pos
        ankle = plant + yaw_rad @ V(s * stance, 0.116, (0.038 * s) * (1 - walk) + crouch * (0.22 * s - 0.038))
        knee = solve(anchor, ankle, yaw_rad @ V(0.2 * s, 0, 1), 0.46, 0.46)
        G[tag + "_thigh" + label] = segment(anchor, knee, yaw_rad[:, 2], 0.46)
        G[tag + "_shin" + label] = segment(knee, ankle, yaw_rad[:, 2], 0.46)
        G[tag + "_boot" + label] = tr(ankle, yaw_rad @ rot(pitch, 9 * s, 0))

        shoulder = point(base, (0.233 * s, 0.471, 0))
        hand = point(gear, (0, 0, 0) if s < 0 else (0.257, 0.015, 0.015))
        if s > 0:
            hand = lerp(hand, point(base, (0.285, -0.116, 0.113)), relax)
            hand = lerp(hand, point(skull, (0.17, 0.085, 0)), tap)
            hand = lerp(
                hand,
                point(base, (0.425 - 0.087 * signal, 0.665 + 0.19 * math.sin(signal * math.pi), 0.457)),
                signal,
            )
        elbow = solve(
            shoulder,
            hand,
            base[:3, :3] @ V(0.37 * s + s * (0.77 * tap + 0.44 * signal), -1, -0.66),
            0.32,
            0.318,
        )
        G[tag + "_upper" + label] = segment(shoulder, elbow, base[:3, 2], 0.32)
        G[tag + "_fore" + label] = segment(elbow, hand, base[:3, 2], 0.318)
