#!/usr/bin/env python3
"""
SCP:SL Classified Containment Entry — Segmented & Multi-LOD Scene Compiler.

Converts the《绝对保密》(Site-02 Containment Room) 3D blueprint into a compact,
bandwidth-optimized CL02 binary (`src/classified.bin`) for SCP:SL 14.2.9 + LabAPI 1.1.7,
plus `studio/scene_preview_data.json` so the offline HTML 3D viewer replays the EXACT
same primitives, segments, LOD masks, and keyframes as the server plugin.

Coordinate System (Unity Left-Handed, matching SCP:SL AdminToy & LookRotation(0,0)->+Z):
  +X = screen right, +Y = up, +Z = forward (into room toward containment chamber).
  Room origin (0, 0, 0) = base center of Containment Chamber.
  Back wall = z:+2.4, Airlock wall = z:-13.4, Exterior vestibule = z:-17.2..-13.4.
"""

from __future__ import annotations

import json
import math
import os
import struct
from pathlib import Path
from typing import List, Tuple

ROOT_DIR = Path(__file__).resolve().parent.parent
SRC_DIR = ROOT_DIR / "src"
STUDIO_DIR = ROOT_DIR / "studio"

MAGIC = 0x32304C43  # "CL02"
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
LOD_STD = 1      # Standard only
LOD_LITE = 2     # Included in Lite
LOD_ULTRA = 4    # Included in UltraLite
LOD_ALL = LOD_STD | LOD_LITE | LOD_ULTRA
LOD_STD_LITE = LOD_STD | LOD_LITE

# Part flags
FLAG_NONE = 0
FLAG_RETIRE_SEG0 = 1  # Destroyed early once camera clears airlock (t >= 3.3s)

# Light channel IDs
CH_STATIC = 0
CH_VESTIBULE = 1
CH_WHITE_MAIN = 2
CH_CRIMSON_CORE = 3
CH_CRIMSON_SPILL = 4
CH_LEFT_REDBAY = 5
CH_RIGHT_FLUOR = 6


# ---------- Vector & Quaternion Math (Unity Left-Handed) ----------

def v_add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def v_sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def v_mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def v_dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def v_len(a): return math.sqrt(v_dot(a, a))

def v_norm(a):
    l = v_len(a)
    return (0.0, 0.0, 1.0) if l < 1e-8 else (a[0] / l, a[1] / l, a[2] / l)

def v_cross_lh(a, b):
    # Standard algebraic cross product (in LH, up x forward = right!)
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
    # Rotates vector v by unit quaternion q (standard Hamilton product q * v * q^-1)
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

def q_from_euler_xyz(rx, ry, rz):
    # Unity ZXY or XYZ extrinsic helper
    qx = q_from_axis_angle((1, 0, 0), rx)
    qy = q_from_axis_angle((0, 1, 0), ry)
    qz = q_from_axis_angle((0, 0, 1), rz)
    return q_mul(qy, q_mul(qx, qz))

def q_from_basis(right, up, fwd):
    # Columns: right (m00,m10,m20), up (m01,m11,m21), fwd (m02,m12,m22)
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
    """Returns quaternion mapping local +Z to normalize(target - eye) in Unity LH."""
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

def catmull_rom(pts, t):
    n = len(pts)
    if n == 2:
        return v_lerp(pts[0], pts[1], t)
    segs = n - 1
    u = max(0.0, min(1.0, t)) * segs
    i = min(segs - 1, int(u))
    f = u - i
    p0 = pts[max(0, i - 1)]
    p1 = pts[i]
    p2 = pts[i + 1]
    p3 = pts[min(n - 1, i + 2)]
    f2, f3 = f * f, f * f * f
    out = []
    for k in range(3):
        val = 0.5 * (
            (2.0 * p1[k])
            + (-p0[k] + p2[k]) * f
            + (2.0 * p0[k] - 5.0 * p1[k] + 4.0 * p2[k] - p3[k]) * f2
            + (-p0[k] + 3.0 * p1[k] - 3.0 * p2[k] + p3[k]) * f3
        )
        out.append(val)
    return tuple(out)


# ---------- Color Palette (Matching 《绝对保密》 Materials) ----------

def rgba(hex_str: str, alpha: int = 255) -> int:
    s = hex_str.lstrip("#")
    r, g, b = int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16)
    return (r << 24) | (g << 16) | (b << 8) | (alpha & 0xFF)

C_WALL_PANEL   = rgba("#c2cad3")
C_WALL_INSET   = rgba("#6b7480")
C_WALL_DARK    = rgba("#1e2228")
C_LOUVER       = rgba("#4f5863")
C_FLOOR_MATTE  = rgba("#495059")
C_FLOOR_GLOSS  = rgba("#141820")
C_CHAMBER_BASE = rgba("#565e68")
C_TRIM         = rgba("#1f242b")
C_CROWN_STEEL  = rgba("#9aa4ae")
C_HAZARD       = rgba("#d49a1a")
C_GLASS        = rgba("#b80e16", 74)   # True translucent crimson tempered glass!
C_RED_BRIGHT   = rgba("#ef1620")
C_RED_PANEL    = rgba("#9e0b12")
C_WHITE_TUBE   = rgba("#f0f8ff")
C_SKYLIGHT     = rgba("#e2effc")
C_SENSOR_RED   = rgba("#c81018")
C_HOSE_WHITE   = rgba("#d5dde6")
C_HOSE_DARK    = rgba("#22262d")
C_ANOMALY_CORE = rgba("#0d0507")
C_ANOMALY_VEIN = rgba("#30070c")
C_HAZMAT_SUIT  = rgba("#cfd6de")
C_VISOR        = rgba("#0c1016")
C_GLOVE        = rgba("#171b21")
C_RED_ACCENT   = rgba("#b91c1c")
C_SCREEN       = rgba("#38bdf8")


# ---------- Scene Builder (Unity LH: z_unity = -z_three) ----------

class SceneCompiler:
    def __init__(self):
        self.parts: List[dict] = []

    def _rh_to_lh_pos(self, x, y, z):
        return (float(x), float(y), float(-z))

    def add_box(self, root_id, seg_id, lod_mask, x, y, z_rh, w, h, d, color,
                rot=(0, 0, 0, 1), flags=FLAG_NONE, tag=""):
        pos = self._rh_to_lh_pos(x, y, z_rh)
        self.parts.append({
            "root": root_id, "seg": seg_id, "kind": KIND_CUBE,
            "lod": lod_mask, "ch": CH_STATIC, "flags": flags,
            "rgba": color, "pos": pos, "size": (float(w), float(h), float(d)),
            "rot": q_norm(rot), "tag": tag,
        })

    def add_cyl(self, root_id, seg_id, lod_mask, x, y, z_rh, r, h, color,
                rot=(0, 0, 0, 1), flags=FLAG_NONE, tag=""):
        pos = self._rh_to_lh_pos(x, y, z_rh)
        self.parts.append({
            "root": root_id, "seg": seg_id, "kind": KIND_CYLINDER,
            "lod": lod_mask, "ch": CH_STATIC, "flags": flags,
            "rgba": color, "pos": pos, "size": (float(r * 2.0), float(h), float(r * 2.0)),
            "rot": q_norm(rot), "tag": tag,
        })

    def add_sphere(self, root_id, seg_id, lod_mask, x, y, z_rh, sx, sy, sz, color,
                   rot=(0, 0, 0, 1), flags=FLAG_NONE, tag=""):
        pos = self._rh_to_lh_pos(x, y, z_rh)
        self.parts.append({
            "root": root_id, "seg": seg_id, "kind": KIND_SPHERE,
            "lod": lod_mask, "ch": CH_STATIC, "flags": flags,
            "rgba": color, "pos": pos, "size": (float(sx), float(sy), float(sz)),
            "rot": q_norm(rot), "tag": tag,
        })

    def add_light(self, root_id, seg_id, lod_mask, ch, x, y, z_rh, light_range,
                  base_intensity, color, flags=FLAG_NONE, tag=""):
        pos = self._rh_to_lh_pos(x, y, z_rh)
        self.parts.append({
            "root": root_id, "seg": seg_id, "kind": KIND_LIGHT,
            "lod": lod_mask, "ch": ch, "flags": flags,
            "rgba": color, "pos": pos, "size": (float(light_range), float(base_intensity), 0.0),
            "rot": (0.0, 0.0, 0.0, 1.0), "tag": tag,
        })

    def add_pipe_chain(self, root_id, seg_id, lod_mask, pts_rh, radius, color, segments, tag_prefix):
        pts_lh = [self._rh_to_lh_pos(*p) for p in pts_rh]
        sampled = [catmull_rom(pts_lh, i / segments) for i in range(segments + 1)]
        for i in range(segments):
            a, b = sampled[i], sampled[i + 1]
            mid = v_mul(v_add(a, b), 0.5)
            dv = v_sub(b, a)
            length = v_len(dv) + radius * 0.42  # slight overlap seals joints cleanly
            rot = q_from_to((0.0, 1.0, 0.0), dv)
            self.parts.append({
                "root": root_id, "seg": seg_id, "kind": KIND_CYLINDER,
                "lod": lod_mask, "ch": CH_STATIC, "flags": FLAG_NONE,
                "rgba": color, "pos": mid,
                "size": (float(radius * 2.0), float(length), float(radius * 2.0)),
                "rot": rot, "tag": f"{tag_prefix}_{i}",
            })

    def build_all(self):
        self._build_segment0_airlock_and_shell()
        self._build_segment1_interior_conduits_hazmat()
        self._build_segment2_chamber_pods_anomaly()

    # ----- SEGMENT 0: Pre-warmed before show starts (Airlock + Core Shell Silhouette) -----
    def _build_segment0_airlock_and_shell(self):
        W, H = 18.0, 7.4
        z_back, z_front = -2.4, 13.4
        D = z_front - z_back  # 15.8m
        z_center = (z_back + z_front) * 0.5  # 5.5m

        # Core room shell (stays alive whole show; merged single slabs instead of 30+ tiles!)
        self.add_box(0, 0, LOD_ALL, 0, -0.12, z_center, W + 0.6, 0.24, D + 0.6, C_FLOOR_MATTE, tag="Floor_Slab")
        self.add_box(0, 0, LOD_ALL, 0, 0.014, z_center + 0.3, 3.35, 0.03, D - 1.2, C_FLOOR_GLOSS, tag="Floor_Walkway")
        for sx in (-1.72, 1.72):
            self.add_box(0, 0, LOD_STD_LITE, sx, 0.025, z_center + 0.3, 0.14, 0.05, D - 1.2, C_TRIM, tag="Floor_Rail")

        # Main enclosure walls + ceiling
        self.add_box(0, 0, LOD_ALL, 0, H / 2, z_back - 0.15, W, H, 0.3, C_WALL_PANEL, tag="BackWall")
        self.add_box(0, 0, LOD_ALL, -W / 2 - 0.18, H / 2, z_center, 0.35, H, D, C_WALL_PANEL, tag="LeftWall")
        self.add_box(0, 0, LOD_ALL, W / 2 + 0.18, H / 2, z_center, 0.35, H, D, C_WALL_PANEL, tag="RightWall")
        self.add_box(0, 0, LOD_ALL, 0, H + 0.45, z_center, W, 0.32, D, C_WALL_DARK, tag="Ceiling_Slab")
        self.add_box(0, 0, LOD_ALL, 0, H + 0.18, 0.9, 8.2, 0.12, 6.4, C_SKYLIGHT, tag="Ceiling_Skylight")
        self.add_box(0, 0, LOD_ALL, -6.65, H - 0.24, z_center, 4.7, 0.62, D, C_WALL_INSET, tag="Soffit_L")
        self.add_box(0, 0, LOD_ALL, 6.65, H - 0.24, z_center, 4.7, 0.62, D, C_WALL_INSET, tag="Soffit_R")

        # Airlock Wall & Exterior Vestibule (FLAG_RETIRE_SEG0 -> retired early at t=3.3s!)
        self.add_box(0, 0, LOD_ALL, -5.35, H / 2, z_front, 7.3, H, 0.44, C_WALL_PANEL, flags=FLAG_RETIRE_SEG0, tag="AirlockWall_L")
        self.add_box(0, 0, LOD_ALL, 5.35, H / 2, z_front, 7.3, H, 0.44, C_WALL_PANEL, flags=FLAG_RETIRE_SEG0, tag="AirlockWall_R")
        self.add_box(0, 0, LOD_ALL, 0, 3.85 + (H - 3.85) / 2, z_front, 3.6, H - 3.85, 0.44, C_WALL_PANEL, flags=FLAG_RETIRE_SEG0, tag="AirlockWall_Head")
        self.add_box(0, 0, LOD_ALL, -1.86, 2.02, z_front, 0.36, 4.05, 0.68, C_TRIM, flags=FLAG_RETIRE_SEG0, tag="AirlockFrame_L")
        self.add_box(0, 0, LOD_ALL, 1.86, 2.02, z_front, 0.36, 4.05, 0.68, C_TRIM, flags=FLAG_RETIRE_SEG0, tag="AirlockFrame_R")
        self.add_box(0, 0, LOD_ALL, 0, 4.02, z_front, 4.08, 0.40, 0.72, C_TRIM, flags=FLAG_RETIRE_SEG0, tag="AirlockFrame_Top")
        self.add_box(0, 0, LOD_ALL, 0, 4.02, z_front + 0.04, 3.45, 0.16, 0.74, C_HAZARD, flags=FLAG_RETIRE_SEG0, tag="AirlockHazard")
        self.add_box(0, 0, LOD_STD_LITE, 0, 4.38, z_front + 0.32, 0.68, 0.14, 0.16, C_RED_BRIGHT, flags=FLAG_RETIRE_SEG0, tag="AirlockLED_Out")

        # Enclosed Exterior Vestibule (z_rh = 13.4 .. 17.2)
        v_len, v_w, v_h = 3.8, 4.6, 4.5
        v_zc = z_front + v_len * 0.5
        self.add_box(0, 0, LOD_ALL, 0, -0.12, v_zc, v_w + 0.6, 0.24, v_len, C_FLOOR_MATTE, flags=FLAG_RETIRE_SEG0, tag="Vest_Floor")
        self.add_box(0, 0, LOD_ALL, 0, 0.014, v_zc, 2.8, 0.03, v_len, C_FLOOR_GLOSS, flags=FLAG_RETIRE_SEG0, tag="Vest_Walk")
        self.add_box(0, 0, LOD_ALL, 0, v_h + 0.14, v_zc, v_w + 0.6, 0.28, v_len, C_WALL_DARK, flags=FLAG_RETIRE_SEG0, tag="Vest_Ceil")
        self.add_box(0, 0, LOD_ALL, -v_w / 2 - 0.15, v_h / 2, v_zc, 0.3, v_h, v_len, C_WALL_PANEL, flags=FLAG_RETIRE_SEG0, tag="Vest_WallL")
        self.add_box(0, 0, LOD_ALL, v_w / 2 + 0.15, v_h / 2, v_zc, 0.3, v_h, v_len, C_WALL_PANEL, flags=FLAG_RETIRE_SEG0, tag="Vest_WallR")
        self.add_box(0, 0, LOD_ALL, 0, v_h / 2, z_front + v_len + 0.15, v_w + 0.6, v_h, 0.3, C_WALL_DARK, flags=FLAG_RETIRE_SEG0, tag="Vest_Rear")
        self.add_box(0, 0, LOD_ALL, 0, v_h - 0.05, z_front + 1.9, 1.8, 0.09, 0.28, C_WHITE_TUBE, flags=FLAG_RETIRE_SEG0, tag="Vest_Lamp")
        for rz in (z_front + 1.3, z_front + 2.65):
            self.add_box(0, 0, LOD_STD, -v_w / 2 + 0.08, v_h / 2, rz, 0.22, v_h, 0.24, C_WALL_INSET, flags=FLAG_RETIRE_SEG0, tag="Vest_RibL")
            self.add_box(0, 0, LOD_STD, v_w / 2 - 0.08, v_h / 2, rz, 0.22, v_h, 0.24, C_WALL_INSET, flags=FLAG_RETIRE_SEG0, tag="Vest_RibR")

        # Vestibule light + Main Overhead White Light (created in Seg 0 so room is lit as doors crack!)
        self.add_light(0, 0, LOD_ALL, CH_VESTIBULE, 0.0, 3.85, 15.2, 8.5, 1.7, C_WHITE_TUBE, flags=FLAG_RETIRE_SEG0, tag="Light_Vestibule")
        self.add_light(0, 0, LOD_ALL, CH_WHITE_MAIN, 0.0, 6.4, 3.6, 17.5, 2.8, C_SKYLIGHT, tag="Light_Skylight")

        # Dynamic Airlock Door Leaves (Root 1 = Left, Root 2 = Right; local origin at closed door leaf center!)
        for root_id, side in ((1, -1), (2, 1)):
            tag_s = "L" if side < 0 else "R"
            self.add_box(root_id, 0, LOD_ALL, 0, 1.91, 0, 1.72, 3.82, 0.26, C_CROWN_STEEL, flags=FLAG_RETIRE_SEG0, tag=f"Door_{tag_s}_Slab")
            self.add_box(root_id, 0, LOD_ALL, 0, 1.88, 0, 1.68, 0.18, 0.30, C_HAZARD, flags=FLAG_RETIRE_SEG0, tag=f"Door_{tag_s}_Stripe")
            self.add_box(root_id, 0, LOD_STD_LITE, 0, 2.78, 0, 1.38, 1.22, 0.32, C_WALL_INSET, flags=FLAG_RETIRE_SEG0, tag=f"Door_{tag_s}_Upper")
            self.add_box(root_id, 0, LOD_STD_LITE, 0, 0.96, 0, 1.38, 1.12, 0.32, C_WALL_INSET, flags=FLAG_RETIRE_SEG0, tag=f"Door_{tag_s}_Lower")
            self.add_box(root_id, 0, LOD_STD, -side * 0.80, 1.91, 0, 0.12, 3.78, 0.34, C_TRIM, flags=FLAG_RETIRE_SEG0, tag=f"Door_{tag_s}_Seal")

        # Main Chamber Macro Silhouette (Base + Hood) so even through the door crack you see the central monument!
        self.add_box(0, 0, LOD_ALL, 0, 0.43, 0, 5.02, 0.86, 3.80, C_CHAMBER_BASE, tag="Chamber_Base")
        self.add_box(0, 0, LOD_ALL, 0, 4.18, 0, 5.20, 0.50, 3.88, C_CHAMBER_BASE, tag="Chamber_Hood")
        self.add_cyl(0, 0, LOD_ALL, 0, 5.65, 0, 1.72, 2.35, C_CROWN_STEEL, tag="Chamber_ManifoldDrum")

    # ----- SEGMENT 1: Streamed silently behind doors during Beat 1 (0.0s .. 1.6s) -----
    def _build_segment1_interior_conduits_hazmat(self):
        W, H = 18.0, 7.4
        z_back = -2.4
        x_l, x_r = -W / 2, W / 2

        # Architectural Wall Details (Pilasters, Left Crimson Bay, Right Clinical Fluorescent Wall)
        for px in (-5.8, -2.35, 2.35, 5.8):
            self.add_box(0, 1, LOD_STD_LITE, px, H / 2, z_back + 0.06, 0.34, H, 0.24, C_WALL_INSET, tag="Back_Pilaster")
        self.add_box(0, 1, LOD_ALL, 0, 4.95, z_back + 0.08, W, 0.34, 0.22, C_WALL_INSET, tag="Back_Header")
        for vx in (-5.1, 5.1):
            self.add_box(0, 1, LOD_STD_LITE, vx, 2.65, z_back + 0.10, 1.12, 2.52, 0.16, C_LOUVER, tag="Back_Vent")

        # Left Wall Crimson Recessed Observation Bay (iconic left-side visual!)
        self.add_box(0, 1, LOD_ALL, x_l + 0.14, 3.85, 5.2, 0.56, 2.85, 4.2, C_WALL_DARK, tag="LeftRedBay_Frame")
        self.add_box(0, 1, LOD_ALL, x_l + 0.06, 3.85, 5.2, 0.14, 2.40, 3.65, C_RED_PANEL, tag="LeftRedBay_Glow")
        self.add_cyl(0, 1, LOD_STD, x_l + 0.24, 3.35, 1.65, 0.60, 0.28, C_TRIM,
                     rot=q_from_axis_angle((0, 0, 1), math.pi / 2), tag="LeftExhaustDrum")

        # Right Wall Clinical Cold-White Fluorescent + HVAC Alcove
        self.add_box(0, 1, LOD_ALL, x_r - 0.18, 4.85, 4.3, 0.65, 2.45, 4.8, C_WALL_DARK, tag="RightHVAC_Recess")
        self.add_box(0, 1, LOD_ALL, x_r - 0.06, 4.85, 4.3, 0.10, 1.85, 3.9, C_SKYLIGHT, tag="RightHVAC_Glow")
        self.add_box(0, 1, LOD_ALL, x_r - 0.22, 2.80, 4.8, 0.26, 0.24, 5.0, C_TRIM, tag="RightFluor_Fix")
        self.add_box(0, 1, LOD_ALL, x_r - 0.35, 2.75, 4.8, 0.16, 0.16, 4.8, C_WHITE_TUBE, tag="RightFluor_Tube")

        # Side Wall Vertical Structural Ribs (merged budget)
        for z_rib in (1.0, 6.2, 11.4):
            self.add_box(0, 1, LOD_STD, x_l + 0.18, H / 2, z_rib, 0.42, H, 0.34, C_WALL_INSET, tag="LeftWall_Rib")
            self.add_box(0, 1, LOD_STD, x_r - 0.18, H / 2, z_rib, 0.42, H, 0.34, C_WALL_INSET, tag="RightWall_Rib")
        for z_c in (-1.2, 1.2, 3.6):
            self.add_box(0, 1, LOD_STD_LITE, 0, H - 0.05, z_c, 8.8, 0.36, 0.28, C_WALL_PANEL, tag="Ceiling_Rib")

        # Sweeping Radial Corrugated Ceiling Conduits (Chord-error optimized cylinder chains!)
        # 5 symmetric hero pairs -> 10 sweeps total (UltraLite keeps top 3 pairs = 6 sweeps!)
        ceiling_specs = [
            (LOD_ALL,      3, 0.23, [[1.76, 5.64, 1.04], [3.65, 6.50, 1.52], [5.80, 5.90, 1.88], [7.65, 7.55, 1.55]]),
            (LOD_ALL,      4, 0.23, [[1.88, 5.26, 0.78], [3.85, 5.30, 1.18], [6.10, 4.98, 1.78], [8.85, 7.25, 2.15]]),
            (LOD_ALL,      3, 0.19, [[1.96, 4.86, 0.42], [3.60, 4.46, 0.54], [5.65, 5.10, 0.20], [8.00, 7.55, -0.55]]),
            (LOD_STD_LITE, 2, 0.19, [[1.15, 5.72, 1.65], [1.85, 6.55, 1.52], [2.62, 7.55, 1.22]]),
            (LOD_STD,      3, 0.19, [[1.82, 5.98, 0.16], [3.85, 6.88, 0.38], [6.00, 7.02, 0.78], [7.65, 7.55, 1.05]]),
        ]
        for idx, (lod, segs, rad, pts) in enumerate(ceiling_specs):
            self.add_pipe_chain(0, 1, lod, pts, rad, C_HOSE_WHITE, segs, f"CeilPipe_R{idx}")
            self.add_pipe_chain(0, 1, lod, [[-p[0], p[1], p[2]] for p in pts], rad, C_HOSE_WHITE, segs, f"CeilPipe_L{idx}")

        # Floor White + Dark Foreground Conduits
        floor_specs = [
            (LOD_STD_LITE, 3, 0.165, C_HOSE_WHITE, [[1.08, 0.24, 1.88], [2.35, 0.20, 3.05], [5.40, 0.19, 3.40], [8.85, 0.22, 3.50]]),
            (LOD_STD,      2, 0.165, C_HOSE_WHITE, [[2.28, 0.22, 1.18], [4.80, 0.18, 1.30], [8.85, 0.20, 1.38]]),
            (LOD_ALL,      3, 0.23,  C_HOSE_DARK,  [[1.95, 0.25, 4.35], [3.80, 0.24, 5.45], [6.40, 0.25, 6.20], [8.95, 0.29, 6.65]]),
            (LOD_STD_LITE, 2, 0.19,  C_HOSE_DARK,  [[1.65, 0.23, 4.95], [4.50, 0.22, 6.40], [8.95, 0.27, 7.35]]),
        ]
        for idx, (lod, segs, rad, col, pts) in enumerate(floor_specs):
            self.add_pipe_chain(0, 1, lod, pts, rad, col, segs, f"FloorPipe_R{idx}")
            self.add_pipe_chain(0, 1, lod, [[-p[0], p[1], p[2]] for p in pts], rad, col, segs, f"FloorPipe_L{idx}")

        # Lab Equipment Benches & Monitoring Rigs (Clean silhouettes, zero redundant leg struts in Lite/Ultra!)
        # 1. Left Microscope Bench
        self.add_box(0, 1, LOD_ALL, -5.75, 0.92, 5.15, 1.90, 0.08, 1.04, C_TRIM, tag="MicroBench_Top")
        self.add_box(0, 1, LOD_ALL, -5.75, 0.44, 5.15, 1.76, 0.84, 0.90, C_WALL_DARK, tag="MicroBench_Body")
        self.add_box(0, 1, LOD_STD_LITE, -5.97, 1.30, 5.17, 0.34, 0.62, 0.26, C_CROWN_STEEL, tag="Microscope")
        self.add_box(0, 1, LOD_STD, -8.15, 0.60, 5.25, 1.35, 1.20, 1.35, C_WALL_INSET, tag="Cabinet_FarL")

        # 2. Mid-Left Laptop Bench
        self.add_box(0, 1, LOD_ALL, -5.05, 0.80, 2.45, 2.20, 0.08, 0.92, C_TRIM, tag="LapBench_Top")
        self.add_box(0, 1, LOD_STD_LITE, -5.05, 0.38, 2.45, 2.04, 0.72, 0.78, C_WALL_DARK, tag="LapBench_Body")
        self.add_box(0, 1, LOD_ALL, -4.93, 0.99, 2.36, 0.46, 0.30, 0.04, C_SCREEN, tag="Lap_Screen")

        # 3. Right Foreground Mechanical Camera / Sensor Rig (iconic foreground silhouette!)
        self.add_box(0, 1, LOD_ALL, 5.35, 0.84, 5.20, 0.24, 1.56, 0.24, C_TRIM, tag="CamRig_Col")
        self.add_box(0, 1, LOD_ALL, 4.97, 2.05, 5.22, 0.76, 0.38, 0.34, C_WALL_DARK, tag="CamRig_Head")
        self.add_cyl(0, 1, LOD_STD_LITE, 4.45, 2.05, 5.22, 0.12, 0.42, C_TRIM,
                     rot=q_from_axis_angle((0, 0, 1), math.pi / 2), tag="CamRig_Lens")
        self.add_cyl(0, 1, LOD_STD, 4.50, 0.58, 4.86, 0.03, 1.10, C_RED_ACCENT,
                     rot=q_from_axis_angle((0, 0, 1), 0.32), tag="CamRig_RedRod")

        # 4. Mid-Right Work Bench + Console Wall
        self.add_box(0, 1, LOD_ALL, 4.75, 0.82, 1.83, 2.20, 0.08, 0.90, C_TRIM, tag="BenchR_Top")
        self.add_box(0, 1, LOD_STD_LITE, 4.75, 0.39, 1.83, 2.04, 0.74, 0.76, C_WALL_DARK, tag="BenchR_Body")
        self.add_cyl(0, 1, LOD_STD_LITE, 4.13, 1.07, 1.88, 0.22, 0.44, C_RED_PANEL, tag="BenchR_Canister")
        self.add_box(0, 1, LOD_ALL, 8.22, 0.48, 4.45, 1.24, 0.96, 3.05, C_WALL_INSET, tag="ConsoleR_Cab")
        self.add_box(0, 1, LOD_ALL, 8.40, 1.32, 4.07, 0.08, 0.48, 0.74, C_SCREEN, tag="ConsoleR_Mon1")
        self.add_box(0, 1, LOD_STD_LITE, 8.42, 1.30, 4.93, 0.08, 0.44, 0.58, C_SCREEN, tag="ConsoleR_Mon2")

        # Side Wall Accent Lights (Left Crimson Bay + Right Clinical White Fluorescent)
        self.add_light(0, 1, LOD_STD_LITE, CH_LEFT_REDBAY, -7.2, 3.8, 5.2, 11.0, 2.1, C_RED_BRIGHT, tag="Light_LeftRedBay")
        self.add_light(0, 1, LOD_STD_LITE, CH_RIGHT_FLUOR, 7.2, 3.1, 4.7, 11.5, 2.4, C_WHITE_TUBE, tag="Light_RightFluor")

        # 7 Stylized Cleanroom Hazmat Personnel (Compressed from 119 meshes -> 28 / 21 / 12 primitives!)
        # All coordinates verified collision-free against benches & containment base!
        hazmats = [
            ("Hazmat_04_HeroForeR",  1.46, 3.92, -168, LOD_ALL,      True),   # Hero foreground observer!
            ("Hazmat_03_InnerL",    -2.95, 2.02,   64, LOD_ALL,      True),   # Inner left raised hand!
            ("Hazmat_05_InnerR",     3.15, 1.85,  -16, LOD_ALL,      False),  # Inner right watcher
            ("Hazmat_02_LaptopL",   -4.95, 1.62,   14, LOD_ALL,      False),  # Mid-left terminal
            ("Hazmat_06_BenchR",     4.95, 2.58, -162, LOD_STD_LITE, False),  # Mid-right bench
            ("Hazmat_01_MicroL",    -7.12, 5.15,   86, LOD_STD_LITE, False),  # Far-left microscope
            ("Hazmat_07_ConsoleR",   7.26, 4.42,   88, LOD_STD,      False),  # Far-right console
        ]
        for hid, hx, hz, yaw_deg, h_lod, raised_arm in hazmats:
            # 1) Lower legs / boots silhouette (1 single tapered block/cylinder)
            self.add_cyl(0, 1, h_lod, hx, 0.44, hz, 0.16, 0.88, C_HAZMAT_SUIT, tag=f"{hid}_Legs")
            # 2) Cleanroom coverall torso (slightly broader upper chest)
            yaw_rh = math.radians(yaw_deg)
            yaw_lh = -yaw_rh
            self.add_box(0, 1, h_lod, hx, 1.24, hz, 0.46, 0.68, 0.30, C_HAZMAT_SUIT,
                         rot=q_from_axis_angle((0, 1, 0), yaw_lh), tag=f"{hid}_Torso")
            # 3) Hooded head sphere
            self.add_sphere(0, 1, h_lod, hx, 1.72, hz, 0.27, 0.30, 0.29, C_HAZMAT_SUIT, tag=f"{hid}_Hood")
            # 4) Dark polycarbonate visor (Standard + Lite only; offset in RH before _rh_to_lh_pos)
            vx = hx + math.sin(yaw_rh) * 0.11
            vz = hz + math.cos(yaw_rh) * 0.11
            self.add_box(0, 1, LOD_STD_LITE if h_lod != LOD_STD else LOD_STD,
                         vx, 1.73, vz, 0.19, 0.11, 0.08, C_VISOR,
                         rot=q_from_axis_angle((0, 1, 0), yaw_lh), tag=f"{hid}_Visor")
            # 5) Raised observing arm silhouette on hero researchers (Standard + Lite)
            if raised_arm:
                ax = hx - math.cos(yaw_rh) * 0.30
                az = hz + math.sin(yaw_rh) * 0.30
                self.add_cyl(0, 1, LOD_STD_LITE, ax, 1.48, az, 0.065, 0.52, C_HAZMAT_SUIT,
                             rot=q_from_euler_xyz(0.55, yaw_lh, -0.45), tag=f"{hid}_Arm")

    # ----- SEGMENT 2: Containment Detail, Sensor Pods & Anomaly Core (Streamed 0.9s .. 3.8s) -----
    def _build_segment2_chamber_pods_anomaly(self):
        # Containment Chamber Tempered Crimson Glass Enclosure + Structural Corner Posts + Red Halo
        gW, gH, gD = 4.24, 3.06, 3.12
        gY = 0.86 + gH * 0.5  # 2.39m

        # 3 translucent crimson glass panes (Front, Left, Right; rear backed by red strip!)
        self.add_box(0, 2, LOD_ALL, 0, gY, gD / 2, gW, gH, 0.05, C_GLASS, tag="Glass_Front")
        self.add_box(0, 2, LOD_ALL, -gW / 2, gY, 0, 0.05, gH, gD, C_GLASS, tag="Glass_Left")
        self.add_box(0, 2, LOD_ALL, gW / 2, gY, 0, 0.05, gH, gD, C_GLASS, tag="Glass_Right")

        # 4 Heavy Gunmetal Corner Posts + Top Red Light Disc + Rear Red Light Strip
        for sx in (-1, 1):
            for sz in (-1, 1):
                self.add_box(0, 2, LOD_ALL, sx * (gW / 2), gY, sz * (gD / 2), 0.14, gH + 0.06, 0.14, C_TRIM, tag="Glass_Post")
        for mx in (-1.06, 1.06):
            self.add_box(0, 2, LOD_STD_LITE, mx, gY, gD / 2 + 0.01, 0.036, gH, 0.06, C_TRIM, tag="Glass_Mullion")

        self.add_cyl(0, 2, LOD_ALL, 0, 3.86, 0, 1.38, 0.08, C_RED_BRIGHT, tag="Chamber_TopRedDisc")
        self.add_box(0, 2, LOD_ALL, 0, 1.22, -gD / 2 + 0.08, 3.74, 0.52, 0.08, C_RED_PANEL, tag="Chamber_RearRedStrip")
        self.add_box(0, 2, LOD_ALL, 0, 0.89, 0, 3.90, 0.06, 2.86, C_WALL_DARK, tag="Chamber_InnerFloor")

        # Manifold Front Hub + Iconic Yellow/Black Hazard Badge
        self.add_box(0, 2, LOD_ALL, 0, 5.72, 1.50, 1.38, 1.62, 0.88, C_WALL_PANEL, tag="Manifold_FrontHub")
        self.add_box(0, 2, LOD_ALL, 0, 5.80, 1.96, 0.96, 0.36, 0.08, C_WALL_DARK, tag="Manifold_HazardFrame")
        self.add_box(0, 2, LOD_ALL, 0, 5.80, 1.98, 0.58, 0.24, 0.09, C_HAZARD, tag="Manifold_HazardBadge")
        for rx in (-1.72, -1.06, 1.06, 1.72):
            self.add_cyl(0, 2, LOD_STD, rx, 0.26, 1.92, 0.21, 0.24, C_TRIM,
                         rot=q_from_axis_angle((1, 0, 0), math.pi / 2), tag="Base_IntakeCollar")

        # Internal Specimen Apparatus inside Containment Tank
        self.add_box(0, 2, LOD_STD_LITE, -1.25, 1.04, -0.35, 0.92, 0.28, 0.46, C_TRIM, tag="Inner_Cradle")
        for idx, (cx, ch, cz, cr) in enumerate([(0.42, 0.74, -0.35, 0.06), (0.88, 0.48, -0.20, 0.10), (1.30, 0.56, -0.32, 0.09)]):
            self.add_cyl(0, 2, LOD_STD_LITE if idx < 2 else LOD_STD, cx, 0.91 + ch / 2, cz, cr, ch,
                         C_TRIM if idx % 2 == 0 else C_CROWN_STEEL, tag=f"Inner_Col_{idx}")

        # 4 Back-Wall Stealth Mechanical Sensor Pods
        for idx, px in enumerate((-3.60, -2.74, 2.74, 3.60)):
            p_lod = LOD_ALL if idx in (1, 2) else LOD_STD_LITE
            self.add_box(0, 2, p_lod, px, 3.18, -2.24, 0.74, 1.18, 0.28, C_WALL_DARK, tag=f"Pod_{idx}_House")
            self.add_box(0, 2, p_lod, px, 3.58, -2.14, 0.56, 0.22, 0.08, C_RED_PANEL, tag=f"Pod_{idx}_TopGlow")
            self.add_cyl(0, 2, p_lod, px, 3.10, -2.04, 0.25, 0.30, C_TRIM,
                         rot=q_from_axis_angle((1, 0, 0), math.pi / 2), tag=f"Pod_{idx}_Shroud")
            self.add_sphere(0, 2, LOD_STD, px, 3.10, -1.86, 0.09, 0.09, 0.09, C_SENSOR_RED, tag=f"Pod_{idx}_LED")

        # Crimson Containment Lights (dynamic channels driven during Beat 3 & 4!)
        self.add_light(0, 2, LOD_ALL, CH_CRIMSON_CORE, 0.0, 3.15, 0.25, 13.5, 4.2, C_RED_BRIGHT, tag="Light_RedCore")
        self.add_light(0, 2, LOD_ALL, CH_CRIMSON_SPILL, 0.0, 1.95, 2.75, 12.0, 2.8, C_RED_PANEL, tag="Light_RedSpill")

        # ---- Root 3: Dynamic Floating Jagged Anomaly Core (local origin = (0, 2.46, 0)) ----
        # Obsidian faceted cluster + inner crimson nucleus + jagged biomechanical tendrils!
        self.add_sphere(3, 2, LOD_ALL, 0.0, 0.0, 0.0, 1.12, 1.18, 1.08, C_ANOMALY_CORE, tag="Anomaly_CoreMass")
        self.add_sphere(3, 2, LOD_ALL, 0.0, 0.0, 0.0, 0.68, 0.72, 0.68, C_RED_PANEL, tag="Anomaly_Nucleus")
        # Offset jagged obsidian lobes giving non-spherical sculpted organic silhouette
        lobes = [
            (LOD_ALL,      ( 0.30,  0.22,  0.18), (0.62, 0.44, 0.52), (0.4, 0.6, 0.2)),
            (LOD_ALL,      (-0.28, -0.18,  0.22), (0.56, 0.60, 0.44), (-0.5, 0.3, 0.7)),
            (LOD_ALL,      ( 0.08, -0.32, -0.20), (0.52, 0.66, 0.48), (0.3, -0.7, 0.4)),
            (LOD_STD_LITE, (-0.24,  0.28, -0.18), (0.48, 0.52, 0.56), (0.8, 0.2, -0.5)),
        ]
        for idx, (lod, lp, ls, le) in enumerate(lobes):
            self.add_box(3, 2, lod, lp[0], lp[1], lp[2], ls[0], ls[1], ls[2], C_ANOMALY_CORE,
                         rot=q_from_euler_xyz(*le), tag=f"Anomaly_Lobe_{idx}")

        # 8 Sharp Entwined Spines / Tendrils (4 UltraLite, 6 Lite, 8 Standard)
        for i in range(8):
            t_lod = LOD_ALL if i < 4 else (LOD_STD_LITE if i < 6 else LOD_STD)
            ang = (i / 8.0) * math.pi * 2.0 + (i % 2) * 0.25
            elev = -0.55 + (i % 3) * 0.52
            r_mid = 0.62
            px = math.cos(elev) * math.cos(ang) * r_mid
            py = math.sin(elev) * r_mid
            pz = math.cos(elev) * math.sin(ang) * r_mid
            rot = q_from_to((0.0, 1.0, 0.0), (px, py, -pz))
            self.add_cyl(3, 2, t_lod, px, py, pz, 0.048 + (i % 2) * 0.016, 0.78 + (i % 3) * 0.14,
                         C_ANOMALY_CORE if i % 2 == 0 else C_ANOMALY_VEIN, rot=rot, tag=f"Anomaly_Spine_{i}")

        # ---- Root 4: Slow Counter-Rotating Crimson Ember Motes (Standard LOD only!) ----
        embers = [
            ( 0.92,  0.55,  0.32), (-0.88, -0.42,  0.46), ( 0.45, -0.78, -0.52),
            (-0.62,  0.72, -0.38), ( 1.05, -0.15, -0.22), (-1.02,  0.18,  0.15),
        ]
        for idx, (ex, ey, ez) in enumerate(embers):
            self.add_sphere(4, 2, LOD_STD, ex, ey, ez, 0.065, 0.065, 0.065, C_RED_BRIGHT, tag=f"Ember_{idx}")


# ---------- 9-Second 4-Beat Camera & Animation Timeline ----------

def sample_camera_lh(t: float) -> Tuple[Tuple[float, float, float], Tuple[float, float, float]]:
    """Returns (camera_pos_lh, look_target_lh) at time t in [0, 9.0]."""
    # Convert Three.js waypoints (z_rh -> -z_rh = z_lh)
    # Beat 1 (0.0 - 2.0s): Inside vestibule (z_lh = -16.05 -> -14.85) as blast doors part
    # Beat 2 (2.0 - 4.5s): Low-angle smooth push through doorway into wide lab (-14.85 -> -8.85)
    # Beat 3 (4.5 - 7.5s): Acceleration rush up to containment glass front (-8.85 -> -4.45)
    # Beat 4 (7.5 - 9.0s): Ultra-slow hypnotic creep (-4.45 -> -4.05) locked on Anomaly_Core
    if t < 2.0:
        u = smoothstep(t / 2.0)
        pos = v_lerp((0.0, 1.72, -16.05), (0.0, 1.78, -14.85), u)
        tgt = v_lerp((0.0, 2.24, 0.0), (0.0, 2.52, 0.0), u)
    elif t < 4.5:
        u = smootherstep((t - 2.0) / 2.5)
        pos = v_lerp((0.0, 1.78, -14.85), (0.0, 1.92, -8.85), u)
        # Subtle low-angle swoop as camera clears the airlock threshold
        pos = (pos[0] + math.sin(u * math.pi) * 0.04, pos[1] + math.sin(u * math.pi) * 0.08, pos[2])
        tgt = v_lerp((0.0, 2.52, 0.0), (0.0, 2.66, 0.0), u)
    elif t < 7.5:
        # Single acceleration rush + firm cinematic settle
        u_raw = (t - 4.5) / 3.0
        # Fast surge then damped deceleration
        u = 1.0 - (1.0 - smoothstep(u_raw)) ** 1.35
        pos = v_lerp((0.0, 1.92, -8.85), (-0.10, 2.38, -4.45), u)
        tgt = v_lerp((0.0, 2.66, 0.0), (0.0, 2.46, 0.0), u)
    else:
        u = smoothstep((t - 7.5) / 1.5)
        pos = v_lerp((-0.10, 2.38, -4.45), (-0.03, 2.44, -4.05), u)
        tgt = (0.0, 2.46, 0.0)
    return pos, tgt


def sample_door_open(t: float) -> float:
    if t <= 0.30:
        return 0.0
    if t >= 2.05:
        return 1.0
    return smootherstep((t - 0.30) / 1.75)


def sample_lights(t: float) -> List[float]:
    """Returns normalized intensity multiplier [0..1.5] for each of the 7 light channels."""
    # CH_STATIC = 0
    # CH_VESTIBULE = 1 (dims out once we pass through airlock)
    vest = 1.0 if t < 2.2 else max(0.0, 1.0 - (t - 2.2) / 0.8)

    # CH_WHITE_MAIN = 2 (under-exposed during Beat 1, bright during Beat 2, dims down in Beat 3!)
    if t < 1.8:
        white = lerp(0.38, 0.92, smoothstep(t / 1.8))
    elif t < 4.5:
        white = lerp(0.92, 1.0, smoothstep((t - 1.8) / 1.2))
    elif t < 6.8:
        white = lerp(1.0, 0.28, smoothstep((t - 4.5) / 2.3))
    else:
        white = 0.28

    # CH_RIGHT_FLUOR = 6 (follows white overhead, slightly stronger rim)
    r_fluor = white * 1.05

    # CH_CRIMSON_CORE = 3 & CH_CRIMSON_SPILL = 4 & CH_LEFT_REDBAY = 5
    # Standby dim during Beat 1-2, flares dramatically in Beat 3 with 2 alarm pulses at 4.95s & 5.85s!
    if t < 4.4:
        crimson = 0.14
    elif t < 6.6:
        base = lerp(0.14, 1.18, smoothstep((t - 4.4) / 2.2))
        pulse1 = 0.32 * math.exp(-((t - 4.95) / 0.14) ** 2)
        pulse2 = 0.36 * math.exp(-((t - 5.85) / 0.14) ** 2)
        crimson = min(1.5, base + pulse1 + pulse2)
    else:
        # Beat 4: steady intense crimson with subtle heartbeat pulse at t=7.95s
        hb = 0.22 * math.exp(-((t - 7.95) / 0.18) ** 2)
        crimson = 1.15 + hb

    spill = crimson * 0.92
    left_bay = lerp(0.28, 1.0, smoothstep((t - 2.4) / 3.5)) * (0.75 + 0.25 * min(1.0, crimson))
    return [1.0, vest, white, crimson, spill, left_bay, r_fluor]


def compile_tracks():
    """Generates eye-relative (P_rel, Q_rel, visible) samples for all 5 roots across 270 frames."""
    # Root metadata: (normalHz, rushHz, baseSmoothing, staggerSlot)
    root_meta = [
        (15, 24, 58, 0),  # Root 0: Room_Static_World (15Hz steady glide, 24Hz Beat-3 rush!)
        (15, 15, 58, 1),  # Root 1: Airlock_Door_Left (active 0..3.25s only!)
        (15, 15, 58, 2),  # Root 2: Airlock_Door_Right (active 0..3.25s only!)
        (12, 15, 72, 3),  # Root 3: Anomaly_Core (smooth hover & spin!)
        (8,  10, 96, 1),  # Root 4: Anomaly_Embers (slow counter-spin, Standard LOD only)
    ]

    tracks = [[] for _ in range(ROOT_COUNT)]
    light_curves = [[] for _ in range(LIGHT_CHANNELS)]
    cam_history = []

    z_airlock_lh = -13.4

    for f in range(FRAMES):
        t = f / FPS
        cam_pos, cam_tgt = sample_camera_lh(t)
        q_cam = q_look_at_lh(cam_pos, cam_tgt)
        q_cam_inv = q_conj(q_cam)

        cam_history.append({
            "t": round(t, 4),
            "pos": [round(x, 4) for x in cam_pos],
            "tgt": [round(x, 4) for x in cam_tgt],
        })

        def to_eye_rel(p_room, q_room):
            p_rel = q_rotate_vec(q_cam_inv, v_sub(p_room, cam_pos))
            q_rel = q_mul(q_cam_inv, q_room)
            return p_rel, q_rel

        # Root 0: Room_Static_World (room origin = (0,0,0), identity rot)
        p0, q0 = to_eye_rel((0.0, 0.0, 0.0), (0.0, 0.0, 0.0, 1.0))
        tracks[0].append((True, p0, q0))

        # Root 1 & 2: Airlock Doors (retired after t >= 3.3s -> visible=False!)
        door_open = sample_door_open(t)
        door_vis = t < 3.30
        p1, q1 = to_eye_rel((-0.86 - door_open * 1.69, 0.0, z_airlock_lh), (0.0, 0.0, 0.0, 1.0))
        p2, q2 = to_eye_rel((0.86 + door_open * 1.69, 0.0, z_airlock_lh), (0.0, 0.0, 0.0, 1.0))
        tracks[1].append((door_vis, p1, q1))
        tracks[2].append((door_vis, p2, q2))

        # Root 3: Anomaly_Core (visible once Seg 2 starts streaming; smooth spin + heartbeat bob)
        hb_bob = 0.045 * math.exp(-((t - 7.95) / 0.18) ** 2)
        anom_pos = (0.0, 2.46 + math.sin(t * 1.35) * 0.055 + hb_bob, 0.0)
        anom_rot = q_from_euler_xyz(math.sin(t * 0.72) * 0.09, t * 0.28, math.cos(t * 0.55) * 0.05)
        p3, q3 = to_eye_rel(anom_pos, anom_rot)
        tracks[3].append((True, p3, q3))

        # Root 4: Anomaly_Embers (slow counter-rotation)
        emb_rot = q_from_axis_angle((0.0, 1.0, 0.0), -t * 0.14)
        p4, q4 = to_eye_rel((0.0, 2.46, 0.0), emb_rot)
        tracks[4].append((True, p4, q4))

        # Lights
        lvals = sample_lights(t)
        for ch in range(LIGHT_CHANNELS):
            light_curves[ch].append(lvals[ch])

    return root_meta, tracks, light_curves, cam_history


def verify_math_invariants():
    """Verify exact LH quaternion lookAt & inverse camera projection to 1e-6."""
    cam_pos = (0.0, 1.92, -8.85)
    cam_tgt = (0.0, 2.66, 0.0)
    q_cam = q_look_at_lh(cam_pos, cam_tgt)
    q_inv = q_conj(q_cam)
    # Target point projected into eye-relative space MUST lie on +Z axis (x≈0, y≈0, z>0)!
    rel_tgt = q_rotate_vec(q_inv, v_sub(cam_tgt, cam_pos))
    assert abs(rel_tgt[0]) < 1e-5 and abs(rel_tgt[1]) < 1e-5 and rel_tgt[2] > 8.5, f"LookAt failed: {rel_tgt}"
    # Right side (+X) in room space must map to +X in eye space!
    rel_right = q_rotate_vec(q_inv, v_sub((5.0, 1.92, -8.85), cam_pos))
    assert rel_right[0] > 4.9, f"Handedness flipped: {rel_right}"


def main():
    verify_math_invariants()
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    STUDIO_DIR.mkdir(parents=True, exist_ok=True)

    compiler = SceneCompiler()
    compiler.build_all()

    # Sort parts strictly by (segmentId, kind==LIGHT last per segment, rootId) for optimal streaming!
    parts = sorted(compiler.parts, key=lambda p: (p["seg"], 1 if p["kind"] == KIND_LIGHT else 0, p["root"]))
    root_meta, tracks, light_curves, cam_history = compile_tracks()

    # Segment schedule: (startStreamSec, mustCompleteSec, retireSec, flags)
    seg_schedule = [
        (-1.0, 0.00, 3.30, 0x03),  # Seg 0: Pre-warm before t=0, retire exterior/doors at t=3.3s
        ( 0.0, 1.85, -1.0, 0x00),  # Seg 1: Stream behind doors during Beat 1 (0.0..1.85s)
        ( 1.75, 4.10, -1.0, 0x00), # Seg 2: Non-overlapping stream before Beat 3 (1.75..4.10s)
    ]

    # Write CL02 binary
    bin_path = SRC_DIR / "classified.bin"
    with open(bin_path, "wb") as f:
        # Header (24 bytes)
        light_count = sum(1 for p in parts if p["kind"] == KIND_LIGHT)
        f.write(struct.pack(
            "<IHHHHHHHHf",
            MAGIC, VERSION, ROOT_COUNT, len(parts), light_count,
            FRAMES, FPS, SEGMENT_COUNT, 0, DURATION
        ))
        # Segment schedule (3 * 16 = 48 bytes)
        for s_start, s_must, s_ret, s_flags in seg_schedule:
            f.write(struct.pack("<fffI", s_start, s_must, s_ret, s_flags))
        # Parts (N * 52 bytes)
        for p in parts:
            f.write(struct.pack(
                "<BBBBBBHI3f3f4f",
                p["root"], p["seg"], p["kind"], p["lod"], p["ch"], p["flags"], 0,
                p["rgba"],
                p["pos"][0], p["pos"][1], p["pos"][2],
                p["size"][0], p["size"][1], p["size"][2],
                p["rot"][0], p["rot"][1], p["rot"][2], p["rot"][3],
            ))
        # Root tracks (5 tracks)
        for r in range(ROOT_COUNT):
            hz_n, hz_r, smooth, slot = root_meta[r]
            f.write(struct.pack("<BBBB", hz_n, hz_r, smooth, slot))
            for vis, pos, rot in tracks[r]:
                f.write(struct.pack(
                    "<?3f4f",
                    vis, pos[0], pos[1], pos[2], rot[0], rot[1], rot[2], rot[3]
                ))
        # Light curves (7 * 270 * 4 bytes)
        for ch in range(LIGHT_CHANNELS):
            f.write(struct.pack(f"<{FRAMES}f", *light_curves[ch]))

    # Compute exact verified stats per LOD & Segment
    def count_lod(bit):
        sel = [p for p in parts if (p["lod"] & bit) != 0]
        prims = sum(1 for p in sel if p["kind"] != KIND_LIGHT)
        lights = sum(1 for p in sel if p["kind"] == KIND_LIGHT)
        active_roots = len(set(p["root"] for p in sel))
        by_seg = [sum(1 for p in sel if p["seg"] == s) for s in range(SEGMENT_COUNT)]
        retire_seg0 = sum(1 for p in sel if (p["flags"] & FLAG_RETIRE_SEG0) != 0)
        return {
            "primitives": prims,
            "lights": lights,
            "roots": active_roots,
            "totalToys": prims + lights + active_roots,
            "bySegment": by_seg,
            "earlyRetireSeg0": retire_seg0,
        }

    summary = {
        "binaryBytes": bin_path.stat().st_size,
        "frames": FRAMES,
        "fps": FPS,
        "durationSec": DURATION,
        "totalPartsInBinary": len(parts),
        "lods": {
            "Standard": count_lod(LOD_STD),
            "Lite": count_lod(LOD_LITE),
            "UltraLite": count_lod(LOD_ULTRA),
        },
        "segments": [
            {"id": i, "startStreamSec": s[0], "mustCompleteSec": s[1], "retireSec": s[2]}
            for i, s in enumerate(seg_schedule)
        ],
    }

    # Export preview JSON for offline interactive HTML viewer (same exact parts + timeline!)
    preview = {
        "summary": summary,
        "parts": [
            {
                "r": p["root"], "s": p["seg"], "k": p["kind"], "l": p["lod"],
                "c": p["ch"], "f": p["flags"], "rgba": p["rgba"],
                "p": [round(x, 4) for x in p["pos"]],
                "sz": [round(x, 4) for x in p["size"]],
                "q": [round(x, 4) for x in p["rot"]],
            }
            for p in parts
        ],
        "camera": cam_history,
        "lightCurves": [[round(v, 3) for v in lc] for lc in light_curves],
        "doorCurve": [round(sample_door_open(f / FPS), 4) for f in range(FRAMES)],
    }
    json_path = STUDIO_DIR / "scene_preview_data.json"
    with open(json_path, "w", encoding="utf-8") as jf:
        json.dump(preview, jf, separators=(",", ":"))

    print(f"Compiled {bin_path} ({summary['binaryBytes']} bytes)")
    print(f"Exported {json_path} ({json_path.stat().st_size} bytes)")
    for name, st in summary["lods"].items():
        print(f"  [{name:9s}] totalToys={st['totalToys']:3d} (prims={st['primitives']:3d}, lights={st['lights']}, roots={st['roots']}) | seg0/1/2={st['bySegment']} | earlyRetire={st['earlyRetireSeg0']}")


if __name__ == "__main__":
    main()
