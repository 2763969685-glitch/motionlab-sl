"""Camera matrices and primitive definitions for the Epsilon-11 stage.

Builds SL 15.0 native primitives (Cube/Cylinder/Sphere) and bakes a 20 Hz
camera-relative binary `.stage` v2 file with per-frame dynamic LightSourceToy tracks.

Authoring coordinates: right-handed meters (+X right, +Y up, -Z forward).
Export mirrors Z -> -Z for Unity left-handed (+Z forward) matching Stage.cs.
"""

import itertools

import numpy as np
from scipy.spatial.transform import Rotation

# The original edit runs at 60 fps. Network poses arrive every three frames.
# Cut keys suppress client smoothing. Distances are sampled only within a shot.
FLYBYS = (0.525, 0.806)
RADOME_PASS = 3.15
PROP_DPS = 2844.0
HZ = 20
DURATION = 22.05
FRAMES = round(DURATION * HZ) + 1
NUM_LIGHTS = 5
MAX_GROUPS = 80
MAX_TOYS = 650
RESERVED_TOYS = 2
AIR_END = 3.30
CHASE = 18.20
HANDOFF = 21.70

# Retime the articulated cabin choreography without changing gait or contact poses.
# Also drives lighting and the legacy lens filters. The fly-ins use true edit seconds.
EDIT = [0.0, AIR_END, 5.65, 8.30, 12.60, 13.55, 15.25, 17.55, 17.72, CHASE, DURATION]
ACTION = [0.0, 2.65, 4.80, 7.45, 11.75, 12.80, 14.40, 17.05, 17.38, 17.90, 19.20]


def action_time(seconds):
    return float(np.interp(seconds, EDIT, ACTION))


# Both edits retain the unabridged opening. Join during the blackout, exactly
# ten musical beats apart to within 4 ms and on a 60 Hz video boundary.
RATE = 48000
SAMPLES = round(DURATION * RATE)
INTRO_SAMPLES = 156800
RESUME_SAMPLES = 412800
SKIP_SAMPLES = RESUME_SAMPLES - INTRO_SAMPLES
BLEND = 1440


def compact_mix(source):
    if len(source) != SAMPLES:
        raise ValueError("Expected the full 48 kHz master")
    out = np.concatenate((source[:INTRO_SAMPLES], source[RESUME_SAMPLES:]))
    # Centered constant-sum crossfade. Match EntrySound.Enable, including endpoints.
    a, b = INTRO_SAMPLES, RESUME_SAMPLES
    fade = np.arange(BLEND * 2, dtype=np.float32) / (2 * BLEND - 1)
    w = (fade * fade * (3 - 2 * fade)).reshape((-1,) + (1,) * (out.ndim - 1))
    mix = source[a - BLEND : a + BLEND] * (1 - w) + source[b - BLEND : b + BLEND] * w
    out[a - BLEND : a + BLEND] = np.rint(mix) if np.issubdtype(out.dtype, np.integer) else mix
    return out


# Footfall clock in cabin choreography seconds.
STRIDE = 0.85
SCOUT_PHASE = 3.21
LEAD_PLANT = -0.73
CROSSINGS = (
    (8.82, 0.035, 0.67, 1.71),
    (9.87, 0.091, 0.67, 1.77),
    (10.99, -0.122, -0.66, 1.63),
    (11.73, 0.018, -0.114, 1.46),
)
FORM_PHASE = {"op4": 12.77, "op3": 12.94, "op2": 13.13, "op1": 13.38}

# Stage key 58 and 60 have non-uniform presentation timestamps. This keeps
# the two four-frame holds on the original beat without raising the update rate.
ZOOM_CUTS = (1.0, 2.05, 2.85, 2.90, 3.00, 3.10)
PRESENTATION_FRAMES = (171, 175, 177, 179, 183, 186, 189)


def playback_frame(frame):
    """Map elapsed seconds * HZ to an exposure key, as in Stage.PlaybackKey."""
    if not 57 <= frame < 63:
        return frame
    displayed = frame * 3
    for key, (start, end) in enumerate(itertools.pairwise(PRESENTATION_FRAMES), 57):
        if displayed < end - 1e-5:
            return key + max(0.0, (displayed - start) / (end - start))
    return 63.0


SHOT_CUT_TIMES = (*ZOOM_CUTS, AIR_END, 5.65, 8.30, 12.60, 13.55, CHASE, HANDOFF)
CUT_FRAMES = [round(t * HZ) for t in SHOT_CUT_TIMES]


def V(*p):
    return np.array(p, dtype=float)


def normal(v):
    n = np.linalg.norm(v)
    return v / n if n > 1e-9 else np.array([0.0, 0.0, 1.0])


def clamp(x, lo=0.0, hi=1.0):
    return max(lo, min(hi, x))


def ease(t, a, b):
    if b <= a:
        return 1.0 if t >= a else 0.0
    u = clamp((t - a) / (b - a))
    return u * u * (3.0 - 2.0 * u)


def ease_out(t, a, b):
    u = clamp((t - a) / max(1e-6, b - a))
    s = 1.0 - u
    return 1.0 - s * s * s


def ease_in(t, a, b):
    u = clamp((t - a) / max(1e-6, b - a))
    return u * u * u


def lerp(a, b, u):
    return np.asarray(a, float) * (1.0 - u) + np.asarray(b, float) * u


def rot(x=0.0, y=0.0, z=0.0):
    return Rotation.from_euler("xyz", (x, y, z), degrees=True).as_matrix()


def tr(p=(0.0, 0.0, 0.0), r=None, s=1.0):
    m = np.eye(4)
    m[:3, 3] = p
    m[:3, :3] = (np.eye(3) if r is None else r) * s
    return m


def look(eye, target, roll=0.0):
    eye = np.asarray(eye, float)
    target = np.asarray(target, float)
    z = normal(eye - target)
    up_ref = np.array([0.0, 1.0, 0.0])
    if abs(np.dot(z, up_ref)) > 0.995:
        up_ref = np.array([0.0, 0.0, 1.0])
    x = normal(np.cross(up_ref, z))
    y = np.cross(z, x)
    R = rot(z=roll) @ np.array([x, y, z])
    return tr(-R @ eye, R)


parts = []
names = []


def ensure_group(name):
    if name not in names:
        names.append(name)
    return names.index(name)


def add(group, shape, pos, size, color, euler=(0.0, 0.0, 0.0), glow=0.0):
    g = ensure_group(group)
    rgb = [int(color[i : i + 2], 16) for i in (1, 3, 5)]
    kind = ["box", "cylinder", "sphere"].index(shape)
    parts.append((g, kind, tr(pos, rot(*euler)), np.array(size, float), rgb, float(glow)))
