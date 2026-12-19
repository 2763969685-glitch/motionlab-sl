"""OpenGL 3.3 previz of the baked NtfDrop.stage v2 camera-space tracks.

    python tools/preview_render.py --sheet --hud
    python tools/preview_render.py --movie --cinema        # 4K60 clean cut
    python tools/preview_render.py --still 16.35 --output obj/squad.png
    python tools/preview_render.py --movie               # 1080p60
    python tools/preview_render.py --movie --compact --quick  # 720p20

Requires NumPy, SciPy, Pillow, ModernGL and (for movies) FFmpeg. Shading,
shadow maps and lens effects are local preview treatments. The client uses
its own field of view, fonts, materials and unshadowed point lights.
"""

import argparse
import json
import math
import os
import struct
import subprocess
import sys
import tempfile
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from rig import (
    AIR_END,
    CHASE,
    FRAMES,
    HANDOFF,
    INTRO_SAMPLES,
    RESUME_SAMPLES,
    SAMPLES,
    SKIP_SAMPLES,
    action_time,
    compact_mix,
    playback_frame,
)
from scipy.spatial.transform import Rotation

ROOT = Path(__file__).resolve().parent.parent
STAGE_PATH = ROOT / "assets" / "NtfDrop.stage"
HUD_JSON = ROOT / "obj" / "hud_preview.json"
WAV_PATH = ROOT / "assets" / "NtfDrop_Source.wav"
PCM_PATH = ROOT / "assets" / "NtfDrop.pcm"
OUT_DIR = ROOT / "preview"

try:
    import moderngl as gl
except ModuleNotFoundError:
    # Also support a local dependency tree on offline workstations.
    deps = Path(os.environ.get("NTF_PREVIEW_DEPS", ROOT / ".deps"))
    if deps.is_dir():
        sys.path.append(str(deps))
    import moderngl as gl


def matrices(poses):
    """[x y z qx qy qz qw scale] -> column-major OpenGL transform matrices."""
    out = np.zeros((*poses.shape[:-1], 4, 4), dtype="f4")
    rot = Rotation.from_quat(poses[..., 3:7].reshape(-1, 4))
    out[..., :3, :3] = rot.as_matrix().reshape(*poses.shape[:-1], 3, 3) * poses[..., 7, None, None]
    out[..., :3, 3] = poses[..., :3]
    out[..., 3, 3] = 1.0
    return np.ascontiguousarray(out.swapaxes(-1, -2))


def load_stage(path: Path):
    data = path.read_bytes()
    ver, hz, frames, groups, count, lights, nc = struct.unpack_from("<7i", data)
    if (ver, hz, frames) != (2, 20, FRAMES) or not (1 <= groups <= 80 and 1 <= lights <= 8):
        raise ValueError("Incompatible NtfDrop.stage header")
    # Reserve one waypoint and one speaker, matching Stage.Clip and Kit.MaxStageToys.
    if not (0 <= nc <= frames and 0 < count <= 650 - groups - lights - 2):
        raise ValueError("Invalid stage counts")
    if len(data) != 28 + 4 * nc + 52 * count + 32 * frames * (groups + lights):
        raise ValueError("Invalid stage length")
    cuts = struct.unpack_from(f"<{nc}i", data, 28)
    if len(set(cuts)) != nc or any(i not in range(frames) for i in cuts):
        raise ValueError("Invalid stage cuts")
    # Unity is +Z forward. S R S, with S = diag(1,1,-1), negates the
    # quaternion's X and Y components. Mirror both part and group transforms.
    kind_lists = [[], [], []]
    offset = 28 + 4 * nc
    for i in range(count):
        grp, kind, x, y, z, qx, qy, qz, qw, w, h, d, r, g, b, glow = struct.unpack_from(
            "<iB10f3Bf", data, offset
        )
        offset += 52
        if (
            grp not in range(groups)
            or kind > 2
            or min(w, h, d) <= 0
            or not (0 <= glow <= 6)
            or not (x * x + y * y + z * z < 1024**2 and w * w + h * h + d * d < 1024**2)
            or not abs(qx * qx + qy * qy + qz * qz + qw * qw - 1.0) < 0.002
        ):
            raise ValueError(f"Invalid stage primitive {i}")
        transform = matrices(np.array([x, y, -z, -qx, -qy, qz, qw, 1.0]))
        kind_lists[kind].append([*transform.ravel(), w, h, d, r / 255, g / 255, b / 255, glow, grp])

    poses = np.frombuffer(data, "<f4", frames * groups * 8, offset).reshape(frames, groups, 8).copy()
    poses[..., 2:5] *= -1.0
    lamps = np.frombuffer(data, "<f4", offset=offset + poses.nbytes).reshape(frames, lights, 8).copy()
    lamps[..., 2] *= -1.0
    if (
        not np.isfinite(poses).all()
        or not np.isfinite(lamps).all()
        or not (0 <= poses[..., 7].min() <= poses[..., 7].max() <= 256.0)
        or np.max(abs(np.sum(poses[..., 3:7] ** 2, axis=2) - 1.0)) >= 0.002
        or np.any(lamps[..., 3:] < 0.0)
        or any(np.any(np.linalg.norm(track[..., :3], axis=2) >= 1024.0) for track in (poses, lamps))
    ):
        raise ValueError("Invalid stage pose or lamp")
    lamps[..., 6] = np.maximum(0.1, lamps[..., 6])
    return {
        "hz": hz,
        "frames": frames,
        "groups": groups,
        "count": count,
        "num_lights": lights,
        "cuts": cuts,
        "bytype": kind_lists,
        "poses": poses,
        "motion": matrices(poses),
        "snow": sorted(
            {
                int(b[-1])
                for b in kind_lists[0]
                if max(b[16:18]) < 0.04 and b[18] > 0.09 and b[-2] > 1.0 and b[19] > 0.6
            }
        )[:2],
        "lights": lamps,
    }


def sample_stage(stage, frame):
    """Return exact keys or interpolate between keys within one continuous shot."""
    frame = min(max(0.0, frame), stage["frames"] - 1)
    i = int(frame)
    t = frame - i
    if t < 1e-6 or i + 1 in stage["cuts"]:
        return stage["motion"][i], stage["lights"][i]

    a, b = stage["poses"][i : i + 2]
    p = (1.0 - t) * a + t * b
    # Quaternion slerp follows the shortest arc even when signs alternate.
    qa, qb = a[:, 3:7], b[:, 3:7]
    dot = np.sum(qa * qb, axis=1, keepdims=True)
    theta = np.arccos(np.clip(abs(dot), 0.0, 1.0))
    p[:, 3:7] = np.sinc((1.0 - t) * theta / np.pi) * (1.0 - t) * qa + (
        np.sinc(t * theta / np.pi) * t * np.where(dot < 0.0, -qb, qb)
    )
    # Rotation.from_quat normalizes the result, so the common sinc(theta) cancels.
    # Never blend a parked group back through the camera or streak recycled snow.
    snap = (a[:, 7] == 0.0) | (b[:, 7] == 0.0)
    # A fast escort can travel over four metres between updates. Only a
    # recycled particle bank actually teleports inside an uninterrupted shot.
    for g in stage["snow"]:
        if np.linalg.norm(a[g, :3] - b[g, :3]) > 10.0:
            snap[g] = True
    p[snap] = a[snap]
    la, lb = stage["lights"][i : i + 2]
    return matrices(p), (1.0 - t) * la + t * lb


def make_primitive_mesh(kind, proxy=False):
    """Unit half-extents. Kit.Mount halves Unity's 2 m tall cylinder along Y."""
    verts = []

    def quad(a, b, c, d):
        verts.extend([a, b, c, a, c, d])

    if kind == 0:
        for axis in range(3):
            for sign in (-1, 1):
                n = np.roll([sign, 0, 0], axis)
                corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)][::sign]
                quad(*[[*np.roll([sign, u, v], axis), *n] for u, v in corners])
    elif kind == 1:
        seg = 16 if proxy else 40
        for i in range(seg):
            a, b = math.tau * i / seg, math.tau * (i + 1) / seg
            x, z, u, v = math.cos(a), math.sin(a), math.cos(b), math.sin(b)
            quad([x, -1, z, x, 0, z], [x, 1, z, x, 0, z], [u, 1, v, u, 0, v], [u, -1, v, u, 0, v])
            verts.extend([[0, 1, 0, 0, 1, 0], [u, 1, v, 0, 1, 0], [x, 1, z, 0, 1, 0]])
            verts.extend([[0, -1, 0, 0, -1, 0], [x, -1, z, 0, -1, 0], [u, -1, v, 0, -1, 0]])
    else:
        u, v = (12, 8) if proxy else (36, 20)

        def sphere(i, j):
            a, b = i * math.tau / u, (j / v - 0.5) * math.pi
            vec = [math.cos(a) * math.cos(b), math.sin(b), math.sin(a) * math.cos(b)]
            return vec + vec

        for i in range(u):
            for j in range(v):
                quad(sphere(i, j), sphere(i, j + 1), sphere(i + 1, j + 1), sphere(i + 1, j))
    return np.float32(verts)


class StageRenderer:
    def __init__(self, stage, width=1920, height=1080):
        self.stage = stage
        self.size = width, height
        ctx = self.ctx = gl.create_standalone_context(require=330)
        samples = min(4, ctx.max_samples)
        if samples < 2:
            raise RuntimeError("OpenGL multisampling support required")
        self.cinema = height >= 2160
        self.tile = 768 if self.cinema else 512 if height > 720 else 320
        lights = stage["num_lights"]

        def program(filename, mode):
            prefix = (
                f"#version 330\n#define {mode}\n#define SAMPLES {samples}\n"
                f"#define GROUPS {stage['groups']}\n#define LIGHTS {lights}\n"
            )
            src = Path(__file__).with_name(filename).read_text(encoding="utf-8")
            for asset in ("preview_fjord.glsl", "preview_cabin.glsl", "preview_glare.glsl"):
                if '#include "' + asset + '"' in src:
                    src = src.replace(
                        '#include "' + asset + '"', Path(__file__).with_name(asset).read_text(encoding="utf8")
                    )
            return ctx.program(vertex_shader=prefix + "#define VERTEX\n" + src, fragment_shader=prefix + src)

        self.lit = program("preview_scene.glsl", "LIT")
        self.shadow = program("preview_scene.glsl", "SHADOW")
        self.resolve = program("preview_post.glsl", "RESOLVE")
        self.finish = program("preview_post.glsl", "FINISH")
        self.resolve_quad = ctx.vertex_array(self.resolve, [])
        self.finish_quad = ctx.vertex_array(self.finish, [])
        self.meshes = []
        for kind, items in enumerate(stage["bytype"]):
            if not items:
                continue
            instances = ctx.buffer(np.float32(items).tobytes())

            def geometry(prog, proxy, kind=kind, instances=instances):
                buf = ctx.buffer(make_primitive_mesh(kind, proxy).tobytes())
                attrs = (buf, "3f 12x", "vertex") if proxy else (buf, "3f 3f", "vertex", "normal")
                return ctx.vertex_array(
                    prog,
                    [
                        attrs,
                        (instances, "16f 3f 4f 1f /i", "part", "size", "tint", "groupId"),
                    ],
                )

            self.meshes.append((kind, geometry(self.lit, False), geometry(self.shadow, True), len(items)))

        # Each point light has six depth faces in a single atlas. Camera shading
        # uses MSAA HDR targets so bright edges stay smooth through the lens pass.
        self.atlas = ctx.depth_texture((self.tile * 6, self.tile * lights))
        self.atlas.compare_func = "<="
        self.atlas.filter = gl.LINEAR, gl.LINEAR
        self.shadows = ctx.framebuffer(depth_attachment=self.atlas)
        self.hdr = ctx.texture(self.size, 4, dtype="f2", samples=samples)
        self.surface = ctx.texture(self.size, 4, dtype="f2", samples=samples)
        self.ms = ctx.framebuffer([self.hdr, self.surface], ctx.depth_renderbuffer(self.size, samples=samples))
        self.scene = ctx.texture(self.size, 4, dtype="f2")
        self.scene.repeat_x = self.scene.repeat_y = False
        self.resolved = ctx.framebuffer([self.scene])
        self.dst = ctx.framebuffer([ctx.texture(self.size, 4, dtype="f2")])
        self.grain = ctx.texture((512, 512), 3, np.random.default_rng(11).bytes(512 * 512 * 3))
        self.grain.build_mipmaps()
        fy = 1.0 / math.tan(math.radians(30.0))
        for prog in (self.lit, self.resolve, self.finish):
            prog["lens"].value = (fy * height / width, fy)
        self.lit["shadowMap"].value = 0
        self.lit["grainMap"].value = self.finish["grainMap"].value = 1
        self.resolve["shaded"].value = 2
        self.resolve["surface"].value = self.finish["surface"].value = 3
        self.finish["scene"].value = 4
        self.finish["terrain"].value = 5
        self.topography = None
        # The file stores no material names. Locate the backdrop, large luminous
        # disc and snow-streak banks by their shapes to anchor the atmosphere.
        boxes, _, spheres = stage["bytype"]
        self.backdrops = [int(b[-1]) for b in boxes if b[16] >= 60 and b[17] >= 30 and b[-2] > 0.0]
        self.propellers = sorted(
            {int(b[-1]) for b in boxes if 0.1 < b[16] < 0.21 and 2.30 < b[17] < 2.85 and b[18] < 0.1}
        )
        self.fuselage = next(int(b[-1]) for b in spheres if 2.85 < b[16] < 3.25 and b[18] > 8.0)
        self.wing = next(int(b[-1]) for b in boxes if 11.8 < abs(b[12]) < 12.6 and b[17] > 0.9 and b[16] < 0.45)
        self.airframe = [self.wing, self.fuselage, *self.propellers]
        # Estimate shaft speed from two intact keys in the same shot. Only
        # the parent translation freezes before a zoom. A prop still spins.
        wheel = stage["motion"][:2, self.propellers, :3, :3].swapaxes(-1, -2)
        ship = stage["motion"][:2, self.wing, :3, :3]
        local = ship[:, None] @ wheel
        spin = local[0].swapaxes(-1, -2) @ local[1]
        self.angular = np.arctan2(spin[:, 1, 0], spin[:, 0, 0])
        if len(self.propellers) != 4:
            raise ValueError("Cannot identify all four propeller groups")
        self.moon = next((s for s in spheres if min(s[16:18]) > 7.0 and s[-2] > 0.0), None)
        self.escorts = sorted(
            {int(item[-1]) for item in spheres if 5.44 < item[18] < 5.46 and 1.0 < item[16] < 1.02}
        )
        if len(self.escorts) != 2:
            raise ValueError("Expected a pair of chase escorts")
        self.snow = stage["snow"]

    def _atmosphere(self, mats, frame):
        rotation = next((mats[g, :3, :3].T for g in self.backdrops if mats[g, 0, :3].any()), np.eye(3))
        self.finish["skyAxes"].write(rotation.astype("f4").tobytes())
        moon = np.zeros(4, dtype="f4")
        if self.moon:
            m = mats[int(self.moon[-1])]
            moon[:3] = self.moon[12:16] @ m[:, :3]
            moon[3] = 0.5 * self.moon[16] * np.linalg.norm(m[0, :3])
        self.finish["moon"].value = tuple(moon)
        banks = np.zeros((2, 4, 4), dtype="f4")
        banks[: len(self.snow)] = mats[self.snow]
        self.finish["snowBank"].write(banks)
        seconds = frame / self.stage["hz"]
        self.finish["seconds"].value = action_time(seconds)
        if CHASE - 0.01 <= seconds < HANDOFF + 0.01 and self.topography is None:
            from terrain import landscape

            surface = landscape()
            height, width = surface.shape[:2]
            self.topography = self.ctx.texture((width, height), 4, surface.tobytes(), dtype="f2")
            self.topography.build_mipmaps()
            self.topography.repeat_x = self.topography.repeat_y = False
            self.topography.use(5)
        if "wingView" in self.finish:
            self.finish["wingView"].write(mats[self.wing])
        if seconds >= CHASE and "escortView" in self.finish:
            self.finish["escortView"].write(mats[self.escorts])
        if "editTime" in self.finish:
            self.finish["editTime"].value = seconds

    def render_frame(self, frame_idx: float, shutter=True) -> Image.Image:
        # Integrate the moving 3D scene over the exposure. Keep UI, cut frames,
        # and the native 20 Hz diagnostic render independent of the shutter.
        t = frame_idx / self.stage["hz"]
        if shutter:
            frame_idx = playback_frame(frame_idx)
        count = 1
        if shutter and 0.0 < t < 3.15:
            count = 18 if t < 0.88 else 14 if t < 2.05 else 26
        elif shutter and 17.60 < t < 18.14:
            count = 11
        elif shutter and CHASE <= t < HANDOFF:
            count = 26 if 18.86 < t < 19.75 else 8
        elif shutter and AIR_END <= t < 17.60:
            count = 5 if self.cinema else 3
        if self.cinema and shutter and count > 5:
            count = 2 * count
        # A shutter never straddles a hard cut, even on the exact cut frame.
        first = max((c for c in self.stage["cuts"] if c <= frame_idx), default=0)
        # A short forward exposure within the *new* framing after the two
        # jump cuts. Move real surfaces and their key lights through the
        # shutter, never blur the preceding shot into the new focal length.
        push = 0.0
        if shutter:
            for start, travel, decay in (
                (1.0, 2.65, 0.068),
                (2.05, 0.96, 0.065),
                (2.85, 0.125, 0.031),
                (175 / 60, 0.042, 0.020),
                (179 / 60, 0.362, 0.021),
                (3.10, 0.064, 0.028),
            ):
                age = t - start
                if 0 <= age < decay:
                    push = travel * (1 - age / decay) ** 1.4
                    count = 61 if self.cinema else 29
        # Two optical recoils in the reference occupy only one or two
        # exposures. Translate the whole 3D rig and lights within those
        # exposures, keeping the network pose and the 48 kHz clock intact.
        recoil = 0.0
        if shutter and 2.85 <= t < 3.10:
            film = t * 60
            if 171.5 <= film < 173.5:
                recoil = -0.187
            elif 181.5 <= film < 182.5:
                recoil = 0.087
        duration = (
            self.stage["hz"]
            * (0.96 if t < 3.15 else 0.124 if 18.91 < t < 19.69 else 0.55 if t >= 17.60 else 0.74)
            / 60.0
        )
        center = max(frame_idx, first + duration * 0.5) if count > 1 else frame_idx
        for k in range(count):
            v = (k + 0.5) / count
            sample = center + (v - 0.5) * duration
            # The lens sticks for two frames at the last setting, then the
            # radome accelerates through the shutter into black.
            if 62.0 <= sample < 63.0:
                sample = 62.0 + (sample - 62.0) ** 2.65
            self._sample(sample, 1.0 / (k + 1), recoil + push * (1.0 - v) ** 2)
        return Image.frombytes("RGB", self.size, self.dst.read(components=3, alignment=1))

    def _sample(self, frame_idx, exposure, push=0.0):
        mats, lights = sample_stage(self.stage, frame_idx)
        i = int(frame_idx)
        if i + 1 in self.stage["cuts"] and frame_idx > i and mats[self.wing, 0, :3].any():
            angle = self.angular * (frame_idx - i)
            rotor = np.repeat(np.eye(3, dtype="f4")[None], len(angle), axis=0)
            rotor[:, 0, 0] = rotor[:, 1, 1] = np.cos(angle)
            rotor[:, 0, 1] = np.sin(angle)
            rotor[:, 1, 0] = -np.sin(angle)
            mats = mats.copy()
            mats[self.propellers, :3, :3] = rotor @ mats[self.propellers, :3, :3]
        if push != 0:
            mats = mats.copy()
            lights = lights.copy()
            mats[self.airframe, 3, 2] -= push
            lights[:4, 2] -= push
        self.ctx.enable_only(gl.DEPTH_TEST)
        self.shadows.use()
        self.shadows.clear(depth=1.0)
        self.shadow["pose"].write(mats)
        for row, light in enumerate(lights):
            if light[7] < 0.001:
                continue
            self.shadow["light"].value = tuple(light[:3])
            for face in range(6):
                self.ctx.viewport = face * self.tile, row * self.tile, self.tile, self.tile
                self.shadow["face"].value = face
                for _, _, caster, count in self.meshes:
                    caster.render(instances=count)

        self.ctx.enable(gl.CULL_FACE)
        self.ms.use()
        self.ms.clear(0.002, 0.004, 0.008, 0.0, depth=1.0)
        self.atlas.use(0)
        self.grain.use(1)
        self.lit["airborne"].value = (
            1.0
            if frame_idx < AIR_END * self.stage["hz"]
            else 2.0
            if frame_idx >= CHASE * self.stage["hz"]
            else 0.0
        )
        self.lit["pose"].write(mats)
        self.lit["lightPosRange"].write(lights[:, [0, 1, 2, 6]].tobytes())
        self.lit["lightRgbIntensity"].write(lights[:, [3, 4, 5, 7]].tobytes())
        for kind, vao, _, count in self.meshes:
            self.lit["kind"].value = kind
            vao.render(instances=count)

        self.ctx.enable_only(0)
        self.resolved.use()
        self.hdr.use(2)
        self.surface.use(3)
        self.resolve_quad.render(vertices=3)
        self.dst.use()
        self.scene.build_mipmaps()
        self.scene.use(4)
        self._atmosphere(mats, frame_idx)
        self.finish["exposure"].value = exposure
        if exposure < 1.0:
            self.ctx.enable(gl.BLEND)
            self.ctx.blend_func = gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA
        self.finish_quad.render(vertices=3)


@lru_cache(maxsize=64)
def font_at(px, bold):
    windows = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Fonts"
    fonts = ["msyhbd.ttc", "segoeuib.ttf"] if bold else ["msyh.ttc", "segoeui.ttf"]
    paths = [windows / file for file in fonts]
    weight = "Bold" if bold else "Regular"
    paths.append(Path(f"/usr/share/fonts/opentype/noto/NotoSansCJK-{weight}.ttc"))
    for path in paths:
        if path.is_file():
            return ImageFont.truetype(str(path), px)
    raise FileNotFoundError("The HUD requires Microsoft YaHei or Noto Sans CJK")


class HudCompositor:
    """Replay ExportHud.cs key deltas on the same absolute 20 Hz clock as NtfService."""

    def __init__(self, hud_path, width, height, code="full_4man_me"):
        data = json.loads(hud_path.read_text(encoding="utf-8-sig"))
        self.hz = data["hz"]
        clip = next((c for c in data["clips"] if c["code"] == code), None)
        if clip is None:
            raise ValueError(f"Missing HUD clip {code}. Rebuild obj/hud_preview.json via ExportHud.cs")
        self.stride = data.get("stride", 7)
        self.nodes = clip["nodes"]
        self.changes = clip["changes"]
        self.scale = height / 1080.0
        self.frame = -1

    def seek(self, target):
        if self.frame < 0 or target < self.frame:
            self.state = [list(n) for n in self.nodes]
            self.frame = 0
        while self.frame < target:
            patch = self.changes[self.frame]
            for j in range(0, len(patch), 2):
                key = patch[j]
                node, field = divmod(key, self.stride)
                self.state[node][10 if field == 7 else field] = patch[j + 1]
            self.frame += 1

    def compose(self, image, frame_idx):
        self.seek(int(frame_idx + 0.0001))
        # Blend each draw over the previous one in paint order. Replacing pixels
        # on a single transparent layer would punch holes in overlapping panels.
        draw = ImageDraw.Draw(image, "RGBA")
        transforms = []
        for node in self.state:
            x, y, w, h, alpha, angle, content, parent, color, radius, size, align, bold = node
            px, py, opacity, theta = (0.0, 0.0, 1.0, 0.0) if parent < 0 else transforms[parent]
            cx, cy = x + 0.5 * w, y + 0.5 * h
            ca, sa = math.cos(theta), math.sin(theta)
            wx, wy = px + ca * cx - sa * cy, py + sa * cx + ca * cy
            theta += math.radians(angle)
            ca, sa = math.cos(theta), math.sin(theta)
            opacity *= alpha
            transforms.append((wx - 0.5 * (ca * w - sa * h), wy - 0.5 * (sa * w + ca * h), opacity, theta))
            if opacity < 0.002 or not color:
                continue
            fill = (*bytes.fromhex(color[1:]), round(255 * opacity))
            s = self.scale
            x, y, w, h = (wx - 0.5 * w) * s, (wy - 0.5 * h) * s, w * s, h * s
            if size > 0:
                fnt = font_at(max(1, round(size * s)), bool(bold))
                l, top, r, bottom = fnt.getbbox(content)
                tx = {"center": (w - r + l) * 0.5, "right": w - r + l}.get(align, 0.0)
                pos = round(x + tx - l), round(y + 0.5 * (h - bottom - top))
                draw.text(pos, content, font=fnt, fill=fill)
            elif abs(theta) < 1e-5:
                x0, y0 = round(x), round(y)
                rect = x0, y0, max(x0, round(x + w) - 1), max(y0, round(y + h) - 1)
                if radius:
                    draw.rounded_rectangle(rect, radius=radius * s, fill=fill)
                else:
                    draw.rectangle(rect, fill=fill)
            else:
                points = [
                    (wx * s + dx * ca - dy * sa, wy * s + dx * sa + dy * ca)
                    for dx, dy in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))
                ]
                draw.polygon(points, fill=fill)
        return image


CHAPTERS = (
    (0.0, "编队突入"),
    (3.30, "穿越机舱"),
    (5.65, "尾门警戒"),
    (8.30, "纵队出动"),
    (12.60, "放行手势"),
    (13.55, "绿灯集结"),
    (15.25, "编队识别"),
    (17.55, "急速拉远"),
    (CHASE, "飞抵 SITE-02"),
)


def chapters_for(compact):
    if not compact:
        return CHAPTERS
    return (
        CHAPTERS[0],
        (INTRO_SAMPLES / 48000, CHAPTERS[3][1]),
        *((time - SKIP_SAMPLES / 48000, name) for time, name in CHAPTERS[4:]),
    )


def render_movie(output, render, size, start, end, fps):
    # Keep the last good export in place until both streams have been muxed.
    with tempfile.TemporaryDirectory(dir=output.parent, prefix=".ntf-") as directory:
        meta = Path(directory) / "index.ffmeta"
        movie = Path(directory) / output.name
        lines = [";FFMETADATA1", "title=九尾狐增援入场 · " + ("精简版" if start else "完整版")]
        markers = []
        chapters = chapters_for(bool(start))
        for (a, title), (b, _) in zip(chapters, chapters[1:] + ((end - start, ""),)):
            markers.append(a)
            lines.extend(
                [
                    "[CHAPTER]",
                    "TIMEBASE=1/48000",
                    f"START={round(a * 48000)}",
                    f"END={round(b * 48000)}",
                    f"title={title}",
                ]
            )
        meta.write_text("\n".join(lines) + "\n", encoding="utf-8")
        encode_movie(movie, render, size, start, end, fps, meta, markers)
        movie.replace(output)


def encode_movie(output, render, size, start, end, fps, meta, markers):
    w, h = size
    count = round((end - start) * fps)
    args = [
        "ffmpeg",
        "-v",
        "error",
        "-y",
        "-f",
        "rawvideo",
        "-pix_fmt",
        "rgb24",
        "-s",
        f"{w}x{h}",
        "-r",
        str(fps),
        "-i",
        "-",
    ]
    use_stereo = False
    if WAV_PATH.is_file():
        # A -SkipAssets build can leave a stereo preview from an older mix.
        from scipy.io import wavfile

        rate, wave = wavfile.read(WAV_PATH)
        use_stereo = (
            rate == 48000
            and wave.shape == (SAMPLES, 2)
            and wave.dtype == np.int16
            and np.array_equal(np.rint(wave.mean(axis=1)), np.fromfile(PCM_PATH, dtype="<i2"))
        )
    if start:
        from scipy.io import wavfile

        mix = compact_mix(wave if use_stereo else np.fromfile(PCM_PATH, dtype="<i2"))
        cut = meta.with_suffix(".wav")
        wavfile.write(cut, 48000, mix)
        args += ["-i", str(cut)]
    elif use_stereo:
        args += ["-i", str(WAV_PATH)]
    else:
        args += ["-f", "s16le", "-ar", "48000", "-ac", "1", "-i", str(PCM_PATH)]
    keyframes = sorted(set(markers + [1.0, 2.05, 3.15, HANDOFF - start] + ([] if start else [4.8])))
    args += [
        "-f",
        "ffmetadata",
        "-i",
        str(meta),
        "-map",
        "0:v:0",
        "-map",
        "1:a:0",
        "-map_metadata",
        "2",
        "-map_chapters",
        "2",
        "-force_key_frames",
        ",".join(f"{t:.7f}" for t in keyframes),
        "-vf",
        "scale=out_color_matrix=bt709:out_range=tv",
        "-colorspace",
        "bt709",
        "-color_primaries",
        "bt709",
        "-color_trc",
        "bt709",
        "-c:v",
        "libx264",
        "-crf",
        "15" if h >= 2160 else "16",
        "-preset",
        "slow" if h >= 2160 else "fast",
        "-pix_fmt",
        "yuv420p",
        "-c:a",
        "aac",
        "-b:a",
        "320k" if h >= 2160 else "256k",
        "-movflags",
        "+faststart",
        str(output),
    ]
    with subprocess.Popen(args, stdin=subprocess.PIPE) as proc:
        try:
            for i in range(count):
                elapsed = i / fps
                source = elapsed if elapsed < INTRO_SAMPLES / 48000 else start + elapsed
                proc.stdin.write(render(source).tobytes())
                if (i + 1) % (fps * 4) == 0:
                    print(f"  {i + 1}/{count}", flush=True)
        finally:
            proc.stdin.close()
        if proc.wait():
            raise RuntimeError(f"FFmpeg failed with exit code {proc.returncode}")


def render_sheet(output, render, compact):
    # Labels sit below the images, away from the HUD and action.
    full = [
        0.24,
        0.82,
        1.35,
        2.20,
        2.92,
        4.52,
        6.74,
        8.47,
        9.85,
        11.78,
        13.15,
        13.92,
        16.35,
        17.90,
        19.04,
        20.58,
    ]
    short = [
        0.24,
        0.82,
        1.35,
        2.20,
        2.72,
        2.92,
        3.1,
        8.95,
        9.85,
        11.78,
        13.15,
        13.92,
        16.35,
        17.90,
        19.04,
        20.58,
    ]
    width, height, gap = 480, 270, 10
    row = height + 36
    sheet = Image.new("RGB", (4 * (width + gap) + gap, 4 * row + gap), "#09111b")
    draw = ImageDraw.Draw(sheet)
    for idx, t in enumerate(short if compact else full):
        y, x = divmod(idx, 4)
        x, y = gap + x * (width + gap), gap + y * row
        frame = render(t).resize((width, height), Image.Resampling.LANCZOS)
        sheet.paste(frame, (x, y))
        draw.rectangle((x, y + height + 11, x + 13, y + height + 13), fill="#60d8ef")
        draw.text((x + 24, y + height + 3), f"{t:05.2f} s", fill="#c8dbe7", font=font_at(15, True))
    sheet.save(output, quality=95, subsampling=0)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--sheet", action="store_true", help="16 stills at absolute stage times (default)")
    mode.add_argument("--movie", action="store_true", help="render MP4 with sound and HUD")
    mode.add_argument("--still", type=float, metavar="SEC", help="still at absolute full-timeline seconds")
    parser.add_argument("--quick", action="store_true", help="1280x720, 20 Hz stage keyframes for movies")
    parser.add_argument("--output", type=Path, help="destination file (default under preview/)")
    parser.add_argument("--hud", action=argparse.BooleanOptionalAction, help="default on for stills and movies")
    variant = parser.add_mutually_exclusive_group()
    variant.add_argument("--cinema", action="store_true", help="3840x2160, clean opening without a skip prompt")
    variant.add_argument("--compact", action="store_true", help="use compact offset, audio and HUD")
    variant.add_argument("--overflow", action="store_true", help="use eight-person roster HUD")
    args = parser.parse_args()
    stage = load_stage(STAGE_PATH)
    duration = (stage["frames"] - 1) / stage["hz"]
    start = 0.0
    if args.compact:
        data = json.loads(HUD_JSON.read_text(encoding="utf-8-sig"))
        start = SKIP_SAMPLES / 48000
        if (
            round(data.get("compactOffset", 0) * 48000) != SKIP_SAMPLES
            or round(data.get("compactResume", 0) * 48000) != RESUME_SAMPLES
        ):
            parser.error("Edit differs from server. Rebuild obj/hud_preview.json via ExportHud.cs")
    if args.still is not None:
        if not 0 <= args.still <= duration:
            parser.error(f"--still must be in [0, {duration:.2f}]")
        if start and INTRO_SAMPLES / 48000 <= args.still < RESUME_SAMPLES / 48000:
            parser.error("The compact edit skips full-timeline seconds 3.267 through 8.60")
    if args.cinema and args.quick:
        parser.error("Choose the cinematic or the fast diagnostic preset")
    size = (3840, 2160) if args.cinema else (1280, 720) if args.quick else (1920, 1080)
    use_hud = args.hud if args.hud is not None else (args.movie or args.still is not None)
    code = (
        "cinema"
        if args.cinema
        else "compact_4man"
        if args.compact
        else "full_8man_overflow"
        if args.overflow
        else "full_4man_me"
    )
    hud = HudCompositor(HUD_JSON, *size, code=code) if use_hud else None
    if hud and (hud.hz != stage["hz"] or len(hud.changes) + 1 != stage["frames"]):
        parser.error("Exported HUD clock does not match the stage")
    renderer = StageRenderer(stage, *size)
    prefix = "NtfDrop" + ("_Compact" if args.compact else "_Overflow" if args.overflow else "")
    suffix = "_720p" if args.quick else "_4K" if args.cinema else ""
    if args.movie:
        name = prefix + ("_Cinema" if args.cinema else "" if args.compact else "_Preview") + suffix + ".mp4"
    elif args.still is not None:
        name = f"{prefix}_{args.still:05.2f}{suffix}.png"
    else:
        name = prefix + ("_ContactSheet_HUD.jpg" if hud else "_ContactSheet_3D.jpg")
    output = args.output or (OUT_DIR / name)
    output.parent.mkdir(parents=True, exist_ok=True)

    def render(t):
        # Allow for floating point error in the exported compact offset.
        # Snap within 5 microseconds of a key as in Stage.FrameAt.
        frame = stage["hz"] * t
        if abs(frame - round(frame)) < 0.0001:
            frame = round(frame)
        if args.movie and args.quick:
            frame = int(playback_frame(frame))
            # A diagnostic frame is already a stage key, bypass retiming.
        image = renderer.render_frame(frame, shutter=not args.quick)
        # In the clean cut there is no network seating step. Start on the shot
        # itself, keeping all later masks and captions on the stage clock.
        return (
            hud.compose(
                image,
                max(1, playback_frame(frame))
                if args.cinema
                else (frame if args.quick else playback_frame(frame)),
            )
            if hud
            else image
        )

    if args.movie:
        render_movie(output, render, size, start, duration, stage["hz"] if args.quick else 60)
    elif args.still is not None:
        render(args.still).save(output, quality=97, subsampling=0)
    else:
        render_sheet(output, render, args.compact)
    print(f"Saved {output} ({output.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
