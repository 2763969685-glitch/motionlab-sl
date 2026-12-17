#!/usr/bin/env python3
"""
SCP:SL Crimson Bio-Vat (BIO-VAT SECTOR 09) — Segmented & Multi-LOD Scene Compiler.

Compiles the Dongjun_art / Blender cylindrical crimson bio-vat containment chamber
into a compact CV02 binary (`src/crimsonvat.bin`) for SCP:SL 14.2.9 + LabAPI 1.1.7,
plus `studio/scene_preview_data.json` so the offline HTML 3D viewer replays the EXACT
same AdminToy primitives, segments, LOD masks, lights, and 5-root keyframes.

Coordinate Mapping:
  Authoring coordinates are Three.js RH (+X right, +Y up, +Z toward viewer).
  Unity LH (SCP:SL AdminToy, LookRotation(0,0)->+Z) maps z_unity = -z_three.
"""

from __future__ import annotations

import json
import math
import struct
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parent.parent
SRC_DIR = ROOT_DIR / "src"
STUDIO_DIR = ROOT_DIR / "studio"

MAGIC = 0x32305643  # "CV02"
VERSION = 2
FPS = 30
DURATION = 9.0
FRAMES = int(round(DURATION * FPS))  # 270
ROOT_COUNT = 5
SEGMENT_COUNT = 3
LIGHT_CHANNELS = 7

# Primitive kinds matching Stage.cs
KIND_CUBE = 0
KIND_SPHERE = 1
KIND_CYLINDER = 2
KIND_LIGHT = 3

# LOD bitmask flags
LOD_STD = 1
LOD_LITE = 2
LOD_ULTRA = 4
LOD_ALL = LOD_STD | LOD_LITE | LOD_ULTRA
LOD_STD_LITE = LOD_STD | LOD_LITE

# Part flags
FLAG_NONE = 0
FLAG_RETIRE_SEG0 = 1  # Retired early once camera clears tunnel onto catwalk (t >= 3.35s)

# Dynamic Light Channels (0..6)
CH_STATIC = 0
CH_TUNNEL = 1
CH_COLD_SHAFT = 2
CH_VAT_CORE = 3
CH_VAT_SPILL = 4
CH_CANISTERS = 5
CH_CATWALK_RIM = 6

# Root IDs (0..4)
ROOT_WORLD = 0
ROOT_DRONE_L = 1
ROOT_DRONE_R = 2
ROOT_SUBJECT = 3
ROOT_SHUTTER = 4


# ---------- Unity LH Vector & Quaternion Math ----------

def v_add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def v_sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def v_mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def v_dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def v_len(a): return math.sqrt(v_dot(a, a))

def v_norm(a):
    l = v_len(a)
    return (0.0, 0.0, 1.0) if l < 1e-8 else (a[0] / l, a[1] / l, a[2] / l)

def v_cross_lh(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )

def q_norm(q):
    l = math.sqrt(q[0]**2 + q[1]**2 + q[2]**2 + q[3]**2)
    return (0.0, 0.0, 0.0, 1.0) if l < 1e-8 else (q[0]/l, q[1]/l, q[2]/l, q[3]/l)

def q_conj(q): return (-q[0], -q[1], -q[2], q[3])

def q_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return q_norm((
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    ))

def q_rotate_vec(q, v):
    qx, qy, qz, qw = q
    vx, vy, vz = v
    tx = 2.0 * (qy * vz - qz * vy)
    ty = 2.0 * (qz * vx - qx * vz)
    tz = 2.0 * (qx * vy - qy * vx)
    return (
        vx + qw * tx + (qy * tz - qz * ty),
        vy + qw * ty + (qz * tx - qx * tz),
        vz + qw * tz + (qx * ty - qy * tx),
    )

def q_from_axis_angle(axis, rad):
    ax, ay, az = v_norm(axis)
    h = rad * 0.5
    s = math.sin(h)
    return q_norm((ax * s, ay * s, az * s, math.cos(h)))

def q_from_basis(right, up, fwd):
    m00, m10, m20 = right
    m01, m11, m21 = up
    m02, m12, m22 = fwd
    tr = m00 + m11 + m22
    if tr > 0.0:
        s = math.sqrt(tr + 1.0) * 2.0
        qw = 0.25 * s
        qx = (m21 - m12) / s
        qy = (m02 - m20) / s
        qz = (m10 - m01) / s
    elif m00 > m11 and m00 > m22:
        s = math.sqrt(1.0 + m00 - m11 - m22) * 2.0
        qw = (m21 - m12) / s
        qx = 0.25 * s
        qy = (m01 + m10) / s
        qz = (m02 + m20) / s
    elif m11 > m22:
        s = math.sqrt(1.0 + m11 - m00 - m22) * 2.0
        qw = (m02 - m20) / s
        qx = (m01 + m10) / s
        qy = 0.25 * s
        qz = (m12 + m21) / s
    else:
        s = math.sqrt(1.0 + m22 - m00 - m11) * 2.0
        qw = (m10 - m01) / s
        qx = (m02 + m20) / s
        qy = (m12 + m21) / s
        qz = 0.25 * s
    return q_norm((qx, qy, qz, qw))

def q_look_at_lh(eye, target, world_up=(0.0, 1.0, 0.0)):
    fwd = v_norm(v_sub(target, eye))
    right = v_norm(v_cross_lh(world_up, fwd))
    up = v_norm(v_cross_lh(fwd, right))
    return q_from_basis(right, up, fwd)

def q_from_to(u, v):
    u = v_norm(u)
    v = v_norm(v)
    d = max(-1.0, min(1.0, v_dot(u, v)))
    if d > 0.999999:
        return (0.0, 0.0, 0.0, 1.0)
    if d < -0.999999:
        ortho = (1.0, 0.0, 0.0) if abs(u[0]) < 0.9 else (0.0, 0.0, 1.0)
        return q_from_axis_angle(v_cross_lh(u, ortho), math.pi)
    c = v_cross_lh(u, v)
    return q_norm((c[0], c[1], c[2], 1.0 + d))

def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)

def smootherstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)

def lerp(a, b, t): return a + (b - a) * t
def v_lerp(a, b, t): return (lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t))

def rh_to_lh_pos(p): return (p[0], p[1], -p[2])


# ---------- Color Palette (Matching Dongjun_art Crimson Bio-Vat) ----------

def rgba(hex_str: str, alpha: int = 255) -> int:
    s = hex_str.lstrip("#")
    return (int(s[0:2], 16) << 24) | (int(s[2:4], 16) << 16) | (int(s[4:6], 16) << 8) | (alpha & 0xFF)

C_WALL_STEEL    = rgba("#2d3138")
C_TRUSS_IRON    = rgba("#23262c")
C_MAROON_ARMOR  = rgba("#5c383e")
C_GUNMETAL      = rgba("#1e2127")
C_BRIGHT_STEEL  = rgba("#89929c")
C_CABLE_DARK    = rgba("#16181d")
C_VEIN_CRIMSON  = rgba("#88161c")
C_VAT_GLASS     = rgba("#d9141d", 132)   # Luminous translucent crimson bio-fluid glass
C_CANISTER_RED  = rgba("#f0242c")
C_SUBJECT_GLOW  = rgba("#ff5e4d")
C_SUBJECT_HEART = rgba("#ffe2d1")
C_EYE_RED       = rgba("#ff1e24")
C_BLADE_RED     = rgba("#ff242a")
C_WATCHER_CLOAK = rgba("#2d3139")
C_WATCHER_ARMOR = rgba("#98a2ad")
C_COLD_LAMP     = rgba("#dcedff")
C_HAZARD        = rgba("#cf9317")


class VatSceneCompiler:
    def __init__(self):
        self.parts = []  # dicts matching CV02 binary PartSpec

    def add_prim(self, root_id, seg_id, kind, lod_mask, color_rgba, pos_lh, size, rot_lh=(0, 0, 0, 1), flags=FLAG_NONE):
        self.parts.append({
            "r": root_id,
            "s": seg_id,
            "k": kind,
            "l": lod_mask,
            "c": 0,
            "f": flags,
            "rgba": color_rgba,
            "p": [round(pos_lh[0], 4), round(pos_lh[1], 4), round(pos_lh[2], 4)],
            "sz": [round(max(0.01, size[0]), 4), round(max(0.01, size[1]), 4), round(max(0.01, size[2]), 4)],
            "q": [round(x, 5) for x in q_norm(rot_lh)],
        })

    def add_box_rh(self, root_id, seg_id, lod_mask, color_rgba, pos_rh, size, yaw_rh=0.0, pitch_rh=0.0, roll_rh=0.0, flags=FLAG_NONE):
        # Convert RH Euler (yaw around Y, pitch around X, roll around Z) -> LH quaternion
        qy = q_from_axis_angle((0, 1, 0), -yaw_rh)
        qx = q_from_axis_angle((1, 0, 0), -pitch_rh)
        qz = q_from_axis_angle((0, 0, 1), roll_rh)
        q = q_mul(qy, q_mul(qx, qz))
        self.add_prim(root_id, seg_id, KIND_CUBE, lod_mask, color_rgba, rh_to_lh_pos(pos_rh), size, q, flags)

    def add_cyl_rh(self, root_id, seg_id, lod_mask, color_rgba, pos_rh, diameter, height, rot_lh=(0, 0, 0, 1), flags=FLAG_NONE):
        self.add_prim(root_id, seg_id, KIND_CYLINDER, lod_mask, color_rgba, rh_to_lh_pos(pos_rh), (diameter, height, diameter), rot_lh, flags)

    def add_sphere_rh(self, root_id, seg_id, lod_mask, color_rgba, pos_rh, size, rot_lh=(0, 0, 0, 1), flags=FLAG_NONE):
        self.add_prim(root_id, seg_id, KIND_SPHERE, lod_mask, color_rgba, rh_to_lh_pos(pos_rh), size, rot_lh, flags)

    def add_rod_rh(self, root_id, seg_id, lod_mask, color_rgba, p0_rh, p1_rh, diameter, kind=KIND_CYLINDER, flags=FLAG_NONE):
        a = rh_to_lh_pos(p0_rh)
        b = rh_to_lh_pos(p1_rh)
        diff = v_sub(b, a)
        length = v_len(diff)
        if length < 0.02:
            return
        mid = v_mul(v_add(a, b), 0.5)
        q = q_from_to((0.0, 1.0, 0.0), diff)
        self.add_prim(root_id, seg_id, kind, lod_mask, color_rgba, mid, (diameter, length, diameter), q, flags)

    def add_light_rh(self, root_id, seg_id, lod_mask, channel, color_rgba, pos_rh, light_range, base_intensity, flags=FLAG_NONE):
        self.parts.append({
            "r": root_id,
            "s": seg_id,
            "k": KIND_LIGHT,
            "l": lod_mask,
            "c": channel,
            "f": flags,
            "rgba": color_rgba,
            "p": [round(pos_rh[0], 4), round(pos_rh[1], 4), round(-pos_rh[2], 4)],
            "sz": [round(light_range, 3), round(base_intensity, 3), 1.0],
            "q": [0.0, 0.0, 0.0, 1.0],
        })

    def build_all(self):
        self._build_seg0_tunnel_and_core_shell()
        self._build_seg1_truss_catwalk_pumps_watcher()
        self._build_seg2_vat_canisters_drones_subject()

    # ---------- SEGMENT 0: Entry Tunnel + Rising Blast Shutter + Core Abyss Shell ----------
    def _build_seg0_tunnel_and_core_shell(self):
        # Tunnel origin flush with R=15.6m cylinder opening: (-8.75, 2.65, 12.85), yaw = -0.60 rad
        t_orig = (-8.75, 2.65, 12.85)
        yaw = -0.60
        cy, sy = math.cos(yaw), math.sin(yaw)

        def t_world(lx, ly, lz):
            return (t_orig[0] + lx * cy + lz * sy, t_orig[1] + ly, t_orig[2] - lx * sy + lz * cy)

        # Enclosed tunnel geometry (flagged FLAG_RETIRE_SEG0 -> destroyed early after t >= 3.35s!)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, t_world(0, -0.11, 2.2), (3.8, 0.22, 4.4), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_TRUSS_IRON, t_world(0, 3.68, 2.2), (3.8, 0.26, 4.4), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_WALL_STEEL, t_world(-1.84, 1.78, 2.2), (0.28, 3.55, 4.4), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_WALL_STEEL, t_world(1.84, 1.78, 2.2), (0.28, 3.55, 4.4), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, t_world(0, 1.78, 4.54), (3.9, 3.6, 0.28), yaw, flags=FLAG_RETIRE_SEG0)
        # Heavy doorway frame
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, t_world(-1.62, 1.78, 0.05), (0.34, 3.75, 0.54), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, t_world(1.62, 1.78, 0.05), (0.34, 3.75, 0.54), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, t_world(0, 3.62, 0.05), (3.8, 0.4, 0.56), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_COLD_LAMP, t_world(0, 3.5, 2.0), (1.5, 0.08, 0.28), yaw, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_WORLD, 0, LOD_STD_LITE, C_EYE_RED, t_world(0, 3.33, 0.36), (0.65, 0.12, 0.14), yaw, flags=FLAG_RETIRE_SEG0)
        # Tunnel overhead cold lamp (retires with Seg 0!)
        self.add_light_rh(ROOT_WORLD, 0, LOD_ALL, CH_TUNNEL, C_COLD_LAMP, t_world(0, 2.95, 1.85), 9.5, 2.6, flags=FLAG_RETIRE_SEG0)

        # Root 4: Vertical Armored Blast Shutter (local to Root 4 at t_world(0, 0, 0.05), yaw=-0.58)
        self.add_box_rh(ROOT_SHUTTER, 0, LOD_ALL, C_MAROON_ARMOR, (0, 1.75, 0), (3.24, 3.5, 0.22), 0.0, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_SHUTTER, 0, LOD_ALL, C_HAZARD, (0, 1.55, 0), (3.1, 0.28, 0.28), 0.0, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_SHUTTER, 0, LOD_STD_LITE, C_TRUSS_IRON, (0, 2.65, 0), (2.88, 0.92, 0.28), 0.0, flags=FLAG_RETIRE_SEG0)
        self.add_box_rh(ROOT_SHUTTER, 0, LOD_STD_LITE, C_TRUSS_IRON, (0, 0.65, 0), (2.88, 0.84, 0.28), 0.0, flags=FLAG_RETIRE_SEG0)

        # Core Cylindrical Mega-Hall Envelope (12-sided dark steel wall at R=15.6m, doorway cutout at entry sector!)
        R = 15.6
        H = 16.0
        wall_sides = 12
        chord = 2.0 * R * math.sin(math.pi / wall_sides) + 0.35
        for i in range(wall_sides):
            a = (i / wall_sides) * math.pi * 2.0 + 0.08
            wx = math.cos(a) * R
            wz = math.sin(a) * R
            wall_yaw = -a + math.pi / 2.0
            if abs(a - 2.17) < 0.28:
                # Upper lintel panel above doorway (y = 6.3..16.0) so tunnel view is 100% unobstructed!
                self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_WALL_STEEL, (wx, 11.15, wz), (chord, 9.7, 0.36), wall_yaw)
            else:
                self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_WALL_STEEL, (wx, H / 2.0, wz), (chord, H, 0.36), wall_yaw)

        self.add_cyl_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, (0, -0.2, 0), 32.0, 0.4)
        self.add_cyl_rh(ROOT_WORLD, 0, LOD_ALL, C_CABLE_DARK, (0, H + 0.2, 0), 32.0, 0.4)

        # Catwalk Main Deck & Vat Base Core (visible immediately as blast shutter lifts!)
        cw_start = (-8.9, 2.65, 12.95)
        cw_end = (0.4, 2.65, 4.35)
        cw_mid = v_mul(v_add(cw_start, cw_end), 0.5)
        cw_dx, cw_dz = cw_end[0] - cw_start[0], cw_end[2] - cw_start[2]
        cw_len = math.hypot(cw_dx, cw_dz)
        cw_yaw = math.atan2(cw_dx, cw_dz)
        self.add_box_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, cw_mid, (1.88, 0.18, cw_len), cw_yaw)
        # Vat pedestal lower & mid silhouette
        self.add_cyl_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, (0, 0.72, 0), 9.2, 1.45)
        self.add_cyl_rh(ROOT_WORLD, 0, LOD_ALL, C_MAROON_ARMOR, (0, 1.92, 0), 7.5, 0.95)
        self.add_cyl_rh(ROOT_WORLD, 0, LOD_ALL, C_GUNMETAL, (0, 2.82, 0), 5.0, 0.88)

        # Overhead cold shaft light + catwalk rim light (active from Beat 1)
        self.add_light_rh(ROOT_WORLD, 0, LOD_ALL, CH_COLD_SHAFT, C_COLD_LAMP, (-2.2, 13.8, 3.8), 24.0, 3.2)
        self.add_light_rh(ROOT_WORLD, 0, LOD_STD_LITE, CH_CATWALK_RIM, rgba("#a3c2e0"), (-7.4, 6.2, 9.8), 14.0, 2.2)

    # ---------- SEGMENT 1: Cylindrical Lattice Trusses, Catwalk Rails, Watcher, Hydraulic Pumps ----------
    def _build_seg1_truss_catwalk_pumps_watcher(self):
        R = 14.8
        H = 15.8

        # 8 Prominent Vertical Steel Lattice Truss Columns with Cross-Braces around the camera FOV!
        truss_angles = [-2.55, -2.05, -1.55, -1.05, -0.55, -0.05, 0.45, 0.95]
        for idx, a in enumerate(truss_angles):
            lod_col = LOD_ALL if idx % 2 == 0 else LOD_STD_LITE
            tx, tz = math.cos(a) * R, math.sin(a) * R
            nx, nz = -math.sin(a), math.cos(a)  # tangent vector
            # Twin vertical truss rails
            self.add_rod_rh(ROOT_WORLD, 1, lod_col, C_TRUSS_IRON, (tx - nx * 0.5, 0.0, tz - nz * 0.5), (tx - nx * 0.5, H, tz - nz * 0.5), 0.16, KIND_CUBE)
            self.add_rod_rh(ROOT_WORLD, 1, lod_col, C_TRUSS_IRON, (tx + nx * 0.5, 0.0, tz + nz * 0.5), (tx + nx * 0.5, H, tz + nz * 0.5), 0.16, KIND_CUBE)
            # X-brace diagonals in visible mid/upper bays (Standard + Lite!)
            for by in (3.0, 7.0, 11.0):
                p_bl = (tx - nx * 0.5, by, tz - nz * 0.5)
                p_br = (tx + nx * 0.5, by, tz + nz * 0.5)
                p_tl = (tx - nx * 0.5, by + 3.6, tz - nz * 0.5)
                p_tr = (tx + nx * 0.5, by + 3.6, tz + nz * 0.5)
                self.add_rod_rh(ROOT_WORLD, 1, LOD_STD if by == 11.0 else LOD_STD_LITE, C_TRUSS_IRON, p_bl, p_tr, 0.09, KIND_CUBE)
                self.add_rod_rh(ROOT_WORLD, 1, LOD_STD, C_TRUSS_IRON, p_br, p_tl, 0.09, KIND_CUBE)

        # Horizontal Circular Ring Girders at y = 8.6 & y = 12.8 (segmented straight chords)
        for ry in (8.6, 12.8):
            lod_r = LOD_ALL if ry == 8.6 else LOD_STD_LITE
            for i in range(len(truss_angles) - 1):
                a0, a1 = truss_angles[i], truss_angles[i + 1]
                self.add_rod_rh(
                    ROOT_WORLD, 1, lod_r, C_TRUSS_IRON,
                    (math.cos(a0) * R, ry, math.sin(a0) * R),
                    (math.cos(a1) * R, ry, math.sin(a1) * R),
                    0.28, KIND_CUBE,
                )

        # Catwalk Handrails, Pillars & Cabinets
        cw_start = (-8.9, 2.65, 12.95)
        cw_end = (0.4, 2.65, 4.35)
        cw_dx, cw_dz = cw_end[0] - cw_start[0], cw_end[2] - cw_start[2]
        cw_len = math.hypot(cw_dx, cw_dz)
        ux, uz = cw_dx / cw_len, cw_dz / cw_len
        rx, rz = uz, -ux  # side normal
        cw_yaw = math.atan2(cw_dx, cw_dz)

        for side in (-0.9, 0.9):
            p0 = (cw_start[0] + rx * side, 3.7, cw_start[2] + rz * side)
            p1 = (cw_end[0] + rx * side, 3.7, cw_end[2] + rz * side)
            self.add_rod_rh(ROOT_WORLD, 1, LOD_ALL, C_TRUSS_IRON, p0, p1, 0.08, KIND_CUBE)
            p0m = (p0[0], 3.2, p0[2])
            p1m = (p1[0], 3.2, p1[2])
            self.add_rod_rh(ROOT_WORLD, 1, LOD_STD_LITE, C_TRUSS_IRON, p0m, p1m, 0.055, KIND_CUBE)
            # Support posts & under-deck pillars
            for k in range(5):
                frac = (k + 0.5) / 5.0
                px = lerp(cw_start[0], cw_end[0], frac) + rx * side
                pz = lerp(cw_start[2], cw_end[2], frac) + rz * side
                self.add_box_rh(ROOT_WORLD, 1, LOD_STD_LITE, C_TRUSS_IRON, (px, 3.18, pz), (0.07, 1.05, 0.07), cw_yaw)
                if k % 2 == 0:
                    self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_TRUSS_IRON, (px, 1.32, pz), 0.22, 2.65)

        # Industrial junction boxes & foreground left twin-drum rig
        self.add_box_rh(ROOT_WORLD, 1, LOD_ALL, C_MAROON_ARMOR, (-3.55, 3.25, 4.95), (1.15, 1.45, 0.92), 0.35)
        self.add_box_rh(ROOT_WORLD, 1, LOD_STD_LITE, C_TRUSS_IRON, (4.75, 2.35, 2.85), (1.1, 1.35, 0.95), -0.4)
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_MAROON_ARMOR, (-8.15, 3.25, 9.85), 0.58, 1.25)
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_MAROON_ARMOR, (-7.55, 3.25, 9.45), 0.58, 1.25)
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_STD_LITE, C_GUNMETAL, (-7.25, 2.6, 9.95), 0.85, 0.16, q_from_axis_angle((0, 0, 1), 1.57))

        # Cloaked Hooded Watcher standing on left third of catwalk (framing vat cleanly!)
        wx, wy, wz = -5.35, 2.74, 7.85
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_WATCHER_ARMOR, (wx - 0.1, wy + 0.44, wz), 0.14, 0.86)
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_WATCHER_ARMOR, (wx + 0.1, wy + 0.44, wz), 0.14, 0.86)
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_WATCHER_ARMOR, (wx, wy + 1.15, wz), 0.4, 0.58)
        self.add_box_rh(ROOT_WORLD, 1, LOD_ALL, C_WATCHER_CLOAK, (wx - 0.16, wy + 0.84, wz + 0.16), (0.58, 1.38, 0.16), 0.65)
        self.add_sphere_rh(ROOT_WORLD, 1, LOD_ALL, C_WATCHER_CLOAK, (wx, wy + 1.56, wz), (0.31, 0.36, 0.34))
        self.add_rod_rh(ROOT_WORLD, 1, LOD_ALL, C_BLADE_RED, (wx + 0.18, wy + 1.18, wz - 0.12), (wx + 0.68, wy + 0.08, wz - 0.34), 0.045, KIND_CYLINDER)

        # Central Vat Collar + 4 Massive Angled Hydraulic Pump Barrels + Sweeping Floor Power Conduits
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_BRIGHT_STEEL, (0, 3.45, 0), 3.7, 0.48)
        self.add_cyl_rh(ROOT_WORLD, 1, LOD_ALL, C_GUNMETAL, (0, 4.35, 0), 4.85, 0.28)
        for idx, a in enumerate((0.68, 2.46, 3.82, 5.60)):
            lod_p = LOD_ALL if idx < 2 else LOD_STD_LITE
            p0 = (math.cos(a) * 1.95, 4.35, math.sin(a) * 1.95)
            p1 = (math.cos(a) * 3.95, 3.25, math.sin(a) * 3.95)
            self.add_rod_rh(ROOT_WORLD, 1, lod_p, C_MAROON_ARMOR, p0, p1, 0.96, KIND_CYLINDER)
            self.add_rod_rh(ROOT_WORLD, 1, LOD_STD_LITE, C_BRIGHT_STEEL, p1, (math.cos(a) * 4.35, 3.03, math.sin(a) * 4.35), 0.72, KIND_CYLINDER)
            # Blood-red bio-veins coiled around front pumps!
            mid_v = v_lerp(p0, p1, 0.55)
            self.add_rod_rh(ROOT_WORLD, 1, LOD_STD_LITE if idx < 2 else LOD_STD, C_VEIN_CRIMSON,
                            (mid_v[0] - 0.35, mid_v[1] + 0.45, mid_v[2] + 0.25),
                            (mid_v[0] + 0.32, mid_v[1] - 0.55, mid_v[2] - 0.15), 0.12, KIND_CYLINDER)

        # 6 Radial Floor Conduits curving down vat pedestal
        for i in range(6):
            a = (i / 6.0) * math.pi * 2.0 + 0.25
            lod_c = LOD_ALL if i % 2 == 0 else LOD_STD_LITE
            p0 = (math.cos(a) * 1.75, 3.3, math.sin(a) * 1.75)
            p1 = (math.cos(a) * 3.4, 2.0, math.sin(a) * 3.4)
            p2 = (math.cos(a) * 5.2, 0.25, math.sin(a) * 5.2)
            self.add_rod_rh(ROOT_WORLD, 1, lod_c, C_CABLE_DARK, p0, p1, 0.24)
            self.add_rod_rh(ROOT_WORLD, 1, LOD_STD_LITE, C_CABLE_DARK, p1, p2, 0.24)

    # ---------- SEGMENT 2: Crimson Bio-Vat Glass, Ribs, 6 Hanging Canisters, Drones & Suspended Subject ----------
    def _build_seg2_vat_canisters_drones_subject(self):
        # A. Towering Faceted Crimson Glass Bio-Vat (6 angled translucent crimson panes + 6 bolted steel ribs!)
        r_bot, y_bot = 1.44, 3.55
        r_sh, y_sh = 2.62, 8.15
        r_top, y_top = 1.88, 9.75

        # Lower & upper translucent crimson vessel volumes rotated +30deg so flat glass faces hero camera!
        vat_rot = math.pi / 6.0
        for i in range(6):
            a0 = (i / 6.0) * math.pi * 2.0 + vat_rot
            a1 = ((i + 1) / 6.0) * math.pi * 2.0 + vat_rot
            am = 0.5 * (a0 + a1)
            # Lower outward-sloping crimson glass panel (y 3.55 -> 8.15)
            r_mid = 0.5 * (r_bot + r_sh) * math.cos(math.pi / 6.0)
            y_mid = 0.5 * (y_bot + y_sh)
            panel_w = 2.0 * (0.5 * (r_bot + r_sh)) * math.sin(math.pi / 6.0)
            slope_len = math.hypot(r_sh - r_bot, y_sh - y_bot)
            tilt = -math.atan2(r_sh - r_bot, y_sh - y_bot)
            # Build orientation directly in LH so panel normal points radially outward & slightly down
            out_dir = v_norm((math.cos(am), 0.0, -math.sin(am)))
            right_dir = v_norm(v_cross_lh((0.0, 1.0, 0.0), out_dir))
            up_slope = v_norm(v_add((0.0, math.cos(tilt), 0.0), v_mul(out_dir, -math.sin(tilt))))
            fwd_slope = v_norm(v_cross_lh(right_dir, up_slope))
            q_pane = q_from_basis(right_dir, up_slope, fwd_slope)
            self.add_prim(ROOT_WORLD, 2, KIND_CUBE, LOD_ALL, C_VAT_GLASS,
                          (math.cos(am) * r_mid, y_mid, -math.sin(am) * r_mid),
                          (panel_w, slope_len, 0.08), q_pane)

            # Heavy bolted vertical steel rib along edge a0
            p_b = (math.cos(a0) * 1.48, y_bot, math.sin(a0) * 1.48)
            p_s = (math.cos(a0) * 2.72, y_sh, math.sin(a0) * 2.72)
            p_t = (math.cos(a0) * 1.96, y_top, math.sin(a0) * 1.96)
            self.add_rod_rh(ROOT_WORLD, 2, LOD_ALL, C_GUNMETAL, p_b, p_s, 0.28, KIND_CUBE)
            self.add_rod_rh(ROOT_WORLD, 2, LOD_ALL, C_GUNMETAL, p_s, p_t, 0.28, KIND_CUBE)
            self.add_box_rh(ROOT_WORLD, 2, LOD_STD_LITE, C_MAROON_ARMOR, p_s, (0.36, 0.82, 0.26), -a0 + math.pi / 2.0)

        # Bright crimson liquid meniscus cap at upper shoulder + heavy top manifold crown
        self.add_cyl_rh(ROOT_WORLD, 2, LOD_ALL, C_CANISTER_RED, (0, 8.95, 0), 4.15, 0.85)
        self.add_cyl_rh(ROOT_WORLD, 2, LOD_ALL, C_MAROON_ARMOR, (0, 10.15, 0), 4.2, 0.88)
        self.add_cyl_rh(ROOT_WORLD, 2, LOD_ALL, C_GUNMETAL, (0, 10.85, 0), 3.6, 0.56)

        # Vertical central umbilical pipes climbing into dark ceiling
        for i in range(6):
            a = (i / 6.0) * math.pi * 2.0
            r = 0.65 + (i % 2) * 0.42
            lod_u = LOD_ALL if i < 3 else LOD_STD_LITE
            self.add_cyl_rh(ROOT_WORLD, 2, lod_u, C_BRIGHT_STEEL if i % 2 == 0 else C_CABLE_DARK,
                            (math.cos(a) * r, 13.4, math.sin(a) * r), 0.22, 5.2)

        # B. 6 Suspended Glowing Crimson Cylindrical Bio-Fluid Canisters on Radial Spokes!
        canisters = [
            (-3.95, 10.65, 2.35, 0.96, 1.55, LOD_ALL),
            (-2.95, 9.25, 3.15, 1.04, 1.75, LOD_ALL),
            (-5.45, 7.45, 2.85, 0.96, 1.65, LOD_STD_LITE),
            (2.85, 11.45, 2.65, 1.16, 1.95, LOD_ALL),
            (2.95, 8.65, 2.85, 1.04, 1.72, LOD_ALL),
            (5.55, 7.75, 1.85, 1.00, 1.68, LOD_STD_LITE),
        ]
        for idx, (cx, cy, cz, cd, ch, lod_c) in enumerate(canisters):
            self.add_cyl_rh(ROOT_WORLD, 2, lod_c, C_CANISTER_RED, (cx, cy, cz), cd, ch)
            self.add_cyl_rh(ROOT_WORLD, 2, lod_c, C_GUNMETAL, (cx, cy + ch * 0.52, cz), cd * 1.1, 0.26)
            self.add_cyl_rh(ROOT_WORLD, 2, lod_c, C_GUNMETAL, (cx, cy - ch * 0.52, cz), cd * 1.1, 0.28)
            ang = math.atan2(cz, cx)
            self.add_rod_rh(ROOT_WORLD, 2, lod_c, C_TRUSS_IRON,
                            (math.cos(ang) * 1.85, 10.35, math.sin(ang) * 1.85),
                            (cx, cy + ch * 0.56, cz), 0.16)
            self.add_rod_rh(ROOT_WORLD, 2, LOD_STD, C_CABLE_DARK,
                            (cx, cy + ch * 0.56, cz), (cx, 15.9, cz), 0.08)

        # C. Wall-Perched Drone Swarm Red Eye Clusters (Standard + Lite atmospheric backdrop!)
        for idx, ang in enumerate((-2.35, -1.85, -1.35, -0.75, -0.15, 0.45)):
            y = 7.8 + (idx % 3) * 1.7
            r = 12.4
            px, pz = math.cos(ang) * r, math.sin(ang) * r
            self.add_box_rh(ROOT_WORLD, 2, LOD_STD, C_GUNMETAL, (px, y, pz), (0.6, 0.36, 0.48), -ang)
            self.add_sphere_rh(ROOT_WORLD, 2, LOD_STD_LITE, C_EYE_RED, (px * 0.96, y, pz * 0.96), (0.24, 0.18, 0.24))

        # D. Root 3: Suspended Glowing Humanoid Subject inside Crimson Bio-Vat (local to (0, 6.55, 0))
        self.add_cyl_rh(ROOT_SUBJECT, 2, LOD_ALL, C_SUBJECT_GLOW, (0, 0.18, 0), 0.68, 1.15)       # torso
        self.add_sphere_rh(ROOT_SUBJECT, 2, LOD_ALL, C_SUBJECT_GLOW, (0, 1.14, 0), (0.42, 0.52, 0.44))  # head
        self.add_sphere_rh(ROOT_SUBJECT, 2, LOD_ALL, C_SUBJECT_HEART, (0.12, 0.42, 0.26), (0.22, 0.22, 0.22))  # heart core
        for sx in (-1, 1):
            self.add_rod_rh(ROOT_SUBJECT, 2, LOD_ALL, C_SUBJECT_GLOW, (sx * 0.36, 0.68, 0), (sx * 0.84, -0.32, 0.08), 0.18)
            self.add_rod_rh(ROOT_SUBJECT, 2, LOD_ALL, C_SUBJECT_GLOW, (sx * 0.18, -0.38, 0), (sx * 0.30, -1.88, -0.05), 0.24)

        # E. Root 1 (Drone_Left_Hero) & Root 2 (Drone_Right_Hero): Multi-Eyed Scythe Spider-Drones!
        for root_id, scale in ((ROOT_DRONE_L, 1.0), (ROOT_DRONE_R, 0.92)):
            s = scale
            self.add_box_rh(root_id, 2, LOD_ALL, C_MAROON_ARMOR, (0, 0, 0), (0.94 * s, 0.56 * s, 0.96 * s))
            self.add_box_rh(root_id, 2, LOD_STD_LITE, C_GUNMETAL, (0, -0.34 * s, 0.08 * s), (0.58 * s, 0.32 * s, 0.52 * s))
            # Scythe spider wings/arms
            for sx in (-1, 1):
                self.add_rod_rh(root_id, 2, LOD_ALL, C_MAROON_ARMOR, (sx * 0.48 * s, 0.12 * s, 0), (sx * 1.45 * s, 0.38 * s, 0.28 * s), 0.16 * s)
                self.add_rod_rh(root_id, 2, LOD_ALL, C_GUNMETAL, (sx * 1.45 * s, 0.38 * s, 0.28 * s), (sx * 2.1 * s, -0.78 * s, 0.35 * s), 0.13 * s)
                self.add_rod_rh(root_id, 2, LOD_STD, C_GUNMETAL, (sx * 0.34 * s, -0.25 * s, 0.08 * s), (sx * 0.52 * s, -1.02 * s, 0.18 * s), 0.10 * s)
            # Glowing red optical sensor cluster (front face +Z in RH -> -Z in LH!)
            self.add_sphere_rh(root_id, 2, LOD_ALL, C_EYE_RED, (0, 0.02 * s, 0.52 * s), (0.20 * s, 0.20 * s, 0.16 * s))
            self.add_sphere_rh(root_id, 2, LOD_STD_LITE, C_EYE_RED, (-0.2 * s, 0.08 * s, 0.5 * s), (0.12 * s, 0.12 * s, 0.12 * s))
            self.add_sphere_rh(root_id, 2, LOD_STD_LITE, C_EYE_RED, (0.2 * s, 0.08 * s, 0.5 * s), (0.12 * s, 0.12 * s, 0.12 * s))

        # F. Dynamic Crimson Bio-Vat Lights (surge dramatically in Beat 3!)
        self.add_light_rh(ROOT_WORLD, 2, LOD_ALL, CH_VAT_CORE, rgba("#ff161e"), (0.0, 6.8, 0.8), 22.0, 5.4)
        self.add_light_rh(ROOT_WORLD, 2, LOD_ALL, CH_VAT_SPILL, rgba("#d90e18"), (-1.5, 5.4, 4.2), 17.5, 3.6)
        self.add_light_rh(ROOT_WORLD, 2, LOD_ALL, CH_CANISTERS, rgba("#ff2c24"), (0.4, 10.6, 2.6), 16.0, 3.2)


# ---------- 9.0-Second 4-Beat Choreography & Keyframe Baker ----------

def sample_camera_rh(t: float):
    """Returns (cam_pos_rh, target_rh, fov_deg) at time t in [0, 9.0]."""
    if t < 2.0:
        # Beat 1 (0.0 - 2.0s): Inside enclosed catwalk tunnel watching armored blast shutter lift
        u = smootherstep(t / 2.0)
        pos = v_lerp((-10.25, 4.18, 15.05), (-8.85, 4.12, 13.05), u)
        tgt = v_lerp((-1.80, 5.25, 3.20), (-0.15, 5.75, 1.40), u)
        fov = lerp(54.0, 53.0, u)
    elif t < 4.6:
        # Beat 2 (2.0 - 4.6s): Glide out onto steel catwalk framing watcher, trusses & swooping drones
        u = smootherstep((t - 2.0) / 2.6)
        pos = v_lerp((-8.85, 4.12, 13.05), (-6.75, 4.05, 12.65), u)
        tgt = v_lerp((-0.15, 5.75, 1.40), (-0.10, 6.08, 0.20), u)
        fov = lerp(53.0, 52.5, u)
    elif t < 7.4:
        # Beat 3 (4.6 - 7.4s): Heroic low-angle push-in framing full bio-vat + left watcher + left/right drones!
        u = smootherstep((t - 4.6) / 2.8)
        pos = v_lerp((-6.75, 4.05, 12.65), (-5.45, 4.12, 12.15), u)
        tgt = v_lerp((-0.10, 6.08, 0.20), (-0.25, 6.32, 0.00), u)
        fov = lerp(52.5, 51.5, u)
    else:
        # Beat 4 (7.4 - 9.0s): Slow tense creep-in toward glowing humanoid silhouette + 0.45s hold
        u = smoothstep(min(1.0, (t - 7.4) / 1.15))
        pos = v_lerp((-5.45, 4.12, 12.15), (-4.75, 4.28, 11.25), u)
        tgt = v_lerp((-0.25, 6.32, 0.00), (-0.15, 6.58, 0.00), u)
        fov = lerp(51.5, 49.5, u)
    return pos, tgt, fov


def sample_shutter_open(t: float) -> float:
    if t < 0.22:
        return 0.0
    if t > 1.95:
        return 1.0
    return smootherstep((t - 0.22) / 1.73)


def bake_tracks_and_lights():
    # World-to-camera transform in Unity LH:
    # Player sits stationary at Stage.Eye looking toward +Z_lh.
    # For any object with world (P_obj, Q_obj) in LH, its eye-relative transform is:
    #   Q_rel = conj(Q_cam) * Q_obj
    #   P_rel = rotate(conj(Q_cam), P_obj - P_cam)
    tracks = [
        {"normalHz": 15, "rushHz": 24, "smooth": 22, "stagger": 0, "samples": []},  # Root 0: World_Static
        {"normalHz": 12, "rushHz": 20, "smooth": 20, "stagger": 1, "samples": []},  # Root 1: Drone_Left_Hero
        {"normalHz": 12, "rushHz": 20, "smooth": 20, "stagger": 2, "samples": []},  # Root 2: Drone_Right_Hero
        {"normalHz": 10, "rushHz": 16, "smooth": 18, "stagger": 3, "samples": []},  # Root 3: Vat_Subject_Core
        {"normalHz": 15, "rushHz": 15, "smooth": 22, "stagger": 1, "samples": []},  # Root 4: Entry_Blast_Shutter
    ]
    cam_preview = []
    light_curves = [[1.0] * FRAMES for _ in range(LIGHT_CHANNELS)]

    # Tunnel shutter base world position & yaw in RH
    t_orig = (-8.75, 2.65, 12.85)
    t_yaw = -0.60
    shutter_base_rh = (t_orig[0] + 0.05 * math.sin(t_yaw), t_orig[1], t_orig[2] + 0.05 * math.cos(t_yaw))
    q_shutter_world = q_from_axis_angle((0, 1, 0), -t_yaw)

    for f in range(FRAMES):
        t = f / float(FPS)
        cam_rh, tgt_rh, fov = sample_camera_rh(t)
        cam_preview.append({
            "t": round(t, 4),
            "p": [round(x, 4) for x in cam_rh],
            "tgt": [round(x, 4) for x in tgt_rh],
            "fov": round(fov, 2),
        })

        cam_lh = rh_to_lh_pos(cam_rh)
        tgt_lh = rh_to_lh_pos(tgt_rh)
        q_cam = q_look_at_lh(cam_lh, tgt_lh)
        q_inv = q_conj(q_cam)

        def to_eye(p_world_lh, q_world_lh):
            loc = q_rotate_vec(q_inv, v_sub(p_world_lh, cam_lh))
            rot = q_mul(q_inv, q_world_lh)
            return loc, rot

        # Root 0: World_Static
        loc0, rot0 = to_eye((0.0, 0.0, 0.0), (0.0, 0.0, 0.0, 1.0))
        tracks[ROOT_WORLD]["samples"].append((True, loc0, rot0))

        # Root 1: Drone_Left_Hero (swoops across open upper-left space flanking vat!)
        u = min(1.0, max(0.0, t / 9.0))
        dl_rh = (-7.4 + u * 1.45 + math.sin(t * 1.3) * 0.22,
                 8.45 - u * 0.85 + math.cos(t * 1.7) * 0.18,
                 5.80 - u * 0.90)
        dl_yaw = 0.52 + math.sin(t * 0.7) * 0.16
        dl_roll = math.sin(t * 1.1) * 0.08
        q_dl = q_mul(q_from_axis_angle((0, 1, 0), -dl_yaw), q_from_axis_angle((0, 0, 1), dl_roll))
        loc1, rot1 = to_eye(rh_to_lh_pos(dl_rh), q_dl)
        tracks[ROOT_DRONE_L]["samples"].append((True, loc1, rot1))

        # Root 2: Drone_Right_Hero (banks in from right flank)
        dr_rh = (7.80 - u * 1.65 + math.cos(t * 1.2) * 0.20,
                 4.65 + u * 0.65 + math.sin(t * 1.5) * 0.16,
                 4.50 - u * 0.85)
        dr_yaw = -0.75 + math.cos(t * 0.8) * 0.16
        dr_roll = -math.sin(t * 1.0) * 0.08
        q_dr = q_mul(q_from_axis_angle((0, 1, 0), -dr_yaw), q_from_axis_angle((0, 0, 1), dr_roll))
        loc2, rot2 = to_eye(rh_to_lh_pos(dr_rh), q_dr)
        tracks[ROOT_DRONE_R]["samples"].append((True, loc2, rot2))

        # Root 3: Vat_Subject_Core (zero-G drift + subtle awakening rotation in Beat 4!)
        subj_y = 6.55 + math.sin(t * 1.15) * 0.14
        subj_yaw = math.sin(t * 0.42) * 0.18 + (max(0.0, t - 7.4) * 0.16)
        q_subj = q_from_axis_angle((0, 1, 0), -subj_yaw)
        loc3, rot3 = to_eye((0.0, subj_y, 0.0), q_subj)
        tracks[ROOT_SUBJECT]["samples"].append((True, loc3, rot3))

        # Root 4: Entry_Blast_Shutter (slides up +3.45m in Beat 1, hides/retires at t >= 3.35s)
        sh_open = sample_shutter_open(t)
        sh_vis = t < 3.35
        sh_rh = (shutter_base_rh[0], shutter_base_rh[1] + sh_open * 3.45, shutter_base_rh[2])
        loc4, rot4 = to_eye(rh_to_lh_pos(sh_rh), q_shutter_world)
        tracks[ROOT_SHUTTER]["samples"].append((sh_vis, loc4, rot4))

        # Dynamic Light Curves (0..6): flat in quiet beats so quantized lights emit 0 packets!
        # CH_TUNNEL: lit in Beat 1, fades cleanly after exiting tunnel
        light_curves[CH_TUNNEL][f] = 1.0 if t < 2.2 else max(0.0, 1.0 - (t - 2.2) / 0.8)
        # CH_COLD_SHAFT & CH_CATWALK_RIM: steady 1.0 in Beat 1-2, dim down to 0.42 during Beat 3 crimson overload
        dim = smootherstep((t - 4.55) / 1.85) if t > 4.55 else 0.0
        light_curves[CH_COLD_SHAFT][f] = round(lerp(1.0, 0.42, dim), 4)
        light_curves[CH_CATWALK_RIM][f] = round(lerp(1.0, 0.48, dim), 4)

        # CH_VAT_CORE / CH_VAT_SPILL / CH_CANISTERS: moody low standby (0.28) -> Beat 3 dramatic crimson surge (1.0 -> 1.15 pulse)
        if t < 4.55:
            surge = 0.28
        elif t < 6.45:
            surge = lerp(0.28, 1.08, smootherstep((t - 4.55) / 1.90))
        else:
            # Subtle heartbeat throb around 7.95s
            hb = 0.22 * math.exp(-((t - 7.95) / 0.24) ** 2)
            surge = 1.02 + hb
        light_curves[CH_VAT_CORE][f] = round(surge, 4)
        light_curves[CH_VAT_SPILL][f] = round(surge * 0.95, 4)
        light_curves[CH_CANISTERS][f] = round(0.35 + 0.70 * ((surge - 0.28) / 0.80), 4)

    return tracks, light_curves, cam_preview


def compile_all():
    compiler = VatSceneCompiler()
    compiler.build_all()
    tracks, light_curves, cam_preview = bake_tracks_and_lights()

    # Segment schedule: Seg 0 prewarm + retire at 3.35s, Seg 1 behind shutter (0.05..1.85), Seg 2 pre-Beat 3 (1.75..4.05)
    segments = [
        (-1.0, 0.0, 3.35, 1),   # Seg 0
        (0.05, 1.85, -1.0, 0),  # Seg 1
        (1.75, 4.05, -1.0, 0),  # Seg 2
    ]

    SRC_DIR.mkdir(parents=True, exist_ok=True)
    STUDIO_DIR.mkdir(parents=True, exist_ok=True)

    light_count = sum(1 for p in compiler.parts if p["k"] == KIND_LIGHT)
    bin_path = SRC_DIR / "crimsonvat.bin"
    with open(bin_path, "wb") as f:
        # Header (24 bytes, exact CV02 layout matching Stage.cs)
        f.write(struct.pack(
            "<IHHHHHHHHf",
            MAGIC, VERSION, ROOT_COUNT, len(compiler.parts), light_count,
            FRAMES, FPS, SEGMENT_COUNT, 0, DURATION,
        ))
        # Segments (3 * 16 bytes)
        for s0, s1, sr, sf in segments:
            f.write(struct.pack("<fffI", s0, s1, sr, sf))
        # Parts (N * 52 bytes)
        for p in compiler.parts:
            f.write(struct.pack(
                "<BBBBBBHI3f3f4f",
                p["r"], p["s"], p["k"], p["l"], p["c"], p["f"], 0, p["rgba"],
                p["p"][0], p["p"][1], p["p"][2],
                p["sz"][0], p["sz"][1], p["sz"][2],
                p["q"][0], p["q"][1], p["q"][2], p["q"][3],
            ))
        # Tracks (5 roots * (4 + 270 * 29 bytes))
        for tr in tracks:
            f.write(struct.pack("<BBBB", tr["normalHz"], tr["rushHz"], tr["smooth"], tr["stagger"]))
            for vis, loc, rot in tr["samples"]:
                f.write(struct.pack(
                    "<?3f4f",
                    vis,
                    loc[0], loc[1], loc[2],
                    rot[0], rot[1], rot[2], rot[3],
                ))
        # Light curves (7 * 270 floats)
        for ch in range(LIGHT_CHANNELS):
            f.write(struct.pack(f"<{FRAMES}f", *light_curves[ch]))

    # Compute exact LOD summaries
    lod_summary = {}
    for name, bit in (("Standard", LOD_STD), ("Lite", LOD_LITE), ("UltraLite", LOD_ULTRA)):
        matched = [p for p in compiler.parts if (p["l"] & bit) != 0]
        prims = sum(1 for p in matched if p["k"] != KIND_LIGHT)
        lights = sum(1 for p in matched if p["k"] == KIND_LIGHT)
        roots_used = len({p["r"] for p in matched})
        segs = [sum(1 for p in matched if p["s"] == s) for s in range(SEGMENT_COUNT)]
        retire = sum(1 for p in matched if (p["f"] & FLAG_RETIRE_SEG0) != 0)
        lod_summary[name] = {
            "totalToys": prims + lights + roots_used,
            "primitives": prims,
            "lights": lights,
            "roots": roots_used,
            "bySegment": segs,
            "earlyRetire": retire,
        }

    preview_path = STUDIO_DIR / "scene_preview_data.json"
    preview_data = {
        "summary": {
            "durationSec": DURATION,
            "fps": FPS,
            "frames": FRAMES,
            "lods": lod_summary,
        },
        "segments": [
            {"id": i, "startStreamSec": s[0], "mustCompleteSec": s[1], "retireSec": s[2]}
            for i, s in enumerate(segments)
        ],
        "parts": compiler.parts,
        "camera": cam_preview,
        "lightCurves": light_curves,
    }
    preview_path.write_text(json.dumps(preview_data, separators=(",", ":")), encoding="utf-8")

    print(f"Compiled {bin_path} ({bin_path.stat().st_size} bytes)")
    print(f"Exported {preview_path} ({preview_path.stat().st_size} bytes)")
    for name, info in lod_summary.items():
        print(
            f"  [{name:9s}] totalToys={info['totalToys']:3d} "
            f"(prims={info['primitives']:3d}, lights={info['lights']}, roots={info['roots']}) | "
            f"seg0/1/2={info['bySegment']} | earlyRetire={info['earlyRetire']}"
        )


if __name__ == "__main__":
    compile_all()
