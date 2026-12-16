#!/usr/bin/env python3
"""Measure the actually visible front-view horizontal span of the GOC-09 goggles.

Front view is an orthographic projection along -Z (camera on +Z, Y up).
Only Head/Cube records are considered.  E0F3FF (lens) and 2865DE (blue marks)
are target surfaces; every other Head/Cube is a shell occluder.  Target boxes
do not occlude each other, so a blue mark over a lens stays part of the goggle
and is never reported as shell occlusion.

Old baseline: out/GOC-09-Blocks-SL15-v1.21.0.zip::suit.txt when that archive
exists, otherwise out/GOC-09-Blocks-SL15.zip::suit.txt.
New baseline: ../suit.txt (the current source next to this tests directory).

The visible region is computed analytically with convex polygon clipping and
vertical-slab decomposition, not by raster sampling.  All details, side
groups, totals and old/new differences are rebuilt from the same final
measurements and checked with assertions.
"""
from __future__ import annotations

import hashlib
import math
import sys
import zipfile
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
from typing import Iterable

import numpy as np
from scipy.spatial import ConvexHull
from scipy.spatial.transform import Rotation

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

HERE = Path(__file__).resolve().parent
BASE = HERE.parent
OUT = BASE / "out"
V21_ZIP = OUT / "GOC-09-Blocks-SL15-v1.21.0.zip"
FALLBACK_ZIP = OUT / "GOC-09-Blocks-SL15.zip"
NEW_SUIT = BASE / "suit.txt"

LENS_COLOUR = "E0F3FF"
STRIPE_COLOUR = "2865DE"
TARGET_COLOURS = (LENS_COLOUR, STRIPE_COLOUR)

DEPTH_EPS = 1e-6          # mm; strict "in front" test
POLY_AREA_EPS = 1e-8      # mm^2; drop zero-area blocker pieces
BLOCK_AREA_EPS = 1e-4     # mm^2; positive hidden area means blocked
SLAB_EPS = 1e-9           # mm
LEN_EPS = 1e-9            # mm
ASSERT_EPS = 1e-7         # mm / mm^2


@dataclass
class Box:
    line_no: int
    socket: str
    colour: str
    shape: str
    centre: np.ndarray        # mm
    quat: np.ndarray          # XYZW
    size: np.ndarray          # mm
    rotation: np.ndarray      # 3x3 local -> world
    poly: np.ndarray          # CCW projected XY convex polygon (mm)
    upper_planes: list[tuple[np.ndarray, float]]
    signature: tuple


@dataclass
class FeatureStat:
    key: tuple[str, str]
    side: str
    part: str
    colour: str
    line_no: int
    proj_width: float
    proj_area: float
    visible_width: float
    visible_area: float
    occluded_area: float
    blocked: bool
    xmin: float | None
    xmax: float | None
    geometry: tuple


@dataclass
class GroupStat:
    name: str
    xmin: float | None
    xmax: float | None
    width: float


@dataclass
class VersionResult:
    label: str
    path: str
    sha256: str
    source_text: str
    targets: dict[tuple[str, str], FeatureStat]
    occluder_count: int
    excluded_non_head: int
    excluded_non_cube: int
    excluded_blank: int
    occluder_signatures: Counter
    raw_line_counter: Counter
    groups: dict[str, GroupStat]
    total: GroupStat


def signed_area(poly: np.ndarray) -> float:
    if len(poly) < 3:
        return 0.0
    x = poly[:, 0]
    y = poly[:, 1]
    return 0.5 * float(np.dot(x, np.roll(y, -1)) - np.dot(y, np.roll(x, -1)))


def poly_area(poly: np.ndarray) -> float:
    return abs(signed_area(poly))


def clean_polygon(points: Iterable[np.ndarray], tol: float = 1e-8) -> np.ndarray:
    pts: list[np.ndarray] = []
    for p in points:
        p = np.asarray(p, dtype=float)
        if not pts or np.linalg.norm(p - pts[-1]) > tol:
            pts.append(p)
    if len(pts) > 1 and np.linalg.norm(pts[0] - pts[-1]) <= tol:
        pts.pop()
    if len(pts) < 3:
        return np.empty((0, 2), dtype=float)
    arr = np.asarray(pts, dtype=float)
    area = signed_area(arr)
    if abs(area) <= 1e-12:
        return np.empty((0, 2), dtype=float)
    if area < 0:
        arr = arr[::-1].copy()
    return arr


def clip_halfplane(poly: np.ndarray, a: float, b: float, c: float) -> np.ndarray:
    """Keep a*x + b*y <= c for a CCW polygon."""
    if len(poly) == 0:
        return poly
    if abs(a) + abs(b) <= 1e-14:
        return poly if c >= -1e-10 else np.empty((0, 2), dtype=float)
    n = len(poly)
    vals = a * poly[:, 0] + b * poly[:, 1] - c
    inside = vals <= 1e-10
    out: list[np.ndarray] = []
    for i in range(n):
        j = (i + 1) % n
        pi, pj = poly[i], poly[j]
        vi, vj = float(vals[i]), float(vals[j])
        ini, inj = bool(inside[i]), bool(inside[j])
        if ini:
            out.append(pi)
        if ini != inj:
            denom = vi - vj
            if abs(denom) > 1e-15:
                t = vi / denom
                t = min(1.0, max(0.0, t))
                out.append(pi + t * (pj - pi))
    return clean_polygon(out)


def intersect_convex(p: np.ndarray, q: np.ndarray) -> np.ndarray:
    """Intersect two CCW convex polygons."""
    if len(p) == 0 or len(q) == 0:
        return np.empty((0, 2), dtype=float)
    if (p[:, 0].max() < q[:, 0].min() - 1e-9 or
            q[:, 0].max() < p[:, 0].min() - 1e-9 or
            p[:, 1].max() < q[:, 1].min() - 1e-9 or
            q[:, 1].max() < p[:, 1].min() - 1e-9):
        return np.empty((0, 2), dtype=float)
    out = p
    for i in range(len(q)):
        a = q[i]
        b = q[(i + 1) % len(q)]
        e = b - a
        # Left of edge a->b: cross(e, x-a) >= 0 -> ey*x - ex*y <= ey*ax - ex*ay
        out = clip_halfplane(out, float(e[1]), float(-e[0]),
                             float(e[1] * a[0] - e[0] * a[1]))
        if len(out) == 0:
            break
    return out


def parse_box(line_no: int, fields: list[str]) -> Box:
    if len(fields) != 13:
        raise ValueError(f"suit.txt line {line_no}: expected 13 fields, got {len(fields)}")
    socket = fields[0].strip()
    shape = fields[12].strip()
    values = [float(x) for x in fields[1:11]]
    if not all(math.isfinite(x) for x in values):
        raise ValueError(f"suit.txt line {line_no}: non-finite number")
    centre = np.array(values[0:3], dtype=float) * 1000.0
    quat = np.array(values[3:7], dtype=float)
    qnorm = float(np.linalg.norm(quat))
    if abs(qnorm - 1.0) > 1e-3:
        raise ValueError(f"suit.txt line {line_no}: non-unit quaternion {qnorm}")
    quat = quat / qnorm
    size = np.array(values[7:10], dtype=float) * 1000.0
    if np.any(size <= 0):
        raise ValueError(f"suit.txt line {line_no}: non-positive size {size}")
    colour = fields[11].strip().upper()
    rotation = Rotation.from_quat(quat).as_matrix()
    half = size / 2.0

    corners = []
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                corners.append(centre + rotation @ np.array([sx * half[0], sy * half[1], sz * half[2]]))
    corners_arr = np.asarray(corners)
    xy = corners_arr[:, :2]
    hull = ConvexHull(xy)
    poly = xy[hull.vertices].copy()
    if signed_area(poly) < 0:
        poly = poly[::-1].copy()
    if abs(signed_area(poly)) <= 1e-10:
        raise ValueError(f"suit.txt line {line_no}: degenerate projection")

    # For each axis/sign whose outward normal has nz > 0, the plane is an upper
    # bound z <= (d - nx*x - ny*y)/nz, with d = n.centre + half_axis.
    upper: list[tuple[np.ndarray, float]] = []
    for k in range(3):
        for sign in (1.0, -1.0):
            n = rotation[:, k] * sign
            if n[2] > 1e-9:
                d = float(n @ centre + half[k])
                upper.append((n.copy(), d))
    if not upper:
        raise ValueError(f"suit.txt line {line_no}: no upper plane")

    sig = (
        socket, colour, shape,
        *[round(float(x), 7) for x in values],
    )
    return Box(line_no, socket, colour, shape, centre, quat, size, rotation,
               poly, upper, sig)


def blocking_polygons(target: Box, occluder: Box) -> list[np.ndarray]:
    """XY polygons where occluder's top surface is strictly in front of target."""
    base = intersect_convex(target.poly, occluder.poly)
    if len(base) == 0:
        return []
    pieces: list[np.ndarray] = []
    for nt, dt in target.upper_planes:
        ntz = float(nt[2])
        poly = base
        for no, do in occluder.upper_planes:
            noz = float(no[2])
            # lT + eps <= lO, multiplied by ntz*noz > 0:
            # (no.x*ntz - nt.x*noz)*x + (no.y*ntz - nt.y*noz)*y
            # <= do*ntz - dt*noz - eps*ntz*noz
            a = float(no[0] * ntz - nt[0] * noz)
            b = float(no[1] * ntz - nt[1] * noz)
            c = float(do * ntz - dt * noz - DEPTH_EPS * ntz * noz)
            poly = clip_halfplane(poly, a, b, c)
            if len(poly) == 0:
                break
        if len(poly) >= 3 and poly_area(poly) > POLY_AREA_EPS:
            pieces.append(poly)
    return pieces


def polygon_y_interval(poly: np.ndarray, x: float) -> tuple[float, float] | None:
    ys: list[float] = []
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        x0, x1 = (a[0], b[0]) if a[0] <= b[0] else (b[0], a[0])
        if x < x0 - 1e-9 or x > x1 + 1e-9:
            continue
        dx = b[0] - a[0]
        if abs(dx) <= 1e-12:
            ys.extend([float(a[1]), float(b[1])])
        else:
            t = (x - a[0]) / dx
            t = min(1.0, max(0.0, t))
            ys.append(float(a[1] + t * (b[1] - a[1])))
    if len(ys) < 2:
        return None
    return min(ys), max(ys)


def visible_stats(poly: np.ndarray, blockers: list[np.ndarray]) -> tuple[float, float | None, float | None]:
    """Exact visible area and visible X extrema of poly minus union(blockers).

    All boundaries are straight edges.  Between consecutive critical X values
    (vertices and edge intersections), no two boundary edges cross, so the
    vertical visible length is linear in X and the midpoint rule is exact.
    """
    target_area = poly_area(poly)
    if not blockers:
        return target_area, float(poly[:, 0].min()), float(poly[:, 0].max())

    polys = [poly] + [q for q in blockers if len(q) >= 3]
    edges: list[tuple[float, float, float, float]] = []
    critical: list[float] = []
    for p in polys:
        critical.extend(float(x) for x in p[:, 0])
        n = len(p)
        for i in range(n):
            a = p[i]
            b = p[(i + 1) % n]
            if abs(b[0] - a[0]) <= 1e-12:
                continue
            xmin, xmax = (float(a[0]), float(b[0])) if a[0] <= b[0] else (float(b[0]), float(a[0]))
            slope = float((b[1] - a[1]) / (b[0] - a[0]))
            intercept = float(a[1] - slope * a[0])
            edges.append((xmin, xmax, slope, intercept))

    for i in range(len(edges)):
        x0i, x1i, mi, bi = edges[i]
        for j in range(i + 1, len(edges)):
            x0j, x1j, mj, bj = edges[j]
            if abs(mi - mj) <= 1e-12:
                continue
            lo = max(x0i, x0j)
            hi = min(x1i, x1j)
            if hi < lo - 1e-9:
                continue
            xi = (bj - bi) / (mi - mj)
            if lo - 1e-8 <= xi <= hi + 1e-8:
                critical.append(float(xi))

    critical.sort()
    xs: list[float] = []
    for x in critical:
        if not xs or x - xs[-1] > 1e-9:
            xs.append(x)

    area = 0.0
    xmin_vis: float | None = None
    xmax_vis: float | None = None
    for x0, x1 in zip(xs[:-1], xs[1:]):
        width = x1 - x0
        if width <= SLAB_EPS:
            continue
        xm = 0.5 * (x0 + x1)
        target_iv = polygon_y_interval(poly, xm)
        if target_iv is None:
            continue
        t0, t1 = target_iv
        intervals: list[tuple[float, float]] = []
        for q in blockers:
            qiv = polygon_y_interval(q, xm)
            if qiv is None:
                continue
            lo = max(t0, qiv[0])
            hi = min(t1, qiv[1])
            if hi > lo + 1e-12:
                intervals.append((lo, hi))
        intervals.sort()
        covered = 0.0
        cur_lo = cur_hi = 0.0
        first = True
        for lo, hi in intervals:
            if first:
                cur_lo, cur_hi = lo, hi
                first = False
            elif lo <= cur_hi + 1e-12:
                cur_hi = max(cur_hi, hi)
            else:
                covered += cur_hi - cur_lo
                cur_lo, cur_hi = lo, hi
        if not first:
            covered += cur_hi - cur_lo
        visible_len = max(0.0, (t1 - t0) - covered)
        if visible_len > LEN_EPS:
            area += visible_len * width
            if xmin_vis is None:
                xmin_vis = x0
            xmax_vis = x1

    area = min(target_area, max(0.0, area))
    if xmin_vis is None:
        area = 0.0
    return area, xmin_vis, xmax_vis


def source_label_and_text(path: Path, is_zip: bool) -> tuple[str, str]:
    if not path.exists():
        raise FileNotFoundError(path)
    if not is_zip:
        return str(path), path.read_bytes().decode("utf-8-sig")
    with zipfile.ZipFile(path) as zf:
        names = zf.namelist()
        exact = [n for n in names if n == "suit.txt"]
        nested = [n for n in names if n.endswith("/suit.txt")]
        members = exact or nested
        if not members:
            raise ValueError(f"{path}: suit.txt not found in archive")
        member = members[0]
        return f"{path}::{member}", zf.read(member).decode("utf-8-sig")


def classify_features(head_boxes: list[Box]) -> dict[tuple[str, str], Box]:
    lenses = [b for b in head_boxes if b.colour == LENS_COLOUR]
    stripes = [b for b in head_boxes if b.colour == STRIPE_COLOUR]
    assert len(lenses) in (2,4) and len(stripes)==len(lenses)+4
    by_feature={}
    for sign,side in ((-1,"左"),(1,"右")):
        panes=sorted((p for p in lenses if p.centre[0]*sign>0),key=lambda p:abs(p.centre[0]))
        marks=[b for b in stripes if b.centre[0]*sign>0]
        assert len(panes)==len(lenses)//2 and len(marks)==len(panes)+2
        # The four short slashes sit entirely on the front pair of panes.
        marks.sort(key=lambda b:b.size[0])
        low,high=sorted(marks[:2],key=lambda b:float((panes[0].rotation.T@(b.centre-panes[0].centre))[1]))
        by_feature[side,"下斜纹"]=low
        by_feature[side,"上斜纹"]=high
        lines=sorted(marks[2:],key=lambda b:abs(b.centre[0]))
        for i,(pane,line) in enumerate(zip(panes,lines)):
            prefix="侧" if i else ""
            by_feature[side,prefix+"镜片"]=pane
            by_feature[side,prefix+"横纹"]=line
    assert {p.line_no for p in by_feature.values()}=={p.line_no for p in lenses+stripes}
    return by_feature


FEATURE_ORDER = [(side,k) for side in ("左","右") for k in
                 ("镜片","侧镜片","横纹","侧横纹","上斜纹","下斜纹")]


def summarize_groups(targets: dict[tuple[str, str], FeatureStat]) -> tuple[dict[str, GroupStat], GroupStat]:
    groups: dict[str, GroupStat] = {}
    for side in ("左", "右"):
        ranges = [(v.xmin, v.xmax) for (s, _), v in targets.items()
                  if s == side and v.xmin is not None and v.xmax is not None]
        if ranges:
            lo = min(r[0] for r in ranges)  # type: ignore[type-var]
            hi = max(r[1] for r in ranges)  # type: ignore[type-var]
            width = hi - lo
        else:
            lo = hi = None
            width = 0.0
        groups[side] = GroupStat(side, lo, hi, width)

    all_ranges = [(v.xmin, v.xmax) for v in targets.values()
                  if v.xmin is not None and v.xmax is not None]
    if all_ranges:
        total_lo = min(r[0] for r in all_ranges)  # type: ignore[type-var]
        total_hi = max(r[1] for r in all_ranges)  # type: ignore[type-var]
        total_width = total_hi - total_lo
    else:
        total_lo = total_hi = None
        total_width = 0.0
    total = GroupStat("合计", total_lo, total_hi, total_width)
    return groups, total


def analyze_version(label: str, path_display: str, text: str) -> VersionResult:
    sha = hashlib.sha256(text.encode("utf-8")).hexdigest()
    boxes: list[Box] = []
    excluded_non_head = 0
    excluded_non_cube = 0
    excluded_blank = 0
    raw_counter: Counter = Counter()

    for line_no, raw in enumerate(text.splitlines(), 1):
        line = raw.strip()
        if not line:
            excluded_blank += 1
            continue
        fields = [f.strip() for f in line.split("|")]
        raw_counter[line] += 1
        socket = fields[0] if fields else ""
        shape = fields[-1] if fields else ""
        if socket != "Head":
            excluded_non_head += 1
            continue
        if shape != "Cube":
            excluded_non_cube += 1
            continue
        boxes.append(parse_box(line_no, fields))

    occluders = [b for b in boxes if b.colour not in TARGET_COLOURS]
    feature_boxes = classify_features(boxes)
    targets: dict[tuple[str, str], FeatureStat] = {}

    for key in FEATURE_ORDER:
        if key not in feature_boxes:
            continue
        target = feature_boxes[key]
        blockers: list[np.ndarray] = []
        for occ in occluders:
            blockers.extend(blocking_polygons(target, occ))
        vis_area, xmin, xmax = visible_stats(target.poly, blockers)
        proj_area = poly_area(target.poly)
        proj_width = float(target.poly[:, 0].max() - target.poly[:, 0].min())
        if xmin is None or xmax is None:
            vis_width = 0.0
            xmin = xmax = None
        else:
            vis_width = xmax - xmin
        occluded_area = max(0.0, proj_area - vis_area)
        blocked = occluded_area > BLOCK_AREA_EPS
        targets[key] = FeatureStat(
            key=key, side=key[0], part=key[1], colour=target.colour,
            line_no=target.line_no, proj_width=proj_width, proj_area=proj_area,
            visible_width=vis_width, visible_area=vis_area,
            occluded_area=occluded_area, blocked=blocked,
            xmin=xmin, xmax=xmax, geometry=target.signature,
        )

    groups, total = summarize_groups(targets)
    occ_counter: Counter = Counter(b.signature for b in occluders)
    return VersionResult(
        label=label, path=path_display, sha256=sha, source_text=text,
        targets=targets, occluder_count=len(occluders),
        excluded_non_head=excluded_non_head, excluded_non_cube=excluded_non_cube,
        excluded_blank=excluded_blank, occluder_signatures=occ_counter,
        raw_line_counter=raw_counter, groups=groups, total=total,
    )


def close(a: float, b: float, eps: float = ASSERT_EPS) -> bool:
    return abs(a - b) <= eps


def verify_result(result: VersionResult) -> None:
    assert len(result.targets) in (8,12)
    for key, st in result.targets.items():
        assert math.isfinite(st.proj_width) and st.proj_width >= 0.0
        assert math.isfinite(st.visible_width) and st.visible_width >= 0.0
        assert math.isfinite(st.occluded_area) and st.occluded_area >= -1e-8
        assert st.visible_area >= -1e-8
        assert st.proj_area + 1e-7 >= st.visible_area
        assert close(st.proj_area, st.visible_area + st.occluded_area, 1e-6), (
            f"{result.label} {key}: area decomposition mismatch")
        if st.xmin is None or st.xmax is None:
            assert st.visible_width == 0.0 and st.visible_area <= 1e-7
        else:
            assert close(st.visible_width, st.xmax - st.xmin), f"{result.label} {key}: span mismatch"
            assert st.xmin <= st.xmax + ASSERT_EPS
            assert st.visible_width <= st.proj_width + 1e-6
        assert st.blocked == (st.occluded_area > BLOCK_AREA_EPS)

    # Rebuild groups and total from feature details and assert exact accounting.
    rebuilt_groups, rebuilt_total = summarize_groups(result.targets)
    for side in ("左", "右"):
        g = result.groups[side]
        rg = rebuilt_groups[side]
        assert g == rg
        parts = [st for st in result.targets.values() if st.side == side and st.xmin is not None]
        if parts:
            lo = min(st.xmin for st in parts if st.xmin is not None)
            hi = max(st.xmax for st in parts if st.xmax is not None)
            assert close(g.width, hi - lo)
        else:
            assert g.width == 0.0 and g.xmin is None and g.xmax is None

    assert result.total == rebuilt_total
    left, right, total = result.groups["左"], result.groups["右"], result.total
    if left.xmin is not None and right.xmin is not None:
        lo_union = min(left.xmin, right.xmin)
        hi_union = max(left.xmax, right.xmax)
        assert close(total.xmin, lo_union) and close(total.xmax, hi_union)
        overlap = max(0.0, min(left.xmax, right.xmax) - max(left.xmin, right.xmin))
        gap = max(0.0, max(left.xmin, right.xmin) - min(left.xmax, right.xmax))
        accounted = left.width + right.width - overlap + gap
        assert close(total.width, accounted), (
            f"total width {total.width} != accounting {accounted}")
        assert close(total.width, hi_union - lo_union)
    elif left.xmin is not None:
        assert close(total.width, left.width) and close(total.xmin, left.xmin)
    elif right.xmin is not None:
        assert close(total.width, right.width) and close(total.xmin, right.xmin)
    else:
        assert total.width == 0.0 and total.xmin is None

    # Recompute a global union check from per-feature endpoints.
    ranges = [(st.xmin, st.xmax) for st in result.targets.values()
              if st.xmin is not None and st.xmax is not None]
    if ranges:
        assert close(total.width, max(r[1] for r in ranges) - min(r[0] for r in ranges))
        for side in ("左", "右"):
            g = result.groups[side]
            side_ranges = [(st.xmin, st.xmax) for st in result.targets.values()
                           if st.side == side and st.xmin is not None and st.xmax is not None]
            if side_ranges:
                assert close(g.width, max(r[1] for r in side_ranges) - min(r[0] for r in side_ranges))


def diff_summary(old: VersionResult, new: VersionResult) -> list[str]:
    notes: list[str] = []
    if old.source_text == new.source_text:
        return ["无清单差异（旧新 suit.txt 相同，全部指标差额为 0）"]
    for key in FEATURE_ORDER:
        a = old.targets.get(key)
        b = new.targets.get(key)
        if a is None and b is None:
            continue
        if a is None or b is None:
            notes.append(f"{key[0]}{key[1]} 部件{'新增' if a is None else '缺失'}")
            continue
        if a.geometry != b.geometry:
            notes.append(f"{key[0]}{key[1]} 几何记录变更")
        if a.blocked != b.blocked:
            notes.append(f"{key[0]}{key[1]} 遮挡状态 {'是' if a.blocked else '否'}→{'是' if b.blocked else '否'}")
        if not close(a.visible_width, b.visible_width):
            notes.append(f"{key[0]}{key[1]} 可见宽 {b.visible_width - a.visible_width:+.3f} mm")
        elif not close(a.proj_width, b.proj_width):
            notes.append(f"{key[0]}{key[1]} 投影宽 {b.proj_width - a.proj_width:+.3f} mm")
        elif not close(a.occluded_area, b.occluded_area):
            notes.append(f"{key[0]}{key[1]} 遮挡面积 {b.occluded_area - a.occluded_area:+.3f} mm²")

    added_occ = sum((new.occluder_signatures - old.occluder_signatures).values())
    removed_occ = sum((old.occluder_signatures - new.occluder_signatures).values())
    if added_occ or removed_occ:
        notes.append(f"遮挡件变化 新增{added_occ}/移除{removed_occ}")
    if not close(old.total.width, new.total.width):
        notes.append(f"总可见宽 {new.total.width - old.total.width:+.3f} mm")
    if not notes:
        if old.occluder_signatures == new.occluder_signatures:
            notes.append("仅非 Head 记录或文本格式变化，眼罩可见宽度与遮挡判定不变")
        else:
            notes.append("Head 遮挡件几何有变化，但可见宽度、遮挡状态与遮挡面积均不变")
    return notes


def fmt_width(v: float) -> str:
    return f"{v:.3f}"


def fmt_span(lo: float | None, hi: float | None) -> str:
    if lo is None or hi is None:
        return "无可见区域"
    return f"[{lo:.3f}, {hi:.3f}]"


def render_report(old: VersionResult, new: VersionResult, old_is_fallback: bool) -> list[str]:
    lines: list[str] = []
    fallback_note = "；未找到 v1.21.0 归档，回退当前包" if old_is_fallback else ""
    lines.append(f"旧版源: {old.label} (sha256={old.sha256[:12]}{fallback_note})")
    lines.append(f"新版源: {new.label} (sha256={new.sha256[:12]})")
    baseline_same = old.source_text == new.source_text
    lines.append(f"基线: {'相同' if baseline_same else '不同'}"
                 f"（suit.txt 行数 {len(old.source_text.splitlines())}→{len(new.source_text.splitlines())}）")
    lines.append(
        f"统计 Head/Cube，有效镜片和蓝纹从 {len(old.targets)} 件变为 {len(new.targets)} 件。"
        f"旧版遮挡件 {old.occluder_count}、新版遮挡件 {new.occluder_count}；"
        f"排除非 Head 旧{old.excluded_non_head}/新{new.excluded_non_head}，"
        f"排除非 Cube 旧{old.excluded_non_cube}/新{new.excluded_non_cube}"
    )
    lines.append("")
    lines.append("明细（沿 -Z 正交投影；可见宽=去镜框及外壳遮挡后可见区域 X 跨度；蓝纹盖底色不计遮挡）:")
    lines.append(
        f"{'侧':<2} {'部件':<4} {'色号':<7} "
        f"{'可见宽mm 旧→新 (Δ)':<28} {'镜框及外壳遮挡旧→新(有隐藏面积=是)':<28} "
        f"{'遮挡面积mm² 旧→新 (Δ)':<28} 投影宽mm"
    )
    for key in FEATURE_ORDER:
        if key not in old.targets and key not in new.targets:
            continue
        if key not in old.targets or key not in new.targets:
            feat=old.targets.get(key) or new.targets[key]
            state="新增" if key in new.targets else "移除"
            lines.append(f"{key[0]}{key[1]} {state} {feat.colour} {fmt_width(feat.visible_width)} mm")
            continue
        a = old.targets[key]
        b = new.targets[key]
        side, part = key
        dw = b.visible_width - a.visible_width
        da = b.occluded_area - a.occluded_area
        blk_a = "是" if a.blocked else "否"
        blk_b = "是" if b.blocked else "否"
        width_text = f"{fmt_width(a.visible_width)}→{fmt_width(b.visible_width)} ({dw:+.3f})"
        area_text = f"{fmt_width(a.occluded_area)}→{fmt_width(b.occluded_area)} ({da:+.3f})"
        block_text = f"{blk_a}→{blk_b}"
        lines.append(
            f"{side:<2} {part:<4} {b.colour:<7} "
            f"{width_text:<28} {block_text:<28} "
            f"{area_text:<28} {fmt_width(b.proj_width)}"
        )

    lines.append("")
    lines.append("汇总（实际可见水平宽度，按可见明细 X 端点复算）:")
    lines.append(f"{'组':<4} {'旧/新可见X范围mm':<38} {'旧→新 可见宽mm (Δ)':<28} 组间衔接")
    for name in ("左", "右"):
        ga = old.groups[name]
        gb = new.groups[name]
        span_text = f"{fmt_span(ga.xmin, ga.xmax)}→{fmt_span(gb.xmin, gb.xmax)}"
        width_text = f"{fmt_width(ga.width)}→{fmt_width(gb.width)} ({gb.width - ga.width:+.3f})"
        lines.append(f"{name:<4} {span_text:<38} {width_text:<28} 见合计断言")
    ta, tb = old.total, new.total
    span_text = f"{fmt_span(ta.xmin, ta.xmax)}→{fmt_span(tb.xmin, tb.xmax)}"
    width_text = f"{fmt_width(ta.width)}→{fmt_width(tb.width)} ({tb.width - ta.width:+.3f})"
    if (tb.xmin is not None and old.groups["左"].xmin is not None and
            old.groups["右"].xmin is not None):
        gl, gr = new.groups["左"], new.groups["右"]
        overlap = max(0.0, min(gl.xmax, gr.xmax) - max(gl.xmin, gr.xmin))
        gap = max(0.0, max(gl.xmin, gr.xmin) - min(gl.xmax, gr.xmax))
        join = (f"{fmt_width(gl.width)}+{fmt_width(gr.width)}"
                f"-{fmt_width(overlap)}+{fmt_width(gap)}={fmt_width(gl.width + gr.width - overlap + gap)}")
    else:
        join = "单侧/无可见区域"
    lines.append(f"{'合计':<4} {span_text:<38} {width_text:<28} {join}")

    lines.append("")
    lines.append("新旧改动判定:")
    for note in diff_summary(old, new):
        lines.append(f"- {note}")

    lines.append(f"正面可见总宽由 {ta.width:.3f} mm 变为 {tb.width:.3f} mm，差额 {tb.width-ta.width:+.3f} mm。")
    for name,res in (("旧款",old),("新款",new)):
        for title,colour in (("镜片",LENS_COLOUR),("蓝纹",STRIPE_COLOUR)):
            subset=[t for t in res.targets.values() if t.colour==colour]
            lines.append(f"{name}{title}有 {sum(t.blocked for t in subset)}/{len(subset)} 件被部分遮挡。")
    return lines


def verify_comparison(old: VersionResult, new: VersionResult) -> None:
    verify_result(old)
    verify_result(new)
    for name in ("左", "右", "合计"):
        delta = 0.0
        for sign, result in ((-1, old), (1, new)):
            span = result.total if name == "合计" else result.groups[name]
            items = [t for (side, _), t in result.targets.items()
                     if (side == name or name == "合计") and t.xmin is not None]
            actual = max(t.xmax for t in items) - min(t.xmin for t in items) if items else 0.
            assert close(actual, span.width)
            delta += sign * actual
        left, right = ((old.total, new.total) if name == "合计"
                       else (old.groups[name], new.groups[name]))
        assert close(delta, right.width - left.width)
    if old.source_text == new.source_text:
        assert old.sha256 == new.sha256
        for key in old.targets:
            a, b = old.targets[key], new.targets[key]
            assert a.visible_width == b.visible_width
            assert a.occluded_area == b.occluded_area
            assert a.blocked == b.blocked
            assert a.xmin == b.xmin and a.xmax == b.xmax
        for name in ("左", "右"):
            assert old.groups[name].width == new.groups[name].width
        assert old.total.width == new.total.width
        assert abs(new.total.width - old.total.width) == 0.0


def main() -> int:
    if V21_ZIP.exists():
        old_path, old_is_zip, old_is_fallback = V21_ZIP, True, False
    else:
        old_path, old_is_zip, old_is_fallback = FALLBACK_ZIP, True, True
    old_label, old_text = source_label_and_text(old_path, old_is_zip)
    new_label, new_text = source_label_and_text(NEW_SUIT, False)
    old = analyze_version(old_label, old_label, old_text)
    new = analyze_version(new_label, new_label, new_text)
    verify_comparison(old, new)
    for line in render_report(old, new, old_is_fallback):
        print(line)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
